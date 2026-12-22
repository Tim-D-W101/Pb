"""The rail yard's rolling stock (kit/props.jsonc: box_van, open_wagon, flat_wagon, tank_wagon, shunter), each fitted to its
colliders there. x right, y ahead (the game's -z), z up from the ground the sleepers lie on; its wheels run on rails 0.25 m up."""
import math

from fittings import angle, bar, bow, buffer, coupling, dirty_pane, handle, inset, lamp, lettered, louvres, many, rail_wheel, rivets, underframe
from kit import HALF_TURN, MIRROR_X, Model, Part, V, arc, box, cylinder, front, grid, lathe, loft, moved, nose, panel, rect, rounded, side, tube, turned

SIDES = [turned("Z", 0), HALF_TURN]


def box_van():
    """A covered van: planked sides in a steel frame, a pair of doors in the middle of each, a curved roof, vents at the ends."""
    p = Part("box_van")
    hx, hy, floor, eaves, top = 1.3, 3.6, 1.2, 3.38, 3.7
    # The planking (its boards are in the paint), one side turned about for the other so the lettering reads right.
    door = 0.95
    for y0, y1 in ((-hy + 0.02, -door), (door, hy - 0.02)):
        many(p, side(panel(rect(y0, floor, y1, eaves), 0.05, "boards", backs=False)), [e @ moved(hx - 0.055, 0, 0) for e in SIDES])
    many(p, nose(panel([(-hx + 0.03, floor), (hx - 0.03, floor)] + bow(hx - 0.03, eaves, top - 0.03, 10), 0.05, "boards", backs=False)),
         [e @ moved(0, hy - 0.055, 0) for e in SIDES])
    p.add(panel(rect(-hx + 0.06, -hy + 0.06, hx - 0.06, hy - 0.06), 0.02, "deck", backs=False, weight=0.3).turn("Y", 180).at(0, 0, floor + 0.01))
    many(p, side(panel(rect(-door - 0.05, floor, door + 0.05, eaves), 0.01, "grime", backs=False, weight=0.2)), [e @ moved(hx - 0.075, 0, 0) for e in SIDES])
    # The frame outside it: corner angles, stanchions, a curb rail and a cant rail, and the braces between.
    many(p, angle(0.09, 0.012, eaves - floor, "paint"), [moved(sx * hx, sy * hy, (floor + eaves) / 2) @ turned("Z", a) for sx, sy, a in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270))])
    post = [box(0.045, 0.075, eaves - floor, "paint", chamfer=0.006, drop=("-x", "-z", "+z"))]
    many(p, post, [e @ moved(hx - 0.018, y, (floor + eaves) / 2) for e in SIDES for y in (-2.72, -1.86, -door - 0.03, door + 0.03, 1.86, 2.72)])
    for z in (floor + 0.045, eaves - 0.04):
        many(p, box(0.03, 2 * hy - 0.2, 0.09, "paint", chamfer=0.006, drop=("-x",)), [e @ moved(hx - 0.012, 0, z) for e in SIDES])
        many(p, box(2 * hx - 0.2, 0.03, 0.09, "paint", chamfer=0.006, drop=("-y",)), [e @ moved(0, hy - 0.012, z) for e in SIDES])
    # Diagonal straps in the bays beside the doors, falling toward the wheels.
    run, rise = 1.62, eaves - floor - 0.2
    strap = box(0.012, math.hypot(run, rise), 0.075, "paint", chamfer=0.003, drop=("-x",)).turn("X", math.degrees(math.atan2(rise, run)))
    many(p, strap, [e @ moved(hx - 0.024, -1.82, (floor + eaves) / 2) for e in SIDES])
    strap = box(0.012, math.hypot(run, rise), 0.075, "paint", chamfer=0.003, drop=("-x",)).turn("X", -math.degrees(math.atan2(rise, run)))
    many(p, strap, [e @ moved(hx - 0.024, 1.82, (floor + eaves) / 2) for e in SIDES])
    # The doors: a pair to each side, ledged and strapped, hung on three hinges a leaf, a bar and a hasp across the middle.
    w, h = door - 0.02, eaves - floor - 0.16
    leaf = [side(panel(rect(-w / 2, -h / 2, w / 2, h / 2), 0.045, "boards", backs=False)), ]
    for sy in (-1, 1):
        leaf.append(box(0.022, 0.07, h, "paint", chamfer=0.005, drop=("-x",)).at(0.028, sy * (w / 2 - 0.035), 0))
    for z in (-0.38, 0.0, 0.38):
        leaf.append(side(panel(rounded([(-w / 2, -0.04), (w / 2 - 0.06, -0.028), (w / 2 - 0.06, 0.028), (-w / 2, 0.04)], 0.012, 1), 0.012, "steel")).at(0.045, 0, z * h))
        leaf.append(cylinder(0.018, 0.13, 7, "steel").at(0.05, -w / 2 - 0.008, z * h))
    leaf[2].master = leaf[1]
    for k in (5, 7):
        leaf[k].master, leaf[k + 1].master = leaf[3], leaf[4]
    # (The other leaf is the same one turned upside down: its lettering is only ever on the bays.)
    many(p, leaf, [e @ moved(hx - 0.01, -door / 2, (floor + eaves) / 2) for e in SIDES] + [e @ moved(hx - 0.01, door / 2, (floor + eaves) / 2) @ turned("X", 180) for e in SIDES])
    many(p, [box(0.02, 1.0, 0.055, "steel", chamfer=0.004), box(0.05, 0.05, 0.16, "steel", chamfer=0.006).at(0.01, 0.0, 0), tube([(0.02, 0.03, -0.02), (0.06, 0.06, -0.10), (0.02, 0.02, -0.18)], 0.008, "steel", sides=5, radius=0.02, steps=2)],
         [e @ moved(hx + 0.06, 0, floor + 0.98) for e in SIDES])
    # The roof: canvas over boards, bowed from eave to eave with a lip, its joints strapped, two vents along it.
    outer = bow(hx + 0.045, eaves - 0.01, top, 14)
    p.add(grid(lambda u, v: V(outer[int(round(u * 14))][0], (v - 0.5) * (2 * hy + 0.08), outer[int(round(u * 14))][1]), 14, 1, "roof", thick=0.03, flip=True, weight=0.75, crease=60))
    many(p, tube([(x, 0, z + 0.004) for x, z in outer], 0.016, "roof", sides=6, caps=False, weight=0.6), [(0, y, 0) for y in (-2.4, 0.0, 2.4)])
    many(p, side(panel(rect(-hy - 0.04, -0.05, hy + 0.04, 0.012), 0.022, "paint")), [e @ moved(hx + 0.035, 0, eaves + 0.01) for e in SIDES])
    # Louvred vents high in the ends, and the end's two stanchions.
    many(p, [i.turn("Z", 90) for i in [box(0.03, 0.56, 0.40, "paint", chamfer=0.006, drop=("-x",))] + [l.at(0.012, 0, 0) for l in louvres(0.5, 0.36, 5)]], [e @ moved(0, hy + 0.005, 3.12) for e in SIDES])
    many(p, box(0.10, 0.07, eaves - floor - 0.05, "paint", chamfer=0.008, drop=("-y",)), [e @ moved(x, hy + 0.0, (floor + eaves) / 2) for e in SIDES for x in (-0.62, 0.62)])
    # Steps under the doors, grab irons at the corners, a label clip, tie-down rings.
    step = [box(0.22, 1.5, 0.035, "deck", chamfer=0.006)] + [box(0.02, 0.05, 0.34, "rust").at(-0.05, y, 0.17) for y in (-0.6, 0.6)]
    step[2].master = step[1]
    many(p, step, [e @ moved(1.18, 0, 0.62) for e in SIDES])
    many(p, handle(0.42, mat="steel"), [e @ moved(hx + 0.012, y, 1.75) for e in SIDES for y in (-3.3, 3.3)])
    many(p, box(0.014, 0.24, 0.17, "steel", chamfer=0.003), [e @ moved(hx - 0.02, 3.02, 1.42) for e in SIDES])
    head = [e @ moved(hx + 0.006, y, z) @ turned("Y", 90) for e in SIDES for y in (-2.72, -1.86, -door - 0.03, door + 0.03, 1.86, 2.72) for z in (1.42, 2.05, 2.68, 3.24)]
    rivets(p, head)
    underframe(p, 7.4, floor, (-2.2, 2.2))
    return Model("box_van", [p], size=2048)


