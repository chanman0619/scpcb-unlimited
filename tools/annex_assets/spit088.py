"""SCP-088's spit (user 2026-12-17: "give him a spitting animation, model the spit more").

  acid088.png      RGBA splat where a glob lands: a yellow-green caustic pool, frothing at the edge, flecked spatter
  spitwind088.wav  the wind-up: a wet rattle in the throat, rising
  spit088.wav      the spit: a hard wet hock and a short hiss

Run: python spit088.py
"""
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).parent
OUT = HERE / "../../game/assets/annex"
SR = 44100
rng = np.random.default_rng(88)


def splat():
    n = 256
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    c = n / 2
    ang = np.arctan2(yy - c, xx - c)
    r = np.hypot(xx - c, yy - c) / c
    # a lobed edge: a few low harmonics of noise round the circle
    edge = 0.55 + sum(rng.uniform(0.03, 0.09) * np.cos(k * ang + rng.uniform(0, 6.28)) for k in range(2, 9))
    pool = np.clip((edge - r) * 14, 0, 1)
    a = pool.copy()
    L = Image.new("L", (n, n), 0)
    d = ImageDraw.Draw(L)
    for _ in range(46):   # spatter thrown out past the edge
        t = rng.uniform(0, 6.28); rr = rng.uniform(0.6, 0.95) * c; s = rng.uniform(2, 7)
        x, y = c + np.cos(t) * rr, c + np.sin(t) * rr
        d.ellipse((x - s, y - s, x + s, y + s), fill=255)
    a = np.maximum(a, np.asarray(L.filter(ImageFilter.GaussianBlur(1)), np.float32) / 255)
    froth = np.exp(-((r - edge + 0.04) / 0.035) ** 2) * (rng.random((n, n)) > 0.45)
    base = np.array([0.55, 0.78, 0.18])
    rgb = base[None, None, :] * (0.75 + 0.35 * (1 - r[..., None]))
    rgb = rgb * (1 - froth[..., None] * 0.6) + np.array([0.85, 0.92, 0.6]) * froth[..., None] * 0.6
    # bubbles in the pool
    B = Image.new("L", (n, n), 0)
    bd = ImageDraw.Draw(B)
    for _ in range(40):
        t = rng.uniform(0, 6.28); rr = rng.uniform(0, 0.45) * c; s = rng.uniform(1.5, 5)
        x, y = c + np.cos(t) * rr, c + np.sin(t) * rr
        bd.ellipse((x - s, y - s, x + s, y + s), outline=255, width=1)
    bub = np.asarray(B, np.float32)[..., None] / 255
    rgb = rgb * (1 - bub * 0.5) + bub * 0.5 * np.array([0.9, 1.0, 0.7])
    a = np.clip(a * 0.92, 0, 1)
    im = np.dstack([np.clip(rgb, 0, 1), a])
    Image.fromarray((im * 255).astype(np.uint8), "RGBA").save(OUT / "acid088.png")


def save(name, x):
    x = np.clip(x / max(1e-6, np.abs(x).max()) * 0.9, -1, 1)
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32000).astype(np.int16).tobytes())


def lowpass(x, k):
    return np.convolve(x, np.ones(k) / k, "same")


def windup():
    t = np.arange(int(SR * 0.75)) / SR
    noise = rng.normal(0, 1, t.size)
    rattle = 0.5 + 0.5 * np.sign(np.sin(2 * np.pi * (18 + 30 * t) * t))     # the wet rattle, quickening
    x = lowpass(noise, 30) * rattle * (t / t[-1]) ** 0.7
    x += 0.4 * np.sin(2 * np.pi * (70 + 60 * t) * t) * (t / t[-1])
    x *= np.minimum(1, (t[-1] - t) / 0.03)
    save("spitwind088.wav", x)


def spit():
    t = np.arange(int(SR * 0.6)) / SR
    noise = rng.normal(0, 1, t.size)
    hock = lowpass(noise, 6) * np.exp(-t / 0.05)                         # the hard burst
    pop = np.sin(2 * np.pi * 140 * t) * np.exp(-t / 0.03) * 0.8
    hiss = (noise - lowpass(noise, 4)) * np.exp(-((t - 0.25) / 0.15) ** 2) * 0.35
    save("spit088.wav", hock + pop + hiss)


if __name__ == "__main__":
    splat(); windup(); spit()
    print("wrote acid088.png spitwind088.wav spit088.wav")
