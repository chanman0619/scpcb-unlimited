"""Textures for SCP-057 (assets/annex), all built from CB's own GFX/map/rock.jpg so they match the game:
  masonry057.png / masonry057_n.png - the chamber walls: rough-hewn blocks in staggered courses, dark mortar,
      chipped edges and cracks; tiles over 3 m (4 courses of 0.75 m). The _n file is its normal map.
  monolith057.png / monolith057_n.png - the standing stones: one rough face, water streaks running down it,
      tool marks, a darker foot where it drags over the floor; tiles over 1.3 m x 2.6 m.
  stairdark057.png - the stair foot's way back up: black with alpha, clear at the bottom, opaque at the top
      (noisy, so the dark doesn't end on a line)."""
import math, random, sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

out = sys.argv[1] if len(sys.argv) > 1 else "game/assets/annex"
here = os.path.dirname(os.path.abspath(__file__))
rock_path = os.path.join(here, "..", "..", "reference", "scpcb-src", "GFX", "map", "rock.jpg")
rock = Image.open(rock_path).convert("RGB")
# rock.jpg is a round stone on black: keep the middle (all stone), mirrored into a seamless 2x tile
_w, _h = rock.size
_c = rock.crop((int(_w * 0.27), int(_h * 0.27), int(_w * 0.73), int(_h * 0.73)))
_m = Image.new("RGB", (_c.width * 2, _c.height * 2))
_m.paste(_c, (0, 0)); _m.paste(_c.transpose(Image.FLIP_LEFT_RIGHT), (_c.width, 0))
_m.paste(_c.transpose(Image.FLIP_TOP_BOTTOM), (0, _c.height)); _m.paste(_c.transpose(Image.ROTATE_180), (_c.width, _c.height))
rock = _m
random.seed(57)
S = 512


def rock_tile(size):
    """rock.jpg repeated to cover size x size."""
    t = Image.new("RGB", (size, size))
    for y in range(0, size, rock.height):
        for x in range(0, size, rock.width):
            t.paste(rock, (x, y))
    return t


