"""The woodsball buggy (game/data/vehicles.jsonc "buggy"): an original two-seat side-by-side on a tube frame. Its size, wheels,
floor and seats are the sim's: 3.2 m long and 1.75 m wide, sides to 1.05 m (paint breaks on that box, so the bodywork fills
it), the floor at 0.4 m, wheels of 0.34 m at (±0.765, ±1.1), seats at (±0.42, -0.1, 0.55).

Parts: body; wheel (about its axle, its outer face to +x); steering (about its column, the rim in the x-y plane, its top
to +y); arm (a suspension arm from its pivot at the origin out along +x to its ball joint, ARM long); damper (a metre long
about its middle along z, thinner than it looks: the game squeezes it to length); hand (a right hand on the steering wheel's
rim, its forearm coming back out of it).
"""
import math

from mathutils import Matrix, Vector

from kit import (HALF_TURN, MIRROR_X, MIRROR_Y, Item, Model, Part, V, bolt, box, circle, cylinder, front, grid, lathe, loft, moved, nose, panel,
                 rect, rounded, side, number_disc, tube, turned)

HALF, LONG = 0.875, 1.6
WHEEL_X, WHEEL_Y, WHEEL_R, WHEEL_W = 0.765, 1.1, 0.34, 0.26
SEAT = (0.42, -0.1, 0.55)
STEER_AT = (-0.42, 0.38, 0.97)
STEER_TILT = 62.0
RIM = 0.185
ARM = 0.36
TOP = 1.73


