"""Sounds for the 156-165 round, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx156.py [names]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, t, env, save, put, hits, ring, formant, voice, fade, VOW, norm, loop
rng = np.random.default_rng(156); A.rng = rng; A.B.rng = rng; U = rng.uniform
sin = lambda f, tt: np.sin(2 * np.pi * (np.cumsum(f) / R if np.ndim(f) else f * tt))
def echo(x, taps, tail=1.5):
    z = np.concatenate([x, np.zeros(int(R * tail))]); y = z.copy()
    for d, g in taps: i = int(d * R); y[i:] += z[:-i] * g
    return y

def howl():
    for k in range(2):
        L = 3.2 + k * .6; x = fade(formant(voice([210, 330 + 30 * k, 385, 380, 360, 300, 220], L, .06), [(520, 160, 1), (900, 200, .5), (2100, 500, .1)]), .35, 1.0); y = fade(formant(voice([250, 300, 440, 430, 330], L * .7, .06), [(600, 180, 1), (1100, 260, .4)]), .4, .9)
        z = np.zeros(len(x) + R); put(z, 0, norm(x)); put(z, .9 + .3 * k, .45 * norm(y)[: len(z) - int(R * 1.3)]); save(f"howl156_{k}.wav", echo(z, ((.19, .35), (.43, .25), (.81, .14)), 2), .55)
def gasp():
    n = int(R * 1.5); q = np.arange(n) / R; x = formant(band(n, 250, 7500, -.15), [(700, 300, .7), (1700, 400, 1), (3600, 900, .5)]) * np.clip(q / .55, 0, 1) ** 1.6 * (q < .62) + .5 * formant(band(n, 200, 4500, -.35), [(500, 200, 1), (1300, 300, .5)]) * np.exp(-((q - 1.0) / .18) ** 2); save("gasp156.wav", x, .75)
def field():
    L = 60.0; n = int(R * L); q = np.arange(n) / R; g = .55 + .45 * np.sin(2 * np.pi * q / 11) * np.sin(2 * np.pi * q / 7.3 + 1); x = norm(band(n, 80, 900, -.6)) * g + .3 * norm(band(n, 1500, 7000, -.2)) * g ** 3 + .05 * np.sin(2 * np.pi * 55 * q) * (1 + np.sin(2 * np.pi * q / 9)); save("field156.wav", fade(x, 2.5, 4), .5)
def creep():
    L = 5.6; n = int(R * L); x = np.zeros(n)
    for at in np.sort(U(0, L - .4, 46)): m = int(R * U(.05, .2)); q = np.arange(m) / m; put(x, at, (norm(band(m, 120, 1400, -.4)) + .7 * np.sin(2 * np.pi * np.cumsum(U(90, 240) * (1 + q)) / R)) * np.sin(np.pi * q) ** 2 * U(.2, 1))
    save("creep157.wav", loop(x), .5)
    n = int(R * .7); q = np.arange(n) / R; save("stick157.wav", norm(band(n, 90, 1600, -.4)) * np.exp(-q / .09) + sin(150 + 260 * np.exp(-q / .06), q) * np.exp(-q / .12) + hits(n, [.05, .11, .2, .33], 300, 2600, .02, .7), .75)
def arm():
    L = 3.4; q = t(L); x = .5 * np.tanh(2 * sin(96 + 5 * np.sin(2 * np.pi * .9 * q), q)) + .3 * sin(389 + 9 * np.sin(2 * np.pi * 1.7 * q), q) + .12 * sin(1168.0, q) + .3 * norm(band(len(q), 300, 3200, -.3)); save("arm158.wav", loop(x), .5)
    L = 9.0; n = int(R * L); q = np.arange(n) / R; f = 24 + 90 * np.clip(q / 7, 0, 1) ** 1.6; x = .8 * np.tanh(1.5 * sin(f, q)) + .35 * sin(f * 3.01, q) + .4 * norm(band(n, 200, 2600, -.4)) * np.clip(q / 7, 0, 1) + .7 * hits(n, np.arange(.4, 7.6, .62), 160, 1800, .04); save("boot158.wav", fade(x, .05, 1.2), .85)
    L = 6.4; q = t(L); x = sum(np.sin(2 * np.pi * np.cumsum(f * (1 + .05 * np.sin(2 * np.pi * (.4 + i * .13) * q)) * (1 + .5 * q / L)) / R) * k for i, (f, k) in enumerate(((196, .6), (294, .5), (392, .35), (587, .25), (881, .15)))) * np.sin(np.pi * q / L) ** .7 + .25 * formant(voice([170, 190, 230, 260], L, .8)[: len(q)], VOW[0]) * (q / L) ** 2 * (q < 5.7); save("lift158.wav", echo(norm(x), ((.11, .3), (.29, .22)), 1), .7)
    x = ring(1.1, (1720, 2610, 4120), .3); put(x, 0, norm(band(int(R * .05), 1500, 9000)) * env(int(R * .05), .0005, .008)); put(x, .14, .5 * norm(band(int(R * .2), 200, 1500, -.3)) * env(int(R * .2), .002, .03)); save("jar158.wav", x, .6)
def neon():
    L = 4.6; q = t(L); x = np.tanh(3 * sin(120, q)) * .5 + .3 * sin(240, q) + .25 * norm(band(len(q), 2500, 9000, 0)) * (np.abs(np.sin(2 * np.pi * 60 * q)) ** 6) + .1 * sin(3600, q); save("neon159.wav", loop(x), .4)
    n = int(R * 2.2); q = np.arange(n) / R; x = norm(band(n, 400, 8000, -.1)) * np.exp(-q / .02) + .9 * sin(58 - 20 * q, q) * np.exp(-q / .7) * (q > .04) + .5 * norm(band(n, 40, 260, -.6)) * np.exp(-q / .5); save("seal159.wav", x, .85)
def drone():
    L = 4.4; q = t(L); x = np.zeros(len(q))
    for i in range(4): f = 158 * (1 + .012 * i) * (1 + .012 * np.sin(2 * np.pi * (.7 + .31 * i) * q + i)); p = np.cumsum(f) / R; x += ((p % 1) - .5) + .5 * np.sin(4 * np.pi * p)
    x = norm(x) * .7 + .6 * norm(band(len(q), 500, 6000, -.3)) * (.7 + .3 * np.sin(2 * np.pi * 79 * q)); save("rotor160.wav", loop(x), .55)
    L = 1.3; q = t(L); x = formant(voice([900, 1500, 1750, 1300, 800], L, .5), [(1800, 500, 1), (3300, 700, .7), (900, 300, .4)]) + .3 * np.sign(sin(1480 + 300 * np.sin(2 * np.pi * 31 * q), q)); save("shriek160.wav", fade(x, .03, .25), .7)
    n = int(R * 2.4); q = np.arange(n) / R; save("acid160.wav", norm(band(n, 2500, 12000, 0)) * np.exp(-q / .8) * (.7 + .3 * norm(band(n, 5, 40))) + hits(n, np.sort(U(0, 1.8, 26)), 600, 5200, .008, .5), .5)
def hooks():
    L = 6.6; q = t(L); x = sum(np.sin(2 * np.pi * f * q + i) * (.6 + .4 * np.sin(2 * np.pi * (.15 + .07 * i) * q + i)) * k for i, (f, k) in enumerate(((61, .8), (92.5, .5), (185, .2), (1370, .035), (2110, .03), (3270, .02)))) + .15 * hits(len(q), np.sort(U(0, 6, 60)), 2600, 9500, .015); save("pull162.wav", loop(x), .5)
    x = ring(.7, (3100, 4700, 6900), .07) * .5; put(x, 0, norm(band(int(R * .3), 700, 9000, -.1)) * env(int(R * .3), .004, .05)); put(x, .12, .6 * hits(int(R * .4), [0, .04, .11, .2], 1800, 9000, .01)); save("snag162.wav", x, .65)
    x = ring(.6, (4300, 6100, 8200), .09) * .5; put(x, 0, .5 * hits(int(R * .2), [0, .03], 2500, 9000, .008)); save("unhook162.wav", x, .5)
def castaway():
    L = 8.0; n = int(R * L); q = np.arange(n) / R; x = np.tanh(2.2 * np.sin(2 * np.pi * 45 * q) * (.55 + .45 * np.sin(2 * np.pi * 15 * q))) + .35 * np.sin(2 * np.pi * 30 * q) + .06 * np.sin(2 * np.pi * 220 * q) * (1 + np.sin(2 * np.pi * 15 * q)); k = int(R * 7); save("hum163.wav", x[:k], .5)
    for nm, fs, d in (("clap163_yes", (900, 5200), .012), ("clap163_no", (180, 1700), .03)):
        n = int(R * .9); x = hits(n, [.02, .3] if nm.endswith("yes") else [.02, .42], *fs, d) ; save(nm + ".wav", x, .75)
    n = int(R * 3); x = hits(n, np.sort(U(.05, 2.7, 24)), 900, 7000, .012) + .3 * hits(n, U(.1, 2.6, 7), 200, 1500, .04); save("tinker163.wav", x, .55)
def squid():
    for k in range(2): n = int(R * .55); q = np.arange(n) / R; save(f"squirm164_{k}.wav", norm(band(n, 110, 1300, -.4)) * np.sin(np.pi * q / .55) ** 2 * (.6 + .4 * np.sin(2 * np.pi * (11 + 4 * k) * q)) + .5 * sin(130 + 170 * np.sin(np.pi * q / .55) + 25 * np.sin(2 * np.pi * 17 * q), q) * np.sin(np.pi * q / .55) ** 2, .6)
def sands():
    L = 8.6; n = int(R * L); q = np.arange(n) / R; g = .7 + .3 * np.sin(2 * np.pi * q / 4) * np.sin(2 * np.pi * q / 2.6 + 1); x = norm(band(n, 1200, 11000, -.15)) * .6 * g + norm(band(n, 90, 700, -.5)) * .5 * g ** 2; save("hiss165.wav", loop(x), .45)
    n = int(R * 1.6); x = hits(n, np.sort(U(0, 1.1, 34) ** 1.4), 1800, 9500, .012) + .5 * ring(1.6, (2300, 3650, 5100), .2)[:n]; save("glass165.wav", x, .6)
    L = 5.4; q = t(L); x = .7 * sin(100, q) + .4 * sin(200, q) + .25 * sin(2450, q) * (.6 + .4 * np.sin(2 * np.pi * 50 * q)) + .1 * norm(band(len(q), 1000, 5000)); save("field165.wav", loop(x), .4)
    n = int(R * 3); q = np.arange(n) / R; save("flame165.wav", loop(np.concatenate([norm(band(n + R, 70, 2600, -.45)) * (.75 + .25 * norm(band(n + R, 4, 20)))])), .7)
ALL = [howl, gasp, field, creep, arm, neon, drone, hooks, castaway, squid, sands]
if __name__ == "__main__":
    for f in ALL:
        if not _only or f.__name__ in _only: f()
