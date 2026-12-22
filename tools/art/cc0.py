#!/usr/bin/env python3
"""Imports a free, openly licensed (CC0 1.0: public domain) texture or model into the game, with the same provenance
record in game/data/assets.jsonc that tools/art/import.sh writes for generated art.

  tools/art/cc0.py texture <material-id> <library>:<asset> [--size=1024] [--ao=0.5] [--saturation=1] [--brightness=1]
                                                           [--neutral=0.85] [--only-albedo]
  tools/art/cc0.py model <prop-id> polyhaven:<asset> [--tris=4000] [--max-texture=1024] [--height=M] [--only=NAME,NAME]
                                                     [--rotate=DEG] [--roughness=R] [--fit=W,H,D]

Libraries: polyhaven (https://polyhaven.com/a/<asset>) and ambientcg (https://ambientcg.com/a/<Asset>); everything on
both is CC0. Nothing else may be added here without the same licence: the game's art is original or public domain.

texture  writes art/textures/<material-id>_{albedo,normal,roughness}.jpg with their import settings. They tile as they
         come. --size is the side in pixels (1024 for most; 2048 only for a big ground or wall seen close up), --ao how much
         of the photo's ambient occlusion is baked into the albedo (0 none, 1 all of it). --neutral turns painted metal's
         paint grey, that light on the whole, and leaves its rust as it is, so a material's tint with tintPaintOnly can paint
         it any colour. --only-albedo writes the colour alone: a second look (wornAlbedo) for a surface already imported.
model    fetches the model's glTF at 1k (2k with --max-texture over 1024), has Blender ($BLENDER, default blender; 4.2) join
         it, cut it to --tris triangles, turn it by --rotate degrees about the vertical and write a GLB, then hands that to
         the project's importer (tools/art/import.sh's, $GODOT), which shrinks its pictures, sizes it and records it.
         --only keeps the objects whose names contain one of those words (an asset often holds several variations).
         --fit stretches it to exactly that size in metres, after turning it: a prop's collider, so paint breaks where the
         picture says.

Needs Pillow and numpy. Then point the material or prop at the files, as the importer prints, and run godot --import.
"""
import datetime
import io
import json
import os
import pathlib
import subprocess
import sys
import tempfile
import urllib.request
import zipfile

import numpy as np
from PIL import Image, ImageEnhance

ROOT = pathlib.Path(__file__).resolve().parents[2]
GAME = ROOT / "game"
RECORDS = GAME / "data" / "assets.jsonc"
AGENT = {"User-Agent": "game-art-import/1.0"}
LICENCE = "CC0-1.0"
LIBRARIES = {
    "polyhaven": ("Poly Haven", "https://polyhaven.com/a/"),
    "ambientcg": ("ambientCG", "https://ambientcg.com/a/"),
}
IMPORT_SETTINGS = (
    '[remap]\n\nimporter="texture"\ntype="CompressedTexture2D"\n\n[params]\n\n'
    "compress/mode=2\ncompress/high_quality=false\ncompress/lossy_quality=0.7\ncompress/hdr_compression=1\n"
    "compress/normal_map={normal}\ncompress/channel_pack=0\nmipmaps/generate=true\nmipmaps/limit=-1\n"
    'roughness/mode=0\nroughness/src_normal=""\nprocess/fix_alpha_border=true\nprocess/premult_alpha=false\n'
    "process/normal_map_invert_y=false\nprocess/hdr_as_srgb=false\nprocess/hdr_clamp_exposure=false\nprocess/size_limit=0\n"
    "detect_3d/compress_to=0\n"
)


def fetch(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=120) as reply:
        return reply.read()


def picture(data, size, mode):
    image = Image.open(io.BytesIO(data))
    if image.mode.startswith("I"):  # 16-bit greyscale
        image = Image.fromarray((np.asarray(image, dtype=np.float32) / 257.0).astype(np.uint8))
    return image.convert(mode).resize((size, size), Image.LANCZOS)


