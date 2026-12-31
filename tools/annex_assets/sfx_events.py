"""Sounds of the hostile SCPs' event rooms (game/src/Annex/EventRooms), all synthesised. Writes game/assets/annex/ev*.wav.
Run: python tools/annex_assets/sfx_events.py [054 080 098 137 157 056 082 017 023 058 019 060 121 lever 075 088 008 149 153 165 140 150 160 966]"""
import sys
import numpy as np
_only = sys.argv[1:]; sys.argv = [sys.argv[0], "none"]
import sfx178 as S
from sfx178 import R, A, Z, N, dec, bump, sweep, crack, sub, echo, put, hits, norm, save
from sfx125 import formant, voice, fade, VOW
rng = np.random.default_rng(2112); S.rng = rng; A.rng = rng; A.B.rng = rng; U = rng.uniform
q01 = lambda u, a, b: a * (b / a) ** u
T = lambda L: np.arange(int(R * L)) / R
sin = lambda f, L, p=0: np.sin(2 * np.pi * f * T(L) + p)
def glide(f, L): return np.sin(2 * np.pi * np.cumsum(f(np.arange(int(R * L)) / (R * L))) / R)
def metal(fs, L, d, bend=0):   # struck steel: partials that die at their own speeds, two of each slightly apart
    x = Z(L)
    for i, f in enumerate(fs):
        for k in (1, 1.0031): x += glide(lambda u: f * k * (1 + bend * np.exp(-u * 9)), L)[:len(x)] * dec(L, d / (1 + .45 * i)) / (1 + .5 * i)
    return norm(x)
def bubble(f0, L=.09): return glide(lambda u: f0 * (1 + 1.1 * u ** 2), L) * dec(L, L * .28)
def bubbles(L, n, lo=260, hi=1500, shape=None):
    x = Z(L)
    for at in (rng.uniform(0, L - .12, n) if shape is None else np.clip(shape(rng.uniform(0, 1, n)), 0, 1) * (L - .12)): f = q01(U(0, 1), lo, hi); put(x, at, U(.2, 1) * bubble(f, U(.03, .11) * (500 / f) ** .3))
    return norm(x)
def squeal(L, f, wob=.03, grit=30):   # something dry turning under load: stick and slip
    q = T(L); fr = f * (1 + wob * np.sin(2 * np.pi * 1.7 * q) + wob * .5 * np.cumsum(rng.standard_normal(len(q))) / np.sqrt(len(q))); ph = np.cumsum(fr) / R; x = np.tanh(3 * np.sin(2 * np.pi * ph) + 1.4 * np.sin(2 * np.pi * ph * 2.01))
    return norm(x * (.55 + .45 * np.sign(np.sin(2 * np.pi * grit * q * (1 + .2 * np.sin(5 * q))))) + .25 * N(L, 1500, 7000))
def room(x, wet=.22, L=1.1): return echo(np.concatenate([x, Z(L * .7)]), wet, L)

def e054():
    # the flange: load coming on, bolts creeping, then it lets go
    x = Z(2.7); q = T(2.7)
    for at, L, f in ((0, .9, 143), (.75, .8, 171), (1.45, 1.05, 206)): put(x, at, .5 * squeal(L, f, .05, 17) * bump(L))
    for at in (.3, .95, 1.5, 1.8, 2.05, 2.25, 2.4, 2.52): put(x, at, U(.3, .6) * metal([U(700, 900), 1730, 2950], .3, .06))
    x += .35 * norm(sweep(2.7, lambda u: q01(u, 240, 1700), .8, lambda p: p ** 3)); save("ev054_strain.wav", np.tanh(1.3 * room(x)), .6)
    x = Z(3.0); put(x, 0, 1.2 * sub(.8, 130, 34, .16)); put(x, 0, .9 * metal([311, 517, 1190, 2210], 1.8, .4)); put(x, 0, .8 * N(.25, 200, 5000, -.4) * dec(.25, .03))
    for at in (.16, .31, .42, .62, .71, .93): put(x, at, U(.2, .45) * metal([U(2100, 3300), U(4400, 5600)], .5, .09))   # the bolts, along the floor
    put(x, .03, .95 * sweep(2.9, lambda u: q01(u, 3600, 1300), 1.5, lambda p: np.clip(p / .02, 0, 1) * (.35 + .65 * np.exp(-p * 5)) * np.clip((1 - p) / .4, 0, 1))); put(x, .5, .5 * bubbles(2.3, 90) * bump(2.3)); save("ev054_burst.wav", np.tanh(1.6 * room(x, .25)), .8)
    L = 8.6; x = norm(N(L, 350, 7000, -.45)) * (.8 + .2 * np.sin(2 * np.pi * T(L) / 2.667)) + .6 * norm(N(L, 90, 420, -.4)) + .55 * bubbles(L, 420, 380, 2200) + .22 * bubbles(L, 60, 150, 420); save("ev054_fall.wav", A.loop(x), .5)
    for k in range(3):
        # she comes up: the water gathers itself, a wet breath in it, and a note like a wet finger on glass
        L = 1.7; x = Z(L); put(x, 0, .7 * bubbles(1.2, 70, 200 + 60 * k, 1300, lambda u: u ** .6)); put(x, 0, .5 * sweep(1.1, lambda u: q01(u, 260, 2400), .7, lambda p: np.sin(np.pi * p ** 1.6) ** 1.5))
        for f, a in ((587, .3), (880, .17), (1318, .1), (1323, .1)): put(x, .25, a * glide(lambda u: f * 2 ** ((k * 2 - 2) / 12) * (1 + .035 * (1 - u) ** 3) * (1 + .006 * np.sin(2 * np.pi * 7 * u)), 1.4) * bump(1.4))
        put(x, .35, .45 * formant(N(.9, 400, 6500), VOW[k]) * bump(.9)); put(x, .55, .8 * hits(int(R * .6), np.sort(U(0, .5, 16)), 900, 5000, .008)); save(f"ev054_rise_{k}.wav", room(x, .3), .7)
    for k in range(2):
        x = Z(1.1); put(x, 0, .35 * sweep(.16, lambda u: q01(u, 2500, 700), .7, lambda p: p)); put(x, .13, 1.0 * N(.5, 130, 3200, -.5) * dec(.5, .07)); put(x, .13, .7 * sub(.4, 160, 60, .06)); put(x, .17, .6 * hits(int(R * .8), np.sort(rng.exponential(.12, 44).clip(0, .7)), 900, 6500, .007)); put(x, .2, .4 * bubbles(.8, 22, 300, 1200)); save(f"ev054_drop_{k}.wav", room(x, .24), .7)
    x = Z(3.2); [put(x, i * .5 + U(0, .05), (.65 - .04 * i) * squeal(.42, 420 + 55 * i + U(-20, 20), .06, 41) * bump(.42)) for i in range(5)]; put(x, 2.55, 1.0 * metal([260, 640, 1420], .6, .1)); put(x, 2.55, .6 * N(.1, 200, 2500) * dec(.1, .02)); save("ev054_wheel.wav", room(x, .2), .65)
    x = Z(3.9); put(x, 0, .6 * bubbles(3.2, 130, 130, 620, lambda u: u ** .8)); q = T(3.6); suck = formant(N(3.6, 80, 3000, -.4), [(300, 90, 1), (820, 140, .7), (1500, 260, .4)]) * (.5 + .5 * np.sin(2 * np.pi * np.cumsum(q01(q / 3.6, 7, 23)) / R)) ** 2; put(x, .1, .9 * norm(suck) * np.sin(np.pi * np.clip(q / 3.6, 0, 1) ** 1.8)); put(x, 3.35, .5 * bubble(210, .22)); save("ev054_drain.wav", room(x, .3), .7)
    x = Z(.35); put(x, 0, metal([2650, 4900, 7300], .3, .05)); save("ev054_tink.wav", x, .5)   # a bolt, bouncing

def e080():
    # a tube on its last: mains hum and its buzz, the starter ticking
    for k in range(2):
        L = 1.5; q = T(L); x = Z(L); gate = np.zeros(len(q)); at = 0
        while at < L - .1: d = U(.02, .13); gate[int(at * R):int((at + d) * R)] = U(.4, 1); at += d + U(.03, .16)
        g = np.convolve(gate, np.ones(60) / 60, "same"); x += g * (.6 * np.tanh(4 * np.sin(2 * np.pi * 100 * q)) + .3 * np.sin(2 * np.pi * 300 * q) + .35 * N(L, 2500, 9000, 0)); d = np.abs(np.diff(gate, prepend=0)) > .1; put(x, 0, .8 * hits(len(x) - 2000, np.nonzero(d)[0] / R * .9, 1800, 7000, .004)); save(f"ev080_fizz_{k}.wav", room(x, .15), .45)
        x = Z(2.4); put(x, 0, .9 * metal([190, 430, 1010], .5, .06)); put(x, 0, .7 * N(.08, 300, 4000) * dec(.08, .012)); put(x, .02, 1.0 * sub(2.2, 74 - 8 * k, 27, .6)); put(x, .05, .3 * sweep(1.3, lambda u: q01(u, 2600, 160), .9, lambda p: (1 - p) ** 1.5))
        for at in (.35, .62, 1.1, 1.75): put(x, at + U(0, .08), U(.05, .13) * metal([U(3200, 4300), 6100], .3, .05))   # the glass cooling
        save(f"ev080_out_{k}.wav", room(x, .35, 1.6), .75)
    # what it does to you: a cradle song nobody is singing, slow breath, a heart slowing down
    L = 24.6; x = Z(L)
    for i, s in enumerate((7, 3, 7, 3, 7, 10, 8, 7, 5, 2, 5, 2, 5, 8, 7, 3)):
        f = 220 * 2 ** (s / 12) * .5; at = i * 1.5 + U(0, .04)
        for h, a in ((1, .5), (2, .2), (3.01, .06), (1.005, .35)): put(x, at, a * sin(f * h, 1.5 + 1.0) * bump(2.5) if at + 2.5 < L else Z(.01))
    q = T(L); x = .55 * norm(x) * (1 + .12 * np.sin(2 * np.pi * .31 * q)); x += .3 * norm(sweep(L, lambda u: 520 + 240 * np.sin(2 * np.pi * u * L / 6), .8, lambda p: np.clip(np.sin(2 * np.pi * p * L / 6), 0, 1) ** 1.6)); x += .16 * (sin(41, L) + sin(43.3, L))
    for i in range(int(L / 1.6)): put(x, i * 1.6, .4 * sub(.35, 62, 38, .07)); put(x, i * 1.6 + .3, .25 * sub(.3, 55, 36, .06)) if i * 1.6 + .7 < L else None
    save("ev080_lull.wav", A.loop(echo(x, .35, 1.8), 1.2), .5)
    # it takes a step: nothing touches the floor, but the air is moved
    for k in range(3): x = Z(1.3); put(x, 0, .8 * sub(1.1, 58, 31, .3) * bump(1.1) * 2); put(x, .1, .4 * sweep(1.0, lambda u: q01(u, 300, 900 + 200 * k), .5, lambda p: np.sin(np.pi * p) ** 2)); put(x, .2, .22 * formant(N(.8, 300, 7000), VOW[k + 1]) * bump(.8)); save(f"ev080_step_{k}.wav", room(x, .4, 1.5), .4)
    x = Z(2.6); put(x, 0, .5 * squeal(.16, 310, .02, 60) * bump(.16)); put(x, .15, 1.2 * metal([170, 390, 880, 2100], 1.2, .16)); put(x, .15, 1.0 * sub(.5, 120, 42, .1)); put(x, .15, .8 * N(.12, 200, 5000, -.2) * dec(.12, .02))
    for i in range(6): put(x, .3 + i * .055, .5 * metal([240 + 12 * i, 560], .2, .03)); put(x, .42 + i * .07 + U(0, .05), .3 * np.tanh(4 * sin(100, .35)) * dec(.35, .1)); put(x, .45 + i * .07, .22 * metal([U(2800, 3600)], .3, .06))
    put(x, .4, .13 * (sin(100, 2.0) + .5 * sin(300, 2.0)) * np.clip((2.0 - T(2.0)) / 1.2, 0, 1)); put(x, .2, .55 * sweep(1.0, lambda u: q01(u, 900, 5200), .6, lambda p: np.exp(-p * 3) * np.clip(p / .03, 0, 1))); save("ev080_throw.wav", np.tanh(1.5 * room(x, .25)), .8)

