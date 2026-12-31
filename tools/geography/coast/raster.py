"""Binary masks on Kessel Coast's 8 m grid. Keep the existing packets reproducible."""

import math
from collections import defaultdict

import numpy as np


def _span(mask, y, left, right):
    if 0 <= y < mask.shape[0] and right >= 0:
        mask[y, max(0, left) : right + 1] = 1


def polygon(mask, ring):
    """Fill integer scanlines in pairs, including horizontal boundaries and sharp tips."""
    rows = defaultdict(list)
    tips = {}
    bottom = max(p[1] for p in ring)
    a, b = ring[-1]
    for x, y in ring:
        if y == b:
            _span(mask, y, min(a, x), max(a, x))
        else:
            lo, hi = sorted((b, y))
            slope = np.float32((x - a) / (y - b))
            for row in range(lo, hi + 1):
                hit = float(a + slope * (row - b))
                if row == hi and row != bottom:
                    # An edge ends here. Draw the boundary without reversing parity.
                    rows[row].extend((hit, hit))
                else:
                    if row in (lo, hi) and slope:
                        step = float(slope) if row == lo else -float(slope)
                        key = (row, round(hit), row == lo)
                        previous = tips.get(key, 0)
                        tips.setdefault(key, step)
                        if step * previous > 0:
                            # Close the tip only to the nearest pixel of the next row.
                            reach = min(abs(step), abs(previous))
                            if reach > 1:
                                sign = 1 if step > 0 else -1
                                hit = math.floor(hit + sign * reach + 0.5) - sign
                    rows[row].append(hit)
        a, b = x, y
    for row, values in rows.items():
        values.sort()
        for start, end in zip(values[::2], values[1::2]):
            first, last = math.floor(start + 0.5), math.ceil(end - 0.5)
            _span(mask, row, min(first, last), max(first, last))


def stroke(mask, segment, width):
    """Grade a road or approach with square ends. Even widths favor the positive axes."""
    (x, y), (a, b) = segment
    dx, dy = a - x, b - y
    length = math.hypot(dx, dy)
    if not length:
        _span(mask, y, x, x)
        return

    def offset(distance):
        scale = distance / length
        return tuple(
            int(math.copysign(math.ceil(abs(v * scale) - 0.5), v)) for v in (dx, dy)
        )

    small_x, small_y = offset((width - 1) // 2)
    large_x, large_y = offset(width // 2)
    polygon(
        mask,
        [
            (x - small_y, y + large_x),
            (a - small_y, b + large_x),
            (a + large_y, b - small_x),
            (x + large_y, y - small_x),
        ],
    )


def pad(mask, centre, radius):
    """Round the bounding box first. Near the grid edge its center can fall between cells."""
    x, y = centre
    left, right = int(x - radius), int(x + radius)
    top, bottom = int(y - radius), int(y + radius)
    rx, ry = (right - left) / 2, (bottom - top) / 2
    cx, cy = left + rx, top + ry
    # Visit both axes to keep the curve connected near the horizontal tangents.
    for row in range(top, bottom + 1):
        reach = rx * math.sqrt(max(0, 1 - ((row - cy) / ry) ** 2))
        _span(mask, row, math.ceil(cx - reach - 0.5), math.floor(cx + reach + 0.5))
    for col in range(left, right + 1):
        reach = ry * math.sqrt(max(0, 1 - ((col - cx) / rx) ** 2))
        for row in (math.ceil(cy - reach - 0.5), math.floor(cy + reach + 0.5)):
            _span(mask, row, col, col)
