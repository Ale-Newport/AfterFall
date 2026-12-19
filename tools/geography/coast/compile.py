"""Bake southern Isle of Man geography for Kessel Coast. © OpenStreetMap contributors, ODbL 1.0."""

import base64
import collections
import gzip
import hashlib
import json
import math
import pathlib
import struct
import sys
from collections import defaultdict

import networkx as nx
import numpy as np
import osmium
from PIL import Image, ImageDraw
from pyproj import Transformer
from scipy.ndimage import distance_transform_edt as edt
from scipy.ndimage import zoom
from scipy.spatial import cKDTree
from shapely import (
    LineString,
    Point,
    Polygon,
    STRtree,
    box,
    from_wkb,
    get_parts,
    prepare,
)
from shapely.affinity import rotate
from shapely.ops import nearest_points, polygonize, unary_union

hillside = "--hillside" in sys.argv
metro = "--northbridge" in sys.argv or hillside
packet = "HillsideGeography" if hillside else "NorthbridgeGeography" if metro else "CoastGeography"
if metro:
    if hillside:
        import hillside as northbridge
    else:
        import northbridge
    sys.argv.remove("--hillside" if hillside else "--northbridge")
    if len(sys.argv) != 3 or pathlib.Path(sys.argv[2]).name != packet + ".cs":
        raise SystemExit(f"Provide the coastal snapshot and {packet}.cs")
source = pathlib.Path(sys.argv[1])
original = "9e2db0a1e94967179bff7b5a668e2455a95da6c21a8c9d1c760dca4f43a2fbdd"
project = Transformer.from_crs(4326, 32630, always_xy=True)
N = 10240
extent = box(0, 0, N, N)
inset = box(12, 12, N - 12, N - 12)
shore, buildings, forests, roads, ponds = [], [], [], [], []
classes = {
    "trunk": 10,
    "trunk_link": 8,
    "primary_link": 8,
    "secondary_link": 7,
    "tertiary_link": 6,
    "primary": 9,
    "secondary": 8,
    "tertiary": 7,
    "unclassified": 6,
    "residential": 5,
    "living_street": 5,
    "service": 4,
    "track": 3,
}


def xy(loc):
    x, y = project.transform(loc.lon, loc.lat)
    return round((x - 384000) * 0.90, 1), round((y - 5990500) * 0.90, 1)


class Reader(osmium.SimpleHandler):
    def way(self, w):
        t = w.tags
        if len(w.nodes) < 2 or w.nodes[0].lat > 54.20:
            return
        points = [xy(n.location) for n in w.nodes]
        line = LineString(points)
        if not line.intersects(extent):
            return
        if t.get("natural") == "coastline":
            shore.extend(get_parts(line.intersection(extent)))
        width = classes.get(t.get("highway"), 0)
        if t.get("railway") in ("rail", "narrow_gauge"):
            width = 2
        if width and t.get("service") not in ("driveway", "parking_aisle"):
            for part in get_parts(line.intersection(inset)):
                if part.length > 0:
                    roads.append((part, width))
        if not w.is_closed() or len(points) < 4:
            return
        area = Polygon(points)
        if not area.is_valid or area.area < 36:
            return
        if t.get("natural") == "water" and area.area >= 700 and area.centroid.y > 5000:
            ponds.append(area)
        if t.get("building"):
            buildings.append((area, t["building"], w.id))
        if t.get("natural") == "wood" or t.get("landuse") == "forest":
            forests.append(area)


# Preserve input order and double coordinates in the redistribution. No OSM
# editor data, personal names, house numbers or unrelated tags enter the snapshot.
if source.suffix == ".pbf":
    if hashlib.sha256(source.read_bytes()).hexdigest() != original:
        raise SystemExit(
            "This is a different OSM release. Use the pinned southern extract."
        )
    Reader().apply_file(str(source), locations=True)
    if len(sys.argv) > 3:
        snapshot = dict(
            credit="© OpenStreetMap contributors. ODbL 1.0",
            sha256=original,
            coast=[g.wkb_hex for g in shore],
            woods=[g.wkb_hex for g in forests],
            water=[g.wkb_hex for g in ponds],
            roads=[(g.wkb_hex, w) for g, w in roads],
            buildings=[(g.wkb_hex, k, i) for g, k, i in buildings],
        )
        pathlib.Path(sys.argv[3]).write_bytes(
            gzip.compress(json.dumps(snapshot).encode(), mtime=0)
        )
