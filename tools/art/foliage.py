#!/usr/bin/env python3
"""Makes the game's foliage pictures out of free CC0 plants: cards for the grass and undergrowth, and for the trees' leaves.

  BLENDER=blender python3 tools/art/foliage.py undergrowth     game/art/textures/undergrowth.png  (WeedField)
  python3 tools/art/foliage.py leaves                          game/art/textures/leaf_clumps.png  (Woods)
  python3 tools/art/foliage.py treeline                        game/art/textures/treeline.png     (Horizon; from the leaves)

undergrowth  eight small plants seen from the side (meadow grass, grass in seed, daisies, dandelions, fern, nettles, dock and
             celandines), four across and two down: Poly Haven's scanned plants (and ambientCG's daisies), planted in clumps
             and drawn by Blender under an even white sky, so the only shade in them is their own.
leaves       four boughs side by side, each a few hundred of ambientCG's scanned leaves laid along forking twigs, the ones
             behind darker: two of beech and hornbeam, two of oak.
treeline     a wood's edge from far off, eight times as long as it's high and joining up with itself: crowns heaped up out of
             the boughs above, over a hedge.

Every plant and leaf is CC0 1.0 (public domain); the pictures are recorded in game/data/assets.jsonc with what went into
them. Needs Pillow and numpy, and Blender 4.2 for the undergrowth. Run godot --import after.
"""
import io
import json
import math
import os
import pathlib
import random
import subprocess
import sys
import tempfile
import zipfile

CELL = 256        # px along each side of a plant's cell in the undergrowth picture
DRAWN = 3         # drawn this many times as big, then shrunk
ACROSS, DOWN = 4, 2
BOUGH = 512       # px along each side of a bough's cell

# Each cell of the undergrowth picture: how wide and how tall the piece of world in it is (m; drawn to fill the square cell), how
# much its colours are lightened by, then what stands in it: (model, the objects to pick from, how many, how far from the middle
# (m), the sizes to scale them by). WeedField's cards are as wide for their height ("weeds": plants).
PLANTS = [
    ("meadow", 0.44, 0.3, 1.6, [("grass_medium_01", ["mid_b", "mid_c", "large_b", "large_a"], 7, 0.12, (1.1, 1.6)), ("grass_medium_02", ["_02_c", "_02_d"], 2, 0.08, (0.85, 1.05))]),
    ("seeding", 0.4, 0.4, 1.6, [("grass_medium_01", ["tall_a", "tall_b", "tall_c"], 7, 0.11, (1.0, 1.2)), ("grass_medium_01", ["mid_b", "small_a"], 6, 0.12, (1.1, 1.5))]),
    ("daisies", 0.3, 0.15, 1.35, [("daisy", [], 13, 0.12, (0.75, 1.2)), ("grass_medium_01", ["small_a", "small_b"], 7, 0.1, (0.5, 0.75))]),
    ("dandelions", 0.36, 0.22, 1.45, [("dandelion_01", ["_a_", "_b_", "_c_"], 5, 0.09, (0.95, 1.2)), ("grass_medium_01", ["small_a", "small_b"], 5, 0.13, (0.6, 0.9))]),
    ("fern", 0.95, 0.44, 1.5, [("fern_02", ["_b", "_c"], 3, 0.12, (0.75, 0.95)), ("fern_02", ["_d"], 2, 0.16, (0.8, 1.0))]),
    ("nettles", 0.34, 0.3, 1.6, [("nettle_plant", ["tall_a", "tall_b"], 7, 0.11, (0.95, 1.25)), ("nettle_plant", ["medium_a", "medium_b"], 7, 0.13, (0.9, 1.3))]),
    ("dock", 0.46, 0.2, 1.6, [("weed_plant_02", ["_a_", "_b_", "_c_"], 6, 0.11, (1.0, 1.6)), ("grass_medium_01", ["small_a", "small_b"], 5, 0.14, (0.8, 1.1))]),
    ("celandines", 0.34, 0.2, 1.5, [("celandine_01", ["_a_", "_b_", "_c_", "_d_"], 7, 0.1, (0.75, 1.0))]),
]
MODELS = sorted({name for *_, plants in PLANTS for name, *_ in plants if name != "daisy"})

