"""SCP-024's studio textures (game/assets/annex): red velvet curtain folds, theatre-seat rows, red/white
hazard stripes for the swinging hammers, and the glossy stage floor. Procedural.

Run with plain python (numpy + Pillow): python tools/annex_assets/scp024.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
S = 512
r = np.random.default_rng(24)


def save(name, a):
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name))


def curtain():
    xs = np.linspace(0, 1, S)[None, :].repeat(S, 0)
    folds = 0.55 + 0.45 * np.sin(xs * np.pi * 2 * 6 + np.sin(xs * 17) * 0.6) ** 2
    nap = r.normal(0, 1, (S, S))
    nap = np.asarray(Image.fromarray(((nap - nap.min()) / np.ptp(nap) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))).astype(np.float32) / 255
    t = folds * (0.9 + 0.2 * nap)
    save("curtain024.png", np.stack([150 * t + 20, 18 * t + 4, 26 * t + 6], -1))


def seats():
    """One row of theatre seats along x (8 per texture): red plush backs, dark gaps."""
    img = Image.new("RGB", (S, 128), (20, 16, 16))
    d = ImageDraw.Draw(img)
    w = S / 8
    for k in range(8):
        x = k * w
        d.rounded_rectangle([x + 4, 6, x + w - 4, 122], 14, fill=(128, 22, 28))
        d.rounded_rectangle([x + 12, 18, x + w - 12, 110], 10, fill=(150, 30, 36))
        d.text((x + w / 2 - 6, 96), str(k + 1), fill=(220, 190, 120))
    a = np.asarray(img).astype(np.float32)
    a *= (0.9 + 0.2 * r.random((128, S, 1)))
    save("seats024.png", a)


def stripes():
    img = Image.new("RGB", (256, 256), (230, 228, 220))
    d = ImageDraw.Draw(img)
    for k in range(-4, 12):
        x = k * 40
        d.polygon([(x, 0), (x + 20, 0), (x + 20 + 256, 256), (x + 256, 256)], fill=(200, 30, 30))
    a = np.asarray(img).astype(np.float32) * (0.9 + 0.15 * r.random((256, 256, 1)))
    save("stripes024.png", a)


def stage():
    """Glossy black stage boards with faint tape marks."""
    a = np.zeros((S, S, 3), np.float32) + 58
    for y in range(0, S, 64):
        a[y:y + 2] = 10
    n = r.random((S, S, 1)) * 10
    a += n
    img = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    for _ in range(6):
        x, y = r.integers(0, S, 2)
        d.line([x, y, x + 40, y], fill=(200, 180, 40), width=5)
        d.line([x, y, x, y + 40], fill=(200, 180, 40), width=5)
    img.save(os.path.join(OUT, "stage024.png"))


curtain(); seats(); stripes(); stage()
print("wrote curtain024, seats024, stripes024, stage024")
