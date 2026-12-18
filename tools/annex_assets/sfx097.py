"""SCP-097's sounds: the faint drums and pipes inside the vine maze (a seamless loop), the rustle of a vine figure moving,
and the creak and tightening of vines (the strangle).
Writes game/assets/annex/drums097.wav (loop), rustle097.wav, strangle097.wav.
Run with plain python: python tools/annex_assets/sfx097.py
"""
import numpy as np
from sfx084 import bandpass, save as save084, SR

rng = np.random.default_rng(97)


def save(name, x):
    save084(name, x / max(1e-6, np.max(np.abs(x))) * 0.85)


def drums_pipes():
    bpm, bars = 84, 4
    beat = 60 / bpm
    n = int(SR * beat * 4 * bars)
    x = np.zeros(n)
    t = np.arange(n) / SR
    # a slow tom pattern: DUM . dum dum | DUM . . dum
    pattern = [1, 0, 0.6, 0.6, 1, 0, 0, 0.5]
    for b in range(bars * 8):
        a = pattern[b % 8]
        if a == 0: continue
        i = int(b * beat / 2 * SR)
        k = np.arange(int(SR * 0.6))
        f = 70 + 40 * np.exp(-k / (SR * 0.03))
        hit = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-k / (SR * 0.18)) * a
        hit += bandpass(rng.normal(0, 1, len(k)), 200, 1500) * np.exp(-k / (SR * 0.02)) * 0.3 * a
        e = min(n, i + len(k)); x[i:e] += hit[:e - i]
    # a breathy pipe tune, pentatonic, wandering
    notes = [0, 3, 5, 7, 10, 12, 10, 7, 5, 3, 5, 0, -2, 0, 3, 0]
    step = n // len(notes)
    pipe = np.zeros(n)
    for j, s in enumerate(notes):
        f = 440 * 2 ** ((s + 3) / 12)
        k = np.arange(step)
        vib = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * k / SR)
        tone = np.sin(2 * np.pi * f * np.cumsum(vib) / SR) + 0.3 * np.sin(4 * np.pi * f * np.cumsum(vib) / SR)
        envl = np.minimum(1, k / (SR * 0.08)) * np.minimum(1, (step - k) / (SR * 0.1))
        pipe[j * step:(j + 1) * step] = tone * envl
    breath = bandpass(rng.normal(0, 1, n), 1200, 6000) * 0.15
    pipe = (pipe + breath) * 0.35
    mix = x * 0.9 + pipe
    # far away and muffled: low-passed, with a little room
    mix = bandpass(mix, 60, 2600)
    echo = np.zeros_like(mix); d = int(SR * 0.23); echo[d:] = mix[:-d] * 0.3
    mix = mix + echo
    # make the loop seamless: crossfade the tail into the head
    fade = int(SR * 0.3)
    mix[:fade] = mix[:fade] * np.linspace(0, 1, fade) + mix[-fade:] * np.linspace(1, 0, fade)
    return mix[:-fade]


def rustle():
    n = int(SR * 1.2)
    x = bandpass(rng.normal(0, 1, n), 1500, 8000)
    gate = (rng.random(n // 200 + 1) < 0.5).repeat(200)[:n] * (0.4 + rng.random(n // 200 + 1).repeat(200)[:n])
    t = np.arange(n) / SR
    return x * gate * np.sin(np.pi * t / t[-1])


def strangle():
    n = int(SR * 2.2)
    t = np.arange(n) / SR
    creak = np.zeros(n)
    for i in range(6):
        s = int(SR * (0.1 + i * 0.33)); k = np.arange(int(SR * 0.3))
        f = 180 + 120 * np.sin(np.pi * k / len(k)) + rng.random() * 60
        c = np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * np.exp(-k / (SR * 0.12)) * 0.5
        e = min(n, s + len(k)); creak[s:e] += c[:e - s]
    squeeze = bandpass(rng.normal(0, 1, n), 300, 3000) * np.minimum(1, t / 1.5) * 0.5
    return bandpass(creak, 100, 3000) + squeeze + rustle_long(n)


def rustle_long(n):
    return bandpass(rng.normal(0, 1, n), 2000, 8000) * 0.3


if __name__ == "__main__":
    save("drums097.wav", drums_pipes())
    save("rustle097.wav", rustle())
    save("strangle097.wav", strangle())
    print("sfx097 done")