# Each bough: the leaves on it, how long they are (px), how many twigs, and what its photo's colours are multiplied by.
BOUGHS = [
    ("LeafSet024", 25, 46, (0.98, 0.96, 0.94)),
    ("LeafSet014", 24, 50, (0.72, 0.76, 0.74)),
    ("LeafSet016", 31, 40, (0.7, 0.74, 0.7)),
    ("LeafSet016", 29, 46, (0.64, 0.71, 0.66)),
]


def draw_plants(folder, out):
    """In Blender: each cell's clump, seen from the side and a little above, with a clear background."""
    import bpy
    import mathutils

    for index, (name, width, tall, _, plants) in enumerate(PLANTS):
        rng = random.Random(4100 + index)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        for model, wanted, count, reach, scales in plants:
            if model == "daisy":
                daisies(bpy, mathutils, scene, folder, rng, count, reach, scales)
                continue
            before = set(scene.objects)
            bpy.ops.import_scene.gltf(filepath=str(folder / model / f"{model}.gltf"))
            fresh = [o for o in scene.objects if o not in before]
            kinds = [o for o in fresh if o.type == "MESH" and any(w in o.name for w in wanted)]
            for material in {s.material for o in kinds for s in o.material_slots}:
                clear(bpy, material, folder / model / f"{model}_alpha.png")
            for i in range(count):
                copy = bpy.data.objects.new(f"{model}{i}", kinds[i % len(kinds)].data)
                scene.collection.objects.link(copy)
                a, r = rng.uniform(0, math.tau), reach * math.sqrt(rng.random())
                copy.location = (math.cos(a) * r, math.sin(a) * r, 0)
                copy.rotation_euler = (rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), rng.uniform(0, math.tau))
                copy.scale = (rng.uniform(*scales),) * 3
            for o in fresh:
                bpy.data.objects.remove(o)

        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 24
        scene.cycles.transparent_max_bounces = 32
        scene.render.film_transparent = True
        scene.view_settings.view_transform = "Standard"
        world = bpy.data.worlds.new("sky")
        scene.world = world
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
        world.node_tree.nodes["Background"].inputs[1].default_value = 1.15
        camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
        scene.collection.objects.link(camera)
        scene.camera = camera
        camera.data.type = "ORTHO"
        camera.data.ortho_scale = width
        tilt = math.radians(14)
        # The picture's bottom edge is the ground at the clump's middle, less a little for the leaves in front of it.
        middle = mathutils.Vector((0, 0, tall * 0.47))
        camera.location = middle + mathutils.Vector((0, -math.cos(tilt), math.sin(tilt))) * 5
        camera.rotation_euler = (math.radians(90) - tilt, 0, 0)
        scene.render.resolution_x = CELL * DRAWN
        scene.render.resolution_y = int(CELL * DRAWN * tall / width)
        camera.data.sensor_fit = "HORIZONTAL"
        scene.render.filepath = str(out / f"{name}.png")
        bpy.ops.render.render(write_still=True)


def clear(bpy, material, mask):
    """Cuts a plant's material out by its mask (the glTF comes without it)."""
    if material is None or material.get("cut") or not mask.exists():
        return
    material["cut"] = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    surface = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    for link in list(surface.inputs["Alpha"].links):
        links.remove(link)
    image = nodes.new("ShaderNodeTexImage")
    image.image = bpy.data.images.load(str(mask))
    image.image.colorspace_settings.name = "Non-Color"
    links.new(image.outputs["Color"], surface.inputs["Alpha"])
    surface.inputs["Specular IOR Level"].default_value = 0.1


