"""How each vehicle built by script is painted: its mud, wear and lettering, over paint.py's surfaces. All names are invented."""
import numpy as np

import paint
from paint import dial, mix, rough, roundel, smooth, words

# ---- The buggy ----

MAKER = "BRIARBACK"


def buggy(c):
    body, wheel = c.parts.index("body"), c.parts.index("wheel")
    paint.base(c, chips=1.0, rust=0.35)
    on_body = c.part == body
    x, y, z = c.p[:, 0], c.p[:, 1], c.p[:, 2]

    # The gauges behind the wheel, and the dash's own: drawn before the dust goes on.
    right, up = (1, 0, 0), (0, 0, 1)
    c.decal(dial(256, ["0", "20", "40", "60", "80"], "km/h", 0.02), (-0.493, 0.519, 1.07), right, up, (0.084, 0.084), 0.012, wear=0, rough=0.25)
    c.decal(dial(256, ["0", "2", "4", "6", "8"], "x1000 rpm", 0.14, red=0.8), (-0.347, 0.519, 1.07), right, up, (0.084, 0.084), 0.012, wear=0, rough=0.25)
    c.decal(dial(128, ["E", "", "F"], "", 0.7), (-0.42, 0.519, 1.092), right, up, (0.043, 0.043), 0.012, wear=0, rough=0.25)
    c.decal(dial(256, ["40", "70", "100", "130"], "OIL \u00b0C", 0.45, red=0.84), (-0.115, 0.543, 0.955), right, up, (0.068, 0.068), 0.012, wear=0, rough=0.25)
    c.decal(dial(256, ["8", "10", "12", "14", "16"], "VOLTS", 0.62), (0.115, 0.543, 0.955), right, up, (0.068, 0.068), 0.012, wear=0, rough=0.25)
    for k, label in enumerate(("LAMPS", "ROOF", "FAN", "PUMP", "HORN", "WINCH")):
        c.decal(words(label, 64), (-0.13 + 0.037 * k, 0.543, 0.8455), right, up, (0.031, 0.0105), 0.012, wear=0.05)
    c.decal(words("START", 64, (255, 240, 230)), (0.112, 0.543, 0.8455), right, up, (0.034, 0.0105), 0.012, wear=0.05)
    c.decal(words(MAKER, 96), (0.0, 0.543, 0.952), right, up, (0.112, 0.02), 0.012, wear=0.05)

    # Lettering: the maker's plate low on each door (one shape turned about, so both read right), its name over the grille,
    # what the winch will pull.
    ink, pale = (24, 24, 26), (236, 233, 222)
    c.decal(words(MAKER + "  400", 160, pale), (0.826, -0.03, 0.5545), (0, 1, 0), up, (0.36, 0.040), 0.02, wear=0.12)
    c.decal(words(MAKER + " 400", 160, ink), (0, 1.512, 0.905), (-1, 0, 0), up, (0.42, 0.038), 0.02, wear=0.2)
    c.decal(words("WINCH 900 kg", 100, ink), (0, 1.605, 0.535), (-1, 0, 0), up, (0.15, 0.022), 0.02, wear=0.15)

    # Mud: low on the body and thick round and behind the wheels, spattered up the sides, on the floor under the boots.
    amount = np.zeros(len(z), dtype=np.float32)
    n = rough(c.p, 0.5, 3, 31)
    low = 1 - smooth(0.3, 0.74, z + 0.3 * (n - 0.5))
    amount = np.where(on_body, low * 0.55, amount)
    for wy in (1.1, -1.1):
        d = np.hypot(y - wy, (z - 0.34) * 1.05)
        arch = (1 - smooth(0.36, 0.64, d + 0.12 * (n - 0.5)))
        trail = (1 - smooth(0.0, 0.62, np.abs(y - (wy - 0.55)) * 0.9 + np.maximum(z - 0.5, 0) * 0.9))
        amount = np.where(on_body, np.maximum(amount, np.maximum(arch * 0.8 * (1 - 0.75 * smooth(0.3, 0.9, c.n[:, 2])), trail * 0.62)), amount)
    inside = on_body & (np.abs(x) < 0.76) & (y > -0.55) & (y < 0.8) & (z > 0.385)
    floor = 1 - smooth(0.0, 0.16, z - 0.4)
    amount = np.where(inside, floor * 0.6, amount)
    under = on_body & (z < 0.42) & (c.n[:, 2] < 0.3)
    amount = np.where(under, np.maximum(amount, 0.62), amount)
    amount = np.where(on_body & (np.abs(x) < 0.45) & (y > 1.0) & (z > 0.55), amount * 0.4, amount)
    # The wheels: packed in the tread and on the walls, the spokes splashed.
    r = np.hypot(y, z)
    on_wheel = c.part == wheel
    tread = 1 - smooth(0.316, 0.338, r)
    amount = np.where(on_wheel, np.where(r > 0.2, 0.42 + 0.4 * tread * smooth(0.27, 0.3, r) - 0.12 * smooth(0.21, 0.27, r) * (1 - smooth(0.27, 0.3, r)), 0.42), amount)
    for name, k in (("arm", 0.7), ("damper", 0.4)):
        amount = np.where(c.part == c.parts.index(name), k, amount)
    amount = np.where(np.isin(c.part, [c.parts.index("steering"), c.parts.index("hand")]), 0.0, amount)
    keep = c.of("lens", "redlens", "amberlens", "mirror", "gauge")
    amount[keep] = np.minimum(amount[keep] * 0.4, 0.2)
    paint.mud(c, amount)
    c.shade = mix(1.0, c.ao, 0.9)
    paint.dust(c, 0.8)


