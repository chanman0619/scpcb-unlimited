"""Sounds for the 125-135 round, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx125.py"""
import sys
import numpy as np
_only, sys.argv = sys.argv[1:], [sys.argv[0], "-"]
from sfx101 import R, band, t, env, save, put
rng = np.random.default_rng(125)
U = rng.uniform

def hits(n, times, lo, hi, d, amp=1.0, a=0.001):
    x = np.zeros(n)
    for at in times: m = int(R * d * 6); put(x, at, band(m, lo, hi, -0.2) * env(m, a, d) * amp * U(0.6, 1))
    return x
def ring(L, fs, d):
    tt = t(L); return sum(np.sin(2 * np.pi * f * tt + i) * np.exp(-tt / (d / (1 + i * 0.5))) / (1 + i * 0.6) for i, f in enumerate(fs))
def formant(src, fs):         # a throat: resonances over a source, in the frequency domain
    n = len(src); S = np.fft.rfft(src); f = np.fft.rfftfreq(n, 1 / R); g = np.zeros(len(f)) + 0.02
    for c, w, a in fs: g += a / (1 + ((f - c) / w) ** 2)
    return np.fft.irfft(S * g, n)
def voice(f0, L, breath=0.1): # f0: array of pitches spread over L seconds
    tt = t(L); f = np.interp(tt / L, np.linspace(0, 1, len(f0)), f0); ph = np.cumsum(f * (1 + 0.012 * np.sin(2 * np.pi * 5.5 * tt))) / R
    return (ph % 1 - 0.5) * 2 + breath * band(len(tt), 500, 7000)
def fade(x, a=0.02, b=0.05):
    n = len(x); i = np.arange(n) / R; return x * np.minimum(1, i / a) * np.minimum(1, (n / R - i) / b)

VOW = [((800, 90, 1), (1250, 110, .6), (2600, 200, .25)), ((350, 60, 1), (2100, 150, .5), (2900, 200, .3)), ((450, 70, 1), (900, 90, .7), (2500, 200, .15)), ((550, 80, 1), (1750, 130, .55), (2600, 200, .25)), ((320, 60, 1), (750, 80, .5), (2300, 200, .1))]

def sand():
    n = R * 8; tt = np.arange(n) / R; gust = 0.6 + 0.4 * np.sin(2 * np.pi * 0.7 * tt + 1) * np.sin(2 * np.pi * 0.23 * tt); e = np.minimum(1, tt / 0.12) * np.clip((8 - tt) / 2.4, 0, 1)
    x = (band(n, 60, 700, -0.5) * 1.1 + band(n, 700, 9000, -0.25) * 0.55) * gust * e + 0.3 * band(n, 320, 520) * np.clip(gust - 0.5, 0, 1) * e; save("sand132.wav", x, 0.9)
def roll():
    n = R * 2; tt = np.arange(n) / R; save("roll131.wav", band(n, 140, 1100, -0.4) * (0.75 + 0.25 * np.sin(2 * np.pi * 9 * tt)) + 0.12 * band(n, 2000, 5000) * (np.sin(2 * np.pi * 14 * tt) > 0.7), 0.6)
def bump():
    n = int(R * 0.6); tt = np.arange(n) / R; x = band(n, 60, 700, -0.4) * env(n, 0.001, 0.05) + np.sin(2 * np.pi * (180 - 60 * tt) * tt) * env(n, 0.001, 0.07); put(x, 0.19, 0.35 * band(int(R * .1), 100, 900) * env(int(R * .1), .001, .02)); save("bump131.wav", x, 0.8)
def babble():
    for k in range(6):
        x = np.zeros(int(R * 1.9)); at = 0.02; pit = U(420, 560)
        for i in range(int(rng.integers(4, 9))):
            L = U(0.08, 0.2); p = pit * U(0.8, 1.35); y = fade(formant(voice([p, p * U(0.85, 1.3), p * U(0.8, 1.2)], L, 0.06), [(c * 1.35, w * 1.4, a) for c, w, a in VOW[int(rng.integers(5))]]), 0.012, 0.03); y /= np.abs(y).max()
            put(x, at, y); at += L + U(0.0, 0.07)
        save(f"babble131_{k}.wav", x[: int((at + 0.1) * R)], 0.6)
def hose():
    n = R * 8; tt = np.arange(n) / R; e = np.minimum(1, tt / 0.3) * np.clip((8 - tt) / 0.5, 0, 1); save("hose135.wav", (band(n, 500, 9000, -0.2) + band(n, 100, 500, -0.2) * 0.4) * (0.85 + 0.15 * np.sin(2 * np.pi * 1.3 * tt)) * e, 0.7)
def robot():
    L = 3.0; tt = t(L); f = 190 * np.clip(tt / 0.4, 0, 1) * np.clip((L - tt) / 0.5, 0, 1) + 40; ph = 2 * np.pi * np.cumsum(f) / R; e = np.minimum(1, tt / .1) * np.clip((L - tt) / .3, 0, 1); save("robot135.wav", (np.sin(ph) + 0.4 * np.sin(3 * ph) + 0.3 * np.sign(np.sin(ph * 0.5)) + 0.35 * band(len(tt), 200, 2500, -0.4)) * e, 0.55)
