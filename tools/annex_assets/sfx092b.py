"""SCP-092's archive lockers: small steel locker doors. locker092_open.wav (latch clack, hinge squeal, a tinny rattle) and
locker092_close.wav (the slam and latch). Run with plain python: python tools/annex_assets/sfx092b.py"""
import numpy as np
from sfx084 import bandpass, save as save084, SR

rng = np.random.default_rng(920)


def save(name, x): save084(name, x / max(1e-6, np.max(np.abs(x))) * 0.8)


def clack(n_ms=60, f=2400):
    n = int(SR * n_ms / 1000); t = np.arange(n) / SR
    ring = sum(np.sin(2 * np.pi * f * k * t + rng.random() * 6) / k for k in (1, 1.53, 2.31, 3.1))
    return (ring * 0.5 + bandpass(rng.normal(0, 1, n), 1500, 8000)) * np.exp(-t * 70)


def panel(dur, f0=420):   # thin sheet steel ringing
    n = int(SR * dur); t = np.arange(n) / SR
    modes = [f0, f0 * 1.71, f0 * 2.43, f0 * 3.37, f0 * 4.9]
    return sum(np.sin(2 * np.pi * m * t + rng.random() * 6) * np.exp(-t * (8 + i * 4)) / (1 + i * 0.6) for i, m in enumerate(modes))


def squeal(dur):
    n = int(SR * dur); t = np.arange(n) / SR
    f = 900 + 500 * np.sin(np.pi * t / dur) + 60 * np.sin(2 * np.pi * 13 * t)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.4 * np.sin(2 * np.pi * np.cumsum(2.02 * f) / SR)
    return bandpass(x, 600, 5000) * np.sin(np.pi * t / dur) ** 1.5 * (0.6 + 0.4 * rng.random(n) ** 4)


def place(out, x, at, g=1.0):
    s = int(at * SR); out[s:s + len(x)] += x[:len(out) - s] * g


op = np.zeros(int(SR * 1.0))
place(op, clack(), 0.0, 1.0)
place(op, panel(0.5), 0.02, 0.5)
place(op, squeal(0.45), 0.08, 0.35)
place(op, clack(40, 3100), 0.55, 0.35)
place(op, panel(0.3, 520), 0.56, 0.25)
save("locker092_open.wav", op)

cl = np.zeros(int(SR * 0.8))
place(cl, squeal(0.18), 0.0, 0.2)
place(cl, panel(0.6, 380), 0.16, 1.0)
place(cl, bandpass(rng.normal(0, 1, int(SR * 0.05)), 100, 2000) * np.exp(-np.arange(int(SR * 0.05)) / (SR * 0.01)), 0.16, 0.9)
place(cl, clack(50, 2800), 0.2, 0.8)
save("locker092_close.wav", cl)
print("sfx092b done")
