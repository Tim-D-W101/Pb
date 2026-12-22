#!/usr/bin/env python3
"""Builds the vehicles that are made by script: the buggies and the vehicles standing about the sites.

  python3 tools/art/vehicles/build.py buggy [box_van ...] [--samples=16] [--work=DIR] [--keep-bake]

For each it has Blender 4.2 ($BLENDER, default blender) model it (kit.py's shapes; buggy.py, road.py and rail.py) and bake
what its pictures are made from, paints those with numpy and Pillow (paint.py, looks.py) from CC0 photographs of surfaces off
ambientCG, which it fetches once, and writes
  game/art/models/<id>.glb            the model, its parts named
  game/art/models/<id>_albedo.jpg     its colour (near white where its own paint goes)
  game/art/models/<id>_normal.jpg     its relief
  game/art/models/<id>_masks.jpg      red: its own paint, green: roughness, blue: metal
with their import settings and their record in game/data/assets.jsonc. Then run godot --import. --keep-bake paints again from
the last bake (only the look changed); --work keeps the working files somewhere of your own.
"""
import datetime
import io
import json
import os
import pathlib
import shutil
import struct
import subprocess
import sys
import tempfile
import zipfile

import numpy as np
from PIL import Image

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
MODELS = ROOT / "game" / "art" / "models"
RECORDS = ROOT / "game" / "data" / "assets.jsonc"
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent))

import cc0  # noqa: E402  (the import settings and the way it asks for files)
import looks  # noqa: E402
import paint  # noqa: E402

# id: where its shapes are, its picture's side, its other pictures' side, and what it is.
VEHICLES = {
    "buggy": ("buggy:model", 2048, 2048, "The woodsball buggy: a two-seat side-by-side on a tube frame, its wheels, steering wheel, arms and dampers parts of their own"),
    "box_van": ("rail:box_van", 2048, 1024, "A covered railway van: planked sides in a steel frame, louvred ends, a canvas roof, sprung running gear"),
    "open_wagon": ("rail:open_wagon", 2048, 1024, "An open railway wagon: planked sides, drop doors, sprung running gear"),
    "flat_wagon": ("rail:flat_wagon", 2048, 1024, "A flat railway wagon carrying three capped concrete pipes strapped down"),
    "tank_wagon": ("rail:tank_wagon", 2048, 1024, "A railway tank wagon: a riveted barrel in its cradles, a dome, a ladder and a walkway"),
    "shunter": ("rail:shunter", 2048, 1024, "A diesel shunting locomotive: a louvred bonnet, a glazed cab, six coupled wheels"),
    "lorry_cab": ("road:lorry_cab", 2048, 1024, "A lorry's tractor unit: a flat-fronted cab, its frame with the turntable, tanks and air lines"),
    "lorry_trailer": ("road:lorry_trailer", 2048, 1024, "A refrigerated lorry trailer on its legs, open at both ends, with a ramp"),
    "car_wreck": ("road:car_wreck", 2048, 1024, "A small old saloon car burnt out: sooted and crazed glass, a wheel off, its hub on bricks"),
    "ambulance_wreck": ("road:ambulance_wreck", 2048, 1024, "A derelict ambulance: a flat-nosed van with a taller body, its lamps and lettering"),
    "forklift": ("road:forklift", 1024, 1024, "A counterbalance forklift with a mast, forks and a screened driver's place"),
}


def surfaces():
    """kit.py's list of surfaces, without Blender."""
    text = (HERE / "kit.py").read_text()
    start = text.index("SURFACES = [")
    return eval(text[start + len("SURFACES = ") : text.index("]", start) + 1])  # noqa: S307 (our own file)


def fetch_photos(folder):
    folder.mkdir(parents=True, exist_ok=True)
    for name in paint.SOURCES:
        there = folder / f"acg_{name}"
        if there.exists():
            continue
        archive = zipfile.ZipFile(io.BytesIO(cc0.fetch(f"https://ambientcg.com/get?file={name}_1K-JPG.zip")))
        there.mkdir()
        for entry in archive.namelist():
            if entry.endswith(".jpg"):
                (there / pathlib.Path(entry).name.replace(f"{name}_1K-JPG_", "")).write_bytes(archive.read(entry))


