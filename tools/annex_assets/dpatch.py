"""Glyph atlas for the Class-D number patches (NpcHuman.DPatch): 0-9, D and '-', in two rows of 48x64 cells.
Row 0: Arial Bold (the printed chest patch). Row 1: Stencil (the back print, matching CB's 'CLASS D').
White glyphs with the coverage in alpha; the game tints them. Output: game/assets/annex/dpatch_glyphs.png"""
from PIL import Image, ImageDraw, ImageFont
CH = "0123456789D-"
W, H = 48, 64
img = Image.new("RGBA", (W * len(CH), H * 2), (255, 255, 255, 0))
for row, (font, size) in enumerate([("C:/Windows/Fonts/arialbd.ttf", 56), ("C:/Windows/Fonts/STENCIL.TTF", 56)]):
    f = ImageFont.truetype(font, size)
    for i, c in enumerate(CH):
        cell = Image.new("L", (W, H), 0)
        d = ImageDraw.Draw(cell)
        l, t, r, b = d.textbbox((0, 0), c, font=f)
        d.text(((W - (r - l)) / 2 - l, (H - (b - t)) / 2 - t), c, font=f, fill=255)
        img.paste(Image.new("RGBA", (W, H), (255, 255, 255, 255)), (i * W, row * H), cell)
img.save("game/assets/annex/dpatch_glyphs.png")
print("ok", img.size)
