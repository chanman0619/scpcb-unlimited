"""Pictures for the 178-187 batch, drawn here: SCP-178's stereo Ferris wheel and its fractal test card.
Run: python tools/annex_assets/pics178.py"""
import os, math, numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
O = os.path.join(os.path.dirname(__file__), "..", "..", "game", "assets", "annex"); W, H = 1024, 768; S = 2
rng = np.random.default_rng(178)
def layer(i):
    """0 trees and tents, 1 the wheel, 2 the fence and the people in front: grey + alpha."""
    im = Image.new("LA", (W * S, H * S), (0, 0)); d = ImageDraw.Draw(im); s = S
    def L(a, b, w, g): d.line([a[0]*s, a[1]*s, b[0]*s, b[1]*s], fill=(g, 255), width=max(1, int(w*s)))
    def E(x, y, r, g, ry=None): ry = ry or r; d.ellipse([(x-r)*s, (y-ry)*s, (x+r)*s, (y+ry)*s], fill=(g, 255))
    if i == 0:
        for k in range(60): x = rng.uniform(-20, W+20); E(x, rng.uniform(560, 610), rng.uniform(25, 60), int(rng.uniform(60, 95)))
        for x, w, h in ((120, 190, 120), (820, 230, 140), (640, 130, 80)):
            d.polygon([(x-w/2)*s, 640*s, x*s, (640-h)*s, (x+w/2)*s, 640*s], fill=(170, 255))
            for k in range(-2, 3): d.polygon([(x+k*w/6-6)*s, 640*s, x*s, (640-h)*s, (x+k*w/6+6)*s, 640*s], fill=(95, 255))
    if i == 1:
        cx, cy, r = 500, 330, 255
        for q in (-1, 1): L((cx, cy), (cx+q*150, 668), 11, 50)
        L((cx-88, 530), (cx+88, 530), 6, 60)
        for q in (r, r-26, r*.5):
            p = [(cx+q*math.cos(a), cy+q*math.sin(a)) for a in np.linspace(0, math.tau, 97)]
            for a, b in zip(p, p[1:]): L(a, b, 5 if q > 200 else 3, 45)
        for k in range(16):
            a = k*math.tau/16 + .1; L((cx, cy), (cx+r*math.cos(a), cy+r*math.sin(a)), 3, 55); x, y = cx+r*math.cos(a), cy+r*math.sin(a)
            L((x, y), (x, y+16), 3, 40); d.rounded_rectangle([(x-19)*s, (y+18)*s, (x+19)*s, (y+44)*s], 6*s, fill=(150 if k % 2 else 85, 255)); L((x-21, y+12), (x+21, y+12), 5, 60)
            for u in (-8, 8): E(x+u, y+13+6, 5, 200)
        x, y = cx+r*math.cos(.1+3*math.tau/16*4.33), cy+r*math.sin(.1+3*math.tau/16*4.33); E(cx, cy, 20, 40)
    if i == 2:
        for x in range(-10, W+40, 34): L((x, 668), (x, 742), 4, 25)
        for y in (676, 730): L((0, y), (W, y), 5, 25)
        for x, h, w in ((210, 120, 1), (252, 84, .8), (690, 126, 1), (742, 118, 1), (905, 122, 1), (400, 60, .6)):
            y = 748; E(x, y-h, 12*w, 30, 15*w); d.rounded_rectangle([(x-17*w)*s, (y-h+14)*s, (x+17*w)*s, (y-h*.42)*s], 8*s, fill=(35, 255))
            for q in (-7*w, 7*w): L((x+q, y-h*.45), (x+q, y), 9*w, 30)
        E(742, 748-134, 21, 30, 5); E(742, 748-140, 12, 30, 9)
    return im.resize((W, H), Image.LANCZOS)
def grey(shift):
    y = np.linspace(0, 1, H)[:, None]; g = np.repeat(205 - 45*y, W, 1); g[640:] = 120; im = Image.fromarray(g.astype("uint8"))
    for l, f in zip(LS, shift): im.paste(l.getchannel(0), (int(f), 0), l.getchannel(1))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(1.0)), dtype=float)
