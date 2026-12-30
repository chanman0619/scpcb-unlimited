"""Pictures for SCP-186 (plaque, trench map, three old photographs) and SCP-187 (the ticked list, the painted view, the blanket). All drawn here.
Run: python tools/annex_assets/pics186.py"""
import os, math, numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
O = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets", "annex"); F = lambda n, s: ImageFont.truetype(n, s); g = np.random.default_rng(186)
def cloudy(w, h, cells, seed):
    r = np.random.default_rng(seed); out = np.zeros((h, w))
    for k in range(4): n = cells * 2 ** k; out += np.asarray(Image.fromarray((r.random((n, n)) * 255).astype("uint8")).resize((w, h), Image.BICUBIC), float) / 255 / 2 ** k
    return (out - out.min()) / (out.max() - out.min())
def save(a, n): (a if isinstance(a, Image.Image) else Image.fromarray(np.clip(a, 0, 255).astype("uint8"))).save(os.path.join(O, n), quality=92); print(n)
# ---- the plaque
W, H = 700, 300; b = np.array([150, 116, 56.]) * (.72 + .4 * cloudy(W, H, 5, 1))[..., None] + g.normal(0, 5, (H, W, 1)); im = Image.fromarray(b.clip(0, 255).astype("uint8")); D = ImageDraw.Draw(im); f = F("georgiai.ttf", 78)
for o, c in (((2, 2), (206, 176, 110)), ((0, 0), (36, 24, 12))): D.text((W/2+o[0], 112+o[1]), "Ouvrir à minuit.", fill=c, font=f, anchor="mm"); D.text((W-70+o[0], 222+o[1]), "- Durand", fill=c, font=F("georgiai.ttf", 54), anchor="rm")
D.rectangle([14, 14, W-15, H-15], outline=(52, 36, 18), width=3); save(im, "plaque186.png")
# ---- the map: a forest, a river, two sides, and where people stopped writing
W, H = 1360, 960; p = np.array([212, 196, 158.]) * (.86 + .16 * cloudy(W, H, 4, 2))[..., None]; hx = cloudy(W, H, 3, 7)
for lv in np.linspace(.2, .8, 11): e = np.abs(hx - lv) < .0035; p[e] = p[e] * .55 + np.array([120, 84, 50]) * .45
im = Image.fromarray(p.astype("uint8")); D = ImageDraw.Draw(im); wood = cloudy(W, H, 4, 11)
for _ in range(5200):
    x, y = g.uniform(30, W-30), g.uniform(30, H-30)
    if wood[int(y), int(x)] > .47: s = g.uniform(5, 8); D.line([x, y, x, y-s], fill=(66, 84, 52), width=1); D.polygon([(x-s*.6, y-s*.6), (x, y-s*2.2), (x+s*.6, y-s*.6)], outline=(66, 84, 52))
pts = [(0, 640), (170, 600), (330, 660), (520, 610), (690, 690), (860, 640), (1050, 720), (1210, 690), (1360, 750)]; D.line(pts, fill=(84, 112, 128), width=11, joint="curve"); D.line(pts, fill=(150, 172, 178), width=6, joint="curve")
def trench(q, c):
    out = []
    for (x0, y0), (x1, y1) in zip(q, q[1:]):
        n = int(math.dist((x0, y0), (x1, y1)) / 13)
        for i in range(n): t = i / n; k = 7 if i // 2 % 2 else -7; L = math.dist((x0, y0), (x1, y1)); out.append((x0+(x1-x0)*t - (y1-y0)/L*k, y0+(y1-y0)*t + (x1-x0)/L*k))
    D.line(out, fill=c, width=4)
