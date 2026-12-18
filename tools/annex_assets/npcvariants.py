"""Variety for the facility's people (user request 2026-12-09: race, gender, faces; guard units from MTF lore).

CB ships one Black face (classd2), one woman (clerk.b3d / clerk_d1.jpg) and a single guard uniform.
This builds texture variants for CB's own models from CB's own textures:

  men   (classd.b3d layout): an outfit (Class-D orange, scientist with tie, scientist plain) with a
        head, arms and hands from any of six CB faces, the skin tone moved per channel (the face's
        own shading, lips and stubble kept) and the hair recoloured
  women (clerk.b3d layout):  clerk_d1 with the skin tone and hair colour moved; as a researcher
        (white blouse, black skirt) or as Class-D (orange blouse and skirt)
  guards (guard.b3d layout): the shirt and vest tinted for the site security force and for the
        Mobile Task Force units garrisoned at Site-19 in the wiki: Nu-7 "Hammer Down" (olive),
        Epsilon-11 "Nine-Tailed Fox" (navy), Alpha-1 "Red Right Hand" (black, red brassard),
        Beta-7 "Maz Hatters" (hazmat yellow), Tau-5 "Samsara" (grey-white)

Run with plain python (numpy + Pillow): python tools/annex_assets/npcvariants.py
Writes game/assets/annex/npc/{m_d,m_s,f_d,f_s}_NN.jpg and g_<unit>.jpg, and index.txt
(one line per file: name kind tone).
"""
import os
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
NPCS = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "npcs")
OUT = os.path.join(ROOT, "game", "assets", "annex", "npc")

# mean skin colours to move a face to (0..1 RGB), lightest to darkest
TONES = {
    "fair": (0.86, 0.66, 0.56),
    "olive": (0.76, 0.56, 0.40),
    "tan": (0.64, 0.44, 0.30),
    "brown": (0.48, 0.31, 0.21),
    "dark": (0.33, 0.21, 0.15),
}
HAIR = {
    "black": (0.06, 0.05, 0.05),
    "darkbrown": (0.16, 0.10, 0.07),
    "brown": (0.30, 0.19, 0.11),
    "auburn": (0.42, 0.18, 0.08),
    "blond": (0.62, 0.50, 0.30),
    "grey": (0.45, 0.44, 0.43),
}


def load(name):
    return np.asarray(Image.open(os.path.join(NPCS, name)).convert("RGB")).astype(np.float32) / 255.0


