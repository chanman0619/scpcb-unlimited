"""SCP-098's sounds: the crabs' hiss, their clicking chitter, a blade snip (the tendon cut), a shell crunch (stomped),
Dr. Mann's training clicker, and the parroted lures - human calls for help as the crabs mimic them: Windows speech
(System.Speech, offline) made wet and slightly wrong (a wobbling pitch, a bubbling gargle, clicks under it).
Writes game/assets/annex/hiss098.wav, chitter098.wav, snip098.wav, crunch098.wav, clicker098.wav, lure098_<n>.wav.
Run with plain python on Windows: python tools/annex_assets/sfx098.py
"""
import os, tempfile
import numpy as np
from sfx084 import speak, bandpass, save as save084, SR
import sfx084

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
rng = np.random.default_rng(98)


def save(name, x):
    save084(name, x / max(1e-6, np.max(np.abs(x))) * 0.85)


def env(n, a, d):
    t = np.arange(n) / SR
    return np.minimum(1, t / a) * np.exp(-t / d)


def hiss():
    n = int(SR * 1.1)
    x = bandpass(rng.normal(0, 1, n), 2500, 9000) * env(n, 0.05, 0.45)
    x *= 1 + 0.4 * np.sin(2 * np.pi * 23 * np.arange(n) / SR)       # a rattle in it
    return x


def clicks(n, rate, level=1.0):
    x = np.zeros(n)
    i = 0
    while i < n - 200:
        k = np.arange(120)
        x[i:i + 120] += np.sin(2 * np.pi * (3000 + rng.random() * 2500) * k / SR) * np.exp(-k / 18) * level * (0.5 + rng.random() * 0.5)
        i += int(SR / rate * (0.4 + rng.random() * 1.2))
    return x


def chitter():
    n = int(SR * 1.6)
    return clicks(n, 28) * env(n, 0.05, 0.9)


def snip():
    n = int(SR * 0.35)
    t = np.arange(n) / SR
    ring = np.sin(2 * np.pi * 4200 * t) * 0.4 + np.sin(2 * np.pi * 6100 * t) * 0.3
    scrape = bandpass(rng.normal(0, 1, n), 3000, 9000)
    return (ring + scrape * 0.6) * env(n, 0.002, 0.07)


def crunch():
    n = int(SR * 0.5)
    x = bandpass(rng.normal(0, 1, n), 300, 4000) * env(n, 0.003, 0.08)
    x += clicks(n, 90, 0.8) * env(n, 0.003, 0.12)
    wet = bandpass(rng.normal(0, 1, n), 150, 900) * env(n, 0.04, 0.2) * 0.6
    return x + wet


def clicker():
    n = int(SR * 0.12)
    k = np.arange(n)
    return (np.sin(2 * np.pi * 2300 * k / SR) * np.exp(-k / 90) + bandpass(rng.normal(0, 1, n), 2000, 7000) * np.exp(-k / 40) * 0.5)


LURES = [("David", "Help! Somebody, help me!"), ("Zira", "Is anyone there? Please!"), ("David", "Over here! I am hurt!"),
         ("Zira", "Hello? Can you hear me?"), ("David", "Do not leave me here!")]


def mimic(v):
    n = len(v)
    t = np.arange(n) / SR
    # a wobbling resample: the pitch drifts as if the voice box isn't quite a voice box
    warp = np.cumsum(1 + 0.06 * np.sin(2 * np.pi * 3.3 * t) + 0.03 * np.sin(2 * np.pi * 11 * t))
    warp = warp / warp[-1] * (n - 1)
    v = np.interp(warp, np.arange(n), v)
    gargle = 1 + 0.35 * np.sin(2 * np.pi * 37 * t) * (rng.random(n) < 0.6)
    v = bandpass(v, 250, 3400) * gargle
    return np.tanh(v * 2.2) * 0.6 + clicks(n, 9, 0.25)


def main():
    save("hiss098.wav", hiss())
    save("chitter098.wav", chitter())
    save("snip098.wav", snip())
    save("crunch098.wav", crunch())
    save("clicker098.wav", clicker())
    tmp = tempfile.mkdtemp()
    for i, (voice, text) in enumerate(LURES):
        v = speak(voice, text, os.path.join(tmp, f"l{i}.wav"), 1)
        save(f"lure098_{i}.wav", mimic(np.concatenate([np.zeros(int(SR * 0.1)), v, np.zeros(int(SR * 0.2))])))
    print("sfx098 done")


if __name__ == "__main__":
    main()
