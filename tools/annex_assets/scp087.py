"""SCP-087 "The Stairwell" art and sounds (game/assets/annex/).

Textures:
  face087.png     SCP-087-1: a pale, gaunt human face lit from above, with nothing in it: smooth skinned-over
                  sockets, a nose with no nostrils, a seam for a mouth; soft-edged on transparency (a billboard).
  face087b.png    the same face up close: the sockets and the seam sunk deeper and darker.
  foam087.png     grey acoustic foam (egg-crate pyramids), tiling: the lining behind the JANITORIAL door.
  residue087.png  a dark brown residue splash with dried drips (landing 17), alpha.
  gouge087.png    the glass-smooth gouge (landing 51): a long hollow, glossy dark, alpha-edged.
Sounds:
  cry087.wav      a child crying, far below (SCP-096's sobbing loop from CB, pitched up, filtered thin and put
                  down a long concrete shaft; loops seamlessly).
  knock087.wav    three heavy knocks on a foam-lined steel door, muffled.
  jerk087.wav     the face lurching closer: a dry scrape and a low thump.
  clunk087.wav    the release solenoid dropping out: a heavy electromechanical clunk.
  hum087.wav      the release panel's mains hum (loops).
  drone087.wav    the silence while the face is out: sub-bass pressure and a slow out-breath of air (loops).
Run: python tools/annex_assets/scp087.py
"""
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).parent
OUT = Path(sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith("-") else HERE / "../../game/assets/annex")
CB = HERE / "../../SCP - Containment Breach v1.3.11"
SR = 44100
rng = np.random.default_rng(87)


# ------------------------------------------------------------------ textures

