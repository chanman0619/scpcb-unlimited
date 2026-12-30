using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// Which of the generator's tries a map came from (2026-12-29). Facility.GenerateLayout lays a map out several times and keeps the best;
/// the same seed always ends on the same one, so a reload or a save goes straight to it. Kept in user://maphints.txt under everything
/// the generator goes by, this very build included: another build looks for itself. --no-keep: always look.
/// </summary>
static class MapHints
{
    internal sealed record Try(int Attempt, int[]? Extra, (int, int)[] Avoid);
    const string List = "user://maphints.txt"; const int Max = 200;
    static readonly Dictionary<string, Try> _known = new(); static readonly List<string> _order = new(); static bool _read;
    static readonly object Lock = new();

    internal static string Key(string seed, int size, bool intro, IEnumerable<AnnexSpec>? annex)
    {
        ulong h = 1469598103934665603UL; if (annex != null) foreach (char c in string.Join(";", annex.Select(a => a.ToString()))) h = (h ^ c) * 1099511628211UL;
        return $"{typeof(MapHints).Module.ModuleVersionId:N}|{Uri.EscapeDataString(seed)}|{size}|{(intro ? 1 : 0)}|{MapGenerator.LayoutVersion}|{MapGenerator.MarginW}|{(MapGenerator.NoTramHubs ? 1 : 0)}|{(MapGenerator.MultiZoneDefault ? 1 : 0)}|{(MapGenerator.NoClusters ? 1 : 0)}|{h:x}";
    }

    internal static Try? Find(string key) { if (Facility.NoKeep) return null; lock (Lock) { Read(); return _known.GetValueOrDefault(key); } }

    internal static void Keep(string key, Try t)
    {
        if (Facility.NoKeep) return;
        lock (Lock)
        {
            Read(); if (_known.TryAdd(key, t)) _order.Add(key); else return;
            string build = key[..key.IndexOf('|')];
            _order.RemoveAll(k => !k.StartsWith(build, StringComparison.Ordinal) && _known.Remove(k)); while (_order.Count > Max) { _known.Remove(_order[0]); _order.RemoveAt(0); }
            try { File.WriteAllLines(ProjectSettings.GlobalizePath(List), _order.Select(k => $"{k} {_known[k].Attempt} {(_known[k].Extra is { } e ? string.Join(",", e) : "-")} {(_known[k].Avoid.Length > 0 ? string.Join(",", _known[k].Avoid.Select(a => $"{a.Item1}:{a.Item2}")) : "-")}")); }
            catch (Exception) { }   // (another game writing it: found again next time)
        }
    }

    static void Read()
    {
        if (_read) return; _read = true;
        try
        {
            var f = ProjectSettings.GlobalizePath(List); if (!File.Exists(f)) return;
            foreach (var l in File.ReadAllLines(f))
            {
                var p = l.Split(' '); if (p.Length != 4) continue;
                var t = new Try(int.Parse(p[1]), p[2] == "-" ? null : p[2].Split(',').Select(int.Parse).ToArray(), p[3] == "-" ? Array.Empty<(int, int)>() : p[3].Split(',').Select(a => a.Split(':')).Select(a => (int.Parse(a[0]), int.Parse(a[1]))).ToArray());
                if (_known.TryAdd(p[0], t)) _order.Add(p[0]);
            }
        }
        catch (Exception) { }
    }
}
