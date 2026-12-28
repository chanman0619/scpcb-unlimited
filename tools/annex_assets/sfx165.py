"""SCP-165's feeding and the flamethrower, all synthesised. Run: python tools/annex_assets/sfx165.py"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, t, env, save, put, hits, norm, loop
rng = np.random.default_rng(165); A.rng = rng; A.B.rng = rng; U = rng.uniform
sin = lambda f, q: np.sin(2 * np.pi * f * q)
# feeding: thousands of tiny jaws - dry clicks in surges - over sand dragged about, and a few duller tugs under it
for k in range(4):
    L = 1.7; n = int(R * L); q = np.arange(n) / R; surge = np.clip(.35 + .65 * np.sin(2 * np.pi * U(2.6, 3.8) * q + U(0, 6)), 0, 1) ** 1.6
    x = np.zeros(n)
    for m in range(620):
        at = U(0, L - .03); i = int(at * R); g = surge[i]
        if rng.random() > .25 + g: continue
        d = int(R * U(.002, .007)); y = np.exp(-np.arange(d) / (d * .22)) * np.sin(2 * np.pi * U(1500, 5200) * np.arange(d) / R + U(0, 6)); x[i:i + d] += y * U(.15, 1) * (.35 + g)
    x = norm(x) + .42 * norm(band(n, 900, 6500, -.3)) * surge
    for m in range(5): d = int(R * U(.05, .09)); put(x, U(.05, L - .2), .5 * norm(band(d, 130, 900, -.4)) * env(d, .006, .025))
    f = np.minimum(1, np.minimum(q / .06, (L - q) / .3)); save(f"bite165_{k}.wav", norm(np.tanh(1.6 * norm(x))) * f, .62)
# the flamethrower: lighting up, burning (a loop), and going out
n = int(R * .7); q = np.arange(n) / R; x = norm(band(n, 60, 1500, -.6)) * np.minimum(1, q / .05) * np.exp(-q / .22) + .4 * norm(band(n, 1500, 8000, -.1)) * np.exp(-q / .07); save("flamestart165.wav", x, .75)
L = 4.6; n = int(R * L); g = 1 + .28 * norm(band(n, 3, 14)); x = norm(band(n, 45, 420, -.5)) * g + .55 * norm(band(n, 420, 3200, -.45)) * g ** 1.5 + .2 * norm(band(n, 3200, 9500, -.1)); save("flameloop165.wav", loop(norm(np.tanh(1.3 * x)), .5), .7)
n = int(R * .8); q = np.arange(n) / R; x = norm(band(n, 60, 900, -.5)) * np.exp(-q / .09) + .35 * norm(band(n, 2200, 9000, 0)) * np.exp(-q / .2); save("flamestop165.wav", x, .5)
# the canister: a quarter turn, a hiss, out; in, a turn, and pressure up
n = int(R * 2.3); x = np.zeros(n)
def clunk(at, f, g): m = int(R * .16); w = np.arange(m) / R; put(x, at, g * (sum(np.sin(2 * np.pi * f * h * w) * np.exp(-w / d) for h, d in ((1, .05), (2.3, .03), (3.9, .018))) + .7 * norm(band(m, 700, 6000)) * np.exp(-w / .01)))
clunk(.05, 420, .7); m = int(R * .5); put(x, .1, .4 * norm(band(m, 2500, 10000, 0)) * np.exp(-np.arange(m) / R / .12)); clunk(.5, 250, .6); clunk(1.35, 230, 1); clunk(1.7, 480, .6); m = int(R * .45); put(x, 1.75, .3 * norm(band(m, 1500, 9000, 0)) * np.linspace(0, 1, m) ** 2 * np.minimum(1, np.linspace(1, 0, m) * 12)); save("flameload165.wav", x, .65)
