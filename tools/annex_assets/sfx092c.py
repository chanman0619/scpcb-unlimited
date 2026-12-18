"""SCP-092: one ORIGINAL tune per effect (user 2026-12-18: "every disc a different tune that symbolizes the effect it will
have"). song092_0.wav .. song092_12.wav, ~37 s each (halved 2026-12-18), in Scp092.Names order:
  0 extra eyes        bright soul-pop, glockenspiel "blinks" opening up the high register, lead an octave up
  1 2D form           the whole band squashed thin (telephone band, square-wave lead, no bass depth)
  2 quintuple vision  5/4 time, every lead note echoed five times
  3 five sneezes      "ah - ah - CHOO" brass figure, a big sneeze hit every 12 s (five a minute)
  4 trapped in a film old projector: sprocket clatter, wow-and-flutter, slow, sepia-dull and crackly
  5 boron crystals    slow, heavy, dragging; glassy crystal bells in D minor
  6 height swap       tuba-low melody that climbs an octave each phrase, giant stomps
  7 pentasection      minor; every bar chopped into five slices, a blade "shing" on each cut
  8 Himalia           far, cold and slow; icy pings, thin wind, the air thinning out to the end
  9 aged 5 years      playground: toy piano and xylophone, skipping rhythm
 10 aged 5 months     music-box lullaby in 3/4
 11 aged 5 weeks      slower cradle lullaby, rattle shakes, a faint infant cry
 12 aged 5 days       muffled heartbeat in the dark, the lullaby heard through water, slowing to a stop
All are our own compositions (no real band, no real song). Run with plain python: python tools/annex_assets/sfx092c.py
"""
import numpy as np
from sfx084 import bandpass
from sfx092 import note, mtof, save, cry, wind, SR

LEN = 37.0   # halved (user 2026-12-18: "cut down sound time in half")
rng = np.random.default_rng(9203)


# ------------------------------------------------------------------ instruments (mono numpy arrays)

def env_t(n): return np.arange(n) / SR


def bell(f, dur, ratio=3.5, idx=2.0, decay=3.0):
    """FM bell: inharmonic, glassy."""
    t = env_t(int(SR * dur))
    mod = idx * np.exp(-t * decay * 0.7) * np.sin(2 * np.pi * f * ratio * t)
    return np.sin(2 * np.pi * f * t + mod) * np.exp(-t * decay)


def glock(f, dur=0.6): return bell(f, dur, 3.0, 1.2, 6.0) + 0.3 * np.sin(2 * np.pi * f * 4 * env_t(int(SR * dur))) * np.exp(-env_t(int(SR * dur)) * 14)


def toy(f, dur=0.4):
    t = env_t(int(SR * dur))
    return (np.sin(2 * np.pi * f * t) + 0.5 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t * 18) + 0.4 * np.sin(2 * np.pi * f * 5.4 * t) * np.exp(-t * 30)) * np.exp(-t * 7)


def xylo(f, dur=0.3):
    t = env_t(int(SR * dur))
    return (np.sin(2 * np.pi * f * t) + 0.4 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t * 25)) * np.exp(-t * 14)


def musicbox(f, dur=1.2):
    t = env_t(int(SR * dur))
    x = np.sin(2 * np.pi * f * t) + 0.35 * np.sin(2 * np.pi * f * 2.0 * t) * np.exp(-t * 4) + 0.2 * np.sin(2 * np.pi * f * 5.04 * t) * np.exp(-t * 9)
    click = np.zeros_like(t); click[:40] = rng.normal(0, 0.3, min(40, len(t)))
    return x * np.exp(-t * 2.5) + click


def square(f, dur):
    t = env_t(int(SR * dur))
    return np.sign(np.sin(2 * np.pi * f * t)) * 0.5 * np.minimum(1, t * 80) * np.minimum(1, (dur - t) * 80)


def tuba(f, dur):
    t = env_t(int(SR * dur))
    x = sum(np.sin(2 * np.pi * f * k * t) / k ** 1.3 for k in range(1, 7))
    return x * np.minimum(1, t * 15) * np.minimum(1, (dur - t) * 10)


