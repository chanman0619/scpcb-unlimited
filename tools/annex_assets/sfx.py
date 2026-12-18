"""Synthesised sounds for the annex (game/assets/annex/*.wav): CB has nothing like them.

chessmove0-2.wav  a wooden piece set down on a board (damped wood modes + a tick of noise)
chesscapture.wav  a piece knocked aside, then the capturer set down
matchstrike.wav   a match dragged on the striker, the flare catching (SCP-013)
exhale.wav        a long breath of smoke let out (SCP-013)
bounce018.wav     a hard rubber ball smacking concrete: a thwack, a short ringing pop (SCP-018)
buzz027.wav       a swarm of flies (SCP-027)
applause024/laugh024/ding024/buzzer024/fanfare024.wav  the game show (SCP-024)
sing026.wav       faint children's singing down a corridor (SCP-026)

Run: python sfx.py [outdir]
"""
import sys
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "../../game/assets/annex")
SR = 44100


def knock(rng, base, dur=0.16, gain=1.0):
    t = np.arange(int(SR * dur)) / SR
    s = np.zeros_like(t)
    # a few inharmonic wood modes, each decaying fast (higher ones faster)
    for k, (ratio, amp, decay) in enumerate([(1.0, 1.0, 38), (2.32, 0.55, 60), (3.9, 0.35, 90), (5.4, 0.18, 130)]):
        f = base * ratio * (1 + rng.uniform(-0.03, 0.03))
        s += amp * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-decay * t)
    # the contact tick: a few ms of filtered noise
    n = rng.normal(0, 1, len(t)) * np.exp(-900 * t)
    n = np.convolve(n, np.ones(4) / 4, mode="same")
    s += 0.6 * n
    # felt base: soften the attack a hair
    s *= np.minimum(1, t / 0.0008)
    return gain * s


def lowpass(x, n):
    return np.convolve(x, np.ones(n) / n, mode="same")


def match_strike(rng):
    # the drag: rough bursts of bright noise over ~0.14 s
    d = int(SR * 0.14)
    scrape = rng.normal(0, 1, d) * (0.5 + 0.5 * (rng.random(d) > 0.6))
    scrape = scrape - lowpass(scrape, 6)              # keep it bright
    scrape *= np.sin(np.linspace(0, np.pi, d)) ** 0.5
    # the flare: a hiss that swells and fades, with a low whump of the head catching
    f = int(SR * 0.7)
    t = np.arange(f) / SR
    hiss = lowpass(rng.normal(0, 1, f), 3) * np.exp(-4.5 * t) * np.minimum(1, t / 0.02)
    whump = np.sin(2 * np.pi * 85 * t) * np.exp(-14 * t) * 0.8
    return np.concatenate([scrape * 0.8, hiss * 0.6 + whump])


def exhale(rng):
    n = int(SR * 1.5)
    t = np.arange(n) / SR
    env = np.minimum(1, t / 0.15) * np.exp(-1.6 * t)
    breath = lowpass(rng.normal(0, 1, n), 9) - lowpass(rng.normal(0, 1, n), 60) * 0.3
    return breath * env


def bounce(rng):
    t = np.arange(int(SR * 0.12)) / SR
    # the smack: a burst of noise, low-passed, with a falling rubber "pock" tone
    n = lowpass(rng.normal(0, 1, len(t)), 3) * np.exp(-260 * t)
    f = 900 * np.exp(-18 * t) + 380
    pock = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-70 * t)
    return 0.6 * n + 0.8 * pock


def buzz(rng, dur=3.0):
    """a swarm of flies: many detuned buzzing wings drifting in pitch and loudness (SCP-027)"""
    n = int(SR * dur); t = np.arange(n) / SR; out = np.zeros(n)
    for k in range(14):
        f0 = rng.uniform(170, 290); drift = rng.uniform(0.2, 1.1)
        f = f0 * (1 + 0.06 * np.sin(2 * np.pi * drift * t + rng.uniform(0, 6)))
        ph = 2 * np.pi * np.cumsum(f) / SR
        w = np.sign(np.sin(ph)) * 0.5 + np.sin(2 * ph) * 0.3
        amp = 0.5 + 0.5 * np.sin(2 * np.pi * rng.uniform(0.1, 0.7) * t + rng.uniform(0, 6))
        out += w * amp
    out = lowpass(out, 6)
    fade = int(SR * 0.05); out[:fade] *= np.linspace(0, 1, fade); out[-fade:] *= np.linspace(1, 0, fade)
    return out