def lowfreq(n, scale, seed):
    r = np.random.default_rng(seed)
    g = r.normal(0, 1, (n // scale + 2, n // scale + 2)).astype(np.float32)
    im = Image.fromarray(((g - g.min()) / (g.max() - g.min()) * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC)
    return np.asarray(im, np.float32) / 255 - 0.5


def face_height(n, deep):
    """SCP-087-1 as a height field: a long gaunt human face with nothing in it (user 2026-12-17: "more spooky").
    The article: no mouth, no pupils, no nostrils. Shallow smooth sockets where eyes should be, skinned over; a nose
    ridge with no openings; the mouth only a faint seam. 'deep' sinks the sockets and the seam for the close-up."""
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32) / n
    xx = xx + 0.02 * lowfreq(n, 64, 3)
    yy = yy + 0.018 * lowfreq(n, 64, 4)
    ox, oy = (xx - 0.5) / 0.25, (yy - 0.53) / 0.43
    d = np.sqrt(ox ** 2 + oy ** 2)
    h = np.sqrt(np.clip(1 - d ** 2, 0, 1))                                     # the head, an egg
    g = lambda cx, cy, rx, ry: np.exp(-(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2))
    h += 0.16 * g(0.5, 0.36, 0.2, 0.035)                                         # brow ridge
    h += 0.12 * (g(0.375, 0.53, 0.06, 0.045) + g(0.625, 0.53, 0.06, 0.045))     # cheekbones
    h -= 0.1 * (g(0.36, 0.63, 0.05, 0.08) + g(0.64, 0.63, 0.05, 0.08))           # hollow cheeks
    h += 0.22 * g(0.5, 0.5, 0.022, 0.1) + 0.1 * g(0.5, 0.585, 0.04, 0.025)       # the nose: a ridge and a tip, no holes
    h += 0.12 * g(0.5, 0.86, 0.09, 0.05)                                         # chin
    sock = 0.2 + 0.12 * deep
    h -= sock * (g(0.40, 0.435, 0.055, 0.04) + g(0.605, 0.44, 0.052, 0.042))     # sockets, skinned over
    h -= (0.03 + 0.05 * deep) * g(0.505, 0.71, 0.075, 0.006)                     # the seam where a mouth should be
    h += 0.012 * lowfreq(n, 10, 9)                                               # skin, lumpy
    socks = g(0.40, 0.44, 0.06, 0.048) + g(0.605, 0.445, 0.057, 0.05)
    return h, d, xx, yy, socks


def face_img(deep):
    n = 512
    h, d, xx, yy, socks = face_height(n, deep)
    gy, gx = np.gradient(h * 60)
    nrm = np.dstack([-gx, -gy, np.ones_like(h)])
    nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    L = np.array([0.0, -0.75, 0.66]); L /= np.linalg.norm(L)                     # the light from above, a little in front
    lit = np.clip((nrm * L).sum(2), 0, 1)
    v = 0.08 + 0.95 * lit ** 1.6
    v *= np.clip(h * 1.6, 0, 1) ** 0.5                                           # cavities darker (a cheap occlusion)
    v *= 1 + 0.2 * lowfreq(n, 20, 5)                                             # blotched
    v *= 1 - (0.55 + 0.35 * deep) * np.clip(socks, 0, 1)                         # the sockets in shadow, blacker up close
    v *= 1 - 0.6 * deep * np.exp(-(((xx - 0.505) / 0.07) ** 2 + ((yy - 0.712) / 0.008) ** 2))   # the seam, darker up close
    # a few veins under the skin, only round the sockets and up the temples
    near = np.clip(sum(np.exp(-(((xx - cx) / 0.11) ** 2 + ((yy - 0.42) / 0.12) ** 2)) for cx in (0.38, 0.62)), 0, 1)
    vein = (np.abs(lowfreq(n, 12, 11)) < 0.008) & (near > 0.45)
    rgb = np.stack([v * 0.86, v * 0.86, v * 0.84], -1)
    rgb[vein] *= np.array([0.82, 0.85, 0.92])
    rgb += rng.normal(0, 0.02, rgb.shape).astype(np.float32)
    a = np.clip((1.0 - d) * 2.6, 0, 1) ** 1.2
    a *= np.clip(1.25 - (yy - 0.75) * 3.5, 0, 1)                                 # the jaw sinks into the dark
    im = Image.fromarray((np.clip(np.dstack([rgb, a]), 0, 1) * 255).astype(np.uint8), "RGBA").filter(ImageFilter.GaussianBlur(0.9))
    return im


def face():
    face_img(0).save(OUT / "face087.png")
    face_img(1).save(OUT / "face087b.png")   # close: the sockets and the seam sunk deeper


def drone():
    """drone087.wav: the silence when the face is out - a sub-bass pressure, a slow uneven breath of air (loops)."""
    t = np.arange(int(SR * 8)) / SR
    x = 0.35 * np.sin(2 * np.pi * 38 * t) * (0.6 + 0.4 * np.sin(2 * np.pi * 0.125 * t))
    x += 0.2 * np.sin(2 * np.pi * 57.3 * t + 0.6 * np.sin(2 * np.pi * 0.25 * t))
    air = rng.normal(0, 1, t.size)
    k = np.ones(300) / 300
    air = np.convolve(air, k, "same") * 4
    breath = np.clip(np.sin(2 * np.pi * 0.25 * t) , 0, 1) ** 3                  # in-out every 4 s, the out-breath only
    x += 0.35 * air * breath
    fade = np.minimum(1, np.minimum(t, t[-1] - t) / 0.05)
    x = np.clip(x * fade * 0.7, -1, 1)
    with wave.open(str(OUT / "drone087.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32000).astype(np.int16).tobytes())


def foam():
    """Acoustic wedge foam: rows of pyramids, lit from the upper left, crisp ridges, a little grain."""
    n = 256
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32) / n * 8      # 8 x 8 pyramids a tile
    fx, fy = xx % 1 - 0.5, yy % 1 - 0.5
    # which face of the pyramid each texel is on, and how that face is lit
    left, top = fx < -np.abs(fy), fy < -np.abs(fx)
    right, bottom = fx > np.abs(fy), fy > np.abs(fx)
    shade = np.full(fx.shape, 0.55, np.float32)
    shade[left] = 0.78; shade[top] = 0.7; shade[right] = 0.38; shade[bottom] = 0.3
    shade *= 0.75 + 0.5 * (np.maximum(np.abs(fx), np.abs(fy)))   # darker toward the valleys
    shade += rng.normal(0, 0.04, shade.shape)
    g = np.clip(0.06 + 0.32 * shade, 0, 1)
    Image.fromarray((np.dstack([g, g, g * 1.05]) * 255).clip(0, 255).astype(np.uint8), "RGB").save(OUT / "foam087.png")


def residue():
    n = 512
    im = Image.new("L", (n, n), 0)
    d = ImageDraw.Draw(im)
    for _ in range(36):
        r = rng.uniform(10, 70)
        x, y = rng.normal(n / 2, 70), rng.normal(n / 2, 55)
        d.ellipse((x - r, y - r * rng.uniform(0.5, 1), x + r, y + r * rng.uniform(0.5, 1)), fill=int(rng.uniform(150, 255)))
    for _ in range(14):   # flung drips
        a = rng.uniform(0, 2 * np.pi)
        l = rng.uniform(90, 220)
        x0, y0 = n / 2, n / 2
        for k in range(20):
            t = k / 20
            x, y = x0 + np.cos(a) * l * t, y0 + np.sin(a) * l * t
            r = 9 * (1 - t) + 2
            d.ellipse((x - r, y - r, x + r, y + r), fill=200)
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(3)), np.float32) / 255
    a = np.clip(a * 1.2, 0, 0.92)
    tone = 0.75 + 0.25 * rng.random(a.shape)
    rgb = np.stack([0.36 * tone, 0.2 * tone, 0.11 * tone], -1)
    Image.fromarray((np.dstack([rgb, a]) * 255).astype(np.uint8), "RGBA").save(OUT / "residue087.png")


def gouge():
    w, h = 1024, 256
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xx / w - 0.5, (yy / h - 0.5) * 2
    width = np.clip(1 - (2 * u) ** 4, 0, 1)   # tapers at both ends
    q = np.abs(v) / np.maximum(width, 1e-3)
    a = np.clip((1 - q) * 3, 0, 1) * (width > 0.02) * 0.9
    # inside the hollow: dark, with a bright smooth highlight running along one lip (glass-smooth)
    hl = np.exp(-((v + 0.45 * width) / 0.10) ** 2)
    val = 0.42 + 0.1 * v + 0.45 * hl      # worn to a polish: paler than the concrete round it, one bright lip
    rgb = np.stack([val, val, val * 1.05], -1)
    Image.fromarray((np.dstack([rgb, a]) * 255).clip(0, 255).astype(np.uint8), "RGBA").save(OUT / "gouge087.png")


# ------------------------------------------------------------------ sounds

def bandpass(x, lo, hi):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    g = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * g, len(x))


