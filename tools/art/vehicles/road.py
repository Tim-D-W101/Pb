"""The road vehicles standing about the sites (kit/props.jsonc: lorry_trailer, lorry_cab, ambulance_wreck, forklift, car_wreck),
each fitted to its colliders there. x right, y ahead (the game's -z), z up from the ground."""
import math

from fittings import arched, bar, dirty_pane, handle, lamp, lettered, many, road_wheel, underside, wheel_well, wing_mirror
from kit import HALF_TURN, MIRROR_X, Model, Part, V, arc, bolt, box, cylinder, front, grid, lathe, loft, moved, nose, panel, rect, rounded, side, tube, turned

STAY = turned("Z", 0)
SIDES = [STAY, HALF_TURN]
BOTH = [STAY, MIRROR_X]


def wrap(path, half, edge=0.05, back=0.045, mat="paint", rows=None, **k):
    """A skin across a vehicle: a path in (y, z) from low in front up and over, as wide as half each way, its two edges
    rolled in toward the middle of the path's curve (edge wide, back deep)."""
    n = len(path)
    normal = []
    for i in range(n):
        a, b = V(*path[max(i - 1, 0)]), V(*path[min(i + 1, n - 1)])
        d = (b - a).normalized()
        normal.append((d.y, -d.x))  # to the right of the way up and over: outward
    across = [(-half, 1.0), (-half + edge * 0.3, 0.45), (-half + edge, 0.0), (0.0, 0.0), (half - edge, 0.0), (half - edge * 0.3, 0.45), (half, 1.0)]

    def at(u, v):
        x, t = across[int(round(u * 6))]
        i = int(round(v * (n - 1)))
        return V(x, path[i][0] - normal[i][0] * back * t, path[i][1] - normal[i][1] * back * t)
    k.setdefault("crease", 50.0)
    return grid(at, 6, n - 1, mat, flip=True, **k)


