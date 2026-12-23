using System.Collections.Generic;
using Godot;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// Co-op (user 2026-12-21: "a joiner's health and debuffs stay with just them"): what the annex SCPs have done to a
/// player is each player's own. The modules keep it in plain fields (AnnexModule.PerPlayer, by default their
/// Afflictions); this keeps a copy of those fields for every player and puts the right one in them whenever the code
/// starts working for another player (Players.FocusChanged) - so every line that reads _inf, FootLost or Paranoia reads
/// the focused player's. Host only (a joined player's machine runs no annex code); single-player never swaps.
/// </summary>
public static class AnnexAfflictions
{
    const System.Reflection.BindingFlags AnyField = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
        | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    sealed record Slot(System.Reflection.FieldInfo F, object? Target, object? Clean, string Name);
    static readonly List<Slot> _slots = new();
    static readonly Dictionary<PlayerController, object?[]> _store = new();
    static PlayerController? _live;
    public static bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--afflog") >= 0;
    public static int Swaps;
    public static long SwapTicks;   // Stopwatch ticks spent swapping (test: --netaffl)
    public static int Slots => _slots.Count;

    /// <summary>Static fields whose clean value isn't the type's default.</summary>
    static readonly Dictionary<string, object> CleanStatic = new() { ["Scp078.Exposed"] = -1f, ["Scp092.Effect"] = -1, ["Scp113.T"] = -1f, ["Scp113.Since"] = 9999f, ["Scp104._whisperT"] = (float)(70 * 30) };
    /// <summary>Global per-player statics outside any module's list (the HUD reads them).</summary>
    static readonly (System.Type t, string f)[] Extra = { (typeof(Scp053), nameof(Scp053.Level)), (typeof(Scp059), nameof(Scp059.Radiation)) };

    /// <summary>A new annex (after its modules are made, before a load fills them): the fields to keep apart, and what
    /// a player who's never met these SCPs has in them.</summary>
    public static void Register(Annex a)
    {
        _slots.Clear(); _store.Clear(); _live = Players.Local; Swaps = 0; _clean = null;
        var seen = new HashSet<System.Reflection.FieldInfo>();
        void Add(System.Type t, object? target, string name)
        {
            if (t.GetField(name, AnyField) is not { } f) { GD.PushWarning($"[afflict] {t.Name} has no field {name}"); return; }
            if (!seen.Add(f)) return;
            if (f.IsStatic) target = null;
            object? clean = f.IsStatic
                ? (CleanStatic.TryGetValue($"{t.Name}.{name}", out var c) ? c : f.FieldType.IsValueType ? System.Activator.CreateInstance(f.FieldType) : null)
                : f.GetValue(target);
            _slots.Add(new Slot(f, target, clean, $"{t.Name}.{name}"));
        }
        foreach (var m in a.Modules)
            foreach (var name in m.PerPlayer) Add(m.GetType(), m, name);
        foreach (var (t, f) in Extra) Add(t, null, f);
        _keepAll = null; _putAll = null;
        if (ScpcbD.Net.CoopNet.Active) Compile();   // on the loading screen, not at the first swap
        if (Log) GD.Print($"[afflict] {_slots.Count} per-player fields: {string.Join(", ", _slots.ConvertAll(s => s.Name))}");
    }

