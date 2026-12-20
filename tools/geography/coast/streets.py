"""Derive right-hand traffic circuits and clear walking routes from a coast3 survey."""

import json
import math
import sys
from pathlib import Path

from shapely import prepare, LineString, Point, STRtree, box
from shapely.affinity import rotate
from shapely.ops import polygonize, unary_union

data = json.loads(Path(sys.argv[1]).read_text())
streets = [(LineString([(x, z), (u, v)]), w) for x, z, u, v, w in data["paths"]
           if x < 2410 and 5900 < z < 8100 and 3 < w < 11]
faces = list(polygonize([line for line, w in streets if w >= 8]))
road = unary_union([line.buffer(w / 2) for line, w in streets])
prepare(road)
buildings = STRtree([rotate(box(x - w / 2, z - d / 2, x + w / 2, z + d / 2), -yaw)
                     for x, z, w, d, yaw, *_ in data["buildings"]])
# Named city blocks, selected by their centroid. Lock the start point and winding
# independently of the polygonizer's iteration order.
blocks = [(1262, 6997), (1417, 7101), (1547, 6893), (1285, 6705),
          (1134, 7000), (1527, 7359), (1747, 7174), (920, 6763)]
paths = []


def cut(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def curve(p):
    ring = list(p.exterior.coords[:-1])
    if p.exterior.is_ccw:
        ring.reverse()
    k = min(range(len(ring)), key=lambda i: math.dist(ring[i], (1360, 6970)))
    ring = ring[k:] + ring[:k]
    for i, b in enumerate(ring):
        a, c = ring[i - 1], ring[(i + 1) % len(ring)]
        if LineString([a, c]).distance(Point(b)) < .17:
            yield b
            continue
        lo, hi = [cut(b, pt, min(.42, 2.8 / math.dist(b, pt))) for pt in (a, c)]
        for n in range(7):
            t = n / 6
            yield cut(cut(lo, b, t), cut(b, hi, t), t)


for site in blocks:
    block, = [p for p in faces if p.centroid.distance(Point(site)) < 1]
    points = [(round(x, 2), round(z, 2)) for x, z in curve(block.buffer(-2.42, join_style="mitre"))]
    route = LineString(points + points[:1])
    assert route.is_simple and road.covers(route.buffer(1.11)), site
    assert all(route.distance(q) > 3.5 for q in paths), site
    assert not len(buildings.query(route, predicate="dwithin", distance=1.4))
    for i in range(math.ceil(route.length * 3)):
        d = i / 3
        pos = route.interpolate(d)
        a, b = (route.interpolate(s % route.length) for s in (d - 1.8, d + 1.8))
        yaw = math.degrees(math.atan2(b.y - a.y, b.x - a.x))
        body = rotate(box(pos.x - 2.3, pos.y - .93, pos.x + 2.3, pos.y + .93), yaw)
        assert road.covers(body) and not len(buildings.query(body, predicate="intersects")), (site, d)
    for x, z, yaw, key in data.get("bays", []):
        parked = rotate(box(x - 1.1, z - 2.6, x + 1.1, z + 2.6), -yaw)
        assert route.distance(parked) > 1.1, (site, key)
    paths.append(route)

fixtures = [(Point(x, z), {"Bench": .86, "Planter": .94, "Telephone": .71, "Bin": .42,
                            "Books": 3.1, "Grocer": 3.1, "Repairs": 3.1, "Cloth": 3.1}.get(kind, .37))
            for x, z, kind in data["streets"]]
fixtures.extend((Point(x, z), 2) for _, _, x, z in data["stops"])
fixtures.extend((Point(x, z), 1.4) for x, z, key in data["neighbours"] if not key.startswith("survivor:walk:"))
objects = STRtree([p.buffer(r) for p, r in fixtures])
approaches = STRtree([LineString([(x, z), (u, v)]) for x, z, u, v, w in data["paths"] if w == 1.8])
walks = []
# Prefer the high street, then distribute walkers near the other shopping districts.
for centre, amount in [((1360, 6970), 14), ((1465, 7069), 4), ((857, 7063), 4),
                       ((1840, 7500), 4), ((710, 6590), 4), ((1140, 6830), 4), ((1560, 7010), 4)]:
    count = 0
    for line, w in sorted(streets, key=lambda pair: pair[0].distance(Point(centre))):
        if count >= amount:
            break
        if w not in (8, 10) or line.length < 25 or line.distance(Point(centre)) > 170:
            continue
        candidates = []
        for lateral in (1.71, -1.71, 1.16, -1.16, 2.1, -2.1):
            lane = line.offset_curve(math.copysign(w / 2, lateral) + lateral)
            for lo, hi in [(3, 3), (7, 3), (3, 7), (8, 8), (4, 12), (12, 4), (4, 16), (16, 4)]:
                if lane.length < lo + hi + 9:
                    continue
                path = LineString([lane.interpolate(lo), lane.interpolate(lane.length - hi)])
                if path.distance(road) < .8 or len(buildings.query(path, predicate="dwithin", distance=1.15)):
                    continue
                if len(objects.query(path, predicate="dwithin", distance=.64)):
                    continue
                # People can walk across the approach, but never wait on it at either end.
                if len(approaches.query(path.boundary, predicate="dwithin", distance=1.45)):
                    continue
                if any(p.distance(path) < 5 for p in walks):
                    continue
                candidates.append(path)
        if candidates:
            walks.append(max(candidates, key=lambda p: p.length))
            count += 1
    print(centre, count)
print("circuits", len(paths), "lengths", [round(p.length) for p in paths], "pavements", len(walks))

assert len(walks) == 38
output = Path(sys.argv[2]) if len(sys.argv) > 2 else Path("Assets/_Afterfall/Scripts/Domain/World/NorthbridgeLanes.cs")
with output.open("w") as out:
    print("""// Produced by tools/geography/coast/streets.py from the coast3 road network.
// Coordinates in centimetres. Each circuit closes implicitly.
namespace Afterfall.Domain.World
{
    internal static class NorthbridgeLanes
    {
        internal static readonly int[][] Circuits =
        {""", file=out)
    for path in paths:
        print("            new int[]\n            {", file=out)
        coords = [str(round(v * 100)) for point in path.coords[:-1] for v in point]
        for i in range(0, len(coords), 12):
            print("                " + ", ".join(coords[i:i+12]) + ",", file=out)
        print("            },", file=out)
    print("""        };

        internal static readonly (int X, int Z, int EndX, int EndZ)[] Pavements =
        {""", file=out)
    for walk in walks:
        print("            (" + ", ".join(str(round(v * 100)) for pt in walk.coords for v in pt) + "),", file=out)
    print("        };\n    }\n}", file=out)
