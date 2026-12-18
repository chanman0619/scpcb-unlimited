"""SCP-046's sleep: vines that grow in over the player's view (game/assets/annex/vines046.png).

RGBA: the vines, stems and leaves, on transparent. The blue channel is NOT colour: it's replaced by the growth order
(0 = grows first, at the screen edge; 255 = last, the tips near the middle), which the overlay shader compares with
its progress uniform to reveal the vines a little at a time. Vines are drawn in greens only, so their colour lives in
R and G, and the shader rebuilds B from them.

Run with plain python: python tools/annex_assets/vines046.py [outdir]
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
W, H = 1280, 720


def main():
    rng = np.random.default_rng(46)
    marks = []   # (order, kind, data) drawn later sorted so early growth wins overlaps
    for v in range(46):
        # start on an edge (more from the bottom and sides: the bush is at your head, the runners round your body)
        side = rng.choice(4, p=[0.2, 0.32, 0.24, 0.24])
        if side == 0: x, y = rng.uniform(0, W), -10.0
        elif side == 1: x, y = rng.uniform(0, W), H + 10.0
        elif side == 2: x, y = -10.0, rng.uniform(0, H)
        else: x, y = W + 10.0, rng.uniform(0, H)
        ang = math.atan2(H / 2 - y + rng.normal(0, 160), W / 2 - x + rng.normal(0, 260))
        delay = rng.uniform(0, 0.45)                 # when this vine starts, as a share of the whole
        length = rng.uniform(260, 620) * (1.15 if side == 1 else 1)
        steps = int(length / 4)
        thick0 = rng.uniform(9, 17)
        curl = rng.normal(0, 0.012)
        for i in range(steps):
            u = i / steps
            order = delay + (1 - delay) * u * 0.95
            ang += curl + rng.normal(0, 0.06)
            px, py = x, y
            x += math.cos(ang) * 4; y += math.sin(ang) * 4
            r = thick0 * (1 - 0.8 * u)
            marks.append((order, "seg", (px, py, x, y, r)))
            if i % 9 == 4 and u > 0.08:
                # a leaf on alternate sides, pointing forward and out
                sgn = 1 if (i // 9) % 2 else -1
                la = ang + sgn * rng.uniform(0.6, 1.1)
                ll = rng.uniform(16, 30) * (1 - 0.4 * u)
                marks.append((order + 0.01, "leaf", (x, y, la, ll)))
            if i % 37 == 20:
                # a thin curling tendril
                ta, tx, ty = ang + rng.choice([-1, 1]) * 0.9, x, y
                for k in range(26):
                    ta += 0.13 * (1 + k / 12)
                    px, py = tx, ty
                    tx += math.cos(ta) * 2.2; ty += math.sin(ta) * 2.2
                    marks.append((order + 0.01 + k * 0.0015, "seg", (px, py, tx, ty, 1.6)))
    marks.sort(key=lambda m: -m[0])
    col = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ordr = Image.new("L", (W, H), 0)
    dc, do = ImageDraw.Draw(col), ImageDraw.Draw(ordr)
    hl = []
    for order, kind, d in marks:
        o = int(min(1, order) * 255)
        if kind == "seg":
            x0, y0, x1, y1, r = d
            dc.line([(x0, y0), (x1, y1)], fill=(28, 52, 12, 255), width=max(2, int(2 * r)))
            dc.ellipse([x1 - r, y1 - r, x1 + r, y1 + r], fill=(28, 52, 12, 255))
            do.line([(x0, y0), (x1, y1)], fill=o, width=max(2, int(2 * r)))
            do.ellipse([x1 - r, y1 - r, x1 + r, y1 + r], fill=o)
            if r > 2.5:   # a soft highlight along the upper side of the stem, continuous (not beads)
                hl.append(((x0 - r * 0.3, y0 - r * 0.35), (x1 - r * 0.3, y1 - r * 0.35), max(1, int(r * 0.5))))
        else:
            x, y, a, ll = d
            pts = []
            for k in range(13):
                t = k / 12
                w = math.sin(t * math.pi) * ll * 0.32
                px, py = t * ll, w
                pts.append((x + px * math.cos(a) - py * math.sin(a), y + px * math.sin(a) + py * math.cos(a)))
            for k in range(12, -1, -1):
                t = k / 12
                w = -math.sin(t * math.pi) * ll * 0.32
                px, py = t * ll, w
                pts.append((x + px * math.cos(a) - py * math.sin(a), y + px * math.sin(a) + py * math.cos(a)))
            g = rng.uniform(0.8, 1.2)
            dc.polygon(pts, fill=(int(34 * g), int(78 * g), 16, 255))
            dc.line([(x, y), (x + ll * 0.9 * math.cos(a), y + ll * 0.9 * math.sin(a))], fill=(int(60 * g), int(100 * g), 28, 255), width=1)
            do.polygon(pts, fill=o)
    for p0, p1, w in hl:
        dc.line([p0, p1], fill=(50, 82, 20, 255), width=w)
    a = np.array(col)
    a[..., 2] = np.array(ordr)
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(a, "RGBA").save(OUT / "vines046.png")
    print("wrote", OUT / "vines046.png")


if __name__ == "__main__":
    main()
