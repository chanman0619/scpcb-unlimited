"""Sounds for the second 101-200 round (114-122, 124), all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx114.py"""
import sys
import numpy as np
_only, sys.argv = sys.argv[1:], [sys.argv[0], "-"]      # (sfx101 makes its own sounds on import unless told which)
from sfx101 import R, band, t, env, save, put
rng = np.random.default_rng(114)

def hits(n, times, lo, hi, d, amp=1.0, a=0.001):
    x = np.zeros(n)
    for at in times:
        m = int(R * d * 6); put(x, at, band(m, lo, hi, -0.2) * env(m, a, d) * amp * rng.uniform(0.6, 1))
    return x
def ring(L, fs, d):
    tt = t(L); return sum(np.sin(2 * np.pi * f * tt + i) * np.exp(-tt / (d / (1 + i * 0.5))) / (1 + i * 0.6) for i, f in enumerate(fs))

def creak():          # wood under load, a drawer, a chair leg on a floor
    n = int(R * 1.5); x = hits(n, [0.02, 0.5, 0.93, 1.05], 90, 1200, 0.03, 0.8)
    for at, f0, f1, L in ((0.1, 210, 150, 0.4), (0.62, 170, 260, 0.3), (1.0, 300, 190, 0.35)):
        tt = t(L); f = f0 + (f1 - f0) * tt / L; ph = np.cumsum(f * (1 + 0.05 * rng.standard_normal(len(tt)))) / R
        saw = (ph % 1 - 0.5) * (0.5 + 0.5 * (np.sin(2 * np.pi * 31 * tt) > 0)); put(x, at, saw * np.sin(np.pi * tt / L) * 0.5)
    save("creak121.wav", x, 0.7)

def diesel():         # an idling big engine, loops (2 s, 24 firings)
    n = R * 2; tt = np.arange(n) / R; x = band(n, 30, 160, -0.4) * 0.35 + band(n, 300, 2200, -0.5) * 0.12
    for k in range(24):
        m = int(R * 0.09); e = np.exp(-np.arange(m) / R / 0.018); f = 62 + (k % 6) * 2.2
        y = (np.sin(2 * np.pi * f * np.arange(m) / R) * 1.1 + band(m, 200, 3000, -0.3) * 0.5) * e * (1 + 0.18 * (k % 3))
        i = int(k * n / 24); x[(i + np.arange(m)) % n] += y
    x += 0.08 * np.sin(2 * np.pi * 420 * tt) * (0.6 + 0.4 * np.sin(2 * np.pi * 12 * tt)); save("diesel115.wav", x, 0.75)

def dig():
    n = int(R * 1.0); save("dig124.wav", hits(n, [0.0, 0.33, 0.62], 100, 3200, 0.045, 1, 0.02) + hits(n, np.sort(rng.uniform(0.1, 0.9, 40)), 1200, 6000, 0.004, 0.16), 0.6)

def tarp():
    n = int(R * 1.4); x = np.zeros(n)
    for at in np.sort(rng.uniform(0, 1.2, 46)): m = int(R * 0.05); put(x, at, band(m, 700, 8000, -0.1) * env(m, 0.002, 0.012) * rng.uniform(0.15, 0.7))
    x += band(n, 400, 4200, -0.3) * np.sin(np.pi * np.arange(n) / n) ** 2 * 0.6; save("tarp124.wav", x, 0.6)

def ding(): save("ding119.wav", ring(1.4, (2093, 4186, 6100), 0.5) + 0.02 * band(int(R * 1.4), 2000, 9000) * env(int(R * 1.4), 0.001, 0.01), 0.5)

def dud():            # not the bomb it wanted to be: a crack, a thump, a long roll
    n = R * 5; tt = np.arange(n) / R; x = band(n, 25, 900, -0.75) * np.exp(-tt / 0.9) * 1.3 + band(n, 1500, 12000) * env(n, 0.001, 0.05) * 0.8 + np.sin(2 * np.pi * np.cumsum(70 * np.exp(-tt / 0.5) + 24) / R) * np.exp(-tt / 0.8)
    x += band(n, 60, 2500, -0.6) * np.exp(-np.maximum(tt - 0.4, 0) / 1.3) * (tt > 0.15) * 0.35 + hits(n, np.sort(rng.uniform(0.6, 3.4, 26)), 200, 4000, 0.02, 0.12); save("dud118.wav", np.tanh(x * 1.6), 0.95)

