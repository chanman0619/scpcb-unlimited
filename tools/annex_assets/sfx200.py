"""SCP-200's voice (user 2026-12-31: "sounds close to a man/butterfly hybrid"). A grown man speaks, breathes and screams; the same sound is then
made again by an insect: wings and rasping legs given the shape of his voice (a vocoder), and the two are laid over each other.
Man: Piper en_US-joe-medium (dataset CC0; the model in tools/annex_assets/voices), and CB's own breaths, coughs and screams (CC BY-SA 3.0).
Writes game/assets/annex/*200*.wav. Needs numpy, piper-tts, ffmpeg. Run: python tools/annex_assets/sfx200.py"""
import sys, io, wave, pathlib, subprocess
import numpy as np
sys.argv = [sys.argv[0], "none"]; HERE = pathlib.Path(__file__).parent; sys.path.insert(0, str(HERE))
import sfx189 as S
from sfx189 import R, T, Z, N, dec, room, save, put
rng = np.random.default_rng(200); S.rng = rng; S.A.rng = rng; S.A.B.rng = rng; U = rng.uniform
CB = HERE.parent.parent / "SCP - Containment Breach v1.3.11/SFX"
ph = lambda f, n: np.cumsum(f * np.ones(n)) / R
def cb(name, a=0, b=99): return np.frombuffer(subprocess.run(["ffmpeg", "-v", "error", "-i", str(CB / name), "-ac", "1", "-ar", str(R), "-f", "f32le", "-"], capture_output=True, check=True).stdout, np.float32).astype(float)[int(a * R):int(b * R)]
def slow(x, k): return np.interp(np.arange(0, len(x) - 1, k), np.arange(len(x)), x)          # k<1: slower and deeper
def norm(x): return x / (np.abs(x).max() + 1e-9)
_v = None
def say(text, pitch=1.0, length=1.35):
    global _v
    from piper import PiperVoice, SynthesisConfig
    if _v is None: _v = PiperVoice.load(str(HERE / "voices/en_US-joe-medium.onnx"))
    b = io.BytesIO()
    with wave.open(b, "wb") as w: _v.synthesize_wav(text, w, syn_config=SynthesisConfig(length_scale=length, noise_scale=.8, noise_w_scale=.9))
    b.seek(0); r = wave.open(b); x = np.frombuffer(r.readframes(r.getnframes()), np.int16) / 32768.0
    if len(x) < r.getframerate() * .25: raise SystemExit(f"nothing was spoken: {text}")
    return norm(slow(np.interp(np.arange(0, len(x), r.getframerate() / R), np.arange(len(x)), x), pitch))
def bands(x, W=2048, H=512):
    x = np.pad(x, W); w = np.hanning(W); return np.array([np.fft.rfft(x[i:i + W] * w) for i in range(0, len(x) - W, H)]), w, W, H, len(x)
def vocode(man, bug, n=30):
    """The insect's sound, given the loudness of the man's in each of n bands as it goes."""
    m, w, W, H, L = bands(man); b, *_ = bands(np.resize(bug, len(man))); f = np.fft.rfftfreq(W, 1 / R); e = np.geomspace(90, 9000, n + 1); out = np.zeros_like(b)
    for lo, hi in zip(e, e[1:]):
        k = (f >= lo) & (f < hi)
        if not k.any(): continue
        a = np.sqrt((np.abs(m[:, k]) ** 2).mean(1)); c = np.sqrt((np.abs(b[:, k]) ** 2).mean()) + 1e-9; out[:, k] = b[:, k] / c * a[:, None]
    y = np.zeros(L); [y.__setitem__(slice(i * H, i * H + W), y[i * H:i * H + W] + np.fft.irfft(o, W) * w) for i, o in enumerate(out)]; return norm(y[W:W + len(man)])
def wingbeat(L, f0=26, wob=5):
    """Big dry wings: a hard papery slap each beat, and the air it moves."""
    n = int(R * L); f = f0 + wob * np.interp(np.arange(n) / R, np.arange(0, L + .3, .23), rng.uniform(-1, 1, len(np.arange(0, L + .3, .23)))); p = ph(f, n) % 1; return norm(N(L, 500, 9000, -.2)[:n] * np.exp(-p * 7) + .8 * N(L, 60, 500, -.6)[:n] * np.sin(np.pi * p) ** 2 + .25 * np.sin(2 * np.pi * ph(f * 2, n)))
