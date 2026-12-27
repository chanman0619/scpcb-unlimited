"""CB-style 30x30 HUD status icons (white glyph, grainy, on transparent) for the debuff row above the
blink meter (Game/GameHud.cs StatusBars). CB only ships BlinkIcon/sprinticon/sneakicon; these follow
their look: a soft white silhouette with film grain. Writes game/assets/hud/debuff_<name>.png.
Run: python tools/annex_assets/debufficons.py"""
import math, os, random
from PIL import Image, ImageDraw, ImageFilter

S = 120  # drawn at 4x, then reduced to 30
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "game", "assets", "hud")
W = 255


def canvas():
    im = Image.new("L", (S, S), 0)
    return im, ImageDraw.Draw(im)


def drop(d, cx, cy, r):
    d.ellipse([cx - r, cy - r * 0.2, cx + r, cy + r * 1.8], fill=W)
    d.polygon([(cx - r * 0.95, cy + r * 0.55), (cx + r * 0.95, cy + r * 0.55), (cx, cy - r * 1.6)], fill=W)


def bleeding():
    im, d = canvas()
    drop(d, 46, 34, 22)
    drop(d, 82, 62, 14)
    drop(d, 56, 88, 10)
    return im


def injured():
    im, d = canvas()
    # a bandage cross, tilted
    b = Image.new("L", (S, S), 0); bd = ImageDraw.Draw(b)
    bd.rounded_rectangle([18, 46, 102, 74], 10, fill=W)
    for x in range(30, 92, 12): bd.line([x, 50, x, 70], fill=90, width=3)
    bd.rectangle([50, 50, 70, 70], fill=150)
    return b.rotate(35, resample=Image.BICUBIC)


def weak():
    im, d = canvas()
    # a heart with a falling line through it (blood loss)
    d.ellipse([18, 26, 62, 70], fill=W); d.ellipse([58, 26, 102, 70], fill=W)
    d.polygon([(21, 58), (99, 58), (60, 102)], fill=W)
    d.line([(26, 52), (44, 52), (52, 38), (62, 76), (72, 52), (94, 52)], fill=0, width=7)
    return im


def sickly():
    im, d = canvas()
    # biohazard trefoil
    cx, cy = 60, 62
    for a in (90, 210, 330):
        r = math.radians(a)
        x, y = cx + math.cos(r) * 24, cy - math.sin(r) * 24
        d.ellipse([x - 22, y - 22, x + 22, y + 22], fill=W)
        x2, y2 = cx + math.cos(r) * 32, cy - math.sin(r) * 32
        d.ellipse([x2 - 14, y2 - 14, x2 + 14, y2 + 14], fill=0)
    d.ellipse([cx - 13, cy - 13, cx + 13, cy + 13], fill=0)
    d.ellipse([cx - 7, cy - 7, cx + 7, cy + 7], fill=W)
    d.ellipse([cx - 40, cy - 40, cx + 40, cy + 40], outline=W, width=5)
    return im


def eye(d, cx, cy, w, h, iris=True):
    d.chord([cx - w, cy - h * 1.6, cx + w, cy + h * 1.6], 200, 340, fill=W)
    d.chord([cx - w, cy - h * 1.6, cx + w, cy + h * 1.6], 20, 160, fill=W)
    d.ellipse([cx - w * 0.9, cy - h * 0.8, cx + w * 0.9, cy + h * 0.8], fill=W)
    if iris:
        d.ellipse([cx - h * 0.75, cy - h * 0.75, cx + h * 0.75, cy + h * 0.75], fill=0)
        d.ellipse([cx - h * 0.3, cy - h * 0.3, cx + h * 0.3, cy + h * 0.3], fill=W)


def irritated():
    im, d = canvas()
    eye(d, 60, 66, 44, 22)
    # red veins read as dark cracks, and tears
    for (x0, y0, x1, y1) in [(22, 64, 36, 58), (98, 64, 86, 72), (40, 50, 48, 58), (82, 50, 74, 58)]:
        d.line([x0, y0, x1, y1], fill=70, width=4)
    for x in (32, 60, 88):
        d.line([x, 20, x + 6, 34], fill=W, width=6)
    return im


def deafened():
    im, d = canvas()
    # an ear, struck through
    d.arc([28, 16, 92, 96], 160, 60, fill=W, width=14)
    d.arc([46, 36, 78, 72], 180, 30, fill=W, width=9)
    d.line([62, 92, 52, 104], fill=W, width=12)
    d.line([20, 20, 100, 100], fill=0, width=18)
    d.line([20, 20, 100, 100], fill=W, width=9)
    return im


