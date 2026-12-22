"""A gloved hand, closed round a grip, modelled in Blender for tools/art/players: the palm, four fingers of three joints
each and the thumb as round solids, fused into one skin, smoothed and thinned out. In the hand's own frame, in metres: the
wrist at the origin, +Y along the hand to the knuckles, +X out of the palm, +Z to the thumb's side (a left hand; a right
one is this mirrored in Z). The bar it holds runs along Z through (GRIP_X, GRIP_Y)."""
import numpy as np

try:
    import bmesh
    import bpy
    from mathutils import Euler, Matrix, Vector
except ImportError:
    pass        # outside Blender: arms_paint.py asks only where the fingers are

GRIP_X, GRIP_Y, GRIP_RADIUS = 0.036, 0.083, 0.0165

# The poses: how far round the bar (degrees) each finger goes, first finger to last; None is a first finger along the marker.
POSES = {"grip": (None, 236, 240, 236), "fist": (222, 236, 240, 236), "open": (60, 48, 44, 40)}


def capsule(bm, a, b, ra, rb, rings=14):
    a, b = Vector(a), Vector(b)
    for at, r in ((a, ra), (b, rb)):
        bmesh.ops.create_uvsphere(bm, u_segments=rings, v_segments=rings - 4, radius=r, matrix=Matrix.Translation(at))
    way = b - a
    if way.length < 1e-6:
        return
    turn = way.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=rings, radius1=ra, radius2=rb, depth=way.length, matrix=Matrix.Translation((a + b) / 2) @ turn)


def ellipsoid(bm, at, size, turn=(0, 0, 0)):
    matrix = Matrix.Translation(Vector(at)) @ Euler(turn).to_matrix().to_4x4() @ Matrix.Diagonal((*size, 1))
    bmesh.ops.create_uvsphere(bm, u_segments=22, v_segments=16, radius=1.0, matrix=matrix)


# Each finger, first to last: where it is across the hand, how thick, how far its tip strays across, and where its knuckle is.
ROWS = [(0.0300, 0.0104, 0.0010, 0.0905), (0.0098, 0.0108, 0.0, 0.0945), (-0.0105, 0.0104, -0.0006, 0.0915), (-0.0300, 0.0094, -0.0014, 0.0840)]


def joints(pose):
    """The middle of each finger, from its knuckle through its joints to its tip, first finger to last and then the thumb."""
    fingers = [bones(z, reach, thick, splay, knuckle) for (z, thick, splay, knuckle), reach in zip(ROWS, POSES[pose])]
    # The thumb: over the front of the bar, along the first finger.
    thumb = [(0.008, 0.030, 0.030), (0.016, 0.060, 0.052), (0.021, 0.088, 0.062), (0.026, 0.108, 0.064)] if pose == "open" else \
        [(0.010, 0.030, 0.030), (0.034, 0.052, 0.043), (0.0600, 0.074, 0.038), (0.0665, 0.098, 0.029)]
    return fingers + [thumb]


def bones(z, reach, thick, splay, knuckle_y):
    """One finger from its knuckle, bent round the bar to ``reach`` degrees, or (None) forward along the marker to its trigger."""
    if reach is None:
        points = [(0.002, knuckle_y, z), (0.0085, knuckle_y + 0.038, z - 0.001), (0.0245, knuckle_y + 0.058, z - 0.004), (0.0405, knuckle_y + 0.061, z - 0.006)]
    else:
        r = GRIP_RADIUS + thick * 0.93
        points = [(0.0005, knuckle_y - 0.004, z)]
        for k, f in enumerate((0.40, 0.70, 1.0)):
            a = np.radians(24 + (reach - 24) * f) if reach > 90 else np.radians(reach * (0.35 + 0.65 * f))
            if reach > 90:
                points.append((GRIP_X - r * np.cos(a), GRIP_Y + r * np.sin(a), z + splay * f))
            else:
                last = points[-1]
                step = (0.044, 0.028, 0.022)[k]
                points.append((last[0] + step * np.sin(a), last[1] + step * np.cos(a), z + splay * 2.2 * f))
    return points


def finger(bm, points, thick):
    z = points[0][2]
    widths = [thick * 1.10, thick * 1.02, thick * 0.96, thick * 0.88]
    for i in range(3):
        capsule(bm, points[i], points[i + 1], widths[i], widths[i + 1])
    # The knuckle stands up a little on the back of the hand.
    ellipsoid(bm, (points[0][0] - 0.004, points[0][1], z), (thick * 1.0, thick * 1.05, thick * 0.98))


