"""SCP-090's faces (user 2026-12-17: per the article it isn't coloured like a Rubik's cube - every face is etched with
glowing white markings). etch090_0..5.png: one 128 px tile per face family, black stone-like plastic with a glowing
white sigil cut into it. Each face has its own sigil, so the cube can still be told apart and solved.
Run: python etch090.py
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).parent / "../../game/assets/annex"
N = 128
rng = np.random.default_rng(90)


def base():
    a = rng.normal(0, 1, (N, N)).astype(np.float32)
    a = np.asarray(Image.fromarray(((a - a.min()) / (a.max() - a.min()) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255
    v = 0.05 + 0.04 * a
    im = np.dstack([v, v, v * 1.05])
    return im


def sigil(k, d):
    c, r = N / 2, N * 0.32
    w = 5
    if k == 0:   # a ring with a point at its heart
        d.ellipse((c - r, c - r, c + r, c + r), outline=255, width=w); d.ellipse((c - 7, c - 7, c + 7, c + 7), fill=255)
    elif k == 1:   # a triangle, a bar through it
        pts = [(c, c - r), (c + r * 0.9, c + r * 0.7), (c - r * 0.9, c + r * 0.7), (c, c - r)]
        d.line(pts, fill=255, width=w, joint="curve"); d.line((c - r, c + 4, c + r, c + 4), fill=255, width=w)
    elif k == 2:   # three waves
        for j in (-1, 0, 1):
            pts = [(c - r + t * 2 * r / 30, c + j * 22 + 8 * np.sin(t / 30 * 2 * np.pi * 1.5)) for t in range(31)]
            d.line(pts, fill=255, width=w)
    elif k == 3:   # a cross in a square, corners cut
        d.rectangle((c - r, c - r, c + r, c + r), outline=255, width=w); d.line((c, c - r, c, c + r), fill=255, width=w); d.line((c - r, c, c + r, c), fill=255, width=w)
    elif k == 4:   # a spiral
        pts = [(c + (3 + t * 1.15) * np.cos(t * 0.32), c + (3 + t * 1.15) * np.sin(t * 0.32)) for t in range(34)]
        d.line(pts, fill=255, width=w)
    else:   # an eye: two arcs and a slit
        d.arc((c - r, c - r * 0.9, c + r, c + r * 1.1), 200, 340, fill=255, width=w)
        d.arc((c - r, c - r * 1.1, c + r, c + r * 0.9), 20, 160, fill=255, width=w)
        d.line((c, c - 14, c, c + 14), fill=255, width=w)


for k in range(6):
    L = Image.new("L", (N, N), 0)
    sigil(k, ImageDraw.Draw(L))
    line = np.asarray(L, np.float32) / 255
    glow = np.asarray(L.filter(ImageFilter.GaussianBlur(6)), np.float32) / 255
    im = base()
    g = np.clip(line + glow * 1.4, 0, 1)[..., None]
    im = im * (1 - g) + np.array([0.95, 0.97, 1.0]) * g
    # a thin bevel round the tile so the faces read as separate pieces
    im[:3, :] *= 0.4; im[-3:, :] *= 0.4; im[:, :3] *= 0.4; im[:, -3:] *= 0.4
    Image.fromarray((np.clip(im, 0, 1) * 255).astype(np.uint8)).save(OUT / f"etch090_{k}.png")
print("wrote etch090_0..5.png")
