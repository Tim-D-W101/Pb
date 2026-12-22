"""Run by tools/art/cc0.py in Blender: joins a glTF's meshes into one, cuts it to a triangle count and writes a GLB.
  blender -b --factory-startup -P tools/art/join_model.py -- in.gltf out.glb TRIS ROTATE_DEG "NAME,NAME" "W,H,D"
W,H,D (metres, or nothing) stretch it to exactly that size and stand it on the origin, so it fills a prop's collider.
"""
import math
import sys

import bpy

source, target, tris, turn, only, fit = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()
bpy.ops.import_scene.gltf(filepath=source)
wanted = [w for w in only.split(",") if w]
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and (not wanted or any(w in o.name for w in wanted))]
if not meshes:
    raise SystemExit(f"nothing matches {only}: " + ", ".join(o.name for o in bpy.context.scene.objects))
for o in list(bpy.context.scene.objects):
    if o.type == "MESH" and o not in meshes:
        bpy.data.objects.remove(o)
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
if len(meshes) > 1:
    bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
body.rotation_mode = "XYZ"
body.rotation_euler.z += math.radians(float(turn))
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
if fit:
    corners = [v.co for v in body.data.vertices]
    low = [min(c[i] for c in corners) for i in range(3)]
    high = [max(c[i] for c in corners) for i in range(3)]
    width, height, depth = (float(n) for n in fit.split(","))
    for v in body.data.vertices:  # Blender's Z is up: (across, deep, high)
        v.co = [(v.co[i] - (low[i] + high[i]) / 2) * want / (high[i] - low[i]) for i, want in ((0, width), (1, depth))] \
            + [(v.co[2] - low[2]) * height / (high[2] - low[2])]
count = sum(len(p.vertices) - 2 for p in body.data.polygons)
if count > int(tris) > 0:
    cut = body.modifiers.new("cut", "DECIMATE")
    cut.ratio = int(tris) / count
    bpy.ops.object.modifier_apply(modifier=cut.name)
bpy.ops.export_scene.gltf(filepath=target, export_format="GLB", use_selection=True, export_yup=True, export_animations=False)
print("JOINED", count, "->", sum(len(p.vertices) - 2 for p in body.data.polygons), "triangles")
