"""SCP-094's sounds: the hum that replaces everything else while it pulls at you - a low drone under static, with wind and
far-off birdsong in it (the article's subjects heard nature and static) - as a seamless loop; and the rising rush of being
drawn in. Writes game/assets/annex/hum094.wav (loop), gone094.wav.
Run with plain python: python tools/annex_assets/sfx094.py
"""
import numpy as np
from sfx084 import bandpass, save as save084, SR

rng = np.random.default_rng(94)


def save(name, x):
    save084(name, x / max(1e-6, np.max(np.abs(x))) * 0.85)


def hum():
    n = int(SR * 12)
    t = np.arange(n) / SR
    drone = sum(np.sin(2 * np.pi * f * t + rng.random() * 6) * a for f, a in [(41.25, 1), (82.5, 0.5), (123.75, 0.25), (61.9, 0.3)])
    drone *= 0.8 + 0.2 * np.sin(2 * np.pi * t / 6)          # breathing slowly (6 s, two cycles per loop)
    static = bandpass(rng.normal(0, 1, n), 800, 7000) * 0.18
    wind = bandpass(rng.normal(0, 1, n), 150, 900) * (0.5 + 0.5 * np.sin(2 * np.pi * t / 4 + 1)) * 0.5
    birds = np.zeros(n)
    for _ in range(7):
        s = int(rng.random() * (n - SR)); k = np.arange(int(SR * 0.25))
        f = 2800 + 1200 * np.sin(2 * np.pi * 9 * k / SR) + rng.random() * 800
        birds[s:s + len(k)] += np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.pi * k / len(k)) * 0.12
    x = drone * 0.6 + static + wind + birds
    fade = int(SR * 0.5)
    x[:fade] = x[:fade] * np.linspace(0, 1, fade) + x[-fade:] * np.linspace(1, 0, fade)
    return x[:-fade]


def gone():
    n = int(SR * 3.5)
    t = np.arange(n) / SR
    rush = bandpass(rng.normal(0, 1, n), 200, 6000) * np.minimum(1, t / 2.5) ** 2
    rise = np.sin(2 * np.pi * np.cumsum(40 + 600 * (t / t[-1]) ** 3) / SR) * np.minimum(1, t / 2.5)
    x = rush * 0.7 + rise * 0.5
    x[int(SR * 2.9):] *= np.exp(-np.arange(n - int(SR * 2.9)) / (SR * 0.02))   # then nothing
    return x


if __name__ == "__main__":
    save("hum094.wav", hum())
    save("gone094.wav", gone())
    print("sfx094 done")
