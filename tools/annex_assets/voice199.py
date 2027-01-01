"""SCP-199-3's radio reports: Mandarin, a high male voice, read plainly (no accent put on). Writes game/assets/annex/radio199_<name>.wav.
Voice: Piper zh_CN-chaowen-medium (dataset CC0). Needs: pip install "piper-tts[zh]", and the .onnx/.onnx.json in tools/annex_assets/voices from
https://huggingface.co/rhasspy/piper-voices/tree/main/zh/zh_CN/chaowen/medium
Run: python tools/annex_assets/voice199.py [names]"""
import sys, io, wave, pathlib
import numpy as np
HERE = pathlib.Path(__file__).parent; OUT = HERE.parent.parent / "game/assets/annex"; RATE = 1.16   # (played faster: higher)
LINES = {   # name: (Mandarin, what the subtitle in Scp199.cs says)
    "launch": ("发射成功。正在上升。", "Launch successful. Climbing."),
    "one": ("发现目标。一个人。", "Target found. One person."),
    "two": ("发现目标。两个人。", "Target found. Two people."),
    "many": ("发现目标。很多人。", "Target found. Many people."),
    "armed": ("目标有武器。保持距离。", "Target is armed. Keeping distance."),
    "unarmed": ("目标没有武器。", "Target is not armed."),
    "corridor": ("位置：走廊。", "Position: corridor."),
    "chamber": ("位置：收容室。", "Position: containment chamber."),
    "office": ("位置：办公室。", "Position: offices."),
    "follow": ("继续跟踪。", "Continuing to follow."),
    "flower": ("看到花。撤退。撤退。", "Flower sighted. Withdrawing. Withdrawing."),
    "nobody": ("没有发现目标。继续观察。", "No target. Continuing to observe."),
    "ripe": ("时间到了。再见，同志们。", "It is time. Goodbye, comrades."),
    "monster": ("这不是人。重复，这不是人。", "That is not a person. Repeat, that is not a person."),
}
def main():
    from piper import PiperVoice
    v = PiperVoice.load(str(HERE / "voices/zh_CN-chaowen-medium.onnx"))
    for n, (zh, _) in LINES.items():
        if sys.argv[1:] and n not in sys.argv[1:]: continue
        b = io.BytesIO()
        with wave.open(b, "wb") as w: v.synthesize_wav(zh, w)
        b.seek(0); r = wave.open(b); sr = r.getframerate(); x = np.frombuffer(r.readframes(r.getnframes()), np.int16) / 32768.0
        if len(x) < sr * .3: raise SystemExit(f"{n}: nothing was spoken")
        x = np.interp(np.arange(0, len(x), RATE), np.arange(len(x)), x)
        F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / sr); F *= 1 / (1 + (340 / np.maximum(f, 1)) ** 6) / (1 + (f / 3100) ** 8); x = np.tanh(2.6 * np.fft.irfft(F, len(x)) / np.abs(x).max())
        rng = np.random.default_rng(199); pad = int(.16 * sr); y = np.concatenate([np.zeros(pad), x, np.zeros(pad)]); h = rng.normal(size=len(y)); y = y * .8 + .035 * h; y[:pad // 2] += .22 * h[:pad // 2]; y[-pad // 2:] += .25 * h[-pad // 2:]
        y = y / np.abs(y).max() * .7; w = wave.open(str(OUT / f"radio199_{n}.wav"), "wb"); w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes((y * 32767).astype(np.int16).tobytes()); w.close(); print(n, round(len(y) / sr, 2), "s")
main()
