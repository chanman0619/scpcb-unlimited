"""SCP-023 burning through a wall (user 2026-12-11: "it should be a more searing sound"): hot metal on wet
stone - a dense crackling sizzle over a low roar of flame. sear023.wav loops (held while it's in the wall),
sear023_in.wav is the burst as it goes in. Run: python tools/annex_assets/scp023_sfx.py
"""
import os, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
SR = 44100
r = np.random.default_rng(23)


def save(name, x):
    x = x / (np.abs(x).max() + 1e-9) * 0.85
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def lowpass(x, k): return np.convolve(x, np.ones(k) / k, "same")


def sear(sec):
    n = int(SR * sec)
    hiss = r.normal(0, 1, n); hiss = hiss - lowpass(hiss, 6)                # bright steam hiss
    hiss *= 0.55 + 0.45 * lowpass(r.random(n), 2000) * 2                    # surging
    crack = np.zeros(n)                                                    # fat crackles and pops
    for i in r.integers(0, n - 800, int(sec * 260)):
        l = r.integers(60, 700); crack[i:i + l] += r.normal(0, 1, l) * np.exp(-np.arange(l) / (l / 5)) * r.uniform(0.3, 1.6)
    crack = crack - lowpass(crack, 3)
    roar = lowpass(r.normal(0, 1, n), 60) * 6                               # the flame's low roar
    roar *= 0.7 + 0.3 * np.sin(2 * np.pi * 0.7 * np.arange(n) / SR)
    return hiss * 0.5 + crack * 0.9 + roar * 0.6


loop = sear(3.0)
f = int(SR * 0.15); fade = np.linspace(0, 1, f)
loop[:f] = loop[:f] * fade + loop[-f:] * (1 - fade); loop = loop[:-f]   # crossfade the seam: it loops
save("sear023.wav", loop)
burst = sear(1.4) * np.concatenate([np.linspace(0.2, 1.6, int(SR * 0.08)), np.exp(-np.arange(int(SR * 1.4) - int(SR * 0.08)) / (SR * 0.6)) * 1.6])
save("sear023_in.wav", burst)
print("wrote sear023.wav, sear023_in.wav")
