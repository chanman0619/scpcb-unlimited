"""Textures for the SCP-041..048 annex batch: cracked paddock soil (042), the blank SCP-048 catalog card, the DO NOT
sign on the break-room blender, and the 'Mercy' achievement icon. Run: python tex041_048.py [outdir]"""
import sys, random
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = Path(sys.argv[1] if len(sys.argv) > 1 else "../../game/assets/annex")
rng = random.Random(42)

# --- cracked dry soil: voronoi plates, dark cracks between, grain
N = 512
pts = [(rng.random() * N, rng.random() * N) for _ in range(90)]
pts += [(x + dx * N, y + dy * N) for (x, y) in pts for dx in (-1, 0, 1) for dy in (-1, 0, 1) if dx or dy]
ys, xs = np.mgrid[0:N, 0:N]
P = np.array(pts)
d = np.full((N, N), 1e9); d2 = np.full((N, N), 1e9); idx = np.zeros((N, N), int)
for i, (px, py) in enumerate(P):
    dd = (xs - px) ** 2 + (ys - py) ** 2
    m = dd < d
    d2 = np.where(m, d, np.minimum(d2, dd)); idx = np.where(m, i, idx); d = np.where(m, dd, d)
edge = np.sqrt(d2) - np.sqrt(d)
base = np.array([150, 118, 84], float)
shade = np.array([rng.uniform(0.85, 1.1) for _ in range(len(P))])[idx % len(P)]
img = base[None, None, :] * shade[..., None]
img *= (0.9 + 0.2 * np.random.default_rng(1).random((N, N)))[..., None]
crack = np.clip(1 - edge / 3.5, 0, 1)
img = img * (1 - crack[..., None] * 0.8)
Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)).save(OUT / "soil042.png")

def font(sz, bold=False):
    for f in (["C:/Windows/Fonts/courbd.ttf"] if bold else []) + ["C:/Windows/Fonts/cour.ttf", "C:/Windows/Fonts/arial.ttf"]:
        try: return ImageFont.truetype(f, sz)
        except OSError: pass
    return ImageFont.load_default()

# --- SCP-048 catalog card: ruled index card, number typed at the top, nothing else
c = Image.new("RGB", (512, 306), (238, 232, 214))
g = ImageDraw.Draw(c)
g.line([(0, 62), (512, 62)], fill=(200, 80, 80), width=2)
for y in range(92, 306, 26): g.line([(0, y), (512, y)], fill=(150, 175, 205), width=1)
g.text((24, 18), "SCP-048", fill=(30, 30, 35), font=font(34, True))
g.text((300, 26), "OBJECT CLASS:", fill=(60, 60, 65), font=font(18))
c.filter(ImageFilter.GaussianBlur(0.4)).save(OUT / "card048.png")

# --- the DO NOT sign taped to the blender
s = Image.new("RGB", (256, 154), (250, 248, 240))
g = ImageDraw.Draw(s)
g.rectangle([4, 4, 251, 149], outline=(180, 20, 20), width=6)
g.text((128, 52), "DO NOT", fill=(180, 20, 20), font=font(46, True), anchor="mm")
g.text((128, 108), "- Dr. Cortez", fill=(40, 40, 40), font=font(20), anchor="mm")
s.save(OUT / "donot048.png")

# --- 'Mercy' achievement: a pale horse's head in profile on dark, CB achievement-icon style
a = Image.new("RGB", (128, 128), (18, 16, 15))
g = ImageDraw.Draw(a)
g.polygon([(40, 112), (52, 70), (60, 40), (78, 22), (88, 26), (96, 34), (104, 58), (98, 64), (84, 56), (76, 70), (72, 112)], fill=(205, 200, 190))
g.ellipse([82, 34, 89, 41], fill=(20, 18, 18))
g.line([(60, 40), (52, 28)], fill=(205, 200, 190), width=6)
a = a.filter(ImageFilter.GaussianBlur(0.8))
a.save(OUT / "achv042.png")
print("wrote soil042, card048, donot048, achv042")