def rasp(L, f=4300, rate=46):
    """Leg on wing: a scraped comb, high and dry, that comes in runs."""
    n = int(R * L); q = np.arange(n) / R; p = ph(rate * (1 + .25 * np.sin(2 * np.pi * 1.7 * q)), n) % 1; return norm(np.sin(2 * np.pi * ph(f + 500 * np.sin(2 * np.pi * 3.1 * q), n)) * np.exp(-p * 5) + .7 * N(L, 2500, 9000)[:n] * np.exp(-p * 9))
def bug(L): n = int(R * L); q = np.arange(n) / R; buzz = np.sign(np.sin(2 * np.pi * ph(92 + 9 * np.sin(2 * np.pi * 5.3 * q), n))) * .5; return norm(buzz + .9 * wingbeat(L, 31)[:n] + .55 * rasp(L)[:n] + .3 * N(L, 200, 9000)[:n])
def wet(L, n, lo=300, hi=2600):
    x = Z(L)
    for _ in range(n): d = U(.02, .09); m = int(R * d); g = np.sin(2 * np.pi * ph(np.linspace(U(lo, hi), U(lo, hi) * .5, m), m)) * np.hanning(m); put(x, U(0, L - .12), U(.2, 1) * (g * .5 + N(d, 300, 4000)[:m] * np.hanning(m) * .6))
    return norm(x)
def crack(at_s, L=.6):
    x = Z(L)
    for a in at_s: put(x, a, U(.6, 1) * N(.03, 700, 7000) * dec(.03, .004)); put(x, a + .004, .7 * np.sin(2 * np.pi * U(170, 330) * T(.05)) * dec(.05, .012))
    return x
def both(man, k=.6, fold=1.4):
    """Him and it, saying the same thing. Not quite together."""
    man = np.concatenate([norm(man), np.zeros(int(.25 * R))]); L = len(man) / R + .05; b = vocode(man, bug(L)); y = (1 - k) * man + k * 1.15 * np.roll(b, int(.018 * R)); return np.tanh(fold * norm(y)) / np.tanh(fold)
def edge(x, a=.01, b=.08): n = len(x); q = np.arange(n) / R; return x * np.clip(q / a, 0, 1) * np.clip((n / R - q) / b, 0, 1)

# what it says when it says anything: a man, in pieces
WORDS = ["Don't... look at me.", "It was... so warm.", "Where are... my hands?", "I can hear... my wings.", "Please. Close it. Close it."]
for i, w in enumerate(WORDS):
    m = say(w, .84 - .03 * (i % 3), 1.55); m = m * (.82 + .18 * np.sin(2 * np.pi * ph(27, len(m)))); L = len(m) / R + 1.1; x = Z(L); put(x, .25, both(m, .5)); put(x, 0, .28 * rasp(.35) * np.hanning(int(R * .35))); put(x, L - .85, .34 * rasp(.6, 3700, 38) * np.hanning(int(R * .6))); put(x, 0, .12 * wet(L - .1, 9)); save(f"voice200_{i}.wav", room(edge(x), .22, .9), .72)
# breath: in through what's left of the nose, out through the wings
for i, (f, a, b, k) in enumerate((("SCP/106/Breathing.ogg", 0, 3, .8), ("SCP/049/0492Breath.ogg", 0, 3, .72), ("Character/D9341/breath1gas.ogg", 0, 3, .62))):
    m = slow(norm(cb(f, a, b)), k)[:int(3 * R)]; m = edge(m, .1, .4); x = Z(len(m) / R + .3); put(x, 0, both(m, .55, 1.8)); put(x, 0, .16 * wet(len(m) / R, 14)); put(x, len(m) / R * .55, .2 * rasp(.5, 3300, 30) * np.hanning(int(R * .5))); save(f"breath200_{i}.wav", room(x, .15, .6), .6)
