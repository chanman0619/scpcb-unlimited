"""Level 0 keycard (not in CB): CB's Level 1 card art with the yellow turned grey and a 0 in the box.
Writes game/assets/annex/items/keycard0.jpg (model texture) and INVkey0.png (inventory icon, magenta mask)."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "items")
OUT = os.path.join(ROOT, "game", "assets", "annex", "items")
GREY = np.array([176, 178, 182], float)


def degrey(im):
    a = np.asarray(im.convert("RGB")).astype(float)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    # how "yellow" a pixel is: red and green high, blue low
    y = np.clip((np.minimum(r, g) - b) / 160.0, 0, 1)[..., None]
    lum = (0.5 * r + 0.5 * g)[..., None] / 255.0
    out = a * (1 - y) + (GREY * lum) * y
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))


os.makedirs(OUT, exist_ok=True)
card = degrey(Image.open(os.path.join(SRC, "keycard1.jpg")))
d = ImageDraw.Draw(card)
d.rectangle((97, 28, 121, 55), fill=(255, 255, 255))           # the number box, cleared
try:
    f = ImageFont.truetype("arialbd.ttf", 28)
except OSError:
    f = ImageFont.load_default()
d.text((109, 42), "0", fill=(150, 152, 156), font=f, anchor="mm")
card.save(os.path.join(OUT, "keycard0.jpg"), quality=95)

inv = Image.open(os.path.join(SRC, "INVkey1.jpg")).convert("RGB")
a = np.asarray(inv).astype(int)
bg = (a.max(axis=2) < 18)                                        # CB's icon background is black
g = np.asarray(degrey(inv)).copy()
g[bg] = (255, 0, 255)
Image.fromarray(g.astype(np.uint8)).save(os.path.join(OUT, "INVkey0.png"))
print("wrote", OUT)
