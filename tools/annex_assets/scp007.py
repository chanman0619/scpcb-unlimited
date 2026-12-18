"""SCP-007's clothes (game/assets/annex/npc/civ007.jpg): CB's Class-D texture with the orange jumpsuit recoloured
to an ordinary pale blue shirt (the top, x < 420 px) and dark trousers (the rest); the skin untouched.
Run: python tools/annex_assets/scp007.py
"""
import os
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
src = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "npcs", "classd1.jpg")
a = np.asarray(Image.open(src).convert("RGB")).astype(np.float32)
h, w, _ = a.shape
r_, g_, b_ = a[..., 0], a[..., 1], a[..., 2]
orange = ((r_ > g_ * 1.25) & (g_ > b_ * 1.3) & (r_ - b_ > 60)).astype(np.float32)
orange = np.asarray(Image.fromarray((orange * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)[..., None] / 255
lum = a.mean(-1, keepdims=True) / 255
xs = np.arange(w)[None, :, None] * 1024 / w; ys = np.arange(h)[:, None, None] * 1024 / h
shirt = ((xs < 420) & (ys < 720)).astype(np.float32)
blue = np.clip(lum * 2.4, 0, 1.25) * np.array([165, 186, 208])
navy = np.clip(lum * 1.4, 0, 1.2) * np.array([40, 44, 58])
cloth = blue * shirt + navy * (1 - shirt)
out = a * (1 - orange) + cloth * orange
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(os.path.join(ROOT, "game", "assets", "annex", "npc", "civ007.jpg"), quality=92)
print("wrote civ007.jpg")
