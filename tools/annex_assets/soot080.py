"""SCP-080's shadows on its cell walls (game/assets/annex/soot080.png, 256x512 RGBA): a tall, thin man-shape of soft
soot that won't scrub off - long arms hanging past the knees, the head bowed, the edges feathered and streaked upward
like smoke. Black, the shape in the alpha. Run: python tools/annex_assets/soot080.py
"""
import os
import random

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex", "soot080.png")
W, H = 256, 512


def main():
    rng = random.Random(80)
    a = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(a)
    cx = W // 2
    d.ellipse([cx - 26, 40, cx + 22, 104], fill=200)                  # head, bowed a little to one side
    d.polygon([(cx - 52, 118), (cx + 50, 118), (cx + 36, 300), (cx - 38, 300)], fill=190)   # body
    d.ellipse([cx - 60, 104, cx + 58, 140], fill=185)                 # shoulders
    for sd in (-1, 1):
        d.line([(cx + sd * 52, 124), (cx + sd * 66, 250), (cx + sd * 60, 390)], fill=170, width=18)   # arms, too long
        for f in range(3):
            d.line([(cx + sd * 60, 390), (cx + sd * (56 + f * 6), 430 + f * 4)], fill=150, width=5)    # fingers
        d.line([(cx + sd * 22, 296), (cx + sd * 28, 420), (cx + sd * 30, 500)], fill=170, width=24)    # legs
    # smoke streaks rising off the edges
    for _ in range(40):
        x = rng.uniform(cx - 70, cx + 70)
        y = rng.uniform(60, 460)
        d.line([(x, y), (x + rng.uniform(-6, 6), y - rng.uniform(20, 70))], fill=rng.randint(40, 110), width=rng.randint(2, 6))
    a = a.filter(ImageFilter.GaussianBlur(7))
    # grain: soot is never even
    px = a.load()
    for y in range(H):
        for x in range(W):
            v = px[x, y]
            if v:
                px[x, y] = max(0, min(255, int(v * rng.uniform(0.75, 1.0))))
    img = Image.new("RGBA", (W, H), (8, 8, 10, 0))
    img.putalpha(a)
    img.save(OUT)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