def buggy_numbers():
    return [roundel(str(k + 1), 128) for k in range(16)]


# ---- What the vehicles standing about share ----

RIGHT, LEFT, AHEAD, BEHIND = ((0, 1, 0), (0, 0, 1)), ((0, -1, 0), (0, 0, 1)), ((-1, 0, 0), (0, 0, 1)), ((1, 0, 0), (0, 0, 1))
INK, PALE = (26, 26, 28), (232, 229, 216)


def letter(c, text, at, way, height, colour=PALE, wear=0.35, font=paint.FONT, wide=None, plate=None, border=0, depth=0.05, seed=3, on=None):
    """A line of lettering height metres tall on the side facing way, its middle at a point; wide: squeezed to that width."""
    image = words(text, 150, colour, font, 0.12, plate, border)
    h = height * image.height / (150 * 0.73)
    c.decal(image, at, way[0], way[1], (wide or h * image.width / image.height, h), depth, wear=wear, seed=seed, on=on)


def finish(c, low, amount, dusty=0.6, streaked=0.5, rusty=0.3, mossy=0.35, full=0.0):
    """Standing out in all weathers: streaks, moss, dirt thrown up from below (gone by low metres up), dust."""
    paint.streaks(c, streaked, rust=rusty)
    paint.moss(c, mossy)
    paint.grime(c, low, full, amount)
    c.shade = mix(1.0, c.ao, 0.95)
    paint.dust(c, dusty)


# ---- The railway's: the Keldmoor Light Railway, a line that never was ----



def running_gear(c, floor):
    """A wagon's frame and wheels: brown with brake dust, the axle boxes black with grease."""
    where = np.nonzero(c.p[:, 2] < floor - 0.01)[0]
    n = rough(c.p[where], 0.2, 4, 101)
    c.lay(where, colour=mix(np.asarray((0.125, 0.082, 0.052))[None], np.asarray((0.052, 0.043, 0.036))[None], n[:, None]), rough=0.9, metal=0.05, amount=0.5 + 0.35 * (n - 0.5))
    c.lay(c.of("disc"), colour=(0.45, 0.44, 0.43), rough=0.3, metal=0.9, amount=0.45)


