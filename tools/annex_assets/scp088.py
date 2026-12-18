"""SCP-088 "The Lizard King" assets (game/assets/annex):
skin088.png - mummified reptile hide laid over CB's zombie1.b3d UVs: small overlapping scales, dried grey-olive,
              dark cracks between them, dust in the creases (the whole sheet: no clothes left on it)
hum088.wav  - the chillers: compressor drone and a fan's beat, looped
Run: python scp088.py
"""
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).parent
OUT = HERE / "../../game/assets/annex"
rng = np.random.default_rng(88)


def scales(n, cell, base, var, crack):
    """Voronoi scales on a slightly jittered hex grid; each a dome, lit from above."""
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    pts = []
    rows = int(n / (cell * 0.866)) + 2
    for r in range(-1, rows):
        for c in range(-1, int(n / cell) + 2):
            pts.append(((c + 0.5 * (r % 2)) * cell + rng.normal(0, cell * 0.12), r * cell * 0.866 + rng.normal(0, cell * 0.12)))
    pts = np.array(pts, np.float32)
    d1 = np.full((n, n), 1e9, np.float32); d2 = np.full((n, n), 1e9, np.float32); idx = np.zeros((n, n), np.int32)
    for i, (px, py) in enumerate(pts):
        d = (xx - px) ** 2 + (yy - py) ** 2
        closer = d < d1
        d2 = np.where(closer, d1, np.minimum(d2, d))
        idx = np.where(closer, i, idx)
        d1 = np.where(closer, d, d1)
    edge = np.sqrt(d2) - np.sqrt(d1)                 # 0 on the seams
    dome = np.clip(edge / (cell * 0.45), 0, 1)
    tone = rng.uniform(1 - var, 1 + var, len(pts)).astype(np.float32)[idx]
    # light from above: the top of each scale brighter
    py = pts[idx, 1]
    lit = 1 + 0.25 * np.clip((py - yy) / (cell * 0.5), -1, 1)
    val = (0.55 + 0.45 * dome) * tone * lit
    seam = np.clip(1 - edge / crack, 0, 1)
    rgb = np.stack([base[0] * val, base[1] * val, base[2] * val], -1)
    rgb = rgb * (1 - 0.75 * seam[..., None])
    return rgb


def skin():
    n = 1024
    rgb = scales(n, 12, (0.47, 0.42, 0.31), 0.18, 1.6)
    # big blotches: dark leathery patches and pale dust
    blot = np.array(Image.fromarray((rng.random((32, 32)) * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC), np.float32) / 255
    rgb *= (0.7 + 0.5 * blot)[..., None]
    grain = rng.normal(0, 0.035, (n, n, 1)).astype(np.float32)
    rgb = np.clip(rgb + grain, 0, 1)
    Image.fromarray((rgb * 255).astype(np.uint8), "RGB").filter(ImageFilter.GaussianBlur(0.6)).save(OUT / "skin088.png")


def hum():
    sr = 22050; secs = 4.0
    t = np.arange(int(sr * secs)) / sr
    drone = 0.35 * np.sin(2 * np.pi * 50 * t) + 0.2 * np.sin(2 * np.pi * 100 * t) + 0.08 * np.sin(2 * np.pi * 150 * t)
    noise = rng.normal(0, 1, len(t))
    k = np.ones(40) / 40
    rumble = np.convolve(noise, k, "same") * 0.6
    fan = 0.5 + 0.5 * np.sin(2 * np.pi * 6 * t) ** 2                 # 6 beats a second, fits 4 s exactly
    x = drone + rumble * fan + 0.03 * noise
    x = x / np.abs(x).max() * 0.6
    with wave.open(str(OUT / "hum088.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


if __name__ == "__main__":
    skin(); hum(); print("ok")