def build(pose="grip", triangles=1500, cuff=(-0.035, 0.022), wide=1.0):
    """The glove, its cuff ``wide`` times as wide, as arrays: vertices, normals, triangles, and a UV of its own (0 to 1 both ways)."""
    bm = bmesh.new()
    # The palm: the back of the hand flat, the heel of the thumb and the outer edge full.
    ellipsoid(bm, (0.000, 0.054, 0.000), (0.0165, 0.050, 0.041))
    ellipsoid(bm, (0.001, 0.078, 0.000), (0.0145, 0.026, 0.0425))
    ellipsoid(bm, (0.012, 0.040, 0.021), (0.0155, 0.032, 0.0165), (0.25, 0, 0))
    ellipsoid(bm, (0.010, 0.045, -0.024), (0.0125, 0.034, 0.0135))
    capsule(bm, (0.001, -0.004, 0.0), (0.001, 0.028, 0.0), 0.0245, 0.0265, 20)
    *fingers, thumb = joints(pose)
    for points, (_, thick, _, _) in zip(fingers, ROWS):
        finger(bm, points, thick)
    for i, (ra, rb) in enumerate(((0.0150, 0.0128), (0.0125, 0.0116), (0.0114, 0.0100))):
        capsule(bm, thumb[i], thumb[i + 1], ra, rb)

    mesh = bpy.data.meshes.new("glove")
    bm.to_mesh(mesh)
    bm.free()
    thing = bpy.data.objects.new("glove", mesh)
    bpy.context.scene.collection.objects.link(thing)
    bpy.context.view_layer.objects.active = thing
    thing.select_set(True)
    mesh.remesh_voxel_size = 0.0019
    mesh.remesh_voxel_adaptivity = 0
    bpy.ops.object.voxel_remesh()
    soften = thing.modifiers.new("soften", "SMOOTH")
    soften.factor, soften.iterations = 0.5, 7
    bpy.ops.object.modifier_apply(modifier="soften")

    # The cuff: a stiff sleeve round the wrist with a rolled edge, over the end of the jersey's.
    bm = bmesh.new()
    bm.from_mesh(thing.data)
    low, high = cuff
    profile = [(low, 0.030), (low, 0.0335), (low + 0.004, 0.0350), (low + 0.009, 0.0340), (high - 0.018, 0.0305), (high - 0.004, 0.0290), (high, 0.0275), (high, 0.022)]
    around = 20
    rings = []
    for y, r in profile:
        rings.append([bm.verts.new((np.cos(t) * r * wide * 0.86 + 0.001, y, np.sin(t) * r * wide)) for t in np.linspace(0, 2 * np.pi, around, endpoint=False)])
    for one, two in zip(rings, rings[1:]):
        for k in range(around):
            bm.faces.new((one[k], two[k], two[(k + 1) % around], one[(k + 1) % around]))
    bm.normal_update()
    bm.to_mesh(thing.data)
    bm.free()

    cuff_faces = 2 * around * (len(profile) - 1)
    thin = thing.modifiers.new("thin", "DECIMATE")
    now = sum(len(p.vertices) - 2 for p in thing.data.polygons)
    thin.ratio = min(1.0, triangles / now)
    bpy.ops.object.modifier_apply(modifier="thin")
    for polygon in thing.data.polygons:
        polygon.use_smooth = True

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.uv.smart_project(angle_limit=np.radians(66), island_margin=0.0, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    mesh = thing.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    seen, points, normals, places, faces = {}, [], [], [], []
    for t in mesh.loop_triangles:
        face = []
        for loop in t.loops:
            v = mesh.loops[loop].vertex_index
            place = uv[loop].uv
            key = (v, round(place[0], 5), round(place[1], 5))
            if key not in seen:
                seen[key] = len(points)
                points.append(tuple(mesh.vertices[v].co))
                normals.append(tuple(mesh.vertices[v].normal))
                places.append((place[0], 1 - place[1]))
            face.append(seen[key])
        faces.append(face)
    bpy.data.objects.remove(thing)
    points, normals, faces, places, scraps = to_scraps(np.array(points, float), np.array(normals, float), np.array(faces, int), np.array(places, float))
    print(f"GLOVE {pose}: {len(points)} vertices, {len(faces)} triangles, {len(scraps)} scraps in its picture")
    return points, normals, faces, places, scraps


def to_scraps(points, normals, faces, places):
    """Puts each scrap of the UV together and at its real size: the vertices in the scraps' order, their places in metres
    from their own scrap's corner, and the scraps as (first vertex, count, width, height)."""
    parent = np.arange(len(points))
    def root(v):
        while parent[v] != v:
            parent[v] = parent[parent[v]]
            v = parent[v]
        return v
    for a, b, c in faces:
        parent[root(b)] = root(a)
        parent[root(c)] = root(a)
    roots = np.array([root(v) for v in range(len(points))])
    a, b, c = (points[faces[:, k]] for k in range(3))
    ua, ub, uc = (places[faces[:, k]] for k in range(3))
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1)
    flat = np.abs((ub - ua)[:, 0] * (uc - ua)[:, 1] - (ub - ua)[:, 1] * (uc - ua)[:, 0])
    order, scraps, metres = [], [], np.zeros_like(places)
    for r in np.unique(roots):
        own = np.where(roots == r)[0]
        mine = roots[faces[:, 0]] == r
        size = np.sqrt(area[mine].sum() / max(flat[mine].sum(), 1e-14))
        metres[own] = (places[own] - places[own].min(0)) * size
        scraps.append((len(order), len(own), *metres[own].max(0)))
        order.extend(own)
    order = np.array(order)
    new = np.empty(len(order), int)
    new[order] = np.arange(len(order))
    return points[order], normals[order], new[faces], metres[order], scraps
