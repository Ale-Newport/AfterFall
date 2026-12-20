"""Compile coast3 signal groups, pedestrian refuges and local driving circuits from a production survey."""

import base64
import collections
import itertools
import json
import math
import struct
import sys
import zlib
from pathlib import Path

import networkx as nx
import numpy as np
import shapely
from scipy.spatial import cKDTree
from shapely import LineString, Point, STRtree, box
from shapely.affinity import rotate

data = json.loads(Path(sys.argv[1]).read_text())
network = nx.Graph()
roads = []
for x, z, u, v, w in data["paths"]:
    if 3 <= w <= 10:
        a, b = (x, z), (u, v)
        network.add_edge(a, b, width=w, origin=a)
        roads.append(LineString([a, b]).buffer(w / 2))
    elif w == -1 or w > 11:
        roads.append(LineString([(x, z), (u, v)]).buffer(max(3.2, w) / 2))

buildings = [
    rotate(box(x - w / 2, z - h / 2, x + w / 2, z + h / 2), -yaw) for x, z, w, h, yaw, *_ in data["buildings"]
]
obstacles = buildings + [
    Point(x, z).buffer(1 if what not in ("Books", "Grocer", "Repairs", "Cloth") else 3.2)
    for x, z, what in data["streets"]
]
obstacles += [Point(x, z).buffer(1.7) for _, _, x, z in data["stops"]]
obstacles += [rotate(box(x - 1, z - 2.45, x + 1, z + 2.45), -yaw) for x, z, yaw, _ in data["bays"]]
solid = STRtree(obstacles)
surface = STRtree(roads)
access = STRtree([LineString([(x, z), (u, v)]) for x, z, u, v, w in data["paths"] if w == 1.8])
centres = sorted(p for p in network if network.degree(p) >= 3)
central = (1360, 6970)
# A car must not be asked to queue on the preceding zebra. Close forks share a phase.
clusters = nx.Graph()
clusters.add_nodes_from(centres)
clusters.add_edges_from((centres[a], centres[b]) for a, b in cKDTree(centres).query_pairs(18))
groups = sorted(sorted(group) for group in nx.connected_components(clusters))
index = {p: i for i, group in enumerate(groups) for p in group}
original = [LineString([(x / 10, z / 10) for x, z in lane["points"]]) for lane in data["local"]]
legacy = {p for p in centres if any(lane.distance(Point(p)) < 5 for lane in original)}


def unit(a, b):
    length = math.dist(a, b)
    return ((b[0] - a[0]) / length, (b[1] - a[1]) / length)


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1]


def at(p, direction, along, side=0):
    x, z = direction
    return p[0] + x * along + z * side, p[1] + z * along - x * side


def close(tree, geometry, distance):
    return len(tree.query(geometry, predicate="dwithin", distance=distance)) > 0


# Collapse survey samples along each arm, retaining every bend.
links = {}
for p in network:
    if network.degree(p) == 2:
        continue
    for q in network[p]:
        line = [p, q]
        while network.degree(line[-1]) == 2:
            line.append(next(x for x in network[line[-1]] if x != line[-2]))
        links[p, q] = LineString(line)

# Choose the least deflected pair of broad arms for the first protected phase.
main = {}
for p in centres:

    def score(edge):
        a, b = edge
        widths = [network[p][q]["width"] for q in edge]
        return (dot(unit(p, a), unit(p, b)) - 0.08 * min(widths) + 0.04 * abs(widths[0] - widths[1]), edge)

    main[p] = set(min(itertools.combinations(sorted(network[p]), 2), key=score))

# Through lines join the straightest roads first. A short side road can end
# here, but the through lane continues at a T. Reserve existing downtown lanes.
original_tree = STRtree(original)
occupied = set()
routes, keys = [], []
served = set(legacy)
for a, b in network.edges:
    if close(original_tree, LineString([a, b]).interpolate(0.5, normalized=True), 3.2):
        occupied.update([(a, b), (b, a)])


