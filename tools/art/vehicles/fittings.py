"""Parts the vehicles standing about the sites have in common (road.py, rail.py): wheels, buffers, underframes, handles,
steps, windows. Shapes only, in kit.py's terms: x right, y ahead, z up, in metres."""
import math

from kit import HALF_TURN, MIRROR_Y, V, arc, bolt, box, cylinder, front, lathe, loft, moved, nose, panel, rect, rounded, side, tube, turned


def many(part, item, places):
    """The item (or items) put at each of the places, all sharing the first one's place in the picture."""
    items = item if isinstance(item, (list, tuple)) else [item]
    places = [moved(*m) if isinstance(m, tuple) else m for m in places]
    for i in items:
        i.put(places[0])
    part.add(*items)
    back = places[0].inverted()
    part.again(list(items), *[m @ back for m in places[1:]])
    return items


def bar(outline, length, mat, **k):
    """A rolled section: an outline drawn in (x, z) run length metres along y about the origin."""
    k.setdefault("crease", 30.0)
    return front(panel(outline, length, mat, own=True, **k))


def channel(w, h, t, length, mat="rust", **k):
    """A C section w deep and h high, its open side to -x, about the origin."""
    x0, x1, z0, z1 = -w / 2, w / 2, -h / 2, h / 2
    return bar([(x0, z0), (x1, z0), (x1, z1), (x0, z1), (x0, z1 - t), (x1 - t, z1 - t), (x1 - t, z0 + t), (x0, z0 + t)], length, mat, **k)


def angle(w, t, length, mat="frame", **k):
    """An L section, its corner at +x -y ... stood up along z: legs of w along -x and -y from the corner at the origin."""
    item = panel([(0, 0), (-w, 0), (-w, -t), (-t, -t), (-t, -w), (0, -w)], length, mat, own=True, **k)
    return item


def bow(half, edge, top, n):
    """A shallow arc from right to left: half a width, the height at its edges and at its top."""
    rise = top - edge
    r = (half * half + rise * rise) / (2 * rise)
    a = math.degrees(math.asin(half / r))
    return arc(0, top - r, r, 90 - a, 90 + a, n)


def rivets(part, places, r=0.011, h=0.006, mat="paint", axis=None):
    """Rivet heads: low domes standing on z = 0, put at each place (matrices)."""
    head = lathe([(r, 0), (r * 0.72, h * 0.8), (0, h)], 6, mat, bevel=0.002, weight=0.6)
    return many(part, head, places)


def lamp(r, mat="lens", shell="frame", depth=0.07, ring="chrome", lit=None, segments=14):
    """A round lamp facing +y, its glass at the origin."""
    items = [lathe([(r * 0.62, -depth), (r * 0.98, -depth * 0.35), (r * 1.08, 0.0), (r * 1.08, 0.012), (r * 0.97, 0.014)], segments, ring if ring else shell, weight=0.8),
             lathe([(r * 0.975, 0.0138), (r * 0.7, 0.022), (0, 0.03)], segments, mat, lamp=lit, weight=1.2, crease=80)]
    return [i.turn("X", -90) for i in items]


