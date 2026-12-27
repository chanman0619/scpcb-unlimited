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
/// SCP-154 "Offensive Bracelets" (Kain Pathos Crow). User-approved card 2026-12-22. LCZ Level 3, Weapon Locker 8. Two bronze hoops worn on
/// one arm: hold fire to draw a bow that isn't there, let go, and a bone of that arm leaves it at three hundred metres a second. Silent, and it
/// goes through people (its own note, and a sound for all it meets: user 2026-12-27). Each shot costs health and the use of the arm for ten seconds; use it too often and the arm grows back wrong.
/// Starting numbers from the user's own Breach server: 30 a minute, 20 hp a shot, 10 back after ten seconds. No gore: a flash and a pale dart.
/// </summary>
public sealed class Scp154 : AnnexModule
{
    public override string Number => "154";
    public override string Title => "Offensive Bracelets";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 6.8f;
    public override float Depth => 13.5f;
    public override int EntranceKey => 3;   // the article names no clearance ("the required request forms"): Euclid class default, Level 3

    public const string Temp = "scp154"; const float H = 2.9f, Z1 = 4.6f, Back = 0.5f; internal const float DrawTime = 0.9f, Numb = 10, Cost = 1.0f;
    static readonly Vector3 Stand = new(0.35f, 0, 3.6f), Butt = new(0, 0, 12.7f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp154? _me;
    float _t; int _met; Node3D _case = null!; readonly List<(Node3D n, float t)> _stuck = new();
    // each player's own
    float _draw = -1, _arm, _back, _use, _bite, _tell; int _mut; bool _held;
    public override string[] Afflictions => new[] { "_arm", "_back", "_use", "_mut" };
    public override string[] PerPlayer => new[] { "_draw", "_arm", "_back", "_use", "_bite", "_tell", "_mut", "_held" };
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.33f, -0.1f, 2.95f), new Vector3(0.35f, 1.0f, 3.6f));
    public override float? PhotoFov => 40;
    public static void RegisterItems() => ItemTemplates.Register("SCP-154", Temp, "annexgen:bracelets154", "annexgen:icon:bracelets154", "", 1f / Units.BlitzToMeters).Snd(3);

    /// <summary>0 while it isn't being drawn, to 1 at full draw (the view in hand). Which arm it has become.</summary>
    public static float Drawn => _me is { } m ? Mathf.Clamp(m._draw / DrawTime, 0, 1) : 0; public static int Mutation => _me?._mut ?? 0; public static bool ArmOut => _me is { _arm: > 0 };

    public override void Build()
    {
        _me = this; float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg"); Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg"), H); foreach (var (x, z) in new[] { (-1.5f, 2.0f), (1.5f, 2.0f), (0f, 6.6f), (0f, 11.6f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.95f, 0.96f, 1f), z > 6 ? 3.0f : 2.0f, 8f);
        // the armoury: racks, a caged table, a counter across the mouth of the lane
        Model("gunrack154", new Vector3(-hw + 0.004f, 0, 1.75f), -90); Kit.Collider(new Vector3(-hw + 0.16f, 1.0f, 1.75f), new Vector3(0.3f, 1.6f, 1.5f)); Model("gunrack154", new Vector3(-hw + 0.004f, 0, 3.45f), -90); Kit.Collider(new Vector3(-hw + 0.16f, 1.0f, 3.45f), new Vector3(0.3f, 1.6f, 1.5f));
        Kit.Box(Stand + new Vector3(0, 0.42f, 0), new Vector3(0.78f, 0.84f, 0.5f), AnnexKit.Mat("metal3.jpg", new Color(0.62f, 0.66f, 0.64f)), 1f, true); Kit.Box(Stand + new Vector3(0, 0.85f, 0), new Vector3(0.84f, 0.03f, 0.56f), AnnexKit.Mat("wood.jpg"), 1f, false); Model("stand154", Stand + new Vector3(0, 0.866f, 0), 0); Kit.Collider(Stand + new Vector3(0, 0.899f, 0), new Vector3(0.28f, 0.066f, 0.18f)); Cage(); { var it = Item("SCP-154", Temp, Stand + new Vector3(0, 0.945f, 0)); Sent(it); }
        Model("desk", new Vector3(hw - 0.55f, 0, 1.6f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.6f), -88, 1f, true); Turn(Doc("Document SCP-154", DocText, new Vector3(hw - 0.62f, 0.79f, 2.0f)), -84); Turn(Doc("Range Notes 154", Notes, new Vector3(hw - 0.6f, 0.79f, 1.45f)), -95);
        Model("bin125", new Vector3(hw - 0.32f, 0, 2.75f), 90, true); Model("extinguisher", new Vector3(hw - 0.25f, 0, 0.55f), 90);
        // the lane: kerbs, markings, the butt and what's behind it
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * 1.45f, 0.55f, (Z1 + Depth) / 2 + 0.3f), new Vector3(0.12f, 1.1f, Depth - Z1 - 0.62f), AnnexKit.Mat("concrete.jpg", new Color(0.8f, 0.8f, 0.8f)), 1f, true); } for (int i = 1; i < 4; i++) Kit.Box(new Vector3(0, 0.003f, Z1 + i * 2f), new Vector3(2.7f, 0.006f, 0.06f), AnnexMesh.Solid(new Color(0.75f, 0.62f, 0.12f), 0.9f), 1f, false); Kit.Box(new Vector3(0, H / 2, Depth - 0.07f), new Vector3(2.9f, H - 0.02f, 0.12f), AnnexKit.Mat("metalpanels.jpg"), 1.4f, true); Model("target154", Butt, 0, true);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 2.45f, 0.5f, Z1 + 0.3f), new Vector3(1.88f, 1.0f, 0.4f), AnnexKit.Mat("metal3.jpg", new Color(0.7f, 0.75f, 0.72f)), 1f, true); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 2.45f, 1.02f, Z1 + 0.3f), new Vector3(1.9f, 0.04f, 0.5f), AnnexKit.Mat("wood.jpg"), 1f, false);
        WallMount(Model("photos154", new Vector3(hw - 0.004f, 1.6f, 3.5f), 90), "154 photos"); WallMount(Kit.Plate("WEAPON LOCKER 8\nSIGNED OUT BY THE PAIR, NOT SINGLY.", new Vector3(1.9f, 1.8f, WallT + 0.004f), 0, 0.95f, AnnexPlates.Style.Steel), "154 plate"); WallMount(Kit.Plate("RANGE IS LIVE.\nNOBODY PAST THE COUNTER.", new Vector3(hw - 0.004f, 1.7f, 6.4f), -90, 0.9f, AnnexPlates.Style.Danger), "154 danger");
        AnnexEffects.CuredAll += () => { if (_mut > 0 || _arm > 0) Say("Your arm is your arm again. You count the elbows, to be sure.", 6); _mut = 0; _use = 0; _arm = 0; }; AnnexEffects.Debuffs.Add(() => _arm > 0 ? ("arm", "Arm useless", true, _arm / Numb) : _mut > 0 ? ("arm", new[] { "", "Discoloured arm", "Unsteady arm", "Snake arm", "Unstable bone" }[_mut], _mut > 2, Mathf.Clamp(_use / 12, 0, 1)) : null);
        var old = PlayerGate.Gate; PlayerGate.Gate = (what, act) => _me == this && _arm > 0 && what != "talk" ? Refuse(what) : old?.Invoke(what, act) == true;
    }
    bool Refuse(string what) { if ((_tell -= 0) < _t) { _tell = _t + 3; Say(what == "door" ? "You lift your hand to the button. The hand stays where it is, hanging from your sleeve like a glove." : "Your arm won't take hold of it. Give it a few seconds: it's putting the bone back.", 4); } return true; }
    void Cage()
    {
        var st = AnnexModels12.Steel; Vector3 a = Stand + new Vector3(-0.62f, 0, -0.42f), b = Stand + new Vector3(0.62f, 0, 0.42f); foreach (float x in new[] { a.X, b.X }) foreach (float z in new[] { a.Z, b.Z }) AnnexMesh.Cyl(Root, new Vector3(x, H / 2, z), 0.02f, H - 0.006f, st, null, 14); for (int i = 0; i < 13; i++) { float z = Mathf.Lerp(a.Z, b.Z, i / 12f); if (i % 2 == 0) foreach (float x in new[] { a.X, b.X }) AnnexMesh.Cyl(Root, new Vector3(x, H / 2, z), 0.008f, H - 0.008f, st, null, 8); }
        for (int i = 1; i < 12; i++) AnnexMesh.Cyl(Root, new Vector3(Mathf.Lerp(a.X, b.X, i / 12f), H / 2, b.Z), 0.008f, H - 0.008f, st, null, 8); foreach (float y in new[] { 0.7f, 1.6f, 2.4f }) { foreach (float x in new[] { a.X, b.X }) AnnexMesh.Cyl(Root, new Vector3(x, y, Stand.Z), 0.011f, 0.84f, st, new Vector3(90, 0, 0), 8); AnnexMesh.Cyl(Root, new Vector3(Stand.X, y, b.Z), 0.011f, 1.24f, st, new Vector3(0, 0, 90), 8); } Kit.Collider(new Vector3(Stand.X, H / 2, b.Z), new Vector3(1.26f, H, 0.03f)); foreach (float x in new[] { a.X, b.X }) Kit.Collider(new Vector3(x, H / 2, Stand.Z), new Vector3(0.03f, H, 0.84f));
        // its front stands open, off the hinge
        _case = new Node3D { Position = new Vector3(a.X, 0, a.Z), RotationDegrees = new Vector3(0, 100, 0) }; Root.AddChild(_case); for (int i = 0; i <= 12; i++) AnnexMesh.Cyl(_case, new Vector3(i * 0.1f + 0.03f, 1.45f, 0), i is 0 or 12 ? 0.016f : 0.008f, 2.3f, st, null, 8); foreach (float y in new[] { 0.32f, 1.45f, 2.58f }) AnnexMesh.Cyl(_case, new Vector3(0.63f, y, 0), 0.012f, 1.2f, st, new Vector3(0, 0, 90), 8);
    }

    public override void Tick(float ft) { float dt = ft / 70f; _t += dt; for (int i = _stuck.Count - 1; i >= 0; i--) { var (n, t) = _stuck[i]; if (!GodotObject.IsInstanceValid(n) || _t > t) { if (GodotObject.IsInstanceValid(n)) { AnnexRoomSync.Spawned.Remove(n); n.QueueFree(); } _stuck.RemoveAt(i); } } }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (Player.KillTimer < 0) { _draw = -1; return; } if (_use > 0) _use = Mathf.Max(0, _use - dt / 75); if (_back > 0 && (_back -= dt) <= 0) Player.Injuries = Mathf.Max(0, Player.Injuries - Back);
        if (_arm > 0) { _arm -= dt; if (Inv.SelectedItem != null) Inv.SelectedItem = null; if (_arm <= 0) Grow(); }
        if (_mut == 3 && (_bite -= dt) < 0) { _bite = 9; Bite(); } bool on = Inv.SelectedItem?.Data.TempName == Temp && !Inv.InvOpen && _arm <= 0; bool down = on && (Player.UseDown || PlayerController.TestHold);
        if (!on) { _draw = -1; _held = false; return; }
        if (down && !_held && _draw < 0) { if (Player.Injuries >= 4 - Cost + 0.01f) { _held = true; Say("The bow flickers and goes out.", 5); return; } _held = true; _draw = 0; Sfx.Play3D(Player, AnnexMesh.AssetPath("draw154.wav"), 5, 0.7f); }
        else if (down && _draw >= 0) { _draw += dt; Player.Stamina = Mathf.Max(0, Player.Stamina - dt * 4); AnnexEffects.SpeedThisTick(0.75f); }
        else if (!down) { if (_draw >= DrawTime) Loose(); else if (_draw > 0.1f) Say("It comes apart in your hand. It wants to be drawn all the way.", 3); _draw = -1; _held = false; }
    }
    void Grow()
    {
        int was = _mut; if (_use >= 3) { float p = Mathf.Clamp((_use - 2.4f) * 0.22f, 0, 0.9f); if (Rng.NextDouble() < p) _mut = Mathf.Min(4, Mathf.Max(_mut + 1, _use > 8 ? 3 : 1)); }
        if (_mut == was) { Say(_mut == 0 ? "Pins and needles, from the shoulder down. You close your hand. It closes." : "Feeling comes back. It doesn't come back quite where it was.", 4); return; } if (Log) GD.Print($"[154] arm grows back wrong: {_mut} (use {_use:0.0})");
        Say(_mut switch { 1 => "Feeling comes back. The arm is the colour of a thunderstorm.", 2 => "Feeling comes back, and with it an extra joint. It has its own ideas about where straight ahead is.", 3 => "Feeling comes back. Something at the end of your sleeve tastes the air.", _ => "Feeling comes back, with a faint fizzing. You hold the arm well away from you. It's still attached." }, 7);
    }
    void Bite()
    {
        foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && !ScpAttack.Immune(h) && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.5f) { h.Hurt(18); h.Fear = 100; Sfx.Play3D(h, AnnexMesh.AssetPath("bite101.wav"), 8); Say($"Your arm bites {(h.Role == HumanRole.Guard ? "the guard" : "them")}. You say you're sorry. The arm doesn't.", 5); return; }
        if (Players.Multi) foreach (var p in Players.All) if (p != Player && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.3f) { p.Injuries += 0.4f; Sfx.Play3D(p, AnnexMesh.AssetPath("bite101.wav"), 8); return; }
    }

    void Loose()
    {
        var cam = Player.Camera; var from = cam.GlobalPosition; float sp = _mut >= 2 ? 0.07f : 0.004f; var dir = (-cam.GlobalBasis.Z + cam.GlobalBasis.X * Rnd(-sp, sp) + cam.GlobalBasis.Y * Rnd(-sp, sp)).Normalized(); var hit = A.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, from + dir * 70, 1 | DoorNode.DoorLayer)); float wall = hit.Count > 0 ? from.DistanceTo((Vector3)hit["position"]) : 70; var ends = new List<(float d, Vector3 at, bool thru)>(); _use++; bool boom = _mut == 4; int n = 0;
        void At(Node3D b, float feet, float tall, Action act) { var a = b.GlobalPosition with { Y = feet + 0.25f }; var z = b.GlobalPosition with { Y = feet + tall }; var pts = Geometry3D.GetClosestPointsBetweenSegments(from, from + dir * wall, a, z); if (pts[0].DistanceTo(pts[1]) > 0.36f) return; int had = n; act(); n++; ends.Add((from.DistanceTo(pts[0]), pts[0], n > had)); }
        foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && VisualStreamer.VisibleInTree(h)) At(h, h.GlobalPosition.Y - 0.7f, 1.7f, () => { if (ScpAttack.Immune(h)) { ScpAttack.Attempt(ScpAttack.NumberOf(h) ?? ""); n--; return; } h.TakeBullet(110, true); });
        foreach (var m in NpcMtf.All.ToList()) if (GodotObject.IsInstanceValid(m) && !m.IsDead) At(m, m.GlobalPosition.Y - 0.5f, 1.7f, () => m.TakeBullet(95));
        foreach (var c in IMeleeable.All.ToList()) if (c.Body is { } b && GodotObject.IsInstanceValid(b) && c.Alive && c is IShootable sh && ScpAttack.Allows(c.ScpNumber) && VisualStreamer.VisibleInTree(b)) At(b, b.GlobalPosition.Y, 1.5f, () => sh.Shot(110));
        Player.Injuries += Cost; _back = Numb; _arm = Numb; Inv.SelectedItem = null; AnnexHeldView.BowShot(Player); Player.CameraShake = Mathf.Max(Player.CameraShake, 5); Player.HurtBy(DeathKind.Default, from); A.Ui.Vignette(new Color(1f, 0.85f, 0.5f), 0.8f); NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec();   // (seen, it's an attack; it makes no noise to be heard by)
        // what it met, in order, each heard where it is: through somebody, or into something (a door rings)
        if (hit.Count > 0) { bool door = hit["collider"].As<Node>() is { } cn && (cn is CollisionObject3D { CollisionLayer: var cl } && (cl & DoorNode.DoorLayer) != 0); ends.Add((wall, from + dir * wall, false)); int k = 0; foreach (var (d, at, thru) in ends.OrderBy(e => e.d).Take(8)) { Fx("met", at.X, at.Y, at.Z, thru ? 2 : door && d == wall ? 1 : 0, 0.05f + d / 300 + 0.075f * k); k++; } } else foreach (var (d, at, thru) in ends) Fx("met", at.X, at.Y, at.Z, thru ? 2 : 0, 0.05f + d / 300);
        var end = from + dir * (wall - 0.09f); Fx("dart", from.X - cam.GlobalBasis.X.X * 0.1f, from.Y - 0.12f, from.Z - cam.GlobalBasis.X.Z * 0.1f, end.X, end.Y, end.Z); Say(n == 0 ? "A flash, and a note like a very big glass being struck. Your arm drops to your side, and stays there." : n == 1 ? "It goes in one side of them and out of the other, and on." : $"It goes through {n} of them, one after another.", 5); if (Log) GD.Print($"[154] shot {_use:0.0}: hits {n} injuries {Player.Injuries:0.0}");
        if (boom) { _mut = 1; _use = 2; Fx("boom", end.X, end.Y, end.Z); foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !ScpAttack.Immune(h) && h.GlobalPosition.DistanceTo(end) < 4) h.TakeBullet(120 * (1 - h.GlobalPosition.DistanceTo(end) / 5), true); foreach (var p in Players.All) if (p.GlobalPosition.DistanceTo(end) is < 4 and var d) { p.Injuries += 2.6f * (1 - d / 4.5f); p.CameraShake = 14; } NpcHuman.Noise(end, 40); AnnexNoise.Draw(A, end, 40); Say("The bone goes off like a grenade where it lands. So that was what the fizzing was.", 6); }
        if (Player.Injuries >= 4.4f) Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 was found with one arm considerably shorter than the other. SCP-154 has been returned to Weapon Locker 8. The request form was not filled in.\"");
    }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx == "boom") { var at = new Vector3(a[0], a[1], a[2]); var n = new Node3D(); A.AddChild(n); n.GlobalPosition = at; Sfx.Play3D(n, AnnexMesh.AssetPath("burst129.wav"), 50); var l = new OmniLight3D { LightColor = new Color(1, 0.8f, 0.5f), LightEnergy = 9, OmniRange = 8 }; n.AddChild(l); var tw0 = n.CreateTween(); tw0.TweenProperty(l, "light_energy", 0.0f, 0.5f); tw0.TweenCallback(Callable.From(n.QueueFree)).SetDelay(2); return; }
        if (fx == "met")
        {
            var n = new Node3D(); A.AddChild(n); n.GlobalPosition = new Vector3(a[0], a[1], a[2]); int kind = (int)a[3]; _met++; var tw1 = n.CreateTween(); tw1.TweenInterval(a[4]); tw1.TweenCallback(Callable.From(() => Sfx.Play3D(n, AnnexMesh.AssetPath(kind switch { 2 => $"thru154_{Rng.Next(3)}.wav", 1 => "hit154_m.wav", _ => $"hit154_{Rng.Next(2)}.wav" }), kind == 2 ? 14 : 18))); tw1.TweenInterval(2.5f); tw1.TweenCallback(Callable.From(n.QueueFree)); return;
        }
        if (fx != "dart") return; var f = new Vector3(a[0], a[1], a[2]); var t = new Vector3(a[3], a[4], a[5]); var d = AnnexModels.Make("dart154")!; A.AddChild(d); d.GlobalPosition = f; Streak(f, t); if (f.DistanceTo(t) > 0.2f) { d.LookAt(t, Mathf.Abs((t - f).Normalized().Y) > 0.98f ? Vector3.Right : Vector3.Up); d.RotateObjectLocal(Vector3.Up, Mathf.Pi); } var lt = new OmniLight3D { LightColor = new Color(1, 0.86f, 0.55f), LightEnergy = 4, OmniRange = 5 }; d.AddChild(lt); var tw = d.CreateTween(); tw.TweenProperty(d, "global_position", t, Mathf.Clamp(f.DistanceTo(t) / 300f, 0.03f, 0.2f)); tw.Parallel().TweenProperty(lt, "light_energy", 0.0f, 0.25f); { var bow = new Node3D(); A.AddChild(bow); bow.GlobalPosition = f; Sfx.Play3D(bow, AnnexMesh.AssetPath("loose154.wav"), 14); var tb = bow.CreateTween(); tb.TweenInterval(3); tb.TweenCallback(Callable.From(bow.QueueFree)); } _stuck.Add((d, _t + 90)); if (_stuck.Count > 12) { if (GodotObject.IsInstanceValid(_stuck[0].n)) _stuck[0].n.QueueFree(); _stuck.RemoveAt(0); }
    }
    /// <summary>The line it went along, for a moment: it's too quick to be seen going.</summary>
    void Streak(Vector3 f, Vector3 t)
    {
        float l = f.DistanceTo(t); if (l < 0.6f) return; var m = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.86f, 0.55f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add }; var n = new Node3D(); A.AddChild(n); var dir = (t - f) / l; n.GlobalPosition = f.Lerp(t, 0.5f) + dir * 0.2f; n.LookAt(t, Mathf.Abs(dir.Y) > 0.98f ? Vector3.Right : Vector3.Up);
        var c = AnnexMesh.Cyl(n, Vector3.Zero, 0.009f, l - 0.4f, m, new Vector3(-90, 0, 0), 8, 0.004f); c.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; var tw = n.CreateTween(); tw.TweenProperty(m, "albedo_color:a", 0f, 0.32f); tw.Parallel().TweenProperty(c, "scale", new Vector3(0.2f, 1, 0.2f), 0.32f); tw.TweenCallback(Callable.From(n.QueueFree));
    }
    public override string Describe() => $"draw {_draw:0.00} arm {_arm:0.0} back {_back:0.0} use {_use:0.0} mutation {_mut} injuries {Player.Injuries:0.00} held {Inv.SelectedItem?.Data.TempName ?? "-"} arm in view {AnnexHeldView.BowArmShown} met {_met} kill {Player.KillTimer:0}";

    int _tst; readonly List<NpcHuman> _tn = new(); public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 154 {arg}: {s}"); _tst++; void Hold() { var it = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp); if (it == null) { Inv.PickItem(Item("SCP-154", Temp, PlayerLocal + Vector3.Up)); it = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp); } Inv.SelectedItem = it; }
        if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, Z1 + 0.6f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = 3; }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "shoot": if (_tst == 2) { for (int i = 0; i < 3; i++) { var h = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 7 + i), 0, $"D-154{i}"); h.State = 99; _tn.Add(h); } } if (_tst == 4) { Hold(); PlayerController.TestHold = true; } if (_tst == 9) { PlayerController.TestHold = false; } if (_tst is 6 or 11 or 20 or 29) P(Describe() + $" dead {_tn.Count(h => h.IsDead)}/3"); break;
            case "over": PlayerController.TestHold = false; if (_tst % 6 == 2) { Player.Injuries = 0; Hold(); _arm = 0; _use = 3 + _tst / 3f; Loose(); } if (_tst % 6 == 4) { _arm = 0.01f; } if (_tst % 6 == 0) P(Describe()); break;
            case "boom": if (_tst == 2) { _mut = 4; Hold(); Loose(); } if (_tst is 3 or 8) P(Describe()); break;
            case "door": if (_tst == 2) { Hold(); Loose(); P($"door refused {PlayerGate.Stop("door", () => { })} item refused {PlayerGate.Stop("item", () => { })}"); } if (_tst == 28) P($"door refused {PlayerGate.Stop("door", () => { })} {Describe()}"); break;
        }
    }

    const string DocText = @"Item #: SCP-154

