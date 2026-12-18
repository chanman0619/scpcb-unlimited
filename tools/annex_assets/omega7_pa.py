"""Omega-7 "Pandora's Box" intercom announcements (game/assets/annex/), in the manner of CB's Nine-Tailed Fox
announcement (SFX/Character/MTF/Announc.ogg): a man's voice over the facility PA, through a radio.

  omega7_announc.ogg  the task force entering the facility (user 2026-12-16: "there should be an announcement over the
                      pa system just like ntf nine tailed fox has")
  omega7_lost.ogg     the asset (Able) off the leash: his collar's control lost

The voice: Piper (offline neural speech, pip install piper-tts) with the "joe" voice (en_US-joe-medium, dataset CC0),
in tools/annex_assets/voices/ (downloaded on first run) - not Windows' robotic "Microsoft David" (user 2026-12-16:
"less robotic and sounding like David").
The radio (user 2026-12-16: "the radio noise ... should be as the pa is speaking, not just background noise"): the
voice cut to a radio's band and overdriven, the static and crackle riding on it - loud while he speaks, falling back to
a thin hiss between phrases, as CB's NTF transmission does - then the hall's echo; opening on a radio key-up (click and squelch) and
closing on NTF's own fade. Needs ffmpeg on PATH.

Run: python tools/annex_assets/omega7_pa.py
"""
import os
import subprocess
import sys
import tempfile
import urllib.request
import wave
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
OUT = ROOT / "game" / "assets" / "annex"
NTF = ROOT / "SCP - Containment Breach v1.3.11" / "SFX" / "Character" / "MTF" / "Announc.ogg"
VOICES = HERE / "voices"
VOICE = "en_US-joe-medium"
VOICE_URL = "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/joe/medium/" + VOICE
SR = 44100
rng = np.random.default_rng(7)

LINES = {
    "omega7_announc": (
        "Mobile Task Force Unit Omega-Seven, designated Pandora's Box, has entered the facility. "
        "All personnel are to clear the unit's path and remain where they are. "
        "Do not engage, and do not obstruct the unit. "
        "Class-D personnel and uncontained anomalies will be neutralized on sight."
    ),
    "omega7_lost": (
        "Attention all personnel. Omega-Seven has lost control of its asset. "
        "Evacuate the area immediately. This is not a drill."
    ),
}

# NTF's announcement closes on its hiss dying away (ours ends on that); its voice starts at once (user 2026-12-16: the
# first 1.9 s carried NTF's own "Mobile..."), so the key-up at the start is our own (keyup())
OUTRO = 24.65


def model():
    VOICES.mkdir(exist_ok=True)
    for ext in (".onnx", ".onnx.json"):
        p = VOICES / (VOICE + ext)
        if not p.exists():
            print("downloading", p.name)
            urllib.request.urlretrieve(VOICE_URL + ext, p)
    return VOICES / (VOICE + ".onnx")


def ffmpeg(*args):
    subprocess.run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", *args], check=True)


def read(path):
    with wave.open(str(path)) as w:
        x = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float32) / 32768
        return x.reshape(-1, w.getnchannels()).mean(1)


def write(path, x):
    s = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(s.tobytes())


def band(x, lo, hi):
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    spec[(f < lo) | (f > hi)] = 0
    return np.fft.irfft(spec, len(x))


def smooth(x, sec):
    n = max(1, int(sec * SR))
    return np.convolve(x, np.ones(n) / n, mode="same")