else:
    snapshot = json.loads(gzip.decompress(source.read_bytes()))
    if snapshot["sha256"] != original:
        raise SystemExit("Mismatched geography source.")
    shore = list(from_wkb(snapshot["coast"]))
    forests = list(from_wkb(snapshot["woods"]))
    ponds = list(from_wkb(snapshot["water"]))
    roads = [(from_wkb(g), w) for g, w in snapshot["roads"]]
    buildings = [(from_wkb(g), k, i) for g, k, i in snapshot["buildings"]]

areas = sorted(
    polygonize(unary_union([extent.boundary, *shore])), key=lambda p: -p.area
)
print("land", [(int(p.area), p.bounds) for p in areas[:3]], len(buildings), len(roads))

# Preserve intersections while simplifying bends, separately for road and rail.
land = areas[0]
prepare(land)
edges = []
for rail in (False, True):
    graph = nx.Graph()
    for line, w in roads:
        if (w == 2) != rail:
            continue
        for a, b in zip(line.coords, list(line.coords)[1:]):
            if a != b:
                graph.add_edge(a, b, width=w)
    groups = sorted(nx.connected_components(graph), key=len, reverse=True)
    group = groups[0]
    for g in groups[1:]:
        if len(g) < 16:
            break
        v, u = sorted(group), sorted(g)
        d, ids = cKDTree(v).query(u)
        i = d.argmin()
        if d[i] > 55 or not land.covers(LineString([v[ids[i]], u[i]])):
            continue
        graph.add_edge(v[ids[i]], u[i], width=2 if rail else 5)
        group = group.union(g)
    graph = graph.subgraph(group).copy()
    for a in sorted(graph):
        if graph.degree[a] == 2:
            continue
        for b in sorted(graph[a]):
            if graph[a][b].get("seen"):
                continue
            pts = [a, b]
            width = graph[a][b]["width"]
            graph[a][b]["seen"] = True
            while graph.degree[pts[-1]] == 2:
                c = next(v for v in graph[pts[-1]] if v != pts[-2])
                graph[pts[-1]][c]["seen"] = True
                pts.append(c)
            chain = LineString(pts).simplify(0.8).segmentize(45)
            for u, v in zip(chain.coords, list(chain.coords)[1:]):
                if math.dist(u, v) > 0.001:
                    edges.append((LineString([u, v]), width))
    print("rail" if rail else "roads", len(group), len(edges))

air = [
    ((7906, 2985), (9769, 3338), 32),
    ((8321, 2613), (8848, 3553), 22),
    ((8050, 3012), (7990, 3290), 14),
    ((7990, 3290), (8680, 3420), 14),
    ((8680, 3420), (8720, 3139), 14),
    ((8140, 3390), (8410, 3441), 68),
    ((8240, 3409), (8254, 3339), 12),
]
edges.extend((LineString([a, b]), w) for a, b, w in air)
if metro:
    local_roads = northbridge.streets(edges)
lines = [line for line, w in edges]
paths = STRtree(lines)
flanks = STRtree([line.buffer(w * 0.5 + 1.7) for line, w in edges])


def nearest(p, match, limit=800):
    ids = paths.query(p.buffer(limit))
    i = min(
        (int(i) for i in ids if match(edges[i][1])),
        key=lambda i: (p.distance(lines[i]), i),
        default=None,
    )
    if i is None:
        return None
    return nearest_points(p, lines[i])[1]


# All interchange points have clear space for the dispatch crate and arrivals.
places = [
    ("Gullhaven", 977, 3617),
    ("Saltcombe", 1995, 2716),
    ("Kesselmouth", 7043, 2194),
    ("Greater Millbrook", 8373, 4619),
    ("Ashford", 4073, 4602),
    ("Stonebridge", 5564, 4952),
    ("Dunmere", 9722, 8144),
    ("Fenwick", 5155, 6816),
    ("High Tor", 3413, 5620),
    ("Ashby Cross", 7473, 4367),
    ("Cragholm", 266, 1998),
    ("Harrowgate", 1803, 4392),
    ("Kingsmoor", 8076, 7941),
    ("Oxley", 6999, 6677),
    ("Redrock", 8764, 2512),
    ("The Greyspine", 1860, 9020),
    ("The Thornwood", 4680, 8400),
    ("The Lake District", 8500, 8910),
]
stops = []
reserved = []


