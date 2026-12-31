"""Screams for people being killed, cut out of Containment Breach's own sounds (user 2026-12-30). Guards' screams (Room/895Chamber/GuardScream1-3) are used as they are."""
import subprocess, os
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
D = os.path.join(R, 'build/stage/SCP - Containment Breach v1.3.11/SFX'); O = os.path.join(R, 'game/assets/annex')
def cut(src, a, b, out, hp, fade, g):
    n = b - a
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', f'{D}/{src}.ogg', '-ac', '1', '-ar', '44100', '-af', f'atrim={a}:{b},asetpts=PTS-STARTPTS,highpass=f={hp}:p=2,highpass=f={hp}:p=2,afade=t=in:d=0.02,afade=t=out:st={n - fade}:d={fade},volume={g}dB,alimiter=limit=0.9:level=0', '-ar', '44100', '-c:a', 'pcm_s16le', f'{O}/{out}.wav'], check=True)
cut('Character/Scientist/EmilyScream', 1.4, 4.4, 'scream_f', 600, 0.9, 4)
cut('Character/Janitor/106Abduct', 2.75, 5.5, 'scream_m0', 300, 0.7, 9)
cut('SCP/914/PlayerDeath', 0.0, 0.62, 'scream_m1', 300, 0.2, -1)