def lorry_cab():
    """The front half of an articulated lorry: a flat-fronted cab over its engine, the bare frame behind with the turntable a
    trailer sits on, tanks, a stack, and the coiled air lines."""
    p = Part("lorry_cab")
    hx, back, ahead, low, top = 1.25, 0.9, 3.1, 0.9, 3.2
    sill, head = 2.02, 2.86
    # Its sides: door, window, the arch over the wheel; a seam of a gap round the door is painted.
    profile = [(ahead - 0.03, low), (ahead - 0.005, 1.35), (ahead - 0.02, 1.98), (ahead - 0.13, 2.92), (ahead - 0.2, 3.08), (ahead - 0.34, top - 0.02), (back + 0.2, top), (back + 0.05, top - 0.05), (back, top - 0.2), (back, low)]
    a0 = math.degrees(math.asin((low - 0.52) / 0.64))
    arch = [(2.0 + 0.64 * math.cos(math.radians(d)), 0.52 + 0.64 * math.sin(math.radians(d))) for d in [a0 + (180 - 2 * a0) * k / 12 for k in range(13)]]
    outline = [(back, low)] + arch[::-1] + [(y, z) for y, z in profile[:-1]]
    window = rounded([(1.62, sill), (2.90, sill), (2.80, head), (1.62, head)], [0.06, 0.05, 0.12, 0.06], 3)
    wall = side(panel(outline, 0.05, "paint", holes=[window], backs=False, bevel=0.012))
    many(p, wall, [m @ moved(hx - 0.027, 0, 0) for m in BOTH])
    lettered(p, 1.14, 0.36, hx + 0.002, 2.21, 1.62)
    many(p, dirty_pane(window), [m @ moved(hx - 0.022, 0, 0) for m in BOTH])
    many(p, box(0.022, 0.022, head - sill, "rubber").at(hx - 0.016, 2.56, (sill + head) / 2), BOTH)
    p.add(wrap(profile[:-1] + [(back + 0.0, 1.6), (back, low)], hx - 0.004, 0.05, 0.03))
    many(p, wheel_well(0.64, 0.42), [m @ moved(hx - 0.03, 2.0, 0.52) for m in BOTH])
    many(p, side(panel([(2.0 + 0.70 * math.cos(math.radians(d)), 0.52 + 0.70 * math.sin(math.radians(d))) for d in [a0 - 6 + (192 - 2 * a0) * k / 12 for k in range(13)]] + [(2.0 + 0.635 * math.cos(math.radians(d)), 0.52 + 0.635 * math.sin(math.radians(d))) for d in [a0 - 6 + (192 - 2 * a0) * k / 12 for k in range(12, -1, -1)]], 0.05, "frame", bevel=0.01)),
         [m @ moved(hx + 0.004, 0, 0) for m in BOTH])
    # The face: windscreen, the wipers, a grille of slats in a black panel, lamps in the bumper, a visor over the glass.
    screen = rounded([(-1.10, 2.05), (1.10, 2.05), (1.06, 2.86), (-1.06, 2.86)], 0.07, 3)
    pane = dirty_pane(screen, facing="front", proud=0.012)
    tilt = moved(0, ahead - 0.017, 1.98) @ turned("X", math.degrees(math.atan2(0.11, 0.94))) @ moved(0, 0, -1.98)
    p.add(*[i.put(tilt) for i in pane])
    many(p, [tube([(0, 0.02, 0), (0.05, 0.035, 0.08), (0.42, 0.03, 0.34)], 0.007, "frame", sides=5), box(0.52, 0.012, 0.022, "rubber").turn("Y", -38).at(0.32, 0.028, 0.30)], [tilt @ moved(x, 0.0, 2.03) for x in (-0.75, 0.05)])
    p.add(nose(panel(rounded([(-0.98, 1.12), (0.98, 1.12), (1.04, 1.92), (-1.04, 1.92)], 0.06, 3), 0.03, "frame", holes=[rect(-0.86, 1.20, 0.86, 1.70, 0.04, 2)], backs=False, bevel=0.01)).at(0, ahead + 0.004, 0))
    p.add(nose(panel(rect(-0.9, 1.16, 0.9, 1.74), 0.01, "grime", backs=False, weight=0.3)).at(0, ahead - 0.002, 0),
          box(2.36, 0.42, 0.46, "grime", weight=0.25).at(0, ahead - 0.24, 0.68), underside([(back, ahead - 0.03, hx - 0.03)], [(1.47, 2.53)], 0.80, low + 0.012))
    many(p, box(1.74, 0.045, 0.028, "frame", chamfer=0.007), [moved(0, ahead + 0.006, 1.235 + 0.062 * k) @ turned("X", -24) for k in range(8)])
    many(p, box(0.03, 0.05, 0.5, "frame", chamfer=0.006), [(x, ahead + 0.01, 1.45) for x in (-0.44, 0.0, 0.44)])
    many(p, box(0.32, 0.028, 0.032, "chrome", chamfer=0.006), [(0, ahead + 0.02, 1.81)])
    visor = grid(lambda u, v: V(-1.16 + 2.32 * u, ahead - 0.10 + 0.19 * v - 0.03 * abs(2 * u - 1) ** 3, 3.02 - 0.10 * v), 8, 2, "vinyl", thick=0.012, flip=True, crease=60)
    p.add(visor)
    many(p, box(0.02, 0.16, 0.02, "frame").at(0, ahead - 0.06, 2.97), [(x, 0, 0) for x in (-0.9, 0.9)])
    many(p, lamp(0.032, "amberlens", None, depth=0.02, segments=10), [moved(x, ahead - 0.27, 3.165) for x in (-0.95, -0.35, 0.35, 0.95)])
    # The bumper: a deep steel one with a step, its lamps set in it.
    face = [(-1.24, 0.42), (1.24, 0.42), (1.24, 0.88), (-1.24, 0.88)]
    p.add(nose(panel(rounded(face, 0.05, 2), 0.10, "paint2", holes=[rect(s * 0.86 - 0.21, 0.52, s * 0.86 + 0.21, 0.79, 0.05, 2) for s in (-1, 1)] + [rect(-0.36, 0.50, 0.36, 0.62, 0.02, 1)], own=True, bevel=0.012)).at(0, ahead + 0.03, 0))
    many(p, [box(0.42, 0.02, 0.27, "chrome", weight=0.6).at(0, -0.045, 0)] + [i.at(-0.10, 0.0, 0) for i in lamp(0.088, "lens", None, 0.05)] + [i.at(0.12, 0.0, 0.0) for i in lamp(0.055, "amberlens", None, 0.04, segments=12)], [moved(x, ahead + 0.055, 0.655) @ (STAY if x > 0 else turned("Y", 180)) for x in (-0.86, 0.86)])
    many(p, box(0.16, 0.36, 0.42, "paint2", chamfer=0.03).at(1.16, ahead - 0.16, 0.65), BOTH)
    p.add(box(0.7, 0.012, 0.13, "white", chamfer=0.002).at(0, ahead + 0.088, 0.75))
    # Steps, grab rails, handles, mirrors.
    many(p, [box(0.05, 0.42, 0.34, "paint2", chamfer=0.015).at(1.215, 1.18, 0.72), box(0.12, 0.34, 0.03, "chequer", chamfer=0.004).at(1.20, 1.18, 0.62)], BOTH)
    many(p, handle(0.8, 0.055, 0.012, "steel"), [m @ moved(hx - 0.004, 1.52, 1.9) for m in BOTH])
    many(p, [box(0.022, 0.16, 0.045, "paint2", chamfer=0.008), box(0.03, 0.11, 0.02, "chrome", chamfer=0.006).at(0.014, 0, 0.0)], [m @ moved(hx + 0.004, 1.76, 1.86) for m in BOTH])
    many(p, wing_mirror(0.2, 0.42, 0.24), [m @ moved(hx - 0.01, ahead - 0.17, 2.42) for m in BOTH])
    # Behind the cab: its rear window, the stack in its guard, the air lines coiled on their rail, a catwalk.
    rear = rect(-0.55, 2.15, 0.55, 2.75, 0.07, 3)
    p.add(*[i.at(0, back - 0.004, 0) for i in dirty_pane(rear, facing="back", proud=0.012)])
    p.add(lathe([(0.075, 1.0), (0.075, 3.25), (0.08, 3.26), (0.08, 3.42), (0.066, 3.42), (0.06, 3.3), (0, 3.3)], 14, "chrome", crease=35).at(0.98, back - 0.17, 0))
    p.add(cylinder(0.12, 0.85, 14, "blade", chamfer=0.03).at(0.98, back - 0.17, 1.5))
    guard = grid(lambda u, v: V(0.98 + 0.145 * math.cos(math.radians(200 + 220 * u)), back - 0.17 + 0.145 * math.sin(math.radians(200 + 220 * u)), 1.95 + 0.9 * v), 8, 1, "mesh", thick=0.006, flip=False)
    p.add(guard)
    p.add(tube([(-0.62, back - 0.02, 1.35), (-0.62, back - 0.12, 1.35), (-0.62, back - 0.12, 1.85), (0.5, back - 0.12, 1.85), (0.5, back - 0.02, 1.85)], 0.016, "steel", sides=6, radius=0.05, steps=2))
    def coil(x, r=0.055, turns=8):
        pts = [V(x + r * math.cos(math.tau * k / 9), back - 0.20 + r * math.sin(math.tau * k / 9), 1.80 - 0.07 * k / 9) for k in range(turns * 9 + 1)]
        end = pts[-1]
        return pts + [V(end.x, end.y - 0.1, end.z - 0.08), V(end.x * 0.5, end.y - 0.55, 1.14)]
    p.add(tube(coil(-0.32), 0.0085, "extinguisher", sides=4, caps=False, weight=0.6), tube(coil(-0.12), 0.0085, "yellow", sides=4, caps=False, weight=0.6), tube(coil(0.08), 0.0085, "hose", sides=4, caps=False, weight=0.6))
    # The frame: two channels, cross members, the turntable with its slot, a chequered walk.
    many(p, bar([(0.42, 0.70), (0.50, 0.70), (0.50, 1.0), (0.42, 1.0), (0.42, 0.985), (0.484, 0.985), (0.484, 0.715), (0.42, 0.715)], 4.6, "rust", weight=0.9), [moved(0, -0.8, 0), moved(0, -0.8, 0) @ HALF_TURN])
    many(p, box(0.9, 0.09, 0.2, "rust", weight=0.6), [(0, y, 0.85) for y in (-3.05, -2.2, -1.4, -0.4, 0.5)])
    p.add(box(1.0, 1.0, 0.03, "chequer", chamfer=0.004).at(0, 0.25, 1.015))
    slot = [(-0.80, -0.62), (-0.44, -0.70), (-0.07, 0.02)] + [(-0.055, 0.10), (0.055, 0.10), (0.07, 0.02), (0.44, -0.70), (0.80, -0.62), (0.80, 0.42), (0.55, 0.70), (-0.55, 0.70), (-0.80, 0.42)]
    p.add(panel(slot, 0.05, "steel", own=True, bevel=0.012).at(0, -1.6, 1.175))
    many(p, side(panel([(-0.30, 1.0), (0.30, 1.0), (0.12, 1.15), (-0.12, 1.15)], 0.06, "rust")), [(x, -1.6, 0) for x in (-0.62, 0.62)])
    p.add(box(1.5, 0.12, 0.05, "rust").at(0, -1.6, 1.02))
    p.add(box(0.18, 0.09, 0.05, "disc", chamfer=0.01).at(0, -1.46, 1.168))
    # Tanks: diesel one side, air bottles and batteries the other.
    p.add(box(0.52, 1.15, 0.52, "sheet", chamfer=0.09, segments=3).at(0.86, 0.12, 0.66))
    many(p, box(0.54, 0.05, 0.54, "steel", chamfer=0.09, segments=3), [(0.86, y, 0.66) for y in (-0.22, 0.44)])
    p.add(cylinder(0.055, 0.04, 10, "chrome", chamfer=0.008).at(0.86, 0.56, 0.93))
    many(p, cylinder(0.15, 0.72, 14, "paint2", chamfer=0.04).turn("X", 90), [(-0.86, 0.16, z) for z in (0.55, 0.88)])
    p.add(box(0.46, 0.42, 0.40, "plastic", chamfer=0.02).at(-0.84, 0.76, 0.68))
    # Wheels, mudguards with flaps, tail lamps on their bar.
    many(p, road_wheel(0.52, 0.30, 0.29, nuts=10, deep=0.02, hub=0.10), [m @ moved(1.05, 2.0, 0.52) for m in SIDES[:1]] + [HALF_TURN @ moved(1.05, -2.0, 0.52)])
    many(p, road_wheel(0.52, 0.55, 0.29, nuts=10, deep=0.15, hub=0.11, twin=True), [moved(0.95, -2.2, 0.52), HALF_TURN @ moved(0.95, 2.2, 0.52)])
    p.add(tube([(-0.95, -2.2, 0.52), (0.95, -2.2, 0.52)], 0.08, "rust", caps=False, weight=0.5), lathe([(0.10, -0.2), (0.21, -0.1), (0.21, 0.1), (0.10, 0.2)], 12, "rust", weight=0.6).turn("X", 90).at(0, -2.2, 0.52))
    p.add(tube([(-1.0, 2.0, 0.50), (1.0, 2.0, 0.50)], 0.05, "rust", caps=False, weight=0.4), box(0.8, 1.3, 0.55, "rust", chamfer=0.05, weight=0.35).at(0, 2.1, 0.95))
    guards = grid(lambda u, v: V(0.66 + 0.60 * v, -2.2 + 0.63 * math.cos(math.radians(18 + 144 * u)), 0.50 + 0.63 * math.sin(math.radians(18 + 144 * u))), 10, 1, "plastic", thick=0.012, flip=False, crease=50)
    many(p, guards, BOTH)
    many(p, box(0.56, 0.012, 0.42, "rubber").at(0.96, -2.83, 0.50), BOTH)
    many(p, tube([(0.5, -2.2, 0.95), (0.7, -2.2, 1.12)], 0.02, "rust", sides=5), BOTH)
    p.add(box(2.1, 0.06, 0.14, "paint2", chamfer=0.01).at(0, -3.13, 0.78))
    many(p, [box(0.36, 0.04, 0.12, "redlens", chamfer=0.012), box(0.12, 0.045, 0.122, "amberlens", chamfer=0.012).at(0.13, 0, 0)], [moved(s * 0.82, -3.17, 0.78) for s in (-1, 1)])
    p.add(box(0.5, 0.012, 0.12, "yellow", chamfer=0.002).at(0, -3.165, 0.78))
    return Model("lorry_cab", [p], size=2048)


