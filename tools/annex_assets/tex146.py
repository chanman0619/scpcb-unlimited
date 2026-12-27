"""Pictures for the 146-155 round, all painted here. Writes game/assets/annex/*.png. Run: python tools/annex_assets/tex146.py [names]"""
import math, os, sys, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets", "annex"); _only = sys.argv[1:]
rng = np.random.default_rng(146); R = random.Random(146)
def noise(w, h, s, octv=4, wrap=False):
    a = np.zeros((h, w)); k = 1.0
    for o in range(octv):
        gw, gh = max(2, int(w / s * 2 ** o)), max(2, int(h / s * 2 ** o)); g = rng.random((gh, gw)).astype(np.float32)
        if wrap: g = np.pad(g, 2, mode="wrap"); im = Image.fromarray(g, "F").resize((int(w * (gw + 4) / gw), int(h * (gh + 4) / gh)), Image.BICUBIC); ox, oy = int(2 * w / gw), int(2 * h / gh); im = im.crop((ox, oy, ox + w, oy + h))
        else: im = Image.fromarray(g, "F").resize((w, h), Image.BICUBIC)
        a += np.asarray(im) * k; k *= .5
    a -= a.min(); return a / a.max()
def mix(a, b, k): return np.asarray(a, float) * (1 - k[..., None]) + np.asarray(b, float) * k[..., None]
def img(a): return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
def save(im, n): im.convert("RGB").save(os.path.join(OUT, n)); print(n, im.size)
def paint(im, n=9000, lo=6, hi=26, w=4, jit=14, ang=None):   # brush strokes that take their colour from the picture under them
    src = np.asarray(im.convert("RGB")); H, W = src.shape[:2]; o = im.convert("RGB").copy(); d = ImageDraw.Draw(o)
    for i in range(n):
        x, y = R.randrange(W), R.randrange(H); c = tuple(int(np.clip(v + R.gauss(0, jit), 0, 255)) for v in src[y, x]); a = ang(x / W, y / H) + R.gauss(0, .25) if ang else R.uniform(0, math.pi); L = R.uniform(lo, hi); d.line([(x - math.cos(a) * L / 2, y - math.sin(a) * L / 2), (x + math.cos(a) * L / 2, y + math.sin(a) * L / 2)], fill=c, width=R.randint(max(1, w // 2), w))
    return o.filter(ImageFilter.GaussianBlur(.6))

def mosaic():
    N = 1024; im = Image.new("RGB", (N, N), (92, 86, 76)); d = ImageDraw.Draw(im); T = 64; q = N / T
    for y in range(T):
        for x in range(T):
            u, v = (x + .5) % 32, (y + .5) % 32; e = min(u, v, 32 - u, 32 - v); r = math.hypot(u - 16, v - 16)
            k = e < 1.1 or 3 < e < 4.1 or (e < 3.1 and (int(u) // 2 + int(v) // 2) % 2 == 0) or 6.2 < r < 7.3 or (r < 5.4 and abs(math.sin(math.atan2(v - 16, u - 16) * 4)) * 5.4 > r + .6)
            c = (62, 54, 50) if k else (196, 184, 160); c = tuple(int(a + R.gauss(0, 7)) for a in c); j = lambda: R.uniform(-1.1, 1.1); d.polygon([(x * q + 1.3 + j(), y * q + 1.3 + j()), ((x + 1) * q - 1.3 + j(), y * q + 1.3 + j()), ((x + 1) * q - 1.3 + j(), (y + 1) * q - 1.3 + j()), (x * q + 1.3 + j(), (y + 1) * q - 1.3 + j())], fill=c)
    save(im, "mosaic146.png")
def sky():
    N = 1024; a = noise(N, N, 420, 5, True); k = np.clip((a - .48) / .34, 0, 1) ** 1.2; b = mix(np.full((N, N, 3), (128, 172, 214)), (246, 242, 232), k * .9); save(paint(img(b), 7000, 8, 34, 6, 5), "sky146.png")
def garden():
    W, H = 1024, 968; y = np.linspace(0, 1, H)[:, None].repeat(W, 1); b = mix(np.full((H, W, 3), (120, 170, 214)), (226, 228, 214), np.clip(y / .5, 0, 1)); im = img(b); d = ImageDraw.Draw(im)
    for k, (c, base, amp) in enumerate((((132, 158, 168), .47, 40), ((112, 140, 118), .52, 30), ((92, 124, 82), .58, 22))): pts = [(x, base * H - amp * math.sin(x / (150 - 30 * k) + k * 2) - amp * .5 * math.sin(x / 53 + k)) for x in range(0, W + 8, 8)]; d.polygon(pts + [(W, H), (0, H)], fill=c)
    d.polygon([(0, H), (W, H), (W * .62, H * .6), (W * .38, H * .6)], fill=(206, 192, 158)); d.rectangle([W * .36, H * .52, W * .64, H * .6], fill=(150, 176, 178))
    for s in (-1, 1):
        for i in range(5): z = 1 / (1 + i * .55); x = W / 2 + s * (W * .1 + W * .36 * z); h = H * .62 * z; w = 44 * z; d.polygon([(x - w, H * .6 + H * .36 * z), (x + w, H * .6 + H * .36 * z), (x + w * .55, H * .6 + H * .36 * z - h * .75), (x, H * .6 + H * .36 * z - h), (x - w * .55, H * .6 + H * .36 * z - h * .75)], fill=(48 + i * 12, 78 + i * 11, 50 + i * 11))
        for i in range(120): x, y0 = W / 2 + s * R.uniform(.2, .5) * W, H * R.uniform(.82, 1); r = R.uniform(4, 11); d.ellipse([x - r, y0 - r, x + r, y0 + r], fill=R.choice([(70, 104, 56), (84, 120, 62), (170, 60, 52), (214, 196, 120)]))
    im = paint(im.filter(ImageFilter.GaussianBlur(2)), 14000, 6, 22, 5, 9); o = np.asarray(im, float) * (.9 + .16 * noise(W, H, 60, 4))[..., None]; save(img(o), "garden146.png")
def wallpaper():
    N = 512; im = Image.new("RGB", (N, N), (196, 186, 150)); d = ImageDraw.Draw(im)
    for x in range(0, N, 64): d.rectangle([x, 0, x + 26, N], fill=(188, 176, 140))
    for j in range(4):
        for i in range(4):
            x, y = 64 + i * 128 + (64 if j % 2 else 0), 64 + j * 128
            for X in (x, x - N):
                for a in range(0, 360, 45): q = math.radians(a); d.line([(X, y), (X + 30 * math.cos(q), y + 30 * math.sin(q))], fill=(120, 132, 104), width=3); d.ellipse([X + 30 * math.cos(q) - 5, y + 30 * math.sin(q) - 5, X + 30 * math.cos(q) + 5, y + 30 * math.sin(q) + 5], fill=(176, 104, 70))
                d.ellipse([X - 8, y - 8, X + 8, y + 8], fill=(120, 132, 104))
    a = np.asarray(im, float) * (.93 + .1 * noise(N, N, 90, 4, True))[..., None]; save(img(a), "wallpaper147.png")
def street():
    W, H = 768, 640; y = np.linspace(0, 1, H)[:, None].repeat(W, 1); im = img(mix(np.full((H, W, 3), (108, 132, 160)), (216, 190, 156), np.clip(y * 1.5, 0, 1))); d = ImageDraw.Draw(im)
    for i in range(6): x = i * 140 - 30; h = 250 + 60 * ((i * 7) % 3); c = [(142, 92, 74), (170, 152, 122), (120, 110, 104)][i % 3]; d.rectangle([x, H * .72 - h, x + 132, H * .72], fill=c); [d.rectangle([x + 16 + k * 38, H * .72 - h + 24 + j * 54, x + 38 + k * 38, H * .72 - h + 56 + j * 54], fill=(232, 208, 132) if (i + j * k) % 3 == 0 else (62, 70, 80)) for k in range(3) for j in range(h // 60)]
    d.rectangle([0, H * .72, W, H * .78], fill=(168, 160, 148)); d.rectangle([0, H * .78, W, H], fill=(84, 84, 88))
    for x, c in ((90, (60, 104, 112)), (450, (148, 54, 48))): d.rounded_rectangle([x, H * .76, x + 210, H * .86], 26, fill=c); d.rounded_rectangle([x + 42, H * .69, x + 160, H * .78], 22, fill=c); d.rounded_rectangle([x + 52, H * .705, x + 150, H * .765], 12, fill=(176, 196, 204)); [d.ellipse([X, H * .82, X + 40, H * .82 + 40], fill=(24, 24, 26)) for X in (x + 26, x + 146)]
    save(paint(im, 5200, 5, 18, 5, 9), "street147.png")
def under():   # SCP-151: the sea from underneath, in oils
    W, H = 800, 1040; yy, xx = np.mgrid[0:H, 0:W].astype(float); u = xx / W; v = yy / H; a = mix(np.full((H, W, 3), (150, 206, 196)), (10, 44, 58), np.clip(v ** .72, 0, 1)); r = np.hypot((u - .56) * 1.1, (v + .06) * 1.6); a = mix(a, (246, 250, 226), np.clip(1 - r / .42, 0, 1) ** 1.7); ang = np.arctan2(u - .56, v + .22); rays = np.clip(np.sin(ang * 34) * .5 + np.sin(ang * 57 + 1) * .35 + .1, 0, 1); a = mix(a, (196, 232, 206), rays * np.clip(1.05 - v * 1.05, 0, 1) * .5); surf = np.sin(u * 40 + 5 * np.sin(v * 60)) * np.exp(-v * 16); a = mix(a, (232, 248, 236), np.clip(surf, 0, 1) * .75); im = img(a); d = ImageDraw.Draw(im)
    d.polygon([(250, 66), (300, 40), (430, 36), (470, 62), (440, 90), (300, 96)], fill=(24, 48, 54)); d.line([(372, 92), (398, 214)], fill=(30, 58, 62), width=3)   # a boat, from below, and its rope
    for _ in range(46): x, y0 = R.gauss(420, 120), R.uniform(240, 900); q = R.uniform(2, 9); d.ellipse([x - q, y0 - q, x + q, y0 + q], outline=(190, 226, 214), width=2)
    for x, l in ((60, 330), (120, 250), (700, 380), (756, 280), (640, 200)): d.line([(x + 26 * math.sin(k / 26 + x), H - k) for k in range(0, l, 8)], fill=(18, 52, 40), width=13)
    im = paint(im.filter(ImageFilter.GaussianBlur(2.2)), 21000, 9, 40, 7, 9, lambda x, y: math.pi / 2 + (x - .56) * 1.1 * (1 if y > .12 else 0) + (math.pi / 2 if y < .12 else 0)); g = np.asarray(im.convert("L"), float); rel = np.clip((g - np.roll(g, 2, 0)) * .5, -16, 16); o = np.asarray(im, float) + rel[..., None]; v2 = 1 - .38 * np.clip(np.hypot(u - .5, v - .5) * 1.35 - .35, 0, 1); save(img(o * v2[..., None]), "painting151.png")
def film(im, k=1.0):   # a print: black and white, soft, scratched
    a = np.asarray(im.convert("L"), float); h, w = a.shape; a = np.asarray(Image.fromarray(a.astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1)), float) + rng.normal(0, 9 * k, (h, w)); a = 128 + (a - 128) * 1.12; return img(np.repeat(a[..., None], 3, 2))
def man(d, x, y, s, c, arm=None, hat=0, skirt=0, hand2=None, face=(205,)):
    f = face[0]; d.ellipse([x - 15 * s, y - 100 * s, x + 15 * s, y - 64 * s], fill=(f,) * 3); d.polygon([(x - 27 * s, y - 58 * s), (x + 27 * s, y - 58 * s), (x + 22 * s, y + 14 * s), (x - 22 * s, y + 14 * s)], fill=(c,) * 3); d.rectangle([x - 6 * s, y - 68 * s, x + 6 * s, y - 55 * s], fill=(f - 20,) * 3)
    if skirt: d.polygon([(x - 20 * s, y + 8 * s), (x + 20 * s, y + 8 * s), (x + 42 * s, y + 66 * s), (x - 42 * s, y + 66 * s)], fill=(c,) * 3)
    for q in (-1, 1): d.line([(x + q * 11 * s, y + 10 * s), (x + q * 13 * s, y + 96 * s)], fill=(f - 30 if skirt else max(0, c - 34),) * 3, width=int(13 * s) if not skirt else int(8 * s))
    for q, h in ((1, arm), (-1, hand2)): e = h or (x + q * 33 * s, y + 12 * s); d.line([(x + q * 23 * s, y - 50 * s), e], fill=(max(0, c - 14),) * 3, width=int(11 * s)); d.ellipse([e[0] - 6 * s, e[1] - 6 * s, e[0] + 6 * s, e[1] + 6 * s], fill=(f,) * 3)
    d.arc([x - 15 * s, y - 100 * s, x + 15 * s, y - 60 * s], 180, 360, fill=(40, 40, 40), width=int(7 * s)); [d.ellipse([x + q * 6 * s - 2 * s, y - 84 * s, x + q * 6 * s + 2 * s, y - 80 * s], fill=(30,) * 3) for q in (-1, 1)]; d.line([(x - 5 * s, y - 71 * s), (x + 5 * s, y - 71 * s)], fill=(90,) * 3, width=max(1, int(2 * s)))
    if hat: d.ellipse([x - 34 * s, y - 104 * s, x + 34 * s, y - 90 * s], fill=(222,) * 3); d.rounded_rectangle([x - 17 * s, y - 124 * s, x + 17 * s, y - 95 * s], 6, fill=(228,) * 3)
def shows():
    W, H = 512, 400; font = lambda s, b=True: ImageFont.truetype("C:/Windows/Fonts/" + ("georgiab.ttf" if b else "georgia.ttf"), s)
    def base(k):
        im = Image.new("RGB", (W, H), (150,) * 3); d = ImageDraw.Draw(im)
        if k == 0: d.rectangle([0, 0, W, 290], fill=(172,) * 3); [d.line([(x, 0), (x, 290)], fill=(160,) * 3, width=6) for x in range(0, W, 34)]; d.rectangle([0, 290, W, H], fill=(104,) * 3); d.rectangle([330, 60, 450, 170], fill=(224,) * 3, outline=(80,) * 3, width=6); d.line([(390, 60), (390, 170)], fill=(80,) * 3, width=4); d.rounded_rectangle([60, 214, 226, 316], 18, fill=(86,) * 3)
        if k == 1: d.rectangle([0, 0, W, 190], fill=(206,) * 3); d.polygon([(0, 190), (110, 128), (220, 186), (330, 120), (W, 190)], fill=(168,) * 3); d.rectangle([0, 190, W, H], fill=(176,) * 3); [(d.rectangle([x, 80 + i * 8, x + 96, 262], fill=(104 + i * 10,) * 3), d.rectangle([x + 30, 176, x + 62, 262], fill=(44,) * 3), d.rectangle([x - 6, 160, x + 102, 172], fill=(70,) * 3)) for i, x in enumerate((0, 100, 392))]
        if k == 2: d.rectangle([0, 0, W, 240], fill=(214,) * 3); [d.rectangle([x, 20, x + 112, 100], fill=(190,) * 3, outline=(130,) * 3, width=4) for x in (10, 134, 262, 388)]; d.rectangle([0, 250, W, H], fill=(196,) * 3); d.rectangle([0, 240, W, 262], fill=(108,) * 3)
        if k == 3: d.rectangle([0, 0, W, H], fill=(70,) * 3); [d.polygon([(256, 30), (256 + 700 * math.cos(a), 30 + 700 * math.sin(a)), (256 + 700 * math.cos(a + .13), 30 + 700 * math.sin(a + .13))], fill=(98,) * 3) for a in np.arange(0, 6.3, .26)]; d.rectangle([0, 320, W, H], fill=(44,) * 3); [d.rounded_rectangle([x, 230, x + 124, 350], 8, fill=(206,) * 3) for x in (40, 344)]
        if k == 4: d.rectangle([0, 0, W, H], fill=(18,) * 3); [d.point((R.randrange(W), R.randrange(230)), fill=(230,) * 3) for _ in range(160)]; d.ellipse([330, 20, 430, 120], fill=(196,) * 3); [d.ellipse([x, y, x + r, y + r], fill=(168,) * 3) for x, y, r in ((352, 48, 20), (388, 70, 14), (370, 88, 10))]; d.rectangle([0, 280, W, H], fill=(96,) * 3); d.rectangle([20, 214, 210, 330], fill=(130,) * 3); [d.ellipse([34 + i * 34, 232, 54 + i * 34, 252], fill=(R.choice([220, 60]),) * 3) for i in range(5)]
        if k == 5: d.rectangle([0, 0, W, H], fill=(112,) * 3); d.ellipse([300, 40, 470, 210], outline=(170,) * 3, width=5); d.ellipse([350, 40, 420, 210], outline=(170,) * 3, width=4); d.line([(300, 125), (470, 125)], fill=(170,) * 3, width=4); d.rectangle([0, 292, W, H], fill=(62,) * 3)
        return im, d
    names = ["MEET THE PRUITTS", "MARSHAL DELL HARKER", "SUPPER WITH DOT", "THE QUARTER-HOUR QUIZ", "CAPTAIN NIMBUS\nand the MOON MEN", "THE EVENING REPORT"]
    for k in range(6):
        for f in range(3):
            im, d = base(k); s = 3 * f
            if k == 0: man(d, 150 + s, 252, 1.15, 66, arm=(206, 206 - 9 * f)); man(d, 300 - s, 262, 1.1, 214, skirt=1, arm=(346, 232 + 8 * f)); man(d, 420, 306, .78, 120, arm=(446, 262 - 16 * f))
            if k == 1: man(d, 256 + s, 262, 1.25, 60, hat=1, arm=(306, 292 - 6 * f), hand2=(206, 292)); d.polygon([(250, 206), (262, 206), (266, 216), (256, 226), (246, 216)], fill=(236,) * 3)
            if k == 2: man(d, 256, 232, 1.2, 226, arm=(320 + s, 246 - 6 * f), hand2=(196, 246)); d.rectangle([0, 240, W, 262], fill=(108,) * 3); d.rectangle([0, 262, W, H], fill=(188,) * 3); d.ellipse([220, 216, 320, 250], fill=(240,) * 3); d.pieslice([232, 186 - f, 308, 262], 180, 360, fill=(120,) * 3)
            if k == 3: man(d, 100, 214, 1.0, 90); man(d, 404, 214, 1.0, 150, skirt=0); [d.rounded_rectangle([x, 230, x + 124, 350], 8, fill=(206,) * 3) for x in (40, 344)]; d.text((102, 288), "8", font=font(56), fill=(30,) * 3, anchor="mm"); d.text((406, 288), "0", font=font(56), fill=(30,) * 3, anchor="mm"); man(d, 256, 262, 1.2, 40, arm=(300, 190 - 14 * f)); [d.ellipse([30 + i * 58, 12, 42 + i * 58, 24], fill=((240, 120)[(i + f) % 2],) * 3) for i in range(8)]
            if k == 4: man(d, 262, 274, 1.15, 190, arm=(322, 214 - 10 * f)); d.ellipse([236, 150, 288, 206], outline=(236,) * 3, width=4); man(d, 390, 286, .95, 150, arm=(420, 296)); x = 60 + 60 * f; d.ellipse([x, 66 + 6 * f, x + 78, 86 + 6 * f], fill=(214,) * 3); d.ellipse([x + 22, 54 + 6 * f, x + 56, 80 + 6 * f], fill=(176,) * 3); d.line([(x + 39, 0), (x + 39, 56 + 6 * f)], fill=(70,) * 3)
            if k == 5: man(d, 200, 272 + (f % 2), 1.5, 50, arm=(262, 300), hand2=(146, 300)); d.polygon([(194, 190), (206, 190), (203, 262), (197, 262)], fill=(150,) * 3); d.rectangle([0, 300, W, H], fill=(62,) * 3); d.polygon([(150, 296 - 2 * f), (250, 296 - 2 * f), (264, 316), (136, 316)], fill=(232,) * 3)
            if f == 0: d.rectangle([0, 326, W, 390], fill=(24,) * 3); d.multiline_text((W / 2, 358), names[k], font=font(30 if "\n" not in names[k] else 24), fill=(236,) * 3, anchor="mm", align="center", spacing=2)
            o = np.asarray(film(im, 1.3), float); o[::2] *= .86; yy, xx = np.mgrid[0:H, 0:W]; o *= (1.08 - .5 * np.clip(np.hypot((xx - W / 2) / W, (yy - H / 2) / H) * 1.5 - .3, 0, 1))[..., None]; save(img(o * (.92, .98, 1.04)), f"tv147_{k}{'abc'[f]}.png")
def photos():   # the test shots of SCP-154: steel plates, holes with light in them, a gel block, a chart. Nobody hurt.
    W, H = 420, 300; font = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 17)
    for k in range(5):
        a = 90 + 50 * noise(W, H, 120, 4); im = img(np.repeat(a[..., None], 3, 2)); d = ImageDraw.Draw(im)
        if k == 0: d.rectangle([110, 34, 310, 250], fill=(150,) * 3, outline=(60,) * 3, width=4); [(d.ellipse([x - 11, y - 11, x + 11, y + 11], fill=(90,) * 3), d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=(250,) * 3)) for x, y in ((210, 138), (222, 150), (196, 160))]
        if k == 1: d.rectangle([40, 90, 380, 214], fill=(176,) * 3, outline=(120,) * 3, width=3); d.polygon([(40, 146), (380, 150), (380, 157), (40, 152)], fill=(236,) * 3); d.rectangle([20, 214, 400, 230], fill=(50,) * 3)
        if k == 2: d.rectangle([0, 210, W, H], fill=(60,) * 3); [d.polygon([(60 + i * 78, 204), (70 + i * 78, 90), (76 + i * 78, 90), (84 + i * 78, 204)], fill=(214,) * 3) for i in range(4)]; [d.text((58 + i * 78, 226), str(i + 1), font=font, fill=(230,) * 3) for i in range(4)]
        if k == 3: d.rectangle([0, 0, W, H], fill=(28,) * 3); d.line([(30, 170), (392, 158)], fill=(255,) * 3, width=4); [d.arc([40, 60, 150, 270], 270 - q, 270 + q, fill=(200,) * 3, width=5) for q in (88,)]
        if k == 4: d.rectangle([30, 26, 390, 256], fill=(214,) * 3); d.line([(60, 40), (60, 230), (370, 230)], fill=(40,) * 3, width=3); d.line([(60, 220), (130, 210), (200, 176), (260, 120), (320, 60)], fill=(40,) * 3, width=4); d.line([(210, 40), (210, 230)], fill=(90,) * 3, width=2)
        im = film(im); d = ImageDraw.Draw(im); d.rectangle([0, 270, W, H], fill=(226, 222, 206)); d.text((10, 276), ["PLATE 3 - 8 mm STEEL", "GEL, 60 cm - IN AND OUT", "RECOVERED: 1-4", "1/50 000 s", "SHOTS / ELBOWS (COUNT)"][k], font=font, fill=(40, 40, 50)); save(im, f"photo154_{k}.png")
def plaster():   # bare lime plaster, trowelled: no rail in it (CB's whitewall.jpg has one)
    N = 512; a = noise(N, N, 170, 5, True); b = noise(N, N, 26, 3, True); v = 214 + 30 * (a - .5) + 13 * (b - .5) + rng.normal(0, 2.2, (N, N)); save(img(np.stack([v, v * .985, v * .955], 2)), "plaster146.png")
for k, f in dict(plaster=plaster, mosaic=mosaic, sky=sky, garden=garden, wallpaper=wallpaper, street=street, under=under, shows=shows, photos=photos).items():
    if not _only or k in _only: f()
