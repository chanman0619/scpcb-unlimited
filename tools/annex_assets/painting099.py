"""SCP-099's canvas (user 2026-12-18: "model scp-099 more"): our own surreal still-life in oils - a dark Dutch-style backdrop, a
draped table, a pewter bowl of fruit, a candle, a folded napkin, a knife, and where the second apple should be a single human eye,
painted without its iris (the iris is a separate disc in the model, so it can follow the viewer).
painting099.png  - the canvas, 1024 x 768 (4:3)
afterimage099.png - the same, as the burned-in negative you see with your eyes shut (the eye blazing white, iris drawn in)
Eye centre on the canvas: EYE_U, EYE_V (fractions) - Scp099.cs mirrors these.
Run with plain python: python tools/annex_assets/painting099.py
"""
import os
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "game", "assets", "annex")
W, H = 1024, 768
EYE_U, EYE_V = 0.53, 0.47          # the eye's centre (u right, v down)
EYE_RX, EYE_RY = 0.1, 0.05      # its half-width / half-height (fractions of W / H... both of W for roundness)
rng = np.random.default_rng(99)

yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
u, v = xx / W, yy / H
img = np.zeros((H, W, 3), np.float32)


def blend(mask, col, a=1.0):
    m = np.clip(mask, 0, 1)[..., None] * a
    img[:] = img * (1 - m) + np.array(col, np.float32) * m


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def ellipse(cx, cy, rx, ry, soft=0.004):
    d = np.sqrt(((u - cx) / rx) ** 2 + ((v - cy) / ry) ** 2)
    return 1 - smooth(1 - soft / min(rx, ry), 1 + soft / min(rx, ry), d), d


