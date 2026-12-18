"""The desktop icon (user 2026-12-18: "make it the scpcb logo with a white stenciled U on it"): CB's logo.ico design -
the worn SCP emblem in a scratched frame on black - rebuilt at 256 px from the menu's high-res emblem (back.jpg), with a
white Stencil "U" over its lower right. Output: game/assets/icon.ico (16-256 px) and icon.png."""
import os, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps, ImageChops

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "..", "reference", "scpcb-src")
OUT = os.path.join(HERE, "..", "..", "game", "assets")
N = 256
rnd = random.Random(7)

# the emblem from the menu background (white on black): its brightness becomes the emblem's mask
back = Image.open(os.path.join(REF, "GFX", "menu", "back.jpg")).convert("L")
em = back.crop((488, 8, 668, 172))
em = ImageOps.autocontrast(em, cutoff=2)
em = em.resize((210, int(210 * em.height / em.width)), Image.LANCZOS)

ic = Image.new("RGB", (N, N), (6, 6, 6))
# grime
g = Image.effect_noise((N, N), 40).filter(ImageFilter.GaussianBlur(1.2))
ic = Image.blend(ic, Image.merge("RGB", (g, g, g)), 0.12)
# the frame, as in logo.ico
d = ImageDraw.Draw(ic)
d.rectangle([6, 6, N - 7, N - 7], outline=(170, 170, 170), width=4)
emb = Image.new("RGB", em.size, (235, 235, 235))
ic.paste(emb, ((N - em.width) // 2, (N - em.height) // 2 - 6), em)

# the U: Stencil, white, a black edge so it reads over the emblem
font = ImageFont.truetype("C:/Windows/Fonts/STENCIL.TTF", 150)
bb = font.getbbox("U")
w, h = bb[2] - bb[0], bb[3] - bb[1]
m = Image.new("L", (w + 24, h + 24), 0)
ImageDraw.Draw(m).text((12 - bb[0], 12 - bb[1]), "U", font=font, fill=255)
m = m.filter(ImageFilter.MaxFilter(3))
edge = m.filter(ImageFilter.MaxFilter(11))
# worn: a few specks out of the white
wear = Image.new("L", m.size, 255); wd = ImageDraw.Draw(wear)
for _ in range(70):
    x, y, r = rnd.uniform(0, m.width), rnd.uniform(0, m.height), rnd.uniform(0.6, 2.2)
    wd.ellipse([x - r, y - r, x + r, y + r], fill=rnd.randint(70, 180))
white = ImageChops.multiply(m, wear)
ux, uy = N - m.width - 4, N - m.height + 2
ic.paste((0, 0, 0), (ux, uy), edge)
ic.paste((248, 248, 246), (ux, uy), white)

os.makedirs(OUT, exist_ok=True)
ic.save(os.path.join(OUT, "icon.png"))
ic.save(os.path.join(OUT, "icon.ico"), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
print("wrote", os.path.abspath(os.path.join(OUT, "icon.ico")))