def open_wagon():
    """An open wagon: planked sides you can see both faces of in a steel frame, a drop door in the middle of each side."""
    p = Part("open_wagon")
    hx, hy, floor, top = 1.25, 3.4, 1.2, 2.6
    p.add(box(2 * hx - 0.06, 2 * hy - 0.06, 0.16, "deck", weight=0.8, drop=("-z",)).at(0, 0, floor + 0.12))
    p.add(panel(rect(-hx + 0.03, -hy + 0.03, hx - 0.03, hy - 0.03), 0.02, "deck", backs=False, weight=0.3).turn("Y", 180).at(0, 0, floor + 0.01))
    many(p, box(0.05, 2 * hy, 0.2, "paint", chamfer=0.008), [e @ moved(hx - 0.022, 0, floor + 0.1) for e in SIDES])
    many(p, box(2 * hx - 0.1, 0.05, 0.2, "paint", chamfer=0.008), [e @ moved(0, hy - 0.022, floor + 0.1) for e in SIDES])
    # Sides: planks outside, the same seen from inside; corner plates, a capping along the top.
    z0, z1 = floor + 0.2, top
    door = 0.78
    for y0, y1 in ((-hy + 0.05, -door), (door, hy - 0.05)):
        many(p, side(panel(rect(y0, z0, y1, z1 - 0.03), 0.07, "plank", own=True)), [e @ moved(hx - 0.05, 0, 0) for e in SIDES])
    many(p, nose(panel(rect(-hx + 0.1, z0, hx - 0.1, z1 - 0.03), 0.07, "plank", own=True)), [e @ moved(0, hy - 0.05, 0) for e in SIDES])
    many(p, box(0.12, 2 * hy + 0.02, 0.045, "steel", chamfer=0.01), [e @ moved(hx - 0.05, 0, z1 - 0.01) for e in SIDES])
    many(p, box(2 * hx - 0.2, 0.12, 0.045, "steel", chamfer=0.01), [e @ moved(0, hy - 0.05, z1 - 0.01) for e in SIDES])
    # The door: hinged along its foot, strapped, pinned at its top corners.
    leaf = [side(panel(rect(-door + 0.012, z0 + 0.012, door - 0.012, z1 - 0.05), 0.075, "plank", own=True))]
    for y in (-0.5, 0.5):
        leaf += [box(0.02, 0.09, z1 - z0 - 0.06, "steel", chamfer=0.004).at(0.045, y, (z0 + z1) / 2 - 0.02), cylinder(0.026, 0.16, 8, "steel").turn("X", 90).at(0.05, y, z0 + 0.0)]
    leaf[3].master, leaf[4].master = leaf[1], leaf[2]
    many(p, leaf, [e @ moved(hx - 0.045, 0, 0) for e in SIDES])
    pin = [box(0.03, 0.10, 0.14, "steel", chamfer=0.006), cylinder(0.018, 0.2, 7, "steel").turn("X", 90).at(0.028, 0.0, 0), tube([(0.028, -0.09, 0), (0.05, -0.11, -0.06), (0.03, -0.1, -0.16)], 0.007, "steel", sides=5, radius=0.02, steps=2)]
    many(p, pin, [e @ moved(hx - 0.0, y, z1 - 0.18) for e in SIDES for y in (-door, door)])
    # Stanchions outside, knees within, corner plates.
    h = z1 - z0 + 0.2
    many(p, [box(0.055, 0.09, h, "paint", chamfer=0.008, drop=("-x",))], [e @ moved(hx + 0.012, y, z0 + h / 2 - 0.2) for e in SIDES for y in (-2.62, -1.72, -door - 0.06, door + 0.06, 1.72, 2.62)])
    many(p, [box(0.10, 0.055, h, "paint", chamfer=0.008, drop=("-y",))], [e @ moved(x, hy + 0.012, z0 + h / 2 - 0.2) for e in SIDES for x in (-0.6, 0.6)])
    many(p, side(panel([(0, 0), (0.30, 0), (0.06, h - 0.25), (0, h - 0.25)], 0.012, "paint")), [e @ moved(hx - 0.095, y, z0) @ turned("Z", 90) for e in SIDES for y in (-1.72, 1.72)])
    many(p, angle(0.22, 0.012, z1 - z0, "paint"), [moved(sx * (hx + 0.004), sy * (hy + 0.004), (z0 + z1) / 2 - 0.02) @ turned("Z", a) for sx, sy, a in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270))])
    rivets(p, [e @ moved(hx + 0.012, y, z) @ turned("Y", 90) for e in SIDES for y in (-3.26, 3.26) for z in (1.5, 1.8, 2.1, 2.4)])
    rivets(p, [e @ moved(hx + 0.042, y, z) @ turned("Y", 90) for e in SIDES for y in (-2.62, -1.72, -door - 0.06, door + 0.06, 1.72, 2.62) for z in (1.32, 1.62, 2.02, 2.42)])
    many(p, box(0.014, 0.24, 0.17, "steel", chamfer=0.003), [e @ moved(hx + 0.004, 2.98, 1.62) for e in SIDES])
    underframe(p, 7.0, floor, (-1.9, 1.9))
    return Model("open_wagon", [p], size=2048)


