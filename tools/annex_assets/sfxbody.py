"""The player's own body as a debuff builds up (user 2026-12-27): body_<family>_<0..2>.wav, faint to bad. All synthesised, no voices.
Run: python tools/annex_assets/sfxbody.py"""
import numpy as np, sys
sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, save, put, hits, fade, norm, formant
rng = np.random.default_rng(1227); A.rng = rng; A.B.rng = rng; U = rng.uniform
N = lambda L: int(R * L); T = lambda L: np.arange(N(L)) / R; sw = lambda f: np.sin(2 * np.pi * np.cumsum(f) / R)
def out(name, k, x, peak): save(f"body_{name}_{k}.wav", fade(np.tanh(1.2 * norm(x)), .004, .06), peak)

def breath(L, inward, trem=0, nose=False, wet=0, open_=1.0):
    """One breath: throat noise through the mouth (or the nose); trem = how unsteady."""
    q = T(L); n = len(q); u = q / L
    F = [(330, 160, 1), (1050, 420, .35), (2600, 900, .3)] if nose else [(620 * open_, 260, .9), (1450 * open_, 420, .8), (2850, 800, .55), (4600, 1500, .28)] if inward else [(480 * open_, 260, 1), (1150 * open_, 380, .6), (2400, 800, .28)]
    x = norm(formant(band(n, 180, 8000 if inward else 5000, -.25), F)); e = np.sin(np.pi * u ** (.62 if not inward else .85)) ** 1.3
    if trem: r = np.cumsum(U(5.5, 8.5) + 1.6 * np.sin(2 * np.pi * 1.3 * q + U(0, 6))) / R; e = e * (1 - trem * (.5 + .5 * np.sin(2 * np.pi * r)))
    y = x * e
    if wet:
        at = .05
        while at < L - .12: d = U(.02, .06); m = N(d); p = np.arange(m) / R; f = U(240, 760); put(y, at, wet * U(.2, .6) * sw(f * (1 + .9 * p / d)) * np.sin(np.pi * p / d)); at += U(.02, .09)
    return y
def line(L, parts):
    x = np.zeros(N(L))
    for at, g, y in parts: put(x, at, g * y)
    return x
def heart(k):
    bpm, beats = ((74, 3), (104, 5), (142, 8))[k]; b = 60 / bpm; x = np.zeros(N(b * beats + .4))
    for i in range(beats):
        for off, g, f in ((0, 1, 52), (min(.3, b * .36), .62, 64)): q = T(.3); put(x, .02 + i * b + off, g * (sw(f + 46 * np.exp(-q / .018)) * np.exp(-q / .07) + .2 * norm(band(len(q), 60, 420, -.5)) * np.exp(-q / .035)))
    return x
def stomach(k):
    L = (.9, 1.7, 2.7)[k]; q = T(L); n = len(q); x = np.zeros(n)
    f = (64, 58, 50)[k] * (1 + .5 * np.sin(2 * np.pi * U(.5, .9) * q + U(0, 6)) + .25 * np.sin(2 * np.pi * U(2, 3.4) * q)); ph = np.cumsum(f) / R
    x = formant(np.maximum(0, np.sin(2 * np.pi * ph)) ** 6 * (1 + .5 * norm(band(n, 2, 24, 0))), [(170, 90, 1), (340, 130, .6), (690, 200, .22)]); x = norm(x) * np.sin(np.pi * q / L) ** .7 * (.55 + .45 * np.sin(2 * np.pi * U(1.2, 2) * q + U(0, 6)))
    for _ in range((3, 7, 12)[k]): d = U(.04, .12); p = T(d); g = U(130, 330); put(x, U(.05, L - .2), U(.15, .4) * sw(g * (1 + U(.4, 1.5) * p / d)) * np.sin(np.pi * p / d))
    return x
