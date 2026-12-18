"""SCP-072's taps on the sole of a shoe (game/assets/annex/tap072_0..3.wav).

A fingertip knocking on the sole of a shoe with a foot in it: a short, dull, damped thud from the rubber and the foot
behind it, a fleshy softness at the start and a faint dry click from the nail. Close, no room. Four variants, so the
rhythm doesn't sound like one sample on a loop. Run: python tools/annex_assets/sfx072.py [outdir]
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


def tap(seed):
    rng = np.random.default_rng(seed)
    n = int(SR * 0.22)
    t = np.arange(n) / SR
    s = np.zeros(n)
    # the thud: the rubber sole and the foot inside it, a couple of heavily damped low modes
    base = rng.uniform(150, 190)
    for ratio, amp, decay in [(1.0, 1.0, 55), (1.7, 0.5, 80), (2.9, 0.22, 120)]:
        f = base * ratio * (1 + rng.uniform(-0.04, 0.04))
        s += amp * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-decay * t)
    # the body of the foot under it: a soft low push
    s += 0.6 * np.sin(2 * np.pi * rng.uniform(70, 85) * t) * np.exp(-35 * t)
    # the contact: a few ms of muffled noise (fingertip on rubber), the flesh softening the attack
    contact = bandpass(rng.normal(0, 1, n), 300, 1600) * np.exp(-260 * t)
    s += 0.9 * contact
    s *= np.minimum(1, t / 0.0025)
    # the nail: a faint dry click on top
    click = bandpass(rng.normal(0, 1, n), 2500, 7000) * np.exp(-1400 * t)
    s += rng.uniform(0.12, 0.25) * click
    # a little leather creak of the shoe settling after
    c0 = int(SR * rng.uniform(0.02, 0.035))
    creak = np.zeros(n)
    creak[c0:] = bandpass(rng.normal(0, 1, n - c0), 500, 1400) * np.exp(-90 * t[: n - c0])
    s += 0.08 * creak
    s *= np.exp(-6 * t)
    return s / np.max(np.abs(s)) * 0.85


def write(path, s):
    data = (np.clip(s, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for i in range(4):
        write(OUT / f"tap072_{i}.wav", tap(7200 + i))
        print("wrote", OUT / f"tap072_{i}.wav")
