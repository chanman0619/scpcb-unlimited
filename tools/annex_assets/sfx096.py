"""SCP-096's panic music, re-cut for the ~60 s panic (user 2026-12-17: "the audio sorta doesnt match up with 60 seconds").
CB's Music/096Angered.ogg is 35.8 s and builds to its scream at ~28 s, where CB's 18 s panic ended. Writes:
  game/assets/annex/angered096_body.wav - 0..22 s of the original, then its crying section (4..22 s) repeated with crossfades
                                          to ~100 s; it loops (seam crossfaded) if the panic runs longer still
  game/assets/annex/angered096_tail.wav - 22 s to the end: the build to the scream (~6.5 s in) and the fade
Npc096 switches body -> tail 6.5 s before the charge, so the scream lands on it.
Run with plain python: python tools/annex_assets/sfx096.py
"""
import os, subprocess
import numpy as np
from sfx084 import save, SR, ROOT

src = os.path.join(ROOT, "SCP - Containment Breach v1.3.11", "SFX", "Music", "096Angered.ogg")
raw = subprocess.run(["ffmpeg", "-v", "error", "-i", src, "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"], capture_output=True, check=True).stdout
x = np.frombuffer(raw, np.int16).astype(np.float32) / 32768


def xfade(a, b, n):
    r = np.linspace(0, 1, n)
    return np.concatenate([a[:-n], a[-n:] * np.cos(r * np.pi / 2) + b[:n] * np.sin(r * np.pi / 2), b[n:]])


cut = int(22 * SR); body_loop = x[int(4 * SR):cut]; fade = int(1.5 * SR)
body = x[:cut]
while len(body) < 100 * SR: body = xfade(body, body_loop, fade)
# seamless wrap: crossfade the end into the loop's start
body = xfade(body, body_loop[:fade * 2], fade)[: -fade]
tail = x[cut - int(0.05 * SR):]
tail[:int(0.05 * SR)] *= np.linspace(0, 1, int(0.05 * SR))
save("angered096_body.wav", body)
save("angered096_tail.wav", tail)
print(f"sfx096 done: body {len(body) / SR:.1f} s, tail {len(tail) / SR:.1f} s")
