"""SCP-022's vault door plate (game/assets/annex/vault022.png): dark blast-door steel with rivet rows round
the edge and along two reinforcing bands, scuffs, and a hazard band along the bottom. Procedural.

Run with plain python (numpy + Pillow): python tools/annex_assets/scp022.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
S = 512
r = np.random.default_rng(22)
n = r.normal(0, 1, (S, S)).astype(np.float32)
brushed = np.asarray(Image.fromarray(((n - n.min()) / np.ptp(n) * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(0)).resize((S, S))).astype(np.float32) / 255
brushed = np.asarray(Image.fromarray((brushed * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur((0.4)))).astype(np.float32) / 255
streak = np.repeat(r.random((S, 1)).astype(np.float32), S, 1)
base = 0.25 + 0.06 * brushed + 0.05 * streak
img = Image.fromarray((np.stack([base * 0.95, base, base * 1.05], -1) * 255).clip(0, 255).astype(np.uint8))
d = ImageDraw.Draw(img)
# reinforcing bands
for y in (150, 330):
    d.rectangle([0, y, S, y + 34], fill=(52, 55, 58))
    d.line([0, y, S, y], fill=(90, 94, 98), width=2)
    d.line([0, y + 34, S, y + 34], fill=(25, 26, 28), width=2)
# rivets: edges and along the bands
def rivet(x, y):
    d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=(40, 42, 45))
    d.ellipse([x - 5, y - 6, x + 4, y + 3], fill=(105, 108, 112))
for x in range(20, S, 40):
    for y in (16, 167, 347):
        rivet(x, y)
for y in range(16, 450, 40):
    rivet(16, y); rivet(S - 16, y)
# hazard band
for k in range(-2, 20):
    x = k * 48
    d.polygon([(x, 512), (x + 24, 512), (x + 24 + 60, 450), (x + 60, 450)], fill=(200, 160, 30))
d.rectangle([0, 450, S, 452], fill=(20, 20, 20))
a = np.asarray(img).astype(np.float32)
# scuffs and grime
g = r.random((S // 16, S // 16)).astype(np.float32)
g = np.asarray(Image.fromarray((g * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC)).astype(np.float32)[..., None] / 255
a = a * (0.8 + 0.3 * g)
Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, "vault022.png"))
print("wrote vault022.png")


# ---------------------------------------------------------------- SCP-022-1: decayed corpse skins
# (user 2026-12-11: "the models for scp-022 look more decomposed and decayed") from CB's classd1.jpg:
# grey-green waxy skin (the skin is found by its colour), purple-black lividity and rot blotches,
# sunken dark eyes on the face, the jumpsuit stained brown at the hems and collar, morgue grime over all.
def corpses():
    from PIL import ImageFilter
    src = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "npcs", "classd1.jpg")
    out = os.path.join(ROOT, "game", "assets", "annex", "npc")
    base = np.asarray(Image.open(src).convert("RGB")).astype(np.float32)
    h, w, _ = base.shape
    r_, g_, b_ = base[..., 0], base[..., 1], base[..., 2]
    skin = ((r_ > g_ * 1.08) & (g_ > b_ * 1.02) & (g_ < b_ * 1.7) & (r_ - g_ < 75) & (r_ > 70) & (r_ - b_ > 25)).astype(np.float32)   # not the orange jumpsuit
    skin = np.asarray(Image.fromarray((skin * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2))).astype(np.float32) / 255

    def noise(scale, seed):
        rr = np.random.default_rng(seed)
        small = rr.random((max(2, h // scale), max(2, w // scale)))
        return np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)).astype(np.float32) / 255

    for v in range(3):
        a = base.copy()
        lum = a.mean(-1, keepdims=True)
        # the skin: drained to a waxy grey-green, mottled
        dead = lum * np.array([0.78, 0.86, 0.70]) + np.array([8, 14, 4])
        mott = noise(24, 10 + v)[..., None]
        dead = dead * (0.8 + 0.35 * mott)
        a = a * (1 - skin[..., None]) + dead * skin[..., None]
        # lividity / rot: purple-black blotches, denser on the skin
        rot = np.clip((noise(40, 20 + v) - 0.55) * 4, 0, 1) * (0.35 + 0.65 * skin)
        rot2 = np.clip((noise(10, 30 + v) - 0.62) * 5, 0, 1) * skin
        blot = np.array([58, 34, 48], np.float32)
        a = a * (1 - rot[..., None] * 0.8) + blot * rot[..., None] * 0.8
        a = a * (1 - rot2[..., None] * 0.7) + np.array([40, 46, 22], np.float32) * rot2[..., None] * 0.7
        # the jumpsuit: dulled and stained with brown seepage, grime everywhere
        cloth = 1 - skin
        stain = np.clip((noise(30, 40 + v) - 0.45) * 2.5, 0, 1) * cloth
        a = a * (1 - stain[..., None] * 0.55) + np.array([70, 48, 26], np.float32) * stain[..., None] * 0.55
        a = a * (0.8 + 0.2 * noise(6, 50 + v)[..., None])
        a = a * 0.85
        Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(out, f"corpse022_{v}.jpg"), quality=92)
    print("wrote corpse022_0..2.jpg")


if __name__ == "__main__":
    corpses()
