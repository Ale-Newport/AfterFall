"""Roads and frontages for Northbridge's hillside districts (coast3)."""

import math
from random import Random

import numpy as np
from scipy.interpolate import CubicSpline
from shapely import LineString, Point, STRtree, get_parts, unary_union

# The civic centre stays on the same site. A main street forks at the market,
# with two hill roads above it and a freight bypass below the residential wards.
districts = [
    ("Northbridge", 1360, 6970),
    ("Freight End", 710, 6590),
    ("Crown Hill", 1840, 7500),
    ("West Common", 790, 7090),
    ("University Row", 1280, 7480),
    ("Southgate", 1450, 6340),
    ("St Anne", 1830, 6870),
    ("Orchard Heights", 960, 7760),
]


def streets(edges):
    old = [p for edge, w in edges if 4 <= w <= 10 for p in edge.coords]
    routes = []

    def link(width, *points, join="both"):
        pts = list(points)
        # Connect side streets to actual sampled vertices, even halfway along a bend.
        for end, name in ((0, "start"), (-1, "end")):
            if join not in (name, "both"):
                continue
            p = min(
                (q for line, _ in routes for q in line.coords), key=lambda q: math.dist(q, pts[end])
            )
            assert math.dist(p, pts[end]) < 95, (pts[end], p)
            pts[end] = p
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
        curve = CubicSpline(s, pts, bc_type="natural")
        coords = []
        for a, b in zip(s, s[1:]):
            coords.extend(curve(np.linspace(a, b, math.ceil((b - a) / 33), endpoint=False)))
        coords.append(pts[-1])
        routes.append((LineString(coords), width))

    # Three rural gateways and the old crossroads.
    def gateway(x, z):
        return min(old, key=lambda q: math.dist((x, z), q))

    south, east, hill = gateway(1240, 5910), gateway(2200, 6470), gateway(2180, 7510)
    link(
        10,
        south,
        (1220, 5960),
        (1280, 6100),
        (1440, 6330),
        (1470, 6540),
        (1380, 6820),
        (1360, 6970),
        (1290, 7180),
        (1360, 7350),
        (1550, 7460),
        (1840, 7500),
        (2090, 7440),
        (2330, 7460),
        hill,
        join="",
    )
    link(
        10,
        (432, 6730),
        (710, 6590),
        (943, 6650),
        (1140, 6830),
        (1360, 6970),
        (1560, 7010),
        (1740, 6940),
        (1830, 6870),
        (1940, 6700),
        (2140, 6580),
        east,
        join="",
    )
    link(
        9,
        (1280, 6100),
        (1150, 6160),
        (970, 6220),
        (740, 6320),
        (571, 6470),
        (432, 6730),
        (516, 6910),
        (685, 7065),
        (790, 7280),
        (940, 7390),
        (1120, 7420),
        (1280, 7480),
        (1550, 7460),
    )
    link(8, (1440, 6330), (1560, 6280), (1730, 6290), (1900, 6390), (2050, 6425), (2140, 6580))
    link(
        8,
        (1470, 6540),
        (1690, 6660),
        (1830, 6870),
        (1920, 7030),
        (1980, 7200),
        (1900, 7330),
        (1840, 7500),
    )
    link(
        8,
        (710, 6590),
        (830, 6810),
        (980, 6970),
        (1120, 7100),
        (1290, 7180),
        (1460, 7235),
        (1620, 7330),
        (1840, 7500),
    )
    link(
        8,
        (790, 7280),
        (735, 7435),
        (800, 7590),
        (960, 7760),
        (1100, 7870),
        (1280, 7850),
        (1470, 7720),
        (1550, 7460),
    )
    link(8, (1550, 7460), (1690, 7620), (1810, 7800), (1950, 7815), (2055, 7690), (2090, 7440))
    link(8, (1900, 6390), (1840, 6520), (1810, 6650), (1830, 6870))
    link(8, (1360, 7350), (1180, 7330), (1030, 7260), (870, 7180), (685, 7065))
    link(8, (1120, 7420), (1130, 7570), (1180, 7660), (1280, 7850))
    link(8, (980, 6970), (1090, 6850), (1150, 6660), (1165, 6500), (1080, 6340), (970, 6220))
    link(8, (1290, 7180), (1190, 6950), (1140, 6830))
    link(8, (1470, 6540), (1290, 6510), (1165, 6500), (910, 6470), (740, 6320))
    link(8, (1560, 7010), (1505, 7140), (1460, 7235))
    link(8, (1980, 7200), (2150, 7090), (2180, 6930), (2120, 6760), (2140, 6580))
    link(8, (1400, 6760), (1550, 6780), (1710, 6850), (1830, 6870))

    # Local streets form short terraces, forks, courts and open-ended lanes.
    def lane(*p, spur=False):
        link(5, *p, join="start" if spur else "both")

    lane((1440, 6330), (1280, 6350), (1170, 6380), (1110, 6400))
    lane((1260, 6355), (1290, 6510))
    lane((1180, 6190), (1250, 6240), (1320, 6340))
    lane((1540, 6280), (1610, 6380), (1690, 6410), (1845, 6480))
    lane((1610, 6380), (1560, 6540), (1630, 6620))
    lane((1700, 6410), (1695, 6520), (1660, 6640))
    lane((1780, 6310), (1750, 6410))
    lane((1880, 6420), (1980, 6550), (2010, 6640))
    lane((1770, 6630), (1720, 6730), (1660, 6820))
    lane((1950, 6700), (1870, 6650), (1810, 6650))
    lane((1830, 6870), (2000, 6860), (2120, 6760))
    lane((1930, 7040), (2050, 7000), (2180, 6930))
    lane((2000, 6860), (1980, 6935), (2050, 7000))
    lane((1980, 7200), (2110, 7240), (2220, 7320), (2260, 7450))
    lane((2120, 7100), (2210, 7110), (2290, 7180), spur=True)
    lane((2020, 6680), (2020, 6760), (2000, 6860))

    # St Anne and the arcade. Shorter streets turn with the tram-era high street.
    lane((1830, 6870), (1770, 7040), (1800, 7160), (1910, 7320))
    lane((1760, 7040), (1620, 7150), (1505, 7140))
    lane((1640, 7140), (1600, 7030), (1630, 6830))
    lane((1770, 7040), (1910, 7040))
    lane((1810, 7160), (1970, 7170))
    lane((1620, 7330), (1640, 7180))
    lane((1800, 7160), (1720, 7250), (1710, 7380))
    lane((1505, 7150), (1390, 7120), (1310, 7110))
    lane((1460, 7230), (1470, 7360), (1440, 7410))
    lane((1150, 6670), (1270, 6690), (1410, 6700))
    lane((1260, 6685), (1290, 6810), (1250, 6900))
    lane((1280, 6810), (1380, 6820))
    lane((1510, 6780), (1500, 6900), (1480, 7000))
    lane((1020, 6930), (1110, 6960), (1190, 6950))
    lane((1190, 6950), (1270, 6990), (1340, 7030))
    lane((1220, 7030), (1140, 7100))
    lane((1390, 7120), (1390, 7010))
    lane((1100, 7100), (1080, 7195), (1000, 7250))
    lane((1210, 7160), (1170, 7330))
    lane((1270, 7470), (1230, 7350))

    # University quarter, orchard lanes and the crown of the hill.
    lane((790, 7280), (890, 7490), (1030, 7500), (1120, 7420))
    lane((800, 7590), (935, 7570), (1080, 7590), (1130, 7570))
    lane((950, 7400), (960, 7580), (1010, 7680), (1120, 7870))
    lane((960, 7760), (1010, 7680), (1180, 7660), (1350, 7600), (1540, 7500))
    lane((1270, 7480), (1350, 7600), (1390, 7780))
    lane((1140, 7590), (1270, 7570), (1290, 7490))
    lane((1100, 7870), (1100, 7750), (1020, 7690))
    lane((730, 7440), (633, 7480), (600, 7560), (700, 7690), (815, 7700), (880, 7680))
    lane((600, 7560), (710, 7545), (800, 7590))
    lane((630, 7480), (513, 7350), (495, 7200), (580, 7110), (690, 7070))
    lane((495, 7200), (610, 7255), (750, 7240))
    lane((580, 7110), (500, 7020), (400, 6990), (365, 6840), (432, 6730))
    lane((1690, 7620), (1820, 7620), (1885, 7680), (1950, 7815))
    lane((1840, 7500), (1820, 7620))
    lane((1950, 7490), (1980, 7600), (2070, 7600))
    lane((1860, 7710), (1785, 7725))
    lane((1470, 7720), (1570, 7750), (1690, 7630))
    lane((1660, 7730), (1710, 7850), (1620, 7940), (1450, 7970), (1320, 7820))

    # Warehouses and the lower common.
    lane((430, 6730), (590, 6760), (730, 6720), (830, 6810))
    lane((580, 6490), (670, 6500), (735, 6570))
    lane((590, 6760), (540, 6650), (550, 6530))
    lane((730, 6720), (710, 6590))
    lane((525, 6900), (680, 6890), (755, 6930), (810, 7060), (866, 7180))
    lane((830, 6810), (750, 6930))
    lane((680, 6890), (630, 7000), (580, 7110))
    lane((980, 6970), (930, 7080), (880, 7190))
    lane((910, 6470), (855, 6600), (830, 6810))
    lane((940, 6650), (990, 6550), (1030, 6480))
    lane((1150, 6660), (1030, 6710), (980, 6700))
    lane((940, 6650), (916, 6770), (880, 6890))
    lane((742, 6340), (820, 6430), (770, 6590))
    lane((970, 6220), (933, 6350), (910, 6470))
    lane((1010, 6260), (1040, 6370), (1030, 6480))
    lane((1420, 6550), (1360, 6600), (1270, 6680))

    # Node crossings before writing segments, including through-streets introduced
    # after the two original axes. Every transport edge has identical endpoints.
    roads = [r[0] for r in routes]
    spatial = STRtree(roads)
    for part in get_parts(unary_union(roads)):
        line = list(part.coords)
        for a, b in zip(line, line[1:]):
            segment = LineString((a, b))
            if segment.length < 0.0005:
                continue
            ref = spatial.nearest(segment.interpolate(0.5, normalized=True))
            edges.append((segment, routes[ref][1]))
    return routes