def lorry_trailer():
    """A refrigerated trailer standing on its legs, open at both ends so you can run through it: white insulated sides, its
    rear doors swung right round, a planked floor, kicking plates and load rails inside, a ramp at the front."""
    p = Part("lorry_trailer")
    hx, hy, floor, under, top = 1.275, 6.8, 1.2, 1.0, 4.1
    # Outside: a whole side in one piece (its lettering's painted across it), a joint strip each bay, rails top and bottom.
    skin = side(panel(rect(-hy + 0.05, floor + 0.05, hy - 0.05, top - 0.1), 0.02, "skin", backs=False, weight=1.0))
    many(p, skin, [e @ moved(hx - 0.012, 0, 0) for e in SIDES])
    bay = 1.36
    many(p, box(0.012, 0.06, top - floor - 0.2, "skin", chamfer=0.004, drop=("-x",), weight=0.7), [e @ moved(hx + 0.003, -hy + bay * k, (floor + top) / 2) for e in SIDES for k in range(1, 10)])
    for z, h in ((floor - 0.07, 0.25), (top - 0.06, 0.13)):
        many(p, box(0.05, 2 * hy / 5, h, "sheet", chamfer=0.01, drop=("-x",), weight=0.9), [e @ moved(hx - 0.005, -hy + 2 * hy / 5 * (k + 0.5), z) for e in SIDES for k in range(5)])
    # Inside: a bay of wall with its kicking plate, two load rails and a joint; ten of them down each side.
    wall = [side(panel(rect(-bay / 2, floor, bay / 2, 4.0), 0.02, "skin", backs=False, weight=1.25)).put(HALF_TURN), box(0.014, bay, 0.42, "sheet", weight=1.1, drop=("+x",)).at(-0.004, 0, floor + 0.21)]
    for z in (floor + 1.05, floor + 1.95):
        wall.append(box(0.026, bay, 0.07, "steel", chamfer=0.006, drop=("+x",)).at(-0.012, 0, z))
    wall[-1].master = wall[-2]
    many(p, wall, [e @ moved(hx - 0.065, -hy + bay * (k + 0.5), 0) for e in SIDES for k in range(10)])
    many(p, box(0.022, 0.05, 2.36, "sheet", chamfer=0.004, drop=("+x",)), [e @ moved(hx - 0.073, -hy + bay * k, floor + 1.62) for e in SIDES for k in range(1, 10)])
    # The roof: skin over, bows and lights under.
    many(p, box(2 * hx - 0.02, bay * 2, 0.02, "skin", weight=0.55, drop=("-z",)), [(0, -hy + bay * (2 * k + 1), top - 0.012) for k in range(5)])
    ceiling = panel(rect(-hx + 0.05, -bay, hx - 0.05, bay), 0.01, "skin", backs=False, weight=0.6).turn("Y", 180)
    many(p, ceiling, [(0, -hy + bay * (2 * k + 1), 3.995) for k in range(5)])
    many(p, box(2 * hx - 0.14, 0.05, 0.03, "sheet", chamfer=0.006, drop=("+z",), weight=0.7), [(0, -hy + bay * k, 3.985) for k in range(1, 10)])
    many(p, box(0.12, 0.62, 0.045, "white", chamfer=0.012, weight=0.9), [(0, y, 3.965) for y in (-4.08, 0.0, 4.08)])
    # The floor: boards, and the steel pan beneath with its cross members.
    many(p, panel(rect(-hx + 0.05, -bay, hx - 0.05, bay), 0.02, "wood", backs=False, weight=1.0), [(0, -hy + bay * (2 * k + 1), floor - 0.01) for k in range(5)])
    many(p, panel(rect(-hx + 0.03, -bay, hx - 0.03, bay), 0.01, "rust", backs=False, weight=0.35).turn("Y", 180), [(0, -hy + bay * (2 * k + 1), under + 0.05) for k in range(5)])
    many(p, box(2 * hx - 0.1, 0.07, 0.10, "rust", drop=("+z",), weight=0.5), [(0, -hy + 0.4 + 0.8 * k, under + 0.0) for k in range(17)])
    # A frame round each doorway, with its hinge posts, sill and header; reflectors and lamps in the back one.
    ends = [e @ moved(0, hy - 0.06, 0) for e in SIDES]
    many(p, [box(0.11, 0.12, top - floor + 0.1, "sheet", chamfer=0.012).at(x, 0, (top + floor) / 2 - 0.05) for x in (hx - 0.055,)], ends + [e @ MIRROR_X for e in ends])
    many(p, [box(2 * hx, 0.121, 0.36, "sheet", chamfer=0.012).at(0, 0, top - 0.18), box(2 * hx, 0.121, 0.24, "sheet", chamfer=0.012).at(0, 0, floor - 0.11)], ends)
    many(p, lamp(0.035, "redlens", None, 0.02, segments=10), [moved(x, hy, top - 0.12) for x in (-1.1, -0.2, 0.0, 0.2, 1.1)])
    # The doors, folded back on the sides at the rear: skinned, sealed round, two lock bars each on brackets, four hinges.
    y0, w, z0, z1 = 6.15, 1.25, 1.3, 3.9
    leaf = [side(panel(rect(-w / 2, z0, w / 2, z1, 0.03, 2), 0.05, "skin", own=True, weight=1.0)),
            side(panel(rect(-w / 2 - 0.004, z0 - 0.004, w / 2 + 0.004, z1 + 0.004, 0.03, 2), 0.022, "rubber", holes=[rect(-w / 2 + 0.05, z0 + 0.05, w / 2 - 0.05, z1 - 0.05, 0.02, 2)], backs=False)).at(0.022, 0, 0)]
    for y in (-0.24, 0.24):
        rod = tube([(0.062, y, z0 + 0.04), (0.062, y, z1 - 0.04)], 0.015, "zinc", sides=7)
        grips = [box(0.05, 0.07, 0.06, "zinc", chamfer=0.006).at(0.045, y, z) for z in (1.42, 2.1, 3.1, 3.78)]
        arm = [box(0.014, 0.42, 0.035, "zinc", chamfer=0.005).at(0.085, y - 0.17, 2.02), box(0.03, 0.09, 0.11, "zinc", chamfer=0.006).at(0.05, y - 0.32, 2.02)]
        group = [rod] + grips + arm
        for g in grips[1:]:
            g.master = grips[0]
        if y > 0:
            for i, j in zip(group, earlier):
                i.master = j.master or j
        earlier = group
        leaf += group
    leaf += [box(0.045, 0.16, 0.075, "steel", chamfer=0.008).at(0.032, w / 2 - 0.03, z) for z in (1.55, 2.25, 2.95, 3.65)]
    for i in leaf[-3:]:
        i.master = leaf[-4]
    many(p, leaf, [m @ moved(1.3, y0, 0) for m in BOTH])
    # Below: the main beams, side guards, a locker, the wheels with their guards, the legs.
    many(p, bar([(-0.07, 0.55), (0.07, 0.55), (0.07, 0.57), (0.012, 0.58), (0.012, 0.93), (0.07, 0.94), (0.07, 0.955), (-0.07, 0.955), (-0.07, 0.94), (-0.012, 0.93), (-0.012, 0.58), (-0.07, 0.57)], 13.0, "rust", weight=0.45), [(x, 0, 0) for x in (-0.5, 0.5)])
    many(p, box(0.03, 5.6, 0.10, "sheet", chamfer=0.01, weight=0.8), [m @ moved(1.20, -0.5, z) for m in BOTH for z in (0.55, 0.80)])
    many(p, box(0.04, 0.06, 0.52, "rust"), [m @ moved(1.17, y, 0.74) for m in BOTH for y in (-3.0, -0.5, 2.0)])
    many(p, [side(panel(rect(-0.55, 0.42, 0.55, 0.94, 0.03, 2), 0.42, "paint2", own=True, weight=0.8)).at(0.96, 0, 0), box(0.02, 0.12, 0.05, "zinc", chamfer=0.006).at(1.175, 0, 0.84)], [(0, -5.6, 0)])
    axles = (3.6, 4.9)
    many(p, road_wheel(0.5, 0.55, 0.28, nuts=10, deep=0.15, hub=0.11, twin=True), [moved(0.95, y, 0.5) for y in axles] + [moved(-0.95, y, 0.5) @ HALF_TURN for y in axles])
    many(p, tube([(-0.95, 0, 0.5), (0.95, 0, 0.5)], 0.075, "rust", caps=False, weight=0.45), [(0, y, 0) for y in axles])
    many(p, cylinder(0.10, 0.22, 12, "rubber", chamfer=0.02), [(s * 0.5, y - 0.38, 0.62) for s in (-1, 1) for y in axles])
    guard = grid(lambda u, v: V(0.66 + 0.60 * v, 0.60 * math.cos(math.radians(12 + 156 * u)), 0.42 + 0.60 * math.sin(math.radians(12 + 156 * u))), 10, 1, "plastic", thick=0.012, crease=50, weight=0.7)
    many(p, guard, [m @ moved(0, y, 0) for m in BOTH for y in axles])
    many(p, box(0.58, 0.012, 0.44, "rubber", weight=0.8), [(s * 0.96, 5.62, 0.44) for s in (-1, 1)])
    leg = [box(0.14, 0.14, 0.78, "paint2", chamfer=0.01).at(0, 0, 0.62), box(0.10, 0.10, 0.5, "steel", chamfer=0.006).at(0, 0, 0.27), box(0.30, 0.30, 0.035, "steel", chamfer=0.008).at(0, 0, 0.018), side(panel([(-0.16, 0.04), (0.16, 0.04), (0.05, 0.16), (-0.05, 0.16)], 0.02, "steel"))]
    many(p, leg, [(x, -4.2, 0) for x in (-0.85, 0.85)])
    p.add(tube([(-0.85, -4.2, 0.72), (0.85, -4.2, 0.72)], 0.022, "steel", sides=6), tube([(0.92, -4.2, 0.72), (1.12, -4.2, 0.72), (1.12, -4.2, 0.50), (1.24, -4.2, 0.50)], 0.013, "steel", sides=6, radius=0.03, steps=2))
    many(p, tube([(0.0, 0.0, 0.0), (0.0, 0.62, 0.36)], 0.02, "rust", sides=5), [(x, -4.14, 0.52) for x in (-0.85, 0.85)])
    # The bumper bar, lamp clusters, number plate; marker lamps and tape down the sides.
    p.add(box(2.4, 0.10, 0.12, "paint2", chamfer=0.012).at(0, 6.62, 0.52))
    many(p, box(0.08, 0.08, 0.44, "rust"), [(x, 6.6, 0.76) for x in (-0.5, 0.5)])
    many(p, [box(0.52, 0.05, 0.15, "redlens", chamfer=0.014), box(0.14, 0.056, 0.152, "amberlens", chamfer=0.014).at(0.12, 0, 0), box(0.10, 0.056, 0.152, "lens", chamfer=0.014).at(-0.12, 0, 0)], [moved(s * 0.92, 6.77, 0.92) for s in (-1, 1)])
    p.add(box(0.52, 0.014, 0.12, "yellow", chamfer=0.002).at(0, 6.785, 0.92))
    many(p, lamp(0.03, "amberlens", None, 0.02, segments=8), [e @ moved(hx + 0.022, y, floor - 0.02) @ turned("Z", -90) for e in SIDES for y in (-5.4, -2.7, 0.0, 2.7, 5.4)])
    # The ramp: a steel plate with treads across it and a kerb along each edge.
    tilt = moved(0, -8.0, 0.56) @ turned("X", 26.57)
    p.add(box(1.4, 2.683, 0.06, "chequer", chamfer=0.006).put(tilt))
    many(p, box(1.3, 0.035, 0.022, "steel", chamfer=0.004), [tilt @ moved(0, -1.2 + 0.3 * k, 0.041) for k in range(9)])
    many(p, box(0.05, 2.683, 0.12, "yellow", chamfer=0.008), [tilt @ moved(x, 0, 0.02) for x in (-0.70, 0.70)])
    return Model("lorry_trailer", [p], size=2048)