def normal_map(h, strength):
    """Height (0..1 float array, tiling) -> RGB normal map."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8), "RGB")


def gray(img):
    return np.asarray(img.convert("L"), dtype=np.float32) / 255.0


# ---------------------------------------------------------------- masonry
src = rock_tile(S * 2)
alb = Image.new("RGB", (S, S), (20, 19, 18))
height = Image.new("L", (S, S), 0)
hd = ImageDraw.Draw(height)
rows = 4
rh = S // rows
mortar = 7
for r in range(rows):
    y0 = r * rh
    x = -random.randint(0, 140) if r % 2 else -random.randint(180, 300)
    while x < S:
        w = random.randint(150, 240)
        x0, x1 = x, x + w
        # a block: a patch of rock from a random spot, a little lighter or darker, warmer or cooler
        ox, oy = random.randint(0, S - 1), random.randint(0, S - 1)
        patch = src.crop((ox, oy, ox + w, oy + rh)).convert("RGB")
        k = random.uniform(0.72, 1.08)
        tint = np.array([k * random.uniform(0.97, 1.03), k, k * random.uniform(0.95, 1.02)], dtype=np.float32)
        pa = np.clip(np.asarray(patch, dtype=np.float32) * tint, 0, 255).astype(np.uint8)
        # rough block outline: chipped corners and edges (a polygon jittered along each side)
        poly = []
        def side(ax, ay, bx, by, n):
            for i in range(n):
                t = i / n
                poly.append((ax + (bx - ax) * t + random.uniform(-3, 3), ay + (by - ay) * t + random.uniform(-3, 3)))
        m = mortar / 2
        side(x0 + m + random.uniform(0, 6), y0 + m, x1 - m, y0 + m, 8)
        side(x1 - m, y0 + m + random.uniform(0, 6), x1 - m, y0 + rh - m, 4)
        side(x1 - m - random.uniform(0, 6), y0 + rh - m, x0 + m, y0 + rh - m, 8)
        side(x0 + m, y0 + rh - m - random.uniform(0, 6), x0 + m, y0 + m, 4)
        mask = Image.new("L", (S, S), 0)
        ImageDraw.Draw(mask).polygon([(px % S if False else px, py) for px, py in poly], fill=255)
        # wrap horizontally: paste the block at x and at x+S / x-S
        for shift in (0, S, -S):
            msk = mask.transform(mask.size, Image.AFFINE, (1, 0, -shift, 0, 1, 0)) if shift else mask
            blk = Image.new("RGB", (S, S))
            blk.paste(Image.fromarray(pa), (x0 + shift, y0))
            alb.paste(blk, (0, 0), msk)
            # height: a pillowed face (high in the middle, falling off at the edges) plus the rock's own grain
            hm = msk.filter(ImageFilter.GaussianBlur(9))
            height.paste(Image.new("L", (S, S), random.randint(170, 230)), (0, 0), hm)
        x = x1
# edge shading in the albedo: darken toward the mortar (the blurred height doubles as an occlusion term)
h = gray(height.filter(ImageFilter.GaussianBlur(2)))
a = np.asarray(alb, dtype=np.float32)
grain = gray(rock_tile(S).filter(ImageFilter.GaussianBlur(0.8)))
a *= (0.45 + 0.55 * np.clip(h / 0.75, 0, 1))[..., None]
# cracks: a few dark hairlines wandering across blocks
ci = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
cd = ImageDraw.Draw(ci)
crack_h = ImageDraw.Draw(height)
for _ in range(14):
    px, py = random.randint(0, S), random.randint(0, S)
    ang = random.uniform(0, math.tau)
    pts = [(px, py)]
    for _ in range(random.randint(4, 9)):
        ang += random.uniform(-0.7, 0.7)
        px += math.cos(ang) * random.uniform(6, 16); py += math.sin(ang) * random.uniform(6, 16)
        pts.append((px, py))
    cd.line(pts, fill=(14, 13, 12), width=1)
    crack_h.line(pts, fill=60, width=2)
# damp: a dark band along the floor course
a = np.asarray(ci, dtype=np.float32)
ramp = np.clip((np.arange(S, dtype=np.float32) - S * 0.78) / (S * 0.22), 0, 1)[:, None, None]
a *= 1 - 0.35 * ramp
Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(f"{out}/masonry057.png")
hh = gray(height.filter(ImageFilter.GaussianBlur(1.2))) * 0.8 + grain * 0.2
normal_map(hh, 6.0).save(f"{out}/masonry057_n.png")

# ---------------------------------------------------------------- monolith face (256 x 512: 1.3 m x 2.6 m)
W, H = 256, 512
mono = rock_tile(H).crop((0, 0, W, H))
ma = np.asarray(mono, dtype=np.float32) * np.array([1.45, 1.43, 1.38], dtype=np.float32)   # lighter than the walls: they stand out in the gloom
mh = gray(mono.filter(ImageFilter.GaussianBlur(1)))
# water streaks: thin dark runs from the top, fading out downward
st = Image.new("L", (W, H), 0)
sd = ImageDraw.Draw(st)
for _ in range(26):
    x = random.randint(0, W); y = random.randint(0, H // 3); l = random.randint(H // 4, H)
    pts = [(x + math.sin(i * 0.15) * 2, y + i * 6) for i in range(l // 6)]
    sd.line(pts, fill=random.randint(60, 140), width=random.randint(2, 5))
st = gray(st.filter(ImageFilter.GaussianBlur(2.2)))
fade = np.linspace(1, 0.3, H, dtype=np.float32)[:, None]
ma *= (1 - 0.4 * st * fade)[..., None]
# tool marks: shallow diagonal chisel grooves
tm = Image.new("L", (W, H), 128)
td = ImageDraw.Draw(tm)
for _ in range(70):
    x = random.randint(-20, W); y = random.randint(0, H)
    td.line([(x, y), (x + 18, y + 7)], fill=random.randint(70, 105), width=2)
tm = gray(tm.filter(ImageFilter.GaussianBlur(1.0)))
ma *= (0.85 + 0.3 * tm)[..., None]
# the foot: darker and scraped where it grinds over the floor
foot = np.clip((np.arange(H, dtype=np.float32) - H * 0.9) / (H * 0.1), 0, 1)[:, None, None]
ma *= 1 - 0.45 * foot
Image.fromarray(np.clip(ma, 0, 255).astype(np.uint8)).save(f"{out}/monolith057.png")
normal_map(mh * 0.6 + tm * 0.4, 5.0).save(f"{out}/monolith057_n.png")

# ---------------------------------------------------------------- the stair dark (64 x 256: bottom clear, top black)
G = 256
al = np.zeros((G, 64), dtype=np.float32)
for y in range(G):
    t = 1 - y / (G - 1)          # 1 at the top row
    al[y, :] = np.clip(t * 1.25 - 0.08, 0, 1) ** 1.4
noise = np.random.default_rng(57).random((G, 64)).astype(np.float32)
noise = gray(Image.fromarray((noise * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)))
al = np.clip(al + (noise - 0.5) * 0.25 * (1 - np.abs(al * 2 - 1)), 0, 1)
rgba = np.zeros((G, 64, 4), dtype=np.uint8)
rgba[..., 3] = (al * 255).astype(np.uint8)
Image.fromarray(rgba, "RGBA").save(f"{out}/stairdark057.png")
print("tex057: masonry057(+_n), monolith057(+_n), stairdark057")
