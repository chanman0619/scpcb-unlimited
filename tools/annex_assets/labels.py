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
HEADER = {"SAFE": "label914.jpg", "EUCLID": "label173.jpg", "KETER": "label106.jpg", "EPARCH": "label173.jpg", "THAUMIEL": "label914.jpg"}   # Thaumiel (SCP-122): Safe's header turned violet
ICON = {
    "biohazard": "label008.jpg", "cognitohazard": "label012.jpg", "sentient": "label079.jpg",
    "violent": "label173.jpg", "memetic": "label1123.png", "spacetime": "label914.jpg",
}

def explosive(ic):
    """No CB label has an explosive pictogram (SCP-044): drawn fresh in the sign's colour (sampled from the class-tinted
    stock icon's corner) - a black-edged warning triangle, a starburst and an EXPLOSIVE HAZARD caption."""
    import math
    ic = ic.convert("RGB")
    w, h = ic.size
    bg = ic.getpixel((10, 10))
    out = Image.new("RGB", (w, h), bg)
    d = ImageDraw.Draw(out)
    top, base = (w / 2, 14), h * 0.80
    tri = [top, (8, base), (w - 8, base)]
    d.polygon(tri, fill=(15, 15, 15))
    k = 17
    d.polygon([(w / 2, 14 + k * 2.1), (8 + k * 1.8, base - k), (w - 8 - k * 1.8, base - k)], fill=bg)
    cx, cy, pts = w / 2, h * 0.53, []
    for i in range(24):
        r = 48 if i % 2 == 0 else 21
        a = i * math.pi / 12 - math.pi / 2
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    d.polygon(pts, fill=(15, 15, 15))
    f = ImageFont.truetype(FONT, 25)
    t = "EXPLOSIVE HAZARD"
    tw = d.textlength(t, font=f)
    d.text(((w - tw) / 2, h * 0.845), t, font=f, fill=(15, 15, 15))
    return out

