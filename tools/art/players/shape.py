"""The players' shapes: the first of the two steps of tools/art/players.sh, run in Blender. From the two men the generator
made (source_a.glb, source_b.glb, beside this file) it makes the three the game draws, on the same rig, and leaves each as
arrays for paint.py to paint:

  a  the first man as he was;
  b  the second, stocky, with a goggle strap round his hood;
  c  a third man out of the second: slimmer all over, a cap worn backwards over his hood with the goggle strap across it,
     a hood lying behind his neck, and a chest rig with pouches and straps over the shoulders.

All three get modelled gloves, closed round a grip (glove.py: the rig has no finger bones, and the generated hands were
flat), and the hand bones are turned so that +Y runs along the hand and +X out of the palm on every one of them, which is
what CharacterPoser holds a marker by. Shadow in the creases (ambient occlusion) is measured here too, at each vertex.

  blender -b --factory-startup -P tools/art/players/shape.py -- <folder for the arrays> [a b c]
"""
import pathlib
import sys

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from glb import Glb  # noqa: E402
import glove  # noqa: E402

HERE = pathlib.Path(__file__).resolve().parent
SIZE = 2048
rng = np.random.default_rng(7)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


class Man:
    def __init__(self, name, source):
        self.name = name
        self.glb = Glb(HERE / f"source_{source}.glb")
        g = self.glb
        self.p = g.attribute("POSITION").astype(np.float64)
        self.n = g.attribute("NORMAL").astype(np.float64)
        self.uv = g.attribute("TEXCOORD_0").astype(np.float64)
        self.tri = g.triangles()
        self.joints = g.attribute("JOINTS_0").astype(int)
        self.weights = g.attribute("WEIGHTS_0").astype(np.float64)
        self.names = g.bone_names()
        self.bones = g.bones()
        self.source = self.p.copy()          # where each vertex was, for telling cloth from glove
        self.piece = np.zeros(len(self.p), int)   # 0 the generated body, then the pieces added, by id
        self.local = np.zeros((len(self.p), 2))   # a piece's own measure across it (m)
        self.old_uv = self.uv.copy()
        self.inner = np.zeros((len(self.p), 3))   # a glove's own frame, which is the same whoever wears it
        self.patches = []                    # (first vertex, count, width, height) of each scrap of the pieces' picture
        self.grids = []                      # (first vertex, columns, rows) of each piece made as a grid
        self.twins = []

    def at(self, bone):
        return self.bones[bone][:3, 3]

    def weight(self, *bones):
        total = np.zeros(len(self.p))
        for b in bones:
            total += np.where(self.joints == self.names.index(b), self.weights, 0).sum(1)
        return total

    def renormal(self, changed):
        """Fresh normals where the shape changed, shared between vertices the UV cut apart."""
        key = np.round(self.p / 2e-5).astype(np.int64)
        _, same = np.unique(key, axis=0, return_inverse=True)
        same = same.reshape(-1)
        a, b, c = (self.p[self.tri[:, k]] for k in range(3))
        face = np.cross(b - a, c - a)
        total = np.zeros((same.max() + 1, 3))
        for k in range(3):
            np.add.at(total, same[self.tri[:, k]], face)
        fresh = unit(total[same])
        self.n = np.where(changed[:, None], fresh, self.n)

    def weld(self):
        """Vertices the UV cut apart are put back together after a move that split them."""
        key = np.round(self.source / 2e-5).astype(np.int64)
        _, same = np.unique(key, axis=0, return_inverse=True)
        same = same.reshape(-1)
        total = np.zeros((same.max() + 1, 3))
        np.add.at(total, same, self.p)
        self.p = total[same] / np.bincount(same)[same][:, None]

    # The hands ----------------------------------------------------------------------------------------------------------

    def new_hand(self, bone, palm_hint, side, cut, along, size, inside):
        """Takes the generated hand off and puts a modelled glove on, closed round a grip. The hand bone is turned so that +Y
        runs along the hand and +X out of the palm, as the old hand lay. The sleeve ends ``cut`` past the wrist, and the glove
        starts ``along`` past that: its cuff over the sleeve, or (``inside``) in it."""
        matrix = self.bones[bone]
        unit_scale = np.linalg.norm(matrix[:3, 0])
        wrist = matrix[:3, 3]
        w = self.weight(bone)
        q = self.p[w > 0.6] - wrist
        far = np.linalg.norm(q, axis=1)
        forearm = unit(wrist - self.at(bone.replace("Hand", "ForeArm")))
        fingers = unit(unit(q[far > np.quantile(far, 0.86)].mean(0)) + forearm * 0.8)
        flat = q[(q @ fingers > 0.03) & (q @ fingers < 0.085)]
        flat = flat - np.outer(flat @ fingers, fingers)
        _, _, axes = np.linalg.svd(flat - flat.mean(0), full_matrices=False)
        # The thinnest way through the hand that isn't along it.
        palm = min(axes, key=lambda a: np.std(flat @ a) + (9 if abs(a @ fingers) > 0.5 else 0))
        palm = unit(palm - fingers * (palm @ fingers))
        if palm @ palm_hint < 0:
            palm = -palm
        frame = np.stack([palm, fingers, np.cross(palm, fingers)], 1)
        reach = (q @ frame)[:, 2]
        if (reach.max() + reach.min()) * side < 0:
            raise SystemExit(f"{self.name}: {bone}'s thumb isn't where a {'left' if side > 0 else 'right'} hand's should be; is the palm the other way?")
        matrix[:3, :3] = frame * unit_scale

        # What's past the end of the sleeve goes, cut straight across.
        past = (self.p - wrist) @ fingers - cut
        edge = self.cut((w > 0.3) & (past > 0) & (np.linalg.norm(self.p - wrist, axis=1) < 0.3), past)
        points, normals, faces, places, scraps = GLOVE[inside]
        mirror = np.array([1, 1, side])
        first = len(self.p)
        # The wrist goes through the middle of the sleeve's end.
        ring = (self.p[edge] - wrist) @ frame
        middle = (ring.max(0) + ring.min(0)) / 2 * [1, 0, 1]
        self.append(GLOVES, wrist + (points * size * mirror + [0, cut + along, 0] + middle) @ frame.T, (normals * mirror) @ frame.T,
                    faces if side > 0 else faces[:, ::-1], places * size)
        added = np.arange(first, len(self.p))
        self.inner[added] = points
        self.skin_to_bone(added, bone)
        if side > 0:
            self.patches += [(first + at, count, width * size, height * size) for at, count, width, height in scraps]
        else:
            self.twins.append((first, len(points)))      # shares the left one's picture

    # The build ----------------------------------------------------------------------------------------------------------

    def slim(self, scales):
        """Brings the body in (or out) towards its bones: bones -> (across, from front to back)."""
        move = np.zeros_like(self.p)
        for (bone, tip), (across, deep) in scales.items():
            w = self.weight(bone)
            if not w.any():
                continue
            a, b = self.at(bone), self.at(tip)
            along = unit(b - a)
            q = self.p - a
            radial = q - np.outer(q @ along, along)
            radial[:, 0] *= across - 1
            radial[:, 1] *= (across + deep) / 2 - 1
            radial[:, 2] *= deep - 1
            move += radial * w[:, None]
        self.p += move

    # Pieces laid on the body --------------------------------------------------------------------------------------------

    def tree(self, *bones, least=0.35):
        """What's skinned to these bones, for casting against."""
        w = self.weight(*bones)
        keep = (w[self.tri] > least).all(1) & (self.piece[self.tri[:, 0]] == 0)
        return BVHTree.FromPolygons([tuple(v) for v in self.p], self.tri[keep].tolist())

    def add(self, piece, grid):
        """A grid of points (rows, columns, 3), wound so its front faces out, as a new piece."""
        rows, columns = grid.shape[:2]
        first = len(self.p)
        across = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(grid, axis=1), axis=2).mean(0))])
        down = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(grid, axis=0), axis=2).mean(1))])
        local = np.stack(np.meshgrid(across, down), -1).reshape(-1, 2)
        points = grid.reshape(-1, 3)
        i = (np.arange(rows - 1)[:, None] * columns + np.arange(columns - 1)).reshape(-1)
        faces = np.concatenate([np.stack([i, i + columns, i + 1], 1), np.stack([i + 1, i + columns, i + columns + 1], 1)])
        a, b, c = (points[faces[:, k]] for k in range(3))
        normal = np.zeros_like(points)
        cross = np.cross(b - a, c - a)
        for k in range(3):
            np.add.at(normal, faces[:, k], cross)
        self.append(piece, points, unit(normal), faces, local)
        self.patches.append((first, columns * rows, across[-1], down[-1]))
        self.grids.append((first, columns, rows))
        return np.arange(first, first + len(points))

    def cut(self, gone, past):
        """Takes the vertices ``gone`` off, each triangle across the edge cut where ``past`` is 0; the edge's new vertices."""
        out = gone[self.tri].sum(1)
        whole, across = self.tri[out == 0], self.tri[(out == 1) | (out == 2)]
        made, faces, first = [], [], len(self.p)

        def between(kept, lost):
            made.append((kept, lost))
            return first + len(made) - 1

        for corners in across:
            lost = gone[corners]
            # Turned so that the odd one out is first.
            corners = np.roll(corners, -int(np.where(lost == (lost.sum() == 1))[0][0]))
            one, two, three = corners
            if lost.sum() == 1:
                x, y = between(two, one), between(three, one)
                faces += [(x, two, three), (x, three, y)]
            else:
                faces.append((one, between(one, two), between(one, three)))
        kept, lost = np.array(made).T
        t = np.clip(past[kept] / np.minimum(past[kept] - past[lost], -1e-9), 0, 1)[:, None]
        for name in ("p", "n", "uv", "old_uv", "source", "inner", "local"):
            values = getattr(self, name)
            setattr(self, name, np.concatenate([values, values[kept] + (values[lost] - values[kept]) * t]))
        for name in ("piece", "joints", "weights"):
            values = getattr(self, name)
            setattr(self, name, np.concatenate([values, values[kept]]))
        self.tri = np.concatenate([whole, np.array(faces)])
        return np.arange(first, len(self.p))

    def append(self, piece, points, normals, faces, local):
        first, count = len(self.p), len(points)
        self.p = np.concatenate([self.p, points])
        self.n = np.concatenate([self.n, normals])
        self.uv = np.concatenate([self.uv, np.zeros((count, 2))])
        self.old_uv = np.concatenate([self.old_uv, np.zeros((count, 2))])
        self.source = np.concatenate([self.source, points])
        self.inner = np.concatenate([self.inner, np.zeros((count, 3))])
        self.piece = np.concatenate([self.piece, np.full(count, piece)])
        self.local = np.concatenate([self.local, local])
        self.joints = np.concatenate([self.joints, np.zeros((count, 4), int)])
        self.weights = np.concatenate([self.weights, np.zeros((count, 4))])
        self.tri = np.concatenate([self.tri, faces + first])

    def skin_to_bone(self, vertices, bone):
        self.joints[vertices] = 0
        self.weights[vertices] = 0
        self.joints[vertices, 0] = self.names.index(bone)
        self.weights[vertices, 0] = 1

    def skin_like_body(self, vertices, near=10):
        """Each vertex moves as the body under it does: the weights of the nearest of the body's, averaged."""
        body = np.where(self.piece == 0)[0]
        kd = KDTree(len(body))
        for i, v in enumerate(body):
            kd.insert(Vector(self.p[v]), i)
        kd.balance()
        count = len(self.names)
        for v in vertices:
            total = np.zeros(count)
            for _, i, distance in kd.find_n(Vector(self.p[v]), near):
                b = body[i]
                np.add.at(total, self.joints[b], self.weights[b] / (distance + 0.01))
            top = np.argsort(-total)[:4]
            self.joints[v] = top
            self.weights[v] = total[top] / total[top].sum()

    # The last of it ----------------------------------------------------------------------------------------------------

    def pack(self):
        """The pieces' own places in the texture: a strip along its foot, the body's scraps moved up to make room."""
        if not self.patches:
            return
        pad = 6 / SIZE
        for share in (0.10, 0.13, 0.16, 0.2, 0.25):
            density = 1150 / SIZE
            for _ in range(24):
                x, y, tall, ok, places = pad, 1 - share + pad, 0.0, True, []
                for first, count, width, height in sorted(self.patches, key=lambda q: -min(q[2], q[3])):
                    turned = height > width
                    w, h = (height, width) if turned else (width, height)
                    w, h = w * density, h * density
                    if x + w + pad > 1:
                        x, y, tall = pad, y + tall + pad, 0.0
                    if x + w + pad > 1 or y + h + pad > 1:
                        ok = False
                        break
                    places.append((first, count, x, y, turned))
                    x, tall = x + w + pad, max(tall, h)
                if ok:
                    break
                density *= 0.96
            if ok and density * SIZE > 700:
                break
        self.uv[self.piece == 0, 1] *= 1 - share
        for first, count, x, y, turned in places:
            local = self.local[first:first + count] * density
            self.uv[first:first + count] = np.array([x, y]) + (local[:, ::-1] if turned else local)
        for first, count in self.twins:
            twin = np.where(self.piece == GLOVES)[0][0]
            self.uv[first:first + count] = self.uv[twin:twin + count]
        print(f"PLAYERS {self.name}: {len(self.patches)} patches in the foot {share:.0%} of the texture at {density * SIZE:.0f} texels a metre")

    def shade(self, rays=56, reach=0.30):
        """How open each vertex is to the sky around it (1 open, 0 buried)."""
        tree = BVHTree.FromPolygons([tuple(v) for v in self.p], self.tri.tolist())
        i = np.arange(rays)
        z = np.sqrt(1 - (i + 0.5) / rays)
        r = np.sqrt(1 - z * z)
        phi = i * 2.399963
        directions = np.stack([r * np.cos(phi), r * np.sin(phi), z], 1)
        open_ = np.ones(len(self.p))
        for v in range(len(self.p)):
            n = self.n[v]
            t = np.cross(n, [0.0, 1.0, 0.0] if abs(n[1]) < 0.9 else [1.0, 0.0, 0.0])
            t /= max(np.linalg.norm(t), 1e-9)
            frame = np.stack([t, np.cross(n, t), n], 1)
            origin = Vector(self.p[v] + n * 0.0025)
            hidden = 0.0
            for d in directions @ frame.T:
                hit = tree.ray_cast(origin, Vector(d), reach)
                if hit[0] is not None:
                    hidden += 1 - hit[3] / reach
            open_[v] = 1 - hidden / rays
        self.open = open_

    def save(self, folder):
        used = np.unique(self.tri)
        new = np.zeros(len(self.p), int)
        new[used] = np.arange(len(used))
        self.tri = new[self.tri]
        for name in ("p", "n", "uv", "old_uv", "joints", "weights", "source", "inner", "piece", "local", "open"):
            setattr(self, name, getattr(self, name)[used])
        clean = self.weights / np.maximum(self.weights.sum(1, keepdims=True), 1e-9)
        np.savez(pathlib.Path(folder) / f"shape_{self.name}.npz", p=self.p, n=self.n, uv=self.uv, old_uv=self.old_uv, tri=self.tri,
                 joints=self.joints, weights=clean, names=self.names, source=self.source, piece=self.piece, local=self.local, inner=self.inner, open=self.open,
                 hands=np.array([self.bones[h] for h in ("LeftHand", "RightHand")]))
        print(f"PLAYERS {self.name}: {len(self.p)} vertices, {len(self.tri)} triangles, {self.p[:, 1].max():.2f} m tall, "
              f"{np.ptp(self.p[:, 0][np.abs(self.p[:, 1] - 1.35) < 0.02]):.2f} m across the chest and arms")


