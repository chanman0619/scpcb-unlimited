"""SCP-026's dream school textures (game/assets/annex): the checkered VCT hall floor, the cork
noticeboard with pinned papers, the alphabet strip over the chalkboard, a classroom clock face, a
pull-down wall map, a school pennant/banner. Procedural (PIL's default font for lettering).

Run with plain python (numpy + Pillow): python tools/annex_assets/scp026.py
"""
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
rng = np.random.default_rng(26)


def font(px):
    for f in ("C:/Windows/Fonts/georgiab.ttf", "C:/Windows/Fonts/arialbd.ttf", "C:/Windows/Fonts/arial.ttf"):
        if os.path.exists(f):
            return ImageFont.truetype(f, px)
    return ImageFont.load_default()


def grime(img, amt=0.08, seed=0):
    a = np.asarray(img).astype(np.float32) / 255
    r = np.random.default_rng(seed)
    n = r.normal(0, 1, (a.shape[0] // 8, a.shape[1] // 8))
    n = np.asarray(Image.fromarray(((n - n.min()) / (np.ptp(n) + 1e-6) * 255).astype(np.uint8)).resize((a.shape[1], a.shape[0]), Image.BICUBIC)).astype(np.float32) / 255
    a = a * (1 - amt + amt * n[..., None] * 1.5)
    return Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))


def floor():
    """30 cm VCT tiles in a checker: cream and old green, worn, with grout lines. 512 px = 4 tiles."""
    S, T = 512, 128
    img = Image.new("RGB", (S, S))
    d = ImageDraw.Draw(img)
    for i in range(4):
        for j in range(4):
            base = (200, 192, 168) if (i + j) % 2 == 0 else (92, 112, 88)
            d.rectangle([i * T, j * T, i * T + T - 1, j * T + T - 1], fill=base)
    a = np.asarray(img).astype(np.float32)
    speck = rng.random((S, S)) < 0.05
    a[speck] *= 0.82
    a = np.asarray(Image.fromarray(a.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32)
    ys, xs = np.mgrid[0:S, 0:S]
    grout = ((xs % T) < 2) | ((ys % T) < 2)
    a[grout] *= 0.55
    grime(Image.fromarray(a.clip(0, 255).astype(np.uint8)), 0.12, 1).save(os.path.join(OUT, "vct026.png"))


def cork():
    """A cork noticeboard (1.6 x 1.0 m, so the image is 1.6:1 and upright on the board's quad): notices, a lunch
    menu, a child's drawing, pinned at angles (user 2026-12-11: the old one tiled sideways)."""
    W, H = 820, 512
    n = rng.random((H, W))
    n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32) / 255
    a = np.stack([150 + 60 * n, 105 + 45 * n, 60 + 30 * n], -1)
    img = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    f = font(24); fs = font(16)
    papers = [
        (30, 34, 230, 250, (238, 234, 220), "LUNCH MENU", ["Mon  meatloaf", "Tue  fish sticks", "Wed  ______", "Thu  ______", "Fri  ______"]),
        (262, 28, 520, 196, (250, 244, 180), "BELL TIMES", ["1st   8:15", "2nd   9:10", "3rd  10:05", "...", "LAST  never"]),
        (560, 40, 790, 230, (235, 238, 245), "LOST:", ["have you seen", "my brother?", "he was in", "room 3-B"]),
        (40, 285, 250, 480, (245, 225, 225), "FIELD TRIP", ["permission slips", "due FRIDAY", "", "(the bus", " isn't coming)"]),
        (560, 270, 790, 480, (230, 240, 225), "SCIENCE FAIR", ["sign up today!", "", "theme:", "WHERE DO WE", "GO AT NIGHT"]),
    ]
    for (x0, y0, x1, y1, col, head, lines) in papers:
        ang = rng.uniform(-4, 4)
        p = Image.new("RGBA", (x1 - x0, y1 - y0), col + (255,))
        pd = ImageDraw.Draw(p)
        pd.text((14, 12), head, fill=(30, 30, 40), font=f)
        for k, l in enumerate(lines):
            pd.text((16, 52 + k * 26), l, fill=(50, 50, 70), font=fs)
        p = p.rotate(ang, expand=True, resample=Image.BICUBIC)
        img.paste(p, (x0, y0), p)
        cx = x0 + (x1 - x0) // 2
        d.ellipse([cx - 7, y0 - 2, cx + 7, y0 + 12], fill=(200, 30, 30))
    # a child's crayon drawing: a house, a sun, figures, the school with too many windows
    p = Image.new("RGBA", (260, 200), (252, 252, 248, 255)); pd = ImageDraw.Draw(p)
    pd.rectangle([30, 90, 230, 185], outline=(200, 40, 40), width=4)
    for wx in range(45, 220, 22):
        for wy in (105, 140):
            pd.rectangle([wx, wy, wx + 12, wy + 18], outline=(40, 40, 160), width=3)
    pd.polygon([(30, 90), (130, 30), (230, 90)], outline=(200, 40, 40), width=4)
    pd.ellipse([200, 10, 245, 55], outline=(230, 190, 20), width=4)
    pd.text((12, 4), "MY SCHOOL", fill=(60, 120, 60), font=fs)
    p = p.rotate(rng.uniform(-6, 6), expand=True, resample=Image.BICUBIC)
    img.paste(p, (285, 240), p)
    d.ellipse([408, 236, 422, 250], fill=(30, 90, 200))
    grime(img, 0.1, 2).save(os.path.join(OUT, "cork026.png"))