def daisies(bpy, mathutils, scene, folder, rng, count, reach, scales):
    """Daisies: a scanned flower head facing up and a little to one side, on a thin stalk."""
    material = bpy.data.materials.new("daisy")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    surface = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    for file, socket, space in (("daisy_color.jpg", "Base Color", "sRGB"), ("daisy_opacity.jpg", "Alpha", "Non-Color")):
        image = nodes.new("ShaderNodeTexImage")
        image.image = bpy.data.images.load(str(folder / file))
        image.image.colorspace_settings.name = space
        links.new(image.outputs["Color"], surface.inputs[socket])
    stalk = bpy.data.materials.new("stalk")
    stalk.use_nodes = True
    next(n for n in stalk.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.13, 0.22, 0.05, 1)
    # The heads in the picture: (the middle of each, u and v), about 0.32 of it across.
    heads = [(0.19, 0.69), (0.5, 0.69), (0.82, 0.7), (0.19, 0.32), (0.51, 0.31), (0.83, 0.3)]
    for i in range(count):
        a, r = rng.uniform(0, math.tau), reach * math.sqrt((i + 0.5) / count)
        foot = mathutils.Vector((math.cos(a) * r * 0.8, math.sin(a) * r * 0.8, 0))
        top = mathutils.Vector((math.cos(a) * r, math.sin(a) * r, 0.105 * rng.uniform(*scales)))
        size = 0.0135 * rng.uniform(*scales)
        u, v = heads[i % len(heads)]
        # Heads face the sky and lean toward the picture enough to be seen as daisies.
        turn = mathutils.Euler((rng.uniform(0.35, 0.95), rng.uniform(-0.35, 0.35), rng.uniform(-0.6, 0.6)))
        mesh = bpy.data.meshes.new("head")
        corners = [mathutils.Vector((x * size, y * size, 0)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for c in corners:
            c.rotate(turn)
        mesh.from_pydata([top + c for c in corners], [], [(0, 1, 2, 3)])
        uv = mesh.uv_layers.new()
        for k, (x, y) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))):
            uv.data[k].uv = (u + x * 0.165, v + y * 0.165)
        mesh.materials.append(material)
        scene.collection.objects.link(bpy.data.objects.new("head", mesh))
        curve = bpy.data.curves.new("stalk", "CURVE")
        curve.dimensions = "3D"
        curve.bevel_depth = 0.0011
        line = curve.splines.new("POLY")
        line.points.add(1)
        line.points[0].co = (*foot, 1)
        line.points[1].co = (*top, 1)
        curve.materials.append(stalk)
        scene.collection.objects.link(bpy.data.objects.new("stalk", curve))


