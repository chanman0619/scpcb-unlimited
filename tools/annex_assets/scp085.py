"""SCP-085 "Cassy": her figure (a hand-drawn cartoon girl in pencil, transparent: cassy085.png, and her sitting with her
back turned when she's lonely: cassy085_sad.png), her 1964 Mustang drawing on pad paper (mustang085.png), the pad's
blank page (pad085.png), and the room's sounds: scribble085.wav (pencil), incin085.wav (the incinerator's burner),
booth085.wav (the search booth's alarm buzzer).
Run: python tools/annex_assets/scp085.py
"""
import os, math, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
rng = np.random.default_rng(85)
GRAPH = (52, 52, 58, 255)


def wobbly(d, pts, w=4, col=GRAPH, jit=1.2):
    """A pencil stroke: the polyline drawn twice with a little jitter (a hand goes over its lines)."""
    for _ in range(2):
        q = [(x + rng.normal(0, jit), y + rng.normal(0, jit)) for x, y in pts]
        d.line(q, fill=col, width=w, joint="curve")


def ellipse_pts(cx, cy, rx, ry, a0=0, a1=360, n=40):
    return [(cx + rx * math.cos(math.radians(a)), cy + ry * math.sin(math.radians(a))) for a in np.linspace(a0, a1, n)]


def cassy(sad=False):
    im = Image.new("RGBA", (256, 384), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx = 128
    if not sad:
        wobbly(d, ellipse_pts(cx, 80, 46, 52))                                     # head
        for s in (-1, 1):                                                           # pigtails with bows
            wobbly(d, [(cx + s * 44, 60), (cx + s * 70, 74), (cx + s * 78, 110), (cx + s * 66, 132)], 5)
            wobbly(d, [(cx + s * 40, 56), (cx + s * 56, 44), (cx + s * 56, 66), (cx + s * 40, 56)], 3)
        wobbly(d, [(cx - 44, 60), (cx - 20, 34), (cx + 10, 30), (cx + 44, 58)], 4)  # fringe
        for s in (-1, 1): d.ellipse([cx + s * 17 - 5, 74, cx + s * 17 + 5, 86], fill=GRAPH)   # eyes
        wobbly(d, ellipse_pts(cx, 98, 16, 10, 20, 160, 12), 3)                     # smile
        wobbly(d, [(cx, 132), (cx - 52, 268), (cx + 52, 268), (cx, 132)], 4)        # dress
        for s in (-1, 1):
            wobbly(d, [(cx + s * 14, 160), (cx + s * 58, 200), (cx + s * 70, 186)], 4)   # arms, one waving
            wobbly(d, [(cx + s * 20, 268), (cx + s * 22, 340), (cx + s * 36, 342)], 4)   # legs
        wobbly(d, [(cx + 70, 186), (cx + 82, 168)], 3)                              # waving hand
    else:
        # sitting hunched, seen from behind, knees up
        wobbly(d, ellipse_pts(cx, 150, 40, 44))
        for s in (-1, 1): wobbly(d, [(cx + s * 38, 140), (cx + s * 60, 160), (cx + s * 62, 196)], 5)
        wobbly(d, [(cx - 50, 200), (cx - 60, 300), (cx + 60, 300), (cx + 50, 200), (cx - 50, 200)], 4)
        wobbly(d, [(cx - 80, 304), (cx + 80, 304)], 3)                               # the floor line
    return im.filter(ImageFilter.GaussianBlur(0.6))


def paper(w, h):
    a = np.full((h, w, 3), (246, 243, 232), np.float32)
    a += rng.normal(0, 3, (h, w, 1))
    for y in range(40, h, 28): a[y:y + 1, 18:w - 18] = (200, 210, 226)            # faint ruled lines
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")


def mustang():
    im = paper(1024, 768)
    d = ImageDraw.Draw(im)
    body = [(140, 470), (150, 420), (260, 400), (390, 330), (560, 318), (680, 340), (760, 400), (880, 414), (900, 470), (880, 500), (140, 500), (140, 470)]
    wobbly(d, body, 5)
    wobbly(d, [(400, 340), (450, 400), (680, 400), (660, 345)], 4)                 # windows
    wobbly(d, [(560, 322), (560, 400)], 4)
    for x in (270, 740):                                                           # wheels and hubs
        wobbly(d, ellipse_pts(x, 498, 62, 62), 5); wobbly(d, ellipse_pts(x, 498, 26, 26), 3)
    wobbly(d, [(150, 440), (190, 440)], 4)                                         # headlight
    wobbly(d, [(470, 440), (520, 470)], 3)                                         # the running horse badge, roughly
    wobbly(d, [(80, 570), (950, 570)], 2)                                          # the road
    for k in range(8): wobbly(d, [(120 + k * 100, 600), (170 + k * 100, 600)], 2)
    font = ImageFont.truetype(os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "font", "Journal", "Journal.ttf"), 46)
    d.text((140, 630), "1964 Mustang - mine one day!!   - Cassy", fill=GRAPH, font=font)
    return im


def snd(name, x, sr=22050):
    x = np.clip(x, -1, 1)
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes((x * 32767).astype(np.int16).tobytes())


def bp(x, lo, hi, sr=22050):
    f = np.fft.rfft(x); fr = np.fft.rfftfreq(len(x), 1 / sr)
    return np.fft.irfft(f * ((fr > lo) & (fr < hi)), len(x))


def main():
    cassy().save(os.path.join(OUT, "cassy085.png"))
    cassy(True).save(os.path.join(OUT, "cassy085_sad.png"))
    m = mustang()
    m.save(os.path.join(OUT, "mustang085.png"))
    # for the label photo: the same drawing with Cassy herself standing beside her car, waving
    fig = cassy().resize((230, 345))
    m.alpha_composite(fig, (770, 190))
    m.save(os.path.join(OUT, "mustang085_cassy.png"))
    paper(512, 640).save(os.path.join(OUT, "pad085.png"))
    sr = 22050
    # pencil: bursts of filtered grain, strokes of 80-250 ms
    n = int(sr * 1.6); x = np.zeros(n)
    t = 0
    while t < n - sr // 5:
        L = int(sr * rng.uniform(0.08, 0.25)); env = np.sin(np.linspace(0, np.pi, L)) ** 0.6
        x[t:t + L] += bp(rng.normal(0, 1, L), 2500, 9000) * env * rng.uniform(0.25, 0.45)
        t += L + int(sr * rng.uniform(0.03, 0.12))
    snd("scribble085.wav", x * 0.8)
    # the burner: low roar and flicker, 3 s, fading in
    n = sr * 3; tt = np.arange(n) / sr
    roar = bp(rng.normal(0, 1, n), 60, 900) * (0.6 + 0.4 * np.sin(2 * np.pi * 7 * tt) * rng.uniform(0.5, 1)) * np.minimum(1, tt * 2) * np.minimum(1, (3 - tt) * 2)
    snd("incin085.wav", roar * 0.5)
    # the booth alarm: a harsh 2-tone buzzer, 2 s
    n = sr * 2; tt = np.arange(n) / sr
    f = np.where((tt * 4).astype(int) % 2 == 0, 520, 440)
    buzz = np.sign(np.sin(2 * np.pi * np.cumsum(f) / sr)) * 0.35
    snd("booth085.wav", bp(buzz, 200, 4000))
    print("wrote cassy085(_sad).png mustang085.png pad085.png scribble085.wav incin085.wav booth085.wav")


if __name__ == "__main__":
    main()
