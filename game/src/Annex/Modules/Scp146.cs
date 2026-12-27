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
/// SCP-146 "Bronze Head of Shame" (Skali Sharpnose). User-approved card 2026-12-22: "just the head, the sheet, and its effects. The room
/// is stylized to what it prefers". LCZ Level 2: a late-Republic room with a painted sky. Meet its eyes, or stand where it can see you, and
/// you're shown what you did this run: whoever you killed, and whoever came with you and didn't come back. A clean record is barely felt.
/// Covered, it sulks: the effect grows, then needs no eyes, then reaches the rooms next door. No self-harm in it anywhere.
/// </summary>
public sealed class Scp146 : AnnexModule
{
    public override string Number => "146";
    public override string Title => "Bronze Head of Shame";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.4f;
    public override float Depth => 9f;
    public override int EntranceKey => 2;   // "all personnel of Level 2 clearance or higher"

    const float H = 3.6f, Ped = 1.096f, LeakAt = 90, NextDoor = 210, Most = 420;   // seconds under the sheet: no eyes needed, the rooms next door, as bad as it gets
    static readonly Vector3 At = new(0, 0, 6.7f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    float _t, _cover, _sheetT; bool _covered; Node3D _sheet = null!, _folded = null!; readonly List<AnnexFigure> _ghosts = new(); float _ghostT, _npcT; readonly Dictionary<ulong, float> _npc = new();
    // each player's own
    float _shame, _line, _low; bool _told;
    /// <summary>What there is to be ashamed of, oldest first: "D-1234, shot", "Dr. Hale, left behind".</summary>
    static readonly List<string> Sins = new(); static readonly HashSet<ulong> Mates = new();
    public override string[] Afflictions => new[] { "_shame" };
    public override string[] PerPlayer => new[] { "_shame", "_line", "_low", "_told" };
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.24f, 0.0f, 5.62f), new Vector3(0, Ped + 0.17f, At.Z));
    public override float? PhotoFov => 42;

    public override void Build()
    {
        AnnexModels18.PreloadHead(); Sins.Clear(); Mates.Clear(); float hw = Width / 2; var plaster = Plaster(new Color(0.98f, 0.88f, 0.68f)); var red = Plaster(new Color(0.62f, 0.2f, 0.14f)); var dado = Plaster(new Color(0.16f, 0.13f, 0.12f)); var band = Plaster(new Color(0.86f, 0.68f, 0.34f)); var tess = AnnexMesh.Tex("mosaic146.png", 1, 0.9f);
        Shell(tess, plaster, AnnexMesh.Tex("sky146.png", 1, 1), H); for (int i = 0; i < 2; i++) for (int s = -1; s <= 1; s += 2) Kit.Light(new Vector3(s * 1.7f, H - 0.35f, 2.6f + i * 4.2f), new Color(1f, 0.96f, 0.86f), 3.3f, 8.5f, false, false);
        // painted walls: a black dado, red panels in yellow frames, a cornice; half columns between them
        void Panels(float x, float z0, float z1, int s, int n) { Kit.Box(new Vector3(x - s * 0.008f, 0.362f, (z0 + z1) / 2), new Vector3(0.016f, 0.48f, z1 - z0), dado, 1f, false); Kit.Box(new Vector3(x - s * 0.01f, 0.64f, (z0 + z1) / 2), new Vector3(0.02f, 0.07f, z1 - z0), band, 1f, false); float w = (z1 - z0) / n; for (int i = 0; i < n; i++) { float z = z0 + (i + 0.5f) * w; Kit.Box(new Vector3(x - s * 0.006f, 1.75f, z), new Vector3(0.012f, 1.9f, w - 0.72f), band, 1f, false); Kit.Box(new Vector3(x - s * 0.013f, 1.75f, z), new Vector3(0.014f, 1.8f, w - 0.82f), red, 1f, false); } Kit.Box(new Vector3(x - s * 0.05f, H - 0.09f, (z0 + z1) / 2), new Vector3(0.1f, 0.17f, z1 - z0), plaster, 1f, false); }
        Panels(-hw, 0.3f, Depth - 0.02f, -1, 3); Panels(hw, 0.3f, Depth - 0.02f, 1, 3); Kit.Box(new Vector3(0, 0.362f, Depth - 0.008f), new Vector3(Width - 0.06f, 0.48f, 0.016f), dado, 1f, false); Kit.Box(new Vector3(0, 0.64f, Depth - 0.01f), new Vector3(Width - 0.06f, 0.07f, 0.02f), band, 1f, false); foreach (float x in new[] { -2.45f, 2.45f }) { Kit.Box(new Vector3(x, 1.75f, Depth - 0.006f), new Vector3(1.55f, 1.9f, 0.012f), band, 1f, false); Kit.Box(new Vector3(x, 1.75f, Depth - 0.013f), new Vector3(1.45f, 1.8f, 0.014f), red, 1f, false); } Kit.Box(new Vector3(0, H - 0.09f, Depth - 0.05f), new Vector3(Width - 0.21f, 0.17f, 0.1f), plaster, 1f, false);
        // behind it a garden that isn't there
        { var g = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2.5f, 2.36f) }, MaterialOverride = AnnexMesh.Tex("garden146.png", 1, 1), Position = new Vector3(0, 1.9f, Depth - 0.006f), RotationDegrees = new Vector3(0, 180, 0) }; Root.AddChild(g); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 1.29f, 1.9f, Depth - 0.02f), new Vector3(0.08f, 2.52f, 0.04f), band, 1f, false); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(0, 1.9f + s * 1.22f, Depth - 0.02f), new Vector3(2.5f, 0.08f, 0.04f), band, 1f, false); }
        foreach (int s in new[] { -1, 1 }) { foreach (float z in new[] { 3.2f, 6.1f }) Model("column146", new Vector3(s * (hw - 0.11f), 0, z), 0, true); Model("column146", new Vector3(s * 1.52f, 0, Depth - 0.12f), 0, true); Model(s < 0 ? "laurel146" : "laurel146b", new Vector3(s * 2.75f, 0, Depth - 0.75f), s * 40); Kit.Collider(new Vector3(s * 2.75f, 0.5f, Depth - 0.75f), new Vector3(0.42f, 1.0f, 0.42f)); Model(s > 0 ? "laurel146" : "laurel146b", new Vector3(s * (hw - 0.55f), 0, 0.85f), 90); Kit.Collider(new Vector3(s * (hw - 0.55f), 0.5f, 0.85f), new Vector3(0.42f, 1.0f, 0.42f)); }
        Model("couch146", new Vector3(-hw + 0.52f, 0, 4.6f), -90, true); Model("screen146", new Vector3(0.05f, 0, 2.5f), 0, true);   // the screen: nobody has to meet it who only came to clean
        Model("pedestal146", At, 0, true); var head = Model("head146", At + Vector3.Up * Ped, 0); _sheet = Model("sheet146", At + Vector3.Up * Ped, 0); _sheet.Visible = false; Model("table147", new Vector3(1.5f, 0, 6.9f), 0, true); _folded = Model("folded146", new Vector3(1.5f, 0.543f, 6.9f), 12);
        ClickBox(At + new Vector3(0, Ped + 0.18f, 0), new Vector3(0.2f, 0.26f, 0.2f), 2.1f, Cover); ClickBox(new Vector3(1.5f, 0.62f, 6.9f), new Vector3(0.24f, 0.1f, 0.2f), 2f, Cover, () => !_covered);
        Turn(Doc("Document SCP-146", DocText, new Vector3(-hw + 0.55f, 0.55f, 4.2f)), -80); Turn(Doc("Experiment Log 146-A", LogText, new Vector3(-hw + 0.45f, 0.55f, 4.75f)), -100); WallMount(Kit.Plate("DO NOT COVER IT.\nNOT EVEN IF YOU ARE CRYING.", new Vector3(1.95f, 1.75f, WallT + 0.004f), 0, 0.72f, AnnexPlates.Style.Caution), "146 sheet"); CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, 0.75f), 200, 26, 0, new Vector3(-1.95f, 1.6f, WallT + 0.03f), 0);
        NpcHuman.OnDied += Died; AnnexEffects.CuredAll += () => _shame = 0; AnnexEffects.Debuffs.Add(() => _shame < 12 ? null : ("guilt", "Shame", _shame > 66, _shame / 100));
    }

    static StandardMaterial3D Plaster(Color c) => AnnexMesh.Tex("plaster146.png", 1, 0.9f, 0, c);
    static void Died(NpcHuman h) { if (ScpAttack.NumberOf(h) != null) return; string who = h.DisplayName; if (h.HurtByPlayer) Add(who, "by your hand"); else if (h.InParty) Add(who, "who was following you"); }
    static void Add(string who, string how) { string s = who + "|" + how; if (Sins.Any(x => x.StartsWith(who + "|"))) return; Sins.Add(s); if (Sins.Count > 40) Sins.RemoveAt(0); if (Log) GD.Print($"[146] sin {Sins.Count}: {s}"); }
    /// <summary>How much there is to answer for: 0.06 for nothing at all, 1 for five people or more.</summary>
    static float Guilt => 0.06f + 0.94f * Mathf.Clamp(Sins.Count / 5f, 0, 1);

    void Cover()
    {
        if (_sheetT > 0) return; _covered = !_covered; _sheetT = 0.6f; _sheet.Visible = _covered; _folded.Visible = !_covered; Sound("SFX\\Interact\\PickItem0.ogg", At + Vector3.Up * Ped, 6); if (Log) GD.Print($"[146] covered {_covered}");
        Say(_covered ? "You put the sheet over it. Under the cloth, for a moment, you'd have sworn that something turned its face away." : _cover > LeakAt ? "You pull the sheet off. It has had time to think about you." : "You take the sheet off. Silver eyes. They were pointing at the door, and now they're pointing at you.", 6);
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; _sheetT = Mathf.Max(0, _sheetT - dt); float was = _cover;
        if (_covered) { _cover = Mathf.Min(Most, _cover + dt); if (was < LeakAt && _cover >= LeakAt) SayNear(W(At), "The sheet is hanging exactly as it was. It feels as if something under it is holding its breath.", 5, 9); if (was < NextDoor && _cover >= NextDoor && Log) GD.Print("[146] reaches the rooms next door"); } else _cover = Mathf.Max(0, _cover - dt * 3);
        foreach (var h in NpcHuman.All) if (h.InParty) Mates.Add(h.GetInstanceId()); else if (Mates.Remove(h.GetInstanceId()) && !h.IsDead) Add(h.DisplayName, "whom you left behind");   // (dismissed, or lost)
        if ((_npcT -= dt) < 0) { _npcT = 0.5f; People(0.5f); } if (_ghosts.Count > 0 && (_ghostT -= dt) < 0) Ghosts(0);
    }
    float Reach => !_covered || _cover < LeakAt ? 0 : _cover < NextDoor ? 6 : Mathf.Lerp(9, 22, (_cover - NextDoor) / (Most - NextDoor));
    /// <summary>How hard it works on somebody there: with its eyes on them (more if they look back), or through the sheet. 0 to 1.</summary>
    float Felt(Vector3 eyes, Vector3 look)
    {
        var face = W(At + new Vector3(0, Ped + 0.2f, -0.1f)); var to = eyes - face; float d = to.Length(); if (_covered) { float r = Reach; return r <= 0 || d > r ? 0 : Mathf.Lerp(0.35f, 1, (_cover - LeakAt) / (Most - LeakAt)) * (InsideLocal(L(eyes)) ? 1 : 0.6f); }
        if (d > 9 || !InsideLocal(L(eyes))) return 0; var n = to / d; float seen = n.Dot(-Root.GlobalBasis.Z); if (seen < 0.25f || !AnnexWorld.Clear(A, face - Root.GlobalBasis.Z * 0.15f, eyes)) return 0; return look.Dot(-n) > 0.93f ? 1 : 0.3f;
    }
    void People(float dt)
    {
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished || ScpAttack.NumberOf(h) != null || h.GlobalPosition.DistanceTo(W(At)) > 24) continue; ulong id = h.GetInstanceId(); float f = Felt(h.GlobalPosition + Vector3.Up * 0.8f, -h.GlobalBasis.Z); if (h.LootPack.Any(i => GodotObject.IsInstanceValid(i) && i.Data.TempName is "scp148" or "scp148ingot")) f *= 0.35f; float v = Mathf.Clamp(_npc.GetValueOrDefault(id) + (f > 0 ? f * 9 : -5) * dt, 0, 100);
            // people have done things too: they slow down, and a guard forgets what he was about to do
            if (v > 30) { h.SpeedScale = v > 70 ? 0.4f : 0.65f; if (h.Role == HumanRole.Guard && v > 45 && NpcHuman.PlayerHostile > 0 && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 14) { NpcHuman.PlayerHostile = 0; h.ForgetPlayer(h.Yaw); SayNear(h, "The guard lowers his weapon. He's looking at you as if you were somebody else, whom he had known.", 5, 8); } } else if (_npc.GetValueOrDefault(id) > 30) h.SpeedScale = 1; if (v <= 0) _npc.Remove(id); else _npc[id] = v;
        }
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode || Player.KillTimer < 0) { return; } float f = Player.EyesClosed && !_covered ? 0 : Felt(Player.Camera.GlobalPosition, -Player.Camera.GlobalBasis.Z) * Telekill.Left(Player);
        if (f > 0) { float cap = 100 * Mathf.Min(1, Guilt * 1.05f); if (_shame < cap) _shame = Mathf.Min(cap, _shame + f * dt * Mathf.Lerp(1.5f, 13, Guilt)); if (!_told) { _told = true; Say(Sins.Count == 0 ? "It looks at you. You think of a birthday you forgot. That's all it can find, for the moment." : "It looks at you, and you remember. Not a memory: the thing itself, with the smell.", 6); } } else _shame = Mathf.Max(0, _shame - dt * 4.5f); if (_shame <= 0) { if (_told && f <= 0) _told = false; return; }
        float s = _shame / 100; A.Ui.Tint(new Color(0.05f, 0.05f, 0.07f, 0.55f * s)); A.Ui.Vignette(new Color(0, 0, 0), 0.3f + 0.6f * s); AnnexEffects.SpeedThisTick(1 - 0.55f * s); Player.Sanity = Mathf.Max(Player.Sanity - dt * 3 * s, -400); if (_shame > 85 && (_low -= dt) < 0) { _low = 14; Player.Stamina = Mathf.Min(Player.Stamina, 5); Player.Crouch = true; Say("Your legs fold. It isn't pain. You just can't see what they'd be for.", 5); }
        if (Sins.Count == 0 || _shame < 14) return; if ((_line -= dt) > 0) return; _line = Mathf.Lerp(9, 4.2f, s); var sin = Sins[Rng.Next(Sins.Count)].Split('|'); Ghosts(1 + (int)(s * 4)); if (!Player.CantHear) Sfx.Play2D(Player, AnnexMesh.AssetPath($"whisper146_{Rng.Next(4)}.wav"), 0.35f + 0.4f * s); Say(Line(sin[0], sin[1]), 4.2f);
    }
    static string Line(string who, string how) => how switch
    {
        "by your hand" => new[] { $"{who}: \"You looked right at me.\"", $"{who}: \"I had my hands up. I think I had my hands up.\"", $"{who}: \"Was it quick? I only ask because it wasn't.\"", $"{who}: \"There's a jacket of mine in Block 9. Somebody ought to have it.\"" }[Rng.Next(4)],
        "who was following you" => new[] { $"{who}: \"You said to stay close. I was close.\"", $"{who}: \"I thought you knew the way.\"", $"{who}: \"It's all right. You'd have been faster on your own anyway.\"" }[Rng.Next(3)],
        _ => new[] { $"{who}: \"I waited by that door for a long time.\"", $"{who}: \"You didn't even say it badly. You just walked.\"", $"{who}: \"I can still hear your footsteps. It's not a big place.\"" }[Rng.Next(3)],
    };
    /// <summary>Grey people standing about the one it's working on, facing them; they're gone when it has passed, or when walked into.</summary>
    void Ghosts(int n)
    {
        foreach (var g in _ghosts) if (GodotObject.IsInstanceValid(g)) { AnnexRoomSync.Spawned.Remove(g); g.QueueFree(); } _ghosts.Clear(); if (n <= 0) return; _ghostT = 3.6f; var me = Player.GlobalPosition; float fl = AnnexWorld.Floor(A, me);
        for (int i = 0; i < n * 3 && _ghosts.Count < n; i++) { float a = Rnd(0, Mathf.Tau), q = Rnd(1.7f, 3.4f); var p = new Vector3(me.X + Mathf.Cos(a) * q, fl, me.Z + Mathf.Sin(a) * q); if (!AnnexWorld.Clear(A, me + Vector3.Up * 0.3f, p + Vector3.Up) || !AnnexWorld.Clear(A, p + new Vector3(0.3f, 1, 0), p + new Vector3(-0.3f, 1, 0))) continue; var g = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210 + Rng.Next(20)); Pale(g.Obj); A.AddChild(g); g.GlobalPosition = p; g.RotationDegrees = new Vector3(0, YawToward(p, me), 0); Sent(g); _ghosts.Add(g); }
    }
    static StandardMaterial3D? _pale; static void Pale(Node n) { _pale ??= new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.68f, 0.72f, 0.24f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Always }; if (n is MeshInstance3D m) { m.MaterialOverride = _pale; m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } foreach (var c in n.GetChildren()) Pale(c); }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex146.s"] = FormattableString.Invariant($"{(_covered ? 1 : 0)};{_cover:0};{string.Join("~", Sins)}");
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex146.s", out var s) || s.Split(';', 3) is not { Length: 3 } f) return; _covered = f[0] == "1"; _cover = float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture); _sheet.Visible = _covered; _folded.Visible = !_covered; Sins.Clear(); if (f[2] != "") Sins.AddRange(f[2].Split('~')); }
    public override string Describe() => $"covered {_covered} {_cover:0}s reach {Reach:0} sins {Sins.Count} guilt {Guilt:0.00} shame {_shame:0} ghosts {_ghosts.Count} npc {string.Join(",", _npc.Values.Select(v => v.ToString("0")))} speed {Player.SpeedMult:0.00} pieces {Telekill.Pieces(Player)}";

    int _tst; NpcHuman? _tn; public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 146 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; } void Sin(int n) { for (int i = 0; i < n; i++) Add($"D-{4200 + i}", i % 2 == 0 ? "by your hand" : "whom you left behind"); }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "clean": if (_tst == 1) Go(At + new Vector3(0, 0, -1.8f)); if (_tst % 8 == 0) P(Describe()); break;
            case "guilty": if (_tst == 1) { Sin(6); Go(At + new Vector3(0, 0, -1.8f)); } if (_tst == 18) Go(new Vector3(0, 0, 1.2f)); if (_tst % 5 == 0) P(Describe() + $" | {Messages.Text}"); break;
            case "metal": if (_tst == 1) { Sin(6); Inv.PickItem(Item("Metal Panel", "scp148", PlayerLocal + Vector3.Up)); Go(At + new Vector3(0, 0, -1.8f)); } if (_tst % 6 == 0) P(Describe()); break;
            case "sheet": if (_tst == 1) { Sin(3); Go(At + new Vector3(0, 0, -1.6f)); } if (_tst == 3) P(A.PressAt(W(At + new Vector3(0, Ped + 0.18f, 0)))); if (_tst == 5) { _cover = NextDoor + 30; Go(new Vector3(0, 0, -2.5f)); } if (_tst == 20) { Go(At + new Vector3(0, 0, -1.6f)); } if (_tst == 22) P(A.PressAt(W(At + new Vector3(0, Ped + 0.18f, 0)))); if (_tst % 5 == 0) P(Describe()); break;
            case "people": if (_tst == 1) { Go(new Vector3(-2, 0, 1.2f)); _tn = Human(NpcHuman.Kind.Guard, At + new Vector3(0.2f, 0, -2.2f), 180, "Guard"); _tn.State = 99; } if (_tst % 6 == 0) P(Describe() + $" scale {_tn!.SpeedScale}"); break;
            case "kill": if (_tst == 1) { Go(new Vector3(0, 0, 4)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(1, 0, 5), 0, "D-1460"); } if (_tst == 3) _tn!.TakeBullet(500, true); if (_tst == 6) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-146