def flick(): save("flick122.wav", hits(int(R * 0.35), [0.0, 0.05, 0.13], 1500, 9000, 0.004, 1), 0.35)

def fly():            # big wings, loops
    n = R * 2; tt = np.arange(n) / R; f = 74; am = 0.75 + 0.25 * np.sin(2 * np.pi * 3 * tt); ph = f * tt + 0.35 * np.sin(2 * np.pi * 2.0 * tt)
    x = sum(np.sin(2 * np.pi * ph * k) / k ** 0.8 for k in range(1, 12)) * am + band(n, 100, 700, -0.2) * 0.8; save("fly124.wav", x, 0.6)

def fold():           # leaves of steel folding over each other
    n = int(R * 0.9); x = np.zeros(n)
    for i, at in enumerate(np.linspace(0, 0.55, 14) ** 1.1): put(x, at, ring(0.12, (rng.uniform(1800, 3200), rng.uniform(4200, 7000)), 0.018) * rng.uniform(0.3, 0.8))
    put(x, 0.62, ring(0.25, (1250, 3300, 5200), 0.04) * 1.2 + band(int(R * 0.25), 300, 3000) * env(int(R * 0.25), 0.001, 0.015)); save("fold117.wav", x, 0.55)

def geiger():         # sparse clicks, loops
    n = R * 4; x = np.zeros(n)
    for i in rng.integers(0, n, 34): m = int(R * 0.004); x[(i + np.arange(m)) % n] += band(m, 1500, 9000) * np.exp(-np.arange(m) / R / 0.0008)
    save("geiger118.wav", x, 0.6)

def hum():            # a microwave: the fan and the transformer, loops
    n = R * 2; tt = np.arange(n) / R; save("hum119.wav", sum(np.sin(2 * np.pi * 60 * k * tt) * a for k, a in ((1, 0.4), (2, 1), (4, 0.4), (6, 0.18))) + band(n, 200, 2600, -0.4) * 0.8, 0.45)

def klaxon():         # loops
    n = R * 2; tt = np.arange(n) / R; f = np.where(tt % 1 < 0.5, 430.0, 340.0); ph = np.cumsum(f) / R; x = np.tanh(3 * (np.sin(2 * np.pi * ph) + 0.5 * np.sin(4 * np.pi * ph))) * np.minimum(1, 25 * np.minimum(tt % 0.5, 0.5 - tt % 0.5)); save("klaxon118.wav", x, 0.4)

def pool():           # lapping water, loops
    n = R * 4; x = band(n, 200, 1800, -0.5) * (0.35 + 0.25 * np.sin(2 * np.pi * 0.5 * np.arange(n) / R))
    for _ in range(22):
        k = int(rng.integers(0, n)); m = int(R * 0.09); f = rng.uniform(300, 900); q = np.arange(m) / R; x[(k + np.arange(m)) % n] += np.sin(2 * np.pi * (f * q + 1800 * q * q)) * np.sin(np.pi * q / q[-1]) * rng.uniform(0.1, 0.3)
    save("pool120.wav", x, 0.4)

def splash():
    n = int(R * 1.3); x = band(n, 250, 6500, -0.35) * env(n, 0.012, 0.2)
    for _ in range(26):
        at = rng.uniform(0.08, 1.0); m = int(R * 0.06); f = rng.uniform(500, 1700); q = np.arange(m) / R; put(x, at, np.sin(2 * np.pi * (f * q + 3000 * q * q)) * np.sin(np.pi * q / q[-1]) * rng.uniform(0.05, 0.25))
    save("splash120.wav", x, 0.75)

def smash():          # ninety tonnes through a door
    n = int(R * 2.2); x = band(n, 35, 700, -0.6) * env(n, 0.002, 0.16) * 1.4 + ring(2.2, (138, 221, 367, 583, 911), 0.7) * 0.5 + band(n, 1200, 9000) * env(n, 0.001, 0.05) * 0.7
    for at in np.sort(rng.uniform(0.15, 1.6, 16)): put(x, at, ring(0.3, (rng.uniform(500, 1500), rng.uniform(1800, 4200)), 0.05) * rng.uniform(0.08, 0.3))
    save("smash115.wav", np.tanh(x * 1.3), 0.95)

for f in (creak, diesel, dig, tarp, ding, dud, flick, fly, fold, geiger, hum, klaxon, pool, splash, smash):
    if not _only or f.__name__ in _only: f(); print("ok", f.__name__)
