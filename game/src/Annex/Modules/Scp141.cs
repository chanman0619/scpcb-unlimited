using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-141 "Codex Damnatio" (AssertiveRoland). User-approved card 2026-12-22. LCZ Level 3. A pocket book of trials. Write one in, in good
/// Latin and black ink: who, what crime, on what evidence. Within the minute the guards remember it, and the evidence turns up. Accuse a
/// squad leader and his squad settles it. Write yourself innocent and they stand down for a few minutes. A case that contradicts itself falls
/// apart, and they come for whoever wrote it. One case every few minutes, three blank pages in all. It has no hold on an SCP, nor another player.
/// </summary>
public sealed class Scp141 : AnnexModule
{
    public override string Number => "141";
    public override string Title => "Codex Damnatio";
    public override string ObjectClass => "Safe";
    public override float Width => 9.4f;
    public override float Depth => 10f;
    public override int EntranceKey => 3;   // "clearance 3 or higher"

    const float H = 3f, Verdict = 28, Rest = 150, Clear = 240; const int Leaves = 3;
    static readonly Vector3 Desk = new(-0.2f, 0, 7.2f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly string[] Crimes = { "Murder (homicidium)", "Theft (furtum)", "Treason (perduellio)", "Poisoning (veneficium)" };
    static readonly string[] Proofs = { "A bloodied knife", "A stolen keycard", "Letters to the enemy", "An empty phial" };
    // which proof bears out which crime
    static readonly int[] Fits = { 0, 1, 2, 3 };

    sealed class Case { public NpcHuman? Man; public NpcMtf? Soldier; public PlayerController? Self; public PlayerController By = null!; public string Name = ""; public int Crime, Proof; public bool Sound = true; public float T; public int Step; public Vector3 At; public float Shot; }
    readonly List<Case> _cases = new(); int _used; float _next, _leaf; bool _open; Node3D _door = null!; readonly List<string> _register = new();
    // each player's own: who they've laid eyes on; whether they've read the sheet; how long they're innocent
    readonly Dictionary<PlayerController, List<Node3D>> _seen = new(); bool _latin; float _innocent;
    static Scp141? _me; static readonly Dictionary<PlayerController, float> Innocents = new();
    /// <summary>Written innocent: no guard believes otherwise for now (NpcHuman.PlayerDisguised asks).</summary>
    public static bool Innocent(PlayerController? p) => p != null && Innocents.TryGetValue(p, out float t) && t > 0;

    public override (Vector3 eye, Vector3 at) Photo => (Desk + new Vector3(-0.42f, -0.18f, -0.85f), Desk + new Vector3(0.05f, 0.8f, 0));
    public override float? PhotoFov => 42;

    public override void Build()
    {
        _me = this; Innocents.Clear(); float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.77f, 0.68f)); Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.6f), new Color(1f, 0.94f, 0.82f), 1.70f, 7.7f); Kit.Light(new Vector3(-0.2f, H - 0.15f, 7.3f), new Color(1f, 0.9f, 0.72f), 2.04f, 7.7f);
        Model("desk", Desk, 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", Desk + new Vector3(0, 0, -0.95f), 178, 1f, true); Model("codex141", Desk + new Vector3(0.05f, 0.777f, -0.02f), 0); Model("ink141", Desk + new Vector3(0.42f, 0.777f, 0.12f), 0);
        ClickBox(Desk + new Vector3(0.05f, 0.88f, -0.02f), new Vector3(0.24f, 0.12f, 0.2f), 2.1f, Open);
        Kit.Box(Desk + new Vector3(-0.42f, 0.782f, 0), new Vector3(0.21f, 0.004f, 0.29f), AnnexMesh.Solid(new Color(0.9f, 0.87f, 0.76f), 1f), 1f, false); ClickBox(Desk + new Vector3(-0.42f, 0.83f, 0), new Vector3(0.13f, 0.08f, 0.17f), 2.1f, () => { _latin = true; A.Ui.ShowDocument("Phrases for the court", Phrases); });
        _door = Model("safe141", new Vector3(2.4f, 1.35f, Depth - 0.004f), 0); ClickBox(new Vector3(2.4f, 1.35f, Depth - 0.1f), new Vector3(0.34f, 0.36f, 0.1f), 2f, () => { _open = !_open; Sound("SFX\\Interact\\Button.ogg", new Vector3(2.4f, 1.35f, Depth - 0.2f), 5); if (_open) Say("Empty. Its sign-out card says the book has been on the desk since March.", 5); });
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Model("shelves141", new Vector3(s * (hw - 0.24f), 0, 2.5f + i * 1.5f), s * 90, true); Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.385f, 0, Depth - 0.6f), -90, 1f, true);
        Model("desk", new Vector3(1.9f, 0, 1.0f), 180, true); Turn(Doc("Document SCP-141", DocText, new Vector3(1.4f, 0.79f, 1.06f)), 4); Kit.Box(new Vector3(2.12f, 0.782f, 1.16f), new Vector3(0.29f, 0.004f, 0.21f), AnnexMesh.Solid(new Color(0.8f, 0.78f, 0.66f), 1f), 1f, false); ClickBox(new Vector3(2.12f, 0.84f, 1.16f), new Vector3(0.18f, 0.08f, 0.14f), 2f, () => A.Ui.ShowDocument("Register of use", Register + (_register.Count == 0 ? "\n\n(Nothing further.)" : "\n\n" + string.Join("\n", _register))));
        WallMount(Kit.Plate("BY ORDER OF O5:\nNOT TO BE USED ON STAFF.\nNOT EVEN IF THEY DID IT.", new Vector3(-1.9f, 1.75f, WallT + 0.004f), 0, 0.85f, AnnexPlates.Style.Danger), "141 ban"); CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.4f), 325, 25, 0, new Vector3(2.3f, 0.78f, 0.84f), 0);
    }

    // ---------------------------------------------------------------- writing a case

    List<Node3D> Seen(PlayerController p) { if (!_seen.TryGetValue(p, out var l)) _seen[p] = l = new(); l.RemoveAll(n => !GodotObject.IsInstanceValid(n) || n is NpcHuman { IsDead: true } or NpcHuman { Vanished: true } or NpcMtf { IsDead: true }); return l; }
    static string NameOf(Node3D n) => n switch { NpcHuman h => h.DisplayName, NpcMtf m => m.Leader == null ? "The task force's leader" : "A task force soldier", _ => "?" };
    void Open()
    {
        if (_used >= Leaves) { A.Ui.ShowDocument("CODEX DAMNATIO", "The blank leaves are used up. The rest are trials, all in the same careful hand:\n\n" + string.Join("\n", _register) + "\n\nYou didn't write them that neatly."); return; }
        if (_next > 0) { Say($"The ink of the last case is still wet, and the page won't turn under your thumb. {Mathf.Ceil(_next / 60):0} minutes, perhaps.", 5); return; }
        var who = Seen(Player).AsEnumerable().Reverse().Take(5).ToList(); var o = who.Select(NameOf).ToList(); o.Add("Myself. Innocent."); o.Add("(Close the book.)");
        A.Ui.ShowDialog("CODEX DAMNATIO", $"A blank leaf; {Leaves - _used} left. Who stands accused?" + (who.Count == 0 ? "\n(You can only write about somebody you've seen.)" : ""), o.ToArray(), i =>
        {
            if (i < 0 || i > who.Count) return; if (i == who.Count) { File(new Case { By = Player, Self = Player, Name = "D-9341", Sound = _latin, Crime = 2, Proof = 2 }); return; } var n = who[i];
            A.Ui.ShowDialog("CODEX DAMNATIO", $"{NameOf(n)}. Of what?", Crimes, c => { if (c < 0) return; A.Ui.ShowDialog("CODEX DAMNATIO", "On what evidence?", Proofs, e => { if (e < 0) return; File(new Case { By = Player, Man = n as NpcHuman, Soldier = n as NpcMtf, Name = NameOf(n), Crime = c, Proof = e, Sound = _latin && Fits[c] == e }); }); });
        });
    }
    void File(Case c)
    {
        if (_used >= Leaves || _next > 0) return; _used++; _next = Rest; _cases.Add(c); Sound(AnnexMesh.AssetPath("quill141.wav"), Desk + Vector3.Up, 6); string l = c.Self != null ? $"{_used}. D-9341, charged with everything. ACQUITTED." : $"{_used}. {c.Name}. {Crimes[c.Crime]}. {Proofs[c.Proof]}."; _register.Add(l); if (Log) GD.Print($"[141] case {l} sound {c.Sound}");
        Say(c.Sound ? "The pen keeps going a line further than you meant it to. Your handwriting has never been this good." : _latin ? "You write it. One line of it doesn't follow from the others, and the page knows. The ink is taking a long time to dry." : "You write it, in the best Latin you have, which is none. The ink is taking a long time to dry.", 7);
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; _next = Mathf.Max(0, _next - dt); _leaf = Mathf.MoveToward(_leaf, _open ? 1 : 0, dt * 1.6f); if (_door.FindChild("Leaf", true, false) is Node3D lf) lf.RotationDegrees = new Vector3(0, -_leaf * 105, 0);
        foreach (var c in _cases.ToList()) { c.T += dt; if (!Run(c, dt)) _cases.Remove(c); }
    }

    bool Run(Case c, float dt)
    {
        if (!GodotObject.IsInstanceValid(c.By)) return false; if (c.T < Verdict) return true;
        if (!c.Sound)
        {
            if (c.Step++ > 0) return false; using var __f = Players.FocusOn(c.By); Innocents.Remove(c.By); NpcHuman.PlayerHostile = 70 * 90; Say("[Radio] \"That file on " + (c.Self != null ? "D-9341" : c.Name) + ". It doesn't add up. Whose writing is this? ... Find D-9341.\"", 8); if (Log) GD.Print("[141] collapsed: they want the author"); return false;
        }
        if (c.Self != null) { if (c.Step++ == 0) { Innocents[c.Self] = Clear; using var __f = Players.FocusOn(c.Self); NpcHuman.PlayerHostile = 0; Say("[Radio] \"All units, D-9341 has been cleared. Yes, of all of it. ... I don't know, I've got the judgment in front of me. Lower your weapons.\"", 9); if (Log) GD.Print("[141] acquitted"); } return false; }
        if (c.Man != null) return Condemn(c, dt); if (c.Soldier != null) return Mutiny(c, dt); return false;
    }

    static readonly (string name, string temp)[] Things = { ("Combat Knife", "knife"), ("Level 2 Key Card", "key2"), ("Letters", "paper"), ("Empty Phial", "emptycup") };
    bool Condemn(Case c, float dt)
    {
        var m = c.Man!; if (!GodotObject.IsInstanceValid(m) || m.IsDead || m.Vanished) return false;
        if (c.Step == 0)
        {
            c.Step = 1; c.At = m.GlobalPosition; Evidence(c, m.GlobalPosition); m.Fear = 100; foreach (var p in Players.All) { using var __f = Players.FocusOn(p); if (p == c.By || p.GlobalPosition.DistanceTo(m.GlobalPosition) < 25) Say($"[Radio] \"{c.Name}. It was {c.Name} all along. We've got {Proofs[c.Proof].ToLowerInvariant()}. How did nobody say?\"", 8); } if (Log) GD.Print($"[141] verdict on {c.Name}");
        }
        // everyone with a gun within reach remembers it now
        if ((c.Shot -= dt) > 0) return c.T < Verdict + 70; c.Shot = 2.5f; int n = 0; foreach (var g in NpcHuman.All.ToList()) if (g != m && GodotObject.IsInstanceValid(g) && !g.IsDead && g.KnockedOut <= 0 && g.Role == HumanRole.Guard && g.GlobalPosition.DistanceTo(m.GlobalPosition) < 45) { g.Attack(m); if (g.GlobalPosition.DistanceTo(m.GlobalPosition) > 14 && c.T < Verdict + 3) g.GoVia(m.GlobalPosition); n++; } if (Log && c.T < Verdict + 3) GD.Print($"[141] {n} guards on it"); return c.T < Verdict + 70;
    }
    bool Mutiny(Case c, float dt)
    {
        var m = c.Soldier!; if (!GodotObject.IsInstanceValid(m) || m.IsDead) { if (Log) GD.Print("[141] the soldier is dead"); return false; } if (c.Step == 0) { c.Step = 1; Evidence(c, m.GlobalPosition); foreach (var p in Players.All) { using var __f = Players.FocusOn(p); if (p == c.By || p.GlobalPosition.DistanceTo(m.GlobalPosition) < 25) Say("[Radio] \"Command, we, uh. We've just read the file on our own lead. ... Sir, put it down. Sir.\"", 8); } if (Log) GD.Print("[141] mutiny"); }
        if ((c.Shot -= dt) > 0) return c.T < Verdict + 60; c.Shot = Rnd(0.35f, 0.7f); foreach (var s in NpcMtf.All.ToList())
        {
            if (s == m || !GodotObject.IsInstanceValid(s) || s.IsDead || s.GlobalPosition.DistanceTo(m.GlobalPosition) > 22 || !AnnexWorld.Clear(A, s.GlobalPosition + Vector3.Up * 0.5f, m.GlobalPosition + Vector3.Up * 0.5f)) continue; Sfx.Play3D(s, "SFX\\General\\Gunshot.ogg", 25, 0.8f); m.TakeBullet(Rnd(5, 11)); if (Rng.Next(3) == 0) { Sfx.Play3D(m, "SFX\\General\\Gunshot.ogg", 25, 0.8f); s.TakeBullet(Rnd(8, 16)); }
            NpcHuman.Noise(m.GlobalPosition, 20); break;
        }
        return c.T < Verdict + 60;
    }
    public static void RegisterItems() => ItemTemplates.Register("Combat Knife", "knife", "annexgen:knife141", "annexgen:icon:knife141", "", 1f / Units.BlitzToMeters).Snd(2);
    void Evidence(Case c, Vector3 at) { var (n, t) = Things[c.Proof]; if (!ItemTemplates.All.Any(x => x.TempName == t)) return; string name = ItemTemplates.All.First(x => x.TempName == t).Name; Sent(Item(name, t, L(at) + new Vector3(Rnd(-0.4f, 0.4f), 0.2f, Rnd(-0.4f, 0.4f)))); }

    float _look;
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return; float dt = ft / 70f; if (_innocent > 0 && !Innocents.ContainsKey(Player)) Innocents[Player] = _innocent;
        if (Innocents.TryGetValue(Player, out float t)) { t -= dt; if (t <= 0) { Innocents.Remove(Player); _innocent = 0; Say("[Radio] \"Hang on. D-9341. Why did we... who signed this?\"", 6); if (Log) GD.Print("[141] innocence over"); } else { Innocents[Player] = _innocent = t; if (NpcHuman.PlayerHostile > 0) { Innocents.Remove(Player); _innocent = 0; } } } else _innocent = 0;
        if ((_look -= dt) > 0) return; _look = 0.7f; var l = Seen(Player); foreach (var n in NpcHuman.All.Cast<Node3D>().Concat(NpcMtf.All)) { if (!GodotObject.IsInstanceValid(n) || !n.Visible || n.GlobalPosition.DistanceTo(Player.GlobalPosition) > 13) continue; if (n is NpcHuman h && (h.IsDead || h.Role == HumanRole.None || ScpAttack.NumberOf(h) != null)) continue; var d = n.GlobalPosition + Vector3.Up * 0.5f - Player.Camera.GlobalPosition; if ((-Player.Camera.GlobalBasis.Z).Dot(d.Normalized()) < 0.6f || !AnnexWorld.Clear(A, Player.Camera.GlobalPosition, n.GlobalPosition + Vector3.Up * 0.5f)) continue; l.Remove(n); l.Add(n); if (l.Count > 10) l.RemoveAt(0); }
    }

    public override string[] Afflictions => new[] { "_innocent", "_latin" };
    public override string[] PerPlayer => new[] { "_innocent", "_latin", "_look" };
    public override void SaveLive(Dictionary<string, string> into) => into["Annex141.s"] = FormattableString.Invariant($"{_used};{_next:0};") + string.Join("|", _register.Select(r => r.Replace("|", "/").Replace(";", ",")));
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex141.s", out var s) || s.Split(';', 3) is not { Length: 3 } f) return; _used = int.Parse(f[0]); _next = float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture); _register.Clear(); if (f[2] != "") _register.AddRange(f[2].Split('|')); }
    public override string Describe() => $"used {_used} next {_next:0} cases {_cases.Count} latin {_latin} innocent {_innocent:0} hostile {NpcHuman.PlayerHostile:0} seen {string.Join("/", Seen(Player).Select(NameOf))}";

    int _tst; NpcHuman? _tn; readonly List<NpcHuman> _tg = new();
    public override int StepTest => 44;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 141 {arg}: {s}"); _tst++; if (_tst == 1) { Player.Teleport(W(Desk + new Vector3(0, 0.7f, -1.2f)), Mathf.DegToRad(RootYawDeg + 180)); PlayerController.GodMode = true; _latin = arg != "latin"; }
        NpcHuman H0(NpcHuman.Kind k, HumanRole r, Vector3 at, string n) { var h = Human(k, at, 0, n); h.MakeAutonomous(r, h.GlobalPosition, 2); return h; }
        switch (arg)
        {
            case "safe": if (_tst == 1) _open = true; break;
            case "write": if (_tst == 1) { _tn = H0(NpcHuman.Kind.Clerk, HumanRole.Scientist, new Vector3(1.4f, 0, 8.9f), "Dr. Test"); _tg.Add(H0(NpcHuman.Kind.Guard, HumanRole.Guard, new Vector3(-2, 0, 3), "Guard A")); _tg.Add(H0(NpcHuman.Kind.Guard, HumanRole.Guard, new Vector3(2, 0, 3), "Guard B")); Innocents[Player] = 200; Seen(Player).Add(_tn); } if (_tst == 3) { P(A.PressAt(W(Desk + new Vector3(0.05f, 0.88f, -0.02f)))); A.Ui.CloseDialog(); File(new Case { By = Player, Man = _tn, Name = "Dr. Test", Crime = 0, Proof = 0 }); } if (_tst % 8 == 0) P(Describe() + $" hp {_tn!.Health:0} dead {_tn.IsDead} guards {string.Join(",", _tg.Select(g => g.BrainState))}"); break;
            case "bad": case "latin": if (_tst == 3) File(new Case { By = Player, Man = null, Self = arg == "latin" ? Player : null, Name = "Dr. Test", Crime = 0, Proof = 1, Sound = false }); if (_tst % 10 == 0) P(Describe()); break;
            case "clear": if (_tst == 1) { _tg.Add(H0(NpcHuman.Kind.Guard, HumanRole.Guard, new Vector3(-1.5f, 0, 3), "Guard A")); Innocents[Player] = 200; } if (_tst == 3) File(new Case { By = Player, Self = Player, Name = "D-9341" }); if (_tst % 10 == 0) P(Describe() + $" guard {_tg[0].BrainState}"); break;
            case "three": if (_tst is 2 or 4 or 6 or 8) { _next = 0; File(new Case { By = Player, Self = Player, Name = "D-9341" }); P(Describe()); } break;
        }
    }

    const string Register = "REGISTER OF USE: SCP-141\n\nOne week at a time. Do not write in it for practice. It doesn't know what practice is.\n\n- Prof. R.: research into the late Republic. No entries made.\n- Dr. H.: 'to settle a bet'. Entry made. Dr. H.'s colleague is serving nine years.\n- Dr. H.: request to write the colleague INNOCENT. Granted. It held for four minutes.\n- O5: no more staff.";
    const string Phrases = @"PHRASES FOR THE COURT
