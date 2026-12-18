"""SCP-082 Fernand's court dress (game/assets/annex/npc/royal082.jpg): CB's Class-D texture with the orange jumpsuit
recoloured - a crimson velvet coat (the top, x < 420 px, with a gold band at its hem) over cream breeches (the rest) -
on the janitor's heavy, bearded face and arms. Run: python tools/annex_assets/skin082.py
"""
import os
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
NPCS = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "npcs")
a = np.asarray(Image.open(os.path.join(NPCS, "classd1.jpg")).convert("RGB")).astype(np.float32)
jan = np.asarray(Image.open(os.path.join(NPCS, "janitor.jpg")).convert("RGB").resize((a.shape[1], a.shape[0]))).astype(np.float32)
h, w, _ = a.shape
r_, g_, b_ = a[..., 0], a[..., 1], a[..., 2]
orange = ((r_ > g_ * 1.25) & (g_ > b_ * 1.3) & (r_ - b_ > 60)).astype(np.float32)
orange = np.asarray(Image.fromarray((orange * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)[..., None] / 255
# the janitor's skin (face, arms, hands) wherever the Class-D texture isn't jumpsuit
base = a * orange + jan * (1 - orange)
lum = a.mean(-1, keepdims=True) / 255
xs = np.arange(w)[None, :, None] * 1024 / w; ys = np.arange(h)[:, None, None] * 1024 / h
coat = ((xs < 420) & (ys < 720)).astype(np.float32)
hem = ((xs < 420) & (ys > 690) & (ys < 720)).astype(np.float32)
crimson = np.clip(lum * 1.7, 0, 1.2) * np.array([150, 18, 28])
cream = np.clip(lum * 2.2, 0, 1.2) * np.array([212, 200, 170])
gold = np.clip(lum * 2.4, 0, 1.25) * np.array([200, 155, 60])
cloth = crimson * coat * (1 - hem) + gold * hem + cream * (1 - coat)
out = base * (1 - orange) + cloth * orange
# (user 2026-12-17: "model this scp more") the court dress dressed up: the SCP logo and the back's CLASS D lettering
# painted out, a royal-blue sash (the grand cordon) across the chest, gold buttons and frogging, a star on the breast,
# and a dark beard on the face. Coordinates are in the 1024 px layout of classd1.jpg (front of the shirt top left,
# back below it, the face bottom middle).
from PIL import ImageDraw
S = w / 1024
def fill_from(img, box, src_box, feather=14):
    """Copies a patch of cloth over a print, its edges feathered so no seam shows."""
    x0, y0, x1, y1 = [int(v * S) for v in box]; sx, sy = int(src_box[0] * S), int(src_box[1] * S)
    hh, ww = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:hh, 0:ww]
    m = np.clip(np.minimum.reduce([xx, yy, ww - 1 - xx, hh - 1 - yy]) / (feather * S), 0, 1)[..., None]
    img[y0:y1, x0:x1] = img[sy:sy + hh, sx:sx + ww] * m + img[y0:y1, x0:x1] * (1 - m)
fill_from(out, (95, 70, 215, 175), (235, 150))       # the SCP logo (left breast), from right of the buttons
fill_from(out, (75, 435, 355, 560), (75, 565), 22)   # CLASS D on the back, from just below it
shade = np.clip(lum * 1.6, 0.35, 1.15)
paint = Image.new("RGBA", (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(paint)
def P(x, y): return (x * S, y * S)
# the sash: left shoulder to right hip, gold-edged
d.line([P(330, 30), P(70, 330)], fill=(212, 175, 70, 255), width=int(58 * S))
d.line([P(330, 30), P(70, 330)], fill=(28, 52, 140, 255), width=int(46 * S))
d.line([P(90, 30), P(330, 330)], fill=(0, 0, 0, 0), width=1)
# gold frogging and buttons down the front
for y in (95, 140, 190, 240, 285):
    d.line([P(170, y), P(262, y)], fill=(205, 165, 65, 255), width=int(7 * S))
    for x in (168, 264): d.ellipse([P(x - 9, y - 9), P(x + 9, y + 9)], fill=(225, 190, 80, 255))
# the star of an order on the left breast
import math
cx, cy, R, r = 120, 200, 30, 12
pts = [P(cx + (R if k % 2 == 0 else r) * math.sin(k * math.pi / 8), cy - (R if k % 2 == 0 else r) * math.cos(k * math.pi / 8)) for k in range(16)]
d.polygon(pts, fill=(230, 215, 170, 255)); d.ellipse([P(cx - 9, cy - 9), P(cx + 9, cy + 9)], fill=(160, 25, 35, 255))
pa = np.asarray(paint).astype(np.float32)
alpha = pa[..., 3:4] / 255
out = out * (1 - alpha) + pa[..., :3] * shade * alpha
# the beard: a dark, coarse growth over the jaw and chin of the face (and the sides of the face pieces)
yy, xx = np.mgrid[0:h, 0:w] / S
beard = np.exp(-(((xx - 650) / 95) ** 2 + ((yy - 905) / 45) ** 2)) + 0.6 * np.exp(-(((xx - 650) / 120) ** 2 + ((yy - 860) / 25) ** 2)) * ((yy > 875) | (np.abs(xx - 650) > 45))
beard = np.clip(beard * 1.4, 0, 1)[..., None] * (0.75 + 0.25 * np.random.default_rng(82).random((h, w, 1)))
out = out * (1 - beard * 0.85) + np.array([48, 34, 26]) * beard * 0.85
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(os.path.join(ROOT, "game", "assets", "annex", "npc", "royal082.jpg"), quality=92)
print("wrote royal082.jpg")
