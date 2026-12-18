"""The facility tram's ride (user 2026-12-17: the tram is a teleport behind a fade): tramride.wav, ~5.5 s - the doors'
thump, the traction motor winding up, wheels clacking over rail joints, a long run, the brakes squealing it to a stop.
Run: python tramride.py
"""
from pathlib import Path
import wave

import numpy as np

OUT = Path(__file__).parent / "../../game/assets/annex/tramride.wav"
SR = 44100
rng = np.random.default_rng(17)
T = 5.6
t = np.arange(int(SR * T)) / SR


def env(a, b, rise=0.3, fall=0.3):
    e = np.clip((t - a) / rise, 0, 1) * np.clip((b - t) / fall, 0, 1)
    return e


speed = np.interp(t, [0, 0.5, 2.0, 4.0, 5.0, 5.6], [0, 0, 1, 1, 0.15, 0])
phase = np.cumsum(220 + 380 * speed) / SR
motor = (np.sin(2 * np.pi * phase) * 0.25 + np.sin(4 * np.pi * phase) * 0.1) * np.clip(speed * 1.4, 0, 1)
rumble = np.convolve(rng.normal(0, 1, t.size), np.ones(220) / 220, "same") * 2.2 * (0.25 + speed)
clack = np.zeros(t.size)
pos = np.cumsum(speed) / SR * 14.0          # metres travelled
for k in range(1, int(pos[-1] / 1.8) + 1):  # a joint every 1.8 m, two bogies
    for off in (0.0, 0.11):
        i = np.searchsorted(pos, k * 1.8 + off * 18)
        if 0 < i < t.size - 3000:
            n = np.arange(3000)
            clack[i:i + 3000] += rng.normal(0, 1, 3000) * np.exp(-n / 260) * 0.5
squeal = np.sin(2 * np.pi * (2900 + 120 * np.sin(2 * np.pi * 7 * t)) * t) * env(4.0, 5.3, 0.25, 0.4) * 0.12
thump = np.zeros(t.size)
for at in (0.15,):
    i = int(at * SR); n = np.arange(9000)
    thump[i:i + 9000] += np.sin(2 * np.pi * 60 * n / SR) * np.exp(-n / 1800) * 0.8
s = motor + rumble + clack + squeal + thump
s *= np.clip(t / 0.02, 0, 1) * np.clip((T - t) / 0.3, 0, 1)
s = np.tanh(s * 1.2)
s = s / np.abs(s).max() * 0.9
with wave.open(str(OUT), "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((s * 32767).astype(np.int16).tobytes())
print(f"wrote {OUT.name} {T}s")
