"""SCP-041 (the Thought-Broadcasting Patient): his skin texture for CB's Class-D model.

The article: "a male human ... suffering from irreversible damage to his central nervous system", in "a persistent
vegetative state", kept alive by "a respirator", "a biventricular pacemaker" and "a naso-gastric tube". Nothing about
his looks, so: a long-term bed-bound patient.
  - skin -> pallid and sallow (years indoors), darker hollows kept from the original shading
  - hair -> cropped short, mousy (easier nursing), stubble
  - shirt + trousers -> a washed-out blue hospital gown with a small diamond print; no lettering, no logo

Starts from CB's janitor.jpg (the same UV layout as classd.b3d), as robert014.py does.
Run with plain python (numpy + Pillow): python tools/annex_assets/patient041.py
Writes game/assets/annex/patient041.png.
"""
import os
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CB = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX")
OUT = os.path.join(ROOT, "game", "assets", "annex", "patient041.png")


def main():
    src = Image.open(os.path.join(CB, "npcs", "janitor.jpg")).convert("RGB")
    a = np.asarray(src).astype(np.float32) / 255.0
    H, W, _ = a.shape
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx, mn = a.max(-1), a.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)

    blue = (b > r + 0.06) & (b > g - 0.02) & (sat > 0.18)              # shirt and trousers
    skin = (r > g) & (g > b * 0.9) & (r - b > 0.12) & (lum > 0.32) & ~blue
    hair = (r >= b) & (lum < 0.38) & (lum > 0.08) & ~blue & ~skin
    ys, xs = np.mgrid[0:H, 0:W] / np.array([H, W]).reshape(2, 1, 1)
    head = (ys > 0.42) & (xs > 0.28) & (xs < 0.97)
    hair &= head
    skin |= head & (r > b + 0.08) & (lum > 0.25) & ~hair

    out = a.copy()

    # the gown: folds from the smoothed luminance, lettering/logo blurred away, a faint diamond print
    smooth = np.asarray(src.convert("L").filter(ImageFilter.MedianFilter(31)).filter(ImageFilter.GaussianBlur(5))).astype(np.float32) / 255.0
    fold = np.clip(smooth / max(float(smooth[blue].mean()), 1e-3), 0.62, 1.25)[..., None]
    yy, xx = np.mgrid[0:H, 0:W]
    diamond = ((np.abs((xx % 22) - 11) + np.abs((yy % 22) - 11)) < 3).astype(np.float32)[..., None]
    gown = np.array([0.6, 0.7, 0.74]) * fold * (1 - diamond * 0.22) + diamond * np.array([0.02, 0.04, 0.08]) * -1
    out[blue] = np.clip(gown, 0, 1)[blue]

    # hair: cropped, mousy, thin over the scalp
    out[hair] = (np.array([0.27, 0.22, 0.17]) * np.clip(lum / 0.25, 0.7, 1.25)[..., None])[hair]

    # skin: pale and sallow, keep the original shading (hollows read deeper when it's paler)
    rel = np.clip(lum / max(float(lum[skin].mean()), 1e-3), 0.45, 1.3)[..., None]
    pale = np.array([0.8, 0.72, 0.62]) * rel
    hollow = np.clip(1.0 - rel, 0, 0.5) * np.array([0.1, 0.05, 0.12])   # bluish-grey in the shadows
    pale = np.clip(pale - hollow, 0, 1)
    m = np.asarray(Image.fromarray((skin * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)[..., None] / 255.0
    out = out * (1 - m) + pale * m

    # stubble on the lower face of the head block (darker speckle on skin in the jaw rows)
    rng = np.random.default_rng(41)
    speck = (rng.random((H, W)) < 0.18) & skin & head & (ys > 0.78)
    out[speck] *= 0.82

    img = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8))
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img.save(OUT)
    print("wrote", OUT, "skin", int(skin.sum()), "hair", int(hair.sum()), "gown", int(blue.sum()))


if __name__ == "__main__":
    main()