# Extend in both directions. Avoid turning around on a crossing, and keep the
# return length short enough for regular service even in residential streets.
def extend(p, q, reserved, share):
    result = [p, q]
    distance = math.dist(p, q)
    cut = 0
    while True:
        if q in index:
            cut = distance
        if distance >= 100 and distance - cut > 22 or distance >= 235:
            break
        options = [
            b
            for b in network[q]
            if b not in reserved and b not in result and (share or (q, b) not in occupied)
        ]
        if not options:
            break

        def weight(b):
            turn = dot(unit(p, q), unit(q, b))
            width = network[q][b]["width"]
            return (turn + min(width, 8) * 0.06 - (1 if (q, b) in occupied else 0), b)

        b = max(options, key=weight)
        if dot(unit(p, q), unit(q, b)) < -0.65:
            break
        result.append(b)
        distance += math.dist(q, b)
        p, q = q, b
    return result


def distance_table(pts):
    return [0] + list(itertools.accumulate(math.dist(a, b) for a, b in zip(pts, pts[1:])))


def propose(p, share):
    options = []
    for a, b in itertools.combinations(sorted(network[p]), 2):
        if not share and ((p, a) in occupied or (p, b) in occupied):
            continue
        if dot(unit(p, a), unit(p, b)) > 0.7:
            continue
        left = extend(p, a, {b}, share)
        right = extend(p, b, set(left), share)
        line = left[:0:-1] + right
        distances = distance_table(line)
        # Truncate the two ends between junctions, ideally 20 m from a stop line.
        pivot = distances[len(left) - 1]
        lower, upper = 0, distances[-1]
        passed = [(d, n) for d, n in zip(distances, line) if n in index]
        for distance, n in passed:
            if distance < pivot and distance < lower + 14:
                lower = distance + 13
        for distance, n in reversed(passed):
            if distance > pivot and distance > upper - 14:
                upper = distance - 13
        if min(pivot - lower, upper - pivot) < 16:
            if not share or min(pivot, distances[-1] - pivot) < 15:
                continue
            lower, upper = 0, distances[-1]
        covered = {n for distance, n in passed if min(distance - lower, upper - distance) >= 14}
        if not covered - served:
            continue
        lower = max(lower, min(d for d, n in passed if n in covered) - 38)
        upper = min(upper, max(d for d, n in passed if n in covered) + 38)
        common = sum(math.dist(x, y) for x, y in zip(line, line[1:]) if (x, y) in occupied)
        score = (
            20 * len(covered - served) + min(upper - lower, 100) / 10 - dot(unit(p, a), unit(p, b)) - common
        )
        options.append((score, line, lower, upper, covered))
    if options:
        _, line, lo, hi, covered = max(options, key=lambda x: x[0])
        served.update(covered)
        keys.append(p)
        routes.append((line, lo, hi))
        for a, b in zip(line, line[1:]):
            occupied.update(((a, b), (b, a)))


for share in (False, True):
    for p in sorted(centres, key=lambda a: (-max(network[a][b]["width"] for b in network[a]), a)):
        if p not in served:
            propose(p, share)

# A hammerhead may have two stubs shorter than the wheelbase. Serve
# those as turning termini on the long arm, never as through streets.
termini = set(centres) - served
for p in sorted(termini):
    line = max((extend(p, q, set(), True) for q in network[p]), key=lambda lane: LineString(lane).length)
    length = LineString(line).length
    keys.append(p)
    routes.append((line, 0, min(length, 32)))


# Place one zebra with clear landings per signal group. Search both verges
# along real road segments. Avoid door approaches and kerb furniture.
def sample(line, s):
    return line.interpolate(s).coords[0]


def arm_point(p, q, s):
    path = links[p, q]
    s = min(s, path.length * 0.95)
    return sample(path, s), unit(sample(path, max(0, s - 1)), sample(path, min(path.length, s + 1)))


def refuges(p, q, s):
    mid, axis = arm_point(p, q, s)
    w = network[p][q]["width"]
    ends = []
    for side in (-1, 1):
        for delta in (0.94, 1.4, 2, 2.8, 3.6, 4.25, 4.9):
            pos = at(mid, axis, 0, side * (w / 2 + delta))
            if close(surface, Point(pos), 0.52):
                continue
            if close(access, Point(pos), 0.45):
                continue
            ends.append(pos)
            break
        else:
            return
    if not close(solid, LineString(ends), 0.64):
        return ends


