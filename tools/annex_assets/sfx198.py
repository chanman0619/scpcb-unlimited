"""Sounds for SCP-198, 199 and 200, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx198.py [names]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx189 as S
from sfx189 import R, T, Z, N, dec, room, save, put
rng = np.random.default_rng(198); S.rng = rng; S.A.rng = rng; S.A.B.rng = rng; U = rng.uniform
sin = lambda f, L: np.sin(2 * np.pi * np.cumsum(f * np.ones(int(R * L))) / R)
def cup():       # SCP-198: it takes hold; a swallow you'd rather not; and the weight alarm
    L = 1.5; x = Z(L); q = T(1.2); put(x, .0, .7 * N(1.2, 1800, 9000) * np.clip(q / .15, 0, 1) * np.exp(-q / .45) * (.7 + .3 * N(1.2, 20, 90, 0))); put(x, .02, .5 * sin(140 - 40 * q, 1.2) * np.exp(-q / .3)); [put(x, U(.05, .8), .3 * N(.03, 1200, 7000) * dec(.03, .004)) for _ in range(24)]; save("fuse198.wav", room(x, .1, .3), .6)
    L = 1.5; x = Z(L)
    for i, at in enumerate((.05, .5, .95)): q = T(.3); put(x, at, .8 * sin(150 + 210 * np.clip(q / .18, 0, 1) ** 1.5 + 10 * i, .3) * np.sin(np.pi * np.clip(q / .24, 0, 1)) + .18 * N(.3, 250, 1800) * np.sin(np.pi * q / .3))
    save("sip198.wav", room(x, .1, .3), .5)
    L = 2.0; q = T(L); g = (np.sin(2 * np.pi * 2 * q) > 0); f = np.where(q % 1 < .5, 1180, 880); x = np.tanh(2 * np.sin(2 * np.pi * np.cumsum(f) / R)) * np.clip(np.convolve(g, np.ones(200) / 200, "same"), 0, 1); save("alarm198.wav", room(x, .3, .9), .4)
    L = 2.6; q = T(L); x = .5 * sum(np.sin(2 * np.pi * np.cumsum(f * (1 + .12 * np.sin(np.pi * q / L))) / R) / k for k, f in ((1, 210), (2, 423), (3, 838))) * np.clip(q / .15, 0, 1) * np.clip((2.2 - q) / .2, 0, 1) + .12 * N(L, 800, 5000) * (q < 2.2); put(x, 2.2, .9 * N(.2, 200, 3000) * dec(.2, .03)); save("arm198.wav", room(x, .2, .6), .45)
def fern():      # SCP-199: one goes pop; one lets its insides go; and a cloud of them goes up
    L = .5; x = Z(L); put(x, 0, 1.2 * N(.06, 500, 9000) * dec(.06, .006)); put(x, 0, .6 * sin(330 * np.exp(-T(.12) / .05), .12) * dec(.12, .02)); put(x, .01, .35 * N(.35, 1500, 8000) * dec(.35, .06)); save("pop199.wav", room(x, .2, .5), .7)
    L = 2.6; x = Z(L); q = T(2.4); put(x, 0, 1.0 * N(.25, 150, 2600) * dec(.25, .05)); put(x, .05, .55 * N(2.4, 2200, 10000, -.1) * np.clip(q / .05, 0, 1) * np.exp(-q / .9)); [put(x, U(.1, 2.0), .3 * sin(U(300, 900) * (1 + .5 * T(.05) / .05), .05) * dec(.05, .012)) for _ in range(40)]; save("acid199.wav", room(x, .15, .5), .65)
    L = 2.4; x = Z(L); put(x, 0, 1.4 * N(1.8, 25, 500, -.7) * dec(1.8, .35)); put(x, 0, .7 * N(.4, 400, 7000) * dec(.4, .07)); put(x, 0, sin(30 + 70 * np.exp(-T(1.2) / .08), 1.2) * dec(1.2, .3)); save("boom199.wav", np.tanh(1.8 * room(x, .35, 1.4)), .9)
def moth():      # SCP-200: the mister (what comes out of the cocoon: sfx200.py)
    L = 3.0; q = T(L); x = .5 * N(L, 3500, 11000, 0) * np.clip(q / .3, 0, 1) * np.clip((L - q) / .5, 0, 1) + .1 * sin(120, L) * np.clip((L - q) / .5, 0, 1); save("mist200.wav", room(x, .1, .3), .3)
for n, f in dict(cup=cup, fern=fern, moth=moth).items():
    if not _only or n in _only: f()
