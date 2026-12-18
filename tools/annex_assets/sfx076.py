"""SCP-076-2's blade sounds (game/assets/annex/):

  swing076_0..2.wav  a heavy sword cutting the air: a band of rushing noise that sweeps up in pitch and loudness as the
                     blade comes through and drops away behind it, a thin whistle off the edge riding on top.
  knife076_0..1.wav  the knife's shorter, higher, quicker swish.
  summon076.wav      the blades drawn out of nothing: a breath of air pulled in, then a long bright steel ring, as if a
                     sword had been drawn from a scabbard that isn't there.
  vanish076.wav      the blades going: a soft falling hiss, the ring dying with it.

Run: python tools/annex_assets/sfx076.py [outdir]
"""
import sys
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SR = 44100


def bandpass_sweep(x, lo0, lo1, hi0, hi1, block=512):
    """A band-pass whose edges move over the sound (block-wise FFT filtering with overlap-add)."""
    n = len(x)
    out = np.zeros(n + block)
    win = np.hanning(block * 2)
    for start in range(0, n, block):
        seg = np.zeros(block * 2)
        chunk = x[start:start + block * 2]
        seg[:len(chunk)] = chunk
        seg *= win
        t = start / max(1, n - 1)
        lo, hi = lo0 + (lo1 - lo0) * t, hi0 + (hi1 - hi0) * t
        f = np.fft.rfftfreq(block * 2, 1 / SR)
        g = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
        y = np.fft.irfft(np.fft.rfft(seg) * g, block * 2)
        out[start:start + block * 2] += y[:len(out) - start]
    return out[:n] * 0.5


def swing(seed, dur=0.42, peak=0.55, lo=(250, 900), hi=(900, 3800), whistle=1900):
    rng = np.random.default_rng(seed)
    n = int(SR * dur)
    t = np.arange(n) / SR
    # loudness: builds as the blade accelerates, peaks as it passes, falls away fast
    env = np.where(t < dur * peak, (t / (dur * peak)) ** 2.2, np.exp(-(t - dur * peak) / (dur * 0.12)))
    noise = rng.normal(0, 1, n)
    rush = bandpass_sweep(noise, lo[0], lo[1], hi[0], hi[1])
    rush /= np.max(np.abs(rush)) + 1e-9
    # the edge whistle: a narrow tone gliding up with the speed, wobbling
    f = whistle * (0.75 + 0.5 * env) * (1 + 0.01 * np.sin(2 * np.pi * 23 * t))
    ph = 2 * np.pi * np.cumsum(f) / SR
    tone = np.sin(ph) * 0.12 * env ** 1.5
    # the low body of a heavy blade moving: a soft thump of air
    body = bandpass_sweep(rng.normal(0, 1, n), 80, 140, 300, 500)
    body /= np.max(np.abs(body)) + 1e-9
    s = rush * env + tone + 0.5 * body * env ** 3
    return s / (np.max(np.abs(s)) + 1e-9) * 0.9


def summon():
    rng = np.random.default_rng(7602)
    dur = 1.6
    n = int(SR * dur)
    t = np.arange(n) / SR
    # the breath pulled in (0..0.25 s), rising
    pull_env = np.clip(t / 0.25, 0, 1) ** 2 * np.exp(-np.maximum(0, t - 0.25) / 0.03)
    pull = bandpass_sweep(rng.normal(0, 1, n), 400, 1500, 2000, 7000) * pull_env
    pull /= np.max(np.abs(pull)) + 1e-9
    # the draw: a scrape of steel on nothing (0.18..0.4 s), rising in pitch
    scr_env = np.clip((t - 0.18) / 0.05, 0, 1) * np.exp(-np.maximum(0, t - 0.36) / 0.04)
    scr = bandpass_sweep(rng.normal(0, 1, n), 2500, 4500, 5000, 9000) * scr_env
    scr /= np.max(np.abs(scr)) + 1e-9
    # the ring: inharmonic partials of a long blade, beating slightly, a long decay from 0.36 s
    ring = np.zeros(n)
    on = t >= 0.36
    tt = np.maximum(0, t - 0.36)
    for f, a, d in [(1180, 1.0, 0.9), (2930, 0.6, 0.6), (4410, 0.45, 0.45), (6870, 0.3, 0.3), (8120, 0.2, 0.22)]:
        ring += a * np.sin(2 * np.pi * f * tt + rng.uniform(0, 6)) * np.sin(2 * np.pi * (f + 3.5) * tt * 0 + 1) * np.exp(-tt / d) * (1 + 0.25 * np.sin(2 * np.pi * 4.5 * tt))
    ring *= on * np.clip(tt / 0.004, 0, 1)
    ring /= np.max(np.abs(ring)) + 1e-9
    s = 0.55 * pull + 0.45 * scr + 0.6 * ring
    return s / (np.max(np.abs(s)) + 1e-9) * 0.85


def vanish():
    rng = np.random.default_rng(7603)
    dur = 0.9
    n = int(SR * dur)
    t = np.arange(n) / SR
    env = np.clip(t / 0.03, 0, 1) * np.exp(-t / 0.28)
    hiss = bandpass_sweep(rng.normal(0, 1, n), 2000, 500, 9000, 2500) * env
    hiss /= np.max(np.abs(hiss)) + 1e-9
    ring = np.sin(2 * np.pi * 1180 * t) * np.exp(-t / 0.15) * 0.3 + np.sin(2 * np.pi * 2930 * t) * np.exp(-t / 0.1) * 0.15
    s = 0.8 * hiss + ring
    return s / (np.max(np.abs(s)) + 1e-9) * 0.6


def write(path, s):
    fade = min(len(s), int(SR * 0.01))
    s = s.copy()
    s[-fade:] *= np.linspace(1, 0, fade)
    data = (np.clip(s, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for i in range(3):
        write(OUT / f"swing076_{i}.wav", swing(7600 + i, dur=0.42 + 0.04 * i, whistle=1700 + 200 * i))
    for i in range(2):
        write(OUT / f"knife076_{i}.wav", swing(7650 + i, dur=0.24, peak=0.5, lo=(600, 1800), hi=(2500, 7000), whistle=3200 + 300 * i))
    write(OUT / "summon076.wav", summon())
    write(OUT / "vanish076.wav", vanish())
    print("wrote", OUT)
