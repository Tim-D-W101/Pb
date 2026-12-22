"""Paints in the model's own space: for each texel of a texture, the triangle it belongs to and where on it, so a picture
can be made from where on the body each texel is (metres, in the rest pose) instead of from its place in the texture, which
the generator cut into thousands of scraps."""
import numpy as np


def rasterise(uv, triangles, size):
    """The triangle each texel's middle is in (-1: none) and its place in it (barycentric), for UVs from the top left."""
    tri = np.full((size, size), -1, np.int32)
    bary = np.zeros((size, size, 3), np.float32)
    corners = uv[triangles] * size - 0.5
    low = np.maximum(np.ceil(corners.min(1) - 1e-4), 0).astype(int)
    high = np.minimum(np.floor(corners.max(1) + 1e-4), size - 1).astype(int)
    for t in range(len(triangles)):
        x0, y0 = low[t]
        x1, y1 = high[t]
        if x1 < x0 or y1 < y0:
            continue
        a, b, c = corners[t]
        d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9:
            continue
        x, y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        v = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d
        w = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d
        u = 1 - v - w
        inside = (u >= -1e-4) & (v >= -1e-4) & (w >= -1e-4)
        yy, xx = y[inside], x[inside]
        tri[yy, xx] = t
        bary[yy, xx, 0], bary[yy, xx, 1], bary[yy, xx, 2] = u[inside], v[inside], w[inside]
    return tri, bary


def spread(tri, bary, texels=6):
    """Each empty texel near an island takes its neighbour's place, so filtering and mips don't pull in the background."""
    tri, bary = tri.copy(), bary.copy()
    for _ in range(texels):
        empty = tri < 0
        if not empty.any():
            break
        new_tri, new_bary = tri.copy(), bary.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            shifted = np.roll(tri, (dy, dx), (0, 1))
            take = empty & (new_tri < 0) & (shifted >= 0)
            new_tri[take] = shifted[take]
            new_bary[take] = np.roll(bary, (dy, dx), (0, 1))[take]
        tri, bary = new_tri, new_bary
    return tri, bary


class Texels:
    """The filled texels of a texture, as one flat list."""

    def __init__(self, uv, triangles, size, gutter=6):
        self.size = size
        self.triangles = triangles
        tri, bary = spread(*rasterise(uv, triangles, size), gutter)
        self.filled = tri >= 0
        self.tri = tri[self.filled]
        self.bary = bary[self.filled]

    def of(self, values):
        """A value per vertex, at each texel."""
        corners = values[self.triangles[self.tri]]
        return np.einsum("ij,ij...->i...", self.bary, corners.astype(np.float32))

    def image(self, values, background):
        values = np.asarray(values, np.float32)
        out = np.empty((self.size, self.size) + values.shape[1:], np.float32)
        out[...] = background
        out[self.filled] = values
        return out


def sample(picture, uv):
    """A picture (floats) at each UV, bilinear."""
    h, w = picture.shape[:2]
    x, y = np.clip(uv[:, 0] * w - 0.5, 0, w - 1.001), np.clip(uv[:, 1] * h - 0.5, 0, h - 1.001)
    x0, y0 = x.astype(int), y.astype(int)
    fx, fy = (x - x0)[:, None], (y - y0)[:, None]
    p = picture if picture.ndim == 3 else picture[..., None]
    out = (p[y0, x0] * (1 - fx) + p[y0, x0 + 1] * fx) * (1 - fy) + (p[y0 + 1, x0] * (1 - fx) + p[y0 + 1, x0 + 1] * fx) * fy
    return out if picture.ndim == 3 else out[:, 0]
