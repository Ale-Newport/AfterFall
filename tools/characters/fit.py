"""What must lie over what on a character: hair over the clothes and clear of the eyes, hair inside the hat, shoes inside the
trousers. MakeHuman fits every part to the bare body, so one goes through another where they meet. build_characters.py puts
that right once the hidden skin is cut away (Figure.repair), and refuses a character that still has such a fault (measure).

The models that are there can be measured alone; it ends with an error if one of them is at fault:
  /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/characters/fit.py -- Assets/_Afterfall/Resources/Characters [name ...]

Everything is in metres in the space of the rig: z up, the face towards -y.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
from mathutils.kdtree import KDTree

STEP = 0.008        # between two places at which a triangle is looked at
CLEAR = 0.005       # how far hair lies over the clothes at least
DEEP = 0.06         # how far under the clothes the outermost hair may have been
BURIED = 0.01       # hair this far under the clothes, with more hair over it, is cut away
SPREAD = 0.04       # hair is lifted together with what lies this close to it
TOUCHING = 0.03     # hair nearer than this to the clothes moves with them
OVER_BROW = 0.021   # how far over the middle of the eye a fringe ends
OFF_FOREHEAD = 0.012  # how far from the forehead a shortened fringe may stand before it is drawn in
BESIDE = 0.06       # how far from the middle of the face hair hangs down beside an eye
INSIDE = 0.004      # how far a shoe stays inside the trousers
HAT_ROOM = 0.008    # what a hat leaves for the hair over the skin
TUCKED = 0.018      # how much of the hair is left inside a hat
UP_THE_LEG = 0.05   # a shoe is cut off this far above the hem
LEG = 0.16          # nothing farther from the shin belongs to the leg of the trousers

# What is measured, and the most a character may have of it.
LIMITS = {
    "hairUnderClothes": 1.0,       # millimetres
    "eyesBehindHair": 0.1,         # share of the view of the worse eye
    "scalpThroughHair": 0.5,       # millimetres
    "hairThroughHat": 1.0,         # millimetres
    "shoesThroughTrousers": 1.0,   # millimetres
}


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3.0 - 2.0 * t)


class Part:
    """A mesh in the space of the rig, with a tree for rays."""

    def __init__(self, obj):
        self.obj = obj
        self.read()

    def read(self):
        mesh = self.obj.data
        mesh.calc_loop_triangles()
        self.points = [self.obj.matrix_world @ v.co for v in mesh.vertices]
        self.tris = [tuple(t.vertices) for t in mesh.loop_triangles]
        self.tree = BVHTree.FromPolygons(self.points, self.tris)

    def move(self, to):
        """Puts vertices (index: place) elsewhere, with every expression."""
        back = self.obj.matrix_world.inverted()
        mesh = self.obj.data
        keys = mesh.shape_keys.key_blocks if mesh.shape_keys else []
        for i, at in to.items():
            by = back @ at - mesh.vertices[i].co
            mesh.vertices[i].co += by
            for key in keys:
                key.data[i].co += by
        mesh.update()
        self.read()

    def cut(self, vertices):
        """Removes the faces that have all their corners among these vertices."""
        bm = bmesh.new()
        bm.from_mesh(self.obj.data)
        gone = [f for f in bm.faces if all(v.index in vertices for v in f.verts)]
        if gone:
            bmesh.ops.delete(bm, geom=gone, context='FACES')
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
            bm.to_mesh(self.obj.data)
            self.obj.data.update()
        bm.free()
        self.read()
        return len(gone)

    def samples(self):
        """Places all over the surface, each with the triangle it is on."""
        for t in self.tris:
            a, b, c = (self.points[i] for i in t)
            n = max(1, min(12, math.ceil(max((a - b).length, (b - c).length, (c - a).length) / STEP)))
            for i in range(n + 1):
                for j in range(n + 1 - i):
                    yield (a * (n - i - j) + b * i + c * j) / n, t

    def hits(self, start, way, reach):
        """How far off a ray meets the surface, each time it does."""
        off = 0.0
        while off < reach:
            at, _, _, d = self.tree.ray_cast(start + way * off, way, reach - off)
            if at is None:
                return
            yield off + d
            off += d + 1e-5


class Outline:
    """The lower edge of a cloud of points (along, up), without its frays."""

    def __init__(self, points, wide):
        self.points, self.wide = points, wide

    def least(self, at):
        total = weight = 0.0
        for k in range(-4, 5):
            here = [up for along, up in self.points if abs(along - at - k * self.wide * 0.5) < self.wide]
            if here:
                w = math.exp(-k * k / 8.0)
                total += min(here) * w
                weight += w
        return total / weight if weight else None


class Shape:
    """How far forward hair reaches, seen from before the face (x towards one side): a smooth sheet over its locks."""

    CELL = 0.005

    def __init__(self, hair, side, left, right, floor, top, back):
        self.left, self.floor = left, floor
        wide, high = math.ceil((right - left) / self.CELL) + 2, math.ceil((top - floor) / self.CELL) + 2
        ahead = Vector((0.0, 1.0, 0.0))
        self.rows = []
        for j in range(high):
            row = [hair.tree.ray_cast(Vector((side * (left + i * self.CELL), -0.6, floor + j * self.CELL)), ahead, 1.0)[0] for i in range(wide)]
            self.rows.append([None if at is None or at.y > back else at.y for at in row])
        known = [(i, j) for j in range(high) for i in range(wide) if self.rows[j][i] is not None]
        near = KDTree(len(known))
        for k, (i, j) in enumerate(known):
            near.insert(Vector((i, j, 0.0)), k)
        near.balance()
        filled = [[y if y is not None else self.rows[known[k][1]][known[k][0]] for i, y in enumerate(row) for k in [near.find(Vector((i, j, 0.0)))[1]]]
                  for j, row in enumerate(self.rows)]
        for _ in range(6):
            filled = [[sum(filled[max(0, min(high - 1, j + b))][max(0, min(wide - 1, i + a))] for a in (-1, 0, 1) for b in (-1, 0, 1)) / 9.0 for i in range(wide)]
                      for j in range(high)]
        self.rows = filled

    def front(self, x, z):
        u, v = (x - self.left) / self.CELL, (z - self.floor) / self.CELL
        i, j = max(0, min(len(self.rows[0]) - 2, int(u))), max(0, min(len(self.rows) - 2, int(v)))
        u, v = min(1.0, max(0.0, u - i)), min(1.0, max(0.0, v - j))
        return (self.rows[j][i] * (1 - u) + self.rows[j][i + 1] * u) * (1 - v) + (self.rows[j + 1][i] * (1 - u) + self.rows[j + 1][i + 1] * u) * v


class Figure:
    """The parts of a character by what they are, and its joints."""

    def __init__(self, armature, objects):
        """objects: (mesh, its kind as in the manifest)."""
        self.joint = {b.name: armature.matrix_world @ b.head_local for b in armature.data.bones}

        def worn(kind, name=""):
            return [Part(o) for o, k in objects if k == kind and name in o.name.lower()]

        self.hair, self.eyes, self.skin = worn("hair"), worn("eyes"), worn("skin")
        self.suits, self.shoes, self.hats = worn("cloth", "suit"), worn("cloth", "shoes"), worn("cloth", "fedora")

    # ------------------------------------------------------------------ hair over the clothes

    def outward(self, p):
        """Away from the trunk: backwards over the back, upwards over the shoulders. None at the height of the head."""
        if p.z > self.joint["head"].z:
            return None
        spine, shoulders = self.joint["neck_01"].y, self.joint["upperarm_l"].z
        return Vector((p.x * 0.3, p.y - spine, p.z - min(p.z, shoulders - 0.09))).normalized()

    def lifted(self, p):
        """How far a place lies over the clothes (below nought: under them) and which way is out; None away from them."""
        out = self.outward(p)
        if out is None:
            return None
        hit = [d for s in self.suits for d in [s.tree.ray_cast(p + out * DEEP, -out, DEEP + TOUCHING)[3]] if d is not None]
        return (min(hit) - DEEP, out) if hit else None

    def outermost(self, hair):
        """Places on the hair over the clothes that no other hair covers: (place, triangle, how far over the clothes, way out)."""
        for p, t in hair.samples():
            at = self.lifted(p)
            if at and hair.tree.ray_cast(p + at[1] * BURIED, at[1], 0.1)[0] is None:
                yield p, t, at[0], at[1]

    def hair_under_clothes(self):
        return max([-over for h in self.hair for _, _, over, _ in self.outermost(h)] + [0.0]) * 1000.0

    def lift_hair(self, hair):
        """Cuts away the hair nobody can see under the clothes and lifts the rest over them, all layers of a lock together."""
        buried = set()
        for i, p in enumerate(hair.points):
            out = self.outward(p)
            if out and hair.tree.ray_cast(p + out * BURIED, out, 0.12)[0] is not None \
                    and any(max(s.hits(p, out, 0.12), default=0.0) > BURIED for s in self.suits):
                buried.add(i)
        hair.cut(buried)
        for _ in range(40):
            low, own = {}, {}
            for p, t, over, out in self.outermost(hair):
                need = CLEAR + 0.0005 - over
                if over >= CLEAR:
                    continue
                cell = tuple(int(c // 0.006) for c in p)
                if cell not in low or low[cell][1] < need:
                    low[cell] = (p, need, out)
                for i in t:
                    own[i] = max(own.get(i, 0.0), need)
            if not low:
                return
            low = list(low.values())
            near = KDTree(len(low))
            for k, (p, _, _) in enumerate(low):
                near.insert(p, k)
            near.balance()
            to = {}
            for i, p in enumerate(hair.points):
                out = self.outward(p)
                if out is None:
                    continue
                by = own.get(i, 0.0)
                for q, k, _ in near.find_range(p, SPREAD):
                    across = p - q - low[k][2] * (p - q).dot(low[k][2])
                    by = max(by, low[k][1] * (1.0 - smooth(SPREAD * 0.3, SPREAD, across.length)))
                if by > 0.0:
                    to[i] = p + out * by
            hair.move(to)

    def hang_on_clothes(self, hair):
        """Hair that touches the clothes gets their weights: it bends with the back, not through it."""
        groups = hair.obj.vertex_groups
        for i, p in enumerate(hair.points):
            at = self.lifted(p)
            if at is None:
                continue
            share = smooth(0.02, 0.1, self.joint["head"].z - p.z) * (1.0 - smooth(TOUCHING * 0.5, TOUCHING, at[0]))
            if share <= 0.0:
                continue
            suit = min(self.suits, key=lambda s: s.tree.find_nearest(p)[3])
            spot, _, face, _ = suit.tree.find_nearest(p)
            corners = suit.tris[face]
            weights = {g.index: 0.0 for g in groups}
            own = [(g.group, g.weight) for g in hair.obj.data.vertices[i].groups]
            for index, w in own:
                weights[index] = w / sum(w for _, w in own) * (1.0 - share)
            for c, part in zip(corners, poly_3d_calc([suit.points[c] for c in corners], spot)):
                for g in suit.obj.data.vertices[c].groups:
                    name = suit.obj.vertex_groups[g.group].name
                    if name in self.joint:
                        group = groups.get(name) or groups.new(name=name)
                        weights[group.index] = weights.get(group.index, 0.0) + g.weight * part * share
            whole = sum(weights.values())
            for index, w in weights.items():
                if w > 1e-4 * whole:
                    groups[index].add([i], w / whole, 'REPLACE')
                else:
                    groups[index].remove([i])

    # ------------------------------------------------------------------ hair and the eyes

    def eye(self, side):
        """The middle of an eye (side: 1 its left, -1 its right) and the front of it."""
        points = [p for e in self.eyes for p in e.points if p.x * side > 0.0]
        middle = sum(points, Vector()) / len(points)
        return middle, min(p.y for p in points)

    def eye_behind_hair(self, side):
        """Share of the looks into an eye, from before it and from its side, that hair is in the way of."""
        middle, front = self.eye(side)
        start = Vector((middle.x, front - 0.003, middle.z))
        shut = looks = 0
        for turn in range(-20, 61, 5):
            for up in (-15, -8, 0, 8, 15):
                a, e = math.radians(turn), math.radians(up)
                way = Vector((side * math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
                looks += 1
                shut += any(h.tree.ray_cast(start, way, 0.4)[0] is not None for h in self.hair)
        return shut / looks

    def clear_eye(self, hair, side):
        """Takes a fringe off an eye: one that ends about there is shortened to over the brow, a longer one hangs beside the eye.
        Either way it is drawn together over the shape the hair has."""
        eye, _ = self.eye(side)
        fringe = {i: Vector((p.x * side, p.y, p.z)) for i, p in enumerate(hair.points) if p.y < eye.y + 0.07 and p.x * side > -0.06}
        before = [p for p in fringe.values() if p.y < eye.y + 0.01 and p.x > -0.04]
        far, floor = max(p.x for p in fringe.values()), min(p.z for p in fringe.values())
        shape = Shape(hair, side, -0.07, far, floor, eye.z + 0.13, eye.y + 0.07)
        brow, top = eye.z + OVER_BROW, eye.z + 0.095
        short = min(p.z for p in before if abs(p.x - abs(eye.x)) < 0.02) > eye.z - 0.04
        if short:
            ends = Outline([(p.x, p.z) for p in before], 0.009)
        else:
            begins = Outline([(p.z, p.x) for p in before], 0.012)
        to = {}
        for i, p in fringe.items():
            x, z = p.x, p.z
            if short:
                low = ends.least(x)
                if low is None or low >= brow or z >= top:
                    continue
                z += (brow - low) * (top - z) / (top - low) * (1.0 - smooth(BESIDE, BESIDE + 0.02, x))
            else:
                edge = begins.least(z)
                if edge is None or edge >= BESIDE or x >= far:
                    continue
                x += (BESIDE - edge) * (far - x) / (far - edge) * (1.0 - smooth(eye.z + 0.02, eye.z + 0.08, z)) * smooth(-0.06, -0.04, x)
            y = p.y + shape.front(x, z) - shape.front(p.x, p.z)
            # What hung before the eye stood well off the forehead: over the brow that would be the peak of a cap.
            skin = [d for s in self.skin for d in [s.tree.ray_cast(Vector((side * x, -0.6, z)), Vector((0.0, 1.0, 0.0)), 0.8)[3]] if d is not None]
            if skin:
                off = min(skin) - 0.6 - y
                near = (1.0 - smooth(0.03, BESIDE, abs(x))) * (1.0 - smooth(top - 0.02, top + 0.01, z))
                if off > OFF_FOREHEAD:
                    y += (off - OFF_FOREHEAD) * 0.6 * near
            to[i] = Vector((side * x, y, z))
        hair.move(to)

    def scalp_through_hair(self):
        """Places where the crown of the head comes out of the hair: (how far, which way is out, the triangle)."""
        if self.hats:
            return
        eye, _ = self.eye(1)
        middle = Vector((0.0, eye.y + 0.1, eye.z + 0.02))
        for skin in self.skin:
            for p, t in skin.samples():
                # Behind the forehead: there the hair has no edge that would end in the skin.
                if p.z < eye.z + 0.06 or p.y < eye.y + 0.05:
                    continue
                out = (p - middle).normalized()
                if any(h.tree.ray_cast(p, out, 0.1)[0] is not None for h in self.hair):
                    continue
                under = [d for h in self.hair for d in [h.tree.ray_cast(p, -out, 0.02)[3]] if d is not None]
                yield min(under, default=0.02), out, skin, t

    def sink_scalp(self):
        for _ in range(8):
            to = {}
            for deep, out, skin, t in self.scalp_through_hair():
                for i in t:
                    if deep + 0.001 > to.setdefault(skin, {}).get(i, (0.0, out))[0]:
                        to[skin][i] = (deep + 0.001, out)
            if not to:
                return
            for skin, by in to.items():
                skin.move({i: skin.points[i] - out * deep for i, (deep, out) in by.items()})

    # ------------------------------------------------------------------ hair and the hat

    def brim(self, hat):
        """The axis of a hat's crown: a place on it at the height of the brim, and its way up."""
        up = Vector((0.0, 0.0, 1.0))
        middle = sum(hat.points, Vector()) / len(hat.points)
        for _ in range(6):
            wide = sorted(hat.points, key=lambda p: -((p - middle) - up * (p - middle).dot(up)).length)[:len(hat.points) // 6]
            ring = sum(wide, Vector()) / len(wide)
            normal = Vector()
            order = sorted(wide, key=lambda p: math.atan2(p.y - ring.y, p.x - ring.x))
            for a, b in zip(order, order[1:] + order[:1]):
                normal += (a - ring).cross(b - ring)
            up = normal.normalized() if normal.z > 0.0 else -normal.normalized()
        high = [p for p in hat.points if (p - ring).dot(up) > 0.04]
        crown = sum(high, Vector()) / len(high)
        return crown - up * (crown - ring).dot(up), up

    @staticmethod
    def through_hat(hat, up, p):
        """How far a place stands out over the hat: there is some of it below, which is not so inside the crown."""
        d = hat.tree.ray_cast(p, -up, 0.2)[3]
        return 0.0 if d is None else min(d, hat.tree.find_nearest(p)[3])

    def hair_through_hat(self):
        return max([self.through_hat(hat, up, p) for hat in self.hats for up in [self.brim(hat)[1]] for h in self.hair for p, _ in h.samples()] + [0.0]) * 1000.0

    def put_on_hat(self, hair, hat):
        """Widens a hat that sits too close to the head for any hair, cuts away the hair inside the crown and draws in what is
        left at its edge."""
        base, up = self.brim(hat)

        def off(p):
            """Height over the brim, distance from the axis and the way there."""
            h = (p - base).dot(up)
            out = p - base - up * h
            return h, out.length, out.normalized()

        def wall(out, h):
            return hat.tree.ray_cast(base + up * h, out, 0.3)[3]

        def scalp(out, h):
            return max([d for s in self.skin for d in s.hits(base + up * h, out, 0.2)] + [0.0])

        def rim(out):
            """The height at which the crown rises from the brim."""
            usual = wall(out, 0.03) or 0.1
            return next((k * 0.002 for k in range(-20, 15) for d in [wall(out, k * 0.002)] if d is not None and d < usual * 1.15), 0.0)

        around = [(Vector((math.cos(a), math.sin(a), 0.0)) - up * (math.cos(a) * up.x + math.sin(a) * up.y)).normalized() for a in (k * math.tau / 24 for k in range(24))]
        wider = 1.0
        for out in around:
            for h in (rim(out) + 0.002, 0.01, 0.02, 0.03, 0.04):
                w = wall(out, h)
                if w is not None:
                    wider = max(wider, (scalp(out, h) + HAT_ROOM) / w)
        print(f"  hat {hat.obj.name} widened by {wider:.3f}")
        hat.move({i: p + (p - base - up * (p - base).dot(up)) * (wider - 1.0) for i, p in enumerate(hat.points)})

        inside = {i for i, p in enumerate(hair.points) for h, _, out in [off(p)] if h > rim(out) + TUCKED}
        hair.cut(inside)

        def draw_in(p, by):
            """A place nearer to the axis; where the head leaves no room for that, farther down under the brim."""
            h, r, out = off(p)
            room = max(0.0, r - max(r - by, scalp(out, h) + 0.001))
            return p - out * room - up * (0.0 if room > by * 0.5 else min(by, 0.0015))

        to = {}
        for i, p in enumerate(hair.points):
            h, r, out = off(p)
            w = wall(out, max(h, 0.0)) if h > rim(out) - 0.002 else None
            if w is not None and r > w - 0.002:
                to[i] = draw_in(p, r - w + 0.002)
        hair.move(to)
        for _ in range(30):
            bad = {i for p, t in hair.samples() if self.through_hat(hat, up, p) > 0.0 for i in t}
            if not bad:
                return
            hair.move({i: draw_in(hair.points[i], 0.0015) for i in bad})

    # ------------------------------------------------------------------ shoes and trousers

    def trousers(self, p, down=0.0):
        """How far from the shin a place is, how far the inner and the outer side of the cloth round it are (None: there is none
        at this height), and the way out."""
        side = "l" if p.x > 0.0 else "r"
        knee, ankle = self.joint["calf_" + side], self.joint["foot_" + side]
        z = p.z - down
        shin = ankle.lerp(knee, max(0.0, (z - ankle.z) / (knee.z - ankle.z)))
        shin.z = z
        out = Vector((p.x - shin.x, p.y - shin.y, 0.0))
        r = out.length
        out.normalize()
        cloth = [d for s in self.suits for d in s.hits(shin, out, LEG)]
        return r, (min(cloth), max(cloth)) if cloth else None, out

    def shoes_through_trousers(self):
        far = 0.0
        for shoe in self.shoes:
            for p, _ in shoe.samples():
                r, cloth, _ = self.trousers(p)
                if cloth:
                    far = max(far, r - cloth[1])
        return far * 1000.0

    def cut_in_trousers(self, shoe):
        """Cuts a shoe or its sock off a little above the hem."""
        shoe.cut({i for i, p in enumerate(shoe.points) if self.trousers(p)[1] and self.trousers(p, UP_THE_LEG)[1]})

    def hem_over_shoes(self, suit):
        """Lets the hem of the trousers fall over the shoes instead of ending inside them."""
        top = max(p.z for s in self.shoes for p in s.points) + 0.03

        def need(p):
            """How far the cloth has to come out at a place to lie over the shoe, and the way out."""
            r, _, out = self.trousers(p)
            start = p - out * r
            far = max([d for s in self.shoes for d in s.hits(start, out, LEG)] + [0.0])
            return far - r, out

        for _ in range(12):
            low, own = [], {}
            for p, t in suit.samples():
                if p.z > top:
                    continue
                by, _ = need(p)
                if by <= 0.0:
                    continue
                low.append((p, by + INSIDE))
                for i in t:
                    own[i] = max(own.get(i, 0.0), by + INSIDE)
            if not low:
                return
            near = KDTree(len(low))
            for k, (p, _) in enumerate(low):
                near.insert(Vector((p.x, p.y, p.z * 0.5)), k)
            near.balance()
            to = {}
            for i, p in enumerate(suit.points):
                if p.z > top + SPREAD * 2.0:
                    continue
                by = own.get(i, 0.0)
                # The crease runs up the leg twice as far as it goes round it.
                for _, k, d in near.find_range(Vector((p.x, p.y, p.z * 0.5)), SPREAD):
                    by = max(by, low[k][1] * (1.0 - smooth(SPREAD * 0.2, SPREAD, d)))
                if by > 0.0:
                    to[i] = p + self.trousers(p)[2] * by
            suit.move(to)

    # ------------------------------------------------------------------

    def measure(self):
        return {
            "hairUnderClothes": round(self.hair_under_clothes(), 1),
            "eyesBehindHair": round(max(self.eye_behind_hair(side) for side in (-1, 1)), 2),
            "scalpThroughHair": round(max([deep for deep, _, _, _ in self.scalp_through_hair()] + [0.0]) * 1000.0, 1),
            "hairThroughHat": round(self.hair_through_hat(), 1),
            "shoesThroughTrousers": round(self.shoes_through_trousers(), 1),
        }

    def repair(self):
        """Puts right what is at fault, and touches nothing else."""
        before = self.measure()
        for hair in self.hair:
            for side in (-1, 1):
                if self.eye_behind_hair(side) > LIMITS["eyesBehindHair"]:
                    self.clear_eye(hair, side)
            if before["hairUnderClothes"] > LIMITS["hairUnderClothes"]:
                self.lift_hair(hair)
                self.hang_on_clothes(hair)
            if before["hairThroughHat"] > LIMITS["hairThroughHat"]:
                for hat in self.hats:
                    self.put_on_hat(hair, hat)
        if before["scalpThroughHair"] > LIMITS["scalpThroughHair"]:
            self.sink_scalp()
        if before["shoesThroughTrousers"] > LIMITS["shoesThroughTrousers"]:
            for shoe in self.shoes:
                self.cut_in_trousers(shoe)
            for suit in self.suits:
                self.hem_over_shoes(suit)
        return before, self.measure()


def faults(measured):
    return [f"{what} {measured[what]} (at most {most})" for what, most in LIMITS.items() if measured[what] > most]


def load(folder, name):
    """A model that has been built, as the game gets it."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + ".fbx"), use_anim=False)
    with open(os.path.join(folder, name + ".json")) as f:
        parts = json.load(f)["parts"]
    armature = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    return Figure(armature, [(bpy.data.objects[p["mesh"]], p["kind"]) for p in parts if p["lod"] == 0])


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    names = argv[1:] or sorted(f[:-4] for f in os.listdir(argv[0]) if f.endswith(".fbx"))
    wrong = 0
    for name in names:
        measured = load(argv[0], name).measure()
        bad = faults(measured)
        wrong += bool(bad)
        print(f"{'FAULT' if bad else 'FITS '} {name}: " + ", ".join(f"{k} {v}" for k, v in measured.items()))
    # Blender ends well after an exception in a script unless it is told otherwise.
    sys.stdout.flush()
    if wrong:
        os._exit(1)


if __name__ == "__main__":
    main()
