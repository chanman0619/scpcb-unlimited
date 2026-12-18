"""Loading-screen images for the annex SCPs, in the look of CB's Loadingscreens/*.jpg: the SCP alone in the
dark under one light, desaturated a little, scratched and grainy, fading to black at every edge.

Input: raw shots taken in-game with the photo mode's --loadshot lighting (all lights off, one spot):
  --annex-photo=NNN --annex-set=NNN --annex-noitems --nohud --loadshot --screenshot=<raw>/rawNNN.png --shotframe=60
Output: game/assets/loadingscreens/NNN.jpg (the text is in loadscreens_text.py -> annex.ini).
Run: python tools/annex_assets/loadscreens.py <raw dir>"""
import math, os, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance, ImageChops

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "game", "assets", "loadingscreens")
SIZE = 440          # CB's are 350-600 px; drawn at native size on the loading screen
CROP = 620


def centre_of_light(im):
    """Where the spot lands: the brightness-weighted centre (squared, so the lit subject wins over glints)."""
    g = im.convert("L").resize((160, 90))
    px = g.load(); sx = sy = sw = 0.0
    for y in range(90):
        for x in range(160):
            w = (px[x, y] / 255.0) ** 3
            sx += x * w; sy += y * w; sw += w
    if sw < 1e-3: return im.width / 2, im.height / 2
    return sx / sw * im.width / 160, sy / sw * im.height / 90


def process(raw, n, seed):
    rnd = random.Random(seed)
    im = Image.open(raw).convert("RGB")
    d = ImageDraw.Draw(im)
    d.rectangle([0, im.height - 120, 320, im.height], fill=(0, 0, 0))   # the HUD bars
    cx, cy = centre_of_light(im)
    cx = (cx + im.width / 2) / 2   # lean toward the frame's own centre: the photo is aimed at the SCP
    c = min(CROP, im.height)
    x0 = int(max(0, min(im.width - c, cx - c / 2))); y0 = int(max(0, min(im.height - c, cy - c / 2)))
    im = im.crop((x0, y0, x0 + c, y0 + c)).resize((SIZE, SIZE), Image.LANCZOS)

    # grade: some colour out, a harder curve, a touch warm (CB's are muted, contrasty prints)
    im = ImageEnhance.Color(im).enhance(0.62)
    im = ImageEnhance.Contrast(im).enhance(1.25)
    im = ImageEnhance.Brightness(im).enhance(1.12)
    r, g, b = im.split()
    im = Image.merge("RGB", (r.point(lambda v: min(255, int(v * 1.04))), g, b.point(lambda v: int(v * 0.93))))

    # fade to black from the middle out, a little off-round
    mask = Image.new("L", (SIZE, SIZE), 0); mp = mask.load()
    ox, oy = rnd.uniform(-0.03, 0.03), rnd.uniform(-0.04, 0.02)
    for y in range(SIZE):
        for x in range(SIZE):
            u = (x / SIZE - 0.5 - ox) * 2; v = (y / SIZE - 0.5 - oy) * 2
            dd = math.sqrt(u * u * 1.0 + v * v * 1.1)
            t = min(1, max(0, (dd - 0.5) / 0.48))
            mp[x, y] = int(255 * (1 - t * t * (3 - 2 * t)))
    mask = mask.filter(ImageFilter.GaussianBlur(6))
    im = Image.composite(im, Image.new("RGB", im.size, (0, 0, 0)), mask)

    # scratches and dust, then grain
    over = Image.new("L", (SIZE, SIZE), 0); od = ImageDraw.Draw(over)
    for _ in range(rnd.randint(10, 18)):
        x = rnd.uniform(0, SIZE); y = rnd.uniform(0, SIZE); ang = rnd.uniform(-0.6, 0.6) + (math.pi / 2 if rnd.random() < 0.7 else 0)
        ln = rnd.uniform(20, 140)
        od.line([x, y, x + math.cos(ang) * ln, y + math.sin(ang) * ln], fill=rnd.randint(18, 50), width=1)
    for _ in range(rnd.randint(60, 120)):
        x = rnd.uniform(0, SIZE); y = rnd.uniform(0, SIZE); rr = rnd.uniform(0.4, 1.4)
        od.ellipse([x - rr, y - rr, x + rr, y + rr], fill=rnd.randint(40, 110))
    over = ImageChops.multiply(over, mask)
    im = ImageChops.add(im, Image.merge("RGB", (over, over, over)))
    noise = Image.effect_noise((SIZE, SIZE), 22).point(lambda v: v - 128 + 128)
    im = Image.blend(im, ImageChops.overlay(im, Image.merge("RGB", (noise, noise, noise))), 0.35)
    im = Image.composite(im, Image.new("RGB", im.size, (0, 0, 0)), mask.point(lambda v: min(255, v * 2)))
    im.save(os.path.join(OUT, f"{n}.jpg"), quality=88)
    return im


if __name__ == "__main__":
    src = sys.argv[1]
    os.makedirs(OUT, exist_ok=True)
    nums = sorted(f[3:6] for f in os.listdir(src) if f.startswith("raw") and f.endswith(".png"))
    only = set(sys.argv[2:])
    done = []
    for i, n in enumerate(nums):
        if only and n not in only: continue
        done.append((n, process(os.path.join(src, f"raw{n}.png"), n, int(n) * 7919)))
    # contact sheet for checking
    cols = 8; t = 160
    sheet = Image.new("RGB", (cols * t, ((len(done) + cols - 1) // cols) * (t + 14)), (0, 0, 0))
    sd = ImageDraw.Draw(sheet)
    for i, (n, im) in enumerate(done):
        x, y = (i % cols) * t, (i // cols) * (t + 14)
        sheet.paste(im.resize((t, t)), (x, y)); sd.text((x + 4, y + t), n, fill=(200, 200, 200))
    sheet.save(os.path.join(src, "sheet.png"))
    print("wrote", len(done), "images to", os.path.abspath(OUT))
