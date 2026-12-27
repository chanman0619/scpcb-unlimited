"""Sounds for the 146-155 round, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx146.py [names]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx125 as B
from sfx125 import R, band, t, env, save, put, hits, ring, formant, voice, fade, VOW
rng = np.random.default_rng(146); B.rng = rng; U = rng.uniform
norm = lambda x: x / (np.abs(x).max() + 1e-9)
def loop(x, s=0.6):   # the end faded into the start, so it goes round without a seam
    n = int(R * s); y = x[:-n].copy(); k = np.linspace(0, 1, n); y[:n] = x[:n] * np.sqrt(k) + x[-n:] * np.sqrt(1 - k); return y

def whisper():
    for k in range(4):
        n = int(R * 2.6); x = np.zeros(n); at = 0.1
        while at < 2.0:
            L = U(.09, .24); y = fade(formant(band(int(R * L), 300, 7500, -.2), VOW[rng.integers(len(VOW))]), .02, .06); put(x, at, norm(y) * U(.4, 1)); at += L * U(.6, 1.3) + (U(.1, .3) if rng.random() < .25 else 0)
        z = np.concatenate([x, np.zeros(R // 2)]); y = z.copy()
        for d, g in ((.031, .4), (.13, .3), (.27, .2)): i = int(d * R); y[i:] += z[:-i] * g
        save(f"whisper146_{k}.wav", y, .5)
def sea():
    L = 14.6; n = int(R * L); tt = np.arange(n) / R; x = np.zeros(n)
    for p, ph, lo, hi in ((7.0, 0, 90, 1600), (4.67, 1.3, 300, 4200), (14, .5, 40, 400)): e = (0.5 + 0.5 * np.sin(2 * np.pi * tt / p + ph)) ** 2.2; x += norm(band(n, lo, hi, -.6)) * (.15 + e)
    save("sea151.wav", loop(x), .6)
def cough():
    for k in range(3):
        x = np.zeros(int(R * 1.3)); at = .03
        for i in range(2 + k % 2): L = U(.2, .3); m = int(R * L); y = formant(band(m, 100, 6000, -.35) + .5 * norm(voice([U(150, 180), 95], L, .8))[:m] if len(voice([150, 95], L, .8)) >= m else band(m, 100, 6000, -.35), [(520, 160, 1), (1250, 260, .6), (2600, 500, .3)]); put(x, at, norm(y) * env(len(y), .004, .07)); at += L + U(.06, .16)
        x += .12 * norm(band(len(x), 1800, 6000, 0)) * np.abs(norm(x)); save(f"cough149_{k}.wav", np.tanh(2 * norm(x)), .7)
def buzz():
    L = 5.6; tt = t(L); x = np.zeros(len(tt))
    for i in range(38): f = U(330, 620); v = f * (1 + .04 * np.sin(2 * np.pi * U(.2, 1.6) * tt + U(0, 6)) + .012 * np.sin(2 * np.pi * U(6, 13) * tt)); ph = np.cumsum(v) / R; x += ((ph % 1) - .5) * (.4 + .6 * np.sin(2 * np.pi * U(.1, .7) * tt + U(0, 6)) ** 2)
    save("buzz149.wav", loop(formant(x, [(600, 400, .8), (1500, 900, .7), (3800, 1500, .35)])), .5)
def alarm():
    L = 4.6; tt = t(L); f = np.where((tt % 1.0) < .5, 392, 294); ph = np.cumsum(f) / R; x = np.tanh(3 * np.sin(2 * np.pi * ph)) * .6 + .25 * np.sin(2 * np.pi * ph * 3); g = np.minimum(1, (tt % .5) / .02) * np.minimum(1, (.5 - tt % .5) / .03); save("alarm155.wav", (x * g)[: int(R * 4)], .55)
def heat():
    L = 2.6; n = int(R * L); tt = np.arange(n) / R; x = norm(band(n, 30, 900, -.6)) * np.exp(-tt / .7) + .7 * norm(band(n, 800, 7000, -.2)) * np.exp(-tt / .35) + .6 * np.sin(2 * np.pi * np.cumsum(70 * np.exp(-tt / .6) + 28) / R) * np.exp(-tt / .8); save("heat155.wav", np.tanh(2.2 * fade(x, .02, .4)), .8)
def hum():
    L = 6.6; tt = t(L); x = sum(np.sin(2 * np.pi * f * tt + p) * k for f, k, p in ((60, .8, 0), (120, .6, 1), (180, .25, 2), (437, .1, 0), (441, .1, 1), (1312, .05, 0), (2625, .025, 0))) + .22 * norm(band(len(tt), 200, 3500, -.4)); save("hum155.wav", loop(x), .5)
def shell():
    n = int(R * .9); x = hits(n, [.02, .06, .11, .17, .26, .31, .44], 500, 5200, .012) + .6 * hits(n, [.03, .14, .3], 160, 900, .03); save("shell150.wav", x, .65)
def worm():
    n = int(R * .5); tt = np.arange(n) / R; x = 1.2 * np.sin(2 * np.pi * np.cumsum(60 + 160 * np.exp(-tt / .03)) / R) * np.exp(-tt / .07) + hits(n, [.0, .02, .05], 400, 4200, .02) + .5 * norm(band(n, 120, 1500, -.3)) * np.exp(-tt / .1); save("snap153.wav", np.tanh(2 * x), .85)
    n = int(R * 2.4); x = np.zeros(n); at = .02
    while at < 2.1: L = U(.05, .14); m = int(R * L); q = np.arange(m) / R; f = U(110, 330); put(x, at, np.sin(2 * np.pi * np.cumsum(f * (1 + 1.6 * q / L)) / R) * np.sin(np.pi * q / L) * U(.4, 1)); at += U(.03, .12) * (1 + at * .5)
    x += .3 * norm(band(n, 60, 700, -.5)) * np.exp(-np.arange(n) / R / .9); save("gurgle153.wav", fade(x, .01, .4), .7)
def bow():
    L = 1.0; tt = t(L); x = sum(np.sin(2 * np.pi * np.cumsum(f * (1 + .35 * tt)) / R) * k for f, k in ((330, .5), (497, .3), (662, .22), (1330, .08))) * (tt / L) ** 1.4 + .1 * norm(band(len(tt), 2500, 8000, 0)) * (tt / L); save("draw154.wav", fade(x, .02, .06), .45)
    n = int(R * .5); q = np.arange(n) / R; x = .7 * norm(band(n, 900, 7000, -.2)) * np.exp(-q / .03) + .35 * ring(.5, (2090, 3410, 5230), .09)[:n]; save("dart154.wav", x, .45)
def printer():
    n = int(R * 3.2); q = np.arange(n) / R; x = .25 * norm(band(n, 200, 3000, -.3)) * np.minimum(1, q / .2) * np.minimum(1, (3.2 - q) / .3) + .35 * np.sin(2 * np.pi * np.cumsum(170 + 40 * np.sign(np.sin(2 * np.pi * 1.1 * q))) / R) * (q > .4) * (q < 2.7) + .5 * hits(n, [.1, .38, 2.72, 2.9], 300, 3500, .02); save("printer152.wav", x, .5)

# ---- the programmes: a mumble in the next room, a signature tune, laughter or hoofs; all through a four-inch loudspeaker
def speaker(x): return np.tanh(1.6 * norm(band_f(x, 260, 3600)))
def band_f(x, lo, hi): F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / R); F *= 1 / (1 + (lo / (f + 1e-6)) ** 4) / (1 + (f / hi) ** 6); return np.fft.irfft(F, len(x))
def mumble(L, base):
    n = int(R * L); x = np.zeros(n); at = .1
    while at < L - .5:
        for _ in range(rng.integers(3, 9)):
            d = U(.09, .2)
            if at + d > L - .2: break
            p = base * U(.86, 1.22); put(x, at, norm(fade(formant(voice([p, p * U(.88, 1.1)], d, .25), VOW[rng.integers(len(VOW))]), .015, .04)) * U(.5, 1)); at += d * U(.85, 1.15)
        at += U(.25, .8)
    return x
def note(f, L, kind="reed"):
    q = t(L); ks = {"reed": ((1, 1), (2, .5), (3, .45), (4, .2), (5, .2)), "brass": ((1, .8), (2, .8), (3, .6), (4, .45), (5, .3), (6, .2)), "organ": ((1, 1), (2, .6), (4, .3)), "bass": ((1, 1), (2, .25))}[kind]
    v = 1 + .005 * np.sin(2 * np.pi * 5.4 * q); return sum(np.sin(2 * np.pi * np.cumsum(f * k * v) / R) * a for k, a in ks) * np.minimum(1, q / .02) * np.minimum(1, (L - q) / .05)
hz = lambda m: 440 * 2 ** ((m - 69) / 12)
def seq(x, notes, beat, kind, at=.05, amp=1.0):
    for m, b in notes:
        if m and at + b * beat < len(x) / R: put(x, at, norm(note(hz(m), b * beat * .95, kind)) * amp)
        at += b * beat
    return x
def crowd(n, at, L): x = np.zeros(n); y = sum(norm(formant(voice([U(170, 420) * k for k in (1.1, 1, .9, .8)], L, .6), VOW[0])) * (.5 + .5 * np.sin(2 * np.pi * U(4, 6) * t(L) + U(0, 6))) for _ in range(9)); put(x, at, norm(y) * np.sin(np.pi * t(L) / L) ** .6); return x
def shows():
    L = 22.0; n = int(R * L)
    a = [(67, 1), (72, 1), (76, 1), (74, .5), (72, .5), (69, 1), (72, 2)]; b = [(55, 1.5), (55, .5), (60, 1), (62, 1), (64, 2), (62, 1), (60, 2)]; c = [(72, .5), (74, .5), (76, 1), (72, 1), (69, 1), (67, 2)]; d = [(60, .5), (64, .5), (67, .5), (72, 1), (67, .5), (72, 2)]; e = [(48, 1), (55, 1), (60, 2), (61, 1), (55, 2)]; f = [(60, .33), (60, .33), (60, .33), (65, 1.5), (60, .5), (67, 2)]
    for k, (tn, beat, kind, base) in enumerate(((a, .38, "reed", 150), (b, .42, "brass", 105), (c, .4, "organ", 225), (d, .3, "brass", 140), (e, .55, "organ", 125), (f, .36, "brass", 112))):
        x = np.zeros(n); seq(x, tn, beat, kind, .1, .8); m = mumble(L - 5, base); put(x, 4.6, m * .9)
        if k in (0, 3): x += .7 * crowd(n, 9.4, 2.2) + .7 * crowd(n, 16.2, 2.6)
        if k == 1: x += .8 * hits(n, [12 + i * .42 + j * .1 for i in range(9) for j in range(3)], 200, 1400, .03)
        if k == 4: q = np.arange(n) / R; x += .12 * np.sin(2 * np.pi * np.cumsum(620 + 260 * np.sin(2 * np.pi * .23 * q)) / R)
        save(f"show147_{k}.wav", loop(speaker(x) + .02 * norm(band(n, 300, 5000, 0)), .5), .5)
def dance():      # sixteen bars of a band that isn't in this building
    beat = .36; prog = [(60, 64, 67, 69), (57, 60, 64, 67), (62, 65, 69, 72), (55, 59, 62, 65)] * 4; n = int(R * (beat * 4 * 16 + .6)); x = np.zeros(n); g = np.random.default_rng(147)
    for i, ch in enumerate(prog):
        s = i * 4 * beat
        for j, m in enumerate((ch[0] - 24, ch[2] - 24, ch[1] - 24, ch[2] - 24)): put(x, s + j * beat, norm(note(hz(m), beat * .8, "bass")) * .6)
        for j in (1, 3): [put(x, s + j * beat, norm(note(hz(m), beat * .4, "brass")) * .16) for m in ch]
        at = 0
        while at < 4: d = g.choice([.5, .5, 1, 1.5]); d = min(d, 4 - at); put(x, s + (at + (.12 if at % 1 else 0)) * beat, norm(note(hz(int(g.choice(ch)) + 12), d * beat * .9, "reed")) * .42) if g.random() < .85 else None; at += d
        put(x, s, hits(int(R * 4 * beat), [j * beat for j in range(4)] + [1.66 * beat, 3.66 * beat], 3000, 9000, .025) * .12)
    save("band147.wav", loop(speaker(x) + .03 * hits(n, np.sort(g.uniform(0, n / R - .1, 90)), 1500, 7000, .002) + .015 * norm(band(n, 400, 6000, 0)), .5), .5)
ALL = dict(whisper=whisper, sea=sea, cough=cough, buzz=buzz, alarm=alarm, heat=heat, hum=hum, shell=shell, worm=worm, bow=bow, printer=printer, shows=shows, dance=dance)
for k, f in ALL.items():
    if not _only or k in _only: f(); print(k)