# The pieces' ids, which paint.py knows them by.
STRAP, CAP_BRIM, HOOD, RIG, POUCH, SHOULDER, UNDER_BRIM, GLOVES = 1, 2, 3, 4, 5, 6, 7, 8
GLOVE = {False: glove.build("grip", 1500, wide=1.10), True: glove.build("grip", 1500, cuff=(-0.020, 0.020), wide=0.88)}


def slab(ground, normal, thick, edge=0.004):
    """A flat piece with its edges rolled down onto what it lies on: the middle of the grid raised, the rim left down."""
    rows, columns = ground.shape[:2]
    lift = np.full((rows, columns), thick)
    lift[[0, -1], :] = edge * 0.2
    lift[:, [0, -1]] = edge * 0.2
    return ground + normal * lift[..., None]


def rim(values, inset):
    """Grid lines with an extra one close in from each end, so a slab's edge is a step and not a slope."""
    values = np.asarray(values, float)
    first, last = values[0], values[-1]
    way = np.sign(last - first)
    return np.concatenate([[first], [first + way * inset], values[1:-1], [last - way * inset], [last]])


def blur(field, passes, wrap=False):
    for _ in range(passes):
        padded = np.pad(field, ((1, 1), (1, 1)), mode="edge")
        field = (padded[1:-1, 1:-1] * 4 + padded[:-2, 1:-1] + padded[2:, 1:-1] + padded[1:-1, :-2] + padded[1:-1, 2:]) / 8
    return field


