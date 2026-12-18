"""SCP-105 "Iris" skin for CB's clerk.b3d (game/assets/annex/npc/iris105.jpg). From the article: "a female human of
European descent ... blonde hair and blue eyes ... 1.54 meters in height" (the height is NpcHuman scale, not the
texture). The article gives no clothes: deployed with Omega-7 she wears the task force's dark field shirt over the
clerk's skirt, its seams and folds kept from CB's blouse.

Run: python tools/annex_assets/iris105.py   (uses npcvariants.py's women's recolour)
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import npcvariants as nv  # noqa: E402

a = nv.female("fair", "blond", False)
src = nv.load("clerk_d1.jpg")
r, g, b, lum, sat = nv.stats(src)
shirt = (sat < 0.12) & (lum > 0.45) & (nv.ys < 360)
field = np.array([0.20, 0.22, 0.21])            # charcoal with a green cast
w = nv.soft(shirt, 2)
a = a * (1 - w) + np.clip(field * (0.45 + lum[..., None] * 0.9), 0, 1) * w
# blonde: the recolour's gain cap leaves CB's dark hair ginger, so the hair is repainted from its own shading
r2, g2, b2, lum2, sat2 = nv.stats(a)
head = (nv.xs > 270) & (nv.ys > 360) & (nv.ys < 880)
hair = head & (sat2 > 0.42) & (r2 > g2 * 1.15) & (lum2 < 0.75)
hl = lum2[hair]
k = np.clip((lum2 - hl.min()) / max(hl.max() - hl.min(), 1e-3), 0, 1)[..., None]
blond = np.array([0.50, 0.40, 0.24]) * (1 - k) + np.array([0.93, 0.84, 0.60]) * k
w = nv.soft(hair, 1.0)
a = a * (1 - w) + blond * w
nv.save(a, "iris105.jpg")
print("wrote iris105.jpg")
