"""Sounds for the 136-145 round, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx136.py [names]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx125 as B
from sfx125 import R, band, t, env, save, put, hits, ring, formant, voice, fade, VOW
rng = np.random.default_rng(136); B.rng = rng; U = rng.uniform
norm = lambda x: x / (np.abs(x).max() + 1e-9)
def echo(x, d=(0.11, 0.23, 0.41), g=(0.4, 0.25, 0.14), tail=0.6):
    y = np.concatenate([x, np.zeros(int(R * tail))]); z = y.copy()
    for a, b in zip(d, g): i = int(a * R); z[i:] += y[:-i] * b
    return z

def laugh():      # a child's laugh that nobody taught it: too even, and it runs down
    n = int(R * 3.4); x = np.zeros(n); at = 0.05
    for i in range(11):
        L = 0.13 + 0.008 * i; p = 470 - 21 * i + U(-12, 12); y = fade(formant(voice([p * 1.12, p, p * 0.88], L, 0.35), VOW[0]), 0.012, 0.06); put(x, at, norm(y) * (1 - i * 0.055)); at += 0.2 + 0.012 * i
    save("laugh136.wav", echo(x), 0.65)
def scream():
    L = 2.2; tt = t(L); f = np.interp(tt / L, [0, .06, .5, 1], [500, 1150, 1080, 640]); ph = np.cumsum(f * (1 + 0.05 * np.sin(2 * np.pi * 31 * tt))) / R; x = ((ph % 1 - .5) * 2 + ((ph * 1.06) % 1 - .5) * 1.4 + 0.9 * band(len(tt), 900, 8000)); x = formant(x, [((1100), 200, 1), (2700, 400, .9), (3900, 500, .5)]); save("scream136.wav", echo(np.tanh(4 * norm(fade(x, 0.01, 0.7)))), 0.95)
def toys():
    n = int(R * .5); tt = np.arange(n) / R; x = np.sin(2 * np.pi * np.cumsum(140 + 700 * np.exp(-tt / .02)) / R) * env(n, .001, .05) + band(n, 300, 5000, -.3) * env(n, .001, .02); put(x, .06, ring(.4, (1900, 2750, 4100), .07) * .35); save("pop137.wav", x, .8)
    L = 1.5; tt = t(L); w = sum(np.sign(np.sin(2 * np.pi * f * tt)) * k for f, k in ((185, .5), (233, .4), (277, .25))); x = band(len(tt), 100, 2600, -.2) * .25 + np.tanh(norm(np.convolve(w, np.ones(9) / 9, "same")) * 1.6) * (1 + .05 * np.sin(2 * np.pi * 22 * tt)); save("horn137.wav", fade(x, .03, .22), .85)
    L = .42; tt = t(L); f = 900 + 900 * np.sin(np.pi * tt / L) ** 0.6; x = np.sign(np.sin(2 * np.pi * np.cumsum(f) / R)) * .5 + np.sin(2 * np.pi * np.cumsum(f * 2) / R) * .4 + .25 * band(len(tt), 2000, 8000); save("squeak137.wav", fade(x * np.sin(np.pi * tt / L) ** .5, .01, .08), .5)
    x = formant(voice([70, 105, 98, 82, 55], 1.9, .9), [(420, 120, 1), (900, 180, .7), (1900, 400, .25)]); x += .5 * norm(band(len(x), 60, 400, -.3)) * np.abs(x).max(); save("roar137.wav", np.tanh(3.5 * norm(fade(x, .09, .6))), .9)
    L = 1.9; tt = t(L); w = sum(np.sin(2 * np.pi * f * tt * 1.0) for f in (622, 740, 932)) / 3; e = np.minimum(1, tt / .05) * np.where((tt > .5) & (tt < .62), .15, 1) * np.clip((L - tt) / .3, 0, 1); x = (w + .35 * band(len(tt), 600, 6000)) * e; save("train137.wav", x, .85)
def old():
    x = np.concatenate([fade(formant(band(int(R * 1.5), 80, 7000, -.3), VOW[0]), .5, .4), np.zeros(int(R * .12)), fade(formant(band(int(R * 1.3), 80, 5000, -.4), VOW[3]), .1, .9) * .7]); save("breath138.wav", x, .5)
    for k, ps in enumerate(([150, 185, 178, 140], [165, 150, 190, 205, 150], [140, 172, 130])):
        L = 1.5 + .25 * k; x = fade(formant(voice(ps, L, .5), VOW[(0, 2, 3)[k]]), .14, .6); save(f"call138_{k}.wav", echo(norm(x), tail=1), .8)
    n = R * 4; x = np.zeros(n)
    for at in (.3, 2.3): m = int(R * .09); put(x, at, np.sin(2 * np.pi * 880 * np.arange(m) / R) * np.hanning(m))
    save("beep138.wav", x, .3)
def daeva():
    L = 3.6; tt = t(L); f = np.interp(tt, [0, .5, 2.8, L], [82, 98, 97, 84]); ph = np.cumsum(f * (1 + .006 * np.sin(2 * np.pi * 4.6 * tt))) / R; x = sum(np.sin(2 * np.pi * h * ph + h) / h ** .8 for h in range(1, 14)); x *= np.minimum(1, tt / .35) * np.clip((L - tt) / .9, 0, 1); save("horn140.wav", echo(np.tanh(1.5 * norm(x)) + .05 * band(len(tt), 200, 2500), tail=1.4), .9)
    x = np.zeros(int(R * 1.2)); at = .02
    for v, p, L in ((0, 150, .2), (4, 165, .16), (0, 128, .4)): y = formant(voice([p * 1.1, p, p * .8], L, .3), VOW[v]); put(x, at, np.tanh(3 * norm(fade(y, .012, .07)))); at += L + .03
    y = formant(x, [(700, 250, 1), (1500, 300, .5)]); save("shout140.wav", echo(norm(x) * .5 + norm(y)), .8)   # through bronze
    L = 6.5; tt = t(L); x = np.zeros(len(tt))
    for p in (73, 74.2, 110): x += norm(formant(voice([p, p, p * 1.06, p, p * .94, p], L, .1), VOW[2] if p < 100 else VOW[4]))
    x *= .7 + .3 * np.sin(2 * np.pi * 1.6 * tt); save("chant140.wav", echo(fade(x, .4, 1.2), tail=1), .7)
def quill():
    n = int(R * 3.2); x = np.zeros(n); at = .05
    while at < 2.9: L = U(.05, .17); m = int(R * L); put(x, at, band(m, 1800, 7500, -.2) * np.sin(np.pi * np.arange(m) / m) * U(.4, 1)); at += L + (U(.1, .22) if U(0, 1) < .2 else U(.004, .03))
    save("quill141.wav", x, .35)
def slot():
    n = int(R * 1.0); x = hits(n, [.02, .3, .34], 200, 3500, .012, 1); x += hits(n, np.arange(.05, .3, .022), 1200, 6000, .004, .5); put(x, .34, ring(.5, (310, 720, 1330), .09) * .6); put(x, .5, .4 * hits(int(R * .4), np.arange(0, .35, .03), 900, 5000, .004)); save("lever142.wav", x, .75)
    n = int(R * .25); x = hits(n, [.005], 150, 2600, .012, 1.2); put(x, .005, ring(.2, (540, 1210), .03) * .7); save("reel142.wav", x, .7)
    n = int(R * 2.6); x = np.zeros(n)
    for i, at in enumerate(np.sort(U(.1, 2.1, 16))): put(x, at, ring(.4, (2300 * U(.9, 1.1), 4100, 6300), .06) * U(.4, 1))
    for i in range(18): put(x, .05 + i * .11, ring(.3, (1568, 3136, 4700), .08) * .7)
    save("payout142.wav", x, .7)
def misc():
    n = int(R * .5); tt = np.arange(n) / R; x = band(n, 250, 3200, -.3) * np.exp(-((tt - .14) / .07) ** 2) * (1 + .6 * np.sign(np.sin(2 * np.pi * 85 * tt))) + hits(n, [.28], 80, 700, .03, .8); save("rope144.wav", x, .5)
def sword():     # the bladewood sword through the air: a tone that climbs with the speed of the blade and falls off after it, the push of air under it
    def sweep(n, f, w):   # noise through a band whose middle (Hz) moves: f and w (octaves) are functions of time
        W, H = 512, 64; x = np.concatenate([rng.standard_normal(n + 2 * W)]); y = np.zeros(n + 2 * W); win = np.hanning(W); fr = np.maximum(np.fft.rfftfreq(W, 1 / R), 20)
        for i in range(0, n + W, H):
            tm = (i - W / 2) / R; y[i:i + W] += np.fft.irfft(np.fft.rfft(x[i:i + W] * win) * np.exp(-(np.log2(fr / f(tm)) / w(tm)) ** 2) / np.sqrt(f(tm)), W) * win
        return y[W:W + n]
    # three cuts: (how long the rush is, its top pitch, how much body)
    for k, (d, top, body) in enumerate(((.052, 1750, .75), (.064, 1400, .9), (.058, 2050, .6))):
        n = int(R * .5); tt = np.arange(n) / R; pk = .135; v = lambda q: np.exp(-((q - pk) / (d * (1.0 if q < pk else 1.7))) ** 2) if np.isscalar(q) else np.exp(-((q - pk) / np.where(q < pk, d, d * 1.7)) ** 2)
        tone = norm(sweep(n, lambda q: 260 + (top - 260) * v(q), lambda q: .3)) * v(tt) ** 1.1            # the edge singing
        air = norm(sweep(n, lambda q: 500 + 2.1 * top * v(q), lambda q: .9)) * v(tt) ** 1.6               # the hiss round it
        low = norm(band(n, 70, 330, -.3)) * np.exp(-((tt - pk - .012) / (d * 1.15)) ** 2)                 # the push of air
        cloth = norm(band(n, 700, 3200, -.4)) * np.exp(-((tt - .035) / .022) ** 2)                        # sleeves
        save(f"swing143_{k}.wav", fade(np.tanh(1.3 * (tone + .42 * air + body * low + .1 * cloth)), .004, .1), .8)
def rope():      # SCP-144: a hand closing on hemp and the pull after it, the rope taking the weight, and letting it run
    def creak(L, f0, f1, res):   # stick and slip: ticks that hurry, through a dry wooden body
        n = int(R * L); x = np.zeros(n); at = .01
        while at < L - .03: x[int(at * R)] += U(.5, 1); at += 1 / (f0 + (f1 - f0) * at / L) * U(.85, 1.15)
        return norm(sum(np.convolve(x, ring(.05, (f, f * 2.3), .012), "full")[:n] * g for f, g in res)) * np.sin(np.pi * np.arange(n) / n) ** .6
    for k in range(4):
        n = int(R * .62); tt = np.arange(n) / R; x = np.zeros(n)
        put(x, .0, norm(band(int(R * .09), 90, 650, -.4) * env(int(R * .09), .002, .022)) * .9); put(x, .004, norm(band(int(R * .07), 900, 4200, -.3) * env(int(R * .07), .002, .016)) * .45)   # the palm
        m = int(R * .42); tw = np.arange(m) / R; fib = norm(band(m, 500, 3800, -.35)) * np.exp(-((tw - .16) / .1) ** 2) * (.55 + .45 * np.abs(band(m, 18, 60, 0)) / .5); put(x, .1, norm(fib) * U(.3, .42))   # fibres turning in the fist
        put(x, .14, creak(.4, U(26, 36), U(48, 70), ((U(330, 420), 1), (U(760, 900), .5))) * U(.3, .45)); save(f"ropegrab144_{k}.wav", fade(x, .001, .08), .6)
    for k in range(3): save(f"ropecreak144_{k}.wav", fade(creak(U(.9, 1.4), U(9, 15), U(22, 34), ((U(230, 300), 1), (U(560, 700), .6), (1500, .2))), .02, .2), .45)
    n = int(R * .6); x = norm(band(n, 500, 6000, -.3)) * (.7 + .3 * np.sin(2 * np.pi * 27 * np.arange(n) / R)) + .3 * norm(band(n, 120, 500, -.2)); save("ropeslide144.wav", fade(x, .12, .16), .5)
def phone():
    L = 1.1; tt = t(L); g = (np.floor(tt * 22) % 2 == 0); x = np.where(g, np.sign(np.sin(2 * np.pi * 1180 * tt)), np.sign(np.sin(2 * np.pi * 1475 * tt))) * .5 + np.where(g, np.sin(2 * np.pi * 2360 * tt), np.sin(2 * np.pi * 2950 * tt)) * .5; save("ring145.wav", np.concatenate([fade(x, .005, .02), np.zeros(int(R * .2))]), .6)
    m = np.concatenate([fade(x, .02, .06), np.zeros(int(R * .2))]); F = np.fft.rfft(m); fr = np.fft.rfftfreq(len(m), 1 / R); save("ring145m.wav", np.fft.irfft(F / (1 + (fr / 520) ** 4), len(m)), .3)   # the same through its glass case
    for k in range(3):     # down a bad line: whispering, no words to be had
        n = int(R * 3.0); x = np.zeros(n); at = .05
        while at < 2.6: L = U(.09, .24); m = int(R * L); y = formant(band(m, 200, 7000, -.2) + .25 * voice([215, 230, 205], L, 0)[:m], VOW[int(rng.integers(5))]); put(x, at, norm(fade(y, .02, .05)) * U(.5, 1)); at += L + (U(.15, .35) if U(0, 1) < .25 else U(.01, .05))
        S = np.fft.rfft(x); f = np.fft.rfftfreq(n, 1 / R); S[(f < 320) | (f > 3300)] = 0; save(f"voice145_{k}.wav", np.tanh(2.5 * norm(np.fft.irfft(S, n))) + .03 * band(n, 300, 3300), .5)

for f in (laugh, scream, toys, old, daeva, quill, slot, misc, sword, rope, phone):
    if not _only or f.__name__ in _only: f()
