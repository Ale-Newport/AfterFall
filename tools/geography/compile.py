"""Compile the frozen road graph and building envelopes into the simulation assembly."""
import collections
import gzip
import hashlib
import json
import math
import pathlib
import sys
import tempfile
import xml.etree.ElementTree as xml
import osmnx as ox
import pyproj
import shapely as shp
from shapely import affinity, ops

ROOT = pathlib.Path(__file__).resolve().parent
DATA = ROOT / "extracts"
OUTPUT = ROOT.parents[1] / "Assets/_Afterfall/Scripts/Domain/World/BasinAtlas.Data.cs"
TAGS = ["highway", "oneway", "junction", "access", "bridge", "tunnel", "layer", "service", "maxspeed"]
WIDTH = dict(primary=10, secondary=9, tertiary=8, residential=6, unclassified=6, living_street=5,
             service=4, pedestrian=3, footway=2, path=2, cycleway=2, track=4)
CLIP = shp.box(-186, -186, 186, 186)


def freeze(cache):
    """Strip account metadata, addresses, unrelated ways and unreferenced nodes before distribution."""
    DATA.mkdir(exist_ok=True)
    manifest = json.loads((cache / "sources.json").read_text())
    for key, meta in manifest.items():
        hashes = {}
        for name, digest in meta["sha256"].items():
            raw = gzip.decompress((cache / name).read_bytes())
            assert hashlib.sha256(raw).hexdigest() == digest
            if name.endswith(".osm.gz"):
                doc = xml.fromstring(raw)
                ways, ids = [], set()
                for way in doc.findall("way"):
                    tags = {e.get("k"): e.get("v") for e in way.findall("tag")}
                    if tags.get("highway") not in WIDTH:
                        continue
                    ids.update(n.get("ref") for n in way.findall("nd"))
                    for tag in way.findall("tag"):
                        if tag.get("k") not in TAGS:
                            way.remove(tag)
                    ways.append(way)
                out = xml.Element("osm", version="0.6")
                for el in [n for n in doc.findall("node") if n.get("id") in ids] + ways:
                    el.attrib = {k: v for k, v in el.attrib.items() if k in ("id", "version", "lat", "lon")}
                    if el.tag == "node":
                        for tag in list(el):
                            el.remove(tag)
                    out.append(el)
                raw = xml.tostring(out)
            hashes[name] = hashlib.sha256(raw).hexdigest()
            (DATA / name).write_bytes(gzip.compress(raw, mtime=0))
        meta["extracts"] = hashes
    (DATA / "sources.json").write_text(json.dumps(manifest, indent=2)+"\n")


def polygons(g):
    if g.geom_type == "Polygon":
        yield g
    elif hasattr(g, "geoms"):
        for part in g.geoms:
            yield from polygons(part)


