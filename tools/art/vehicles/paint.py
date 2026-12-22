"""The pictures of a vehicle built by script, made from what kit.py baked of its shapes and from CC0 photographs of surfaces
(ambientCG): colour, a tangent normal map, and one of masks (red: how much of the vehicle's own paint colour shows, green:
roughness, blue: metal). Paint is left near white where red is up, so the game can give each vehicle its own colour.

Plain numpy and Pillow, run by build.py. Everything works on the list of points of the picture a face covers: where each is
on the vehicle, which way it faces, how deep in a corner it sits, how sharp the edge it's on.
"""
import pathlib

import numpy as np
from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/opentype/inter/InterDisplay-ExtraBold.otf"  # (Debian: fonts-inter)
SLAB = "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf"


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix(a, b, t):
    return a + (b - a) * t


def noise(p, seed=0):
    """Smooth value noise in space, 0 to 1, a cell a unit."""
    f = np.floor(p)
    t = (p - f).astype(np.float32)
    t = t * t * (3.0 - 2.0 * t)
    i = f.astype(np.int64)
    out = np.zeros(len(p), dtype=np.float32)
    for dx in (0, 1):
        wx = t[:, 0] if dx else 1.0 - t[:, 0]
        for dy in (0, 1):
            wy = wx * (t[:, 1] if dy else 1.0 - t[:, 1])
            for dz in (0, 1):
                h = ((i[:, 0] + dx) * 73856093) ^ ((i[:, 1] + dy) * 19349663) ^ ((i[:, 2] + dz) * 83492791) ^ (seed * 2654435761)
                h = (h ^ (h >> 13)) * 1274126177
                h = ((h ^ (h >> 16)) & 0xFFFFFF).astype(np.float32) / 16777215.0
                out += h * (wy * (t[:, 2] if dz else 1.0 - t[:, 2]))
    return out


def rough(p, size_m, octaves=4, seed=0, keep=0.5):
    """Noise with finer noise on it, its biggest lumps size_m across, 0 to 1 about a half."""
    total, amount, scale = np.zeros(len(p), dtype=np.float32), 0.0, 1.0
    q = p / size_m
    for o in range(octaves):
        total += noise(q, seed + o * 17) * scale
        amount += scale
        scale *= keep
        q = q * 2.03 + 11.7
    return total / amount


