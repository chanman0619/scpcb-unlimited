"""Storage Clipboard icon (not in CB): CB's clipboard icon with the brown board turned steel blue, a thick stack of
pages behind the top sheet and coloured index tabs down the right edge. Writes game/assets/annex/items/INVstorageclip.png."""
import os
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "GFX", "items", "INVclipboard.jpg")
OUT = os.path.join(ROOT, "game", "assets", "annex", "items", "INVstorageclip.png")

a = np.asarray(Image.open(SRC).convert("RGB")).astype(float)
r, g, b = a[..., 0], a[..., 1], a[..., 2]
# the board: brownish (red over blue, not grey paper) -> steel blue at the same brightness
brown = np.clip((r - b) / 40.0, 0, 1)[..., None]
lum = ((r + g + b) / 3)[..., None] / 255.0
steel = np.array([70, 100, 150], float) * (0.6 + 1.6 * lum)
out = a * (1 - brown) + steel * brown
im = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))

# page edges peeking out under the bottom and right of the top sheet (the board is tilted: offset copies)
d = ImageDraw.Draw(im)
for k in range(3, 0, -1):
    d.line([(19 + k, 53 + k), (45 + k, 57 + k)], fill=(205 - 20 * k, 205 - 20 * k, 200 - 20 * k), width=1)
# index tabs on the right edge
for i, col in enumerate([(200, 60, 50), (220, 190, 60), (70, 160, 80), (70, 120, 200)]):
    y = 18 + i * 8
    d.rectangle((50, y, 54, y + 5), fill=col, outline=(30, 30, 30))
os.makedirs(os.path.dirname(OUT), exist_ok=True)
im.save(OUT)
if os.environ.get("PREVIEW_DIR"):   # a 4x preview for checking it by eye
    im.resize((256, 256), Image.NEAREST).save(os.path.join(os.environ["PREVIEW_DIR"], "storageclip_preview.png"))
print("wrote", OUT)