Object Class: Euclid

Special Containment Procedures: SCP-154 is kept in Weapon Locker 8. Staff who wish to study it or use it must hand in the forms. Anybody who removes it without the forms is to be shot.

Description: SCP-154 is a pair of bronze bracelets: copper, tin, a little arsenic.

Put both on one arm. Hold that arm straight out, and bring the other hand up to its elbow, as an archer would. Concentrate. The bracelets glow, and there's a bow in your hand. It isn't there, in any way we can measure, and it can be drawn.

There is no string and there are no arrows. When you let go, something leaves the bow, in a straight line, at over 300 metres per second. It goes through what's in front of it, and through what's behind that.

There is no report, as a gun has. There is one note, like a large glass being struck, and people two rooms off have not looked up at it.

[The rest of this page has been removed. Apply to Weapon Locker 8.]";

    const string Notes = @"RANGE NOTES, LOCKER 8

- No bang. A note, rather a nice one, and then whatever it hit. It went through the plate, the gel, the second gel and Dr. Hume's lunch.

- It has to be drawn all the way. Let go early and it simply comes apart.

- It shoots where you look. There's no drop to allow for: we've measured the lane, and it ran out of lane.

- Three people have asked for it as a side arm. All three forms are in the tray. The tray is where they'll stay.

(The lower half of the sheet has been torn off, neatly, along a ruler.)";
}