def e098():
    x = Z(2.6)
    for i in range(26): put(x, U(0, 2.3), U(.12, .5) * metal([U(900, 1500), U(2200, 3400), U(4300, 6000)], .16, .03))
    put(x, .2, .25 * hits(int(R * 2.2), np.sort(U(0, 2.1, 90)), 2500, 9000, .003)); save("ev098_rattle.wav", room(x, .25), .45)
    # four gratings over, one after another, each rocking to a stop
    x = Z(3.0); put(x, 0, .8 * sub(.5, 110, 40, .1))
    for i in range(4):
        at = .02 + i * U(.09, .16); fs = [U(330, 470), U(880, 1130), U(1900, 2500), U(3900, 4700)]; put(x, at, .9 * metal(fs, 1.5, .3)); put(x, at, .7 * N(.06, 400, 6000) * dec(.06, .01)); d = .26
        for j in range(6): at += d; d *= .72; put(x, at, (.5 * .74 ** j) * metal(fs, .5, .08))
    save("ev098_gratings.wav", np.tanh(1.5 * room(x, .28)), .8)
    # a great many hard little feet on tile, coming and going, blades working
    L = 7.6; x = Z(L); q = T(L)
    for leg in range(26):
        p = U(.07, .13); at = U(0, .1); f = U(2300, 5200)
        while at < L - .1: put(x, at, U(.15, .6) * (.55 + .45 * np.sin(2 * np.pi * at / 3.5 + leg)) * (N(.02, f * .6, f * 1.8, 0) * dec(.02, .0022))); at += p * U(.75, 1.3)
    for at in np.sort(U(.2, L - .5, 9)): put(x, at, .8 * sweep(.09, lambda u: q01(u, 3200, 7000), .35, lambda p: p ** 1.5)); put(x, at + .085, .9 * metal([U(3100, 3900), 5600], .12, .02))
    for at in np.sort(U(.2, L - .8, 6)): d = U(.25, .5); put(x, at, .35 * N(d, 1500, 5200) * (np.sin(2 * np.pi * U(24, 38) * T(d)) > 0) * bump(d))
    save("ev098_swarm.wav", A.loop(echo(x, .2)), .5)

def e137():
    # clockwork let go: a spring, an escapement, tin wheels over joints
    L = 4.6; x = Z(L); [put(x, i * .0575 + U(0, .004), U(.3, .5) * metal([U(3300, 3700), 5200], .05, .008)) for i in range(int((L - .1) / .0575))]; [put(x, i * .23 + d, .55 * metal([1150, 2600], .09, .015)) for i in range(int((L - .3) / .23)) for d in (0, .05)]; x += .2 * squeal(L, 1210, .02, 17) * .5 + .12 * N(L, 700, 3500); save("ev137_run.wav", A.loop(x), .4)
    # the whistle: a tin pipe, then the same pipe the size of a chimney
    L = 3.4; x = Z(L); size = lambda u: 1 - .84 / (1 + np.exp(-(u - .42) * 16))
    for f, a in ((1568, .5), (1865, .45), (2349, .35)): x += a * np.tanh(1.6 * glide(lambda u: f * size(u) * (1 + .008 * np.sin(2 * np.pi * 6 * u * L)), L))
    e = np.clip(T(L) / .04, 0, 1) * np.clip((L - T(L)) / .5, 0, 1); x = norm(x) * e * (.35 + .65 * np.clip(T(L) / 1.4, 0, 1)); x += .35 * norm(sweep(L, lambda u: 5200 * size(u) + 300, .8, lambda p: .3 + .7 * p)) * e; x += .8 * norm(glide(lambda u: 110 * size(u) + 22, L)) * np.clip((T(L) - 1.2) / .8, 0, 1) * e; save("ev137_whistle.wav", np.tanh(1.5 * room(x, .35, 1.6)), .8)
    for k in range(2):
        # one toy filling out to life size: plastic and seams under strain, then the weight of it
        L = 1.35; x = Z(L); [put(x, .95 * (i / 16) ** .8, (.2 + .03 * i) * crack(U(.02, .05), q01(i / 16, 2600, 600))) for i in range(17)]; put(x, 0, .5 * squeal(.95, 900 - 200 * k, .1, 33)[::-1] * T(.95)[:int(R * .95)] / .95); put(x, 0, .55 * sweep(1.0, lambda u: q01(u, 2400, 180), .7, lambda p: p ** 1.6)); put(x, .97, 1.2 * sub(.38, 120, 38, .09)); put(x, .97, .6 * N(.15, 150, 2500, -.4) * dec(.15, .03)); save(f"ev137_grow_{k}.wav", np.tanh(1.3 * room(x, .22)), .75)
    x = Z(1.0); put(x, 0, .7 * sweep(.32, lambda u: q01(u, 260, 4200), .6, lambda p: p ** 1.2)); [put(x, .02 + i * .028, .3 * crack(.02, q01(i / 10, 700, 3000))) for i in range(10)]; put(x, .33, .8 * bubble(900, .05)); [put(x, .55 + d, a * N(.05, 700, 5200) * dec(.05, .008)) for d, a in ((0, .7), (.1, .45), (.16, .3), (.2, .2))]; save("ev137_shrink.wav", room(x, .2), .65)
    # a music box with not much left in its spring: slower and slower, and it doesn't finish
    x = Z(17.5); at = .1; step = .27
    for i, s in enumerate((0, 4, 7, 12, 11, 7, 9, 5, 4, 7, 5, 2, 4, 0, 2, -1, 0, 4, 7, 12, 14, 11, 12, 7, 9, 5, 2, 4, 5, 2, 4, 11)):
        f = 1046.5 * 2 ** (s / 12) * (1 - .0011 * i)
        for h, a, d in ((1, .6, .5), (2.76, .2, .16), (5.4, .09, .05)): put(x, at, a * sin(f * h, 1.6) * dec(1.6, d))
        put(x, at, .12 * N(.02, 2500, 9000) * dec(.02, .003)); put(x, at + step * .5, .04 * N(.02, 2500, 9000) * dec(.02, .003)); step *= 1.026 if i < 22 else 1.09; at += step
    save("ev137_box.wav", room(x, .22, 1.4), .45)

def e157():
    # ten small wet feet
    for k in range(3):
        L = .9; x = Z(L); at = .02
        while at < .72: put(x, at, U(.3, .8) * (N(.045, 500, 4200, -.2) * dec(.045, .007) + .5 * np.pad(bubble(U(700, 1500), .03), (0, int(R * .045) - int(R * .03))))); at += U(.035, .075)
        save(f"ev157_feet_{k}.wav", room(x, .14), .45)
    # flat on its underside, breathing with all of it
    L = 6.6; q = T(L); x = Z(L)
    for i in range(3): e = np.clip(np.sin(2 * np.pi * (q / 2.2 + i * .33)), 0, 1) ** 1.8; x += norm(formant(N(L, 200, 6000, -.3), VOW[i])) * e * .6
    x += .3 * bubbles(L, 60, 350, 1500) + .16 * norm(N(L, 60, 220)) ; save("ev157_breath.wav", A.loop(x), .4)
    x = Z(1.2); put(x, 0, .3 * squeal(.25, 640, .1, 60) * bump(.25)); put(x, .26, 1.0 * N(.22, 90, 1700, -.5) * dec(.22, .035)); put(x, .26, .9 * sub(.3, 140, 55, .05)); put(x, .3, .5 * bubbles(.5, 14, 300, 900)); save("ev157_flop.wav", room(x, .18), .65)
    # it has you: everything it was pretending to be lets go at once
    x = Z(1.8); put(x, 0, .9 * sweep(.24, lambda u: q01(u, 500, 5200), .6, lambda p: p ** 1.4)); put(x, .22, 1.0 * N(.3, 120, 3800, -.4) * dec(.3, .05)); put(x, .24, .8 * norm(formant(voice([720, 1150, 940, 1300, 620], .9, .5), VOW[3]))[:int(R * .9)] * dec(.9, .3)); put(x, .3, .5 * bubbles(1.2, 50, 250, 1100) * dec(1.2, .5)); save("ev157_reveal.wav", np.tanh(1.7 * room(x, .2)), .75)
    x = Z(.7); q = T(.7); x += N(.7, 900, 9000, 0) * np.repeat(rng.uniform(0, 1, 71), int(R * .01))[:len(x)] * np.exp(-q * 3); x += .3 * np.tanh(5 * sin(60, .7)) * np.exp(-q * 4) + .12 * sin(8200, .7) * np.exp(-q * 2); save("ev157_static.wav", x, .4)

def e056():
    # four people standing very still under a strip light: two notes that ought to be one
    L = 12.6; x = .3 * (sin(100, L) + .4 * sin(200, L) + .2 * sin(300, L)) + .06 * N(L, 3000, 9000); beat = .5 + .5 * np.sin(2 * np.pi * T(L) / 6)
    for f, a in ((146.8, .35), (148.1, .35), (220.2, .16), (233.1, .16 * 1), (622, .05), (659, .05)): x += a * sin(f, L) * (.3 + .7 * beat)
    x += .3 * norm(formant(N(L, 200, 5000), VOW[2])) * np.clip(np.sin(2 * np.pi * T(L) / 4), 0, 1) ** 3; save("ev056_line.wav", A.loop(echo(x, .3)), .4)
    for k in range(3):
        # while your eyes were shut: one beat of blood in the ears, cloth and skin going over
        x = Z(1.0); put(x, 0, 1.0 * sub(.45, 66, 40, .09)); put(x, .02, .5 * sweep(.34, lambda u: q01(u, 3400, 420 + 90 * k), .55, lambda p: p ** 1.8)); [put(x, .08 + i * .034, .3 * crack(.018, U(600, 1500))) for i in range(5 + k)]; put(x, .36, .45 * N(.12, 300, 3200, -.3) * dec(.12, .02)); save(f"ev056_blink_{k}.wav", room(x, .16), .5)
    x = Z(3.2); at = .05
    for v, L in ((2, .16), (4, .13), (1, .34)): put(x, at, .8 * fade(norm(formant(N(L, 300, 7800, -.15), VOW[v])), .02, .06)); at += L * .92
    z = x.copy(); [z.__setitem__(slice(int(d * R), None), z[int(d * R):] + g * x[:len(x) - int(d * R)]) for d, g in ((.05, .5), (.13, .4), (.24, .3), (.4, .2))]; put(z, .62, 1.1 * sub(2.2, 88, 26, .6)); put(z, .62, .4 * norm(voice([92, 71, 55], 1.8, .3)) * dec(1.8, .6)); [put(z, .62, .12 * sin(f, 2.2) * dec(2.2, .8)) for f in (466, 494, 523, 554)]; save("ev056_word.wav", np.tanh(1.3 * room(z, .3, 1.5)), .75)