trench([(150, 220), (420, 300), (640, 250), (900, 330), (1190, 260)], (40, 60, 120)); trench([(170, 470), (430, 520), (680, 480), (930, 545), (1200, 500)], (150, 40, 34)); hand = F("segoeprb.ttf", 25)
for x, y in ((360, 390), (610, 372), (800, 430), (1010, 398), (520, 440)): D.ellipse([x-34, y-22, x+34, y+22], outline=(20, 20, 20), width=3); D.line([x-20, y-12, x+20, y+12], fill=(20, 20, 20), width=3); D.line([x-20, y+12, x+20, y-12], fill=(20, 20, 20), width=3)
for x, y, s, c in ((170, 170, "ARMEE-ABT. D", (40, 60, 120)), (190, 560, "scattered. no one front", (150, 40, 34)), (690, 340, "wire. nobody laid it", (20, 20, 20)), (1010, 330, "quiet shells", (20, 20, 20)), (250, 330, "gas: they don't stop", (20, 20, 20)), (930, 640, "R. PREGEL (trib.)", (70, 96, 112))): D.text((x, y), s, fill=c, font=hand)
D.rectangle([12, 12, W-13, H-13], outline=(60, 46, 30), width=4); D.rectangle([22, 22, W-23, H-23], outline=(60, 46, 30), width=1); D.rectangle([880, 820, 1326, 926], fill=(216, 202, 168), outline=(60, 46, 30), width=2); D.text((1103, 852), "KÖNIGSBERG FOREST", fill=(40, 30, 20), font=F("georgiab.ttf", 34), anchor="mm"); D.text((1103, 896), "July - August 1917. No official record.", fill=(40, 30, 20), font=F("georgia.ttf", 20), anchor="mm")
a = np.asarray(im, float); xx, yy = np.meshgrid(np.arange(W), np.arange(H)); fold = np.minimum(np.abs(xx % (W/4) - 2), np.abs(yy % (H/3) - 2)); a *= (1 - .22 * np.exp(-fold / 2.5))[..., None]; save(a + g.normal(0, 4, (H, W, 1)), "map186.jpg")
# ---- photographs of nobody in particular: soft plates, spoiled where the face would be
def plate(name, seed, kind):
    W, H = 420, 560; S = 2; r = np.random.default_rng(seed); im = Image.new("L", (W*S, H*S), 120); D = ImageDraw.Draw(im); P = lambda q, c: D.polygon([(x*S, y*S) for x, y in q], fill=c); E = lambda x, y, a, b, c: D.ellipse([(x-a)*S, (y-b)*S, (x+a)*S, (y+b)*S], fill=c)
    if kind == "officer":
        P([(30, 560), (52, 420), (120, 372), (180, 350), (240, 350), (300, 372), (368, 420), (390, 560)], 58); P([(176, 320), (244, 320), (250, 372), (210, 392), (170, 372)], 74); E(210, 235, 62, 84, 176); P([(140, 200), (146, 150), (274, 150), (280, 200)], 46); E(210, 152, 70, 26, 52); P([(134, 196), (286, 196), (272, 214), (148, 214)], 24); E(210, 170, 9, 9, 190)
        for k in range(5): E(210, 410+k*34, 5, 5, 170)
        for s in (-1, 1): P([(210+s*150, 402), (210+s*92, 380), (210+s*88, 392), (210+s*146, 418)], 150)
        for k in range(3): P([(258+k*22, 440), (272+k*22, 440), (270+k*22, 462), (260+k*22, 462)], 120+20*k); E(265+k*22, 472, 8, 8, 185)
        P([(180, 268), (240, 268), (252, 277), (210, 274), (168, 277)], 52)
    if kind == "doctor":
        P([(20, 560), (60, 430), (130, 380), (182, 356), (240, 356), (300, 384), (360, 436), (392, 560)], 40); P([(180, 340), (240, 340), (236, 470), (210, 500), (184, 470)], 205); P([(204, 372), (216, 372), (222, 470), (210, 490), (198, 470)], 30); E(210, 238, 58, 82, 182); E(210, 178, 64, 42, 70); E(210, 208, 52, 40, 184); P([(178, 290), (242, 290), (222, 336), (198, 336)], 84)
        for s in (-1, 1): D.ellipse([(210+s*26-19)*S, 214*S, (210+s*26+19)*S, 250*S], outline=40, width=5)
        for x, h in ((40, 200), (70, 150), (370, 230), (340, 170)): P([(x-9, 420), (x+9, 420), (x+9, 420-h), (x-9, 420-h)], 92)
    if kind == "girl":
        E(210, 226, 86, 104, 50); P([(60, 560), (90, 430), (150, 380), (190, 356), (230, 356), (270, 380), (330, 430), (360, 560)], 190); P([(182, 310), (238, 310), (246, 366), (210, 392), (174, 366)], 172); E(210, 240, 54, 74, 190); P([(150, 214), (170, 158), (210, 146), (250, 158), (270, 214), (240, 184), (180, 184)], 44); E(210, 378, 13, 9, 80)
        for s in (-1, 1): E(210+s*21, 234, 8, 5, 74)
        P([(192, 281), (210, 278), (228, 281), (210, 289)], 104); P([(206, 238), (214, 238), (217, 262), (204, 262)], 172)
    v = np.asarray(im.filter(ImageFilter.GaussianBlur(5)).resize((W, H)), float); v += (cloudy(W, H, 30, seed) - .5) * 24 + r.normal(0, 6, (H, W)); yy, xx = np.mgrid[0:H, 0:W]
    if kind != "girl":
        burn = np.exp(-(((xx-214)/62)**2 + ((yy-(236 if kind == "officer" else 232))/70)**2)**2) * (.55 + .75 * cloudy(W, H, 5, seed+1)); v = v * (1 - burn) + 236 * burn
    v = v * .72 + 46; v *= 1 - .42 * (((xx/W-.5)**2 + (yy/H-.5)**2) * 2); im = Image.fromarray(v.clip(0, 255).astype("uint8")); D = ImageDraw.Draw(im)
    for _ in range(26): x, y = r.uniform(0, W), r.uniform(0, H); D.line([x, y, x+r.normal(0, 26), y+r.normal(0, 60)], fill=int(r.uniform(150, 225)), width=1)
    v = np.asarray(im, float)[..., None] / 255; c = v * np.array([232, 208, 170]) + (1-v) * np.array([26, 17, 10]); c[:16] = c[-16:] = c[:, :16] = c[:, -16:] = (206, 194, 166); save(c, name)
