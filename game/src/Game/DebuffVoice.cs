using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// What the player hears of their own body as a debuff builds (user 2026-12-27: "all debuffs should have a player sound as the
/// debuff builds up overtime"). Works from the HUD's own list, so whatever shows an icon is heard, a joined player's included.
/// Each debuff belongs to a family of sounds in three strengths; the further along it is, the stronger, louder and more often.
/// One that has no measure of its own is taken to build over two minutes. A family speaks once, however many debuffs share it,
/// and never over another.
/// </summary>
public partial class DebuffVoice : Node
{
    public PlayerController Player = null!;

    static string[] Body(string f, int k) => new[] { AnnexMesh.AssetPath($"body_{f}_{k}.wav") };
    static string[][] Own(string f) => new[] { Body(f, 0), Body(f, 1), Body(f, 2) };
    static string Cb(string f) => "SFX\\Character\\D9341\\" + f + ".ogg";
    static readonly string Swallow = AnnexMesh.AssetPath("body_swallow.wav"), Sniff = AnnexMesh.AssetPath("sniff129.wav");

    /// <summary>Family: its sounds, faint to bad.</summary>
    static readonly Dictionary<string, string[][]> Sounds = new()
    {
        ["heart"] = Own("heart"), ["hunger"] = Own("stomach"), ["skin"] = Own("skin"), ["shell"] = Own("shell"), ["itch"] = Own("itch"), ["ring"] = Own("ring"), ["teeth"] = Own("teeth"),
        ["shaky"] = Own("shaky"), ["anger"] = Own("anger"), ["sigh"] = Own("sigh"), ["pain"] = Own("pain"), ["wet"] = Own("wet"), ["yawn"] = Own("yawn"), ["gasp"] = Own("gasp"),
        ["arm"] = new[] { Body("joint", 0), Body("joint", 1), Body("joint", 2).Concat(Body("pain", 2)).ToArray() },
        ["sick"] = new[] { new[] { Sniff, Swallow }, new[] { Cb("Cough2"), Sniff }, new[] { Cb("Cough1"), Cb("Cough3") } },
        ["nausea"] = new[] { Body("stomach", 0).Append(Swallow).ToArray(), Body("stomach", 1).Append(Swallow).ToArray(), new[] { "SFX\\SCP\\294\\retch1.ogg", "SFX\\SCP\\294\\retch2.ogg" } },
        ["radiation"] = new[] { new[] { Swallow }, Body("ring", 1).Append(Cb("Cough2")).ToArray(), Body("ring", 2).Concat(new[] { Cb("Cough1"), Cb("Cough3") }).ToArray() },
        ["eyes"] = new[] { new[] { Sniff }, new[] { Sniff }, Body("pain", 0).Append(Sniff).ToArray() },
    };
    static readonly Dictionary<string, string> ByIcon = new()
    {
        ["bleeding"] = "heart", ["injured"] = "pain", ["weak"] = "heart", ["sickly"] = "sick", ["biohazard"] = "sick", ["disease"] = "sick", ["radiation"] = "radiation", ["irritated"] = "eyes", ["deafened"] = "ring",
        ["fatigued"] = "yawn", ["blurred"] = "ring", ["nauseous"] = "nausea", ["shaken"] = "teeth", ["paranoid"] = "shaky", ["unnerved"] = "shaky", ["corroding"] = "pain", ["coals"] = "pain", ["limp"] = "pain", ["burnt"] = "pain",
        ["lump"] = "skin", ["guilt"] = "sigh", ["lonely"] = "sigh", ["drowsy"] = "yawn", ["nightmare"] = "gasp", ["arm"] = "arm", ["flies"] = "itch", ["shell"] = "shell", ["drown"] = "wet",
    };
    // the same icon for different things
    static readonly Dictionary<string, string> ByLabel = new() { ["Ravenous"] = "hunger", ["Starving"] = "hunger", ["Furious"] = "anger", ["Lost arm"] = "pain", ["Asthma"] = "wet", ["Heart condition"] = "heart", ["Appendicitis"] = "pain", ["Night terrors"] = "gasp" };
    /// <summary>Not the body's doing: things worn, and nothing building.</summary>
    static readonly HashSet<string> Silent = new() { "Cut-proof suit", "Ears covered" };
    public static string? Family(string icon, string label) => Silent.Contains(label) ? null : ByLabel.TryGetValue(label, out var f) ? f : ByIcon.GetValueOrDefault(icon);