def e082():
    # a court minuet on a harpsichord somebody has had carried in; ours. 3/4, goes round
    beat = .47; bars = [(0, (12, 7, 4)), (0, (5, 7, 9)), (-5, (11, 7, 2)), (0, (4, 2, 0)), (5, (9, 12, 9)), (0, (7, 4, 7)), (-5, (5, 4, 2)), (0, (0, 4, 7)), (-3, (12, 9, 4)), (2, (14, 12, 9)), (-5, (11, 14, 11)), (0, (12, 7, 4)), (5, (9, 5, 9)), (0, (7, 12, 7)), (-5, (11, 9, 11)), (0, (12, 12, 12))]
    L = beat * 3 * len(bars) + 1.2; x = Z(L)
    def pluck(at, s, g, d=.55):
        f = 261.63 * 2 ** (s / 12) * .944; y = Z(1.1)
        for h in range(1, 15):
            if f * h < 9000: y += np.sin(2 * np.pi * f * h * T(1.1) + h) * dec(1.1, d / (1 + .22 * h)) * np.abs(np.sin(np.pi * h * .13)) / h ** .55
        put(x, at + U(0, .012), g * (norm(y) + .15 * np.pad(N(.02, 2000, 9000) * dec(.02, .004), (0, len(y) - int(R * .02)))))
    for b, (bass, mel) in enumerate(bars):
        at = b * 3 * beat; pluck(at, bass - 12, .7, .8); pluck(at + beat, bass + 4 - 12 + 12 * 0, .3); pluck(at + 2 * beat, bass + 7 - 12, .3)
        for i, s in enumerate(mel):
            pluck(at + i * beat, s, .62)
            if (b * 3 + i) % 5 == 0: pluck(at + (i + .5) * beat, s + 2, .34); pluck(at + (i + .75) * beat, s, .3)
    save("ev082_minuet.wav", A.loop(echo(x, .3, 1.5), 1.1), .4)
    # "that's a fat guy in a curtain": a man laughing, on his own
    x = Z(2.3); at = .05
    for i in range(8): L = .15 + .012 * i; f = 205 - 9 * i; y = norm(formant(voice([f * 1.1, f, f * .86], L, .35), VOW[0])); put(x, at, (.95 - .08 * i) * fade(y, .012, .07)); put(x, at + L * .8, .16 * N(.09, 600, 5000) * bump(.09)); at += L + .05
    save("ev082_laugh.wav", room(x, .16), .6)
    # the knife is put down. The music has stopped; a chair goes back
    x = Z(3.0); put(x, 0, .8 * metal([2310, 4120, 6480], .9, .18)); put(x, .09, .5 * metal([2200, 3900], .6, .1)); put(x, .02, .5 * metal([1240, 2890], .8, .16)); put(x, .75, .75 * squeal(.7, 118, .1, 38) * bump(.7)); put(x, .75, .5 * N(.7, 200, 1500) * bump(.7)); put(x, 1.55, 1.1 * sub(.5, 88, 34, .1)); put(x, 2.15, 1.1 * sub(.5, 84, 32, .1)); put(x, 1.6, .22 * N(.5, 900, 5000) * bump(.5)); put(x, .4, .5 * sub(2.4, 52, 38, .9)); save("ev082_rise.wav", room(x, .24), .7)
    # and afterwards he goes on with his meal (Scp082.Feast): three pulls at it, it gives, bites with a full mouth, and down it goes
    MOUTH = [(420, 160, 1), (1250, 300, .7), (2600, 500, .35)]
    x = Z(.8)
    for at, d, g in ((.0, .22, .5), (.25, .22, .75), (.5, .2, 1)): put(x, at, g * .6 * squeal(d, 95 + 40 * g, .08, 70) * bump(d)); put(x, at, g * .7 * N(d, 250, 2400, -.4) * bump(d)); [put(x, at + U(0, d * .8), g * .35 * crack(.012, U(500, 1300))) for _ in range(6)]
    save("feast082_pull.wav", room(x, .1, .4), .5)
    for k in range(3):
        x = Z(.9); n = 26 + 5 * k; [put(x, .02 + .3 * (i / n) ** 1.3, U(.3, .8) * crack(U(.008, .02), U(700, 2600))) for i in range(n)]; put(x, 0, .9 * sweep(.38, lambda u: 700 + 2600 * u, .8, lambda p: p ** 1.4)); put(x, .3, 1.0 * sub(.22, 130, 60, .05)); put(x, .3, .6 * N(.16, 300, 3000, -.5) * dec(.16, .04)); put(x, .4, .3 * bubbles(.35, 9, 260, 900)); save(f"feast082_rip{k}.wav", room(x, .12, .5), .7)
    for k in range(4):
        x = Z(.75); put(x, 0, .8 * crack(.02, 900 - 90 * k)); at = .02
        for i in range(3): d = U(.13, .19); put(x, at, U(.55, .9) * formant(N(d, 110, 3600, -.45), MOUTH) * bump(d)); put(x, at + d * .55, .3 * bubbles(.12, 5, 260, 800)); (i + k) % 3 == 0 and put(x, at + .05, .5 * crack(.016, U(420, 900))); at += d + .05
        save(f"feast082_chew{k}.wav", room(x, .08, .3), .55)
    x = Z(.7); put(x, .02, .9 * sub(.2, 190, 90, .07)); put(x, .1, .8 * bubble(210, .13)); put(x, .22, .5 * bubble(150, .12)); put(x, .02, .3 * N(.12, 300, 1500, -.4) * bump(.12)); put(x, .4, .25 * N(.28, 400, 2200, -.4) * bump(.28)); save("feast082_gulp.wav", room(x, .1, .3), .5)

# ---- Heavy Containment
WET = [(300, 110, 1), (760, 160, .8), (1650, 300, .5), (2900, 500, .25)]
def e017():
    # three arc lamps: mains hum, the arc's hiss and spit
    L = 6.4; x = .5 * np.tanh(2.5 * sin(100, L)) + .3 * sin(200, L) + .16 * sin(300, L) + .1 * sin(700.3, L); x = norm(x) * .6 + .22 * N(L, 2500, 9000, 0) * (.7 + .3 * np.sign(sin(100, L)))
    for at in U(0, L - .1, 26): put(x, at, U(.1, .35) * N(.05, 1500, 9000, 0) * dec(.05, .01))
    save("ev017_hum.wav", A.loop(x), .4)
    # it goes along a wall: dry, like a hand drawn over plaster, and under it something breathing in
    L = 7.2; q = T(L); g = .55 + .45 * np.sin(2 * np.pi * q / .9) ** 2; x = .8 * norm(N(L, 500, 5200, -.5)) * g + .55 * norm(formant(N(L, 100, 3000, -.4), [(420, 120, 1), (980, 160, .6)])) * (.5 + .5 * np.sin(2 * np.pi * q / 3.6)) + .5 * sin(43.5, L) * (.7 + .3 * sin(.55, L)) + .16 * sin(311, L) * bump(L)
    save("ev017_slide.wav", A.loop(echo(x, .3, 1.5)), .5)
    for k in range(2):
        L = 2.1; x = Z(L); at = 0; put(x, 0, .8 * metal([1900 + 300 * k, 4100], .2, .02))
        for lo, hi in ((0, .34), (1.76, 2.05)):
            at = lo
            while at < hi: d = U(.02, .06); put(x, at, U(.4, .9) * np.tanh(4 * sin(100, d)) * fade(np.ones(int(R * d)), .003, .004)); put(x, at, .4 * N(d, 2500, 9000, 0)); at += d + U(.02, .05)
        put(x, .34, .7 * glide(lambda u: q01(u, 900, 90), .5) * dec(.5, .16)); put(x, .34, .5 * sub(.6, 90, 40, .5)); save(f"ev017_fail_{k}.wav", room(x, .3, 1.2), .6)
    # the hand comes out of the wall: a breath run backwards, and a string drawn up past where it should stop
    x = Z(1.6); put(x, 0, .9 * sweep(1.1, lambda u: q01(u, 260, 3400), .8, lambda p: p ** 2.4)); put(x, .1, .5 * glide(lambda u: 140 * (1 + 1.6 * u ** 2) * (1 + .012 * np.sin(2 * np.pi * 9 * u)), 1.1) * bump(1.1)); put(x, .1, .4 * glide(lambda u: 148 * (1 + 1.6 * u ** 2), 1.1) * bump(1.1)); [put(x, U(.2, 1), U(.2, .5) * crack(.02, U(400, 1200))) for _ in range(9)]; save("ev017_reach.wav", room(x, .35, 1.4), .75)
    x = Z(3.0); put(x, 0, 1.3 * sub(1.6, 110, 26, 1)); put(x, 0, .9 * N(.3, 100, 2600, -.5) * dec(.3, .06)); put(x, .05, .9 * sweep(1.7, lambda u: q01(u, 3800, 120), .9, lambda p: np.exp(-p * 2.2))); put(x, .1, .6 * formant(voice([150, 210, 90, 60], 1.4, .8), VOW[0]) * dec(1.4, .5)); save("ev017_take.wav", np.tanh(1.3 * room(x, .4, 1.8)), .85)

def e023():
    # a wall getting hot: it ticks, it spits, it roars a long way off
    L = 6.0; x = .55 * norm(N(L, 60, 500, -.6)) * (.75 + .25 * sin(1.5, L)) + .3 * norm(N(L, 1800, 7000, -.2)) * (.6 + .4 * sin(5 / 6, L) ** 2)
    for at in np.sort(U(0, L - .15, 95)): put(x, at, U(.2, .9) ** 2 * (metal([U(1500, 3600), U(4000, 7000)], .08, .012) if U(0, 1) < .6 else crack(.02, U(500, 1500))))
    save("ev023_heat.wav", A.loop(x), .55)
    x = Z(3.2); put(x, 0, 1.2 * sub(1.0, 115, 32, 1)); put(x, 0, .9 * N(.35, 120, 4200, -.45) * dec(.35, .08)); put(x, .02, .95 * sweep(2.4, lambda u: q01(u, 5200, 700), 1.4, lambda p: np.clip(p / .02, 0, 1) * np.exp(-p * 3)))
    for i in range(60): put(x, .03 + U(0, 1) ** 2 * 2.6, U(.1, .5) * crack(U(.008, .03), U(500, 3200)))
    put(x, .1, .5 * hits(int(R * 1.6), np.sort(.1 + U(0, 1, 22) ** 1.7 * 1.3), 700, 4200, .012)); save("ev023_burst.wav", np.tanh(1.4 * room(x, .28, 1.4)), .85)
    # it has seen you: from the chest, slow, two notes that don't agree, coals shifting in it
    L = 3.6; q = T(L); f = 47 + 9 * np.sin(2 * np.pi * .19 * q); rr = np.zeros(len(q)); ph = np.cumsum(f) / R; rr[1:][np.diff(np.floor(ph)) > 0] = 1; ph2 = np.cumsum(f * 1.47) / R; rr[1:][np.diff(np.floor(ph2)) > 0] += .6; g = norm(formant(norm(rr) + .12 * N(L, 80, 3000, -.4), [(210, 70, 1), (560, 110, .8), (1350, 220, .4), (2700, 400, .2)])) * np.clip(q / .7, 0, 1) * np.clip((L - q) / .9, 0, 1)
    x = Z(L + .3); put(x, 0, np.tanh(2.2 * g)); put(x, 0, .3 * sub(L, 46, 38, 1) * bump(L)); [put(x, U(.3, L - .3), U(.05, .25) * crack(.015, U(900, 3000))) for _ in range(30)]; save("ev023_growl.wav", room(x, .22, 1.2), .8)
    for k in range(3): x = Z(.4); [put(x, .004 + i * U(.006, .013), U(.3, .7) * metal([U(1700, 2600), U(3300, 5200)], .05, .006)) for i in range(4)]; put(x, 0, .5 * sub(.12, 120, 60, .8) * dec(.12, .04)); put(x, .03, .4 * N(.12, 2500, 8000, 0) * dec(.12, .04)); save(f"ev023_claw_{k}.wav", room(x, .15, .5), .5)