def road_wheel(r, w, rim, nuts=6, segments=22, deep=0.05, rim_mat="rim", hub=0.07, twin=False):
    """A road wheel about the x axis, its face to +x: a tyre with shoulders, a steel rim with a hub and its nuts. twin: two
    tyres beside each other, the outer rim dished in as a lorry's drive wheels are."""
    s = min(0.035, w * 0.14)
    items = []
    tyres = [(0.0, w)] if not twin else [(-w * 0.26, w * 0.47), (w * 0.26, w * 0.47)]
    for at, wide in tyres:
        h = wide / 2
        wall = lathe([(rim * 0.98, at - h * 0.72), (rim * 1.07, at - h * 0.92), (r * 0.86, at - h), (r - s * 0.7, at - h + s * 0.3), (r, at - h + s)], segments, "rubber", crease=60)
        items += [lathe([(r, at - h + s), (r, at + h - s)], segments, "roadtread", crease=60),
                  lathe([(r, at + h - s), (r - s * 0.7, at + h - s * 0.3), (r * 0.86, at + h), (rim * 1.07, at + h * 0.92), (rim * 0.98, at + h * 0.72)], segments, "rubber", crease=60)]
        items.append(wall)
    face = tyres[-1][0] + tyres[-1][1] / 2
    d = face - deep
    items.append(lathe([(rim * 0.98, face * 0.72 if not twin else face - 0.03), (rim * 0.99, face - 0.012), (rim * 0.93, face - 0.006), (rim * 0.88, face - 0.03), (rim * 0.84, d - 0.01),
                        (rim * 0.70, d), (rim * 0.45, d + 0.022), (hub * 1.25, d + 0.012), (hub, d + 0.012), (hub * 0.92, d + 0.05), (hub * 0.6, d + 0.062), (0, d + 0.062)], segments, rim_mat, crease=34))
    for k in range(nuts):
        a = math.tau * k / nuts
        items.append(bolt(min(0.014, hub * 0.2), 0.016, "steel").at((rim * 0.45 + hub * 0.6) * 0.62 * math.cos(a), (rim * 0.45 + hub * 0.6) * 0.62 * math.sin(a), d + 0.014))
    for i in items:
        i.turn("Y", 90)
    for i in items[-nuts + 1:] if nuts > 1 else []:
        i.master = items[-nuts]
    return items


def lettered(part, w, h, x, y, z):
    """Somewhere to letter on both sides of a body whose one side is the other's mirror image: a skin of the same paint a few
    millimetres proud, its face x out from the middle, the far one turned round so its letters aren't backwards."""
    many(part, side(panel(rect(-w / 2, -h / 2, w / 2, h / 2), 0.004, "paint", backs=False)), [moved(x - 0.002, y, z), moved(-x + 0.002, y, z) @ HALF_TURN])


def dirty_pane(outline, mat="glass", seal=0.018, proud=0.004, facing="side", rubber="rubber"):
    """A window: a pane set back in a rubber seal; drawn in (y, z) facing +x ("side"), or in (x, z) facing -y or +y."""
    inner = inset(outline, seal)
    pane = panel(inner, 0.004, mat, backs=False)
    ring = panel(outline, 0.02, rubber, holes=[inner], backs=False, bevel=0.004)
    pane.at(0, 0, -0.004)
    ring.at(0, 0, proud - 0.004)
    turn = {"side": side, "back": front, "front": nose}[facing]
    return [turn(pane), turn(ring)]


def inset(outline, by):
    """An outline (counter-clockwise) drawn in by so many metres."""
    out = []
    n = len(outline)
    for i in range(n):
        a, b, c = V(*outline[i - 1]), V(*outline[i]), V(*outline[(i + 1) % n])
        d0, d1 = (b - a).normalized(), (c - b).normalized()
        n0, n1 = V(-d0.y, d0.x), V(-d1.y, d1.x)
        m = (n0 + n1).normalized()
        q = b + m * (by / max(0.35, m.dot(n0)))
        out.append((q.x, q.y))
    return out


def handle(length, stand=0.045, r=0.008, mat="frame", sides=6):
    """A grab handle standing off +x, upright, its middle at the origin."""
    h = length / 2
    return tube([(0, 0, -h), (stand, 0, -h), (stand, 0, h), (0, 0, h)], r, mat, sides=sides, radius=0.02, steps=2, caps=False)


def louvres(w, h, count, mat="paint", depth=0.014):
    """A panel's pressed louvres in (y, z) facing +x, about the origin: so many slots across h."""
    items = []
    step = h / count
    for k in range(count):
        z = -h / 2 + step * (k + 0.5)
        items.append(loft([[V(0, y, z + step * 0.34), V(depth * t, y, z - step * 0.26), V(0, y, z - step * 0.34)]
                           for y, t in ((-w / 2, 0.0), (-w / 2 + 0.02, 1.0), (w / 2 - 0.02, 1.0), (w / 2, 0.0))],
                          mat, closed=False, caps=False, crease=30, bevel=0.003, weight=0.8))
    for i in items[1:]:
        i.master = items[0]
    return items