def crossing(arms):
    for s in (7.5, 6, 9.5, 5, 11.5, 14, 17, 20, 25, 30, 35):
        for p, q in arms:
            if links[p, q].length < s + 1.8:
                continue
            ends = refuges(p, q, s)
            if ends:
                return p, q, s, ends


controls = []
for i, group in enumerate(groups):
    if central in group:
        continue
    arms = [
        (p, q)
        for p in group
        for q in network[p]
        if index.get(tuple(links[p, q].coords[-1])) != i or links[p, q].length > 32
    ]
    arms.sort(key=lambda pair: (-network.edges[pair]["width"], -links[pair].length, pair))
    zebra = crossing(arms)
    controls.append((i, arms, zebra))


# Closed local services use a right-hand offset, narrowing to single file
# in alleys, and round their ends. One through car per return circuit.
def curve(line, lower, upper):
    distances = distance_table(line)
    coords = [
        (p, q, d)
        for p, q, s, end in zip(line, line[1:], distances, distances[1:])
        if min(end, upper) > max(s, lower) + 0.001
        for d in [(max(s, lower) - s, min(end, upper) - s)]
    ]
    lanes = []
    for side in (1, -1):
        pieces = []
        for a, b, (s, end) in coords:
            axis = unit(a, b)
            width = network[a][b]["width"]
            # Parallel bays are possible on all streets at least eight metres wide.
            delta = side * (width / 2 - 3.8 if width >= 8 else max(0.18, (width - 3) * 0.37))
            if width in (6, 7) and not (440 < (a[0] + b[0]) / 2 < 2220 and 6180 < (a[1] + b[1]) / 2 < 7960):
                # The coast may park a car on the positive side of this segment, on any seed.
                delta = (0.18 * side) + (-1.28 if network[a][b]["origin"] == a else 1.28)
            pieces.append((at(a, axis, s, delta), at(a, axis, end, delta)))
        points = [pieces[0][0]]
        for (a, b), (c, e) in zip(pieces, pieces[1:]):
            turn = max(0, 1 - dot(unit(a, b), unit(c, e)))
            rad = min(3.2, math.dist(a, b) * 0.42, math.dist(c, e) * 0.42)
            start, finish = at(b, unit(b, a), rad), at(c, unit(c, e), rad)
            if turn < 0.008 and math.dist(b, c) < 0.24:
                points.append(b)
            else:
                for t in (0, 0.25, 0.5, 0.75, 1):
                    points.append(
                        tuple(
                            s * (1 - t) ** 2 + (u + v) * t * (1 - t) + f * t * t
                            for s, u, v, f in zip(start, b, c, finish)
                        )
                    )
        points.append(pieces[-1][-1])
        lanes.append(points if side == 1 else points[::-1])
    path = []
    for lane, other in (lanes, lanes[::-1]):
        path.extend(lane)
        pos, target = lane[-1], other[0]
        across, radius = unit(pos, target), math.dist(pos, target) / 2
        for n in range(1, 6):
            angle = n * math.pi / 6
            path.append(at(pos, across, radius * (1 - math.cos(angle)), radius * math.sin(angle)))
    keep = []
    for p in path:
        if not keep or math.dist(keep[-1], p) > 0.035:
            keep.append(p)
    return keep


# Each incoming lane intersects a stop bar. Project onto its own arclength
# including the eight earlier Northbridge circuits, which keep their slot IDs.
heads, zones = [], []
foundations = set()
for group, arms, zebra in controls:
    assert zebra, groups[group]
    walk_p, walk_q, along, ends = zebra
    first = len(heads)
    for p, q in arms:
        width = network[p][q]["width"]
        link = links[p, q]
        if link.length < 5 and network.degree(list(link.coords)[-1]) == 1:
            continue
        dist = along if (p, q) == (walk_p, walk_q) else max(4.5, width * 0.7)
        stop = min(link.length * 0.84, dist + 4.65)
        pos, axis = arm_point(p, q, stop)
        # Position the pole at the verge facing arrivals. Search along the
        # arm for a clear foundation. Stop and lens share the approach axis.
        pole = None
        for off in (2, 1, 0, 3, 4, -1, -2, -3, -5, -7, -9, -11, -13, -16):
            mid, direction = arm_point(p, q, max(2, stop - off))
            for side, extra in itertools.product((1, -1), (0.75, 1.25, 1.85, 2.45, 3.25)):
                trial = at(mid, direction, 0, -side * (width / 2 + extra))
                if not (
                    any(
                        (round(trial[0]) + u, round(trial[1]) + v) in foundations
                        for u, v in itertools.product(range(-1, 2), repeat=2)
                    )
                    or close(solid, Point(trial), 0.26)
                    or close(surface, Point(trial), 0.26)
                    or close(access, Point(trial), 0.4)
                    or LineString(ends).distance(Point(trial)) < 0.55
                ):
                    pole = trial
                    foundations.add((round(pole[0]), round(pole[1])))
                    break
            if pole:
                break
        heads.append((group, pos, axis, pole, width, int(q not in main[p])))
    zones.append((group, ends, first, len(heads) - first))