def goggle_strap(man, at, half_width, start, thick=0.0028, piece=STRAP):
    """A band round the back of the head from one side of the mask to the other, on the skull (and a cap) it finds there."""
    tree = man.tree("Head", "neck", "head_end", "headfront", least=0.2)
    angles = np.radians(np.linspace(start, 360 - start, 46))
    rows = rim([-half_width, 0, half_width], 0.0015)
    centre = np.array([man.at("Head")[0], 0.0, 0.0])
    reach = np.zeros((len(rows), len(angles)))
    heights = np.zeros_like(reach)
    for j, a in enumerate(angles):
        back = (1 - np.cos(a - np.radians(start))) / 2
        height = at[0] + (at[1] - at[0]) * smooth(0, 1, np.sin((a - angles[0]) / (angles[-1] - angles[0]) * np.pi))
        for i, r in enumerate(rows):
            y = height - r
            heights[i, j] = y
            d = Vector((np.sin(a), 0.0, np.cos(a)))
            hit = tree.ray_cast(Vector((centre[0], y, centre[2])) + d * 0.4, -d, 0.4)
            reach[i, j] = 0.4 - hit[3] if hit[0] is not None else np.nan
    reach = np.where(np.isnan(reach), np.nanmean(reach, 0), reach)
    reach = np.maximum(blur(reach, 6), reach)
    way = np.stack([np.sin(angles), np.zeros(len(angles)), np.cos(angles)], 1)
    ground = centre + way[None] * reach[..., None]
    ground[..., 1] = heights
    normal = np.broadcast_to(way[None], ground.shape)
    v = man.add(piece, slab(ground, normal, thick))
    man.skin_to_bone(v, "Head")