def box_van(c):
    paint.base(c, chips=1.1, rust=0.55)
    # In the bays between the stanchions, on the boards alone.
    x, on = 1.27, ("boards",)
    letter(c, "KLR", (x, -3.14, 2.86), RIGHT, 0.235, wear=0.3, on=on)
    letter(c, "4127", (x, -3.13, 2.48), RIGHT, 0.17, wear=0.3, on=on)
    letter(c, "12 T", (x, -3.13, 2.20), RIGHT, 0.12, wear=0.3, on=on)
    letter(c, "TARE 7-14", (x, -3.13, 1.42), RIGHT, 0.07, wear=0.3, on=on)
    letter(c, "EMPTY TO\nBLACKTHORN\nSIDING", (x + 0.02, 3.02, 1.42), RIGHT, 0.020, INK, 0.2, plate=(214, 206, 178), wide=0.21, on=("steel",))
    c.decal(chalk(5), (x, 2.29, 2.15), *RIGHT, (0.55, 0.46), 0.05, wear=0.45, on=on)
    letter(c, "4127", (0.0, 3.55, 1.62), AHEAD, 0.15, wear=0.3, on=on)
    running_gear(c, 1.2)
    finish(c, 1.9, 0.5, 0.6, 0.55, 0.45, 0.4, 1.1)


def chalk(seed):
    """A shunter's chalk marks: a loop, a tick and a number."""
    image = paint.Image.new("RGBA", (320, 260), (225, 225, 220, 0))
    draw = paint.ImageDraw.Draw(image)
    white = (225, 225, 220, 190)
    draw.arc((24, 30, 170, 170), 20, 330, fill=white, width=9)
    draw.line((180, 120, 214, 168, 292, 40), fill=white, width=9, joint="curve")
    draw.line((40, 214, 270, 204), fill=white, width=8)
    return image


def open_wagon(c):
    paint.base(c, chips=1.3, rust=0.6)
    x, on = 1.235, ("plank",)
    letter(c, "KLR", (x, 1.28, 2.22), RIGHT, 0.27, wear=0.3, depth=0.04, on=on)
    letter(c, "2093", (x, -2.17, 2.20), RIGHT, 0.19, wear=0.3, depth=0.04, on=on)
    letter(c, "10 T", (x, -2.17, 1.84), RIGHT, 0.12, wear=0.3, depth=0.04, on=on)
    letter(c, "STONE\nTO THORNWICK", (1.262, 2.98, 1.62), RIGHT, 0.024, INK, 0.2, plate=(214, 206, 178), wide=0.21, on=("steel",))
    letter(c, "2093", (0.0, 3.385, 1.72), AHEAD, 0.14, wear=0.3, depth=0.04, on=on)
    # Rubbed bright and black where loads have gone in over the sides, and what's left of the last one on the floor.
    inside = (np.abs(c.p[:, 0]) < 1.17) & (np.abs(c.p[:, 1]) < 3.32) & (c.p[:, 2] > 1.38)
    where = np.nonzero(inside)[0]
    n = rough(c.p[where], 0.25, 4, 111)
    low = 1 - smooth(1.4, 2.1, c.p[where, 2] + 0.5 * (n - 0.5))
    c.lay(where, colour=mix(np.asarray((0.10, 0.088, 0.070))[None], np.asarray((0.045, 0.038, 0.030))[None], n[:, None]), rough=0.95, metal=0.0, amount=np.clip(0.25 + 0.65 * low, 0, 0.92))
    running_gear(c, 1.2)
    finish(c, 1.9, 0.5, 0.7, 0.5, 0.5, 0.45, 1.1)


def flat_wagon(c):
    paint.base(c, chips=1.2, rust=0.6)
    letter(c, "K L R   7 0 1 6", (1.31, -1.95, 1.2), RIGHT, 0.085, wear=0.4)
    letter(c, "20 T", (1.31, 1.95, 1.2), RIGHT, 0.085, wear=0.4)
    # The maker's stencil on each pipe, turned to where it can be read.
    letter(c, "OXBARROW PRECAST  DN750", (-0.55, 0.7, 2.25), ((0, -1, 0), (1, 0, 0)), 0.075, (38, 44, 60), 0.4, depth=0.09)
    running_gear(c, 1.1)
    finish(c, 1.5, 0.5, 0.7, 0.45, 0.4, 0.5, 0.9)


