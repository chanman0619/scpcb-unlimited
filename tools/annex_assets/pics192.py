"""Pictures for SCP-192: X-rays of nobody (four parts of a body, whole and otherwise, and the one of somebody who has been in it before). All drawn here.
Run: python tools/annex_assets/pics192.py"""
import os, math, numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
O = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets", "annex"); F = lambda n, s: ImageFont.truetype(n, s); W, H = 760, 960; g = np.random.default_rng(192); yy, xx = np.mgrid[0:H, 0:W].astype(float)
class Film:
    def __init__(s): s.a = np.zeros((H, W))
    def soft(s, pts, v, blur=26): im = Image.new("L", (W, H), 0); ImageDraw.Draw(im).polygon(pts, fill=255); s.a += v * np.asarray(im.filter(ImageFilter.GaussianBlur(blur)), float) / 255
    def bone(s, x0, y0, x1, y1, r0, r1=None, v=.5, wall=.55, ends=0):   # a tube: bright walls, darker marrow
        r1 = r1 or r0; dx, dy = x1 - x0, y1 - y0; L2 = dx * dx + dy * dy + 1e-6; t = np.clip(((xx - x0) * dx + (yy - y0) * dy) / L2, 0, 1); r = r0 + (r1 - r0) * t
        if ends: r = r * (1 + ends * (np.exp(-(t / .09) ** 2) + np.exp(-((1 - t) / .09) ** 2)))
        d = np.hypot(xx - x0 - dx * t, yy - y0 - dy * t) / r; e = 1 / (1 + np.exp(np.clip((d - 1) * r / 1.3, -40, 40))); s.a = np.maximum(s.a, s.a * (1 - .35 * e) + v * e * (1 - wall * np.sqrt(np.clip(1 - (d / .82) ** 2, 0, 1))) )
    def ball(s, x, y, rx, ry, v=.4, rim=.5): d = np.hypot((xx - x) / rx, (yy - y) / ry); e = 1 / (1 + np.exp(np.clip((d - 1) * min(rx, ry) / 1.6, -40, 40))); s.a += v * e * (1 - rim * np.sqrt(np.clip(1 - d ** 2, 0, 1)))
    def arc(s, pts, r, v):
        b = np.full((H, W), 1e9)
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]): dx, dy = x1 - x0, y1 - y0; t = np.clip(((xx - x0) * dx + (yy - y0) * dy) / (dx * dx + dy * dy + 1e-6), 0, 1); b = np.minimum(b, np.hypot(xx - x0 - dx * t, yy - y0 - dy * t) / r)
        e = 1 / (1 + np.exp(np.clip((b - 1) * r / 1.3, -40, 40))); s.a = np.maximum(s.a, s.a * (1 - .35 * e) + v * e * (1 - .3 * np.sqrt(np.clip(1 - (b / .82) ** 2, 0, 1))))
    def crack(s, x, y, w, ang, gap=5):
        im = Image.new("L", (W, H), 0); D = ImageDraw.Draw(im); q = [(x + math.cos(ang) * w * t + g.normal(0, 4) * (0 < i < 8), y + math.sin(ang) * w * t + g.normal(0, 6) * (0 < i < 8)) for i, t in enumerate(np.linspace(-.6, .6, 9))]; D.line(q, fill=255, width=gap); s.a *= 1 - .85 * np.asarray(im.filter(ImageFilter.GaussianBlur(1.2)), float) / 255
    def save(s, n, side="L", blur=0, note=None):
        a = s.a
        if blur: a = np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(blur)), float) / 255
        lo = np.asarray(Image.fromarray((g.random((40, 32)) * 255).astype("uint8")).resize((W, H), Image.BICUBIC), float) / 255; a = np.clip(.045 + a * .92 + .05 * (lo - .5) + g.normal(0, .016, (H, W)), 0, 1) ** .9; c = a[..., None] * np.array([214, 232, 244]) + (1 - a[..., None]) * np.array([5, 10, 16]); im = Image.fromarray(c.clip(0, 255).astype("uint8")); D = ImageDraw.Draw(im)
        D.text((W - 60, 34), side, fill=(220, 232, 240), font=F("arialbd.ttf", 44)); D.text((30, H - 44), "RM 9-24   " + (note or "192"), fill=(150, 170, 182), font=F("consola.ttf", 22)); D.rectangle([0, 0, W-1, H-1], outline=(24, 32, 40), width=6); im.save(os.path.join(O, n), quality=88); print(n)
def head(bad):
    f = Film(); f.soft([(250, 960), (270, 700), (180, 560), (150, 340), (250, 150), (430, 110), (590, 190), (640, 360), (600, 560), (500, 650), (510, 960)], .2); f.ball(400, 340, 208, 214, .36, .72); f.ball(330, 520, 118, 96, .2, .5); f.ball(262, 420, 52, 44, -.12, 0); f.ball(290, 452, 62, 26, .16, .3); f.ball(300, 505, 40, 36, -.1, 0)
    f.bone(230, 640, 470, 570, 24, 30, .42, .3); f.bone(470, 570, 482, 440, 28, 20, .4, .3)
    for k in range(7): f.bone(222 + k * 24, 560 - k * 4, 222 + k * 24, 590 - k * 5, 9, 8, .7, .1); f.bone(224 + k * 24, 598 - k * 5, 226 + k * 24, 630 - k * 6, 9, 8, .7, .1)
    for k in range(6): f.bone(400 + k * 4, 640 + k * 52, 470 + k * 5, 632 + k * 52, 20, 18, .42, .35); f.bone(480 + k * 5, 640 + k * 52, 540 + k * 4, 668 + k * 52, 9, 7, .3, .2)
    if bad: f.ball(452, 262, 46, 38, .34, .2); f.ball(470, 280, 30, 24, .2, 0)
    f.save("xray192_head_%d.jpg" % bad)
