"""SCP-077's runes, drawn (user 2026-12-16: the rune text on the wall wanted a proper format for the cell).

runes077.png       1024x128 atlas, eight carved rune forms (transparent), one per binder notation token, in this order:
                   |<  X  /|\\  <>  ^  |>|  M  Y      (Scp077.RuneTokens) - used as carvings on the skull
whiteboard077.png  1024x683: the linguists' rune key in marker - each carved form drawn beside its binder notation,
                   the reading procedure, the struck-out pages, over the ghosts of old phonetics

Run: python tools/annex_assets/runes077.py
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
FONTS = "C:/Windows/Fonts"
TOKENS = ["|<", "X", "/|\\", "<>", "^", "|>|", "M", "Y"]

# each rune as strokes in a unit box (0..1, y down): angular, wedge-cut, proto-cuneiform-ish
RUNES = {
    "|<": [[(0.3, 0.1), (0.3, 0.9)], [(0.75, 0.15), (0.3, 0.5), (0.75, 0.85)], [(0.3, 0.5), (0.5, 0.5)]],
    "X": [[(0.2, 0.12), (0.8, 0.88)], [(0.8, 0.12), (0.2, 0.88)], [(0.42, 0.5), (0.58, 0.5)]],
    "/|\\": [[(0.5, 0.1), (0.5, 0.9)], [(0.5, 0.35), (0.18, 0.75)], [(0.5, 0.35), (0.82, 0.75)], [(0.35, 0.9), (0.65, 0.9)]],
    "<>": [[(0.5, 0.1), (0.15, 0.5), (0.5, 0.9), (0.85, 0.5), (0.5, 0.1)], [(0.5, 0.38), (0.5, 0.62)]],
    "^": [[(0.15, 0.8), (0.5, 0.2), (0.85, 0.8)], [(0.32, 0.8), (0.68, 0.8)], [(0.5, 0.2), (0.5, 0.05)]],
    "|>|": [[(0.22, 0.1), (0.22, 0.9)], [(0.78, 0.1), (0.78, 0.9)], [(0.22, 0.25), (0.62, 0.5), (0.22, 0.75)]],
    "M": [[(0.15, 0.9), (0.15, 0.15), (0.5, 0.55), (0.85, 0.15), (0.85, 0.9)], [(0.5, 0.55), (0.5, 0.85)]],
    "Y": [[(0.5, 0.5), (0.5, 0.92)], [(0.15, 0.1), (0.5, 0.5), (0.85, 0.1)], [(0.5, 0.1), (0.5, 0.28)]],
}


def font(name, size):
    try:
        return ImageFont.truetype(os.path.join(FONTS, name), size)
    except OSError:
        return ImageFont.load_default()


def draw_rune(d, tok, x, y, size, col, width, rng=None, wedge=False):
    for stroke in RUNES[tok]:
        pts = [(x + px * size + (rng.uniform(-2, 2) if rng else 0), y + py * size + (rng.uniform(-2, 2) if rng else 0)) for px, py in stroke]
        d.line(pts, fill=col, width=width, joint="curve")
        if wedge:   # a cut wedge head at each stroke's start, like a stylus pressed into the bone
            (x0, y0), (x1, y1) = pts[0], pts[1]
            a = math.atan2(y1 - y0, x1 - x0)
            w = width * 1.3
            tri = [(x0 + math.cos(a + 2.4) * w, y0 + math.sin(a + 2.4) * w), (x0 + math.cos(a - 2.4) * w, y0 + math.sin(a - 2.4) * w), (x0 + math.cos(a) * w * 1.6, y0 + math.sin(a) * w * 1.6)]
            d.polygon(tri, fill=col)


def atlas():
    img = Image.new("RGBA", (1024, 128), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for i, t in enumerate(TOKENS):
        draw_rune(d, t, i * 128 + 18, 14, 92, (255, 255, 255, 255), 11, wedge=True)
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    img.save(os.path.join(OUT, "runes077.png"))


def board():
    rng = random.Random(77)
    W, H = 1024, 683
    img = Image.new("RGB", (W, H), (236, 238, 236))
    d = ImageDraw.Draw(img)
    for y in range(H):
        v = int(8 * y / H)
        d.line([(0, y), (W, y)], fill=(236 - v, 238 - v, 236 - v))
    # ghosts of old phonetic notes, half wiped
    ghost = Image.new("L", (W, H), 0)
    g = ImageDraw.Draw(ghost)
    small = font("Inkfree.ttf", 30)
    for i, line in enumerate(["/ka/ /zoth/ /rael/", "vowel length??", "glottal stop after UL", "ask Dr. Voss re: 2nd syll"]):
        g.text((560 + rng.uniform(-10, 10), 470 + i * 46), line, font=small, fill=rng.randint(25, 45))
    ghost = ghost.filter(ImageFilter.GaussianBlur(2.5))
    img = Image.composite(Image.new("RGB", (W, H), (155, 160, 168)), img, ghost)
    d = ImageDraw.Draw(img)
    blue, red, black = (25, 45, 125), (175, 25, 25), (30, 30, 34)
    head = font("segoepr.ttf", 46)
    hand = font("Inkfree.ttf", 34)
    code = font("consolab.ttf", 34)
    d.text((40, 18), "SCP-077  RUNE KEY", font=head, fill=black)
    d.text((610, 40), "carved form -> binder notation", font=font("Inkfree.ttf", 28), fill=blue)
    d.line([(40, 86), (980, 88)], fill=black, width=3)
    # the key: two rows of four cells, a drawn rune and its notation, boxed in marker
    for i, t in enumerate(TOKENS):
        cx, cy = 40 + (i % 4) * 240, 104 + (i // 4) * 168
        d.rectangle([cx, cy, cx + 220, cy + 150], outline=(90, 95, 110), width=2)
        draw_rune(d, t, cx + 14, cy + 18, 112, blue, 8, rng)
        d.text((cx + 128, cy + 54), "=", font=code, fill=black)
        d.text((cx + 150, cy + 54), t, font=code, fill=red)
    # the procedure
    y = 438
    for k, line in enumerate(["1. Read the runes ON THE BONE - they change", "    after EVERY reading.", "2. Find the matching page in Binder 077-R.", "3. Read it aloud EXACTLY. Stress the 2nd syllable."]):
        d.text((44, y + k * 40), line, font=hand, fill=black)
    d.text((44, y + 4 * 40 + 2), "NEVER SKIP A LINE", font=font("segoepr.ttf", 40), fill=red)
    d.line([(44, y + 4 * 40 + 54), (420, y + 4 * 40 + 56)], fill=red, width=4)
    d.text((560, 612), "Pages B-2, D-1 killed their", font=font("Inkfree.ttf", 30), fill=red)
    d.text((560, 644), "readers. DO NOT USE.", font=font("Inkfree.ttf", 30), fill=red)
    img.save(os.path.join(OUT, "whiteboard077.png"))


if __name__ == "__main__":
    atlas()
    board()
    print("wrote runes077.png, whiteboard077.png")