def hole():
    n = int(R * 0.5); tt = np.arange(n) / R; x = np.sin(2 * np.pi * np.cumsum(120 + 900 * np.exp(-tt / 0.03)) / R) * env(n, 0.001, 0.05) + band(n, 100, 2500, -0.5) * env(n, 0.002, 0.03) * 0.8; put(x, 0.09, ring(0.4, (640, 1330), 0.06) * 0.25); save("hole133.wav", x, 0.8)
def wet():
    n = int(R * 1.3); x = np.zeros(n)
    for at in np.sort(U(0, 1.0, 13)):
        tt = t(U(0.04, 0.11)); f = U(140, 420) * (1 + tt / tt[-1] * U(0.4, 1.6)); put(x, at, (np.sin(2 * np.pi * np.cumsum(f) / R) + 0.5 * band(len(tt), 300, 2600)) * np.sin(np.pi * tt / tt[-1]) * U(0.3, 1))
    save("wet127.wav", x, 0.6)
def groan():
    x = fade(formant(voice([95, 118, 104, 70], 1.3, 0.25), VOW[2]), 0.1, 0.4); save("groan127.wav", np.tanh(3 * x / np.abs(x).max()), 0.7)
    x = fade(formant(voice([420, 520, 470, 380, 430, 300], 1.5, 0.2), VOW[1]), 0.12, 0.5); save("whine127.wav", x, 0.6)
def shot():
    n = int(R * 0.45); tt = np.arange(n) / R; x = band(n, 40, 6000, -0.45) * env(n, 0.0005, 0.035) * 1.5 + np.sin(2 * np.pi * np.cumsum(60 + 260 * np.exp(-tt / 0.02)) / R) * env(n, 0.001, 0.05) + band(n, 150, 1400, -0.3) * env(n, 0.02, 0.05) * 0.6; save("shot127.wav", np.tanh(2.2 * x), 0.9)
def wheel():
    n = int(R * 4); tt = np.arange(n) / R; k = np.clip(tt / 3, 0, 1); ph = np.cumsum(3 + 70 * k ** 2) / R; x = band(n, 80, 900, -0.4) * (0.3 + 0.7 * k) * (0.7 + 0.3 * np.sin(2 * np.pi * ph)) + 0.35 * np.sin(2 * np.pi * np.cumsum(60 + 340 * k) / R) * k; save("wheel128.wav", fade(x, 0.1, 0.9), 0.7)
def kinetic():
    n = int(R * 0.5); tt = np.arange(n) / R; save("whoosh128.wav", band(n, 200, 3500, -0.4) * np.exp(-((tt - 0.13) / 0.07) ** 2), 0.8)
    x = ring(0.35, (5200, 7700), 0.05) * 0.4; put(x, 0, band(int(R * .12), 3000, 12000) * env(int(R * .12), 0.001, 0.02)); save("ping128.wav", x, 0.7)
    x = ring(0.9, (410, 930, 1710, 2680, 3900), 0.22); put(x, 0, band(int(R * .1), 500, 8000) * env(int(R * .1), 0.0005, 0.01) * 1.5); save("clang128.wav", x, 0.85)
    n = int(R * 1.2); save("rattle128.wav", hits(n, np.sort(U(0, 1.1, 60) ** 0.7), 900, 7000, 0.006, 0.8) * np.linspace(0.3, 1, n), 0.6)
def fungus():
    n = int(R * 1.4); tt = np.arange(n) / R; x = band(n, 50, 900, -0.5) * env(n, 0.002, 0.07) * 1.3 + band(n, 600, 7000, -0.3) * env(n, 0.03, 0.3) * 0.5; save("burst129.wav", x + hits(n, [0.03, 0.06, 0.11], 150, 1500, 0.02, 0.6), 0.85)
    n = int(R * 0.6); x = np.zeros(n)
    for at, L in ((0.0, 0.2), (0.3, 0.26)): m = int(R * L); put(x, at, band(m, 900, 5500, -0.2) * np.sin(np.pi * np.arange(m) / m) ** 1.5)
    save("sniff129.wav", x, 0.35)
def lady():
    for k in range(2): x = ring(0.16, (1500 + 160 * k, 2900, 4300), 0.012); put(x, 0, band(int(R * .09), 150, 1800, -0.4) * env(int(R * .09), 0.0005, 0.012) * 1.6); save(f"heel126_{k}.wav", x, 0.6)
    for k in range(4):
        x = np.zeros(int(R * 1.6)); at = 0.02; p0 = U(195, 225)
        for i in range(int(rng.integers(3, 6))):
            L = U(0.12, 0.26); p = p0 * U(0.9, 1.25); y = fade(formant(voice([p, p * U(0.95, 1.12), p * 0.93], L, 0.3), VOW[int(rng.integers(5))]), 0.03, 0.07); put(x, at, y / np.abs(y).max()); at += L + U(0.01, 0.07)
        save(f"voice126_{k}.wav", x[: int((at + 0.1) * R)], 0.45)
def flit():
    tt = t(0.22); save("flit125.wav", np.sin(2 * np.pi * np.cumsum(5200 - 3600 * tt / 0.22) / R) * np.sin(np.pi * tt / 0.22) ** 2 + 0.25 * band(len(tt), 3000, 9000) * np.sin(np.pi * tt / 0.22) ** 4, 0.4)

for f in (sand, roll, bump, babble, hose, robot, hole, wet, groan, shot, wheel, kinetic, fungus, lady, flit):
    if not _only or f.__name__ in _only: f()