    // The swap itself as one compiled method each way (perf 2026-12-22: the host swaps thousands of times a second, and
    // through reflection that was 6% of its time). Null: not compiled yet. Read-only fields still go through reflection.
    static System.Action<object?[], object?[]>? _keepAll, _putAll;
    static object?[] _targets = System.Array.Empty<object?>();
    static void Compile()
    {
        _targets = _slots.ConvertAll(s => s.Target).ToArray();
        var tg = System.Linq.Expressions.Expression.Parameter(typeof(object?[])); var v = System.Linq.Expressions.Expression.Parameter(typeof(object?[]));
        var keep = new List<System.Linq.Expressions.Expression>(); var put = new List<System.Linq.Expressions.Expression>();
        for (int i = 0; i < _slots.Count; i++)
        {
            var f = _slots[i].F; var ix = System.Linq.Expressions.Expression.Constant(i);
            var at = System.Linq.Expressions.Expression.ArrayAccess(v, ix);
            var field = System.Linq.Expressions.Expression.Field(f.IsStatic ? null : System.Linq.Expressions.Expression.Convert(System.Linq.Expressions.Expression.ArrayIndex(tg, ix), f.DeclaringType!), f);
            keep.Add(System.Linq.Expressions.Expression.Assign(at, System.Linq.Expressions.Expression.Convert(field, typeof(object))));
            if (!f.IsInitOnly) { put.Add(System.Linq.Expressions.Expression.Assign(field, System.Linq.Expressions.Expression.Convert(at, f.FieldType))); continue; }
            var slot = _slots[i];
            System.Action<object?> slow = x => slot.F.SetValue(slot.Target, x);
            put.Add(System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(slow), at));
        }
        keep.Add(System.Linq.Expressions.Expression.Empty()); put.Add(System.Linq.Expressions.Expression.Empty());
        _keepAll = System.Linq.Expressions.Expression.Lambda<System.Action<object?[], object?[]>>(System.Linq.Expressions.Expression.Block(keep), tg, v).Compile();
        _putAll = System.Linq.Expressions.Expression.Lambda<System.Action<object?[], object?[]>>(System.Linq.Expressions.Expression.Block(put), tg, v).Compile();
    }

    public static void Clear() { _slots.Clear(); _store.Clear(); _live = null; _keepAll = _putAll = null; _targets = System.Array.Empty<object?>(); _clean = null; }
    static object?[]? _clean;

    static bool On => _slots.Count > 0 && Players.All.Count > 1 && !ScpcbD.Game.GameRoot.NetPuppet;

    /// <summary>Puts <paramref name="p"/>'s afflictions in the fields (keeping whoever's were there).</summary>
    public static void SwitchTo(PlayerController? p)
    {
        if (p == null || p == _live || !On) return;
        if (_keepAll == null) Compile();
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_live != null && GodotObject.IsInstanceValid(_live))
        {
            if (!_store.TryGetValue(_live, out var keep)) _store[_live] = keep = new object?[_slots.Count];
            _keepAll!(_targets, keep);
        }
        _store.TryGetValue(p, out var vals);
        _putAll!(_targets, vals ?? (_clean ??= _slots.ConvertAll(s => s.Clean).ToArray()));
        _live = p;
        Swaps++;
        SwapTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
    }

    /// <summary>A save keeps the local player's (the host's) afflictions.</summary>
    public static System.IDisposable AsLocal()
    {
        var was = _live;
        SwitchTo(Players.Local);
        return new Back(was);
    }
    sealed class Back(PlayerController? to) : System.IDisposable { public void Dispose() => SwitchTo(Players.Focus ?? to); }

    /// <summary>A player who left: their copy goes.</summary>
    public static void Forget(PlayerController p) { if (p == _live) SwitchTo(Players.Local); _store.Remove(p); }

    // ---------------------------------------------------------------- co-op saves

    static readonly System.Text.Json.JsonSerializerOptions Json = new() { IncludeFields = true };

    /// <summary>Plain values only (numbers, flags, text, enums and lists of them): a reference to a node or a
    /// module's object isn't a player's affliction to keep.</summary>
    static bool Plain(System.Type t)
    {
        if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)) return true;
        if (t.IsArray) return Plain(t.GetElementType()!);
        if (t.IsGenericType && t.GetGenericTypeDefinition() is var g
            && (g == typeof(List<>) || g == typeof(HashSet<>) || g == typeof(System.Nullable<>))) return Plain(t.GetGenericArguments()[0]);
        return false;
    }

    /// <summary>A co-op save (user 2026-12-21, cover the gaps: a joined player's annex afflictions weren't kept): what
    /// the annex SCPs have done to <paramref name="p"/>, by field.</summary>
    public static Dictionary<string, string> Export(PlayerController p)
    {
        var d = new Dictionary<string, string>();
        if (_slots.Count == 0) return d;
        object?[]? vals = p == _live || !On ? null : _store.TryGetValue(p, out var v) ? v : null;
        if (vals == null && p != _live && On) return d;   // never met an SCP: clean
        for (int i = 0; i < _slots.Count; i++)
        {
            var s = _slots[i];
            if (!Plain(s.F.FieldType)) continue;
            object? val = vals != null ? vals[i] : s.F.GetValue(s.Target);
            if (Equals(val, s.Clean)) continue;
            try { d[s.Name] = System.Text.Json.JsonSerializer.Serialize(val, s.F.FieldType, Json); } catch { }
        }
        return d;
    }

    /// <summary>A returning player's afflictions back (from <see cref="Export"/>).</summary>
    public static void Import(PlayerController p, Dictionary<string, string>? d)
    {
        if (d == null || d.Count == 0 || _slots.Count == 0) return;
        if (!On && p != Players.Local) return;   // (they aren't in the game here)
        bool live = p == _live || !On;
        if (!live && !_store.ContainsKey(p)) { var c = new object?[_slots.Count]; for (int i = 0; i < _slots.Count; i++) c[i] = _slots[i].Clean; _store[p] = c; }
        int n = 0;
        for (int i = 0; i < _slots.Count; i++)
        {
            var s = _slots[i];
            if (!d.TryGetValue(s.Name, out var js)) continue;
            object? val;
            try { val = System.Text.Json.JsonSerializer.Deserialize(js, s.F.FieldType, Json); } catch { continue; }
            if (live) s.F.SetValue(s.Target, val); else _store[p][i] = val;
            n++;
        }
        GD.Print($"[afflict] player {p.Slot}: {n} affliction fields back from the save");
    }

    /// <summary>Test aid: one field's value for a player.</summary>
    public static string ValueOf(PlayerController p, string name)
    {
        int i = _slots.FindIndex(s => s.Name == name);
        if (i < 0) return "?";
        if (p == _live || !On) return _slots[i].F.GetValue(_slots[i].Target)?.ToString() ?? "null";
        return _store.TryGetValue(p, out var v) ? v[i]?.ToString() ?? "null" : $"{_slots[i].Clean} (clean)";
    }
}