def swallow():
    x = np.zeros(N(.75)); put(x, .05, .5 * norm(hits(N(.1), [.0, .03], 500, 3000, .008))); q = T(.22); put(x, .14, sw(210 - 90 * q / .22) * np.sin(np.pi * q / .22) * .8 + .5 * norm(band(len(q), 150, 1200, -.4)) * np.exp(-q / .05)); put(x, .4, .35 * norm(hits(N(.08), [0], 700, 3500, .006))); return x
def hiss(L, g=1):   # in through the teeth
    q = T(L); return g * norm(formant(band(len(q), 1800, 11000, 0), [(3300, 900, .7), (5600, 1500, 1), (8200, 1800, .6)])) * np.minimum(1, q / (.25 * L)) * np.minimum(1, (L - q) / .05) * (.85 + .15 * np.sin(2 * np.pi * 9 * q))
def creak(k):   # skin drawn tight
    L = (.7, 1.2, 1.9)[k]; q = T(L); r = (34, 27, 22)[k] * (1 + .7 * np.sin(np.pi * q / L)) * (1 + .1 * norm(band(len(q), 1, 14, 0))); ph = np.cumsum(r) / R; i = np.flatnonzero(np.diff(np.floor(ph)) > 0); x = np.zeros(len(q)); x[i] = U(.5, 1, len(i))
    return norm(formant(x + .012 * band(len(q), 200, 3000, -.2), [(240, 60, 1), (610, 110, .7), (1240, 220, .35)])) * np.sin(np.pi * q / L) ** .6
def ticks(k):
    n = (5, 11, 22)[k]; L = (.6, 1.0, 1.6)[k]; a = np.sort(U(.02, L - .1, n)); x = norm(hits(N(L), list(a), 1300, 6500, .004)) + .6 * norm(hits(N(L), list(a[::3]), 350, 1500, .014)); 
    if k == 2: put(x, .1, .5 * creak(1))
    return x
def scratch(k):
    n = (3, 6, 11)[k]; g = (.2, .17, .135)[k]; x = np.zeros(N(n * g + .3))
    for i in range(n): d = g * U(.6, .85); q = T(d); put(x, .04 + i * g + U(-.01, .01), U(.6, 1) * norm(band(len(q), 900 if i % 2 else 1300, 6500, -.2)) * np.sin(np.pi * q / d) ** .8 * (.55 + .45 * np.sign(np.sin(2 * np.pi * U(75, 110) * q))))
    return x
def ring(k):
    L = (2.2, 3.4, 4.8)[k]; q = T(L); f = (5200, 4600, 4100)[k]; return (np.sin(2 * np.pi * f * q) + .55 * np.sin(2 * np.pi * (f + 5) * q + 1) + .25 * np.sin(2 * np.pi * f * 1.503 * q)) * np.sin(np.pi * q / L) ** 1.2 + (0, .15, .35)[k] * sw(np.full(len(q), 58.0)) * np.sin(np.pi * q / L) ** 2
def teeth(k):
    L = (.6, 1.1, 1.8)[k]; x = np.zeros(N(L + .15)); at = .03
    while at < L: put(x, at, U(.45, 1) * norm(hits(N(.05), [0], 1700, 7000, .0035)) + .3 * norm(hits(N(.05), [0], 600, 1800, .008))[:N(.05)]); at += U(.062, .085) if rng.random() > .1 else U(.13, .2)
    return x + .16 * line(L + .15, [(0, 1, breath(L, False, .6))])
def joint(k):
    a = ((.03, .11), (.03, .09, .24, .3), (.03, .08, .12, .3, .37, .55, .6))[k]; x = np.zeros(N(1.0)); put(x, 0, norm(hits(N(.9), list(a), 700, 4200, .006)) + .8 * norm(hits(N(.9), list(a), 140, 700, .02))); return x

