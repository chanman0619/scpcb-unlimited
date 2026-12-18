"""SCP-048's whiteboard: someone has written "SCP-048" on the break-room whiteboard by the closet in dry-erase marker,
fast and sloppy - uneven letters, a drifting baseline, a skipped stroke where the pen was dying - over the ghosts of
old, half-wiped notes (a rota, a doodle, "WHO TOOK MY YOGURT").
Run: python tools/annex_assets/whiteboard048.py  (writes game/assets/annex/whiteboard048.png, 1024x683)
"""
import os
import random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex", "whiteboard048.png")
FONTS = "C:/Windows/Fonts"
W, H = 1024, 683


def font(name, size):
    try:
        return ImageFont.truetype(os.path.join(FONTS, name), size)
    except OSError:
        return ImageFont.load_default()


def main():
    rng = random.Random(48)
    img = Image.new("RGB", (W, H), (236, 238, 236))
    d = ImageDraw.Draw(img)
    # the board's sheen and grime: a faint diagonal gradient, smudges where things were wiped
    for y in range(H):
        for x in range(0, W, 4):
            v = int(6 * (x + y) / (W + H))
            d.line([(x, y), (x + 3, y)], fill=(236 - v, 238 - v, 236 - v))
    ghost = Image.new("L", (W, H), 0)
    g = ImageDraw.Draw(ghost)
    for _ in range(14):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        g.ellipse([x - rng.uniform(60, 140), y - rng.uniform(15, 40), x + rng.uniform(60, 140), y + rng.uniform(15, 40)], fill=rng.randint(6, 16))
    # half-wiped old notes
    small = font("Inkfree.ttf", 34)
    for i, line in enumerate(["MON - Ruiz", "TUE - Okafor", "WED - ???", "WHO TOOK MY YOGURT"]):
        g.text((60 + rng.uniform(-8, 8), 380 + i * 62), line, font=small, fill=rng.randint(30, 55))
    g.ellipse([760, 420, 900, 560], outline=40, width=4)          # a doodled face
    g.arc([795, 470, 865, 530], 20, 160, fill=40, width=4)
    ghost = ghost.filter(ImageFilter.GaussianBlur(3))
    gray = Image.new("RGB", (W, H), (150, 155, 165))
    img = Image.composite(gray, img, ghost)

    # "SCP-048", letter by letter: each one its own size, tilt and height, the marker running dry toward the end
    ink = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    big = ["segoepr.ttf", "Inkfree.ttf"]
    x = 70
    for k, ch in enumerate("SCP-048"):
        size = rng.randint(150, 185) if ch != "-" else 120
        f = font(big[k % 2 if ch.isdigit() else 0], size)
        tile = Image.new("RGBA", (260, 300), (0, 0, 0, 0))
        td = ImageDraw.Draw(tile)
        alpha = 245 - k * 14
        td.text((30, 10), ch, font=f, fill=(20, 40, 120, alpha))
        if k >= 5:   # the pen dying: gaps in the stroke
            for _ in range(40):
                gx, gy = rng.uniform(20, 220), rng.uniform(20, 260)
                td.rectangle([gx, gy, gx + rng.uniform(4, 14), gy + 3], fill=(0, 0, 0, 0))
        tile = tile.rotate(rng.uniform(-9, 9), resample=Image.BICUBIC)
        bbox = tile.getbbox() or (0, 0, 100, 100)
        bottom = 330 + rng.uniform(-14, 14) + k * 6 - (70 if ch == "-" else 0)   # the baseline drifts downhill
        ink.alpha_composite(tile, (int(x - bbox[0]), int(bottom - bbox[3])))
        x += (bbox[2] - bbox[0]) + rng.uniform(-6, 12)
    # an underline, scrawled twice
    dd = ImageDraw.Draw(ink)
    for j in range(2):
        pts = [(80 + i * 30, 372 + j * 9 + i * 1.6 + rng.uniform(-3, 3)) for i in range(int((x - 90) / 30))]
        dd.line(pts, fill=(20, 40, 120, 200 - j * 60), width=7)
    ink = ink.filter(ImageFilter.GaussianBlur(0.8))
    img = img.convert("RGBA")
    img.alpha_composite(ink)
    img.convert("RGB").save(OUT)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