def e058():
    # it never stops talking: a man's voice, twice, out of step, with no breath anywhere in it
    L = 9.0
    def talk(f0, seed, L):
        r = np.random.default_rng(seed); x = Z(L); at = 0
        while at < L - .3:
            d = r.uniform(.07, .19); v = VOW[r.integers(len(VOW))]; f = f0 * 2 ** (r.uniform(-3, 3) / 12); y = norm(formant(voice([f, f * r.uniform(.9, 1.1)], d, .25), v)); put(x, at, r.uniform(.5, 1) * fade(y, .012, .03)); r.uniform() < .55 and put(x, at + d * .85, r.uniform(.15, .4) * N(.05, 2200, 7500, 0) * bump(.05)); at += d + r.uniform(0, .045) + (.12 if r.uniform() < .08 else 0)
        return x
    x = .9 * talk(86, 5, L) + .5 * np.roll(talk(57, 9, L), 900) + .4 * norm(formant(N(L, 80, 2500, -.4), WET)) * (.4 + .6 * np.abs(sin(1.45, L))) + .35 * sum(np.pad(sub(.22, 80, 42, 1) * dec(.22, .07), (int(R * (i * .69)), max(0, int(R * L) - int(R * (i * .69)) - int(R * .22))))[:int(R * L)] for i in range(12)); save("ev058_talk.wav", A.loop(echo(np.tanh(1.5 * norm(x)), .3, 1.2), .6), .5)
    for k in range(3): x = Z(1.1); put(x, 0, 1.1 * sub(.35, 105 - 12 * k, 44, 1) * dec(.35, .1)); put(x, 0, .6 * N(.12, 200, 2600, -.4) * dec(.12, .03)); put(x, .02, .4 * metal([410 + 60 * k, 930, 1720], .4, .07)); put(x, .09, .4 * squeal(.2, 330 + 70 * k, .06, 40) * bump(.2)); put(x, .1, .5 * hits(int(R * .7), np.sort(U(.05, .6, 12)), 1500, 6000, .006)); save(f"ev058_thump_{k}.wav", room(x, .3, 1), .75)
    for k in range(2):
        x = Z(2.0); put(x, 0, 1.0 * N(.2, 150, 4500, -.35) * dec(.2, .05)); put(x, 0, .9 * sub(.5, 120, 40, 1) * dec(.5, .14)); put(x, 0, .6 * metal([620, 1480, 2900], .7, .12)); [put(x, U(0, .5), U(.3, .7) * crack(.03, U(350, 1400))) for _ in range(16)]; put(x, .55, .8 * N(.18, 200, 3000, -.4) * dec(.18, .05)); put(x, .55, .7 * sub(.3, 90, 50, 1) * dec(.3, .08)); put(x, .3, .4 * hits(int(R * 1.5), np.sort(U(0, 1.2, 30)), 900, 5000, .01)); save(f"ev058_panel_{k}.wav", np.tanh(1.3 * room(x, .28, 1.2)), .8)
    # out of the ceiling: every voice in it at once, up, and torn
    x = Z(2.8); [put(x, U(0, .05), a * norm(formant(voice([f, f * 1.5, f * 1.9, f * 1.3, f * .8], 2.0, .5), VOW[v])) * np.clip(T(2.0) / .06, 0, 1) * np.clip((2.0 - T(2.0)) / .7, 0, 1)) for f, a, v in ((130, .8, 0), (197, .7, 0), (263, .6, 1), (91, .6, 2))]; put(x, 0, .7 * formant(N(2.0, 200, 7000, -.2), VOW[0]) * bump(2.0)); put(x, 0, .8 * sub(1.2, 100, 40, 1) * dec(1.2, .4)); save("ev058_cry.wav", np.tanh(1.9 * room(norm(x), .35, 1.7)), .85)
    for k in range(2): x = Z(1.0); put(x, 0, .9 * sweep(.26, lambda u: q01(u, 350, 4200), .7, lambda p: p ** 2)); put(x, .24, 1.2 * N(.05, 900, 9000, 0) * dec(.05, .008)); put(x, .24, .8 * sub(.25, 190, 70, 1) * dec(.25, .05)); put(x, .25, .6 * formant(N(.2, 200, 3500, -.4), WET) * dec(.2, .05)); k and put(x, .26, .7 * crack(.05, 700)); save(f"ev058_lash_{k}.wav", room(x, .25, .9), .8)
    x = Z(1.3); put(x, 0, .8 * hits(int(R * .9), np.sort(U(0, 1, 40) ** 2 * .8), 2200, 9000, .02)); put(x, 0, 1 * N(.1, 1500, 9000, 0) * dec(.1, .02)); put(x, .02, .6 * np.tanh(4 * sin(100, .5)) * dec(.5, .12)); save("ev058_lamp.wav", room(x, .25), .7)
    # wet rope being wound tight
    x = Z(1.2); put(x, 0, .6 * squeal(1.0, 74, .12, 58) * np.clip(T(1.0) / .9, 0, 1)); put(x, 0, .7 * norm(formant(N(1.0, 100, 3000, -.4), WET)) * np.clip(T(1.0), 0, 1) ** 1.5); [put(x, U(.1, .95), U(.2, .5) * crack(.02, U(300, 900))) for _ in range(14)]; put(x, 0, .4 * glide(lambda u: q01(u, 60, 150), 1.0) * bump(1.0)); save("ev058_wind.wav", room(x, .2, .8), .7)
    # and running, over your head: claws in tin, four at a time
    x = Z(1.7)
    for i in range(21): at = i * .058 + U(0, .012); g = np.sin(np.pi * min(1, (i + 2) / 22)) ** .6; put(x, at, g * .7 * metal([U(330, 520), U(900, 1400), U(2100, 3300)], .16, .025)); put(x, at, g * .7 * sub(.12, 130, 60, 1) * dec(.12, .03))
    put(x, 0, .5 * sweep(1.3, lambda u: 500 + 2400 * np.sin(np.pi * u), .8, lambda p: np.sin(np.pi * p) ** 2)); save("ev058_run.wav", np.tanh(1.2 * room(x, .3, 1.1)), .8)
    x = Z(1.6); put(x, .42, 1.4 * sub(.6, 120, 34, 1) * dec(.6, .15)); put(x, .42, .9 * N(.2, 120, 3000, -.5) * dec(.2, .05)); put(x, .44, .8 * formant(N(.3, 150, 3000, -.4), WET) * dec(.3, .09)); put(x, 0, .4 * sweep(.42, lambda u: q01(u, 300, 1500), .7, lambda p: p ** 2)); [put(x, .45 + U(0, .3), .4 * crack(.03, U(400, 1200))) for _ in range(8)]; save("ev058_drop.wav", room(x, .25, 1.1), .8)
    x = Z(1.8); put(x, 0, .8 * sweep(.2, lambda u: q01(u, 500, 5000), .7, lambda p: p ** 2)); put(x, .18, .8 * formant(N(.25, 300, 6000, -.2), WET) * dec(.25, .06)); put(x, .3, .9 * sweep(1.3, lambda u: q01(u, 900, 260), 1.2, lambda p: np.clip(p / .06, 0, 1) * np.exp(-p * 2.4))); put(x, .3, .7 * sub(.7, 75, 38, 1) * dec(.7, .25)); save("ev058_spit.wav", room(x, .25), .8)

def rasp(L, f, v=1, g=22):   # a small wet throat
    return norm(formant(voice([f, f * U(1.1, 1.5), f * U(.7, .95)], L, .7), VOW[v]) * (.55 + .45 * np.sign(sin(g, L))) + .35 * N(L, 1500, 6500, -.1) * bump(L))
def e019():
    L = 5.2; x = .25 * norm(N(L, 120, 900, -.4))
    for at in U(0, L - .3, 34):
        n = rng.integers(3, 8); [put(x, min(L - .12, at + i * U(.028, .045)), U(.2, .6) * metal([U(700, 1300), U(2200, 3600)], .09, .012)) for i in range(n)]
    for at in U(0, L - .4, 7): put(x, at, U(.15, .35) * rasp(U(.12, .28), U(420, 900)))
    save("ev019_scrabble.wav", A.loop(echo(x, .35, 1.1)), .55)
    for k in range(2):
        x = Z(1.6); put(x, 0, .8 * metal([830 + 90 * k, 1870, 3350], .5, .07)); put(x, 0, .5 * N(.05, 1200, 8000, 0) * dec(.05, .01)); put(x, .48, 1.0 * metal([390 + 40 * k, 960, 2140, 3900], 1.0, .16)); [put(x, .48 + d, g * metal([410, 1010, 2240], .5, .07)) for d, g in ((.13, .6), (.22, .4), (.28, .28), (.32, .2))]; save(f"ev019_cover_{k}.wav", room(x, .28, 1), .75)
    for k in range(3):
        x = Z(1.1); at = 0
        for i in range(4 + k): d = U(.06, .17); put(x, at, U(.5, 1) * rasp(d, 520 + 160 * k + U(-90, 90), int(rng.integers(3)), U(25, 60))); at += d + U(.01, .07)
        save(f"ev019_chit_{k}.wav", room(x, .22, .8), .6)
    x = Z(.18); put(x, 0, sin(1480, .09) * bump(.09) + .4 * sin(2960, .09) * bump(.09)); save("ev019_beep.wav", x, .35)
    x = Z(1.0); put(x, 0, .6 * squeal(.5, 260, .05, 45) * bump(.5)); put(x, .45, .6 * metal([520, 1240], .3, .04)); put(x, .3, .5 * sweep(.6, lambda u: q01(u, 900, 4200), .9, lambda p: p)); save("ev019_valve.wav", room(x, .15, .6), .6)
    x = Z(3.0); put(x, 0, 1.0 * metal([210, 540], .4, .06)); put(x, .02, 1.0 * sweep(2.6, lambda u: 3600 - 1400 * u, 1.7, lambda p: np.clip(p / .03, 0, 1) * np.clip((1 - p) / .55, 0, 1) ** 1.3)); put(x, .02, .6 * N(2.0, 90, 600, -.5) * np.clip((2.0 - T(2.0)) / 1.4, 0, 1)); save("ev019_steam.wav", np.tanh(1.3 * room(x, .2, 1)), .8)
    for k in range(2):
        x = Z(1.8); [put(x, U(0, .35), U(.5, 1) * glide(lambda u, f=U(900, 1700): f * (1 + .5 * np.sin(np.pi * u) - .6 * u ** 2) * (1 + .03 * np.sin(2 * np.pi * 31 * u)), .6) * bump(.6)) for _ in range(4)]; [put(x, U(0, .4), .6 * rasp(U(.25, .5), U(600, 1100), 1, 40)) for _ in range(3)]; put(x, 0, .5 * N(1.2, 2500, 9000, 0) * dec(1.2, .3)); save(f"ev019_die_{k}.wav", np.tanh(1.4 * room(norm(x), .25, 1.1)), .7)

def fire(L, lo=70, n=14, tilt=-.55):
    q = T(L); x = norm(N(L, lo, 900, tilt)) * (.7 + .3 * np.sin(2 * np.pi * np.cumsum(5 + 2 * np.sin(2 * np.pi * .5 * q)) / R)); x += .25 * N(L, 1500, 6000, -.2)
    for at in U(0, L - .1, int(n * L)): put(x, at, U(.1, .7) ** 1.5 * crack(U(.006, .025), U(600, 3800)))
    return x