def cap(man):
    """The hood above a line round the head stands out as a cap would over it, and the peak hangs at the back."""
    head = man.weight("Head", "head_end", "headfront")
    p = man.p
    angle = np.degrees(np.arctan2(p[:, 0] - man.at("Head")[0], p[:, 2]))
    line = np.interp(np.abs(angle), [0, 60, 110, 180], [1.745, 1.722, 1.690, 1.668])
    mask_front = np.abs(angle) < 64
    raise_ = (p[:, 1] > line) & (head > 0.5) & ~((p[:, 1] < 1.768) & mask_front)
    man.p = np.where(raise_[:, None], p + man.n * 0.0055, p)
    man.p[raise_, 1] += 0.004 * smooth(1.74, 1.80, p[raise_, 1])

    tree = man.tree("Head", "head_end", "neck", least=0.2)
    columns, rows = 17, 7
    a = np.linspace(-1, 1, columns)
    t = np.linspace(0, 1, rows)
    top = np.zeros((rows, columns, 3))
    for j, s in enumerate(a):
        turn = np.pi + np.radians(54) * s
        way = np.array([np.sin(turn), 0, np.cos(turn)])
        y = 1.676 + 0.004 * s * s
        hit = tree.ray_cast(Vector((0, y, 0)) + Vector(way) * 0.4, -Vector(way), 0.4)
        base = np.array(hit[0]) if hit[0] is not None else way * 0.1 + [0, y, 0]
        length = 0.074 * (1 - abs(s) ** 2.6) ** 0.62 + 0.001
        out = np.array([way[0] * 0.55, 0, way[2]])
        out = out / np.linalg.norm(out)
        for i, k in enumerate(t):
            # Down at the sides (the peak is bent) and a little down towards its edge.
            drop = -0.020 * s * s * k - 0.030 * k * k - 0.006 * k
            top[i, j] = base - way * 0.004 * (1 - k) + out * length * k + np.array([0, drop, 0])
    v = man.add(CAP_BRIM, top[:, ::-1])
    man.skin_to_bone(v, "Head")
    under = top.copy()
    under[..., 1] -= 0.0035 * np.sin(np.pi * np.clip(t[:, None] * 0.5 + 0.5, 0, 1)) + 0.0
    under[-1] = top[-1]
    v = man.add(UNDER_BRIM, under)
    man.skin_to_bone(v, "Head")


