"""SCP-081's sounds (game/assets/annex/).

combust081: spontaneous combustion - a sharp inhaled whump as the body flashes over, then a roaring flame (low
rumbling noise with crackle) that dies away over ~2.5 s. squeak081_0..2: a rat squeaking (a burst of 2-5 sharp, raspy
5-9 kHz chirps). shower081: one 3 s burst of the decon shower - hissing water on steel with a low pump hum.
Run: python tools/annex_assets/sfx081.py [outdir]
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


def write(name, x):
    x = x / (np.max(np.abs(x)) + 1e-9) * 0.9
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def combust(rng):
    n = int(SR * 3.0)
    t = np.arange(n) / SR
    # the whump: a falling low thud with a noise attack
    thump = np.sin(2 * np.pi * (90 * t - 25 * t * t)) * np.exp(-9 * t) * 1.2
    attack = bandpass(rng.standard_normal(n), 200, 3000) * np.exp(-25 * t)
    # the roar: low-passed noise swelling in 0.15 s then dying away
    env = np.minimum(t / 0.15, 1) * np.exp(-1.1 * np.maximum(t - 0.3, 0))
    roar = bandpass(rng.standard_normal(n), 60, 900) * env * 1.4
    # crackle: sparse clicks
    crack = np.zeros(n)
    for _ in range(90):
        i = rng.integers(int(0.1 * SR), n - 400)
        crack[i:i + 200] += rng.uniform(-1, 1) * np.exp(-np.arange(200) / 25) * env[i] * 2
    crack = bandpass(crack, 1500, 9000)
    return thump + attack + roar + crack * 0.6


def squeak(rng):
    """A rat squeaking (user 2026-12-17: "more squeaking"): a burst of 2-5 sharp chirps, 25-70 ms each, 5-9 kHz,
    each sweeping up then snapping down, with a raspy edge (fast amplitude flutter and breath noise), 30-90 ms apart."""
    parts = [np.zeros(int(SR * 0.03))]
    for k in range(rng.integers(2, 6)):
        n = int(SR * rng.uniform(0.025, 0.07))
        t = np.arange(n) / SR
        u = t / t[-1]
        f0 = rng.uniform(5200, 7600)
        f = f0 * (1 + 0.25 * np.sin(np.pi * u) - 0.18 * u ** 3)          # up, then a snap down at the end
        f = f + 350 * np.sin(2 * np.pi * rng.uniform(70, 120) * t)       # fast jitter
        ph = 2 * np.pi * np.cumsum(f) / SR
        env = np.minimum(u / 0.12, 1) * np.minimum((1 - u) / 0.25, 1) ** 1.5
        flutter = 0.7 + 0.3 * np.sign(np.sin(2 * np.pi * rng.uniform(180, 260) * t))   # the rasp
        tone = np.sin(ph) + 0.45 * np.sin(2 * ph + 0.3) + 0.15 * np.sin(3 * ph)
        breath = bandpass(rng.standard_normal(n), 4000, 12000) * 0.18
        parts.append((tone * flutter + breath) * env * rng.uniform(0.6, 1.0))
        parts.append(np.zeros(int(SR * rng.uniform(0.03, 0.09))))
    parts.append(np.zeros(int(SR * 0.04)))
    return np.concatenate(parts)


def shower(rng):
    n = int(SR * 3.0)
    t = np.arange(n) / SR
    env = np.minimum(t / 0.2, 1) * np.minimum((t[-1] - t) / 0.3, 1)
    hiss = bandpass(rng.standard_normal(n), 1500, 11000) * (0.8 + 0.2 * np.sin(2 * np.pi * 3.1 * t))
    patter = bandpass(rng.standard_normal(n), 300, 2500) * 0.4
    hum = 0.15 * np.sin(2 * np.pi * 120 * t) + 0.06 * np.sin(2 * np.pi * 240 * t)
    return (hiss + patter + hum) * env


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(81)
    write("combust081.wav", combust(rng))
    for i in range(3):
        write(f"squeak081_{i}.wav", squeak(rng))
    write("shower081.wav", shower(rng))
    print("wrote combust081, squeak081_0..2, shower081 to", OUT.resolve())


if __name__ == "__main__":
    main()
