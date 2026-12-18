"""SCP-026's stairwell doors (user 2026-12-11: "need to sound less like a metal door and more like a push door"):
a school push-bar door - the bar's spring-loaded latch clacks in, the door's weight sighs on its hinge and the
air moves; then the closer brings it back with a muffled wooden thump and the latch clicks home.
door026_open.wav / door026_close.wav. Run: python tools/annex_assets/scp026_door.py
"""
import os, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
SR = 44100
r = np.random.default_rng(26)


def save(name, x):
    x = x / (np.abs(x).max() + 1e-9) * 0.85
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def lowpass(x, k): return np.convolve(x, np.ones(k) / k, "same")


def t(sec): return np.arange(int(SR * sec)) / SR


def click(sec, bright, decay):
    """A short mechanical click: a noise tick through a small resonance."""
    tt = t(sec); n = r.normal(0, 1, len(tt)) * np.exp(-tt / decay)
    if bright: n = n - lowpass(n, 4)
    return n


def knock(sec, f0, decay):
    """A muffled wooden body thump: a low decaying tone with its overtone and a soft noise edge."""
    tt = t(sec)
    tone = (np.sin(2 * np.pi * f0 * tt) + 0.45 * np.sin(2 * np.pi * f0 * 2.3 * tt) + 0.2 * np.sin(2 * np.pi * f0 * 3.9 * tt)) * np.exp(-tt / decay)
    edge = lowpass(r.normal(0, 1, len(tt)), 12) * np.exp(-tt / (decay * 0.4)) * 0.6
    return tone + edge


def place(buf, x, at):
    i = int(SR * at); buf[i:i + len(x)] += x[:len(buf) - i]


def air(sec, rise, fall):
    """The door's swing pushing air: soft band-limited noise swelling and fading."""
    tt = t(sec); n = lowpass(r.normal(0, 1, len(tt)), 40) - lowpass(r.normal(0, 1, len(tt)), 400)
    env = np.minimum(tt / rise, 1) * np.exp(-np.maximum(tt - rise, 0) / fall)
    return n * env


def hinge(sec):
    """A short dry hinge groan: a wavering low band of rasp."""
    tt = t(sec)
    f = 140 + 40 * np.sin(2 * np.pi * 2.3 * tt) + 25 * tt
    ph = 2 * np.pi * np.cumsum(f) / SR
    saw = (ph / (2 * np.pi)) % 1 * 2 - 1
    rasp = lowpass(saw * (0.6 + 0.4 * r.random(len(tt))), 6)
    return rasp * np.sin(np.pi * np.clip(tt / sec, 0, 1)) ** 1.5


# open: bar pressed (clack + latch bolt withdrawing), a beat of weight, the swing
o = np.zeros(int(SR * 1.3))
place(o, click(0.05, True, 0.006) * 0.9, 0.0)            # the push bar bottoming out
place(o, click(0.08, False, 0.015) * 0.7, 0.025)         # the latch bolt drawing back
place(o, knock(0.25, 210, 0.05) * 0.35, 0.03)            # the hand's weight on the leaf
place(o, hinge(0.55) * 0.22, 0.12)                       # the hinge
place(o, air(1.0, 0.25, 0.35) * 0.9, 0.08)               # the swing's air
save("door026_open.wav", o)

# close: the closer drags it home, a muffled thump into the stop, the latch clicks
c = np.zeros(int(SR * 1.2))
place(c, air(0.7, 0.35, 0.2) * 0.7, 0.0)
place(c, hinge(0.4) * 0.15, 0.1)
place(c, knock(0.6, 95, 0.12) * 1.0, 0.48)               # the leaf into its stop
place(c, knock(0.3, 230, 0.04) * 0.35, 0.48)
place(c, click(0.04, True, 0.005) * 0.6, 0.52)           # the latch
place(c, click(0.05, False, 0.01) * 0.4, 0.55)
save("door026_close.wav", c)
print("door026_open.wav, door026_close.wav")