def tank_wagon(c):
    paint.base(c, chips=0.9, rust=0.6)
    # Rivets in double rows round the barrel's joints, over the top seam and round the dome.
    x, y, z = c.p[:, 0], c.p[:, 1], c.p[:, 2]
    around = np.arctan2(z - 2.55, x) * 1.25
    on = c.of("paint")
    barrel = on[(np.abs(np.hypot(x[on], z[on] - 2.55) - 1.25) < 0.05) & (np.abs(y[on]) < 3.5)]
    for joint in (-2.3, -0.78, 0.78, 2.3):
        for off in (-0.04, 0.04):
            paint.rivet_row(c, barrel, around[barrel], y[barrel] - joint - off, 0.085)
    paint.rivet_row(c, barrel, y[barrel], around[barrel] - 0.25 * np.pi * 1.25, 0.09)
    ends = on[np.abs(y[on]) > 3.3]
    paint.rivet_row(c, ends, around[ends], np.abs(y[ends]) - 3.44, 0.085)
    r = 1.262
    for text, y0, z0, h in (("OXBARROW FUEL OILS", 0.0, 2.92, 0.30), ("No. 52", -2.95, 2.55, 0.16)):
        letter(c, text, (r - 0.05, y0, z0), RIGHT, h, wear=0.25, depth=0.2)
    c.decal(paint.plain((190, 60, 22)), (r - 0.02, 0.0, 2.62), *RIGHT, (4.4, 0.05), 0.2, wear=0.25)
    letter(c, "HIGHLY INFLAMMABLE\nNO NAKED LIGHTS", (1.217, 0.95, 1.38), RIGHT, 0.062, (176, 28, 18), 0.15, wide=0.56)
    # Old oil run down from the dome and under the outlet.
    spill = np.exp(-((y - 0.1 * np.sin(z * 9)) / 0.32) ** 2) * smooth(2.4, 3.7, z) * smooth(0.35, 0.7, rough(c.p * np.array([4, 9, 0.8], dtype=np.float32), 1.0, 4, 121))
    c.lay(np.arange(len(z)), colour=(0.012, 0.010, 0.008), rough=0.34, metal=0.0, amount=np.clip(spill * 0.9, 0, 0.9))
    running_gear(c, 1.2)
    finish(c, 1.8, 0.5, 0.7, 0.55, 0.5, 0.35, 1.0)


def shunter(c):
    paint.base(c, chips=0.8, rust=0.45)
    # Black and yellow bars across both ends, for being seen.
    bars = paint.stripes(1072, 160, 80)
    c.decal(bars, (0, 4.25, 1.0), *AHEAD, (2.68, 0.40), 0.03, wear=0.35, rough=0.5)
    paint.gap(c, [(0.28, 1.26), (1.06, 1.26), (1.06, 3.44), (0.28, 3.44)], (1.345, -2.7, 0), *RIGHT)
    letter(c, "K L R", (1.35, -3.3, 2.00), RIGHT, 0.24, wear=0.25, depth=0.003)
    letter(c, "D 11", (1.35, -3.3, 1.62), RIGHT, 0.20, wear=0.25, depth=0.003)
    c.decal(paint.plain((205, 150, 22)), (0.955, 1.26, 1.30), *RIGHT, (5.0, 0.035), 0.06, wear=0.3)
    c.decal(paint.plain((205, 150, 22)), (0.955, 1.26, 2.93), *RIGHT, (5.0, 0.022), 0.06, wear=0.3)
    letter(c, "D 11", (0.0, 3.92, 1.40), AHEAD, 0.13, wear=0.25)
    # Soot from the stack, oil below the doors.
    d = np.hypot(c.p[:, 0] - 0.30, c.p[:, 1] - 0.55)
    top = c.p[:, 2] > 3.15
    c.lay(np.nonzero(top)[0], colour=(0.018, 0.017, 0.016), rough=0.9, amount=((1 - smooth(0.05, 1.4, d)) * 0.8)[top])
    running_gear(c, 0.8)
    finish(c, 1.7, 0.45, 0.55, 0.4, 0.35, 0.25, 0.9)


