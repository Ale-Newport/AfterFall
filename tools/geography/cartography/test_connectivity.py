"""Small fixtures for the two road projections, independent of the full map."""
import unittest

import numpy as np
import shapely as shp

from connectivity import components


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

    def test_spawn_uses_nearest_line_even_in_smaller_component(self):
        lines = np.array([shp.LineString([(x, 0), (x+1, 0)]) for x in (0, 1, 2, 50)])
        _, _, reached = components(lines, np.ones(4), shp.Point(50.5, 1))
        self.assertEqual(reached.tolist(), [[False, False, False, True]] * 2)


if __name__ == '__main__':
    unittest.main()
