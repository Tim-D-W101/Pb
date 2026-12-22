"""The players' pictures: the second of the two steps of tools/art/players.sh. Takes the shapes shape.py left, paints each
man's clothes and kit in the rest pose's own space (metres, on the body), and writes the three models the game draws with
their pictures beside them:

  _color   what the thing's made of, with the shadow of its creases in it. Where the side's colour goes (below) it's a
           grey instead: 0.6 of full (linear) is the plain colour, less is a shaded or darker patch, more a lighter one.
  _orm     red: how much of the side's colour shows there (the engine's place for occlusion, which is in the colour);
           green: roughness; blue: metal. game/shaders/character.gdshader reads them.
  _normal  folds, seams, webbing, ribbing and weave.

  python3 tools/art/players/paint.py <folder of the arrays> [a b c]
"""
import io
import os
import pathlib
import sys

import numpy as np
from PIL import Image

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent))
import records  # noqa: E402
from glb import Glb, write  # noqa: E402
from texels import Texels, sample  # noqa: E402

ROOT = HERE.parents[2]
MODELS = ROOT / "game" / "art" / "models"
SIZE = int(os.environ.get("PLAYERS_SIZE", 2048))      # smaller for a quick look
STRAP, CAP_BRIM, HOOD, RIG, POUCH, SHOULDER, UNDER_BRIM, GLOVES = 1, 2, 3, 4, 5, 6, 7, 8
NEUTRAL = 0.6        # the grey (linear) that stands for the side's colour as it is
# How much of the side's colour each man's clothes give back, so the three match, and full sun doesn't burn it out to
# another colour (an orange as light as the first jersey's shell was went yellow in it).
CLOTH = {"a": 1.0, "b": 0.70, "c": 0.60}

# The clear part of each mask: (degrees round from the front, height in m), as it is on the generated heads.
LENS = {
    "a": [(-48, 1.686), (-30, 1.685), (0, 1.683), (20, 1.684), (47, 1.69), (50, 1.668), (46, 1.643), (30, 1.625), (14, 1.606), (8, 1.615), (0, 1.636),
          (-8, 1.615), (-14, 1.606), (-30, 1.622), (-46, 1.645), (-49, 1.665)],
    "b": [(-49, 1.71), (-30, 1.714), (0, 1.716), (30, 1.714), (49, 1.71), (51, 1.69), (49, 1.66), (34, 1.647), (20, 1.63), (13, 1.632), (5, 1.655),
          (0, 1.66), (-5, 1.655), (-13, 1.632), (-20, 1.63), (-34, 1.647), (-50, 1.66), (-51, 1.69)],
}


def rgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)]) / 255.0


def linear(c):
    c = np.clip(c, 0, None)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(p, cell, seed=0):
    """Smooth random values, -1 to 1, about ``cell`` metres across."""
    q = p / cell + seed * 17.31
    i = np.floor(q).astype(np.int64)
    f = q - i
    f = f * f * (3 - 2 * f)
    total = np.zeros(len(p), np.float32)
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                h = (i[:, 0] + dx) * 73856093 ^ (i[:, 1] + dy) * 19349663 ^ (i[:, 2] + dz) * 83492791 ^ seed * 2654435761
                h = (h ^ (h >> 13)) * 1274126177 & 0xFFFFFFFF
                value = ((h ^ (h >> 16)) & 0xFFFF) / 32767.5 - 1
                weight = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                total += (value * weight).astype(np.float32)
    return total


def cloudy(p, cell, seed=0, octaves=3):
    return sum(noise(p, cell / 2 ** k, seed + k) / 2 ** k for k in range(octaves)) / 1.5


def inside(points, polygon):
    """How far inside a polygon each point is (points and polygon in the same units; negative outside)."""
    q = np.asarray(polygon, float)
    within = np.zeros(len(points), bool)
    nearest = np.full(len(points), 1e9)
    for (x0, y0), (x1, y1) in zip(q, np.roll(q, -1, 0)):
        x, y = points[:, 0], points[:, 1]
        crosses = (y0 > y) != (y1 > y)
        with np.errstate(divide="ignore", invalid="ignore"):
            within ^= crosses & (x < (x1 - x0) * (y - y0) / (y1 - y0 + 1e-12) + x0)
        t = np.clip(((x - x0) * (x1 - x0) + (y - y0) * (y1 - y0)) / ((x1 - x0) ** 2 + (y1 - y0) ** 2 + 1e-12), 0, 1)
        nearest = np.minimum(nearest, np.hypot(x - x0 - t * (x1 - x0), y - y0 - t * (y1 - y0)))
    return np.where(within, nearest, -nearest)