def fatigued():
    im, d = canvas()
    # a hunched figure, CB sprint-icon style
    d.ellipse([60, 14, 82, 36], fill=W)
    d.line([(68, 38), (52, 66)], fill=W, width=14)
    d.line([(52, 66), (64, 104)], fill=W, width=11)
    d.line([(52, 66), (38, 100)], fill=W, width=11)
    d.line([(62, 46), (84, 64)], fill=W, width=9)
    for i, y in enumerate((24, 40, 56)):
        d.line([(16 + i * 4, y), (34 + i * 4, y)], fill=W, width=5)
    return im


def blurred():
    im, d = canvas()
    eye(d, 60, 60, 40, 20)
    im = im.filter(ImageFilter.GaussianBlur(5))
    d = ImageDraw.Draw(im)
    for dx in (-10, 10):
        d.ellipse([60 + dx - 14, 46, 60 + dx + 14, 74], outline=160, width=3)
    return im


def nauseous():
    im, d = canvas()
    # a face with a spiral stomach
    d.ellipse([22, 14, 98, 90], outline=W, width=8)
    d.line([38, 40, 52, 46], fill=W, width=7); d.line([82, 40, 68, 46], fill=W, width=7)
    pts = [(60 + math.cos(t) * t * 2.2, 66 + math.sin(t) * t * 1.6) for t in [i * 0.3 for i in range(30)]]
    d.line(pts, fill=W, width=5)
    drop(d, 92, 92, 9)
    return im


def disease():
    im, d = canvas()
    # a virus: a ball with knobbed spikes
    cx, cy = 60, 60
    for k in range(10):
        a = k * math.pi * 2 / 10
        x, y = cx + math.cos(a) * 40, cy + math.sin(a) * 40
        d.line([cx, cy, x, y], fill=W, width=6)
        d.ellipse([x - 8, y - 8, x + 8, y + 8], fill=W)
    d.ellipse([cx - 28, cy - 28, cx + 28, cy + 28], fill=W)
    for (x, y) in [(50, 52), (68, 64), (56, 72)]:
        d.ellipse([x - 6, y - 6, x + 6, y + 6], fill=60)
    return im


def unnerved():
    im, d = canvas()
    # a head in profile with a jagged mind
    d.ellipse([24, 14, 92, 86], fill=W)
    d.polygon([(30, 60), (18, 76), (34, 78)], fill=W)
    d.rectangle([52, 80, 80, 106], fill=W)
    d.line([(36, 44), (48, 30), (56, 52), (66, 26), (74, 50), (84, 36)], fill=0, width=7)
    return im


def shaken():
    im, d = canvas()
    # a figure with motion lines either side
    d.ellipse([48, 12, 72, 36], fill=W)
    d.rounded_rectangle([44, 38, 76, 76], 8, fill=W)
    d.line([(52, 76), (46, 106)], fill=W, width=11); d.line([(68, 76), (74, 106)], fill=W, width=11)
    for x in (18, 30, 90, 102):
        d.arc([x - 10, 30, x + 10, 90], 300 if x < 60 else 120, 60 if x < 60 else 240, fill=W, width=5)
    return im


def corroding():
    im, d = canvas()
    # SCP-106's touch: a hand print dripping
    d.ellipse([34, 50, 86, 98], fill=W)
    for i, (x, h) in enumerate([(34, 30), (48, 40), (62, 42), (76, 34)]):
        d.rounded_rectangle([x - 1, 56 - h, x + 11, 66], 6, fill=W)
    d.rounded_rectangle([82, 62, 102, 74], 6, fill=W)
    for x in (44, 60, 76):
        d.line([x, 96, x, 112], fill=W, width=6)
    return im


def biohazard():
    """The biohazard trefoil: three crescents opening outward, a ring through them, an open centre."""
    im, d = canvas()
    c = S / 2 + 4
    def circ(r, dist, ang, fill):
        x = S / 2 + dist * math.cos(ang); y = c + dist * math.sin(ang)
        d.ellipse([x - r, y - r, x + r, y + r], fill=fill)
    angs = [math.radians(a) for a in (-90, 30, 150)]
    for a in angs: circ(25, 23, a, W)          # the three lobes
    for a in angs: circ(17, 31, a, 0)          # hollowed out: crescents opening outward
    d.ellipse([S / 2 - 11, c - 11, S / 2 + 11, c + 11], fill=0)
    d.ellipse([S / 2 - 18, c - 18, S / 2 + 18, c + 18], outline=W, width=6)   # the ring
    d.ellipse([S / 2 - 6, c - 6, S / 2 + 6, c + 6], fill=0)
    for a in angs:                              # the gaps where the ring meets each lobe's inner tip
        x = S / 2 + 9 * math.cos(a); y = c + 9 * math.sin(a)
        d.line([x, y, S / 2 + 20 * math.cos(a), c + 20 * math.sin(a)], fill=0, width=5)
    return im


