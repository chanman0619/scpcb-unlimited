"""SCP-114's clothes and face (game/assets/annex/npc/w114.jpg): CB's clerk texture as a plain long tunic and trousers
in dusty green-grey, sleeves to the wrist, an olive complexion, black hair, a few grey strands and the lines of a woman
of about forty. (The headscarf is a model.) Run: python tools/annex_assets/skin114.py"""
import os
import numpy as np
from PIL import Image, ImageFilter
import npcvariants as v
a = v.female("olive", "black", False)
H, W = a.shape[:2]; ys, xs = np.mgrid[0:H, 0:W]
raw = v.load("clerk_d1.jpg"); lum = raw.mean(-1)
rng = np.random.default_rng(114)
weave = 1 + 0.035 * rng.standard_normal((H, W)) + 0.03 * np.sin(ys * 2.1) * np.sin(xs * 2.1)
fold = np.asarray(Image.fromarray((255 * np.clip(0.5 + 0.12 * np.sin(xs / 17 + 1.4 * np.sin(ys / 90)) + 0.08 * np.sin(xs / 7.3), 0, 1)).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3))) / 255.0
def cloth(mask, col, shade):
    global a
    w = v.soft(mask, 1.5); a = a * (1 - w) + np.clip(np.array(col) * (shade * weave)[..., None], 0, 1) * w
top = (ys < 380) & ~((xs > 470) & (xs < 548) & (ys < 135))
logo = (xs > 180) & (xs < 240) & (ys > 190) & (ys < 240)
sh = np.asarray(Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1))) / 255.0; sh = np.where(logo, 0.86, sh)
cloth(top & ((lum > 0.12) | logo), (0.40, 0.45, 0.42), 0.35 + 0.65 * np.clip(sh / 0.85, 0, 1.1))
skirt = ((xs > 325) & (xs < 605) & (ys > 288) & (ys < 592)) | ((xs > 775) & (ys > 288) & (ys < 592))
cloth(skirt, (0.37, 0.42, 0.39), 0.62 + 0.55 * fold)
legs = (xs < 262) & (ys > 555)
cloth(legs, (0.27, 0.28, 0.29), 0.6 + 0.6 * fold)
arm = (xs > 725) & (ys > 885)
cloth(arm & (lum > 0.1), (0.40, 0.45, 0.42), 0.55 + 0.55 * np.clip(lum / 0.7, 0, 1))
# age: soft lines at mouth, eyes and brow, a little grey
face = np.zeros((H, W), np.float32)
from PIL import ImageDraw
im = Image.new("L", (W, H), 0); d = ImageDraw.Draw(im)
for s in (-1, 1):
    c = 645; d.line([(c + s * 22, 748), (c + s * 36, 772), (c + s * 38, 792)], fill=150, width=3); d.line([(c + s * 20, 716), (c + s * 34, 724), (c + s * 48, 718)], fill=110, width=3)
    for k in range(3): d.line([(c + s * 58, 698 + k * 5), (c + s * 70, 692 + k * 9)], fill=110, width=2)
for k in range(2): d.line([(c - 40, 655 + k * 13), (c, 651 + k * 13), (c + 40, 655 + k * 13)], fill=60, width=2)
f = np.asarray(im.filter(ImageFilter.GaussianBlur(2.2))) / 255.0
a = a * (1 - 0.45 * f[..., None])
hair = (ys > 380) & (ys < 760) & (a.mean(-1) < 0.2) & (xs > 290)
g = np.asarray(Image.fromarray((255 * rng.random((1, W)).repeat(H, 0)).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1))) / 255.0
w = v.soft(hair, 2) * (0.22 * np.clip((g - 0.6) * 4, 0, 1))[..., None]; a = a * (1 - w) + 0.45 * w
Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(os.path.join(v.OUT, "w114.jpg"), quality=92)