def wheel_well(r, depth, mat="grime"):
    """The dark inside of a wheel arch, facing +x: half a drum over the axle at the origin, open outward, and its back."""
    drum = lathe([(r, 0), (r, -depth), (0, -depth)][::-1], 12, mat, start=-20, sweep=220, weight=0.25)
    drum.faces = [tuple(reversed(f)) for f in drum.faces]
    drum.uvs = [list(reversed(u)) for u in drum.uvs]
    # Turned so z points to +x and the half that's kept is the upper one.
    return drum.turn("Z", 0).turn("Y", 90).turn("X", 90)


def arched(y0, y1, z0, z1, arches, steps=12):
    """The outline of a side, in (y, z), with a wheel arch (y, z, radius) cut up into its lower edge for each of arches."""
    out = []
    for y, z, r in sorted(arches):
        a = math.degrees(math.asin(max(-1.0, min(1.0, (z0 - z) / r))))
        out += [(y + r * math.cos(math.radians(d)), z + r * math.sin(math.radians(d))) for d in [180 - a - (180 - 2 * a) * k / steps for k in range(steps + 1)]]
    return [(y0, z0)] + out + [(y1, z0), (y1, z1), (y0, z1)]


def underside(sections, arches, inner, z, mat="grime"):
    """What's seen from below: a pan facing down at z over each (y0, y1, half width) of sections, cut in to inner over the
    wheels (their y0, y1)."""
    right = []
    for y0, y1, half in sections:
        right.append((half, y0))
        for a, b in arches:
            if y0 <= a and b <= y1:
                right += [(half, a), (inner, a), (inner, b), (half, b)]
        right.append((half, y1))
    return panel(right + [(-x, y) for x, y in reversed(right)], 0.01, mat, backs=False, weight=0.2).turn("Y", 180).at(0, 0, z)


def wing_mirror(w=0.17, h=0.3, reach=0.22, mat="frame"):
    """A door mirror on its arms, off +x: the glass faces back (-y)."""
    items = [box(0.17 if w is None else w, 0.05, h, mat, chamfer=0.016, segments=2).at(reach, 0, 0),
             front(panel([(-w / 2 + 0.016, -h / 2 + 0.016), (w / 2 - 0.016, -h / 2 + 0.016), (w / 2 - 0.016, h / 2 - 0.016), (-w / 2 + 0.016, h / 2 - 0.016)], 0.004, "mirror", backs=False)).at(reach, -0.027, 0)]
    items += [tube([(0, 0.05, z * 1.6), (reach * 0.55, 0.03, z), (reach, 0.0, z)], 0.009, mat, sides=5, caps=False) for z in (-h * 0.36, h * 0.36)]
    return items


# ---- Railway ----

def rail_wheel(r, face="rust"):
    """A railway wheel about the x axis, its outside to +x and its flange inside: tread bright from the rail, a dished disc."""
    w = 0.13
    items = [lathe([(r, -w * 0.18), (r - 0.004, w * 0.5)], 22, "disc", crease=70),
             lathe([(0, -w * 0.45), (r - 0.05, -w * 0.5), (r + 0.028, -w * 0.5), (r + 0.030, -w * 0.32), (r, -w * 0.18)], 22, face, crease=50),
             lathe([(r - 0.004, w * 0.5), (r - 0.055, w * 0.5), (r - 0.075, w * 0.18), (r * 0.62, w * 0.02), (r * 0.36, w * 0.30), (r * 0.30, w * 0.62), (0, w * 0.62)], 22, face, crease=30)]
    return [i.turn("Y", 90) for i in items]


