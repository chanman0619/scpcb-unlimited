"""Summarise scpcb-d/spikes.log (written by SpikeRecorder): hitches per room, what dominated them, marks.
Usage: python tools/spikes_summary.py [spikes.log] [--last]   (--last: only the newest session)"""
import re, sys, collections, os

args = [a for a in sys.argv[1:] if not a.startswith("--")]
path = args[0] if args else os.path.join(os.path.dirname(__file__), "..", "spikes.log")
lines = open(path, encoding="utf-8", errors="replace").read().splitlines()
if "--last" in sys.argv:
    starts = [i for i, l in enumerate(lines) if l.startswith("=== session")]
    lines = lines[starts[-1]:] if starts else lines

hit = re.compile(r"t=([\d.]+)s (HITCH|LOW|MARK|STAT) (.*?) \| .*\broom (\S+) \(")
by_room = collections.defaultdict(list)
causes = collections.Counter()
tops = collections.Counter()
marks, lows = [], []
for l in lines:
    m = hit.search(l)
    if not m: continue
    t, kind, body, room = m.groups()
    if kind == "HITCH":
        ms = float(body.split("ms")[0])
        by_room[room].append(ms)
        parts = dict(re.findall(r"(proc|phys|rcpu|rgpu) ([\d.]+)", l))
        if parts:
            causes[max(parts, key=lambda k: float(parts[k]))] += 1
        if " GC gen" in l: causes["GC"] += 1
        if "shaders +" in l: causes["shader compile"] += 1
        tm = re.search(r"\| top (.*?) \|", l)
        if tm and tm.group(1) != "-":
            tops[tm.group(1).split(",")[0].rsplit(" ", 1)[0]] += 1
    elif kind == "LOW": lows.append((t, room, body[:160]))
    elif kind == "MARK": marks.append((t, room, body[:200]))

print(f"{sum(map(len, by_room.values()))} hitches, {len(lows)} low-fps seconds, {len(marks)} marks")
print("\nhitches by room (count, worst, median ms):")
for room, v in sorted(by_room.items(), key=lambda kv: -len(kv[1])):
    s = sorted(v); print(f"  {room:20} {len(v):4}  {s[-1]:7.1f}  {s[len(s)//2]:6.1f}")
print("\nlargest time bucket per hitch:", dict(causes.most_common()))
print("top script timer in hitches:", dict(tops.most_common(10)))
for name, rows in (("LOW", lows), ("MARK", marks)):
    if rows:
        print(f"\n{name}:")
        for t, room, body in rows[-20:]: print(f"  t={t}s {room}: {body}")
