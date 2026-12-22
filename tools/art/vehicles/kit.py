"""Shapes, unwrapping, baking and export for the vehicles built by script (tools/art/vehicles/build.py runs this inside
Blender 4.2; nothing here is for the system's Python).

A model is a set of named parts (a buggy's body, a wheel, its steering wheel) of items: simple shapes, each of one surface
("paint", "rubber", …; paint.py says what each looks like), in metres, x to the right, y ahead and z up, which the glTF
exporter turns into the game's x right, y up, -z ahead. Every item is unwrapped in metres and packed into one picture for
the whole model; an item placed again (a second seat, twelve bolts) shares the first one's place in it. What bakes from
the shapes is only facts about them (where each point is, which way it faces, how deep in a corner it sits, how its edges
round); paint.py makes the pictures from those.
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

SURFACES = ["", "paint", "paint2", "frame", "steel", "zinc", "rust", "rubber", "vinyl", "vinyl2", "plastic", "alloy", "rim", "lens", "redlens",
            "amberlens", "chrome", "mirror", "gauge", "strap", "can", "mesh", "tread", "wood", "plank", "glass", "cloth", "glove", "sleeve", "hose",
            "grime", "number", "roof", "white", "concrete", "disc", "extinguisher", "chequer", "sheet", "blade", "seatcloth",
            "roadtread", "boards", "deck", "yellow", "oldglass", "skin", "cap", "bluelens", "brick"]
# What a face's vertex colour tells the shader: red lights with the headlamps, green with the brakes, no blue: a number disc.
LAMPS = {None: (0.0, 0.0, 1.0), "head": (1.0, 0.0, 1.0), "tail": (0.0, 1.0, 1.0), "number": (0.0, 0.0, 0.0)}
TILES = 16  # a number disc's picture is this fraction of the whole's side, in a row along its top


def V(x, y=0.0, z=0.0):
    return Vector((x, y, z))


def number_disc(r, sides=14):
    """A disc facing +z that shows the vehicle's number: the shader moves its place along the row of numbers."""
    ring = [(math.cos(math.tau * k / sides), math.sin(math.tau * k / sides)) for k in range(sides)]
    item = Item([V(r * x, r * y, 0) for x, y in ring], [tuple(range(sides))], [[(x * r, y * r) for x, y in ring]], mat="number", lamp="number")
    item.tile = [[((0.5 + 0.485 * x) / TILES, 1.0 - (0.5 - 0.485 * y) / TILES) for x, y in ring]]
    return item


class Item:
    """One shape of one surface. verts: points; faces: index tuples, counter-clockwise from outside; uvs: per face a list of
    (u, v) in metres, or None to have it unwrapped; crease: faces meeting at more than so many degrees keep a hard edge."""

    def __init__(self, verts, faces, uvs=None, mat="paint", crease=38.0, weight=1.0, bevel=0.006, lamp=None):
        self.verts = [Vector(p) for p in verts]
        self.faces = [tuple(f) for f in faces]
        self.uvs = uvs
        self.mat = mat
        self.crease = crease
        self.weight = weight
        self.bevel = bevel
        self.lamp = lamp
        self.master = None
        self.flipped = False
        self.tile = None  # a number disc's fixed place in the picture
        self.aside = None  # faces that show another face's place in the picture (a flag each), or None

    def copy(self):
        i = Item(self.verts, self.faces, self.uvs, self.mat, self.crease, self.weight, self.bevel, self.lamp)
        i.master = self.master
        i.flipped = self.flipped
        i.aside = self.aside
        return i

    def put(self, matrix):
        self.verts = [matrix @ p for p in self.verts]
        if matrix.determinant() < 0:
            self.faces = [tuple(reversed(f)) for f in self.faces]
            if self.uvs:
                self.uvs = [list(reversed(u)) for u in self.uvs]
            self.flipped = not self.flipped
        return self

    def at(self, x=0.0, y=0.0, z=0.0):
        return self.put(Matrix.Translation(Vector(x) if isinstance(x, (tuple, list, Vector)) else V(x, y, z)))

    def turn(self, axis, degrees):
        return self.put(Matrix.Rotation(math.radians(degrees), 4, axis))

    def scale(self, x=1.0, y=1.0, z=1.0):
        return self.put(Matrix.Diagonal((x, y, z, 1.0)))

    def set(self, **k):
        for name, value in k.items():
            setattr(self, name, value)
        return self

    def tris(self):
        return sum(len(f) - 2 for f in self.faces)


def moved(x=0.0, y=0.0, z=0.0):
    return Matrix.Translation(V(x, y, z))


def turned(axis, degrees):
    return Matrix.Rotation(math.radians(degrees), 4, axis)


MIRROR_X = Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0))
MIRROR_Y = Matrix.Diagonal((1.0, -1.0, 1.0, 1.0))
HALF_TURN = Matrix.Rotation(math.pi, 4, "Z")


class Part:
    """A named part: its items, in its own frame."""

    def __init__(self, name):
        self.name = name
        self.items = []

    def add(self, *items):
        for item in items:
            for i in item if isinstance(item, (list, tuple)) else [item]:
                self.items.append(i)
        return items[0] if len(items) == 1 else items

    def again(self, item, *matrices):
        """The item (or items) placed again, sharing the first one's place in the picture."""
        made = []
        for matrix in matrices:
            for i in item if isinstance(item, (list, tuple)) else [item]:
                c = i.copy()
                c.master = i.master or i
                c.put(matrix)
                self.items.append(c)
                made.append(c)
        return made

    def both(self, *items):
        """Added, and mirrored to the other side (left to right)."""
        self.add(*items)
        for item in items:
            self.again(item, MIRROR_X)
        return items[0] if len(items) == 1 else items

    def tris(self):
        return sum(i.tris() for i in self.items)


# ---- Shapes ----

def _from_bmesh(bm, **k):
    bm.verts.index_update()
    item = Item([v.co.copy() for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces], **k)
    bm.free()
    return item