def chalkboard():
    """The board's slate: dark green, clouded with old chalk dust and the arcs of an eraser."""
    W, H = 1024, 416
    n = rng.random((H // 4, W // 4))
    n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(6))).astype(np.float32) / 255
    a = np.stack([30 + 10 * n, 52 + 12 * n, 40 + 10 * n], -1)
    dust = Image.new("L", (W, H), 0); dd = ImageDraw.Draw(dust)
    for k in range(26):   # eraser swipes
        x, y = rng.uniform(0, W), rng.uniform(0, H); r = rng.uniform(60, 180)
        dd.arc([x - r, y - r * 0.4, x + r, y + r * 0.4], rng.uniform(0, 180), rng.uniform(180, 360), fill=int(rng.uniform(25, 60)), width=int(rng.uniform(20, 45)))
    for k in range(40):   # ghosts of old writing
        x, y = rng.uniform(0, W - 200), rng.uniform(0, H - 30)
        dd.line([(x, y), (x + rng.uniform(60, 220), y + rng.uniform(-6, 6))], fill=int(rng.uniform(12, 28)), width=int(rng.uniform(3, 7)))
    dust = np.asarray(dust.filter(ImageFilter.GaussianBlur(5))).astype(np.float32)[..., None] / 255
    a = a * (1 - dust) + np.array([200, 205, 195]) * dust
    a[-14:] = a[-14:] * 0.8 + np.array([215, 215, 205]) * 0.2   # dust settled along the bottom
    Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, "chalkboard026.png"))


def alphabet():
    """Aa Bb Cc ... cards in a row on the wall above the board (1024 x 128)."""
    img = Image.new("RGB", (1024, 128), (245, 240, 225))
    d = ImageDraw.Draw(img)
    f = font(40)
    letters = "ABCDEFGHIJKLM"
    w = 1024 / len(letters)
    cols = [(200, 60, 50), (40, 100, 170), (40, 140, 70), (200, 150, 30)]
    for i, ch in enumerate(letters):
        x = i * w
        d.rectangle([x + 3, 4, x + w - 3, 123], outline=cols[i % 4], width=5)
        d.text((x + 8, 34), ch + ch.lower(), fill=cols[i % 4], font=f)
    grime(img, 0.1, 3).save(os.path.join(OUT, "alphabet026.png"))


def clock():
    S = 256
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse([4, 4, S - 4, S - 4], fill=(40, 40, 40))
    d.ellipse([14, 14, S - 14, S - 14], fill=(240, 238, 228))
    f = font(26)
    c = S / 2
    for h in range(1, 13):
        a = math.radians(h * 30 - 90)
        x, y = c + 92 * math.cos(a), c + 92 * math.sin(a)
        t = str(h)
        tw = d.textlength(t, font=f)
        d.text((x - tw / 2, y - 15), t, fill=(20, 20, 20), font=f)
    for (ang, L, wd) in ((-90 + 3.25 * 30, 60, 7), (-90 + 0, 88, 4)):   # stopped at 3:15... no, a quarter past three
        a = math.radians(ang)
        d.line([c, c, c + L * math.cos(a), c + L * math.sin(a)], fill=(15, 15, 15), width=wd)
    d.ellipse([c - 6, c - 6, c + 6, c + 6], fill=(150, 20, 20))
    img.save(os.path.join(OUT, "clock026.png"))


def worldmap():
    """A faded pull-down map: pale blue sea, khaki continents (blobs), a grid, a title band."""
    W, H = 512, 340
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    land = np.zeros((H, W), np.float32)
    for (cx, cy, rx, ry) in ((110, 120, 70, 60), (140, 230, 40, 70), (270, 110, 50, 45), (290, 220, 45, 70), (390, 130, 90, 55), (430, 250, 40, 25)):
        land += np.exp(-(((xs - cx) / rx) ** 2 + ((ys - cy) / ry) ** 2) * 1.6)
    n = rng.random((H // 6, W // 6))
    n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC)).astype(np.float32) / 255
    m = (land + n * 0.35) > 0.62
    sea, earth = np.array([168, 196, 210]), np.array([196, 182, 130])
    a = np.where(m[..., None], earth, sea).astype(np.float32)
    grid = ((xs % 42) < 1.2) | ((ys % 42) < 1.2)
    a[grid] *= 0.85
    img = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, W, 30], fill=(60, 50, 40))
    d.text((16, 4), "THE WORLD", fill=(230, 220, 190), font=font(20))
    grime(img, 0.15, 4).save(os.path.join(OUT, "map026.png"))


def banner():
    img = Image.new("RGB", (1024, 192), (110, 30, 30))
    d = ImageDraw.Draw(img)
    d.rectangle([8, 8, 1015, 183], outline=(220, 190, 90), width=6)
    f = font(60)
    t = "WELCOME BACK, STUDENTS!"
    tw = d.textlength(t, font=f)
    d.text(((1024 - tw) / 2, 58), t, fill=(240, 220, 150), font=f)
    grime(img, 0.12, 5).save(os.path.join(OUT, "banner026.png"))


def main():
    chalkboard()
    os.makedirs(OUT, exist_ok=True)
    floor(); cork(); alphabet(); clock(); worldmap(); banner()
    print("wrote vct026, cork026, alphabet026, clock026, map026, banner026")


if __name__ == "__main__":
    main()