def chest(bad):
    f = Film(); f.soft([(30, 260), (240, 120), (520, 120), (730, 260), (700, 960), (60, 960)], .22, 40); f.ball(240, 440, 150, 270, -.13, 0); f.ball(520, 440, 150, 270, -.13, 0); f.ball(430, 560, 120, 130, .2, .1); f.soft([(90, 760), (240, 700), (380, 760), (520, 720), (680, 770), (700, 960), (60, 960)], .2, 18)
    for k in range(17): f.bone(358, 90 + k * 52, 402, 90 + k * 52, 21, 21, .34, .3); f.ball(380, 90 + k * 52, 7, 12, .14, 0)
    for s in (-1, 1):
        for k in range(10):
            y = 150 + k * 62; r = 118 + 150 * math.sin(min(1, (k + 2) / 7) * math.pi / 2); q = [(380 + s * (24 + r * math.sin(t)), y + 74 * (1 - math.cos(t)) - 34 * math.sin(t) * (k < 8)) for t in np.linspace(0, 2.0, 15)]
            if bad == 2 and s == 1 and k in (4, 5): q = q[:7] + [(x + 16, y0 + 20) for x, y0 in q[7:]]; f.arc(q[:7], 8.5, .42); f.arc(q[7:], 8.5, .42)
            else: f.arc(q, 8.5, .4)
        f.bone(380 + s * 30, 168, 380 + s * 260, 120, 13, 11, .5, .4); f.ball(380 + s * 288, 190, 52, 60, .3, .4)
    if bad == 1: f.ball(258, 420, 58, 48, .26, .1); f.ball(280, 450, 34, 28, .14, 0)
    if bad == 2:   # what the surgeon didn't have when they counted
        f.bone(300, 640, 420, 700, 9, 9, 1.0, 0); f.bone(420, 700, 470, 726, 9, 2, 1.1, 0); f.bone(296, 638, 330, 655, 11, 11, .5, .8)
    f.save("xray192_chest_%d.jpg" % bad)
def arms(bad):
    f = Film(); f.soft([(210, 960), (200, 560), (240, 330), (200, 60), (560, 60), (540, 330), (560, 560), (540, 960)], .2)
    for x0, x1, r in ((320, 300, 21), (430, 452, 25)):
        if bad: f.bone(x0, 430, x0 + 12, 640, r, r, .52, .6, .2); f.bone(x0 + 46, 612, x1 + 20, 930, r, r * 1.2, .52, .6, .25)
        else: f.bone(x0, 430, x1, 930, r, r * 1.2, .52, .6, .3)
    if bad: f.crack(344, 632, 60, .5); f.crack(462, 626, 66, .4); [f.ball(400 + 30 * math.cos(k * 2.2), 628 + 24 * math.sin(k * 1.7), 6, 9, .4, 0) for k in range(5)]
    f.ball(330, 330, 36, 30, .3, .4)
    for k in range(4): [f.bone(262 + k * 58, 318 - [30, 4, 0, 16][k] - j, 254 + k * 62 - (2 - k) * -4, 318 - [30, 4, 0, 16][k] - j - l, 12 - i * 2, 10 - i * 2, .46, .5, .2) for i, (j, l) in enumerate(((20, 88), (116, 54), (178, 38)))]
    for k in range(6): f.ball(306 + k % 3 * 58, 336 + k // 3 * 34, 28, 22, .24, .4)
    f.bone(500, 350, 580, 250, 14, 12, .44, .5, .2); f.bone(590, 236, 628, 176, 11, 9, .44, .5, .2); f.save("xray192_arms_%d.jpg" % bad, "R")
def legs(bad):
    f = Film(); f.soft([(170, 0), (210, 420), (190, 960), (560, 960), (550, 420), (600, 0)], .22); f.bone(400, -40, 384, 330, 44, 48, .5, .6); f.ball(334, 372, 62, 54, .32, .35); f.ball(436, 372, 62, 54, .32, .35); f.ball(388, 300, 44, 50, .2, .2)
    f.ball(338, 474, 66, 34, .3, .3); f.ball(436, 474, 66, 34, .3, .3)
    if bad: f.bone(378, 490, 366, 690, 42, 32, .5, .6); f.bone(412, 716, 380, 1010, 32, 34, .5, .6); f.bone(500, 520, 508, 1000, 14, 13, .42, .5); f.crack(388, 700, 90, .35, 7); f.crack(376, 662, 60, 1.2, 4)
    else: f.bone(384, 490, 376, 1010, 42, 34, .5, .6); f.bone(500, 520, 500, 1000, 14, 13, .42, .5)
    f.save("xray192_legs_%d.jpg" % bad)
head(0); head(1); chest(0); chest(1); chest(2); arms(0); arms(1); legs(0); legs(1)
f = Film(); f.soft([(120, 960), (90, 420), (260, 90), (520, 90), (680, 420), (640, 960)], .5, 60)     # twice: it can't decide
for k in range(9): f.ball(g.uniform(180, 580), g.uniform(160, 860), g.uniform(60, 170), g.uniform(60, 170), g.uniform(-.1, .3), .3)
for k in range(14): x, y, a = g.uniform(200, 560), g.uniform(150, 850), g.uniform(0, 3.1); f.bone(x, y, x + 190 * math.cos(a), y + 190 * math.sin(a), 16, 13, .3, .4)
f.save("xray192_blur.jpg", "?", 13, "192  SECOND EXPOSURE")