def develop(place, routes):
    rng = Random(130816)
    # Put the hospital, two schools, station houses and civic halls on main streets.
    frontages = []
    for avenue, width in routes:
        near = avenue.interpolate(0.5, normalized=True)
        if near.x > 2250 or near.y < 5990:
            continue
        for side in (-1, 1):
            distance = rng.uniform(8, 18)
            while distance < avenue.length - 7:
                p = avenue.interpolate(distance)
                a = avenue.interpolate(distance - 3)
                b = avenue.interpolate(distance + 3)
                d = a.distance(b)
                if d >= 1 and 380 < p.x < 2230 and 6060 < p.y < 7940:
                    frontages.append((p, width, side * (a.y - b.y) / d, side * (b.x - a.x) / d))
                distance += rng.uniform(15, 20)

    def lot(f, spec, verge):
        p, w, dx, dy = f
        depth = spec[2] / 2 + w / 2 + verge
        return place(Point(p.x + dx * depth, p.y + dy * depth), *spec, maxDist=38)

    for x, y, use in [
        (1220, 6940, 5),
        (1370, 7100, 1),
        (1290, 6770, 7),
        (1250, 7480, 3),
        (1190, 7390, 4),
        (1140, 7300, 9),
        (1810, 6910, 2),
        (1860, 7020, 12),
        (1810, 6780, 6),
        (710, 6590, 10),
        (800, 6460, 11),
        (1450, 6340, 1),
        (1100, 6500, 14),
        (710, 7310, 12),
        (990, 7600, 3),
        (1780, 7320, 13),
        (1850, 7490, 4),
        (815, 6770, 14),
        (1640, 6650, 6),
        (1330, 7060, 13),
    ]:
        nearby = sorted(frontages, key=lambda f: math.dist((f[0].x, f[0].y), (x, y)))
        if not any(
            lot(f, (2, 28.8, 21.6, 5 if use in (2, 13) else 3, use), 6) for f in nearby[:52]
        ):
            raise ValueError(("civic lot", x, y, use))
    rng.shuffle(frontages)
    for f in sorted(frontages, key=lambda f: -f[1]):
        p, w, u, v = f
        x, z = p.x, p.y
        if (x - 1412) ** 2 + (z - 7050) ** 2 < 53**2 or (x - 804) ** 2 + (z - 7100) ** 2 < 61**2:
            continue
        r = math.hypot((x - 1380) * 0.92, z - 6940)
        industrial = x < 895 and z < 6710
        if industrial:
            spec = (3, rng.choice([23.4, 28.8, 32.4]), rng.choice([18, 23.4]), 1, 0)
        elif r < 330 and rng.random() < (0.42 if r < 210 else 0.21):
            spec = (
                5,
                rng.choice([21.6, 25.2, 28.8]),
                18,
                rng.choice([9, 11, 13, 16, 18, 20] if r < 210 else [9, 10, 12, 14]),
                0,
            )
        elif r < 450 or (w >= 8 and rng.random() < 0.54) or (1240 < x < 1490 and 7320 < z < 7550):
            spec = (
                2,
                rng.choice([18, 19.8, 21.6, 25.2]),
                14.4,
                rng.choice([3, 4, 5, 6, 7, 8] if r < 440 else [3, 4]),
                rng.choice([14, 15, 15, 16] if w >= 8 else [15, 15, 16]),
            )
        else:
            spec = (
                rng.randrange(2),
                rng.choice([12.6, 14.4, 16.2, 18, 19.8]),
                rng.choice([10.8, 12.6, 14.4]),
                2,
                0,
            )
        if lot(f, spec, rng.uniform(4, 6) if r < 420 else rng.uniform(5, 9)):
            continue
        if not industrial:
            lot(f, (0, 12.6, 10.8, 2, 0), 4)