# ---- The road's ----

def lorry_cab(c):
    paint.base(c, chips=0.8, rust=0.5)
    x = 1.25
    door = [(1.58, 1.10), (1.58, 2.93), (2.80, 2.93), (2.95, 1.98), (2.965, 1.42), (2.66, 1.18), (2.58, 1.10)]
    paint.gap(c, door, (x, 0, 0), *RIGHT)
    letter(c, "KELDMOOR", (1.252, 2.21, 1.70), RIGHT, 0.135, PALE, 0.25, depth=0.003)
    letter(c, "COLD STORE", (1.252, 2.21, 1.54), RIGHT, 0.075, PALE, 0.25, depth=0.003)
    c.decal(paint.plain((200, 206, 210)), (x, 2.0, 1.33), *RIGHT, (2.2, 0.05), 0.06, wear=0.4)
    c.decal(paint.plain((200, 206, 210)), (x, 2.0, 1.25), *RIGHT, (2.2, 0.02), 0.06, wear=0.4)
    letter(c, "KM 47 LOR", (0, 3.19, 0.75), AHEAD, 0.075, INK, 0.1, wide=0.56)
    letter(c, "KM 47 LOR", (0, -3.172, 0.78), BEHIND, 0.07, INK, 0.1, wide=0.44)
    finish(c, 1.7, 0.55, 0.7, 0.5, 0.4, 0.3, 0.3)


def lorry_trailer(c):
    paint.base(c, chips=0.6, rust=0.5)
    x = 1.262
    letter(c, "KELDMOOR COLD STORE", (x, 0.05, 2.95), RIGHT, 0.57, (34, 74, 112), 0.2)
    letter(c, "FROZEN AND CHILLED  -  BY ROAD AND RAIL", (x, 0.05, 2.32), RIGHT, 0.20, (34, 74, 112), 0.2)
    c.decal(paint.plain((34, 74, 112)), (x, 0.0, 1.62), *RIGHT, (13.4, 0.17), 0.03, wear=0.24)
    c.decal(paint.plain((60, 128, 168)), (x, 0.0, 1.49), *RIGHT, (13.4, 0.045), 0.03, wear=0.24)
    letter(c, "K 08", (x, -6.1, 3.72), RIGHT, 0.16, (34, 74, 112), 0.2)
    letter(c, "KM 47 LOR", (0, 6.792, 0.92), AHEAD, 0.07, INK, 0.1, wide=0.46)
    c.decal(paint.chequers(1200, 40, 12, 1, (190, 24, 18), (228, 228, 222)), (0, 6.67, 0.52), *AHEAD, (2.3, 0.07), 0.02, wear=0.3)
    # Trodden and dragged across: the floor's middle dark and greasy, the kicking plates scraped.
    where = c.of("wood")
    n = rough(c.p[where], 0.35, 4, 131)
    c.lay(where, colour=(0.055, 0.046, 0.036), rough=0.8, amount=np.clip(0.25 + 0.5 * n + 0.2 * (1 - np.abs(c.p[where, 0])), 0, 0.8))
    finish(c, 1.5, 0.55, 0.6, 0.6, 0.35, 0.4, 0.4)


