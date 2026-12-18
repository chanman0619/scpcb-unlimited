"""SCP-080's cast shadows on the floor (game/assets/annex/shadow080.png, 256x768 RGBA): the long shadow of its
stooped man-shape thrown flat along the floor, as if from a low light - feet at the bottom edge (where it stands),
the bowed head at the top, the arms hanging past the knees. Sharp and dark at the feet, the penumbra widening and
the shadow thinning toward the head, smoke-streaked edges. Black, the shape in the alpha. Four of them are laid out
from its feet, one to each cardinal direction (Scp080.Shadows).
Run: python tools/annex_assets/shadow080.py
"""
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex", "shadow080.png")
W, H = 256, 768


def main():
    rng = random.Random(808)
    a = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(a)
    cx = W // 2
    # the figure, stretched: y runs from the feet (H) to the head (0)
    def Y(f):   # f 0 feet .. 1 top of head
        return H - 6 - f * (H - 70)
    d.ellipse([cx - 30, Y(1.0), cx + 26, Y(0.86)], fill=235)                       # head, bowed
    d.line([(cx - 2, Y(0.88)), (cx, Y(0.8))], fill=235, width=22)                  # neck
    d.polygon([(cx - 62, Y(0.79)), (cx + 60, Y(0.79)), (cx + 40, Y(0.47)), (cx - 42, Y(0.47))], fill=240)   # body
    d.ellipse([cx - 70, Y(0.82), cx + 68, Y(0.75)], fill=240)                      # sloping shoulders
    for sd in (-1, 1):
        d.line([(cx + sd * 62, Y(0.78)), (cx + sd * 80, Y(0.56)), (cx + sd * 74, Y(0.3))], fill=225, width=20)    # arms
        for f in range(4):
            d.line([(cx + sd * 74, Y(0.3)), (cx + sd * (66 + f * 7), Y(0.2 - f * 0.012))], fill=210, width=5)   # fingers
        d.line([(cx + sd * 24, Y(0.48)), (cx + sd * 30, Y(0.22)), (cx + sd * 26, Y(0.0))], fill=245, width=30)  # legs
    for _ in range(70):   # smoke streaking off the edges, away from the feet
        x = rng.uniform(cx - 85, cx + 85)
        f = rng.uniform(0.05, 0.95)
        y = Y(f)
        d.line([(x, y), (x + rng.uniform(-10, 10), y - rng.uniform(25, 90))], fill=rng.randint(50, 140), width=rng.randint(2, 7))
    # penumbra: blurred more and more toward the head (blend a sharp and a soft copy by distance from the feet)
    sharp = np.asarray(a.filter(ImageFilter.GaussianBlur(3)), np.float32)
    soft = np.asarray(a.filter(ImageFilter.GaussianBlur(16)), np.float32)
    t = np.linspace(1, 0, H)[:, None]            # 0 at the feet (bottom row), 1 at the top
    alpha = sharp * (1 - t) + soft * t
    alpha = np.clip(alpha * 1.35, 0, 255) * (1.0 - 0.4 * t)   # and thinning out with distance
    # a dark pool where it meets its feet
    yy, xx = np.mgrid[0:H, 0:W]
    pool = np.clip(1 - np.hypot((xx - cx) / 90, (yy - H) / 60), 0, 1) * 230
    alpha = np.maximum(alpha, pool)
    # grain: shadow, but not quite an ordinary one
    g = np.random.default_rng(80).uniform(0.85, 1.0, alpha.shape)
    alpha = np.clip(alpha * g, 0, 255).astype(np.uint8)
    img = Image.new("RGBA", (W, H), (4, 4, 6, 0))
    img.putalpha(Image.fromarray(alpha))
    img.save(OUT)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
