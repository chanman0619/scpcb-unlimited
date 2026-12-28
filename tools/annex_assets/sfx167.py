"""Sounds for the 167-177 round, all synthesised. Writes game/assets/annex/*.wav.
Run: python tools/annex_assets/sfx167.py [names]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, t, env, save, put, hits, ring, formant, voice, fade, VOW, norm, loop
rng = np.random.default_rng(167); A.rng = rng; A.B.rng = rng; U = rng.uniform
sin = lambda f, tt: np.sin(2 * np.pi * (np.cumsum(f) / R if np.ndim(f) else f * tt))
Z = lambda L: np.zeros(int(R * L))
def N(L, lo, hi, tilt=-.3): return norm(band(int(R * L), lo, hi, tilt))
def dec(L, d, at=0): q = np.arange(int(R * L)) / R; return np.exp(-np.clip(q - at, 0, None) / d) * np.clip(q / .002, 0, 1)
def bump(L): q = np.arange(int(R * L)) / R; return np.sin(np.pi * q / L) ** 2
def echo(x, taps, tail=1.5):
    z = np.concatenate([x, np.zeros(int(R * tail))]); y = z.copy()
    for d, g in taps: i = int(d * R); y[i:] += z[:-i] * g
    return y

def maze():
    x = Z(1.6); put(x, 0, N(1.0, 60, 900, -.5) * bump(1.0)); put(x, .95, N(.5, 45, 420, -.5) * dec(.5, .09) * 1.6); put(x, .96, .5 * ring(.6, (170, 263, 410), .16)); save("door167.wav", echo(x, ((.11, .4), (.23, .28), (.37, .18))), .65)
    x = Z(.7); put(x, 0, .5 * hits(int(R * .3), [0, .06], 2500, 8000, .006)); put(x, .2, ring(.4, (1900, 3100, 4700), .05)); put(x, .22, .6 * N(.2, 500, 4000) * dec(.2, .02)); save("padlock167.wav", x, .55)
    save("paint167.wav", np.concatenate([N(.28, 900, 6500, -.1) * bump(.28), Z(.05), .8 * N(.33, 900, 5500, -.1) * bump(.33)]), .4)
    L = 1.7; q = t(L); x = .5 * np.tanh(2 * sin(130 + 50 * q + 14 * np.sin(2 * np.pi * 7 * q), q)) * bump(L) * (np.abs(np.sin(2 * np.pi * 19 * q)) ** 3) + .35 * N(L, 200, 1800, -.4) * bump(L); y = Z(2.2); put(y, 0, x); put(y, 1.5, .9 * N(.4, 60, 600, -.5) * dec(.4, .06)); save("chest167.wav", y, .55)
    x = Z(5.4)
    for i in range(8): put(x, .15 + i * .62 + U(-.03, .03), (N(.16, 70, 700, -.5) * dec(.16, .035) + .25 * N(.16, 900, 3500) * dec(.16, .02)) * (.4 + .6 * np.sin(np.pi * (i + .7) / 8.4)))
    save("steps167.wav", echo(x, ((.09, .55), (.21, .42), (.38, .3), (.61, .2)), 1.2), .5)
def coins():
    x = Z(1.3); put(x, 0, .5 * N(.7, 700, 5200, -.2) * bump(.7))
    for a in np.sort(U(.02, .95, 46)): f = U(2600, 5200); put(x, a, U(.15, .8) * ring(.16, (f, f * 1.52, f * 2.3), U(.012, .05)))
    save("coins167.wav", x, .5)
def calc():
    q = t(.16); save("beep168.wav", np.sign(sin(2050, q)) * env(len(q), .002, .3) * (q < .13), .35); save("key168.wav", hits(int(R * .05), [0], 1800, 7000, .004), .4)
    x = Z(1.1); [put(x, a, g * (N(.12, 500, 6500, -.1) * dec(.12, .012) + .5 * ring(.12, (1250, 2100, 3300), .02))) for a, g in ((0, 1), (.21, .7), (.34, .5), (.42, .35), (.48, .25))]; save("clatter168.wav", x, .7)
def leviathan():
    L = 12.0; q = t(L); n = len(q); x = norm(band(n, 60, 700, -.6)) * (.7 + .3 * np.sin(2 * np.pi * q / 6)) + .22 * norm(band(n, 1200, 6500, -.2)) + .35 * sin(41, q) * np.clip(np.sin(2 * np.pi * q / 6 - .6), 0, 1); save("sonar169.wav", loop(x), .45)
    L = 7.5; q = t(L); f = 58 + 26 * np.sin(np.pi * q / L) ** 2 - 14 * q / L + 1.5 * np.sin(2 * np.pi * 3.1 * q); x = np.tanh(1.8 * sin(f, q) + .8 * sin(f * 2.01, q) + .4 * sin(f * 3.02, q)) * np.sin(np.pi * q / L) ** 1.3 + .3 * norm(band(len(q), 50, 420, -.6)) * bump(L); save("groan169.wav", echo(x, ((.31, .4), (.74, .25)), 2), .75)
    L = 17.0; q = t(L); n = len(q); g = np.clip(q / 3, 0, 1) * np.clip((L - q) / 5, 0, 1); x = (norm(band(n, 22, 140, -.6)) * (.75 + .25 * np.sin(2 * np.pi * .43 * q)) + .5 * sin(33 + 3 * np.sin(2 * np.pi * .2 * q), q) + .22 * norm(band(n, 140, 900, -.6))) * g
    for a in np.sort(U(1.5, 14.5, 60)): put(x, a, U(.05, .22) * ring(.3, (U(900, 1700), U(2000, 3300), U(3600, 5200)), U(.02, .07)))
    for a in np.sort(U(2, 14, 24)): put(x, a, U(.1, .3) * N(.25, 120, 1300, -.5) * dec(.25, .03))
    save("breath169.wav", x, .85)
    L = 7.0; q = t(L); x = Z(L)
    for a in np.arange(.1, 6.4, .115): put(x, a + U(-.01, .01), (.3 + .7 * min(1, a / 3)) * (N(.07, 900, 5200) * dec(.07, .008)))
    save("needles169.wav", x + .1 * norm(band(len(q), 300, 2500)) * bump(L), .45)
def glue():
    save("glue170.wav", np.concatenate([N(.22, 300, 3200, -.3) * bump(.22), .6 * N(.05, 1500, 7000) * dec(.05, .008), Z(.1)]), .45)
    x = Z(.8); put(x, 0, N(.5, 40, 420, -.6) * dec(.5, .07) * 1.5); put(x, .01, .4 * ring(.6, (110, 187, 301), .15)); put(x, .07, .4 * hits(int(R * .3), np.sort(U(0, .25, 9)), 500, 3500, .01)); save("shove170.wav", x, .8)
    x = Z(2.0); put(x, 0, hits(int(R * .7), np.sort(U(0, .6, 40) ** 1.2), 200, 2600, .02)); put(x, .5, 1.3 * N(.8, 40, 700, -.6) * dec(.8, .14)); put(x, .62, .5 * hits(int(R * 1.2), np.sort(.0 + U(0, 1.0, 34)), 700, 5000, .012)); save("tear170.wav", x, .85)
def foam():
    L = 9.0; n = int(R * L); x = .25 * N(L, 1800, 10000, -.05) * (.8 + .2 * np.sin(2 * np.pi * np.arange(n) / R / 3)) + hits(n, np.sort(U(0, L - .1, 420)), 1500, 8000, .005) * .55
    for a in np.sort(U(0, L - .3, 26)): m = int(R * U(.05, .12)); q = np.arange(m) / R; put(x, a, .35 * np.sin(2 * np.pi * np.cumsum(U(250, 520) * (1 + 7 * q)) / R) * np.sin(np.pi * np.arange(m) / m))
    save("foam171.wav", loop(x), .4)
    L = 1.5; x = N(L, 200, 2600, -.4) * bump(L) + .4 * N(L, 2500, 9000) * bump(L) ** 2 + .5 * hits(int(R * L), np.sort(U(.1, 1.3, 60)), 1200, 7000, .006); save("wade171.wav", x, .55)
    L = 4.2; x = sum(np.roll(norm(formant(voice([b * k for k in (1, 1.0, 1.01, .99, .98)], L, .5), VOW[0])), int(U(0, .05) * R)) * g for b, g in ((98, .8), (131, .7), (147, .6), (196, .6), (247, .4), (294, .35), (392, .2))); save("choir171.wav", echo(fade(x, .9, 1.6), ((.17, .3), (.33, .2)), 1.5), .4)
def tick(x, a, g=1.0, f=2600): put(x, a, g * (N(.04, 1500, 8000, 0) * dec(.04, .004) + .5 * ring(.04, (f, f * 1.7), .008)))
def gearman():
    x = Z(4.0)
    for k in range(6):
        for i in range(9): tick(x, .1 + k * .62 + i * .045, .6 + .04 * i, 2300 + 120 * k)
    put(x, 0, .12 * N(4.0, 200, 1200) * (np.abs(np.sin(2 * np.pi * .8 * t(4.0))) ** 2)); save("wind172.wav", x, .55)
    x = Z(3.6); a = 0; d = .07
    while a < 3.1: tick(x, a, .9 - .15 * a, 2400 - 260 * a); a += d; d *= 1.13
    put(x, 3.15, .8 * ring(.4, (620, 1410), .09)); save("stop172.wav", x, .55)
    x = Z(1.0); [tick(x, a, g) for a, g in ((0, .7), (.12, .5), (.16, .5), (.2, .5))]; put(x, .3, ring(.5, (840, 1730, 2900), .07)); put(x, .3, .8 * N(.1, 200, 2500) * dec(.1, .015)); save("module172.wav", x, .6)
    x = Z(.6); tick(x, 0, .5, 3300); tick(x, .08, .6, 3000); tick(x, .15, .5, 3500); put(x, .25, ring(.3, (1500, 2600, 4100), .05)); save("pick172.wav", x, .5)
    x = Z(1.0); put(x, 0, 1.6 * N(.5, 200, 7000, -.25) * dec(.5, .035)); put(x, 0, sin(120 * np.exp(-t(.3) / .1) + 60, t(.3)) * dec(.3, .06)); put(x, .12, .3 * ring(.5, (1900, 3300), .1)); save("pistol172.wav", echo(x, ((.08, .3), (.19, .2)), .8), .8)
    x = Z(1.2); put(x, 0, hits(int(R * .8), np.sort(U(0, .6, 26) ** 1.3), 2200, 9500, .01)); [put(x, a, .5 * ring(.4, (U(1800, 4000), U(4000, 6500)), .06)) for a in (0, .05, .14, .3)]; save("crack172.wav", x, .65)
    x = Z(4.5); put(x, 0, 1.4 * N(.5, 60, 1500, -.4) * dec(.5, .07)); put(x, 0, hits(int(R * 1.5), np.sort(U(0, 1.2, 70) ** 1.4), 1500, 9000, .012))
    for a in np.sort(4.0 * U(0, 1, 46) ** 1.8): put(x, a, U(.15, .6) * ring(.35, (U(1200, 4200), U(4200, 7000)), U(.02, .12)))
    L = 2.2; q = t(L); put(x, 1.9, .5 * ring(1.6, (523, 1046, 1571), .5)); save("break172.wav", x, .75)
def dummy():
    for k in range(3):
        L = 1.5; n = int(R * L); x = Z(L); a = .02
        while a < 1.25: d = U(.09, .2); f = U(330, 470) + 40 * k; put(x, a, norm(np.resize(formant(voice([f, f * U(.9, 1.2), f * U(.85, 1.1)], d, .2), [(U(500, 950), 160, 1), (U(1500, 2700), 300, .6), (3400, 500, .2)]), int(R * d))) * bump(d) ** .5); a += d + U(.01, .07)
        save(f"talk174_{k}.wav", x + .05 * hits(n, U(0, 1.3, 9), 900, 3000, .01), .4)
    L = 4.6; q = t(L); x = sum(sin(f * (1 + .01 * np.sin(2 * np.pi * (.3 + i * .2) * q)), q) * g for i, (f, g) in enumerate(((65, 1), (69.3, .8), (138, .3), (147, .25), (622, .04), (659, .04)))) * bump(L) + .2 * N(L, 100, 700, -.5) * bump(L); save("dread174.wav", x, .55)
def treasure():
    x = Z(1.5)
    for a in np.sort(U(0, 1.2, 26)): m = U(.03, .12); put(x, a, U(.3, 1) * N(m, 1500, 9500, 0) * bump(m))
    save("rustle175.wav", x, .4)
    x = Z(1.5); put(x, 0, .9 * N(.8, 250, 3400, -.3) * bump(.8) * (.6 + .4 * np.abs(sin(23, t(.8))))); put(x, .75, .8 * ring(.6, (310, 720, 1190, 2150), .14)); put(x, .75, N(.2, 80, 1500, -.4) * dec(.2, .04)); save("plate175.wav", x, .65)
    x = Z(1.4); [put(x, a, .8 * N(.4, 200, 2600, -.4) * bump(.4)) for a in (0, .3)]; put(x, .7, N(.3, 60, 700, -.5) * dec(.3, .06)); put(x, .75, .4 * hits(int(R * .6), np.sort(U(0, .5, 30)), 500, 3500, .01)); save("dig175.wav", x, .6)
def factory():
    x = Z(.9)
    for i in range(5): put(x, .01 + i * .083, N(.12, 90, 520, -.4) * dec(.12, .02))
    save("shots176.wav", x, .4)
    L = 2.4; q = t(L); x = sin(52 - 9 * q, q) * dec(L, .5) + .5 * N(L, 40, 300, -.5) * dec(L, .35) + .12 * sin(3100, q) * dec(L, .5); save("flash176.wav", x, .55)
def chess():
    x = Z(1.1); put(x, 0, .8 * N(.6, 150, 1500, -.4) * bump(.6)); put(x, .55, .8 * N(.2, 80, 900, -.5) * dec(.2, .03)); put(x, .5, .3 * ring(.3, (1300, 2200), .03)); save("drawer177.wav", x, .55)
    x = Z(2.0); put(x, 0, 1.4 * N(.3, 80, 1800, -.4) * dec(.3, .04)); put(x, .02, ring(.4, (430, 910), .05))
    for a in np.sort(.1 + 1.6 * U(0, 1, 32) ** 1.5): put(x, a, U(.2, .7) * (ring(.1, (U(1300, 2100), U(2600, 3900)), .014) + .5 * N(.1, 600, 4000) * dec(.1, .008)))
    save("board177.wav", x, .8)
ALL = [maze, coins, calc, leviathan, glue, foam, gearman, dummy, treasure, factory, chess]
if __name__ == "__main__":
    for f in ALL:
        if not _only or f.__name__ in _only: f()