class Canvas:
    """One man's texels, each with where it is and what's there, and the paint on them."""

    def __init__(self, name, folder):
        self.name = name
        self.source = "a" if name == "a" else "b"
        self.glb = Glb(HERE / f"source_{self.source}.glb")
        self.shape = s = np.load(pathlib.Path(folder) / f"shape_{name}.npz")
        # The right glove shares the left's place in the picture: the left's is painted.
        gloves = np.where(s["piece"] == GLOVES)[0]
        right = np.zeros(len(s["p"]), bool)
        right[gloves[len(gloves) // 2:]] = True
        tri = s["tri"][~right[s["tri"]].any(1)]
        self.t = t = Texels(s["uv"], tri, SIZE, 6)
        self.p = t.of(s["p"])                 # as it's drawn
        self.q = t.of(s["source"])            # as it was made, for telling what's what
        self.inner = t.of(s["inner"])
        self.local = t.of(s["local"])
        n = t.of(s["n"])
        self.n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
        self.open = t.of(s["open"])
        self.piece = s["piece"][tri[t.tri, 0]]
        # The bone that moves each texel most.
        count = len(s["names"])
        full = np.zeros((len(s["p"]), count), np.float32)
        for k in range(4):
            np.add.at(full, (np.arange(len(full)), s["joints"][:, k]), s["weights"][:, k])
        self.names = list(s["names"])
        self.weight = {b: t.of(full[:, i]) for i, b in enumerate(self.names)}
        old = t.of(s["old_uv"])
        material = self.glb.json["materials"][0]
        pbr = material["pbrMetallicRoughness"]
        def picture(slot):
            return np.asarray(Image.open(io.BytesIO(bytes(self.glb.picture(slot["index"])))).convert("RGB"), np.float32) / 255
        body = self.piece == 0
        self.body = body
        self.src = np.zeros((len(body), 3), np.float32)
        self.src[body] = sample(picture(pbr["baseColorTexture"]), old[body])
        self.src_normal = np.zeros((len(body), 3), np.float32)
        self.src_normal[:, 2] = 1
        self.src_rough = np.full(len(body), 0.85, np.float32)
        if "normalTexture" in material:
            self.src_normal[body] = sample(picture(material["normalTexture"]), old[body]) * 2 - 1
            self.src_rough[body] = sample(picture(pbr["metallicRoughnessTexture"]), old[body])[:, 1]
        m = len(body)
        self.color = np.zeros((m, 3), np.float32)       # linear
        self.shade = np.ones(m, np.float32)              # of the side's colour, where that shows
        self.rough = np.full(m, 0.85, np.float32)
        self.metal = np.zeros(m, np.float32)
        self.team = np.zeros(m, np.float32)
        self.height = np.zeros(m, np.float32)            # metres, turned into the normal picture at the end
        self.keep = np.ones(m, np.float32)               # how much of the generated normal picture stays
        self.lum = linear(self.src) @ np.array([0.2126, 0.7152, 0.0722], np.float32)
        most, least = self.src.max(1), self.src.min(1)
        self.sat = (most - least) / np.maximum(most, 0.04)
        self.green = (self.src[:, 1] - np.maximum(self.src[:, 0], self.src[:, 2])) / np.maximum(most, 0.04)
        head = self.at("Head")
        self.turn = np.degrees(np.arctan2(self.q[:, 0] - head[0], self.q[:, 2]))

    def at(self, bone):
        return self.glb.bones()[bone][:3, 3]

    def on(self, *bones):
        return sum(self.weight[b] for b in bones)

    def even(self, values, spread, cell=0.004):
        """Values averaged over the space round each texel, ``spread`` metres about, whatever scrap of the picture they're on."""
        low = self.q.min(0) - 3 * spread
        at = (self.q - low) / cell
        size = np.ceil(at.max(0) + 3 * spread / cell + 2).astype(int)
        index = np.ravel_multi_index(np.round(at).astype(int).T, size)
        total = np.bincount(index, values, size.prod()).reshape(size)
        count = np.bincount(index, None, size.prod()).reshape(size).astype(np.float64)
        reach = int(np.ceil(2.5 * spread / cell))
        bell = np.exp(-0.5 * (np.arange(-reach, reach + 1) * cell / spread) ** 2)
        for axis in range(3):
            total, count = (sum(weight * np.roll(grid, k - reach, axis) for k, weight in enumerate(bell)) for grid in (total, count))
        smoothed = total / np.maximum(count, 1e-9)
        # Read back between the cells.
        i = np.floor(at).astype(int)
        f = at - i
        out = np.zeros(len(values))
        for corner in np.ndindex(2, 2, 2):
            weight = np.prod(np.where(corner, f, 1 - f), axis=1)
            j = i + corner
            out += weight * smoothed[j[:, 0], j[:, 1], j[:, 2]]
        return out.astype(np.float32)

    def knee_pads(self, aside, height, radius, tall):
        """Where the pads on the knees are: round-cornered from the front and wrapping a little way round, whichever way the leg goes."""
        legs = self.body * (np.abs(self.q[:, 1] - height) < tall)
        middle = legs * (np.abs(np.abs(self.q[:, 0]) - aside) < 0.02) * (np.abs(self.q[:, 1] - height) < 0.02)
        front = np.quantile(self.q[middle > 0, 2], 0.95)
        far = np.sqrt(((np.abs(self.q[:, 0]) - aside) / radius) ** 2 + ((self.q[:, 1] - height) / tall) ** 2 + ((front - self.q[:, 2]) / 0.085) ** 2)
        return legs * smooth(1.012, 0.988, far)

    # Paint ---------------------------------------------------------------------------------------------------------------

    def lay(self, where, color, rough=0.85, metal=0.0, team=0.0, keep=None):
        """Paints over: ``where`` 0 to 1, ``color`` one colour or one per texel (linear)."""
        w = np.clip(np.asarray(where, np.float32), 0, 1)
        color = np.broadcast_to(np.asarray(color, np.float32), self.color.shape)
        self.color += (color - self.color) * w[:, None]
        for name, value in (("rough", rough), ("metal", metal), ("team", team), ("keep", keep)):
            if value is not None:
                old = getattr(self, name)
                old += (np.asarray(value, np.float32) - old) * w

    def side(self, where, shade=1.0, rough=0.85, keep=None):
        """The side's own colour, ``shade`` of it."""
        w = np.clip(np.asarray(where, np.float32), 0, 1)
        self.shade += (np.asarray(shade, np.float32) - self.shade) * w
        for name, value in (("rough", rough), ("metal", 0.0), ("team", 1.0), ("keep", keep)):
            if value is not None:
                old = getattr(self, name)
                old += (value - old) * w

    def times(self, much):
        """Darkens or lightens whatever's there."""
        self.color *= much[:, None]
        self.shade *= much

    def raise_(self, where, metres):
        self.height += np.asarray(where, np.float32) * np.asarray(metres, np.float32)

    def across(self, cell):
        """Two directions along the surface, for a pattern woven into it (in cells)."""
        main = np.abs(self.n).argmax(1)
        first = np.where(main == 0, self.p[:, 2], self.p[:, 0])
        second = np.where(main == 1, self.p[:, 2], self.p[:, 1])
        return first / cell, second / cell

    def weave(self, where, cell=0.0034, depth=0.00007, ripstop=0.0):
        a, b = self.across(cell)
        h = np.sin(2 * np.pi * a) * np.sin(2 * np.pi * b)
        if ripstop:
            a, b = self.across(ripstop)
            line = np.maximum(np.exp(-((a % 1 - 0.5) / 0.09) ** 2), np.exp(-((b % 1 - 0.5) / 0.09) ** 2))
            h = h + 1.4 * line
        self.raise_(where, h * depth)

    def ribs(self, where, bone, tip, cell=0.0055, depth=0.0005):
        """Knitted ribs running along a limb."""
        a, b = self.at(bone), self.at(tip)
        along = (b - a) / np.linalg.norm(b - a)
        side_ = np.cross(along, [0.0, 0.0, 1.0])
        side_ /= np.linalg.norm(side_)
        deep = np.cross(along, side_)
        r = self.q - a
        turn = np.arctan2(r @ side_, r @ deep)
        radius = 0.045 if bone.endswith("Arm") else 0.17
        wave = np.sin(turn * radius / cell * 2 * np.pi)
        self.raise_(where, wave * depth)
        self.times((1 + 0.10 * np.asarray(where) * wave))

    def stitch(self, distance, where=1.0, groove=0.0011, width=0.0022):
        """A seam where ``distance`` (m) is 0, with a row of stitching each side."""
        d = np.abs(distance)
        where = np.asarray(where, np.float32)
        self.raise_(where * np.exp(-(d / width) ** 2), -groove)
        run = self.across(0.0042)
        dash = ((run[0] + run[1]) % 1 < 0.62) * np.exp(-((d - 0.0050) / 0.0011) ** 2)
        self.raise_(where * dash, 0.0002)
        self.times((1 - 0.35 * where * np.exp(-(d / width) ** 2) + 0.14 * where * dash))

    def mottle(self, where, cell, much, seed=0):
        self.times((1 + much * np.asarray(where) * cloudy(self.p, cell, seed)))

    def lens(self, tint, top, metal=0.92, rough=0.055):
        points = np.stack([np.radians(self.turn) * 0.115, self.q[:, 1]], 1)
        polygon = [(np.radians(a) * 0.115, y) for a, y in LENS[self.source]]
        d = np.where(self.on("Head", "headfront", "head_end") > 0.4, inside(points, polygon), -1.0)
        d = np.where(self.body & (self.q[:, 2] > -0.02), d, -1.0)
        frame = smooth(-0.0095, -0.0075, d)
        self.lay(frame, linear(rgb("#17181a")), 0.62, keep=0.4)
        self.raise_(frame * (1 - smooth(-0.004, 0.0, d)), 0.0012)
        glass = smooth(-0.0012, 0.0006, d)
        up = smooth(1.60, 1.72, self.q[:, 1])[:, None]
        # The sky in it at the top, the ground at the foot, and a glint across: what a visor shows whatever the light is.
        slant = (self.q[:, 1] - 1.655) * 0.8 + points[:, 0] * 0.55
        glint = np.exp(-((slant - 0.012) / 0.006) ** 2) + 0.6 * np.exp(-((slant - 0.027) / 0.0025) ** 2)
        color = linear(rgb(tint)) * (1 - up) + linear(rgb(top)) * up
        color = color * (1 + 0.55 * glint[:, None])
        self.lay(glass, color, rough, metal, 0.0, keep=0.0)
        self.no_height = glass
        self.open += (0.93 - self.open) * glass         # nor the shadows of the generated one's dents
        return glass, frame

    def lens_normals(self):
        """The shape's normals, the lens's as smooth as a moulded one: the generated mask's is flat bits, and a mirror shows each."""
        s = self.shape
        q, n = s["source"], s["n"].copy()
        head = self.at("Head")
        turn = np.arctan2(q[:, 0] - head[0], q[:, 2])
        polygon = [(np.radians(a) * 0.115, y) for a, y in LENS[self.source]]
        near = smooth(-0.010, -0.002, inside(np.stack([turn * 0.115, q[:, 1]], 1), polygon)) * (s["piece"] == 0) * (q[:, 2] > 0) * (n[:, 2] > -0.2)
        # As round up and down as across, its middle a little low, so the sky's in the top of it and the ground at the foot.
        middle = np.mean([y for _, y in polygon]) - 0.012
        round_ = np.stack([q[:, 0] - head[0], 1.1 * (q[:, 1] - middle), q[:, 2]], 1)
        round_ /= np.maximum(np.linalg.norm(round_, axis=1, keepdims=True), 1e-6)
        n += (round_ - n) * near[:, None]
        return (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)).astype(np.float32)

    # The finish ----------------------------------------------------------------------------------------------------------

    def normals(self):
        """The heights' slopes as a normal picture (green up), over the generated one's."""
        t = self.t
        grid_p = t.image(self.p, 1e6)
        grid_h = t.image(self.height, 0.0)
        step = 1 / 850.0 * 4            # neighbours further off than this are on another scrap
        def slope(axis):
            ahead_p, ahead_h = np.roll(grid_p, -1, axis), np.roll(grid_h, -1, axis)
            back_p, back_h = np.roll(grid_p, 1, axis), np.roll(grid_h, 1, axis)
            forward, backward = np.linalg.norm(ahead_p - grid_p, axis=2), np.linalg.norm(back_p - grid_p, axis=2)
            f, b = forward < step, backward < step
            rise = np.where(f, ahead_h - grid_h, 0) + np.where(b, grid_h - back_h, 0)
            run = np.where(f, forward, 0) + np.where(b, backward, 0)
            return np.where(run > 1e-6, rise / np.maximum(run, 1e-6), 0)
        along, down = slope(1)[t.filled], slope(0)[t.filled]
        flat = 1 - getattr(self, "no_height", 0)
        x = self.src_normal[:, 0] * self.keep - np.clip(along * flat, -1.2, 1.2)
        y = self.src_normal[:, 1] * self.keep + np.clip(down * flat, -1.2, 1.2)
        n = np.stack([x, y, np.maximum(self.src_normal[:, 2], 0.3)], 1)
        return n / np.linalg.norm(n, axis=1, keepdims=True)

    def dirt(self, much=1.0):
        """Dust and dried mud, thickest on the boots and thinning up the shins, on the knees and elbows and in the folds."""
        y = self.q[:, 1]
        patchy = np.clip(0.55 + 0.75 * cloudy(self.p, 0.07, 40), 0, 1)
        low = (1 - smooth(0.02, 0.50, y)) ** 1.6 * self.body
        amount = np.clip(low * patchy * 0.75 * much, 0, 0.62)
        self.lay(amount, linear(rgb("#7d6a4e")) * (1 + 0.2 * cloudy(self.p, 0.02, 44)[:, None]), 0.95, None, self.team * (1 - amount), None)

    def finish(self):
        shade = np.clip(self.open / 0.93, 0, 1) ** 1.1
        cloth = np.clip(self.shade * CLOTH[self.name], 0, 0.95)
        color = self.color + (NEUTRAL * cloth[:, None] - self.color) * self.team[:, None]
        color = color * (0.34 + 0.66 * shade)[:, None]
        t = self.t
        out = {
            "color": srgb(t.image(color, linear(np.array([0.25, 0.25, 0.25])))),
            "orm": t.image(np.stack([self.team, np.clip(self.rough, 0.04, 1), self.metal], 1), np.array([0, 0.85, 0], np.float32)),
            "normal": t.image(self.normals() * 0.5 + 0.5, np.array([0.5, 0.5, 1], np.float32)),
        }
        files = []
        for kind, picture in out.items():
            image = Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8))
            if kind == "orm":
                image = image.resize((SIZE // 2, SIZE // 2), Image.BOX)
            name = f"opponent_{self.name}_{kind}.jpg"
            image.save(MODELS / name, quality=90 if kind != "normal" else 92, subsampling=0 if kind != "color" else 1)
            files.append(name)
        s = self.shape
        mesh = {"POSITION": s["p"], "NORMAL": self.lens_normals(), "TEXCOORD_0": s["uv"], "JOINTS_0": s["joints"], "WEIGHTS_0": s["weights"], "indices": s["tri"]}
        material = {"name": "player", "doubleSided": True, "normalTexture": {"index": 2},
                    "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 1}}}
        bones = self.glb.bones()
        bones["LeftHand"], bones["RightHand"] = s["hands"]
        write(MODELS / f"opponent_{self.name}.glb", self.glb, mesh, files, material, bones)
        return files


# What everybody wears -----------------------------------------------------------------------------------------------------


def gloves(c, back, palm, trim):
    """Padded gloves: a tougher palm and fingertips, a moulded guard over the knuckles, a strap at the wrist."""
    g = c.piece == GLOVES
    q = c.inner
    c.lay(g, linear(rgb(back)), 0.82)
    c.mottle(g, 0.012, 0.10, 60)
    c.weave(g, 0.0030, 0.00006)
    front = smooth(0.000, 0.006, q[:, 0]) * (q[:, 1] > 0.018)
    c.lay(g * front, linear(rgb(palm)), 0.70)
    # The guard: a raised plate across the knuckles, in four parts.
    plate = g * smooth(-0.006, -0.010, q[:, 0]) * np.exp(-((q[:, 1] - 0.087) / 0.017) ** 4) * (np.abs(q[:, 2]) < 0.044)
    gap = np.exp(-(((q[:, 2] + 0.0007) / 0.0203 % 1 - 0.5) / 0.09) ** 2)
    c.lay(plate * (1 - gap), linear(rgb(trim)), 0.55)
    c.raise_(plate * (1 - gap), 0.0016)
    # The wrist strap.
    strap = g * np.exp(-((q[:, 1] + 0.002) / 0.0095) ** 6)
    c.lay(strap, linear(rgb(trim)), 0.75)
    c.raise_(strap, 0.0012)
    edge = g * np.exp(-((q[:, 1] + 0.031) / 0.003) ** 2)
    c.lay(edge, linear(rgb(trim)), 0.8)


def webbing(c, where, color, lines, depth=0.0006, rough=0.8):
    c.lay(where, linear(rgb(color)), rough)
    c.mottle(where, 0.02, 0.10, 31)
    c.raise_(where, np.sin(c.local[:, 1] / lines * 2 * np.pi) * depth * 0.35)
    c.raise_(where, np.sin(c.local[:, 0] / 0.0032 * 2 * np.pi) * 0.00006)


def goggle_strap(c, color, stripe):
    where = c.piece == STRAP
    webbing(c, where, color, 0.0040)
    middle = where * np.exp(-((c.local[:, 1] - c.local[where, 1].max() / 2) / 0.0058) ** 8)
    if stripe is None:
        c.side(middle, 0.95, 0.75)
    else:
        c.lay(middle, linear(rgb(stripe)), 0.75)


def boots(c, leather, sole, laces):
    """Everything below the ankle that isn't trouser: leather uppers with a toe cap and laces, on a thick dark sole."""
    foot = c.body * smooth(0.35, 0.6, c.on("LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase"))
    foot = foot * c.boot
    grain = 1 + 0.16 * cloudy(c.p, 0.012, 5) + 0.10 * noise(c.p, 0.003, 9)
    c.lay(foot, linear(rgb(leather)) * grain[:, None] * (0.6 + 0.9 * np.clip(c.lum / 0.05, 0, 1.2))[:, None] * 0.9, 0.62, keep=1.0)
    c.raise_(foot, noise(c.p, 0.004, 12) * 0.00012)
    c.lay(foot * (1 - smooth(0.022, 0.028, c.q[:, 1])), linear(rgb(sole)), 0.9)
    tongue = foot * (np.abs(c.lum - 0.03) < 0.5) * (c.n[:, 2] > 0.35) * smooth(0.075, 0.085, c.q[:, 1])
    row = np.exp(-((c.q[:, 1] / 0.011 % 1 - 0.5) / 0.17) ** 2)
    c.lay(tongue * row * 0.8, linear(rgb(laces)), 0.85)
    c.raise_(tongue * row, 0.0011)
    return foot


def neck(c, color):
    """The scarf round the neck, and nothing bare: whatever the generated heads had of throat and collar is cloth."""
    bare = c.body * c.bare
    folds = np.sin(c.q[:, 1] / 0.0125 * 2 * np.pi + 2.2 * noise(c.q, 0.05, 3) + 0.02 * c.turn)
    c.lay(bare, linear(rgb(color)) * (1 + 0.16 * folds + 0.10 * cloudy(c.p, 0.01, 8))[:, None], 0.92, 0.0, 0.0, 0.35)
    c.raise_(bare, folds * 0.0011)


# The three men ------------------------------------------------------------------------------------------------------------


def man_a(c):
    """The first: a race jersey in the side's colour with black panels, a full helmet, dark trousers."""
    y = c.q[:, 1]
    head = smooth(0.47, 0.53, c.on("Head", "head_end", "headfront")) * c.body
    # Where the jersey was green, with an edge as clean as a seam.
    hue = smooth(0.46, 0.54, c.even(c.body * smooth(0.20, 0.34, c.sat) * smooth(-0.04, 0.02, c.green), 0.007))
    skin = (c.src[:, 0] > c.src[:, 1] * 1.10) & (c.src[:, 1] > c.src[:, 2]) & (c.lum > 0.10)
    c.bare = np.maximum(((y > 1.49) & (y < 1.625) & (c.on("neck", "Head", "Spine", "headfront") > 0.6) & (skin | (c.lum > 0.20))).astype(np.float32) * (1 - hue), 0)
    c.boot = smooth(0.150, 0.135, y)
    # Everything starts as it was made, a little cleaner.
    base = linear(c.src)
    c.lay(c.body, base * 0.95, 0.86)
    legs = c.body * smooth(0.945, 0.935, y) * smooth(0.5, 0.7, c.on("Hips", "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg"))
    c.lay(legs, linear(rgb("#3a3d42")) * (0.45 + 0.75 * np.clip(c.lum / 0.052, 0, 1.6))[:, None], 0.88)
    c.mottle(legs, 0.05, 0.08, 20)
    c.weave(legs, 0.0032, 0.00006, ripstop=0.011)
    torso = c.body * smooth(0.925, 0.935, y) * (1 - head)
    shade = np.clip((c.lum / 0.30), 0.30, 1.7) ** 0.75
    c.side(torso * hue, shade * 0.98, 0.80)
    # The mesh of a race jersey: small holes in rows.
    a, b = c.across(0.0052)
    holes = np.exp(-(((a + 0.5 * (np.floor(b) % 2)) % 1 - 0.5) ** 2 + (b % 1 - 0.5) ** 2) / 0.035)
    jersey = torso * hue
    c.raise_(jersey, -0.00035 * holes)
    c.times((1 - 0.16 * jersey * holes))
    dark = torso * (1 - hue)
    c.lay(dark, linear(rgb("#24262a")) * (0.5 + 0.8 * np.clip(c.lum / 0.03, 0, 1.8))[:, None], 0.72)
    c.weave(dark, 0.0045, 0.00014)
    neck(c, "#1d1f23")
    # Pods on the belt: smoked plastic with lighter lids.
    belt = torso * smooth(1.045, 1.055, y) * smooth(1.195, 1.185, y) * smooth(0.6, 0.8, c.on("Hips", "Spine02", "Spine01")) * (1 - hue)
    c.lay(belt, linear(rgb("#1e2023")) * (0.55 + 0.7 * np.clip(c.lum / 0.03, 0, 1.6))[:, None], 0.78)
    pods = belt * (np.abs(c.q[:, 0]) < 0.10) * (c.q[:, 2] > 0.10) * smooth(0.02, 0.05, c.lum)
    c.lay(pods, linear(rgb("#8b9096")) * np.clip(c.lum / 0.22, 0.25, 1.5)[:, None], 0.32)
    # The helmet: the shell in the side's colour over a black mask, with a dark band between.
    c.lay(head * (1 - c.bare), linear(rgb("#1b1d20")) * (0.6 + 0.7 * np.clip(c.lum / 0.03, 0, 1.6))[:, None], 0.55, keep=1.0)
    line = np.interp(np.abs(c.turn), [0, 50, 75, 110, 180], [1.712, 1.712, 1.700, 1.668, 1.650])
    shell = head * smooth(-0.001, 0.001, y - line)
    ridge = np.exp(-((np.abs(c.q[:, 0]) - 0.022) / 0.0035) ** 2) * (c.n[:, 1] > 0.15)
    c.side(shell, 0.64 + 0.04 * cloudy(c.p, 0.04, 2), 0.34)
    c.lay(shell * ridge, linear(rgb("#1b1d20")), 0.45)
    c.raise_(head * np.exp(-((y - line) / 0.0022) ** 2), -0.0012)
    c.times((1 - 0.5 * head * np.exp(-((y - line) / 0.002) ** 2)))
    # Vents along the jaw.
    jaw = head * (y < 1.606) * (y > 1.555) * (np.abs(c.turn) < 60) * (c.q[:, 2] > 0.04)
    slots = np.exp(-(((y + 0.0022 * np.abs(c.turn) * 0.1) / 0.0125 % 1 - 0.5) / 0.15) ** 2) * smooth(9, 12, np.abs(c.turn)) * smooth(48, 44, np.abs(c.turn))
    c.lay(jaw * slots, linear(rgb("#08090a")), 0.9)
    c.raise_(jaw * slots, -0.0012)
    c.lens("#1c2733", "#8fa6bd")
    pads = c.knee_pads(0.175, 0.505, 0.064, 0.098)
    c.lay(pads, linear(rgb("#202225")), 0.6)
    c.raise_(pads, 0.0008)
    boots(c, "#2c2b2b", "#131313", "#54565a")
    gloves(c, "#2b2d31", "#17181a", "#5d6167")
    # A flash of the side's colour on the back of the glove.
    q = c.inner
    c.side((c.piece == GLOVES) * smooth(-0.004, -0.009, q[:, 0]) * np.exp(-((q[:, 1] - 0.045) / 0.013) ** 6) * (np.abs(q[:, 2]) < 0.026), 0.95, 0.8)
    c.dirt(0.8)


def circle(radius, sides=28):
    return [(radius * np.cos(t), radius * np.sin(t)) for t in np.linspace(0, 2 * np.pi, sides, endpoint=False)]


def second_body(c):
    """What the two men made out of the second generated one have in common: where his things are."""
    y = c.q[:, 1]
    z = {}
    z["head"] = smooth(0.47, 0.53, c.on("Head", "head_end", "headfront")) * c.body
    shell = smooth(0.03, 0.07, c.green) * smooth(0.10, 0.16, c.sat)
    z["mask"] = z["head"] * np.clip(shell + (np.abs(c.turn) < 57) * (c.q[:, 2] > 0.055) * (y < 1.728), 0, 1) * (np.abs(c.turn) < 88)
    z["mask"] *= y > np.interp(np.abs(c.turn), [0, 25, 42, 60, 88], [1.535, 1.540, 1.566, 1.585, 1.592])      # above the jaw's line
    skin = (c.src[:, 0] > c.src[:, 1] * 1.08) & (c.src[:, 1] > c.src[:, 2]) & (c.lum > 0.07)
    # The neck ends in a round neckline: what's inside an upright post through the collar.
    middle = c.at("neck")
    post = np.hypot(c.q[:, 0] / 0.088, (c.q[:, 2] - middle[2] - 0.012) / 0.092) - 1
    z["neckline"] = post * 0.09
    low = (y > 1.44) & (y < 1.60) & (post < 0)
    c.bare = (low | ((y >= 1.60) & (y < 1.64) & skin)).astype(np.float32) * (1 - z["mask"]) * c.body * (c.on("neck", "Head", "Spine", "headfront", "LeftShoulder", "RightShoulder") > 0.5)
    c.boot = np.where(c.sat < 0.30, 1, smooth(0.09, 0.07, y)) * smooth(0.155, 0.14, y)
    torso = c.on("Hips", "Spine02", "Spine01", "Spine", "LeftShoulder", "RightShoulder", "neck", "LeftUpLeg", "RightUpLeg")
    arms = c.on("LeftArm", "RightArm", "LeftForeArm", "RightForeArm", "LeftHand", "RightHand", "LeftShoulder", "RightShoulder")
    z["jersey"] = c.body * (1 - z["head"]) * (1 - c.bare) * np.where(arms > 0.5, 1, smooth(0.9310, 0.9320, y))
    z["belt"] = c.body * (torso > 0.6) * (arms < 0.4) * smooth(1.036, 1.040, y) * smooth(1.196, 1.192, y)
    pod = np.min([np.hypot((c.q[:, 0] - x) / 0.036, 0 * y) for x in (-0.062, 0.0, 0.062)], 0)
    z["pods"] = c.body * (c.q[:, 2] > 0.125) * (np.abs(c.q[:, 0]) < 0.105) * smooth(0.988, 0.992, y) * smooth(1.215, 1.210, y) * (torso > 0.6) * (pod < 1)
    z["legs"] = c.body * (1 - z["jersey"]) * (1 - z["head"]) * (1 - c.bare)
    z["pads"] = c.knee_pads(0.178, 0.508, 0.066, 0.096)
    return z


def belt_and_pods(c, z, web, pod):
    level = np.clip(c.lum / 0.03, 0, 2.0)
    c.lay(z["belt"], linear(rgb(web)) * (0.6 + 0.5 * level)[:, None], 0.8)
    c.weave(z["belt"], 0.0042, 0.00010)
    c.lay(z["pods"], linear(rgb(pod)) * (0.8 + 0.25 * np.clip(level, 0, 1.4))[:, None], 0.30, keep=0.5)
    lid = z["pods"] * smooth(1.172, 1.175, c.q[:, 1])
    c.lay(lid, linear(rgb("#1a1b1d")), 0.42)
    c.raise_(z["pods"] * np.exp(-((c.q[:, 1] - 1.173) / 0.0016) ** 2), -0.0012)
    return z["pods"]


def man_b(c):
    """The second, stocky: camouflage, the smock's in the side's colour and the trousers' in the wood's, a hood, a mask shell in the side's colour."""
    y = c.q[:, 1]
    z = second_body(c)
    c.lay(c.body, linear(c.src) * 0.9, 0.88)
    smock = z["jersey"]
    patches = np.clip(c.lum / 0.16, 0.10, 2.4) ** 0.55
    c.side(smock, np.clip(patches, 0.42, 1.38), 0.86)
    c.weave(smock, 0.0034, 0.00007, ripstop=0.010)
    legs = z["legs"]
    c.lay(legs, linear(c.src) * np.array([0.95, 0.90, 0.88]) * 0.92, 0.88)
    c.weave(legs, 0.0034, 0.00007, ripstop=0.010)
    cuffs = smock * smooth(0.62, 0.8, c.on("LeftHand", "RightHand", "LeftForeArm", "RightForeArm"))
    for arm, hand in (("LeftForeArm", "LeftHand"), ("RightForeArm", "RightHand")):
        a, b = c.at(arm), c.at(hand)
        along = ((c.q - a) @ (b - a)) / ((b - a) @ (b - a))
        band = cuffs * (np.sign(c.q[:, 0]) == np.sign(a[0])) * smooth(0.985, 1.0, along)
        c.lay(band, linear(rgb("#22252a")), 0.88)
        c.ribs(band, arm, hand)
    belt_and_pods(c, z, "#2a2b2a", "#5a5f58")
    c.lay(z["pads"], linear(rgb("#33362f")), 0.62)
    c.raise_(z["pads"], 0.0010)
    hood = z["head"] * (1 - z["mask"])
    c.lay(hood, linear(rgb("#25282b")) * (1 + 0.12 * cloudy(c.p, 0.03, 4))[:, None], 0.93)
    c.weave(hood, 0.0040, 0.00016)
    neck(c, "#25282b")
    collar = smock * (y > 1.42) * smooth(-0.001, 0.001, z["neckline"]) * smooth(0.0150, 0.0135, z["neckline"])
    c.side(collar, 0.62 + 0.08 * np.sin(c.turn * 1.4), 0.9, keep=0.2)
    c.raise_(collar, 0.0012)
    c.side(z["mask"], np.clip(c.lum / 0.16, 0.45, 1.25) ** 0.6 * 1.02, 0.42)
    mask_vents(c, z["mask"])
    c.lens("#0b2a33", "#3fa3a6")
    goggle_strap(c, "#17191c", None)
    boots(c, "#33302c", "#151413", "#6a655a")
    gloves(c, "#2f3331", "#1a1b1b", "#4d534c")
    c.dirt(1.0)


def mask_vents(c, mask, dark="#0c0d0e"):
    y = c.q[:, 1]
    side_ = np.abs(c.turn)
    slots = np.exp(-(((y - 1.583 + 0.00035 * (side_ - 20)) / 0.0130 % 1 - 0.5) / 0.14) ** 2) * smooth(11, 14, side_) * smooth(40, 36, side_)
    where = mask * slots * (y > 1.562) * (y < 1.618) * (c.q[:, 2] > 0.05)
    c.lay(where, linear(rgb(dark)), 0.92)
    c.raise_(where, -0.0014)
    ear = mask * inside(np.stack([(side_ - 74) * 0.0019, y - 1.655], 1), circle(0.017))
    c.lay(np.clip(ear * 1500, 0, 1) * (np.sin(c.q[:, 1] / 0.0062 * 2 * np.pi) > 0.1), linear(rgb(dark)), 0.92)


def man_c(c):
    """The third, long and lean: a hooded sweatshirt and a cap in the side's colour, a chest rig, stone trousers, a dark mask with an amber lens."""
    y = c.q[:, 1]
    z = second_body(c)
    c.lay(c.body, linear(rgb("#2a2c30")), 0.9)
    # The sweatshirt: brushed cotton, flecked, with a pouch pocket's seam, ribbed cuffs and hem.
    top = z["jersey"]
    fleck = 1 + 0.10 * noise(c.p, 0.0024, 70) + 0.10 * cloudy(c.p, 0.09, 71)
    c.side(top, fleck, 0.93, keep=0.8)
    c.weave(top, 0.0040, 0.00010)
    hem = top * smooth(0.985, 0.980, y) * (c.on("Hips", "LeftUpLeg", "RightUpLeg", "Spine02") > 0.5)
    c.ribs(hem, "Hips", "Spine02", 0.0062)
    c.stitch(y - 0.983, top * (c.on("Hips", "LeftUpLeg", "RightUpLeg", "Spine02") > 0.5) * (c.on("LeftHand", "RightHand", "LeftForeArm", "RightForeArm") < 0.2))
    for arm, hand in (("LeftForeArm", "LeftHand"), ("RightForeArm", "RightHand")):
        a, b = c.at(arm), c.at(hand)
        along = ((c.q - a) @ (b - a)) / ((b - a) @ (b - a))
        mine = top * (np.sign(c.q[:, 0]) == np.sign(a[0])) * (c.on(arm, hand) > 0.5)
        c.ribs(mine * smooth(0.90, 0.92, along), arm, hand)
        c.stitch((along - 0.90) * np.linalg.norm(b - a), mine)
    # The seam round each shoulder, where a sleeve's set in.
    for arm, shoulder in (("LeftArm", 1), ("RightArm", -1)):
        c.stitch((c.q[:, 0] * shoulder - 0.200) + 0.22 * (y - 1.40), top * (y > 1.27) * (c.on(arm, arm.replace("Arm", "Shoulder"), "Spine", "Spine01") > 0.5))
    # Trousers.
    legs = z["legs"]
    c.lay(legs, linear(rgb("#8c7f66")) * (1 + 0.10 * cloudy(c.p, 0.10, 21) + 0.06 * noise(c.p, 0.003, 25))[:, None], 0.9, keep=1.0)
    c.weave(legs, 0.0036, 0.00009)
    c.stitch(np.where(c.n[:, 0] * np.sign(c.q[:, 0]) > 0.4, c.q[:, 2] + 0.02, 1.0), legs * (y > 0.14))
    # Pads with straps round the knees.
    strap = legs * (np.exp(-((y - 0.462) / 0.012) ** 8) + np.exp(-((y - 0.558) / 0.012) ** 8)) * (y < 0.62)
    c.lay(strap, linear(rgb("#3b3a35")), 0.85)
    c.raise_(strap, 0.0009)
    c.lay(z["pads"], linear(rgb("#1c1d1f")), 0.50)
    ridge = np.exp(-(((y - 0.508) / 0.030 % 1 - 0.5) / 0.10) ** 2)
    c.raise_(z["pads"], 0.0014 - 0.0010 * ridge)
    belt_and_pods(c, z, "#38352e", "#23262a")
    neck(c, "#2a2c30")
    # The head: a close hood, a cap over it, the mask.
    hood_ = z["head"] * (1 - z["mask"])
    c.lay(hood_, linear(rgb("#2a2c30")) * (1 + 0.10 * cloudy(c.p, 0.03, 4))[:, None], 0.93, keep=0.4)
    c.weave(hood_, 0.0040, 0.00016)
    line = np.interp(np.abs(c.turn), [0, 60, 110, 180], [1.745, 1.722, 1.690, 1.668])
    cap = z["head"] * smooth(-0.0012, 0.0008, y - line) * (1 - z["mask"])
    c.side(cap, 1.0 + 0.07 * cloudy(c.p, 0.03, 80), 0.88, keep=0.2)
    c.weave(cap, 0.0032, 0.00010)
    crown = np.hypot(c.q[:, 0], c.q[:, 2] + 0.012)
    around = np.degrees(np.arctan2(c.q[:, 0], c.q[:, 2] + 0.012)) + 30
    spoke = np.abs((around / 60 + 0.5) % 1 - 0.5) * np.radians(60) * crown
    c.stitch(spoke, cap)
    c.stitch(y - line - 0.004, cap, 0.0006)
    button = z["head"] * smooth(0.0085, 0.007, crown) * (y > 1.77)
    c.side(button, 0.75, 0.8)
    c.raise_(button, 0.002)
    for piece, shade in ((CAP_BRIM, 0.82), (UNDER_BRIM, 0.40)):
        brim = c.piece == piece
        c.side(brim, shade, 0.85)
        c.weave(brim, 0.0032, 0.00010)
        c.raise_(brim, 0.00025 * np.sin(c.local[:, 1] / 0.0075 * 2 * np.pi))
    c.lay(z["mask"], linear(rgb("#2d3034")) * np.clip(c.lum / 0.16, 0.5, 1.3)[:, None] ** 0.5, 0.45)
    mask_vents(c, z["mask"])
    c.lens("#6d2408", "#ffb030", 0.95, 0.06)
    # The hood of the sweatshirt, down.
    hood_down = c.piece == HOOD
    c.side(hood_down, fleck * 0.98, 0.93)
    c.weave(hood_down, 0.0040, 0.00010)
    wrinkle = cloudy(c.p * np.array([1.0, 2.2, 1.0]), 0.035, 90)
    c.raise_(hood_down, wrinkle * 0.0032)
    # The rig.
    panel = c.piece == RIG
    webbing(c, panel, "#34352f", 0.0255, 0.0020)
    pouch = c.piece == POUCH
    c.lay(pouch, linear(rgb("#3d3e36")), 0.88)
    c.mottle(pouch, 0.03, 0.14, 50)
    c.weave(pouch, 0.0032, 0.00009, ripstop=0.009)
    down = c.local[:, 1] / max(c.local[pouch, 1].max(), 1e-6)
    flap = pouch * smooth(0.475, 0.47, down)
    c.times((1 + 0.16 * flap))
    tab = pouch * np.exp(-((down - 0.40) / 0.13) ** 8) * smooth(0.012, 0.010, np.abs(c.local[:, 0] - c.local[pouch, 0].max() / 2))
    c.lay(tab, linear(rgb("#1c1d1c")), 0.8)
    c.raise_(tab, 0.0014)
    webbing(c, c.piece == SHOULDER, "#2b2c28", 0.0046)
    goggle_strap(c, "#17191c", "#c98a2b")
    boots(c, "#5d432c", "#1b1714", "#a08a62")
    gloves(c, "#84745a", "#232322", "#2e2f2e")
    c.dirt(0.9)


ABOUT = {
    "a": ("The first man: a race jersey and helmet shell in the side's colour, black panels, a scarf at the neck, dark trousers, a smoked lens.",
          "tools/art/players/source_a.glb, a model generated for this game in Phase 2 (its record's prompt: a full-body paintball player in full gear, an "
          "athletic man in a green and black jersey)"),
    "b": ("The second man, stocky: a camouflage smock and mask shell in the side's colour, woodland trousers, a dark hood, a teal lens, a goggle strap.",
          "tools/art/players/source_b.glb, a model generated for this game in Phase 2 (a full-body paintball player in full gear, a stocky man in woodland camouflage)"),
    "c": ("The third man, long and lean: a hooded sweatshirt and a backwards cap in the side's colour, a chest rig with pouches, stone trousers, tan gloves, "
          "a dark mask with an amber lens.", "the second man's body, tools/art/players/source_b.glb, slimmed"),
}

IMPORT = (
    '[remap]\n\nimporter="texture"\ntype="CompressedTexture2D"\n\n[params]\n\ncompress/mode=2\ncompress/high_quality={high}\ncompress/normal_map={normal}\n'
    "mipmaps/generate=true\ndetect_3d/compress_to=0\n"
)

if __name__ == "__main__":
    folder = sys.argv[1]
    for which in sys.argv[2:] or ["a", "b", "c"]:
        canvas = Canvas(which, folder)
        {"a": man_a, "b": man_b, "c": man_c}[which](canvas)
        made = canvas.finish()
        for file in made:
            settings = MODELS / f"{file}.import"
            if not settings.exists():
                settings.write_text(IMPORT.format(normal=1 if "normal" in file else 2, high="true" if "color" in file else "false"))
        what, source = ABOUT[which]
        records.put("model", f"opponent_{which}", "tools/art/players.sh", f"{what} From {source}.",
                    [f"res://art/models/opponent_{which}.glb"] + [f"res://art/models/{f}" for f in made],
                    f"{len(canvas.shape['tri'])} triangles, modelled gloves, the side's colour through the red of _orm")
        print(f"PLAYERS {which}: painted, {', '.join(made)}")