def e060():
    save("ev060_furnace.wav", A.loop(fire(6, 45, 7, -.8)), .45)
    L = 6; x = fire(L, 60, 18) + .5 * norm(formant(N(L, 80, 2600, -.4), VOW[2])) * (.5 + .5 * sin(.5, L)) + .3 * sum(np.tanh(2 * sin(f, L)) for f in (55, 58.27, 82.5)) / 3 * (.6 + .4 * sin(1 / 3, L)); save("ev060_fire.wav", A.loop(x), .6)
    L = 5; x = 1.0 * norm(N(L, 500, 9000, -.35)) + .5 * norm(N(L, 100, 600, -.4)) + .3 * bubbles(L, 260, 500, 2400); save("ev060_rain.wav", A.loop(x), .5)
    x = Z(1.8); put(x, 0, .5 * metal([610, 1330], .3, .05)); put(x, .08, .7 * squeal(.85, 132, .14, 33) * bump(.85)); put(x, .9, 1.1 * metal([148, 372, 815, 1540], .9, .16)); put(x, .9, .7 * sub(.4, 90, 45, 1) * dec(.4, .1)); put(x, .3, .4 * sweep(1.3, lambda u: 260 + 500 * u, .9, lambda p: p)); save("ev060_door.wav", room(x, .25, 1.1), .75)
    x = Z(2.0); put(x, 0, .4 * N(.35, 200, 1500, -.4) * bump(.35)); put(x, .44, 1.2 * sub(.35, 105, 50, 1) * dec(.35, .08)); put(x, .44, .8 * metal([310, 690, 1120], .2, .025))
    for i in range(9): at = .66 + i * .1 + .006 * i * i; put(x, at, (.75 - .07 * i) * metal([U(230, 330), U(560, 760)], .12, .018)) if at < 1.85 else None; put(x, min(at, 1.7), (.5 - .05 * i) * sub(.1, 95, 60, 1) * dec(.1, .03))
    save("ev060_log.wav", room(x, .18, .8), .75)
    x = Z(2.4); put(x, 0, 1.2 * sweep(.7, lambda u: q01(u, 180, 1600), 1.0, lambda p: np.sin(np.pi * p ** .7) ** 1.3)); put(x, .1, 1.1 * sub(.9, 80, 36, 1) * bump(.9)); y = fire(2.2, 60, 20); put(x, .15, .8 * y / np.max(np.abs(y)) * np.clip(T(2.2) / .3, 0, 1) * np.clip((2.2 - T(2.2)) / .9, 0, 1)); save("ev060_catch.wav", room(x, .2), .8)
    # a skeleton getting up: every joint of it, one after another, and the air going into a chest with nothing in it
    x = Z(3.4)
    for i, at in enumerate(np.concatenate([np.linspace(.1, .9, 9), np.linspace(1.35, 2.6, 17)])): put(x, at + U(-.03, .03), U(.4, .95) * metal([U(700, 1250), U(1700, 2600), U(3000, 4200)], .09, .012)); put(x, at, .4 * crack(.02, U(400, 900)))
    put(x, 1.3, .7 * sweep(1.5, lambda u: q01(u, 240, 900), .6, lambda p: np.sin(np.pi * p) ** 2)); put(x, .2, .5 * formant(voice([48, 60, 84], 2.6, .8), VOW[2]) * bump(2.6)); save("ev060_rise.wav", room(x, .3, 1.4), .8)
    x = Z(2.4); [put(x, U(0, .03), g * norm(formant(voice([f * .8, f * 1.5, f * 1.6, f * 1.2, f * .7], 1.8, .9), VOW[0])) * np.clip(T(1.8) / .05, 0, 1) * np.clip((1.8 - T(1.8)) / .6, 0, 1)) for f, g in ((165, .8), (247, .6), (110, .7))]; put(x, 0, .9 * formant(N(1.8, 200, 8000, -.1), VOW[0]) * bump(1.8)); y = fire(1.8, 80, 20); put(x, 0, .5 * y / np.max(np.abs(y)) * bump(1.8)); save("ev060_cry.wav", np.tanh(1.8 * room(norm(x), .35, 1.7)), .85)
    for k in range(3): x = Z(.45); put(x, 0, .9 * metal([U(480, 620), U(1100, 1500), 2900], .12, .018)); put(x, 0, .5 * sub(.12, 110, 60, 1) * dec(.12, .03)); put(x, .04, .35 * N(.3, 1800, 8000, 0) * dec(.3, .07)); put(x, .02, .5 * crack(.02, 700)); save(f"ev060_step_{k}.wav", room(x, .18, .6), .6)
    x = Z(.9); [put(x, i * .035 + U(0, .01), U(.2, .6) * metal([U(2100, 3200), U(4200, 6100)], .12, .02)) for i in range(12)]; put(x, .4, .8 * metal([320, 870], .3, .05)); save("ev060_chain.wav", room(x, .15, .5), .55)
    x = Z(2.6); put(x, 0, 1.0 * metal([170, 410, 930], .5, .08)); put(x, 0, .8 * squeal(.35, 190, .1, 26) * bump(.35)); put(x, .15, 1.0 * sweep(2.3, lambda u: q01(u, 900, 2800), 1.6, lambda p: np.clip(p / .12, 0, 1) * np.clip((1 - p) / .5, 0, 1))); put(x, .3, .7 * N(2.0, 90, 700, -.4) * bump(2.0)); save("ev060_deluge.wav", room(x, .22, 1), .75)
    x = Z(3.4); put(x, 0, 1.2 * sweep(3.0, lambda u: q01(u, 6000, 900), 1.6, lambda p: np.clip(p / .015, 0, 1) * np.exp(-p * 2.6))); put(x, 0, .8 * bubbles(1.8, 90, 180, 900) * dec(1.8, .7)); put(x, .02, .7 * norm(formant(voice([330, 380, 240, 120, 70], 1.3, .9), VOW[0])) * dec(1.3, .5)); [put(x, .55 + U(0, 1) ** 1.4 * 1.1, U(.3, .7) * metal([U(600, 1100), U(1600, 2500)], .1, .014)) for _ in range(18)]; save("ev060_drown.wav", np.tanh(1.3 * room(x, .28, 1.5)), .85)

WOODF = lambda: [U(190, 340), U(420, 760), U(900, 1500)]
def e121():
    for k in range(3): x = Z(1.0); d = U(.35, .6); put(x, 0, .8 * squeal(d, 150 + 45 * k, .12, 29 + 6 * k) * bump(d)); put(x, 0, .5 * N(d, 200, 2200, -.4) * bump(d)); put(x, d, .5 * metal(WOODF(), .15, .02)); save(f"ev121_scrape_{k}.wav", room(x, .25, .9), .65)
    for k in range(3): x = Z(.6); put(x, 0, 1.0 * metal(WOODF(), .25, .03)); put(x, 0, .7 * sub(.15, 120, 62, 1) * dec(.15, .04)); put(x, .05, .5 * metal(WOODF(), .15, .02)); save(f"ev121_knock_{k}.wav", room(x, .2, .7), .65)
    L = 5; x = .25 * norm(N(L, 70, 400, -.5)) * (.6 + .4 * sin(.4, L))
    for at in U(0, L - .9, 9): d = U(.3, .8); put(x, at, U(.25, .6) * squeal(d, U(70, 240), .2, U(14, 40)) * bump(d))
    [put(x, at, U(.2, .5) * crack(.03, U(300, 900))) for at in U(0, L - .1, 22)]; save("ev121_creak.wav", A.loop(echo(x, .2, .8)), .5)
    x = Z(3.2)
    for i in range(52): at = U(0, 1) ** .8 * 2.7; put(x, at, U(.25, .8) * metal(WOODF(), .12, .018)); 
    for i in range(9): d = U(.3, .7); put(x, U(0, 2.3), U(.3, .6) * squeal(d, U(110, 260), .15, U(18, 40)) * bump(d))
    put(x, 0, .6 * N(2.8, 80, 500, -.5) * np.clip(T(2.8) / 2, 0, 1)); save("ev121_gather.wav", np.tanh(1.2 * room(x, .25, 1.1)), .8)
    x = Z(2.4); put(x, 0, 1.0 * squeal(1.1, 62, .25, 15) * bump(1.1)); put(x, .2, .7 * squeal(.9, 97, .2, 21) * bump(.9)); put(x, 1.0, 1.3 * sub(.5, 95, 38, 1) * dec(.5, .13)); put(x, 1.0, .9 * metal([170, 390, 720], .5, .06)); [put(x, 1.0 + U(0, .6), U(.3, .6) * metal(WOODF(), .12, .02)) for _ in range(16)]; save("ev121_up.wav", room(x, .3, 1.3), .8)
    # a sofa's springs and forty joints, pushed through a chest
    x = Z(2.3); put(x, 0, 1.0 * norm(formant(squeal(1.8, 74, .3, 13) + .5 * squeal(1.8, 111, .25, 19), [(260, 90, 1), (640, 130, .8), (1500, 260, .4)])) * bump(1.8)); [put(x, U(.1, 1.5), U(.15, .4) * metal([U(300, 520), U(303, 530)], .6, .14, .06)) for _ in range(8)]; put(x, 0, .6 * sub(1.6, 58, 44, 1) * bump(1.6)); save("ev121_roar.wav", np.tanh(1.8 * room(norm(x), .28, 1.2)), .85)
    x = Z(2.0)
    for i in range(12): at = .05 + 1.5 * (i / 12) ** .85; put(x, at, (.6 + .4 * i / 12) * metal(WOODF(), .16, .024)); put(x, at, .9 * sub(.16, 110, 52, 1) * dec(.16, .04))
    put(x, 0, .5 * sweep(1.7, lambda u: 200 + 900 * u, .9, lambda p: p ** 1.5)); save("ev121_run.wav", np.tanh(1.2 * room(x, .22, .9)), .8)
    x = Z(2.4); put(x, 0, 1.4 * sub(.7, 125, 36, 1) * dec(.7, .16)); put(x, 0, 1.0 * N(.25, 130, 5000, -.4) * dec(.25, .05)); [put(x, U(0, .12), U(.5, .9) * crack(.05, U(250, 900))) for _ in range(12)]; [put(x, .1 + U(0, 1) ** 1.6 * 1.3, U(.2, .6) * metal(WOODF(), .14, .02)) for _ in range(26)]; put(x, .03, .6 * metal([310, 317, 702], .9, .2, .05)); save("ev121_crash.wav", np.tanh(1.5 * room(x, .3, 1.3)), .85)

def wet(L, n, lo=200, hi=1400, g=(.2, .7)):   # slime: small sucking pops
    x = Z(L)
    for at in U(0, L - .12, int(n * L)): d = U(.03, .1); f = U(lo, hi); put(x, at, U(*g) * glide(lambda u, f=f: f * (1 + U(.4, 1.2) * u), d) * bump(d))
    return x
def fizz(L, hi=9000): return norm(N(L, 1800, hi, 0) * (.6 + .4 * norm(N(L, 6, 40, -.3)))) + .3 * bubbles(L, 160, 700, 3500)
def elever():
    x = Z(.9); put(x, 0, .5 * squeal(.16, 420, .1, 60) * bump(.16)); put(x, .13, 1.0 * metal([260, 640, 1430, 2600], .4, .045)); put(x, .13, .7 * sub(.15, 120, 60, 1) * dec(.15, .04)); put(x, .52, .4 * metal([330, 890, 1900], .3, .03)); save("ev_lever.wav", room(x, .18, .7), .65)
def e075():
    save("ev075_drip.wav", A.loop(echo(sum((lambda q: (put(q, at, U(.3, .9) * glide(lambda u, f=U(700, 1500): f * (1 + .9 * u ** 2), .05) * dec(.05, .015)), q)[1])(Z(6)) for at in U(0, 5.8, 9)) + .06 * norm(N(6, 60, 300, -.6)), .4, 1.5)), .4)
    L = 4; save("ev075_slime.wav", A.loop(wet(L, 26) + .25 * norm(N(L, 300, 2400, -.4)) * (.5 + .5 * sin(2, L)) + .2 * fizz(L)), .5)
    x = Z(3.4); put(x, 0, .8 * fizz(3.2) * np.clip(T(3.2) / .3, 0, 1) * np.clip((3.2 - T(3.2)) / .8, 0, 1)); put(x, .4, .6 * wet(2.6, 18, 90, 500)); [put(x, at, .5 * squeal(.4, U(90, 170), .2, 22) * bump(.4)) for at in (.7, 1.2, 1.5)]; save("ev075_eat.wav", room(x, .2, .9), .7)
    x = Z(1.8); put(x, 0, 1.0 * metal([148, 391, 833, 1510], .9, .14)); put(x, 0, .8 * sub(.35, 95, 45, 1) * dec(.35, .09)); [put(x, .08 + i * .09, .4 * metal([U(900, 1500), U(2100, 3400)], .2, .03)) for i in range(5)]; put(x, .05, .5 * wet(.9, 22, 90, 400)); save("ev075_table.wav", room(x, .25, 1.1), .8)
    x = Z(1.1); put(x, 0, .8 * glide(lambda u: 900 - 640 * u, .5) * bump(.5) * (.6 + .4 * np.sign(sin(38, .5)))); put(x, .1, .6 * wet(.7, 40, 150, 700)); put(x, .3, .7 * squeal(.55, 210, .3, 48) * np.clip(T(.55) / .5, 0, 1)); save("ev075_wind.wav", room(x, .18, .6), .7)
    x = Z(.8); put(x, 0, 1.0 * glide(lambda u: 260 + 1500 * u ** .5, .09) * bump(.09)); put(x, .02, .8 * sweep(.5, lambda u: q01(u, 700, 3200), 1.1, lambda p: np.sin(np.pi * p) ** 1.5)); put(x, .03, .4 * rasp(.35, 1300, 1, 55)); save("ev075_leap.wav", room(x, .15, .6), .75)
    x = Z(1.8); put(x, 0, 1.1 * sub(.2, 160, 60, 1) * dec(.2, .05)); put(x, 0, .9 * N(.16, 200, 5000, -.3) * dec(.16, .04)); put(x, .02, .7 * wet(.35, 60, 120, 900)); put(x, .06, .8 * fizz(1.6) * dec(1.6, .5)); save("ev075_splat.wav", room(x, .2, .8), .8)
    x = Z(2.8)
    for at in .1 + 2.2 * U(0, 1, 420) ** 1.5: put(x, at, U(.1, .5) * metal([U(2600, 5200)], .03, .005))
    put(x, 0, .5 * metal([310, 720], .3, .04)); put(x, .05, .5 * sweep(1.5, lambda u: 5200 - 2000 * u, 1.6, lambda p: np.clip(p / .1, 0, 1) * (1 - p) ** 1.2)); save("ev075_beads.wav", room(x, .18, .8), .75)
    x = Z(1.8); put(x, 0, .8 * squeal(.9, 640, .5, 70) * dec(.9, .35)); put(x, .1, .6 * N(1.0, 2500, 9000, 0) * dec(1.0, .3)); [put(x, U(.2, 1.3), .5 * crack(.015, U(1200, 3600))) for _ in range(16)]; put(x, 1.3, .5 * metal([1180, 2650], .2, .02)); save("ev075_dry.wav", room(x, .15, .6), .7)

