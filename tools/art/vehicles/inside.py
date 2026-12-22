"""Run by tools/art/vehicles/build.py inside Blender: builds a model and either bakes what its pictures are made from and
exports it, or takes a quick clay look at it.
  blender -b --factory-startup -P tools/art/vehicles/inside.py -- <module>:<model> <work folder> [--size=2048] [--samples=16] [--look=view,view]
"""
import importlib
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

name, folder = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")][:2]
options = dict((a[2:].split("=", 1) + ["1"])[:2] for a in sys.argv[sys.argv.index("--") + 1:] if a.startswith("--"))
module, which = name.split(":")
source = importlib.import_module(module)
model = getattr(source, which)() if which != "model" else source.model()
model.build()
os.makedirs(folder, exist_ok=True)
for p in model.parts:
    print(f"PART {p.name}: {p.tris()} triangles, {len(p.items)} items")
if "count" in options:
    for p in model.parts:
        by = {}
        for i in p.items:
            key = (i.mat, i.tris(), len(i.verts))
            by[key] = by.get(key, 0) + 1
        for (mat, tris, n), k in sorted(by.items(), key=lambda x: -x[0][1] * x[1])[:int(options["count"])]:
            print(f"  {p.name}: {k} x {tris} = {k * tris} {mat}")
if "look" in options:
    views = getattr(source, "VIEWS")
    views = views.get(which, views) if isinstance(next(iter(views.values())), dict) else views
    wanted = list(views) if options["look"] == "1" else options["look"].split(",")
    place = getattr(source, "placed", None)
    model.preview(os.path.join(folder, "look_"), [views[w] for w in wanted], place=place() if place and which == "model" else None)
else:
    size = int(options.get("size", model.size))
    model.bake(folder, size, int(options.get("samples", 16)))
    model.export(os.path.join(folder, model.name + ".glb"))