def build(key, meta):
    report = collections.Counter()
    west, south, east, north = meta["bbox"]
    project = pyproj.Transformer.from_crs(4326, 32630, always_xy=True).transform
    cx, cz = project((west+east)/2, (south+north)/2)

    def metric(g):
        return affinity.translate(shp.transform(g, project, interleaved=False), -cx, -cz)

    def read(kind):
        name = key+"."+kind+".gz"
        raw = gzip.decompress((DATA / name).read_bytes())
        assert hashlib.sha256(raw).hexdigest() == meta["extracts"][name]
        return raw

    ox.settings.useful_tags_way = TAGS
    with tempfile.TemporaryDirectory() as tmp:
        path = pathlib.Path(tmp) / "roads.osm"
        path.write_bytes(read("osm"))
        graph = ox.graph_from_xml(path, simplify=False, retain_all=True)
    streets, occupied, rows = [], [], []
    for u, v, e in sorted(graph.edges(data=True), key=lambda edge: (edge[2]["osmid"], edge[0], edge[1])):
        if e.get("reversed"):
            continue
        kind = e["highway"]
        if e.get("tunnel", "no") != "no" or e.get("bridge", "no") != "no" or e.get("layer","0") != "0":
            report["grade_separated"] += 1
            continue
        pts = [(graph.nodes[i]["x"], graph.nodes[i]["y"]) for i in (u, v)]
        road = metric(shp.LineString(pts)).intersection(CLIP)
        if road.length < .1:
            continue
        width = WIDTH[kind]
        streets.append((road, e["osmid"], width))
        occupied.append(road.buffer(width/2 + (1.9 if width >= 5 else .4)))
        rows.append(["R", e["osmid"], kind, width, int(e["oneway"]), *road.coords[0], *road.coords[-1]])
    assert streets
    grid = shp.STRtree([s[0] for s in streets])
    reserved = shp.union_all(occupied)
    blocks = list(ops.polygonize(ops.unary_union([CLIP.boundary]+[r for r, _, w in streets if w >= 4])))
    report["blocks"] = len(blocks)
    report["edges"] = len(streets)
    parts = collections.defaultdict(list)
    for part in json.loads(read("building_part")):
        parts[part["building_id"]].append(part)
        report["parts"] += 1
    envelopes = []
    by_id = {}
    for item in json.loads(read("building")):
        report["source"] += 1
        if item["is_underground"] or item["class"] in ("roof","garage","garages","shed","carport"):
            report["ancillary"] += 1
            continue
        geom = metric(shp.from_wkb(bytes.fromhex(item["geometry"])))
        if not geom.is_valid:
            report["repaired"] += 1
            geom = shp.make_valid(geom)
        for g in polygons(geom):
            if not CLIP.contains(g) or g.area < 24:
                report["boundary_or_small"] += 1
                continue
            if any(g.intersection(h).area > min(g.area,h.area)*.85 for h in envelopes if h.intersects(g)):
                report["duplicates"] += 1
                continue
            envelopes.append(g)
            by_id[len(envelopes)-1] = item
    tree = shp.STRtree(envelopes)
    placed, paths = [], []
    # Join contiguous terraced units to fit the game's independent stair/lobby modules.
    for g in sorted(polygons(shp.union_all(envelopes)), key=lambda p: p.bounds):
        members = [by_id[i] for i in sorted(tree.query(g)) if g.intersection(envelopes[i]).area > 1]
        rect = g.minimum_rotated_rectangle
        road, way, width = streets[grid.nearest(rect.centroid)]
        x, z = rect.centroid.coords[0]
        contact = road.interpolate(road.project(rect.centroid))
        edges = list(rect.exterior.coords)
        yaw = math.atan2(contact.x-x, contact.y-z)
        def direction(i):
            return math.atan2(edges[i+1][0]-edges[i][0], edges[i+1][1]-edges[i][1])
        axis = max(range(4), key=lambda i: math.cos(direction(i)-yaw))
        yaw = direction(axis)
        depth = min(math.dist(edges[axis], edges[axis+1]), 27)
        span = min(math.dist(edges[axis-1], edges[axis]), 36)
        if g.area / rect.area < .48 or rect.centroid.distance(contact) > 46:
            report["shape_or_access"] += 1
            continue
        levels = [a["num_floors"] or (round(a["height"]/3.6) if a["height"] else 0)
                  for b in members for a in [b]+parts[b["id"]]]
        floors = max(levels) or (4 if key in ("market","quay") else 2)
        kind = "shed" if key == "works" else "midrise" if floors >= 3 else "terrace" if span > 19 else "semi"
        for shrink in (0, 1.8, 3.6, 5.4):
            w = math.floor((span-shrink)/1.8)*1.8
            d = math.floor((depth-shrink)/1.8)*1.8
            if w < (10.8 if kind == "shed" else 9) or d < 9:
                break
            box = affinity.rotate(shp.box(x-w/2,z-d/2,x+w/2,z+d/2), -yaw, use_radians=True)
            path = shp.LineString([(x,z),contact]).buffer(.9)
            if (box.intersects(reserved) or box.difference(g).area > .28*box.area
                    or any(box.distance(b)<.55 or path.intersects(b) for b in placed)
                    or any(box.intersects(p) for p in paths)):
                continue
            placed.append(box)
            paths.append(path)
            block = next((i for i,b in enumerate(blocks) if b.covers(box.centroid)), -1)
            assert block >= 0
            ids = "+".join(sorted(b["id"] for b in members))
            rows.append(["B", ids, kind, block, way, x,z, math.degrees(yaw), w, d,
                         max(2,min(floors,9)),contact.x,contact.y])
            report["placed"] += 1
            if shrink:
                report["reduced"] += 1
            break
    report["clusters"] = len(list(polygons(shp.union_all(envelopes))))
    report["no_fit"] = report["clusters"]-report["placed"]-report["shape_or_access"]
    print(key, dict(report))
    return ["|".join(f"{v:.3f}" if isinstance(v,float) else str(v) for v in row) for row in rows], report


if __name__ == "__main__":
    if len(sys.argv) > 1:
        freeze(pathlib.Path(sys.argv[1]))
    stats = {}
    lines = ["// Generated by tools/geography/compile.py. ODbL 1.0, see tools/geography/README.md.",
             "namespace Afterfall.Domain.World", "{", "    internal static class BasinAtlas", "    {"]
    for key, meta in json.loads((DATA/"sources.json").read_text()).items():
        rows, stats[key] = build(key, meta)
        lines.extend([f"        internal static readonly string[] {key.title()} =", "        {"])
        lines.extend('            "'+r+'",' for r in rows)
        lines.append("        };")
    OUTPUT.write_text("\n".join(lines+["    }","}",""]))
    stats["sha256"] = hashlib.sha256(OUTPUT.read_bytes()).hexdigest()
    (ROOT/"report.json").write_text(json.dumps(stats, indent=2)+"\n")