LS = [layer(i) for i in range(3)]
a, b = grey((-3, 4, 12)), grey((3, -4, -12)); n = rng.normal(0, 7, (H, W)); yy, xx = np.mgrid[0:H, 0:W]; v = 1 - .35*(((xx/W-.5)**2 + (yy/H-.5)**2)*2)
rgb = np.stack([a*1.02+8, b*.94, b*.97], -1) * v[..., None] + n[..., None]; rgb = rgb*.86 + np.array([20, 15, 6]); rgb[:22] = rgb[-22:] = rgb[:, :22] = rgb[:, -22:] = (214, 206, 184)
Image.fromarray(np.clip(rgb, 0, 255).astype("uint8")).save(os.path.join(O, "ferris178.jpg"), quality=90)
for i, l in enumerate(LS):
    g = np.asarray(l.getchannel(0), dtype=float)*v; al = np.asarray(l.getchannel(1)); Image.fromarray(np.stack([g*.95+8, g*.9+6, g*.84+6, al], -1).clip(0, 255).astype("uint8"), "RGBA").resize((512, 384), Image.LANCZOS).save(os.path.join(O, f"ferris178_{i}.png"))
# the test card: a Julia set, once in red and once in blue, a little apart
z = 640; gx, gy = np.meshgrid(np.linspace(-1.55, 1.55, z), np.linspace(-1.55, 1.55, z))
def julia(o):
    q = (gx+o) + 1j*gy; k = np.zeros((z, z)); on = np.ones((z, z), bool)
    for i in range(70): q[on] = q[on]**2 + (-.74543+.11301j); on &= np.abs(q) < 2.5; k[on] = i
    return (k/69)**.45
r, u = julia(.02), julia(-.02); c = np.stack([235-190*u, 230-120*(r+u), 235-190*r], -1); Image.fromarray(c.clip(12, 240).astype("uint8")).save(os.path.join(O, "fractal178.jpg"), quality=90)