def paranoid():
    """SCP-053's paranoia: a wide, staring eye inside a gun reticle - everyone near her is a threat."""
    im, d = canvas()
    c = S / 2
    d.ellipse([c - 46, c - 46, c + 46, c + 46], outline=W, width=7)
    for a in range(4):
        dx, dy = [(1, 0), (0, 1), (-1, 0), (0, -1)][a]
        d.line([c + dx * 34, c + dy * 34, c + dx * 58, c + dy * 58], fill=W, width=8)
    d.ellipse([c - 30, c - 17, c + 30, c + 17], fill=W)
    d.ellipse([c - 13, c - 13, c + 13, c + 13], fill=0)
    d.ellipse([c - 5, c - 5, c + 5, c + 5], fill=W)
    return im


def radiation():
    """SCP-059's radiation: the trefoil - three blades round a dot, in a ring."""
    im, d = canvas()
    c = S / 2
    for a0 in (-90, 30, 150):
        d.pieslice([c - 46, c - 46, c + 46, c + 46], a0 - 30, a0 + 30, fill=W)
    d.ellipse([c - 15, c - 15, c + 15, c + 15], fill=0)
    d.ellipse([c - 9, c - 9, c + 9, c + 9], fill=W)
    d.ellipse([c - 56, c - 56, c + 56, c + 56], outline=W, width=5)
    return im


def limp():
    """SCP-072's taken foot: a leg ending at the ankle, a crutch beside it."""
    im, d = canvas()
    d.rounded_rectangle([40, 10, 62, 80], 10, fill=W)            # the leg
    d.ellipse([38, 72, 64, 92], fill=W)                          # the stump
    for y in (78, 86): d.line([40, y, 62, y], fill=0, width=3)   # its bandage
    d.line([(88, 14), (80, 108)], fill=W, width=8)               # the crutch
    d.line([(74, 16), (100, 12)], fill=W, width=8)
    d.line([(78, 56), (94, 54)], fill=W, width=6)
    return im


def lump():
    """SCP-074's host lump: a back in profile with a swelling and a louse on it."""
    im, d = canvas()
    d.ellipse([20, 34, 96, 118], fill=W)                         # the back
    d.ellipse([50, 16, 100, 66], fill=W)                         # the lump
    d.ellipse([64, 30, 84, 46], fill=0)                          # the louse in it
    for i in range(3):
        d.line([66 + i * 7, 38, 60 + i * 9, 26], fill=0, width=3)
        d.line([66 + i * 7, 40, 60 + i * 9, 52], fill=0, width=3)
    return im


def guilt():
    """SCP-078's guilt: a bowed head under a weight."""
    im, d = canvas()
    d.rounded_rectangle([30, 6, 90, 30], 4, fill=W)              # the weight
    d.line([60, 30, 60, 40], fill=W, width=6)
    d.ellipse([40, 44, 72, 76], fill=W)                          # the head, bowed forward
    d.pieslice([22, 70, 104, 150], 180, 360, fill=W)             # the shoulders
    d.ellipse([54, 62, 64, 72], fill=0)                          # a tear
    return im


def drowsy():
    """SCP-080's drowsiness: a heavy, half-closed eye and Zs."""
    im, d = canvas()
    d.chord([12, 46, 84, 98], 180, 360, fill=W)                  # the lid down over the eye
    d.arc([12, 60, 84, 98], 0, 180, fill=W, width=6)
    for i, (x, y, s) in enumerate([(78, 34, 14), (94, 16, 10)]):
        d.line([(x, y), (x + s, y)], fill=W, width=5); d.line([(x + s, y), (x, y + s)], fill=W, width=5); d.line([(x, y + s), (x + s, y + s)], fill=W, width=5)
    return im


def nightmare():
    """SCP-080's nightmares: two pale eyes in the dark, smoking."""
    im, d = canvas()
    d.ellipse([10, 26, 110, 110], fill=W)                        # the dark head, as a white silhouette
    for x in (40, 80):
        d.ellipse([x - 11, 58, x + 11, 72], fill=0)              # the eyes, cut out
        for k in range(3): d.arc([x - 6 + k * 3, 30 - k * 8, x + 8 + k * 3, 56 - k * 8], 180, 330, fill=0, width=3)   # smoke
    return im


def coals():
    """SCP-023's curse: two eye sockets, each a burning coal with flames licking up out of it."""
    im, d = canvas()
    for x in (34, 86):
        d.ellipse([x - 22, 62, x + 22, 98], fill=W)              # the coal, glowing
        d.ellipse([x - 9, 74, x + 9, 88], fill=0)                # its dark heart
        # flames: three tongues rising off it
        for dx, h in ((-12, 34), (0, 50), (12, 30)):
            fx = x + dx
            d.polygon([(fx - 8, 70), (fx + 8, 70), (fx + dx * 0.3, 70 - h)], fill=W)
    return im