def pad(f, dur):
    t = env_t(int(SR * dur))
    x = sum(np.sin(2 * np.pi * f * d * t) for d in (1, 1.003, 0.997, 2.001))
    return x * np.minimum(1, t / 1.5) * np.minimum(1, (dur - t) / 1.5)


def noise(dur, lo, hi, tau):
    n = int(SR * dur)
    return bandpass(rng.normal(0, 1, n), lo, hi) * np.exp(-np.arange(n) / (SR * tau))


def kick(f0=110, f1=45, dur=0.18, tau=0.05):
    n = int(SR * dur)
    return np.sin(2 * np.pi * np.cumsum(np.linspace(f0, f1, n)) / SR) * np.exp(-np.arange(n) / (SR * tau))


SNARE = noise(0.16, 900, 7000, 0.04)
HAT = noise(0.04, 6000, 10000, 0.008)
KICK = kick()


# ------------------------------------------------------------------ effects on whole tracks

def lowpass(x, hi): return bandpass(x, 20, hi)


def echo(x, delay, fb, taps):
    out = x.copy(); d = int(SR * delay)
    for k in range(1, taps + 1):
        if d * k >= len(x): break
        out[d * k:] += x[:-d * k] * fb ** k
    return out


def reverb(x, size=1.0, mix=0.4):
    out = x.copy()
    for d, g in [(0.029, 0.5), (0.037, 0.45), (0.051, 0.4), (0.067, 0.35), (0.083, 0.3), (0.113, 0.25)]:
        out += echo(x, d * size, g, 6) * mix * 0.3
    return out


def warp(x, depth, rate, drift=0.0):
    """wow-and-flutter: read the track at a wobbling speed."""
    n = len(x); t = np.arange(n) / SR
    speed = 1 + depth * np.sin(2 * np.pi * rate * t) + 0.3 * depth * np.sin(2 * np.pi * rate * 3.1 * t) + drift * t / LEN
    pos = np.cumsum(speed); pos = pos[pos < n - 1]
    return np.interp(pos, np.arange(n), x)


def crackle(n, rate=30, g=0.25):
    out = np.zeros(n)
    for p in rng.integers(0, n - 200, int(rate * n / SR)):
        out[p:p + 60] += rng.normal(0, g, 60) * np.exp(-np.arange(60) / 10)
    return out


# ------------------------------------------------------------------ the song frame

class Song:
    def __init__(self, bpm, meter=4):
        self.beat = 60 / bpm; self.meter = meter
        self.bar = self.beat * meter
        self.bars = int(LEN / self.bar) + 1
        self.n = int(SR * (self.bars * self.bar + 2))
        self.bus = {k: np.zeros(self.n) for k in ("drums", "keys", "bass", "lead", "fx")}

    def put(self, bus, x, at, g=1.0):
        s = int(at * SR)
        if s >= self.n or s < 0: return
        e = min(self.n, s + len(x)); self.bus[bus][s:e] += x[:e - s] * g

    def mix(self, gains=None):
        g = {"drums": 1, "keys": 1, "bass": 1, "lead": 1, "fx": 1, **(gains or {})}
        return sum(self.bus[k] * g[k] for k in self.bus)


def finish(mix, fade_in=0.5, fade_out=3.0, warmth=1.6, hiss=0.004):
    mix = mix[:int(SR * LEN)]
    if len(mix) < int(SR * LEN): mix = np.concatenate([mix, np.zeros(int(SR * LEN) - len(mix))])
    mix = mix / max(1e-6, np.max(np.abs(mix)))
    mix = np.tanh(mix * warmth)
    if hiss: mix += bandpass(rng.normal(0, 1, len(mix)), 3000, 9000) * hiss
    fi = int(SR * fade_in); fo = int(SR * fade_out)
    if fi: mix[:fi] *= np.linspace(0, 1, fi)
    if fo: mix[-fo:] *= np.linspace(1, 0, fo)
    return mix


