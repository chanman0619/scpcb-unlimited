"""SCP-021's host D-139 (game/assets/annex/npc/d139_NN.jpg): CB's Class-D texture with the shirt
taken off (the shirt's front and back unwraps repainted as bare skin, the fabric's folds kept as
shading) and SCP-021, the dragon tattoo, inked on the chest. One frame per position: the module
swaps frames so the dragon visibly slithers across his chest.

Run with plain python (numpy + Pillow): python tools/annex_assets/d139.py
"""
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "npcs", "classd1.jpg")
OUT = os.path.join(ROOT, "game", "assets", "annex", "npc")
FRAMES = 8


def bare(a):
    """The shirt (front y < 360, back 360..720, x < 410) becomes bare skin: the arm's own skin tone and
    pore detail, with a torso painted in (collarbones, pecs, sternum, navel; spine and shoulder blades
    on the back). The fabric's folds, seams and print are dropped, so it reads as a body, not a shirt
    (user 2026-12-11)."""
    h, w, _ = a.shape
    ys, xs = np.mgrid[0:h, 0:w]
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx, mn = a.max(-1), a.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    shirt = (xs < 410) & (ys < 720) & (sat > 0.35) & (r > g) & (g > b) & (lum > 0.15)
    outline = np.asarray(Image.fromarray((shirt * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(27)).filter(ImageFilter.MinFilter(25))) > 128
    shirt |= outline & (xs < 410) & (ys < 720) & (lum < 0.5)
    # the upper arm's skin: its mean tone, and its pores/blotches as tiled detail
    patch = a[520:640, 812:852]
    skin = patch.reshape(-1, 3).mean(0)
    rng = np.random.default_rng(21)
    def blurred(sigma, amp):
        n = rng.normal(0.5, 0.18, (h, w)).clip(0, 1)
        n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(sigma))).astype(np.float32) / 255
        return (n - n.mean()) / max(n.std(), 1e-4) * amp
    det = (blurred(0.6, 0.012) + blurred(6, 0.02) * np.array([1.0, 0.8, 0.8]).reshape(1, 1, 3).mean() )[..., None] * np.array([1.0, 0.85, 0.8])   # pores + blotches, redder
    # anatomy as a shade map (1 = flat; < 1 shadow; > 1 highlight)
    sh = Image.new("L", (w, h), 128)
    d = ImageDraw.Draw(sh)
    cx = 210
    for s in (-1, 1):   # front: collarbones, pec undersides, nipples, rib line
        d.line([(cx + s * 18, 78), (cx + s * 95, 70)], fill=150, width=7)
        d.line([(cx + s * 18, 86), (cx + s * 95, 79)], fill=112, width=5)
        d.arc([cx + s * 62 - 62, 115, cx + s * 62 + 62, 205], 10, 170, fill=100, width=9)
        d.ellipse([cx + s * 62 - 11, 160, cx + s * 62 + 11, 178], fill=104)
        d.ellipse([cx + s * 62 - 4, 166, cx + s * 62 + 4, 172], fill=86)
        d.arc([cx + s * 50 - 70, 200, cx + s * 50 + 70, 270], 200 if s < 0 else 270, 270 if s < 0 else 340, fill=114, width=5)
    d.line([(cx, 100), (cx, 205)], fill=112, width=5)        # sternum
    d.line([(cx, 215), (cx, 320)], fill=118, width=4)        # linea alba
    for y in (238, 266):                                     # faint abs
        d.line([(cx - 40, y), (cx + 40, y)], fill=120, width=4)
    d.ellipse([cx - 6, 292, cx + 6, 304], fill=80)           # navel
    bx = 215                                                 # back: spine, shoulder blades, lower-back dimples
    d.line([(bx, 400), (bx, 690)], fill=108, width=6)
    for s in (-1, 1):
        d.arc([bx + s * 65 - 38, 420, bx + s * 65 + 38, 510], 0, 360, fill=114, width=6)
        d.ellipse([bx + s * 65 - 24, 438, bx + s * 65 + 18, 474], fill=134)
        d.ellipse([bx + s * 28 - 6, 650, bx + s * 28 + 6, 662], fill=108)
    sh = sh.filter(ImageFilter.GaussianBlur(5))
    form = np.asarray(Image.fromarray((lum / max(lum[shirt].mean(), 1e-3) * 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(22))).astype(np.float32) / 128
    shade = (np.asarray(sh).astype(np.float32) / 128) * (0.9 + 0.1 * form)
    painted = np.clip(skin * shade[..., None] + det, 0, 1)
    wgt = np.asarray(Image.fromarray((shirt * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)[..., None] / 255
    return a * (1 - wgt) + painted * wgt


def dragon(img, phase):
    """An inked eastern dragon: a scaled serpent body in green with a red belly line and black outline,
    a horned head at the leading end. phase (0..1) slides it along its loop across the chest."""
    d = ImageDraw.Draw(img, "RGBA")
    cx, cy = 205, 175   # the top unwrap (buttons, logo) is the shirt front
    pts = []
    n = 70
    for i in range(n):
        t = i / (n - 1)
        u = 2 * math.pi * (t * 0.45 + phase)
        x = cx + 115 * math.sin(u)
        y = cy + 85 * math.sin(2 * u + 0.6)
        pts.append((x, y))
    # body: outline pass, then green, then belly
    for i, (x, y) in enumerate(pts):
        rad = 4 + 11 * math.sin(math.pi * min(1, (i + 6) / n))
        d.ellipse([x - rad - 2, y - rad - 2, x + rad + 2, y + rad + 2], fill=(18, 20, 22, 235))
    for i, (x, y) in enumerate(pts):
        rad = 4 + 11 * math.sin(math.pi * min(1, (i + 6) / n))
        d.ellipse([x - rad, y - rad, x + rad, y + rad], fill=(46, 96, 64, 220))
    # the red belly as one continuous stripe, then the scale arcs over the back
    for i in range(n - 1):
        (x, y), (x2, y2) = pts[i], pts[i + 1]
        wdt = int(2 + 5 * math.sin(math.pi * min(1, (i + 6) / n)))
        d.line([(x + 2, y + 3), (x2 + 2, y2 + 3)], fill=(158, 42, 30, 210), width=wdt)
    for i in range(0, n - 1, 3):
        (x, y) = pts[i]
        rad = 3 + 7 * math.sin(math.pi * min(1, (i + 6) / n))
        d.arc([x - rad, y - rad - 3, x + rad, y + rad - 3], 200, 340, fill=(15, 34, 22, 210), width=2)
    # the head at the leading end, facing along the path
    (hx, hy), (px, py) = pts[-1], pts[-4]
    ang = math.atan2(hy - py, hx - px)
    ca, sa = math.cos(ang), math.sin(ang)
    def P(fx, fy): return (hx + fx * ca - fy * sa, hy + fx * sa + fy * ca)
    head = [P(-6, -12), P(14, -10), P(28, -3), P(30, 4), P(14, 10), P(-6, 12)]
    d.polygon(head, fill=(46, 96, 64, 240), outline=(15, 18, 18, 255))
    d.line([P(-2, -11), P(-16, -24), P(-10, -12)], fill=(15, 18, 18, 255), width=3)   # horns
    d.line([P(-2, 11), P(-16, 24), P(-10, 12)], fill=(15, 18, 18, 255), width=3)
    d.line([P(22, 6), P(40, 18)], fill=(15, 18, 18, 230), width=2)                       # whiskers
    d.line([P(22, -6), P(40, -18)], fill=(15, 18, 18, 230), width=2)
    ex, ey = P(14, -3); d.ellipse([ex - 2.5, ey - 2.5, ex + 2.5, ey + 2.5], fill=(200, 40, 20, 255))                          # eye
    # claws along the body
    for k in (18, 40):
        x, y = pts[k]
        d.line([(x, y), (x + 10, y + 14), (x + 16, y + 12)], fill=(15, 18, 18, 230), width=2)
    # the tail fin at the trailing end
    tx, ty = pts[0]
    d.polygon([(tx, ty), (tx - 14, ty - 10), (tx - 8, ty + 2), (tx - 16, ty + 10)], fill=(150, 40, 30, 220), outline=(15, 18, 18, 255))


def main():
    a = np.asarray(Image.open(SRC).convert("RGB")).astype(np.float32) / 255.0
    base = Image.fromarray((bare(a) * 255).clip(0, 255).astype(np.uint8))
    os.makedirs(OUT, exist_ok=True)
    for f in range(FRAMES):
        img = base.copy()
        layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
        dragon(layer, f / FRAMES)
        layer = layer.filter(ImageFilter.GaussianBlur(0.7))   # ink under skin: slightly soft
        img = Image.alpha_composite(img.convert("RGBA"), layer).convert("RGB")
        img.save(os.path.join(OUT, f"d139_{f:02d}.jpg"), quality=92)
    base.save(os.path.join(OUT, "d139_bare.jpg"), quality=92)   # the dragon gone (passed on)
    # the inventory screen's dragon (the host's own): the same ink on a clear background
    icon = Image.new("RGBA", (420, 360), (0, 0, 0, 0))
    dragon(icon, 0.08)
    bb = icon.getbbox()
    icon.crop(bb).filter(ImageFilter.GaussianBlur(0.5)).save(os.path.join(ROOT, "game", "assets", "annex", "dragon021.png"))
    print("wrote", FRAMES, "frames, the bare skin and the icon")


if __name__ == "__main__":
    main()