def flat_wagon():
    """A flat wagon with three big concrete pipes lashed down on it, their ends capped."""
    p = Part("flat_wagon")
    hx, hy, deck, low = 1.3, 4.5, 1.3, 1.1
    p.add(box(2 * hx - 0.08, 2 * hy - 0.08, 0.10, "deck", weight=0.8, drop=("-z",)).at(0, 0, deck - 0.055))
    many(p, bar([(-0.03, low), (0.03, low), (0.03, deck), (-0.045, deck), (-0.045, deck - 0.02), (-0.03, deck - 0.02)], 2 * hy, "paint", weight=0.9), [e @ moved(hx - 0.02, 0, 0) for e in SIDES])
    many(p, box(2 * hx - 0.02, 0.06, 0.2, "paint", chamfer=0.006), [e @ moved(0, hy - 0.02, (low + deck) / 2) for e in SIDES])
    p.add(panel(rect(-hx + 0.03, -hy + 0.03, hx - 0.03, hy - 0.03), 0.02, "rust", backs=False, weight=0.3).turn("Y", 180).at(0, 0, low + 0.01))
    # Pockets along the sides with their stakes standing in the end ones, rings to lash to.
    pocket = [box(0.05, 0.15, 0.17, "paint", chamfer=0.008), box(0.07, 0.10, 0.05, "paint", chamfer=0.006).at(0.0, 0, 0.04)]
    many(p, pocket, [e @ moved(hx + 0.012, y, 1.2) for e in SIDES for y in (-3.9, -2.6, -1.3, 0.0, 1.3, 2.6, 3.9)])
    many(p, [box(0.06, 0.09, 1.12, "steel", chamfer=0.006), box(0.066, 0.1, 0.05, "yellow", chamfer=0.004).at(0, 0, 0.53)], [e @ moved(hx + 0.012, y, 1.66) for e in SIDES for y in (-3.9, 0.0, 3.9)])
    # The pipes: a socket at one end, a spigot at the other, a cap set in each mouth.
    r, half = 0.46, 4.0
    pipe = lathe([(r * 0.8, -half + 0.05), (r * 0.8, -half), (r - 0.05, -half), (r - 0.035, -half + 0.012), (r - 0.035, -half + 0.11), (r, -half + 0.125), (r, half - 0.34), (r + 0.05, half - 0.26), (r + 0.05, half - 0.012), (r + 0.04, half), (r * 0.8, half), (r * 0.8, half - 0.05)],
                 28, "concrete", crease=30, weight=0.85).turn("X", -90)
    many(p, pipe, [moved(-0.55, 0, 1.78), moved(0.55, 0, 1.78) @ turned("Y", 140) @ HALF_TURN, moved(0, 0, 2.6) @ turned("Y", 250)])
    caps = lathe([(r * 0.8, -0.02), (r * 0.8, 0.0), (r * 0.72, 0.004), (r * 0.70, -0.018), (r * 0.12, -0.018), (r * 0.10, 0.0), (0, 0.0)], 20, "cap", crease=30, weight=0.8).turn("X", -90)
    many(p, caps, [e @ moved(x, half - 0.045, z) for e in SIDES for x, z in ((-0.55, 1.78), (0.55, 1.78), (0, 2.6))])
    # Timber chocks either side of the lower pipes, bearers under them.
    bearer = box(2.2, 0.16, 0.05, "deck", chamfer=0.006)
    many(p, bearer, [(0, y, deck + 0.02) for y in (-2.95, 0.0, 2.95)])
    wedge = loft([[V(0, y, 0), V(0.2, y, 0), V(0.2, y, 0.03), V(0.03, y, 0.17), V(0, y, 0.17)] for y in (0.07, -0.07)], "deck", crease=20)
    many(p, wedge, [e @ moved(x, y, deck + 0.04) for e in SIDES for y in (-2.95, 0.0, 2.95) for x in (0.90,)] + [moved(-0.02 * s, y, deck + 0.04) @ (HALF_TURN if s > 0 else turned("Z", 0)) for y in (-2.95, 2.95) for s in (1, -1)])
    # Webbing over the load, ratcheted down at each side.
    def over(y):
        pts = [(1.33, deck - 0.05), (1.035, 1.78), (0.98, 1.98), (0.45, 2.74), (0.26, 2.99)]
        top = arc(0, 2.6, 0.468, 58, 122, 6)
        path = pts[:-1] + top + [(-x, z) for x, z in reversed(pts[:-1])]
        n = len(path)
        return grid(lambda u, v: V(path[int(round(u * (n - 1)))][0], y + (v - 0.5) * 0.075, path[int(round(u * (n - 1)))][1]), n - 1, 1, "strap", thick=0.006, flip=True, crease=60)
    many(p, over(0.0), [(0, y, 0) for y in (-3.3, -1.3, 1.3, 3.3)])
    ratchet = [box(0.05, 0.10, 0.17, "zinc", chamfer=0.006), cylinder(0.022, 0.13, 8, "steel").turn("X", 90).at(0.02, 0, 0.04), box(0.02, 0.09, 0.15, "zinc", chamfer=0.004).turn("Y", -18).at(0.045, 0, 0.09)]
    for i in ratchet:
        i.turn("Y", -20)
    many(p, ratchet, [e @ moved(1.265, y, 1.44) for e in SIDES for y in (-3.3, -1.3, 1.3, 3.3)])
    underframe(p, 9.0, low, (-3.2, 3.2), axle_z=0.7)
    # Trusses under the long frame.
    truss = tube([(0.98, -2.3, 0.80), (0.98, -1.1, 0.42), (0.98, 1.1, 0.42), (0.98, 2.3, 0.80)], 0.028, "rust", sides=6, radius=0.05, steps=2)
    many(p, truss, SIDES)
    many(p, box(0.05, 0.05, 0.38, "rust"), [e @ moved(0.98, y, 0.61) for e in SIDES for y in (-1.1, 1.1)])
    return Model("flat_wagon", [p], size=2048)