def ambulance_wreck():
    """An old ambulance left to rot: a flat-nosed van with a taller body behind, its windows painted half out, lamps on top."""
    p = Part("ambulance_wreck")
    hx, y0, y1, top = 1.1, -2.6, 1.0, 2.65
    wheel = 0.38
    waist = 1.42
    # The body: a lower side with the arch cut in it, and above the waist rail a skin rolled over the roof.
    lower = side(panel(arched(y0 + 0.02, y1, 0.42, waist, [(-1.7, wheel, 0.47)]), 0.04, "paint", backs=False, bevel=0.008))
    many(p, lower, [moved(hx - 0.022, 0, 0), moved(-hx + 0.022, 0, 0) @ MIRROR_X])
    lettered(p, 0.94, 0.10, hx + 0.002, -0.75, 0.90)
    shoulder = [(hx, waist), (hx - 0.012, top - 0.24)] + arc(hx - 0.21, top - 0.20, 0.20, 0, 90, 5)[1:]
    whole = shoulder + [(-x, z) for x, z in reversed(shoulder)]
    def shrunk(by, y):
        return [V(x - math.copysign(by, x) if abs(x) > 0.5 else x, y, z - (by if z > waist + 0.1 else 0)) for x, z in whole]
    p.add(loft([shrunk(0.07, y0), shrunk(0.02, y0 + 0.025), shrunk(0.0, y0 + 0.08), shrunk(0.0, y1 - 0.08), shrunk(0.02, y1 - 0.02), shrunk(0.07, y1)], "paint", closed=False, caps=False, flip=True, crease=45, bevel=0.01))
    many(p, box(0.022, y1 - y0 - 0.1, 0.05, "frame", chamfer=0.008, drop=("-x",)), [m @ moved(hx + 0.004, (y0 + y1) / 2, waist) for m in BOTH])
    many(p, wheel_well(0.47, 0.34), [m @ moved(hx - 0.03, -1.7, wheel) for m in BOTH])
    # The front bulkhead over the cab, and the back with its two doors.
    face = [(-hx + 0.03, 0.44), (hx - 0.03, 0.44), (hx - 0.03, waist), (hx - 0.06, waist), (hx - 0.06, top - 0.26)] + arc(hx - 0.25, top - 0.26, 0.19, 0, 90, 4)[1:] + arc(-hx + 0.25, top - 0.26, 0.19, 90, 180, 4)[0:-1] + [(-hx + 0.06, top - 0.26), (-hx + 0.06, waist), (-hx + 0.03, waist)]
    p.add(nose(panel(face, 0.02, "paint", backs=False)).at(0, y1 - 0.012, 0))
    tail = [(-hx + 0.012, 0.42), (hx - 0.012, 0.42), (hx - 0.012, waist), (hx - 0.05, waist), (hx - 0.05, top - 0.26)] + arc(hx - 0.25, top - 0.26, 0.20, 0, 90, 4)[1:] + arc(-hx + 0.25, top - 0.26, 0.20, 90, 180, 4)[0:-1] + [(-hx + 0.05, top - 0.26), (-hx + 0.05, waist), (-hx + 0.012, waist)]
    p.add(front(panel(tail, 0.03, "paint", backs=False)).at(0, y0 + 0.02, 0))
    for s in (-1, 1):
        door = rect(s * 0.47 - 0.42, 0.66, s * 0.47 + 0.42, 2.44, 0.06, 2)
        p.add(front(panel(door, 0.03, "paint", backs=False, bevel=0.01)).at(0, y0 + 0.004, 0))
        p.add(*[i.at(0, y0 - 0.012, 0) for i in dirty_pane(rect(s * 0.47 - 0.31, 1.52, s * 0.47 + 0.31, 2.28, 0.06, 3), facing="back", proud=0.01)])
    many(p, cylinder(0.018, 0.12, 7, "steel"), [(s * 0.905, y0 - 0.012, z) for s in (-1, 1) for z in (0.86, 1.4, 2.2)])
    p.add(box(0.03, 0.03, 0.22, "chrome", chamfer=0.008).at(0.09, y0 - 0.03, 1.32), tube([(-0.02, y0 - 0.005, 2.42), (-0.02, y0 - 0.03, 2.40), (-0.02, y0 - 0.03, 0.72)], 0.010, "steel", sides=6))
    many(p, [box(0.13, 0.03, 0.40, "redlens", chamfer=0.012), box(0.132, 0.034, 0.12, "amberlens", chamfer=0.012).at(0, 0, 0.10), box(0.132, 0.034, 0.08, "lens", chamfer=0.012).at(0, 0, -0.14)], [(s * 0.975, y0 - 0.004, 0.98) for s in (-1, 1)])
    p.add(box(2.05, 0.20, 0.13, "frame", chamfer=0.02).at(0, y0 - 0.06, 0.52), box(1.0, 0.18, 0.02, "chequer").at(0, y0 - 0.06, 0.59))
    p.add(box(0.5, 0.012, 0.11, "yellow", chamfer=0.002).at(0, y0 - 0.168, 0.52))
    # Windows in the body's sides, a sliding door's rail, vents, a locker lid; the filler.
    pane = rect(-1.50, 1.62, -0.36, 2.28, 0.09, 3)
    many(p, dirty_pane(pane, proud=0.010), [m @ moved(hx + 0.0, 0, 0) for m in BOTH])
    many(p, box(0.012, 1.10, 0.012, "frame"), [m @ moved(hx + 0.006, -0.93, 2.02) for m in BOTH])
    p.add(box(0.03, 1.9, 0.04, "frame", chamfer=0.008).at(hx + 0.006, -1.4, 1.52))
    many(p, [box(0.024, 0.18, 0.05, "frame", chamfer=0.008), box(0.03, 0.12, 0.02, "chrome", chamfer=0.006).at(0.014, 0, 0)], [moved(hx + 0.004, 0.62, 1.30), moved(-hx - 0.004, 0.62, 1.30) @ HALF_TURN])
    many(p, box(0.012, 0.16, 0.16, "paint2", chamfer=0.01), [(-hx - 0.002, -2.25, 1.16)])
    # Up top: a bar of blue lamps with one gone, a vent, an aerial, the light over the back doors.
    p.add(box(1.5, 0.26, 0.05, "frame", chamfer=0.012).at(0, 0.62, top + 0.02))
    dome = lathe([(0.115, 0), (0.115, 0.03), (0.105, 0.11), (0.07, 0.15), (0, 0.16)], 14, "bluelens", crease=50)
    many(p, dome, [(0.52, 0.62, top + 0.045)])
    p.add(lathe([(0.115, 0), (0.115, 0.03), (0.09, 0.035), (0.03, 0.035), (0.03, 0.09), (0, 0.10)], 12, "steel", crease=30).at(-0.52, 0.62, top + 0.045))
    p.add(box(0.5, 0.2, 0.11, "white", chamfer=0.02).at(0, 0.62, top + 0.10))
    p.add(cylinder(0.17, 0.07, 14, "white", chamfer=0.02).at(0, -1.0, top + 0.03))
    p.add(tube([(0.72, -0.2, top), (0.72, -0.24, top + 0.55)], 0.005, "frame", sides=4))
    many(p, lamp(0.06, "bluelens", "frame", 0.05, segments=12), [moved(s * 0.82, y0 - 0.0, 2.50) @ HALF_TURN for s in (-1, 1)])
    # The cab: sides with a door and window, a face wrapped round, lamps, a grille, a bumper hanging on.
    cx, ya, ctop = 1.05, 2.8, 2.05
    screen0, screen1 = (ya - 0.005, 1.30), (ya - 0.16, 1.98)
    path = [(ya - 0.02, 0.55), (ya, 0.70), (ya, 1.18), screen0, screen1, (ya - 0.23, 2.03), (ya - 0.40, ctop), (y1 - 0.02, ctop)]
    p.add(wrap(path, cx - 0.004, 0.06, 0.035))
    outline = [(y1, 0.45)] + [(2.0 + 0.46 * math.cos(math.radians(d)), wheel + 0.46 * math.sin(math.radians(d))) for d in [171 - 162 * k / 12 for k in range(13)]] + [(ya - 0.04, 0.45)] + [(a - (0.03 if a > 2.6 else 0), b - (0.03 if b > 2.0 else 0)) for a, b in path[1:-1]] + [(y1, ctop - 0.03)]
    window = rounded([(1.30, 1.36), (2.62, 1.36), (2.50, 1.90), (1.30, 1.90)], [0.05, 0.05, 0.1, 0.05], 3)
    many(p, side(panel(outline, 0.04, "paint", holes=[window], backs=False, bevel=0.012)), [moved(cx - 0.022, 0, 0), moved(-cx + 0.022, 0, 0) @ MIRROR_X])
    many(p, dirty_pane(window), [m @ moved(cx - 0.018, 0, 0) for m in BOTH])
    many(p, box(0.022, 0.02, 0.54, "rubber").at(cx - 0.012, 2.28, 1.63), BOTH)
    many(p, wheel_well(0.46, 0.34), [m @ moved(cx - 0.03, 2.0, wheel) for m in BOTH])
    screen = rounded([(-0.94, 0.03), (0.94, 0.03), (0.90, 0.66), (-0.90, 0.66)], 0.07, 3)
    slope = moved(0, ya - 0.002, 1.30) @ turned("X", math.degrees(math.atan2(0.155, 0.68)))
    p.add(*[i.put(slope) for i in dirty_pane(screen, facing="front", proud=0.012)])
    many(p, [tube([(0, 0.02, 0), (0.05, 0.03, 0.05), (0.34, 0.025, 0.16)], 0.006, "frame", sides=5), box(0.46, 0.012, 0.018, "rubber").turn("Y", -20).at(0.28, 0.024, 0.13)], [slope @ moved(x, 0.0, 0.02) for x in (-0.62, 0.05)])
    p.add(nose(panel(rect(-0.92, 0.74, 0.92, 1.10, 0.05, 2), 0.03, "frame", backs=False, bevel=0.01, holes=[rect(-0.5, 0.80, 0.5, 1.04, 0.02, 1)])).at(0, ya + 0.004, 0))
    p.add(nose(panel(rect(-0.52, 0.78, 0.52, 1.06), 0.01, "grime", backs=False, weight=0.3)).at(0, ya - 0.001, 0))
    many(p, box(1.0, 0.03, 0.018, "frame", chamfer=0.005), [(0, ya + 0.010, 0.822 + 0.049 * k) for k in range(5)])
    many(p, lamp(0.105, "lens", None, 0.05), [(x, ya + 0.022, 0.92) for x in (-0.71, 0.71)])
    many(p, box(0.07, 0.028, 0.15, "amberlens", chamfer=0.012), [(x, ya + 0.014, 0.92) for x in (-0.875, 0.875)])
    p.add(box(2.0, 0.14, 0.15, "frame", chamfer=0.025).put(moved(0, ya + 0.05, 0.545) @ turned("Y", 2.0)))
    p.add(box(0.5, 0.012, 0.11, "white", chamfer=0.002).put(moved(0.0, ya + 0.127, 0.55) @ turned("Y", 2.0)))
    many(p, [box(0.022, 0.14, 0.04, "frame", chamfer=0.008), box(0.03, 0.1, 0.018, "chrome", chamfer=0.006).at(0.012, 0, 0)], [m @ moved(cx + 0.004, 1.34, 1.22) for m in BOTH])
    many(p, wing_mirror(0.15, 0.22, 0.17), [m @ moved(cx - 0.01, 2.50, 1.52) for m in BOTH])
    p.add(box(1.5, 0.26, 0.05, "frame", chamfer=0.012).at(0, 1.9, ctop + 0.02))
    # Underneath: a floor pan, axles, the exhaust hanging; its wheels.
    p.add(box(1.4, 5.2, 0.10, "rust", weight=0.35).at(0, 0.05, 0.42), underside([(y0 + 0.02, y1, hx - 0.04), (y1, ya - 0.04, cx - 0.04)], [(-2.17, -1.23), (1.54, 2.46)], 0.74, 0.46))
    many(p, tube([(-0.9, 0, 0), (0.9, 0, 0)], 0.045, "rust", caps=False, weight=0.45), [(0, y, wheel) for y in (2.0, -1.7)])
    p.add(tube([(0.4, 1.2, 0.34), (0.4, -0.6, 0.30), (0.5, -1.0, 0.20), (0.55, -2.5, 0.12)], 0.028, "rust", sides=7, radius=0.1, steps=2, weight=0.7), cylinder(0.08, 0.6, 10, "rust", chamfer=0.02).turn("X", 90).at(0.4, 0.2, 0.32))
    many(p, road_wheel(wheel, 0.23, 0.205, nuts=5, deep=0.035, hub=0.06), [moved(0.95, 2.0, wheel), moved(0.95, -1.7, wheel), moved(-0.95, 2.0, wheel) @ HALF_TURN, moved(-0.95, -1.7, wheel) @ HALF_TURN])
    return Model("ambulance_wreck", [p], size=2048)


