"""SCP-046's runners winding round a sleeper (game/assets/annex/vines046_0..2.wav): close, intimate, slow.

Dry rustling of grass blades dragged over cloth, the creak and squeak of green stems pulled taut round a wrist, the
soft tearing of fine roots, a low stretch-groan. Three variants. Run: python tools/annex_assets/sfx046.py [outdir]
"""
import sys
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SR = 44100


def bandpass(x, lo, hi):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    g = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * g, len(x))


def one(seed):
    rng = np.random.default_rng(seed)
    dur = 5.5
    n = int(SR * dur)
    t = np.arange(n) / SR
    s = np.zeros(n)
    # rustle: swells of crisp noise as blades drag over the jumpsuit
    env = np.zeros(n)
    for _ in range(7):
        c, w = rng.uniform(0.2, 5.0), rng.uniform(0.25, 0.9)
        env += np.exp(-((t - c) / w) ** 2) * rng.uniform(0.4, 1)
    grain = rng.normal(0, 1, n) * (rng.random(n) < 0.25)
    s += 0.5 * bandpass(grain, 1800, 9000) * env
    s += 0.35 * bandpass(rng.normal(0, 1, n), 400, 2500) * env
    # creaks: stems pulled taut - a stick-slip chain of tiny clicks with a slowly gliding pitch
    for _ in range(rng.integers(3, 6)):
        c0, ln = rng.uniform(0.1, 4.2), rng.uniform(0.3, 0.9)
        f0, f1 = rng.uniform(25, 60), rng.uniform(60, 140)
        i0, m = int(c0 * SR), int(ln * SR)
        tt = np.arange(m) / SR
        ph = np.cumsum(f0 + (f1 - f0) * tt / ln) / SR
        clicks = (np.diff(np.floor(ph), prepend=0) > 0).astype(float)
        ring = np.exp(-np.arange(300) / 40) * np.sin(2 * np.pi * rng.uniform(700, 1500) * np.arange(300) / SR)
        cr = np.convolve(clicks, ring)[:m] * np.sin(np.pi * tt / ln) ** 2
        s[i0:i0 + m] += 0.8 * cr[: max(0, min(m, n - i0))]
    # root threads snapping: tiny sharp ticks
    for _ in range(rng.integers(6, 14)):
        i = int(rng.uniform(0.1, 5.2) * SR)
        m = 160
        if i + m < n: s[i:i + m] += rng.normal(0, 1, m) * np.exp(-np.arange(m) / 18) * rng.uniform(0.2, 0.5)
    # a low stretch-groan underneath
    g = np.sin(2 * np.pi * np.cumsum(55 + 12 * np.sin(t * 0.7 + seed)) / SR)
    s += 0.12 * bandpass(g * (1 + 0.5 * rng.normal(0, 1, n)), 40, 300) * np.sin(np.pi * t / dur) ** 2
    s = np.tanh(s * 1.2)
    s = s / np.abs(s).max() * 0.85
    fade = int(SR * 0.3)
    s[:fade] *= np.linspace(0, 1, fade); s[-fade:] *= np.linspace(1, 0, fade)
    return s


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for k in range(3):
        s = one(460 + k)
        with wave.open(str(OUT / f"vines046_{k}.wav"), "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
            w.writeframes((s * 32767).astype(np.int16).tobytes())
        print("wrote", OUT / f"vines046_{k}.wav")


if __name__ == "__main__":
    main()