def ambulance_wreck(c):
    paint.base(c, chips=0.9, rust=0.6)
    x = 1.1
    green, lime = (24, 92, 62), (206, 204, 60)
    c.decal(paint.chequers(1400, 88, 14, 2, green, lime), (x, -0.8, 1.18), *RIGHT, (3.5, 0.22), 0.06, wear=0.22)
    c.decal(paint.chequers(560, 88, 6, 2, green, lime), (1.05, 1.62, 1.18), *RIGHT, (1.2, 0.22), 0.06, wear=0.22)
    for s, out in ((RIGHT, x), (LEFT, -x)):
        letter(c, "AMBULANCE", (out, -0.75, 2.42), s, 0.135, green, 0.25)
    letter(c, "KELDMOOR COTTAGE HOSPITAL", (1.102, -0.75, 0.90), RIGHT, 0.044, green, 0.25, wide=0.90, depth=0.003)
    letter(c, "AMBULANCE", (0, 1.02, 2.28), AHEAD, 0.17, green, 0.3)
    letter(c, "AMBULANCE", (0, -2.61, 2.47), BEHIND, 0.07, green, 0.3)
    letter(c, "AMBULANCE", (0, 0.76, 2.75), AHEAD, 0.05, green, 0.1)
    letter(c, "KM 12 AMB", (0, 2.94, 0.55), AHEAD, 0.07, INK, 0.15, wide=0.44)
    letter(c, "KM 12 AMB", (0, -2.776, 0.52), BEHIND, 0.065, INK, 0.15, wide=0.44)
    paint.gap(c, [(1.06, 0.66), (1.06, 1.99), (2.52, 1.99), (2.72, 1.32), (2.74, 0.86), (2.48, 0.80), (2.42, 0.62), (1.62, 0.62)], (1.05, 0, 0), *RIGHT)
    paint.gap(c, [(-0.26, 0.55), (0.84, 0.55), (0.84, 2.36), (-0.26, 2.36)], (x, 0, 0), *RIGHT)
    c.decal(paint.chequers(700, 60, 8, 1, (186, 26, 20), (222, 196, 40)), (0, -2.61, 0.78), *BEHIND, (1.75, 0.14), 0.04, wear=0.22)
    finish(c, 1.5, 0.6, 0.8, 0.65, 0.6, 0.45, 0.3)


def forklift(c):
    paint.base(c, chips=1.1, rust=0.45)
    for s, out in ((RIGHT, 0.60), (LEFT, -0.60)):
        letter(c, "2500 kg", (out, -1.0, 0.72), s, 0.085, INK, 0.3)
    letter(c, "HARTSIDE 25", (0.602, -0.39, 0.52), RIGHT, 0.07, INK, 0.25, wide=0.52, depth=0.003)
    c.decal(paint.stripes(400, 90, 34), (0, -1.40, 0.52), *BEHIND, (0.80, 0.14), 0.05, wear=0.4)
    letter(c, "KEEP CLEAR", (0, -1.398, 0.88), BEHIND, 0.05, INK, 0.15, wide=0.32)
    finish(c, 0.7, 0.55, 0.8, 0.3, 0.3, 0.1, 0.0)


def car_wreck(c):
    paint.base(c, chips=1.4, rust=0.9)
    y, z = c.p[:, 1], c.p[:, 2]
    # It burned from under the bonnet back through the cabin: least is left there, the most low at the back.
    heat = 0.62 + 0.34 * smooth(-0.2, 1.1, y) + 0.30 * smooth(0.75, 1.2, z) - 0.42 * smooth(-0.7, -1.3, y) - 0.16 * smooth(0.7, 0.35, z)
    metal = np.zeros(len(z), dtype=np.float32)
    metal[c.of("paint")] = 1.0
    paint.burnt(c, np.clip(heat, 0, 1.2) * metal)
    for at, spread, rise in (((0.62, 0.05, 1.30), (0.2, 0.62), 0.16), ((-0.62, 0.05, 1.30), (0.2, 0.62), 0.16), ((0.0, 0.32, 1.34), (0.62, 0.3), 0.14), ((0.0, 1.45, 0.74), (0.7, 0.3), 0.1)):
        paint.soot(c, at, spread, rise)
    for s in (RIGHT, LEFT):
        side = 0.742 if s is RIGHT else -0.742
        paint.gap(c, [(0.62, 0.24), (0.62, 0.86), (-0.40, 0.86), (-0.40, 0.24)] if s is RIGHT else [(-0.62, 0.24), (-0.62, 0.86), (0.40, 0.86), (0.40, 0.24)], (side, 0, 0), *s, width=0.008)
    c.lay(c.of("plastic"), colour=(0.030, 0.029, 0.028), rough=0.8, amount=0.6)
    finish(c, 0.7, 0.45, 0.75, 0.35, 0.3, 0.35, 0.05)
