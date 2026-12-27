"""SCP-154: the bow loosed, and what it goes into (concrete, metal) or through (somebody). All synthesised.
Run: python tools/annex_assets/sfx154.py"""
import numpy as np, sys
sys.argv = [sys.argv[0], "none"]
import sfx146 as A
from sfx146 import R, band, t, save, put, hits, ring, fade, norm
rng = np.random.default_rng(154); A.rng = rng; A.B.rng = rng; U = rng.uniform
sw = lambda f: np.sin(2 * np.pi * np.cumsum(f) / R)

def loose():
    # the limbs let go (a low drop), a string that isn't there (a plucked, falling chord), the air closing behind it, a shimmer going away
    L = 1.9; tt = t(L); n = len(tt); x = 1.1 * sw(46 + 190 * np.exp(-tt / .035)) * np.exp(-tt / .13)
    for f, k, d in ((196, .5, .34), (293, .36, .28), (441, .24, .2), (882, .14, .12)): x += k * sw(f * (1 + .22 * np.exp(-tt / .05)) * (1 + .006 * np.sin(2 * np.pi * 21 * tt))) * np.exp(-tt / d)
    m = int(R * .5); q = np.arange(m) / R; put(x, .004, 1.3 * norm(band(m, 700, 9000, -.15)) * np.minimum(1, q / .003) * np.exp(-q / .055)); put(x, .03, .55 * norm(band(m, 250, 2400, -.4)) * np.minimum(1, q / .04) * np.exp(-q / .13))
    for f in (2090, 3135, 4180, 5230): x += .07 * np.sin(2 * np.pi * f * tt * (1 - .02 * tt) + U(0, 6)) * np.exp(-tt / .5) * (.6 + .4 * np.sin(2 * np.pi * U(5, 9) * tt))
    y = np.tanh(1.5 * x); z = y.copy()
    for d, g in ((.067, .24), (.131, .16), (.223, .1)): i = int(d * R); z[i:] += y[:-i] * g
    save("loose154.wav", fade(z, .001, .35), .8)
def wall(k):
    # a crack, a thud behind it, chips falling
    n = int(R * 1.3); q = np.arange(n) / R; x = 1.2 * norm(band(n, 500, 9000, -.1)) * np.exp(-q / .012) + 1.1 * sw(62 + 150 * np.exp(-q / .02)) * np.exp(-q / .09) + .5 * norm(band(n, 120, 1400, -.4)) * np.exp(-q / .11)
    for i in range(11): put(x, .09 + U(0, .75) ** 1.2, U(.06, .22) * norm(hits(int(R * .05), [0], 1400, 7000, .004)))
    x += .1 * ring(1.3, (2090 * U(.97, 1.03), 3410), .2)[:n]; save(f"hit154_{k}.wav", fade(np.tanh(1.6 * x), .0005, .2), .8)
def metal():
    n = int(R * 1.7); q = np.arange(n) / R; x = 1.1 * norm(band(n, 700, 9500, 0)) * np.exp(-q / .008) + .8 * sw(80 + 120 * np.exp(-q / .02)) * np.exp(-q / .08)
    for f, k, d in ((318, .5, .5), (787, .45, .42), (1261, .35, .33), (2143, .28, .22), (3490, .18, .14)): x += k * np.sin(2 * np.pi * f * q + U(0, 6)) * np.exp(-q / d)
    save("hit154_m.wav", fade(np.tanh(1.3 * x), .0005, .3), .75)
def through(k):
    # somebody in the way: a heavy cloth thump, and the thing whistling on out of the other side
    n = int(R * .62); q = np.arange(n) / R; x = 1.2 * sw(70 * U(.92, 1.08) + 110 * np.exp(-q / .018)) * np.exp(-q / .075) + .9 * norm(band(n, 180, 1500, -.45)) * np.exp(-q / .04) + .35 * norm(band(n, 1500, 6000, -.1)) * np.exp(-q / .01)
    m = int(R * .4); p = np.arange(m) / R; put(x, .035, .34 * norm(band(m, 1200, 7500, -.1)) * np.minimum(1, p / .02) * np.exp(-p / .07)); put(x, .03, .16 * sw(1900 * U(.9, 1.1) * np.exp(-p / .3)) * np.minimum(1, p / .02) * np.exp(-p / .1))
    save(f"thru154_{k}.wav", fade(np.tanh(1.5 * x), .0005, .1), .8)
loose(); wall(0); wall(1); metal(); [through(k) for k in range(3)]; print("ok")