Object Class: Euclid

Special Containment Procedures: SCP-146 is kept in a room of no less than twenty square metres, furnished as a room of the late Roman Republic: stucco, a painted daytime sky, plants, light like the light of day. It stands on a marble pedestal. We don't know that it likes this. We know what happens when it doesn't get it.

Blinders and a folding screen are provided. Anybody of Level 2 or above may visit.

Covering SCP-146 is forbidden. Covering it for more than two days needs the approval of Level 3 staff, and a reason.

Description: SCP-146 is a hollow bronze head, a little over life size, in the style of the first century BC. It is a crowned young woman, or a rather pretty young man. The crown is inlaid with silver and the eyes are beaten silver. The rest is verdigris.

Whoever meets its eyes relives the thing they're most ashamed of, as if it were happening now. It starts small. It works its way down.

Under a sheet it doesn't stop. After a day it no longer bothers with the small things. After three it no longer needs eyes. After seven it was felt in the next room, by a man who had never been told it was there.

Found at an estate sale in Birmingham. The family were asking very little for it.";

    const string LogText = @"Experiment Log 146-A (extracts)

Subject: D-class, one count of fraud.
Result: wept for a minute about a dog. Asked to go back in.

Subject: D-class, four counts of murder.
Result: subject sat down on the floor and gave the names of all four, and then a fifth. The fifth has been passed to the police.

Subject: Researcher Imber (volunteer).
Result: 'It showed me Mother's face when I said it was a nice cardigan.' Imber has since telephoned Mother.

Subject: D-class, no record of violence. Held in error.
Result: subject reports that it 'looked for a bit and then seemed to lose interest'. Subject described this as the best moment of the past year.

Note: somebody carrying a plate of SCP-148 felt next to nothing. Don't tell the staff. They'll all want one.

Note: it is NOT a punishment. Stop sending people in there because they were late.";
}
