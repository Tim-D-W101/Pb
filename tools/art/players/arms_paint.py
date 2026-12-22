"""Paints your own arms in first person (tools/art/hands.sh, after arms.py has shaped them) as paint.py paints the players:
padded gloves with a moulded guard on the knuckles and the backs of the fingers, and the sleeve of a race jersey, black
with a panel of the side's colour. The pictures are read as the players' are (paint.py says what's in each).

  python3 tools/art/players/arms_paint.py <folder of the arrays>
"""
import pathlib
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import glove  # noqa: E402  (its plain numbers; Blender isn't needed for them)
from glb import write_plain  # noqa: E402
from paint import GLOVES, IMPORT, MODELS, NEUTRAL, Canvas, cloudy, linear, records, rgb, smooth, srgb  # noqa: E402
from texels import Texels  # noqa: E402

SIZE = 1024
SLEEVE = 9
POSE = {"trigger": "grip", "support": "fist"}
# They're held up to the sun right in front of you: painted as bright as the players are, a sleeve burnt out to yellow.
SUN = 0.58


class Arm(Canvas):
    """One arm's texels. It's in its hand's own frame, not on a body, so it has none of the body's bones."""

    def __init__(self, name, s):
        self.name = name
        self.s = s
        self.t = t = Texels(s["uv"], s["tri"], SIZE, 4)
        self.p = self.q = t.of(s["p"])
        self.inner = t.of(s["inner"])
        n = t.of(s["n"])
        self.n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
        self.open = t.of(s["open"])
        self.piece = s["piece"][s["tri"][t.tri, 0]]
        m = len(self.p)
        self.src_normal = np.tile(np.array([0, 0, 1], np.float32), (m, 1))
        self.color = np.zeros((m, 3), np.float32)
        self.shade, self.keep = np.ones(m, np.float32), np.ones(m, np.float32)
        self.rough = np.full(m, 0.85, np.float32)
        self.metal, self.team, self.height = (np.zeros(m, np.float32) for _ in range(3))

    def fingers(self):
        """For each texel of the glove: the finger it's nearest (4 is the thumb), how far along it in joints (0 to 3), how far
        round from its back (1) to its pad (-1), and how far from its middle (m)."""
        best = np.full(len(self.p), 1e9)
        which, along, back = np.zeros(len(self.p), int), np.zeros(len(self.p)), np.zeros(len(self.p))
        q = self.inner
        axis = np.array([glove.GRIP_X, glove.GRIP_Y])
        for f, line in enumerate(glove.joints(POSE[self.name])):
            line = np.array(line)
            for k, (a, b) in enumerate(zip(line, line[1:])):
                way = b - a
                t = np.clip((q - a) @ way / (way @ way), 0, 1)
                near = a + t[:, None] * way
                far = np.linalg.norm(q - near, axis=1)
                out = np.concatenate([near[:, :2] - axis, np.zeros((len(q), 1))], 1)
                if f == 0 and POSE[self.name] == "grip":
                    out[:] = [-1, 0.25, 0]              # laid along the marker: its back is the hand's
                out -= (out @ way)[:, None] * way / (way @ way)
                out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)
                won = far < best
                best[won], which[won], along[won] = far[won], f, (k + t)[won]
                back[won] = (((q - near) * out).sum(1) / np.maximum(far, 1e-5))[won]
        return which, along, back, best

    def glove(self):
        g = (self.piece == GLOVES).astype(np.float32)
        q = self.inner
        which, along, back, far = self.fingers()
        # Stretch cloth over the back (pale, to show against a black marker), a grippy palm, and a seam where they meet.
        self.lay(g, linear(rgb("#8b8476")), 0.86)
        self.mottle(g, 0.010, 0.08, 60)
        hand = smooth(0.088, 0.070, q[:, 1]) * (np.abs(q[:, 2]) < 0.05)
        finger = g * (1 - hand) * (far < 0.02)
        thumb = finger * (which == 4)
        palm = np.maximum(g * hand * smooth(0.001, 0.005, q[:, 0]) * (q[:, 1] > 0.012), finger * smooth(-0.02, -0.16, back))
        self.weave(g * (1 - palm), 0.0021, 0.00005)
        self.lay(palm, linear(rgb("#141517")), 0.66)
        dots = self.across(0.0036)
        dot = np.clip(1 - 2.6 * np.hypot(dots[0] % 1 - 0.5, dots[1] % 1 - 0.5), 0, 1)
        self.raise_(palm, 0.00022 * dot)
        self.stitch(np.where(finger > 0, (back + 0.09) * 0.0105, 1.0), finger * (which < 4) * (along > 0.25), groove=0.0006, width=0.0010)
        # A moulded guard on the back of each joint, softer over the knuckles between them.
        part = along % 1
        joint = smooth(0.13, 0.20, part) * smooth(0.87, 0.80, part) * (along < 2.72)
        guard = finger * (which < 4) * smooth(0.52, 0.62, back) * joint
        guard = np.maximum(guard, thumb * smooth(0.55, 0.65, back) * joint * (along > 1))
        self.lay(guard, linear(rgb("#2e3136")), 0.46)
        self.raise_(guard, 0.0011)
        rib = np.exp(-((part - 0.5) / 0.045) ** 2) * guard
        self.raise_(rib, -0.0007)
        # Across the knuckles: one plate in four parts, ribbed.
        plate = g * smooth(-0.007, -0.0105, q[:, 0]) * np.exp(-((q[:, 1] - 0.083) / 0.0165) ** 6) * (np.abs(q[:, 2]) < 0.043)
        gap = np.exp(-(((q[:, 2] + 0.0007) / 0.0203 % 1 - 0.5) / 0.08) ** 2)
        self.lay(plate * (1 - gap), linear(rgb("#2e3136")), 0.46)
        self.raise_(plate * (1 - gap), 0.0016)
        for y in (0.077, 0.083, 0.089):
            self.raise_(plate * (1 - gap) * np.exp(-((q[:, 1] - y) / 0.0011) ** 2), -0.0009)
        # The side's colour on the back of the hand, an arrow of it, with a stitched edge.
        flash = q[:, 1] + 0.42 * np.abs(q[:, 2]) - 0.050
        on = g * smooth(-0.004, -0.008, q[:, 0]) * smooth(0.0125, 0.0115, np.abs(flash)) * (np.abs(q[:, 2]) < 0.029)
        self.side(on, 0.95, 0.72)
        self.stitch(np.abs(flash) - 0.0120, g * smooth(-0.004, -0.008, q[:, 0]) * (np.abs(q[:, 2]) < 0.030), groove=0.0006, width=0.0011)
        # The wrist: a strap with its tab, and the cuff's bound edge, both in the side's colour.
        strap = g * np.exp(-((q[:, 1] + 0.000) / 0.0105) ** 8)
        self.lay(strap, linear(rgb("#17181a")), 0.80)
        self.raise_(strap, 0.0013)
        tab = strap * smooth(-0.006, -0.009, q[:, 2] * 0.5 + q[:, 0] * 0.6) * (np.abs(q[:, 1]) < 0.0085)
        self.side(tab, 0.95, 0.62)
        self.raise_(tab, 0.0008)
        self.stitch(np.abs(q[:, 1]) - 0.0066, tab, groove=0.0004, width=0.0009)
        cuff = g * (q[:, 1] < -0.012)
        turn = np.arctan2(q[:, 2], q[:, 0])
        self.raise_(cuff * (q[:, 1] > -0.029), 0.00045 * np.sin(turn * 34))
        self.side(g * (q[:, 1] < -0.030), 0.95, 0.75)
        self.times(1 - 0.22 * g * smooth(0.45, 0.9, cloudy(q, 0.016, 71)))
        # Worn paler on the raised edges.
        self.times(1 + 0.18 * np.maximum(guard, plate * (1 - gap)) * np.clip(cloudy(q, 0.004, 77), 0, 1))

    def sleeve(self):
        s = (self.piece == SLEEVE).astype(np.float32)
        t, r = self.inner[:, 0], self.inner[:, 1]
        around = t * 0.29
        self.lay(s, linear(rgb("#1c1e22")), 0.88)
        # An open mesh: rows of small holes, every other one set across by half.
        cell = 0.0030
        row = np.floor(r / cell)
        hole = np.exp(-(((around / cell + 0.5 * (row % 2)) % 1 - 0.5) ** 2 + (r / cell % 1 - 0.5) ** 2) / 0.045)
        knit = s * smooth(0.058, 0.064, r)
        # The panel: over the back of the arm, wider up it, its near end cut to a point, with a thin line off its edge.
        middle = np.abs(t - 0.53) * 0.29
        edge = middle + 0.55 * np.maximum(0.105 - r, 0) - (0.040 + 0.10 * np.clip(r - 0.10, 0, 1))
        panel = s * smooth(0.0008, -0.0008, edge) * smooth(0.0705, 0.072, r)
        line = s * smooth(0.0030, 0.0022, np.abs(edge - 0.0085)) * smooth(0.0705, 0.072, r)
        self.side(np.maximum(panel, line), 1.0, 0.86)
        # A darker chevron across it, and a pale one.
        chevron = (r - 0.55 * middle) % 0.115
        self.shade *= 1 - 0.30 * panel * smooth(0.052, 0.053, chevron) * smooth(0.082, 0.081, chevron)
        self.stitch(edge - 0.0040, s * (r > 0.074), groove=0.0006, width=0.0010)
        self.raise_(knit, -0.00020 * hole)
        self.times(1 - 0.20 * knit * hole)
        # The knitted cuff the glove goes over.
        rib = s * smooth(0.060, 0.056, r)
        wave = np.sin(2 * np.pi * around / 0.0052)
        self.raise_(rib, 0.0006 * wave)
        self.times(1 + 0.12 * rib * wave)
        self.stitch(r - 0.0600, s, groove=0.0008, width=0.0013)
        self.mottle(s, 0.05, 0.05, 81)

    def pictures(self, into):
        shade = np.clip(self.open / 0.95, 0, 1) ** 0.9
        color = self.color + (NEUTRAL * np.clip(self.shade, 0, 1.55)[:, None] - self.color) * self.team[:, None]
        color *= (0.40 + 0.60 * shade)[:, None] * SUN
        rows = {"color": srgb(color), "orm": np.stack([self.team, np.clip(self.rough, 0.04, 1), self.metal], 1), "normal": self.normals() * 0.5 + 0.5}
        for kind, values in rows.items():
            into[kind][self.t.filled] = values
        return self.t.filled


