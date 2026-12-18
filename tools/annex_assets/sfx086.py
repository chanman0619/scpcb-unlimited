"""SCP-086's rotary phone (game/assets/annex/ring086.wav, pickup086.wav).

ring086: a 1970s desk phone's electromechanical bell - two small steel gongs struck alternately by a clapper at
~20 Hz, a bright metallic ring with a buzzy edge. One "ring" is a short British-style double burst (0.4 s, 0.2 s gap,
0.4 s), as the article says it rings twice when it wakes. pickup086: the handset lifted off the cradle - a plastic
clack and the hook switch's spring tick. Run: python tools/annex_assets/sfx086.py [outdir]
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


def gong(f0, n, rng):
    """One strike of a small steel bell gong: inharmonic partials, the high ones dying fast."""
    t = np.arange(n) / SR
    s = np.zeros(n)
    for ratio, amp, decay in [(1.0, 1.0, 6), (2.32, 0.55, 9), (4.1, 0.35, 14), (6.2, 0.2, 22), (8.9, 0.1, 30)]:
        s += amp * np.sin(2 * np.pi * f0 * ratio * t + rng.uniform(0, 6.28)) * np.exp(-decay * t)
    return s


def burst(dur, rng):
    """The clapper hammering the two gongs alternately at ~20 Hz for dur seconds, then the bells ringing out."""
    n = int(SR * (dur + 0.35))
    s = np.zeros(n)
    rate = 20.0
    k = 0
    while k / rate < dur:
        at = int(k / rate * SR)
        f0 = 1180 if k % 2 == 0 else 1310
        g = gong(f0 * (1 + rng.uniform(-0.003, 0.003)), n - at, rng)
        hit = bandpass(rng.normal(0, 1, n - at), 2000, 8000) * np.exp(-900 * np.arange(n - at) / SR)
        s[at:] += 0.5 * g + 0.25 * hit
        k += 1
    return s


def ring(seed=8600):
    rng = np.random.default_rng(seed)
    a = burst(0.4, rng)
    b = burst(0.4, rng)
    gap = int(SR * 0.6)
    s = np.zeros(gap + len(b))
    s[: len(a)] += a
    s[gap:] += b
    # a faint buzz from the ringer coil, and the desk resonating under it
    t = np.arange(len(s)) / SR
    env = np.zeros(len(s))
    env[: int(SR * 0.4)] = 1
    env[gap: gap + int(SR * 0.4)] = 1
    s += 0.05 * np.sign(np.sin(2 * np.pi * 50 * t)) * env
    s = np.tanh(1.4 * s / np.max(np.abs(s)))
    return s / np.max(np.abs(s)) * 0.85


def pickup(seed=8601):
    rng = np.random.default_rng(seed)
    n = int(SR * 0.35)
    t = np.arange(n) / SR
    clack = bandpass(rng.normal(0, 1, n), 600, 5000) * np.exp(-180 * t)
    body = np.sin(2 * np.pi * 240 * t) * np.exp(-60 * t)
    s = clack + 0.5 * body
    # the hook switch springs up ~60 ms later: a small metallic tick
    t0 = int(SR * 0.06)
    tick = np.zeros(n)
    tick[t0:] = bandpass(rng.normal(0, 1, n - t0), 3000, 9000) * np.exp(-900 * t[: n - t0])
    s += 0.6 * tick
    return s / np.max(np.abs(s)) * 0.8


def write(path, s):
    data = (np.clip(s, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for name, s in (("ring086.wav", ring()), ("pickup086.wav", pickup())):
        write(OUT / name, s)
        print("wrote", OUT / name)
