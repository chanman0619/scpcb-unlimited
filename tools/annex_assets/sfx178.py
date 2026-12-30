"""Sounds for the 178-187 round, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx178.py [names]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, t, save, put, hits, ring, norm
rng = np.random.default_rng(178); A.rng = rng; A.B.rng = rng; U = rng.uniform
Z = lambda L: np.zeros(int(R * L))
def N(L, lo, hi, tilt=-.3): return norm(band(int(R * L), lo, hi, tilt))
def dec(L, d): q = np.arange(int(R * L)) / R; return np.exp(-q / d) * np.clip(q / .002, 0, 1)
def bump(L): q = np.arange(int(R * L)) / R; return np.sin(np.pi * q / L) ** 2
def sweep(L, fc, width, amp, tilt=-.2):
    """Noise through a filter whose middle moves: fc, amp are functions of 0..1, width in octaves."""
    n = int(R * L); w = 1024; h = w // 4; x = rng.standard_normal(n + 2 * w); y = np.zeros(n + 2 * w); win = np.hanning(w); fr = np.maximum(np.fft.rfftfreq(w, 1 / R), 20)
    for i in range(0, n + w, h):
        u = np.clip((i - w / 2) / n, 0, 1); g = np.exp(-(np.log2(fr / fc(u)) / width) ** 2) * (fr / 1000) ** tilt; y[i:i + w] += np.fft.irfft(np.fft.rfft(x[i:i + w] * win) * g) * win
    q = np.arange(n) / n; return norm(y[w // 2:w // 2 + n] * amp(q))
def crack(d=.05, f=900):   # a joint giving
    L = max(.12, d * 3); return .8 * N(L, f * .6, f * 5, -.4) * dec(L, d * .22) + .7 * np.sin(2 * np.pi * f * .22 * np.arange(int(R * L)) / R) * dec(L, d * .5)
def sub(L, f0, f1, d): q = np.arange(int(R * L)) / R; return np.sin(2 * np.pi * np.cumsum(f1 + (f0 - f1) * np.exp(-q / (L * .2))) / R) * dec(L, d)
def echo(x, wet=.25, L=.9):   # a hard room round it
    k = N(L, 200, 5200, -.6) * dec(L, L * .24); m = len(x) + len(k); y = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(k, m), m)[:len(x)]; return x / np.abs(x).max() + wet * y / np.abs(y).max()
def specs():
    """SCP-178 (user 2026-12-29: "make the sounds better as well"). The beings make no sound of their own: these are the air, the cloth, and what's in the wearer's ears."""
    q01 = lambda u, a, b: a * (b / a) ** u
    for k in range(3):
        # three edges going through cloth and what's in it, one after the other, with a blow behind them
        x = Z(1.1); put(x, .0, .9 * sub(.3, 150, 48, .07)); put(x, .004, .55 * N(.1, 120, 900, -.5) * dec(.1, .018))
        for i in range(3):
            at = .006 + i * U(.026, .042); g = 1 - .16 * i; L = U(.15, .2); put(x, at, .85 * g * sweep(L, lambda u: q01(u, U(5200, 7000), 1700), .7, lambda q: np.clip(q / .04, 0, 1) * (1 - q) ** 1.6)); put(x, at + .01, .4 * g * hits(int(R * .16), np.sort(U(0, .13, 34)), 1800, 8000, .0025))   # (threads parting)
            put(x, at + .02, .55 * g * sweep(.24, lambda u: q01(u, 1300, 420), .6, lambda q: np.clip(q / .08, 0, 1) * np.exp(-q * 4)) * (1 + .5 * np.sin(2 * np.pi * U(34, 52) * np.arange(int(R * .24)) / R)))   # (wet)
        put(x, .3, .16 * hits(int(R * .5), np.sort(rng.exponential(.12, 9).clip(0, .45)), 700, 2600, .008)); save(f"cut178_{k}.wav", np.tanh(1.5 * echo(x, .16)), .7)
        # three blades through the air: it comes in high and passes low
        x = Z(.62); pk = U(.3, .36)
        for i in range(3): put(x, i * .024, (1 - .2 * i) * sweep(.52, lambda u: 380 + U(1500, 1900) * np.exp(-((u - pk) / .17) ** 2), .55, lambda q: np.exp(-((q - pk) / .13) ** 2))); put(x, i * .024, .12 * sweep(.5, lambda u: 3200 + 2600 * np.exp(-((u - pk) / .1) ** 2), .12, lambda q: np.exp(-((q - pk) / .08) ** 2)))
        save(f"swing178_{k}.wav", x, .6)
    # on: card creaking open, the arms over the ears, and the room going out of true
    x = Z(2.6)
    for at, f in ((.0, 1500), (.045, 2100), (.11, 1250), (.2, 1800), (.26, 1400)): put(x, at, U(.25, .5) * N(.05, f, f * 3.2, -.2) * dec(.05, .007))
    put(x, .16, .3 * sweep(.22, lambda u: q01(u, 1800, 3600), .6, bumpq)); put(x, .34, .9 * sub(1.6, 118, 36, .5)); q = np.arange(int(R * 2.2)) / R
    for f, a in ((523, .16), (531, .16), (1174, .09), (1181, .09), (2637, .035)): put(x, .32, a * np.sin(2 * np.pi * f * (1 - .035 * np.exp(-q * 5)) * q) * np.clip(q / .25, 0, 1) * np.exp(-q * 1.7))
    put(x, .3, .42 * sweep(1.5, lambda u: q01(u, 240, 2600) if u < .35 else q01((u - .35) / .65, 2600, 300), .8, lambda q: np.sin(np.pi * q) ** 1.5)); save("on178.wav", echo(x, .12), .55)
    # off: all of that let go of
    x = Z(1.1); put(x, 0, .5 * sweep(.42, lambda u: q01(u, 420, 3400), .7, lambda q: q ** 2.2)); put(x, .4, .7 * sub(.4, 90, 40, .1))
    for at, f in ((.42, 1700), (.47, 2300), (.56, 1300)): put(x, at, .5 * N(.05, f, f * 3, -.2) * dec(.05, .007))
    save("off178.wav", x, .5)
    # while they're worn: two low notes that don't agree, air moving a long way up, a thin whine. Goes round in 12 s
    L = 12.6; n = int(R * L); q = np.arange(n) / R; x = np.zeros(n)
    for f, a in ((41, .5), (41.667, .5), (61.5, .26), (82.333, .14), (123.667, .05)): x += a * np.sin(2 * np.pi * f * q + 2 * np.sin(2 * np.pi * q / 12))
    x = norm(x) + .3 * norm(sweep(L, lambda u: 420 + 160 * np.sin(2 * np.pi * u * L / 6), .6, lambda p: 1 + .5 * np.sin(2 * np.pi * p * L / 4))) + .012 * np.sin(2 * np.pi * 4310 * q) * (1 + .5 * np.sin(2 * np.pi * q / 3)); save("hum178.wav", A.loop(x), .5)
    # being looked at: a cluster leaning on itself, breath held close by, small joints shifting. 14 s
    L = 14.6; n = int(R * L); q = np.arange(n) / R; x = np.zeros(n)
    for f, a, p in ((233, .3, 7), (246.5, .3, 3.5), (261, .22, 4.667), (369.5, .16, 2.8), (392, .13, 7), (739, .05, 3.5)): x += a * np.sin(2 * np.pi * f * q + 3 * np.sin(2 * np.pi * q / p)) * (.55 + .45 * np.sin(2 * np.pi * q / p + f))
    x = .7 * norm(x) + .55 * norm(sweep(L, lambda u: 900 + 500 * np.sin(2 * np.pi * u * L / 3.5), .5, lambda p: np.clip(np.sin(2 * np.pi * p * L / 3.5), 0, 1) ** 2))
    for at in np.sort(U(.3, L - 1, 11)): put(x, at, U(.15, .4) * crack(U(.02, .05), U(500, 1100)))
    save("stare178.wav", A.loop(echo(x, .3)), .5)
    # one of them unfolding at you: joints in a run, up its whole height, and the floor dropping away
    x = Z(2.2); at = .0
    for i in range(15): put(x, at, (.35 + .04 * i) * crack(U(.03, .07), U(420, 760) * (1 + i * .05))); at += U(.018, .045) * (1.25 - i * .04)
    put(x, .0, .5 * sweep(.62, lambda u: q01(u, 200, 3000), .7, lambda q: q ** 2)); put(x, .5, 1.1 * sub(1.4, 95, 30, .4)); put(x, .5, .5 * N(.3, 150, 2200, -.6) * dec(.3, .05)); q = np.arange(int(R * 1.5)) / R
    for f in (277, 293, 415, 441): put(x, .5, .13 * np.sin(2 * np.pi * f * q * (1 + .004 * np.sin(2 * np.pi * 7 * q))) * dec(1.5, .45))
    save("wake178.wav", np.tanh(1.3 * echo(x, .22)), .65)
bumpq = lambda q: np.sin(np.pi * q) ** 2
def sun():
    # the Sun through a receiver: hiss, crackle, and the slow bell of it, sped up until it can be heard
    L = 16.0; n = int(R * L); q = np.arange(n) / R; x = .5 * N(L, 300, 5200, -.35) * (.75 + .25 * np.sin(2 * np.pi * q / 8)); x += .3 * N(L, 40, 260, -.5)
    for f, a in ((62, .5), (93.5, .34), (124.25, .22), (156.0, .14)): x += a * np.sin(2 * np.pi * round(f * L) / L * q) * (.55 + .45 * np.sin(2 * np.pi * q * round(f / 9) / L + f))
    x += .5 * hits(n, np.sort(U(0, L - .1, 90)), 1200, 7000, .004); save("sun179.wav", A.loop(x), .4)
def lucky():
    x = Z(.95)
    for f, a in ((2310, .6), (4105, .4), (6720, .25), (9120, .12)): x += a * np.sin(2 * np.pi * f * np.arange(len(x)) / R) * dec(.95, .16) * (.7 + .3 * np.sin(2 * np.pi * 27 * np.arange(len(x)) / R))
    put(x, .9, .5 * N(.05, 300, 3000, -.3) * dec(.05, .012)); save("coin181.wav", x, .5)
    x = Z(1.6); put(x, .0, .9 * N(.5, 60, 900, -.7) * dec(.5, .09)); put(x, .02, .7 * hits(int(R * .9), np.sort(rng.exponential(.18, 60).clip(0, .85)), 1800, 9000, .012)); put(x, .22, .5 * N(.4, 80, 1400, -.6) * dec(.4, .06)); put(x, .02, .5 * ring(.8, [430, 1130, 1990], [.5, .3, .2], .12) if False else .2 * N(.8, 400, 1300, -.2) * dec(.8, .15)); save("fall181.wav", x, .85)
def rider():
    L = 12.0; n = int(R * L); q = np.arange(n) / R; x = N(L, 90, 700, -.7) * (.6 + .3 * np.sin(2 * np.pi * q / 6) + .1 * np.sin(2 * np.pi * q * 5 / 12)); x += .22 * N(L, 500, 1500, -.2) * (.5 + .5 * np.sin(2 * np.pi * q / 4 + 1)) ** 2; save("cold182.wav", A.loop(x), .4)
    L = 7.0; n = int(R * L); q = np.arange(n) / R; e = np.clip(q / 2.5, 0, 1) * np.clip((L - q) / 2, 0, 1); x = np.zeros(n)
    for k in range(9): f = 58 * (1 + .061 * k) * (1 + .10 * q / L); x += np.sin(2 * np.pi * np.cumsum(f * (1 + .01 * np.sin(2 * np.pi * (3 + k * .37) * q))) / R) / (1 + .2 * k)
    x = x * e * .16 + .35 * N(L, 2200, 7000, -.2) * e * (.5 + .5 * np.sin(2 * np.pi * 7 * q)) ** 3
    for i in range(9): put(x, i * .72, .5 * np.sin(2 * np.pi * 46 * np.arange(int(R * .3)) / R) * dec(.3, .07)); put(x, i * .72 + .2, .35 * np.sin(2 * np.pi * 40 * np.arange(int(R * .3)) / R) * dec(.3, .07))
    save("dread182.wav", x, .7); x = Z(1.8); put(x, 0, .6 * N(.8, 500, 3600, -.3) * bump(.8)); put(x, .9, .8 * N(.85, 300, 2400, -.4) * bump(.85)); save("breath182.wav", x, .35)
def weaver():
    """SCP-183 (user 2026-12-29: more visceral cutting; music that sounds more like thread)."""
    q01 = lambda u, a, b: a * (b / a) ** u
    def strand(f, L, bright, hold):   # a very thin line pulled very tight: stiff (its overtones run sharp), hardly any body, and slack taken up as it's let go
        n = int(R * L); q = np.arange(n) / R; x = np.zeros(n); B = 7e-4; bend = 1 + .011 * np.exp(-q / .05)
        for h in range(1, 15):
            fh = f * h * np.sqrt(1 + B * h * h)
            if fh > 15000: break
            a = abs(np.sin(np.pi * h * .13)) / h ** bright; d = hold / (1 + .22 * h)
            for w in (-1, 1): x += a * .5 * np.sin(2 * np.pi * np.cumsum(fh * bend * (1 + w * .0007)) / R + U(0, 6)) * np.exp(-q / d)
        return norm(x)
    def drag(L, f0, f1):   # a fingertip along it: tiny catches, close together, over a hiss
        k = int(L * 420); return .6 * hits(int(R * L), np.sort(U(0, L * .96, k)), 2600, 11000, .0009) + .3 * sweep(L, lambda u: q01(u, f0, f1), .35, lambda q: np.sin(np.pi * q))
    # five notes, picked with a nail
    for k, f in enumerate((587.33, 698.46, 783.99, 880.0, 1046.5)):
        x = Z(2.6); put(x, 0, .22 * drag(.09, 3000, 5200)); put(x, .075, .25 * N(.02, 3500, 14000, 0) * dec(.02, .0016)); y = strand(f, 2.4, 1.15, .62); put(x, .078, .75 * y)
        put(x, .08, .1 * strand(f * 2.003, 1.6, .4, .3) * (1 + .7 * np.sin(2 * np.pi * U(23, 31) * np.arange(int(R * 1.6)) / R)))   # (it buzzes where it's tied)
        save(f"pluck183_{k}.wav", echo(x, .13, 1.1) * np.clip((2.6 - np.arange(len(x)) / R) / .4, 0, 1), .22)   # (quieter than the first notes were: user 2026-12-29, "louder now than before")
    # one of them being drawn along: it creaks, and the note climbs
    for k in range(2):
        L = 1.9; n = int(R * L); q = np.arange(n) / R; f = 300 * (1 + (.9 + .5 * k) * (q / L) ** 1.4) * (1 + .006 * np.sign(np.sin(2 * np.pi * 17 * q + 3 * np.sin(2 * np.pi * 1.3 * q)))); ph = 2 * np.pi * np.cumsum(f) / R; e = np.clip(q / .12, 0, 1) * np.clip((L - q) / .5, 0, 1)
        x = sum(np.sin(h * ph * (1 + .0012 * h)) / h ** .8 for h in range(1, 11)) * e * (.55 + .45 * np.sin(2 * np.pi * 17 * q + 3 * np.sin(2 * np.pi * 1.3 * q))); x = .5 * norm(x) + .5 * drag(L, 1800, 5600); put(x, L - .5, .4 * strand(620 + 90 * k, .5, .8, .2)); save(f"draw183_{k}.wav", echo(x, .15), .19)
    # it gives: a tick, both ends whipping away
    x = Z(1.0); put(x, 0, .8 * N(.03, 2500, 14000, 0) * dec(.03, .002)); put(x, .001, .6 * strand(1870, .9, .5, .12))
    for at in (.012, .05): put(x, at, .45 * sweep(.2, lambda u: q01(u, 7500, 1600), .4, lambda q: np.clip(q / .05, 0, 1) * (1 - q) ** 2))
    save("snap183.wav", echo(x, .12), .34)
    # ---- what it does to people
    def wet(L, f0, f1, g=1.):   # something soft coming apart and staying wet
        n = int(R * L); q = np.arange(n) / R; x = sweep(L, lambda u: q01(u, f0, f1), .75, lambda p: np.clip(p / .06, 0, 1) * np.exp(-p * 3.2)) * (1 + .7 * np.sin(2 * np.pi * U(24, 40) * q + 2 * np.sin(2 * np.pi * 7 * q))); k = int(38 * L); pops = Z(L)
        for at in np.sort(U(0, L * .8, k)): f = U(320, 1100); m = U(.012, .03); w = np.arange(int(R * m)) / R; put(pops, at, U(.2, .7) * np.sin(2 * np.pi * np.cumsum(f * (1 + 1.6 * w / m)) / R) * np.sin(np.pi * w / m) ** .6)   # (bubbles)
        return g * (.75 * norm(x) + .45 * norm(pops))
    def slit(L, g=1.): return g * (sweep(L, lambda u: q01(u, 8800, 2300), .5, lambda p: np.clip(p / .03, 0, 1) * (1 - p) ** 1.3) + .5 * hits(int(R * L), np.sort(U(0, L * .8, 40)), 2200, 9000, .0022))
    def drips(x, a, b, n, g):
        for at in np.sort(U(a, b, n)): f = U(700, 1500); w = np.arange(int(R * .035)) / R; put(x, at, g * U(.4, 1) * np.sin(2 * np.pi * np.cumsum(f * (1 + 2.2 * w / .035)) / R) * np.exp(-w / .009)); put(x, at, g * .4 * N(.03, 1200, 6000, -.3) * dec(.03, .004))
    # slowly: skin, opened as you lean on it
    for k in range(2):
        x = Z(1.2); put(x, 0, .16 * strand(430 + 60 * k, .9, .9, .3)); put(x, .02, slit(.34, .55)); put(x, .1, wet(.5, 1900, 620, .5)); drips(x, .55, 1.1, 4, .12); save(f"nick183_{k}.wav", np.tanh(1.2 * echo(x, .1)), .5)
    # at a walk: into the meat of the arm, dragged across, and out
    for k in range(3):
        x = Z(1.8); put(x, 0, .22 * strand(330 + 40 * k, 1.2, .9, .4)); put(x, 0, .5 * sub(.25, 130, 52, .06)); put(x, .01, slit(.2, .9)); put(x, .05, wet(.7, 1500, 330, 1.)); put(x, .16, slit(.16, .45)); put(x, .2, .5 * wet(.55, 900, 260)); drips(x, .7, 1.7, 9, .2); save(f"cut183_{k}.wav", np.tanh(1.7 * echo(x, .1)), .72)
    # at a run: right through. The line hums, a joint goes, and what was held together isn't
    for k in range(2):
        x = Z(3.0); put(x, 0, .42 * strand(210 + 30 * k, 2.2, .7, .8)); put(x, 0, 1.0 * sub(.4, 170, 38, .1)); put(x, .006, slit(.16, 1.)); put(x, .03, 1.1 * wet(.5, 1700, 300)); put(x, .05, .9 * crack(.06, 620)); put(x, .085, .7 * crack(.05, 900)); put(x, .13, .55 * crack(.04, 1300)); put(x, .16, wet(.9, 800, 190, .9))
        for i, at in enumerate(np.cumsum(U(.17, .24, 5)) + .3): put(x, at, (.5 - .08 * i) * sweep(.17, lambda u: q01(u, 2600, 900), .6, lambda p: np.sin(np.pi * p) ** .7 * (1 - p)))   # (in spurts)
        put(x, .95, .9 * sub(.4, 95, 34, .09)); put(x, .95, .55 * N(.25, 90, 700, -.6) * dec(.25, .05)); put(x, 1.02, wet(.6, 700, 220, .55)); drips(x, 1.4, 2.8, 12, .22); save(f"sever183_{k}.wav", np.tanh(1.8 * echo(x, .13)), .85)
    x = Z(.3); put(x, .02, N(.06, 1500, 8000, -.1) * dec(.06, .008)); put(x, .09, .8 * N(.08, 900, 6000, -.2) * dec(.08, .01)); save("snip183.wav", x, .5)
def architect():
    # a room arriving: stone under load, a long way down, then a door's worth of air
    L = 5.5; n = int(R * L); q = np.arange(n) / R; e = np.clip(q / 1.6, 0, 1) * np.clip((L - q) / 1.8, 0, 1); x = .9 * N(L, 24, 130, -.8) * e
    for f0, f1, a in ((71, 58, .5), (113, 96, .3), (187, 140, .16)): x += a * np.sin(2 * np.pi * np.cumsum(f0 + (f1 - f0) * q / L + 3 * np.sin(2 * np.pi * .7 * q)) / R) * e * (.6 + .4 * np.sin(2 * np.pi * 9 * q)) ** 2
    put(x, 1.2, .5 * hits(int(R * 3), np.sort(U(0, 2.8, 70)), 200, 2600, .012)); put(x, 4.0, .5 * N(1.4, 120, 900, -.5) * bump(1.4)); save("grow184.wav", x, .75)
    L = 14.0; n = int(R * L); q = np.arange(n) / R; x = .6 * N(L, 30, 210, -.8) * (.7 + .3 * np.sin(2 * np.pi * q / 7)) + .12 * N(L, 300, 1400, -.4) * (.5 + .5 * np.sin(2 * np.pi * q * 2 / 14 + 2)) ** 3; save("rooms184.wav", A.loop(x), .4)
    L = 4.0; n = int(R * L); q = np.arange(n) / R; x = sum(a * np.sin(2 * np.pi * f * q) for f, a in ((50, .5), (100, .7), (150, .2), (200, .3), (300, .12), (400, .08))) + .08 * N(L, 900, 4000, -.2); save("magnet184.wav", A.loop(x), .3)
    x = Z(.9); put(x, 0, .9 * N(.1, 200, 5000, -.3) * dec(.1, .012)); put(x, .02, .7 * ring(.8, [212, 530, 1180, 2240], .13)); save("clank184.wav", x, .6)
def radio():
    def hiss(L, a=.5): n = int(R * L); q = np.arange(n) / R; return a * N(L, 250, 3600, -.25) * (.8 + .2 * np.sin(2 * np.pi * q * 3 / L)) + .5 * a * hits(n, np.sort(U(0, L - .1, int(5 * L))), 900, 5000, .003)
    def am(x): S = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / R); return np.fft.irfft(S * np.clip((f - 200) / 200, 0, 1) * np.clip((3400 - f) / 700, 0, 1), len(x))     # through a small speaker
    save("hiss185.wav", A.loop(hiss(8.0)), .3)
    def talk(L, base, seed, rate=5.2):       # somebody talking, and not a word of it: a buzz through moving formants, in phrases
        g = np.random.default_rng(seed); n = int(R * L); q = np.arange(n) / R; f0 = base * (1 + .12 * np.interp(q, np.linspace(0, L, int(L * 3)), g.uniform(-1, 1, int(L * 3)))); ph = np.cumsum(f0) / R; src = 2 * (ph % 1) - 1; k = int(L * rate); pts = np.linspace(0, L, k); out = np.zeros(n)
        for lo, hi, a in ((320, 780, 1), (900, 2100, .7), (2300, 2900, .35)): fr = np.interp(q, pts, g.uniform(lo, hi, k)); c = np.exp(2j * np.pi * np.cumsum(fr) / R); w = int(R * .004); ker = np.exp(-np.arange(w * 3) / w) / w; out += a * np.real(np.convolve(src * np.conj(c), ker)[:n] * c)
        env = np.interp(q, pts, np.where(g.random(k) < .2, .05, g.uniform(.5, 1, k))); phr = np.clip(np.sin(2 * np.pi * q / 3.7 + seed) * 4 + 2.6, 0, 1); return norm(out * env * phr)
    for i, b in enumerate((112, 96, 188)): L = 11.0; save(f"voice185_{i}.wav", A.loop(am(.85 * talk(L, b, 30 + i)) + hiss(L, .28)), .42)
    L = 10.0; q = np.arange(int(R * L)) / R; x = hiss(L, .5)
    for i in range(8): put(x, .5 + i * 1.2, .5 * bump(.3) * 0 + 0 * N(.3, 700, 900))
    def key(L, s, f, u, gap): 
        x = np.zeros(int(R * L)); t0 = .3
        while t0 < L - 2:
            for c in s:
                for e in c: d = u * (3 if e == '-' else 1); m = int(R * d); w = np.sin(2 * np.pi * f * np.arange(m) / R) * np.clip(np.minimum(np.arange(m), np.arange(m)[::-1]) / 90, 0, 1); i0 = int(t0 * R); x[i0:i0 + m] += w[:max(0, len(x) - i0)]; t0 += d + u
                t0 += 2 * u
            t0 += gap
        return x
    save("dots185.wav", A.loop(hiss(L, .55) + .35 * am(key(L, ['...'], 640, .09, 1.1))), .4); L = 12.0; save("cqd185.wav", A.loop(hiss(L, .4) + .5 * am(key(L, ['-.-.', '--.-', '-..'], 520, .075, .5))), .4)
    L = 9.0; q = np.arange(int(R * L)) / R; g = ((q % .6) < .3) * np.clip(np.minimum(q % .6, .3 - q % .6) / .006, 0, 1); save("beep185.wav", A.loop(hiss(L, .35) + .5 * np.sin(2 * np.pi * 1000 * q + 2 * np.sin(2 * np.pi * .4 * q)) * g), .4)
    # the first tune anybody ever broadcast (Adam, 1847), on one fiddle, a long way off
    mel = [(64, 2), (64, 1), (64, 1), (67, 2), (67, 2), (69, 1.5), (69, .5), (65, 1), (69, 1), (72, 3), (67, 1), (67, 1), (64, 1), (62, 1), (60, 2), (64, 1), (65, 1), (67, 2), (65, 1), (62, 1), (60, 4)]; bt = .46; L = sum(d for _, d in mel) * bt + 1.0; n = int(R * L); x = np.zeros(n); t0 = .3
    for m, d in mel:
        k = int(R * d * bt * .98); q = np.arange(k) / R; f = 440 * 2 ** ((m - 69 + 12) / 12); ph = 2 * np.pi * np.cumsum(f * (1 + .006 * np.sin(2 * np.pi * 5.6 * q) * np.clip(q / .25, 0, 1))) / R; w = sum(np.sin(h * ph) / h ** 1.1 for h in range(1, 11)) * np.clip(q / .06, 0, 1) * np.clip((d * bt - q) / .07, 0, 1); i0 = int(t0 * R); x[i0:i0 + k] += w[:n - i0]; t0 += d * bt
    save("fiddle185.wav", A.loop(.55 * am(norm(x)) + hiss(L, .4)), .42)
    save("keys185.wav", (lambda x: [put(x, i * .13, .5 * np.sin(2 * np.pi * (1650 + 90 * (i * 5 % 4)) * np.arange(int(R * .06)) / R) * dec(.06, .03)) for i in range(4)] and x)(Z(.7)), .35)
    # and the other end of the dial
    L = 9.0; n = int(R * L); q = np.arange(n) / R; up = np.clip(q / 4, 0, 1); x = N(L, 60, 6000, -.2) * up ** 3 * (q < 4) + np.sin(2 * np.pi * np.cumsum(40 * 2 ** (up * 6)) / R) * up ** 2 * .5 * (q < 4); e = np.where(q >= 4, np.exp(-(q - 4) / 1.3), 0); x = x * .6 + e * (1.2 * N(L, 22, 160, -.6) + .9 * N(L, 200, 9000, -.3) + .6 * np.sign(np.sin(2 * np.pi * 31 * q))); save("bang185.wav", np.tanh(1.6 * x), .95)
def front():      # SCP-186: a wax cylinder of guns a long way off, somebody whistling
    L = 24.0; n = int(R * L); q = np.arange(n) / R; r = np.random.default_rng(186); x = np.zeros(n)
    for _ in range(46): k = int(R * 2.2); i0 = r.integers(0, n - k); b = np.cumsum(r.standard_normal(k)); b -= np.convolve(b, np.ones(900) / 900, 'same'); x[i0:i0 + k] += norm(b) * np.exp(-np.arange(k) / R / r.uniform(.25, .7)) * np.clip(np.arange(k) / R / .03, 0, 1) * r.uniform(.2, 1)
    mel = [(69, 1.5), (71, .5), (72, 2), (71, 1), (69, 1), (64, 3), (69, 1), (72, 1), (76, 3), (74, 1), (72, 2), (71, 1), (68, 1), (69, 4)]; t = 3.0; w = np.zeros(n)
    for m, d in mel: k = int(R * d * .5); p = np.arange(k) / R; f = 440 * 2 ** ((m - 57) / 12); w[int(t * R):int(t * R) + k] += np.sin(2 * np.pi * np.cumsum(f * (1 + .008 * np.sin(2 * np.pi * 5 * p))) / R) * np.clip(p / .05, 0, 1) * np.clip((d * .5 - p) / .06, 0, 1); t += d * .5
    c = np.zeros(n)
    for i in np.arange(0, L, 60 / 160): c[int(i * R):int(i * R) + 300] += .5 * r.standard_normal(min(300, n - int(i * R))) * np.exp(-np.arange(min(300, n - int(i * R))) / 60)
    f = r.random(n) > .9993; c += f * r.standard_normal(n) * 1.2; y = .8 * norm(x) + .16 * w + .16 * c + .10 * N(L, 300, 4000); S = np.fft.rfft(y); fr = np.fft.rfftfreq(n, 1 / R); y = np.fft.irfft(S * np.clip((fr - 90) / 90, 0, 1) * np.clip((3600 - fr) / 900, 0, 1), n); save("front186.wav", A.loop(np.tanh(1.3 * norm(y))), .5)
def waltz():      # SCP-187's record: a slow waltz of our own, on a felted piano
    bt = .72; bars = [(45, (60, 64), 76), (50, (60, 65), 77), (43, (59, 62), 74), (48, (60, 64), 72), (41, (60, 65), 69), (47, (59, 62), 74), (40, (56, 62), 71), (45, (60, 64), 69), (45, (60, 64), 81), (50, (60, 65), 77), (43, (59, 65), 79), (48, (60, 64), 76), (41, (57, 60), 77), (47, (59, 62), 71), (40, (56, 62), 68), (45, (60, 64), 69)]; L = len(bars) * 3 * bt + 2.4; n = int(R * L); x = np.zeros(n)
    def note(t, m, a, d):
        k = min(int(R * d), n - int(t * R)); p = np.arange(k) / R; f = 440 * 2 ** ((m - 69) / 12); x[int(t * R):int(t * R) + k] += a * sum(np.sin(2 * np.pi * f * h * p) * np.exp(-p * (1.1 + .9 * h)) / h ** 1.7 for h in range(1, 6)) * np.clip(p / .012, 0, 1) * np.clip((d - p) / .1, 0, 1)
    for i, (b, ch, m) in enumerate(bars):
        t = .1 + i * 3 * bt; note(t, b, .55, 2.6); [note(t + k * bt, c, .22, 1.3) for k in (1, 2) for c in ch]; note(t, m, .5, 2.2)
        if i % 2 == 0: note(t + 2 * bt, m - 2 + (i % 4), .3, 1.2)
    save("waltz187.wav", A.loop(norm(x) + .02 * N(L, 300, 5000) + .3 * (np.random.default_rng(7).random(n) > .99985)), .4)
ALL = dict(front=front, waltz=waltz, specs=specs, sun=sun, lucky=lucky, rider=rider, weaver=weaver, architect=architect, radio=radio)
for n, f in ALL.items():
    if not _only or n in _only: f()
