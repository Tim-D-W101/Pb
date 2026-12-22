#!/usr/bin/env python3
"""Adds up what the game's imported pictures take in graphics memory, on a PC and on a phone, from the files Godot's
import made (game/.godot/imported; run godot --import first). A JPEG is small on disk and big in memory: kept lossless
it's 4 bytes for every pixel, compressed for video memory (compress/mode=2) half a byte or one.

  tools/art/texture-memory.py [folder under game/art, default models] [--each]      --each lists every picture
"""
import pathlib
import re
import struct
import sys

GAME = pathlib.Path(__file__).resolve().parents[2] / "game"
# Godot's Image.Format numbers a picture can be imported as: bits for each pixel, and whether it's made of 4 x 4 blocks.
# (Graphics cards keep red, green and blue without a fourth channel as if it had one: 32 bits, not 24.)
FORMATS = {
    0: (8, False), 1: (16, False), 2: (8, False), 3: (16, False), 4: (32, False), 5: (32, False),
    17: (4, True), 18: (8, True), 19: (8, True), 20: (4, True), 21: (8, True), 22: (8, True),  # DXT1-5, RGTC, BPTC (a PC)
    25: (4, True), 26: (4, True), 28: (8, True), 30: (4, True), 31: (8, True), 32: (4, True), 33: (8, True),  # ETC2
    34: (8, True), 35: (8, True),
}


def memory(path):
    """The bytes a .ctex takes on the graphics card, its smaller copies (mipmaps) included, and its size and format."""
    data = path.read_bytes()
    if data[:4] != b"GST2":
        raise ValueError(f"{path} isn't an imported picture")
    # After the tag: version, width, height, flags, mipmap limit and three spares, then the picture itself.
    kind, width, height, mipmaps, form = struct.unpack_from("<IHHII", data, 36)
    bits, blocks = FORMATS[form]
    total = 0
    w, h = width, height
    for _ in range(mipmaps + 1):
        across, down = ((w + 3) // 4 * 4, (h + 3) // 4 * 4) if blocks else (w, h)
        total += across * down * bits // 8
        w, h = max(1, w // 2), max(1, h // 2)
    return total, width, height, form


def main():
    words = [a for a in sys.argv[1:] if not a.startswith("--")]
    folder = words[0] if words else "models"
    totals = {"PC": 0, "phone": 0}
    count = 0
    for settings in sorted((GAME / "art" / folder).glob("*.import")):
        text = settings.read_text()
        if 'importer="texture"' not in text:
            continue
        count += 1
        paths = dict(re.findall(r'^path(\.\w+)?="res://([^"]+)"', text, re.M))
        for device, wanted in (("PC", (".s3tc", ".bptc", "")), ("phone", (".etc2", ".astc", ""))):
            made = next(paths[w] for w in wanted if w in paths)
            total, width, height, form = memory(GAME / made)
            totals[device] += total
            if "--each" in sys.argv:
                print(f"{settings.name[:-7]:40} {device:5} {width}x{height} format {form:2} {total / 1048576:6.1f} MB")
    print(f"{count} pictures in game/art/{folder}: {totals['PC'] / 1048576:.1f} MB on a PC, {totals['phone'] / 1048576:.1f} MB on a phone")


if __name__ == "__main__":
    main()