def stop(mode, idx, x, y, shoreline=False):
    p = Point(x, y)
    anchor = nearest_points(p, land.exterior)[1] if shoreline else p

    def candidates():
        for i in range(1, 151):
            for j in range(16):
                a = j * math.pi / 8
                pos = Point(
                    anchor.x + 4 * i * math.sin(a), anchor.y + 4 * i * math.cos(a)
                )
                if not land.contains(pos.buffer(10)) or len(
                    flanks.query(pos.buffer(4), predicate="intersects")
                ):
                    continue
                if any(pos.distance(r) < 7 for r in reserved):
                    continue
                road = nearest(pos, lambda w: 3 <= w <= 10, 160)
                if road is None or pos.distance(road) > 115:
                    continue
                if not land.covers(LineString([pos, road])):
                    continue
                station = nearest(pos, lambda w: w == 2, 60) if mode == "Rail" else None
                if mode == "Rail" and (station is None or station.distance(pos) > 12):
                    continue
                if mode == "Bus" and pos.distance(road) > 16:
                    continue
                yield pos, road

    pos, road = next(candidates())
    stops.append((mode, places[idx][0], pos.x, pos.y, road.x, road.y))
    reserved.extend(
        [pos.buffer(8 if mode != "Air" else 16), LineString([pos, road]).buffer(2)]
    )


for idx in [0, 1, 4, 5, 2, 3, 6, 8, 7, 12, 13, 9, 11, 10, 14]:
    name, x, y = places[idx]
    stop("Bus", idx, x, y)
for idx in [0, 4, 5, 2, 3]:
    name, x, y = places[idx]
    p = nearest(Point(x, y), lambda w: w == 2, 1800)
    stop("Rail", idx, p.x, p.y)
for idx, x, y in [(1, 2090, 2480), (2, 7040, 2130)]:
    stop("Ferry", idx, x, y, True)
for idx, x, y in [(3, 8115, 3495), (0, 1620, 3620)]:
    stop("Air", idx, x, y)

if metro:
    for index, (name, i, j) in enumerate(northbridge.districts):
        x, z = (i, j) if hillside else northbridge.node(i, j)
        places.append((name, x, z))
        if index < 3:
            stop("Bus", len(places) - 1, x, z)

# Retain street orientation. Move a house back when it needs a deeper lot.
plots = []
cells = defaultdict(list)