def scream(L, f, v=0): return norm(formant(voice([f * .9, f * 1.35, f * 1.25, f * 1.4, f * .8], L, .75), VOW[v])) + .3 * N(L, 1500, 6000, -.1) * bump(L)
def muffle(x, f=650): return filt(x, 40, f) if "filt" in globals() else np.convolve(x, np.ones(int(R / f / 1.6)) / int(R / f / 1.6), "same")
def e088():
    for k in range(3): x = Z(.8); put(x, 0, 1.0 * sub(.25, 135 + 12 * k, 70, 1) * dec(.25, .06)); put(x, 0, .5 * metal([210 + 14 * k, 524, 1180], .5, .1)); put(x, .02, .35 * muffle(scream(.6, 330 + 50 * k)) * bump(.6)); save(f"ev088_bang_{k}.wav", room(x, .18, .6), .6)
    x = Z(3); put(x, 0, .8 * fizz(2.8, 7000) * np.clip(T(2.8) / .2, 0, 1) * np.clip((2.8 - T(2.8)) / 1, 0, 1)); [put(x, U(.2, 1.7), .5 * squeal(.6, U(70, 130), .25, 17) * bump(.6)) for _ in range(4)]; put(x, 1.6, .9 * sub(.6, 80, 34, 1) * dec(.6, .2)); put(x, 1.0, .5 * wet(1.5, 20, 70, 300)); save("ev088_melt.wav", room(x, .25, 1.1), .75)
    x = Z(3.2); put(x, 0, .9 * sub(.2, 120, 60, 1) * dec(.2, .05)); s = muffle(scream(2.3, 390, 0), 900); put(x, .15, 1.0 * s / np.max(np.abs(s)) * np.clip((2.3 - T(2.3)) / 1.2, 0, 1)); put(x, .3, .5 * fizz(2.3) * bump(2.3)); put(x, .2, .5 * norm(formant(voice([52, 47, 55], 2.6, .8), VOW[2])) * bump(2.6)); save("ev088_grab.wav", np.tanh(1.3 * room(x, .25, .9)), .75)
    x = Z(1.4); put(x, .25, .9 * sub(.3, 100, 42, 1) * dec(.3, .08)); put(x, .25, .5 * N(.3, 100, 1200, -.5) * dec(.3, .06)); put(x, .48, .7 * sub(.25, 85, 40, 1) * dec(.25, .07)); put(x, 0, .3 * N(.4, 300, 2000, -.4) * bump(.4)); save("ev088_fall.wav", room(x, .2, .7), .75)
    x = Z(2.8); put(x, 0, .8 * wet(2.3, 26, 90, 600)); [put(x, U(0, 2.2), U(.4, .9) * crack(.03, U(200, 800))) for _ in range(26)]; put(x, .2, .8 * norm(formant(voice([130, 95, 70, 58, 66], 2.3, .9), VOW[2])) * bump(2.3) * (.6 + .4 * np.sign(sin(19, 2.3)))); save("ev088_change.wav", room(x, .22, .9), .8)
    x = Z(3.2); put(x, 0, .7 * N(.12, 300, 7000, -.1) * dec(.12, .03)); put(x, .03, 1.0 * fizz(3.0) * np.clip((3.0 - T(3.0)) / 1.5, 0, 1)); [put(x, U(.1, 2.4), U(.2, .6) * metal([U(1800, 3200), U(4000, 6200)], .5, .09)) for _ in range(16)]; [put(x, U(.2, 2), .6 * crack(.04, U(900, 2600))) for _ in range(12)]; save("ev088_glass.wav", room(x, .22, 1), .8)
    save("ev088_fizz.wav", A.loop(fizz(4) + .4 * wet(4, 16, 90, 500)), .5)
    x = Z(2); put(x, 0, 1.0 * norm(formant(voice([78, 92, 60, 48], 1.7, .9), VOW[2])) * bump(1.7)); put(x, .1, .5 * N(1.5, 400, 3000, -.2) * bump(1.5)); [put(x, U(.2, 1.5), .4 * crack(.012, U(2000, 5000))) for _ in range(22)]; save("ev088_groan.wav", room(x, .25, 1.1), .8)
    x = Z(2.4); put(x, 0, .9 * metal([180, 430, 960], .5, .08)); put(x, .05, .9 * sweep(2.2, lambda u: q01(u, 5200, 1500), 1.4, lambda p: np.clip(p / .05, 0, 1) * np.exp(-2 * p))); put(x, .1, .5 * sub(1.6, 48, 62, 1) * bump(1.6)); save("ev088_chill.wav", room(x, .22, 1), .75)
    L = 5; save("ev088_cold.wav", A.loop(norm(N(L, 250, 5000, -.45)) + .35 * sin(58, L) + .2 * sin(116.4, L) * (.6 + .4 * sin(.6, L))), .5)

def e008():
    x = Z(4.6); at = 0; g = .72
    while at < 4.2: put(x, at, .8 * sin(988, .09) * np.clip((.09 - T(.09)) / .02, 0, 1) * np.clip(T(.09) / .004, 0, 1)); put(x, at, .25 * sin(1976, .09) * bump(.09)); at += g; g = max(.2, g * .84)
    save("ev008_pulse.wav", room(x, .15, .7), .55)
    for k in range(2):
        x = Z(1.9)
        for i in range(7): at = .1 + i * U(.17, .24); put(x, at, U(.4, .9) * metal([U(180, 260), U(480, 700), U(1300, 1800)], .18, .025)); d = U(.08, .2); put(x, at, U(.3, .6) * N(d, 900, 6000, -.2) * bump(d))
        put(x, .5, .4 * norm(formant(voice([60, 72, 50], 1.1, .9), VOW[2])) * bump(1.1)); save(f"ev008_stir_{k}.wav", room(x, .22, .8), .7)
    x = Z(2.6); put(x, 0, .8 * N(.7, 700, 6500, -.25) * bump(.7)); put(x, .1, .7 * squeal(.8, 118, .2, 24) * bump(.8)); [put(x, .1 + i * .1, .6 * crack(.025, U(300, 1100))) for i in range(7)]; put(x, .35, 1.1 * (norm(formant(N(1.6, 200, 5000, -.2), VOW[0])) + .7 * norm(formant(voice([70, 105, 128, 96], 1.6, .95), VOW[0]))) * np.clip(T(1.6) / .8, 0, 1) * np.clip((1.6 - T(1.6)) / .35, 0, 1)); save("ev008_sit.wav", np.tanh(1.3 * room(x, .28, 1.2)), .85)
    x = Z(1.6); put(x, 0, .6 * N(.5, 600, 5000, -.3) * bump(.5)); put(x, .3, 1.0 * sub(.22, 105, 50, 1) * dec(.22, .06)); put(x, .3, .5 * N(.12, 200, 2500, -.4) * dec(.12, .03)); put(x, .62, .9 * sub(.22, 98, 48, 1) * dec(.22, .06)); put(x, .1, .6 * metal([205, 530, 1240], .5, .07)); save("ev008_down.wav", room(x, .22, .8), .75)
    x = Z(.9)
    for i in range(9): put(x, .04 + i * .034, .5 * metal([U(1500, 1800), U(3200, 3900)], .05, .007))
    put(x, 0, .5 * N(.35, 900, 6000, -.2) * bump(.35)); put(x, .4, .9 * metal([420, 990, 2300], .25, .03)); put(x, .4, .6 * sub(.12, 130, 70, 1) * dec(.12, .03)); save("ev008_strap.wav", room(x, .15, .5), .7)
    x = Z(2.4)
    for at in (.1, .75, 1.2, 1.9): put(x, at, 1.0 * metal([190, 480, 1130], .35, .05)); put(x, at, .8 * sub(.2, 100, 50, 1) * dec(.2, .05)); put(x, at, .5 * squeal(.3, 160, .15, 30) * bump(.3))
    put(x, .2, .8 * norm(formant(voice([88, 120, 76, 110, 64], 2.0, .95), VOW[2])) * bump(2.0)); save("ev008_held.wav", np.tanh(1.3 * room(x, .2, .8)), .8)
    for k in range(2): L = 2.0 + .3 * k; x = Z(L + .4); put(x, 0, norm(formant(voice([66 + 10 * k, 90, 74 + 14 * k, 55], L, .95), VOW[2 if k else 0])) * bump(L)); put(x, 0, .5 * formant(N(L, 200, 4500, -.3), VOW[0]) * bump(L)); put(x, .2, .3 * bubbles(L - .4, 40, 200, 700)); save(f"ev008_groan_{k}.wav", room(x, .28, 1.2), .8)

def flies(L, n=26, lo=170, hi=330):   # many small wings, none of them quite together
    q = T(L); x = Z(L)
    for i in range(n):
        f = U(lo, hi); w = f * (1 + .05 * np.sin(2 * np.pi * np.round(U(.3, 2.4) * L) / L * q + U(0, 6)) + .02 * np.sin(2 * np.pi * np.round(U(3, 9) * L) / L * q + U(0, 6))); ph = 2 * np.pi * np.cumsum(w) / R
        x += (np.sin(ph) + .5 * np.sin(2 * ph) + .28 * np.sin(3 * ph)) * (.35 + .65 * np.clip(np.sin(2 * np.pi * np.round(U(.2, 1.5) * L) / L * q + U(0, 6)), 0, 1))
    return norm(x)
def cough(k):   # chest, throat, and what's loose in it
    L = 1.1; x = Z(L)
    for at, g in ((0, 1.), (.27, .7 + .1 * k))[:1 + (k > 0)] + ((.5, .8),) * (k > 1): put(x, at, g * norm(formant(N(.24, 120, 5200, -.35) + .8 * voice([150, 105, 82], .24, .9), VOW[0])) * np.clip(T(.24) / .008, 0, 1) * dec(.24, .07)); put(x, at, .7 * g * sub(.16, 130, 62, 1) * dec(.16, .04))
    put(x, .1, (.12 + .14 * k) * flies(.95, 14, 220, 420) * bump(.95)); return x