def tyre(part, lugs=17):
    r, half = WHEEL_R, WHEEL_W / 2
    body = r - 0.022
    axle = Matrix.Rotation(math.radians(90), 4, "Y")  # z out along +x
    items = []
    t = lathe([(0.18, -half * 0.85), (0.25, -half), (0.3, -half * 0.88), (body, -half * 0.55), (body, half * 0.55), (0.3, half * 0.88), (0.25, half), (0.19, half * 0.88)], 19, "rubber",
              crease=60, weight=1.0, bevel=0.004)
    items.append(t.put(axle))
    # The tread: chunky blocks in a V, their shoulders wrapping onto the walls.
    def lug(x0, x1, y0, y1, skew, out, depth, drop=0.0):
        # A block from x0 to x1 across, y0 to y1 along, on the tyre's top: corners pushed along by the skew, sloped sides.
        top, foot = body + depth, body - 0.02
        pts = []
        for z, grow in ((foot, 0.006), (top, 0.0)):
            for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1)):
                across = (x - x0) / max(x1 - x0, 1e-6)
                zz = z - (drop * across if out else 0.0)
                sx = -grow if x == x0 else grow
                sy = -grow if y == y0 else grow
                pts.append(V(x + sx, y + sy + skew * across, zz))
        return Item(pts, [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat="tread", crease=30, bevel=0.003)
    step = 360.0 / lugs
    centre = lug(0.004, 0.06, -0.022, 0.021, 0.024, False, 0.022)
    shoulder = lug(0.07, 0.132, -0.022, 0.024, 0.014, True, 0.02, 0.05)
    first = {}
    for k in range(lugs):
        for s, (item, offset) in enumerate(((centre, 0.0), (shoulder, 0.36))):
            for flip in (False, True):
                m = Matrix.Rotation(math.radians(-(k + offset + (0.5 if flip else 0.0)) * step), 4, "X")
                if flip:
                    m = m @ MIRROR_X
                if k == 0 and not flip:
                    item.put(m)
                    part.add(item)
                    first[s] = m.inverted()
                else:
                    part.again(item, m @ first[s])
    part.add(*items)


def rim(part):
    axle = Matrix.Rotation(math.radians(90), 4, "Y")
    half = WHEEL_W / 2
    # The barrel, seen through the spokes, and the beadlock ring with its bolts.
    part.add(lathe([(0.196, half * 0.76), (0.2, half * 0.9), (0.176, half * 0.94), (0.166, half * 0.84), (0.152, -half * 0.8), (0.185, -half * 0.86)], 18, "rim",
                   crease=35, bevel=0.004).put(axle))
    ring = bolt(0.0095, 0.007, sides=6).at(0.187, 0, half * 0.915).put(axle)
    part.add(ring)
    part.again(ring, *[Matrix.Rotation(math.radians(360 / 8 * k), 4, "X") for k in range(1, 8)])
    # Six spokes, each a dished bar in two thicknesses, out from the hub.
    spoke = loft([[V(z, -w, r), V(z, w, r), V(z + t, w * 0.72, r), V(z + t, -w * 0.72, r)] for r, w, z, t in
                  ((0.045, 0.026, half * 0.42, 0.022), (0.095, 0.0185, half * 0.4, 0.024), (0.14, 0.02, half * 0.5, 0.022), (0.17, 0.03, half * 0.62, 0.018))],
                 "rim", caps=False, crease=35, bevel=0.004)
    part.add(spoke)
    part.again(spoke, *[Matrix.Rotation(math.radians(60 * k), 4, "X") for k in range(1, 6)])
    part.add(lathe([(0.06, half * 0.2), (0.06, half * 0.55), (0.05, half * 0.66), (0.032, half * 0.68), (0.028, half * 0.92), (0, half * 0.94)], 10, "alloy", crease=35).put(axle))
    nut = bolt(0.008, 0.012, sides=6).at(0.0445, 0, half * 0.66).put(axle)
    part.add(nut)
    part.again(nut, *[Matrix.Rotation(math.radians(90 * k), 4, "X") for k in range(1, 4)])
    # The brake disc behind them.
    part.add(lathe([(0.128, -0.004), (0.128, 0.004), (0.05, 0.004)], 12, "disc", crease=35, weight=0.7).put(axle).at(0.012, 0, 0))
    part.add(lathe([(0, -half * 0.62), (0.13, -half * 0.55), (0.13, 0.0)], 12, "steel", crease=35, weight=0.5).put(axle))


def wheel():
    part = Part("wheel")
    tyre(part)
    rim(part)
    return part


def steering():
    part = Part("steering")
    ring = [V(math.sin(a) * RIM, math.cos(a) * RIM, 0) for a in [math.tau * k / 24 for k in range(24)]]
    part.add(tube(ring, 0.0145, "vinyl", sides=7, closed=True, caps=False, weight=2.0, crease=80))
    # Thicker where the hands go, at ten to two, and a bright band at the top.
    for s in (-1, 1):
        grip = tube([V(math.sin(a) * RIM, math.cos(a) * RIM, 0) for a in [math.radians(s * (38 + 45 * k / 3)) for k in range(4)]], 0.0172, "rubber", sides=7, weight=2.0, crease=80)
        part.add(grip)
    part.add(tube([V(math.sin(a) * RIM, math.cos(a) * RIM, 0) for a in [math.radians(-6 + 12 * k / 3) for k in range(4)]], 0.0158, "strap", sides=8, weight=2.0, crease=80, caps=False))
    # Three flat spokes with holes, dished back to the hub.
    holes = [circle(0, 0.082, 0.0105, 7), circle(0, 0.112, 0.0085, 7)]
    spoke = panel(rounded([(-0.021, 0.03), (0.021, 0.03), (0.017, 0.15), (0.024, 0.178), (-0.024, 0.178), (-0.017, 0.15)], 0), 0.005, "alloy", holes, weight=2.0, bevel=0.002)
    spoke.put(Matrix.Rotation(math.radians(7), 4, "X")).at(0, 0, -0.022).put(Matrix.Rotation(math.radians(180), 4, "Z"))
    part.add(spoke)
    part.again(spoke, turned("Z", 118), turned("Z", -118))
    part.add(lathe([(0.047, -0.034), (0.05, -0.02), (0.045, -0.008), (0.036, 0.004), (0, 0.007)], 18, "plastic", crease=40, weight=2.0, bevel=0.003))
    b = bolt(0.0045, 0.004, sides=6).at(0, 0.041, -0.0075)
    part.add(b)
    part.again(b, *[turned("Z", 60 * k) for k in range(1, 6)])
    # The quick-release boss under it.
    part.add(lathe([(0.02, -0.11), (0.026, -0.1), (0.026, -0.07), (0.034, -0.062), (0.034, -0.034)], 12, "alloy", crease=35, weight=1.4))
    return part


def damper():
    """A coil-over a metre long along z about its middle: wheel end down."""
    part = Part("damper")
    part.add(lathe([(0, -0.5), (0.02, -0.5), (0.02, -0.46), (0.012, -0.44), (0.012, -0.02)], 6, "chrome", crease=40, weight=0.7))
    part.add(lathe([(0.012, -0.05), (0.03, -0.03), (0.03, 0.42), (0.022, 0.44), (0.022, 0.5)], 7, "alloy", crease=40, weight=0.7))
    part.add(lathe([(0.014, -0.42), (0.05, -0.41), (0.05, -0.38), (0.014, -0.37)], 8, "zinc", crease=30, weight=0.6))
    part.add(lathe([(0.03, 0.3), (0.05, 0.31), (0.05, 0.345), (0.03, 0.355)], 8, "zinc", crease=30, weight=0.6))
    turns, n = 5.5, 24
    part.add(tube([V(math.cos(math.tau * turns * k / n) * 0.043, math.sin(math.tau * turns * k / n) * 0.043, -0.38 + 0.69 * k / n) for k in range(n + 1)], 0.0095, "paint2", sides=3,
                  caps=False, crease=130, weight=0.6))
    return part


def arm():
    """An A-arm: two tubes from its pivots, 0.13 m each way along the body, out to the ball joint at (ARM, 0, 0)."""
    part = Part("arm")
    for s in (-1, 1):
        part.add(tube([(0, 0.13 * s, 0), (ARM * 0.55, 0.075 * s, 0.006), (ARM * 0.96, 0.012 * s, 0)], 0.0145, "frame", sides=5, weight=0.7, caps=False))
        part.add(cylinder(0.021, 0.07, 6, "steel", weight=0.5, crease=40).turn("X", 90).at(0, 0.13 * s, 0))
    part.add(panel([(ARM * 0.5, -0.07), (ARM * 0.86, -0.02), (ARM * 0.86, 0.02), (ARM * 0.5, 0.07)], 0.005, "frame", weight=0.6).at(0, 0, 0.006))
    part.add(cylinder(0.026, 0.05, 7, "steel", weight=0.5, crease=40).at(ARM, 0, 0))
    return part


# ---- The body ----

def seat():
    """A bucket seat about the sim's seat point (its cushion's top there): cushion, bolsters, a back with harness slots."""
    items = []
    items.append(box(0.36, 0.42, 0.11, "seatcloth", 0.03, 1, drop=(), weight=1.2, bevel=0.01).put(turned("X", 4)).at(0, 0.0, -0.045))
    for s in (-1, 1):
        items.append(loft([[V(s * x, y, z) for x, z in ((0.165, -0.08), (0.24, -0.09), (0.255, -0.02), (0.235, h), (0.195, h + 0.005), (0.17, 0.0))] for y, h in
                           ((-0.2, 0.06), (0.0, 0.05), (0.15, 0.035), (0.215, 0.0))], "vinyl", flip=s > 0, crease=70, weight=1.0, bevel=0.012))
    # The back, leaning, its face where the sitter's spine is; the shoulders wrap round.
    def back(w, y0, y1, z):
        return [V(-w, y0 + 0.03, z), V(-w * 0.72, y0, z), V(w * 0.72, y0, z), V(w, y0 + 0.03, z), V(w * 0.94, y1, z), V(-w * 0.94, y1, z)]
    shell = loft([back(0.2, 0.0, -0.05, -0.04), back(0.215, 0.0, -0.06, 0.1), back(0.225, 0.004, -0.07, 0.3), back(0.2, 0.004, -0.07, 0.46), back(0.135, 0.004, -0.065, 0.55),
                  back(0.12, 0.004, -0.06, 0.66), back(0.1, 0.0, -0.045, 0.715)], "vinyl", flip=False, crease=70, bevel=0.014, weight=1.1)
    placed = moved(0, -0.215, -0.02) @ Matrix.Rotation(math.radians(10), 4, "X")
    items.append(shell.put(placed))
    pad = loft([[V(-w, 0.022, z), V(-w * 0.9, 0.0, z), V(w * 0.9, 0.0, z), V(w, 0.022, z)][::-1] for w, z in ((0.13, 0.03), (0.14, 0.2), (0.135, 0.4), (0.11, 0.47))], "seatcloth", closed=False,
               caps=False, crease=70, bevel=0.01, weight=1.2, flip=True)
    pad.put(moved(0, 0.022, 0)).put(placed)
    items.append(pad)
    head = box(0.17, 0.035, 0.11, "seatcloth", 0.012, 1, weight=1.1).at(0, 0.012, 0.635).put(placed)
    items.append(head)
    for s in (-1, 1):
        items.append(loft([[V(s * x, y + 0.0, z) for x, y in ((0.2, -0.055), (0.245, -0.03), (0.25, d), (0.225, d + 0.012), (0.19, 0.01))] for z, d in
                           ((0.02, 0.05), (0.2, 0.085), (0.36, 0.08), (0.47, 0.03))], "vinyl", flip=s < 0, crease=70, bevel=0.012, weight=1.0).put(placed))
        # The harness: a shoulder strap down the back, a lap strap in from the side.
        strap = [V(0.062 * s, 0.028, 0.56), V(0.062 * s, 0.036, 0.42), V(0.066 * s, 0.034, 0.2), V(0.05 * s, 0.05, 0.05)]
        items.append(ribbon(strap, 0.042, V(0, 1, 0.1)).put(placed))
        items.append(ribbon([V(0.215 * s, -0.12, -0.01), V(0.15 * s, -0.09, 0.028), V(0.06 * s, -0.05, 0.026), V(0.02 * s, -0.045, 0.026)], 0.045, V(0, 0, 1)))
        items.append(box(0.05, 0.012, 0.032, "zinc", weight=1.0).at(0.064 * s, 0.043, 0.3).put(placed))
        items.append(box(0.03, 0.36, 0.028, "frame", weight=0.6).at(0.17 * s, 0.0, -0.115))
    items.append(cylinder(0.028, 0.02, 10, "strap", bottom=False, weight=1.5).at(0, -0.045, 0.036))
    return items


def ribbon(points, width, up, mat="strap"):
    """A flat strap along a path, width across, facing up."""
    pts = [Vector(p) for p in points]
    rows = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        x = d.cross(up).normalized()
        rows.append((p - x * width / 2, p + x * width / 2))
    verts = [q for r in rows for q in r]
    faces, uvs, run = [], [], 0.0
    for i in range(len(rows) - 1):
        a, b, c, d = 2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2
        step = (pts[i + 1] - pts[i]).length
        faces.append((a, b, c, d))
        uvs.append([(0, run), (width, run), (width, run + step), (0, run + step)])
        run += step
    item = Item(verts, faces, uvs, mat=mat, weight=1.2, crease=80)
    nrm = (item.verts[1] - item.verts[0]).cross(item.verts[2] - item.verts[0])
    if nrm.dot(up) < 0:
        item.faces = [tuple(reversed(f)) for f in item.faces]
        item.uvs = [list(reversed(u)) for u in item.uvs]
    return item


def headlight(r=0.082, n=16):
    """A round lamp about the origin, facing +z."""
    return [lathe([(r * 1.17, -0.02), (r * 1.17, 0.014), (r * 1.05, 0.026), (r * 0.98, 0.0)], n, "chrome", crease=50, weight=1.3, bevel=0.003),
            lathe([(r, 0.004), (r * 0.62, 0.026), (0, 0.033)], n, "lens", crease=80, weight=1.6, lamp="head")]


def lamp(r, mat, kind, n=12):
    return [lathe([(r * 1.25, -0.02), (r * 1.25, 0.01), (r, 0.008)], n, "plastic", crease=50, weight=1.0),
            lathe([(r, 0.006), (r * 0.7, 0.019), (0, 0.022)], n, mat, crease=80, weight=1.4, lamp=kind)]


def fender(end, a0, a1):
    """A mudguard over a wheel on the right: an arch out to the body's side, its lip rolled down, a rubber edge."""
    cy, cz, r = end * WHEEL_Y, 0.47, 0.432
    x0, x1 = 0.555, 0.862
    def at(u, v):
        a = math.radians(a0 + (a1 - a0) * u)
        across = [(0.0, 0.0), (0.72, 0.004), (0.92, -0.004), (1.0, -0.03)]
        k = v * 3
        i = min(int(k), 2)
        f = k - i
        x = x0 + (x1 - x0) * (across[i][0] + (across[i + 1][0] - across[i][0]) * f)
        dr = across[i][1] + (across[i + 1][1] - across[i][1]) * f
        # Flattened a little on top, so it reads as pressed sheet rather than pipe.
        flat = 1.0 + 0.05 * abs(math.sin(2 * a)) ** 1.5
        return V(x, cy + math.cos(a) * (r + dr) * flat, cz + math.sin(a) * (r + dr) * flat)
    sheet = grid(at, 10, 3, "paint", thick=0.006, rim=False, flip=True, own=True, crease=50, weight=1.0, bevel=0.008)
    edge = tube([at(k / 10, 1.0) for k in range(11)], 0.0095, "rubber", sides=4, weight=0.7, crease=80)
    return [sheet, edge]


def body():
    b = Part("body")

    # -- The frame: two rails underneath, sills, cross-members, and the cage over the seats.
    b.both(tube([(0.3, -1.5, 0.37), (0.3, 1.25, 0.37), (0.3, 1.5, 0.47)], 0.026, "frame", 6, radius=0.08, weight=0.6))
    b.both(tube([(0.3, 0.74, 0.35), (0.72, 0.62, 0.34), (0.845, 0.55, 0.33), (0.845, -0.52, 0.33), (0.72, -0.62, 0.34), (0.3, -0.74, 0.35)], 0.03, "frame", 7, radius=0.09, weight=0.9, steps=2))
    for y in (-0.74, -0.05, 0.74, 1.2, -1.42):
        b.add(tube([(-0.3, y, 0.36), (0.3, y, 0.36)], 0.02, "frame", sides=5, weight=0.4, caps=False))
    b.both(tube([(0.3, 0.3, 0.355), (0.845, 0.3, 0.335)], 0.018, "frame", sides=5, weight=0.5, caps=False), tube([(0.3, -0.3, 0.355), (0.845, -0.3, 0.335)], 0.018, "frame", sides=5, weight=0.5, caps=False))
    # A rubber tread along the sill bar, to step on.
    b.both(box(0.075, 0.62, 0.012, "tread", 0.004, weight=0.8).at(0.845, 0, 0.363))

    hoop_y, screen_y, x = -0.52, 0.52, 0.585
    b.add(tube([(-0.66, hoop_y, 0.38), (-0.66, hoop_y, 1.05), (-x, hoop_y, TOP), (x, hoop_y, TOP), (0.66, hoop_y, 1.05), (0.66, hoop_y, 0.38)], 0.03, "frame", 8, radius=0.13, steps=3, weight=1.0))
    b.both(tube([(0.655, 0.82, 0.98), (x, screen_y, TOP), (x, hoop_y, TOP)], 0.029, "frame", 8, radius=0.12, steps=3, weight=1.2))
    b.both(tube([(0.655, 0.82, 1.0), (0.62, 0.8, 0.5), (0.3, 0.78, 0.37)], 0.026, "frame", 6, steps=2, radius=0.08, weight=0.6))
    b.add(tube([(-x, screen_y - 0.02, TOP - 0.004), (x, screen_y - 0.02, TOP - 0.004)], 0.026, "frame", 8, weight=1.2))
    b.add(tube([(-0.65, 0.8, 1.02), (0.65, 0.8, 1.02)], 0.022, "frame", 6, weight=0.8, caps=False))
    b.add(tube([(-x + 0.03, hoop_y + 0.06, TOP), (x - 0.05, screen_y - 0.08, TOP)], 0.018, "frame", 6, weight=0.7), tube([(x - 0.03, hoop_y + 0.06, TOP), (0.02, 0.03, TOP)], 0.018, "frame", 6, weight=0.7),
          tube([(-0.02, -0.03, TOP), (-x + 0.05, screen_y - 0.08, TOP)], 0.018, "frame", 6, weight=0.7))
    # Behind the seats: a diagonal and a harness bar.
    b.add(tube([(-0.635, hoop_y - 0.005, 1.12), (0.635, hoop_y - 0.005, 1.12)], 0.02, "frame", 6, weight=0.7, caps=False))
    b.add(tube([(-0.62, hoop_y, 1.18), (0.56, hoop_y, TOP - 0.05)], 0.018, "frame", 6, weight=0.6))
    # Back stays down to the tail, and the frame there.
    b.both(tube([(x - 0.01, hoop_y - 0.02, TOP - 0.05), (0.56, -1.42, 1.02), (0.5, -1.53, 0.86), (0.46, -1.53, 0.46), (0.3, -1.42, 0.37)], 0.025, "frame", 7, radius=0.09, steps=2, weight=0.8))
    b.add(tube([(-0.55, -1.42, 1.02), (0.55, -1.42, 1.02)], 0.02, "frame", 6, weight=0.7, caps=False))
    b.both(tube([(0.645, hoop_y, 1.02), (0.565, -1.42, 1.02)], 0.02, "frame", 6, weight=0.7, caps=False))
    b.both(tube([(0.62, hoop_y - 0.02, 0.62), (0.47, -1.5, 0.62)], 0.018, "frame", 6, weight=0.5))
    # Gussets in the cage's corners, each with a hole, and weld collars where the bars meet.
    g = side(panel(rounded([(0, 0), (0.13, 0), (0.115, 0.018), (0.018, 0.115), (0, 0.13)], [0.0, 0.0, 0.05, 0.05, 0.0], 2), 0.006, "frame", [circle(0.036, 0.036, 0.013, 6)], weight=0.8))
    g.put(turned("X", 180)).at(x, screen_y - 0.03, TOP - 0.01)  # under the roof rail, running back
    # (panel x → y, y → z; turned over so it hangs below the rail and behind the post)
    b.both(g)
    g2 = side(panel(rounded([(0, 0), (0.13, 0), (0.115, 0.018), (0.018, 0.115), (0, 0.13)], [0.0, 0.0, 0.05, 0.05, 0.0], 2), 0.006, "frame", [circle(0.036, 0.036, 0.013, 6)], weight=0.8))
    g2.put(turned("Z", 180)).put(turned("X", 180)).put(turned("Z", 180)).put(MIRROR_Y).at(x, hoop_y + 0.03, TOP - 0.01)
    b.both(g2)
    for (px, py, pz, r) in ((x, hoop_y, TOP - 0.16, 0.036), (0.655, hoop_y, 1.1, 0.036), (0.64, 0.75, 1.13, 0.035)):
        b.both(cylinder(r, 0.03, 9, "frame", weight=0.7).at(px, py, pz))
    # Foam where heads come near: along the roof rails and the hoop.
    b.both(tube([(x, 0.3, TOP), (x, -0.36, TOP)], 0.044, "rubber", 8, weight=0.8, taper=[1.0, 1.0]))
    b.add(tube([(-0.44, hoop_y, TOP), (0.44, hoop_y, TOP)], 0.044, "rubber", 8, weight=0.7))
    for yy in (0.2, -0.25):
        b.both(cylinder(0.046, 0.014, 8, "strap", top=False, bottom=False, weight=0.8).turn("X", 90).at(x, yy, TOP))

    # -- Lamps on the roof bar, in guards.
    pod = [lathe([(0.066, -0.012), (0.066, 0.02), (0.058, 0.004)], 12, "chrome", crease=50, weight=1.0, bevel=0.003), lathe([(0.058, 0.006), (0.034, 0.018), (0, 0.02)], 12, "lens", crease=80, weight=1.4, lamp="head")]
    can = lathe([(0, -0.075), (0.036, -0.068), (0.062, -0.012)], 12, "plastic", weight=0.8, crease=60)
    group = [i.put(turned("X", -90)) for i in pod + [can]]
    foot = box(0.022, 0.03, 0.05, "frame", drop=("-z",), weight=0.6).at(0, -0.03, -0.075)
    group.append(foot)
    for i in group:
        i.at(0.36, screen_y + 0.05, TOP + 0.085)
    b.add(*group)
    b.again(group, moved(-0.24, 0, 0), moved(-0.48, 0, 0), moved(-0.72, 0, 0))

    # -- The floor: chequer plate in the cabin, a skid plate under the nose and the belly.
    b.add(panel(rounded([(-0.78, -0.56), (0.78, -0.56), (0.78, 0.62), (0.5, 0.78), (-0.5, 0.78), (-0.78, 0.62)], 0.05, 2), 0.012, "chequer", weight=0.55).at(0, 0, 0.394))
    b.add(grid(lambda u, v: V(-0.42 + 0.84 * u, 0.62 + 0.98 * v - 0.04 * v * v, 0.31 + 0.2 * max(0.0, (v - 0.45) / 0.55) ** 1.6), 2, 6, "sheet", thick=0.006, weight=0.4))
    b.add(panel(rect(-0.42, -1.3, 0.42, 0.63, 0.05), 0.008, "sheet", weight=0.3).at(0, 0, 0.312))
    # The toe board and the bulkhead behind the seats.
    b.add(grid(lambda u, v: V(-0.6 + 1.2 * u, 0.7 + 0.12 * v, 0.4 + 0.36 * v), 1, 1, "chequer", thick=0.008, weight=0.45))
    b.add(front(panel(rounded([(-0.62, 0.4), (0.62, 0.4), (0.62, 0.94), (0.55, 1.0), (-0.55, 1.0), (-0.62, 0.94)], 0.03, 2), 0.012, "paint2", weight=0.5)).at(0, -0.575, 0))

    # -- The doors: a pressed panel with a raised field, hinges, a latch and a padded rail; the sill below.
    outline = rounded([(-0.5, 0.44), (0.5, 0.44), (0.585, 0.53), (0.585, 0.74), (0.52, 1.02), (-0.5, 1.02), (-0.56, 0.96), (-0.56, 0.52)], [0.05, 0.05, 0.05, 0.1, 0.05, 0.05, 0.05, 0.05], 2)
    door = side(panel(outline, 0.026, "paint", weight=1.0, bevel=0.009)).at(0.8, 0, 0)
    b.both(door)
    field = side(panel(rounded([(-0.43, 0.52), (0.36, 0.52), (0.48, 0.66), (0.435, 0.9), (-0.43, 0.9)], 0.045, 2), 0.012, "paint", weight=1.1, bevel=0.009, backs=False)).at(0.817, 0, 0)
    b.both(field)
    # The number, on each door's field and on the bonnet.
    disc = side(number_disc(0.135)).at(0.8245, -0.03, 0.712)
    b.add(disc)
    b.again(disc, HALF_TURN @ moved(0, 0.06, 0))
    plate = side(panel(rect(-0.225, 0.528, 0.165, 0.581, 0.008, 1), 0.006, "paint2", weight=1.3, backs=False)).at(0.823, 0, 0)
    b.add(plate)
    b.again(plate, HALF_TURN @ moved(0, 0.06, 0))
    b.add(number_disc(0.15).put(turned("Z", 180)).put(turned("X", -5.2)).at(0, 1.045, 1.0755))
    b.both(tube([(0.8, -0.5, 1.03), (0.8, 0.5, 1.03)], 0.021, "rubber", 7, weight=0.8, taper=[1, 1]))
    for zz in (0.58, 0.86):
        b.both(tube([(0.822, 0.585, zz - 0.035), (0.822, 0.585, zz + 0.035)], 0.011, "zinc", 6, weight=0.8), box(0.008, 0.07, 0.045, "zinc", weight=0.8).at(0.817, 0.548, zz))
    b.both(box(0.014, 0.1, 0.035, "plastic", weight=1.0).at(0.822, -0.49, 0.945), tube([(0.834, -0.53, 0.945), (0.842, -0.45, 0.945)], 0.008, "zinc", 6, weight=0.8))
    rivet = lathe([(0.0085, 0), (0, 0.0045)], 6, "zinc", crease=80, weight=0.8).turn("Y", 90)
    first = rivet.copy().at(0.813, -0.5, 0.485)
    b.both(first)
    for yy, zz in ((-0.25, 0.468), (0.0, 0.468), (0.25, 0.468), (0.5, 0.485), (-0.52, 0.72), (0.555, 0.68)):
        m = moved(0, yy + 0.5, zz - 0.485)
        b.again(first, m, MIRROR_X @ m)
    b.both(side(panel(rounded([(-0.62, 0.36), (0.62, 0.36), (0.66, 0.43), (-0.66, 0.43)], 0.015, 2), 0.05, "paint2", weight=0.7, bevel=0.01)).at(0.775, 0, 0))
    # Panels from the doors to the mudguards, front and back.
    b.both(side(panel(rounded([(0.6, 0.44), (0.655, 0.44), (0.68, 0.62), (0.78, 0.82), (0.86, 0.905), (0.8, 1.02), (0.56, 1.02), (0.61, 0.76)], [0.02, 0.02, 0.1, 0.1, 0.0, 0.05, 0.02, 0.1], 2), 0.024, "paint",
                      weight=0.9, bevel=0.009)).at(0.79, 0, 0))
    b.both(side(panel(rounded([(-0.66, 0.44), (-0.585, 0.44), (-0.585, 0.97), (-0.54, 1.03), (-0.76, 1.03), (-0.84, 0.905), (-0.76, 0.82), (-0.68, 0.62)], [0.02, 0.02, 0.05, 0.02, 0.05, 0.0, 0.1, 0.1], 2), 0.024,
                      "paint", weight=0.9, bevel=0.009)).at(0.79, 0, 0))

    # The scuttle's ends, closing the bonnet's sides to those panels.
    b.both(panel(rounded([(0.6, 0.54), (0.8, 0.54), (0.8, 0.84), (0.6, 0.84)], [0, 0.02, 0.05, 0], 2), 0.012, "paint", weight=0.8, bevel=0.007).put(turned("X", -1.5)).at(0, 0, 1.03))
    b.both(front(panel(rect(0.58, 0.42, 0.8, 1.02), 0.012, "paint2", weight=0.5)).at(0, 0.59, 0))

    # -- The mudguards.
    b.both(*fender(1, 170, 14))
    b.both(*fender(-1, 166, 10))
    b.both(front(panel(rounded([(0.585, 0.24), (0.855, 0.24), (0.855, 0.6), (0.585, 0.6)], 0.02, 2), 0.006, "rubber", weight=0.6)).put(turned("X", 0)).at(0, -1.545, 0))

    # -- The nose: a shell from the cowl down to the grille, a raised middle, louvres, a badge plate.
    def section(y, w, z, hump, low, wl):
        c = 0.05
        return [V(wl, y, low), V(wl, y, z - 0.17), V(w, y, z - 0.12), V(w, y, z - c), V(w - c * 0.35, y, z - c * 0.35), V(w - c, y, z), V(0.25, y, z + 0.008), V(0.2, y, z + 0.008 + hump),
                V(-0.2, y, z + 0.008 + hump), V(-0.25, y, z + 0.008), V(-w + c, y, z), V(-w + c * 0.35, y, z - c * 0.35), V(-w, y, z - c), V(-w, y, z - 0.12), V(-wl, y, z - 0.17), V(-wl, y, low)]
    b.add(loft([section(0.7, 0.665, 1.055, 0.02, 0.5, 0.47), section(0.95, 0.65, 1.045, 0.028, 0.48, 0.462), section(1.2, 0.625, 1.022, 0.028, 0.46, 0.455), section(1.4, 0.59, 0.99, 0.02, 0.46, 0.45),
                section(1.485, 0.563, 0.965, 0.008, 0.46, 0.44),
                section(1.512, 0.53, 0.944, -0.004, 0.46, 0.43)], "paint", closed=False, caps=False, crease=32, bevel=0.011, weight=1.15, flip=True))
    face = nose(panel(rounded([(-0.44, 0.46), (0.44, 0.46), (0.45, 0.785), (0.56, 0.835), (0.56, 0.905), (0.525, 0.95), (-0.525, 0.95), (-0.56, 0.905), (-0.56, 0.835), (-0.45, 0.785)],
                              [0.02, 0.02, 0.02, 0.02, 0.02, 0.03, 0.03, 0.02, 0.02, 0.02], 2), 0.03, "paint",
                      [rounded([(-0.21, 0.6), (0.21, 0.6), (0.235, 0.86), (-0.235, 0.86)], 0.03, 2), circle(0.345, 0.77, 0.086, 16), circle(-0.345, 0.77, 0.086, 16)], weight=1.1, bevel=0.009))
    b.add(face.at(0, 1.495, 0))
    b.add(nose(panel(rect(-0.25, 0.57, 0.25, 0.88), 0.004, "grime", weight=0.3, backs=False)).at(0, 1.44, 0))
    slat = box(0.44, 0.03, 0.013, "paint2", weight=0.9).put(turned("X", 24)).at(0, 1.492, 0.632)
    b.add(slat)
    b.again(slat, *[moved(0, 0, 0.0395 * k) for k in range(1, 6)])
    b.add(box(0.016, 0.02, 0.25, "paint2", weight=0.7).at(-0.1, 1.484, 0.73))
    b.again(b.items[-1], moved(0.2, 0, 0))
    for item in headlight(0.082):
        item.turn("X", -90).at(0.345, 1.502, 0.77)
        b.both(item)
    b.both(*[i.turn("X", -90).at(0.51, 1.512, 0.87) for i in lamp(0.024, "amberlens", None, 10)])
    # Louvres either side of the bonnet's middle, and rubber catches.
    lou = [loft([[V(-0.065, y, z), V(0.065, y, z), V(0.065, y2, z2), V(-0.065, y2, z2)] for y, z, y2, z2 in ((0, 0.0, 0.032, 0.0), (0.004, 0.014, 0.03, 0.002))], "paint", crease=30, weight=1.0, bevel=0.004),
           box(0.118, 0.006, 0.012, "grime", weight=0.5).at(0, -0.001, 0.005)]
    for i in lou:
        i.put(turned("X", -4)).at(0.385, 0.87, 1.05)
    b.both(*lou)
    for k in range(1, 6):
        m = moved(0, 0.052 * k, -0.0042 * k)
        b.again(lou, m, MIRROR_X @ m)
    b.both(box(0.022, 0.09, 0.012, "rubber", weight=0.8).at(0.44, 1.41, 0.99).put(moved(0, 0, 0)), cylinder(0.014, 0.02, 7, "zinc", weight=0.7).at(0.44, 1.375, 0.998))
    b.add(tube([(-0.05, 1.22, 1.058), (-0.05, 1.24, 1.075), (0.05, 1.24, 1.075), (0.05, 1.22, 1.058)], 0.006, "zinc", 5, weight=0.8))
    # The cowl between bonnet and dashboard.
    b.add(grid(lambda u, v: V((-0.665 + 1.33 * u), 0.72 - 0.17 * v, 1.052 + 0.024 * math.sin(math.pi * min(1.0, v)) - 0.0 * v), 4, 3, "plastic", weight=0.8, flip=True))

    # -- The bull bar, with its skid, tow hook and a recovery strap's eye.
    b.add(tube([(-0.44, 1.3, 0.43), (-0.44, 1.5, 0.43), (-0.4, 1.575, 0.5), (-0.36, 1.575, 0.93), (0.36, 1.575, 0.93), (0.4, 1.575, 0.5), (0.44, 1.5, 0.43), (0.44, 1.3, 0.43)], 0.027, "frame", 7, radius=0.07,
               steps=2, weight=0.9))
    b.add(tube([(-0.7, 1.4, 0.52), (-0.62, 1.565, 0.52), (0.62, 1.565, 0.52), (0.7, 1.4, 0.52)], 0.03, "frame", 7, radius=0.09, steps=2, weight=0.9))
    b.both(tube([(0.14, 1.575, 0.52), (0.14, 1.575, 0.92)], 0.017, "frame", 6, caps=False, weight=0.7))
    b.add(nose(panel(rounded([(-0.2, 0.44), (0.2, 0.44), (0.23, 0.56), (-0.23, 0.56)], 0.02, 2), 0.008, "sheet", [circle(-0.13, 0.5, 0.016, 8), circle(0.13, 0.5, 0.016, 8)], weight=0.9)).at(0, 1.6, 0))
    hook = tube([(0, 1.6, 0.47), (0, 1.645, 0.47), (0, 1.66, 0.445), (0, 1.645, 0.42), (0, 1.62, 0.425)], 0.0095, "redlens", 5, radius=0.015, steps=1, weight=0.9)
    hook.mat = "extinguisher"
    b.add(hook)

    # -- The dashboard: a padded top, a face with switches, the gauges in a pod behind the wheel.
    def dash(y, z0, z1, w):
        return [V(-w, y, z0), V(w, y, z0), V(w, y - 0.01, z1), V(-w, y - 0.01, z1)]
    b.add(loft([[V(x0, 0.7, 0.74), V(x0, 0.565, 0.79), V(x0, 0.55, 1.0), V(x0, 0.565, 1.045), V(x0, 0.62, 1.065), V(x0, 0.72, 1.055)] for x0 in (-0.64, -0.3, 0.3, 0.64)], "plastic", weight=1.4, crease=40, bevel=0.012,
               flip=False))
    # The gauges' hood over the column.
    hood = loft([[V(-0.42 + math.cos(a) * w, y, 1.035 + math.sin(a) * h) for a in [math.radians(180 - 180 * k / 8) for k in range(9)]] for y, w, h in ((0.5, 0.165, 0.092), (0.56, 0.17, 0.096), (0.68, 0.15, 0.055))],
                "plastic", closed=False, caps=False, crease=50, weight=1.4, flip=False, bevel=0.006)
    b.add(hood)
    faceplate = front(panel([(-0.42 + math.cos(math.radians(a)) * 0.16, 1.03 + math.sin(math.radians(a)) * 0.088) for a in range(0, 181, 20)], 0.004, "gauge", weight=3.0, backs=False)).at(0, 0.522, 0)
    b.add(faceplate)
    for gx, gz, r in ((-0.493, 1.07, 0.041), (-0.347, 1.07, 0.041), (-0.42, 1.092, 0.021)):
        b.add(lathe([(r + 0.006, 0.0), (r + 0.003, 0.006), (r - 0.002, 0.0)], 16, "chrome", crease=60, weight=1.4, bevel=0.002).turn("X", 90).at(gx, 0.519, gz))
    # The middle of the dash: two more dials, a row of switches under guards, the starter.
    b.add(front(panel(rect(-0.17, 0.835, 0.17, 1.0, 0.015), 0.006, "gauge", weight=2.6, bevel=0.003)).at(0, 0.546, 0))
    for gx in (-0.115, 0.115):
        b.add(lathe([(0.041, 0.0), (0.038, 0.006), (0.033, 0.0)], 14, "chrome", crease=60, weight=1.4, bevel=0.002).turn("X", 90).at(gx, 0.542, 0.955))
    toggle = [lathe([(0.0085, 0), (0.004, 0.006), (0.0045, 0.026), (0, 0.028)], 5, "zinc", crease=50, weight=1.0).turn("X", 90).turn("X", 14).at(-0.13, 0.542, 0.868)]
    b.add(*toggle)
    b.again(toggle, *[moved(0.037 * k, 0, 0) for k in range(1, 6)])
    b.add(lathe([(0.017, 0), (0.014, 0.008), (0.012, 0.014), (0, 0.015)], 10, "extinguisher", crease=40, weight=1.4).turn("X", 90).at(0.112, 0.542, 0.872))
    # The passenger's side: a grab handle and a net-fronted tray.
    b.add(tube([(0.29, 0.545, 0.99), (0.29, 0.49, 0.995), (0.56, 0.49, 0.995), (0.56, 0.545, 0.99)], 0.0125, "rubber", 6, steps=2, radius=0.03, weight=1.0))
    b.add(front(panel(rounded([(0.27, 0.8), (0.59, 0.8), (0.59, 0.95), (0.27, 0.95)], 0.02, 2), 0.004, "grime", weight=0.8, backs=False)).at(0, 0.547, 0))
    b.add(front(panel(rounded([(0.255, 0.785), (0.605, 0.785), (0.605, 0.965), (0.255, 0.965)], 0.025, 2), 0.012, "plastic", [rounded([(0.275, 0.805), (0.585, 0.805), (0.585, 0.945), (0.275, 0.945)], 0.02, 2)], weight=1.0)).at(0, 0.547, 0))
    for k in range(4):
        b.add(tube([(0.3 + 0.08 * k, 0.538, 0.805), (0.3 + 0.08 * k + (0.03 if k % 2 else -0.0), 0.532, 0.93)], 0.0035, "strap", 4, caps=False, weight=0.8))
    b.add(tube([(0.275, 0.534, 0.925), (0.43, 0.528, 0.915), (0.585, 0.534, 0.925)], 0.005, "strap", 5, caps=False, weight=0.8))
    # The steering column, down through the toe board, with its stalk.
    at = V(*STEER_AT)
    b.add(tube([at + V(0, 0.045, -0.024), at + V(0, 0.26, -0.138), at + V(0, 0.42, -0.42)], 0.019, "frame", 6, radius=0.05, weight=0.9))
    b.add(lathe([(0.03, -0.05), (0.036, -0.03), (0.036, 0.03), (0.03, 0.05)], 10, "plastic", weight=1.2).put(Matrix.Rotation(math.radians(-62), 4, "X")).at(*(at + V(0, 0.13, -0.069))))
    b.add(tube([at + V(0.02, 0.125, -0.06), at + V(0.12, 0.1, -0.045)], 0.005, "plastic", 5, weight=1.0), tube([at + V(-0.02, 0.125, -0.06), at + V(-0.12, 0.1, -0.045)], 0.005, "plastic", 5, weight=1.0))
    # Pedals.
    for px, w in ((-0.50, 0.055), (-0.36, 0.05)):
        b.add(box(w, 0.012, 0.085, "tread", weight=0.8).put(turned("X", -28)).at(px, 0.655, 0.53), tube([(px, 0.665, 0.53), (px, 0.72, 0.62)], 0.008, "steel", 5, weight=0.5))

    # -- Between the seats: a tunnel with the gear lever, the handbrake and somewhere for a drink.
    b.add(loft([[V(-0.115, y, 0.4), V(0.115, y, 0.4), V(0.105, y, z - 0.03), V(0.08, y, z), V(-0.08, y, z), V(-0.105, y, z - 0.03)] for y, z in ((-0.55, 0.66), (-0.2, 0.66), (0.0, 0.62), (0.3, 0.6), (0.6, 0.74))],
               "plastic", weight=0.9, crease=40, bevel=0.01, flip=True))
    b.add(lathe([(0.05, 0), (0.046, 0.012), (0.032, 0.03), (0.036, 0.042), (0.02, 0.062), (0.009, 0.085)], 10, "vinyl", crease=80, weight=1.2).at(0, 0.17, 0.606))
    b.add(tube([(0, 0.17, 0.67), (0.0, 0.14, 0.82), (0.0, 0.12, 0.88)], 0.0075, "chrome", 6, radius=0.05, steps=2, weight=1.0), lathe([(0.012, -0.03), (0.022, -0.012), (0.026, 0.008), (0.02, 0.026), (0, 0.032)], 10, "vinyl2", crease=80, weight=1.6).at(0, 0.115, 0.905))
    b.add(tube([(0.055, -0.08, 0.66), (0.055, 0.12, 0.72), (0.055, 0.16, 0.73)], 0.011, "steel", 8, weight=0.9), tube([(0.055, 0.03, 0.692), (0.055, 0.15, 0.727)], 0.0165, "rubber", 8, weight=1.0))
    b.add(lathe([(0.044, 0.0), (0.044, 0.01), (0.036, 0.01), (0.035, -0.05), (0, -0.05)], 12, "plastic", weight=1.0).at(-0.035, -0.3, 0.664))

    # -- The seats.
    s = seat()
    for i in s:
        i.at(*SEAT)
    b.add(*s)
    b.again(s, moved(-2 * SEAT[0], 0, 0))
    # An extinguisher behind the passenger, on the hoop.
    b.add(lathe([(0, -0.15), (0.04, -0.15), (0.045, -0.135), (0.045, 0.09), (0.014, 0.13), (0.014, 0.15)], 10, "extinguisher", weight=0.9, crease=45).at(0.0, -0.545, 0.84))
    b.add(box(0.02, 0.06, 0.03, "plastic", weight=0.8).at(0, -0.53, 1.0), cylinder(0.05, 0.02, 10, "zinc", top=False, bottom=False, weight=0.6).at(0, -0.545, 0.78))

    # -- Mirrors on the front posts.
    b.both(tube([(0.64, 0.72, 1.18), (0.74, 0.7, 1.2), (0.8, 0.69, 1.2)], 0.008, "frame", 5, radius=0.03, steps=1, weight=0.8),
           loft([[V(0.8 + math.cos(a) * w, y, 1.225 + math.sin(a) * h) for a in [math.tau * k / 12 for k in range(12)]] for y, w, h in ((0.735, 0.03, 0.02), (0.72, 0.065, 0.042), (0.665, 0.08, 0.052))],
                "plastic", weight=1.0, crease=60, flip=False),
           front(panel([(0.8 + math.cos(math.tau * k / 12) * 0.073, 1.225 + math.sin(math.tau * k / 12) * 0.046) for k in range(12)], 0.003, "mirror", weight=1.6, backs=False)).at(0, 0.6635, 0))

    engine(b)
    tail(b)
    # A pennant on a whip, so others see it coming over a rise.
    b.add(tube([(-0.56, -1.4, 1.03), (-0.565, -1.41, 1.9), (-0.57, -1.46, 2.5)], 0.0055, "white", 4, weight=0.5), lathe([(0.013, 0), (0.013, 0.05), (0.007, 0.07)], 8, "rubber", weight=0.6).at(-0.56, -1.4, 1.02))
    b.add(grid(lambda u, v: V(-0.568 + 0.022 * math.sin(u * 6.0), -1.452 - 0.3 * u, 2.29 + 0.19 * v * (1 - 0.86 * u) + 0.016 * u - 0.03 * u * u), 4, 1, "vinyl2", thick=0.002, rim=False, weight=0.9))
    return b


def engine(b):
    """A twin behind the seats with its radiator, air box, belts, fuel tank, battery and exhaust, under a slatted deck."""
    b.add(box(0.36, 0.44, 0.24, "alloy", 0.03, weight=0.7).at(0.02, -0.98, 0.53))
    b.add(box(0.26, 0.3, 0.1, "alloy", 0.02, weight=0.6).at(0.02, -0.98, 0.4))
    b.add(lathe([(0.1, 0), (0.1, 0.025), (0.085, 0.035), (0, 0.04)], 12, "alloy", weight=0.8, crease=35).turn("Y", 90).at(0.2, -0.98, 0.55))
    # Two finned barrels in a V, their covers painted.
    profile = [(0.066, 0.0)]
    for k in range(3):
        z = 0.016 + k * 0.045
        profile += [(0.066, z), (0.092, z + 0.006), (0.066, z + 0.02)]
    profile += [(0.08, 0.158), (0.08, 0.2)]
    barrel = lathe(profile, 8, "alloy", weight=0.7, crease=35)
    cover = box(0.13, 0.1, 0.045, "extinguisher", 0.014, weight=0.8).at(0, 0, 0.215)
    pair = [barrel, cover]
    for i in pair:
        i.put(turned("X", 24)).at(0.0, -1.02, 0.63)
    b.add(*pair)
    b.again(pair, moved(0, -1.98, 0) @ MIRROR_Y)
    # Inlet: an air box and its filter, on a bent pipe.
    b.add(tube([(0.02, -0.98, 0.72), (0.02, -0.98, 0.86), (-0.16, -0.95, 0.9)], 0.034, "rubber", 8, steps=2, radius=0.06, weight=0.6))
    b.add(lathe([(0, -0.1), (0.07, -0.1), (0.075, -0.09), (0.075, 0.08), (0.06, 0.1), (0, 0.1)], 10, "extinguisher", weight=0.9, crease=40).turn("Y", 90).at(-0.27, -0.95, 0.9))
    b.add(lathe([(0.0765, -0.055), (0.0795, -0.05), (0.0795, 0.035), (0.0765, 0.04)], 12, "steel", weight=0.8, crease=40).turn("Y", 90).at(-0.27, -0.95, 0.9))
    # Belt drive on the left.
    for (y, z, r) in ((-0.88, 0.5, 0.085), (-1.12, 0.52, 0.105)):
        b.add(lathe([(r, -0.018), (r * 0.85, 0.0), (r, 0.018), (r * 0.35, 0.02), (0, 0.03)], 14, "steel", weight=0.7, crease=30).turn("Y", -90).at(-0.21, y, z))
    b.add(tube([(-0.21, -0.88, 0.585), (-0.21, -1.12, 0.625), (-0.21, -1.225, 0.52), (-0.21, -1.12, 0.415), (-0.21, -0.88, 0.415), (-0.21, -0.795, 0.5)], 0.011, "rubber", 4, radius=0.09, steps=2, closed=True, caps=False, weight=0.5))
    # Radiator behind the bulkhead: a finned core in a frame, its fan and a hose.
    b.add(box(0.64, 0.045, 0.34, "paint2", weight=0.6).at(0, -0.635, 0.79))
    b.add(front(panel(rect(-0.29, 0.645, 0.29, 0.935), 0.004, "mesh", weight=0.8, backs=False)).at(0, -0.66, 0))
    b.add(lathe([(0.138, 0.0), (0.138, 0.035), (0.13, 0.035), (0.13, 0.0)], 14, "plastic", weight=0.7, crease=35).turn("X", 90).at(0.12, -0.662, 0.79))
    blade = box(0.045, 0.004, 0.1, "plastic", weight=0.6).put(turned("Z", 28)).at(0, 0, 0.075).at(0.12, -0.68, 0.79)
    b.add(blade)
    b.again(blade, *[moved(0.12, 0, 0.79) @ Matrix.Rotation(math.radians(72 * k), 4, "Y") @ moved(-0.12, 0, -0.79) for k in range(1, 5)])
    b.add(cylinder(0.03, 0.03, 8, "plastic", weight=0.7).turn("X", 90).at(0.12, -0.685, 0.79))
    b.add(tube([(-0.24, -0.66, 0.9), (-0.24, -0.76, 0.86), (-0.1, -0.84, 0.72)], 0.018, "hose", 6, radius=0.05, steps=2, weight=0.6), tube([(0.26, -0.66, 0.68), (0.3, -0.8, 0.62), (0.18, -0.86, 0.56)], 0.018, "hose", 6, radius=0.05, steps=2, weight=0.6))
    # Fuel tank on the right, battery on the left, each strapped.
    b.add(box(0.2, 0.42, 0.24, "plastic", 0.03, 1, weight=0.6).at(0.43, -0.92, 0.62), lathe([(0.034, 0), (0.03, 0.026), (0, 0.026)], 10, "extinguisher", weight=1.0).at(0.44, -0.84, 0.74))
    b.add(box(0.19, 0.26, 0.19, "plastic", weight=0.7).at(-0.42, -0.86, 0.6), box(0.2, 0.03, 0.01, "strap", weight=0.8).at(-0.42, -0.86, 0.7))
    b.add(cylinder(0.011, 0.02, 6, "steel", weight=0.8).at(-0.47, -0.79, 0.705), cylinder(0.011, 0.02, 6, "extinguisher", weight=0.8).at(-0.37, -0.79, 0.705))
    # Exhaust: two pipes into one, a heat-stained silencer across the tail, its tip out at the side.
    b.add(tube([(0.07, -0.8, 0.69), (0.16, -0.74, 0.6), (0.27, -0.9, 0.44), (0.27, -1.22, 0.44)], 0.019, "blade", 7, radius=0.06, steps=2, weight=0.7), tube([(0.07, -1.18, 0.69), (0.16, -1.27, 0.6), (0.24, -1.26, 0.46)], 0.019, "blade", 7, radius=0.05, steps=2, weight=0.7))
    b.add(tube([(0.27, -1.2, 0.44), (0.29, -1.34, 0.5), (0.3, -1.32, 0.72)], 0.024, "blade", 7, radius=0.07, steps=2, weight=0.7))
    b.add(lathe([(0.03, -0.22), (0.068, -0.2), (0.068, 0.2), (0.03, 0.22)], 14, "blade", weight=0.9, crease=35).put(Matrix.Diagonal((0.8, 1.15, 1, 1))).turn("Y", 90).at(0.22, -1.3, 0.83))
    b.add(tube([(0.43, -1.3, 0.83), (0.5, -1.31, 0.84), (0.55, -1.42, 0.86), (0.56, -1.56, 0.865)], 0.021, "chrome", 8, radius=0.04, steps=2, weight=1.0, caps=False))
    for xx in (0.08, 0.36):
        b.add(lathe([(0.0685, -0.012), (0.0725, 0.0), (0.0685, 0.012)], 14, "zinc", weight=0.7).put(Matrix.Diagonal((0.8, 1.15, 1, 1))).turn("Y", 90).at(xx, -1.3, 0.83))
    # The deck: slats in a painted frame, the engine showing between them.
    b.add(panel(rounded([(-0.55, -1.44), (0.55, -1.44), (0.6, -0.62), (-0.6, -0.62)], 0.04, 2), 0.018, "paint", [rounded([(-0.47, -1.36), (0.47, -1.36), (0.51, -0.7), (-0.51, -0.7)], 0.03, 2)], weight=0.9, bevel=0.007).at(0, 0, 1.032))
    slat = box(0.98, 0.05, 0.007, "paint", 0.0, weight=0.8, bevel=0.003).put(turned("X", 30)).at(0, -0.755, 1.03)
    b.add(slat)
    b.again(slat, *[moved(0, -0.0915 * k, 0) @ Matrix.Diagonal((1 - 0.0085 * k, 1, 1, 1)) for k in range(1, 7)])
    # Side panels over the back mudguards, vented.
    vents = [rounded([(-1.3 + 0.13 * k, 0.935), (-1.23 + 0.13 * k, 0.935), (-1.21 + 0.13 * k, 0.985), (-1.28 + 0.13 * k, 0.985)], 0.008, 2) for k in range(4)]
    b.both(side(panel(rounded([(-1.47, 0.88), (-0.74, 0.88), (-0.74, 1.03), (-1.42, 1.03), (-1.47, 0.98)], 0.015, 2), 0.012, "paint", vents, weight=0.9, bevel=0.007)).at(0.6, 0, 0))
    # The gearbox and shafts, low between the back wheels.
    b.add(box(0.2, 0.24, 0.17, "alloy", weight=0.4).at(0, -1.14, 0.41), tube([(-0.32, -1.1, 0.38), (0.32, -1.1, 0.38)], 0.022, "steel", 6, caps=False, weight=0.4))
    b.add(tube([(0, -1.05, 0.38), (0, 1.0, 0.36)], 0.02, "steel", 6, weight=0.2), box(0.18, 0.2, 0.16, "alloy", weight=0.4).at(0, 1.08, 0.4))
    # The dampers' towers, front and back.
    for y in (1.04, -1.04):
        b.both(box(0.05, 0.16, 0.1, "frame", weight=0.5).at(0.49, y, 0.845), tube([(0.3, y, 0.38), (0.47, y, 0.84)], 0.02, "frame", 6, weight=0.4))


def tail(b):
    """The tail: lamps, a bar, a spare wheel, a fuel can, a tow ball."""
    b.add(front(panel(rounded([(-0.56, 0.78), (0.56, 0.78), (0.56, 1.02), (-0.56, 1.02)], 0.03, 2), 0.02, "paint", [rounded([(-0.36, 0.815), (0.36, 0.815), (0.36, 0.985), (-0.36, 0.985)], 0.02, 2)], weight=0.9, bevel=0.008)).at(0, -1.5, 0))
    for item in lamp(0.044, "redlens", "tail"):
        b.both(item.turn("X", 90).at(0.46, -1.512, 0.905))
    b.both(*[i.turn("X", 90).at(0.46, -1.505, 0.815) for i in lamp(0.018, "amberlens", None, 8)])
    b.add(tube([(-0.72, -1.42, 0.5), (-0.64, -1.565, 0.5), (0.64, -1.565, 0.5), (0.72, -1.42, 0.5)], 0.029, "frame", 8, radius=0.08, steps=3, weight=0.8))
    b.both(tube([(0.3, -1.5, 0.37), (0.3, -1.555, 0.5)], 0.02, "frame", 6, weight=0.6))
    b.add(box(0.07, 0.1, 0.05, "steel", weight=0.8).at(0.0, -1.55, 0.4), lathe([(0.012, 0), (0.012, 0.03), (0.025, 0.05), (0.018, 0.071), (0, 0.077)], 10, "chrome", weight=1.0, crease=80).at(0, -1.575, 0.425))
    # The can, in its cradle.
    can = [loft([[V(x, y, z) for x, y in ((-w, -0.05), (w, -0.05), (w + 0.0, 0.05), (-w, 0.05))] for w, z in ((0.12, 0.0), (0.135, 0.02), (0.135, 0.29), (0.115, 0.335), (0.03, 0.345))], "can", crease=35, bevel=0.016, weight=1.0),
           tube([(-0.055, 0, 0.335), (-0.055, 0, 0.38), (0.055, 0, 0.38), (0.055, 0, 0.335)], 0.009, "can", 6, radius=0.02, weight=0.8), cylinder(0.022, 0.035, 8, "can", bottom=False, weight=0.9).turn("Y", 28).at(0.105, 0, 0.345)]
    cross = [box(0.3, 0.005, 0.016, "can", weight=0.8).turn("Y", a).at(0, -0.0515, 0.16) for a in (40, -40)]
    group = can + cross
    for i in group:
        i.at(-0.385, -1.545, 0.545)
    b.add(*group)
    b.add(ribbon([V(-0.525, -1.545, 0.7), V(-0.522, -1.6, 0.7), V(-0.25, -1.6, 0.7), V(-0.245, -1.545, 0.7)], 0.028, V(0, -1, 0)))
    b.add(box(0.29, 0.12, 0.012, "frame", weight=0.6).at(-0.385, -1.545, 0.54))


def spare(b, w):
    """The spare: the wheel again, on the tail, to the right of the middle."""
    m = moved(0.2, -1.47, 0.7) @ Matrix.Rotation(math.radians(-90), 4, "Z") @ Matrix.Diagonal((0.8, 0.95, 0.95, 1.0))
    copies = []
    for i in w.items:
        if i.mat in ("disc", "zinc", "steel"):
            continue
        # Only what shows: the outer face and the tread's outer half.
        if i.mat == "tread" and sum(p.x for p in i.verts) < 0:
            continue
        copies.append(i)
    b.again(copies, m)
    b.add(tube([(0.2, -1.44, 0.7), (0.2, -1.6, 0.7)], 0.016, "steel", 6, weight=0.6), lathe([(0.045, 0), (0.045, 0.008), (0.02, 0.02), (0, 0.02)], 7, "zinc", weight=0.9).turn("X", 90).at(0.2, -1.6, 0.7))


def hand():
    """A gloved right hand round the rim: the rim runs along x through the origin (its middle, where the grip point is),
    the wheel's middle to -y, the driver to +z. The fingers go over the far side, the thumb along the near."""
    p = Part("hand")
    w = 1.7
    def finger(x, r, pts, mat="glove"):
        return tube([V(x + dx, y, z) for dx, y, z in pts], r, mat, 8, radius=0.012, steps=2, weight=w, crease=85, taper=[1.0] * 7 + [0.9, 0.75])
    for x, r, l in ((-0.036, 0.0108, 1.0), (-0.0125, 0.0115, 1.04), (0.0115, 0.0112, 1.0), (0.034, 0.0098, 0.92)):
        p.add(finger(x, r, [(0.0, -0.012, 0.03), (0, 0.022 * l, 0.022), (0, 0.03 * l, -0.006), (0, 0.012, -0.0265), (0.0, -0.01, -0.024)]))
        p.add(box(0.017, 0.02, 0.008, "vinyl", 0.003, weight=w).put(turned("X", -35)).at(x, 0.018 * l, 0.034))
    # The palm and the back of the hand.
    p.add(loft([[V(ox + a * sx, y + n * c * th, z + n * s * th) for a, n in ((-1, -0.4), (-0.7, -1), (0.7, -1), (1, -0.4), (1, 0.4), (0.7, 1), (-0.7, 1), (-1, 0.4))]
                for ox, y, z, sx, th, c, s in ((0.0, 0.004, 0.03, 0.047, 0.012, 0.35, 0.94), (0.0, -0.03, 0.036, 0.048, 0.016, 0.2, 0.98), (0.002, -0.062, 0.043, 0.043, 0.018, 0.2, 0.98), (0.004, -0.088, 0.052, 0.034, 0.018, 0.3, 0.95))],
                "glove", weight=w, crease=75, bevel=0.006))
    p.add(tube([V(-0.036, -0.055, 0.03), V(-0.058, -0.03, 0.016), V(-0.058, -0.012, 0.018), V(-0.045, 0.004, 0.021)], 0.0125, "glove", 8, radius=0.012, steps=2, weight=w, crease=85))
    # The cuff and the forearm, back toward the elbow.
    along = [V(0.004, -0.085, 0.052), V(0.014, -0.115, 0.078), V(0.05, -0.165, 0.135), V(0.16, -0.285, 0.27)]
    p.add(tube(along[:2], 0.036, "vinyl", 12, weight=w, crease=80, taper=[0.9, 1.06], caps=False))
    p.add(tube([along[1] + (along[0] - along[1]) * 0.1, along[1] + (along[2] - along[1]) * 0.35, along[2], along[3]], 0.04, "sleeve", 12, weight=1.2, crease=80, taper=[1.0, 1.03, 1.15, 1.4], caps=False))
    return p


def model():
    w = wheel()
    b = body()
    spare(b, w)
    # (The wheel first, so the spare's shapes find theirs already in the picture.)
    return Model("buggy", [b, w, steering(), arm(), damper(), hand()], size=2048)


def placed():
    """Where the parts go, for a look at the whole thing (kit.Model.preview)."""
    flip = Matrix.Rotation(math.pi, 4, "Z")
    wheels = [moved(s * WHEEL_X, e * WHEEL_Y, WHEEL_R) @ (Matrix.Rotation(math.radians(-18 if e > 0 else 0), 4, "Z")) @ (flip if s < 0 else Matrix.Identity(4)) for e in (1, -1) for s in (-1, 1)]
    wheel_tilt = moved(*STEER_AT) @ Matrix.Rotation(math.radians(62), 4, "X")
    dampers, arms = [], []
    for e in (1, -1):
        for s in (-1, 1):
            hub = V(s * WHEEL_X, e * WHEEL_Y, WHEEL_R)
            top, foot = V(s * 0.515, e * (WHEEL_Y - 0.06), 0.84), hub + V(-s * 0.13, -e * 0.03, -0.03)
            d = top - foot
            z = d.normalized()
            x = z.cross(V(0, 1, 0)).normalized()
            y = z.cross(x)
            m = Matrix((x, y, z * d.length)).transposed().to_4x4()
            m.translation = (top + foot) / 2
            dampers.append(m)
            for lift in (-0.07, 0.07):
                pivot, ball = V(s * 0.3, e * WHEEL_Y, 0.39 + lift), hub + V(-s * 0.125, 0, lift)
                d = ball - pivot
                x = d.normalized()
                y = V(0, 0, 1).cross(x).normalized()
                z = x.cross(y)
                m = Matrix((x * (d.length / ARM), y, z)).transposed().to_4x4()
                m.translation = pivot
                arms.append(m)
    # Hands at ten to two on the steering wheel.
    hands = []
    for s in (1, -1):
        a = math.radians(60) * s
        grip = V(math.sin(a) * RIM, math.cos(a) * RIM, 0)
        out = grip.normalized()
        z = V(0, 0, 1)
        x = out.cross(z)
        m = Matrix((x, out, z)).transposed().to_4x4()
        m.translation = grip
        hands.append(wheel_tilt @ m @ (MIRROR_X if s < 0 else Matrix.Identity(4)))
    return {"wheel": wheels, "steering": [wheel_tilt], "damper": dampers, "arm": arms, "hand": hands}


VIEWS = {
    "front": ((-2.9, 3.4, 1.75), (0, 0.05, 0.75), 40),
    "back": ((2.9, -3.4, 1.9), (0, -0.05, 0.75), 40),
    "side": ((5.0, 0.0, 1.0), (0, 0, 0.85), 40),
    "seat": ((-0.42, -0.1, 1.40), (-0.36, 1.2, 1.0), 95),
    "above": ((0.6, -3.2, 3.2), (0, -0.2, 0.7), 40),
    "engine": ((1.5, -2.3, 1.5), (0.1, -1.0, 0.75), 40),
    "nose": ((0.9, 2.9, 1.2), (0, 1.3, 0.75), 40),
    "wheel": ((1.9, 1.5, 0.6), (0.765, 1.1, 0.36), 40),
}
