"""Your own arms in first person, for tools/art/hands.sh: the same gloves the players wear (glove.py), finer, each with the
sleeve of a jersey running back out of view. One is closed round the pistol grip with its first finger on the trigger, the
other round the foregrip (or a pod). Each is in its hand's own frame, in metres: the middle of what it holds at the origin,
+Y along the hand, +X out of the palm, the thumb at +Z (the trigger hand is a right hand, its thumb at -Z).

  blender -b --factory-startup -P tools/art/players/arms.py -- <folder for the arrays>
"""
import pathlib
import sys

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import glove  # noqa: E402

GLOVES, SLEEVE = 8, 9
SIZE = 1024
# How the wrist bends: the forearm falls away from the thumb by this much (degrees), and how long it is (m).
ARMS = {"trigger": ("grip", -1, 36.0), "support": ("fist", 1, 27.0)}
LONG, AROUND, ALONG = 0.36, 30, 40


def noise(x, y, seed):
    """Smooth random values going round in x (turns), -1 to 1."""
    total = 0
    generator = np.random.default_rng(seed)
    for k in range(1, 5):
        for m in (1, 2, 3):
            phase, turn, size = generator.uniform(0, 2 * np.pi), generator.uniform(-1, 1), generator.uniform(0.4, 1) / k
            total = total + size * np.sin(2 * np.pi * (m * x + turn * 2 * y) + phase + k * 5 * y)
    return total / 4


def sleeve(bend, side, seed):
    """The sleeve: a tube that starts inside the glove's cuff, bends with the wrist and widens to the elbow, creased across."""
    turn = np.linspace(0, 2 * np.pi, AROUND + 1)
    run = np.linspace(0, 1, ALONG + 1) ** 1.15 * (LONG + 0.05) - 0.012
    # Where the middle of the tube is, and which way it's going, at each ring.
    angle = np.radians(bend) * np.clip((run - 0.022) / 0.055, 0, 1) ** 2 * (3 - 2 * np.clip((run - 0.022) / 0.055, 0, 1))
    way = np.stack([np.zeros_like(angle), -np.cos(angle), -np.sin(angle) * side], 1)
    middle = np.cumsum(np.concatenate([[[0.001, 0, 0]], way[:-1] * np.diff(run)[:, None]]), 0)
    middle -= [0, run[0], 0]
    radius = np.interp(run, [-0.012, 0.03, 0.05, 0.12, 0.22, 0.42], [0.0255, 0.0285, 0.0325, 0.0400, 0.0465, 0.0530])
    points = np.zeros((ALONG + 1, AROUND + 1, 3))
    deep = np.stack([np.zeros_like(angle), np.sin(angle) * side * -1, np.cos(angle)], 1)
    t, r = np.meshgrid(turn / (2 * np.pi), run, indexing="xy")
    # Creases: across the arm, bunched where the cloth is pushed up at the cuff, long and shallow further back.
    push = np.exp(-((r - 0.055) / 0.03) ** 2)
    crease = 0.0026 * push * np.sin(2 * np.pi * (r / 0.021 + 0.35 * np.sin(2 * np.pi * t + seed) + 0.2 * noise(t, r / 0.1, seed)))
    crease += 0.0030 * np.clip((r - 0.03) / 0.05, 0, 1) * noise(t, r / 0.16, seed + 3)
    crease *= np.clip((r - 0.022) / 0.02, 0, 1)
    for i in range(ALONG + 1):
        out = np.cos(turn)[:, None] * np.array([1.0, 0, 0]) * 0.90 + np.sin(turn)[:, None] * deep[i]
        points[i] = middle[i] + out * (radius[i] + crease[i])[:, None]
    points[:, -1] = points[:, 0]
    across, down = np.gradient(points, axis=1), np.gradient(points, axis=0)
    across[:, 0] = across[:, -1] = (points[:, 1] - points[:, -2]) / 2
    normals = np.cross(across, down)
    normals /= np.linalg.norm(normals, axis=2, keepdims=True)
    outward = points - middle[:, None]
    if (normals * outward).sum() < 0:
        normals = -normals
    index = np.arange((ALONG + 1) * (AROUND + 1)).reshape(ALONG + 1, AROUND + 1)
    a, b, c, d = index[:-1, :-1].ravel(), index[:-1, 1:].ravel(), index[1:, 1:].ravel(), index[1:, :-1].ravel()
    faces = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
    p = points.reshape(-1, 3)
    n = np.cross(p[faces[:, 1]] - p[faces[:, 0]], p[faces[:, 2]] - p[faces[:, 0]])
    if (n * normals.reshape(-1, 3)[faces[:, 0]]).sum() < 0:
        faces = faces[:, ::-1]
    places = np.stack([r.ravel() - run[0], t.ravel() * 0.29], 1)         # metres, near enough
    inner = np.stack([t.ravel(), r.ravel(), np.zeros(t.size)], 1)        # for the paint: turns round, metres from the wrist
    return p, normals.reshape(-1, 3), faces, places, inner


