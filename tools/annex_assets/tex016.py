"""Textures for SCP-016..020: floor grate, frost, blood pool, mold (assets/annex)."""
import math, random, sys
from PIL import Image, ImageDraw, ImageFilter
out = sys.argv[1] if len(sys.argv) > 1 else "game/assets/annex"
random.seed(16)

# grate: steel bars on black, tiling 256
g = Image.new("RGB", (256, 256), (12, 12, 13))
d = ImageDraw.Draw(g)
for i in range(0, 256, 32):
    d.rectangle([i, 0, i + 7, 255], fill=(92, 94, 98))
    d.rectangle([0, i, 255, i + 5], fill=(78, 80, 84))
    d.line([i + 1, 0, i + 1, 255], fill=(130, 132, 136))
g = g.filter(ImageFilter.GaussianBlur(0.6))
g.save(f"{out}/grate.png")

# ice/frost: white noise, blurred, tiling
f = Image.new("L", (256, 256))
px = f.load()
for y in range(256):
    for x in range(256):
        px[x, y] = 150 + random.randint(0, 105)
f = f.filter(ImageFilter.GaussianBlur(1.4))
fd = ImageDraw.Draw(f)
for _ in range(60):  # crystal scratches
    x, y = random.randint(0, 255), random.randint(0, 255)
    a = random.uniform(0, math.pi)
    l = random.randint(8, 30)
    fd.line([x, y, x + l * math.cos(a), y + l * math.sin(a)], fill=255, width=1)
Image.merge("RGB", (f.point(lambda v: int(v * 0.92)), f.point(lambda v: int(v * 0.97)), f)).save(f"{out}/ice.png")

# blood pool: dark red blobs with an alpha edge
b = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
m = Image.new("L", (256, 256), 0)
md = ImageDraw.Draw(m)
md.ellipse([60, 70, 196, 186], fill=255)
for _ in range(14):
    r = random.randint(10, 34); x = random.randint(50, 206); y = random.randint(50, 206)
    md.ellipse([x - r, y - r, x + r, y + r], fill=255)
for _ in range(20):
    r = random.randint(2, 6); a = random.uniform(0, 2 * math.pi); dd = random.randint(90, 120)
    x = 128 + dd * math.cos(a); y = 128 + dd * math.sin(a)
    md.ellipse([x - r, y - r, x + r, y + r], fill=255)
m = m.filter(ImageFilter.GaussianBlur(2.5)).point(lambda v: 0 if v < 100 else min(255, (v - 100) * 3))
col = Image.new("RGBA", (256, 256), (88, 6, 8, 255))
cd = ImageDraw.Draw(col)
for _ in range(400):
    x, y = random.randint(0, 255), random.randint(0, 255)
    cd.point((x, y), fill=(60 + random.randint(0, 40), 4, 6, 255))
col.putalpha(m)
col.save(f"{out}/blood.png")

# mold (SCP-020, seen only on camera): fuzzy grey-green colonies with an alpha edge
mo = Image.new("L", (256, 256), 0)
mod = ImageDraw.Draw(mo)
for _ in range(90):
    r = random.randint(3, 22); x = random.gauss(128, 45); y = random.gauss(128, 45)
    mod.ellipse([x - r, y - r, x + r, y + r], fill=random.randint(120, 255))
mo = mo.filter(ImageFilter.GaussianBlur(3))
c = Image.new("RGBA", (256, 256), (70, 82, 52, 255))
cpx = c.load()
for y in range(256):
    for x in range(256):
        v = random.randint(-18, 18)
        cpx[x, y] = (70 + v, 84 + v, 50 + v // 2, 255)
c.putalpha(mo.point(lambda v: min(255, int(v * 1.3))))
c.save(f"{out}/mold.png")
print("ok")
