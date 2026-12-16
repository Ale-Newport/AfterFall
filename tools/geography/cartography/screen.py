"""Independent 2D conflict screen of the raw Carto export. Run inside its scratch directory.

Every hit needs a 3D check against terrain, grade and collision geometry. Never discard a
placement or mutate a save on the basis of a projected crossing.
"""
from pathlib import Path
import csv
import json
import struct
import sys

import numpy as np
import shapely as shp


def network():
    for path in [Path('network'), *sorted(Path('.').glob('streets???'))]:
        data = path.read_bytes()
        cursor = 0
        while cursor < len(data):
            kind, width, n = struct.unpack_from('<ifi', data, cursor)
            cursor += 12
            points = np.frombuffer(data, dtype='<f4', offset=cursor, count=2*n).reshape(n, 2)
            cursor += 8*n
            if n >= 2:
                yield kind, width / 2, shp.LineString(points)
    for lake in json.loads(Path('lakes.json').read_text()):
        yield 0, lake['r'], shp.Point(lake['x'], lake['y'])


def envelopes(rows, inset):
    # Same +yaw in the north-down display frame as the radial axes of the viewer.
    x, y, width, depth, yaw = rows[:, :5].astype(float).T
    a = np.radians(yaw)
    u = np.maximum(.05, width * .5 - inset)[:, None] * [-1, 1, 1, -1]
    v = np.maximum(.05, depth * .5 - inset)[:, None] * [-1, -1, 1, 1]
    co, si = np.cos(a)[:, None], np.sin(a)[:, None]
    return shp.polygons(np.stack((x[:, None] + co*u - si*v, y[:, None] + si*u + co*v), axis=-1))


def screen():
    files = sorted(Path('.').glob('houses???'))
    if len(files) != 128 or len(list(Path('.').glob('streets???'))) != 128:
        raise ValueError('Export is incomplete')
    rows = np.concatenate([np.fromfile(f, dtype='<f4').reshape(-1, 7) for f in files])
    rows = rows[rows.view('<i4')[:, 5] < 17]
    expected = json.loads(Path('export.json').read_text())['buildings'] if Path('export.json').exists() else 852903
    if len(rows) != expected:
        raise ValueError('Unexpected placement count')
    names = json.loads(Path('kinds.json').read_text())
    kinds = rows.view('<i4')[:, 5]
    indexed = shp.STRtree(envelopes(rows, 0 if "--full" in sys.argv else .30))
    flags = np.zeros((len(rows), 6), dtype=bool)
    pairs = 0
    with Path('overlaps.csv').open('w', newline='') as output:
        writer = csv.writer(output)
        writer.writerow(['a', 'east_a', 'north_a', 'b', 'east_b', 'north_b', 'inset_contact_m2'])
        for i in range(0, len(rows), 25000):
            a, b = indexed.query(indexed.geometries[i:i+25000], predicate='intersects')
            keep = a + i < b
            pairs += int(keep.sum())
            first, second = a[keep]+i, b[keep]
            flags[first, 0] = flags[second, 0] = True
            contacts = shp.intersection(indexed.geometries[first], indexed.geometries[second])
            for one, two, area in zip(first, second, shp.area(contacts)):
                writer.writerow([names[kinds[one]], f'{rows[one,0]:.2f}', f'{65536-rows[one,1]:.2f}',
                                 names[kinds[two]], f'{rows[two,0]:.2f}', f'{65536-rows[two,1]:.2f}', f'{area:.3f}'])
    print('Envelope pairs', pairs, flush=True)
    if '--pairs-only' in sys.argv:
        return

    routes = list(network())
    for i in range(0, len(routes), 4000):
        group, radius, shapes = zip(*routes[i:i+4000])
        radius = np.array(radius)
        a, b = indexed.query(shapes, predicate='dwithin', distance=radius)
        k = np.array(group)[a]
        flags[b, np.choose(k, [1, 2, 2, 3, 3, 4])] = True
        streets = [shape for key, shape in zip(group, shapes) if key in (1, 2, 3, 4)]
        if streets:
            _, nearby = indexed.query(streets, predicate='dwithin', distance=50)
            flags[nearby, 5] = True
    flags[:, 5] = ~flags[:, 5]
    columns = ['envelope', 'river_or_lake', 'unpaved', 'paved', 'rail', 'over_50m_to_line']
    counts = dict(zip(columns, map(int, flags.sum(axis=0))))
    counts['envelope_pairs'] = pairs
    counts['placements'] = len(rows)
    print(json.dumps(counts), flush=True)
    Path('screen.json').write_text(json.dumps(counts, indent=2)+'\n')
    with Path('screen.csv').open('w', newline='') as output:
        writer = csv.writer(output)
        writer.writerow(['kind', 'east_m', 'north_m', *columns])
        for index in np.where(np.any(flags, axis=1))[0]:
            writer.writerow([names[kinds[index]], f'{rows[index,0]:.2f}',
                             f'{65536-rows[index,1]:.2f}', *map(int, flags[index])])


if __name__ == '__main__':
    screen()