# the scream: his, then its, by way of both
m = slow(norm(cb("Room/895Chamber/GuardScream2.ogg", 0, 2.6)), .8); a = say("Aaaah! Aaaaaah!", .95, 2.4); n = max(len(m), len(a)); m = np.pad(m, (0, n - len(m))) + .6 * np.pad(a, (0, n - len(a))); m = norm(m); L = n / R; b = vocode(m, .5 * bug(L)[:n] + rasp(L, 3900, 60)[:n]); q = np.linspace(0, 1, n); y = m * (1 - q) ** .7 + 1.1 * b * np.clip(q * 2.2, 0, 1); x = Z(L + 1.1); put(x, 0, np.tanh(2.2 * norm(y))); t = rasp(1.3, 5200, 70); put(x, L * .62, .6 * t * np.sin(np.pi * np.linspace(0, 1, len(t))) ** .6); put(x, L * .5, .4 * wingbeat(1.2, 30)[:int(1.2 * R)] * np.hanning(int(1.2 * R))); save("shriek200.wav", room(edge(x, .005, .3), .3, 1.6), .95)
# effort, when the blade comes down
for i, w in enumerate(("Hah!", "Ngh!")): m = say(w, .78, 1.1); x = Z(len(m) / R + .3); put(x, 0, both(m, .45, 2.4)); put(x, .02, .4 * wingbeat(.3, 40)[:int(.3 * R)] * np.hanning(int(.3 * R))); save(f"grunt200_{i}.wav", room(x, .12, .4), .8)
# wings with somebody humming in them (loops: whole beats, the ends laid over each other)
L = 3.0; n = int(R * L); o = int(.3 * R); m = say("Mmmmmmm. Mmmmmmmmmm.", .72, 3.4); m = np.resize(m[int(.15 * R):-int(.2 * R)], n + o); x = 1.0 * wingbeat(L + .3, 24, 3)[:n + o] + .5 * vocode(m, bug(L + .3))[:n + o] + .16 * m; k = np.linspace(0, 1, o); x[:o] = x[:o] * k + x[n:n + o] * (1 - k); save("wings200.wav", x[:n], .7)
# necks and shoulders that go back further than they should; clicks in the throat; feet: one a man's, bare and wet, one that's gone hard; a hand put down
for i in range(3): x = crack(np.sort(rng.uniform(.0, .3, 4 + i)), .6); put(x, 0, .2 * wet(.5, 4)); save(f"crack200_{i}.wav", room(x, .12, .4), .75)
for i in range(2): L = 1.5; x = Z(L); [put(x, a, U(.4, 1) * N(.012, 1000, 5200) * dec(.012, .003)) for a in np.cumsum(rng.uniform(.03, .09 + .05 * i, 18)) if a < 1.2]; g = slow(norm(cb("Character/D9341/Cough2.ogg", 0, .8)), .6)[:int(1.2 * R)]; put(x, .1, .35 * vocode(g, rasp(len(g) / R + .1, 2900, 24))); save(f"click200_{i}.wav", room(x, .2, .7), .55)
for i in range(4):
    x = Z(.4); hard = i % 2; put(x, 0, (.5 if hard else 1) * N(.16, 60, 500, -.5) * dec(.16, .03)); put(x, .004, (.3 if hard else .6) * wet(.12, 5, 200, 900))
    if hard: [put(x, a, .9 * N(.02, 1400, 8000) * dec(.02, .003)) for a in (0, .021, .037)]; put(x, .06, .25 * N(.2, 900, 4000)[:int(.2 * R)] * np.hanning(int(.2 * R)))
    save(f"step200_{i}.wav", room(x, .12, .3), .6)
