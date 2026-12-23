"""Sounds for the first 101-200 round (101, 103, 107, 109, 111, 123), all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx101.py"""
import os, wave
import numpy as np
R = 32000
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "game", "assets", "annex")
rng = np.random.default_rng(101)

def band(n, lo, hi, tilt=0.0):
    """Noise between lo and hi Hz (loops cleanly: made in the frequency domain)."""
    f = np.fft.rfftfreq(n, 1 / R)
    a = np.where((f >= lo) & (f <= hi), 1.0, 0.0) * np.where(f > 0, np.maximum(f, 1) ** tilt, 0)
    x = np.fft.irfft(a * np.exp(2j * np.pi * rng.random(len(f))), n)
    return x / np.abs(x).max()

def t(s): return np.arange(int(R * s)) / R
def env(n, a, d): x = np.arange(n) / R; return np.minimum(x / a, 1) * np.exp(-np.maximum(x - a, 0) / d)

def save(name, x, peak=0.8):
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())

def put(x, at, y):
    i = int(at * R); n = min(len(y), len(x) - i)
    if n > 0: x[i:i + n] += y[:n]

def rain():
    n = R * 4
    x = band(n, 500, 9000, -0.35) * 0.35 + band(n, 120, 700, -0.2) * 0.12
    for _ in range(520):                      # single drops near by
        k = int(rng.integers(0, n)); m = int(R * 0.02); f = rng.uniform(900, 3600)
        d = np.sin(2 * np.pi * f * np.arange(m) / R) * np.exp(-np.arange(m) / R / 0.004) * rng.uniform(0.05, 0.25)
        x[(k + np.arange(m)) % n] += d
    save("rain107.wav", x, 0.6)

def whistle():
    x = np.zeros(int(R * 1.1))
    for at, f0, f1, L in ((0, 1900, 2500, 0.32), (0.42, 2100, 2900, 0.5)):
        tt = t(L); f = f0 + (f1 - f0) * (tt / L) ** 0.7 + 30 * np.sin(2 * np.pi * 7 * tt)
        y = np.sin(2 * np.pi * np.cumsum(f) / R) + 0.12 * band(len(tt), 1500, 4500)
        put(x, at, y * np.sin(np.pi * tt / L) ** 0.6)
    save("whistle111.wav", x, 0.6)

def puff():
    n = int(R * 0.7); save("puff111.wav", band(n, 90, 2600, -0.5) * env(n, 0.03, 0.16) + band(n, 2000, 7000) * env(n, 0.01, 0.05) * 0.2)

def bite():
    x = np.zeros(int(R * 0.9))
    n = int(R * 0.12); put(x, 0, band(n, 60, 900, -0.4) * env(n, 0.002, 0.03) * 1.2)
    for i in range(9): m = int(R * 0.05); put(x, 0.05 + i * 0.025 + rng.uniform(0, 0.01), band(m, 700, 5200) * env(m, 0.001, 0.008) * rng.uniform(0.25, 0.6))
    n = int(R * 0.4); put(x, 0.35, band(n, 80, 700, -0.3) * env(n, 0.08, 0.1) * 0.5)
    save("bite101.wav", x)

def gulp():
    x = np.zeros(int(R * 0.95))
    for at in (0.0, 0.3, 0.6):
        tt = t(0.17); f = 190 + 260 * (tt / 0.17) ** 2
        put(x, at, np.sin(2 * np.pi * np.cumsum(f) / R) * np.sin(np.pi * tt / 0.17) + band(len(tt), 200, 1200) * 0.15 * np.sin(np.pi * tt / 0.17))
    save("gulp109.wav", x, 0.6)

def pour():
    n = int(R * 1.8); x = band(n, 300, 4200, -0.3) * np.minimum(1, np.arange(n) / R / 0.1) * np.minimum(1, (n - np.arange(n)) / R / 0.4)
    for _ in range(60):
        tt = t(0.04); f = rng.uniform(500, 1500); put(x, rng.uniform(0, 1.6), np.sin(2 * np.pi * f * tt * (1 + tt * 8)) * np.exp(-tt / 0.01) * 0.4)
    save("pour109.wav", x, 0.6)

def void():
    n = int(R * 1.4); tt = t(1.4)
    save("void123.wav", band(n, 40, 1800, -0.6) * (np.sin(np.pi * np.minimum(tt / 1.0, 1)) ** 2) + np.sin(2 * np.pi * np.cumsum(130 - 95 * np.minimum(tt, 1)) / R) * np.exp(-tt / 0.5) * 0.6)
    n = int(R * 5); tt = t(5)                  # the cage giving way: metal, then a rising howl that stops dead
    x = band(n, 50, 1500, -0.5) * (tt / 5) ** 2 * 1.4 + np.sin(2 * np.pi * np.cumsum(48 + 60 * (tt / 5) ** 3) / R) * (tt / 5) * 0.7
    for f in (410, 655, 1130, 1790): x[:R] += np.sin(2 * np.pi * f * tt[:R]) * np.exp(-tt[:R] / 0.22) * 0.35
    x[-int(R * 0.03):] *= np.linspace(1, 0, int(R * 0.03))
    save("collapse123.wav", x)

def rift():
    n = R * 4; tt = t(4)
    save("rift103.wav", band(n, 35, 420, -0.6) * (0.7 + 0.3 * np.sin(2 * np.pi * tt / 2)) + 0.3 * np.sin(2 * np.pi * 41 * tt), 0.6)

def cork():
    x = np.zeros(int(R * 0.3))
    n = int(R * 0.1); put(x, 0, band(n, 900, 3200) * env(n, 0.05, 0.03) * 0.22)                       # the squeak of it turning
    tt = t(0.09); f = 420 + 500 * np.exp(-tt * 60)
    put(x, 0.11, np.sin(2 * np.pi * np.cumsum(f) / R) * np.exp(-tt * 55)); n = int(R * 0.02); put(x, 0.11, band(n, 600, 5000) * env(n, 0.001, 0.004) * 0.8)
    save("cork109.wav", x, 0.6)

import sys
for f in (rain, whistle, puff, bite, gulp, pour, void, rift, cork):
    if len(sys.argv) < 2 or f.__name__ in sys.argv[1:]: f()
print("sfx101 done")