for k in range(3):
    out("heart", k, heart(k), (.5, .6, .72)[k]); out("stomach", k, stomach(k), (.4, .5, .6)[k]); out("skin", k, creak(k), (.35, .42, .5)[k]); out("shell", k, ticks(k), (.35, .45, .55)[k]); out("itch", k, scratch(k), (.32, .4, .5)[k]); out("ring", k, ring(k), (.1, .15, .2)[k]); out("teeth", k, teeth(k), (.35, .45, .55)[k]); out("joint", k, joint(k), (.4, .5, .6)[k])
b = breath
out("shaky", 0, line(1.5, [(0, .9, b(1.4, False, .55))]), .35); out("shaky", 1, line(2.7, [(0, .8, b(1.0, True, .5)), (1.1, 1, b(1.5, False, .7))]), .45); out("shaky", 2, line(3.5, [x for i in range(5) for x in ((i * .66, .85, b(.3, True, .4)), (i * .66 + .32, 1, b(.33, False, .5)))]), .55)
out("anger", 0, line(1.4, [(0, 1, b(1.3, False, 0, True))]), .4); out("anger", 1, line(2.2, [(0, .7, b(.8, True, 0, True)), (.9, 1, b(1.1, False, .15, True))]), .5); out("anger", 2, line(2.9, [x for i in range(3) for x in ((i * .93, .7, b(.4, True, 0, True)), (i * .93 + .42, 1, b(.48, False, .25, True)))]), .6)
out("sigh", 0, line(1.7, [(0, 1, b(1.6, False, 0, open_=.92))]), .32); out("sigh", 1, line(3.0, [(0, .7, b(1.0, True)), (1.1, 1, b(1.8, False, .15, open_=.88))]), .42); out("sigh", 2, line(3.7, [(0, .7, b(.35, True, .3)), (.4, .8, b(.35, True, .3)), (.8, .9, b(.5, True, .3)), (1.45, 1, b(2.1, False, .6, open_=.86))]), .5)
out("pain", 0, line(.6, [(0, 1, hiss(.45))]), .35); out("pain", 1, line(1.8, [(0, 1, hiss(.6)), (.68, .8, b(1.0, False, .45))]), .45); out("pain", 2, line(2.8, [(0, .9, hiss(.32)), (.4, 1, hiss(.65)), (1.15, 1, b(.7, False, .65)), (1.95, .8, b(.7, False, .7))]), .55)
out("wet", 0, line(1.9, [(0, .7, b(.8, True)), (.85, 1, b(1.0, False, .15, wet=.25))]), .4); out("wet", 1, line(2.6, [(0, .8, b(1.0, True, .2, wet=.5)), (1.1, 1, b(1.4, False, .3, wet=.8))]), .5); out("wet", 2, line(3.4, [(0, 1, b(.5, True, .2, wet=.9)), (.6, .9, b(.7, False, .5, wet=1.2)), (1.5, 1, b(.55, True, .2, wet=1)), (2.1, 1, b(1.2, False, .6, wet=1.4))]), .6)
out("yawn", 0, line(2.6, [(0, .8, b(1.1, True)), (1.2, 1, b(1.4, False, open_=.85))]), .32); out("yawn", 1, line(3.3, [(0, 1, b(1.7, True, open_=.74)), (1.7, .9, b(1.5, False, open_=.7))]), .42); out("yawn", 2, line(4.3, [(0, 1, b(2.3, True, .08, open_=.68)), (2.3, .95, b(1.9, False, .12, open_=.64))]), .5)
out("gasp", 0, line(.8, [(0, 1, b(.5, True))]), .4); out("gasp", 1, line(1.9, [(0, 1, b(.42, True)), (.55, .8, b(1.2, False, .5))]), .5); out("gasp", 2, line(2.6, [(0, 1, b(.36, True)), (.45, .7, b(.4, False, .5)), (.9, .9, b(.35, True, .3)), (1.3, .9, b(1.2, False, .7))]), .6)
save("body_swallow.wav", fade(swallow(), .004, .05), .4); print("ok")
