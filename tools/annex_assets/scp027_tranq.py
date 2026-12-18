"""SCP-027's tranquilizer pistol (user 2026-12-11: its own first-person model, darts as ammunition):
tranq027_fire.wav - a CO2 dart pistol: a sharp pneumatic pfft with the hammer's clack;
tranq027_load.wav - a dart pushed into the breech and the bolt snapped shut.
Run: python tools/annex_assets/scp027_tranq.py
"""
import os, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
SR = 44100
r = np.random.default_rng(27)


def save(name, x):
    x = x / (np.abs(x).max() + 1e-9) * 0.85
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def t(sec): return np.arange(int(SR * sec)) / SR


def lowpass(x, k): return np.convolve(x, np.ones(k) / k, "same")


def click(sec, freq, decay, amp=1.0):
    tt = t(sec)
    n = r.normal(0, 1, len(tt)) * np.exp(-tt / decay)
    ring = np.sin(2 * np.pi * freq * tt) * np.exp(-tt / (decay * 1.5))
    return amp * (n * 0.6 + ring * 0.5)


def place(buf, x, at):
    i = int(at * SR); buf[i:i + len(x)] += x[:len(buf) - i]


# fire: hammer clack, then a burst of gas (bright, fast decay) with a little low thump
fire = np.zeros(int(SR * 0.45))
place(fire, click(0.03, 3200, 0.004, 0.7), 0.0)
tt = t(0.35)
gas = r.normal(0, 1, len(tt))
gas = gas - lowpass(gas, 6) * 0.7                     # hiss: keep the highs
env = np.minimum(1, tt / 0.003) * np.exp(-tt / 0.06)
place(fire, gas * env * 0.9, 0.006)
place(fire, np.sin(2 * np.pi * 110 * t(0.12)) * np.exp(-t(0.12) / 0.03) * 0.5, 0.006)
place(fire, click(0.05, 1800, 0.01, 0.35), 0.09)       # the slide/bolt settling
save("tranq027_fire.wav", fire)

# load: a soft dart slide, a detent click, the bolt snapping shut
load = np.zeros(int(SR * 0.6))
tt = t(0.18)
slide = lowpass(r.normal(0, 1, len(tt)), 3) * np.sin(np.pi * tt / 0.18) * 0.25
place(load, slide, 0.02)
place(load, click(0.03, 2600, 0.003, 0.5), 0.2)
place(load, click(0.06, 1500, 0.008, 1.0), 0.38)
save("tranq027_load.wav", load)
print("wrote tranq027_fire.wav, tranq027_load.wav")
