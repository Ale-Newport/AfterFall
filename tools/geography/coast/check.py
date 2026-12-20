"""Independent plan-view checks using ArtPreview's production coordinates in metres."""

import base64
import collections
import json
import math
import sys

import networkx as nx
from shapely import LineString, Point, STRtree, box
from shapely.affinity import rotate

with open(sys.argv[1]) as stream:
    data = json.load(stream)
issues = []
footprints = []
roads, rail, access, air = [], [], [], []
ground, track = nx.Graph(), nx.Graph()
for x, z, u, v, width in data["paths"]:
    a, b = (x, z), (u, v)
    line = LineString([a, b])
    if width == 1.8:
        access.append(line)
    elif width == -1:
        rail.append((line, 3.2))
        track.add_edge(a, b)
    elif width == 11:  # quays
        continue
    elif width >= 12:
        air.append((line, width))
    else:
        roads.append((line, width))
        ground.add_edge(a, b)
surfaces = STRtree([line.buffer(w / 2) for line, w in roads + rail + air])
for x, z, w, d, yaw, *_ in data["buildings"]:
    b = rotate(box(x - w / 2, z - d / 2, x + w / 2, z + d / 2), -yaw)
    if len(surfaces.query(b, predicate="intersects")):
        issues.append(["on traffic surface", x, z])
    footprints.append(b)
tree = STRtree(footprints)
for i, b in enumerate(footprints):
    for j in tree.query(b, predicate="intersects"):
        if j > i:
            issues.append(["overlap", i, int(j)])


def connections(lines, label):
    components = sorted((len(c) for c in nx.connected_components(lines)), reverse=True)
    if len(components) != 1:
        issues.append([label, components])
    return components


street = STRtree([line for line, _ in roads])
doors = STRtree([Point(line.coords[0]) for line in access])
for i, b in enumerate(footprints):
    if len(doors.query(b, predicate="dwithin", distance=0.01)) == 0:
        issues.append(["front missing", i])
for i, line in enumerate(access):
    for j in tree.query(line, predicate="intersects"):
        if line.intersection(footprints[j]).length > 0.01:
            issues.append(["obstructed", i, int(j)])
    end = Point(line.coords[-1])
    # Ferry pier approaches start at an interchange and end at the deck.
    if abs(line.length - 3) < 0.002 and any(
        s[0] == "Ferry" and math.dist(s[2:4], line.coords[0]) < 0.01
        for s in data["stops"]
    ):
        continue
    if len(street.query(end, predicate="dwithin", distance=0.01)) == 0:
        issues.append(["access missing", i])
# Test the base of the street prop, not the outer edge of a tree canopy.
if data.get("streets"):
    walks = STRtree([line.buffer(.9) for line in access])
    radius = {"Bench": .86, "Planter": .94, "Telephone": .71, "Bin": .42,
              "Books": 3.1, "Repairs": 3.1, "Grocer": 3.1, "Cloth": 3.1}
    for x, z, kind in data["streets"] + data["neighbours"]:
        p = Point(x, z)
        for index, label in ((tree, "building"), (surfaces, "traffic"), (walks, "approach")):
            if len(index.query(p, predicate="dwithin", distance=radius.get(kind, .26))):
                issues.append(["street placement on " + label, kind, x, z])
    for sx, sz, x, z, u, v in data.get("playback", {}).get("crossings", []):
        path = LineString([(x, z), (u, v)])
        if len(tree.query(path, predicate="dwithin", distance=.5)):
            issues.append(["crossing obstructed", sx, sz])
        for end in (Point(x, z), Point(u, v)):
            for index in (surfaces, walks):
                if len(index.query(end, predicate="dwithin", distance=.35)):
                    issues.append(["unsafe waiting position", sx, sz])
    for x, z, u, v in data.get("walks", []):
        path = LineString([(x, z), (u, v)])
        if len(walks.query(path.boundary, predicate="dwithin", distance=.45)):
            issues.append(["pavement stop on approach", x, z])
        for index, label in ((tree, "building"), (surfaces, "traffic")):
            if len(index.query(path, predicate="dwithin", distance=.45)):
                issues.append(["pavement route on " + label, x, z])
    for x, z, key in data["neighbours"]:
        if not key.startswith("survivor:market:"):
            continue
        # Check the full swept aisle, including both turning points at the counter.
        lane = LineString([(x, z), (x + 4.8, z)]).buffer(.45)
        for index, label in ((tree, "building"), (surfaces, "traffic"), (walks, "approach")):
            if len(index.query(lane, predicate="intersects")):
                issues.append(["market aisle on " + label, key])
        _, _, a, b = key.split(":")
        for u, v, kind in data["streets"]:
            if (u, v) == (int(a), int(b)):
                # The supports project 0.39 m into the aisle on the open side.
                if lane.distance(Point(u, v)) < .4:
                    issues.append(["market aisle on counter", key])
            elif lane.distance(Point(u, v)) < radius.get(kind, .26):
                issues.append(["market aisle on street furniture", key, kind])
regions = data.get("districts")
if regions:
    # All public junctions must occur once, including grouped forks. The centre
    # is covered by the original four pedestrian and vehicle records.
    def cm(point):
        return tuple(round(x * 100) for x in point)
    controlled = [cm(p) for area in regions["areas"] for p in area["nodes"]] + [cm((1360, 6970))]
    expected = [cm(p) for p in ground if ground.degree(p) >= 3]
    if sorted(controlled) != sorted(expected):
        issues.append(["junction coverage", len(controlled), len(expected)])
    samples = len(data["playback"]["frames"])
    for area in regions["areas"]:
        x, z, u, v = area["a"]
        foot = LineString([(x, z), (u, v)])
        if len(tree.query(foot, predicate="dwithin", distance=.45)):
            issues.append(["crosswalk intersects a building", x, z])
        for end in (Point(x, z), Point(u, v)):
            if len(surfaces.query(end, predicate="dwithin", distance=.4)):
                issues.append(["crossing refuge on road", x, z])
        for px, pz, phase, *_ in area["heads"]:
            if phase not in (0, 1) or any(len(layer.query(Point(px, pz), predicate="dwithin", distance=.22))
                                           for layer in (tree, surfaces)):
                issues.append(["signal foundation", px, pz])
        progress = base64.b64decode(area["samples"], validate=True)
        if len(progress) != samples or max(progress) != 255:
            issues.append(["pedestrian failed to reach the opposite kerb", x, z])
    for car in regions["vehicles"]:
        if len(base64.b64decode(car["samples"], validate=True)) != 5 * samples:
            issues.append(["incomplete commuter track", car["x"], car["z"]])
towns = data["places"][:15] + data["places"][18:]
counts = collections.Counter(
    min(towns, key=lambda p: math.dist(p[1:], b[:2]))[0] for b in data["buildings"]
)
results = dict(
    roadComponents=connections(ground, "roads"),
    railComponents=connections(track, "rail"),
    roadSegments=len(roads),
    junctions=sum(ground.degree(p) >= 3 for p in ground),
    controllers=len(regions["areas"]) + 1 if regions else 0,
    roadKm=round(sum(line.length for line, _ in roads) / 1000, 2),
    railKm=round(sum(line.length for line, _ in rail) / 1000, 2),
    accesses=len(access),
    kerb=collections.Counter(k for _, _, k in data.get("streets", [])),
    nearestTown=counts,
    issues=len(issues),
    examples=issues[:12],
)
print(json.dumps(results, indent=2))
sys.exit(1 if issues else 0)