def noise(scale, octaves=4):
    out = np.zeros((H, W), np.float32)
    amp = 1.0
    for o in range(octaves):
        s = max(2, int(scale * 2 ** o))
        n = rng.normal(0, 1, (s * H // W + 2, s + 2)).astype(np.float32)
        im = Image.fromarray(((n - n.min()) / (np.ptp(n) + 1e-6) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC)
        out += (np.asarray(im, np.float32) / 255 - 0.5) * amp
        amp *= 0.5
    return out


# ---- the backdrop: deep olive-brown, lit from the upper left, heavy vignette
light = np.clip(1.15 - np.sqrt((u - 0.3) ** 2 * 1.3 + (v - 0.25) ** 2), 0, 1)
base = np.array([0.10, 0.11, 0.07]) + np.array([0.16, 0.14, 0.08]) * light[..., None]
img[:] = base + noise(6)[..., None] * 0.05
# a drape of dark red cloth hanging at the right
drape = smooth(0.72, 0.78, u + 0.04 * np.sin(v * 9)) * smooth(0.75, 0.5, v)
folds = 0.6 + 0.4 * np.sin(u * 70 + np.sin(v * 6) * 3)
blend(drape, (0.0, 0.0, 0.0), 0)
img[:] = img * (1 - drape[..., None]) + (np.array([0.28, 0.05, 0.05]) * folds[..., None] * (0.5 + 0.6 * light[..., None])) * drape[..., None]

# ---- the table: a white cloth over a dark wood top, its front edge falling in folds
top = smooth(0.615, 0.62, v)
blend(top, (0.22, 0.13, 0.07))
cloth_edge = 0.66 + 0.012 * np.sin(u * 40)
cloth = smooth(0.61, 0.62, v) * (1 - smooth(cloth_edge, cloth_edge + 0.01, v)) * smooth(0.05, 0.07, u) * (1 - smooth(0.9, 0.92, u))
clothfold = smooth(cloth_edge, cloth_edge + 0.005, v) * (1 - smooth(0.93, 0.95, v)) * smooth(0.05, 0.07, u) * (1 - smooth(0.9, 0.92, u))
ccol = np.array([0.82, 0.8, 0.72]) * (0.75 + 0.25 * light[..., None])
img[:] = img * (1 - cloth[..., None]) + ccol * cloth[..., None]
hang = 0.55 + 0.45 * np.abs(np.sin(u * 28 + v * 3))
img[:] = img * (1 - clothfold[..., None]) + (ccol * hang[..., None] * (1.05 - (v[..., None] - 0.66) * 1.5)) * clothfold[..., None]

# ---- the pewter bowl
bowl, bd = ellipse(0.46, 0.6, 0.15, 0.05)
bowl_body = smooth(0.6, 0.605, v) * (1 - smooth(0.68, 0.69, v + ((u - 0.46) / 0.15) ** 2 * 0.06)) * (np.abs(u - 0.46) < 0.15 - (v - 0.6) * 0.4)
bcol = np.array([0.45, 0.47, 0.5]) * (0.6 + 0.6 * smooth(0.6, 0.36, u)[..., None])
img[:] = img * (1 - bowl_body[..., None]) + bcol * bowl_body[..., None]
blend(bowl * (1 - smooth(0.85, 1.0, bd)), (0.22, 0.22, 0.24))   # its dark mouth


def fruit(cx, cy, rx, ry, col, hi=(1, 1, 0.9)):
    m, d = ellipse(cx, cy, rx, ry)
    shade = np.clip(1.1 - np.sqrt(((u - cx + rx * 0.35) / rx) ** 2 + ((v - cy + ry * 0.4) / ry) ** 2) * 0.55, 0.25, 1.1)
    c = np.array(col)[None, None, :] * shade[..., None]
    img[:] = img * (1 - m[..., None]) + c * m[..., None]
    hm, _ = ellipse(cx - rx * 0.35, cy - ry * 0.4, rx * 0.18, ry * 0.12, 0.01)
    blend(hm, hi, 0.55)


fruit(0.36, 0.56, 0.055, 0.075, (0.75, 0.12, 0.08))            # an apple
fruit(0.42, 0.535, 0.045, 0.085, (0.65, 0.62, 0.22))           # a pear
for k in range(14):                                            # grapes spilling over the rim
    gx = 0.55 + (k % 4) * 0.022 + (k // 4) * 0.008
    gy = 0.55 + (k // 4) * 0.028
    fruit(gx, gy, 0.014, 0.019, (0.32, 0.14, 0.36), (0.8, 0.7, 0.9))
fruit(0.25, 0.64, 0.035, 0.03, (0.55, 0.12, 0.08))             # a fallen cherry pair
fruit(0.275, 0.645, 0.03, 0.026, (0.6, 0.14, 0.1))
# the napkin, folded, and a knife
nap = (np.abs(u - 0.18) + np.abs(v - 0.66) * 1.6 < 0.07).astype(np.float32)
blend(nap, (0.88, 0.86, 0.8))
blend(nap * smooth(0.18, 0.2, u) * 0.35, (0, 0, 0), 0.35)
knife = (np.abs(v - (0.68 + (u - 0.66) * 0.12)) < 0.004) * (u > 0.62) * (u < 0.8)
blend(knife.astype(np.float32), (0.75, 0.76, 0.78))
# the candle at the left with its flame and glow
cand = (np.abs(u - 0.12) < 0.018) * (v > 0.36) * (v < 0.62)
blend(cand.astype(np.float32), (0.86, 0.8, 0.62))
fl, fd = ellipse(0.12, 0.335, 0.008, 0.022)
glow = np.clip(1 - np.sqrt((u - 0.12) ** 2 + (v - 0.34) ** 2) / 0.22, 0, 1) ** 2
img[:] += np.array([0.35, 0.22, 0.08]) * glow[..., None] * 0.6
blend(fl, (1.0, 0.85, 0.45))

# ---- the eye: almond, lids, lashes, veins in the white (no iris: the model adds it)
ex, ey = EYE_U, EYE_V
rx, ry = EYE_RX, EYE_RY * W / H
lu = (u - ex) / rx
upper = ey - ry * np.sqrt(np.clip(1 - lu ** 2, 0, 1))
lower = ey + ry * 0.8 * np.sqrt(np.clip(1 - lu ** 2, 0, 1))
inside = smooth(upper - 0.002, upper + 0.002, v) * (1 - smooth(lower - 0.002, lower + 0.002, v)) * (np.abs(lu) < 1)
# skin round it, a flesh-toned socket bulging like the apple it replaced
sock, sd = ellipse(ex, ey, rx * 1.22, ry * 1.75, 0.006)
img[:] = img * (1 - sock[..., None]) + (np.array([0.6, 0.41, 0.33]) * np.clip(1.25 - sd ** 2 * 0.75, 0.35, 1.1)[..., None] * (0.8 + 0.3 * light[..., None])) * sock[..., None]
crease = np.abs(v - (upper - ry * 0.45)) < 0.003
blend((crease * (np.abs(lu) < 0.9)).astype(np.float32), (0.35, 0.2, 0.16), 0.7)
sclera = np.array([0.93, 0.9, 0.85]) * (0.85 + 0.15 * (1 - np.abs(lu))[..., None]) - np.array([0.0, 0.05, 0.05]) * (np.abs(lu) ** 3)[..., None]
img[:] = img * (1 - inside[..., None]) + sclera * inside[..., None]
sclera_shade = 0.55 + 0.45 * smooth(upper, upper + ry * 0.7, v)            # the upper lid's shadow on the white
img[:] = img * (1 - inside[..., None] * (1 - sclera_shade[..., None]))
car, _ = ellipse(ex - rx * 0.9, ey + ry * 0.1, rx * 0.08, ry * 0.25, 0.003)   # the pink inner corner
blend(car * inside, (0.85, 0.5, 0.5), 0.8)
for k in range(9):                                               # veins from the corners
    side = -1 if k % 2 else 1
    y0 = ey + (rng.random() - 0.5) * ry
    t = np.linspace(0, 1, 60)
    px = ex + side * rx * (0.95 - t * (0.45 + rng.random() * 0.25))
    py = y0 + np.cumsum(rng.normal(0, 0.0015, 60))
    for x_, y_ in zip(px, py):
        ix, iy = int(x_ * W), int(y_ * H)
        if 0 <= iy < H and 0 <= ix < W and inside[iy, ix] > 0.5:
            img[iy, ix] = img[iy, ix] * 0.4 + np.array([0.7, 0.12, 0.1]) * 0.6
lidline = (np.abs(v - upper) < 0.004) * (np.abs(lu) < 1)
blend(lidline.astype(np.float32), (0.18, 0.1, 0.08))
blend(((np.abs(v - lower) < 0.0025) * (np.abs(lu) < 1)).astype(np.float32), (0.45, 0.28, 0.24))
for k in range(26):                                              # lashes
    a = -1 + 2 * k / 25
    x0 = ex + a * rx * 0.95
    y0 = ey - ry * np.sqrt(max(0, 1 - a * a))
    for s in range(18):
        x_ = x0 + a * 0.0006 * s
        y_ = y0 - 0.0013 * s - 0.00005 * s * s
        ix, iy = int(x_ * W), int(y_ * H)
        for dx in (-1, 0, 1):
            if 0 <= iy < H and 0 <= ix + dx < W: img[iy, ix + dx] = img[iy, ix + dx] * 0.25 + 0.02
canvas_img = img.copy()

# ---- oil-paint finish: brush streaks, canvas weave, varnish yellowing, crackle
streak = Image.fromarray((np.clip(canvas_img, 0, 1) * 255).astype(np.uint8))
streak = streak.filter(ImageFilter.ModeFilter(5)).filter(ImageFilter.GaussianBlur(0.8))
img = np.asarray(streak, np.float32) / 255
weave = (np.sin(xx * 1.9) * np.sin(yy * 1.9)) * 0.025
img = img * (1 + weave[..., None]) + noise(40, 2)[..., None] * 0.03
img = img * np.array([1.0, 0.96, 0.84])                          # old varnish
crack = np.abs(noise(70, 2)) < 0.0025
img[crack] *= 0.88
vig = np.clip(1.25 - np.sqrt((u - 0.5) ** 2 + (v - 0.5) ** 2) * 1.2, 0, 1)
img *= vig[..., None]
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "painting099.png"))

# ---- the afterimage: a negative burned into the dark, the eye blazing, its iris drawn in and staring straight out
neg = 1 - np.clip(canvas_img, 0, 1)
lum = neg.mean(axis=2)
after = np.stack([lum * 0.55, lum * 0.75, lum * 0.95], axis=2) * 0.45
ir, _ = ellipse(ex, ey, ry * 0.62 * H / W, ry * 0.62)
pu, _ = ellipse(ex, ey, ry * 0.26 * H / W, ry * 0.26)
eyeglow = np.clip(1 - np.sqrt(((u - ex) / (rx * 2.2)) ** 2 + ((v - ey) / (ry * 3.5)) ** 2), 0, 1)
after += np.array([0.9, 0.85, 0.75]) * (inside - ir * inside)[..., None] * 0.9
after += np.array([0.35, 0.55, 0.45]) * (ir - pu)[..., None] * inside[..., None]
after += np.array([1.0, 0.9, 0.8]) * eyeglow[..., None] ** 2 * 0.35
after *= np.clip(1.3 - np.sqrt((u - 0.5) ** 2 + (v - 0.5) ** 2) * 2.0, 0, 1)[..., None]   # fades out to the edges
a = Image.fromarray((np.clip(after, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2))
a.save(os.path.join(OUT, "afterimage099.png"))
print("painting099 done")
