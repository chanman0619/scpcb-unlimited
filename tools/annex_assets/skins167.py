"""Skins for the 167-177 batch (CB's classd.b3d / clerk.b3d layouts), from CB's own textures:
  gear172.jpg       SCP-172: black hair and a moustache, white shirt front under a buttoned dark waistcoat, black sleeves to the wrist, a
                    brass key on a long chain, grey check trousers (1860s dress)
  suit176_0,1,3,4   the four men in white of SCP-176; suit176_f the woman: clean suits, no emblem, no tie
Run with plain python (numpy + Pillow): python tools/annex_assets/skins167.py  -> game/assets/annex/npc/
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import npcvariants as nv

OUT = nv.OUT


def save(a, name):
    Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, name), quality=93)
    print(name)


def box(shape, x0, y0, x1, y1):
    h, w = shape[:2]
    m = np.zeros((h, w), bool)
    m[int(y0 / 512 * h):int(y1 / 512 * h), int(x0 / 512 * w):int(x1 / 512 * w)] = True
    return m


def gear():
    a = nv.load("scientist.jpg"); h, w, _ = a.shape; k = w / 512
    r, g, b, lum, sat = nv.stats(a)
    cloth = (sat < 0.22) & (lum > 0.13)
    front, back, legs = box(a.shape, 0, 0, 200, 178), box(a.shape, 0, 180, 200, 358), box(a.shape, 195, 0, 512, 222)
    # tie and emblem out of the shirt: cloth again, its folds from round about
    flat = np.asarray(Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(21))).astype(np.float32) / 255
    tie = box(a.shape, 86, 12, 122, 172); logo = box(a.shape, 62, 46, 94, 80)
    lum2 = lum.copy(); lum2[logo] = np.maximum(flat, 0.62)[logo]; lum2[tie] = 0.74
    out = a.copy(); wool = np.array([0.105, 0.095, 0.1]); yy, xx = np.mgrid[0:h, 0:w]
    f = (front | back) & ((lum2 > 0.16) | tie | logo) & ((sat < 0.3) | tie | logo)
    out[f] = (wool * (lum2 / 0.62)[..., None])[f]
    # shirt front, collar, cravat
    im = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)); d = ImageDraw.Draw(im); s = lambda *p: [(x * k, y * k) for x, y in p]
    d.polygon(s((90, 8), (118, 8), (112, 74), (104, 88), (96, 74)), fill=(196, 190, 176)); d.polygon(s((96, 17), (112, 17), (116, 34), (104, 46), (92, 34)), fill=(74, 20, 22)); d.line(s((104, 20), (104, 44)), fill=(48, 12, 14), width=max(1, int(1.5 * k)))
    d.line(s((90, 10), (96, 74), (104, 90)), fill=(14, 12, 13), width=max(1, int(2.5 * k))); d.line(s((118, 10), (112, 74), (104, 90)), fill=(14, 12, 13), width=max(1, int(2.5 * k)))
    for i in range(5):
        y = 98 + i * 15; d.ellipse([(102 * k), (y * k), (106.5 * k), ((y + 4.5) * k)], fill=(150, 112, 48), outline=(60, 42, 18))
    # the chain, and the key at the end of it
    ch = [(84, 20), (82, 60), (88, 100), (96, 122), (104, 128), (113, 121), (121, 98), (126, 60), (124, 20)]
    d.line(s(*ch), fill=(165, 124, 55), width=max(1, int(1.7 * k)), joint="curve")
    br = (178, 134, 60); dk = (84, 58, 24)
    d.ellipse([97 * k, 126 * k, 111 * k, 140 * k], outline=br, width=max(2, int(3.2 * k))); d.line(s((104, 139), (104, 164)), fill=br, width=max(2, int(3.4 * k))); d.line(s((105.6, 140), (105.6, 163)), fill=dk, width=max(1, int(k)))
    for y in (155, 161): d.line(s((104, y), (112, y)), fill=br, width=max(2, int(3 * k)))
    out = np.asarray(im).astype(np.float32) / 255
    # trousers: grey, a window check
    t = legs & (lum > 0.12) & (sat < 0.3); chk = ((xx % int(13 * k) < 1.3 * k) | (yy % int(13 * k) < 1.3 * k)); out[t] = (np.array([0.27, 0.26, 0.25]) * (lum / 0.6)[..., None] * np.where(chk, 0.72, 1.0)[..., None])[t]
    # the bare arms: sleeves, to a white cuff
    for x0, x1 in ((186, 272), (376, 512)):
        arm = box(a.shape, x0, 226, x1, 352) & (sat > 0.18) & (lum > 0.3); out[arm] = (wool * (lum / 0.66)[..., None])[arm]
        ys = np.where(arm.any(1))[0]
        if len(ys): cuff = arm & (yy > ys.max() - 11 * k); out[cuff] = (np.array([0.72, 0.7, 0.64]) * (lum / 0.66)[..., None])[cuff]
    # hair black; the beard on the chin comes off, the moustache stays
    head = box(a.shape, 145, 230, 512, 470); hair = head & (lum < 0.36) & ~box(a.shape, 376, 226, 512, 350) & ~box(a.shape, 180, 226, 272, 350)
    # skin in shadow isn't hair: below the ears, and on the cheeks but for the moustache
    lip = box(a.shape, 298, 418, 360, 446); hair &= ~(yy > 432 * k) & ~(box(a.shape, 250, 392, 408, 470) & ~lip) & ~(box(a.shape, 296, 366, 366, 400))
    chin = box(a.shape, 296, 440, 362, 470); near = box(a.shape, 262, 420, 292, 436); skin = a[near & (lum > 0.4)].mean(0)
    face = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)); soft = Image.new("L", face.size, 0); ImageDraw.Draw(soft).ellipse([298 * k, 441 * k, 358 * k, 471 * k], fill=235); soft = np.asarray(soft.filter(ImageFilter.GaussianBlur(4 * k))).astype(np.float32)[..., None] / 255
    out[hair] = (np.array([0.06, 0.052, 0.05]) * np.clip(lum / 0.2, 0.55, 1.9)[..., None])[hair]
    grain = 1 + (np.random.default_rng(1).random((h, w, 1)) - 0.5) * 0.09
    out = out * (1 - soft) + skin * 0.9 * grain * soft
    save(out, "gear172.jpg")


def suits():
    white = np.array([0.9, 0.92, 0.94])
    for i, src in ((0, "m_s_02.jpg"), (1, "m_s_12.jpg"), (3, "m_s_01.jpg"), (4, "m_s_16.jpg")):
        a = np.asarray(Image.open(os.path.join(OUT, src)).convert("RGB")).astype(np.float32) / 255; h, w, _ = a.shape; r, g, b, lum, sat = nv.stats(a)
        flat = np.asarray(Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(21))).astype(np.float32) / 255
        out = a.copy(); mk = box(a.shape, 62, 46, 94, 80) | box(a.shape, 86, 12, 122, 172); lum2 = np.where(mk, np.maximum(flat, 0.7), lum)
        body = (box(a.shape, 0, 0, 200, 178) | box(a.shape, 0, 180, 200, 358) | box(a.shape, 195, 0, 512, 222)) & ((lum > 0.13) | mk); out[body] = (white * np.clip(0.42 + 0.72 * lum2, 0, 1.05)[..., None])[body]
        for x0, x1 in ((186, 272), (376, 512)):
            arm = box(a.shape, x0, 226, x1, 352) & (sat > 0.12) & (lum > 0.22); out[arm] = (white * np.clip(0.5 + 0.6 * lum, 0, 1)[..., None])[arm]
        im = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)); k = w / 512; ImageDraw.Draw(im).line([(104 * k, 16 * k), (104 * k, 172 * k)], fill=(150, 156, 160), width=max(1, int(2 * k)))
        save(np.asarray(im).astype(np.float32) / 255, f"suit176_{i}.jpg")
    a = nv.load("clerk_d1.jpg"); r, g, b, lum, sat = nv.stats(a); m = (sat < 0.2) & (lum > 0.05) | box(a.shape, 172, 147, 290, 296) | box(a.shape, 394, 147, 512, 296); lum = np.where(m & (lum < 0.3), 0.3 + lum, lum); out = a.copy(); out[m] = (white * np.clip(0.55 + 0.5 * lum, 0, 1)[..., None])[m]; save(out, "suit176_f.jpg")


if __name__ == "__main__":
    gear(); suits()