def cracks(p, size_m, seed=0):
    """How far (m) each point is from the nearest edge of a crazing of cells size_m across."""
    q = p / size_m
    cell = np.floor(q).astype(np.int64)
    first = np.full(len(p), 9.0, dtype=np.float32)
    second = np.full(len(p), 9.0, dtype=np.float32)
    for k in range(27):
        at = cell + np.array([k % 3 - 1, k // 3 % 3 - 1, k // 9 - 1])
        h = (at[:, 0] * 73856093 ^ at[:, 1] * 19349663 ^ at[:, 2] * 83492791 ^ seed * 2654435761) & 0xFFFFFFFF
        d = np.zeros(len(p), dtype=np.float32)
        for axis in range(3):
            h = (h * 1103515245 + 12345 + axis) & 0xFFFFFFFF
            d += (at[:, axis] + ((h >> 8) & 0xFFFF) / 65536.0 - q[:, axis]) ** 2
        d = np.sqrt(d)
        second = np.where(d < first, first, np.minimum(second, d))
        first = np.minimum(first, d)
    return (second - first) * 0.5 * size_m


class Photo:
    """A tiling photograph: its colour, and its other maps as they're asked for."""

    def __init__(self, folder, name):
        self.folder = pathlib.Path(folder) / f"acg_{name}"
        self.maps = {}

    def map(self, kind):
        if kind not in self.maps:
            image = Image.open(self.folder / f"{kind}.jpg")
            data = np.asarray(image.convert("RGB" if kind in ("Color", "NormalGL") else "L"), dtype=np.float32) / 255.0
            self.maps[kind] = data if data.ndim == 3 else data[..., None]
        return self.maps[kind]

    def at(self, kind, u, v):
        """Sampled between its pixels at (u, v) in tiles."""
        m = self.map(kind)
        h, w = m.shape[:2]
        x, y = (u % 1.0) * w - 0.5, ((-v) % 1.0) * h - 0.5
        x0, y0 = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
        fx, fy = (x - x0).astype(np.float32)[:, None], (y - y0).astype(np.float32)[:, None]
        x1, y1 = (x0 + 1) % w, (y0 + 1) % h
        x0, y0 = x0 % w, y0 % h
        return (m[y0, x0] * (1 - fx) + m[y0, x1] * fx) * (1 - fy) + (m[y1, x0] * (1 - fx) + m[y1, x1] * fx) * fy


class Canvas:
    """The points of a model's picture, and the look being painted on them."""

    def __init__(self, folder, photos):
        folder = pathlib.Path(folder)
        lines = (folder / "scale.txt").read_text().split("\n")
        self.parts = lines[1:]
        load = lambda name: np.load(folder / f"{name}.npy")
        facts = load("facts")
        self.size = facts.shape[0]
        self.on = facts[..., 3] > 0.5
        self.at = np.nonzero(self.on)
        take = lambda a, n=3: a[self.on][:, :n].astype(np.float32)
        f = take(facts)
        self.surface = np.round(f[:, 0] * 64).astype(np.int32)
        self.seed = f[:, 1]
        self.part = np.round(f[:, 2]).astype(np.int32) - 1
        self.p = (take(load("position")) - 0.5) / 0.05
        self.n = take(load("normal")) * 2 - 1
        self.n /= np.maximum(np.linalg.norm(self.n, axis=1, keepdims=True), 1e-6)
        bevel = take(load("bevel")) * 2 - 1
        bevel /= np.maximum(np.linalg.norm(bevel, axis=1, keepdims=True), 1e-6)
        self.ao = take(load("occlusion"), 1)[:, 0]
        self.metres = take(load("metres"), 2)
        self.tangent = take(load("tangent")) * 2 - 1
        self.px_per_m = float(lines[0]) * self.size * take(load("weight"), 1)[:, 0]
        # How sharp the edge this point is on: worn where it stands proud (little shade), not in a corner.
        self.edge = np.clip(1.0 - (self.n * bevel).sum(1), 0.0, 1.0) * smooth(0.45, 0.75, self.ao)
        self.photos = {name: Photo(photos, name) for name in SOURCES}
        count = len(self.surface)
        # Each item's noise is its own, or a row of the same thing would wear alike.
        self.q = self.p + self.seed[:, None] * np.array([13.1, 7.7, 5.3], dtype=np.float32)
        # What shows is colour + mask times the vehicle's own paint: a half-worn edge is half of each.
        self.colour = np.zeros((count, 3), dtype=np.float32)
        self.mask = np.zeros(count, dtype=np.float32)
        self.rough = np.full(count, 0.6, dtype=np.float32)
        self.metal = np.zeros(count, dtype=np.float32)
        self.height = np.zeros(count, dtype=np.float32)
        self.shade = np.ones(count, dtype=np.float32)

    def photo(self, name, kind, tile_m, where=None, turn=False):
        """A photograph laid on from the three sides, a tile tile_m across."""
        i = slice(None) if where is None else where
        q, n = self.q[i] / tile_m, np.abs(self.n[i]) ** 6
        n = n / np.maximum(n.sum(1, keepdims=True), 1e-6)
        photo = self.photos[name]
        a, b = (1, 0) if turn else (0, 1)
        out = 0.0
        for axis, (u, v) in enumerate(((1, 2), (0, 2), (0, 1))):
            uv = (q[:, u], q[:, v])
            out = out + photo.at(kind, uv[a], uv[b]) * n[:, axis : axis + 1]
        return out

    def lay(self, where, colour=None, rough=None, metal=None, mask=None, amount=1.0, height=None):
        """Paints over the points at where (indices) by amount. mask: how much of the colour is the vehicle's own paint
        (left as it was, given none, where only the shine changes; none of it, given a colour alone)."""
        t = np.broadcast_to(np.asarray(amount, dtype=np.float32), (len(where),))
        if colour is not None:
            colour = np.broadcast_to(np.asarray(colour, dtype=np.float32), (len(where), 3))
            own = np.broadcast_to(np.asarray(0.0 if mask is None else mask, dtype=np.float32), (len(where),))
            self.colour[where] = mix(self.colour[where], colour * (1.0 - own)[:, None], t[:, None])
            self.mask[where] = mix(self.mask[where], colour.mean(1) * own, t)
        for name, value in (("rough", rough), ("metal", metal)):
            if value is not None:
                a = getattr(self, name)
                a[where] = mix(a[where], np.asarray(value, dtype=np.float32), t)
        if height is not None:
            self.height[where] += np.asarray(height, dtype=np.float32) * t

    def of(self, *names):
        return np.nonzero(np.isin(self.surface, [SURFACES.index(n) for n in names]))[0]

    def decal(self, image, middle, u, v, size, depth=0.05, facing=0.6, wear=0.25, rough=None, seed=3, parts=None, metal=None, height=None, on=None):
        """A picture projected onto what lies near a rectangle in space: middle its centre, u and v its unit axes (right and
        up as it's read), size its width and height; on: only these surfaces take it. Where the picture is clear nothing
        changes."""
        u, v = np.asarray(u, dtype=np.float32), np.asarray(v, dtype=np.float32)
        out = np.cross(u, v)
        d = self.p - np.asarray(middle, dtype=np.float32)
        a, b, c = d @ u / size[0] + 0.5, d @ v / size[1] + 0.5, d @ out
        near = (a > 0) & (a < 1) & (b > 0) & (b < 1) & (np.abs(c) < depth) & (self.n @ out > facing)
        if parts is not None:
            near &= np.isin(self.part, [self.parts.index(x) for x in parts])
        if on is not None:
            near &= np.isin(self.surface, [SURFACES.index(x) for x in on])
        where = np.nonzero(near)[0]
        if len(where) == 0:
            print("  a decal hit nothing at", middle)
            return
        data = np.asarray(image.convert("RGBA"), dtype=np.float32) / 255.0
        h, w = data.shape[:2]
        x, y = np.clip(a[where] * w - 0.5, 0, w - 1.001), np.clip((1 - b[where]) * h - 0.5, 0, h - 1.001)
        x0, y0 = x.astype(int), y.astype(int)
        fx, fy = (x - x0)[:, None], (y - y0)[:, None]
        s = (data[y0, x0] * (1 - fx) + data[y0, x0 + 1] * fx) * (1 - fy) + (data[y0 + 1, x0] * (1 - fx) + data[y0 + 1, x0 + 1] * fx) * fy
        alpha = s[:, 3]
        if wear > 0:
            gone = smooth(0.62 - 0.3 * wear, 0.72 - 0.3 * wear, rough_noise(self.q[where], 0.03, seed)) * 0.9 * min(1.0, wear * 2)
            alpha = alpha * (1 - gone)
        self.lay(where, colour=s[:, :3] ** 2.2, rough=rough, metal=metal, amount=alpha, height=height)

    # ---- Out ----

    def normals(self):
        """The rounded edges with the painted relief laid over them."""
        size = self.size
        h = np.full((size, size), np.nan, dtype=np.float32)
        h[self.at] = self.height
        scale = np.zeros((size, size), dtype=np.float32)
        scale[self.at] = self.px_per_m
        def slope(axis):
            before, after = np.roll(h, 1, axis), np.roll(h, -1, axis)
            d = (after - before) * 0.5
            d = np.where(np.isnan(d), np.where(np.isnan(after - h), h - before, after - h), d)
            return np.nan_to_num(d) * scale
        across, down = slope(1)[self.at], slope(0)[self.at]
        steep = 1.2
        t = self.tangent.copy()
        t[:, 0] -= np.clip(across, -steep, steep)
        t[:, 1] += np.clip(down, -steep, steep)
        t[:, 2] = np.maximum(t[:, 2], 0.2)
        return t / np.linalg.norm(t, axis=1, keepdims=True)

    def pictures(self, corner=0.65):
        whole = self.colour + self.mask[:, None]
        own = self.mask / np.maximum(whole.mean(1), 1e-4)
        colour = np.clip(whole, 0.0, 1.0) * (1.0 - corner + corner * np.clip(self.shade, 0, 1))[:, None]
        srgb = np.where(colour < 0.0031308, colour * 12.92, 1.055 * np.maximum(colour, 1e-6) ** (1 / 2.4) - 0.055)
        # How much of its own paint shows is kept as 1 - √(what covers it), which the shader squares back: the graphics card's
        # compressed pictures have only 32 steps of red, and one step short of full showed as pale blocks on black paint.
        shown = 1 - np.sqrt(np.clip(1 - own, 0, 1))
        masks = np.stack([shown, np.clip(self.rough, 0.04, 1.0), self.metal], 1)
        return tuple(self._fill(a) for a in (srgb, self.normals() * 0.5 + 0.5, np.clip(masks, 0, 1)))

    def _fill(self, values):
        """The picture, its empty parts filled in from the nearest painted ones so nothing bleeds in as it shrinks."""
        size = self.size
        full = np.zeros((size, size, 3), dtype=np.float32)
        weight = np.zeros((size, size, 1), dtype=np.float32)
        full[self.at] = values
        weight[self.at] = 1.0
        levels = [(full, weight)]
        while levels[-1][0].shape[0] > 1:
            a, w = levels[-1]
            s = a.shape[0] // 2
            aw = (a * w).reshape(s, 2, s, 2, 3).sum((1, 3))
            ww = w.reshape(s, 2, s, 2, 1).sum((1, 3))
            levels.append((aw / np.maximum(ww, 1e-6), np.minimum(ww, 1.0)))
        below = levels[-1][0]
        for a, w in reversed(levels[:-1]):
            up = below.repeat(2, 0).repeat(2, 1)
            below = np.where(w > 0, a, up)
        return (np.clip(below, 0, 1) * 255 + 0.5).astype(np.uint8)


def rough_noise(p, size, seed):
    return rough(p, size, 4, seed)


SOURCES = ["DiamondPlate009", "Fabric045", "Leaking001", "Leather027", "Metal009", "Metal012", "Metal046B", "Metal061A", "PaintedMetal004", "PaintedMetal012", "Rubber004", "Rust002",
           "Rust004", "Rust009", "Scratches003", "Scratches005", "SurfaceImperfections003", "SurfaceImperfections013", "Ground048"]
SURFACES = []  # kit.SURFACES, given by build.py


def grey(colour):
    return colour.mean(1)


# ---- Surfaces ----

STEEL = (0.36, 0.355, 0.35)
PRIMER = (0.20, 0.205, 0.21)


def base(c, chips=1.0, rust=0.35):
    """Every surface in its own colour and grain, its edges worn. chips: how worn the paint is; rust: how far bare metal
    has rusted."""
    scratch = grey(c.photo("Scratches003", "Opacity", 0.7)) + 0.8 * grey(c.photo("Scratches005", "Opacity", 0.5))
    smudge = grey(c.photo("SurfaceImperfections003", "Opacity", 1.1))
    lumps = rough(c.q, 0.09, 4, 5)
    fine = rough(c.q, 0.013, 3, 9)
    rust_colour = c.photo("Rust002", "Color", 0.6) ** 2.2 * 1.15
    rust_deep = c.photo("Rust004", "Color", 0.5) ** 2.2
    big = rough(c.q, 0.6, 3, 21)

    def painted(where, colour, mask, gloss, grain=1.0, wear=1.0):
        lift = 0.93 + 0.1 * (big[where] - 0.5) + 0.05 * (lumps[where] - 0.5)
        c.lay(where, colour=np.asarray(colour, dtype=np.float32)[None] * lift[:, None], mask=mask, metal=0.0, rough=gloss + 0.22 * smudge[where] + 0.08 * (fine[where] - 0.5))
        # Fine scratches show the primer's grey, faintly.
        fineline = np.clip(scratch[where] * 1.5 - 0.15, 0, 1) * 0.42 * wear
        c.lay(where, colour=np.asarray(colour) * 0.55 + 0.16, mask=mask * 0.6, rough=0.6, amount=fineline)
        c.height[where] += (fine[where] - 0.5) * 0.00008 * grain
        # Chips along the edges and here and there: a rim of primer, then the metal, browning.
        edge = c.edge[where] * 1.5 + 0.42 * (lumps[where] - 0.5) + 0.5 * (fine[where] - 0.5) + 0.12 * (big[where] - 0.5)
        amount = 0.30 / max(0.05, chips * wear)
        chip = smooth(amount, amount + 0.05, edge)
        ring = smooth(amount - 0.05, amount, edge)
        c.lay(where, colour=PRIMER, mask=0.0, rough=0.7, amount=ring * 0.85)
        metal = np.asarray(STEEL)[None] * (0.7 + 0.6 * fine[where])[:, None]
        brown = smooth(0.62 - rust * 0.5, 0.95 - rust * 0.5, lumps[where] + 0.3 * (big[where] - 0.5))
        c.lay(where, colour=mix(metal, rust_colour[where], brown[:, None]), rough=mix(0.42, 0.85, brown), metal=mix(0.75, 0.05, brown), mask=0.0, amount=chip)
        c.height[where] -= chip * 0.00035
        # A faint rust stain round where it's gone brown.
        halo = smooth(amount - 0.16, amount, edge) * brown * 0.35 * rust * 2
        c.lay(where, colour=rust_colour[where], mask=0.0, amount=np.clip(halo - chip, 0, 1) * 0.6)

    def metal(where, colour, gloss, photo="Metal012", tile=0.5, grime=0.6, browned=0.0, shine=0.9):
        g = grey(c.photo(photo, "Color", tile, where))
        g = g / max(1e-3, float(np.mean(g)) if len(g) else 1.0)
        c.lay(where, colour=np.asarray(colour, dtype=np.float32)[None] * np.clip(g * (0.86 + 0.28 * lumps[where]), 0.3, 1.5)[:, None], mask=0.0, metal=shine,
              rough=gloss + 0.25 * smudge[where] + 0.1 * (fine[where] - 0.5))
        c.lay(where, colour=np.asarray(colour) * 1.5, amount=np.clip(scratch[where] * 1.5 - 0.15, 0, 1) * 0.6, rough=gloss * 0.8)
        c.lay(where, colour=np.asarray(colour) * 1.35, rough=gloss * 0.7, amount=smooth(0.15, 0.5, c.edge[where] + 0.2 * (fine[where] - 0.5)) * 0.8)
        c.lay(where, colour=(0.045, 0.038, 0.03), rough=0.85, metal=0.1, amount=(1 - smooth(0.25, 0.75, c.ao[where] + 0.25 * (lumps[where] - 0.5))) * grime)
        if browned > 0:
            t = smooth(1.0 - browned, 1.18 - browned, lumps[where] * 0.7 + big[where] * 0.4 + 0.15 * (1 - c.ao[where]))
            c.lay(where, colour=rust_colour[where], rough=0.88, metal=0.0, amount=t)
            c.height[where] += t * (fine[where] - 0.4) * 0.0004

    painted(c.of("paint"), (0.93, 0.93, 0.92), 1.0, 0.27)
    painted(c.of("paint2"), (0.052, 0.054, 0.058), 0.0, 0.42)
    painted(c.of("frame"), (0.034, 0.036, 0.040), 0.0, 0.46, wear=1.05)
    painted(c.of("can"), (0.085, 0.115, 0.045), 0.0, 0.5)
    painted(c.of("extinguisher"), (0.42, 0.018, 0.014), 0.0, 0.28, wear=0.7)
    painted(c.of("white"), (0.72, 0.71, 0.68), 0.0, 0.45)
    metal(c.of("steel"), (0.30, 0.295, 0.29), 0.42, browned=rust * 0.75)
    metal(c.of("zinc"), (0.40, 0.395, 0.38), 0.42, browned=rust * 0.3)
    metal(c.of("alloy"), (0.42, 0.42, 0.41), 0.5, "Metal061A", 0.35, 0.8)
    metal(c.of("rim"), (0.56, 0.56, 0.55), 0.38, "Metal061A", 0.35, 0.8)
    metal(c.of("sheet"), (0.50, 0.50, 0.49), 0.42, "Metal009", 0.4, 0.6)
    metal(c.of("chrome"), (0.78, 0.77, 0.75), 0.14, "Metal012", 0.5, 0.35, shine=1.0)
    metal(c.of("disc"), (0.40, 0.39, 0.38), 0.3, "Metal009", 0.3, 0.3, browned=rust * 0.4)
    metal(c.of("mirror"), (0.80, 0.83, 0.86), 0.04, shine=1.0, grime=0.0)
    # The exhaust: straw, plum and blue where it's been hot.
    where = c.of("blade")
    if len(where):
        metal(where, (0.36, 0.30, 0.25), 0.4, "Metal012", 0.3, 0.6, browned=rust * 0.5)
        heat = rough(c.q[where], 0.2, 2, 40)
        c.lay(where, colour=(0.25, 0.13, 0.16), amount=smooth(0.45, 0.6, heat) * 0.45)
        c.lay(where, colour=(0.10, 0.14, 0.24), amount=smooth(0.58, 0.75, heat) * 0.5)

    def soft(where, colour, gloss, photo, tile, relief, contrast=0.6):
        if not len(where):
            return
        g = grey(c.photo(photo, "Color", tile, where))
        g = mix(1.0, g / max(1e-3, float(np.mean(g))), contrast)
        r = grey(c.photo(photo, "Roughness", tile, where))
        c.lay(where, colour=np.asarray(colour, dtype=np.float32)[None] * (g * (0.85 + 0.3 * big[where]))[:, None], mask=0.0, metal=0.0, rough=np.clip(gloss + 0.4 * (r - float(np.mean(r))), 0.1, 1.0))
        d = grey(c.photo(photo, "Displacement", tile, where))
        c.height[where] += (d - 0.5) * relief
        # Rubbed paler where it's handled and on its edges.
        c.lay(where, colour=np.asarray(colour) * 1.7 + 0.012, rough=gloss * 0.85, amount=smooth(0.1, 0.5, c.edge[where] + 0.3 * (lumps[where] - 0.5)) * 0.55)

    soft(c.of("rubber"), (0.026, 0.026, 0.027), 0.78, "Rubber004", 0.25, 0.0004)
    soft(c.of("tread"), (0.022, 0.022, 0.023), 0.86, "Rubber004", 0.25, 0.0005)
    soft(c.of("hose"), (0.020, 0.020, 0.021), 0.6, "Rubber004", 0.2, 0.0003)
    soft(c.of("vinyl"), (0.030, 0.029, 0.029), 0.52, "Leather027", 0.22, 0.0007)
    soft(c.of("vinyl2"), (0.60, 0.17, 0.02), 0.45, "Leather027", 0.22, 0.0004)
    soft(c.of("plastic"), (0.030, 0.031, 0.033), 0.6, "Leather027", 0.12, 0.0004, 0.3)
    soft(c.of("seatcloth"), (0.085, 0.088, 0.095), 0.92, "Fabric045", 0.16, 0.0008)
    soft(c.of("glove"), (0.115, 0.092, 0.062), 0.85, "Leather027", 0.16, 0.0007)
    soft(c.of("sleeve"), (0.042, 0.055, 0.030), 0.95, "Fabric045", 0.14, 0.0009)
    soft(c.of("cloth"), (0.10, 0.10, 0.09), 0.95, "Fabric045", 0.2, 0.0009)
    where = c.of("strap")
    if len(where):
        c.lay(where, colour=(0.36, 0.030, 0.022), mask=0.0, rough=0.85, metal=0.0)
        ribs = np.sin(c.metres[where, 0] * 1400.0)
        c.height[where] += ribs * 0.0003
        c.lay(where, colour=(0.20, 0.018, 0.014), amount=(0.5 + 0.5 * ribs) * 0.5)
    where = c.of("grime")
    c.lay(where, colour=(0.012, 0.012, 0.012), mask=0.0, rough=0.95, metal=0.0)
    where = c.of("gauge")
    c.lay(where, colour=np.full((len(where), 3), 0.018, dtype=np.float32) * (0.7 + 0.6 * fine[where])[:, None], mask=0.0, rough=0.5, metal=0.0)
    where = c.of("mesh")
    if len(where):
        u, v = c.metres[where, 0], c.metres[where, 1]
        fins = np.abs(((v / 0.011) % 1.0) - 0.5) * 2
        tubes = smooth(0.5, 0.7, np.abs(((u / 0.03) % 1.0) - 0.5) * 2)
        c.lay(where, colour=np.asarray((0.16, 0.16, 0.155))[None] * (0.25 + 0.75 * fins)[:, None] * (0.6 + 0.4 * tubes)[:, None], mask=0.0, rough=0.6, metal=0.6)
        c.height[where] += fins * 0.001 + tubes * 0.001
    where = c.of("chequer")
    if len(where):
        metal(where, (0.24, 0.24, 0.235), 0.5, "DiamondPlate009", 0.55, 0.7)
        d = grey(c.photo("DiamondPlate009", "Displacement", 0.55, where))
        c.height[where] += d * 0.0025
        c.lay(where, colour=(0.40, 0.39, 0.38), rough=0.36, amount=smooth(0.55, 0.85, d) * 0.7)
        c.lay(where, colour=(0.05, 0.043, 0.033), rough=0.9, metal=0.0, amount=(1 - smooth(0.2, 0.55, d)) * 0.6)
    for name, tint, edge_tint in (("lens", (0.80, 0.84, 0.86), (0.35, 0.37, 0.38)), ("redlens", (0.50, 0.012, 0.010), (0.16, 0.004, 0.004)), ("amberlens", (0.72, 0.20, 0.012), (0.25, 0.06, 0.004)),
                                   ("bluelens", (0.02, 0.10, 0.52), (0.006, 0.03, 0.17))):
        where = c.of(name)
        if len(where) == 0:
            continue
        # Flutes across the glass, the bulb's bright middle behind it, darker toward the rim. (A lathe's flat faces hold
        # the distance from its middle in their metres.)
        u, v = c.metres[where, 0], c.metres[where, 1]
        u = u - 20.0 * np.round(u / 20.0)
        v = v - 500.0
        r = np.hypot(u, v)
        flat = r < 0.2
        r = np.where(flat, r, 0.03)
        reach = 0.085 if name == "lens" else 0.045
        lit = 1 - smooth(0.25, 1.0, r / reach)
        flutes = 0.5 + 0.5 * np.sin(np.where(flat, u, 0) / 0.0095 * np.pi)
        c.lay(where, colour=mix(np.asarray(edge_tint)[None], np.asarray(tint)[None], np.clip(0.25 + 0.75 * lit, 0, 1)[:, None]) * (0.8 + 0.25 * flutes)[:, None], mask=0.0, rough=0.08,
              metal=0.0)
        c.height[where] += flutes * 0.0006
    where = c.of("glass")
    c.lay(where, colour=(0.02, 0.026, 0.028), mask=0.0, rough=0.08, metal=0.0)
    painted(c.of("yellow"), (0.72, 0.42, 0.018), 0.0, 0.42)
    painted(c.of("skin"), (0.90, 0.90, 0.89), 1.0, 0.36, grain=0.6, wear=0.45)
    where = c.of("roadtread")
    if len(where):
        # Grooves round the tyre and cuts across its ribs, worn nearly smooth.
        soft(where, (0.024, 0.024, 0.025), 0.84, "Rubber004", 0.25, 0.0004)
        u, v = c.metres[where, 0], c.metres[where, 1]
        rib = np.abs((v / 0.042) % 1.0 - 0.5) * 2
        cut = np.abs(((u + 0.35 * v) / 0.034 + 0.5 * (np.floor(v / 0.042) % 2)) % 1.0 - 0.5) * 2
        groove = np.maximum(smooth(0.76, 0.9, rib), smooth(0.8, 0.95, cut) * 0.7)
        c.lay(where, colour=(0.008, 0.008, 0.008), amount=groove * 0.8)
        c.height[where] -= groove * 0.0035
    soft(c.of("cap"), (0.030, 0.085, 0.16), 0.5, "Leather027", 0.3, 0.0003, 0.3)
    boards(c, c.of("boards"), 0, 0.142, chips, own=True)
    boards(c, c.of("plank"), 1, 0.196, chips, own=True)
    boards(c, c.of("deck"), 1, 0.182, 1.0, own=False)
    boards(c, c.of("wood"), 0, 0.170, 1.0, own=False)
    where = c.of("roof")
    if len(where):
        # Tarred canvas, greyed and patched, rust and damp run down it.
        tone = 0.075 + 0.05 * big[where] + 0.035 * (lumps[where] - 0.5) + 0.02 * (fine[where] - 0.5)
        c.lay(where, colour=np.stack([tone * 1.02, tone, tone * 0.95], 1), mask=0.0, metal=0.0, rough=0.88)
        c.height[where] += (fine[where] - 0.5) * 0.0006 + (lumps[where] - 0.5) * 0.001
        c.lay(where, colour=(0.055, 0.060, 0.030), amount=smooth(0.55, 0.8, rough(c.q[where], 0.3, 4, 44)) * 0.55)
        c.lay(where, colour=(0.20, 0.19, 0.165), amount=smooth(0.62, 0.8, rough(c.q[where], 0.22, 4, 45)) * 0.35)
    soft(c.of("brick"), (0.26, 0.085, 0.045), 0.9, "Leather027", 0.3, 0.0006, 0.8)
    where = c.of("oldglass")
    if len(where):
        # Glass that has been through a fire: sooted brown, crazed all over, clearer in the middle of a pane.
        tone = 0.030 + 0.030 * lumps[where] + 0.025 * big[where]
        c.lay(where, colour=np.stack([tone * 1.05, tone, tone * 0.92], 1), mask=0.0, metal=0.0, rough=0.24 + 0.4 * lumps[where])
        # Cracked into long splinters and, within them, small pieces, each catching the light its own way.
        pulled = c.q[where] * np.array([1.0, 0.8, 1.25], dtype=np.float32)
        for size, seed, wide, faint in ((0.11, 81, 0.0011, 0.75), (0.032, 83, 0.0007, 0.42)):
            crack = 1 - smooth(wide * 0.4, wide * 1.6, cracks(pulled, size, seed))
            c.lay(where, colour=(0.24, 0.245, 0.235), rough=0.7, amount=crack * faint)
            c.height[where] -= crack * 0.0003
        soot_on = smooth(0.42, 0.66, rough(c.q[where], 0.3, 4, 85))
        c.lay(where, colour=(0.012, 0.011, 0.010), rough=0.9, amount=soot_on * 0.75)
    where = c.of("concrete")
    if len(where):
        tone = 0.30 + 0.09 * (big[where] - 0.5) + 0.06 * (lumps[where] - 0.5) + 0.05 * (fine[where] - 0.5)
        c.lay(where, colour=np.stack([tone * 1.03, tone, tone * 0.93], 1), mask=0.0, metal=0.0, rough=0.9)
        pores = smooth(0.70, 0.78, rough(c.q[where], 0.016, 2, 47))
        c.lay(where, colour=(0.10, 0.095, 0.085), amount=pores * 0.7)
        c.height[where] += (fine[where] - 0.5) * 0.0005 - pores * 0.0012
        c.lay(where, colour=(0.42, 0.41, 0.39), amount=smooth(0.6, 0.75, rough(c.q[where], 0.4, 4, 48)) * 0.4)
        c.lay(where, colour=(0.095, 0.095, 0.07), amount=smooth(0.55, 0.8, rough(c.q[where], 0.5, 5, 49)) * 0.5)
    c.shade = mix(1.0, c.ao, 1.0)
    return {"scratch": scratch, "smudge": smudge, "lumps": lumps, "fine": fine, "big": big, "rust": rust_colour, "rust_deep": rust_deep}


def boards(c, where, across, wide, chips, own):
    """Planking: boards wide metres across, running along the other way (across: 0 for upright boards on a side, 1 for
    boards lying along it), each a shade of its own; painted and flaking (own), or bare and grey."""
    if not len(where):
        return
    s, t = c.metres[where, across], c.metres[where, 1 - across]
    s = s % 100.0
    index = np.floor(s / wide)
    f = s / wide - index
    tone = ((np.sin(index * 127.1 + c.seed[where] * 311.7) * 43758.5453) % 1.0).astype(np.float32)
    shift = tone * 17.3
    grain = rough(np.stack([s / 0.012, t / 0.35 + shift, index * 3.1], 1).astype(np.float32), 1.0, 4, 51)
    knots = smooth(0.74, 0.82, rough(np.stack([s / 0.035, t / 0.055 + shift * 9, index * 5.7], 1).astype(np.float32), 1.0, 2, 53))
    joint = 1 - smooth(0.0, 0.0045, np.minimum(f, 1 - f) * wide)
    wood = mix(np.asarray((0.155, 0.125, 0.092))[None], np.asarray((0.33, 0.29, 0.235))[None], np.clip(grain * 1.1 - 0.1 + 0.35 * (tone - 0.5), 0, 1)[:, None])
    wood = mix(wood, np.asarray((0.075, 0.052, 0.034))[None], (knots * 0.8)[:, None])
    c.lay(where, colour=wood, mask=0.0, metal=0.0, rough=0.86)
    c.height[where] += (grain - 0.5) * 0.0011
    if own:
        lift = 0.80 + 0.20 * tone + 0.10 * (rough(c.q[where], 0.5, 3, 55) - 0.5)
        flake = rough(np.stack([s / 0.018, t / 0.075 + shift, index * 2.3], 1).astype(np.float32), 1.0, 4, 57)
        worn = flake + 0.5 * (rough(c.q[where], 0.5, 3, 59) - 0.5) + 0.12 * joint + 0.35 * c.edge[where]
        gone = smooth(0.79 - 0.05 * chips, 0.825 - 0.05 * chips, worn)
        c.lay(where, colour=(0.90, 0.90, 0.89) * np.ones((len(where), 1)) * lift[:, None], mask=1.0, rough=0.62, amount=1 - gone)
        c.lay(where, colour=(0.10, 0.09, 0.08), mask=0.0, amount=smooth(0.60, 0.70, flake) * 0.10 + (1 - np.clip(grain, 0, 1)) * 0.07)
        c.height[where] += (1 - gone) * 0.0003
    c.lay(where, colour=(0.018, 0.015, 0.012), mask=0.0, rough=0.95, amount=joint * 0.9)
    c.height[where] -= joint * 0.003


def burnt(c, amount):
    """What a fire leaves of the painted metal: bare scale, orange and brown, ash where it was hottest, soot licked up above
    the openings, and a blistered brown edge to the paint that's left. amount: how far gone each point is, 0 to 1."""
    where = np.nonzero(amount > 0.02)[0]
    q = c.p[where]
    big, mid, fine = rough(q, 0.45, 4, 91), rough(q, 0.08, 4, 93), rough(q, 0.014, 3, 95)
    t = amount[where] + 0.55 * (big - 0.5) + 0.35 * (mid - 0.5)
    gone = smooth(0.42, 0.50, t)
    edge = smooth(0.30, 0.44, t) * (1 - gone)
    c.lay(where, colour=(0.055, 0.036, 0.024), mask=0.0, rough=0.8, amount=edge * (0.45 + 0.5 * mid))
    c.height[where] += edge * (fine - 0.4) * 0.0014
    scale = c.photo("Rust002", "Color", 0.7, where) ** 2.2
    deep = c.photo("Rust004", "Color", 0.6, where) ** 2.2
    tone = mix(scale * np.asarray((0.80, 0.68, 0.62))[None], deep * 0.62, smooth(0.42, 0.62, mid)[:, None])
    tone = mix(tone, np.asarray((0.050, 0.043, 0.038))[None], (smooth(0.46, 0.66, rough(q, 0.22, 4, 98)) * 0.6)[:, None])
    c.lay(where, colour=tone, mask=0.0, rough=0.9, metal=0.0, amount=gone)
    c.height[where] += gone * ((fine - 0.5) * 0.0007 + (mid - 0.5) * 0.0014)
    ash = smooth(0.62, 0.80, big * 0.55 + mid * 0.3 + rough(q, 0.03, 4, 96) * 0.2 + 0.22 * (t - 0.6)) * gone
    c.lay(where, colour=np.stack([0.19 + 0.08 * fine, 0.178 + 0.075 * fine, 0.162 + 0.07 * fine], 1), mask=0.0, rough=0.95, amount=ash * 0.7)
    purple = smooth(0.55, 0.7, rough(q, 0.3, 3, 97)) * gone * (1 - ash)
    c.lay(where, colour=(0.085, 0.045, 0.045), mask=0.0, amount=purple * 0.5)


def soot(c, at, spread, rise, amount=0.9):
    """Soot above an opening whose middle is at: spread metres to each side, and rise metres up."""
    d = np.abs(c.p - np.asarray(at, dtype=np.float32)[None])
    up = c.p[:, 2] - at[2]
    n = rough(c.p * np.array([1, 1, 0.45], dtype=np.float32), 0.12, 4, 99)
    t = (1 - smooth(0.55, 1.0, np.maximum(d[:, 0] / spread[0], d[:, 1] / spread[1]) + 0.5 * (n - 0.5))) * (1 - smooth(0.0, 1.0, up / rise + 0.7 * (n - 0.5))) * smooth(-0.25, 0.0, up)
    where = np.nonzero(t > 0.01)[0]
    c.lay(where, colour=(0.014, 0.013, 0.012), mask=0.0, rough=0.95, metal=0.0, amount=t[where] * amount)


def streaks(c, amount=0.5, colour=(0.075, 0.062, 0.045), rust=0.3):
    """What the rain has carried down the sides: dirt in long runs, and rust below where metal's bare."""
    where = np.nonzero(np.abs(c.n[:, 2]) < 0.6)[0]
    q = c.p[where] * np.array([1 / 0.035, 1 / 0.035, 1 / 0.9], dtype=np.float32)
    runs = rough(q, 1.0, 4, 63)
    patch = rough(c.p[where], 0.7, 3, 65)
    c.lay(where, colour=colour, rough=0.8, amount=smooth(0.50, 0.78, runs) * smooth(0.3, 0.75, patch) * amount)
    q = c.p[where] * np.array([1 / 0.022, 1 / 0.022, 1 / 0.5], dtype=np.float32)
    runs = rough(q, 1.0, 3, 67)
    c.lay(where, colour=(0.20, 0.075, 0.025), rough=0.85, amount=smooth(0.62, 0.85, runs) * smooth(0.45, 0.75, rough(c.p[where], 0.45, 3, 69)) * rust)


def moss(c, amount=0.4):
    """Green where it stays damp: on what faces up, in corners and along the foot of the sides."""
    n = rough(c.p, 0.16, 5, 73)
    up = smooth(0.2, 0.9, c.n[:, 2]) * 0.8 + (1 - smooth(0.4, 0.85, c.ao)) * 0.7
    t = smooth(0.62, 0.85, n + 0.25 * np.clip(up, 0, 1)) * np.clip(up + 0.12, 0, 1) * amount
    where = np.nonzero(t > 0.01)[0]
    c.lay(where, colour=mix(np.asarray((0.045, 0.058, 0.018))[None], np.asarray((0.10, 0.115, 0.035))[None], n[where][:, None]), rough=0.95, metal=0.0, amount=t[where])


def grime(c, below, full, amount=0.6, colour=(0.075, 0.056, 0.040), top=None):
    """Road dirt or brake dust, thickest at full metres up and gone by below."""
    n = rough(c.p, 0.3, 4, 77)
    t = (1 - smooth(full, below, c.p[:, 2] + 0.25 * (n - 0.5))) * amount * (0.65 + 0.6 * n)
    c.lay(np.arange(len(t)), colour=colour, rough=0.9, metal=0.05, amount=np.clip(t, 0, 0.95))


def rivet_row(c, where, along, off, step, r=0.012, high=0.0035):
    """A row of rivet heads step metres apart: along is each point's metres down the row, off how far to its side."""
    near = np.abs(off) < r * 1.7
    where, along, off = where[near], along[near], off[near]
    d = np.hypot((along / step - np.floor(along / step) - 0.5) * step, off)
    c.height[where] += np.sqrt(np.clip(1 - (d / r) ** 2, 0, 1)) * high
    c.lay(where, colour=(0.02, 0.015, 0.01), amount=np.clip(1 - np.abs(d - r * 1.12) / (r * 0.3), 0, 1) * 0.55)


def gap(c, outline, at, right, up, width=0.007, dark=0.85, closed=True):
    """A shut line: the thin dark gap round a door or a lid, its outline in metres along right and up from at."""
    pts = np.asarray(outline, dtype=np.float32)
    lo, hi = pts.min(0) - 0.03, pts.max(0) + 0.03
    scale = min(900.0, 3000.0 / float((hi - lo).max()))
    size = np.ceil((hi - lo) * scale).astype(int)
    image = Image.new("L", (int(size[0]), int(size[1])), 0)
    draw = ImageDraw.Draw(image)
    line = [((x - lo[0]) * scale, (hi[1] - y) * scale) for x, y in pts]
    draw.line(line + ([line[0], line[1]] if closed else []), fill=255, width=max(2, int(round(width * scale))), joint="curve")
    full = Image.new("RGBA", image.size, (6, 6, 6, 0))
    full.putalpha(image.point(lambda a: int(a * dark)))
    mid = (lo + hi) / 2
    right, up, at = (np.asarray(x, dtype=np.float32) for x in (right, up, at))
    c.decal(full, at + right * mid[0] + up * mid[1], right, up, tuple(float(x) for x in (hi - lo)), 0.03, wear=0, rough=0.9, height=-0.002)


def stripes(w, h, step, a=(222, 158, 12), b=(20, 20, 21), slant=1.0):
    """A hazard strip w by h pixels, its bars step pixels wide."""
    yy, xx = np.mgrid[0:h, 0:w]
    on = ((xx + slant * yy) // step) % 2 == 0
    image = np.where(on[..., None], np.array(a + (255,)), np.array(b + (255,))).astype(np.uint8)
    return Image.fromarray(image)


def chequers(w, h, across, down, a, b):
    """Blocks of two colours in turn, w by h pixels."""
    yy, xx = np.mgrid[0:h, 0:w]
    on = ((xx * across // w) + (yy * down // h)) % 2 == 0
    return Image.fromarray(np.where(on[..., None], np.array(a + (255,)), np.array(b + (255,))).astype(np.uint8))


def plain(colour, w=8, h=8):
    return Image.new("RGBA", (w, h), colour + (255,))


def dust(c, amount=0.5, colour=(0.20, 0.155, 0.10)):
    """Dust lying on what faces up, and caught in corners."""
    n = rough(c.q, 0.35, 4, 61)
    up = smooth(0.35, 0.95, c.n[:, 2]) * smooth(0.25, 0.8, n + 0.15)
    corner = (1 - smooth(0.35, 0.85, c.ao)) * smooth(0.3, 0.7, n + 0.1)
    t = np.clip(up * 0.16 + corner * 0.55, 0, 1) * amount
    where = np.nonzero(t > 0.01)[0]
    c.lay(where, colour=colour, rough=0.95, metal=0.0, mask=0.0, amount=t[where])


def mud(c, amount, wet=0.0, dry=(0.135, 0.092, 0.055), dark=(0.060, 0.040, 0.024)):
    """Mud over the points, amount 0 to 1 a point: spatter where there's little, caked where there's much, standing proud."""
    clods = rough(c.q, 0.05, 5, 71, 0.6)
    drops = rough(c.q, 0.014, 2, 83)
    caked = smooth(0.0, 0.12, amount * 1.25 - 0.28 - (1 - clods) * 0.62)
    spatter = smooth(0.0, 0.05, drops - 0.92 + 0.42 * np.clip(amount * 1.3, 0, 1)) * smooth(0.04, 0.2, amount)
    film = np.clip(amount * 0.75, 0, 1) * smooth(0.25, 0.75, clods + 0.15) * 0.55
    g = grey(c.photo("Ground048", "Color", 0.45))
    g = g / float(np.mean(g))
    tone = mix(np.asarray(dry)[None], np.asarray(dark)[None], smooth(0.35, 0.75, rough(c.q, 0.16, 3, 91))[:, None]) * np.clip(g, 0.5, 1.6)[:, None]
    solid = np.clip(np.maximum(caked, spatter * 0.92), 0, 1)
    everywhere = np.arange(len(amount))
    c.lay(everywhere, colour=tone * 1.05, rough=0.93, metal=0.0, mask=0.0, amount=np.maximum(film, solid))
    c.height += solid * (0.0009 + 0.0022 * (clods - 0.4)) * (0.5 + 0.5 * caked)
    return solid


# ---- Pictures drawn for decals ----

def dial(size, numbers, unit, needle, red=None, face=(14, 14, 15)):
    """A gauge's face: ticks and numbers round it, a needle, a lit pivot."""
    big = size * 2
    image = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.ellipse((2, 2, big - 2, big - 2), fill=face + (255,))
    font = ImageFont.truetype(FONT, int(big * 0.115))
    small = ImageFont.truetype(FONT, int(big * 0.075))
    start, sweep = 225.0, 270.0
    count = len(numbers)
    for k in range((count - 1) * 4 + 1):
        a = np.radians(start - sweep * k / ((count - 1) * 4))
        long = k % 4 == 0
        r0, r1 = big * 0.46, big * (0.385 if long else 0.42)
        hot = red is not None and k / ((count - 1) * 4) >= red
        colour = (225, 40, 25, 255) if hot else (240, 238, 225, 255)
        draw.line((big / 2 + np.cos(a) * r0, big / 2 - np.sin(a) * r0, big / 2 + np.cos(a) * r1, big / 2 - np.sin(a) * r1), fill=colour, width=max(2, int(big * (0.02 if long else 0.011))))
        if long:
            draw.text((big / 2 + np.cos(a) * big * 0.295, big / 2 - np.sin(a) * big * 0.295), numbers[k // 4], font=font, fill=colour, anchor="mm")
    draw.text((big / 2, big * 0.68), unit, font=small, fill=(200, 200, 190, 255), anchor="mm")
    a = np.radians(start - sweep * needle)
    tip = (big / 2 + np.cos(a) * big * 0.41, big / 2 - np.sin(a) * big * 0.41)
    side = (np.sin(a) * big * 0.02, np.cos(a) * big * 0.02)
    back = (big / 2 - np.cos(a) * big * 0.09, big / 2 + np.sin(a) * big * 0.09)
    draw.polygon([tip, (back[0] + side[0], back[1] + side[1]), (back[0] - side[0], back[1] - side[1])], fill=(255, 96, 20, 255))
    draw.ellipse((big / 2 - big * 0.05, big / 2 - big * 0.05, big / 2 + big * 0.05, big / 2 + big * 0.05), fill=(40, 40, 42, 255))
    return image.resize((size, size), Image.LANCZOS)


def words(text, height, colour=(245, 243, 235), font=FONT, pad=0.15, plate=None, border=0, spacing=0):
    """A line (or lines) of lettering on nothing, or on a plate."""
    f = ImageFont.truetype(font, height)
    probe = ImageDraw.Draw(Image.new("RGBA", (8, 8)))
    if spacing:
        text = (" " * 1).join(text) if spacing == 1 else text
    box = probe.multiline_textbbox((0, 0), text, font=f, align="center", spacing=height * 0.2)
    m = int(height * pad) + border * 2
    image = Image.new("RGBA", (int(box[2] - box[0]) + 2 * m, int(box[3] - box[1]) + 2 * m), (plate or colour) + ((255,) if plate else (0,)))
    draw = ImageDraw.Draw(image)
    if border:
        draw.rectangle((border, border, image.width - 1 - border, image.height - 1 - border), outline=colour + (255,), width=border)
    draw.multiline_text((m - box[0], m - box[1]), text, font=f, fill=colour + (255,), align="center", spacing=height * 0.2)
    return image


def roundel(number, size, ground=(238, 236, 226), ink=(22, 22, 24)):
    """A racing number on its disc."""
    big = size * 4
    image = Image.new("RGB", (big, big), ground)
    draw = ImageDraw.Draw(image)
    draw.ellipse((big * 0.035, big * 0.035, big * 0.965, big * 0.965), outline=ink, width=int(big * 0.03))
    font = ImageFont.truetype(FONT, int(big * (0.74 if len(number) == 1 else 0.6)))
    draw.text((big / 2, big * 0.5), number, font=font, fill=ink, anchor="mm")
    return image.resize((size, size), Image.LANCZOS)