def soul(s, prog, melody, lead="lead", lead_oct=0, drums=True, bass=True, brass=True, lead_from=4, keys=True):
    """The 70s soul-pop backbone most discs share (four-on-the-floor, backbeat, hats, EP chords, walking bass, brass, lead)."""
    b4 = s.beat
    for b in range(s.bars):
        t0 = b * s.bar
        root, chord = prog[b % len(prog)]
        intro = b < 2
        if drums:
            for q in range(s.meter):
                s.put("drums", KICK, t0 + q * b4, 0.9)
                if q % 2 == 1 and not intro: s.put("drums", SNARE, t0 + q * b4, 0.55)
                for k in range(2): s.put("drums", HAT, t0 + q * b4 + k * b4 / 2, 0.22)
        if keys:
            for m in chord: s.put("keys", note(mtof(m), b4 * 1.8), t0, 0.12); s.put("keys", note(mtof(m), b4 * 0.6), t0 + b4 * 1.5, 0.08)
        if bass and not intro:
            walk = [root - 12, root - 5, root, root - 1 if b % len(prog) != len(prog) - 1 else root + 1] + [root - 12] * (s.meter - 4)
            for q, m in enumerate(walk[:s.meter]): s.put("bass", note(mtof(m), b4 * 0.9, "bass"), t0 + q * b4, 0.45)
        if brass and b >= 4 and b % 2 == 1:
            for m in chord[1:]: s.put("keys", note(mtof(m + 12), b4 * 0.5, "brass"), t0 + b4 * (s.meter - 0.5), 0.10)
        if lead and b >= lead_from and (b // 8) % 2 == 0:
            half = s.meter / 2
            for k in range(2):
                m = melody[(b * 2 + k) % len(melody)] + lead_oct
                x = note(mtof(m), b4 * half * 0.95, "lead") if lead == "lead" else lead(mtof(m), b4 * half * 0.95)
                s.put("lead", x, t0 + k * half * b4, 0.16)


F_PROG = [(53, [57, 60, 64, 65]), (50, [53, 57, 60, 62]), (55, [58, 62, 65, 67]), (48, [52, 55, 58, 60])]
DM_PROG = [(50, [53, 57, 60, 62]), (46, [50, 53, 57, 58]), (43, [50, 53, 55, 58]), (45, [49, 52, 55, 57])]
EM_PROG = [(52, [55, 59, 62, 64]), (48, [52, 55, 59, 60]), (45, [52, 55, 57, 60]), (47, [51, 54, 57, 59])]


# ------------------------------------------------------------------ the thirteen discs

def eyes():
    s = Song(108)
    soul(s, F_PROG, [77, 81, 84, 81, 79, 77, 76, 79, 81, 84, 86, 84, 81, 79, 77, 76], lead_oct=0)
    # eyes opening: glockenspiel blinks that spread wider and higher through the song
    for b in range(2, s.bars):
        root, chord = F_PROG[b % 4]
        spread = min(4, 1 + b // 6)
        for k in range(spread):
            for j, m in enumerate(chord[:2]):
                s.put("fx", glock(mtof(m + 24 + 12 * (k % 2))), b * s.bar + (k * 2 + 0.5 + j * 0.25) * s.beat / max(1, spread / 2), 0.07)
    return finish(reverb(s.mix(), 0.8, 0.3))


def flat():
    s = Song(104)
    soul(s, F_PROG, [72, 72, 74, 72, 77, 76, 72, 72, 74, 72, 79, 77, 72, 72, 84, 81], lead=square)
    x = s.mix({"bass": 0.4})
    x = bandpass(x, 500, 2600)                     # no depth, no air: flattened
    x = np.tanh(x / max(1e-6, np.max(np.abs(x))) * 1.5)          # squashed a little: a paper-thin wall of sound
    return finish(x, warmth=1.0)


def five():
    s = Song(112, meter=5)
    prog = [(53, [57, 60, 64, 65]), (51, [55, 58, 62, 63]), (49, [53, 56, 60, 61]), (48, [52, 55, 58, 60])]
    soul(s, prog, [72, 74, 76, 77, 79, 77, 76, 74, 72, 69], lead=None)
    # five-note lead figures, each note echoed five times, softer each time
    fig = [72, 76, 79, 77, 74]
    for b in range(4, s.bars):
        if (b // 6) % 2: continue
        for q, m in enumerate(fig):
            x = note(mtof(m + (5 if b % 4 == 2 else 0)), s.beat * 0.8, "lead")
            for e in range(5): s.put("lead", x, b * s.bar + q * s.beat + e * s.beat / 5, 0.16 * 0.62 ** e)
    return finish(s.mix())


def sneeze():
    s = Song(100)
    soul(s, F_PROG, [72, 74, 77, 74, 72, 69, 70, 72], brass=False)
    for b in range(2, s.bars, 2):     # "ah - ah - CHOO": two rising swells, then a stab
        t0 = b * s.bar
        for k, m in enumerate([67, 70]):
            sw = note(mtof(m), s.beat * 0.9, "brass") * np.minimum(1, env_t(int(SR * s.beat * 0.9)) * 3)
            s.put("fx", sw, t0 + k * s.beat, 0.13)
        for m in (72, 76, 79): s.put("fx", note(mtof(m), s.beat * 0.35, "brass"), t0 + 2.5 * s.beat, 0.16)
        s.put("fx", noise(0.25, 700, 6000, 0.05), t0 + 2.5 * s.beat, 0.5)
    for k in range(1, 7):             # five a minute: a big one every 12 s
        t = k * 12.0
        s.put("fx", noise(0.45, 400, 7000, 0.08), t, 1.4)
        s.put("fx", KICK, t, 1.2)
    return finish(s.mix())


def film():
    s = Song(84)
    soul(s, F_PROG, [72, 74, 77, 74, 72, 69, 70, 72, 74, 72, 69, 67, 65, 67, 69, 72])
    x = warp(s.mix(), 0.012, 0.7)                 # wobbling old reels
    x = bandpass(x, 250, 3200)                    # sepia: no lows, no highs
    n = len(x); t = np.arange(n) / SR
    sprocket = np.zeros(n)                        # the projector clattering away at 18 frames a second
    for p in (np.arange(0, LEN + 2, 1 / 18) * SR).astype(int):
        if p + 80 < n: sprocket[p:p + 80] += rng.normal(0, 1, 80) * np.exp(-np.arange(80) / 12)
    sprocket = bandpass(sprocket, 1500, 6000) * (0.8 + 0.2 * np.sin(2 * np.pi * 0.3 * t))
    x = x / max(1e-6, np.max(np.abs(x))) + sprocket * 0.05 + crackle(n, 25, 0.4)
    return finish(x, hiss=0.01)


def boron():
    s = Song(72)
    soul(s, DM_PROG, [74, 72, 69, 65, 67, 69, 62, 62], brass=False, keys=False)
    for b in range(s.bars):                        # heavy crystal chords that ring and clash
        root, chord = DM_PROG[b % 4]
        for j, m in enumerate(chord): s.put("keys", bell(mtof(m + 12), s.bar * 1.2, 2.76, 2.5, 1.6), b * s.bar + j * 0.02, 0.09)
        for q in (0, 2):                            # a slow, crushing kick
            s.put("drums", kick(70, 30, 0.5, 0.15), b * s.bar + q * s.beat, 1.0)
    x = s.mix({"drums": 0.7})
    x = warp(x, 0.0, 0, drift=-0.06)              # dragging - it gets heavier and slower as it plays
    return finish(reverb(x, 1.3, 0.35))


def tall():
    s = Song(96)
    soul(s, F_PROG, [], lead=None, drums=False)
    phrase = [53, 57, 60, 65, 64, 60, 62, 65]      # a tuba theme that climbs an octave every phrase
    for b in range(2, s.bars):
        octave = min(3, (b - 2) // 6)
        for k in range(2):
            m = phrase[(b * 2 + k) % len(phrase)] - 24 + 12 * octave
            x = tuba(mtof(m), s.beat * 1.9) if octave < 2 else note(mtof(m), s.beat * 1.9, "brass")
            s.put("lead", x, b * s.bar + k * 2 * s.beat, 0.25)
        for q in (0, 2):                            # giant stomps
            s.put("drums", kick(60, 25, 0.6, 0.18), b * s.bar + q * s.beat, 1.3)
        s.put("drums", SNARE, b * s.bar + 3 * s.beat, 0.4)
    return finish(reverb(s.mix(), 1.6, 0.35))


def penta():
    s = Song(104)
    em = [(52, [55, 59, 62, 64]), (48, [52, 55, 59, 60]), (50, [54, 57, 60, 62]), (47, [51, 54, 57, 59])]
    soul(s, em, [76, 75, 76, 79, 76, 72, 71, 69], lead_from=2)
    x = s.mix()
    n = len(x); gate = np.ones(n)
    for b in range(4, s.bars):                     # five slices a bar: blade cuts between them
        for k in range(5):
            p = int((b * s.bar + k * s.bar / 5) * SR)
            gate[p:p + int(SR * 0.06)] = 0
    x = x * gate
    shing = bandpass(rng.normal(0, 1, int(SR * 0.5)), 3000, 9000) * np.exp(-np.arange(int(SR * 0.5)) / (SR * 0.12))
    shing += 0.4 * np.sin(2 * np.pi * 3300 * env_t(len(shing))) * np.exp(-env_t(len(shing)) * 6)
    out = x / max(1e-6, np.max(np.abs(x)))
    for b in range(4, s.bars, 5):
        p = int(b * s.bar * SR); e = min(n, p + len(shing)); out[p:e] += shing[:e - p] * 0.5
    # the end: five hard chops and silence
    end = int((LEN - 6) * SR)
    for k in range(5):
        p = end + int(k * 0.6 * SR); e = min(n, p + len(shing)); out[p:e] += shing[:e - p] * 0.9
    out[end + int(3.2 * SR):] *= 0.05
    return finish(out, fade_out=1.0)


def himalia():
    s = Song(66)
    soul(s, EM_PROG, [83, 79, 76, 78, 79, 76, 71, 74], drums=False, brass=False, lead_oct=0)
    for b in range(s.bars):
        root, chord = EM_PROG[b % 4]
        s.put("keys", pad(mtof(root), s.bar * 1.1), b * s.bar, 0.06)
        if b % 2 == 0: s.put("drums", kick(60, 40, 0.4, 0.2), b * s.bar, 0.4)
        for k in range(3): s.put("fx", bell(mtof(chord[(b + k) % 4] + 24), 2.5, 2.01, 0.8, 2.5), b * s.bar + k * 1.3 + 0.4, 0.05)
    x = reverb(echo(s.mix(), 0.42, 0.45, 6), 2.0, 0.6)
    w = wind(); w = np.tile(w, int(len(x) / len(w)) + 1)[:len(x)]
    x = x / max(1e-6, np.max(np.abs(x))) + w * 0.25
    # the air thins: the band fades into the wind towards the end
    t = np.arange(len(x)) / SR
    x = x * np.clip(1.2 - t / LEN, 0.25, 1.0) + w * 0.2 * np.clip(t / LEN, 0, 1)
    return finish(x, fade_in=2.0)


def years():
    s = Song(126)
    prog = [(60, [64, 67, 72]), (65, [69, 72, 77]), (67, [71, 74, 79]), (60, [64, 67, 72])]
    tune = [72, 72, 79, 79, 81, 81, 79, 77, 77, 76, 76, 74, 74, 72, 67, 72]
    for b in range(s.bars):
        t0 = b * s.bar; root, chord = prog[b % 4]
        for q in range(4):
            s.put("drums", kick(130, 60, 0.1, 0.03), t0 + q * s.beat, 0.5)
            if q % 2: s.put("drums", noise(0.05, 4000, 9000, 0.01), t0 + q * s.beat, 0.2)   # a little hand clap
            s.put("bass", xylo(mtof(root - 12 + (7 if q % 2 else 0))), t0 + q * s.beat, 0.4)
        for q in range(4):                                          # skipping toy piano: long-short
            m = tune[(b * 4 + q) % len(tune)]
            s.put("lead", toy(mtof(m)), t0 + q * s.beat, 0.25)
            s.put("lead", toy(mtof(m + 12), 0.2), t0 + (q + 0.66) * s.beat, 0.1)
        for m in chord: s.put("keys", toy(mtof(m), 0.6), t0, 0.06)
    return finish(s.mix(), warmth=1.2)


def lullaby(bpm, inst, gain=0.25):
    s = Song(bpm, meter=3)
    prog = [(60, [64, 67]), (55, [62, 65]), (57, [60, 64]), (53, [57, 60])]
    tune = [76, 74, 72, 74, 76, 76, 76, 74, 74, 74, 76, 79, 79, 76, 74, 72, 74, 76, 76, 76, 74, 74, 76, 74, 72]
    i = 0
    for b in range(s.bars):
        t0 = b * s.bar; root, chord = prog[b % 4]
        s.put("bass", inst(mtof(root)), t0, gain * 0.6)
        for q in (1, 2):
            for m in chord: s.put("keys", inst(mtof(m)), t0 + q * s.beat, gain * 0.35)
        for q in range(3):
            if q == 2 and b % 2: continue
            s.put("lead", inst(mtof(tune[i % len(tune)] + 12)), t0 + q * s.beat, gain); i += 1
    return s


def months():
    s = lullaby(92, musicbox)
    x = warp(s.mix(), 0.0, 0, drift=-0.05)       # a music box slowly winding down
    return finish(reverb(x, 0.6, 0.3), warmth=1.0, hiss=0.002)


def weeks():
    s = lullaby(70, lambda f: note(f, 1.4), 0.3)
    for b in range(0, s.bars, 2):                  # rattle shakes
        for k in range(3): s.put("fx", noise(0.08, 3000, 8000, 0.02), b * s.bar + k * 0.12 + s.beat, 0.25)
    x = s.mix()
    c = cry()
    for at in (10.0, 22.0, 31.5):                  # a faint infant cry under the cradle song (times halved with the song)
        p = int(at * SR); e = min(len(x), p + len(c))
        if e > p: x[p:e] += c[:e - p] * 0.05 * np.max(np.abs(x))   # (cues past the end of the halved song are dropped)
    return finish(reverb(x, 1.0, 0.4), warmth=1.0)


def days():
    s = lullaby(60, lambda f: note(f, 2.0), 0.25)
    x = lowpass(s.mix(), 380)                      # heard from inside, through water: dark and muffled
    x = x / max(1e-6, np.max(np.abs(x))) * 0.5
    n = len(x); out = x.copy()
    beat = kick(55, 35, 0.16, 0.05)
    t, rate = 0.5, 1.6                             # a heartbeat that slows and stops (blind, dead soon after)
    while t < LEN - 8:
        for d, g in ((0, 1.0), (0.28, 0.7)):
            p = int((t + d) * SR); e = min(n, p + len(beat)); out[p:e] += beat[:e - p] * g
        t += 1 / rate; rate = max(0.45, rate * 0.985)
    tt = np.arange(n) / SR
    out *= np.clip((LEN - 4 - tt) / 10, 0, 1) * 0.9 + 0.1 * (tt < LEN - 4)
    return finish(out, warmth=1.0, hiss=0.0)


THEMES = [eyes, flat, five, sneeze, film, boron, tall, penta, himalia, years, months, weeks, days]

if __name__ == "__main__":
    import sys
    pick = [int(a) for a in sys.argv[1:]] or range(len(THEMES))
    for i in pick:
        x = THEMES[i]()
        x = np.tanh(x * (0.16 / max(1e-6, np.sqrt(np.mean(x ** 2)))) / 0.85) * 0.85   # same loudness on every disc, soft-limited
        save(f"song092_{i}.wav", x, 0.8)
        print("song092_%d (%s)" % (i, THEMES[i].__name__))