def stats(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx, mn = a.max(-1), a.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    return r, g, b, lum, sat


def soft(mask, radius=1.2):
    m = Image.fromarray((mask.astype(np.float32) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius))
    return (np.asarray(m).astype(np.float32) / 255.0)[..., None]


def move(a, mask, target, clamp=(0.25, 3.0)):
    """Per-channel gain taking the masked pixels' mean colour to target: shading and detail stay."""
    if mask.sum() < 50:
        return a
    mean = a[mask].mean(0)
    gain = np.clip(np.array(target) / np.maximum(mean, 1e-3), *clamp)
    moved = np.clip(a * gain, 0, 1)
    w = soft(mask)
    return a * (1 - w) + moved * w


def recolour(a, region, skin_ref_mask, hair_ref_mask, tone, hair, hair_clamp=(0.2, 2.2)):
    """Inside region, every pixel is part skin, part hair by how close its colour is to the head's
    own skin and hair colours (no hard edge to leave patches); each part gets its own gain."""
    out = a.copy()
    sref = np.median(a[skin_ref_mask], 0)
    href = np.median(a[hair_ref_mask], 0) if hair_ref_mask.sum() > 50 else sref * 0.3
    ds = np.linalg.norm(a - sref, axis=-1)
    dh = np.linalg.norm(a - href, axis=-1)
    wh = np.clip(ds / np.maximum(ds + dh, 1e-4), 0, 1)
    wh = np.clip((wh - 0.35) / 0.3, 0, 1)[..., None]          # mostly skin until clearly hair-coloured
    gs = np.clip(np.array(TONES[tone]) / np.maximum(sref, 1e-3), 0.25, 3.0) if tone else np.ones(3)
    # no hair colour given: the hair (and the shadows round the eyes) follow the skin's change
    gh = np.clip(np.array(HAIR[hair]) / np.maximum(href, 1e-3), *hair_clamp) if hair else gs
    # a dark-skinned face's hair goes no lighter than black-brown
    gain = gs * (1 - wh) + gh * wh
    moved = np.clip(a * gain, 0, 1)
    w = soft(region, 1.0)
    return out * (1 - w) + moved * w


# ---------------------------------------------------------------- men (classd.b3d)
H, W = 1024, 1024
ys, xs = np.mgrid[0:H, 0:W]
# the head, neck and arm unwraps, the hands, the skin in the shirt's collar opening (not the shoe sole)
BODY = ((((xs >= 290) & (ys >= 715)) | ((xs >= 405) & (ys >= 440))) & ~((xs < 520) & (ys >= 905)))   # not the shirt's back/sleeve (x < 405 above y 715) | ((xs < 270) & (ys >= 912))


def male(outfit, head, tone, hair):
    o = load(outfit)
    h = load(head)
    a = o.copy()
    a[BODY] = h[BODY]
    r, g, b, lum, sat = stats(a)
    bg = (sat < 0.06) & (np.abs(lum - 0.24) < 0.06)          # the atlas's grey backdrop
    region = BODY & ~bg
    skin_ref = region & (sat > 0.2) & (lum > 0.45) & (r > g) & (g > b)
    hair_ref = region & (lum < 0.22) & (lum > 0.03) & (ys > 440) & (ys < 900) & (xs > 290)
    if not tone and not hair:
        return a
    return recolour(a, region, skin_ref, hair_ref, tone, hair)


# ---------------------------------------------------------------- women (clerk.b3d)
def female(tone, hair, classd):
    a = load("clerk_d1.jpg")
    r, g, b, lum, sat = stats(a)
    warm = (r > g) & (g > b * 0.8) & (r - b > 0.06) & (lum > 0.08)
    shirt = (sat < 0.12) & (lum > 0.45) & (ys < 360)
    skirt = (lum < 0.38) & (sat < 0.35) & (((xs > 330) & (xs < 600) & (ys > 290) & (ys < 590)) | ((xs > 780) & (ys > 290) & (ys < 590)) | ((xs < 260) & (ys > 560) & (ys < 720)))
    head = (xs > 270) & (ys > 360) & (ys < 880)               # the hair and face unwrap
    region = warm & ~shirt
    skin_ref = region & (sat > 0.2) & (sat < 0.5) & (lum > 0.55)
    hair_ref = head & warm & (sat > 0.6) & (lum > 0.15) & (lum < 0.6)
    if tone or hair:
        # hands, legs, ear: skin only (their shadows are not hair)
        a = np.where((head)[..., None], recolour(a, region & head, skin_ref, hair_ref, tone, hair, (0.15, 2.0)),
                     recolour(a, region & ~head, skin_ref, skin_ref, tone, None) if tone else a)
    if classd:
        _, _, _, lum2, _ = stats(a)
        orange = np.array([0.88, 0.52, 0.16])
        w = soft(shirt, 2)
        a = a * (1 - w) + np.clip(orange * (lum2[..., None] / 0.85), 0, 1) * w
        w = soft(skirt, 2)
        fold = np.asarray(Image.fromarray((lum2 * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(np.float32)[..., None] / 255.0
        a = a * (1 - w) + np.clip(orange * (0.62 + fold * 1.4), 0, 1) * w
    return a


# ---------------------------------------------------------------- guards (guard.b3d)
UNITS = {
    # name: (shirt colour, vest/trousers tint, brassard colour or None)
    "nu7": ((0.42, 0.45, 0.30), (0.20, 0.22, 0.14), None),
    "e11": ((0.30, 0.36, 0.50), (0.12, 0.14, 0.22), None),
    "a1": ((0.24, 0.12, 0.12), (0.07, 0.05, 0.05), None),   # black, a red cast
    "b7": ((0.86, 0.74, 0.22), (0.30, 0.27, 0.10), None),
    "t5": ((0.80, 0.80, 0.80), (0.42, 0.43, 0.45), None),
}


def guard(unit):
    a = load("guard_diffuse.jpg")
    r, g, b, lum, sat = stats(a)
    shirt_c, dark_c, band = UNITS[unit]
    light = (lum > 0.5) & (sat < 0.12)                 # the uniform shirt and trousers
    dark = (lum < 0.4) & (lum > 0.02) & (sat < 0.25) & ~light   # vest, pouches, boots
    w = soft(light, 2)
    a = a * (1 - w) + np.clip(np.array(shirt_c) * (lum[..., None] / 0.9), 0, 1) * w
    w = soft(dark, 1.5) * 0.85
    a = a * (1 - w) + np.clip(np.array(dark_c) * (0.6 + lum[..., None] * 3.0), 0, 1) * w
    if band:
        # a brassard round the upper sleeve (the sleeve unwrap's top, left block)
        img = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
        d = ImageDraw.Draw(img)
        d.rectangle([40, 250, 380, 300], fill=tuple(int(c * 255) for c in band))
        a = np.asarray(img).astype(np.float32) / 255.0
    return a


def save(a, name):
    Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, name), quality=90)


def main():
    os.makedirs(OUT, exist_ok=True)
    rng = np.random.default_rng(19)
    index = []
    heads = ["classd1.jpg", "classd2.jpg", "classd3.jpg", "scientist.jpg", "scientist2.jpg", "janitor.jpg"]
    old = {"scientist2.jpg"}
    for kind, outfits in (("m_d", ["classd1.jpg"]), ("m_s", ["scientist.jpg", "scientist2.jpg"])):
        n = 0
        for head in heads:
            tones = [None] if head == "classd2.jpg" else [None, "olive", "tan", "brown", "dark"]
            for tone in tones:
                if head in ("classd2.jpg", "classd1.jpg"):   # braids; a shaved head
                    hair = None
                elif tone in ("brown", "dark") or head != "janitor.jpg":   # beards: the eyes would go dark with the hair
                    hair = None
                else:
                    hair = rng.choice(["black", None]) if tone else rng.choice(["black", "darkbrown", None])
                outfit = outfits[n % len(outfits)]
                name = f"{kind}_{n:02d}.jpg"
                save(male(outfit, head, tone, hair), name)
                index.append(f"{name} {kind} {tone or 'orig'} {head} {hair or 'orig'}")
                n += 1
    for kind, classd in (("f_s", False), ("f_d", True)):
        n = 0
        for tone in [None, "olive", "tan", "brown", "dark"]:
            hairs = ["black", "darkbrown"] if tone in ("brown", "dark") else [None, "brown", "darkbrown"] if tone is None else ["black", "brown"]
            for hair in hairs:
                name = f"{kind}_{n:02d}.jpg"
                save(female(tone, hair, classd), name)
                index.append(f"{name} {kind} {tone or 'orig'} clerk {hair or 'orig'}")
                n += 1
    for unit in UNITS:
        save(guard(unit), f"g_{unit}.jpg")
        index.append(f"g_{unit}.jpg guard {unit}")
    with open(os.path.join(OUT, "index.txt"), "w") as f:
        f.write("\n".join(index) + "\n")
    print(f"{len(index)} textures -> {OUT}")


if __name__ == "__main__":
    main()
