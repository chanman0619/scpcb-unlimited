"""What SCP-198 makes of a stomach: a floor stain for each thing that can be in it (Hand198.In), all but the spit.
Usage: python tools/annex_assets/puke198.py  -> game/assets/annex/puke198_<n>.png"""
import os
import numpy as np
from PIL import Image
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets", "annex"); N = 512
# number in Hand198.In: colour, second colour, how thick (lumps, edge), froth, how much of the second shows
KINDS = {1: ((150, 140, 100), (176, 160, 96), .12, .25, .5), 2: ((74, 6, 5), (32, 2, 3), .35, .05, .5), 3: ((128, 126, 22), (176, 152, 38), .3, .2, .6), 4: ((140, 152, 92), (196, 198, 142), .95, .3, .6),
         5: ((172, 134, 34), (196, 168, 84), .08, .35, .4), 6: ((56, 33, 13), (92, 58, 24), 1.0, .02, .6), 7: ((148, 58, 52), (206, 158, 150), .4, .8, .6), 8: ((112, 122, 34), (176, 180, 98), .9, .3, .7), 9: ((112, 52, 32), (150, 98, 58), .15, .3, .5)}
yy, xx = np.mgrid[0:N, 0:N] / (N / 2.0) - 1

def noise(r, cells, octaves=4):
    out = np.zeros((N, N)); amp = 1.0; tot = 0
    for _ in range(octaves):
        g = r.random((cells + 2, cells + 2)); u = np.linspace(0, cells, N, endpoint=False); i = u.astype(int); f = u - i; f = f * f * (3 - 2 * f)
        a = g[np.ix_(i, i)] * (1 - f)[None, :] + g[np.ix_(i, i + 1)] * f[None, :]; b = g[np.ix_(i + 1, i)] * (1 - f)[None, :] + g[np.ix_(i + 1, i + 1)] * f[None, :]
        out += amp * (a * (1 - f)[:, None] + b * f[:, None]); tot += amp; amp *= .5; cells *= 2
    return out / tot

def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

for k, (c0, c1, thick, froth, mix) in KINDS.items():
    r = np.random.default_rng(1980 + k)
    # the height of it: a pool, tongues thrown outward, drops round it
    warp = (noise(r, 5) - .5) * .55; ang = np.arctan2(yy, xx); rad = np.hypot(xx * 1.05, yy * .92) + warp
    h = .5 - rad
    for _ in range(int(17 - 6 * thick)):
        a = r.uniform(0, 2 * np.pi); ln = r.uniform(.45, .82); w = r.uniform(.03, .075); along = xx * np.cos(a) + yy * np.sin(a); off = np.abs(-xx * np.sin(a) + yy * np.cos(a) + .04 * np.sin(along * 9 + a)); ww = w * (1 - .55 * np.clip(along / ln, 0, 1)); tip = np.hypot(along - ln, off)
        h = np.maximum(h, np.where((along > 0) & (along < ln), (ww - off) * 1.5, -1)); h = np.maximum(h, (w * .95 - tip) * 1.5)
    for _ in range(int(120 - 60 * thick)):
        a = r.uniform(0, 2 * np.pi); d = min(.94, .5 + abs(r.normal(0, .22))); s = r.uniform(.004, .02) * (1.4 if r.random() < .15 else 1); h = np.maximum(h, (s - np.hypot(xx - d * np.cos(a), yy - d * np.sin(a))) * 1.6)
    body = smooth(0, .03 + .02 * (1 - thick), h); depth = smooth(0, .3, h)
    n1 = noise(r, 9); n2 = noise(r, 30); relief = np.clip(h, 0, .16) * (1.2 + thick) + (n1 - .5) * .10 * thick * body + (n2 - .5) * .035 * (.3 + thick) * body
    # lumps
    lump = np.zeros((N, N))
    for _ in range(int(20 + 150 * thick)):
        a = r.uniform(0, 2 * np.pi); d = abs(r.normal(0, .3)); s = r.uniform(.008, .034) * (.6 + .6 * thick); x, y = d * np.cos(a), d * np.sin(a); e = r.uniform(.6, 1.5); t = r.uniform(0, np.pi); dx, dy = xx - x, yy - y; q = np.hypot((dx * np.cos(t) + dy * np.sin(t)) * e, (-dx * np.sin(t) + dy * np.cos(t)) / e) / s; lump = np.maximum(lump, np.sqrt(np.clip(1 - q * q, 0, 1)) * s)
    lump *= smooth(0, .05, h); relief = relief + lump * 1.6
    # froth: small rings near the rim
    fr = np.zeros((N, N)); rim = smooth(0, .05, h) * (1 - smooth(.08, .2, h))
    for _ in range(int(900 * froth)):
        x, y = r.uniform(-.85, .85, 2); s = r.uniform(.005, .017); i, j = int((y + 1) * N / 2), int((x + 1) * N / 2); m = 6
        if h[i, j] < .01: continue
        sl = np.s_[max(0, i - m):i + m, max(0, j - m):j + m]; q = np.hypot(xx[sl] - x, yy[sl] - y) / s; fr[sl] = np.maximum(fr[sl], np.exp(-((q - .8) / .25) ** 2) * (.35 + .65 * rim[i, j]) + .3 * (q < .8))
    gy, gx = np.gradient(relief); sc = N / 2 * .55; nx, ny = -gx * sc, -gy * sc; nz = 1 / np.sqrt(nx * nx + ny * ny + 1); nx, ny = nx * nz, ny * nz
    L = np.array([-.45, -.55, .7]); L /= np.linalg.norm(L); dif = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1); H = L + np.array([0, 0, 1]); H /= np.linalg.norm(H); spec = np.clip(nx * H[0] + ny * H[1] + nz * H[2], 0, 1) ** 46
    m = np.clip(smooth(.38, .68, n1 * .6 + n2 * .4) * mix * 1.3 + (lump > .001) * .3, 0, 1)[..., None]; col = np.array(c0) * (1 - m) + np.array(c1) * m; col = col * (1.12 - .42 * depth * (.6 + .4 * (1 - thick)))[..., None]
    col = col * (.45 + .72 * dif)[..., None] + 175 * (spec * (.35 + .3 * (1 - thick)) * body)[..., None]; col = col * (1 - .6 * np.clip(fr, 0, 1)[..., None]) + (np.array(c1) * .5 + 118) * .6 * np.clip(fr, 0, 1)[..., None]
    al = body * (.62 + .36 * np.clip(depth * 1.5 + thick * .6, 0, 1)); al = np.maximum(al, np.clip(fr, 0, 1) * body * .8); al *= 1 - smooth(.93, .99, np.maximum(np.abs(xx), np.abs(yy)))
    Image.fromarray(np.dstack([np.clip(col, 0, 255), al * 255]).astype(np.uint8), "RGBA").save(os.path.join(OUT, f"puke198_{k}.png"), optimize=True)
