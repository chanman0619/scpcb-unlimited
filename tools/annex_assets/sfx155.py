"""SCP-155's room: spinning up and down, fans, tape drives, the strain of a job, the clock, keys, a line printer. All synthesised.
Run: python tools/annex_assets/sfx155.py"""
import numpy as np, sys
sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, t, save, put, hits, ring, fade, norm, loop
rng = np.random.default_rng(155); A.rng = rng; A.B.rng = rng; U = rng.uniform
sw = lambda f: np.sin(2 * np.pi * np.cumsum(f) / R)

def spin(up):
    L = 4.2 if up else 3.4; tt = t(L); k = tt / L; e = (1 - np.exp(-tt / 1.1)) if up else np.exp(-tt / 1.0)
    x = .5 * sw(40 + 380 * e) + .22 * sw(80 + 765 * e) + .12 * sw(200 + 1900 * e) + .5 * norm(band(len(tt), 200, 4500, -.4)) * e; put(x, .02, 1.6 * norm(hits(int(R * .4), [.0, .05, .16], 120, 2600, .03)))
    save("spinup155.wav" if up else "spindown155.wav", fade(x * (.25 + .75 * e), .01, .8 if up else .5), .7)
def fans(): n = int(R * 6.6); tt = np.arange(n) / R; save("fans155.wav", loop(norm(band(n, 90, 2400, -.55)) + .1 * np.sin(2 * np.pi * 118 * tt) + .06 * np.sin(2 * np.pi * 236.5 * tt)), .5)
def tape():
    n = int(R * 7.6); x = .12 * norm(band(n, 300, 5000, -.2)); at = .1
    while at < 6.8:   # a run of tape, the brake, a pause
        L = U(.18, .9); m = int(R * L); q = np.arange(m) / R; f = U(260, 420); put(x, at, (.35 * sw(f * np.minimum(1, q / .06)) + .4 * norm(band(m, 900, 5200, -.1)) * (.7 + .3 * np.sin(2 * np.pi * 27 * q))) * np.minimum(1, q / .03) * np.minimum(1, (L - q) / .03)); put(x, at + L, .8 * norm(hits(int(R * .2), [0, .018], 250, 3200, .012))); at += L + U(.08, .5)
    save("tape155.wav", loop(x), .5)
def strain():
    n = int(R * 6.6); tt = np.arange(n) / R; th = .55 + .45 * np.sin(2 * np.pi * 1.5 * tt) ** 3; x = (.8 * np.sin(2 * np.pi * 46 * tt) + .5 * np.sin(2 * np.pi * 69.3 * tt + 1)) * th + .16 * np.sin(2 * np.pi * 923 * tt) * np.sin(2 * np.pi * .75 * tt) ** 2 + .1 * np.sin(2 * np.pi * 931 * tt) + .2 * norm(band(n, 40, 260, -.5)); save("strain155.wav", loop(np.tanh(1.4 * x)), .6)
def small():
    x = hits(int(R * .12), [0.001], 1200, 5200, .004) + .5 * ring(.12, (1850, 3120), .012)[:int(R * .12)]; save("tick155.wav", x, .5)
    tt = t(.16); save("beep155.wav", fade(np.tanh(2 * np.sin(2 * np.pi * 988 * tt)) * .7, .004, .02), .4)
    x = np.zeros(int(R * 1.3)); [put(x, a, fade(np.sin(2 * np.pi * f * t(.5)) * np.exp(-t(.5) / .16) + .3 * np.sin(2 * np.pi * 3.01 * f * t(.5)) * np.exp(-t(.5) / .05), .002, .05)) for a, f in ((0, 784), (.16, 988), (.32, 1319))]; save("done155.wav", x, .5)
    x = np.zeros(int(R * 1.5)); at = .02
    while at < 1.3: put(x, at, norm(hits(int(R * .08), [0, .035 + U(0, .015)], 700, 5200, .006)) * U(.5, 1)); at += U(.07, .16)
    save("keys155.wav", x, .5)
def geiger():
    n = int(R * 8.6); x = np.zeros(n); at = .1
    while at < 8.4: put(x, at, ring(.03, (2600, 4100), .003) * U(.5, 1)); at += rng.exponential(.38) + .01
    save("geiger155.wav", loop(x), .45)
def printer():
    # a band printer: a motor, twenty lines, each a rip of hammers and the paper stepping up
    L = 5.6; n = int(R * L); tt = np.arange(n) / R; g = np.minimum(1, tt / .25) * np.clip((L - tt) / .4, 0, 1); x = (.16 * norm(band(n, 150, 2600, -.3)) + .1 * np.sin(2 * np.pi * 196 * tt)) * g
    for i in range(20):
        at = .35 + i * .235; m = int(R * U(.1, .17)); q = np.arange(m) / R; put(x, at, norm(band(m, 500, 7500, -.15)) * (.35 + .65 * (np.sin(2 * np.pi * 105 * q) > .1)) * np.minimum(1, q / .004) * np.minimum(1, (m / R - q) / .01) * U(.7, 1)); put(x, at + .178, .4 * norm(band(int(R * .03), 300, 2400, -.2)) * np.exp(-np.arange(int(R * .03)) / R / .01))
    put(x, .05, .7 * norm(hits(int(R * .3), [0, .09], 150, 2600, .02))); put(x, 5.18, .7 * norm(hits(int(R * .3), [0, .07], 150, 2600, .02))); save("print155.wav", np.tanh(1.5 * x), .65)
    n = int(R * .42); q = np.arange(n) / R; x = norm(band(n, 1100, 9500, 0)) * (.5 + .5 * np.sign(np.sin(2 * np.pi * (60 + 160 * q) * q))) * np.sin(np.pi * np.minimum(1, q / .36)) ** .7; save("tear155.wav", fade(x, .01, .06), .5)
spin(True); spin(False); fans(); tape(); strain(); small(); geiger(); printer(); print("ok")
