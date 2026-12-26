"""SCP-140's Daeva warriors (game/assets/annex/npc/w140.jpg): CB's Class-D texture with the uniform painted out.
Tunic of dark red-brown weave with a bronze-coloured hem, bare legs bound with leather straps, tattooed bronze skin.
Run: python tools/annex_assets/skin140.py"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.environ.get("CB_NPCS", os.path.join(R, "SCP - Containment Breach v1.3.11", "GFX", "npcs"))
OUT = os.path.join(R, "game", "assets", "annex", "npc")
a = np.asarray(Image.open(os.path.join(SRC, "classd1.jpg")).convert("RGB")).astype(np.float32) / 255
H, W = a.shape[:2]; ys, xs = np.mgrid[0:H, 0:W]; rng = np.random.default_rng(140)
def blur(x, r): return np.asarray(Image.fromarray((np.clip(x, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))) / 255.0
k = W / 900.0
lum = a.mean(-1); sm = blur(lum, 9 * k)                       # wide blur: logo, lettering and buttons go
shirt = ((xs < 360 * k) & (ys < 312 * k)) | ((xs < 356 * k) & (ys >= 312 * k) & (ys < 432 * k)) | ((xs < 300 * k) & (ys >= 432 * k) & (ys < 632 * k) & ~((ys > 614 * k) & (xs > 256 * k))) | ((xs < 356 * k) & (ys >= 432 * k) & (ys < 472 * k) & (a[..., 0] - a[..., 2] > 0.3))
legs = (xs > 340 * k) & (ys < 395 * k) & ~shirt
orange = (a[..., 0] - a[..., 2] > 0.16)
grow = blur(orange.astype(np.float32), 5 * k) > 0.35          # closes the holes the print left
def put(mask, col):
    global a
    w = blur(mask.astype(np.float32), 1.2)[..., None]; a = a * (1 - w) + np.clip(col, 0, 1) * w
weave = 1 + 0.05 * rng.standard_normal((H, W)) + 0.07 * np.sin(ys * 1.9) * np.sin(xs * 1.9)
put(shirt & grow, np.array([0.34, 0.13, 0.09]) * (0.45 + 1.25 * sm * weave)[..., None])
skin = np.array([0.52, 0.34, 0.23])
put(legs & grow, skin * (0.42 + 1.35 * blur(lum, 5 * k) * (1 + 0.03 * rng.standard_normal((H, W))))[..., None])
# leather straps wound round the shins, and hide at the hip
band = legs & grow & (ys > 215 * k) & (((ys / k + 0.35 * xs / k) % 27) < 12)
put(band, np.array([0.17, 0.1, 0.06]) * (0.7 + 0.8 * sm)[..., None])
put(legs & grow & (ys < 95 * k), np.array([0.2, 0.12, 0.08]) * (0.6 + 0.9 * sm * weave)[..., None])
# bronze hem on the tunic, and a stepped border above it
for y0 in (262, 578):
    put(shirt & grow & (np.abs(ys - y0 * k) < 7 * k), np.array([0.46, 0.33, 0.14]) * weave[..., None])
    put(shirt & grow & (np.abs(ys - (y0 - 17) * k + 5 * k * np.sign(np.sin(xs / (5 * k)))) < 2.5 * k), np.array([0.46, 0.33, 0.14]) * weave[..., None])
# head, arms and hands: weathered bronze skin
head = ((ys > 612 * k) & (xs > 258 * k)) | ((ys > 400 * k) & (xs > 480 * k)) | ((xs > 300 * k) & (ys > 432 * k) & (ys < 620 * k)) | ((ys > 805 * k) & (xs < 232 * k))
skull = (ys > 405 * k) & (ys < 830 * k) & (xs > 258 * k) & (lum > 0.3)      # shaved temples are grey, not pink
flesh = head & ~shirt & (((a[..., 0] - a[..., 2] > 0.03) & (lum > 0.13)) | skull)
put(flesh, a * np.array([0.68, 0.56, 0.46]))
# tattoos: three lines under each eye, a stepped band over the brow, rings round the arms
im = Image.new("L", (W, H), 0); d = ImageDraw.Draw(im); c = 580
for s in (-1, 1):
    for j in range(3): d.line([((c + s * (26 + j * 11)) * k, 714 * k), ((c + s * (28 + j * 11)) * k, (752 - j * 6) * k)], fill=220, width=int(3 * k) + 1)
pts = []
for i in range(17): x = c - 64 + i * 8; pts += [(x * k, (662 - 7 * (i % 2)) * k), ((x + 8) * k, (662 - 7 * (i % 2)) * k)]
d.line(pts, fill=210, width=int(3 * k) + 1); d.line([((c - 66) * k, 670 * k), ((c + 72) * k, 670 * k)], fill=210, width=int(2 * k) + 1)
for (x0, x1) in ((340, 400), (404, 442), (680, 784), (790, 888)):
    for y in (482, 492, 540): d.line([(x0 * k, y * k), (x1 * k, y * k)], fill=200, width=int(4 * k))
t = np.asarray(im.filter(ImageFilter.GaussianBlur(0.9))) / 255.0 * flesh
a = a * (1 - 0.8 * t[..., None]) + np.array([0.1, 0.07, 0.09]) * 0.8 * t[..., None]
Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "w140.jpg"), quality=92)