def texture_maps(library, asset, size):
    """The asset's colour, normal (OpenGL), roughness and occlusion pictures (the last two may be missing), and its credit."""
    scale = "1k" if size <= 1024 else "2k"
    if library == "polyhaven":
        files = json.loads(fetch(f"https://api.polyhaven.com/files/{asset}"))
        info = json.loads(fetch(f"https://api.polyhaven.com/info/{asset}"))
        colour = next(k for k in files if k.lower() in ("diffuse", "diff", "col_1", "col_01", "color"))
        keys = {"albedo": colour, "normal": "nor_gl", "roughness": "Rough", "ao": "AO"}
        maps = {k: fetch(files[v][scale]["jpg"]["url"]) for k, v in keys.items() if v in files}
        return maps, f"{info['name']} by {', '.join(info.get('authors', {}))}: {', '.join(info.get('tags', [])[:10])}"
    archive = zipfile.ZipFile(io.BytesIO(fetch(f"https://ambientcg.com/get?file={asset}_{scale.upper()}-JPG.zip")))
    names = {"albedo": "_Color.jpg", "normal": "_NormalGL.jpg", "roughness": "_Roughness.jpg", "ao": "_AmbientOcclusion.jpg"}
    maps = {k: archive.read(n) for k, end in names.items() for n in archive.namelist() if n.endswith(end)}
    return maps, f"{asset}, a photographed surface"


def neutral_paint(image, light):
    """The picture with its paint made grey, `light` (0..1) in the middle, and its rust (redder than it's blue) kept."""
    pixels = np.asarray(image, dtype=np.float32)
    grey = pixels @ np.array([0.299, 0.587, 0.114], dtype=np.float32)
    rust = np.clip((pixels[..., 0] - pixels[..., 2]) / np.maximum(pixels[..., 0], 1.0) * 4.0 - 0.6, 0.0, 1.0)
    middle = np.median(grey[rust < 0.1])
    grey = np.clip(grey * (light * 255.0 / middle), 0.0, 255.0)
    return Image.fromarray((pixels * rust[..., None] + grey[..., None] * (1.0 - rust[..., None])).astype(np.uint8))


