"""SCP-073 "Cain" skin for CB's classd.b3d (game/assets/annex/npc/scp073.jpg), from the article (user 2026-12-15: "model
SCP-073 exactly according to lore"): a heavily tanned man of Middle-Eastern appearance in his early thirties, black hair,
blue eyes; his arms (and legs, spine and shoulder blades, hidden under the clothes) are artificial, of beryllium bronze;
a symbol of apparently Sumerian origin is engraved into his forehead. The article gives no clothing: a plain grey
facility shirt and dark slacks, so the bronze forearms and hands show below the short sleeves.

Base: CB's janitor face (young, dark-haired, clean-shaven) and the scientist2 outfit layout.
Run: python tools/annex_assets/cain073.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
NPCS = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "npcs")
OUT = os.path.join(ROOT, "game", "assets", "annex", "npc", "scp073.jpg")
H = W = 1024
ys, xs = np.mgrid[0:H, 0:W]


def load(n):
    return np.asarray(Image.open(os.path.join(NPCS, n)).convert("RGB").resize((W, H), Image.LANCZOS)).astype(np.float32) / 255.0


def soft(mask, r=2.0):
    im = Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
    return (np.asarray(im).astype(np.float32) / 255.0)[..., None]


def lum(a):
    return a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11


outfit = load("scientist2.jpg")
face = load("janitor.jpg")
a = outfit.copy()
L0 = lum(outfit)
# ---- regions of the classd.b3d atlas
head = (xs >= 290) & (ys >= 700) & ~((xs < 520) & (ys >= 905))
neck = (xs >= 555) & (xs <= 760) & (ys >= 470) & (ys < 700)
arms = ((xs >= 340) & (xs < 555) & (ys >= 470) & (ys < 700)) | ((xs > 760) & (ys >= 445) & (ys < 700))
hands = (xs < 270) & (ys >= 912)
shirt = (xs < 410) & (ys < 720) & (L0 > 0.3)
trousers = (xs >= 380) & (ys < 445) & (L0 > 0.09)
bg = (np.abs(L0 - 0.24) < 0.06) & (np.abs(outfit[..., 0] - outfit[..., 2]) < 0.04)

# ---- the head from the janitor's face, heavily tanned, the hair black: one smooth blend per pixel (skin <-> hair by
# how dark and how un-pink it is against the face's own skin), so there are no blotches
a[head | neck] = face[head | neck]
r, g, b = a[..., 0], a[..., 1], a[..., 2]
La = lum(a)
region = (head | neck) & ~bg
skin_ref = region & (r - b > 0.12) & (La > 0.4)
Ls = La[skin_ref].mean()
ref = a[skin_ref].mean(axis=0)
pink = np.clip((r - b - 0.04) / 0.12, 0, 1)
dark = np.clip((0.85 - La / Ls) / 0.35, 0, 1)
# the face itself (and the ears) keep their shadows as skin; everywhere else on the head dark = hair
faceoval = (((xs - 660) / 82.0) ** 2 + ((ys - 815) / 100.0) ** 2 < 1) & (ys > 722)
ears = (((xs - 487) / 30.0) ** 2 + ((ys - 815) / 45.0) ** 2 < 1) | (((xs - 833) / 30.0) ** 2 + ((ys - 815) / 45.0) ** 2 < 1)
hairness = np.where(faceoval | ears | ((ys >= 848) & head), dark * (1.15 - pink) * 0.3, np.clip(dark * 1.6 + 0.15, 0, 1))
hairness = np.where(region & ~faceoval & ~ears & ((ys < 848) | neck), np.maximum(hairness, np.clip((0.95 - La / Ls) / 0.3, 0, 1)), hairness)
hairness = np.asarray(Image.fromarray((hairness * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32) / 255.0
tan = np.array([0.60, 0.41, 0.27])
skin_col = np.clip(tan * (La / Ls)[..., None] ** 0.9, 0, 1)
hair_col = np.clip(np.array([0.05, 0.042, 0.04]) * (0.6 + (La / Ls)[..., None] * 1.6), 0, 1)
col = skin_col * (1 - hairness[..., None]) + hair_col * hairness[..., None]
w = soft(region, 1.0)
a = a * (1 - w) + col * w

# ---- blue eyes: the irises (the darker spots inside the eye whites of the face, around y 786)
eyes = (ys > 778) & (ys < 798) & (((xs > 606) & (xs < 630)) | ((xs > 684) & (xs < 706)))
iris = eyes & (lum(face) < 0.42)
w = soft(iris, 0.8) * 0.85
a = a * (1 - w) + np.clip(np.array([0.25, 0.45, 0.75]) * (0.5 + lum(face)[..., None] * 1.2), 0, 1) * w

# ---- beryllium bronze for the forearms and hands: golden-copper, the shading kept, a polished sheen
bronze = np.array([0.78, 0.55, 0.30])
metal = (arms | hands) & ~bg & (lum(outfit) > 0.15)
Lm = lum(outfit)
sheen = np.clip((Lm - 0.55) * 2.5, 0, 1)[..., None]
col = np.clip(bronze * (0.35 + Lm[..., None] * 0.95) + sheen * np.array([0.35, 0.3, 0.2]), 0, 1)
# fine machined banding along the limbs
band = (0.94 + 0.06 * np.sin(ys / 3.1))[..., None]
w = soft(metal, 1.5)
a = a * (1 - w) + col * band * w

# ---- plain grey facility shirt (no logo) and dark slacks
w = soft(shirt, 1.5)
grey = np.clip(np.array([0.50, 0.52, 0.55]) * (0.45 + L0[..., None] * 0.7), 0, 1)
a = a * (1 - w) + grey * w
img = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
d = ImageDraw.Draw(img)
a = np.asarray(img).astype(np.float32) / 255.0
a[95:158, 125:188] = a[95:158, 215:278]   # the SCP badge covered with plain shirt from beside it
w = soft(trousers, 1.5)
a = a * (1 - w) + np.clip(np.array([0.16, 0.16, 0.18]) * (0.4 + L0[..., None] * 0.9), 0, 1) * w

# ---- the engraved symbol on the forehead: cuneiform-like wedges cut into the skin (dark cut, light lower lip)
img = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
cut = Image.new("L", (W, H), 0)
cd = ImageDraw.Draw(cut)
cx, cy = 660, 748
def wedge(x0, y0, x1, y1, head=5):
    # a stylus wedge: a triangular head at (x0, y0) and a tail to (x1, y1)
    dx, dy = x1 - x0, y1 - y0
    n = max(1e-3, (dx * dx + dy * dy) ** 0.5)
    px, py = -dy / n * head, dx / n * head
    cd.polygon([(x0 + px, y0 + py), (x0 - px, y0 - py), (x1, y1)], fill=255)
wedge(cx - 22, cy - 8, cx + 22, cy - 8)        # the horizontal
wedge(cx - 12, cy - 14, cx - 12, cy + 12)      # two verticals
wedge(cx + 8, cy - 14, cx + 8, cy + 12)
wedge(cx + 24, cy + 2, cx + 14, cy + 10, 4)    # a Winkelhaken
wedge(cx - 26, cy + 4, cx - 18, cy + 12, 4)
m = np.asarray(cut.filter(ImageFilter.GaussianBlur(0.8))).astype(np.float32)[..., None] / 255.0
lip = np.asarray(cut.transform(cut.size, Image.AFFINE, (1, 0, 0, 0, 1, -2)).filter(ImageFilter.GaussianBlur(1))).astype(np.float32)[..., None] / 255.0
a = np.asarray(img).astype(np.float32) / 255.0
a = a * (1 - lip * 0.25) + np.array([0.85, 0.66, 0.52]) * lip * 0.25    # the raised, paler edge
a = a * (1 - m * 0.75) + np.array([0.22, 0.10, 0.08]) * m * 0.75       # the cut itself

os.makedirs(os.path.dirname(OUT), exist_ok=True)
Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(OUT, quality=92)
print("wrote", OUT)