def leaf_spring(length=1.05, leaves=5, thick=0.085, mat="rust"):
    """A stack of leaves bowed down in the middle, in (y, z) facing +x, its buckle at the origin."""
    n = 12

    def sag(t):
        return 0.075 * t * t  # its ends stand above its middle

    top = [((-1 + 2 * k / n) * length / 2, sag(-1 + 2 * k / n) + 0.012) for k in range(n + 1)]
    # Below, each leaf is shorter than the one over it.
    right, before = [], 1.0
    for k in range(leaves):
        reach, z = 1 - 0.8 * (k + 1) / leaves, 0.012 - 0.014 * (k + 1)
        right += [(before * length / 2, sag(before) + z), (reach * length / 2, sag(reach) + z)]
        before = reach
    outline = [(-y, z) for y, z in right] + [(y, z) for y, z in reversed(right)] + top[::-1]
    return [side(panel(outline, thick, mat, own=False, crease=20)), box(thick + 0.02, 0.085, 0.12, mat, chamfer=0.006).at(0, 0, -0.012)]


def axle_guard(axle_z, top_z, mat="rust"):
    """The plate that holds an axle box: legs either side of it, splayed to the solebar; in (y, z) facing +x, at the axle's y."""
    h = top_z - axle_z
    outline = [(-0.13, -0.17), (-0.085, -0.17), (-0.085, 0.10), (0.085, 0.10), (0.085, -0.17), (0.13, -0.17), (0.13, 0.12), (0.40, h), (0.31, h), (0.11, 0.2), (-0.11, 0.2), (-0.31, h), (-0.40, h),
               (-0.13, 0.12)]
    return side(panel(outline, 0.016, mat))


def axle_box(mat="frame"):
    """The grease box on the end of an axle, facing +x: ribbed, with its lid."""
    return [box(0.17, 0.165, 0.21, mat, chamfer=0.012), box(0.03, 0.12, 0.10, mat, chamfer=0.01).at(0.095, 0, -0.03),
            cylinder(0.052, 0.03, 10, mat, bottom=False, chamfer=0.006).turn("Y", 90).at(0.095, 0, 0.055)]


def buffer(mat="rust", head="disc"):
    """A sprung buffer pointing +y from the headstock at the origin."""
    items = [lathe([(0.15, 0), (0.15, 0.022), (0.105, 0.04), (0.092, 0.2), (0.098, 0.225), (0.07, 0.225), (0.055, 0.226), (0.052, 0.375), (0.10, 0.385), (0.205, 0.392), (0.21, 0.41), (0.19, 0.425), (0.1, 0.434), (0, 0.436)],
                   16, mat, crease=32)]
    items.append(box(0.36, 0.36, 0.02, mat, chamfer=0.004).at(0, 0, 0.01))
    for x, y in ((-0.145, -0.145), (0.145, -0.145), (0.145, 0.145), (-0.145, 0.145)):
        items.append(bolt(0.016, 0.014, "steel").at(x, y, 0.02))
    for i in items[3:]:
        i.master = items[2]
    return [i.turn("X", -90) for i in items]


def coupling(mat="steel"):
    """A drawhook with three links hanging from it, pointing +y from the headstock."""
    items = [box(0.16, 0.02, 0.2, mat, chamfer=0.004).at(0, 0.01, 0), tube([(0, 0, 0), (0, 0.14, 0), (0, 0.2, 0.03), (0, 0.245, 0.0), (0, 0.24, -0.05), (0, 0.19, -0.065)], 0.026, mat, sides=7, radius=0.03, steps=2)]

    def ring(at, turn):
        pts = [V(x, 0, z) for x, z in rounded([(0.036, 0.1), (-0.036, 0.1), (-0.036, -0.1), (0.036, -0.1)], 0.034, 2)]
        i = tube(pts, 0.014, mat, sides=6, closed=True)
        return i.turn("Z", turn).at(*at)
    links = [ring((0, 0.2, -0.13), 0), ring((0, 0.2, -0.30), 90), ring((0, 0.2, -0.47), 0)]
    links[1].master = links[2].master = links[0]
    return items + links


