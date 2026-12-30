"""Skins for the 178-187 batch, from CB's classd1/classd3 (classd.b3d layout), the 900-unit coordinates measured on the sheet:
  lucky181.jpg   SCP-181: sandy hair, a grin
  rider182.jpg   SCP-182: a grey jersey and dark trousers (nothing printed on them), grey hair, old scars on head, neck, arms and hands
python tools/annex_assets/skins181.py -> game/assets/annex/npc/"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import npcvariants as nv
SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "SCP - Containment Breach v1.3.11", "GFX", "npcs")
load = lambda n: np.asarray(Image.open(os.path.join(SRC, n)).convert("RGB"), np.float32) / 255
save = lambda a, n: (Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(os.path.join(nv.OUT, n), quality=93), print(n))
K = 1024 / 900; rng = np.random.default_rng(181); yy, xx = np.mgrid[0:1024, 0:1024] / K
def soft(poly, blur): im = Image.new("L", (1024, 1024)); ImageDraw.Draw(im).polygon([(x * K, y * K) for x, y in poly], fill=255); return np.asarray(im.filter(ImageFilter.GaussianBlur(blur * K)), np.float32) / 255
def strands(lo, hi, seed, vert=True):
    r = np.random.default_rng(seed).random((1024, 1024)); im = Image.fromarray((r * 255).astype(np.uint8)); a = np.asarray(im.resize((1024, 64) if vert else (64, 1024)).resize((1024, 1024), Image.BICUBIC), np.float32) / 255
    return lo + (hi - lo) * np.clip((a - .5) * 2.6 + .5, 0, 1)
# scalp: the cap at the top, the sides round behind the ears, a hairline over the brow
CAP = [(488, 500), (510, 425), (580, 405), (648, 425), (670, 500), (662, 612), (655, 640), (628, 632), (580, 626), (530, 632), (500, 642), (492, 612)]
SIDEL = [(255, 610), (495, 610), (498, 660), (470, 676), (440, 676), (414, 690), (404, 742), (260, 748)]; SIDER = [(655, 610), (895, 610), (895, 748), (762, 742), (750, 690), (716, 676), (680, 676), (650, 660)]
def hair(a, col, seed, dens=1.0):
    m = np.clip(soft(CAP, 4) + soft(SIDEL, 5) + soft(SIDER, 5), 0, 1) * dens; s = strands(.55, 1.25, seed)[..., None]; return a * (1 - m[..., None]) + np.array(col) * s * m[..., None]
def warp(a, dx, dy): X = np.clip((xx * K + dx * K), 0, 1023).astype(int); Y = np.clip((yy * K + dy * K), 0, 1023).astype(int); return a[Y, X]
def lucky():
    a = load("classd1.jpg"); u = (xx - 580) / 40; g = np.exp(-((yy - 764) / 17) ** 2) * (np.abs(u) < 1.5); a = warp(a, -u * 5.5 * g * np.exp(-(u / .9) ** 2), 9.5 * np.clip(u * u, 0, 1.2) * g * np.exp(-np.clip(np.abs(u) - 1, 0, 9) * 5) - 2.5 * g)
    a = hair(a, (.42, .29, .15), 1)
    # creases from smiling
    im = Image.new("L", (1024, 1024)); d = ImageDraw.Draw(im)
    for s in (-1, 1): d.line([((580 + s * p) * K, q * K) for p, q in ((26, 728), (40, 744), (46, 762), (42, 776))], fill=150, width=3); d.line([((580 + s * 64) * K, 690 * K), ((580 + s * 74) * K, 685 * K)], fill=130, width=2); d.line([((580 + s * 64) * K, 696 * K), ((580 + s * 75) * K, 698 * K)], fill=130, width=2)
    m = np.asarray(im.filter(ImageFilter.GaussianBlur(1.8)), np.float32)[..., None] / 255; save(a * (1 - .45 * m), "lucky181.jpg")
def rider():
    a = load("classd3.jpg"); r, g, b = a[..., 0], a[..., 1], a[..., 2]; lum = a.mean(-1); cloth = ((r - b) > .16) & (xx < 895) & ((yy < 400) | (xx < 356) & (yy < 632) & (yy > 318)); edge = np.asarray(Image.fromarray((cloth * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(5)), np.float32) / 255
    # printing off: the emblem, the letters, the buttons, filled from the folds round about
    big = np.asarray(Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(41)), np.float32) / 255; bl = lum.copy()
    for x0, y0, x1, y1 in ((112, 80, 170, 136), (118, 398, 252, 442), (184, 70, 206, 262)): z = (xx > x0) & (xx < x1) & (yy > y0) & (yy < y1); bl[z] = big[z]; edge[z] = 1
    knit = 1 + .10 * np.sin(xx * 2.6) * (np.sin(yy * 1.3) > -.2) * (xx < 356); top = xx < 356; c = np.where(top[..., None], np.array([.34, .37, .39]), np.array([.17, .165, .17])); a = a * (1 - edge[..., None]) + c * (bl / .42 * knit)[..., None] * edge[..., None]
    a = hair(a, (.40, .39, .37), 2, .92); im = Image.new("L", (1024, 1024)); d = ImageDraw.Draw(im); q = np.random.default_rng(45)
    def scar(x, y, ang, L, w):
        p = []; 
        for t in np.linspace(0, 1, 9): p.append(((x + np.cos(ang) * L * t + q.normal(0, .7)) * K, (y + np.sin(ang) * L * t + 3 * np.sin(t * 3) + q.normal(0, .5)) * K))
        d.line(p, fill=255, width=w, joint="curve")
        for i in range(2, 8, 2): x1, y1 = p[i]; d.line([(x1 - np.sin(ang) * 5, y1 + np.cos(ang) * 5), (x1 + np.sin(ang) * 5, y1 - np.cos(ang) * 5)], fill=150, width=1)
    for s in ((548, 640, 1.25, 62, 3), (620, 742, .35, 46, 3), (598, 652, .1, 34, 2), (520, 730, 1.0, 40, 3), (430, 690, 1.4, 70, 4), (742, 676, 1.7, 84, 4), (556, 830, .15, 60, 3), (566, 850, -.2, 40, 3), (330, 660, .5, 60, 3), (800, 700, 2.5, 60, 3), (345, 480, 1.4, 90, 3), (420, 500, 1.7, 70, 3), (700, 440, 1.5, 110, 3), (830, 440, 1.3, 90, 3), (30, 850, .1, 60, 2), (130, 846, .1, 66, 2)): scar(*s)
    m = np.asarray(im.filter(ImageFilter.GaussianBlur(1.0)), np.float32)[..., None] / 255; sh = np.asarray(im.filter(ImageFilter.GaussianBlur(3.2)), np.float32)[..., None] / 255
    a = a * (1 - .32 * sh); a = a * (1 - .75 * m) + np.array([.74, .55, .5]) * .75 * m; save(a, "rider182.jpg")
lucky(); rider()