def finish_glb(source, target, name):
    """Blender's GLB with its material pointed at the pictures beside it."""
    data = source.read_bytes()
    length = struct.unpack("<I", data[12:16])[0]
    scene = json.loads(data[20 : 20 + length])
    rest = data[20 + length :]
    scene["images"] = [{"uri": f"{name}_{kind}.jpg", "name": f"{name}_{kind}"} for kind in ("albedo", "normal", "masks")]
    scene["textures"] = [{"source": i} for i in range(3)]
    for m in scene["materials"]:
        if m["name"] == "vehicle":
            m.clear()
            m.update({"name": "vehicle", "normalTexture": {"index": 1},
                      "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 2}, "metallicFactor": 1.0, "roughnessFactor": 1.0}})
    text = json.dumps(scene, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    target.write_bytes(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(text) + len(rest)) + struct.pack("<I4s", len(text), b"JSON") + text + rest)


def record(name, what, files):
    """The model's provenance, in place of its last (or after the wrecked car's, near the other vehicles)."""
    text = RECORDS.read_text(encoding="utf-8")
    start = text.index("{")
    data = json.loads(text[start:])
    entry = {
        "id": name, "kind": "model", "job": f"tools/art/vehicles/build.py {name}", "generator": "made for this game", "licence": cc0.LICENCE,
        "prompt": f"{what}. Modelled and painted by script; the grain of its surfaces comes from CC0 photographs off ambientCG ({', '.join(paint.SOURCES)}).",
        "source": "tools/art/vehicles/build.py", "imported": datetime.date.today().isoformat(), "files": files,
        "notes": "Its parts named; the masks picture holds the vehicle's own paint (red), roughness (green) and metal (blue).",
    }
    records = data["assets"]
    at = next((i for i, r in enumerate(records) if r["id"] == name and r["kind"] == "model"), None)
    if at is not None:
        records[at] = entry
    else:
        records.insert(next(i for i, r in enumerate(records) if r["id"] == "car_wreck") + 1, entry)
    RECORDS.write_text(text[:start] + json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def build(name, options, work):
    module, size, others, what = VEHICLES[name]
    folder = work / name
    if "keep-bake" not in options or not (folder / "facts.npy").exists():
        shutil.rmtree(folder, ignore_errors=True)
        subprocess.run([os.environ.get("BLENDER", "blender"), "-b", "--factory-startup", "-P", str(HERE / "inside.py"), "--", module, str(folder),
                        f"--size={size}", f"--samples={options.get('samples', 16)}"], check=True, stdout=None if "loud" in options else subprocess.DEVNULL)
    canvas = paint.Canvas(folder, work / "photos")
    getattr(looks, module.split(":")[1] if module.split(":")[1] != "model" else name)(canvas)
    pictures = list(canvas.pictures())
    numbers = getattr(looks, name + "_numbers", None)
    if numbers:
        # The row of numbers along the top (kit.number_disc): plain discs, a little scuffed.
        side = size // 16
        for k, disc in enumerate(numbers()):
            a = np.asarray(disc.resize((side, side), Image.LANCZOS), dtype=np.float32)
            yy, xx = np.mgrid[0:side, 0:side]
            p = np.stack([xx.ravel() / side * 0.27, yy.ravel() / side * 0.27, np.full(side * side, k * 3.7)], 1).astype(np.float32)
            worn = paint.smooth(0.60, 0.66, paint.rough(p, 0.03, 4, 5)).reshape(side, side)[..., None]
            dirt = paint.smooth(0.45, 0.8, paint.rough(p, 0.09, 4, 8)).reshape(side, side)[..., None] * 0.35
            a = paint.mix(paint.mix(a, np.array([150, 128, 98], dtype=np.float32), dirt), np.array([120, 118, 112], dtype=np.float32), worn * 0.8)
            pictures[0][:side, k * side : (k + 1) * side] = a
            pictures[1][:side, k * side : (k + 1) * side] = (128, 128, 255)
            pictures[2][:side, k * side : (k + 1) * side] = (0, 110, 0)
    files = [f"res://art/models/{name}.glb"]
    for kind, data, side in zip(("albedo", "normal", "masks"), pictures, (size, others, others)):
        image = Image.fromarray(data)
        if side != size:
            image = image.resize((side, side), Image.BOX)
        path = MODELS / f"{name}_{kind}.jpg"
        image.save(path, quality=90, subsampling=0 if kind != "albedo" else 2, optimize=True)
        settings = path.with_name(path.name + ".import")
        if not settings.exists():
            settings.write_text(cc0.IMPORT_SETTINGS.format(normal=1 if kind == "normal" else 2))
        files.append(f"res://art/models/{path.name}")
    finish_glb(folder / f"{name}.glb", MODELS / f"{name}.glb", name)
    record(name, what, files)
    print(f"{name}: " + ", ".join(f"{pathlib.Path(f).name} {(MODELS / pathlib.Path(f).name).stat().st_size / 1e6:.1f} MB" for f in files))


def main():
    names = [a for a in sys.argv[1:] if not a.startswith("--")]
    options = dict((a[2:].split("=", 1) + ["1"])[:2] for a in sys.argv[1:] if a.startswith("--"))
    if not names or any(n not in VEHICLES for n in names):
        raise SystemExit(__doc__)
    paint.SURFACES[:] = surfaces()
    work = pathlib.Path(options["work"]) if "work" in options else pathlib.Path(tempfile.mkdtemp())
    fetch_photos(work / "photos")
    for name in names:
        build(name, options, work)


if __name__ == "__main__":
    main()