plate("nemes186.jpg", 21, "officer"); plate("durand186.jpg", 22, "doctor"); plate("anya186.jpg", 23, "girl")
# ---- SCP-187: what she's said, and when it came true
W, H = 880, 1200; im = Image.new("RGB", (W, H), (232, 227, 212)); D = ImageDraw.Draw(im); hand = F("segoepr.ttf", 27); D.text((56, 40), "THINGS SHE'S SAID", fill=(52, 46, 60), font=F("segoeprb.ttf", 44)); D.text((56, 108), "Tick it when it's happened. Don't tell her. She knows.", fill=(110, 96, 92), font=F("segoepr.ttf", 24))
rows = [("\"Why aren't you wearing your ring?\" (I was)", 1), ("\"That chair's only got three legs.\"", 1), ("\"Who broke the big door? It's so thick.\"", 1), ("\"You've cut your hair off.\" (I said I'd never)", 1), ("\"There isn't a clock there.\"", 1), ("\"Your mug's in bits, love.\"", 1), ("\"It's nice that they painted in here.\"", 1), ("\"Somebody's written on you.\" (new badge)", 1), ("\"You won't be sitting there.\"", 0), ("\"Oh, it's dark.\"", 0), ("\"There's nobody at the desk.\"", 0)]
for i, (s, t) in enumerate(rows):
    y = 168 + i*78; D.rectangle([58, y+10, 92, y+44], outline=(70, 64, 74), width=3); D.text((112, y+3), s, fill=(40, 46, 104), font=hand); D.line([56, y+62, W-56, y+62], fill=(208, 200, 184), width=1)
    if t: D.line([62, y+26, 74, y+42, 102, y-2], fill=(40, 120, 60), width=6, joint="curve")
D.text((56, 1050), "She was right about the ring. I'm all right.", fill=(90, 60, 90), font=hand); D.text((56, 1100), "NOT for the research folder. - Ade", fill=(150, 40, 40), font=F("segoeprb.ttf", 26)); save(np.asarray(im, float) + g.normal(0, 3, (H, W, 1)), "list187.png")
# ---- the painted view: a meadow, the sea, a tree; brushwork
W, H = 1280, 1440; yy, xx = np.mgrid[0:H, 0:W] / H; n1, n2 = cloudy(W, H, 4, 31), cloudy(W, H, 9, 32); sky = np.stack([.62+.3*yy*1.6, .76+.16*yy*1.6, .88+.02*yy], -1); c = np.clip((n1 - .5) * 4 - yy * 2, 0, 1)[..., None] * .8; v = sky * (1-c) + np.array([.98, .95, .88]) * c
sea = (yy > .47); v[sea] = (np.array([.36, .55, .62]) + (.12 * np.sin(yy * 400 + n2 * 9) * .5)[..., None])[sea]; hill = yy > .60 + .05 * np.sin(xx * 4.4 + .6) + .012 * n2; v[hill] = (np.array([.46, .56, .27]) * (.8 + .5 * n2)[..., None] + np.array([.2, .14, -.02]) * (yy[..., None] - .6))[hill]
im = Image.fromarray((v.clip(0, 1) * 255).astype("uint8")); D = ImageDraw.Draw(im); D.line([930, 1010, 940, 860, 925, 730], fill=(86, 64, 48), width=26); D.line([938, 850, 1010, 740], fill=(86, 64, 48), width=13)
for _ in range(1500): a, r = g.uniform(0, math.tau), math.sqrt(g.random()); x, y = 950 + 190*r*math.cos(a), 660 + 150*r*math.sin(a); s = g.uniform(7, 17); k = g.uniform(.7, 1.25) * (1.15 - .3 * (y-510)/300); D.ellipse([x-s, y-s*.6, x+s, y+s*.6], fill=tuple(int(min(255, q*k)) for q in (92, 124, 62)))
for _ in range(900): x, y = g.uniform(0, W), g.uniform(960, H); s = 2 + (y-900)/120; D.ellipse([x-s, y-s, x+s, y+s], fill=[(236, 226, 190), (214, 120, 96), (226, 190, 90), (240, 236, 226)][g.integers(4)])
save(im.filter(ImageFilter.ModeFilter(9)).filter(ImageFilter.GaussianBlur(.8)), "view187.png")
# ---- a crocheted blanket
N = 512; im = Image.new("RGB", (N, N)); D = ImageDraw.Draw(im); pal = [(158, 92, 84), (196, 164, 104), (104, 130, 118), (122, 104, 140), (214, 200, 176)]
for i in range(4):
    for j in range(4):
        for k in range(5): s = 64 - k*12; D.rectangle([i*128+64-s, j*128+64-s, i*128+63+s, j*128+63+s], fill=(222, 212, 192) if k == 0 else pal[(i*3+j*2+k) % 5])
v = np.asarray(im, float); q = np.arange(N); v *= (.84 + .16 * np.sin(q*.785)[:, None] * np.sin(q*.785)[None] + .06 * np.sin(q*1.57)[None])[..., None]; save(v, "blanket187.png")
