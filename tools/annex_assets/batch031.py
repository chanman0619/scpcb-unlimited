"""Textures for SCP-031 .. SCP-040's annex modules (game/assets/annex/...).

dress040.jpg    SCP-040's skin: the same, as a girl's pink dress
gown032.jpg     SCP-032's skin: the female scientist skin in a pale grey-green containment gown
sheet033.png    SCP-033's irregular sheet: one symbol, repeated, that is not a number
board033.png    the conference-room whiteboard: equations that run into the symbol
drawing040_N.png SCP-040's crayon drawings
logs040.png     Schedule-B log page texture

Run: python batch031.py   (plain python: -I loses numpy/PIL)
"""
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).parent
OUT = HERE / "../../game/assets/annex"
NPC = OUT / "npc"


def gown032(name="gown032.jpg", colour=(196, 206, 200), automaton=False):
    im = np.asarray(Image.open(NPC / "f_s_00.jpg").convert("RGB")).astype(np.float32)
    r, g, b = im[..., 0], im[..., 1], im[..., 2]
    lum = (r + g + b) / 3
    sat = im.max(-1) - im.min(-1)
    gown = np.array(colour, np.float32)
    out = im.copy()
    # the white coat and the black skirt both become one pale gown (cloth = low saturation)
    coat = (lum > 150) & (sat < 30)
    skirt = (lum < 70) & (lum > 8) & (sat < 25)
    h, w = lum.shape
    yy, xx = np.mgrid[0:h, 0:w]
    # only the skirt panels and the shorts: not the hair, the shoe straps or the background
    skirt &= ((xx > 340) & (xx < 1012) & (yy > 288) & (yy < 592)) | ((xx > 12) & (xx < 268) & (yy > 555) & (yy < 722))
    coat &= yy < 400
    for mask, base in ((coat, lum / 235), (skirt, 0.75 + lum / 255)):
        shade = np.clip(base, 0.6, 1.05)[..., None]
        out[mask] = (gown * shade)[mask]
    # paint out the Foundation logo on the chest
    patch = out[180:242, 170:242]
    patch[:] = gown * 0.93
    out[175:247, 165:247] = np.asarray(Image.fromarray(np.clip(out[175:247, 165:247], 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(np.float32)
    if automaton:
        # SCP-032 is an automaton: the skin becomes glazed porcelain with dark joint seams
        sk = (r > g) & (g > b) & (sat > 25) & (sat < 140) & (lum > 50) & ~coat & ~skirt
        porcelain = np.array([232, 226, 214], np.float32)
        shade = np.clip(lum / 180, 0.55, 1.08)[..., None]
        out[sk] = (porcelain * shade)[sk]
        seam = ((yy % 46) < 2) | ((xx % 61) < 2)
        out[sk & seam] *= 0.45
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(NPC / name, quality=92)


def symbol(d: ImageDraw.ImageDraw, x, y, s, w, col):
    """SCP-033: a glyph built like a numeral that isn't one - a loop crossed by a hooked stroke."""
    d.arc([x - s * 0.45, y - s * 0.6, x + s * 0.35, y + s * 0.1], 200, 520, fill=col, width=w)
    d.line([x + s * 0.32, y - s * 0.2, x - s * 0.15, y + s * 0.62], fill=col, width=w)
    d.line([x - s * 0.15, y + s * 0.62, x + s * 0.4, y + s * 0.5], fill=col, width=w)
    d.line([x - s * 0.5, y + s * 0.05, x + s * 0.1, y - s * 0.05], fill=col, width=max(1, w - 1))


def sheet033():
    rnd = random.Random(33)
    W, H = 600, 848
    im = Image.new("RGB", (W, H), (236, 233, 224))
    d = ImageDraw.Draw(im)
    for y in range(80, H - 40, 34):  # ruled lines
        d.line([30, y, W - 30, y], fill=(190, 200, 220), width=1)
    font = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 24)
    for row in range(22):
        x = 50
        y = 70 + row * 34
        while x < W - 60:
            if rnd.random() < 0.35:
                symbol(d, x + 10, y - 8, 22 + rnd.random() * 6, 2, (20, 20, 30))
                x += 34
            else:
                d.text((x, y - 24), str(rnd.randint(0, 9)), font=font, fill=(25, 25, 40))
                x += 18
        if rnd.random() < 0.3:
            x = rnd.randint(60, W - 100)
            d.line([x, y - 20, x + 40, y + 2], fill=(150, 20, 20), width=2)  # someone's corrections
    im = im.filter(ImageFilter.GaussianBlur(0.5))
    im.save(OUT / "sheet033.png")


def board033():
    rnd = random.Random(331)
    W, H = 1400, 700
    im = Image.new("RGB", (W, H), (232, 234, 236))
    d = ImageDraw.Draw(im)
    font = ImageFont.truetype("C:/Windows/Fonts/segoepr.ttf", 38)
    lines = ["1, 2, 3, 4, 5, 6, 7, 8, 9, 10", "2 + 2 = 4", "7 x 6 = 42", "sum(1..n) = n(n+1)/2", "count the chairs:", "3 + 4 = "]
    for i, t in enumerate(lines):
        d.text((60, 40 + i * 95), t, font=font, fill=(30, 50, 140))
    # the symbol creeps in after the last line, and spreads across the right of the board
    symbol(d, 330, 560, 60, 5, (20, 20, 30))
    for _ in range(46):
        x, y = rnd.randint(700, W - 60), rnd.randint(60, H - 60)
        symbol(d, x, y, rnd.randint(30, 80), rnd.randint(2, 5), (20, 20, 30) if rnd.random() < 0.7 else (150, 20, 20))
    d.text((60, 620), "DO NOT TRY TO WRITE IT DOWN", font=font, fill=(160, 20, 20))
    # smudges of wiped marker
    sm = Image.new("L", (W, H), 0)
    sd = ImageDraw.Draw(sm)
    for _ in range(14):
        x, y = rnd.randint(0, W), rnd.randint(0, H)
        sd.ellipse([x, y, x + rnd.randint(80, 240), y + rnd.randint(30, 80)], fill=rnd.randint(10, 30))
    sm = sm.filter(ImageFilter.GaussianBlur(20))
    im = Image.composite(Image.new("RGB", (W, H), (190, 195, 205)), im, sm)
    im.save(OUT / "board033.png")


def crayon_line(d, pts, col, w, rnd):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        for k in range(3):
            j = lambda: rnd.uniform(-2.5, 2.5)
            d.line([x0 + j(), y0 + j(), x1 + j(), y1 + j()], fill=col, width=w)


def drawings040():
    """Three crayon pictures: her family with the pets, a school with an X over it, a man with a big organ."""
    for n in range(3):
        rnd = random.Random(400 + n)
        W, H = 512, 384
        im = Image.new("RGB", (W, H), (246, 242, 230))
        d = ImageDraw.Draw(im)
        green, blue, red, brown, black, yellow = (60, 150, 60), (50, 90, 200), (210, 40, 40), (120, 80, 40), (30, 30, 30), (240, 200, 40)
        crayon_line(d, [(0, 320), (512, 320)], green, 6, rnd)
        d.ellipse([420, 20, 490, 90], outline=yellow, width=6)
        if n == 0:
            for i, x in enumerate((90, 170, 250)):  # stick family
                h = 140 if i < 2 else 90
                crayon_line(d, [(x, 320), (x, 320 - h)], black, 4, rnd)
                d.ellipse([x - 22, 320 - h - 44, x + 22, 320 - h], outline=black, width=4)
                crayon_line(d, [(x - 30, 320 - h + 40), (x + 30, 320 - h + 40)], black, 4, rnd)
            for x, c in ((330, brown), (390, (130, 130, 130)), (450, red)):  # the pets: odd little shapes
                d.ellipse([x - 25, 280, x + 25, 318], outline=c, width=5)
                for k in range(rnd.randint(3, 6)):
                    crayon_line(d, [(x - 20 + k * 9, 290), (x - 20 + k * 9 + rnd.randint(-10, 10), 262)], c, 3, rnd)
        elif n == 1:
            crayon_line(d, [(120, 320), (120, 160), (380, 160), (380, 320)], red, 5, rnd)
            crayon_line(d, [(110, 160), (250, 70), (390, 160)], red, 5, rnd)
            crayon_line(d, [(120, 160), (380, 320)], black, 9, rnd)
            crayon_line(d, [(380, 160), (120, 320)], black, 9, rnd)
            for x in (170, 230, 290):
                d.rectangle([x, 200, x + 35, 235], outline=blue, width=4)
        else:
            x = 220
            crayon_line(d, [(x, 320), (x, 160)], black, 4, rnd)
            d.ellipse([x - 26, 110, x + 26, 162], outline=black, width=4)
            d.ellipse([x - 40, 190, x + 60, 260], outline=red, width=6)  # the new organ
            crayon_line(d, [(x + 60, 225), (x + 140, 180)], blue, 4, rnd)
            crayon_line(d, [(x + 60, 225), (x + 140, 270)], blue, 4, rnd)
        im = im.filter(ImageFilter.GaussianBlur(0.6))
        im.save(OUT / f"drawing040_{n}.png")


def flesh031():
    """SCP-031's growth: mottled pink flesh with dark branching veins, plus its normal map (veins raised)."""
    rng = np.random.default_rng(31)
    n = 512
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32) / n
    def fbm(oct=5):
        out = np.zeros((n, n), np.float32)
        for o in range(oct):
            f = 2 ** (o + 2)
            ph = rng.uniform(0, 6.28, 4)
            out += (np.sin(xx * f * 6.28 + ph[0] + np.sin(yy * f * 3.1 + ph[1]) * 1.3)
                    * np.sin(yy * f * 6.28 + ph[2] + np.sin(xx * f * 2.7 + ph[3]) * 1.3)) / (o + 1)
        return out
    mott = fbm()
    mott = (mott - mott.min()) / (mott.max() - mott.min())
    height = mott * 0.35
    img = Image.new("L", (n, n), 0)
    d = ImageDraw.Draw(img)
    def vein(x, y, a, w, depth):
        for _ in range(int(rng.integers(14, 26))):
            nx, ny = x + np.cos(a) * 12, y + np.sin(a) * 12
            for ox in (-n, 0, n):
                for oy in (-n, 0, n):
                    d.line([(x + ox, y + oy), (nx + ox, ny + oy)], fill=255, width=max(1, int(w)))
            x, y, a, w = nx, ny, a + rng.normal(0, 0.22), w * 0.95
            if depth < 3 and rng.random() < 0.12: vein(x, y, a + rng.choice([-1, 1]) * rng.uniform(0.5, 1.0), w * 0.7, depth + 1)
        return
    for _ in range(6): vein(rng.uniform(0, n), rng.uniform(0, n), rng.uniform(0, 6.28), rng.uniform(5, 9), 1)
    veins = np.asarray(img.filter(ImageFilter.GaussianBlur(1.6))).astype(np.float32) / 255
    height += veins * 0.65
    base = np.array([186, 104, 112], np.float32)
    dark = np.array([110, 40, 62], np.float32)
    pale = np.array([214, 150, 146], np.float32)
    col = base * (1 - mott[..., None] * 0.5) + pale * (mott[..., None] * 0.5)
    col = col * (1 - veins[..., None] * 0.75) + dark * veins[..., None] * 0.75
    Image.fromarray(np.clip(col, 0, 255).astype(np.uint8)).save(OUT / "flesh031.png")
    gy, gx = np.gradient(height * 6)
    nrm = np.dstack([-gx, -gy, np.ones_like(gx)])
    nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    Image.fromarray(((nrm * 0.5 + 0.5) * 255).astype(np.uint8)).save(OUT / "flesh031_n.png")


def leaf038():
    """SCP-038's foliage card: a cluster of glossy oval leaves on transparency (for crossed leaf quads)."""
    rng = np.random.default_rng(38)
    n = 512
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for _ in range(30):   # twigs
        x0, y0 = rng.uniform(n * 0.3, n * 0.7, 2)
        d.line([(n / 2, n * 0.85), (x0, y0)], fill=(70, 50, 35, 255), width=3)
    for _ in range(170):
        cx, cy = rng.normal(n / 2, n / 5.2, 2)
        r = np.hypot(cx - n / 2, cy - n / 2)
        if r > n * 0.46: continue
        a = rng.uniform(0, np.pi * 2)
        L, W = rng.uniform(34, 58), rng.uniform(13, 21)
        g = rng.uniform(0.7, 1.15)
        col = (int(50 * g), int(105 * g), int(38 * g), 255)
        pts = []
        for t in np.linspace(0, np.pi * 2, 20):
            x, y = np.cos(t) * L / 2, np.sin(t) * W / 2 * (1 - 0.35 * np.cos(t))
            pts.append((cx + x * np.cos(a) - y * np.sin(a), cy + x * np.sin(a) + y * np.cos(a)))
        d.polygon(pts, fill=col)
        d.line([(cx - np.cos(a) * L / 2, cy - np.sin(a) * L / 2), (cx + np.cos(a) * L / 2, cy + np.sin(a) * L / 2)], fill=(int(80 * g), int(140 * g), int(60 * g), 255), width=2)
    img.save(OUT / "leaf038.png")


if __name__ == "__main__":
    leaf038()
    flesh031()
    gown032(automaton=True)
    gown032("dress040.jpg", (226, 150, 182))   # SCP-040: a pink dress
    sheet033()
    board033()
    drawings040()
    print("batch031 textures written")
