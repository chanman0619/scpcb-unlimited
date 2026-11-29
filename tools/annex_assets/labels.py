"""CB-style SCP containment labels for the annex (game/assets/annex/labelNNN.png).

Built from CB's own label art (GFX/map/label*.jpg, CC BY-SA 3.0): the class-coloured header, the
grunge background and the hazard icons are taken from existing labels (recoloured to the object
class where needed); the text is redrawn; the picture is an in-game screenshot of our model
(photos/photoNNN.png, taken with --annex-photo=NNN), turned grey and grainy like CB's photos.

Run: python labels.py <CB install dir> <outdir>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

CB = Path(sys.argv[1] if len(sys.argv) > 1 else "../../SCP - Containment Breach v1.3.11")
OUT = Path(sys.argv[2] if len(sys.argv) > 2 else "../../game/assets/annex")
HERE = Path(__file__).parent
MAP = CB / "GFX" / "map"
FONT = "C:/Windows/Fonts/impact.ttf"

def load(name):
    return Image.open(MAP / name).convert("RGB").resize((512, 512), Image.LANCZOS)

# where each class's header comes from, and which label has each hazard icon
HEADER = {"SAFE": "label914.jpg", "EUCLID": "label173.jpg", "KETER": "label106.jpg"}
ICON = {
    "biohazard": "label008.jpg", "cognitohazard": "label012.jpg", "sentient": "label079.jpg",
    "violent": "label173.jpg", "memetic": "label1123.png", "spacetime": "label914.jpg",
}
CLASS_HUE = {"SAFE": 120, "EUCLID": 55, "KETER": 0}

# (number, class, icon)
SCPS = [
    ("002", "EUCLID", "sentient"),
    ("003", "EUCLID", "biohazard"),
    ("004", "EUCLID", "spacetime"),
    ("005", "SAFE", "spacetime"),
    ("006", "SAFE", "biohazard"),
    ("007", "EUCLID", "sentient"),
    ("009", "EUCLID", "biohazard"),
    ("010", "SAFE", "cognitohazard"),
    ("011", "SAFE", "sentient"),
]

HEADER_BOX = (0, 0, 512, 124)
TEXT_BOX = (0, 124, 512, 256)
ICON_BOX = (6, 256, 254, 508)
PHOTO_BOX = (262, 258, 506, 506)


def recolor(img, target_hue):
    """Shift the strongly coloured pixels (the class colour) to the target hue."""
    hsv = np.asarray(img.convert("HSV")).astype(np.int32)
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    mask = (s > 110) & (v > 90)
    h[mask] = int(target_hue / 360 * 255)
    if target_hue == 55:  # CB's yellow is bright and a little less saturated
        v[mask] = np.maximum(v[mask], 230)
    return Image.fromarray(np.stack([h, s, v], -1).astype(np.uint8), "HSV").convert("RGB")


def hue_of(name):
    for cls, f in HEADER.items():
        if f == name: return CLASS_HUE[cls]
    return {"label008.jpg": 55, "label012.jpg": 55, "label079.jpg": 55, "label1123.png": 120}.get(name, 55)


def clean_text_area(img):
    """Remove the old black text: dark pixels take the blurred background around them."""
    a = np.asarray(img).astype(np.float32)
    lum = a.mean(-1)
    text = lum < 150
    bg = a.copy()
    bg[text] = np.nan
    # fill holes by repeated blurring of the known background
    filled = np.where(text[..., None], 0, a)
    weight = (~text).astype(np.float32)
    for r in (6, 14, 30):
        fb = np.asarray(Image.fromarray(filled.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32)
        wb = np.asarray(Image.fromarray((weight * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32)[..., None] / 255
        est = fb / np.maximum(wb, 1e-3)
        a = np.where(text[..., None], est, a)
    return Image.fromarray(a.clip(0, 255).astype(np.uint8))


def photo(num):
    p = HERE / "photos" / f"photo{num}.png"
    if not p.exists():
        return None
    im = Image.open(p).convert("L")
    w, h = im.size
    s = min(w, h) - 120
    im = im.crop(((w - s) // 2, 110, (w - s) // 2 + s, 110 + s))
    im = ImageOps.autocontrast(im, cutoff=1)
    g = np.asarray(im).astype(np.float32)
    g = g * 0.85 + 20 + np.random.default_rng(int(num)).normal(0, 9, g.shape)
    return Image.fromarray(g.clip(0, 255).astype(np.uint8)).convert("RGB")


def make(num, cls, icon):
    base = load(HEADER[cls])
    out = base.copy()
    # text area: the class label's own background with the old text removed
    ta = clean_text_area(base.crop(TEXT_BOX))
    out.paste(ta, TEXT_BOX[:2])
    d = ImageDraw.Draw(out)
    f1 = ImageFont.truetype(FONT, 56)
    d.text((22, 130), f"SCP-{num}", font=f1, fill=(18, 18, 18))
    d.text((22, 190), f"OBJECT CLASS: {cls}", font=f1, fill=(18, 18, 18))
    # hazard icon, recoloured to the class
    src = ICON[icon]
    ic = load(src).crop(ICON_BOX)
    if hue_of(src) != CLASS_HUE[cls]:
        ic = recolor(ic, CLASS_HUE[cls])
    out.paste(ic, ICON_BOX[:2])
    # the photo
    ph = photo(num)
    if ph is not None:
        out.paste(ph.resize((PHOTO_BOX[2] - PHOTO_BOX[0], PHOTO_BOX[3] - PHOTO_BOX[1]), Image.LANCZOS), PHOTO_BOX[:2])
    out.save(OUT / f"label{num}.png")
    print("wrote", f"label{num}.png", "(no photo)" if ph is None else "")


for args in SCPS:
    make(*args)