def underframe(part, length, floor, axles, mat="rust", depth=0.3, wheel_r=0.45, axle_z=0.7, brake=True, wide=2.3, spring=1.05):
    """A four-wheeled wagon's running gear: channel solebars and headstocks under a floor at that height, cross members, wheels
    in their guards on leaf springs, brakes with a lever down each side, buffers and couplings."""
    z = floor - depth / 2
    half = length / 2
    solebar = channel(0.09, depth, 0.016, length - 0.16, mat, weight=0.9).at(wide / 2 - 0.045, 0, z)
    part.add(solebar)
    part.again(solebar, HALF_TURN)
    head = box(wide, 0.08, depth, mat, chamfer=0.006).at(0, half - 0.04, z)
    part.add(head)
    part.again(head, HALF_TURN)
    many(part, box(wide - 0.2, 0.08, depth * 0.7, mat, weight=0.35), [(0, y, z) for y in [half * f for f in (-0.75, -0.25, 0.25, 0.75)]])
    many(part, box(0.09, length - 0.3, depth * 0.55, mat, weight=0.3), [(x, 0, z + 0.03) for x in (-0.35, 0.35)])
    ends = [turned("Z", 0), HALF_TURN]
    many(part, buffer(mat), [e @ moved(x, half, z) for e in ends for x in (-0.87, 0.87)])
    many(part, coupling(), [e @ moved(0, half, z) for e in ends])
    sides = [turned("Z", 0), HALF_TURN]
    places = [e @ moved(0, y, 0) for y in axles for e in sides]
    many(part, rail_wheel(wheel_r), [p @ moved(0.75, 0, axle_z) for p in places])
    many(part, tube([(-0.75, 0, 0), (0.75, 0, 0)], 0.068, mat, sides=8, caps=False, weight=0.5), [(0, y, axle_z) for y in axles])
    x = 0.93
    many(part, axle_box(), [p @ moved(x + 0.03, 0, axle_z) for p in places])
    many(part, axle_guard(axle_z, floor - depth + 0.02, mat), [p @ moved(x - 0.015, 0, axle_z) for p in places])
    many(part, leaf_spring(spring, mat=mat), [p @ moved(x + 0.055, 0, axle_z + 0.155) for p in places])
    hanger = box(0.06, 0.05, 0.10, mat, weight=0.7)
    many(part, hanger, [p @ moved(x + 0.055, s * spring * 0.48, axle_z + 0.24) for p in places for s in (-1, 1)])
    if brake:
        # A shoe each side of each wheel, on hangers, worked from the middle by push rods and a long lever with its rack.
        shoe = [side(panel(arc(0, 0, wheel_r + 0.055, -24, 24, 5) + arc(0, 0, wheel_r + 0.008, 24, -24, 5), 0.09, "steel", weight=0.7)), box(0.03, 0.03, 0.42, mat, weight=0.6).at(-0.0, wheel_r + 0.07, 0.17)]
        many(part, shoe, [e @ moved(0.75, y, axle_z) @ (MIRROR_Y if y > 0 else turned("Z", 0)) for y in axles for e in sides])
        inner = min(abs(a) for a in axles) - wheel_r - 0.12
        many(part, tube([(0.75, -inner, axle_z - 0.02), (0.75, 0, axle_z + 0.06), (0.75, inner, axle_z - 0.02)], 0.018, mat, sides=6, weight=0.6), sides)
        many(part, box(0.02, 0.05, 0.36, mat, weight=0.7), [e @ moved(1.02, y, floor - depth - 0.14) for e in sides for y in (-0.09, 0.09)])
        lever = [side(panel([(-0.05, 0.02), (0.0, -0.03), (1.15, -0.055), (1.32, -0.045), (1.32, -0.015), (1.15, -0.02), (0.02, 0.05)], 0.018, "steel")).at(1.06, 0, floor - depth - 0.24),
                 side(panel([(0, 0), (0.035, 0), (0.035, 0.42), (0, 0.42)], 0.014, mat)).at(1.05, 1.08, floor - depth - 0.40),
                 side(panel([(0, 0), (0.035, 0), (0.035, 0.42), (0, 0.42)], 0.014, mat)).at(1.085, 1.08, floor - depth - 0.40)]
        lever[2].master = lever[1]
        many(part, lever, sides)