def hood(man):
    """The hood of a sweatshirt, down: a roll of cloth from one side of the throat round behind the neck to the other."""
    along, round_ = 34, 13
    ring = np.zeros((round_, along, 3))
    for j, s in enumerate(np.linspace(-1, 1, along)):
        back = 1 - abs(s) ** 1.7                       # 1 behind the neck, 0 at the throat
        turn = np.pi + np.radians(158) * s
        way = np.array([np.sin(turn), 0, np.cos(turn)])
        middle = np.array([0, 0, 0.0]) + way * np.array([0.088 + 0.012 * back, 0, 0.082 + 0.030 * back])
        middle[2] -= 0.030
        middle[1] = 1.478 + 0.052 * smooth(0, 0.75, back)
        wide = 0.011 + 0.032 * smooth(0, 0.9, back)    # out from the neck
        tall = 0.013 + 0.036 * smooth(0, 0.9, back)
        for i, phi in enumerate(np.linspace(0, 2 * np.pi, round_)):
            fold = 1 + 0.10 * np.sin(3 * phi + 5 * s) * back + 0.07 * np.sin(9 * s + 2 * phi)
            outward = np.cos(phi) * wide * fold
            upward = np.sin(phi) * tall * fold
            # Behind, it lies back and down over the shoulders.
            upward -= max(np.cos(phi), 0) * 0.030 * back
            ring[i, j] = middle + way * outward + np.array([0, upward, 0])
    v = man.add(HOOD, ring[:, ::-1])
    man.skin_like_body(v, near=14)
    # It lies on the shoulders, so it doesn't follow the head.
    for bone in ("Head", "head_end", "headfront"):
        at = man.names.index(bone)
        spine = man.names.index("Spine")
        man.joints[v] = np.where(man.joints[v] == at, spine, man.joints[v])


