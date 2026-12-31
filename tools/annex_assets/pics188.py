"""Pictures for SCP-188 (three old field photographs), SCP-189 (what's under the microscope) and SCP-190 (the test board). All drawn here.
Run: python tools/annex_assets/pics188.py"""
import os, math, numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
O = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets", "annex"); F = lambda n, s: ImageFont.truetype(n, s); g = np.random.default_rng(188)
def cloudy(w, h, cells, seed):
    r = np.random.default_rng(seed); out = np.zeros((h, w))
    for k in range(4): n = cells * 2 ** k; out += np.asarray(Image.fromarray((r.random((n, n)) * 255).astype("uint8")).resize((w, h), Image.BICUBIC), float) / 255 / 2 ** k
    return (out - out.min()) / (out.max() - out.min())
def save(a, n): (a if isinstance(a, Image.Image) else Image.fromarray(np.clip(a, 0, 255).astype("uint8"))).convert("RGB").save(os.path.join(O, n), quality=90); print(n)
# ---- 1920s: wheat from the top of a ladder, a barn roof, a kite
def field(name, kind, seed, cap):
    W, H = 992, 736; im = Image.new("L", (W, H), 0); D = ImageDraw.Draw(im); cx, cy = 500, 390
    def sq(x, y): return (cx + x, cy + y * .62)          # seen slantwise
    if kind == "fractal":
        def br(x, y, a, l, w):
            if l < 9: return
            X, Y = x + math.cos(a) * l, y + math.sin(a) * l; D.line([sq(x, y), sq(X, Y)], fill=255, width=max(2, int(w)))
            for s in (-1, 1): br(X, Y, a + s * .74, l * .67, w * .72)
        for k in range(5): br(0, 0, k * math.tau / 5 + .3, 118, 17)
    if kind == "spiral":
        for k in range(6):
            q = [sq(9 * math.exp(.31 * t) * math.cos(t + k * math.tau / 6), 9 * math.exp(.31 * t) * math.sin(t + k * math.tau / 6)) for t in np.linspace(0, 11.6, 220)]; D.line(q, fill=255, width=11, joint="curve")
        for r in (330, 356): D.ellipse([*sq(-r, -r), *sq(r, r)], outline=255, width=8)
    if kind == "leaf":
        for t in np.linspace(-1, 1, 22):
            w = 215 * math.sqrt(max(0, 1 - t * t)) * (1 - .35 * t); x = t * 330
            for s in (-1, 1): D.line([sq(x, 0), sq(x + 70, s * w)], fill=255, width=9)
        D.line([sq(-360, 0), sq(400, 0)], fill=255, width=12)
    m = np.asarray(im.filter(ImageFilter.GaussianBlur(2.2)), float) / 255; yy, xx = np.mgrid[0:H, 0:W] / H
    rows = .5 + .5 * np.sin((xx * 1.2 + yy * .25) * 190); v = 128 + 30 * rows * (.4 + yy) + 34 * (cloudy(W, H, 9, seed) - .5) + g.normal(0, 9, (H, W)); v = v * (1 - .55 * m) + 12 * m
    sky = yy < .16 + .015 * np.sin(xx * 6); v[sky] = 196 + 22 * cloudy(W, H, 3, seed + 1)[sky]; im = Image.fromarray(v.clip(0, 255).astype("uint8")); D = ImageDraw.Draw(im)
    if kind == "fractal": D.polygon([(700, 118), (700, 76), (748, 44), (796, 76), (796, 118)], fill=52); D.rectangle([738, 86, 760, 118], fill=26)
    if kind == "spiral":
        for x in (846, 868): D.ellipse([x - 5, 470, x + 5, 482], fill=30); D.rectangle([x - 6, 482, x + 6, 520], fill=44)
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(.9)), float); a *= 1 - .5 * ((xx / (W / H) - .5) ** 2 + (yy - .5) ** 2) * 1.6
    for _ in range(14): x = int(g.uniform(0, W)); a[:, x:x + 1] += g.uniform(8, 26)
    a = a[..., None] / 255; c = a * np.array([236, 214, 176]) + (1 - a) * np.array([30, 20, 12]); c[:18] = c[-46:] = (214, 204, 178); c[:, :18] = c[:, -18:] = (214, 204, 178); im = Image.fromarray(c.clip(0, 255).astype("uint8")); D = ImageDraw.Draw(im); D.text((34, H - 38), cap, fill=(60, 48, 60), font=F("segoepr.ttf", 21)); save(im, name)