def record(kind, asset_id, library, asset, prompt, files, notes):
    text = RECORDS.read_text(encoding="utf-8")
    start = text.index("{")
    data = json.loads(text[start:])
    data["assets"] = [a for a in data["assets"] if not (a["id"] == asset_id and a["kind"] == kind)]
    data["assets"].append({
        "id": asset_id, "kind": kind, "job": f"{library}/{asset}", "generator": f"{LIBRARIES[library][0]} (free library)",
        "licence": LICENCE, "prompt": prompt, "source": LIBRARIES[library][1] + asset,
        "imported": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d"), "files": files, "notes": notes,
    })
    RECORDS.write_text(text[:start] + json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def given(options, *names):
    """The options that change how it looks, as they were given, for its record: the same import again makes the same files."""
    said = " ".join(f"--{k}" if options[k] == "1" and k == "only-albedo" else f"--{k}={options[k]}" for k in names if k in options)
    return f"; imported with {said}" if said else ""


def import_texture(asset_id, library, asset, options):
    size = int(options.get("size", 1024))
    ao = float(options.get("ao", 0.5))
    maps, credit = texture_maps(library, asset, size)
    albedo = picture(maps["albedo"], size, "RGB")
    if ao > 0 and "ao" in maps:
        shade = np.asarray(picture(maps["ao"], size, "L"), dtype=np.float32) / 255.0
        albedo = Image.fromarray((np.asarray(albedo, dtype=np.float32) * (1.0 - ao + ao * shade)[..., None]).astype(np.uint8))
    if "neutral" in options:
        albedo = neutral_paint(albedo, float(options["neutral"]))
    albedo = ImageEnhance.Color(albedo).enhance(float(options.get("saturation", 1)))
    albedo = ImageEnhance.Brightness(albedo).enhance(float(options.get("brightness", 1)))
    roughness = picture(maps["roughness"], size, "L") if "roughness" in maps else Image.new("L", (size, size), 230)
    folder = GAME / "art" / "textures"
    folder.mkdir(parents=True, exist_ok=True)
    files = []
    pictures = [("albedo", albedo, 90), ("normal", picture(maps["normal"], size, "RGB"), 92), ("roughness", roughness, 85)]
    for name, image, quality in pictures[:1] if "only-albedo" in options else pictures:
        path = folder / f"{asset_id}_{name}.jpg"
        image.save(path, quality=quality)
        settings = path.with_name(path.name + ".import")
        if not settings.exists():
            settings.write_text(IMPORT_SETTINGS.format(normal=1 if name == "normal" else 2))
        files.append(f"res://art/textures/{path.name}")
    mean = tuple(int(v) for v in np.asarray(albedo).reshape(-1, 3).mean(axis=0))
    changed = given(options, "neutral", "saturation", "brightness", "only-albedo")
    record("texture", asset_id, library, asset, credit, files, f"{size} px, the photo's own maps, occlusion {ao:g} baked in" + changed)
    print(f"CC0 texture {asset_id}: {size} px, mean colour #{mean[0]:02x}{mean[1]:02x}{mean[2]:02x}. In kit/materials.jsonc, set "
          f"albedo, normal and roughnessMap to {', '.join(files)}")


def import_model(asset_id, library, asset, options):
    if library != "polyhaven":
        sys.exit("models come from polyhaven")
    scale = "2k" if int(options.get("max-texture", 1024)) > 1024 else "1k"
    gltf = json.loads(fetch(f"https://api.polyhaven.com/files/{asset}"))["gltf"][scale]["gltf"]
    info = json.loads(fetch(f"https://api.polyhaven.com/info/{asset}"))
    with tempfile.TemporaryDirectory() as temp:
        base = pathlib.Path(temp)
        source = base / "source.gltf"
        source.write_bytes(fetch(gltf["url"]))
        for name, entry in gltf["include"].items():
            target = (base / name).resolve()
            if base.resolve() not in target.parents:
                sys.exit(f"{asset} names a file outside its folder: {name}")
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(fetch(entry["url"]))
        glb = base / "joined.glb"
        subprocess.run([os.environ.get("BLENDER", "blender"), "-b", "--factory-startup", "-P", str(ROOT / "tools" / "art" / "join_model.py"), "--",
                        str(source), str(glb), str(options.get("tris", 4000)), str(options.get("rotate", 0)), str(options.get("only", "")), str(options.get("fit", ""))],
                       check=True, stdout=subprocess.DEVNULL)
        extra = [f"--{k}={options[k]}" for k in ("max-texture", "height", "roughness") if k in options]
        credit = f"{info['name']} by {', '.join(info.get('authors', {}))}: {', '.join(info.get('tags', [])[:10])}" + given(options, "tris", "rotate", "only", "fit")
        subprocess.run([os.environ.get("GODOT", "godot"), "--headless", "--path", str(GAME), "res://tools/ArtImport.tscn", "--", "--model",
                        f"--id={asset_id}", f"--source={glb}", f"--job={library}/{asset}", f"--generator={LIBRARIES[library][0]} (free library)",
                        f"--licence={LICENCE}", f"--url={LIBRARIES[library][1]}{asset}",
                        f"--prompt={credit}", *extra], check=True)


def main():
    words = [a for a in sys.argv[1:] if not a.startswith("--")]
    options = dict((a[2:].split("=", 1) + ["1"])[:2] for a in sys.argv[1:] if a.startswith("--"))
    if len(words) != 3 or words[0] not in ("texture", "model") or words[2].split(":")[0] not in LIBRARIES or ":" not in words[2]:
        sys.exit(__doc__)
    library, asset = words[2].split(":", 1)
    (import_texture if words[0] == "texture" else import_model)(words[1], library, asset, options)


if __name__ == "__main__":
    main()