def write(name, x, peak=0.85):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def decode(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.int16).astype(np.float32) / 32768


def shaft_reverb(x, tail=3.0, seed=1):
    """A long concrete stairwell: sparse early echoes, then a dark exponential tail."""
    r = np.random.default_rng(seed)
    n = int(tail * SR)
    ir = r.normal(0, 1, n) * np.exp(-np.arange(n) / (0.9 * SR))
    ir = bandpass(ir, 120, 1800)
    for d in (0.031, 0.067, 0.112, 0.19, 0.27):
        ir[int(d * SR)] += 6
    ir /= np.abs(ir).sum() / 40
    y = np.fft.irfft(np.fft.rfft(x, len(x) + n) * np.fft.rfft(ir, len(x) + n), len(x) + n)
    return y


def cry():
    src = decode(CB / "SFX/Music/096.ogg")
    src = src[: int(24 * SR)]
    # up about five semitones (a child's voice), by resampling
    k = 1.34
    idx = np.arange(0, len(src) - 1, k)
    x = np.interp(idx, np.arange(len(src)), src)
    x = bandpass(x, 350, 2600)
    wet = shaft_reverb(x, 3.0)
    y = 0.35 * np.pad(x, (0, len(wet) - len(x))) + wet
    # seamless loop: fold the reverb tail back onto the start
    L = len(x)
    out = y[:L].copy()
    out[: len(y) - L] += y[L:]
    fade = int(0.5 * SR)
    out[:fade] *= np.linspace(0.6, 1, fade)
    write("cry087.wav", out, 0.8)


def thud(t, f0, dec, noise=0.3):
    env = np.exp(-t / dec)
    return (np.sin(2 * np.pi * f0 * t * (1 - 0.3 * t)) + noise * rng.normal(0, 1, len(t))) * env


def knock():
    out = np.zeros(int(3.0 * SR))
    for k, at in enumerate((0.15, 0.62, 1.05)):
        t = np.arange(int(0.6 * SR)) / SR
        s = thud(t, 70 + 6 * k, 0.07, 0.5)
        s = bandpass(s, 40, 600)        # through the foam: the knuckle's click is gone
        i = int(at * SR)
        out[i:i + len(s)] += s * (1 - 0.1 * k)
    write("knock087.wav", shaft_reverb(out, 1.2, 3)[: len(out) + int(0.8 * SR)])


def jerk():
    t = np.arange(int(0.9 * SR)) / SR
    scrape = bandpass(rng.normal(0, 1, len(t)), 900, 5000) * np.exp(-t / 0.08) * (t < 0.25)
    low = thud(t, 48, 0.25, 0.2)
    write("jerk087.wav", shaft_reverb(0.6 * scrape + low, 1.5, 4)[: int(1.8 * SR)])


def clunk():
    t = np.arange(int(1.2 * SR)) / SR
    hit = thud(t, 95, 0.05, 0.9) + 0.5 * thud(t, 210, 0.02, 0.6)
    ring = np.sin(2 * np.pi * 620 * t) * np.exp(-t / 0.18) * 0.15
    hum = np.sin(2 * np.pi * 50 * t) * np.exp(-t / 0.4) * 0.3 * (t > 0.02)
    write("clunk087.wav", bandpass(hit + ring + hum, 40, 6000))


def hum():
    t = np.arange(int(2.0 * SR)) / SR   # 2 s: whole cycles of 50 Hz, loops cleanly
    x = np.sin(2 * np.pi * 50 * t) + 0.5 * np.sin(2 * np.pi * 100 * t) + 0.25 * np.sin(2 * np.pi * 150 * t)
    x += 0.08 * np.sign(np.sin(2 * np.pi * 100 * t))
    write("hum087.wav", x, 0.5)


if __name__ == "__main__":
    face(); foam(); residue(); gouge()
    if "--tex" not in sys.argv:
        cry(); knock(); jerk(); clunk(); hum()
    print("ok")