def rig(man):
    """A chest rig: a panel across the chest with pouches on it, straps over the shoulders crossing behind, a strap round the back."""
    tree = man.tree("Spine", "Spine01", "Spine02", "Hips", "LeftShoulder", "RightShoulder", least=0.3)
    centre = np.array([0.0, 0.0, man.at("Spine01")[2]])

    def cast(angles, heights, passes=8):
        reach = np.zeros((len(heights), len(angles)))
        for i, y in enumerate(heights):
            for j, a in enumerate(angles):
                d = Vector((np.sin(a), 0.0, np.cos(a)))
                hit = tree.ray_cast(Vector((centre[0], y, centre[2])) + d * 0.5, -d, 0.5)
                reach[i, j] = 0.5 - hit[3] if hit[0] is not None else np.nan
        reach = np.where(np.isnan(reach), np.nanmean(reach), reach)
        return np.maximum(blur(reach, passes), reach)

    def surface(angles, heights, reach):
        ground = np.zeros(reach.shape + (3,))
        ground[..., 0] = centre[0] + np.sin(angles)[None] * reach
        ground[..., 2] = centre[2] + np.cos(angles)[None] * reach
        ground[..., 1] = heights[:, None]
        du = np.gradient(ground, axis=1)
        dv = np.gradient(ground, axis=0)
        normal = unit(np.cross(dv, du))
        outward = np.stack([np.sin(angles), np.zeros(len(angles)), np.cos(angles)], 1)[None]
        return ground, np.where((normal * outward).sum(-1, keepdims=True) < 0, -normal, normal)

    top, bottom = 1.385, 1.215
    # The panel.
    angles = rim(np.radians(np.linspace(-66, 66, 25)), np.radians(0.7))
    heights = rim(np.linspace(top, bottom, 8), 0.002)
    ground, normal = surface(angles, heights, cast(angles, heights, 14))
    panel = slab(ground, normal, 0.011)
    man.skin_like_body(man.add(RIG, panel))

    # Four pouches side by side on it, each a box with its edges rounded, a flap over its top.
    for middle, width, tall, deep, low in ((-39, 25, 0.130, 0.036, 1.222), (-13, 23, 0.142, 0.030, 1.222), (13, 23, 0.142, 0.030, 1.222), (39, 25, 0.130, 0.036, 1.222)):
        s = np.array([-1, -0.96, -0.86, -0.5, 0, 0.5, 0.86, 0.96, 1])
        r = np.array([-1, -0.97, -0.88, -0.45, 0.10, 0.50, 0.52, 0.80, 0.93, 1])
        angles = np.radians(middle + s * width / 2)
        heights = low + tall * (1 - (r + 1) / 2)
        ground, normal = surface(angles, heights, cast(angles, heights, 14))
        flap = np.where(r[:, None] <= 0.505, 0.0, -0.0045)      # the flap comes down over the pouch as far as here
        box = np.clip(1 - np.abs(s[None]) ** 9, 0, 1) ** 0.5 * np.clip(1 - np.abs(r[:, None]) ** 12, 0, 1) ** 0.5
        lift = 0.010 + deep * box + np.where(box > 0.5, flap, 0)
        man.skin_like_body(man.add(POUCH, ground + normal * lift[..., None]))

    # The strap round the back.
    angles = np.radians(np.linspace(62, 298, 34))
    heights = rim([1.287, 1.268, 1.249], 0.0015)
    ground, normal = surface(angles, heights, cast(angles, heights))
    man.skin_like_body(man.add(SHOULDER, slab(ground, normal, 0.0045)))

    # Over the shoulders: from the panel's top, up and over, down the back to the strap on the other side.
    for side in (1, -1):
        turns = np.radians(np.linspace(-2, 206, 34))
        half = 0.021
        offsets = rim([-half, 0, half], 0.0015)
        ground = np.zeros((len(offsets), len(turns), 3))
        for j, a in enumerate(turns):
            back = smooth(np.radians(95), np.radians(200), a)
            x = side * (0.098 - 0.150 * back)
            slant = side * -0.150 * (1 if np.radians(95) < a < np.radians(200) else 0) * 0.35
            for i, o in enumerate(offsets):
                origin = Vector((x + o, 1.335, centre[2] - 0.004))
                d = Vector((0.0, np.sin(a), np.cos(a)))
                hit = tree.ray_cast(origin + d * 0.45, -d, 0.45)
                reach = 0.45 - hit[3] if hit[0] is not None else np.nan
                ground[i, j] = (x + o, reach, 0)
        reach = ground[..., 1]
        reach = np.where(np.isnan(reach), np.nanmean(reach, 0), reach)
        reach = np.maximum(blur(reach, 10), blur(reach, 1))
        ground[..., 1] = 1.335 + np.sin(turns)[None] * reach
        ground[..., 2] = centre[2] - 0.004 + np.cos(turns)[None] * reach
        normal = np.broadcast_to(np.stack([np.zeros(len(turns)), np.sin(turns), np.cos(turns)], 1)[None], ground.shape)
        strap = slab(ground, normal, 0.0062)
        man.skin_like_body(man.add(SHOULDER, strap))


