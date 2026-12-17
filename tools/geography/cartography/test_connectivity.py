"""Small fixtures for the two road projections, independent of the full map."""
from contextlib import chdir
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
import unittest

import numpy as np
import shapely as shp

from connectivity import components
from review import additions


class RoadComponents(unittest.TestCase):
    def test_crossings_tolerance_width_and_record_order(self):
        lines = np.array([shp.LineString(pair) for pair in (
            [(0, 0), (5, 0)], [(4, -2), (4, 1)], [(5.015, 0), (8, 0)],
            [(9, 0), (11, 0)], [(12.25, 0), (15, 0)], [(0, 70), (40, 70)])])
        widths = np.ones(len(lines))
        start = shp.Point(0, 0)
        _, _, reached = components(lines, widths, start)
        self.assertEqual(reached.tolist(), [
            [True, True, True, False, False, False],
            [True, True, True, True, False, False],
        ])
        _, _, reverse = components(lines[::-1], widths[::-1], start)
        np.testing.assert_array_equal(reverse[:, ::-1], reached)

    def test_route_comparison_keeps_duplicates_and_ignores_order(self):
        def route(start):
            return struct.pack('<ifi4f', 3, 2.0, 2, start, 1, start, 4)
        with TemporaryDirectory() as directory, chdir(directory):
            old = Path('old')
            old.mkdir()
            for folder in [old, Path('.')]:
                (folder/'export.json').write_text('{"seed":20261107}')
                for i in range(128):
                    (folder/f'streets{i:03}').touch()
            (old/'network').write_bytes(route(1) + route(2) + route(1))
            Path('network').write_bytes(route(2) + route(1))
            with self.assertRaisesRegex(ValueError, 'removed'):
                additions(old)
            Path('streets127').write_bytes(route(1) + route(5))
            self.assertEqual(additions(old), [[80, 40, 256, [[80, 16], [80, 64]], 3.0]])
            Path('export.json').write_text('{"seed":737}')
            with self.assertRaisesRegex(ValueError, 'seed'):
                additions(old)

    def test_spawn_uses_nearest_line_even_in_smaller_component(self):
        lines = np.array([shp.LineString([(x, 0), (x+1, 0)]) for x in (0, 1, 2, 50)])
        _, _, reached = components(lines, np.ones(4), shp.Point(50.5, 1))
        self.assertEqual(reached.tolist(), [[False, False, False, True]] * 2)


if __name__ == '__main__':
    unittest.main()
