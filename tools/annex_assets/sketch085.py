"""SCP-085 Cassy's margin sketches (user 2026-12-17: "scp-085 should have a unique message/drawing of the scp written
on every document in the game"). Each SCP's picture traced into a pencil drawing on a transparent background,
game/assets/annex/sketch085_NNN.png (192 px): the annex SCPs from their label photos (labelNNN.png, which show only
the original SCP), CB's SCPs from the photo printed on their CB document (found as the dense dark block in the
document's top-right). Her own doodles for papers about no SCP: doodle085_K.png. Run: python tools/annex_assets/sketch085.py
"""
import glob
import math
import os
import random
import re

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
CBI = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "items")
SIZE = 192
GRAPHITE = (52, 52, 64)


def pencil(img: Image.Image, seed: int) -> Image.Image:
    """A photo as a pencil sketch: colour-dodge line art, contrast-crushed, faded at the edges, a little hatching."""
    g = ImageOps.grayscale(img).resize((SIZE, SIZE), Image.LANCZOS)
    g = ImageOps.autocontrast(g, cutoff=2)
    a = np.asarray(g).astype(np.float32)
    inv = 255 - a
    blur = np.asarray(Image.fromarray(inv.astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))).astype(np.float32)
    dodge = np.clip(a * 255 / np.maximum(1, 255 - blur), 0, 255)
    line = 1 - dodge / 255                       # 0 paper .. 1 graphite
    line = np.clip((line - 0.04) * 2.6, 0, 1) ** 1.1
    # soft shading in the dark areas, as diagonal hatching
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    hatch = ((xx + yy + rng.integers(0, 5)) % 5 < 1).astype(np.float32)
    shade = np.clip((110 - a) / 110, 0, 1) * hatch * 0.4
    ink = np.clip(np.maximum(line, shade), 0, 1)
    # a hand-drawn vignette: the drawing fades out toward a wobbly oval edge
    r = np.hypot((xx - SIZE / 2) / (SIZE * 0.47), (yy - SIZE / 2) / (SIZE * 0.47))
    wob = 0.06 * np.sin(np.arctan2(yy - SIZE / 2, xx - SIZE / 2) * 5 + seed)
    ink *= np.clip((1.0 + wob - r) / 0.18, 0, 1)
    ink *= 0.8 + 0.2 * rng.random((SIZE, SIZE))  # graphite grain
    out = np.zeros((SIZE, SIZE, 4), np.uint8)
    out[..., 0], out[..., 1], out[..., 2] = GRAPHITE
    out[..., 3] = (np.clip(ink, 0, 1) * 235).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def cb_photo(path: str):
    """The photo on a CB document page: the largest dense dark block right of the text column."""
    im = Image.open(path).convert("RGB").resize((581, 819))
    g = np.asarray(ImageOps.grayscale(im)).astype(np.float32)
    dark = (g < 150).astype(np.float32)
    dens = np.asarray(Image.fromarray((dark * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(10))).astype(np.float32) / 255
    win = np.zeros_like(dens); win[60:470, 250:575] = 1
    # the biggest connected dense block (4 px cells): the photo, not the lines of text beside it
    m = ((dens > 0.62) * win)[::4, ::4] > 0
    seen = np.zeros_like(m); best = None
    for sy, sx in zip(*np.nonzero(m)):
        if seen[sy, sx]: continue
        stack = [(sy, sx)]; seen[sy, sx] = True; cells = []
        while stack:
            y, x = stack.pop(); cells.append((y, x))
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                ny, nx = y + dy, x + dx
                if 0 <= ny < m.shape[0] and 0 <= nx < m.shape[1] and m[ny, nx] and not seen[ny, nx]:
                    seen[ny, nx] = True; stack.append((ny, nx))
        if best is None or len(cells) > len(best): best = cells
    if not best or len(best) < 150: return None
    ys = np.array([c[0] for c in best]) * 4; xs = np.array([c[1] for c in best]) * 4
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    if (x1 - x0) < 60 or (y1 - y0) < 60: return None
    box = (max(0, x0 - 4), max(0, y0 - 4), min(581, x1 + 4), min(819, y1 + 4))
    crop = im.crop(box)
    w, h = crop.size; s = max(w, h)
    sq = Image.new("RGB", (s, s), (235, 235, 230)); sq.paste(crop, ((s - w) // 2, (s - h) // 2))
    return sq


def doodles():
    """Her own doodles for papers that aren't about an SCP: a sun, a flower, a house, a heart, a cat, a car, a star,
    a girl waving (herself). Wobbly single pencil lines."""
    rnd = random.Random(85)
    def wob(pts, d, w=4):
        q = [(x + rnd.uniform(-1.5, 1.5), y + rnd.uniform(-1.5, 1.5)) for x, y in pts]
        d.line(q, fill=GRAPHITE + (230,), width=w, joint="curve")
    def circle(d, cx, cy, r, n=28):
        wob([(cx + r * math.cos(t / n * 2 * math.pi), cy + r * math.sin(t / n * 2 * math.pi)) for t in range(n + 2)], d)
    shapes = []
    def sun(d):
        circle(d, 96, 96, 34)
        for k in range(10):
            t = k / 10 * 2 * math.pi
            wob([(96 + 44 * math.cos(t), 96 + 44 * math.sin(t)), (96 + 70 * math.cos(t), 96 + 70 * math.sin(t))], d)
        wob([(82, 88), (83, 92)], d, 6); wob([(108, 88), (109, 92)], d, 6)
        wob([(80 + 4 * k, 106 + 8 * math.sin(k / 8 * math.pi)) for k in range(9)], d)
    def flower(d):
        for k in range(6):
            t = k / 6 * 2 * math.pi
            circle(d, 96 + 24 * math.cos(t), 70 + 24 * math.sin(t), 15, 18)
        circle(d, 96, 70, 11, 14)
        wob([(96, 86), (94, 120), (97, 170)], d)
        wob([(96, 140), (122, 124), (110, 142), (96, 140)], d)
    def house(d):
        wob([(46, 170), (46, 96), (146, 96), (146, 170), (46, 170)], d)
        wob([(36, 100), (96, 44), (156, 100)], d)
        wob([(84, 170), (84, 130), (106, 130), (106, 170)], d)
        wob([(58, 112), (76, 112), (76, 128), (58, 128), (58, 112)], d)
        wob([(118, 112), (136, 112), (136, 128), (118, 128), (118, 112)], d)
        wob([(126, 66), (126, 44), (138, 44), (138, 78)], d)
    def heart(d):
        pts = []
        for k in range(41):
            t = k / 40 * 2 * math.pi
            x = 16 * math.sin(t) ** 3; y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
            pts.append((96 + x * 4.2, 92 - y * 4.2))
        wob(pts, d)
    def cat(d):
        circle(d, 96, 112, 40)
        wob([(64, 90), (66, 52), (88, 74)], d); wob([(104, 74), (126, 52), (128, 90)], d)
        wob([(80, 104), (82, 110)], d, 7); wob([(110, 104), (112, 110)], d, 7)
        wob([(92, 122), (96, 126), (100, 122)], d)
        for s in (-1, 1):
            for k in (-1, 0, 1):
                wob([(96 + s * 12, 124 + k * 3), (96 + s * 52, 118 + k * 10)], d, 2)
    def car(d):
        wob([(26, 132), (30, 108), (62, 104), (80, 80), (128, 80), (148, 104), (170, 110), (172, 132), (26, 132)], d)
        circle(d, 60, 136, 16, 18); circle(d, 140, 136, 16, 18)
        wob([(86, 86), (122, 86), (136, 104), (76, 104), (86, 86)], d)
        wob([(30, 118), (170, 118)], d, 2)
    def star(d):
        pts = []
        for k in range(11):
            t = -math.pi / 2 + k / 10 * 2 * math.pi
            r = 70 if k % 2 == 0 else 30
            pts.append((96 + r * math.cos(t), 100 + r * math.sin(t)))
        wob(pts, d)
    def girl(d):
        circle(d, 96, 54, 22)
        wob([(88, 50), (89, 53)], d, 5); wob([(104, 50), (105, 53)], d, 5)
        wob([(88, 62), (96, 66), (104, 62)], d)
        wob([(74, 46), (64, 70), (70, 84)], d); wob([(118, 46), (128, 70), (122, 84)], d)   # hair
        wob([(84, 76), (68, 150), (124, 150), (108, 76)], d)   # dress
        wob([(86, 90), (52, 66), (44, 44)], d); wob([(40, 38), (44, 44), (50, 36)], d)   # the waving arm
        wob([(106, 90), (132, 116)], d)
        wob([(86, 150), (84, 180)], d); wob([(106, 150), (108, 180)], d)
    for k, f in enumerate([sun, flower, house, heart, cat, car, star, girl]):
        im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
        f(ImageDraw.Draw(im))
        im.save(os.path.join(OUT, f"doodle085_{k}.png"))


made = []
for p in sorted(glob.glob(os.path.join(OUT, "label*.png"))):
    n = re.search(r"label(\d+)\.png$", p).group(1)
    lab = Image.open(p).convert("RGB").resize((512, 512))
    photo = lab.crop((262, 257, 507, 502))   # the photo square at the label's bottom right (the left is the hazard sign)
    w = photo.size[0]; z = int(w * 0.1)
    photo = photo.crop((z, z, w - z, w - z))   # in on the middle, where the SCP stands
    pencil(photo, int(n)).save(os.path.join(OUT, f"sketch085_{n}.png")); made.append(n)
for p in sorted(glob.glob(os.path.join(CBI, "doc*.*"))):
    m = re.match(r"doc(\d{3,4})\.(jpg|png)$", os.path.basename(p))
    if not m or m.group(1) in made: continue
    sq = cb_photo(p)
    if sq is None: print("no photo on", os.path.basename(p)); continue
    pencil(sq, int(m.group(1))).save(os.path.join(OUT, f"sketch085_{m.group(1)}.png")); made.append(m.group(1))
# SCPs whose CB document has no photo: their inventory icons, or drawn by hand
for n, f in (("714", "INV714.jpg"), ("500", "INVpill.jpg"), ("1162", "INV1162_1.jpg")):
    pencil(Image.open(os.path.join(CBI, f)).convert("RGB"), int(n)).save(os.path.join(OUT, f"sketch085_{n}.png")); made.append(n)


def hand_drawn():
    rnd = random.Random(939)
    def wob(d, pts, w=4):
        d.line([(x + rnd.uniform(-1.5, 1.5), y + rnd.uniform(-1.5, 1.5)) for x, y in pts], fill=GRAPHITE + (230,), width=w, joint="curve")
    def oval(d, cx, cy, rx, ry, n=26):
        wob(d, [(cx + rx * math.cos(t / n * 2 * math.pi), cy + ry * math.sin(t / n * 2 * math.pi)) for t in range(n + 2)])
    def s939(d):   # a long four-legged thing, all jaw, no eyes
        wob(d, [(30, 100), (60, 84), (120, 86), (150, 96), (176, 86), (178, 112), (150, 110), (120, 116), (60, 118), (30, 100)])
        for k in range(8): wob(d, [(152 + k * 3, 98), (154 + k * 3, 106)], 2)   # teeth
        for x in (56, 76, 116, 134): wob(d, [(x, 116), (x - 6, 150), (x + 4, 170)])
        wob(d, [(30, 100), (12, 90), (8, 70)])
    def s008(d):   # a biohazard sign and a shambling figure
        for k in range(3):
            t = -math.pi / 2 + k * 2 * math.pi / 3
            oval(d, 60 + 18 * math.cos(t), 70 + 18 * math.sin(t), 16, 16, 18)
        oval(d, 60, 70, 6, 6, 10)
        oval(d, 138, 70, 14, 14, 16)
        wob(d, [(138, 84), (134, 130), (122, 172)]); wob(d, [(134, 130), (148, 172)])
        wob(d, [(136, 96), (176, 100)]); wob(d, [(136, 104), (174, 112)])
    def s012(d):   # a page of music with red-looking notes and drips
        for k in range(5): wob(d, [(28, 60 + k * 14), (166, 58 + k * 14)], 2)
        for x, y in ((50, 88), (80, 74), (110, 100), (140, 80)):
            oval(d, x, y, 7, 5, 12); wob(d, [(x + 6, y), (x + 6, y - 30)], 3)
        for x in (60, 98, 130): wob(d, [(x, 130), (x + 1, 150 + rnd.uniform(0, 20))], 3)
    def s372(d):   # a fast blur at the edge: streaks and two eyes
        for k in range(6): wob(d, [(20, 70 + k * 10), (120 + k * 6, 76 + k * 9)], 2)
        oval(d, 146, 96, 22, 30)
        oval(d, 140, 88, 4, 4, 8); oval(d, 154, 88, 4, 4, 8)
    def s970(d):   # a hallway that goes round and round
        pts = [(96 + (12 + t * 1.6) * math.cos(t / 6), 96 + (12 + t * 1.6) * math.sin(t / 6)) for t in range(0, 48)]
        wob(d, pts)
        wob(d, [pts[-1], (pts[-1][0] - 12, pts[-1][1] - 6)]); wob(d, [pts[-1], (pts[-1][0] - 4, pts[-1][1] - 14)])
        wob(d, [(80, 96), (80, 76), (96, 70), (112, 76), (112, 96)])   # a door in the middle
    for n, f in (("939", s939), ("008", s008), ("012", s012), ("372", s372), ("970", s970)):
        im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0)); f(ImageDraw.Draw(im)); im.save(os.path.join(OUT, f"sketch085_{n}.png")); made.append(n)


hand_drawn()
doodles()
print(len(made), "sketches:", " ".join(made))