def lonely():
    im, d = canvas()
    # one small figure with an empty ring of space round it
    d.ellipse([12, 12, 108, 108], outline=W, width=5)
    d.ellipse([51, 40, 69, 58], fill=W)
    d.polygon([(48, 86), (52, 60), (68, 60), (72, 86)], fill=W)
    return im


def arm():
    im, d = canvas()
    # a figure with one arm
    d.ellipse([46, 10, 74, 38], fill=W)
    d.polygon([(38, 44), (82, 44), (76, 108), (44, 108)], fill=W)
    d.line([(82, 48), (100, 84)], fill=W, width=12)
    d.line([(24, 40), (36, 58)], fill=W, width=5)
    d.line([(36, 40), (24, 58)], fill=W, width=5)
    return im


def burnt():
    im, d = canvas()
    # an open hand, a mark in the palm
    d.rounded_rectangle([36, 56, 84, 108], 14, fill=W)
    for x, t in ((38, 26), (50, 16), (62, 18), (74, 28)):
        d.rounded_rectangle([x, t, x + 9, 66], 4, fill=W)
    d.line([(84, 84), (104, 60)], fill=W, width=11)
    d.ellipse([48, 70, 72, 94], fill=0)
    return im


def drown():      # two waves and the top of a head between them (SCP-151)
    im, d = canvas(); d.ellipse([44, 18, 76, 50], fill=W)
    for y in (58, 84):
        pts = [(x, y + 7 * math.sin(x / 9.0)) for x in range(10, 111, 2)]; d.line(pts, fill=W, width=10)
    return im


def flies():      # a fly from above: body, two wings, legs (SCP-149)
    im, d = canvas(); d.ellipse([50, 26, 70, 44], fill=W); d.ellipse([48, 44, 72, 96], fill=W)
    for s in (-1, 1):
        d.polygon([(60 + s * 10, 48), (60 + s * 46, 74), (60 + s * 40, 92), (60 + s * 14, 74)], fill=170)
        for y, e in ((48, 26), (58, 44)): d.line([(60 + s * 10, y), (60 + s * 34, y - 12), (60 + s * 46, e - 8)], fill=W, width=5)
    return im


def shell():      # a clawed arm of plates (SCP-150)
    im, d = canvas()
    for i in range(5): d.ellipse([22 + i * 13, 66 - i * 9, 52 + i * 13, 96 - i * 9], fill=W, outline=0, width=3)
    for a in (-10, 8, 26): d.line([(90, 38), (90 + 20 * math.cos(math.radians(a - 60)), 38 + 26 * math.sin(math.radians(a - 60)))], fill=W, width=8)
    return im


ICONS = dict(paranoid=paranoid, bleeding=bleeding, injured=injured, weak=weak, sickly=sickly, irritated=irritated, deafened=deafened,
             fatigued=fatigued, blurred=blurred, nauseous=nauseous, disease=disease, unnerved=unnerved, shaken=shaken,
             corroding=corroding, biohazard=biohazard, radiation=radiation,
             limp=limp, lump=lump, guilt=guilt, drowsy=drowsy, nightmare=nightmare, coals=coals,
             lonely=lonely, arm=arm, burnt=burnt, drown=drown, flies=flies, shell=shell)


def finish(im, seed):
    rnd = random.Random(seed)
    im = im.filter(ImageFilter.GaussianBlur(1.6)).resize((30, 30), Image.LANCZOS)
    px = im.load()
    out = Image.new("LA", (30, 30))
    op = out.load()
    for y in range(30):
        for x in range(30):
            a = px[x, y]
            g = max(0, min(255, int(rnd.gauss(215, 28))))  # CB's grain
            op[x, y] = (g, a)
    return out


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for i, (name, fn) in enumerate(ICONS.items()):
        finish(fn(), i).save(os.path.join(OUT, f"debuff_{name}.png"))
    # a contact sheet for checking
    sheet = Image.new("RGB", (len(ICONS) * 36 + 6, 42), (0, 0, 0))
    for i, name in enumerate(ICONS):
        ic = Image.open(os.path.join(OUT, f"debuff_{name}.png")).convert("RGBA")
        sheet.paste(ic, (6 + i * 36, 6), ic)
    sheet.resize((sheet.width * 3, sheet.height * 3), Image.NEAREST).save(os.path.join(OUT, "_sheet.png"))
    print("wrote", len(ICONS), "icons to", os.path.abspath(OUT))