CLASS_HUE = {"SAFE": 120, "EUCLID": 55, "KETER": 0, "THAUMIEL": 272, "EPARCH": 55}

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
    ("013", "SAFE", "cognitohazard"),
    ("014", "SAFE", "sentient"),
    ("015", "EUCLID", "biohazard"),
    ("016", "KETER", "biohazard"),
    ("017", "KETER", "sentient"),
    ("018", "KETER", "spacetime"),
    ("019", "KETER", "sentient"),
    ("020", "KETER", "biohazard"),
    ("021", "SAFE", "biohazard"),
    ("022", "EUCLID", "spacetime"),
    ("023", "EUCLID", "cognitohazard"),
    ("024", "EUCLID", "spacetime"),
    ("025", "SAFE", "cognitohazard"),
    ("026", "EUCLID", "spacetime"),
    ("027", "EUCLID", "biohazard"),
    ("028", "SAFE", "cognitohazard"),
    ("030", "SAFE", "sentient"),
    ("031", "EUCLID", "cognitohazard"),
    ("032", "KETER", "sentient"),
    ("033", "EUCLID", "memetic"),
    ("034", "EUCLID", "violent"),
    ("037", "KETER", "spacetime"),
    ("038", "SAFE", "biohazard"),
    ("039", "EUCLID", "violent"),
    ("040", "EUCLID", "biohazard"),
    ("041", "SAFE", "cognitohazard"),
    ("042", "SAFE", "sentient"),
    ("043", "SAFE", "cognitohazard"),
    ("044", "SAFE", "explosive"),
    ("046", "EUCLID", "biohazard"),
    ("047", "KETER", "biohazard"),
    ("048", "SAFE", "memetic"),
    ("051", "SAFE", "memetic"),
    ("052", "EUCLID", "spacetime"),
    ("053", "EUCLID", "violent"),
    ("054", "SAFE", "sentient"),
    ("055", "KETER", "cognitohazard"),
    ("056", "EUCLID", "sentient"),
    ("057", "KETER", "violent"),
    ("058", "KETER", "violent"),
    ("059", "KETER", "biohazard"),
    ("060", "KETER", "violent"),
    ("061", "SAFE", "memetic"),
    ("062", "EUCLID", "spacetime"),
    ("063", "SAFE", "violent"),
    ("064", "SAFE", "spacetime"),
    ("065", "EUCLID", "biohazard"),
    ("067", "SAFE", "cognitohazard"),
    ("068", "SAFE", "violent"),
    ("069", "EUCLID", "sentient"),
    ("070", "SAFE", "violent"),
    ("072", "SAFE", "violent"),
    ("073", "EUCLID", "sentient"),
    ("074", "EUCLID", "biohazard"),
    ("075", "EUCLID", "violent"),
    ("076", "KETER", "violent"),
    ("077", "EUCLID", "cognitohazard"),
    ("078", "EUCLID", "memetic"),
    ("080", "EUCLID", "sentient"),
    ("081", "EUCLID", "biohazard"),
    ("082", "EUCLID", "violent"),
    ("084", "EUCLID", "spacetime"),
    ("085", "SAFE", "sentient"),
    ("086", "SAFE", "sentient"),
    ("087", "EUCLID", "cognitohazard"),
    ("088", "SAFE", "biohazard"),
    ("090", "KETER", "spacetime"),
    ("091", "SAFE", "cognitohazard"),
    ("092", "SAFE", "memetic"),
    ("093", "EUCLID", "spacetime"),
    ("094", "KETER", "spacetime"),
    ("095", "SAFE", "spacetime"),
    ("096", "EUCLID", "violent"),
    ("097", "EUCLID", "violent"),
    ("098", "SAFE", "violent"),
    ("099", "SAFE", "cognitohazard"),
    ("105", "SAFE", "sentient"),
    ("101", "EUCLID", "violent"),
    ("103", "SAFE", "sentient"),
    ("104", "EUCLID", "cognitohazard"),
    ("107", "SAFE", "biohazard"),
    ("109", "EUCLID", "spacetime"),
    ("111", "SAFE", "sentient"),
    ("113", "SAFE", "biohazard"),
    ("123", "EUCLID", "spacetime"),
    ("114", "EUCLID", "sentient"),
    ("115", "SAFE", "spacetime"),
    ("116", "EUCLID", "sentient"),
    ("117", "SAFE", "spacetime"),
    ("118", "EUCLID", "violent"),
    ("119", "EUCLID", "spacetime"),
    ("120", "SAFE", "spacetime"),
    ("121", "EUCLID", "violent"),
    ("122", "THAUMIEL", "cognitohazard"),
    ("124", "EUCLID", "biohazard"),
    ("125", "EUCLID", "cognitohazard"),
    ("126", "EUCLID", "sentient"),
    ("127", "SAFE", "violent"),
    ("128", "EUCLID", "violent"),
    ("129", "KETER", "biohazard"),
    ("131", "SAFE", "sentient"),
    ("132", "SAFE", "spacetime"),
    ("133", "SAFE", "spacetime"),
    ("134", "SAFE", "sentient"),
    ("135", "EUCLID", "biohazard"),
    ("136", "EUCLID", "cognitohazard"),
    ("137", "EUCLID", "violent"),
    ("138", "SAFE", "sentient"),
    ("139", "EPARCH", "cognitohazard"),
    ("140", "KETER", "cognitohazard"),
    ("141", "SAFE", "cognitohazard"),
    ("142", "SAFE", "cognitohazard"),
    ("143", "EUCLID", "biohazard"),
    ("144", "SAFE", "spacetime"),
    ("145", "EUCLID", "spacetime"),
    ("146", "EUCLID", "cognitohazard"),
    ("147", "EUCLID", "spacetime"),
    ("149", "KETER", "biohazard"),
    ("150", "KETER", "biohazard"),
    ("151", "EUCLID", "cognitohazard"),
    ("152", "SAFE", "cognitohazard"),
    ("153", "EUCLID", "violent"),
    ("154", "EUCLID", "violent"),
    ("155", "SAFE", "spacetime"),
    ("156", "EUCLID", "biohazard"),
    ("157", "EUCLID", "violent"),
    ("158", "EUCLID", "sentient"),
    ("159", "SAFE", "spacetime"),
    ("160", "EUCLID", "violent"),
    ("162", "EUCLID", "cognitohazard"),
    ("163", "SAFE", "sentient"),
    ("164", "EUCLID", "biohazard"),
    ("165", "KETER", "violent"),
    ("167", "SAFE", "spacetime"),
    ("168", "SAFE", "sentient"),
    ("169", "KETER", "violent"),
    ("170", "SAFE", "spacetime"),
    ("171", "EUCLID", "biohazard"),
    ("172", "EUCLID", "sentient"),
    ("174", "EUCLID", "cognitohazard"),
    ("175", "SAFE", "spacetime"),
    ("176", "EUCLID", "spacetime"),
    ("177", "SAFE", "sentient"),
    ("178", "EUCLID", "cognitohazard"),
    ("179", "THAUMIEL", "sentient"),
    ("180", "EUCLID", "cognitohazard"),
    ("181", "SAFE", "sentient"),
    ("182", "EUCLID", "sentient"),
    ("183", "EUCLID", "violent"),
    ("184", "EUCLID", "spacetime"),
    ("185", "SAFE", "spacetime"),
    ("186", "EUCLID", "memetic"),
    ("187", "SAFE", "sentient"),
    ("188", "SAFE", "spacetime"),
    ("189", "SAFE", "biohazard"),
    ("190", "SAFE", "spacetime"),
    ("191", "SAFE", "sentient"),
    ("192", "SAFE", "spacetime"),
    ("193", "SAFE", "biohazard"),
    ("194", "SAFE", "spacetime"),
    ("195", "EUCLID", "violent"),
    ("196", "EUCLID", "sentient"),
    ("197", "SAFE", "sentient"),
    ("198", "EUCLID", "biohazard"),
    ("199", "EUCLID", "biohazard"),
    ("200", "EUCLID", "biohazard"),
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
        if f == name and cls != "THAUMIEL": return CLASS_HUE[cls]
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
    if cls == "THAUMIEL": base = recolor(base, CLASS_HUE[cls])
    out = base.copy()
    # text area: the class label's own background with the old text removed
    ta = clean_text_area(base.crop(TEXT_BOX))
    out.paste(ta, TEXT_BOX[:2])
    d = ImageDraw.Draw(out)
    f1 = ImageFont.truetype(FONT, 56)
    d.text((22, 130), f"SCP-{num}", font=f1, fill=(18, 18, 18))
    line = f"OBJECT CLASS: {cls}"; size = 56
    while size > 30 and d.textlength(line, font=ImageFont.truetype(FONT, size)) > 474: size -= 1   # THAUMIEL is longer than CB's line
    size = 56 if cls in ("SAFE", "EUCLID", "KETER") else size
    d.text((22, 190 + (56 - size) // 2), line, font=ImageFont.truetype(FONT, size), fill=(18, 18, 18))
    # hazard icon, recoloured to the class
    src = ICON["violent" if icon == "explosive" else icon]
    ic = load(src).crop(ICON_BOX)
    if hue_of(src) != CLASS_HUE[cls]:
        ic = recolor(ic, CLASS_HUE[cls])
    if icon == "explosive":
        ic = explosive(ic)
    out.paste(ic, ICON_BOX[:2])
    # the photo
    ph = photo(num)
    if ph is not None:
        out.paste(ph.resize((PHOTO_BOX[2] - PHOTO_BOX[0], PHOTO_BOX[3] - PHOTO_BOX[1]), Image.LANCZOS), PHOTO_BOX[:2])
    out.save(OUT / f"label{num}.png")
    print("wrote", f"label{num}.png", "(no photo)" if ph is None else "")


for args in SCPS:
    if len(sys.argv) > 3 and args[0] not in sys.argv[3:]: continue   # labels.py <cb> <out> [numbers]: only these
    make(*args)
