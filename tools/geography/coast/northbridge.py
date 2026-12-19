"""Original Northbridge street and parcel plan for the second coastal survey."""

import math
from random import Random

from shapely import LineString, Point


# Streets follow the hill shoulder in the north and bend around the western common.
# The older southern wards use shorter blocks. The freight yards have longer ones.
X = [520, 646, 770, 898, 1030, 1150, 1250, 1360, 1470, 1580, 1700, 1820, 1950, 2100]
Z = [6290, 6385, 6485, 6585, 6680, 6770, 6870, 6970, 7060, 7170, 7280, 7400, 7520, 7640, 7760, 7870]


def node(i, j):
    return (
        X[i] + max(j - 9, 0) * (6 + 3 * math.sin(i / 2)) - 8 * max(3 - j, 0),
        Z[j] + max(5 - i, 0) * (14 * math.cos(j * 0.42)) + max(i - 9, 0) * 12,
    )


# Two adjacent blocks form the common. Keep the hospital forecourt and civic plaza open.
commons = {(2, 8), (3, 8), (2, 9), (3, 9), (7, 7), (10, 3), (8, 12), (1, 2), (11, 10)}
districts = [
    ("Northbridge", 7, 7),
    ("Freight End", 2, 3),
    ("Crown Hill", 10, 12),
    ("West Common", 3, 9),
    ("University Row", 5, 11),
    ("Southgate", 8, 2),
    ("St Anne", 10, 6),
    ("Orchard Heights", 3, 13),
]


def streets(edges):
    roads = [xy for edge, w in edges if 4 <= w <= 10 for xy in edge.coords]

    def link(a, b, width):
        line = LineString([a, b]).segmentize(42)
        for u, v in zip(line.coords, list(line.coords)[1:]):
            edges.append((LineString([u, v]), width))

    for i in range(len(X)):
        for j in range(len(Z)):
            a = node(i, j)
            if j and not (i == 3 and j in (9, 10) or i in (1, 3) and j in (3, 4)):
                link(a, node(i, j - 1), 10 if i in (2, 7, 11) else 8 if i in (0, 5, 9, 13) else 5)
            if i and not (j == 9 and i in (3, 4) or j == 13 and i in (9, 10)):
                link(a, node(i - 1, j), 10 if j in (3, 7, 12) else 8 if j in (0, 5, 10, 15) else 5)

    # End at a real pre-existing paved vertex, preserving the original segment indices.
    for i, j in [(6, 0), (13, 3), (13, 12)]:
        a = node(i, j)
        b = min(roads, key=lambda point: math.dist(point, a))
        link(a, b, 9)


def develop(place):
    rng = Random(41127)
    # Programme numbers are the persistent codes from BuildingPlans.Programme.
    anchors = {
        (6, 7): 5,
        (7, 8): 1,
        (7, 6): 7,
        (5, 11): 3,
        (6, 11): 4,
        (5, 10): 9,
        (9, 6): 2,
        (10, 6): 12,
        (10, 5): 6,
        (2, 3): 10,
        (3, 4): 11,
        (8, 2): 1,
        (5, 2): 14,
        (2, 10): 12,
        (3, 12): 3,
        (9, 9): 13,
        (11, 12): 4,
        (2, 7): 14,
        (8, 5): 6,
        (6, 8): 13,
    }

    def position(i, j, side, fraction, setback):
        corners = [node(i, j), node(i + 1, j), node(i + 1, j + 1), node(i, j + 1)]
        a, b = corners[side], corners[(side + 1) % 4]
        dx, dz = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dz)
        return Point(
            a[0] + fraction * dx - dz * setback / d, a[1] + fraction * dz + dx * setback / d
        )

    for (i, j), use in anchors.items():
        if not place(position(i, j, 0, 0.5, 24), 2, 28.8, 21.6, 5 if use in (2, 13) else 3, use):
            raise ValueError(("civic parcel", i, j, use))

    for i in range(13):
        for j in range(15):
            if (i, j) in commons:
                continue
            factories = i < 4 and j < 5
            centre = (i - 7) ** 2 + (j - 7) ** 2 < 10
            apartments = (i - 7) ** 2 + (j - 7) ** 2 < 24 or i in (5, 6) and j in (10, 11)
            avenue = j in (2, 3, 6, 7, 11, 12) or i in (6, 7, 10, 11)
            for side in [0, 2, 1, 3]:
                count = (
                    (3 if not side % 2 else 1)
                    if factories or centre
                    else (4 if not side % 2 else 2)
                )
                for k in range(count):
                    f = (
                        (k + 0.5) / count
                        if side % 2 == 0
                        else (0.5 if count == 1 else 0.38 + 0.24 * k)
                    )
                    if factories:
                        spec = (3, rng.choice([23.4, 28.8, 32.4]), rng.choice([18, 23.4]), 1, 0)
                    elif centre and rng.random() < 0.38:
                        spec = (5, 21.6, 18, rng.choice([9, 11, 13, 16, 20, 24]), 0)
                    elif apartments or avenue and rng.random() < 0.48:
                        spec = (
                            2,
                            19.8,
                            14.4,
                            rng.choice([3, 4, 5, 6, 7]) if apartments else 3,
                            rng.choice([14, 15, 15, 15, 16, 16]) if avenue else 15,
                        )
                    else:
                        spec = (
                            rng.randrange(2),
                            rng.choice([12.6, 14.4, 16.2, 18, 19.8]),
                            rng.choice([10.8, 12.6, 14.4]),
                            2,
                            0,
                        )
                    setback = spec[2] / 2 + (
                        rng.choice([9, 10, 12]) if apartments else rng.choice([10, 12, 14, 16])
                    )
                    p = position(i, j, side, f, setback)
                    place(p, *spec, maxDist=34)