def bled(picture, solid=0.35):
    """The clear pixels take the colour of the nearest leaf, so a leaf's edge never fades to black in a smaller mipmap."""
    import numpy as np
    from PIL import Image
    pixels = np.asarray(picture, dtype=np.float32) / 255.0
    colour, alpha = pixels[..., :3], pixels[..., 3:]
    known = (alpha > solid).astype(np.float32)
    out = colour * known
    total, weight = out, known
    for shrink in (2, 4, 8, 16, 32, 64):
        # The leaves' average over ever bigger squares, for the pixels nothing nearer has filled.
        small = (picture.width // shrink, picture.height // shrink)
        scaled = lambda a, size: np.stack([np.asarray(Image.fromarray(a[..., k]).resize(size, Image.BOX if size == small else Image.BILINEAR), dtype=np.float32)
                                           for k in range(a.shape[2])], axis=2)
        near, share = scaled(scaled(out, small), picture.size), scaled(scaled(known, small), picture.size)
        empty = (weight < 0.5) & (share > 0.01)
        total = np.where(empty, near / np.maximum(share, 0.01), total)
        weight = np.where(empty, 1.0, weight)
    mean = (out.sum(axis=(0, 1)) / max(known.sum(), 1.0))[None, None]
    total = np.where(weight > 0.5, total, mean)
    result = np.concatenate([total, alpha], axis=2)
    return Image.fromarray((np.clip(result, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


def ripe(clump):
    """The scanned grass's seed heads are near black, which reads as holes from a few metres off: turned the colour of ripe seed."""
    import numpy as np
    from PIL import Image

    pixels = np.asarray(clump, np.float32) / 255
    rgb = pixels[..., :3]
    most, least = rgb.max(2), rgb.min(2)
    height = np.linspace(1, 0, rgb.shape[0])[:, None]
    # Dark, with hardly any colour in it, and up where the heads are.
    seed = np.clip((0.3 - most) / 0.12, 0, 1) * np.clip((0.42 - (most - least) / np.maximum(most, 0.01)) / 0.15, 0, 1) * np.clip((height - 0.25) / 0.15, 0, 1)
    straw = np.array([0.66, 0.56, 0.36], np.float32) * (0.55 + most[..., None] * 1.8)
    rgb = rgb * (1 - seed[..., None]) + straw * seed[..., None]
    return Image.fromarray((np.clip(np.dstack([rgb, pixels[..., 3]]), 0, 1) * 255).astype(np.uint8), "RGBA")


def make_undergrowth(cc0):
    from PIL import Image, ImageEnhance
    with tempfile.TemporaryDirectory() as temp:
        base = pathlib.Path(temp)
        for model in MODELS:
            files = json.loads(cc0.fetch(f"https://api.polyhaven.com/files/{model}"))
            gltf = files["gltf"]["1k"]["gltf"]
            wanted = {f"{model}.gltf": gltf["url"], **{name: entry["url"] for name, entry in gltf["include"].items()}}
            if "Alpha" in files:
                wanted[f"{model}_alpha.png"] = files["Alpha"]["1k"]["png"]["url"]
            for name, url in wanted.items():
                target = (base / model / name).resolve()
                if base.resolve() not in target.parents:
                    sys.exit(f"{model} names a file outside its folder: {name}")
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(cc0.fetch(url))
            if "Alpha" in files:
                # Its photo is black round each leaf, which would show as a dark rim.
                for photo in (base / model / "textures").glob("*_diff_*.jpg"):
                    leaf = Image.open(photo).convert("RGB")
                    leaf.putalpha(Image.open(base / model / f"{model}_alpha.png").convert("L").resize(leaf.size))
                    bled(leaf, 0.75).convert("RGB").save(photo, quality=95)
        flowers = zipfile.ZipFile(io.BytesIO(cc0.fetch("https://ambientcg.com/get?file=FlowerSet001_1K-JPG.zip")))
        for file, end in (("daisy_color.jpg", "_Color.jpg"), ("daisy_opacity.jpg", "_Opacity.jpg")):
            (base / file).write_bytes(flowers.read(next(n for n in flowers.namelist() if n.endswith(end))))
        subprocess.run([os.environ.get("BLENDER", "blender"), "-b", "--factory-startup", "-P", str(pathlib.Path(__file__).resolve()), "--", str(base), str(base)],
                       check=True, stdout=subprocess.DEVNULL)
        atlas = Image.new("RGBA", (CELL * ACROSS, CELL * DOWN))
        for index, (name, _, _, lighter, _) in enumerate(PLANTS):
            cell = Image.open(base / f"{name}.png").convert("RGBA")
            # A clear margin at the sides and top, so one plant's mipmaps don't bleed into the next's.
            inner = CELL - 8
            cell = bled(cell).resize((inner, inner), Image.LANCZOS)
            colour = ImageEnhance.Color(ImageEnhance.Brightness(cell.convert("RGB")).enhance(lighter)).enhance(1.06)
            colour.putalpha(cell.getchannel("A"))
            if name in ("meadow", "seeding"):
                colour = ripe(colour)
            page = Image.new("RGBA", (CELL, CELL))
            page.paste(colour, (4, 8))
            atlas.paste(bled(page), (index % ACROSS * CELL, index // ACROSS * CELL))
    save(cc0, "undergrowth", atlas, "Eight clumps of small plants seen from the side: " + ", ".join(p[0] for p in PLANTS) +
         ". From Poly Haven's " + ", ".join(MODELS) + " and ambientCG's FlowerSet001 (all CC0), planted and drawn in Blender")


def make_leaves(cc0):
    from PIL import Image, ImageDraw, ImageEnhance
    import numpy as np
    atlas = Image.new("RGBA", (BOUGH * len(BOUGHS), BOUGH))
    for index, (asset, length, twigs, tint) in enumerate(BOUGHS):
        rng = random.Random(7300 + index)
        archive = zipfile.ZipFile(io.BytesIO(cc0.fetch(f"https://ambientcg.com/get?file={asset}_1K-JPG.zip")))
        read = lambda end, mode: Image.open(io.BytesIO(archive.read(next(n for n in archive.namelist() if n.endswith(end))))).convert(mode)
        photo, mask = read("_Color.jpg", "RGB"), read("_Opacity.jpg", "L")
        photo = Image.fromarray(np.clip(np.asarray(photo, dtype=np.float32) * np.array(tint, dtype=np.float32), 0, 255).astype(np.uint8))
        photo.putalpha(mask)
        singles = cut_out(photo, mask)
        size = BOUGH * 2
        page = Image.new("RGBA", (size, size))
        leaves = []
        middle, reach = (size * 0.5, size * 0.53), size * 0.45
        for t in range(twigs):
            # A twig from somewhere near the bough's middle out toward its rim, bending down a little, leaves either side of it.
            a = math.tau * (t + rng.uniform(-0.4, 0.4)) / twigs
            start = [middle[0] + rng.uniform(-0.22, 0.22) * size, middle[1] + rng.uniform(-0.18, 0.2) * size]
            far = reach * rng.uniform(0.72, 1.0) * (1.0 + 0.1 * math.sin(3 * a + index))
            end = [middle[0] + math.cos(a) * far, middle[1] + math.sin(a) * far * 0.92]
            depth = rng.random()
            steps = max(4, int(math.dist(start, end) / (length * 0.62)))
            line = []
            for k in range(steps + 1):
                s = k / steps
                line.append((start[0] + (end[0] - start[0]) * s, start[1] + (end[1] - start[1]) * s + size * 0.05 * s * s))
            leaves.append((depth - 0.03, None, line, 0, 0))
            heading = math.atan2(end[1] - start[1], end[0] - start[0])
            for k, (x, y) in enumerate(line):
                if k == 0:
                    continue
                for side in (-1, 1) if k < steps else (0,):
                    angle = heading + side * rng.uniform(0.6, 1.15) + rng.uniform(-0.25, 0.25)
                    leaves.append((depth + rng.uniform(-0.12, 0.12), rng.choice(singles), (x, y), angle, length * 2 * rng.uniform(0.72, 1.12)))
        for depth, leaf, at, angle, long in sorted(leaves, key=lambda l: l[0]):
            # Those behind are in the shade of those in front.
            light = 0.42 + 0.66 * min(max(depth, 0.0), 1.0)
            if leaf is None:
                shade = int(255 * light)
                ImageDraw.Draw(page).line([tuple(p) for p in at], fill=(shade * 74 // 255, shade * 60 // 255, shade * 42 // 255, 255), width=4)
                continue
            y = at[1] / size
            one = ImageEnhance.Brightness(leaf).enhance(light * (1.12 - 0.28 * y) * rng.uniform(0.88, 1.1))
            across = max(4, int(long * leaf.width / leaf.height * rng.uniform(0.55, 1.0)))  # some seen half edge on
            one = one.resize((across, max(4, int(long))), Image.LANCZOS)
            # The leaf points up in its picture, its stalk at the bottom: turned to point along the angle, its stalk at the twig.
            one = one.rotate(-math.degrees(angle) - 90, expand=True, resample=Image.BICUBIC)
            tip = (at[0] + math.cos(angle) * long * 0.46, at[1] + math.sin(angle) * long * 0.46)
            page.alpha_composite(one, (min(max(int(tip[0] - one.width / 2), 0), size - one.width), min(max(int(tip[1] - one.height / 2), 0), size - one.height)))
        cell = bled(page).resize((BOUGH - 8, BOUGH - 8), Image.LANCZOS)
        framed = Image.new("RGBA", (BOUGH, BOUGH))
        framed.paste(cell, (4, 4))
        atlas.paste(bled(framed), (index * BOUGH, 0))
    save(cc0, "leaf_clumps", atlas, "Four leafy boughs side by side, their leaves laid along twigs: from ambientCG's " +
         ", ".join(sorted({b[0] for b in BOUGHS})) + " (CC0)")


def make_treeline(cc0):
    """Trees standing close along a wood's edge: crowns of a hundred small boughs each, light on top and dark underneath."""
    import numpy as np
    from PIL import Image

    wide, high, over = 2048, 256, 2
    rng = random.Random(77)
    boughs = Image.open(cc0.GAME / "art" / "textures" / "leaf_clumps.png").convert("RGBA")
    cells = [boughs.crop((i * BOUGH, 0, (i + 1) * BOUGH, BOUGH)) for i in range(4)]
    w, h = wide * over, high * over
    colour = np.zeros((h, w, 3), np.float32) + np.array([0.12, 0.15, 0.07], np.float32)
    cover = np.zeros((h, w), np.float32)

    def put(kind, x, y, size, light):
        cell = cells[kind].rotate(rng.uniform(0, 360), Image.BICUBIC, expand=False).resize((size, size), Image.LANCZOS)
        a = np.asarray(cell, np.float32) / 255
        # Solid enough to read at this size, and over the join at each end.
        alpha = np.clip(a[..., 3] * 1.8, 0, 1)
        y0, y1 = max(0, y - size // 2), min(h, y - size // 2 + size)
        if y1 <= y0:
            return
        rows = slice(y0 - (y - size // 2), y1 - (y - size // 2))
        columns = np.arange(x - size // 2, x - size // 2 + size) % w
        k = alpha[rows][..., None]
        colour[y0:y1, columns] = colour[y0:y1, columns] * (1 - k) + a[rows][..., :3] * light * k
        cover[y0:y1, columns] = np.maximum(cover[y0:y1, columns], k[..., 0])

    def tree(x, tall, dim):
        kind = rng.randrange(2) * 2
        tone = np.array([rng.uniform(0.92, 1.12), rng.uniform(0.96, 1.06), rng.uniform(0.85, 1.05)], np.float32) * dim
        across = tall * rng.uniform(0.3, 0.42)
        foot = h * 0.99
        middle, up = foot - tall * 0.56, tall * 0.44
        # The trunk, mostly hidden.
        for row in range(int(middle), int(foot)):
            half = 2 + int(tall * 0.008)
            columns = np.arange(int(x) - half, int(x) + half) % w
            colour[row, columns] = np.array([0.17, 0.14, 0.11]) * dim
            cover[row, columns] = 1
        crowns = []
        for _ in range(int(150 * (tall / h) ** 1.3) + 40):
            a, r = rng.uniform(0, math.tau), math.sqrt(rng.uniform(0, 1))
            dx, dy = math.cos(a) * r, math.sin(a) * r
            crowns.append((dy + rng.uniform(-0.25, 0.25), dx, dy, r))
        # The low ones first: the upper ones hang over them.
        for _, dx, dy, r in sorted(crowns, reverse=True):
            light = 0.62 + 0.42 * (0.5 - 0.5 * dy) - 0.1 * dx * 0.6
            put(kind + rng.randrange(2), int(x + dx * across), int(middle + dy * up), int(tall * rng.uniform(0.12, 0.2)), tone * light * rng.uniform(0.85, 1.1))

    x = 0.0
    while x < w:
        tree(x, h * rng.uniform(0.7, 0.97), 0.72)
        x += h * rng.uniform(0.24, 0.5)
    x = h * 0.2
    while x < w:
        tree(x, h * rng.uniform(0.42, 0.86), 1.0)
        x += h * rng.uniform(0.25, 0.75)
    for _ in range(900):
        y = rng.uniform(0.8, 1.0)
        put(rng.randrange(4), rng.randrange(w), int(h * y), int(h * rng.uniform(0.08, 0.14)), rng.uniform(0.5, 0.85) * (1.5 - 0.6 * y))
    cover[int(h * 0.93):] = 1
    known = np.where(cover[..., None] > 0.02, colour, 0)
    picture = Image.fromarray((np.clip(np.dstack([known, cover]), 0, 1) * 255).astype(np.uint8), "RGBA")
    picture = bled(picture, 0.5).resize((wide, high), Image.LANCZOS)
    save(cc0, "treeline", picture, "A wood's edge from far off, from the game's own picture of boughs (ambientCG's CC0 LeafSet014, 016 and 024)")


def cut_out(photo, mask):
    """The separate leaves in a scan, each upright with its stalk down (they lie so in the scans used), cropped close."""
    import numpy as np
    solid = np.asarray(mask) > 100
    seen = np.zeros_like(solid)
    singles = []
    small = solid[::4, ::4]
    label = np.zeros(small.shape, dtype=np.int32)
    count = 0
    for sy, sx in zip(*np.nonzero(small)):
        if label[sy, sx]:
            continue
        count += 1
        stack, box = [(sy, sx)], [sx, sy, sx, sy]
        label[sy, sx] = count
        area = 0
        while stack:
            y, x = stack.pop()
            area += 1
            box = [min(box[0], x), min(box[1], y), max(box[2], x), max(box[3], y)]
            for ny, nx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                if 0 <= ny < small.shape[0] and 0 <= nx < small.shape[1] and small[ny, nx] and not label[ny, nx]:
                    label[ny, nx] = count
                    stack.append((ny, nx))
        if area > 400:
            singles.append(photo.crop((max(box[0] * 4 - 4, 0), max(box[1] * 4 - 4, 0), box[2] * 4 + 8, box[3] * 4 + 8)))
    return singles


def save(cc0, name, atlas, what):
    path = cc0.GAME / "art" / "textures" / f"{name}.png"
    atlas.save(path, optimize=True)
    settings = path.with_name(path.name + ".import")
    if not settings.exists():
        settings.write_text(cc0.IMPORT_SETTINGS.format(normal=2))
    text = cc0.RECORDS.read_text(encoding="utf-8")
    start = text.index("{")
    data = json.loads(text[start:])
    data["assets"] = [a for a in data["assets"] if a["id"] != name]
    import datetime
    data["assets"].append({
        "id": name, "kind": "texture", "job": "tools/art/foliage.py", "generator": "made for this game", "licence": cc0.LICENCE, "prompt": what,
        "source": "tools/art/foliage.py", "imported": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d"),
        "files": [f"res://art/textures/{name}.png"], "notes": f"{atlas.width} × {atlas.height} px with its cut-out in the alpha",
    })
    cc0.RECORDS.write_text(text[:start] + json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"{path}: {atlas.width} × {atlas.height} px, {path.stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    if "--" in sys.argv:  # inside Blender
        folder, out = sys.argv[sys.argv.index("--") + 1:][:2]
        draw_plants(pathlib.Path(folder), pathlib.Path(out))
    else:
        sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
        import cc0 as library
        what = sys.argv[1] if len(sys.argv) == 2 else ""
        makers = {"undergrowth": make_undergrowth, "leaves": make_leaves, "treeline": make_treeline}
        if what not in makers:
            sys.exit(__doc__)
        makers[what](library)