    sealed class State { public float Level, Age, Due, Peak; public int Step; public bool Falling, On; }
    readonly Dictionary<string, State> _st = new(); readonly List<(string icon, string label, bool severe, float build)> _list = new(); readonly Dictionary<string, float> _now = new();
    readonly RandomNumberGenerator _rng = new(); float _quiet; int _tick; string _last = "";
    const float Every = 0.2f;
    public static readonly bool Log = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--debuffvoice") >= 0;

    public override void _PhysicsProcess(double delta)
    {
        if (++_tick % 14 != 0) return;   // five times a second
        if (Annex.Annex.PhotoMode || !IsInstanceValid(Player)) return;
        GameHud.StatusBars.Collect(Player, _list); Step(Every, true);
    }

    /// <summary>How far along a debuff is, 0..1; under 0: it has no measure of its own.</summary>
    float Measure((string icon, string label, bool severe, float build) d) => d.label switch
    {
        "Not alone" => 0.35f, "Desolate" => 0.85f,   // (SCP-104's line round the icon is only on or off)
        "Biohazard" => Contagion(),
        "Blood loss" => Mathf.Clamp(Player.Bloodloss / 100f, 0, 1),
        "Sickly" => Mathf.Clamp(Player.Infect / 100f, 0, 1),
        "Unnerved" => Mathf.Clamp(-Player.Sanity / 1000f, 0, 1),
        _ => d.build,
    };
    float Contagion()
    {
        float b = Mathf.Clamp(Player.Infect / 100f, 0, 1); if (GameRoot.NetPuppet) { foreach (var x in AnnexEffects.NetBio) b = Mathf.Max(b, x.build); return b; }
        foreach (var c in AnnexEffects.Contagions) { try { if (c.Severity() > 0) b = Mathf.Max(b, c.Build()); } catch { } } return b;
    }

    // light wounds don't build: heard once when they're got, then not again until they've healed (user 2026-12-27, twice: "light wounds
    // debuff still loops its sound" - it spoke again at every 0.03 more, and what hurts slowly (157, 160's acid, 164) got there every few seconds)
    float _hurtSince = 999; bool _hurt, _whole; const float HurtGap = 120;
    void Wounds(float dt)
    {
        float i = Player.Injuries; _hurtSince += dt;
        if (i <= 0.01f) { _whole = true; _hurt = false; }
        else if (i > 0.05f && _whole) { _whole = false; _hurt = _hurtSince > HurtGap; }
        if (i > 1) _hurt = false;   // (bleeding: the heart has it)
    }

    void Step(float dt, bool play)
    {
        Wounds(dt);
        _now.Clear(); bool own = _list.Exists(d => d.icon is "flies" or "shell" or "lump" || d.icon == "sickly");
        foreach (var d in _list)
        {
            if (d.icon == "biohazard" && own) continue;   // (it has its own sound already)
            if (Family(d.icon, d.label) is not { } f) continue;
            if (d.label == "Injured") { if (_hurt) _now[f] = Mathf.Max(_now.GetValueOrDefault(f), Player.Injuries * 0.3f); continue; }
            float m = Measure(d); if (m < 0) m = Mathf.Min(1, (_st.TryGetValue(f, out var o) && o.On ? o.Age : 0) / 120f) * 0.7f; if (d.severe) m = Mathf.Max(m, 0.55f);
            _now[f] = Mathf.Max(_now.GetValueOrDefault(f), Mathf.Clamp(m, 0, 1));
        }
        foreach (var (f, s) in _st) if (s.On && !_now.ContainsKey(f)) { s.On = false; s.Age = 0; s.Step = 0; }
        foreach (var (f, m) in _now)
        {
            if (!_st.TryGetValue(f, out var s)) _st[f] = s = new State();
            if (!s.On) { s.On = true; s.Peak = m; s.Due = s.Age > 0 ? s.Due : _rng.RandfRange(1.5f, 4); s.Step = (int)(m * 4); }
            s.Age += dt; s.Due -= dt; s.Level = m; if (m > s.Peak) { s.Peak = m; s.Falling = false; } else if (m < s.Peak - 0.04f) { s.Falling = true; s.Peak = m + 0.02f; }
            int q = (int)(m * 4); if (q > s.Step) s.Due = Mathf.Min(s.Due, 1); s.Step = q;   // a quarter further on: felt at once
        }
        _quiet -= dt; if (_quiet > 0 || play && (Player.Panting || Player.CantHear && !_now.ContainsKey("ring"))) return;
        string? go = null; foreach (var f in _now.Keys) if (_st[f].Due <= 0 && (!Player.CantHear || f == "ring" || !play) && (go == null || (f != _last, -_st[f].Due).CompareTo((go != _last, -_st[go].Due)) > 0)) go = f;
        if (go == null) return;
        var g = _st[go]; _last = go; if (go == "pain" && _hurt) { _hurt = false; _hurtSince = 0; } g.Due = Mathf.Lerp(38, 9, g.Level) * _rng.RandfRange(0.8f, 1.25f) * (g.Falling ? 1.8f : 1); var set = Sounds[go][Mathf.Min(2, (int)(g.Level * 3))]; string wav = set[_rng.RandiRange(0, set.Length - 1)]; float vol = Mathf.Lerp(0.3f, 0.85f, g.Level);
        if (Log) GD.Print($"[voice] {go} {g.Level:0.00} vol {vol:0.00} {wav[(wav.LastIndexOfAny(new[] { '/', '\\' }) + 1)..]} next {g.Due:0}");
        Played++; _quiet = 2.2f; if (!play) return;
        if (Sfx.Play2D(Player, wav, vol) is { } p) { p.PitchScale = _rng.RandfRange(0.95f, 1.05f); _quiet += (float)p.Stream.GetLength(); }
    }
    public int Played;