def forklift():
    """A counterbalance forklift, its mast and forks ahead: a cast weight behind, screens to chest height round the driver's
    place, a guard overhead."""
    p = Part("forklift")
    hx, back, ahead = 0.6, -1.4, 0.8
    # The chassis sides, with the drive wheels' arches; a floor; the cowl in front with its dash.
    lower = side(panel(arched(-0.75, ahead, 0.24, 0.78, [(0.40, 0.34, 0.365)]), 0.05, "paint", backs=False, bevel=0.012))
    many(p, lower, [moved(hx - 0.027, 0, 0), moved(-hx + 0.027, 0, 0) @ MIRROR_X])
    lettered(p, 0.56, 0.12, hx + 0.002, -0.39, 0.52)
    many(p, wheel_well(0.365, 0.26), [m @ moved(hx - 0.03, 0.40, 0.34) for m in BOTH])
    p.add(box(1.14, 1.30, 0.04, "chequer", chamfer=0.004).at(0, -0.12, 0.775), box(0.60, 1.5, 0.3, "frame", weight=0.5).at(0, 0.0, 0.42), underside([(-0.75, 0.78, 0.57)], [(0.0, 0.77)], 0.32, 0.26))
    p.add(loft([[V(x, y, z) for y, z in [(ahead, 0.75), (ahead, 0.80), (ahead - 0.02, 1.02), (ahead - 0.08, 1.10), (ahead - 0.24, 1.12), (ahead - 0.30, 1.04), (ahead - 0.30, 0.75)]] for x in (-hx + 0.004, hx - 0.004)], "paint", crease=30, bevel=0.012), nose(panel(rect(-hx + 0.006, 0.24, hx - 0.006, 0.79), 0.02, "paint", backs=False, bevel=0.008)).at(0, ahead - 0.012, 0))
    # The weight: a big casting, rounded behind, with vents and the tow pin.
    ring = [(0.60, -0.74), (0.60, -1.12)] + arc(0.34, -1.13, 0.26, 0, -90, 5)[1:] + [(-x, y) for x, y in reversed([(0.60, -0.74), (0.60, -1.12)] + arc(0.34, -1.13, 0.26, 0, -90, 5)[1:])]
    def section(z, by=0.0, lift=0.0):
        return [V(x - math.copysign(by, x), y + (by if y < -1.0 else 0), z) for x, y in reversed(ring)]
    p.add(loft([section(0.20, 0.05), section(0.24, 0.0), section(0.98, 0.0), section(1.08, 0.03), section(1.13, 0.09)], "paint", crease=40, bevel=0.015))
    many(p, box(0.55, 0.03, 0.035, "grime", weight=0.6), [(0, back + 0.006, 0.62 + 0.07 * k) for k in range(4)])
    p.add(cylinder(0.035, 0.16, 8, "steel", chamfer=0.008).at(0, back + 0.0, 0.42), box(0.16, 0.06, 0.03, "steel", chamfer=0.008).at(0, back - 0.01, 0.46), box(0.16, 0.06, 0.03, "steel", chamfer=0.008).at(0, back - 0.01, 0.36))
    p.add(box(0.36, 0.03, 0.10, "yellow", chamfer=0.003).at(0, back + 0.02, 0.88))
    # The engine cover with the seat on it.
    p.add(box(0.84, 0.86, 0.36, "paint2", chamfer=0.04, segments=2, drop=("-z",)).at(0, -0.42, 0.97))
    p.add(box(0.46, 0.44, 0.12, "vinyl", chamfer=0.045, segments=3).at(0, -0.34, 1.20), box(0.46, 0.11, 0.42, "vinyl", chamfer=0.045, segments=3).put(moved(0, -0.60, 1.42) @ turned("X", 10)))
    # Wheel, levers, gauges.
    column = moved(0, 0.36, 1.26) @ turned("X", 35)
    rim = [tube([V(0.15 * math.cos(math.tau * k / 16), 0.15 * math.sin(math.tau * k / 16), 0) for k in range(16)], 0.012, "rubber", sides=6, closed=True), cylinder(0.035, 0.03, 10, "plastic"), box(0.28, 0.026, 0.01, "frame"), tube([(0, 0, 0), (0, 0, -0.32)], 0.025, "frame", sides=7), cylinder(0.018, 0.05, 8, "plastic", chamfer=0.006).at(0.11, 0.09, 0.03)]
    p.add(*[i.put(column) for i in rim])
    many(p, [tube([(0, 0, 0), (0, -0.05, 0.2)], 0.007, "steel", sides=5), lathe([(0.0, -0.022), (0.018, -0.01), (0.018, 0.01), (0, 0.022)], 8, "extinguisher", crease=80).at(0, -0.05, 0.215)], [(0.22 + 0.06 * k, 0.55, 1.10) for k in range(3)])
    # Screens to the shoulder all round, in frames between the guard's legs: what stops paint there.
    z0, z1 = 0.80, 1.60
    pane = rect(-0.93, 1.02, 0.55, z1 - 0.03, 0.04, 2)
    many(p, side(panel(rect(-0.98, z0, 0.60, z1, 0.02, 1), 0.03, "frame", holes=[pane], backs=True, bevel=0.006)), [m @ moved(0.565, 0, 0) for m in BOTH])
    both_faces = side(panel(pane, 0.006, "glass"))
    many(p, both_faces, [m @ moved(0.565, 0, 0) for m in BOTH])
    many(p, [box(0.02, 0.05, 0.1, "steel", chamfer=0.004), box(0.03, 0.10, 0.025, "steel", chamfer=0.006).at(0.014, 0.03, 0)], [m @ moved(0.588, -0.86, 1.0) for m in BOTH])
    wide = rect(-0.51, 1.12, 0.51, z1 - 0.03, 0.04, 2)
    for y in (0.62, -1.0):
        p.add(front(panel(rect(-0.56, 1.08, 0.56, z1, 0.02, 1), 0.03, "frame", holes=[wide], bevel=0.006)).at(0, y, 0), front(panel(wide, 0.006, "glass")).at(0, y, 0))
    # The guard: four posts, a frame and bars across, a beacon and lamps.
    many(p, tube([(0.555, 0.62, 0.8), (0.555, 0.60, 1.62), (0.50, 0.46, 2.08), (0.50, -0.86, 2.08), (0.555, -0.99, 1.62), (0.555, -1.0, 1.05)], 0.026, "frame", sides=8, radius=0.09, steps=2), BOTH)
    many(p, box(1.0, 0.03, 0.045, "frame", chamfer=0.005), [(0, 0.42 - 0.155 * k, 2.08) for k in range(9)])
    p.add(cylinder(0.05, 0.03, 12, "frame").at(0.3, -0.78, 2.12), lathe([(0.045, 0), (0.045, 0.06), (0.03, 0.095), (0, 0.10)], 12, "amberlens", crease=60).at(0.3, -0.78, 2.135))
    many(p, lamp(0.055, "lens", "frame", 0.05, segments=12), [(x, 0.66, 1.98) for x in (-0.44, 0.44)])
    many(p, lamp(0.04, "redlens", "frame", 0.03, segments=10), [moved(x, -1.02, 1.80) @ HALF_TURN for x in (-0.5, 0.5)])
    # The mast: two channels, an inner pair, cross ties, the rams and chains; the carriage, its guard, and the forks.
    y = 1.0
    many(p, panel([(-0.045, -0.09), (0.045, -0.09), (0.045, -0.07), (-0.020, -0.07), (-0.020, 0.07), (0.045, 0.07), (0.045, 0.09), (-0.045, 0.09)], 2.3, "frame", own=True, bevel=0.004), [moved(-0.40, y, 1.23), moved(0.40, y, 1.23) @ HALF_TURN])
    many(p, panel([(-0.03, -0.055), (0.03, -0.055), (0.03, 0.055), (-0.03, 0.055)], 2.28, "steel", own=True), [(x, y, 1.24) for x in (-0.335, 0.335)])
    many(p, box(0.84, 0.07, 0.10, "frame", chamfer=0.008), [(0, y - 0.05, z) for z in (0.22, 1.12, 2.34)])
    many(p, [cylinder(0.034, 1.5, 10, "paint2").at(0, 0, 0.95), cylinder(0.020, 0.6, 8, "disc").at(0, 0, 1.98)], [(x, y - 0.03, 0) for x in (-0.24, 0.24)])
    many(p, box(0.03, 0.012, 1.7, "rust", weight=0.7), [(x, y + 0.03, 1.45) for x in (-0.12, 0.12)])
    many(p, box(0.90, 0.045, 0.10, "paint2", chamfer=0.008), [(0, y + 0.115, z) for z in (0.26, 0.62)])
    many(p, box(0.026, 0.026, 0.62, "paint2", chamfer=0.004), [(x, y + 0.11, 0.98) for x in (-0.44, -0.22, 0.0, 0.22, 0.44)])
    p.add(box(0.92, 0.03, 0.04, "paint2", chamfer=0.005).at(0, y + 0.11, 1.29))
    fork = side(panel([(0, 0.05), (1.05, 0.062), (1.05, 0.072), (0.05, 0.098), (0.045, 0.70), (0, 0.70)], 0.11, "steel", own=True, bevel=0.006))
    many(p, fork, [(x, y + 0.14, 0) for x in (-0.27, 0.27)])
    many(p, tube([(0.0, 0.0, 0.0), (0.0, -0.36, 0.06)], 0.026, "disc", sides=8), [(x, y - 0.06, 0.5) for x in (-0.34, 0.34)])
    # Tyres: broad ones in front, small ones under the weight.
    many(p, road_wheel(0.34, 0.24, 0.19, nuts=6, deep=0.04, hub=0.07, rim_mat="white"), [moved(0.475, 0.40, 0.34), moved(-0.475, 0.40, 0.34) @ HALF_TURN])
    many(p, road_wheel(0.25, 0.16, 0.14, nuts=5, deep=0.03, hub=0.055, rim_mat="white", segments=18), [moved(0.535, -1.0, 0.25), moved(-0.535, -1.0, 0.25) @ HALF_TURN])
    # A gas bottle strapped across behind the guard.
    p.add(lathe([(0, -0.32), (0.10, -0.31), (0.135, -0.27), (0.135, 0.24), (0.10, 0.29), (0.05, 0.305), (0.05, 0.36), (0, 0.36)], 14, "cap", crease=40).turn("Y", 90).at(0, -1.16, 1.27))
    many(p, box(0.03, 0.30, 0.29, "steel", chamfer=0.01, weight=0.6), [(x, -1.16, 1.27) for x in (-0.17, 0.17)])
    return Model("forklift", [p], size=1024)


