"""SCP-084's broadcasts for the Radio Transceiver's tower channel, and its room sounds.

Voices come from Windows' own speech synthesiser (System.Speech: Microsoft David / Zira, offline), then go through a
numbers-station chain: band-passed to an AM radio's 300-2800 Hz, a slow fading warble, clipped a little, a static bed
with crackle, and the tail smeared (the article: speech there arrives seconds after it was spoken).
Writes game/assets/annex/tower084_<name>.wav, static084.wav (a loop), reel084.wav (a tape deck), flicker084.wav.
Run with plain python on Windows: python tools/annex_assets/sfx084.py
"""
import os, subprocess, tempfile, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "game", "assets", "annex")
SR = 22050
rng = np.random.default_rng(84)

DIGITS = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"]
PHRASES = {
    "attn": ("Zira", "Attention. Attention."),
    "rollcall": ("David", "Roll call."),
    "sentry": ("David", "Sentry four. Respond."),
    "noanswer": ("David", "No answer."),
    "count": ("Zira", "Three hundred. And forty. Three."),
    "sameday": ("Zira", "It is still the same day here."),
    "field": ("David", "The tower is in the field. The tower is in the field."),
    "dontcome": ("Zira", "Do not come in."),
    "hearyou": ("Zira", "We can hear you."),
    "near": ("David", "Near."),
    "far": ("David", "Far."),
    "north": ("David", "North."),
    "south": ("David", "South."),
    "east": ("David", "East."),
    "west": ("David", "West."),
    "item": ("David", "Item."),
    "end": ("Zira", "End of message."),
}


def speak(voice, text, path, rate):
    ps = (f"Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; "
          f"$s.SelectVoice('Microsoft {voice} Desktop'); $s.Rate = {rate}; "
          f"$f = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo({SR}, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono); "
          f"$s.SetOutputToWaveFile('{path}', $f); $s.Speak('{text}'); $s.Dispose()")
    subprocess.run(["powershell", "-NoProfile", "-Command", ps], check=True)
    with wave.open(path) as w:
        return np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float32) / 32768


def bandpass(x, lo, hi):
    f = np.fft.rfft(x)
    fr = np.fft.rfftfreq(len(x), 1 / SR)
    g = np.clip((fr - lo * 0.7) / (lo * 0.3), 0, 1) * np.clip((hi * 1.3 - fr) / (hi * 0.3), 0, 1)
    return np.fft.irfft(f * g, len(x))


def static(n, level):
    s = rng.normal(0, 1, n)
    s = bandpass(s, 400, 5000) * level
    crack = (rng.random(n) < 0.0009) * rng.normal(0, 3, n)
    return s + bandpass(crack, 800, 6000) * level * 2


def radio(v):
    v = np.concatenate([np.zeros(int(SR * 0.25)), v, np.zeros(int(SR * 0.6))])
    t = np.arange(len(v)) / SR
    v = bandpass(v, 320, 2700)
    v *= 0.75 + 0.25 * np.sin(2 * np.pi * 0.7 * t + rng.random() * 6)       # fading
    v *= 1 + 0.08 * np.sin(2 * np.pi * 38 * t)                                  # a hum riding on it
    echo = np.zeros_like(v); d = int(SR * 0.42); echo[d:] = v[:-d] * 0.28       # the late, smeared speech
    v = np.tanh((v + echo) * 3.2) * 0.42
    return v + static(len(v), 0.035)


def save(name, x):
    x = np.clip(x, -1, 1)
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def main():
    tmp = tempfile.mkdtemp()
    p = os.path.join(tmp, "v.wav")
    for i, d in enumerate(DIGITS):
        save(f"tower084_d{i}.wav", radio(speak("David", d, p, -3)))
    for k, (voice, text) in PHRASES.items():
        save(f"tower084_{k}.wav", radio(speak(voice, text, p, -4)))
    # the bed between messages: 6 s of static with a carrier tone that drifts (loops cleanly: fade the ends together)
    n = SR * 6
    t = np.arange(n) / SR
    bed = static(n, 0.09) + 0.03 * np.sin(2 * np.pi * (1020 + 6 * np.sin(2 * np.pi * t / 6)) * t)
    f = int(SR * 0.3); bed[:f] = bed[:f] * np.linspace(0, 1, f) + bed[-f:] * np.linspace(1, 0, f); bed = bed[:-f]
    save("static084.wav", bed)
    # a reel-to-reel deck turning: motor hum, tape hiss, a soft periodic tick from the reel hub
    n = SR * 4; t = np.arange(n) / SR
    reel = 0.05 * np.sin(2 * np.pi * 60 * t) + 0.03 * np.sin(2 * np.pi * 120 * t) + bandpass(rng.normal(0, 1, n), 2000, 8000) * 0.02
    for k in np.arange(0, 4, 0.5):
        i = int(k * SR); reel[i:i + 200] += np.exp(-np.arange(200) / 30) * 0.15
    save("reel084.wav", reel)
    # 084-1's flicker: a stuttering, gated burst of static and a doubled low thump
    n = int(SR * 1.6); t = np.arange(n) / SR
    gate = (np.sin(2 * np.pi * 11 * t) > 0).astype(float) * np.exp(-t * 1.5)
    fl = static(n, 0.6) * gate + 0.5 * np.sin(2 * np.pi * 55 * t) * np.exp(-t * 6) + 0.4 * np.sin(2 * np.pi * 55 * (t - 0.3)) * np.exp(-np.clip(t - 0.3, 0, None) * 6) * (t > 0.3)
    save("flicker084.wav", fl * 0.8)
    print("wrote", len(DIGITS) + len(PHRASES) + 3, "files")


if __name__ == "__main__":
    main()