field("field188a.jpg", "fractal", 1, "first morning. nobody had been in it"); field("field188b.jpg", "spiral", 2, "after rain. Mr. H. and boy, for size"); field("field188c.jpg", "leaf", 3, "from the kite. it has seen a leaf")
# ---- the slide: hair at ten thousand times, one of which isn't
W, H = 1000, 1000; yy, xx = np.mgrid[0:H, 0:W]; v = 62 + 30 * cloudy(W, H, 5, 4) + g.normal(0, 7, (H, W))
def rope(x0, y0, x1, y1, bend, w, seed, worm):
    global v
    n = 520; t = np.linspace(0, 1, n); px = x0 + (x1 - x0) * t + bend * np.sin(t * math.pi * (2.6 if worm else 1)); py = y0 + (y1 - y0) * t + (bend * .5 * np.sin(t * 9) if worm else 0); best = np.full((H, W), 1e9); at = np.zeros((H, W))
    for i in range(0, n, 3): d = np.hypot(xx - px[i], yy - py[i]) / (w * ((.35 + .65 * min(1, t[i] * 5)) if worm else 1)); k = d < best; best[k] = d[k]; at[k] = t[i]
    s = np.sqrt(np.clip(1 - best ** 2, 0, 1)); body = 70 + 150 * s + (12 * np.sin(at * (420 if worm else 170)) + (0 if worm else 16 * (np.sin(at * 170 + 3 * np.sin(best * 6)) > .55))) * s; k = best < 1; v[k] = body[k]
    if worm:
        for sx in (-1, 1): d = np.hypot(xx - (px[0] + sx * 20), yy - (py[0] + 16)); v[d < 9] = 26
        d = np.hypot((xx - px[0]) / 1.0, yy - (py[0] - 6)); v[(d < 17) & (d > 9)] = 230; v[d <= 9] = 20
rope(-60, 300, 1060, 520, 60, 60, 1, False); rope(620, -60, 380, 1060, -90, 56, 2, False); rope(300, 640, 900, 860, 120, 50, 3, True)
im = Image.fromarray(np.asarray(Image.fromarray(v.clip(0, 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1.1)))); D = ImageDraw.Draw(im); D.rectangle([0, 940, W, H], fill=10); D.text((24, 952), "189-31   x10,000   15 kV", fill=230, font=F("consola.ttf", 30)); D.line([760, 970, 940, 970], fill=230, width=5); D.text((850, 944), "10 um", fill=230, font=F("consola.ttf", 20), anchor="mm"); save(im, "slide189.jpg")
# ---- the toys, and what each one did
W, H = 1440, 1020; b = np.array([206, 200, 186.]) * (.9 + .12 * cloudy(W, H, 4, 9))[..., None]; im = Image.fromarray(b.astype("uint8")); D = ImageDraw.Draw(im); T = F("arialbd.ttf", 40); S = F("arial.ttf", 27); hand = F("segoeprb.ttf", 27)
D.rectangle([0, 0, W, 92], fill=(120, 22, 20)); D.text((36, 22), "SCP-190: WHAT CAME OUT OF IT", fill=(240, 226, 190), font=T); D.text((W - 36, 32), "LOCKER 23", fill=(240, 226, 190), font=S, anchor="ra")
rows = [("1", "Ball, rubber, red and white", "Bounced 37 times. The 38th was at Dr. Pell. Two ribs, one wall."), ("2", "Elephant, felt, saddle \"HF\"", "Stood on a man's foot. Weighs 300 g. Foot is in eleven pieces."), ("3", "\"See The Big Top!\" (board game)", "Do not let them lose."), ("4", "\"Junior Clown Kit!\"", "Burns, mild. Allergy, permanent. He says it was worth it."), ("5", "Rod, wood, red lacquer", "One touch. The arm was tied in a bow. It took us two days.")]
for i, (n, t, r) in enumerate(rows):
    y = 122 + i * 158; D.rectangle([30, y, W - 30, y + 140], fill=(232, 227, 212), outline=(120, 110, 96), width=2); D.ellipse([52, y + 38, 116, y + 102], fill=(120, 22, 20)); D.text((84, y + 70), n, fill=(240, 226, 190), font=T, anchor="mm"); D.text((144, y + 24), t, fill=(44, 40, 38), font=F("arialbd.ttf", 32)); D.text((144, y + 76), r, fill=(46, 54, 110), font=hand)
D.text((36, 938), "Each one works ONCE. Then it isn't there. Do not put them back in the box.", fill=(150, 26, 22), font=F("arialbd.ttf", 31)); save(im, "board190.png")
