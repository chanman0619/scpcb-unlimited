"""SCP-090 solved (user 2026-12-17: "a loud snapping noise" with the flash): snap090.wav, a single sharp crack, as of
reality snapping shut, with a short deep thump under it and a brief ringing tail. Normalised to near full scale.
Run: python snap090.py
"""
from pathlib import Path
import wave

import numpy as np

OUT = Path(__file__).parent / "../../game/assets/annex/snap090.wav"
SR = 44100
rng = np.random.default_rng(90)
t = np.arange(int(SR * 1.6)) / SR

crack = rng.normal(0, 1, t.size) * np.exp(-t / 0.012)               # the snap itself: a broadband click
crack = np.convolve(crack, [1, -0.85], "same")                        # brighter
thump = np.sin(2 * np.pi * (70 * t - 40 * t * t)) * np.exp(-t / 0.12) # the deep body of it
ring = sum(np.sin(2 * np.pi * f * t + p) * a for f, p, a in ((1870, 0.3, 1), (2633, 1.1, 0.6), (3911, 2.0, 0.4))) * np.exp(-t / 0.35) * 0.12
air = rng.normal(0, 1, t.size) * np.exp(-t / 0.5) * 0.05              # what's left in the silence
s = crack * 1.0 + thump * 0.9 + ring + air
s *= np.clip(t / 0.0004, 0, 1)
s = np.tanh(s * 2.2)
s = s / np.abs(s).max() * 0.98
with wave.open(str(OUT), "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((s * 32767).astype(np.int16).tobytes())
print(f"wrote {OUT.name} {t[-1]:.1f}s peak {np.abs(s).max():.2f}")