def radio(v):
    """The voice through a radio onto the PA: the static and crackle follow his loudness."""
    v = v / (np.abs(v).max() + 1e-9)
    env = np.sqrt(smooth(v * v, 0.03))
    hold = np.sqrt(smooth(v * v, 0.35))                       # the phrase, gaps between words bridged
    hold = hold / (hold.max() + 1e-9)
    env = env / (env.max() + 1e-9)
    talk = np.clip(np.maximum(env * 1.6, hold * 2.2), 0, 1)  # 0 between sentences, 1 through a phrase
    # overdriven: the radio's soft clipping, a touch of its harshness
    drive = np.tanh(v * 3.2) / np.tanh(3.2)
    v = 0.45 * v + 0.55 * drive
    n = len(v)
    # static riding on the voice (a band of hiss, louder as he talks) and a thin bed of it in the gaps
    hiss = band(rng.standard_normal(n), 400, 14000)
    hiss /= np.abs(hiss).max() + 1e-9
    static = hiss * (0.035 + 0.22 * talk) * (1 + 0.3 * np.sin(2 * np.pi * 0.9 * np.arange(n) / SR))
    # crackle: clicks whose rate follows his loudness (a few a second in the gaps, hundreds as he speaks)
    rate = (6 + 520 * talk) / SR
    clicks = (rng.random(n) < rate) * rng.standard_normal(n)
    crackle = band(clicks, 1500, 9000)
    crackle /= np.abs(crackle).max() + 1e-9
    crackle *= 0.28
    # the transmission's own buzz under the voice (a faint hum on the line while keyed)
    t = np.arange(n) / SR
    hum = (np.sin(2 * np.pi * 120 * t) * 0.6 + np.sin(2 * np.pi * 240 * t) * 0.3) * 0.02 * (0.4 + talk)
    return v + static + crackle + hum


def keyup():
    """The radio keying up: a click, a burst of squelch, settling to the hiss the voice rides on."""
    n = int(0.75 * SR)
    t = np.arange(n) / SR
    click = np.zeros(n)
    click[int(0.04 * SR):int(0.04 * SR) + 60] = np.hanning(60) * 0.9
    burst = band(rng.standard_normal(n), 700, 7000)
    burst /= np.abs(burst).max() + 1e-9
    env = np.where(t < 0.05, 0, np.exp(-(t - 0.05) / 0.09)) * 0.55 + np.where(t < 0.05, 0, 0.035)
    crack = band((rng.random(n) < 40 / SR) * rng.standard_normal(n), 1500, 9000)
    crack /= np.abs(crack).max() + 1e-9
    return click + burst * env + crack * 0.12 * (t > 0.05)


def make(name, text, onnx):
    with tempfile.TemporaryDirectory() as tmp:
        raw = os.path.join(tmp, "raw.wav")
        subprocess.run([sys.executable, "-m", "piper", "-m", str(onnx), "-f", raw, "--length-scale", "1.08", "--sentence-silence", "0.3"],
                       input=text.encode(), check=True, capture_output=True)
        # the voice in the radio's band, levelled
        voice = os.path.join(tmp, "voice.wav")
        ffmpeg("-i", raw, "-af", "aresample=44100,highpass=f=480,highpass=f=480,equalizer=f=2200:t=q:w=1.1:g=7,lowpass=f=4600,acompressor=threshold=0.1:ratio=5:attack=4:release=100,"
               "apad=pad_dur=0.5", "-ac", "1", "-ar", str(SR), voice)
        body = os.path.join(tmp, "body.wav")
        write(body, np.concatenate([keyup(), radio(read(voice))]) * 0.7)
        out = OUT / f"{name}.ogg"
        filt = (f"[0:a]atrim=start={OUTRO},asetpts=PTS-STARTPTS,aformat=channel_layouts=stereo:sample_rates=44100[out];"
                "[1:a]aecho=0.85:0.45:110|240:0.26|0.1,lowpass=f=15000:p=2,lowpass=f=15000:p=2,lowpass=f=15200:p=2,"
                "loudnorm=I=-17:TP=-1.5,aresample=44100,aformat=channel_layouts=stereo:sample_rates=44100[b];"
                "[b][out]concat=n=2:v=0:a=1[o]")
        ffmpeg("-i", str(NTF), "-i", body, "-filter_complex", filt, "-map", "[o]", "-c:a", "libvorbis", "-q:a", "5", str(out))
        print("wrote", out)


if __name__ == "__main__":
    onnx = model()
    for k, v in LINES.items():
        make(k, v, onnx)