def bins(poly):
    a, b, c, d = poly.bounds
    for i in range(int(a // 50), int(c // 50) + 1):
        for j in range(int(b // 50), int(d // 50) + 1):
            yield i, j


def reserve(poly):
    for cell in bins(poly):
        cells[cell].append(poly)


def taken(poly):
    return any(poly.intersects(other) for cell in bins(poly) for other in cells[cell])


for poly in reserved:
    reserve(poly)
dry = land.buffer(-11)
prepare(dry)


def place(p, category, width, depth, floors, use=0, maxDist=95):
    road = nearest(p, lambda w: 3 <= w <= 10, maxDist)
    if road is None:
        return False
    delta = p.distance(road)
    if delta < 0.1 or delta > maxDist:
        return False
    dx, dy = (road.x - p.x) / delta, (road.y - p.y) / delta
    yaw = math.degrees(math.atan2(dx, dy))
    for dist in [delta, max(delta + 3, depth / 2 + 10), max(delta + 7, depth / 2 + 14)]:
        x, y = road.x - dx * dist, road.y - dy * dist
        b = rotate(
            box(
                x - width / 2 - 1.35,
                y - depth / 2 - 1.35,
                x + width / 2 + 1.35,
                y + depth / 2 + 1.35,
            ),
            -yaw,
        )
        if (
            not dry.covers(b)
            or taken(b)
            or len(flanks.query(b, predicate="intersects"))
        ):
            continue
        entry = LineString([(x, y), road]).buffer(1.15)
        if not land.covers(entry) or taken(entry):
            continue
        reserve(b)
        reserve(entry)
        plots.append((category, x, y, width, depth, floors, use, yaw, road.x, road.y))
        return True
    return False


# Reserve public services first. Keep the controls and interiors of each programme.
sites = [
    (0, 1),
    (2, 2),
    (3, 3),
    (4, 4),
    (2, 5),
    (3, 6),
    (1, 7),
    (3, 8),
    (8, 9),
    (3, 10),
    (12, 11),
    (0, 12),
    (2, 13),
    (1, 14),
    (4, 15),
    (5, 16),
    (6, 12),
    (8, 14),
    (11, 16),
    (2, 1),
    (0, 3),
    (13, 10),
]
lots = [(a.centroid, k, i, a.area) for a, k, i in buildings]
for idx, use in sites:
    anchor = Point(8110, 3500) if use == 8 else Point(*places[idx][1:])
    for p, *_ in sorted(lots, key=lambda v: v[0].distance(anchor)):
        if place(p, 2, 28.8, 21.6, 3 if use != 2 else 5, use, 125):
            break
    else:
        raise ValueError(use)
for p, kind, key, area in sorted(lots, key=lambda v: (-v[3], v[2])):
    if kind in ["shed", "garage", "garages", "greenhouse", "roof"]:
        continue
    if kind in ["church", "chapel", "cathedral"]:
        place(p, 4, 14.4, 23.4, 1)
    elif (
        kind
        in ["industrial", "barn", "warehouse", "farm_auxiliary", "hangar", "commercial"]
        or area > 730
    ):
        place(p, 3, 25.2, 18, 1) or place(p, 3, 16.2, 12.6, 1)
    elif area > 320 or kind in ["apartments", "retail"]:
        place(p, 2, 19.8, 14.4, 3 + key % 3, 16 if kind == "retail" else 15)
    else:
        w = 14.4 + 1.8 * (key % 3)
        place(p, int(area > 120), w, 12.6, 2) or place(p, 0, 12.6, 10.8, 2)
if metro:
    print("coastal lots", len(plots))
    if hillside:
        northbridge.develop(place, local_roads)
    else:
        northbridge.develop(place)
print("buildings", len(plots), collections.Counter(b[0] for b in plots))

# Height and land cover are sampled by the engine at 8 m intervals. Carve coastal
# water, keep a dry graded crossing at existing bridges and ease hills off streets.
R = N // 8 + 1


def mask():
    return Image.new("L", (R, R))


def grid(points):
    return [(round(x / 8), round(y / 8)) for x, y in points]


coast, wood, hard, urban = mask(), mask(), mask(), mask()
ImageDraw.Draw(coast).polygon(grid(land.exterior.coords), 1)
for area in forests:
    ImageDraw.Draw(wood).polygon(grid(area.exterior.coords), 1)
for line, w in edges:
    ImageDraw.Draw(hard).line(grid(line.coords), 1, width=math.ceil(w / 8) + 2)
for _, x, y, w, d, _, _, _, rx, ry in plots:
    r = math.ceil(math.hypot(w, d) / 16) + 1
    for layer in (urban, hard):
        ImageDraw.Draw(layer).ellipse((x / 8 - r, y / 8 - r, x / 8 + r, y / 8 + r), 1)
    ImageDraw.Draw(hard).line(grid([(x, y), (rx, ry)]), 1, 2)
for _, _, x, y, rx, ry in stops:
    ImageDraw.Draw(hard).line(grid([(x, y), (rx, ry)]), 1, 4)
landmask = np.maximum(coast, hard)
shore = edt(landmask) - edt(1 - landmask)
y, x = np.mgrid[:R, :R] * 8
# Low-frequency relief only over land. The coast and all crossings stay on the
# surveyed waterline. Use a fixed multiscale field to break up woodland boundaries.
rng = np.random.default_rng(20261107)


def field(size):
    return zoom(rng.normal(size=(size, size)), R / size, order=3)


broad, grove, edges_noise = field(11), field(35), field(170)
dist = edt(1 - np.asarray(hard))
hill = np.clip((y - 4500) / 4800, 0, 1)
uplands = hill**1.5 * np.clip(98 + 26 * broad + 9 * grove, 30, 165)
relief = np.clip((dist - 3) / 46, 0, 1) ** 2 * np.clip(9 + 3 * broad + 3 * grove, 0, 20)
height = (
    12
    + np.clip(shore * 1.6, -10, 3)
    + np.clip((shore - 1) / 16, 0, 1) * (uplands + relief)
)
if metro:
    # Grade the plateau at its approaches. A gentle slope drains towards Southgate.
    falloff = np.maximum.reduce([510 - x, x - 2180, 6190 - y, y - 7920, np.zeros_like(x)])
    if hillside:
        falloff = np.maximum.reduce([340 - x, x - 2310, 6000 - y, y - 7990, np.zeros_like(x)])
    strength = np.clip(1 - falloff / 390, 0, 1)
    height += strength * strength * (3 - 2 * strength) * (44 + .002*(y-7000) - height)
# Settle road and house pads on a gentle grade and keep vegetation away from approaches.
wild = grove + 0.36 * broad + 0.44 * edges_noise + np.clip((y - 6700) / 1400, -2, 0.8)
woodland = ((np.asarray(wood) > 0) | (wild > 1.05)) & (dist > 2)
cover = np.where(
    edt(1 - np.asarray(urban)) < 3, 3, np.where(woodland, 2, np.where(dist < 1.7, 0, 1))
)
assert np.max(height[landmask == 0]) < 12
# Translate inland water to the circular level surfaces supported by WorldLayout.
lakes = []
for pond in ponds:
    px, py = pond.centroid.coords[0]
    a, b = round(px / 8), round(py / 8)
    radius = min(math.sqrt(pond.area / math.pi), dist[b, a] * 8 - 16)
    if radius < 12 or any(
        math.hypot(px - u, py - v) < r + radius + 20 for u, v, r, h in lakes
    ):
        continue
    d = np.hypot(x - px, y - py)
    level = round(float(height[b, a]), 1)
    strength = np.clip((radius + 14 - d) / 14, 0, 1)
    bowl = level + np.clip((d - radius * 0.8) * 0.25, -3, 1.8)
    height += strength * (bowl - height)
    lakes.append((px, py, radius, level))
print("lake surfaces", len(lakes))
# Lots up the hills get a flat platform before interpolation. Limit transitions
# to unoccupied sites, including neighbouring cell boundaries.
for _, px, py, w, d, *_ in plots:
    if py < 4400:
        continue
    i, j = round(px / 8), round(py / 8)
    radius = math.hypot(w, d) / 2 + 5
    rows = slice(max(0, j - 7), j + 8)
    cols = slice(max(0, i - 7), i + 8)
    ground = height[rows, cols]
    m = np.hypot(x[rows, cols] - px, y[rows, cols] - py)
    ground += np.clip((radius + 15 - m) / 15, 0, 1) * (height[j, i] - ground)

out = bytearray()


def put(fmt, *vals):
    out.extend(struct.pack("<" + fmt, *vals))


def label(name):
    b = name.encode("ascii")
    put("B", len(b))
    out.extend(b)


put("i", len(lakes))
for lake in lakes:
    put("4f", *lake)
put("i", len(places))
for name, x, y in places:
    label(name)
    put("ff", x, y)
put("i", len(stops))
for mode, name, *v in stops:
    label(mode)
    label(name)
    put("4f", *v)
# Service distances between actual boarding points, following the transport graph.
services = {}
for mode in ("Rail", "Bus"):
    g = nx.Graph()
    for line, w in edges:
        if w == 2 if mode == "Rail" else 3 <= w <= 10:
            a, b = line.coords
            g.add_edge(a, b, length=line.length)
    assert nx.is_connected(g)
    nodes = sorted(g)

    def station(s):
        p = s[2:4] if mode == "Rail" else s[4:]
        return min(nodes, key=lambda n: math.dist(n, p))

    for i, s in enumerate(stops):
        if s[0] != mode:
            continue
        costs = nx.single_source_dijkstra_path_length(g, station(s), weight="length")
        for j, t in enumerate(stops):
            if t[0] == mode:
                services[i, j] = costs[station(t)]
for i, s in enumerate(stops):
    for j, t in enumerate(stops):
        length = services.get((i, j), math.dist(s[2:4], t[2:4]))
        if s[0] == t[0] == "Ferry" and i != j:
            length = 8100
        put("i", round(length) if s[0] == t[0] else 0)
put("i", len(edges))
for line, w in edges:
    put("B4f", w, *line.coords[0], *line.coords[-1])
put("i", len(plots))
for b in plots:
    put("B4fBB3f", *b)
out.extend((np.rint(height * 20) * 4 + cover).astype("<u2").tobytes())
encoded = base64.b64encode(gzip.compress(out, compresslevel=6, mtime=0)).decode()
dst = pathlib.Path(
    sys.argv[2]
    if len(sys.argv) > 2
    else "Assets/_Afterfall/Scripts/Domain/World/CoastGeography.cs"
)
with dst.open("w") as f:
    f.write("""// © OpenStreetMap contributors. Adapted database under ODbL 1.0.
// Generated by tools/geography/coast/compile.py. See docs/ASSET_LICENSES.md.
namespace Afterfall.Domain.World
{
    internal static class CoastGeography
    {
        internal static readonly string[] Data =
        {
""".replace("class CoastGeography", "class " + packet))
    for i in range(0, len(encoded), 4096):
        f.write('            "' + encoded[i : i + 4096] + '",\n')
    f.write("        };\n    }\n}\n")
print(dst, len(out), len(encoded))