    /// <summary>--debuffvoicetest: every icon and label has a family, every sound loads, and one debuff built up over four minutes speaks louder and more often.</summary>
    public override void _Ready()
    {
        if (Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--debuffvoicetest") < 0) return;
        foreach (var f in Sounds) foreach (var k in f.Value) foreach (var w in k) if (Sfx.Get(w) == null) GD.Print($"[voicetest] MISSING {f.Key} {w}");
        foreach (var f in ByIcon.Values.Concat(ByLabel.Values)) if (!Sounds.ContainsKey(f)) GD.Print($"[voicetest] NO FAMILY {f}");
        foreach (var file in System.IO.Directory.GetFiles(ScpcbD.Core.GamePaths.Res("res://assets/hud"), "debuff_*.png")) { var n = System.IO.Path.GetFileNameWithoutExtension(file)[7..]; if (!ByIcon.ContainsKey(n)) GD.Print($"[voicetest] icon without a sound: {n}"); }
        foreach (var icon in ByIcon.Keys)
            foreach (bool timed in new[] { false, true })
            {
                _st.Clear(); _quiet = 0; var by = new int[4]; for (float t = 0; t < 240; t += Every) { _list.Clear(); _list.Add((icon, "x", false, timed ? -1 : t / 240)); int b = Played; Step(Every, false); by[(int)(t / 60)] += Played - b; }
                GD.Print($"[voicetest] {icon} {(timed ? "timed" : "built")} a minute: {string.Join(" ", by)}{(by.Sum() < 6 || by[3] < by[0] ? " WRONG" : "")}");
            }
        // light wounds, four minutes each: healthy, hurt, hurt again, the same, worse all the time, up and down by a little; then healed and hurt anew
        float was = Player.Injuries; var got = new System.Text.StringBuilder(); _whole = false; _hurt = false; _hurtSince = 999; _st.Clear(); _quiet = 0;
        foreach (Func<float, float> hurt in new Func<float, float>[] { _ => 0, _ => 0.4f, _ => 0.6f, _ => 0.6f, t => 0.1f + t * 0.0036f, t => 0.06f + 0.05f * Mathf.Sin(t), _ => 0, _ => 0.3f })
        {
            int b = Played;
            for (float t = 0; t < 240; t += Every) { Player.Injuries = hurt(t); _list.Clear(); if (Player.Injuries > 0.05f) _list.Add(("injured", "Injured", false, -1)); Step(Every, false); }
            got.Append(Played - b).Append(' ');
        }
        Player.Injuries = was; _whole = false; _hurt = false; _hurtSince = 999; GD.Print($"[voicetest] light wounds: {got}{(got.ToString() == "0 1 0 0 0 0 0 1 " ? "" : "WRONG")}");
        _st.Clear(); _quiet = 0; Played = 0;
    }
}