def main(folder):
    data = np.load(pathlib.Path(folder) / "arms.npz")
    out = {"color": np.full((SIZE, SIZE, 3), 0.16, np.float32), "orm": np.tile(np.array([0, 0.85, 0], np.float32), (SIZE, SIZE, 1)),
           "normal": np.tile(np.array([0.5, 0.5, 1], np.float32), (SIZE, SIZE, 1))}
    meshes = {}
    for name in POSE:
        s = {key[len(name) + 1:]: data[key] for key in data.files if key.startswith(name + "_")}
        arm = Arm(name, s)
        arm.glove()
        arm.sleeve()
        arm.pictures(out)
        meshes[name] = {"POSITION": s["p"], "NORMAL": s["n"], "TEXCOORD_0": s["uv"], "indices": s["tri"]}
    files = []
    for kind, picture in out.items():
        name = f"arms_{kind}.jpg"
        Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8)).save(MODELS / name, quality=92, subsampling=0)
        settings = MODELS / f"{name}.import"
        if not settings.exists():
            settings.write_text(IMPORT.format(normal=1 if kind == "normal" else 2, high="true" if kind == "color" else "false"))
        files.append(name)
    material = {"name": "arms", "normalTexture": {"index": 2}, "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 1}}}
    write_plain(MODELS / "arms.glb", meshes, files, material)
    triangles = sum(len(m["indices"]) for m in meshes.values())
    records.put("model", "arms", "tools/art/hands.sh",
                "Your own arms in first person: two padded grey gloves, one closed round a pistol grip with its first finger on the trigger, one in a fist round a "
                "foregrip, each with the sleeve of a black race jersey that has a panel of the side's colour.",
                ["res://art/models/arms.glb"] + [f"res://art/models/{f}" for f in files], f"{triangles} triangles for the two, one material")
    print(f"ARMS painted, {triangles} triangles, {', '.join(files)}")


main(sys.argv[1])
