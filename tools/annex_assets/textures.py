"""Procedural textures for the SCP annex (game/assets/annex). Run: python -I textures.py <outdir>

Everything here is generated from noise; nothing is copied from elsewhere.
"""
import math
import random
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(sys.argv[1] if len(sys.argv) > 1 else "../../game/assets/annex")
OUT.mkdir(parents=True, exist_ok=True)
N = 512
rng = np.random.default_rng(9341)
random.seed(9341)


def noise(size=N, cells=8, octaves=5, seed=0, tile=True):
    """Tileable value-noise fBm in 0..1."""
    r = np.random.default_rng(seed)
    out = np.zeros((size, size))
    amp, total = 1.0, 0.0
    c = cells
    for _ in range(octaves):
        g = r.random((c, c))
        g = np.pad(g, ((0, 1), (0, 1)), mode="wrap") if tile else r.random((c + 1, c + 1))
        x = np.linspace(0, c, size, endpoint=False)
        xi = x.astype(int)
        xf = x - xi
        xf = xf * xf * (3 - 2 * xf)
        a = g[np.ix_(xi, xi)]
        b = g[np.ix_(xi, xi + 1)]
        cc = g[np.ix_(xi + 1, xi)]
        d = g[np.ix_(xi + 1, xi + 1)]
        top = a + (b - a) * xf[None, :]
        bot = cc + (d - cc) * xf[None, :]
        out += amp * (top + (bot - top) * xf[:, None])
        total += amp
        amp *= 0.5
        c *= 2
    return out / total


def save(name, arr):
    arr = np.clip(arr, 0, 255).astype(np.uint8)
    Image.fromarray(arr).save(OUT / name)
    print("wrote", name)


def colorize(n, lo, hi):
    lo, hi = np.array(lo, float), np.array(hi, float)
    return lo[None, None, :] + (hi - lo)[None, None, :] * n[..., None]


def veins(img, color, count, width, seed):
    r = random.Random(seed)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = r.uniform(0, N), r.uniform(0, N)
        ang = r.uniform(0, math.tau)
        w = width
        for _ in range(r.randint(20, 60)):
            ang += r.uniform(-0.5, 0.5)
            nx, ny = x + math.cos(ang) * 8, y + math.sin(ang) * 8
            for ox in (-N, 0, N):
                for oy in (-N, 0, N):
                    d.line((x + ox, y + oy, nx + ox, ny + oy), fill=color, width=max(1, int(w)))
            x, y = nx % N, ny % N
            w = max(1, w * 0.97)


# flesh: wet red tissue with dark veins
n = noise(cells=6, seed=1)
flesh = colorize(n, (70, 12, 14), (175, 62, 55))
img = Image.fromarray(np.clip(flesh, 0, 255).astype(np.uint8))
veins(img, (55, 8, 25), 40, 4, 2)
veins(img, (120, 30, 60), 60, 2, 3)
img = img.filter(ImageFilter.GaussianBlur(1.2))
a = np.asarray(img).astype(float)
spec = (noise(cells=32, octaves=2, seed=4) > 0.72)[..., None] * 35
save("flesh.png", a + spec)

# pale skin, slightly mottled, with stitched seams
n = noise(cells=10, seed=5)
skin = colorize(n, (170, 128, 104), (222, 184, 158))
img = Image.fromarray(np.clip(skin, 0, 255).astype(np.uint8))
d = ImageDraw.Draw(img)
for k in range(3):
    y = 80 + k * 170
    d.line((0, y, N, y + 10), fill=(120, 70, 60), width=3)
    for x in range(0, N, 16):
        d.line((x, y - 6 + x * 10 / N, x + 6, y + 6 + x * 10 / N), fill=(60, 30, 25), width=2)
save("skin.png", np.asarray(img.filter(ImageFilter.GaussianBlur(0.6))))

# bone
n = noise(cells=12, seed=6)
bone = colorize(n, (190, 180, 150), (238, 230, 205))
img = Image.fromarray(np.clip(bone, 0, 255).astype(np.uint8))
veins(img, (150, 135, 105), 25, 1, 7)
save("bone.png", np.asarray(img))

# hair (carpet): dense dark streaks
streak = noise(cells=4, octaves=3, seed=8)
fine = np.random.default_rng(9).random((N, N))
fine = np.asarray(Image.fromarray((fine * 255).astype(np.uint8)).resize((N, N)).filter(ImageFilter.BoxBlur(0)))
hair = np.zeros((N, N))
for i in range(N):
    hair[:, i] = np.convolve(np.random.default_rng(i).random(N), np.ones(24) / 24, mode="same")