def face_out(man):
    """Turns any piece wound inside out: its normals should point away from the body's middle more often than not."""
    for first, columns, rows in man.grids:
        v = np.arange(first, first + columns * rows)
        piece = man.piece[first]
        middle = man.p[v].mean(0)
        faces = (man.tri[:, 0] >= first) & (man.tri[:, 0] < first + columns * rows)
        if piece == HOOD:
            # Away from the roll's own middle line.
            grid = man.p[v].reshape(rows, columns, 3)
            way = (grid - grid.mean(0, keepdims=True)).reshape(-1, 3)
        elif piece in (CAP_BRIM, UNDER_BRIM):
            way = np.broadcast_to([0, 1.0 if piece == CAP_BRIM else -1.0, 0], (len(v), 3))
        else:
            way = man.p[v] - np.array([0, middle[1] - 0.05, 0.0])
        if (man.n[v] * way).sum() < 0:
            man.n[v] *= -1
            man.tri[faces] = man.tri[faces][:, ::-1]


def make(which, folder):
    man = Man(which, "a" if which == "a" else "b")
    for bone, side in (("LeftHand", 1), ("RightHand", -1)):
        # The first man's palms face forward as he stands, the second's face his thighs.
        hint = np.array([0.0, 0.0, 1.0]) if which == "a" else np.array([-side, 0.0, 0.0])
        man.new_hand(bone, hint, side, cut=0.006 if which == "a" else 0.030, along=0.022 if which == "a" else -0.004,
                     size=1.0 if which == "a" else 1.06, inside=which != "a")
    if which == "c":
        # Long and lean where the second man is thick: the trunk, the arms and the legs brought in towards their bones.
        man.slim({
            ("Hips", "Spine02"): (0.87, 0.90), ("Spine02", "Spine01"): (0.86, 0.88), ("Spine01", "Spine"): (0.87, 0.89), ("Spine", "neck"): (0.93, 0.92),
            ("LeftShoulder", "LeftArm"): (0.95, 0.90), ("RightShoulder", "RightArm"): (0.95, 0.90),
            ("LeftArm", "LeftForeArm"): (0.84, 0.84), ("RightArm", "RightForeArm"): (0.84, 0.84),
            ("LeftForeArm", "LeftHand"): (0.92, 0.92), ("RightForeArm", "RightHand"): (0.92, 0.92),
            ("LeftUpLeg", "LeftLeg"): (0.88, 0.90), ("RightUpLeg", "RightLeg"): (0.88, 0.90),
            ("LeftLeg", "LeftFoot"): (0.90, 0.92), ("RightLeg", "RightFoot"): (0.90, 0.92),
        })
        cap(man)
        man.weld()
        man.renormal(np.ones(len(man.p), bool) & (man.piece == 0))
        hood(man)
        rig(man)
        goggle_strap(man, (1.705, 1.705), 0.0165, 66)
    if which == "b":
        goggle_strap(man, (1.700, 1.700), 0.0175, 64)
    face_out(man)
    man.pack()
    man.shade()
    man.save(folder)


arguments = sys.argv[sys.argv.index("--") + 1:]
for each in arguments[1:] or ["a", "b", "c"]:
    make(each, arguments[0])