def box(sx, sy, sz, mat="paint", chamfer=0.0, segments=1, drop=(), **k):
    """A box about the origin, its edges cut by chamfer metres in so many steps; drop: sides left out ("-z" for its bottom)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
    if drop:
        sides = {"+x": V(1), "-x": V(-1), "+y": V(0, 1), "-y": V(0, -1), "+z": V(0, 0, 1), "-z": V(0, 0, -1)}
        gone = [f for f in bm.faces if any(f.normal.dot(sides[d]) > 0.99 for d in drop)]
        bmesh.ops.delete(bm, geom=gone, context="FACES")
    if chamfer > 0:
        edges = [e for e in bm.edges if len(e.link_faces) == 2]
        bmesh.ops.bevel(bm, geom=edges, offset=min(chamfer, 0.49 * min(sx, sy, sz)), segments=segments, profile=0.5, affect="EDGES")
    k.setdefault("crease", 38.0 if segments == 1 else 60.0)
    return _from_bmesh(bm, mat=mat, **k)


def panel(outline, thick, mat="paint", holes=(), backs=True, own=False, **k):
    """A flat plate in the x-y plane, thick metres through about z = 0: a counter-clockwise outline with holes cut in it.
    Its back shows the front's place in the picture, and a thin plate's rim a line just inside the front's edge (own: each
    has its own)."""
    loops = [[Vector((p[0], p[1], 0.0)) for p in outline]] + [[Vector((p[0], p[1], 0.0)) for p in reversed(h)] for h in holes]
    flat = [p for loop in loops for p in loop]
    tris = tessellate_polygon(loops)
    n = len(flat)
    verts = [p + V(0, 0, thick * 0.5) for p in flat] + [p - V(0, 0, thick * 0.5) for p in flat]
    faces, uvs, aside = [], [], []
    for a, b, c in tris:
        if (flat[b] - flat[a]).cross(flat[c] - flat[a]).z < 0:
            a, b, c = a, c, b
        faces.append((a, b, c))
        uvs.append([(flat[i].x, flat[i].y) for i in (a, b, c)])
        aside.append(False)
        if backs:
            faces.append((c + n, b + n, a + n))
            uvs.append([(-flat[i].x, flat[i].y + 100.0) if own else (flat[i].x, flat[i].y) for i in (c, b, a)])
            aside.append(not own)
    start = 0
    small = min(max(p[i] for p in outline) - min(p[i] for p in outline) for i in (0, 1))
    borrowed = thick < 0.035 and not own
    for li, loop in enumerate(loops):
        run = 0.0
        # Which way is into the plate at each corner: left of the way round.
        inward = []
        for i in range(len(loop)):
            d0, d1 = (loop[i] - loop[i - 1]).normalized(), (loop[(i + 1) % len(loop)] - loop[i]).normalized()
            m = V(-d0.y, d0.x) + V(-d1.y, d1.x)
            inward.append(m.normalized() if m.length > 1e-6 else V(-d0.y, d0.x))
        near, far = min(0.011, small * 0.1), min(0.011 + thick * 0.8, small * 0.2)
        for i in range(len(loop)):
            j = (i + 1) % len(loop)
            a, b = start + i, start + j
            step = (loop[j] - loop[i]).length
            faces.append((a, a + n, b + n, b))
            if borrowed:
                uvs.append([tuple((loop[c] + inward[c] * w)[:2]) for c, w in ((i, near), (i, far), (j, far), (j, near))])
            else:
                base = 200.0 + 10.0 * li
                uvs.append([(run, base + thick), (run, base), (run + step, base), (run + step, base + thick)])
            aside.append(borrowed)
            run += step
        start += len(loop)
    item = Item(verts, faces, uvs, mat=mat, **k)
    item.aside = aside
    return item


def rounded(points, radius, steps=3):
    """An outline with its corners rounded; radius one number, or one a corner."""
    out = []
    n = len(points)
    for i, p in enumerate(points):
        r = radius[i] if isinstance(radius, (list, tuple)) else radius
        p = Vector((p[0], p[1]))
        a, b = Vector(points[i - 1][:2]), Vector(points[(i + 1) % n][:2])
        ia, ib = (a - p), (b - p)
        la, lb = ia.length, ib.length
        if r <= 0 or la < 1e-6 or lb < 1e-6:
            out.append((p.x, p.y))
            continue
        ia, ib = ia / la, ib / lb
        half = math.acos(max(-1.0, min(1.0, ia.dot(ib)))) * 0.5
        if half > math.radians(87):
            out.append((p.x, p.y))
            continue
        cut = min(r / math.tan(half), 0.49 * la, 0.49 * lb)
        rr = cut * math.tan(half)
        middle = p + (ia + ib).normalized() * (rr / math.sin(half))
        s, e = p + ia * cut - middle, p + ib * cut - middle
        turn = s.angle_signed(e)
        for k in range(steps + 1):
            q = s.copy()
            q.rotate(Matrix.Rotation(-turn * k / steps, 2))
            out.append((middle.x + q.x, middle.y + q.y))
    return out


def circle(x, y, r, n=16, start=0.0):
    return [(x + r * math.cos(start + math.tau * i / n), y + r * math.sin(start + math.tau * i / n)) for i in range(n)]


def rect(x0, y0, x1, y1, r=0.0, steps=3):
    pts = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    return rounded(pts, r, steps) if r > 0 else pts


def arc(cx, cy, r, a0, a1, n):
    """Points along an arc (degrees, counter-clockwise if a1 > a0)."""
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def side(item):
    """A plate drawn in (y, z) stood up facing +x."""
    return item.put(Matrix(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1))))


def front(item):
    """A plate drawn in (x, z) stood up facing -y (the back of a vehicle); turn it half round for the front."""
    return item.put(Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))


def nose(item):
    """A plate drawn in (-x, z), stood up facing +y (seen from ahead it reads left to right)."""
    return item.put(Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))


def bend(points, radius, steps=3):
    """A path in space with its corners rounded."""
    pts = [Vector(p) for p in points]
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        p, a, b = pts[i], pts[i - 1], pts[i + 1]
        ia, ib = (a - p), (b - p)
        la, lb = ia.length, ib.length
        ia, ib = ia / la, ib / lb
        half = ia.angle(ib) * 0.5
        if half > math.radians(86):
            out.append(p)
            continue
        cut = min(radius / math.tan(half), 0.48 * la, 0.48 * lb)
        rr = cut * math.tan(half)
        middle = p + (ia + ib).normalized() * (rr / math.sin(half))
        s, e = p + ia * cut - middle, p + ib * cut - middle
        for k in range(steps + 1):
            out.append(middle + s.slerp(e, k / steps).normalized() * rr)  # (slerp gives unit vectors)
    out.append(pts[-1])
    return out


def tube(points, r, mat="frame", sides=8, radius=0.0, steps=3, caps=True, closed=False, taper=None, squash=1.0, **k):
    """A round bar along a path, its corners bent to radius. taper: the radius at each point as a share of r."""
    pts = bend(points, radius, steps) if radius > 0 else [Vector(p) for p in points]
    n = len(pts)
    along = []
    for i in range(n):
        a = pts[i - 1] if i > 0 or closed else pts[i]
        b = pts[(i + 1) % n] if i < n - 1 or closed else pts[i]
        d = b - a
        along.append(d.normalized() if d.length > 1e-9 else V(0, 0, 1))
    up = V(0, 0, 1) if abs(along[0].z) < 0.9 else V(1, 0, 0)
    x = along[0].cross(up).normalized()
    frames = []
    for i in range(n):
        if i > 0:
            axis = along[i - 1].cross(along[i])
            if axis.length > 1e-7:
                x = Matrix.Rotation(along[i - 1].angle(along[i]), 3, axis.normalized()) @ x
        x = (x - along[i] * x.dot(along[i])).normalized()
        frames.append((x.copy(), along[i].cross(x).normalized()))
    verts, faces, uvs = [], [], []
    run, runs = 0.0, []
    for i in range(n):
        if i > 0:
            run += (pts[i] - pts[i - 1]).length
        runs.append(run)
        rr = r * (taper[min(i, len(taper) - 1)] if taper else 1.0)
        for s in range(sides):
            a = math.tau * s / sides
            verts.append(pts[i] + frames[i][0] * (math.cos(a) * rr) + frames[i][1] * (math.sin(a) * rr * squash))
    ring = math.tau * r
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        v1 = runs[j] if j > i else run + (pts[0] - pts[-1]).length
        for s in range(sides):
            t = (s + 1) % sides
            faces.append((i * sides + s, i * sides + t, j * sides + t, j * sides + s))
            uvs.append([(ring * s / sides, runs[i]), (ring * (s + 1) / sides, runs[i]), (ring * (s + 1) / sides, v1), (ring * s / sides, v1)])
    if caps and not closed:
        for i, flip in ((0, True), (n - 1, False)):
            loop = [i * sides + s for s in range(sides)]
            flat = [(300.0 + 10 * i + r * math.cos(math.tau * s / sides), r * math.sin(math.tau * s / sides)) for s in range(sides)]
            if flip:
                loop.reverse()
                flat.reverse()
            faces.append(tuple(loop))
            uvs.append(flat)
    k.setdefault("crease", 62.0)
    return Item(verts, faces, uvs, mat=mat, **k)


def lathe(profile, segments, mat="paint", start=0.0, sweep=360.0, **k):
    """Turned about z: (radius, z) points, walked so the outside is on their right (bottom to top for an outer wall)."""
    n = len(profile)
    whole = abs(sweep) >= 359.9
    around = segments if whole else segments + 1
    verts, index = [], []
    for r, z in profile:
        if r < 1e-6:
            index.append([len(verts)] * around)
            verts.append(V(0, 0, z))
            continue
        index.append([len(verts) + s for s in range(around)])
        for s in range(around):
            a = math.radians(start + sweep * s / segments)
            verts.append(V(r * math.cos(a), r * math.sin(a), z))
    faces, uvs = [], []
    run, strip = 0.0, 0
    was_flat = None
    for i in range(n - 1):
        (r0, z0), (r1, z1) = profile[i], profile[i + 1]
        dr, dz = r1 - r0, z1 - z0
        length = math.hypot(dr, dz)
        if length < 1e-7:
            continue
        flat = abs(dz) < abs(dr) * 0.8
        if flat != was_flat:
            strip += 1
        was_flat = flat
        rm = max(r0, r1)
        for s in range(segments):
            t = (s + 1) % around
            a0, a1 = math.radians(start + sweep * s / segments), math.radians(start + sweep * (s + 1) / segments)
            quad = (index[i][s], index[i][t], index[i + 1][t], index[i + 1][s])
            if flat:
                m = -1.0 if dr > 0 else 1.0  # seen from outside: a face looking down reads mirrored
                uv = [(m * r * math.cos(a) + 20.0 * strip, r * math.sin(a) + 500.0) for r, a in ((r0, a0), (r0, a1), (r1, a1), (r1, a0))]
            else:
                uv = [(rm * a0, run + 20.0 * strip), (rm * a1, run + 20.0 * strip), (rm * a1, run + length + 20.0 * strip), (rm * a0, run + length + 20.0 * strip)]
            keep = [c for c in range(4) if quad[c] != quad[c - 1]]
            if len(keep) < 3:
                continue
            faces.append(tuple(quad[c] for c in keep))
            uvs.append([uv[c] for c in keep])
        run += length
    k.setdefault("crease", 42.0)
    return Item(verts, faces, uvs, mat=mat, **k)


def cylinder(r, h, segments=12, mat="steel", top=True, bottom=True, chamfer=0.0, **k):
    c = min(chamfer, r * 0.5, h * 0.4)
    profile = ([(0, -h / 2)] if bottom else []) + ([(r - c, -h / 2)] if c else []) + [(r, -h / 2 + c), (r, h / 2 - c)] + ([(r - c, h / 2)] if c else []) + ([(0, h / 2)] if top else [])
    return lathe(profile, segments, mat, **k)


def grid(fn, nu, nv, mat="paint", thick=0.0, rim=True, flip=False, own=False, **k):
    """A curved sheet: fn(u, v) for u, v in 0…1 gives its points; with thickness, a back and a rim. Its outside is where
    u × v points (or the other way, flipped). Its back shows the front's place in the picture, or has its own."""
    pts = [[Vector(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]

    def widths(a, b):
        return (a - b).length

    lu = [0.0]
    for i in range(nu):
        lu.append(lu[-1] + sum(widths(pts[i + 1][j], pts[i][j]) for j in range(nv + 1)) / (nv + 1))
    lv = [0.0]
    for j in range(nv):
        lv.append(lv[-1] + sum(widths(pts[i][j + 1], pts[i][j]) for i in range(nu + 1)) / (nu + 1))
    w = nv + 1
    verts = [p for row in pts for p in row]
    faces, uvs = [], []

    def quad(a, b, c, d, uv):
        faces.append((a, b, c, d) if not flip else (d, c, b, a))
        uvs.append(uv if not flip else list(reversed(uv)))

    for i in range(nu):
        for j in range(nv):
            quad(i * w + j, (i + 1) * w + j, (i + 1) * w + j + 1, i * w + j + 1,
                 [(lu[i], lv[j]), (lu[i + 1], lv[j]), (lu[i + 1], lv[j + 1]), (lu[i], lv[j + 1])])
    if thick > 0:
        normals = [Vector((0, 0, 0)) for _ in verts]
        for f in faces:
            nrm = (verts[f[1]] - verts[f[0]]).cross(verts[f[2]] - verts[f[0]])
            for i in f:
                normals[i] += nrm
        base = len(verts)
        verts += [p - (nrm.normalized() if nrm.length > 0 else nrm) * thick for p, nrm in zip(list(verts), normals)]
        for f, uv in list(zip(faces, uvs)):
            faces.append(tuple(base + i for i in reversed(f)))
            uvs.append([(-u, v + 50.0) for u, v in reversed(uv)] if own else list(reversed(uv)))
        if rim:
            loop = [i * w for i in range(nu + 1)] + [nu * w + j for j in range(1, nv + 1)] + [i * w + nv for i in range(nu - 1, -1, -1)] + [j for j in range(nv - 1, 0, -1)]
            run = 0.0
            for a, b in zip(loop, loop[1:] + loop[:1]):
                step = (verts[b] - verts[a]).length
                f = (a, a + base, b + base, b)
                uv = [(run, 100.0 + thick), (run, 100.0), (run + step, 100.0), (run + step, 100.0 + thick)]
                faces.append(f if not flip else tuple(reversed(f)))
                uvs.append(uv if not flip else list(reversed(uv)))
                run += step
    k.setdefault("crease", 45.0)
    item = Item(verts, faces, uvs, mat=mat, **k)
    if thick > 0 and not own:
        item.aside = [nu * nv <= i < 2 * nu * nv for i in range(len(faces))]  # (the back shows the front's place in the picture)
    return item


def loft(sections, mat="paint", closed=True, caps=True, flip=False, **k):
    """A skin over cross-sections (lists of as many points each); counter-clockwise ones along +axis face outwards."""
    n, m = len(sections), len(sections[0])
    verts = [Vector(p) for s in sections for p in s]
    faces, uvs = [], []
    runs = [0.0]
    for i in range(1, n):
        runs.append(runs[-1] + sum((Vector(a) - Vector(b)).length for a, b in zip(sections[i], sections[i - 1])) / m)
    around = [0.0]
    big = max(sections, key=lambda s: sum((Vector(a) - Vector(b)).length for a, b in zip(s, s[1:])))
    for j in range(m):
        around.append(around[-1] + (Vector(big[(j + 1) % m]) - Vector(big[j])).length)
    for i in range(n - 1):
        for j in range(m if closed else m - 1):
            q = (j + 1) % m
            f = (i * m + j, i * m + q, (i + 1) * m + q, (i + 1) * m + j)
            uv = [(around[j], runs[i]), (around[j + 1], runs[i]), (around[j + 1], runs[i + 1]), (around[j], runs[i + 1])]
            if len(set(tuple(round(c, 6) for c in verts[x]) for x in f)) < 3:
                continue
            faces.append(f if not flip else tuple(reversed(f)))
            uvs.append(uv if not flip else list(reversed(uv)))
    item = Item(verts, faces, uvs, mat=mat, **k)
    if caps and closed:
        for i, back in ((0, not flip), (n - 1, flip)) if caps != "end" else ((n - 1, flip),):
            loop = [i * m + j for j in range(m)]
            if back:
                loop.reverse()
            pts = [verts[a] for a in loop]
            c = sum(pts, Vector()) / m
            nrm = sum(((a - c).cross(b - c) for a, b in zip(pts, pts[1:] + pts[:1])), Vector())
            x = (pts[1] - pts[0]).normalized()
            y = nrm.normalized().cross(x)
            item.faces.append(tuple(loop))
            item.uvs.append([(400.0 + 10 * i + (p - c).dot(x), (p - c).dot(y)) for p in pts])
    return item


def bolt(r=0.009, h=0.007, mat="zinc", sides=6):
    """A hexagon head standing on z = 0."""
    return loft([[V(r * math.cos(math.tau * k / sides), r * math.sin(math.tau * k / sides), z) for k in range(sides)] for z in (0.0, h)], mat, caps="end", crease=20.0, bevel=0.002)


# ---- Unwrapping, packing and baking ----

def _grow(item, limit=55.0):
    """UVs in metres for an item without any: its faces grown into patches that face much the same way, each laid flat on
    its own plane, upright where it stands (v up)."""
    n = len(item.faces)
    normals, areas = [], []
    for f in item.faces:
        p = [item.verts[i] for i in f]
        nrm = sum(((p[i] - p[0]).cross(p[i + 1] - p[0]) for i in range(1, len(p) - 1)), Vector())
        areas.append(nrm.length * 0.5)
        normals.append(nrm.normalized() if nrm.length > 1e-12 else V(0, 0, 1))
    by_edge = {}
    for fi, f in enumerate(item.faces):
        for a, b in zip(f, f[1:] + f[:1]):
            by_edge.setdefault((min(a, b), max(a, b)), []).append(fi)
    near = [set() for _ in range(n)]
    for faces in by_edge.values():
        for a in faces:
            near[a].update(x for x in faces if x != a)
    cos = math.cos(math.radians(limit))
    group = [-1] * n
    uvs = [None] * n
    groups = 0
    for seed in sorted(range(n), key=lambda i: -areas[i]):
        if group[seed] >= 0:
            continue
        axis = normals[seed]
        up = V(0, 0, 1) if abs(axis.z) < 0.8 else V(0, 1, 0)
        u = up.cross(axis).normalized()
        v = axis.cross(u)
        stack = [seed]
        group[seed] = groups
        while stack:
            f = stack.pop()
            uvs[f] = [(item.verts[i].dot(u) + 100.0 * groups, item.verts[i].dot(v)) for i in item.faces[f]]
            for x in near[f]:
                if group[x] < 0 and normals[x].dot(axis) > cos:
                    group[x] = groups
                    stack.append(x)
        groups += 1
    item.uvs = uvs


def _lay_out(uv, faces, size, margin):
    """Places the picture's islands (faces, corner by corner in uv, sharing corners' indices) side by side on it, each kept
    upright or on its side, at the largest scale they all fit at: tallest first, each as low as it will go. What's too long
    for the picture at that scale is drawn shorter along its length (a long rail a lot, a broad side a little)."""
    parent = list(range(max(max(f) for f in faces) + 1))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for f in faces:
        for i in f[1:]:
            a, b = find(f[0]), find(i)
            if a != b:
                parent[a] = b
    island = np.array([find(f[0]) for f in faces for _ in f])
    names, island = np.unique(island, return_inverse=True)
    low, high = np.full((len(names), 2), 1e9), np.full((len(names), 2), -1e9)
    np.minimum.at(low, island, uv)
    np.maximum.at(high, island, uv)
    sides = high - low
    cell = 2  # pixels
    cells = size // cell
    room = size - margin - cell
    most = np.where(sides.min(1) < 0.25, 5.0, 1.5)  # how much shorter each may be drawn

    def place(scale):
        """Every island's corner in cells and whether it's turned, or None if they don't fit."""
        if (sides.max(1) * scale > room * most).any():
            return None
        need = np.ceil((np.minimum(sides * scale, room) + margin) / cell).astype(int)
        # Laid on their long sides: the row's heights are then alike.
        flat = need.max(1)
        if flat.max() > cells:
            return None
        order = np.lexsort((-flat, -need.min(1)))
        line = np.zeros(cells, dtype=np.int32)  # how high it's filled at each column
        spots, turns = np.zeros((len(names), 2), dtype=int), np.zeros(len(names), dtype=bool)
        for k in order:
            best = None
            for w, h in {(need[k].max(), need[k].min()), (need[k].min(), need[k].max())}:
                tops = np.lib.stride_tricks.sliding_window_view(line, w).max(1)
                x = int(tops.argmin())
                y = int(tops[x])
                if y + h <= cells and (best is None or y + h < best[0]):
                    best = (y + h, x, y, w, h)
            if best is None:
                return None
            _, x, y, w, h = best
            line[x : x + w] = y + h
            spots[k] = (x, y)
            turns[k] = (w > h) != (need[k][0] > need[k][1]) and need[k][0] != need[k][1]
        return spots, turns

    bottom, top, kept = 1.0, (room * most / np.maximum(sides.max(1), 1e-6)).min(), None
    for _ in range(16):
        scale = (bottom * top) ** 0.5
        found = place(scale)
        if found:
            bottom, kept = scale, (scale, *found)
        else:
            top = scale
    scale, spots, turns = kept
    drawn = np.minimum(sides * scale, room)
    q = (uv - low[island]) * (drawn / np.maximum(sides, 1e-9))[island]
    turned_ones = turns[island]
    out = np.where(turned_ones[:, None], np.stack([drawn[island][:, 1] - q[:, 1], q[:, 0]], 1), q)
    return ((out + spots[island] * cell + margin * 0.5) / size).astype(np.float32)


class Model:
    def __init__(self, name, parts, size=2048, margin=5):
        self.name = name
        self.parts = parts
        self.size = size
        self.margin = margin

    def build(self):
        """The parts as Blender objects, unwrapped and packed."""
        bpy.ops.object.select_all(action="SELECT")
        bpy.ops.object.delete()
        masters = [i for p in self.parts for i in p.items if i.master is None and i.tile is None]
        for p in self.parts:
            for i in p.items:
                if i.tile is not None:
                    i.packed = i.tile
        for item in masters:
            if item.uvs is None:
                _grow(item)
        for p in self.parts:
            for i in p.items:
                if i.master is not None:
                    # The same faces in the same order, but a mirrored copy's are walked the other way round.
                    i.uvs = [list(u) for u in i.master.uvs]
                    if i.flipped != i.master.flipped:
                        i.uvs = [list(reversed(u)) for u in i.uvs]
        self._pack(masters)
        for p in self.parts:
            for i in p.items:
                if i.master is not None:
                    i.packed = [list(reversed(u)) for u in i.master.packed] if i.flipped != i.master.flipped else i.master.packed
        self.objects = {p.name: self._object(p, k) for k, p in enumerate(self.parts)}
        return self.objects

    def _pack(self, masters):
        verts, faces, uvs = [], [], []
        for item in masters:
            s = item.weight
            for fi, (f, uv) in enumerate(zip(item.faces, item.uvs)):
                if item.aside and item.aside[fi]:
                    continue
                faces.append(tuple(range(len(verts), len(verts) + len(f))))
                verts.extend((0.0, 0.0, 0.0) for _ in f)
                uvs.extend((u * s, v * s) for u, v in uv)
        # Islands: faces sharing an edge in the picture. Vertices are joined where their (item, uv) agree.
        keys, joined, remap = {}, [], []
        owner = []
        for k, item in enumerate(masters):
            owner.extend([k] * sum(len(f) for fi, f in enumerate(item.faces) if not (item.aside and item.aside[fi])))
        for i, (u, v) in enumerate(uvs):
            key = (owner[i], round(u, 5), round(v, 5))
            if key not in keys:
                keys[key] = len(joined)
                joined.append((u, v, owner[i] * 0.01))
            remap.append(keys[key])
        polys = []
        for f in faces:
            p = [remap[i] for i in f]
            polys.append(p)
        clean, back = [], []
        for fi, p in enumerate(polys):
            if len(set(p)) == len(p):
                clean.append(p)
                back.append(fi)
        before = np.array([joined[i][:2] for p in clean for i in p], dtype=np.float32)
        after = _lay_out(before, clean, self.size, self.margin)
        if any(i.tile for p in self.parts for i in p.items):
            after *= 1.0 - 1.0 / TILES  # the top row is the numbers'
        # The scale it was all packed at (picture sides a metre), from the longest edges.
        d0 = np.linalg.norm(before[1:] - before[:-1], axis=1)
        d1 = np.linalg.norm(after[1:] - after[:-1], axis=1)
        ratios = d1[d0 > 0.05] / d0[d0 > 0.05]
        self.sides_per_m = float(np.median(ratios))
        placed = {}
        loop = 0
        for fi, p in zip(back, clean):
            placed[fi] = [tuple(after[loop + c]) for c in range(len(p))]
            loop += len(p)
        fi = 0
        for item in masters:
            item.packed = []
            for k, f in enumerate(item.faces):
                if item.aside and item.aside[k]:
                    item.packed.append(None)
                    continue
                item.packed.append(placed.get(fi) or [(0.0, 0.0)] * len(f))
                fi += 1
            if item.aside and any(item.aside):
                # Where the front's metres went, applied to the faces that borrow it.
                flat = np.array([[u, v, 1.0] for a, uv in zip(item.aside, item.uvs) if not a for u, v in uv if v < 50])
                there = np.array([q for a, uv, pk in zip(item.aside, item.uvs, item.packed) if not a for (u, v), q in zip(uv, pk) if v < 50])
                fit, *_ = np.linalg.lstsq(flat, there, rcond=None)
                for k, uv in enumerate(item.uvs):
                    if item.aside[k]:
                        item.packed[k] = [tuple(np.array([u, v, 1.0]) @ fit) for u, v in uv]
        used = 0.0
        for uv in placed.values():
            used += abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(uv, uv[1:] + uv[:1]))) * 0.5
        print(f"PACK {self.name}: {len(clean)} faces, {self.sides_per_m * self.size:.0f} px/m at weight 1, {used * 100:.0f} % of the picture used")

    def _object(self, part, index):
        verts, faces = [], []
        uv, uv2, sharp_pairs = [], [], set()
        attrs = {"surface": [], "seed": [], "weight": [], "round": [], "copy": []}
        lamps = []
        for item in part.items:
            base = len(verts)
            verts.extend(item.verts)
            normals = []
            for f in item.faces:
                p = [item.verts[i] for i in f]
                nrm = sum(((p[i] - p[0]).cross(p[i + 1] - p[0]) for i in range(1, len(p) - 1)), Vector())
                normals.append(nrm.normalized() if nrm.length > 1e-14 else V(0, 0, 1))
            edges = {}
            for fi, f in enumerate(item.faces):
                for a, b in zip(f, f[1:] + f[:1]):
                    edges.setdefault((min(a, b), max(a, b)), []).append(fi)
            cos = math.cos(math.radians(item.crease))
            for (a, b), fs in edges.items():
                if len(fs) == 2 and normals[fs[0]].dot(normals[fs[1]]) < cos:
                    sharp_pairs.add((base + a, base + b))
            master = item.master or item
            seed = (sum(ord(c) * (k + 3) for k, c in enumerate(master.mat)) * 37 + int(sum(abs(p.x) + 2 * abs(p.y) + 3 * abs(p.z) for p in master.verts[:4]) * 1000)) % 997 / 997.0
            for fi, (f, pk, m) in enumerate(zip(item.faces, item.packed, item.uvs)):
                faces.append(tuple(base + i for i in f))
                uv.extend(pk)
                uv2.extend(m)
                attrs["surface"].append(SURFACES.index(item.mat) / 64.0)
                attrs["seed"].append(seed)
                attrs["weight"].append(item.weight)
                attrs["round"].append(item.bevel)
                attrs["copy"].append(0.0 if item.master is None and item.tile is None and not (master.aside and master.aside[fi]) else 1.0)
                lamps.extend([(*LAMPS[item.lamp], 1.0)] * len(f))
        mesh = bpy.data.meshes.new(part.name)
        mesh.from_pydata([tuple(v) for v in verts], [], faces)
        if len(mesh.polygons) != len(faces):
            raise SystemExit(f"{part.name}: faces were dropped")
        for name, values in (("UVMap", uv), ("Metres", uv2)):
            layer = mesh.uv_layers.new(name=name)
            layer.data.foreach_set("uv", np.array(values, dtype=np.float32).ravel())
        for name, values in attrs.items():
            a = mesh.attributes.new(name, "FLOAT", "FACE")
            a.data.foreach_set("value", np.array(values, dtype=np.float32))
        colour = mesh.color_attributes.new("Lamps", "BYTE_COLOR", "CORNER")
        colour.data.foreach_set("color_srgb", np.array(lamps, dtype=np.float32).ravel())
        mesh.polygons.foreach_set("use_smooth", [True] * len(faces))
        hard = mesh.attributes.new("sharp_edge", "BOOLEAN", "EDGE")
        flags = [tuple(sorted(e.vertices)) in sharp_pairs for e in mesh.edges]
        hard.data.foreach_set("value", flags)
        mesh.update()
        o = bpy.data.objects.new(part.name, mesh)
        o["part"] = index
        bpy.context.collection.objects.link(o)
        return o

    # ---- What the pictures are made from ----

    def bake(self, folder, size, samples=16):
        """Bakes the facts about the shapes into <folder>/<name>.npy, a picture each."""
        os.makedirs(folder, exist_ok=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.render.threads_mode = "FIXED"
        scene.render.threads = int(os.environ.get("BLENDER_THREADS", "2"))
        scene.cycles.use_adaptive_sampling = False
        scene.render.bake.margin = 6
        scene.render.bake.margin_type = "EXTEND"
        material = bpy.data.materials.new("bake")
        material.use_nodes = True
        nodes, links = material.node_tree.nodes, material.node_tree.links
        nodes.clear()
        out = nodes.new("ShaderNodeOutputMaterial")
        emit = nodes.new("ShaderNodeEmission")
        picture = nodes.new("ShaderNodeTexImage")
        nodes.active = picture

        def attribute(name):
            node = nodes.new("ShaderNodeAttribute")
            node.attribute_name = name
            return node

        def pack3(a, b, c):
            node = nodes.new("ShaderNodeCombineXYZ")
            for slot, value in zip(("X", "Y", "Z"), (a, b, c)):
                if isinstance(value, float):
                    node.inputs[slot].default_value = value
                else:
                    links.new(value, node.inputs[slot])
            return node.outputs[0]

        def signed(vector, scale):
            node = nodes.new("ShaderNodeVectorMath")
            node.operation = "MULTIPLY_ADD"
            links.new(vector, node.inputs[0])
            node.inputs[1].default_value = (scale, scale, scale)
            node.inputs[2].default_value = (0.5, 0.5, 0.5)
            return node.outputs[0]

        coordinates = nodes.new("ShaderNodeTexCoord")
        geometry = nodes.new("ShaderNodeNewGeometry")
        bevel = nodes.new("ShaderNodeBevel")
        bevel.samples = 6
        links.new(attribute("round").outputs["Fac"], bevel.inputs["Radius"])
        shade = nodes.new("ShaderNodeAmbientOcclusion")
        shade.samples = 4
        shade.only_local = True
        shade.inputs["Distance"].default_value = 0.45
        metres = nodes.new("ShaderNodeUVMap")
        metres.uv_map = "Metres"
        info = nodes.new("ShaderNodeObjectInfo")
        principled = nodes.new("ShaderNodeBsdfPrincipled")
        links.new(bevel.outputs[0], principled.inputs["Normal"])
        # A face seen from behind shows bright: the game doesn't draw it.
        seen = nodes.new("ShaderNodeNewGeometry")
        glare = nodes.new("ShaderNodeEmission")
        glare.inputs["Color"].default_value = (1.0, 0.0, 0.8, 1.0)
        both = nodes.new("ShaderNodeMixShader")
        links.new(seen.outputs["Backfacing"], both.inputs[0])
        links.new(principled.outputs[0], both.inputs[1])
        links.new(glare.outputs[0], both.inputs[2])
        links.new(both.outputs[0], nodes["Material Output"].inputs["Surface"])
        passes = {
            "position": (signed(coordinates.outputs["Object"], 0.05), 1),
            "normal": (signed(geometry.outputs["Normal"], 0.5), 1),
            "bevel": (signed(bevel.outputs[0], 0.5), samples),
            "occlusion": (shade.outputs["AO"], samples),
            "facts": (pack3(attribute("surface").outputs["Fac"], attribute("seed").outputs["Fac"], info.outputs["Object Index"]), 1),
            "weight": (attribute("weight").outputs["Fac"], 1),
            "metres": (metres.outputs["UV"], 1),
        }
        # Each part bakes on its own first faces: copies stand aside, off the picture.
        bpy.ops.object.select_all(action="DESELECT")
        moved_uv = {}
        for o in self.objects.values():
            o.data.materials.clear()
            o.data.materials.append(material)
            o.pass_index = o["part"] + 1
            o.select_set(True)
            bpy.context.view_layer.objects.active = o
            layer = o.data.uv_layers["UVMap"]
            o.data.uv_layers.active = layer
            layer.active_render = True
            uv = np.empty(len(o.data.loops) * 2, dtype=np.float32)
            layer.data.foreach_get("uv", uv)
            moved_uv[o.name] = uv.copy()
            copies = np.empty(len(o.data.polygons), dtype=np.float32)
            o.data.attributes["copy"].data.foreach_get("value", copies)
            counts = np.empty(len(o.data.polygons), dtype=np.int32)
            o.data.polygons.foreach_get("loop_total", counts)
            aside = np.repeat(copies, counts)
            uv = uv.reshape(-1, 2)
            uv[:, 0] += aside * 3.0
            layer.data.foreach_set("uv", uv.ravel())
        for name, (socket, spp) in passes.items():
            image = bpy.data.images.new("bake_" + name, size, size, float_buffer=True, alpha=True)
            image.colorspace_settings.name = "Non-Color"
            image.generated_color = (0, 0, 0, 0)
            picture.image = image
            for link in list(emit.inputs["Color"].links):
                links.remove(link)
            links.new(socket, emit.inputs["Color"])
            links.new(emit.outputs[0], out.inputs["Surface"])
            scene.cycles.samples = spp
            bpy.ops.object.bake(type="EMIT", use_clear=True)
            self._save(image, folder, name)
        image = bpy.data.images.new("bake_tangent", size, size, float_buffer=True, alpha=True)
        image.colorspace_settings.name = "Non-Color"
        picture.image = image
        links.new(principled.outputs[0], out.inputs["Surface"])
        scene.cycles.samples = samples
        bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", use_clear=True)
        self._save(image, folder, "tangent")
        for o in self.objects.values():
            o.data.uv_layers["UVMap"].data.foreach_set("uv", moved_uv[o.name])
        with open(os.path.join(folder, "scale.txt"), "w") as f:
            f.write(f"{self.sides_per_m}\n" + "\n".join(p.name for p in self.parts))

    @staticmethod
    def _save(image, folder, name):
        size = image.size[0]
        px = np.empty(size * size * 4, dtype=np.float32)
        image.pixels.foreach_get(px)
        px = px.reshape(size, size, 4)[::-1]  # the first row at the top, as a picture file has it
        np.save(os.path.join(folder, name + ".npy"), px[..., :4].astype(np.float32))
        bpy.data.images.remove(image)

    def export(self, path):
        """The GLB, without its pictures (build.py puts those in): the picture's UVs, the same in metres, and the lamps."""
        material = bpy.data.materials.new("vehicle")
        material.use_nodes = True
        glass = bpy.data.materials.new("glass")
        glass.use_nodes = True
        bpy.ops.object.select_all(action="DESELECT")
        for o in self.objects.values():
            mesh = o.data
            mesh.materials.clear()
            mesh.materials.append(material)
            for name in ("surface", "seed", "weight", "round", "copy"):
                if name == "surface":
                    values = np.empty(len(mesh.polygons), dtype=np.float32)
                    mesh.attributes[name].data.foreach_get("value", values)
                mesh.attributes.remove(mesh.attributes[name])
            o.select_set(True)
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_animations=False, export_apply=False,
                                  export_normals=True, export_tangents=False, export_texcoords=True, export_vertex_color="ACTIVE", export_all_vertex_colors=True,
                                  export_materials="EXPORT", export_image_format="NONE")
        for p in self.parts:
            print(f"PART {p.name}: {p.tris()} triangles, {len(p.items)} items")

    # ---- A quick look, without the game ----

    def preview(self, path, views, size=(960, 540), samples=12, place=None):
        """Clay pictures of the model in its surfaces' plain colours, for judging the shapes while building them."""
        plain = {"paint": (0.75, 0.42, 0.05), "paint2": (0.1, 0.1, 0.11), "frame": (0.04, 0.045, 0.05), "steel": (0.35, 0.36, 0.38), "zinc": (0.5, 0.5, 0.52),
                 "rust": (0.2, 0.08, 0.03), "rubber": (0.03, 0.03, 0.03), "vinyl": (0.045, 0.045, 0.05), "vinyl2": (0.6, 0.3, 0.05), "plastic": (0.05, 0.05, 0.055),
                 "alloy": (0.5, 0.5, 0.5), "rim": (0.5, 0.5, 0.52), "lens": (0.8, 0.85, 0.9), "redlens": (0.6, 0.02, 0.02), "amberlens": (0.8, 0.3, 0.02),
                 "chrome": (0.7, 0.7, 0.7), "mirror": (0.6, 0.65, 0.7), "gauge": (0.02, 0.02, 0.02), "strap": (0.6, 0.1, 0.05), "can": (0.12, 0.16, 0.06),
                 "tread": (0.03, 0.03, 0.03), "glass": (0.05, 0.07, 0.08), "white": (0.8, 0.8, 0.78), "wood": (0.35, 0.2, 0.1), "plank": (0.25, 0.08, 0.05),
                 "glove": (0.1, 0.09, 0.07), "sleeve": (0.1, 0.13, 0.06), "roof": (0.12, 0.12, 0.12), "number": (0.85, 0.85, 0.8), "extinguisher": (0.6, 0.02, 0.02), "sheet": (0.7, 0.7, 0.68),
                 "boards": (0.32, 0.13, 0.08), "deck": (0.3, 0.24, 0.17), "yellow": (0.75, 0.5, 0.03), "concrete": (0.45, 0.44, 0.42), "cap": (0.08, 0.2, 0.35), "skin": (0.6, 0.6, 0.58),
                 "roadtread": (0.03, 0.03, 0.03), "disc": (0.5, 0.5, 0.5), "chequer": (0.25, 0.25, 0.26), "brick": (0.3, 0.12, 0.08)}
        scene = bpy.context.scene
        material = bpy.data.materials.new("clay")
        material.use_nodes = True
        nodes, links = material.node_tree.nodes, material.node_tree.links
        principled = nodes["Principled BSDF"]
        a = nodes.new("ShaderNodeAttribute")
        a.attribute_name = "clay"
        links.new(a.outputs["Color"], principled.inputs["Base Color"])
        bevel = nodes.new("ShaderNodeBevel")
        bevel.inputs["Radius"].default_value = 0.006
        links.new(bevel.outputs[0], principled.inputs["Normal"])
        # A face seen from behind shows bright: the game doesn't draw it.
        seen = nodes.new("ShaderNodeNewGeometry")
        glare = nodes.new("ShaderNodeEmission")
        glare.inputs["Color"].default_value = (1.0, 0.0, 0.8, 1.0)
        both = nodes.new("ShaderNodeMixShader")
        links.new(seen.outputs["Backfacing"], both.inputs[0])
        links.new(principled.outputs[0], both.inputs[1])
        links.new(glare.outputs[0], both.inputs[2])
        links.new(both.outputs[0], nodes["Material Output"].inputs["Surface"])
        principled.inputs["Roughness"].default_value = 0.45
        placed = []
        for name, o in self.objects.items():
            values = np.empty(len(o.data.polygons), dtype=np.float32)
            o.data.attributes["surface"].data.foreach_get("value", values)
            counts = np.empty(len(o.data.polygons), dtype=np.int32)
            o.data.polygons.foreach_get("loop_total", counts)
            table = np.array([(*plain.get(s, (0.4, 0.4, 0.4)), 1.0) for s in SURFACES], dtype=np.float32)
            colour = o.data.color_attributes.new("clay", "FLOAT_COLOR", "CORNER")
            colour.data.foreach_set("color", np.repeat(table[np.round(values * 64).astype(int)], counts, axis=0).ravel())
            o.data.materials.clear()
            o.data.materials.append(material)
            wanted = (place or {}).get(name)
            if wanted is not None:
                o.hide_render = True
                for m in wanted:
                    c = o.copy()
                    c.matrix_world = m
                    c.hide_render = False
                    bpy.context.collection.objects.link(c)
                    placed.append(c)
        ground = bpy.data.objects.new("ground", bpy.data.meshes.new("ground"))
        ground.data.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)])
        bpy.context.collection.objects.link(ground)
        world = scene.world or bpy.data.worlds.new("World")
        scene.world = world
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.72, 0.85, 1)
        world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy = 3.0
        sun.data.angle = 0.03
        sun.rotation_euler = (math.radians(48), 0, math.radians(35))
        bpy.context.collection.objects.link(sun)
        camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
        bpy.context.collection.objects.link(camera)
        scene.camera = camera
        scene.render.engine = "CYCLES"
        scene.cycles.samples = samples
        scene.cycles.use_denoising = True
        scene.cycles.max_bounces = 3
        scene.render.threads_mode = "FIXED"
        scene.render.threads = int(os.environ.get("BLENDER_THREADS", "2"))
        scene.view_settings.view_transform = "Standard"
        scene.render.resolution_x, scene.render.resolution_y = size
        scene.render.resolution_percentage = 100
        for k, (eye, look, fov) in enumerate(views):
            camera.location = eye
            camera.rotation_euler = (Vector(look) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
            camera.data.angle = math.radians(fov)
            camera.data.clip_start = 0.02
            scene.render.filepath = f"{path}{k}.png"
            bpy.ops.render.render(write_still=True)
        for o in placed + [ground, sun, camera]:
            bpy.data.objects.remove(o)
        for o in self.objects.values():
            o.hide_render = False
            o.data.color_attributes.remove(o.data.color_attributes["clay"])
