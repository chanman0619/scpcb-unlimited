"""SCP-046: the Class-D who lay down in front of the cutting. Still breathing, barely - and already going, the way its
victims do ("decomposition" while they lie there euphoric). A slight decay on CB's Class-D texture:
  - skin: sallow, grey-green, blotchy purple-grey mottling (livor) in the low places, dark around the eyes and lips,
    a few weeping patches
  - jumpsuit: grass and soil stains, damp darkening where he's lain, fine root-hair marks
Starts from CB's classd1.jpg. Run: python tools/annex_assets/d046.py  (writes game/assets/annex/d046.png)
"""
import os
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CB = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX")
OUT = os.path.join(ROOT, "game", "assets", "annex", "d046.png")


def blobs(rng, H, W, n, rmin, rmax, blur):
    m = Image.new("L", (W, H), 0)
    from PIL import ImageDraw
    d = ImageDraw.Draw(m)
    for _ in range(n):
        x, y, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(rmin, rmax)
        d.ellipse([x - r, y - r * rng.uniform(0.6, 1.4), x + r, y + r * rng.uniform(0.6, 1.4)], fill=int(rng.uniform(120, 255)))
    return np.asarray(m.filter(ImageFilter.GaussianBlur(blur))).astype(np.float32) / 255.0


def main():
    src = Image.open(os.path.join(CB, "npcs", "classd1.jpg")).convert("RGB")
    a = np.asarray(src).astype(np.float32) / 255.0
    H, W, _ = a.shape
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx, mn = a.max(-1), a.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    ys, xs = np.mgrid[0:H, 0:W] / np.array([H, W]).reshape(2, 1, 1)
    rng = np.random.default_rng(46)

    orange = (r > 0.35) & (r > g * 1.25) & (g > b) & (sat > 0.5)
    region_skin = ((ys > 0.45) & (xs > 0.28)) | ((ys > 0.88) & (xs < 0.28))
    skin = region_skin & (r > b + 0.03) & (lum > 0.12)
    out = a.copy()

    # skin: sallow grey-green, the original shading kept; mottled livor; darker round the eyes and mouth
    rel = np.clip(lum / max(float(lum[skin].mean()), 1e-3), 0.4, 1.3)[..., None]
    sallow = np.array([0.56, 0.57, 0.45]) * rel
    mott = blobs(rng, H, W, 220, 6, 24, 5)[..., None]
    sallow = sallow * (1 - 0.5 * mott) + np.array([0.36, 0.28, 0.34]) * 0.5 * mott * rel
    weep = blobs(rng, H, W, 25, 3, 7, 1.5)[..., None]
    sallow = sallow * (1 - 0.25 * weep) + np.array([0.5, 0.48, 0.25]) * 0.25 * weep
    dark_feat = np.clip(0.55 - lum, 0, 0.55)[..., None] / 0.55
    sallow = sallow * (1 - 0.3 * dark_feat)
    m = np.asarray(Image.fromarray((skin * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)[..., None] / 255.0
    blend = 0.85   # "slight": a little of the living colour left
    out = out * (1 - m * blend) + np.clip(sallow, 0, 1) * m * blend

    # the jumpsuit: grass and soil stains, damp darkening, fine root marks
    suit = orange[..., None].astype(np.float32)
    grass = blobs(rng, H, W, 70, 8, 30, 6)[..., None]
    soil = blobs(rng, H, W, 50, 6, 26, 5)[..., None]
    damp = blobs(rng, H, W, 20, 40, 90, 20)[..., None]
    o = out.copy()
    o = o * (1 - 0.5 * grass) + np.array([0.28, 0.35, 0.12]) * 0.5 * grass
    o = o * (1 - 0.45 * soil) + np.array([0.22, 0.16, 0.1]) * 0.45 * soil
    o = o * (1 - 0.25 * damp)
    roots = np.zeros((H, W), np.float32)
    for _ in range(90):
        y, x = rng.uniform(0, H), rng.uniform(0, W)
        ang = rng.uniform(0, 2 * np.pi)
        for _ in range(int(rng.uniform(10, 40))):
            ang += rng.normal(0, 0.5)
            y += np.sin(ang) * 1.6; x += np.cos(ang) * 1.6
            roots[int(y) % H, int(x) % W] = 1
    roots = np.asarray(Image.fromarray((roots * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32)[..., None] / 255.0
    o = o * (1 - 0.35 * roots) + np.array([0.3, 0.32, 0.18]) * 0.35 * roots
    out = out * (1 - suit) + o * suit

    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(OUT)
    print("wrote", OUT, "skin", int(skin.sum()), "suit", int(orange.sum()))


if __name__ == "__main__":
    main()