for i in range(2): x = Z(.35); put(x, 0, .8 * N(.1, 90, 1100, -.4) * dec(.1, .02)); [put(x, .008 * k + U(0, .01), .6 * N(.016, 1800, 9000) * dec(.016, .003)) for k in range(4)]; save(f"hand200_{i}.wav", room(x, .1, .3), .5)
# the blade, in and out; and the tongue, at it
x = Z(1.3); put(x, 0, 1.0 * N(.3, 80, 1500, -.4) * dec(.3, .05)); put(x, .01, .6 * N(.1, 1800, 9000) * dec(.1, .02)); put(x, .05, .8 * wet(.5, 16, 200, 1500)); put(x, .62, .6 * N(.35, 300, 3500)[:int(.35 * R)] * np.hanning(int(.35 * R))); put(x, .6, .5 * wet(.5, 8)); save("claw200.wav", room(x, .15, .4), .85)
L = 4.0; n = int(R * L); q = np.arange(n) / R; g = np.clip(np.sin(2 * np.pi * 1.5 * q), 0, 1) ** 1.5; x = .8 * N(L, 250, 2200, -.3)[:n] * g * (.6 + .4 * np.sin(2 * np.pi * ph(31, n))) + .8 * wet(L, 46, 200, 1700)[:n] * (.3 + .7 * g); m = np.resize(slow(norm(cb("SCP/106/Breathing.ogg", 0, 3)), .8), n); x += .3 * vocode(m, bug(L))[:n]; save("feed200.wav", edge(x, .05, .05), .6)
# being born, in five: straining in the silk; the blade through it and along it; a man's first breath in years; the floor; and crying about it
L = 4.4; x = Z(L); q = T(L); [put(x, a, U(.4, .9) * N(.3, 1200, 6500)[:int(.3 * R)] * np.hanning(int(.3 * R)) * (np.abs(np.sin(2 * np.pi * ph(U(26, 44), int(.3 * R)))) ** 2)) for a in np.cumsum(rng.uniform(.25, .55, 11)) if a < 4]; put(x, 0, .5 * wet(L - .1, 44, 90, 700)); m = say("Mmmmh. Mmmmmmh. Mmmh!", .74, 2.2)[:int(3.9 * R)]; F = np.fft.rfft(m); f = np.fft.rfftfreq(len(m), 1 / R); m = norm(np.fft.irfft(F / (1 + (f / 420) ** 4), len(m))); put(x, .3, .9 * m); save("hatch200.wav", room(edge(x), .2, .8), .75)   # (he's behind the silk: muffled)
L = 2.6; x = Z(L); put(x, .3, 1.0 * N(.2, 500, 8000) * dec(.2, .03)); put(x, .3, .8 * N(.25, 60, 500, -.4) * dec(.25, .05)); d = int(1.15 * R); saw = np.abs(np.sin(2 * np.pi * ph(np.linspace(4, 7.5, d), d))); put(x, .5, .9 * N(1.15, 700, 8000)[:d] * saw ** 1.5 * (.5 + .5 * np.abs(np.sin(2 * np.pi * ph(np.linspace(60, 120, d), d))))); put(x, .5, .5 * wet(1.6, 26, 120, 1200)); put(x, 1.65, .8 * N(.6, 200, 5000, -.2) * dec(.6, .16)); save("rip200.wav", room(x, .2, .8), .9)
g = slow(norm(cb("Room/Intro/ClassD/Gasp.ogg", 0, 1.6)), .62); L = len(g) / R + 2.6; x = Z(L); put(x, 0, 1.0 * both(g, .3)); put(x, len(g) / R, .7 * both(slow(norm(cb("Character/D9341/Cough1.ogg", 0, 1.4)), .8), .4, 2)); put(x, .1, .3 * wet(L - .3, 22, 200, 1500)); save("gasp200.wav", room(edge(x), .25, 1), .85)
x = Z(1.6); put(x, 0, 1.1 * N(.4, 40, 700, -.5) * dec(.4, .07)); put(x, .01, .7 * N(.3, 700, 6000) * dec(.3, .05)); put(x, .03, .9 * wet(.9, 30, 120, 1300)); put(x, .02, .8 * crack([0, .05, .19, .33], .5)); save("fall200.wav", room(x, .22, .7), .95)
m = np.concatenate([say("Oh. Oohh. Ooohhh.", .8, 2.3), say("Uhh. Uhhh... huh... huh.", .86, 1.9)]); m = m * (.7 + .3 * np.sin(2 * np.pi * ph(6.5, len(m)))); x = Z(len(m) / R + .6); put(x, 0, both(m, .5, 1.8)); put(x, .2, .22 * wet(len(m) / R - .2, 18)); save("sob200.wav", room(edge(x), .25, 1), .75)
print("ok")
