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
/// SCP-162 "Ball of Sharp" (Dr Gears). User-approved card 2026-12-22. HCZ Level 3. A ball of hooks, line and needles taller than a person,
/// in a steel container whose door is bent open. Looking at it draws the eyes and then the feet, harder every second; look away and it's gone
/// at once (the user: no lingering pull). Touch it and you're hooked: one hook at a time, slowly, comes out; pulling puts more in. A teammate
/// in plate gloves gets you off quickly, and without them joins you. Other people walk into it.
/// </summary>
public sealed class Scp162 : AnnexModule
{
    public override string Number => "162";
    public override string Title => "Ball of Sharp";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.8f;
    public override float Depth => 11f;
    public override int EntranceKey => 3;   // no level in the article: Euclid class default, Level 3

    public const string Gloves = "gloves162", Hooks = "hooks162"; const float H = 3.6f, Z1 = 3.6f, R = 1.2f, Beat = 0.95f; const int Start = 7, Most = 15; static readonly Vector3 Ball = new(0.4f, 0, 8.2f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    // each player's own
    float _pull, _hookT, _held; int _hooks, _said; bool _force; Vector3 _pin;
    public override string[] Afflictions => new[] { "_pull", "_hooks", "_hookT", "_held", "_said" }; public override string[] PerPlayer => new[] { "_pull", "_hooks", "_hookT", "_held", "_said", "_force", "_pin" };
    readonly Dictionary<NpcHuman, float> _stuck = new(); float _t, _look; int _taken; Node3D _n = null!; AudioStreamPlayer3D? _hum; Heard? _hh; bool _signed;
    public override (Vector3 eye, Vector3 at) Photo => (Ball + new Vector3(-0.9f, 1.45f, -3.9f), Ball + new Vector3(0, 1.05f, 0));
    public override float? PhotoFov => 46;
    public static void RegisterItems()
    {
        ItemTemplates.Register("Steel-Plate Gloves", Gloves, "annexgen:gloves162", "annexgen:icon:gloves162", "", 1f / Units.BlitzToMeters).Snd(2);
        ItemTemplates.Register("Tin of Fish Hooks", Hooks, "annexgen:hooks162", "annexgen:icon:hooks162", "", 1f / Units.BlitzToMeters).Snd(3);
    }
    static bool Gloved(PlayerController p) => p.Inv?.Slots.Any(s => s?.Data.TempName == Gloves) == true;

    public override void Build()
    {
        float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg"); Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg", new Color(0.72f, 0.72f, 0.72f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, con, new AnnexKit.Hole(hw - 2.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH)); Door(new Vector3(-2.4f, 0, Z1), 0, 3);
        Kit.Light(new Vector3(0, H - 0.12f, 1.8f), new Color(1f, 0.95f, 0.86f), 4.6f, 10f); Kit.Light(new Vector3(-2.4f, H - 0.12f, 6.0f), new Color(1f, 0.93f, 0.82f), 4.2f, 10f); Kit.Light(new Vector3(1.6f, H - 0.12f, 7.2f), new Color(1f, 0.93f, 0.82f), 4.6f, 10f);
        // outside it: the rack, and the book everybody has to sign
        Model("rack162", new Vector3(hw - 0.045f, 0, 1.9f), 90, true); Item("Steel-Plate Gloves", Gloves, new Vector3(hw - 0.42f, 0.98f, 1.45f)); Item("Steel-Plate Gloves", Gloves, new Vector3(hw - 0.42f, 0.98f, 2.0f)); Item("Ballistic Vest", "vest", new Vector3(hw - 0.75f, 0.05f, 2.9f));
        Model("desk", new Vector3(-hw + 0.55f, 0, 1.5f), -90, true); Turn(Doc("Document SCP-162", DocText, new Vector3(-hw + 0.62f, 0.79f, 1.72f)), 82); ClickBox(Model("book162", new Vector3(-hw + 0.62f, 0.782f, 1.75f), 95).Position + Vector3.Up * 0.03f, new Vector3(0.16f, 0.05f, 0.2f), 2.1f, Sign); WallMount(Kit.Plate("LOOK AT THE FLOOR.\nIF YOU'RE STILL LOOKING AT IT,\nSAY SO OUT LOUD.", new Vector3(0.6f, 1.75f, Z1 - WallT / 2 - 0.014f), 180, 1.1f, AnnexPlates.Style.Caution), "162 look");
        CamFeed(new Vector3(-hw + 0.45f, H - 0.3f + CamFlush, Depth - 0.6f), 315, 25, 0, new Vector3(-hw + 0.4f, 0.78f, 1.1f), 90); Model("cutter162", new Vector3(-hw + 0.6f, 0, 5.0f), -90, true); ClickBox(new Vector3(-hw + 0.6f, 0.6f, 5.0f), new Vector3(0.3f, 0.5f, 0.4f), 2.1f, () => Say("Hydraulic shears on a trolley. The blades have been opened out by something that was caught in them.", 5));
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 1.45f), 95, 1f, true); Model("toolboard115", new Vector3(-hw + 0.02f, 1.55f, 6.9f), -90); Model("crate133", new Vector3(hw - 0.8f, 0, 10.2f), -8, true); Kit.Light(Ball + new Vector3(0, 2.7f, -2.0f), new Color(1f, 0.9f, 0.76f), 3f, 5.5f, false, false);
        // the container: three sides and a door that's been leaned on from inside
        Model("cage162", Ball, 0); foreach (var (at, size) in new[] { (new Vector3(-1.62f, 1.4f, 0), new Vector3(0.09f, 2.8f, 3.3f)), (new Vector3(1.62f, 1.4f, 0), new Vector3(0.09f, 2.8f, 3.3f)), (new Vector3(0, 1.4f, 1.62f), new Vector3(3.3f, 2.8f, 0.09f)) }) Kit.Collider(Ball + at, size);
        _n = Model("ball162", Ball, 0); Kit.Collider(Ball + new Vector3(0, 1.05f, 0), new Vector3(1.5f, 2.0f, 1.5f)); ClickBox(Ball + new Vector3(0, 1.1f, 0), new Vector3(1.05f, 1.0f, 1.05f), 2.4f, Touch);
        _hum = Loop(AnnexMesh.AssetPath("pull162.wav"), Ball + Vector3.Up, 7, HumDb); _hh = new Heard(_hum, HumDb); var th = NpcHuman.AddThreat(_n, false, null, () => PlayerInside); th.Label = "162";
        AnnexEffects.Debuffs.Add(() => _hooks <= 0 ? null : ("bleeding", $"Hooked ({_hooks})", true, Mathf.Clamp(_hooks / (float)Most, 0, 1)));
    }
    const float HumDb = -14;
    void Sign() { if (_signed) { Say("Your name's under a long column of other people's. Some of them have signed out.", 5); return; } _signed = true; A.Ui.ShowDialog("SIGN-IN SHEET 162", "1. What day is it?  2. What did you have for breakfast?  3. Do you want to go in?", new[] { "No", "Yes", "Yes. Very much" }, i => Say(i == 0 ? "Next to the last box somebody has printed: GOOD. GO IN." : i == 1 ? "Next to the last box somebody has printed: THEN WHY." : "Next to the last box somebody has printed: GO HOME.", 6)); }

    // ---------------------------------------------------------------- hooks

    Vector3 Mid => W(Ball + new Vector3(0, 1.15f, 0));
    PlayerController? Caught() { PlayerController? best = null; foreach (var p in Players.All) if (p != Player && p.KillTimer >= 0 && _on.Contains(p.Slot) && p.GlobalPosition.DistanceTo(Mid) < 3) best ??= p; return best; }
    readonly HashSet<int> _on = new();   // (which players are on it: the fields above belong to whoever is in focus)
    void Hook(int n) { if (_hooks <= 0) { _pin = Player.GlobalPosition; _hookT = 0; _said = 0; _on.Add(Player.Slot); } _hooks = Mathf.Min(Most, _hooks + n); Player.Injuries += 0.07f; Player.CameraShake = 3; Sfx.Play3D(_n, AnnexMesh.AssetPath("snag162.wav"), 8); if (Log) GD.Print($"[162] player {Player.Slot} hooks {_hooks}"); }
    void Loose(string msg) { _hooks = 0; _on.Remove(Player.Slot); _pull = 0; var away = (Player.GlobalPosition - Mid) with { Y = 0 }; away = away.LengthSquared() > 0.01f ? away.Normalized() : W(new Vector3(0, 0, -1)) - W(default); Player.Teleport(Player.GlobalPosition + away * 0.8f, Mathf.Atan2(-away.X, -away.Z)); Say(msg, 6); if (Log) GD.Print($"[162] player {Player.Slot} free"); }
    void Touch()
    {
        if (_hooks > 0)
        {
            if (_hookT < Beat) { Hook(1); Say(_hooks > 11 ? "You pull. It pulls back. There's a needle in your sleeve now, and the sleeve's not the only thing it's in." : "Too fast. That's another one in.", 3); _hookT = 0; return; }
            _hookT = 0; _hooks--; Sfx.Play3D(_n, AnnexMesh.AssetPath("unhook162.wav"), 6); if (_hooks <= 0) Loose("The last one comes out. You take a step back, and look at the floor, and go on looking at it."); else if (_hooks % 3 == 0) Say($"Slowly. {_hooks} to go.", 3); return;
        }
        if (Caught() is { } mate)
        {
            if (!Gloved(Player)) { Say("You get hold of their arm, and then you can't let go of it.", 5); Hook(Start); return; } Sfx.Play3D(_n, AnnexMesh.AssetPath("unhook162.wav"), 6); using (Players.FocusOn(mate)) { _hooks -= 3; if (_hooks <= 0) Loose("Somebody's steel fingers have you by the collar. The last hook comes away."); } Say("You hold the line in one glove and turn the hook with the other.", 3); return;
        }
        if (Gloved(Player))
        {
            var s = _stuck.Keys.FirstOrDefault(Live.Here); if (s != null) { Free(s); Say("You work them off it a hook at a time. They don't thank you. They're still looking at it.", 5); return; }
            if (_taken >= 4) { Say("You could go on all day. It wouldn't get any smaller.", 4); return; } if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } _taken++; Inv.PickItem(Item("Tin of Fish Hooks", Hooks, PlayerLocal + Vector3.Up * 0.3f)); Sfx.Play3D(_n, AnnexMesh.AssetPath("unhook162.wav"), 6); Say("You pick off a tinful with the gloves, eyes on your hands.", 4); return;
        }
        Say("It isn't sharp so much as interested.", 4); Hook(Start);
    }
    /// <summary>The tin: a trap on the floor behind you, or a lock picked.</summary>
    readonly List<(Vector3 at, Node3D n)> _traps = new();
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName != Hooks) return false; var at = Player.GlobalPosition with { Y = AnnexWorld.Floor(A, Player.GlobalPosition) + 0.006f }; Inv.RemoveItem(it); Lay(at); Say("You string them across the floor on their own line. Step over it.", 4); return true;
    }
    void Lay(Vector3 at) { var n = AnnexModels.Make("trap162")!; Sent(n); A.AddChild(n); n.GlobalPosition = at; _traps.Add((at, n)); if (_traps.Count > 6) { _traps[0].n.QueueFree(); _traps.RemoveAt(0); } }
    void Traps() { for (int i = _traps.Count - 1; i >= 0; i--) { var (at, n) = _traps[i]; var h = NpcHuman.All.FirstOrDefault(q => Live.Here(q) && !q.IsDead && q.KnockedOut <= 0 && (q.GlobalPosition - at) is var d && Mathf.Abs(d.Y) < 1.2f && new Vector2(d.X, d.Z).Length() < 0.55f && ScpAttack.NumberOf(q) == null); if (h == null) continue; h.KnockOut(); h.KnockedOut = 70 * 14; Sfx.Play3D(n, AnnexMesh.AssetPath("snag162.wav"), 10); SayNear(at, "Somebody finds your fish hooks.", 4, 8); n.QueueFree(); _traps.RemoveAt(i); if (Log) GD.Print($"[162] trap caught {h.DisplayName}"); } }

    // ---------------------------------------------------------------- the pull

    bool Looking(PlayerController p) { if (p.EyesClosed || p.WearingNightVision == 3) return false; var c = p.Camera; var d = Mid - c.GlobalPosition; return d.Length() < 9.5f && (-c.GlobalBasis.Z).Dot(d.Normalized()) > 0.80f && AnnexWorld.Clear(A, c.GlobalPosition, Mid - d.Normalized() * (R + 0.35f)); }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (Player.KillTimer < 0) { _hooks = 0; _pull = 0; _on.Remove(Player.Slot); return; } float off = new Vector2(Player.GlobalPosition.X - Mid.X, Player.GlobalPosition.Z - Mid.Z).Length();
        if (_hooks > 0)
        {
            _on.Add(Player.Slot); _hookT += dt; _held += dt; AnnexEffects.SpeedThisTick(0); if (off > 3.5f) { _hooks = 0; _on.Remove(Player.Slot); return; } if (Player.GlobalPosition.DistanceTo(_pin) > 0.25f) Player.Teleport(_pin, Player.Rotation.Y); Player.Injuries += dt * 0.0022f * _hooks; Player.Bloodloss = Mathf.Min(100, Player.Bloodloss + dt * 0.05f * _hooks); A.Ui.Progress(_hookT < Beat ? "Hold still..." : "One hook. Slowly. (Interact)", Mathf.Clamp(_hookT / Beat, 0, 1));
            if (_said == 0 && _hookT > 0.6f) { _said = 1; Say("You're hooked. Wait for the line to go slack, then take ONE out. Don't pull.", 6); } if (Player.Injuries >= 4) Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 was removed from SCP-162 over the course of two days. Personnel who carried out the work have asked to go back.\""); return;
        }
        if (_force) { Player.ForceMove = 0; _force = false; } if (!Looking(Player)) { _pull = 0; return; }
        _pull = Mathf.Min(1, _pull + dt / 11 * (Gloved(Player) ? 0.5f : 1)); var to = Mid - Player.Camera.GlobalPosition; float yaw = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z)), pitch = Mathf.RadToDeg(Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length())); float k = Mathf.Min(0.2f, dt * 2.6f * _pull * _pull); Player.YawDeg += Mathf.Wrap(yaw - Player.YawDeg, -180, 180) * k; Player.NudgePitch += 0;
        if (_pull > 0.3f) { Player.ForceMove = 0.55f * (_pull - 0.3f); _force = true; } if (_pull > 0.12f && _said == 0) { _said = 1; Say("There's a needle near the middle with a red thread in it.", 4); } else if (_pull > 0.6f && _said == 1) { _said = 2; Say("It would only take a moment to touch it. Just the one.", 4); }
        if (off < R + 0.35f) { Player.ForceMove = 0; _force = false; Hook(Start); }
    }
    void People(float dt)
    {
        foreach (var h in NpcHuman.All) if (Live.Here(h) && !h.IsDead && h.KnockedOut <= 0 && h.Autonomous && !_stuck.ContainsKey(h) && ScpAttack.NumberOf(h) == null && L(h.GlobalPosition) is var l && InsideLocal(l) && l.Z > Z1 && h.CanSee(Mid)) { h.Compel(W(Ball + new Vector3(0, 0.7f, -1.45f)), Mid); if (new Vector2(l.X - Ball.X, l.Z - Ball.Z).Length() < R + 0.75f) { h.Release(); _stuck[h] = 0; h.State = 99; Sfx.Play3D(h, AnnexMesh.AssetPath("snag162.wav"), 10); SayNear(h, $"{char.ToUpper(h.Described[0])}{h.Described[1..]} has put both hands on it, and is smiling, and then isn't.", 5, 8); if (Log) GD.Print($"[162] caught {h.DisplayName}"); } }
        foreach (var (h, t) in _stuck.ToList()) { if (!Live.Here(h) || h.IsDead) { _stuck.Remove(h); continue; } _stuck[h] = t + dt; h.State = 99; if ((int)((t + dt) / 6) != (int)(t / 6)) h.Hurt(9); if (h.IsDead) SayNear(h, "The one on the ball has stopped asking to be left alone.", 5, 8); }
    }
    void Free(NpcHuman h) { _stuck.Remove(h); h.State = 0; h.GlobalPosition = W(new Vector3(-2.4f, 0.7f, Z1 - 1.2f)); if (Log) GD.Print($"[162] freed {h.DisplayName}"); }

    public override void Tick(float ft) { float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; _hh!.Play(PlayerInside); _hh.Hear(this, dt); if ((_look -= dt) <= 0) { _look = 0.25f; People(0.25f); Traps(); } if (Players.NearestDistance(W(Ball)) < 60) _n.RotationDegrees = new Vector3(0, 0.6f * Mathf.Sin(_t * 0.5f), 0); }
    public override void JoinerTick(float dt) { _hh!.Play(true); _hh.Hear(this, dt); }
    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("162")] = Live.Of(_taken, _signed); into[Live.Key("162") + ".traps"] = Live.List(_traps, t => Live.Of(t.at)); }
    public override void LoadLive(Dictionary<string, string> from) { if (Live.In(from, "162", 2, out var g)) { _taken = g.I(0); _signed = g.B(1); } foreach (var t in Live.Each(from, "162", ".traps")) Lay(t.V(0)); }
    public override void AfflictionsRestored() { _pin = Player.GlobalPosition; }
    public override string Describe() => $"pull {_pull:0.00} hooks {_hooks} t {_hookT:0.0} stuck [{string.Join(",", _stuck.Select(s => $"{s.Key.DisplayName} {s.Value:0}"))}] taken {_taken} traps {_traps.Count} player {PlayerLocal:0.0} yaw {Player.YawDeg - RootYawDeg:0} inj {Player.Injuries:0.00}";

    int _tst; NpcHuman? _tn; public override int StepTest => 24;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 162 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 3) P(Describe()); break;
            case "pull": if (_tst == 1) Go(new Vector3(Ball.X, 0, Ball.Z - 3.6f)); if (_tst % 3 == 0) P(Describe() + " | " + Messages.Text); break;
            case "away": if (_tst == 1) Go(new Vector3(Ball.X, 0, Ball.Z - 3.6f)); if (_tst == 6) { P(Describe()); Player.YawDeg += 180; } if (_tst is 7 or 12) P(Describe()); break;
            case "hook": if (_tst == 1) { Go(new Vector3(Ball.X, 0, Ball.Z - 1.75f)); Hook(Start); } if (_tst is 3 or 4) { Touch(); if (_tst == 4) Touch(); } if (_tst > 4 && _tst % 2 == 0 && _hooks > 0) Touch(); if (_tst % 4 == 0 || _tst == 3) P(Describe() + " | " + Messages.Text); break;
            case "gloves": if (_tst == 1) { Go(new Vector3(Ball.X, 0, Ball.Z - 1.9f)); Inv.PickItem(Item("Steel-Plate Gloves", Gloves, PlayerLocal)); } if (_tst == 2) { P(A.PressAt(Mid)); P(Describe() + " | " + Messages.Text); Go(new Vector3(0, 0, 1.5f)); UseItem(Inv.Slots.First(s => s?.Data.TempName == Hooks)!); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 1.5f), 0, "D-1620"); } if (_tst == 4) P(Describe() + $" ko {_tn!.KnockedOut:0}"); break;
            case "npc": if (_tst == 1) { Go(new Vector3(0, 0, 1.5f)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-2, 0, 5f), 180, "D-1620"); _tn.MakeAutonomous(HumanRole.ClassD, _tn.GlobalPosition, 0); _tn.Yaw = AnnexModule.YawToward(_tn.GlobalPosition, Mid); } if (_tst % 3 == 0) P(Describe() + $" npc {L(_tn!.GlobalPosition):0.0} hp {_tn.Health:0} dead {_tn.IsDead}"); if (_tst == 12 && _stuck.Count > 0) { Free(_tn!); } break;
        }
    }

    const string DocText = @"Item #: SCP-162

Object Class: Euclid

Special Containment Procedures: SCP-162 is to be kept in a sealed steel container. (See maintenance. - R.) Handling is to be done in steel-plate gloves and heavy armour. Anybody who tries to touch it without them, or who stops answering, is to be taken out of the room at once. Everybody who has worked with it is to be tested weekly for two weeks.

Description: SCP-162 is a mass of fish hooks, line, needles, scissors and other sharp things, in a rough ball about 2.4 m wide and 2.1 m high.

People who look at it want to touch it. The longer they look the more they want to. They have been known to hit whoever tries to stop them.

Whoever touches it is hooked at once. Struggling puts more in. So does being helped, unless the helper has the gloves.

People caught on it ask to be freed, and then ask to be left alone, and then ask to be freed.

Note: look at your own hands. It's the only advice I have that has worked. - Dr. G.";
}
