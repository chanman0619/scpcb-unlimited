"""Blank document templates in CB's style (game/assets/annex/doc_*.png).

doc_template.png: CB's SCP document page (GFX/items/doc173.jpg, CC BY-SA 3.0): its SCP header,
field captions, rule line and CONFIDENTIAL footer, with the body and the field values replaced by
generated paper in the same tone and grunge.
doc_paper.png:    the generated paper alone (typed logs, notes).

Run: python doctemplate.py <CB install dir> <outdir>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

CB = Path(sys.argv[1] if len(sys.argv) > 1 else "../../SCP - Containment Breach v1.3.11")
OUT = Path(sys.argv[2] if len(sys.argv) > 2 else "../../game/assets/annex")

src = Image.open(CB / "GFX" / "items" / "doc173.jpg").convert("RGB")
a = np.asarray(src).astype(np.float32)
H, W = a.shape[:2]
rng = np.random.default_rng(173)


def noise(h, w, cells, octaves, seed):
    r = np.random.default_rng(seed)
    out = np.zeros((h, w)); amp = 1.0; tot = 0.0; c = cells
    for _ in range(octaves):
        g = r.random((c + 1, int(c * w / h) + 2))
        img = Image.fromarray((g * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        out += amp * np.asarray(img) / 255; tot += amp; amp *= 0.5; c *= 2
    return out / tot


def paper(h, w, seed):
    """Light grey paper like CB's documents: soft blotches, grain, faint creases and stains."""
    n = noise(h, w, 4, 5, seed)
    base = 236 + (n - 0.5) * 22
    grain = np.random.default_rng(seed + 1).normal(0, 3.2, (h, w))
    img = np.clip(base + grain, 0, 255)
    im = Image.fromarray(img.astype(np.uint8)).convert("RGB")
    d = ImageDraw.Draw(im, "RGBA")
    r = np.random.default_rng(seed + 2)
    for _ in range(6):   # faint creases
        x0, y0 = r.uniform(0, w), r.uniform(0, h)
        x1, y1 = x0 + r.uniform(-300, 300), y0 + r.uniform(-300, 300)
        d.line((x0, y0, x1, y1), fill=(150, 150, 150, 28), width=1)
    for _ in range(3):   # stains
        cx, cy, rr = r.uniform(0, w), r.uniform(0, h), r.uniform(20, 70)
        d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), outline=(160, 150, 130, 30), width=2)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(0.4))).astype(np.float32)


def feather_paste(dst, patch, y0, x0, f=6):
    h, w = patch.shape[:2]
    m = np.ones((h, w), np.float32)
    for i in range(f):
        t = (i + 1) / (f + 1)
        m[i, :] = np.minimum(m[i, :], t); m[-1 - i, :] = np.minimum(m[-1 - i, :], t)
        m[:, i] = np.minimum(m[:, i], t); m[:, -1 - i] = np.minimum(m[:, -1 - i], t)
    region = dst[y0:y0 + h, x0:x0 + w]
    dst[y0:y0 + h, x0:x0 + w] = region * (1 - m[..., None]) + patch * m[..., None]


page = a.copy()
sheet = paper(H, W, 5)
# body: between the header's rule (y ~108) and the footer's line (y ~742)
feather_paste(page, sheet[112:740, 4:577], 112, 4, 4)
# field values: right of the captions
feather_paste(page, sheet[6:100, 472:578], 6, 472, 5)
Image.fromarray(page.clip(0, 255).astype(np.uint8)).save(OUT / "doc_template.png")
print("wrote doc_template.png")
Image.fromarray(paper(H, W, 9).clip(0, 255).astype(np.uint8)).save(OUT / "doc_paper.png")
print("wrote doc_paper.png")
