"""Achievement icons for the annex's own achievements (game/assets/annex/achv*.png), 64x64 like CB's
GFX/menu/achievements/*.jpg: a grey, grainy crop of an in-game photo with a symbol and a rim.

Run: python achv.py [outdir]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageOps

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SYM = "C:/Windows/Fonts/seguisym.ttf"

# (file, photo, crop box as fractions of the photo, glyph, rim colour)
ICONS = [
    ("achv007a", "photo007.png", (0.36, 0.30, 0.64, 0.78), "\u265F", (176, 120, 70)),   # pawn, bronze
    ("achv007b", "photo007.png", (0.36, 0.30, 0.64, 0.78), "\u265E", (190, 190, 200)),  # knight, silver
    ("achv007c", "photo007.png", (0.36, 0.30, 0.64, 0.78), "\u265A", (230, 190, 70)),   # king, gold
    ("achv052", "photo052.png", (0.48, 0.25, 0.86, 0.75), "\u231A", (150, 170, 150)),  # the platform clock, on the train
    ("achv055", "photo055.png", (0.40, 0.05, 0.75, 0.80), "\u2205", (200, 200, 205)),  # empty set: it is not round
    ("achv057", "photo057.png", (0.30, 0.10, 0.70, 0.90), "\u231B", (150, 140, 120)),  # hourglass: a minute among the stones
    ("achv060", "photo060.png", (0.25, 0.10, 0.75, 0.90), "\u2668", (230, 70, 50)),  # steam over a fire: SCP-060-Alpha put out
    ("achv063", "photo063.png", (0.25, 0.10, 0.75, 0.90), "\u26B1", (160, 155, 145)),  # an urn of ashes: SCP-173 scrubbed to dust
    ("achv097", "photo097.png", (0.25, 0.15, 0.75, 0.85), "\u266B", (230, 130, 40)),   # beamed notes, pumpkin orange: joined the dance
    ("achv091", "photo091.png", (0.30, 0.25, 0.70, 0.80), "\u21BA", (200, 160, 110)),  # a turning-back arrow, sepia: the good old times
    ("achv087", "photo087.png", (0.25, 0.15, 0.75, 0.85), "\u2193", (150, 40, 35)),   # down: landing 89, as far as the hole
    ("achv087b", "photo087.png", (0.25, 0.15, 0.75, 0.85), "\u2913", (60, 60, 64)),   # down to a bar: the bottom of SCP-087
    ("achv198", "photo198.png", (0.25, 0.15, 0.75, 0.85), "\u2615", (170, 110, 60)),   # a hot drink: out of the gate with SCP-198 still in hand
    ("achv116", "photo116.png", (0.28, 0.2, 0.72, 0.8), "\u2600", (240, 200, 90)),   # the sun: lights on
    ("achv090", "photo090.png", (0.30, 0.38, 0.56, 0.70), "\u26A0", (225, 160, 40)),   # warning sign: you were warned
    ("achv090b", "photo090.png", (0.30, 0.38, 0.56, 0.70), "\u2731", (245, 245, 255)),   # a burst: the universe imploding (solved)
    # SCP-079 has no annex photo: CB's own face texture
    ("achv079a", "../../../reference/scpcb-src/GFX/AIface.jpg", (0.0, 0.0, 1.0, 1.0), "\u21E5", (90, 200, 120)),   # out: an arrow to a bar
    ("achv079b", "../../../reference/scpcb-src/GFX/AIface2.jpg", (0.0, 0.0, 1.0, 1.0), "\u23FB", (200, 60, 50)),  # the power symbol: unplugged
    # the Trifold Wallet's own inventory picture: a dollar sign, gold (15 keycards in it)
    ("achvwallet", "../../../game/assets/annex/items/INVtrifold.png", (0.0, 0.0, 1.0, 1.0), "$", (230, 190, 70)),
    # Paper Trail: every SCP document in one run - the Storage Clipboard's picture, a section sign, paper white
    ("achvdocs", "../../../game/assets/annex/items/INVstorageclip.png", (0.0, 0.0, 1.0, 1.0), "\u00A7", (225, 220, 200)),
    # beating the game on Safe / Euclid / Chaos (Keter is CB's): the credits' logo, rimmed in the difficulty's colour
    ("achvsafe", "../../../reference/scpcb-src/GFX/creditsscreen.pt", (0.28, 0.30, 0.72, 0.74), "\u2713", (60, 220, 80)),
    ("achveuclid", "../../../reference/scpcb-src/GFX/creditsscreen.pt", (0.28, 0.30, 0.72, 0.74), "\u2713", (230, 220, 50)),
    ("achvchaos", "../../../reference/scpcb-src/GFX/creditsscreen.pt", (0.28, 0.30, 0.72, 0.74), "\u2620", (190, 60, 255)),
]


def icon(photo, box, glyph, rim):
    im = Image.open(HERE / "photos" / photo).convert("RGB")
    w, h = im.size
    l, t, r, b = box
    side = int(min((r - l) * w, (b - t) * h))
    cx, cy = int((l + r) / 2 * w), int((t + b) / 2 * h)
    im = im.crop((cx - side // 2, cy - side // 2, cx + side // 2, cy + side // 2)).resize((64, 64), Image.LANCZOS)
    g = ImageOps.grayscale(im)
    a = np.asarray(g).astype(np.float32) * 0.55
    a += np.random.default_rng(7).normal(0, 9, a.shape)
    g = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGB")
    d = ImageDraw.Draw(g)
    f = ImageFont.truetype(SYM, 44)
    x0, y0, x1, y1 = d.textbbox((0, 0), glyph, font=f)
    pos = ((64 - (x1 - x0)) / 2 - x0, (64 - (y1 - y0)) / 2 - y0)
    d.text(pos, glyph, font=f, fill=(245, 240, 228), stroke_width=2, stroke_fill=(15, 12, 10))
    d.rectangle((0, 0, 63, 63), outline=rim, width=3)
    d.rectangle((3, 3, 60, 60), outline=(0, 0, 0), width=1)
    return g


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for name, photo, box, glyph, rim in ICONS:
        icon(photo, box, glyph, rim).save(OUT / f"{name}.png")
        print("wrote", f"{name}.png")