def car_wreck():
    """A small old saloon burnt out and left: sooted and crazed glass, one wheel gone and its hub on bricks, a lamp out, the
    boot lid sprung. What's solid to paint looks solid: nothing's open that a ball wouldn't pass."""
    p = Part("car_wreck")
    side_x, end_y, corner = 0.742, 1.585, 0.10

    def top(y):
        """How high the body's upper edge is, falling off along the bonnet and at the very back."""
        return 0.893 - 0.125 * max(0.0, (y - 0.62) / 0.93) ** 1.15 - 0.02 * max(0.0, (-1.18 - y) / 0.4)

    def ring(inset, t, r=corner):
        """The body's outline seen from above, drawn in by inset, t of the way from its waist to its upper edge."""
        x, y, r = side_x - inset, end_y - inset, max(0.012, r - inset * 0.5)
        flat = arc(x - r, y - r, r, 0, 90, 4) + arc(-x + r, y - r, r, 90, 180, 4) + [(-x, 0.6), (-x, -0.3), (-x, -1.18)] + arc(-x + r, -y + r, r, 180, 270, 4) + arc(x - r, -y + r, r, 270, 360, 4) + [(x, -1.18), (x, -0.3), (x, 0.6)]
        return [V(a, b, 0.66 + (top(b) - 0.66) * t) for a, b in flat]

    p.add(loft([ring(0, 0), ring(0.004, 0.35), ring(0.020, 0.72), ring(0.050, 0.93), ring(0.078, 1.0), ring(0.084, 0.965)], "paint", caps=False, crease=50, bevel=0.01))
    # Below the waist: the ends rounded at their corners, the sides with their wheel arches and a crease along them.
    end = [(side_x, end_y - corner - 0.02)] + arc(side_x - corner, end_y - corner, corner, 0, 90, 4) + arc(-side_x + corner, end_y - corner, corner, 90, 180, 4) + [(-side_x, end_y - corner - 0.02)]
    p.add(loft([[V(x * 0.97, y - 0.02, 0.22) for x, y in end], [V(x, y, 0.36) for x, y in end], [V(x, y, 0.662) for x, y in end]], "paint", closed=False, caps=False, crease=50, bevel=0.01))
    p.add(loft([[V(-x * 0.97, -y + 0.02, 0.22) for x, y in end], [V(-x, -y, 0.36) for x, y in end], [V(-x, -y, 0.662) for x, y in end]], "paint", closed=False, caps=False, crease=50, bevel=0.01))
    wheels, axle, reach = (1.0, -0.98), 0.27, 0.325
    flank = side(panel(arched(-end_y + corner + 0.012, end_y - corner - 0.012, 0.19, 0.662, [(y, axle + 0.03, reach) for y in wheels]), 0.03, "paint", backs=False, bevel=0.008))
    many(p, flank, [moved(side_x - 0.0155, 0, 0), moved(-side_x + 0.0155, 0, 0) @ MIRROR_X])
    many(p, wheel_well(reach, 0.24), [m @ moved(side_x - 0.022, y, axle + 0.03) for m in BOTH for y in wheels])
    many(p, box(0.018, 1.42, 0.035, "plastic", chamfer=0.006, drop=("-x",)), [m @ moved(side_x + 0.006, 0.01, 0.505) for m in BOTH])
    p.add(underside([(-end_y + 0.06, end_y - 0.06, side_x - 0.03)], [(y - reach + 0.015, y + reach - 0.015) for y in (wheels[1], wheels[0])], 0.50, 0.21))
    # The bonnet and the boot lid, crowned, their edges down in the gutter the body leaves them; the boot's sprung open a crack.
    def lid(y0, y1, half, lift=0.0, ny=5):
        return grid(lambda u, v: V(-half + 2 * half * u, y0 + (y1 - y0) * v, top(y0 + (y1 - y0) * v) + 0.014 * (1 - (2 * u - 1) ** 2) - 0.035 * (abs(2 * u - 1) > 0.99 or v > 0.99 or v < 0.01)), 6, ny, "paint", crease=50, bevel=0.008)
    p.add(lid(0.50, 1.505, 0.664), lid(-1.505, -1.10, 0.662, ny=3).put(moved(0, -1.10, 0.89) @ turned("X", -2.5) @ moved(0, 1.10, -0.89)))
    p.add(panel(rect(-0.67, -1.52, 0.67, -1.0), 0.01, "grime", backs=False, weight=0.3).at(0, 0, 0.835))
    many(p, box(0.90, 0.74, 0.42, "grime", weight=0.25), [(0, y, 0.43) for y in wheels])
    # The cabin: pillars and roof in one skin, the glass laid in it.
    def cabin(z, half, y0, y1, r):
        return [V(a, b, z) for a, b in arc(half - r, y1 - r, r, 0, 90, 3) + arc(-half + r, y1 - r, r, 90, 180, 3) + arc(-half + r, y0 + r, r, 180, 270, 3) + arc(half - r, y0 + r, r, 270, 360, 3)]
    low, high = 0.875, 1.375
    base, crown = (0.672, -1.165, 0.625), (0.590, -0.985, 0.245)
    p.add(loft([cabin(low, *base, 0.06), cabin(high, *crown, 0.07), cabin(1.418, crown[0] - 0.035, crown[1] + 0.035, crown[2] - 0.05, 0.08), cabin(1.440, crown[0] - 0.13, crown[1] + 0.13, crown[2] - 0.16, 0.10)], "paint", caps="end", crease=50, bevel=0.012))
    lean = math.degrees(math.atan2(base[0] - crown[0], high - low))
    rake = math.degrees(math.atan2(base[2] - crown[2], high - low))
    tail = math.degrees(math.atan2(crown[1] - base[1], high - low))
    door = rounded([(-0.36, 0.055), (0.46, 0.055), (0.145, 0.445), (-0.36, 0.445)], [0.03, 0.05, 0.06, 0.03], 3)
    quarter = rounded([(-1.03, 0.055), (-0.44, 0.055), (-0.44, 0.445), (-0.90, 0.445)], [0.05, 0.03, 0.03, 0.08], 3)
    for outline in (door, quarter):
        many(p, dirty_pane(outline, "oldglass", proud=0.008), [m @ moved(base[0] + 0.005, 0, low) @ turned("Y", -lean) for m in BOTH])
    screen = rounded([(-0.60, 0.06), (0.60, 0.06), (0.525, 0.56), (-0.525, 0.56)], 0.06, 3)
    p.add(*[i.put(moved(0, base[2] + 0.005, low) @ turned("X", rake)) for i in dirty_pane(screen, "oldglass", facing="front", proud=0.008)])
    back = rounded([(-0.575, 0.07), (0.575, 0.07), (0.52, 0.47), (-0.52, 0.47)], 0.07, 3)
    p.add(*[i.put(moved(0, base[1] - 0.005, low) @ turned("X", -tail)) for i in dirty_pane(back, "oldglass", facing="back", proud=0.008)])
    p.add(*[i.put(moved(-0.30, base[2], low) @ turned("X", rake) @ moved(0, 0.022, 0.045)) for i in [tube([(0, 0.0, 0), (0.05, 0.012, 0.03), (0.40, 0.006, 0.10)], 0.006, "frame", sides=5), box(0.42, 0.01, 0.016, "rubber").turn("Y", -13).at(0.34, 0.006, 0.10)]])
    many(p, tube([(0.584, 0.19, 1.388), (0.584, -0.94, 1.388)], 0.009, "frame", sides=5), BOTH)
    # Its face: a black panel of slats between the lamps, one of them an empty bowl; a bumper hanging at one end.
    p.add(nose(panel(rect(-0.62, 0.45, 0.62, 0.655, 0.03, 2), 0.02, "frame", backs=False, bevel=0.006, holes=[rect(-0.30, 0.475, 0.30, 0.63, 0.015, 1)])).at(0, end_y + 0.004, 0), nose(panel(rect(-0.31, 0.465, 0.31, 0.64), 0.01, "grime", backs=False, weight=0.4)).at(0, end_y - 0.002, 0))
    many(p, box(0.60, 0.022, 0.012, "frame", chamfer=0.004), [(0, end_y + 0.006, 0.50 + 0.027 * k) for k in range(5)])
    p.add(*[i.at(-0.46, end_y + 0.016, 0.553) for i in lamp(0.078, "lens", "steel", 0.05)])
    p.add(lathe([(0.0, -0.05), (0.045, -0.045), (0.076, -0.008), (0.078, 0.008), (0.086, 0.008), (0.086, -0.01)][::-1], 14, "rust", crease=40).turn("X", -90).at(0.46, end_y + 0.012, 0.553))
    many(p, box(0.10, 0.03, 0.06, "amberlens", chamfer=0.012), [(-0.655, end_y - 0.012, 0.40)])
    bar_shape = rounded([(-0.75, -0.055), (0.75, -0.055), (0.75, 0.055), (-0.75, 0.055)], 0.03, 2)
    p.add(nose(panel(bar_shape, 0.075, "plastic", bevel=0.012, own=True)).put(moved(0.01, end_y + 0.028, 0.335) @ turned("Y", 3.5)))
    p.add(nose(panel(bar_shape, 0.075, "plastic", bevel=0.012, own=True)).put(HALF_TURN @ moved(0, end_y + 0.028, 0.36)))
    p.add(box(0.44, 0.012, 0.10, "yellow", chamfer=0.002).at(0, -end_y - 0.004, 0.53))
    many(p, [box(0.24, 0.03, 0.12, "redlens", chamfer=0.012), box(0.07, 0.034, 0.122, "amberlens", chamfer=0.012).at(0.05, 0, 0)], [moved(s * 0.575, -end_y - 0.004, 0.565) for s in (-1, 1)])
    # Handles, a mirror on one side only, the filler cap, the exhaust down at the back.
    many(p, [box(0.02, 0.13, 0.036, "frame", chamfer=0.007), box(0.026, 0.10, 0.016, "chrome", chamfer=0.005).at(0.011, 0, 0)], [m @ moved(side_x + 0.002, y, 0.605) for m in BOTH for y in (-0.24,)])
    p.add(*[i.put(HALF_TURN @ moved(0.655, -0.44, 0.955)) for i in [box(0.13, 0.055, 0.085, "plastic", chamfer=0.02, segments=2).at(0.10, 0, 0.01), box(0.07, 0.03, 0.03, "plastic").at(0.02, 0, -0.01)]])
    p.add(tube([(0.32, 0.9, 0.17), (0.32, -0.7, 0.16), (0.40, -1.0, 0.15), (0.42, -1.62, 0.08)], 0.02, "rust", sides=6, radius=0.08, steps=2, weight=0.6), cylinder(0.065, 0.5, 9, "rust", chamfer=0.015, weight=0.6).turn("X", 90).at(0.38, -1.2, 0.12))
    # Three wheels on what's left of their tyres; the fourth's off, its hub on a stack of bricks.
    many(p, road_wheel(axle, 0.16, 0.165, nuts=4, deep=0.03, hub=0.04, rim_mat="rust"), [moved(0.655, wheels[0], axle), moved(-0.655, wheels[0], axle) @ HALF_TURN, moved(-0.655, wheels[1], axle) @ HALF_TURN])
    p.add(cylinder(0.115, 0.02, 16, "rust", chamfer=0.004).turn("Y", 90).at(0.63, wheels[1], axle), cylinder(0.055, 0.07, 10, "rust", chamfer=0.01).turn("Y", 90).at(0.65, wheels[1], axle))
    many(p, bolt(0.008, 0.012, "steel"), [moved(0.685, wheels[1] + 0.036 * math.cos(math.tau * k / 4), axle + 0.036 * math.sin(math.tau * k / 4)) @ turned("Y", 90) for k in range(4)])
    many(p, box(0.215, 0.102, 0.065, "brick", chamfer=0.006), [moved(0.56, wheels[1] + (0.055 if k % 2 else -0.0), 0.033 + 0.066 * k) @ turned("Z", 90 * (k % 2) + 6 * k) for k in range(2)] + [moved(0.60, wheels[1] - 0.11, 0.033) @ turned("Z", 12)])
    return Model("car_wreck", [p], size=2048)