def e149():
    L = 5; q = T(L); h = norm(formant(voice([118, 121, 117, 120, 118], L, .97), [(280, 70, 1), (620, 110, .3), (2300, 300, .06)])); save("ev149_hum.wav", A.loop(.8 * h * (.8 + .2 * sin(.6, L)) + .4 * flies(L, 9, 112, 128)), .5)
    save("ev149_swarm.wav", A.loop(flies(6, 44) + .25 * norm(N(6, 900, 6000, -.2)) * (.6 + .4 * sin(1.5, 6))), .55)
    for k in range(3): save(f"ev149_cough_{k}.wav", room(cough(k), .2, .8), .75)
    x = Z(3); put(x, 0, 1.0 * norm(formant(N(.9, 150, 5500, -.3) + .7 * voice([140, 170, 90, 60], .9, .85), VOW[0])) * bump(.9)); put(x, .15, 1.0 * flies(2.7, 50, 180, 420) * np.clip(T(2.7) / .5, 0, 1) * np.clip((2.7 - T(2.7)) / 1, 0, 1)); put(x, .1, .5 * sweep(1.4, lambda u: q01(u, 300, 3000), .8, lambda p: np.sin(np.pi * p))); save("ev149_burst.wav", np.tanh(1.3 * room(x, .25)), .8)
    x = Z(1.4); put(x, 0, .9 * sub(.3, 100, 42, 1) * dec(.3, .08)); put(x, 0, .5 * N(.3, 100, 1200, -.5) * dec(.3, .06)); put(x, .26, .7 * sub(.25, 85, 40, 1) * dec(.25, .07)); save("ev149_fall.wav", room(x, .2, .8), .7)
    x = Z(2.2); a = flies(2.2, 30, 180, 300); b = flies(2.2, 30, 250, 430); u = T(2.2) / 2.2; save("ev149_split.wav", room(a * (1 - u) + b * u, .25) * np.clip(np.arange(int(R * 2.2 * 1) + int(R * 2.2 * .7))[:len(room(a, .25))] / R / .2, 0, 1), .6)
    x = Z(3); put(x, 0, .9 * metal([260, 640, 1430], .4, .05)); put(x, .1, .6 * sin(100, 2.7) * np.clip(T(2.7) / 1.4, 0, 1) * np.clip((2.7 - T(2.7)) / .8, 0, 1)); put(x, .1, .3 * np.tanh(4 * sin(50, 2.7)) * bump(2.7)); [put(x, U(.3, 1.8), U(.2, .5) * metal([U(2600, 5200)], .1, .012)) for _ in range(12)]; save("ev149_lamp.wav", room(x, .2), .6)
    L = 4; x = .5 * np.tanh(5 * sin(100, L)) * (.6 + .4 * sin(7, L)) + .2 * norm(N(L, 2500, 9000, 0))
    for at in U(0, L - .1, 150): put(x, at, U(.3, 1) * crack(U(.008, .05), U(1500, 6000)))
    save("ev149_zap.wav", A.loop(x), .6)
    x = Z(1.6); put(x, 0, 1.0 * N(.1, 400, 9000, 0) * dec(.1, .02)); put(x, 0, .9 * sub(.3, 150, 50, 1) * dec(.3, .06)); [put(x, U(.03, .8), U(.2, .7) * crack(.02, U(1500, 6000))) for _ in range(30)]; put(x, .05, .5 * flies(.9, 20, 160, 300) * dec(.9, .22)); save("ev149_pop.wav", room(x, .22), .75)

def gurg(k):
    L = 1.3; x = Z(L); put(x, 0, .9 * bubbles(1.1, 26, 90 + 30 * k, 520, lambda u: u ** .8)); put(x, .1, .7 * norm(formant(voice([70 + 9 * k, 58, 92, 50], .9, .8), VOW[k])) * bump(.9)); put(x, 0, .3 * wet(1.0, 20, 120, 700)); return x
def e153():
    save("ev153_trickle.wav", A.loop(.6 * norm(bubbles(6, 260, 500, 2600)) + .35 * norm(N(6, 1200, 7000, -.3)) + .3 * norm(bubbles(6, 40, 160, 500))), .4)
    L = 7; q = T(L); x = Z(L)   # half a tune, through the teeth
    for i, (at, n, d) in enumerate(((.1, 0, .42), (.55, 4, .42), (1.0, 7, .8), (1.95, 5, .3), (2.3, 4, .3), (2.65, 2, .8), (3.6, 0, .42), (4.05, 4, .42), (4.5, 9, .8), (5.45, 7, .3), (5.8, 4, .9))): f = 880 * 2 ** (n / 12); w = glide(lambda u: f * (1 - .05 * np.exp(-u * 14)) * (1 + .009 * np.sin(2 * np.pi * 5.5 * d * u)), d); put(x, at, (w + .12 * N(d, f * .7, f * 1.6, 0)) * bump(d) ** .5)
    save("ev153_whistle.wav", A.loop(echo(x, .3, 1.4)[:int(R * L)]), .4)
    for k in range(3): save(f"ev153_gurg_{k}.wav", room(gurg(k), .25), .7)
    x = Z(2.6); put(x, 0, 1.0 * metal([210, 560, 1240], .3, .04)); put(x, .02, 1.1 * sub(.4, 130, 42, 1) * dec(.4, .1)); put(x, .03, .8 * norm(sweep(.6, lambda u: q01(u, 3000, 260), 1.0, lambda p: np.sin(np.pi * p ** .6)))); put(x, .06, .8 * bubbles(1.6, 90, 120, 900)); put(x, .12, .8 * scream(.9, 300, 0)); put(x, 1.1, .6 * scream(.7, 350, 0)); save("ev153_take.wav", np.tanh(1.3 * room(x, .28)), .85)
    x = Z(.9); put(x, 0, .9 * wet(.5, 60, 90, 600)); put(x, 0, .8 * sub(.2, 110, 48, 1) * dec(.2, .05)); put(x, .05, .45 * scream(.5, 330, 1)); save("ev153_jerk.wav", room(x, .25, .8), .75)
    x = Z(2); put(x, 0, 1.0 * norm(sweep(.45, lambda u: q01(u, 1800, 160), .9, lambda p: np.sin(np.pi * p)))); put(x, .3, 1.0 * metal([330, 820, 1950], .35, .04)); put(x, .3, .9 * sub(.3, 120, 44, 1) * dec(.3, .07)); put(x, .5, .8 * gurg(1)); save("ev153_shut.wav", room(x, .25), .8)
    x = Z(1.8); put(x, 0, .7 * metal([260, 640, 1430], .3, .04)); [put(x, at, .5 * np.tanh(4 * sin(100, .06)) * bump(.06) + 0) for at in (.12, .2, .33, .41, .52)]; [put(x, at, .5 * metal([U(2400, 3900), 5200], .15, .02)) for at in (.12, .33, .52)]; save("ev153_tubes.wav", room(x, .2), .55)
    save("ev153_uv.wav", A.loop(.7 * np.tanh(3 * sin(100, 4)) + .3 * sin(300, 4) + .1 * sin(2400, 4)), .35)

def sand(L, lo=1200, hi=9500, grain=1): return norm(N(L, lo, hi, .1) * (.7 + .3 * norm(N(L, 3, 30, -.2)))) + .3 * grain * hits(int(R * L), np.sort(U(0, L - .02, int(500 * L))), 2500, 9500, .002)
def e165():
    save("ev165_pour.wav", A.loop(sand(5) + .4 * norm(N(5, 120, 600, -.4))), .5)
    save("ev165_slide.wav", A.loop(sand(4, 900, 7000, 1.3) * (.6 + .4 * np.sin(2 * np.pi * .75 * T(4)) ** 2) + .3 * norm(N(4, 60, 260, -.4))), .5)
    x = Z(1.6); put(x, 0, .9 * metal([U(900, 1100), 2300, 3900], .4, .05)); put(x, .08, .8 * squeal(.45, 520, .15, 36) * bump(.45)); [put(x, .5 + i * .13, (.9 - .2 * i) * metal([430, 1130, 2600], .4, .06)) for i in range(4)]; save("ev165_grille.wav", room(x, .25), .7)
    x = Z(1.8); put(x, 0, .8 * norm(formant(N(.7, 200, 5000, -.3), VOW[0])) * bump(.7)); put(x, .5, .8 * norm(formant(voice([120, 190, 160], .6, .85), VOW[0])) * bump(.6)); put(x, .3, .6 * sand(1.3) * bump(1.3)); save("ev165_wake.wav", room(x, .2, .8), .65)
    x = Z(3); put(x, 0, .8 * sand(2.8, 500, 8000, 2) * bump(2.8)); put(x, .1, .6 * muffle(scream(1.5, 300, 0), 600) * np.clip((1.5 - T(1.5)) / .9, 0, 1)); [put(x, U(.1, 2.3), U(.3, .7) * crack(.012, U(1500, 5000))) for _ in range(60)]; save("ev165_eat.wav", room(x, .2, .8), .75)
    for k in range(2): x = Z(1.1); put(x, 0, 1.4 * sub(.45, 118 - 8 * k, 34, 1) * dec(.45, .1)); put(x, 0, .7 * metal([170, 410, 930], .3, .04)); put(x, .01, .4 * N(.2, 200, 4000, -.4) * dec(.2, .03)); put(x, .05, .25 * sand(.7) * dec(.7, .16)); save(f"ev165_thump_{k}.wav", np.tanh(1.3 * room(x, .2, .8)), .8)
    x = Z(9.4); q = T(9); m = np.clip(q / .5, 0, 1) * np.clip((9 - q) / .7, 0, 1); put(x, 0, .5 * np.tanh(3 * np.sin(2 * np.pi * np.cumsum(28 + 20 * np.clip(q / .5, 0, 1) - 14 * np.clip((q - 8.3) / .7, 0, 1)) / R)) * m); put(x, 0, .25 * norm(N(9, 200, 2500, -.4)) * m); put(x, 0, .8 * metal([260, 640, 1430], .3, .04)); save("ev165_motor.wav", room(x, .15, .7), .45)
    x = Z(3); put(x, 0, sand(2.8) * np.clip((2.8 - T(2.8)) / 2.4, 0, 1) ** 1.3); put(x, 0, .5 * norm(N(2.8, 90, 400, -.4)) * np.clip((2.8 - T(2.8)) / 1.6, 0, 1)); save("ev165_drain.wav", room(x, .2, .8), .6)

def scratch(L, rate, lo=1800, hi=7000):   # a nib on plaster: short strokes, never quite even
    x = Z(L); t = .0
    while t < L - .16: d = U(.04, .13); put(x, t, U(.35, 1) * N(d, lo * U(.8, 1.2), hi, .1) * bump(d) ** .6); t += d + U(.01, 1.6 / rate)
    return x
def e140():
    L = 6; save("ev140_pen.wav", A.loop(norm(scratch(L, 16)) + .7 * norm(scratch(L, 11, 1100, 4200)) + .6 * norm(scratch(L, 20, 2600, 9000)) + .25 * norm(bubbles(L, 30, 200, 700))), .5)
    x = Z(1.8); [put(x, a, g * metal([U(1900, 2300), 3700, 6100], .3, .03)) for a, g in ((.38, 1), (.5, .5), (.58, .3))]; put(x, .38, .6 * sub(.12, 220, 110, 1) * dec(.12, .03)); put(x, .45, .8 * bubbles(1.1, 26, 220, 900, lambda u: u ** 1.4)); put(x, .45, .3 * wet(1.0, 14, 200, 1400)); save("ev140_bottle.wav", room(x, .15, .7), .65)
    for k in range(3): x = Z(1.9); put(x, 0, .8 * norm(scratch(1.6, 26, 900, 3600)) * bump(1.6) ** .3); put(x, 0, .5 * norm(sweep(1.6, lambda u: q01(u, 260 + 40 * k, 900), .9, lambda p: np.sin(np.pi * p)))); put(x, 1.45, .8 * N(.18, 1500, 8000, 0) * dec(.18, .05)); save(f"ev140_draw_{k}.wav", room(x, .2, .8), .6)
    x = Z(2.4); put(x, 0, .9 * norm(sweep(1.0, lambda u: q01(u, 180, 1200), 1.0, lambda p: p ** 2))); put(x, .1, .9 * wet(1.1, 40, 120, 900) * bump(1.1)); put(x, .9, 1.0 * sub(.4, 105, 40, 1) * dec(.4, .1)); put(x, .9, .5 * N(.3, 100, 1500, -.5) * dec(.3, .05)); put(x, 1.0, .5 * metal([380, 910, 2150], .8, .16)); put(x, 1.1, .7 * norm(formant(voice([82, 95, 70], 1.0, .8), VOW[0])) * bump(1.0)); save("ev140_step.wav", np.tanh(1.2 * room(x, .28)), .8)
    x = Z(2.8); put(x, 0, .8 * norm(formant(voice([130, 105, 60, 38], 1.6, .8), VOW[1])) * np.clip((1.6 - T(1.6)) / 1.2, 0, 1)); put(x, .1, 1.0 * bubbles(2.2, 110, 130, 900, lambda u: u ** .7)); put(x, .1, .7 * wet(2.0, 50, 150, 1800) * np.clip((2.0 - T(2.0)) / 1.2, 0, 1)); put(x, 1.5, .8 * N(.5, 120, 2400, -.4) * dec(.5, .12)); save("ev140_run.wav", room(x, .25), .75)

