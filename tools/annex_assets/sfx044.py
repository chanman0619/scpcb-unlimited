"""SCP-044's shot (game/assets/annex/cannon044.wav): CB has no artillery.

A railway howitzer firing in a concrete bay at the mouth of a freight tunnel: the supersonic crack, a huge low thump,
the barrel ringing, the shock rolling away down the tunnel as a long rumble with slap-back echoes off the bay walls,
and grit and debris pattering down after.

Run with plain python: python tools/annex_assets/sfx044.py [outdir]
"""
import sys
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SR = 44100


def lowpass(x, fc):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) / (1 + (f / fc) ** 4), len(x))


def bandpass(x, lo, hi):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    g = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * g, len(x))


def main():
    rng = np.random.default_rng(44)
    dur = 8.0
    n = int(SR * dur)
    t = np.arange(n) / SR
    s = np.zeros(n)
    # the crack: a few ms of broadband noise, very hard
    crack = rng.normal(0, 1, n) * np.exp(-t / 0.006)
    s += 1.4 * crack
    # the thump: a falling sub-bass pressure wave
    f = 55 * np.exp(-t / 0.5) + 28
    s += 2.2 * np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.45) * np.minimum(1, t / 0.003)
    # the body of the blast: low noise swelling then dying
    s += 1.6 * lowpass(rng.normal(0, 1, n), 260) * np.exp(-t / 0.7) * np.minimum(1, t / 0.01)
    # the explosion itself (user 2026-12-13: "more explosiony"): a roaring fireball of broadband noise that blooms over
    # the first few hundred ms and rolls on, with crackle (sharp random pops) riding on it and a second deep whump
    roar_env = np.clip(t / 0.03, 0, 1) * (0.55 * np.exp(-t / 0.35) + 0.45 * np.exp(-t / 1.6))
    roar = bandpass(rng.normal(0, 1, n), 60, 2600) * roar_env
    roar *= 1 + 0.5 * lowpass(rng.normal(0, 1, n), 8) / 0.05   # the roar surges and churns
    s += 1.5 * roar / np.abs(roar).max() * 2.0
    pops = np.zeros(n)
    for _ in range(420):
        tt = rng.exponential(0.6) + 0.02
        i = int(tt * SR)
        m = int(rng.uniform(20, 160))
        if i + m < n:
            pops[i:i + m] += rng.normal(0, 1, m) * np.exp(-np.arange(m) / (m / 6)) * rng.uniform(0.3, 1.0) * np.exp(-tt / 1.0)
    s += 0.9 * bandpass(pops, 400, 9000)
    k2 = int(0.05 * SR)
    whump = np.zeros(n)
    f2 = 40 * np.exp(-t / 0.6) + 22
    whump[k2:] = (np.sin(2 * np.pi * np.cumsum(f2) / SR) * np.exp(-t / 0.9))[: n - k2]
    s += 1.8 * whump
    # the barrel ringing: a few inharmonic metal modes, slow decay
    for fr, a, d in [(87, 0.25, 1.8), (231, 0.15, 1.2), (412, 0.08, 0.9), (690, 0.05, 0.7)]:
        s += a * np.sin(2 * np.pi * fr * t + rng.uniform(0, 6.28)) * np.exp(-t / d) * np.minimum(1, t / 0.02)
    # the tunnel: a long rumble rolling away
    rumble = lowpass(rng.normal(0, 1, n), 120) * (np.exp(-t / 2.8) * np.clip((t - 0.15) / 0.4, 0, 1))
    s += 1.1 * rumble
    # slap-back echoes off the bay walls and the blast door far down the tunnel
    dry = s.copy()
    for delay, g, fc in [(0.09, 0.5, 2500), (0.17, 0.35, 1800), (0.31, 0.3, 1200), (0.62, 0.22, 700), (1.1, 0.15, 400)]:
        k = int(delay * SR)
        s[k:] += g * lowpass(dry, fc)[: n - k]
    # debris and grit pattering down from the roof
    grit = np.zeros(n)
    for _ in range(260):
        i = int(rng.uniform(0.4, 4.5) * SR)
        m = int(rng.uniform(40, 400))
        if i + m < n:
            grit[i:i + m] += rng.normal(0, 1, m) * np.exp(-np.arange(m) / (m / 5)) * rng.uniform(0.05, 0.4) * np.exp(-(i / SR - 0.4) / 2.5)
    s += bandpass(grit, 900, 8000)
    s = np.tanh(s * 1.3)   # the mic overloads: a hard, saturated blast
    s = s / np.abs(s).max() * 0.95
    fade = int(SR * 0.4)
    s[-fade:] *= np.linspace(1, 0, fade)
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / "cannon044.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((s * 32767).astype(np.int16).tobytes())
    print("wrote", OUT / "cannon044.wav", f"{dur:.1f}s")


if __name__ == "__main__":
    main()
