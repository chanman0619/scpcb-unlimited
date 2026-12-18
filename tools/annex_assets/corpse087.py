"""SCP-087's dead: CB's Class-D skin (classd1.jpg) marked the way the stairwell leaves them (user 2026-12-17:
"visible markings on the body common with encountering entities inside scp-087").

  corpse087a.png  the face: blood run from the eyes, nose and ears (SCP-087-1), grey pallid skin
  corpse087b.png  the climb: the face clawed (his own nails), fingertips raw from the walls, knees torn on the steps
  scratch087.png  RGBA wall decal: four-finger claw rakes and a scratched tally of 13s

Run: python corpse087.py
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).parent
SRC = HERE / "../../reference/scpcb-src/GFX/npcs/classd1.jpg"
OUT = HERE / "../../game/assets/annex"
rng = np.random.default_rng(87)

FACE = (470, 690, 850, 1000)     # the face region of the unwrap (1024 px)
EYES = [(610, 796), (690, 796)]
NOSE = (650, 845)
EARS = [(482, 800), (828, 800)]
HANDS = [(90, 965), (190, 965)]
KNEES = [(500, 250), (880, 250), (560, 250), (820, 250)]
SHIRT = (20, 10, 400, 350)
BLOOD = (78, 8, 6)
DRIED = (45, 10, 8)


def layer(size):
    return Image.new("RGBA", size, (0, 0, 0, 0))


def run(d, x, y, length, width, col, wob=3):
    """A drip running down from (x, y)."""
    pts = [(x, y)]
    for k in range(1, 12):
        pts.append((pts[-1][0] + rng.normal(0, wob * 0.4), y + length * k / 11))
    for i in range(len(pts) - 1):
        w = max(1, int(width * (1 - i / 14)))
        d.line([pts[i], pts[i + 1]], fill=col + (235,), width=w)
    d.ellipse((pts[-1][0] - width * 0.7, pts[-1][1] - width * 0.5, pts[-1][0] + width * 0.7, pts[-1][1] + width), fill=col + (235,))


def pallid(im):
    """All the skin (the head and arm pieces of the unwrap, and the hands) grey and a little blue, feathered."""
    a = np.asarray(im).astype(np.float32)
    m = Image.new("L", im.size, 0)
    md = ImageDraw.Draw(m)
    md.rectangle((290, 460, 1010, 1010), fill=255)
    for (hx, hy) in HANDS:
        md.ellipse((hx - 70, hy - 50, hx + 70, hy + 50), fill=255)
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(18))).astype(np.float32)[..., None] / 255.0
    g = a.mean(axis=2, keepdims=True)
    grey = (a * 0.45 + g * 0.55) * np.array([0.86, 0.9, 0.95])
    a = a * (1 - m) + grey * m
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def blotch(L, cx, cy, r, col, alpha):
    """An irregular soaked stain: noise thresholded inside a soft circle."""
    n = 2 * r
    noise = Image.fromarray((rng.random((24, 24)) * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC)
    yy, xx = np.mgrid[0:n, 0:n]
    d = np.sqrt((xx - r) ** 2 + (yy - r) ** 2) / r
    v = np.asarray(noise).astype(np.float32) / 255.0 * 0.6 + (1 - d) * 0.8
    al = np.clip((v - 0.55) * 4, 0, 1) * alpha
    st = np.zeros((n, n, 4), np.uint8)
    st[..., :3] = col
    st[..., 3] = al.astype(np.uint8)
    L.alpha_composite(Image.fromarray(st, "RGBA").filter(ImageFilter.GaussianBlur(1.5)), (cx - r, cy - r))


def dust(im, amount=0.18):
    """Concrete dust ground into the jumpsuit."""
    a = np.asarray(im).astype(np.float32)
    n = Image.fromarray((rng.random((256, 256)) * 255).astype(np.uint8)).resize(im.size, Image.BILINEAR).filter(ImageFilter.GaussianBlur(6))
    m = (np.asarray(n).astype(np.float32) / 255.0)[..., None] * amount
    a = a * (1 - m) + np.array([120, 112, 100]) * m
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def variant_a(base):
    im = dust(pallid(base))
    L = layer(im.size)
    d = ImageDraw.Draw(L)
    for (x, y) in EYES:   # the eyes: dark sockets and blood run down the cheeks
        d.ellipse((x - 17, y - 9, x + 17, y + 9), fill=(40, 6, 6, 230))
        for k in range(2):
            run(d, x + rng.integers(-8, 8), y + 6, rng.integers(70, 120), 7, BLOOD)
    run(d, NOSE[0] - 6, NOSE[1], 90, 9, BLOOD)
    run(d, NOSE[0] + 6, NOSE[1], 80, 8, BLOOD)
    for (x, y) in EARS:
        run(d, x, y + 6, 110, 8, DRIED)
    # down the front of the shirt, from the chin
    for k in range(9):
        run(d, rng.integers(150, 260), rng.integers(10, 40), rng.integers(80, 220), rng.integers(4, 10), DRIED, wob=5)
    L = L.filter(ImageFilter.GaussianBlur(1.2))
    return Image.alpha_composite(im.convert("RGBA"), L).convert("RGB")


def variant_b(base):
    im = dust(pallid(base), 0.26)
    L = layer(im.size)
    d = ImageDraw.Draw(L)
    for side in (-1, 1):   # four nail tracks down each cheek
        cx = 650 + side * 75
        for k in range(4):
            x = cx + side * (k * 11 - 16)
            d.line([(x, 760), (x + side * 14, 900)], fill=(110, 12, 10, 240), width=4)
            run(d, x + side * 14, 900, rng.integers(20, 50), 3, BLOOD)
    for (x, y) in EYES:
        d.ellipse((x - 15, y - 8, x + 15, y + 8), fill=(60, 15, 15, 160))
    for (hx, hy) in HANDS:   # fingertips worn raw on the walls: the hands blood-dark at the ends
        blotch(L, hx, hy, 48, (85, 10, 8), 210)
    for (kx, ky) in KNEES:   # the knees: torn through on the steps, blood soaked out round the tear
        blotch(L, kx, ky, 46, (75, 16, 10), 200)
        pts = [(kx + 20 * np.cos(t) * (0.7 + 0.5 * rng.random()), ky + 14 * np.sin(t) * (0.7 + 0.5 * rng.random())) for t in np.linspace(0, 6.28, 9)]
        d.polygon(pts, fill=(120, 70, 60, 230))
    L = L.filter(ImageFilter.GaussianBlur(1.0))
    return Image.alpha_composite(im.convert("RGBA"), L).convert("RGB")


def scratches():
    W, H = 512, 512
    L = layer((W, H))
    d = ImageDraw.Draw(L)
    col = (205, 200, 190)
    dark = (40, 30, 28)
    # two claw rakes, four fingers each, running down and slightly across
    for (x0, y0, dx, dy) in [(70, 40, 60, 300), (250, 120, 30, 330)]:
        for k in range(4):
            x = x0 + k * 26
            pts = [(x + dx * t / 10 + rng.normal(0, 1.5), y0 + dy * t / 10) for t in range(11)]
            d.line(pts, fill=col + (230,), width=6)
            d.line([(p[0] + 3, p[1] + 2) for p in pts], fill=dark + (200,), width=2)
            # blood at the start of each track: the nails broke there
            d.ellipse((x - 5, y0 - 5, x + 7, y0 + 8), fill=(90, 12, 10, 230))
    # a tally scratched in groups of thirteen (twelve strokes and a cross)
    for g in range(3):
        bx, by = 330 + (g % 2) * 0, 40 + g * 70
        for k in range(12):
            x = bx + k * 12
            d.line([(x, by), (x + 2, by + 50)], fill=col + (220,), width=3)
        d.line([(bx - 6, by + 40), (bx + 140, by + 8)], fill=col + (220,), width=3)
    return L.filter(ImageFilter.GaussianBlur(0.6))


if __name__ == "__main__":
    base = Image.open(SRC).convert("RGB")
    variant_a(base).save(OUT / "corpse087a.png")
    variant_b(base).save(OUT / "corpse087b.png")
    scratches().save(OUT / "scratch087.png")
    print("wrote corpse087a.png corpse087b.png scratch087.png")