def tank_wagon():
    """A tank wagon: a riveted barrel strapped down in its cradles, the dome with its lid and valves, a ladder to a mesh walk."""
    p = Part("tank_wagon")
    r, half, mid, floor = 1.25, 3.8, 2.55, 1.2
    # The barrel in five rings of plate, every other one lapped over the next, and dished ends.
    ends = [(0, half), (r * 0.42, half - 0.02), (r * 0.72, half - 0.075), (r * 0.9, half - 0.17), (r * 0.975, half - 0.27), (r - 0.012, half - 0.38)]
    profile = [(a, -b) for a, b in ends]
    ys = [-2.3, -0.78, 0.78, 2.3]
    now = r - 0.012
    for y in ys:
        then = r if now < r else r - 0.012
        profile += [(now, y - 0.001), (then, y + 0.001)] if then > now else [(now, y - 0.001), (then, y + 0.001)]
        now = then
    profile += [(a, b) for a, b in reversed(ends)]
    # Its seam underneath, so the lettering on its sides lies in one piece.
    p.add(lathe(profile, 32, "paint", start=0.0, crease=34, weight=0.95).turn("X", -90).turn("Y", 90).at(0, 0, mid))
    ring = lathe([(r - 0.016, -0.045), (r + 0.016, -0.045), (r + 0.016, 0.045), (r - 0.016, 0.045)], 32, "steel", crease=30, weight=0.7).turn("X", -90)
    many(p, ring, [(0, y, mid) for y in (-2.62, 2.62)])
    # Saddles and end stops, and the turnbuckled straps' feet.
    saddle = nose(panel([(-1.02, floor - 0.02), (1.02, floor - 0.02), (1.02, 1.62)] + [(x, z) for x, z in arc(0, mid, r - 0.015, -44, -136, 12)] + [(-1.02, 1.62)], 0.10, "rust", own=False, weight=0.8))
    many(p, saddle, [(0, y, 0) for y in (-2.62, 2.62, -0.9, 0.9)])
    many(p, [tube([(0, 0, 0), (0, 0, 0.42)], 0.022, "steel", sides=6), box(0.09, 0.12, 0.09, "rust", chamfer=0.008).at(0, 0, 0.02), cylinder(0.036, 0.14, 8, "steel").at(0, 0, 0.24)], [e @ moved(r + 0.012, y, 1.22) for e in SIDES for y in (-2.62, 2.62)])
    # The dome, its lid clamped down, a pressure valve and a vent beside it.
    p.add(lathe([(0.54, 3.60), (0.53, 3.74), (0.50, 3.79), (0.45, 3.83), (0.45, 4.08), (0.475, 4.085), (0.475, 4.115), (0.40, 4.125), (0.36, 4.15), (0, 4.17)], 24, "paint", crease=30))
    many(p, [cylinder(0.018, 0.09, 6, "steel"), box(0.05, 0.03, 0.03, "steel", chamfer=0.004).at(0, 0, 0.05)], [turned("Z", k * 45 + 22) @ moved(0.455, 0, 4.10) for k in range(8)])
    p.add(tube([(-0.16, 0, 4.15), (-0.16, 0, 4.21), (0.16, 0, 4.21), (0.16, 0, 4.15)], 0.011, "steel", sides=6, radius=0.03, steps=2))
    # The walk along the top: grating between angles on brackets, a rail to hold along one side of it.
    y1 = 1.52
    many(p, box(0.5, y1 - 0.52, 0.03, "chequer", chamfer=0.004), [(0, s * (0.52 + y1) / 2, 3.845) for s in (-1, 1)])
    many(p, box(0.03, 2 * y1, 0.06, "frame", chamfer=0.004), [e @ moved(0.245, 0, 3.83) for e in SIDES])
    many(p, box(0.5, 0.03, 0.05, "frame"), [e @ moved(0, y1 - 0.015, 3.83) for e in SIDES])
    # The ladder, where it's climbed (kit/props.jsonc "ladders": its foot, height, width and rails): a rung every 0.3 m, as
    # the climbers' hands and feet expect, and its stiles carried on above the walk as handholds, then over and down to it.
    lx, ly, foot, high, rails, half = 1.3, -1.2, 0.3, 3.56, 0.6, 0.21
    many(p, tube([(lx, 0, foot), (lx, 0, foot + high + rails), (0.98, 0, foot + high + rails), (0.24, 0, 3.86)], 0.019, "yellow", sides=6, radius=0.14, steps=3), [(0, ly + s * half, 0) for s in (-1, 1)])
    many(p, tube([(lx, -half, 0), (lx, half, 0)], 0.013, "steel", sides=6, caps=False), [(0, ly, foot + 0.3 * k) for k in range(1, 12)])
    many(p, box(0.12, 0.03, 0.03, "frame"), [(lx - 0.06, ly + s * half, z) for s in (-1, 1) for z in (1.05, 2.55)])
    # The outlet under the middle: a valve with its wheel and a capped pipe to each side.
    p.add(cylinder(0.13, 0.34, 12, "steel", chamfer=0.02).at(0, 0, 1.18))
    many(p, [cylinder(0.055, 0.95, 10, "steel", bottom=False).turn("Y", 90).at(0.55, 0, 0.98), cylinder(0.085, 0.05, 10, "steel", chamfer=0.008).turn("Y", 90).at(1.0, 0, 0.98), cylinder(0.075, 0.07, 8, "yellow", chamfer=0.01).turn("Y", 90).at(1.055, 0, 0.98)], SIDES)
    wheel = [tube([V(0.11 * math.cos(math.tau * k / 14), 0.11 * math.sin(math.tau * k / 14), 0) for k in range(14)], 0.011, "extinguisher", sides=5, closed=True), box(0.21, 0.02, 0.014, "extinguisher"), box(0.02, 0.21, 0.014, "extinguisher")]
    for i in wheel:
        i.turn("Y", 90).at(1.1, 0.32, 1.05)
    p.add(*wheel)
    # Plates riveted to the frame: the owner's, and what's in it.
    many(p, box(0.014, 0.62, 0.36, "white", chamfer=0.003), [e @ moved(1.21, 0.95, 1.38) for e in SIDES])
    many(p, box(0.03, 0.05, 0.30, "rust"), [e @ moved(1.19, 0.95 + s * 0.2, 1.24) for e in SIDES for s in (-1, 1)])
    underframe(p, 8.0, floor, (-2.6, 2.6))
    return Model("tank_wagon", [p], size=2048)