hair = (hair - hair.min()) / (hair.max() - hair.min())
save("hair.png", colorize(hair * 0.7 + streak * 0.3, (18, 12, 8), (95, 66, 40)))

# rusted iron
n = noise(cells=8, seed=10)
pits = noise(cells=48, octaves=2, seed=11)
rust = colorize(n, (70, 38, 22), (160, 82, 40))
rust -= (pits > 0.66)[..., None] * 40
save("rust.png", rust)

# brass (SCP-005): warm gold with wear
n = noise(cells=10, seed=12)
save("brass.png", colorize(n, (150, 110, 40), (235, 200, 110)))

# weathered barn planks (vertical), with gaps and nails
n = noise(cells=4, octaves=6, seed=13)
grain = np.sin(np.linspace(0, 80, N)[None, :] + n * 12) * 0.5 + 0.5
wood = colorize(grain * 0.4 + n * 0.6, (78, 58, 40), (150, 120, 88))
for k in range(6):
    x = k * (N // 6)
    wood[:, x:x + 3] = (30, 22, 15)
img = Image.fromarray(np.clip(wood, 0, 255).astype(np.uint8))
d = ImageDraw.Draw(img)
for k in range(6):
    for y in (40, N - 40):
        cx = k * (N // 6) + N // 12
        d.ellipse((cx - 5, y - 5, cx + 5, y + 5), fill=(45, 40, 38))
save("planks.png", np.asarray(img))

# stone tablet with carved runes (SCP-003-2)
n = noise(cells=8, seed=14)
stone = colorize(n, (70, 68, 62), (140, 136, 125))
img = Image.fromarray(np.clip(stone, 0, 255).astype(np.uint8))
d = ImageDraw.Draw(img)
r = random.Random(15)
for row in range(7):
    for col in range(7):
        cx, cy = 50 + col * 68, 50 + row * 68
        pts = [(cx + r.randint(-22, 22), cy + r.randint(-26, 26)) for _ in range(r.randint(3, 5))]
        d.line(pts, fill=(35, 32, 28), width=5)
        d.line([(x + 2, y + 2) for x, y in pts], fill=(165, 160, 148), width=1)
save("runes.png", np.asarray(img.filter(ImageFilter.GaussianBlur(0.7))))

# SCP-003-1: biological motherboard: olive tissue with raised traces and nodules
n = noise(cells=8, seed=16)
board = colorize(n, (52, 62, 30), (110, 120, 60))
img = Image.fromarray(np.clip(board, 0, 255).astype(np.uint8))
d = ImageDraw.Draw(img)
r = random.Random(17)
for _ in range(140):
    x, y = r.randrange(0, N, 8), r.randrange(0, N, 8)
    pts = [(x, y)]
    for _ in range(r.randint(2, 6)):
        if r.random() < 0.5: x += r.choice((-1, 1)) * r.randint(8, 60)
        else: y += r.choice((-1, 1)) * r.randint(8, 60)
        pts.append((x, y))
    d.line(pts, fill=(150, 140, 80), width=2)
for _ in range(40):
    x, y, s = r.randint(0, N), r.randint(0, N), r.randint(8, 26)
    d.rounded_rectangle((x, y, x + s, y + s * r.uniform(0.6, 1.4)), radius=5, fill=(40, 34, 22), outline=(120, 110, 70))
save("board.png", np.asarray(img.filter(ImageFilter.GaussianBlur(0.8))))

# planet map (equirectangular, 2:1): oceans, land, ice caps
W2, H2 = 1024, 512
land = np.asarray(Image.fromarray((noise(512, 4, 6, 18) * 255).astype(np.uint8)).resize((W2, H2), Image.BICUBIC)).astype(float) / 255
lat = np.abs(np.linspace(-1, 1, H2))[:, None] * np.ones((1, W2))
ocean = colorize(land, (10, 40, 95), (25, 80, 150))
ground = colorize(np.clip((land - 0.52) * 4, 0, 1), (60, 110, 45), (140, 120, 70))
planet = np.where((land > 0.53)[..., None], ground, ocean)
planet = np.where((lat > 0.86)[..., None], np.array([235, 240, 245]), planet)
save("planet.png", planet)

# clouds (RGBA): white with noise alpha
c = np.asarray(Image.fromarray((noise(512, 6, 5, 19) * 255).astype(np.uint8)).resize((W2, H2), Image.BICUBIC)).astype(float) / 255
alpha = np.clip((c - 0.5) * 3.2, 0, 1) * 255
rgba = np.dstack([np.full((H2, W2), 255), np.full((H2, W2), 255), np.full((H2, W2), 255), alpha])
Image.fromarray(rgba.astype(np.uint8), "RGBA").save(OUT / "clouds.png")
print("wrote clouds.png")

# red ice: crystalline, faceted
n = noise(cells=16, octaves=3, seed=20)
cracks = noise(cells=24, octaves=1, seed=21)
ice = colorize(n, (110, 5, 15), (220, 40, 55))
ice += (np.abs(cracks - 0.5) < 0.02)[..., None] * 80
save("redice.png", ice)

# hazard stripes for floors and frames
x = np.arange(N)
stripes = (((x[None, :] + x[:, None]) // 48) % 2).astype(float)
save("hazard.png", colorize(stripes, (25, 25, 25), (220, 180, 20)))

# dark grey industrial paint, for the generator and tanks
n = noise(cells=12, seed=22)
save("paint.png", colorize(n, (62, 68, 66), (92, 98, 96)))

# ---- added 2026-11-28: furniture and wall materials for SCP-002's apartment

# tufted upholstery of skin: diamond quilting with sunken buttons (tileable)
n = noise(cells=10, seed=30)
base = colorize(n, (168, 124, 100), (214, 170, 142))
yy, xx = np.mgrid[0:N, 0:N] / N
u = (xx + yy) * 4 % 1.0
v = (xx - yy) * 4 % 1.0
d = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v))      # distance to the diamond seams
shade = 0.72 + 0.28 * np.clip(d * 6, 0, 1)                       # puffed between seams
btn = np.hypot(u - 0.0, v - 0.0)
for cu in (0.0, 1.0):
    for cv in (0.0, 1.0):
        btn = np.minimum(btn, np.hypot(u - cu, v - cv))
shade *= np.where(btn < 0.06, 0.55, 1.0)
tuft = base * shade[..., None]
save("tufted.png", tuft)

# skin wallpaper: seamless; stitched seams run exactly along the tile's edges so tiles line up
n = noise(cells=8, seed=31)
wall = colorize(n, (150, 108, 90), (196, 152, 128))
img = Image.fromarray(np.clip(wall, 0, 255).astype(np.uint8))
d = ImageDraw.Draw(img)
for x in (0, N - 1):
    d.line((x, 0, x, N), fill=(95, 55, 45), width=4)
for y in range(0, N, 14):
    for x in (0, N):
        d.line((x - 7, y, x + 7, y + 7), fill=(55, 28, 22), width=2)
for y in (0, N - 1):
    d.line((0, y, N, y), fill=(110, 70, 58), width=3)
mottle = noise(cells=24, octaves=2, seed=32)
a = np.asarray(img).astype(float) * (0.9 + 0.2 * mottle[..., None])
save("skinwall.png", a)

# dark wood veneer (TV cabinet)
n = noise(cells=3, octaves=6, seed=33)
grain = np.sin(np.linspace(0, 60, N)[:, None] * 1.0 + n * 9) * 0.5 + 0.5
save("veneer.png", colorize(grain * 0.5 + n * 0.5, (38, 22, 14), (92, 58, 34)))

# ---- added: cracked glass overlay (RGBA): cracks radiating from a hole centred at u=0.5, v=0.22,
# with concentric fracture rings; mapped round the tank (u = angle, v = height)
W3, H3 = 2048, 512
img = Image.new("RGBA", (W3, H3), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
r = random.Random(40)
cx, cy = W3 * 0.5, H3 * 0.25   # image row = v (v = 0 at the tank's base)
for k in range(46):
    ang = r.uniform(0, math.tau)
    x, y = cx, cy
    length = r.uniform(120, 520)
    steps = int(length / 14)
    for s in range(steps):
        ang += r.uniform(-0.35, 0.35)
        nx, ny = x + math.cos(ang) * 14, y + math.sin(ang) * 14 * 0.6
        a = int(230 * (1 - s / steps))
        d.line((x, y, nx, ny), fill=(255, 255, 255, a), width=2 if s < steps // 2 else 1)
        if r.random() < 0.08:   # branch
            bx, by, ba = nx, ny, ang + r.uniform(-1, 1)
            for t in range(r.randint(3, 8)):
                nbx, nby = bx + math.cos(ba) * 12, by + math.sin(ba) * 7
                d.line((bx, by, nbx, nby), fill=(255, 255, 255, int(a * 0.7)), width=1)
                bx, by = nbx, nby
        x, y = nx, ny
for ring in (90, 150, 230):
    pts = []
    for i in range(80):
        t = i / 79 * math.tau
        rr = ring * r.uniform(0.85, 1.15)
        pts.append((cx + math.cos(t) * rr, cy + math.sin(t) * rr * 0.6))
    for i in range(len(pts) - 1):
        if r.random() < 0.7:
            d.line((*pts[i], *pts[i + 1]), fill=(255, 255, 255, 140), width=1)
img.save(OUT / "glasscrack.png")
print("wrote glasscrack.png")

# SCP-011: the grey granite of the statue and its plinth
g = noise(cells=24, octaves=4, seed=1104)
speck = (rng.random((N, N)) > 0.93) * 0.35
save("granite.png", colorize(np.clip(g * 0.7 + speck, 0, 1), (88, 88, 92), (182, 180, 178)))

# SCP-011's park: a lawn (fine blades over patchy green) and a gravel path
n = noise(cells=8, octaves=5, seed=1105)
blades = rng.random((N, N))
img = Image.fromarray((blades * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))
b = np.asarray(img) / 255.0
lawn = colorize(np.clip(n * 0.55 + b * 0.45, 0, 1), (34, 62, 22), (104, 150, 58))
save("lawn.png", lawn)
g = noise(cells=48, octaves=3, seed=1106)
pebbles = (rng.random((N, N)) > 0.6) * 0.25
save("gravel.png", colorize(np.clip(g * 0.75 + pebbles, 0, 1), (96, 88, 78), (196, 186, 168)))


# --- neutral surface detail for the annex's equipment (2026-11-29) ---------------------------
# CB's props are matte photo textures full of grime; these greyscale sheets are multiplied by a
# material's tint so plain-coloured parts read as painted metal or worn plastic, not clay.

def specks(seed, count, rmax, lo, hi):
    r = np.random.default_rng(seed)
    img = Image.new("L", (N, N), 128)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y, rad = r.integers(0, N), r.integers(0, N), r.uniform(0.6, rmax)
        v = int(r.uniform(lo, hi))
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                d.ellipse((x + ox - rad, y + oy - rad, x + ox + rad, y + oy + rad), fill=v)
    return (np.asarray(img, float) - 128) / 128


def scratches(seed, count, length, horizontal_bias=0.0):
    r = np.random.default_rng(seed)
    img = Image.new("L", (N, N), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = r.uniform(0, N), r.uniform(0, N)
        a = r.uniform(-math.pi, math.pi) * (1 - horizontal_bias)
        ln = r.uniform(0.3, 1) * length
        x2, y2 = x + math.cos(a) * ln, y + math.sin(a) * ln
        v = int(r.uniform(60, 200))
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                d.line((x + ox, y + oy, x2 + ox, y2 + oy), fill=v, width=1)
    return np.asarray(img.filter(ImageFilter.GaussianBlur(0.4)), float) / 255


def drips(seed, count):
    r = np.random.default_rng(seed)
    a = np.zeros((N, N))
    for _ in range(count):
        x, y0, ln = r.integers(0, N), r.integers(0, N), r.integers(N // 8, N // 2)
        w = r.integers(2, 7)
        for k in range(ln):
            fade = 1 - k / ln
            for dx in range(-w, w + 1):
                a[(y0 + k) % N, (x + dx) % N] = max(a[(y0 + k) % N, (x + dx) % N], fade * (1 - abs(dx) / (w + 1)))
    return np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2)), float) / 255


# grime: painted surfaces, plastic housings (mean ~0.86)
g = noise(cells=4, octaves=6, seed=701) * 0.6 + noise(cells=32, octaves=3, seed=702) * 0.4
g = 0.80 + (g - 0.5) * 0.22
g -= drips(703, 40) * 0.12
g += specks(704, 900, 1.6, 40, 216) * 0.07
g -= np.clip(noise(cells=6, octaves=4, seed=705) - 0.62, 0, 1) * 0.4   # stains
g += scratches(706, 60, 30) * 0.05
save("grime.png", np.repeat((np.clip(g, 0, 1) * 255)[..., None], 3, axis=2))

# scuffed metal: bare or worn steel (mean ~0.8, more contrast, brushed grain)
grain = np.asarray(Image.fromarray((np.random.default_rng(711).random((N, N)) * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(0)).resize((N, N)), float) / 255
grain = np.asarray(Image.fromarray((grain * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur((6, 0)) if False else ImageFilter.BLUR), float) / 255
brushed = np.repeat(np.random.default_rng(712).random((N, 1)), N, axis=1) * 0.5 + grain * 0.5
m = noise(cells=4, octaves=6, seed=713) * 0.7 + brushed * 0.3
m = 0.74 + (m - 0.5) * 0.35
m -= np.clip(noise(cells=5, octaves=5, seed=714) - 0.58, 0, 1) * 0.45   # oily patches
m += scratches(715, 110, 50, 0.6) * 0.09
m += specks(716, 1200, 1.3, 30, 226) * 0.06
m -= drips(717, 25) * 0.1
save("scuffed.png", np.repeat((np.clip(m, 0, 1) * 255)[..., None], 3, axis=2))
