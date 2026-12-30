"""SCP-187's clothes (game/assets/annex/npc/w187.jpg): CB's clerk texture as a soft cardigan, a long skirt and warm tights. Her blindfold is a model.
Run: python tools/annex_assets/skin187.py"""
import os
import numpy as np
from PIL import Image, ImageFilter
import npcvariants as v
a = v.female("fair", "brown", False); H, W = a.shape[:2]; ys, xs = np.mgrid[0:H, 0:W]; lum = v.load("clerk_d1.jpg").mean(-1); rng = np.random.default_rng(187)
knit = 1 + .10 * np.sin(xs * 1.25) * np.sin(ys * .9) + .03 * rng.standard_normal((H, W)); fold = np.asarray(Image.fromarray((255 * np.clip(.5 + .14 * np.sin(xs / 15 + 1.2 * np.sin(ys / 80)) + .07 * np.sin(xs / 6.1), 0, 1)).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3))) / 255.0
def cloth(m, col, sh):
    global a
    w = v.soft(m, 1.5); a = a * (1 - w) + np.clip(np.array(col) * (sh * knit)[..., None], 0, 1) * w
top = (ys < 380) & ~((xs > 470) & (xs < 548) & (ys < 135)); logo = (xs > 180) & (xs < 240) & (ys > 190) & (ys < 240); sh = np.where(logo, .86, np.asarray(Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1))) / 255.0)
cloth(top & ((lum > .12) | logo), (.66, .52, .48), .4 + .6 * np.clip(sh / .85, 0, 1.1)); cloth(((xs > 325) & (xs < 605) & (ys > 288) & (ys < 592)) | ((xs > 775) & (ys > 288) & (ys < 592)), (.33, .36, .42), .62 + .55 * fold); cloth((xs < 262) & (ys > 555), (.42, .38, .36), .7 + .4 * fold); cloth((xs > 725) & (ys > 885) & (lum > .1), (.66, .52, .48), .55 + .55 * np.clip(lum / .7, 0, 1))
Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(os.path.join(v.OUT, "w187.jpg"), quality=92)
