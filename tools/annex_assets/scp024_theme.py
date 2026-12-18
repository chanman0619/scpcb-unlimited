"""SCP-024's game-show theme (user 2026-12-11: "a gameshow theme playing while he is inside the dimension") and
the swish of arriving in the studio, replacing 106's pocket-dimension sounds. theme024.wav is exactly four bars
at 128 bpm so it loops seamlessly. Run: python tools/annex_assets/scp024_theme.py
"""
import os, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
SR = 44100
r = np.random.default_rng(24)


def save(name, x, peak=0.8):
    x = x / (np.abs(x).max() + 1e-9) * peak
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def hz(n): return 440 * 2 ** ((n - 69) / 12)


def saw(f, t): return 2 * ((t * f) % 1) - 1


def lp(x, k): return np.convolve(x, np.ones(k) / k, "same")


BPM = 128; beat = 60 / BPM; bars = 4; N = int(SR * beat * 4 * bars)
mix = np.zeros(N)


def add(sig, at):
    i = int(at * SR) % N
    end = min(N, i + len(sig)); mix[i:end] += sig[:end - i]
    if i + len(sig) > N: mix[:i + len(sig) - N] += sig[N - i:]   # wrap: the loop has no seam


def note(n, dur, kind, amp):
    t = np.arange(int(SR * dur)) / SR
    f = hz(n)
    if kind == "brass":
        y = sum(saw(f * d, t) for d in (1, 1.004, 0.996)) / 3
        y = lp(y, 6) * np.minimum(1, t / 0.02) * np.exp(-t / 0.35)
    elif kind == "lead":
        y = np.sign(np.sin(2 * np.pi * f * t)) * 0.5 + np.sin(2 * np.pi * f * 2 * t) * 0.3
        y = lp(y, 4) * np.minimum(1, t / 0.01) * np.exp(-t / 0.25) * (1 + 0.1 * np.sin(2 * np.pi * 6 * t))
    else:  # bass
        y = lp(saw(f, t), 14) * np.minimum(1, t / 0.005) * np.exp(-t / 0.18)
    return y * amp


chords = [(48, [60, 64, 67, 72]), (45, [57, 60, 64, 69]), (41, [57, 60, 65, 69]), (43, [55, 59, 62, 67])]   # C Am F G
for b, (root, ch) in enumerate(chords):
    t0 = b * 4 * beat
    for k in range(8):   # driving bass: eighths, octave bounce
        add(note(root + (12 if k % 2 else 0), beat * 0.45, "bass", 0.5), t0 + k * beat / 2)
    for off in (0, 1.5, 3):   # brass stabs: 1, the and of 2, 4
        for n in ch: add(note(n, beat * 0.9, "brass", 0.16), t0 + off * beat)
mel = [(72, 0), (76, .5), (79, 1), (84, 1.5), (81, 2.5), (79, 3),
       (76, 4), (72, 4.5), (69, 5), (72, 5.5), (76, 6.5),
       (77, 8), (81, 8.5), (84, 9), (81, 9.75), (77, 10.5), (74, 11),
       (79, 12), (83, 12.5), (86, 13), (83, 13.5), (79, 14), (74, 14.5), (79, 15.25)]
for n, at in mel: add(note(n, beat * 0.6, "lead", 0.28), at * beat)
for k in range(bars * 4):   # drums
    at = k * beat
    tk = np.arange(int(SR * 0.25)) / SR
    if k % 2 == 0: add(np.sin(2 * np.pi * (50 + 90 * np.exp(-tk / 0.03)) * tk) * np.exp(-tk / 0.12) * 0.9, at)   # kick
    else:
        n_ = r.normal(0, 1, len(tk)); add((n_ - lp(n_, 4)) * np.exp(-tk / 0.08) * 0.35 + np.sin(2 * np.pi * 190 * tk) * np.exp(-tk / 0.05) * 0.3, at)   # snare
    for h in (0, 0.5):
        th = np.arange(int(SR * 0.05)) / SR; n_ = r.normal(0, 1, len(th))
        add((n_ - lp(n_, 2)) * np.exp(-th / 0.012) * 0.12, at + h * beat)
save("theme024.wav", mix, 0.75)

# arriving: a rising swish into a cymbal swell and a short "ta-da" hit
t = np.arange(int(SR * 1.6)) / SR
n_ = r.normal(0, 1, len(t))
sw = (n_ - lp(n_, 3 + (np.arange(len(t)) * 0).astype(int)[0])) * np.minimum(1, t / 0.8) * np.exp(-np.maximum(0, t - 0.8) / 0.25) * 0.4
hit = np.zeros(len(t)); s0 = int(SR * 0.8)
for n in (60, 64, 67, 72):
    y = note(n, 0.8, "brass", 0.3); hit[s0:s0 + len(y)] += y[:len(t) - s0]
save("enter024.wav", sw + hit, 0.8)
print("wrote theme024.wav, enter024.wav")