def pack(scraps, density):
    """Shelves of scraps, at ``density`` (of the picture a metre), the big one first and the rest beside it, then under; None if they don't fit."""
    pad = 4 / SIZE
    key, w, h = scraps[0]
    out = {key: (pad, pad, False)}
    left, foot = pad + w * density + pad, pad + h * density + pad
    x, y, tall = left, pad, 0.0
    for key, width, height in sorted(scraps[1:], key=lambda s: -min(s[1], s[2])):
        turned = height > width
        w, h = (height, width) if turned else (width, height)
        w, h = w * density, h * density
        if x + w + pad > 1:
            y, tall = y + tall + pad, 0.0
            x = left if y + h + pad < foot else pad
            y = y if x == left else max(y, foot)
        if y + h + pad > 1 or x + w + pad > 1:
            return None
        out[key] = (x, y, turned)
        x, tall = x + w + pad, max(tall, h)
    return out


def main(folder):
    arms = {}
    for k, (name, (pose, side, bend)) in enumerate(ARMS.items()):
        points, normals, faces, local, scraps = glove.build(pose, 4600, cuff=(-0.036, 0.022))
        mirror = np.array([1, 1, side])
        sp, sn, sf, places, sinner = sleeve(bend, side, 4 + k)
        first = len(points)
        hold = np.array([glove.GRIP_X, glove.GRIP_Y, 0])
        p = np.concatenate([points * mirror, sp]) - hold
        n = np.concatenate([normals * mirror, sn])
        arms[name] = {
            "p": p, "n": n, "tri": np.concatenate([faces if side > 0 else faces[:, ::-1], sf + first]),
            "inner": np.concatenate([points, sinner]), "local": np.concatenate([local, places]),
            "piece": np.concatenate([np.full(first, GLOVES), np.full(len(sp), SLEEVE)]), "scraps": scraps, "first": first,
        }

    # The picture: the sleeve, one for both arms, and each glove's scraps, bigger.
    share = 0.62
    wide, tall = arms["trigger"]["local"][arms["trigger"]["first"]:].max(0)
    every = [((name, i), s[2], s[3]) for name, a in arms.items() for i, s in enumerate(a["scraps"])]
    density = 3.4
    while (placed := pack([("sleeve", wide * share, tall * share)] + every, density)) is None:
        density *= 0.99
    print(f"ARMS the sleeve at {density * share * SIZE:.0f} texels a metre, the gloves at {density * SIZE:.0f}")
    for name, a in arms.items():
        uv = np.zeros((len(a["p"]), 2))
        x, y, _ = placed["sleeve"]
        uv[a["first"]:] = a["local"][a["first"]:] * density * share + [x, y]
        for i, (start, count, _, _) in enumerate(a["scraps"]):
            x, y, turned = placed[(name, i)]
            own = a["local"][start:start + count] * density
            uv[start:start + count] = np.array([x, y]) + (own[:, ::-1] if turned else own)
        a["uv"] = uv

        # How open each vertex is to the light (1 open, 0 buried).
        tree = BVHTree.FromPolygons([tuple(v) for v in a["p"]], a["tri"].tolist())
        i = np.arange(64)
        z = np.sqrt(1 - (i + 0.5) / 64)
        r, phi = np.sqrt(1 - z * z), i * 2.399963
        directions = np.stack([r * np.cos(phi), r * np.sin(phi), z], 1)
        open_ = np.ones(len(a["p"]))
        for v, (point, normal) in enumerate(zip(a["p"], a["n"])):
            t = np.cross(normal, [0.0, 1.0, 0.0] if abs(normal[1]) < 0.9 else [1.0, 0.0, 0.0])
            t /= np.linalg.norm(t)
            frame = np.stack([t, np.cross(normal, t), normal], 1)
            origin, hidden = Vector(point + normal * 0.001), 0.0
            for d in directions @ frame.T:
                hit = tree.ray_cast(origin, Vector(d), 0.06)
                if hit[0] is not None:
                    hidden += 1 - hit[3] / 0.06
            open_[v] = 1 - hidden / 64
        a["open"] = open_
        print(f"ARMS {name}: {len(a['p'])} vertices, {len(a['tri'])} triangles")
    np.savez(pathlib.Path(folder) / "arms.npz", **{f"{name}_{key}": value for name, a in arms.items() for key, value in a.items() if key not in ("scraps", "first")})


main(sys.argv[sys.argv.index("--") + 1])
