"""Pictures for SCP-195: the label on the bottles and an old salesman's poster. Everything drawn here; the firm is made up.
Run: python tools/annex_assets/pics195.py"""
import os, math, numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
O = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets", "annex"); F = lambda n, s: ImageFont.truetype(n, s); g = np.random.default_rng(195)
def paper(w, h, c, seed):
    r = np.random.default_rng(seed); t = np.zeros((h, w))
    for k in range(5): m = 5 * 2 ** k; t += np.asarray(Image.fromarray((r.random((m, m)) * 255).astype("uint8")).resize((w, h), Image.BICUBIC), float) / 255 / 2 ** k
    t = (t - t.min()) / (t.max() - t.min()); return np.array(c)[None, None] * (.72 + .34 * t[..., None])
def age(im, seed, c):
    a = np.asarray(im, float) / 255; p = paper(im.width, im.height, c, seed); r = np.random.default_rng(seed); wear = np.asarray(Image.fromarray((r.random((im.height // 4, im.width // 4)) * 255).astype("uint8")).resize(im.size, Image.BICUBIC).filter(ImageFilter.GaussianBlur(1)), float) / 255; a = a + (1 - a) * np.clip((wear - .56) * 5, 0, .55)[..., None]; e = np.minimum.reduce([np.mgrid[0:im.height, 0:im.width][1], np.mgrid[0:im.height, 0:im.width][1][:, ::-1], np.mgrid[0:im.height, 0:im.width][0], np.mgrid[0:im.height, 0:im.width][0][::-1]]).astype(float); return Image.fromarray((a * p * (.6 + .4 * np.clip(e / 60, 0, 1))[..., None]).clip(0, 255).astype("uint8"))
def mid(D, w, y, t, f, c): D.text((w / 2, y), t, font=f, fill=c, anchor="mm")
W, H = 640, 420; im = Image.new("RGB", (W, H), "white"); D = ImageDraw.Draw(im); k = (40, 24, 16); r = (120, 24, 18)
D.rectangle([14, 14, W-15, H-15], outline=k, width=5); D.rectangle([26, 26, W-27, H-27], outline=k, width=2); mid(D, W, 84, "MEDICINAL", F("georgiab.ttf", 74), r); mid(D, W, 160, "WHISKEY", F("georgiab.ttf", 84), k); D.line([70, 214, W-70, 214], fill=k, width=3); mid(D, W, 246, "Restores the BLOOD, the EYE & the ARM", F("georgiai.ttf", 28), k); mid(D, W, 292, "Two spoonfuls. No more.", F("georgiab.ttf", 30), r); mid(D, W, 340, "PREPARED FOR THE TRADE ONLY", F("georgia.ttf", 24), k); mid(D, W, 374, "bottled at the old warehouse", F("georgiai.ttf", 20), k); age(im, 1, (226, 204, 158)).save(os.path.join(O, "label195.jpg"), quality=90)
W, H = 1050, 1500; im = Image.new("RGB", (W, H), "white"); D = ImageDraw.Draw(im); D.rectangle([24, 24, W-25, H-25], outline=k, width=9); D.rectangle([44, 44, W-45, H-45], outline=r, width=3)
mid(D, W, 128, "ARE YOU TIRED?", F("georgiab.ttf", 96), k); mid(D, W, 226, "Do you wake as weary as you lay down?", F("georgiai.ttf", 42), k)
# rays, a bottle, two men in hats, seen from behind the light
cx, cy = 525, 700
for i in range(36):
    a = i * math.tau / 36; D.polygon([(cx + 150 * math.cos(a), cy + 190 * math.sin(a)), (cx + 420 * math.cos(a - .035), cy + 420 * math.sin(a - .035)), (cx + 420 * math.cos(a + .035), cy + 420 * math.sin(a + .035))], fill=(214, 150, 96))
D.rounded_rectangle([cx - 78, cy - 70, cx + 78, cy + 270], 22, fill=(70, 36, 18)); D.polygon([(cx - 78, cy - 50), (cx - 28, cy - 150), (cx + 28, cy - 150), (cx + 78, cy - 50)], fill=(70, 36, 18)); D.rectangle([cx - 28, cy - 226, cx + 28, cy - 146], fill=(70, 36, 18)); D.rectangle([cx - 34, cy - 236, cx + 34, cy - 196], fill=r); D.rectangle([cx - 78, cy + 10, cx + 78, cy + 190], fill=(232, 214, 172)); mid(D, 2 * cx, cy + 64, "MEDICINAL", F("georgiab.ttf", 24), r); mid(D, 2 * cx, cy + 104, "WHISKEY", F("georgiab.ttf", 29), k); D.line([cx - 60, cy + 134, cx + 60, cy + 134], fill=k, width=2); mid(D, 2 * cx, cy + 158, "two spoonfuls", F("georgiai.ttf", 17), k)
def man(x, h, stoop, hat):
    y = 1090; s = h / 520; D.polygon([(x - 92 * s, y), (x - 104 * s, y - 250 * s), (x - 60 * s + stoop, y - 345 * s), (x + 60 * s + stoop, y - 345 * s), (x + 104 * s, y - 250 * s), (x + 92 * s, y)], fill=k); D.ellipse([x - 44 * s + stoop * 1.7, y - 470 * s, x + 44 * s + stoop * 1.7, y - 352 * s], fill=(94, 60, 38)); D.rectangle([x - 84 * s + stoop * 1.7, y - 452 * s, x + 84 * s + stoop * 1.7, y - 438 * s], fill=k); D.rounded_rectangle([x - 48 * s + stoop * 1.7, y - 526 * s, x + 48 * s + stoop * 1.7, y - 440 * s], 12, fill=k); D.rectangle([x - 48 * s + stoop * 1.7, y - 464 * s, x + 48 * s + stoop * 1.7, y - 452 * s], fill=hat)
    for q in (-1, 1): D.ellipse([x + q * 16 * s - 6 + stoop * 1.7, y - 424 * s, x + q * 16 * s + 6 + stoop * 1.7, y - 412 * s], fill=(255, 238, 170))
man(205, 560, 0, r); man(850, 500, 26, (180, 150, 90))
mid(D, W, 1156, "SEE BETTER IN THE DARK. HEAR THROUGH A DOOR.", F("georgiab.ttf", 35), k); mid(D, W, 1210, "Run like a boy of twenty.", F("georgiai.ttf", 44), k); D.line([140, 1256, W-140, 1256], fill=k, width=3); mid(D, W, 1304, "OUR TWO GENTLEMEN WILL CALL", F("georgiab.ttf", 50), r); mid(D, W, 1364, "after sundown", F("georgiai.ttf", 40), k); mid(D, W, 1424, "Do not send the children to the door.", F("georgia.ttf", 28), k)
age(im, 2, (222, 196, 146)).save(os.path.join(O, "poster195.jpg"), quality=88)