VIEWS = {
    "lorry_cab": {"near": ((3.6, 6.2, 1.9), (0.0, 1.4, 1.6), 50), "back": ((3.4, -4.8, 2.2), (0.0, 0.0, 1.4), 52), "side": ((6.5, 0.3, 1.8), (0, 0.2, 1.6), 58), "far": ((-3.0, 5.0, 1.6), (0, 2.0, 1.7), 50)},
    "lorry_trailer": {"near": ((5.0, 9.5, 2.0), (0.6, 4.5, 2.2), 55), "front": ((-4.2, -10.6, 2.2), (0.0, -5.5, 1.9), 55), "inside": ((0.3, -6.0, 2.8), (0.0, 3.0, 2.4), 75), "side": ((11.5, 1.0, 2.4), (0, 0.5, 2.0), 68)},
    "ambulance_wreck": {"near": ((3.0, 5.3, 1.7), (0.0, 0.9, 1.2), 50), "back": ((3.0, -5.2, 1.9), (0.0, -0.8, 1.3), 50), "side": ((5.6, 0.2, 1.6), (0, 0.1, 1.3), 58), "left": ((-3.6, 4.2, 1.7), (0, 0.4, 1.2), 52)},
    "car_wreck": {"near": ((2.5, 3.0, 1.55), (0.0, 0.25, 0.65), 45), "back": ((2.4, -3.0, 1.5), (0.0, -0.2, 0.65), 45), "side": ((-4.0, 0.0, 1.2), (0, 0.0, 0.7), 48), "far": ((-2.2, 2.9, 1.7), (0, 0.2, 0.7), 45)},
    "forklift": {"near": ((2.3, 3.2, 1.7), (0.0, 0.1, 1.0), 48), "back": ((-1.9, -3.2, 1.9), (0.0, 0.0, 1.0), 48), "side": ((3.9, 0.0, 1.3), (0, 0.0, 1.05), 50), "seat": ((1.3, -1.9, 2.4), (0, -0.1, 1.2), 50)},
}
