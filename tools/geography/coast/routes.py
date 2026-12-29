"""Rebuild the service diagrams from the frozen production coast packet."""
import base64
import gzip
import io
import math
from pathlib import Path
import re
import struct
import sys

prefix = "Hillside" if "--hillside" in sys.argv else "Northbridge" if "--northbridge" in sys.argv else "Coast"

import networkx as nx
import numpy as np

world = Path("Assets/_Afterfall/Scripts/Domain/World")
data = re.findall('"([A-Za-z0-9+/=]+)"', (world / (prefix + "Geography.cs")).read_text())
packet = io.BytesIO(gzip.decompress(base64.b64decode("".join(data))))


def read(fmt):
    return struct.unpack("<" + fmt, packet.read(struct.calcsize("<" + fmt)))


def records():
    return range(read("i")[0])


def label():
    return packet.read(read("B")[0]).decode()


lakes = [read("4f") for i in records()]
places = [(label(), *read("ff")) for i in records()]
stops = [(label(), label(), *read("4f")) for i in records()]
distances = [read(f"{len(stops)}i") for s in stops]
edges = [read("B4f") for i in records()]
lots = [read("B4fBB3f") for i in records()]
samples = np.frombuffer(packet.read(), "<u2").reshape(1281, 1281)

# Shortest paved paths on the minimum spanning tree of station distances.
# A signed, one-based edge index preserves the actual direction of traversal.
lines = []
for mode in ["Bus", "Rail"]:
    graph = nx.Graph()
    for k, (w, x, z, u, v) in enumerate(edges, 1):
        usable = (w == 2) if mode == "Rail" else (4 <= w <= 10)
        if usable:
            graph.add_edge((x, z), (u, v), length=math.hypot(x - u, z - v), key=k)
    nodes = sorted(graph)
    locations = {}
    for i, stop in enumerate(stops):
        if stop[0] == mode:
            p = stop[2:4] if mode == "Rail" else stop[4:]
            locations[i] = min(nodes, key=lambda n: math.dist(n, p))
    links = nx.Graph()
    for i in locations:
        for j in locations:
            if i < j:
                links.add_edge(i, j, weight=distances[i][j])
    for i, j in nx.minimum_spanning_tree(links).edges():
        path = nx.shortest_path(graph, locations[i], locations[j], weight="length")
        refs = []
        for a, b in zip(path, path[1:]):
            k = graph[a][b]["key"]
            refs.append(k if edges[k - 1][1:3] == a else -k)
        lines.append((i, j, path, refs))

# A bus drives in its lane, waits at the lights and turns round at each end (BusRun.cs), which the spacing below knows nothing
# of. These departures were tried with the plan of the game itself: the lights delay each line least, and no two buses are
# ever in one place (BusTests). Change a road, a stop or a light and they have to be found again.
departures = {
    "Coast": {
        (0, 12): 0, (0, 1): 47, (1, 13): 94, (2, 7): 141, (2, 3): 188, (2, 12): 423,
        (3, 8): 282, (3, 11): 521, (3, 10): 520, (4, 14): 423, (4, 11): 670, (5, 11): 37,
        (6, 9): 564, (9, 11): 611,
    },
    "Northbridge": {
        (0, 12): 0, (0, 1): 47, (1, 13): 94, (2, 7): 141, (2, 3): 188, (2, 12): 423,
        (3, 8): 282, (3, 11): 521, (3, 10): 520, (4, 14): 423, (4, 11): 670, (5, 11): 37,
        (6, 9): 564, (9, 11): 611, (12, 25): 658, (24, 26): 225, (24, 25): 32,
    },
    "Hillside": {
        (0, 12): 3, (0, 1): 62, (1, 13): 44, (2, 7): 96, (2, 3): 162, (2, 12): 410,
        (3, 8): 253, (3, 11): 738, (3, 10): 462, (4, 14): 411, (4, 11): 652, (5, 11): 41,
        (6, 9): 645, (7, 24): 576, (9, 11): 1296, (24, 25): 181, (24, 26): 34,
    },
}[prefix]

# Spread departures where several services use the same stretch of road.
# Each round trip divides 48 real minutes. Sample both directions and layovers.
fleet = []
output = []
for i, j, path, refs in lines:
    rail = stops[i][0] == "Rail"
    dist = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    seconds = min([120, 240, 480], key=lambda t: abs(dist[-1] / (t - 12) - (14 if rail else 7)))
    clock = np.arange(0, 2880, .5)
    step = np.clip(clock % seconds - 8, 0, seconds - 8)
    # Four seconds of constant acceleration and braking.
    pos = np.where(step < 4, step**2 / 8, step - 2)
    pos = np.where(step > seconds - 12, seconds - 12 - (seconds - 8 - step)**2 / 8, pos)
    pos = np.where(clock % (2 * seconds) >= seconds, seconds - 12 - pos, pos)
    track = np.array([np.interp(pos * dist[-1] / (seconds - 12), dist, axis) for axis in zip(*path)])
    for candidate in range(0, 2 * seconds, 2):
        phase = (candidate + len(fleet) * 47) % (2 * seconds)
        trial = np.roll(track, -2 * phase, axis=1)
        if all(((other - trial)**2).sum(axis=0).min() > (22 if rail else 14)**2 for other in fleet):
            break
    else:
        raise ValueError(f"no free slot for {i}–{j}")
    fleet.append(trial)
    phase = departures.get((i, j), phase)
    output.append(f"            road({i}, {j}, {seconds}, {phase}, new[]\n            {{")
    for k in range(0, len(refs), 16):
        output.append("                " + ", ".join(map(str, refs[k:k+16])) + ",")
    output.append("            });")
    print(stops[i][1], stops[j][1], round(dist[-1]), seconds, phase)
(world / (prefix + "Lines.cs")).write_text("""// © OpenStreetMap contributors. Adapted database under ODbL 1.0.
// Generated by tools/geography/coast/routes.py. See docs/ASSET_LICENSES.md.
namespace Afterfall.Domain.World
{
    public sealed partial class BasinWorld
    {
        private static void CoastalLines(System.Action<int, int, int, int, int[]> road)
        {
""".replace("CoastalLines", prefix + "Lines" if prefix != "Coast" else "CoastalLines") + "\n".join(output) + """
        }
    }
}
""")
