"""SCP-092's sounds. song092.wav: an ORIGINAL 1970s soul-pop pastiche (no real band, no real song) - four-on-the-floor kick,
backbeat snare, sixteenth hats, a walking bass, electric-piano seventh chords, a brass stab line and a wordless lead - about
74 seconds (the article's 74 minutes, compressed). wow092.wav: "Wow, that was real cool." sneeze092_0..2, cry092 (an infant's
cry, loopable), wind092 (Himalia's thin icy wind, loopable).
Run with plain python: python tools/annex_assets/sfx092.py
"""
import os
import numpy as np
from sfx084 import speak, bandpass, save as save084, SR, OUT

rng = np.random.default_rng(92)


def save(name, x, peak=0.85):
    save084(name, x / max(1e-6, np.max(np.abs(x))) * peak)


def note(f, dur, kind="ep"):
    n = int(SR * dur); t = np.arange(n) / SR
    if kind == "ep":      # Rhodes-ish: sine + bell partial, quick decay
        x = np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * f * 2 * t) * np.exp(-t * 6) + 0.15 * np.sin(2 * np.pi * f * 7.1 * t) * np.exp(-t * 20)
        return x * np.exp(-t * 2.2)
    if kind == "bass":
        x = np.tanh(2.2 * np.sin(2 * np.pi * f * t)) * np.exp(-t * 3)
        return x * np.minimum(1, t * 200)
    if kind == "brass":   # a saw stack, filtered, quick swell
        x = sum(((f * k * t) % 1 * 2 - 1) / k for k in (1, 1.004, 0.996))
        return bandpass(x, 200, 2600) * np.minimum(1, t * 30) * np.exp(-t * 4)
    if kind == "lead":    # wordless "ooh": vibrato sine with a formant
        vib = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * t)
        x = np.sin(2 * np.pi * np.cumsum(f * vib) / SR) + 0.25 * np.sin(2 * np.pi * np.cumsum(2 * f * vib) / SR)
        return x * np.minimum(1, t * 12) * np.minimum(1, (dur - t) * 12)


def mtof(m): return 440 * 2 ** ((m - 69) / 12)


def song():
    bpm = 104; beat = 60 / bpm; bars = int(74 / (beat * 4)) + 1
    total = int(SR * bars * 4 * beat) + SR
    mix = np.zeros(total)
    def put(x, at, g=1.0):
        s = int(at * SR); e = min(total, s + len(x)); mix[s:e] += x[:e - s] * g
    # I - vi - ii - V in F: Fmaj7, Dm7, Gm7, C7 (one bar each)
    prog = [(53, [57, 60, 64, 65]), (50, [53, 57, 60, 62]), (55, [58, 62, 65, 67]), (48, [52, 55, 58, 60])]
    kick = np.sin(2 * np.pi * np.cumsum(np.linspace(110, 45, int(SR * 0.18))) / SR) * np.exp(-np.arange(int(SR * 0.18)) / (SR * 0.05))
    snare = bandpass(rng.normal(0, 1, int(SR * 0.16)), 900, 7000) * np.exp(-np.arange(int(SR * 0.16)) / (SR * 0.04))
    hat = bandpass(rng.normal(0, 1, int(SR * 0.04)), 6000, 12000) * np.exp(-np.arange(int(SR * 0.04)) / (SR * 0.008))
    melody = [72, 74, 77, 74, 72, 69, 70, 72, 74, 72, 69, 67, 65, 67, 69, 72]
    for b in range(bars):
        t0 = b * 4 * beat
        root, chord = prog[b % 4]
        intro = b < 2
        for q in range(4):
            put(kick, t0 + q * beat, 0.9)
            if q in (1, 3) and not intro: put(snare, t0 + q * beat, 0.55)
            for s in range(4): put(hat, t0 + q * beat + s * beat / 4, 0.18 if s % 2 else 0.28)
        # electric piano: chord on 1, off-beat stab on the "and" of 2
        for m in chord: put(note(mtof(m), beat * 1.8), t0, 0.12); put(note(mtof(m), beat * 0.6), t0 + beat * 1.5, 0.08)
        if not intro:
            # walking bass: root, fifth, octave, approach
            for q, m in enumerate([root - 12, root - 5, root, root - 1 if b % 4 != 3 else root + 1]):
                put(note(mtof(m), beat * 0.9, "bass"), t0 + q * beat, 0.45)
        if b >= 4 and b % 2 == 1:
            for m in chord[1:]: put(note(mtof(m + 12), beat * 0.5, "brass"), t0 + beat * 3.5, 0.10)
        if b >= 6 and (b // 8) % 2 == 0:
            for k in range(2):
                m = melody[(b * 2 + k) % len(melody)]
                put(note(mtof(m), beat * 1.9, "lead"), t0 + k * 2 * beat, 0.16)
    mix = mix[:int(SR * 74)]
    n = len(mix); fade = int(SR * 3)
    mix[-fade:] *= np.linspace(1, 0, fade)
    mix[:int(SR * 0.5)] *= np.linspace(0, 1, int(SR * 0.5))
    # a little warmth and tape hiss
    mix = np.tanh(mix * 1.6) + bandpass(rng.normal(0, 1, n), 3000, 9000) * 0.004
    return mix


def tmp(name): return os.path.join(OUT, name)


def wow():
    v = speak("David", "Wow, that was real cool.", tmp("_wow.wav"), -1); os.remove(tmp("_wow.wav"))
    return v


def sneeze(k):
    v = speak("David" if k != 1 else "Zira", "Ah. Ah. Choo", tmp("_sn.wav"), 2); os.remove(tmp("_sn.wav"))
    burst = bandpass(rng.normal(0, 1, int(SR * 0.25)), 600, 6000) * np.exp(-np.arange(int(SR * 0.25)) / (SR * 0.06))
    out = np.concatenate([v, np.zeros(int(SR * 0.1))])
    s = len(v) - int(SR * 0.3)
    out[s:s + len(burst)] += burst * 0.6
    return out


def cry():
    n = int(SR * 6); t = np.arange(n) / SR
    out = np.zeros(n)
    for s0, d in [(0.1, 1.1), (1.5, 0.9), (2.7, 1.4), (4.4, 1.2)]:
        k = np.arange(int(SR * d)); tt = k / SR
        f = 420 + 120 * np.sin(np.pi * tt / d) - 60 * tt
        w = np.sin(2 * np.pi * np.cumsum(f) / SR)
        w = np.tanh(3 * w) * np.sin(np.pi * tt / d) ** 0.5
        w = bandpass(w, 300, 4000) * (1 + 0.3 * np.sin(2 * np.pi * 7 * tt))
        s = int(s0 * SR); out[s:s + len(w)] += w
    return out


def wind():
    n = int(SR * 10); t = np.arange(n) / SR
    x = bandpass(rng.normal(0, 1, n), 300, 2500) * (0.6 + 0.4 * np.sin(2 * np.pi * t / 5))
    fade = int(SR * 0.5)
    x[:fade] = x[:fade] * np.linspace(0, 1, fade) + x[-fade:] * np.linspace(1, 0, fade)
    return x[:-fade]


if __name__ == "__main__":
    save("song092.wav", song(), 0.8)
    save("wow092.wav", wow())
    for k in range(3): save(f"sneeze092_{k}.wav", sneeze(k))
    save("cry092.wav", cry())
    save("wind092.wav", wind(), 0.6)
    print("sfx092 done")
