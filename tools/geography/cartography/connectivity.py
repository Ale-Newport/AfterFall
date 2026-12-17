"""Check proximity to the spawn road component in a raw Carto export.

Roads are undirected 2D polylines. The two projections deliberately ignore
height, barriers and traffic rules. Neither graph certifies a gameplay route.
"""
import csv
import json
from pathlib import Path

from networkx.utils import UnionFind
import numpy as np
import shapely as shp

from screen import envelopes, network


def components(lines, radii, origin):
    """Group road records by centreline contacts and overlapping walkable strips."""
    tree = shp.STRtree(lines)
    start = int(tree.nearest(origin))
    centre = UnionFind(range(len(lines)))
    strip = UnionFind(range(len(lines)))
    widest = radii.max()
    for offset in range(0, len(lines), 4000):
        block = slice(offset, offset + 4000)
        a, b = tree.query(lines[block], predicate='dwithin', distance=radii[block] + widest)
        a += offset
        keep = a < b
        a, b = a[keep], b[keep]
        gap = shp.distance(lines[a], lines[b])
        # Allow 2 cm for float coordinates. For the strip projection, inset
        # each edge by half the 76 cm use-area width of the furniture tests.
        for graph, matches in ((centre, gap <= .02), (strip, gap <= radii[a] + radii[b] - .76)):
            for first, second in zip(a[matches].tolist(), b[matches].tolist()):
                graph.union(first, second)
    labels = np.array([[graph[i] for i in range(len(lines))] for graph in (centre, strip)])
    return tree, labels, labels == labels[:, start, None]


def check():
    meta = json.loads(Path('export.json').read_text())
    files = [Path(f'houses{i:03}') for i in range(128)]
    if (meta['sectors'] != 128 * 128 or not all(f.exists() for f in files)
            or not all(Path(f'streets{i:03}').exists() for i in range(128))):
        raise ValueError('Expected a complete 128 by 128 export')
    labels = json.loads(Path('labels.json').read_text())
    spawn, = [p for p in labels if p['kind'] == 'spawn']
    routes = [(r, line) for kind, r, line in network() if kind in (1, 2, 3, 4)]
    radii, lines = map(np.asarray, zip(*routes))
    if not np.all(np.isfinite(radii) & (radii >= .38)):
        raise ValueError('Invalid or too narrow a route for the strip projection')
    tree, groups, reached = components(lines, radii, shp.Point(spawn['x'], spawn['y']))
    with Path('detached.csv').open('w', newline='') as stream:
        writer = csv.writer(stream)
        writer.writerow(['route', 'east_m', 'north_m', 'width_m', 'length_m', 'centre_group',
                         'strip_group', 'off_centre', 'off_strip', 'points'])
        for i in np.flatnonzero(~reached.all(axis=0)):
            x, y = lines[i].coords[0]
            points = [[round(px * 16), round(py * 16)] for px, py in lines[i].coords]
            writer.writerow([i, round(x, 2), round(65536-y, 2), round(2*radii[i], 2),
                             round(lines[i].length, 2), *groups[:, i], *map(int, ~reached[:, i]),
                             json.dumps(points, separators=(',', ':'))])

    counts = np.zeros(2, dtype=int)
    total = 0
    with Path('approaches.csv').open('w', newline='') as stream:
        writer = csv.writer(stream)
        writer.writerow(['east_m', 'north_m', 'far_from_centre_group', 'far_from_strip_group'])
        for path in files:
            row = np.fromfile(path, dtype='<f4').reshape(-1, 7)
            row = row[row.view('<i4')[:, 5] < 17]
            if not len(row):
                continue
            total += len(row)
            buildings, roads = tree.query(envelopes(row, 0), predicate='dwithin', distance=50)
            flags = np.ones((2, len(row)), dtype=bool)
            for i, connected in enumerate(reached):
                flags[i, buildings[connected[roads]]] = False
            counts += flags.sum(axis=1)
            for b in np.flatnonzero(flags.any(axis=0)):
                writer.writerow([round(float(row[b, 0]), 2), round(65536-float(row[b, 1]), 2),
                                 *map(int, flags[:, b])])
    if total != meta['buildings']:
        raise ValueError('Building count disagrees with the export')
    result = dict(meta, routes=len(lines))
    for i, kind in enumerate(('centre', 'strip')):
        result[kind] = dict(groups=len(np.unique(groups[i])), in_spawn_group=int(reached[i].sum()),
                            buildings_beyond_50m=int(counts[i]))
    Path('connectivity.json').write_text(json.dumps(result, indent=2) + '\n')
    print(json.dumps(result))


if __name__ == '__main__':
    check()
