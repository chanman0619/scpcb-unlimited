"""Sounds for the 188-197 round, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx189.py [names]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, save, put, hits, norm
rng = np.random.default_rng(189); A.rng = rng; A.B.rng = rng; U = rng.uniform
Z = lambda L: np.zeros(int(R * L)); T = lambda L: np.arange(int(R * L)) / R
def N(L, lo, hi, tilt=-.3): return norm(band(int(R * L), lo, hi, tilt))
def dec(L, d): q = T(L); return np.exp(-q / d) * np.clip(q / .002, 0, 1)
def room(x, wet=.25, L=.9):
    k = N(L, 200, 5200, -.6) * dec(L, L * .24); m = len(x) + len(k); y = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(k, m), m)[:len(x)]; return x / np.abs(x).max() + wet * y / np.abs(y).max()
def clip():       # SCP-189: clippers, going through it
    L = 3.4; q = T(L); f = 118 + 6 * np.sin(q * 5) - 14 * np.clip(np.sin(q * 4.1), 0, 1); ph = 2 * np.pi * np.cumsum(f) / R; x = sum(np.sin(ph * h) / h ** .8 for h in range(1, 22)); x = np.tanh(x) * .5 + .3 * N(L, 2500, 9000) * (.5 + .5 * np.sign(np.sin(ph))) * (.35 + np.clip(np.sin(q * 4.1), 0, 1)); a = np.clip(q / .05, 0, 1) * np.clip((L - q) / .12, 0, 1); save("clip189.wav", x * a, .4)
def calliope():   # SCP-190: a steam organ a long way off, playing a waltz of our own; the whistles don't quite agree
    bt = .30; bars = [(48, (64, 67), [76, 79, 84]), (55, (62, 65), [83, 79, 77]), (55, (62, 65), [74, 77, 83]), (48, (64, 67), [84, 0, 79]), (48, (64, 67), [76, 79, 84]), (53, (65, 69), [86, 84, 81]), (55, (62, 65), [79, 83, 86]), (48, (64, 67), [84, 0, 0]), (45, (60, 64), [81, 80, 81]), (50, (62, 65), [86, 81, 77]), (43, (62, 65), [79, 78, 79]), (48, (64, 67), [84, 79, 76]), (53, (65, 69), [81, 84, 89]), (48, (64, 67), [88, 84, 79]), (55, (62, 65), [77, 74, 71]), (48, (64, 67), [72, 0, 84])]
    L = len(bars) * 3 * bt + 1.4; x = Z(L); off = {m: U(-.16, .16) for m in range(30, 100)}
    def pipe(at, m, d, a):
        k = int(R * d); p = np.arange(k) / R; f = 440 * 2 ** ((m - 69 + off[m]) / 12) * (1 + .012 * np.exp(-p / .03) * -1 + .004 * np.sin(2 * np.pi * 6.3 * p + m)); ph = 2 * np.pi * np.cumsum(f) / R; e = np.clip(p / .018, 0, 1) * np.clip((d - p) / .03, 0, 1); br = band(k, f[-1] * .8, f[-1] * 3.5, -.2); y = np.sin(ph) + .34 * np.sin(2 * ph) + .2 * np.sin(3 * ph) + .06 * np.sin(5 * ph) + .22 * br / (np.abs(br).max() + 1e-9); i = int(at * R); x[i:i + k] += a * y * e
    for r, (b, ch, mel) in enumerate(bars):
        t0 = .05 + r * 3 * bt; drag = .02 * np.sin(r * 1.3); pipe(t0, b, bt * .9, .8)
        for k in (1, 2): [pipe(t0 + k * bt + drag, c, bt * .55, .3) for c in ch]
        for k, m in enumerate(mel):
            if m: pipe(t0 + k * bt, m, bt * (1.7 if k + 1 < 3 and not mel[k + 1] else .88), .62)
    F = np.fft.rfft(room(x, .5, 1.8)); f = np.fft.rfftfreq(len(x), 1 / R); save("calliope190.wav", np.fft.irfft(F / (1 + (f / 3400) ** 4), len(x)), .55)
def toys():
    for k in range(3):   # rubber on concrete, harder than it should be
        L = .5; q = T(L); f = U(150, 190); x = np.sin(2 * np.pi * np.cumsum(f * (1 + 1.1 * np.exp(-q / .012))) / R) * dec(L, .07) + .5 * np.sin(2 * np.pi * f * 4.6 * q) * dec(L, .03) + .5 * N(L, 500, 5000) * dec(L, .008); save(f"bounce190_{k}.wav", room(x, .22, .5), .75)
    L = 2.2; x = Z(L); put(x, .0, 1.0 * N(.9, 25, 160, -.5) * dec(.9, .2)); put(x, .0, .9 * np.sin(2 * np.pi * np.cumsum(38 + 46 * np.exp(-T(1.2) / .07)) / R) * dec(1.2, .3)); put(x, .01, .4 * N(.3, 400, 3500) * dec(.3, .04)); put(x, .1, .16 * hits(int(R * 1.4), np.sort(rng.exponential(.35, 26).clip(0, 1.2)), 900, 4200, .01)); save("stomp190.wav", np.tanh(1.6 * room(x, .3, 1.2)), .9)
    # a trumpet that's mostly felt
    L = 1.5; q = T(L); f = 330 * (1 + .55 * np.clip(q / .35, 0, 1) - .25 * np.clip((q - .8) / .5, 0, 1)) * (1 + .03 * np.sin(2 * np.pi * 27 * q)); ph = 2 * np.pi * np.cumsum(f) / R; x = np.tanh(2.2 * sum(np.sin(ph * h) / h ** .7 for h in range(1, 14)) / 3) * np.clip(q / .06, 0, 1) * np.clip((L - q) / .35, 0, 1) + .25 * N(L, 700, 6000) * np.clip((L - q) / 1.2, 0, 1); save("trumpet190.wav", room(x, .4, 1.3), .7)
    L = 1.1; x = Z(L)    # the rod: a whip, and four quick turns, and a knock
    for i, at in enumerate((.02, .12, .2, .27)): k = .16; put(x, at, (.6 + .1 * i) * N(k, 900 + 300 * i, 5200, -.2) * np.sin(np.pi * T(k) / k) ** 2)
    for at in (.34, .37, .41): put(x, at, .6 * np.sin(2 * np.pi * U(760, 980) * T(.09)) * dec(.09, .018) + .3 * N(.09, 1500, 6000) * dec(.09, .006) if False else (np.sin(2 * np.pi * U(760, 980) * T(.09)) * .6 + .3 * N(.09, 1500, 6000)) * dec(.09, .016))
    save("knot190.wav", room(x, .2, .5), .7)
    L = .7; x = Z(L); put(x, .0, .9 * np.sin(2 * np.pi * np.cumsum(500 * np.exp(-T(.25) / .05) + 90) / R) * dec(.25, .05)); put(x, .02, .5 * N(.5, 800, 7000) * dec(.5, .1)); [put(x, .1 + i * .06, .25 * np.sin(2 * np.pi * f * T(.3)) * dec(.3, .09)) for i, f in enumerate((1568, 2093, 2637))]; save("gone190.wav", room(x, .3, .8), .55)   # and then it isn't there
    L = 1.3; x = Z(L); q = T(1.0); put(x, .0, .5 * np.sin(2 * np.pi * np.cumsum(230 + 90 * np.clip(q, 0, 1) + 34 * np.sin(2 * np.pi * 13 * q)) / R) * (np.sin(2 * np.pi * 19 * q) > -.2) * np.clip((1 - q) / .2, 0, 1) + .2 * N(1.0, 600, 4000) * (np.sin(2 * np.pi * 19 * q) > .1)); put(x, 1.0, .9 * N(.25, 120, 1500, -.4) * dec(.25, .04)); save("lid190.wav", room(x, .15, .4), .45)
def girl():       # SCP-191: a music box, not wound very tight
    mel = [76, 79, 83, 81, 79, 0, 74, 76, 79, 76, 72, 0, 74, 77, 81, 79, 76, 0, 72, 0, 67, 72]; L = len(mel) * .36 + 2.5; x = Z(L); at = .05
    for i, m in enumerate(mel):
        d = .3 + .006 * i
        if m: f = 440 * 2 ** ((m - 69) / 12); q = T(1.8); put(x, at, (np.sin(2 * np.pi * f * q) + .35 * np.sin(2 * np.pi * f * 3.01 * q) * np.exp(-q / .12) + .15 * np.sin(2 * np.pi * f * 5.4 * q) * np.exp(-q / .04)) * dec(1.8, .5) * U(.7, 1)); put(x, at, .1 * N(.03, 2500, 9000) * dec(.03, .006))
        at += d
    save("tune191.wav", room(x, .25, 1.0), .5)
def xray():       # SCP-192: the hum climbs, a relay, and then it has one; and what follows
    L = 4.6; q = T(L); f = 50 + 60 * np.clip(q / 3.8, 0, 1) ** 1.6; ph = 2 * np.pi * np.cumsum(f) / R; x = sum(np.sin(ph * h) / h ** 1.1 for h in (1, 2, 3, 4, 6, 8, 12)) * (.2 + .8 * np.clip(q / 3.6, 0, 1)) * np.clip((L - q) / .25, 0, 1); x += .5 * np.sin(2 * np.pi * np.cumsum(400 + 1500 * np.clip(q / 3.8, 0, 1) ** 2) / R) * .25 * np.clip((L - q) / .25, 0, 1); put(x, .02, 1.6 * N(.06, 300, 4000) * dec(.06, .012)); save("xray192.wav", room(x, .15, .6), .5)
    L = 1.5; x = Z(L); put(x, 0, 1.0 * N(.12, 150, 3000) * dec(.12, .02)); q = T(.5); put(x, .02, .8 * np.tanh(3 * np.sin(2 * np.pi * 100 * q)) * (.7 + .3 * N(.5, 1000, 8000)) * np.clip((.5 - q) / .06, 0, 1)); put(x, .52, 1.2 * N(.14, 100, 2400) * dec(.14, .025)); save("expose192.wav", room(x, .3, .9), .75)
    L = .8; x = Z(L); put(x, 0, 1.0 * N(.05, 700, 7000) * dec(.05, .006)); put(x, .012, .9 * N(.09, 250, 2600) * dec(.09, .014)); put(x, .045, .6 * N(.05, 900, 6000) * dec(.05, .008)); put(x, .02, .7 * np.sin(2 * np.pi * 120 * T(.2)) * dec(.2, .04)); save("snap192.wav", room(x, .2, .5), .7)
def snail():      # SCP-193: a nose, thoroughly blown; and the burner
    L = 1.5; q = T(L); e = np.clip(q / .08, 0, 1) * np.clip((1.05 - q) / .25, 0, 1); f = 128 + 40 * np.sin(q * 5.2) + 10 * N(L, 3, 30, 0); ph = 2 * np.pi * np.cumsum(f) / R; x = (.55 * np.tanh(4 * np.sin(ph) + 1.5) * (.6 + .4 * np.sin(2 * np.pi * 31 * q)) + .8 * N(L, 700, 6500)) * e; save("blow193.wav", room(x, .15, .4), .5)
    L = 5.2; q = T(L); e = np.clip((q - .5) / .15, 0, 1) * np.clip((L - q) / .8, 0, 1); x = 1.0 * N(L, 40, 500, -.5) * e + .45 * N(L, 500, 5000, -.6) * e * (.8 + .2 * N(L, 2, 14, 0)); [put(x, .1 + i * .13, .5 * N(.02, 2000, 9000) * dec(.02, .003)) for i in range(3)]; put(x, .5, 1.4 * N(.4, 40, 400) * dec(.4, .09)); save("burner193.wav", room(x, .15, .7), .6)
def whiskey():    # SCP-195: a cork and four swallows; and a heart
    L = 2.3; x = Z(L); put(x, .02, .9 * np.sin(2 * np.pi * np.cumsum(420 + 500 * np.exp(-T(.12) / .02)) / R) * dec(.12, .025)); put(x, .02, .3 * N(.05, 1500, 8000) * dec(.05, .008))
    for i, at in enumerate((.45, .85, 1.22, 1.62)): q = T(.26); f = 190 + 260 * np.clip(q / .16, 0, 1) ** 1.4 + 14 * i; put(x, at, .7 * np.sin(2 * np.pi * np.cumsum(f) / R) * np.sin(np.pi * np.clip(q / .2, 0, 1)) + .12 * N(.26, 300, 2500) * np.sin(np.pi * q / .26))
    save("drink195.wav", room(x, .12, .3), .5)
    L = .8; x = Z(L); [put(x, at, a * np.sin(2 * np.pi * np.cumsum(44 + 30 * np.exp(-T(.22) / .03)) / R) * dec(.22, .05)) for at, a in ((.01, 1), (.26, .7))]; save("heart195.wav", x, .7)
def last():       # SCP-196: it comes apart, and each time it slips; SCP-197: a can, and the ivy
    L = 9.0; q = T(L); x = .6 * sum(np.sin(2 * np.pi * np.cumsum(f * (1 + .02 * np.sin(2 * np.pi * .3 * q + f)) * (1 - .25 * q / L)) / R) / (i + 1) for i, f in enumerate((55, 82.5, 116, 233, 349))) * np.clip(q / 2, 0, 1) * np.clip((L - q) / 3, 0, 1); a = .5 * N(L, 200, 4000, -.6) * np.clip(q / 4, 0, 1) ** 2 * np.clip((L - q) / 2, 0, 1); save("paradox196.wav", room(x + a, .5, 2.0), .75)
    L = 1.6; q = T(L); s = N(L, 150, 6000, -.4) * np.exp(-np.abs(q - 1.0) / .22) * (q < 1.02); x = s + 0; put(x, 1.02, 1.1 * np.sin(2 * np.pi * np.cumsum(60 + 50 * np.exp(-T(.5) / .05)) / R) * dec(.5, .1)); save("jump196.wav", room(x, .3, .8), .7)
    L = 2.4; q = T(L); e = np.clip(q / .2, 0, 1) * np.clip((L - q) / .5, 0, 1); x = .45 * N(L, 900, 7000, -.2) * e * (.75 + .25 * N(L, 4, 25, 0)); [put(x, U(.1, 2.0), .3 * np.sin(2 * np.pi * np.cumsum(U(500, 1300) * (1 + .6 * T(.05) / .05)) / R) * dec(.05, .012)) for _ in range(60)]; save("water197.wav", room(x, .12, .3), .4)
    L = 2.2; x = Z(L); [put(x, U(0, 1.9), U(.2, .8) * N(.16, U(900, 2200), 8000, -.2) * dec(.16, U(.012, .05))) for _ in range(90)]; q = T(L); x += .3 * N(L, 300, 3000, -.5) * np.sin(np.pi * q / L) ** 2; save("ivy197.wav", room(x, .15, .4), .55)
def vine():       # SCP-197: the runners come off the wall, wind round, creak tight, and drag
    L = 3.8; q = T(L); x = Z(L); [put(x, U(0, 1.4), U(.3, .9) * N(.2, U(700, 1900), 8000, -.2) * dec(.2, U(.02, .06))) for _ in range(80)]; [put(x, U(1.0, 3.4), U(.2, .7) * N(.14, U(900, 2400), 8000, -.2) * dec(.14, U(.01, .04))) for _ in range(90)]
    for k in range(9): t0 = .5 + k * .32; l = U(.25, .5); f = U(90, 210) * (1 + .5 * T(l) / l); put(x, t0, .45 * np.sign(np.sin(2 * np.pi * np.cumsum(f) / R)) * (.5 + .5 * N(l, 20, 90, 0)) * np.sin(np.pi * T(l) / l) ** 2 * .5)
    x += .55 * N(L, 120, 1500, -.7) * np.clip((q - 1.0) / 1.2, 0, 1) * np.clip((L - q) / .5, 0, 1) * (.7 + .3 * N(L, 5, 20, 0)); put(x, 3.2, .9 * N(.5, 60, 900, -.8) * dec(.5, .12)); save("pull197.wav", room(x, .2, .5), .75)
ALL = dict(vine=vine, last=last, whiskey=whiskey, clip=clip, calliope=calliope, toys=toys, girl=girl, xray=xray, snail=snail)
for n, f in ALL.items():
    if not _only or n in _only: f()
