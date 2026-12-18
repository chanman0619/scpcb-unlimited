"""SCP-030's workbench sounds (game/assets/annex): Ariel making something by hand (user 2026-12-11: "it should
sound like he is making something", not like SCP-914's machine). Synthesised: small hammer taps on metal,
a file rasping, tools set down, a glass vial clinking, a cork, thread drawn through cloth, a pleased hum.

Run with plain python (numpy only): python tools/annex_assets/scp030_sfx.py
"""
import os, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
SR = 44100
r = np.random.default_rng(30)


def save(name, x):
    x = x / (np.abs(x).max() + 1e-9) * 0.8
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def t(sec): return np.arange(int(SR * sec)) / SR


def env(n, a, d): x = np.arange(n) / SR; return np.minimum(1, x / max(a, 1e-4)) * np.exp(-x / d)


def ping(freqs, dur, decay, amp=1.0):
    x = t(dur); y = sum(np.sin(2 * np.pi * f * x) * np.exp(-x / (decay * (1 + i * 0.3))) / (i + 1) for i, f in enumerate(freqs))
    click = r.normal(0, 1, len(x)) * np.exp(-x / 0.002)
    return amp * (y + 0.6 * click)


def place(buf, s, at):
    i = int(at * SR); buf[i:i + len(s)] += s[:len(buf) - i]


def hammer():
    """tink-tink-tink on a little anvil, irregular, a few with the head bouncing"""
    buf = np.zeros(int(SR * 2.4)); at = 0.05
    for k in range(7):
        f0 = r.uniform(2100, 2600)
        place(buf, ping([f0, f0 * 2.76, f0 * 5.4], 0.35, 0.05, r.uniform(0.6, 1)), at)
        if r.random() < 0.4: place(buf, ping([f0 * 1.02, f0 * 2.8], 0.15, 0.02, 0.3), at + 0.06)
        at += r.uniform(0.22, 0.38)
    return buf


def rasp():
    """a fine file drawn over metal: filtered noise strokes"""
    buf = np.zeros(int(SR * 2.0)); at = 0.05
    for k in range(5):
        n = int(SR * r.uniform(0.22, 0.32)); x = r.normal(0, 1, n)
        x = np.diff(np.concatenate([[0], x])) * (np.sin(np.linspace(0, np.pi, n)) ** 0.6)   # bright, stroke-shaped
        x *= 1 + 0.6 * np.sin(2 * np.pi * r.uniform(90, 140) * np.arange(n) / SR)          # the teeth
        place(buf, x * 0.5, at); at += n / SR + r.uniform(0.08, 0.16)
    return buf


def clink():
    """tools set down on wood, a glass vial knocked"""
    buf = np.zeros(int(SR * 1.4))
    place(buf, ping([900, 1700], 0.2, 0.03, 0.7), 0.05)               # a small tool on the desk
    place(buf, ping([3200, 6900, 9100], 0.6, 0.12, 0.5), 0.45)        # glass
    place(buf, ping([3150, 6800], 0.4, 0.08, 0.3), 0.62)
    x = r.normal(0, 1, int(SR * 0.08)) * env(int(SR * 0.08), 0.001, 0.015)
    place(buf, np.convolve(x, np.ones(30) / 30, "same") * 2, 1.0)     # a cork pushed home
    return buf


def thread():
    """thread drawn through cloth, a snip"""
    buf = np.zeros(int(SR * 1.8)); at = 0.05
    for k in range(3):
        n = int(SR * 0.4); x = r.normal(0, 1, n)
        x = np.convolve(x, np.ones(8) / 8, "same") * np.sin(np.linspace(0, np.pi, n)) ** 2
        place(buf, x * 0.4, at); at += 0.5
    place(buf, ping([4200, 7000], 0.12, 0.01, 0.6), at)                 # scissors
    place(buf, ping([4400, 7300], 0.12, 0.01, 0.5), at + 0.07)
    return buf


def done():
    """a little bell-like tap: finished"""
    return ping([1320, 2640, 3960], 1.2, 0.35, 0.6)


for name, fn in [("craft030_hammer.wav", hammer), ("craft030_rasp.wav", rasp), ("craft030_clink.wav", clink),
                 ("craft030_thread.wav", thread), ("craft030_done.wav", done)]:
    save(name, fn())
print("wrote craft030_*.wav")
