"""SCP-105's sounds (game/assets/annex/):

  polaroid105.wav  her camera (SCP-105-B, a 1982 Polaroid One Step Express): the flash charging (a rising whine), the
                   shutter's clack, then the motor's whirr pushing the print out of the front.
  reach105.wav     her hand coming out of a photograph: paper rippling and tearing softly, a long rushing breath of
                   air drawn through it.
  grab105.wav      the hand closing on someone and pulling them back through: a thump, then a deep falling rush.

Run: python tools/annex_assets/sfx105.py [outdir]
"""
import sys
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SR = 44100
rng = np.random.default_rng(105)


def t_(sec):
    return np.arange(int(sec * SR)) / SR


def lowpass(x, cut):
    """One-pole low-pass (cut in Hz), run twice for a softer slope."""
    a = np.exp(-2 * np.pi * cut / SR)
    for _ in range(2):
        y = np.zeros_like(x)
        acc = 0.0
        for i, v in enumerate(x):
            acc = (1 - a) * v + a * acc
            y[i] = acc
        x = y
    return x


def bandnoise(n, lo, hi):
    """Noise between lo and hi Hz (FFT mask)."""
    spec = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    spec[(f < lo) | (f > hi)] = 0
    x = np.fft.irfft(spec, n)
    return x / (np.abs(x).max() + 1e-9)


def env(n, a, d, sustain=1.0, r=None):
    """Attack / decay-to-sustain / release envelope over n samples (a, d, r in seconds)."""
    e = np.ones(n) * sustain
    na, nd = int(a * SR), int(d * SR)
    e[:na] = np.linspace(0, 1, na)
    e[na:na + nd] = np.linspace(1, sustain, nd)
    if r:
        nr = int(r * SR)
        e[-nr:] *= np.linspace(1, 0, nr)
    return e


def write(name, x):
    x = x / (np.abs(x).max() + 1e-9) * 0.9
    s = (x * 32767).astype(np.int16)
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(s.tobytes())
    print("wrote", name, f"{len(x) / SR:.2f} s")


def polaroid():
    total = np.zeros(int(1.9 * SR))
    # the flash charging: a thin whine sweeping up 2.4 -> 6.5 kHz over 0.35 s
    t = t_(0.35)
    f = 2400 + 4100 * (t / t[-1]) ** 1.5
    whine = np.sin(2 * np.pi * np.cumsum(f) / SR) * env(len(t), 0.05, 0.1, 0.8, 0.04) * 0.18
    total[:len(whine)] += whine
    # the shutter: a sharp clack (a noise burst through a resonance) and its plastic rattle
    at = int(0.38 * SR)
    n = int(0.06 * SR)
    clack = bandnoise(n, 900, 7000) * np.exp(-np.arange(n) / (0.006 * SR))
    clack += np.sin(2 * np.pi * 1850 * np.arange(n) / SR) * np.exp(-np.arange(n) / (0.012 * SR)) * 0.6
    total[at:at + n] += clack
    at2 = at + int(0.03 * SR)
    total[at2:at2 + n] += clack * 0.35
    # the motor: a gear-whirr (a buzz at ~95 Hz with its harmonics, gritty) for 0.9 s as the print comes out
    at = int(0.62 * SR)
    t = t_(0.95)
    buzz = sum(np.sin(2 * np.pi * 95 * k * t + k) / k for k in range(1, 9))
    buzz *= 1 + 0.25 * np.sin(2 * np.pi * 21 * t)
    grit = bandnoise(len(t), 1500, 6000) * 0.25
    motor = (buzz * 0.5 + grit) * env(len(t), 0.03, 0.05, 1.0, 0.08) * 0.55
    total[at:at + len(t)] += motor
    # the print sliding out: a faint dry scrape at the end of it
    at = int(1.45 * SR)
    t = t_(0.25)
    total[at:at + len(t)] += bandnoise(len(t), 2000, 9000) * env(len(t), 0.02, 0.05, 0.5, 0.12) * 0.12
    return total


def reach():
    t = t_(2.2)
    n = len(t)
    # paper rippling: crackle (sparse clicks) through a high band, swelling in and out
    clicks = np.zeros(n)
    idx = rng.choice(n, 900, replace=False)
    clicks[idx] = rng.standard_normal(900)
    rip = lowpass(clicks, 6000) * 4
    rip *= (np.sin(np.pi * t / t[-1]) ** 0.7) * (0.6 + 0.4 * np.sin(2 * np.pi * 3.1 * t))
    # a soft tear in the middle
    tear = bandnoise(n, 1200, 5000) * np.exp(-((t - 0.7) / 0.12) ** 2) * 0.5
    # the rush of air: low noise swelling and sinking, like a long indrawn breath
    air = bandnoise(n, 120, 900) * env(n, 0.8, 0.6, 0.7, 0.7) * 0.6
    return rip + tear + air


def grab():
    t = t_(1.6)
    n = len(t)
    # the thump of the hand closing
    th = np.sin(2 * np.pi * (70 - 30 * t) * t) * np.exp(-t / 0.08)
    # the rush back through: noise whose band falls, and grows
    rush = np.zeros(n)
    block = 2048
    base = rng.standard_normal(n + block)
    for s in range(0, n, block):
        frac = s / n
        hi = 5000 - 4200 * frac
        seg = base[s:s + block * 2]
        spec = np.fft.rfft(seg * np.hanning(len(seg)))
        f = np.fft.rfftfreq(len(seg), 1 / SR)
        spec[(f < 60) | (f > hi)] = 0
        y = np.fft.irfft(spec, len(seg))
        e = min(len(rush) - s, len(y))
        rush[s:s + e] += y[:e]
    rush /= np.abs(rush).max() + 1e-9
    rush *= env(n, 0.15, 0.4, 1.0, 0.5) * 0.7
    return th * 0.9 + rush


if __name__ == "__main__":
    write("polaroid105.wav", polaroid())
    write("reach105.wav", reach())
    write("grab105.wav", grab())
