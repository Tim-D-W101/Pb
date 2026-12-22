#!/usr/bin/env python3
"""Paints the grain the kit's surfaces show close up (materials.jsonc "grain"), as the game's own art: no photo, no download.

  tools/art/surface_grain.py [game/art/textures/surface_grain.png] [size]

A tiling picture: red is light and dark (0.5 is neutral), green and blue are the bumps' slope across and up. Fine sand, pits
and a few hairline scratches, so a wall or a crate whose photo has run out of pixels at arm's length still looks like a
surface. Needs numpy and Pillow; the numbers are seeded, so it paints the same picture every time.
"""
import pathlib
import sys

import numpy as np
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parents[2]


def noise(rng, size, cells):
    """Smooth noise that tiles: a random grid read back with a periodic cubic blend."""
    grid = rng.random((cells, cells), dtype=np.float32)
    at = np.arange(size, dtype=np.float32) * cells / size
    i = np.floor(at).astype(int)
    f = at - i
    f = f * f * (3.0 - 2.0 * f)
    a, b = i % cells, (i + 1) % cells
    rows = grid[a][:, a] * (1 - f)[None, :] + grid[a][:, b] * f[None, :]
    next_rows = grid[b][:, a] * (1 - f)[None, :] + grid[b][:, b] * f[None, :]
    return rows * (1 - f)[:, None] + next_rows * f[:, None]


def main():
    path = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "game" / "art" / "textures" / "surface_grain.png"
    size = int(sys.argv[2]) if len(sys.argv) > 2 else 512
    rng = np.random.default_rng(8)
    height = 0.45 * noise(rng, size, size // 4) + 0.3 * noise(rng, size, size // 8) + 0.25 * noise(rng, size, size // 24)
    # Pits: where a coarser noise peaks, the surface drops.
    pits = np.clip((noise(rng, size, size // 14) - 0.80) / 0.12, 0.0, 1.0)
    height -= 0.55 * pits
    # Hairline scratches at slight angles, wrapped round the edges so the picture tiles.
    scratches = np.zeros((size, size), dtype=np.float32)
    for _ in range(26):
        x, y, angle = rng.random() * size, rng.random() * size, rng.normal(0.0, 0.5) + (np.pi / 2 if rng.random() < 0.4 else 0.0)
        length, depth = rng.uniform(0.08, 0.35) * size, rng.uniform(0.2, 0.6)
        for step in np.arange(0.0, length, 0.5):
            fade = np.sin(np.pi * step / length)
            px, py = int(x + np.cos(angle) * step) % size, int(y + np.sin(angle) * step) % size
            scratches[py, px] = max(scratches[py, px], depth * fade)
    height -= 0.35 * scratches
    light = np.clip(0.5 + 0.55 * (height - np.median(height)) + 0.12 * scratches, 0.0, 1.0)
    slope_x = (np.roll(height, 1, axis=1) - np.roll(height, -1, axis=1)) * 0.5
    slope_y = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5
    strength = 1.6
    bumps = [np.clip(0.5 + s * strength, 0.0, 1.0) for s in (slope_x, slope_y)]
    Image.fromarray((np.stack([light, *bumps], axis=-1) * 255.0 + 0.5).astype(np.uint8)).save(path, optimize=True)
    print(f"{path}: {size} px, light and dark {light.std():.3f}, slopes {bumps[0].std():.3f}")


if __name__ == "__main__":
    main()