(Republic Latin. Copy them exactly. Black ink.)

reus est . . . . . . . . . he is the accused
insons sum . . . . . . . . I am innocent
testes viderunt . . . . .  witnesses saw it

homicidium . . . cultro cruento: with a bloody knife
furtum . . . . . signum ablatum: the stolen pass
perduellio . . . litterae ad hostem: letters to the enemy
veneficium . . . ampulla vacua: the empty phial

THE PROOF MUST BELONG TO THE CRIME. Nobody was ever poisoned with a letter. If it doesn't hang together the whole thing comes down, and then they ask who wrote it.

It takes about half a minute for them to remember.";
    const string DocText = @"Item #: SCP-141

Object Class: Safe

Special Containment Procedures: When not in use, SCP-141 is kept in a locked safe. Clearance 3 or higher and written approval are needed. It may be signed out for no more than one week.

Description: SCP-141 is a small leather book of Roman date, easily held in one hand. The spine reads 'Codex Damnatio'. The first half describes trials, from the last years of the Republic to a few years ago. There are many more than there's room for. All are in one careful hand.

The second half is blank. It may be written in, in black ink, in the Latin of the Republic. If the writer gives the accused, the crime and the evidence, then these become true, as far as anybody can remember or find out. Witnesses recall it. The knife turns up.

It does only what is written. Loopholes stay loopholes.

Most of those convicted are still thought guilty by everyone who met them, even after being cleared.

It has no effect on things which cannot be put on trial.

Addendum: Whether it can acquit is being tested.

Addendum: Following [REDACTED], all tests involving staff are forbidden by O5.";
}