# ------------------------------------------------------------ SCP-179: the Sun's edge, and a mask of her (r dark, g rim light, b the signs)
W, H = 1536, 868
rng = np.random.default_rng(179); yy, xx = np.mgrid[0:H, 0:W].astype(float)
def noise(cell, seed):
    g = np.random.default_rng(seed).random((H//cell+3, W//cell+3)); im = Image.fromarray((g*255).astype("uint8")).resize(((W//cell+3)*cell, (H//cell+3)*cell), Image.BICUBIC); return np.asarray(im, float)[:H, :W]/255
cx, cy, R = W*.5, H*3.02, H*2.36; d = np.hypot(xx-cx, yy-cy); e = (R-d)/H          # >0: on the disc
gran = .55*noise(9, 1)+.3*noise(26, 2)+.35*noise(80, 3); disc = np.clip(e*3.2, 0, 1)**.45; fil = np.clip((noise(60, 5)-.62)*5, 0, 1)*np.clip(e*6, 0, 1)
sun = np.stack([1.0*disc*(.72+.35*gran), .47*disc*(.45+.75*gran), .10*disc*(.2+1.0*gran)], -1)*(1-.45*fil[..., None])
a = np.arctan2(yy-cy, xx-cx); ray = .6+.55*np.interp(a, np.linspace(a.min(), a.max(), 220), np.random.default_rng(8).random(220))
cor = np.exp(-np.clip(-e, 0, None)*7.5)*(e <= 0)*.62*ray+np.exp(-np.clip(-e, 0, None)*60)*(e <= 0)*.6; sun += np.stack([cor, cor*.5, cor*.17], -1)
st = np.random.default_rng(3); star = np.zeros((H, W))
for _ in range(260): star[st.integers(0, H), st.integers(0, W)] = st.random()**3
sun += (np.asarray(Image.fromarray((star*255).astype("uint8")).filter(ImageFilter.GaussianBlur(.7)), float)/255*(cor < .12))[..., None]*np.array([.8, .85, 1])
Image.fromarray((np.clip(sun, 0, 1)*255).astype("uint8")).save(os.path.join(O, "sun179.jpg"), quality=92)
S = 3; m = Image.new("L", (W*S, H*S), 0); D = ImageDraw.Draw(m); x0, y0, u = W*.5, H*.345, 1.0   # y0: her forehead
def poly(p, w): 
    for (a, b, r1), (c, e_, r2) in zip(p, p[1:]):
        for t in np.linspace(0, 1, 40): x, y, r = a+(c-a)*t, b+(e_-b)*t, r1+(r2-r1)*t; D.ellipse([(x0+x*w-r)*S, (y0+y-r)*S, (x0+x*w+r)*S, (y0+y+r)*S], fill=255)
for s in (-1, 1):
    q = 1 if s < 0 else .86; poly([(0, 36, 9), (13, 41, 8.5), (21, 48, 6), (27, 78, 4.4), (33*q, 106, 3.6), (39*q, 134, 3), (43*q, 150, 2.4), (46*q, 158, 1.4)], s); poly([(4, 54, 11), (3, 84, 9), (5, 112, 12), (7, 150, 9.5), (6+(s > 0)*2, 200, 6), (5+(s > 0)*3, 246, 4), (4+(s > 0)*3, 268, 3), (4+(s > 0)*3, 280, 1.6)], s)
poly([(0, 0, 9.5), (0, 8, 8.8), (0, 14, 5.5), (0, 34, 4.4)], 1)
hr = np.random.default_rng(34)
for i in range(620):     # the hair: away from the Sun, out of the top of the picture
    a0 = hr.uniform(-1, 1); x, y = a0*10, 4*abs(a0)**3-7*math.sqrt(max(0, 1-a0*a0)); vx = a0*.3+hr.normal(0, .13)+.12; ph, f = hr.uniform(0, 6), hr.uniform(.008, .016); L_ = hr.uniform(190, 420); p = []
    for t in np.arange(0, L_, 5): p.append(((x0+x+vx*t*.62+8*(t/160)*math.sin(ph+t*f*2))*S, (y0+y-t)*S))
    for k, (q, r) in enumerate(zip(p, p[1:])): D.line([q, r], fill=255, width=max(1, int((2.6-2.3*k/len(p))*S*.7)))
m = m.resize((W, H), Image.LANCZOS); M = np.asarray(m, float)/255; bl = np.asarray(m.filter(ImageFilter.GaussianBlur(2.2)), float)/255; bl2 = np.asarray(m.filter(ImageFilter.GaussianBlur(9)), float)/255
bl3 = np.asarray(m.filter(ImageFilter.GaussianBlur(26)), float)/255; under = np.clip((yy-y0+10)/250, 0, 1); M = np.clip(np.asarray(m.filter(ImageFilter.GaussianBlur(1.3)), float)/255*1.1, 0, 1)   # lit from under and behind: strongest at her feet, only a breath of it up in the hair
rim = np.clip(bl*(1-M), 0, 1)*(.05+.55*under**2)+np.clip(bl2*(1-M), 0, 1)*(.06+.5*under)+bl3*(1-M)*(.12+.3*under)
sg = Image.new("L", (W*S, H*S), 0); D = ImageDraw.Draw(sg)
def ring(x, y, r, w): D.ellipse([(x0+x-r)*S, (y0+y-r)*S, (x0+x+r)*S, (y0+y+r)*S], outline=255, width=int(w*S))
def ln(a, b, c, e_, w): D.line([(x0+a)*S, (y0+b)*S, (x0+c)*S, (y0+e_)*S], fill=255, width=int(w*S))
ring(0, -3, 3.6, 1); D.ellipse([(x0-1)*S, (y0-4)*S, (x0+1)*S, (y0-2)*S], fill=255)            # the Sun's, on the forehead
ring(0, 40, 3.2, 1); ln(0, 43, 0, 50, 1); ln(-2.8, 46.6, 2.8, 46.6, 1)                          # copper, at the collarbones
sg = np.asarray(sg.resize((W, H), Image.LANCZOS), float)/255; sg = np.clip(sg+.5*np.asarray(Image.fromarray((sg*255).astype("uint8")).filter(ImageFilter.GaussianBlur(2.5)), float)/255, 0, 1)
Image.fromarray((np.stack([M, np.clip(rim, 0, 1), sg], -1)*255).astype("uint8")).save(os.path.join(O, "her179.png"))
# ------------------------------------------------------------ SCP-180: a top hat, scanned three ways
W, H = 1020, 720; im = Image.new("L", (W*2, H*2), 10); D = ImageDraw.Draw(im)
for i in range(3):
    ox = (30+i*330)*2; D.rounded_rectangle([ox, 60, ox+600, 1360], 14, fill=20); q = np.random.default_rng(i+40)
    for k in range(3): D.ellipse([ox+80-k*4, 860-k*4, ox+520+k*4, 960+k*4], outline=54); D.line([ox+150-k, 440, ox+140-k, 890], fill=50); D.line([ox+450+k, 440, ox+460+k, 890], fill=50); D.ellipse([ox+148-k, 400, ox+452+k, 480], outline=54)
    for k in range(150):     # the cloth, folded into the crown of it
        x = ox+300+q.normal(0, 62); y = 520; p = []; a, f = q.uniform(10, 42), q.uniform(.008, .02); ph = q.uniform(0, 6)
        for t in range(0, 380, 8): p.append((x+a*math.sin(ph+t*f)*(1-t/900), y+t+14*math.sin(x*.03)))
        D.line(p, fill=int(q.uniform(90, 190)), width=2)
    D.rectangle([ox+30, 1240, ox+30+120+i*60, 1250], fill=120)
im = im.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.1)); v = np.asarray(im, float)+np.random.default_rng(1).normal(0, 5, (H, W))
Image.fromarray(np.stack([v*.72, v*.92, v*1.05], -1).clip(0, 255).astype("uint8")).save(os.path.join(O, "scan180.jpg"), quality=90)
# ------------------------------------------------------------ SCP-184: a lake, in oils, and Zeta-9's plan of the rooms
W, H = 720, 480; g = np.random.default_rng(184); yy, xx = np.mgrid[0:H, 0:W].astype(float); sky = np.stack([150+60*(yy/H), 160+40*(yy/H), 170-10*(yy/H)], -1)
def ridge(seed, base, amp): q = np.random.default_rng(seed); x = np.arange(W); return base+sum(amp/k*np.sin(x*k*q.uniform(.004, .009)+q.uniform(0, 6)) for k in range(1, 9))
for s, b, a, c in ((1, 190, 34, (112, 124, 134)), (2, 226, 24, (78, 94, 92)), (3, 252, 13, (48, 62, 50))): sky[yy > ridge(s, b, a)[None, :]] = c
wat = yy > 276; src = sky[np.clip((552-yy).astype(int), 0, H-1), np.clip((xx+5*np.sin(yy*.9)+3*np.sin(yy*.31+xx*.02)).astype(int), 0, W-1)]; sky = np.where(wat[..., None], src*.78+np.array([4, 12, 18]), sky); sky[yy > ridge(9, 440, 12)[None, :]] = (52, 56, 34)
im = Image.fromarray(sky.clip(0, 255).astype("uint8")); D = ImageDraw.Draw(im)
for i in range(9000):     # brush strokes, each the colour of what's under it
    x, y = int(g.integers(4, W-16)), int(g.integers(3, H-3)); c = im.getpixel((x, y)); d = int(g.normal(0, 9)); l = int(g.integers(5, 15)); D.line([x, y, x+l, y+int(g.integers(-2, 3))], fill=tuple(int(np.clip(v+d, 0, 255)) for v in c), width=int(g.integers(2, 5)))