gates = STRtree([Point(h[1]) for h in heads])


def stops(points):
    closed = points + [points[0]]
    candidates = []
    accumulated = 0
    for a, b in zip(closed, closed[1:]):
        if a == b:
            continue
        length = math.dist(a, b)
        heading = unit(a, b)
        for k in gates.query(LineString([a, b]), predicate="dwithin", distance=4.4):
            group, pos, axis, pole, width, secondary = heads[k]
            alignment = dot(heading, axis)
            if alignment > -0.57:
                continue
            along = dot((pos[0] - a[0], pos[1] - a[1]), axis) / alignment
            if 0 <= along < length and math.dist(pos, at(a, heading, along)) < width * 0.5 + 0.35:
                candidates.append((accumulated + along, int(k)))
        accumulated += length
    result = []
    for distance, k in sorted(candidates):
        if not result or distance - result[-1][0] > 4:
            result.append((distance, k))
    return result


paths = [curve(*route) for route in routes]
bars = [stops(list(lane.coords)) for lane in original] + [stops(path) for path in paths]


# Drop only services that duplicate *both* all nodes and all controlled
# approaches. Every original junction must still have traffic within 4.6 m.
def coverage(i):
    route = LineString(paths[i] + [paths[i][0]])
    return {("control", heads[k][0]) for s, k in bars[i + 8]} | {
        ("site", j) for j in ctree.query(route, predicate="dwithin", distance=4.6)
    }


ctree = STRtree([Point(p) for p in centres])
sets = [coverage(i) for i in range(len(paths))]
counts = collections.Counter(("control", heads[k][0]) for b in bars[:8] for s, k in b)
counts.update(("site", j) for lane in original for j in ctree.query(lane, predicate="dwithin", distance=4.6))
for cover in sets:
    counts.update(cover)
keep = set(range(len(paths)))
for i in reversed(range(len(paths))):
    if all(counts[s] > 1 for s in sets[i]):
        keep.remove(i)
        counts.subtract(sets[i])

assert all(counts["site", i] for i in range(len(centres)))
keys = [k for i, k in enumerate(keys) if i in keep]
paths = [p for i, p in enumerate(paths) if i in keep]
bars = bars[:8] + [b for i, b in enumerate(bars[8:]) if i in keep]

