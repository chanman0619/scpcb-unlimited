"""Synthesised horse sounds for SCP-042 (game/assets/annex/*.wav): CB has no horse.

snort042_0..2.wav  a nasal snort: a burst of breath through the nostrils with the "brr" flutter of the nose
sigh042.wav        a long, slow exhale through the nose (it's tired; it won't eat)
nicker042.wav      a low, soft pulsed nicker (when you stand near it)
whinny042.wav      a whinny: a rising squeal into a falling, shaking neigh (the pleading)
hoof042_0..3.wav   a hoof set down on dry, cracked dirt: a dull thump and a crunch of grit

Run with plain python: python tools/annex_assets/horse042_sfx.py [outdir]
"""
import sys
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SR = 44100


def save(name, s, peak=0.85):
    s = np.asarray(s, np.float64)
    s = s / max(1e-9, np.abs(s).max()) * peak
    fade = min(len(s) // 10, int(SR * 0.01))
    s[:fade] *= np.linspace(0, 1, fade)
    s[-fade:] *= np.linspace(1, 0, fade)
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((s * 32767).astype(np.int16).tobytes())
    print("wrote", OUT / name, f"{len(s) / SR:.2f}s")


def bandpass(x, lo, hi):
    """FFT brick-ish band-pass with soft edges."""
    n = len(x)
    f = np.fft.rfftfreq(n, 1 / SR)
    X = np.fft.rfft(x)
    g = 1 / (1 + ((lo / np.maximum(f, 1)) ** 4)) * 1 / (1 + (f / hi) ** 4)
    return np.fft.irfft(X * g, n)


def formants(x, peaks):
    """Adds resonances (centre Hz, bandwidth Hz, gain) to a source via FFT shaping."""
    n = len(x)
    f = np.fft.rfftfreq(n, 1 / SR)
    X = np.fft.rfft(x)
    g = np.full_like(f, 0.08)
    for c, bw, a in peaks:
        g += a / (1 + ((f - c) / (bw / 2)) ** 2)
    return np.fft.irfft(X * g, n)


def env(t, attack, hold, release):
    e = np.clip(t / attack, 0, 1)
    tail = np.clip(1 - (t - attack - hold) / release, 0, 1)
    return e * np.where(t > attack + hold, tail, 1)


def snort(rng, dur=0.7, flutter=26):
    t = np.arange(int(SR * dur)) / SR
    n = rng.normal(0, 1, len(t))
    breath = bandpass(n, 250, 2600)
    # the nostrils flapping: an amplitude flutter that slows as the breath runs out
    fl = flutter * (1 - 0.35 * t / dur)
    phase = 2 * np.pi * np.cumsum(fl) / SR
    flap = 0.55 + 0.45 * np.abs(np.sin(phase)) ** 1.5
    e = env(t, 0.015, dur * 0.25, dur * 0.7) ** 1.3
    s = breath * flap * e
    # a little low "body" thump at the start
    s += 0.5 * np.sin(2 * np.pi * 95 * t) * np.exp(-30 * t)
    return s


def sigh(rng, dur=2.2):
    t = np.arange(int(SR * dur)) / SR
    n = rng.normal(0, 1, len(t))
    s = bandpass(n, 150, 1400) * env(t, 0.35, 0.5, dur - 0.85) ** 1.5
    # a faint flutter at the end as the nostrils relax
    s *= 1 + 0.25 * np.sin(2 * np.pi * 14 * t) * np.clip((t - dur * 0.6) / (dur * 0.4), 0, 1)
    return s


def voiced(f0, dur, jitter, rng, harmonics=22, tilt=1.15):
    """A glottal-ish source from an f0 curve (array over time): summed harmonics with a spectral tilt."""
    t = np.arange(int(SR * dur)) / SR
    f = f0 * (1 + jitter * rng.normal(0, 1, len(t)).cumsum() / np.sqrt(np.arange(1, len(t) + 1)) * 0.02)
    ph = 2 * np.pi * np.cumsum(f) / SR
    s = np.zeros_like(t)
    for k in range(1, harmonics + 1):
        s += np.sin(k * ph + rng.uniform(0, 6.28)) / k ** tilt
    return t, s


def nicker(rng):
    dur = 1.1
    t = np.arange(int(SR * dur)) / SR
    f0 = 105 + 15 * np.sin(np.pi * t / dur)
    _, src = voiced(f0, dur, 0.5, rng, 30, 1.0)
    # pulsed: ~11 pulses a second, the throat rattling
    puls = (0.5 + 0.5 * np.sin(2 * np.pi * 11 * t)) ** 3
    s = formants(src * puls, [(450, 260, 1.0), (1100, 400, 0.6), (2400, 600, 0.25)])
    s *= env(t, 0.05, 0.6, 0.45)
    s += 0.15 * bandpass(rng.normal(0, 1, len(t)), 300, 2000) * env(t, 0.05, 0.6, 0.45)
    return s


def whinny(rng):
    # 1) a rising squeal, 2) the high bray held with a shake, 3) a falling, pulsing tail into a snort
    d1, d2, d3 = 0.25, 0.45, 0.9
    dur = d1 + d2 + d3
    t = np.arange(int(SR * dur)) / SR
    f0 = np.where(t < d1, 520 + (980 - 520) * np.clip(t / d1, 0, 1) ** 0.6,
         np.where(t < d1 + d2, 980 + 40 * np.sin(2 * np.pi * 7 * t),
                  980 - (980 - 380) * np.clip((t - d1 - d2) / d3, 0, 1) ** 0.8))
    # the tail shakes: a strong ~9 Hz pitch and amplitude tremolo
    tail = np.clip((t - d1 - d2) / 0.1, 0, 1)
    f0 = f0 * (1 + 0.06 * tail * np.sin(2 * np.pi * 9 * t))
    _, src = voiced(f0, dur, 1.0, rng, 18, 1.25)
    trem = 1 - 0.45 * tail * (0.5 + 0.5 * np.sin(2 * np.pi * 9 * t))
    s = formants(src * trem, [(1300, 500, 1.0), (2600, 700, 0.6), (3800, 900, 0.25), (700, 300, 0.4)])
    s *= env(t, 0.04, dur - 0.5, 0.46)
    s += 0.12 * bandpass(rng.normal(0, 1, len(t)), 800, 5000) * env(t, 0.04, dur - 0.5, 0.46)
    out = np.concatenate([s, np.zeros(int(SR * 0.05)), 0.7 * snort(rng, 0.45, 30)])
    return out


def hoof(rng):
    dur = 0.32
    t = np.arange(int(SR * dur)) / SR
    f = 70 + rng.uniform(-8, 12)
    thump = np.sin(2 * np.pi * f * t * (1 - 0.25 * t / dur)) * np.exp(-24 * t)
    thump += 0.5 * np.sin(2 * np.pi * f * 2.6 * t) * np.exp(-45 * t)
    grit = bandpass(rng.normal(0, 1, len(t)), 1200, 7000) * np.exp(-38 * t) * 0.35
    crackle = np.zeros_like(t)
    for _ in range(rng.integers(5, 11)):
        i = int(rng.uniform(0.004, 0.1) * SR)
        crackle[i:i + 30] += rng.normal(0, 1, 30) * np.exp(-np.arange(30) / 6) * rng.uniform(0.2, 0.6)
    return thump + grit + bandpass(crackle, 2000, 9000)


def main():
    rng = np.random.default_rng(42)
    for i, (d, fl) in enumerate([(0.7, 26), (0.55, 32), (0.9, 22)]):
        save(f"snort042_{i}.wav", snort(rng, d, fl), 0.7)
    save("sigh042.wav", sigh(rng), 0.55)
    save("nicker042.wav", nicker(rng), 0.6)
    save("whinny042.wav", whinny(rng), 0.8)
    for i in range(4):
        save(f"hoof042_{i}.wav", hoof(rng), 0.7)


if __name__ == "__main__":
    main()
