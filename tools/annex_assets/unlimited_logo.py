"""'UNLIMITED' for the main menu (user 2026-12-18): drawn beside CB's 'CONTAINMENT BREACH' on back.jpg in the same
worn stencil lettering - the Stencil face, scuffed and scan-lined like the logo, with a little dried blood.
Output: game/assets/menu/unlimited.png (transparent, drawn by MainMenu at back.jpg's own scale)."""
import os, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(__file__)
OUT = os.path.join(HERE, "..", "..", "game", "assets", "menu", "unlimited.png")
rnd = random.Random(1999)
font = ImageFont.truetype("C:/Windows/Fonts/STENCIL.TTF", 50)
text = "UNLIMITED"
box = font.getbbox(text)
W, H = box[2] - box[0] + 16, box[3] - box[1] + 16
mask = Image.new("L", (W, H), 0)
ImageDraw.Draw(mask).text((8 - box[0], 8 - box[1]), text, font=font, fill=255)
mask = mask.filter(ImageFilter.MaxFilter(3))   # CB's lettering is heavier than the Stencil face
# wear: speckle holes and scratches knocked out of the letters
wear = Image.new("L", (W, H), 255); wd = ImageDraw.Draw(wear)
for _ in range(450):
    x, y, r = rnd.uniform(0, W), rnd.uniform(0, H), rnd.uniform(0.3, 1.6)
    wd.ellipse([x - r, y - r, x + r, y + r], fill=rnd.randint(60, 170))
for _ in range(30):
    x, y = rnd.uniform(0, W), rnd.uniform(0, H)
    wd.line([x, y, x + rnd.uniform(-30, 30), y + rnd.uniform(-6, 6)], fill=rnd.randint(40, 160), width=1)
wear = wear.filter(ImageFilter.GaussianBlur(0.5))
# CB's scan lines (every other row a touch darker)
for y in range(0, H, 2): wd.line([0, y, W, y], fill=200)
alpha = Image.composite(Image.new("L", (W, H), 0), mask, Image.eval(wear, lambda v: 255 - v))
alpha = Image.eval(alpha, lambda v: v)
# colour: the logo's dirty off-white, with a smear of dried blood over the start
col = Image.new("RGB", (W, H), (226, 224, 220)); cd = ImageDraw.Draw(col)
for _ in range(7):
    x, y, r = rnd.uniform(0, W * 0.4), rnd.uniform(0, H), rnd.uniform(3, 12)
    cd.ellipse([x - r, y - r, x + r, y + r], fill=(rnd.randint(165, 200), 95, 92))
col = col.filter(ImageFilter.GaussianBlur(2.5))
out = col.convert("RGBA"); out.putalpha(alpha)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
out.save(OUT)
print("wrote", os.path.abspath(OUT), out.size)