# Reserve narrow passages before either vehicle enters. A vehicle holds
# the single track until both ends of its body clear the conflicting path.
lines = [LineString(path + [path[0]]) for path in paths]
tree = STRtree(lines)
zebras = [LineString(ends) for _, ends, _, _ in zones]
crossings = STRtree(zebras)
reservations, starts = [], []
for i, line in enumerate(lines):
    marks = []
    step = line.length / math.ceil(line.length / 0.52)
    samples = np.arange(math.ceil(line.length / 0.52)) * step
    points = shapely.line_interpolate_point(line, samples)
    free = np.ones(len(points), dtype=bool)
    occupied_by = {}
    for j in sorted(tree.query(line, predicate="dwithin", distance=5.6)):
        if j == i:
            continue
        overlap = shapely.distance(points, lines[j]) < 5.6
        if not overlap.any():
            continue
        free &= ~overlap
        occupied_by[j] = overlap
    # Queue on the approach, never halfway across the pedestrian path.
    clear = np.ones(len(points), dtype=bool)
    for k in crossings.query(line, predicate="dwithin", distance=4.2):
        clear &= shapely.distance(points, zebras[k]) > 4.2
    if np.any(clear & free):
        approach = clear.copy()
        for stop, _ in bars[8 + i]:
            approach &= (samples - stop) % line.length > 14
        if not (free & approach).any():
            approach = clear
        for j, mask in occupied_by.items():
            for start in np.flatnonzero(mask & ~np.roll(mask, 1)):
                while not approach[start]:
                    start = (start - 1) % len(samples)
                    mask[start] = True
            free &= ~mask
    # Acquire every conflicting stretch at once, including triangular
    # merges. A car already inside must not wait on another reservation.
    overlap = ~free
    first = np.flatnonzero(overlap & ~np.roll(overlap, 1))
    last = np.flatnonzero(~overlap & np.roll(overlap, 1))
    for start in first:
        span = min((end - start) % len(samples) for end in last)
        indices = np.arange(start, start + span) % len(samples)
        for j, mask in occupied_by.items():
            if mask[indices].any():
                marks.append((int(j), samples[start] - step * 0.5, span * step))
    assert free.any()
    preferred = bars[8 + i][0][0] - 4.5
    # Spawn in a free section away from the zebra and the middle of a junction.
    waiting = free & clear
    for stop, _ in bars[8 + i]:
        waiting &= (samples - stop) % line.length > 16
    if not waiting.any():
        waiting = free & clear if (free & clear).any() else free
    starts.append(min(samples[waiting], key=lambda x: abs(x - preferred)))
    reservations.append(marks)
print(
    "kept",
    len(lines),
    "reserved sections",
    sum(map(len, reservations)),
    "near original",
    sum(close(original_tree, lane, 4) for lane in lines),
)

# End-to-end coverage checks precede serialization. The legacy junction is
# kept in the original code so its four survivor keys and saved targets survive.
assert len(set(keys)) == len(keys)
assert all(h[3] for h in heads)
assert all(bars)
assert {heads[k][0] for marks in bars for s, k in marks} == {i for i, *_ in controls}
footprints = STRtree(buildings)
parking = STRtree(obstacles[-len(data["bays"]) :])
for path in paths:
    lane = LineString(path + [path[0]])
    assert not close(footprints, lane, 1.55)
    assert not close(parking, lane, 1.25)
print(
    len(centres),
    "junctions,",
    len(groups),
    "groups,",
    len(heads),
    "additional heads,",
    len(paths),
    "local cars,",
    len(termini.intersection(keys)),
    "termini,",
    sum(map(len, bars)),
    "stops",
)

# Store centimetres. The game reads the immutable packet once, independent
# of the player's save. No GIS libraries or file access are needed in play.
raw = bytearray()


def integer(*values):
    raw.extend(struct.pack("<" + "i" * len(values), *values))


def point(pos):
    integer(*(round(x * 100) for x in pos))


integer(len(zones), len(heads), len(paths))
for group, ends, first, count in zones:
    integer(len(groups[group]))
    for p in groups[group]:
        point(p)
    for p in ends:
        point(p)
    integer(count)
    for _, pos, axis, pole, width, phase in heads[first : first + count]:
        point(pos)
        point(pole)
        integer(round(math.degrees(math.atan2(*axis)) * 100), width, phase)
for r, marks in enumerate(bars):
    if r >= len(original):
        i = r - len(original)
        point(keys[i])
        integer(round(starts[i] * 100), len(reservations[i]))
        for other, start, span in reservations[i]:
            integer(other, round(start * 100), round(span * 100))
        integer(len(paths[i]))
        for p in paths[i]:
            point(p)
    integer(len(marks))
    for distance, k in marks:
        integer(round(distance * 100), k)
blob = base64.b64encode(zlib.compress(raw, 9)[2:-4]).decode()
output = Path(sys.argv[2])
output.write_text(
    """// Generated by tools/geography/coast/junctions.py from the coast3 production survey.
namespace Afterfall.Domain.World
{
    internal static class CoastSignals
    {
        internal static readonly string[] Data =
        {
"""
    + "".join(f'            "{blob[i : i + 1024]}",\n' for i in range(0, len(blob), 1024))
    + """        };
    }
}
"""
)