def e150():
    for k in range(3):
        x = Z(1.2); put(x, 0, .8 * wet(.4, 30, 120, 900) * bump(.4)); [put(x, at, g * (crack(.02, U(900, 2600)) if i % 2 else metal([U(520, 760), U(1300, 1700), 2900], .09, .012))) for i, (at, g) in enumerate(((.18, 1), (.2, .8), (.31, .8), (.34, .7), (.44, .6), (.52, .5)))]; put(x, .18, .7 * sub(.14, 170, 80, 1) * dec(.14, .03)); save(f"ev150_plate_{k}.wav", room(x, .18, .8), .7)
    a = norm(formant(voice([112, 118, 104, 98], 1.3, .95), VOW[0])) * (.35 + .65 * np.abs(np.sin(2 * np.pi * 2.3 * T(1.3)))) * bump(1.3) ** .5; x = Z(1.8); put(x, 0, a); save("ev150_say_0.wav", room(muffle(x, 2400), .15, .8), .5)
    b = norm(formant(voice([74, 80, 70, 58], 1.7, .8), VOW[2])) * (.35 + .65 * np.abs(np.sin(2 * np.pi * 1.8 * T(1.7)))) * bump(1.7) ** .5; x = Z(2.3); put(x, 0, b); put(x, 0, .35 * hits(int(R * 1.7), np.sort(U(0, 1.65, 70)), 900, 3500, .006)); put(x, .02, .4 * b); save("ev150_say_1.wav", room(x, .2, .8), .65)
    x = Z(1.8); [put(x, U(0, 1.1), U(.3, 1) * crack(.02, U(700, 2800))) for _ in range(46)]; put(x, 0, .5 * squeal(.7, 190, .12, 24) * bump(.7)); put(x, .9, .8 * sub(.3, 95, 44, 1) * dec(.3, .07)); save("ev150_rise.wav", room(x, .22, .8), .7)
    x = Z(2.2); put(x, 0, .9 * wet(.6, 60, 90, 800)); put(x, 0, .8 * norm(formant(N(.5, 150, 4200, -.3), VOW[0])) * bump(.5)); [(put(x, .3 + i * .07 + U(0, .03), .9 * sub(.1, 190, 80, 1) * dec(.1, .02)), put(x, .3 + i * .07, .6 * crack(.02, 1600))) for i in range(6)]; put(x, .7, .8 * hits(int(R * 1.4), np.sort(U(0, 1.35, 190)), 1800, 6500, .004)); save("ev150_spill.wav", room(x, .2, .8), .75)
    x = Z(1.5); put(x, 0, 1.0 * N(.12, 300, 8000, -.1) * dec(.12, .025)); put(x, .0, .7 * sub(.2, 190, 70, 1) * dec(.2, .04)); put(x, .04, .8 * fizz(1.3) * dec(1.3, .35)); put(x, .02, .4 * squeal(.5, 2300, .2, 30) * dec(.5, .14)); save("ev150_pop.wav", room(x, .18, .8), .7)
    for k in range(2): x = Z(.5); put(x, 0, .9 * sub(.16, 120 - 9 * k, 55, 1) * dec(.16, .04)); put(x, 0, .6 * metal([610 + 70 * k, 1480, 3100], .1, .013)); put(x, .05, .4 * crack(.02, 2100)); save(f"ev150_step_{k}.wav", room(x, .15, .7), .5)

def rotor(L, f=52, wob=.03):
    q = T(L); x = Z(L)
    for i in range(4): w = f * (1 + .012 * i) * (1 + wob * np.sin(2 * np.pi * np.round((.3 + .2 * i) * L) / L * q + i)); ph = 2 * np.pi * np.cumsum(w) / R; x += np.sin(ph) + .7 * np.sin(2 * ph) + .5 * np.sin(3 * ph) + .35 * np.sin(5 * ph)
    return norm(x) * .8 + .35 * norm(N(L, 300, 3800, -.3)) * (.55 + .45 * norm(x))
def e160():
    save("ev160_far.wav", A.loop(muffle(rotor(6), 420) + .5 * norm(N(6, 60, 240, -.3)) * (.6 + .4 * sin(.5, 6))), .55)
    x = Z(2.2); q = T(2.0); put(x, 0, rotor(2.0, 66, .06) * np.clip(q / .35, 0, 1) * np.clip((2.0 - q) / .9, 0, 1)); put(x, .1, .9 * metal([140, 330, 760, 1500], .6, .1)); put(x, 0, .6 * norm(sweep(.7, lambda u: q01(u, 400, 2600), 1.0, lambda p: np.sin(np.pi * p)))); save("ev160_drop.wav", np.tanh(1.2 * room(x, .28)), .8)
    x = Z(1.8); put(x, 0, .8 * norm(formant(voice([128, 150, 118, 100], 1.3, .92), VOW[1])) * bump(1.3)); put(x, 0, .3 * norm(formant(N(1.3, 300, 5000, -.3), VOW[0])) * bump(1.3)); save("ev160_hurt.wav", room(x, .2, .8), .55)
    x = Z(2.4); [put(x, at, g * norm(formant(voice(p, d, .9), VOW[0])) * bump(d)) for at, d, g, p in ((0, .35, .8, [190, 230]), (.5, .35, .9, [210, 250]), (1.0, 1.1, 1.0, [220, 280, 190]))]; save("ev160_plead.wav", room(x, .22, .8), .65)
    x = Z(3); put(x, 0, 1.1 * sub(.4, 120, 40, 1) * dec(.4, .1)); put(x, 0, .8 * N(.2, 300, 6000, -.2) * dec(.2, .04)); put(x, .02, .8 * wet(.6, 60, 100, 900) * dec(.6, .2)); put(x, .08, 1.0 * scream(2.0, 420, 0) * np.clip((2.0 - T(2.0)) / 1.2, 0, 1)); put(x, .1, .6 * rotor(2.6, 74, .1) * np.clip((2.6 - T(2.6)) / 1.6, 0, 1)); save("ev160_take.wav", np.tanh(1.3 * room(x, .28)), .85)
    x = Z(2.4); [put(x, at, g * wet(.35, 40, 90, 700)) for at, g in ((0, .9), (.5, .7), (1.1, 1), (1.6, .6))]; [put(x, U(0, 1.9), U(.4, 1) * crack(.03, U(500, 1900))) for _ in range(26)]; put(x, 0, .3 * rotor(2.2, 50)); save("ev160_eat.wav", room(muffle(x, 1500), .4), .7)
    x = Z(2.2); [put(x, .55 + U(0, .9), U(.3, 1) * metal([U(620, 1250), U(1700, 2700), U(3300, 4600)], .1, .014)) for _ in range(24)]; put(x, .55, .5 * wet(.4, 20, 150, 900)); save("ev160_bones.wav", room(x, .2, .8), .65)
    x = Z(1.8); put(x, 0, .8 * metal([330, 870, 1900], .3, .04)); put(x, .05, .9 * norm(sweep(.7, lambda u: q01(u, 2600, 500), 1.1, lambda p: np.sin(np.pi * p ** .7)))); put(x, .55, .9 * N(.4, 90, 1600, -.5) * dec(.4, .08)); put(x, .55, .5 * hits(int(R * .7), np.sort(U(0, .6, 60)), 700, 3200, .008)); save("ev160_net.wav", room(x, .2, .8), .7)
    x = Z(3.4); [put(x, at, g * np.tanh(3 * N(.06, 200, 5000, -.2)) * dec(.06, .015)) for at, g in zip(np.cumsum(np.linspace(.03, .16, 18)), np.linspace(1, .3, 18))]; put(x, 0, .8 * rotor(1.4, 60, .3) * np.clip((1.4 - T(1.4)) / 1.2, 0, 1)); put(x, .3, 1.1 * sub(.4, 110, 38, 1) * dec(.4, .1)); put(x, .3, .8 * metal([190, 470, 1130, 2300], .7, .1)); [put(x, 1.7 + i * .28, (.6 - .1 * i) * metal([1500, 3100], .05, .008)) for i in range(5)]; save("ev160_tangle.wav", np.tanh(1.2 * room(x, .24)), .8)

def e966():
    L = 6; q = T(L); b = np.clip(np.sin(2 * np.pi * q / 3), 0, 1) ** .7; o = np.clip(-np.sin(2 * np.pi * q / 3), 0, 1) ** .7
    save("ev966_breath.wav", A.loop(.8 * norm(formant(N(L, 200, 6000, -.3), VOW[1])) * b + norm(formant(N(L, 120, 3600, -.4), VOW[0])) * o + .3 * o * hits(int(R * L), np.sort(U(0, L - .05, 150)), 500, 1900, .007)), .55)
    save("ev966_hiss.wav", A.loop(norm(N(4, 1800, 11000, .1)) + .4 * norm(N(4, 200, 900, -.2))), .5)
    x = Z(3); put(x, 0, .9 * metal([420, 1010, 2300], .3, .04)); put(x, .05, 1.0 * N(2.6, 700, 10500, .05) * np.clip(T(2.6) / .05, 0, 1) * dec(2.6, .8)); put(x, .05, .9 * sub(.4, 120, 42, 1) * dec(.4, .1)); put(x, .05, .4 * squeal(1.0, 1500, .08, 40) * dec(1.0, .3)); save("ev966_blow.wav", np.tanh(1.2 * room(x, .22)), .8)
    for k in range(2): x = Z(1.8); put(x, 0, 1.0 * norm(formant(voice([410 - 50 * k, 620, 540, 300], 1.1, .8), [(900, 160, 1), (2100, 260, .8), (3600, 400, .5)])) * bump(1.1) ** .6); put(x, 0, .5 * norm(formant(N(1.2, 600, 8000, 0), VOW[1])) * bump(1.2)); put(x, .3, .3 * hits(int(R * .9), np.sort(U(0, .85, 90)), 700, 2600, .006)); save(f"ev966_shriek_{k}.wav", room(x, .3), .75)
    for k in range(3): x = Z(.5); put(x, 0, .7 * sub(.12, 105 - 8 * k, 50, 1) * dec(.12, .03)); put(x, 0, .6 * N(.09, 200, 2600, -.4) * dec(.09, .02)); put(x, .07, .35 * N(.14, 1500, 7000, 0) * bump(.14)); [put(x, .01 + .012 * i, .25 * crack(.01, 3000 + 400 * i)) for i in range(3)]; save(f"ev966_step_{k}.wav", room(x, .15, .7), .5)
    x = Z(2.2); put(x, 0, .8 * norm(formant(N(1.0, 200, 5000, -.3), VOW[1])) * np.linspace(0, 1, int(R * 1.0)) ** 2); put(x, 1.0, .9 * hits(int(R * .8), np.sort(U(0, .75, 60)), 350, 1300, .01)); save("ev966_near.wav", room(x, .15, .7), .6)
    x = Z(.8); put(x, 0, .8 * norm(sweep(.22, lambda u: q01(u, 1200, 5200), .9, lambda p: np.sin(np.pi * p)))); put(x, .12, .9 * N(.14, 600, 7000, 0) * dec(.14, .035)); put(x, .14, .6 * wet(.3, 26, 200, 1500)); put(x, .13, .7 * sub(.14, 140, 60, 1) * dec(.14, .03)); save("ev966_slash.wav", room(x, .15, .7), .75)

if __name__ == "__main__":
    for n in _only or ["054", "080", "098", "137", "157", "056", "082", "017", "023", "058", "019", "060", "121", "lever", "075", "088", "008", "149", "153", "165", "140", "150", "160", "966"]: globals()["e" + n](); print(n)
