"""SCP-082 "Fernand"'s sounds (game/assets/annex/).

hum082_0..3: a big man humming to himself as he walks - a low voice (~110-150 Hz) with a nasal "mmm" formant,
slightly off-key and wobbling, a few bars of an old French tune each (folk melodies in the public domain: "Au clair
de la lune" and "Frere Jacques"). chomp082: the grab - a wet tearing bite and a crunch. Run: python tools/annex_assets/sfx082.py
"""
import sys
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SR = 44100


def bandpass(x, lo, hi):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    g = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * g, len(x))


def write(name, x):
    x = x / (np.max(np.abs(x)) + 1e-9) * 0.85
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def hum(phrases, rng, base=110.0):
    """A big man humming to himself (user 2026-12-17: "nuance his humming more"). phrases: lists of (semitones above
    base, beats). Legato: one continuous voice gliding from note to note (no gaps), timing a little uneven, the pitch
    drifting slowly off-key, vibrato coming in on held notes; each phrase swells and fades; the mouth opens now and
    then from a closed "mmm" toward an "hmm"/"ahm"; a breath between phrases, and sometimes a pleased "hm-hm" at the end."""
    beat = 0.40 * rng.uniform(0.92, 1.1)
    f0s, amps, opens = [], [], []
    drift = 0.0
    for pi_, notes in enumerate(phrases):
        tot = sum(b for _, b in notes)
        pos = 0.0
        for j, (semi, beats) in enumerate(notes):
            n = int(SR * beat * beats * rng.uniform(0.88, 1.15))
            t = np.arange(n) / SR
            drift += rng.uniform(-0.06, 0.06)
            f = base * 2 ** ((semi + drift + rng.uniform(-0.18, 0.18)) / 12)
            held = np.clip((t - 0.25) / 0.3, 0, 1)                   # vibrato only on notes held past a quarter second
            f = f * (1 + 0.014 * held * np.sin(2 * np.pi * rng.uniform(4.6, 5.6) * t))
            f0s.append(np.full(n, 1.0) * f)
            u = (pos + np.arange(n) / n * beats) / tot              # where in the phrase
            swell = 0.55 + 0.45 * np.sin(np.pi * np.clip(u * 1.1, 0, 1)) ** 0.7
            accent = 1 + 0.18 * np.exp(-t * 12) * (1 if j % 2 == 0 else 0.5)
            amps.append(swell * accent * rng.uniform(0.85, 1.05))
            o = rng.uniform(0, 1) ** 2 * (0.9 if beats >= 2 else 0.5)    # the mouth opening a little on some notes
            opens.append(np.full(n, o))
            pos += beats
        # the end of a phrase: a breath (silence in the voice, a soft intake of air)
        gap = int(SR * rng.uniform(0.35, 0.6))
        f0s.append(np.full(gap, f0s[-1][-1])); amps.append(np.zeros(gap)); opens.append(np.zeros(gap))
    f0 = np.concatenate(f0s); amp = np.concatenate(amps); op = np.concatenate(opens)
    # glide between notes (portamento ~60 ms) and smooth the dynamics so notes run into each other
    def smooth(x, ms):
        k = max(1, int(SR * ms / 1000)); w = np.hanning(2 * k + 1); w /= w.sum()
        return np.convolve(np.pad(x, k, mode="edge"), w, mode="valid")
    f0 = smooth(f0, 60); amp = smooth(amp, 45); op = smooth(op, 120)
    ph = 2 * np.pi * np.cumsum(f0) / SR
    src = sum(np.sin(k * ph) / k ** 1.25 for k in range(1, 16)) * (1 + 0.03 * rng.standard_normal(len(ph)))
    closed = bandpass(src, 80, 700) + 0.25 * bandpass(src, 1900, 3000)             # "mmm": lips shut, nasal
    opened = bandpass(src, 90, 1300) * 0.8 + 0.5 * bandpass(src, 2200, 3200)       # "hmm/ahm": brighter
    voice = (closed * (1 - op) + opened * op) * amp
    # breaths: soft airy noise in each silent gap
    air = bandpass(rng.standard_normal(len(voice)), 400, 3500)
    breath = smooth((amp < 0.05).astype(float), 80) * 0.035
    out = voice + air * breath + bandpass(rng.standard_normal(len(voice)), 300, 2000) * 0.006
    if rng.uniform() < 0.7:   # a pleased little "hm-hm" to finish
        for k in range(2):
            n = int(SR * 0.16); t = np.arange(n) / SR
            ph2 = 2 * np.pi * np.cumsum(base * 0.9 * (1 - 0.15 * t / t[-1]) * np.ones(n)) / SR
            hm = bandpass(sum(np.sin(m * ph2) / m ** 1.25 for m in range(1, 12)), 80, 700) * np.sin(np.pi * t / t[-1]) ** 0.8 * 0.7
            out = np.concatenate([out, hm, np.zeros(int(SR * 0.09))])
    return np.concatenate([np.zeros(int(SR * 0.05)), out, np.zeros(int(SR * 0.1))])


def chomp(rng):
    n = int(SR * 1.2)
    t = np.arange(n) / SR
    tear = bandpass(rng.standard_normal(n), 200, 2500) * np.exp(-((t - 0.25) / 0.12) ** 2) * 1.5
    crunch = np.zeros(n)
    for k in range(7):
        i = int(SR * (0.45 + k * 0.06 + rng.uniform(0, 0.03)))
        crunch[i:i + 600] += rng.uniform(0.6, 1) * np.exp(-np.arange(600) / 90) * rng.choice([-1, 1])
    crunch = bandpass(crunch, 400, 6000) * 3
    thud = np.sin(2 * np.pi * 70 * t) * np.exp(-((t - 0.05) / 0.05) ** 2)
    return tear + crunch + thud


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(82)
    # public-domain French folk tunes, a phrase or two each
    clair = [[(10, 1), (10, 1), (10, 1), (12, 1), (14, 2), (12, 2)], [(10, 1), (14, 1), (12, 1), (12, 1), (10, 3)]]
    jacques = [[(8, 1), (10, 1), (12, 1), (8, 1), (8, 1), (10, 1), (12, 1), (8, 1)], [(12, 1), (13, 1), (15, 2), (12, 1), (13, 1), (15, 2)]]
    # Alouette: G A B B - A G A B G D
    alouette = [[(5, 1), (7, 0.5), (9, 0.5), (9, 1), (9, 1)], [(7, 0.5), (5, 0.5), (7, 0.5), (9, 0.5), (5, 1), (0, 1)]]
    # Il etait une bergere (opening)
    bergere = [[(7, 1), (7, 1), (7, 1), (9, 1), (11, 2), (9, 2)], [(7, 1), (11, 1), (9, 1), (9, 1), (7, 2)]]
    write("hum082_0.wav", hum(clair, rng))
    write("hum082_1.wav", hum(jacques, rng, 98.0))
    write("hum082_2.wav", hum(alouette, rng, 104.0))
    write("hum082_3.wav", hum(bergere, rng, 100.0))
    write("chomp082.wav", chomp(rng))
    print("wrote hum082_0..3, chomp082 to", OUT.resolve())


if __name__ == "__main__":
    main()