def applause(rng, dur=3.5):
    n = int(SR * dur); out = np.zeros(n)
    for _ in range(int(dur * 900)):
        i = rng.integers(0, n - 800); L = rng.integers(200, 700)
        out[i:i + L] += rng.normal(0, 1, L) * np.exp(-np.linspace(0, 6, L)) * rng.uniform(0.3, 1)
    env = np.minimum(1, np.linspace(0, 4, n)) * np.minimum(1, np.linspace(dur, 0, n) / 1.2)
    return lowpass(out, 3) * env


def laugh(rng, dur=3.0):
    """canned studio laughter: many voices' 'ha' pulses through vowel formants"""
    n = int(SR * dur); t = np.arange(n) / SR; out = np.zeros(n)
    for v in range(9):
        f0 = rng.uniform(110, 260); rate = rng.uniform(4.5, 6.5); start = rng.uniform(0, 0.4)
        ph = 2 * np.pi * np.cumsum(f0 * (1 + 0.08 * np.sin(2 * np.pi * 0.7 * t))) / SR
        src = sum(np.sin(h * ph) / h for h in range(1, 12)) + rng.normal(0, 0.25, n)
        gate = np.clip(np.sin(2 * np.pi * rate * (t - start)), 0, 1) ** 2 * (t > start)
        decay = np.clip(1.4 - t / dur * 1.2, 0, 1)
        out += src * gate * decay * rng.uniform(0.5, 1)
    # a crude 'a' formant: emphasise ~700 Hz and ~1200 Hz
    spec = np.fft.rfft(out); fr = np.fft.rfftfreq(n, 1 / SR)
    spec *= np.exp(-((fr - 750) / 260) ** 2) + 0.7 * np.exp(-((fr - 1250) / 300) ** 2) + 0.15
    return np.fft.irfft(spec, n)


def tone(freqs, dur, kind="sine", decay=3.0):
    t = np.arange(int(SR * dur)) / SR; out = np.zeros_like(t)
    for f in freqs:
        if kind == "square": out += np.sign(np.sin(2 * np.pi * f * t))
        elif kind == "saw": out += 2 * ((f * t) % 1) - 1
        else: out += np.sin(2 * np.pi * f * t)
    return out * np.exp(-t * decay)


def singing(rng, dur=9.0):
    """faint, far-off children's singing down a corridor: a slow tune, vibrato, a long echo (SCP-026)"""
    notes = [0, 2, 4, 2, 0, 4, 7, 4, 2, 0, -1, 0]
    n = int(SR * dur); out = np.zeros(n); step = n // len(notes)
    for v in range(4):
        det = rng.uniform(-0.01, 0.01)
        for i, nt in enumerate(notes):
            f = 392 * 2 ** (nt / 12) * (1 + det)
            t = np.arange(step) / SR
            vib = 1 + 0.012 * np.sin(2 * np.pi * 5.2 * t)
            ph = 2 * np.pi * np.cumsum(f * vib) / SR
            env = np.minimum(1, t / 0.12) * np.minimum(1, (step / SR - t) / 0.2)
            out[i * step:(i + 1) * step] += (np.sin(ph) + 0.3 * np.sin(2 * ph)) * env
    ir = rng.normal(0, 1, int(SR * 1.6)) * np.exp(-np.linspace(0, 7, int(SR * 1.6)))
    wet = np.convolve(out, ir)[:n]
    return lowpass(out * 0.2 + wet / np.abs(wet).max() * np.abs(out).max(), 12)


def save(name, s):
    s = s / (np.abs(s).max() + 1e-9) * 0.7
    pcm = (s * 32767).astype(np.int16)
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    print("wrote", name)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(3)
    for i, base in enumerate([610, 680, 560]):
        save(f"chessmove{i}.wav", knock(rng, base))
    # capture: a quick clack of two pieces, a short slide, then the set-down
    a = knock(rng, 900, 0.08, 0.7)
    gap = np.zeros(int(SR * 0.09))
    slide = rng.normal(0, 0.05, int(SR * 0.05)) * np.linspace(1, 0, int(SR * 0.05))
    b = knock(rng, 600, 0.18)
    save("chesscapture.wav", np.concatenate([a, gap, slide, b]))
    save("matchstrike.wav", match_strike(rng))
    save("exhale.wav", exhale(rng))
    save("bounce018.wav", bounce(rng))
    save("buzz027.wav", buzz(rng))
    save("applause024.wav", applause(rng))
    save("laugh024.wav", laugh(rng))
    save("ding024.wav", tone([880, 1320, 1760], 1.4, decay=3))
    save("buzzer024.wav", tone([98, 104], 0.9, "square", decay=0.6))
    save("fanfare024.wav", np.concatenate([tone([f, f * 1.5], 0.22, "saw", 4) for f in (262, 330, 392)] + [tone([523, 659, 784], 1.3, "saw", 1.6)]))
    save("sing026.wav", singing(rng))
