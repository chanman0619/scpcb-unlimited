"""SCP-025's textures (game/assets/annex): the 1970s argyle knit of the sweater vest, the striped
wool scarf, tan glove leather, dark boot leather, and the wardrobe's old walnut. All procedural.

Run with plain python (numpy + Pillow): python tools/annex_assets/scp025.py
"""
import os
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
N = 512
rng = np.random.default_rng(25)


def fbm(size=N, cells=8, octaves=5, seed=0):
    r = np.random.default_rng(seed)
    out = np.zeros((size, size)); amp = 1.0; tot = 0.0; c = cells
    for _ in range(octaves):
        g = np.pad(r.random((c, c)), ((0, 1), (0, 1)), mode="wrap")
        x = np.linspace(0, c, size, endpoint=False); xi = x.astype(int); xf = x - xi; xf = xf * xf * (3 - 2 * xf)
        a, b = g[np.ix_(xi, xi)], g[np.ix_(xi, xi + 1)]
        cc, d = g[np.ix_(xi + 1, xi)], g[np.ix_(xi + 1, xi + 1)]
        top = a + (b - a) * xf[None, :]; bot = cc + (d - cc) * xf[None, :]
        out += amp * (top + (bot - top) * xf[:, None]); tot += amp; amp *= 0.5; c *= 2
    return out / tot


def save(name, rgb):
    Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name))


def stitches(size=N, per=32):
    """Stockinette: rows of little V loops, light in the middle of each leg, dark between."""
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float32)
    w = size / per
    u = (xs / w) % 1.0; v = (ys / (w * 0.75)) % 1.0
    leg = np.where(u < 0.5, u, 1 - u) * 2          # 0 at the loop edge, 1 at its middle
    slant = np.abs((u - 0.5) * 2 - (v - 0.5) * 0.9)
    loop = np.clip(1 - slant * 1.4, 0, 1) * (0.55 + 0.45 * np.sin(np.pi * v))
    return 0.62 + 0.38 * loop * (0.6 + 0.4 * leg)


def knit():
    """Mustard argyle on brown, the diamonds outlined in cream: a 1970s vest."""
    ys, xs = np.mgrid[0:N, 0:N].astype(np.float32) / N
    d = np.abs(((xs * 4) % 1) - 0.5) + np.abs(((ys * 3) % 1) - 0.5)
    col = np.where((np.floor(xs * 4) + np.floor(ys * 3)) % 2 == 0, 1, 0)[..., None]
    mustard, rust, brown = np.array([0.66, 0.48, 0.14]), np.array([0.5, 0.26, 0.1]), np.array([0.32, 0.2, 0.1])
    base = np.where(d[..., None] < 0.5, mustard * col + rust * (1 - col), brown)
    line = (np.abs(((xs * 8 + ys * 6) % 1) - 0.5) < 0.03) | (np.abs(((xs * 8 - ys * 6) % 1) - 0.5) < 0.03)
    base = np.where(line[..., None], np.array([0.82, 0.76, 0.6]), base)
    fuzz = 0.9 + 0.2 * fbm(cells=32, octaves=3, seed=1)
    save("knit025.png", base * stitches()[..., None] * fuzz[..., None])


def scarf():
    ys, xs = np.mgrid[0:N, 0:N].astype(np.float32) / N
    red, cream = np.array([0.5, 0.1, 0.08]), np.array([0.8, 0.74, 0.62])
    band = ((ys * 6) % 1) < 0.18
    base = np.where(band[..., None], cream, red)
    fuzz = 0.88 + 0.24 * fbm(cells=32, octaves=3, seed=2)
    pills = (fbm(cells=64, octaves=2, seed=3) > 0.72)[..., None] * 0.12
    save("scarf025.png", base * stitches(per=40)[..., None] * fuzz[..., None] + pills)


def leather(name, lo, hi, seed, scuffs=40):
    n = fbm(cells=6, octaves=4, seed=seed)
    grain = fbm(cells=96, octaves=2, seed=seed + 1)
    cracks = np.asarray(Image.fromarray((fbm(cells=48, octaves=3, seed=seed + 2) * 255).astype(np.uint8)).filter(ImageFilter.FIND_EDGES)).astype(np.float32) / 255
    t = np.clip(n * 0.7 + grain * 0.3 - cracks * 0.6, 0, 1)[..., None]
    rgb = np.array(lo) + (np.array(hi) - np.array(lo)) * t
    img = Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8))
    a = np.asarray(img).astype(np.float32) / 255
    # pale scuffs where it's worn through
    r = np.random.default_rng(seed + 9)
    m = np.zeros((N, N), np.float32)
    for _ in range(scuffs):
        x, y, L = r.integers(0, N), r.integers(0, N), r.integers(10, 60)
        ang = r.random() * np.pi
        for k in range(L):
            xx, yy = int(x + k * np.cos(ang)) % N, int(y + k * np.sin(ang)) % N
            m[yy, xx] = 1
    m = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.6))).astype(np.float32)[..., None] / 255
    save(name, a * (1 - m * 0.9) + np.array(hi) * 1.25 * m * 0.9)


def walnut():
    """Old walnut: long dark grain lines with figure, a worn varnish sheen in the middle."""
    ys, xs = np.mgrid[0:N, 0:N].astype(np.float32) / N
    warp = fbm(cells=4, octaves=4, seed=7) * 3.5
    rings = np.sin((xs * 22 + warp) * np.pi * 2) * 0.5 + 0.5
    fine = fbm(cells=128, octaves=2, seed=8)
    fine = np.repeat(fine[:, :1], N, 1) * 0.0 + np.tile(fbm(cells=128, octaves=1, seed=9)[0:1, :], (N, 1))   # straight pores along y
    t = np.clip(rings ** 1.8 * 0.6 + fine * 0.35 + fbm(cells=8, seed=10) * 0.25, 0, 1)[..., None]
    lo, hi = np.array([0.12, 0.07, 0.04]), np.array([0.38, 0.23, 0.13])
    save("walnut025.png", lo + (hi - lo) * t)


def main():
    os.makedirs(OUT, exist_ok=True)
    knit(); scarf(); walnut()
    leather("leather025.png", (0.3, 0.19, 0.1), (0.58, 0.4, 0.24), 30)
    leather("bootleather025.png", (0.08, 0.055, 0.04), (0.26, 0.18, 0.12), 40, scuffs=70)
    print("wrote knit025, scarf025, leather025, bootleather025, walnut025")


if __name__ == "__main__":
    main()
