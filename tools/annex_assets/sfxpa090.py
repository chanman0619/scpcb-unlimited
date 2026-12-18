"""SCP-090's breach announcements (user 2026-12-17: "an annoucement on the pa will say what scps have been released
from their chambers"): the facility PA - a two-tone chime, then a calm synthetic voice through a ceiling speaker -
for each SCP the cube can let out. game/assets/annex/pa090_NNN.wav. Run: python tools/annex_assets/sfxpa090.py
"""
import os, subprocess, tempfile, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
SR = 22050
rng = np.random.default_rng(90)
DIGITS = "zero one two three four five six seven eight nine".split()
# the SCPs whose release the cube can trigger (annex modules that can breach, and CB's SCP-106)
NUMBERS = ["054", "058", "059", "088", "106"]


def speak(text, path):
    ps = ("Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; "
          "$s.SelectVoice('Microsoft Zira Desktop'); $s.Rate = -2; "
          f"$f = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo({SR}, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono); "
          f"$s.SetOutputToWaveFile('{path}', $f); $s.Speak('{text}'); $s.Dispose()")
    subprocess.run(["powershell", "-NoProfile", "-Command", ps], check=True)
    with wave.open(path) as w:
        return np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float32) / 32768


def bandpass(x, lo, hi):
    f = np.fft.rfft(x); fr = np.fft.rfftfreq(len(x), 1 / SR)
    g = np.clip((fr - lo * 0.7) / (lo * 0.3), 0, 1) * np.clip((hi * 1.3 - fr) / (hi * 0.3), 0, 1)
    return np.fft.irfft(f * g, len(x))


def chime():
    out = []
    for f in (784, 587):   # G5 down to D5, the PA's two tones
        t = np.arange(int(SR * 0.55)) / SR
        out.append((np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * f * 2 * t)) * np.exp(-t * 4.5) * 0.45)
    return np.concatenate(out + [np.zeros(int(SR * 0.3))])


def pa(v):
    """A ceiling speaker in a concrete corridor: narrow band, a little drive, a long slap-back off the walls."""
    v = bandpass(v, 280, 3600)
    v = np.tanh(v * 2.2) * 0.55
    rev = np.zeros(len(v) + int(SR * 1.2))
    for d, g in ((0.09, 0.32), (0.21, 0.2), (0.37, 0.12), (0.6, 0.06)):
        k = int(SR * d); rev[k:k + len(v)] += v * g
    rev[:len(v)] += v
    return rev + bandpass(rng.normal(0, 1, len(rev)), 300, 4000) * 0.008


def save(name, x):
    x = np.clip(x / max(1e-6, np.abs(x).max()) * 0.85, -1, 1)
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


with tempfile.TemporaryDirectory() as td:
    for n in NUMBERS:
        spoken = " ".join(DIGITS[int(c)] for c in n)
        text = f"Attention, all personnel. S C P, {spoken}, has been released from its containment chamber. All security personnel, respond. All other personnel, evacuate the area."
        v = speak(text, os.path.join(td, f"{n}.wav"))
        save(f"pa090_{n}.wav", np.concatenate([chime(), pa(v)]))
        print("wrote", f"pa090_{n}.wav")