im.save(os.path.join(O, "lake184.jpg"), quality=90)
W, H = 1520, 880; im = Image.new("RGBA", (W, H), (215, 217, 212, 255)); D = ImageDraw.Draw(im); g = np.random.default_rng(9); u = 104
def bx(x, y, w, h, col, k=5):
    for i in range(2): j = lambda: g.integers(-4, 5); D.line([(x+j(), y+j()), (x+w+j(), y+j()), (x+w+j(), y+h+j()), (x+j(), y+h+j()), (x+j(), y+j())], fill=col, width=k)
for (x, y) in ((3, 6), (4, 6), (4, 5), (6, 3), (7, 3), (9, 5), (2, 3), (10, 2), (11, 2)): bx(60+x*u, 40+y*u, u-14, u-14, (188, 190, 190, 255), 11)     # rubbed out
seen = [(6, 6), (6, 5), (6, 4), (5, 4), (4, 4), (4, 3), (7, 4), (8, 4), (8, 5), (8, 3), (8, 2), (3, 4), (9, 2)]
for i, (x, y) in enumerate(seen): bx(60+x*u, 40+y*u, u-14, u-14, (30, 36, 92, 255) if i < 9 else (150, 28, 28, 255)); D.text((60+x*u+30, 40+y*u+26), str(i+1) if i < 11 else "?", fill=(30, 30, 40, 255), font=ImageFont.truetype("arial.ttf", 34))
f = ImageFont.truetype("segoepr.ttf", 34)
for x, y, s, c in ((50, 26, "ZETA-9, THIRD GO", (30, 36, 92)), (50, 84, "red = wasn't there Tuesday", (150, 28, 28)), (980, 700, "way out: 4 rooms. 7 rooms. 11.", (30, 36, 92)), (980, 756, "STOP COUNTING", (150, 28, 28)), (60, 760, "nobody drew no. 9", (60, 60, 60))): D.text((x, y), s, fill=c+(255,), font=f)
im.save(os.path.join(O, "plan184.png"))
# ------------------------------------------------------------ SCP-185: the list of what it's been tuned to, and a lamp
W, H = 880, 1180; im = Image.new("RGB", (W, H), (222, 216, 198)); D = ImageDraw.Draw(im); g = np.random.default_rng(185); ty = lambda s, b=False: ImageFont.truetype("courbd.ttf" if b else "cour.ttf", s); hand = ImageFont.truetype("segoepr.ttf", 26)
D.text((60, 40), "SCP-185   LOG OF TUNINGS", fill=(30, 28, 26), font=ty(40, True)); D.line([60, 98, W-60, 98], fill=(40, 36, 32), width=3); D.text((60, 108), "ENTERED        HEARD", fill=(60, 54, 48), font=ty(26, True))
rows = [("(none)", "Us. Other people. Now."), ("1901", "three dots, repeated"), ("1906", "a violin. a man reading"), ("1912", "ship to ship"), ("1938", "a play. it's only a play"), ("1944", "messages to nobody"), ("1957", "beep"), ("1969", "somebody counting fuel"), ("1977", "seventy-two seconds"), ("1880", "nothing. nobody's talking"), ("-65000000", "hiss"), ("THIS SITE", "ask your supervisor"), ("2035", "NO"), ("2100", "NO"), ("9999", "NO"), ("-13730000000", "#")]
for i, (a, b) in enumerate(rows):
    y = 152+i*52; D.line([60, y+44, W-60, y+44], fill=(190, 182, 164), width=1); D.text((60, y+6), a, fill=(34, 32, 30), font=ty(28, True))
    if b == "#": D.rectangle([330, y+4, 800, y+38], fill=(16, 15, 15))
    else: D.text((330, y+8), b, fill=(34, 40, 96), font=hand)
D.text((60, 1010), "EARS ON BEFORE THE LAST LINE. ALL OF YOU.", fill=(160, 30, 24), font=ImageFont.truetype("segoeprb.ttf", 29)); D.text((60, 1064), "how did it know the date of THAT", fill=(34, 40, 96), font=hand); D.text((60, 1110), "same way we do. it was listening", fill=(60, 60, 60), font=hand)
v = np.asarray(im, float)+g.normal(0, 4, (H, W, 1)); Image.fromarray(v.clip(0, 255).astype("uint8")).save(os.path.join(O, "list185.png"))
im = Image.new("RGB", (450, 155), (120, 14, 10)); D = ImageDraw.Draw(im); f = ImageFont.truetype("arialbd.ttf", 68); D.text((225, 78), "LISTENING", fill=(255, 226, 190), font=ImageFont.truetype("arialbd.ttf", 66), anchor="mm"); im.save(os.path.join(O, "onair185.png"))
