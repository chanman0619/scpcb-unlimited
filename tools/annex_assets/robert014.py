"""SCP-014 (Robert Chetford, "The Concrete Man"): his skin texture for CB's Class-D model.

Starts from CB's janitor.jpg (the same UV layout as classd.b3d) and recolours it by region:
  - skin (face, arms, hands) -> grey concrete: the original shading kept, concrete grain and a
    network of hairline cracks over it (he believed he was "slowly turning into concrete")
  - hair -> black (the article: black hair, brown eyes, round face, looks about 30)
  - shirt -> a 1910s waistcoat over it (confined 1915): dark brown wool, the JANITOR lettering and
    the logo smoothed away
  - trousers -> charcoal wool; shoes stay black

Run with plain python (numpy + Pillow): python tools/annex_assets/robert014.py
Writes game/assets/annex/robert014.png.
"""
import os
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CB = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX")
OUT = os.path.join(ROOT, "game", "assets", "annex", "robert014.png")


def main():
    src = Image.open(os.path.join(CB, "npcs", "janitor.jpg")).convert("RGB")
    a = np.asarray(src).astype(np.float32) / 255.0
    H, W, _ = a.shape
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx, mn = a.max(-1), a.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)

    blue = (b > r + 0.06) & (b > g - 0.02) & (sat > 0.18)              # shirt and trousers
    skin = (r > g) & (g > b * 0.9) & (r - b > 0.12) & (lum > 0.32) & ~blue
    hair = (r >= b) & (lum < 0.38) & (lum > 0.08) & ~blue & ~skin
    ys, xs = np.mgrid[0:H, 0:W] / np.array([H, W]).reshape(2, 1, 1)
    head = (ys > 0.42) & (xs > 0.28) & (xs < 0.97)                    # the head unwrap's block
    hair &= head
    skin |= head & (r > b + 0.08) & (lum > 0.25) & ~hair   # lips, nostrils: reddish but darker
    shirt = blue & (xs < 0.40)
    pants = blue & ~shirt

    out = a.copy()

    # cloth: keep the folds (smoothed luminance) under a new colour, the lettering/logo blurred out
    smooth = np.asarray(src.convert("L").filter(ImageFilter.MedianFilter(31)).filter(ImageFilter.GaussianBlur(5))).astype(np.float32) / 255.0
    fold = np.clip(smooth / max(float(smooth[shirt].mean()), 1e-3), 0.55, 1.35)[..., None]
    out[shirt] = (np.array([0.17, 0.13, 0.1]) * fold)[shirt]          # brown wool waistcoat
    fold_p = np.clip(lum / max(float(lum[pants].mean()), 1e-3), 0.6, 1.3)[..., None]
    out[pants] = (np.array([0.2, 0.2, 0.21]) * fold_p)[pants]          # charcoal trousers

    # hair: black
    out[hair] = (np.array([0.07, 0.06, 0.06]) * np.clip(lum / 0.25, 0.6, 1.4)[..., None])[hair]

    # skin -> concrete: grey from the original shading, grain from CB's concrete, hairline cracks
    conc = Image.open(os.path.join(CB, "map", "concrete.jpg")).convert("L").resize((W, H))
    grain = np.asarray(conc).astype(np.float32) / 255.0
    grain = (grain - grain.mean()) * 0.6
    rng = np.random.default_rng(14)
    cracks = np.zeros((H, W), np.float32)
    for _ in range(140):                                               # random-walk hairlines
        y, x = rng.uniform(0, H), rng.uniform(0, W)
        ang = rng.uniform(0, 2 * np.pi)
        for _ in range(int(rng.uniform(15, 60))):
            ang += rng.normal(0, 0.45)
            y += np.sin(ang) * 2.2; x += np.cos(ang) * 2.2
            iy, ix = int(y) % H, int(x) % W
            cracks[iy, ix] = 1; cracks[iy, (ix + 1) % W] = 0.6
    cracks = np.asarray(Image.fromarray((cracks * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7))).astype(np.float32) / 255.0
    shade = np.clip((lum - float(lum[skin].mean())) * 0.9 + 0.43, 0.12, 0.62)
    grey = np.clip(shade + grain - cracks * 0.35, 0, 1)
    concrete = np.stack([grey * 1.0, grey * 0.97, grey * 0.92], -1)
    # a little of the old skin tone left around the eyes and mouth would read as make-up: none
    m = skin.astype(np.float32)
    m = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)[..., None] / 255.0
    out = out * (1 - m) + concrete * m

    img = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8))
    # the waistcoat front (janitor.jpg's shirt front: collar at x ~210, y ~20, buttons down x ~210):
    # a white shirt and band collar in its V, four brass buttons, a pocket-watch chain
    from PIL import ImageDraw
    d = ImageDraw.Draw(img)
    d.polygon([(163, 14), (262, 14), (212, 128)], fill=(214, 208, 196))
    d.line([(212, 30), (212, 124)], fill=(170, 164, 152), width=2)          # the shirt's placket
    d.polygon([(178, 14), (246, 14), (240, 34), (184, 34)], fill=(232, 228, 218))  # band collar
    for y in (148, 186, 224, 262):
        d.ellipse([205, y - 7, 219, y + 7], fill=(150, 118, 52), outline=(86, 64, 26))
    d.arc([212, 150, 300, 214], 20, 160, fill=(176, 146, 70), width=3)     # watch chain
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img.save(OUT)
    print("wrote", OUT, "skin", int(skin.sum()), "hair", int(hair.sum()), "shirt", int(shirt.sum()), "pants", int(pants.sum()))


if __name__ == "__main__":
    main()