def shunter():
    """A diesel shunter, its nose ahead: a long bonnet of louvred doors, the cab behind with windows all round, six coupled
    wheels under a deep footplate."""
    p = Part("shunter")
    foot = 1.2
    # The footplate: valances with wheel openings, a chequered deck, buffer beams striped at each end.
    p.add(box(2.63, 8.52, 0.06, "chequer", weight=0.7, drop=("-z",)).at(0, -0.05, foot - 0.028),
          panel(rect(-1.31, -4.3, 1.31, 4.2), 0.02, "rust", backs=False, weight=0.25).turn("Y", 180).at(0, 0, foot - 0.09))
    many(p, side(panel([(-4.28, 0.80), (4.28, 0.80), (4.28, foot), (-4.28, foot)], 0.03, "frame", weight=0.9)), [turned("Z", 0) @ moved(1.335, -0.05, 0), moved(-1.335, -0.05, 0) @ HALF_TURN])
    beam = box(2.68, 0.07, 0.40, "skin", chamfer=0.008)
    many(p, beam, [moved(0, 4.215, 1.0), moved(0, -4.315, 1.0) @ HALF_TURN])
    many(p, buffer("frame"), [moved(x, 4.25, 1.0) for x in (-0.87, 0.87)] + [moved(x, -4.35, 1.0) @ HALF_TURN for x in (-0.87, 0.87)])
    many(p, coupling(), [moved(0, 4.25, 1.0), moved(0, -4.35, 1.0) @ HALF_TURN])
    many(p, tube([(0, 0, 0), (0, 0.12, 0), (0, 0.16, -0.05), (0, 0.13, -0.42)], 0.026, "hose", sides=7, radius=0.05, steps=2), [moved(x, 4.25, 0.98) for x in (-0.42, 0.42)] + [moved(x, -4.35, 0.98) @ HALF_TURN for x in (-0.42, 0.42)])
    # The bonnet: a skin rounded over its shoulders, the nose a big grille in a frame.
    hx, y0, y1, top = 0.95, -1.42, 3.88, 3.2
    shape = [(hx, foot), (hx, top - 0.22)] + arc(hx - 0.22, top - 0.22, 0.22, 0, 90, 5)[1:]
    whole = shape + [(-x, z) for x, z in reversed(shape)]
    p.add(loft([[V(x, y, z) for x, z in whole] for y in (y0, y1 - 0.048)], "paint", closed=False, caps=False, flip=True, crease=40))
    grille = rect(-0.62, 1.62, 0.62, 2.78, 0.08, 3)
    p.add(nose(panel(whole, 0.05, "paint", holes=[grille], backs=False, crease=30)).at(0, y1 - 0.025, 0))
    p.add(nose(panel(rect(-0.66, 1.58, 0.66, 2.82), 0.01, "mesh", backs=False)).at(0, y1 - 0.10, 0))
    many(p, box(1.24, 0.05, 0.022, "frame", chamfer=0.004), [(0, y1 - 0.035, 1.70 + 0.0915 * k) for k in range(12)])
    many(p, box(0.035, 0.06, 1.16, "frame", chamfer=0.004), [(x, y1 - 0.03, 2.2) for x in (-0.3, 0.3)])
    ring = nose(panel(rect(-0.67, 1.57, 0.67, 2.83, 0.12, 3), 0.03, "steel", holes=[rect(-0.60, 1.64, 0.60, 2.76, 0.06, 3)], backs=False, bevel=0.008)).at(0, y1 + 0.012, 0)
    p.add(ring)
    many(p, lamp(0.10, "lens", "frame"), [(0, y1 + 0.03, 3.0)])
    many(p, lamp(0.075, "lens", "frame"), [(x, y1 + 0.03, 1.40) for x in (-0.72, 0.72)])
    many(p, lamp(0.05, "redlens", "frame"), [(x, y1 + 0.03, 1.40) for x in (-0.52, 0.52)])
    # Its doors: six a side, louvred in turn, with a handle and hinges each.
    width = 0.80
    def leaf(slotted):
        items = [side(panel(rect(-width / 2 + 0.012, 1.34, width / 2 - 0.012, 2.86, 0.03, 2), 0.022, "paint", backs=False, bevel=0.006))]
        if slotted:
            items += [l.at(0.011, 0, 2.38) for l in louvres(width - 0.2, 0.72, 9)]
        items += [cylinder(0.012, 0.09, 6, "steel").at(0.016, -width / 2 + 0.01, z) for z in (1.6, 2.6)]
        items[-1].master = items[-2]
        items += [box(0.018, 0.035, 0.12, "steel", chamfer=0.005).at(0.02, width / 2 - 0.07, 1.98)]
        return items
    ys = [-0.86 + 0.85 * k for k in range(6)]
    many(p, leaf(True), [e @ moved(hx + 0.004, (y if e is SIDES[0] else -y), 0) for e in SIDES for y in ys[1::2]])
    many(p, leaf(False), [e @ moved(hx + 0.004, (y if e is SIDES[0] else -y), 0) for e in SIDES for y in ys[0::2]])
    # On top: a walkway strip, the fan's cowl, the exhaust, a filler, lifting eyes; and a rail along each side.
    p.add(cylinder(0.42, 0.09, 20, "paint", chamfer=0.025, bottom=False).at(0, 3.05, top + 0.035))
    p.add(cylinder(0.33, 0.02, 20, "mesh", bottom=False).at(0, 3.05, top + 0.085))
    p.add(lathe([(0.13, top - 0.01), (0.13, top + 0.03), (0.085, top + 0.05), (0.085, top + 0.42), (0.10, top + 0.43), (0.10, top + 0.47), (0.075, top + 0.47), (0.07, top + 0.3), (0, top + 0.3)], 14, "blade", crease=35).at(0.30, 0.55, 0))
    p.add(box(0.62, 1.3, 0.05, "paint", chamfer=0.015, drop=("-z",)).at(0, 1.55, top + 0.02), cylinder(0.06, 0.06, 10, "steel", chamfer=0.01, bottom=False).at(-0.42, 0.55, top + 0.02))
    many(p, tube([(0, -0.06, 0), (0, -0.05, 0.07), (0, 0.05, 0.07), (0, 0.06, 0)], 0.014, "steel", sides=6, radius=0.03, steps=2), [(x, y, top - 0.02) for x in (-0.66, 0.66) for y in (-0.9, 3.5)])
    x = hx + 0.18
    many(p, tube([(x, y0 + 0.05, 2.32), (x, y1 - 0.1, 2.32)], 0.019, "yellow", sides=7), [turned("Z", 0), MIRROR_X])
    many(p, tube([(hx - 0.01, 0, 2.32), (x, 0, 2.32)], 0.014, "yellow", sides=6, caps=False), [m @ moved(0, y, 0) for m in (turned("Z", 0), MIRROR_X) for y in (-1.0, 1.0, 3.0)])
    many(p, tube([(1.2, 4.16, foot), (1.2, 4.16, 2.22), (1.12, 4.12, 2.32), (1.12, 3.76, 2.32)], 0.019, "yellow", sides=7, radius=0.06, steps=2), [turned("Z", 0), MIRROR_X])
    # The cab: panelled below, windows above in their frames, a roof with a lip and rain strips.
    cx, back, ahead, high = 1.35, -4.0, -1.4, 3.9
    sill, head, eave = 2.36, 3.36, 3.62
    mid, w = (back + ahead) / 2, ahead - back
    door = rect(0.28, foot + 0.06, 1.06, 3.44, 0.06, 2)
    window = rect(-1.12, sill, 0.10, head, 0.07, 3)
    glass = rect(0.38, sill + 0.05, 0.96, head - 0.02, 0.05, 2)
    wall = side(panel(rect(-w / 2, foot, w / 2, eave), 0.05, "paint", holes=[window, door], backs=False, bevel=0.008))
    many(p, wall, [moved(cx - 0.03, mid, 0), moved(-cx + 0.03, mid, 0) @ MIRROR_X])
    lettered(p, 1.02, 0.74, cx, mid - 0.60, 1.82)
    many(p, side(panel(inset(door, 0.008), 0.036, "paint", holes=[glass], backs=False, bevel=0.01)), [moved(cx - 0.04, mid, 0), moved(-cx + 0.04, mid, 0) @ MIRROR_X])
    many(p, dirty_pane(window), [moved(cx - 0.028, mid, 0), moved(-cx + 0.028, mid, 0) @ MIRROR_X])
    many(p, dirty_pane(glass), [moved(cx - 0.038, mid, 0), moved(-cx + 0.038, mid, 0) @ MIRROR_X])
    many(p, box(0.02, 0.022, head - sill, "frame"), [(s * (cx - 0.018), mid - 0.51, (sill + head) / 2) for s in (-1, 1)])
    many(p, [box(0.02, 0.12, 0.03, "steel", chamfer=0.006), box(0.012, 0.06, 0.12, "steel", chamfer=0.004).at(-0.006, 0, 0)], [moved(cx - 0.012, mid + 0.40, 2.14), moved(-cx + 0.012, mid + 0.40, 2.14) @ HALF_TURN])
    many(p, handle(1.0, 0.06, 0.013, "yellow"), [moved(s * (cx - 0.008), mid + y, 1.95) @ (turned("Z", 0) if s > 0 else HALF_TURN) for s in (-1, 1) for y in (0.20, 1.14)])
    # Its ends: two windows over the bonnet's shoulders and one back window.
    arch = [(-cx + 0.05, foot), (cx - 0.05, foot)] + bow(cx - 0.05, eave, high - 0.04, 8)
    look = [rect(s * 0.72 - 0.42, 2.55, s * 0.72 + 0.42, head, 0.07, 3) for s in (-1, 1)]
    for where, facing, y in (("front", nose, ahead - 0.024), ("back", front, back + 0.024)):
        p.add(facing(panel(arch, 0.05, "paint", holes=look, backs=False, bevel=0.008)).at(0, y, 0))
        for k, o in enumerate(look):
            p.add(*[i.at(0, y, 0) for i in dirty_pane(o, facing=where)])
        s = 1 if where == "front" else -1
        many(p, [tube([(0, 0, 0.0), (0.1, 0.012, -0.42)], 0.006, "frame", sides=5), box(0.03, 0.03, 0.05, "frame", chamfer=0.005)], [moved(x, y + s * 0.035, head + 0.03) @ (turned("Z", 0) if s > 0 else HALF_TURN) for x in (-0.72, 0.72)])
    roof = bow(cx + 0.05, eave - 0.01, high - 0.012, 12)
    p.add(grid(lambda u, v: V(roof[int(round(u * 12))][0], back - 0.06 + v * (w + 0.12), roof[int(round(u * 12))][1] + 0.012), 12, 1, "roof", thick=0.04, flip=True, crease=60, weight=0.8))
    many(p, tube([(0, 0, 0), (0, 0.22, 0)], 0.045, "yellow", sides=10, taper=[0.45, 1.0], radius=0).turn("Z", 0), [(x, ahead - 0.02, high - 0.02) for x in (-0.35, -0.2)])
    # Steps up at the back corners and in front, sandboxes, tool lockers, the fuel tank between the wheels.
    step = [box(0.26, 0.44, 0.03, "chequer", chamfer=0.004).at(-0.13, 0, 0), box(0.26, 0.44, 0.03, "chequer", chamfer=0.004).at(-0.13, 0, 0.34), box(0.26, 0.02, 0.7, "frame").at(-0.13, 0.22, 0.33), box(0.26, 0.02, 0.7, "frame").at(-0.13, -0.22, 0.33)]
    step[1].master, step[3].master = step[0], step[2]
    many(p, step, [moved(s * 1.34, y, 0.36) @ (turned("Z", 0) if s > 0 else HALF_TURN) for s in (-1, 1) for y in (-2.03, 4.0)])
    many(p, box(0.3, 0.62, 0.42, "paint", chamfer=0.02), [(s * 1.14, y, foot + 0.21) for s in (-1, 1) for y in (2.6, 0.7)])
    # Six coupled wheels: discs with counterweights, a rod down each side on its pins.
    axles = (-2.6, 0.0, 2.6)
    many(p, rail_wheel(0.5, "frame"), [e @ moved(0.75, y, 0.75) for e in SIDES for y in axles])
    many(p, [cylinder(0.075, 0.16, 12, "steel", chamfer=0.01).turn("Y", 90).at(0.08, 0, -0.17), cylinder(0.12, 0.05, 14, "steel", chamfer=0.008).turn("Y", 90).at(0.12, 0, -0.17), cylinder(0.045, 0.04, 6, "zinc").turn("Y", 90).at(0.165, 0, -0.17)], [e @ moved(0.80, y, 0.75) for e in SIDES for y in axles])
    many(p, box(0.045, 5.2, 0.10, "extinguisher", chamfer=0.012), [e @ moved(0.92, 0, 0.58) for e in SIDES])
    many(p, tube([(-0.75, 0, 0), (0.75, 0, 0)], 0.075, "rust", sides=8, caps=False, weight=0.5), [(0, y, 0.75) for y in axles])
    many(p, side(panel([(-3.9, 0.52), (3.9, 0.52), (3.9, 0.9), (-3.9, 0.9)], 0.04, "rust", holes=[rect(y - 0.17, 0.54, y + 0.17, 0.88, 0.04, 1) for y in axles], weight=0.5)), [(s * 0.62, -0.05, 0) for s in (-1, 1)])
    p.add(box(1.1, 1.5, 0.45, "frame", chamfer=0.03, weight=0.5).at(0, 1.3, 0.62), box(1.1, 1.5, 0.45, "frame", chamfer=0.03, weight=0.5).at(0, -1.3, 0.62))
    rivets(p, [moved(s * 1.351, y, z) @ turned("Y", 90 * s) for s in (-1, 1) for y in [-4.1 + 0.45 * k for k in range(19)] for z in (0.86, 1.14)], r=0.013, mat="frame")
    return Model("shunter", [p], size=2048)


VIEWS = {n: {"near": ((5.6, 6.2, 2.3), (0.3, 0.6, 1.9), 48), "side": ((7.5, 0.5, 2.2), (0, 0, 1.9), 60), "end": ((-2.6, -8.5, 3.0), (0, -1.0, 2.0), 45), "gear": ((3.2, 3.8, 0.9), (0.6, 1.9, 0.9), 55)}
         for n in ("box_van", "open_wagon", "flat_wagon", "tank_wagon", "shunter")}
