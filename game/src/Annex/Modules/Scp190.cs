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
/// SCP-190 "A Prize Toybox" (Raaxis, rewritten by Drewbear). User-approved card 2026-12-22 with one change: SINGLE-USE TOYS. An old box with a circus
/// carved on it, that creeps about when nobody's looking, and what's left of what came out of it: a ball that won't stop and knocks people down, an elephant
/// that weighs three hundred grams and stamps like three tons, and a red rod that ties the arms of whoever it's pointed at. Each works once, and then it isn't
/// there. Every few minutes there's an organ playing somewhere near the locker, and people come to see.
/// </summary>
public sealed class Scp190 : AnnexModule
{
    public override string Number => "190";
    public override string Title => "A Prize Toybox";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8.4f;
    public override float Depth => 11.2f;
    public override int EntranceKey => 2;

    public const string Ball = "ball190", Elephant = "elephant190", Rod = "rod190"; const float H = 3.3f, Z1 = 6.2f, R = 0.055f; const int Bounces = 37; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Vector3 Table = new(-1.2f, 0, 4.4f), Box = Table + new Vector3(0, 0.756f, 0), Shelf = new(3.75f, 0, 8.4f);
    public override (Vector3 eye, Vector3 at) Photo => (Box + new Vector3(-0.3f, -0.95f, -0.86f), Box + new Vector3(0, 0.13f, 0)); public override float? PhotoFov => 46;
    public static void RegisterItems() { const float S = 1f / Units.BlitzToMeters; ItemTemplates.Register("Striped Ball", Ball, "annexgen:ball190", "annexgen:icon:ball190", "", S).Snd(1); ItemTemplates.Register("Felt Elephant", Elephant, "annexgen:elephant190", "annexgen:icon:elephant190", "", S).Snd(0); ItemTemplates.Register("Red Rod", Rod, "annexgen:rod190", "annexgen:icon:rod190", "", S).Snd(1); }

    // ---------------------------------------------------------------- the ball

    AnnexThrow? _fly; readonly AnnexWindup _wind = new(); int _n; float _speed; ItemNode? _ball; int _down;
    void Throw(ItemNode it) { if (_fly is { Done: false }) return; _ball = it; _n = 0; _down = 0; _speed = 9.5f; _fly = AnnexThrow.Throw(Inv, it, _speed, R); _fly.Bounce = 1f; _fly.Struck = _ => { _n++; _speed = Mathf.Min(13.5f, _speed + 0.35f); Fx("bounce", _fly!.P.X, _fly.P.Y, _fly.P.Z, _n % 3); }; _fly.Hit = Bowl; if (Log) GD.Print("[190] the ball is thrown"); }
    /// <summary>It goes through people like skittles, and on.</summary>
    bool Bowl(PlayerController? p, NpcHuman? h)
    {
        Fx("bounce", _fly!.P.X, _fly.P.Y, _fly.P.Z, 0); if (h != null) { if (h.KnockedOut > 0) return false; _down++; h.Flinch(_fly.P - _fly.V.Normalized(), true); if (!h.Undying && h.State != 99) { h.KnockOut(); } if (Log) GD.Print($"[190] the ball: {h.DisplayName} is down"); }
        else if (p != null) using (Players.FocusOn(p)) { p.CameraShake = 6; p.Injuries += 0.25f; AnnexEffects.Slow(0.35f, 70 * 5); Say("It takes your legs from under you, and goes on without you.", 4); } return false;
    }
    void Bouncing(float dt)
    {
        if (_fly == null) return; if (_ball != null && GodotObject.IsInstanceValid(_ball) && !_fly.Done)
        {
            // it never slows: whatever the wall took, it has back
            if (_n > 0 || _fly.Age > 0.8f) { var v = _fly.V; float l = v.Length(); if (l > 0.05f) { var flat = v with { Y = 0 }; if (flat.Length() < _speed * 0.45f) v += (flat.LengthSquared() > 0.01f ? flat.Normalized() : new Vector3(Mathf.Sin(_fly.Age * 9), 0, Mathf.Cos(_fly.Age * 9))) * _speed * 0.3f; if (v.Y is > -0.6f and < 0.6f) v.Y += 1.6f * dt * 20; _fly.V = v.Normalized() * _speed; } }
            _fly.Step(dt); foreach (var m in AnnexVoid.Monsters(A)) if (m is not NpcHuman && _fly.Age > 0.2f && m.GlobalPosition.DistanceTo(_fly.P) < 1.1f && _hit.Add(m)) { AnnexVoid.Stun(m, 9); _down++; Fx("bounce", _fly.P.X, _fly.P.Y, _fly.P.Z, 0); if (Log) GD.Print($"[190] the ball: {m.Name} is stunned"); }
        }
        if (!_fly.Done && _n < Bounces) return; var at = _fly.P; _fly.Stop(); _fly = null; _hit.Clear(); Vanish(_ball, at); if (Log) GD.Print($"[190] the ball is gone after {_n} bounces, {_down} down");
    }
    readonly HashSet<Node3D> _hit = new();
    void Vanish(ItemNode? it, Vector3 at) { if (it != null && GodotObject.IsInstanceValid(it)) AnnexVoid.RemoveItem(A, it); Fx("gone", at.X, at.Y, at.Z); }

    // ---------------------------------------------------------------- the elephant

    ItemNode? _eleph; float _et = -1; Vector3 _eAt; int _stamps; const float First = 1.5f, Every = 0.95f, Radius = 9f;
    void SetDown(ItemNode it)
    {
        var p = Player; var d = (-p.Camera.GlobalBasis.Z with { Y = 0 }).Normalized(); var to = p.GlobalPosition + d * 1.5f; if (!AnnexWorld.Clear(A, p.GlobalPosition, to)) to = p.GlobalPosition + d * 0.45f; to.Y = AnnexWorld.Floor(A, to) + 0.01f; Inv.SelectedItem = null; Inv.DropItem(it); it.Flying = true; it.GlobalPosition = to; it.GlobalRotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0); _eleph = it; _eAt = to; _et = 0; _stamps = 0; Fx("trumpet", to.X, to.Y, to.Z); if (Log) GD.Print("[190] the elephant is put down");
    }
    void Stamping(float dt)
    {
        if (_et < 0) return; if (_eleph == null || !GodotObject.IsInstanceValid(_eleph)) { _et = -1; return; } _et += dt; float t = (_et - First + Every * 0.5f) / Every, u = t - Mathf.Floor(t); float y = t < 0 ? 0 : u < 0.5f ? Mathf.Sin(u * 2 * Mathf.Pi) * 0.42f : 0, tilt = t < 0 ? 0.12f * Mathf.Sin(_et * 14) * Mathf.Clamp(_et * 2, 0, 1) : u < 0.5f ? Mathf.Sin(u * 2 * Mathf.Pi) * 0.55f : 0;
        _eleph.GlobalPosition = _eAt + Vector3.Up * y; var yaw = _eleph.GlobalRotation.Y; _eleph.GlobalRotation = new Vector3(tilt, yaw, 0); if (_et >= First + _stamps * Every) { if (_stamps == 3) { var at = _eAt + Vector3.Up * 0.2f; _eleph.Flying = false; Vanish(_eleph, at); _eleph = null; _et = -1; return; } _stamps++; Stamp(); }
    }
    void Stamp()
    {
        Fx("stamp", _eAt.X, _eAt.Y, _eAt.Z); int n = 0; bool Same(Vector3 p) => Mathf.Abs(p.Y - _eAt.Y) < 2.2f && p.DistanceTo(_eAt) < Radius;
        foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && Same(h.GlobalPosition) && !A.Humans.Contains(h) | h.Autonomous) { h.Flinch(_eAt, true); h.StandDown(); if (!h.Undying && h.State != 99 && h.KnockedOut <= 0 && (_stamps == 3 || h.GlobalPosition.DistanceTo(_eAt) < 3.5f)) { h.KnockOut(); h.KnockedOut = 70 * 8; } n++; }
        foreach (var m in AnnexVoid.Monsters(A)) if (m is not NpcHuman && Same(m.GlobalPosition)) { AnnexVoid.Stun(m, _stamps == 3 ? 8 : 3); n++; }
        foreach (var p in Players.All) if (p.KillTimer >= 0 && Same(p.GlobalPosition) && p.GlobalPosition.DistanceTo(_eAt) is var d) using (Players.FocusOn(p)) if (d > 1.0f) AnnexEffects.Slow(0.7f, 85); if (Log) GD.Print($"[190] stamp {_stamps}: {n} staggered");
    }

    // ---------------------------------------------------------------- the rod

    readonly List<(NpcHuman h, Node3D? band)> _tied = new(); const float TiedFor = 150;
    bool Tie(ItemNode held)
    {
        var eye = Player.Camera.GlobalPosition; var dir = -Player.Camera.GlobalBasis.Z; Node3D? best = null; float bd = 2.9f;
        foreach (var n in NpcHuman.All.Cast<Node3D>().Concat(AnnexVoid.Monsters(A)).Concat(NpcMtf.All)) { if (!GodotObject.IsInstanceValid(n) || !n.IsVisibleInTree() || n is NpcHuman { IsDead: true } or NpcMtf { IsDead: true }) continue; for (int i = 0; i < 3; i++) { var d = n.GlobalPosition + Vector3.Up * (i * 0.4f - 0.1f) - eye; float l = d.Length(); if (l < bd && d.Dot(dir) > 0.93f * l && AnnexWorld.Clear(A, eye, eye + d * 0.85f)) { bd = l; best = n; } } }
        if (best == null) { Say("It twitches in your hand, looking for somebody's arms.", 3); return true; } Inv.SelectedItem = null; var at = best.GlobalPosition; Vanish(held, at + Vector3.Up * 0.3f);
        if (best is NpcHuman h) { h.Tied190 = TiedFor; h.StandDown(); Fx("tie", at.X, at.Y, at.Z, TiedFor); SayNear(h, Of($"{h.DisplayName}: \"What the... my ARMS!\"", $"{h.DisplayName}: \"That's a bow. You've tied my arms in a BOW.\"", $"{h.DisplayName} looks down. They try one arm, and then the other. It's a very good knot."), 5); if (Log) GD.Print($"[190] {h.DisplayName} is tied"); }
        else { AnnexVoid.Stun(best, 14); Fx("tie", at.X, at.Y, at.Z, 0); Say("It goes round and round it, too quick to follow, and pulls tight.", 4); if (Log) GD.Print($"[190] {best.Name} is tied up"); } return true;
    }
    static string Of(params string[] s) => s[Rand(0, s.Length - 1)];
    /// <summary>Whoever is tied: their arms stay where they've been put, and nothing in them is any use.</summary>
    void Knots(float dt, bool host)
    {
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && h.Tied190 > 0 && !_tied.Any(t => t.h == h)) _tied.Add((h, h.Band190(AnnexMesh.Solid(new Color(0.62f, 0.05f, 0.04f), 0.35f))));
        for (int i = _tied.Count - 1; i >= 0; i--)
        {
            var (h, band) = _tied[i]; bool here = GodotObject.IsInstanceValid(h); if (here) h.Tied190 -= dt; if (here && h.Tied190 > 0 && !h.IsDead) { if (h.KnockedOut <= 0) { var f = h.Forward3(); var s = f.Cross(Vector3.Up); var c = h.GlobalPosition + Vector3.Up * 0.36f + f * 0.2f; h.ReachR = c - s * 0.1f; h.ReachL = c + s * 0.1f; } if (host) h.StandDown(); continue; }
            if (here) { h.Tied190 = 0; h.ReachR = h.ReachL = null; if (host && !h.IsDead) SayNear(h, $"{h.DisplayName} finds the end of it, and pulls. It isn't there any more.", 4); } if (band != null && GodotObject.IsInstanceValid(band)) band.QueueFree(); _tied.RemoveAt(i);
        }
    }

    public override bool UseItem(ItemNode it) { if (it.Data.TempName is not (Ball or Elephant or Rod)) return false; Inv.SelectedItem = it; Say(it.Data.TempName switch { Ball => "You hold the ball. It's warm, and it's already bouncing a little. Click to throw it, and then keep out of the way.", Elephant => "You hold the elephant. It's three hundred grams of felt. Click to put it down, and stand back.", _ => "You hold the rod. Click on somebody to see whose arms it likes." }, 5); return true; }
    public override bool HeldClick(ItemNode held) { switch (held.Data.TempName) { case Ball: _wind.Start(held, Player); return true; case Elephant: SetDown(held); return true; case Rod: return Tie(held); } return false; }

    // ---------------------------------------------------------------- the box

    Node3D _box = null!, _lid = null!; readonly List<(Node3D n, float x, float ph)> _beasts = new(); float _openT, _crawl, _music = 40, _near; bool _open; AudioStreamPlayer3D? _organ; sealed class Comer { public NpcHuman H = null!; public float T; public List<Vector3> Way = new(); public int I; } readonly List<Comer> _came = new();
    void Lid() { _open = !_open; Fx("lid", _open ? 1 : 0); if (_open) Say("Seventeen marbles, two green chalks, and a pack of cards. That's all there is in it. It seems to be waiting for you to choose.", 7); }
    void Inside() { if (!_open) { Lid(); return; } Say((_look++ % 4) switch { 0 => "The cards won't come out. They aren't stuck. Every time you lift the pack you find you've put it back.", 1 => "Seventeen marbles. You counted them twice, and you don't know why you did.", 2 => "Two bits of green chalk. One of them has been chewed.", _ => "There's room for something else in here. You have the idea that it knows what you'd like." }, 6); }
    int _look; float _side;

    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (_wind.Step(dt, out var held, out var by)) using (Players.FocusOn(by)) Throw(held); Bouncing(dt); Stamping(dt); Knots(dt, true); Move(dt); if (Annex.PhotoMode) return;
        if (_open && PlayerInside && Player.GlobalPosition.DistanceTo(W(Box)) < 1.6f) { if ((_near += dt) > 9) { _near = -40; Say("You find you've been standing here with your hand on the edge of it. You don't know how long.", 5); } } else if (_near > 0) _near = 0;
        // the organ, and who comes to it
        for (int i = _came.Count - 1; i >= 0; i--) { var c = _came[i]; var h = c.H; c.T -= dt; bool gone = !Live.Here(h) || h.IsDead || h.CompelAt == null; if (!gone && c.I < c.Way.Count - 1 && new Vector2(h.GlobalPosition.X - c.Way[c.I].X, h.GlobalPosition.Z - c.Way[c.I].Z).Length() < 0.55f) { c.I++; h.Compel(c.Way[c.I], c.I == c.Way.Count - 1 ? W(Box) : null); } if (!gone && c.T <= 0) { h.Release(); gone = true; if (c.I == c.Way.Count - 1) SayNear(h, Of($"{h.DisplayName}: \"I could have sworn there was music.\"", $"{h.DisplayName}: \"I had one of these. No I didn't.\"", $"{h.DisplayName} takes a step back from the box, and wipes their hands."), 5); } if (gone) _came.RemoveAt(i); else if (h.CompelHeld > 0 && c.T > 9 && c.I == c.Way.Count - 1) c.T = 9; }
        if ((_music -= dt) > 0) return; _music = Rnd(170, 260); Play();
    }
    void Play()
    {
        Fx("organ"); if (Entrance is not { Open: true }) return; var home = W(Table + new Vector3(0, 0.64f, -1.05f)); int n = 0;
        foreach (var h in NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.Autonomous && !h.Down && !h.InParty && h.CompelAt == null && h.Role is HumanRole.ClassD or HumanRole.Scientist && !A.Modules.Any(m => m.InsideLocal(m.L(h.GlobalPosition))) && Mathf.Abs(h.GlobalPosition.Y - home.Y) < 2 && h.GlobalPosition.DistanceTo(home) < 26).OrderBy(h => h.GlobalPosition.DistanceSquaredTo(home)).Take(2).ToList()) { var c = new Comer { H = h, T = 60 }; c.Way.AddRange(AnnexWorld.Route(A, h.GlobalPosition, W(new Vector3(0, 0.64f, -1.3f)), d => d.Open || d.Data.KeyCard <= 0)); foreach (var q in new[] { new Vector3(0, 0.64f, -1.0f), new Vector3(0, 0.64f, 1.0f), Table + new Vector3(n * 0.8f - 0.3f, 0.64f, -1.05f) }) c.Way.Add(W(q)); h.Compel(c.Way[0]); _came.Add(c); n++; if (Log) GD.Print($"[190] {h.DisplayName} comes to the music"); }
    }
    public override void JoinerTick(float dt) { Knots(dt, false); Move(dt); }
    /// <summary>The lid, and the animals along the sides: a few millimetres at a time, and more when they aren't being looked at.</summary>
    void Move(float dt)
    {
        if (_open && _openT < 1 || !_open && _openT > 0) { _openT = Mathf.MoveToward(_openT, _open ? 1 : 0, dt / 0.9f); _lid.RotationDegrees = new Vector3(Mathf.SmoothStep(0, 1, _openT) * 104, 0, 0); } if (!PlayerInside) return;
        _crawl += dt * (Sees(Box, 9) && LookAt(Box) > 0.9f ? 0.12f : 1.1f); if ((_side += dt) < 0.1f) return; _side = 0; foreach (var (n, x, ph) in _beasts) { float o = 0.032f * Mathf.Sin(_crawl * 0.11f + ph * 0.9f); n.Position = n.Name.ToString()[1] < '5' ? n.Position with { X = x + o, Y = 0.13f + 0.004f * Mathf.Sin(_crawl * 0.7f + ph) } : n.Position with { Z = x + o }; n.Rotation = n.Rotation with { Z = 0.09f * Mathf.Sin(_crawl * 0.9f + ph * 2) }; }
    }
    public override void PlayFx(string fx, float[] a)
    {
        var at = a.Length >= 3 ? L(new Vector3(a[0], a[1], a[2])) : Box; switch (fx)
        {
            case "bounce": Sound(AnnexMesh.AssetPath($"bounce190_{(int)a[3]}.wav"), at, 14); break;
            case "trumpet": Sound(AnnexMesh.AssetPath("trumpet190.wav"), at, 16); break;
            case "stamp": Sound(AnnexMesh.AssetPath("stomp190.wav"), at, 26); if (Players.Local is { } p && p.GlobalPosition.DistanceTo(W(at)) is < 16 and var d) p.CameraShake = Mathf.Max(p.CameraShake, 7 * (1 - d / 16)); Puff(at, 26, 2.6f); break;
            case "gone": Sound(AnnexMesh.AssetPath("gone190.wav"), at, 9); Puff(at, 12, 0.7f, true); break;
            case "lid": _open = a[0] > 0; Sound(AnnexMesh.AssetPath("lid190.wav"), Box, 6); break;
            case "organ": if (_organ == null || !GodotObject.IsInstanceValid(_organ)) _organ = Sound(AnnexMesh.AssetPath("calliope190.wav"), Box, 21, 0.5f).Player; else _organ.Play(); break;
            case "tie": Sound(AnnexMesh.AssetPath("knot190.wav"), at, 9); if (a[3] > 0 && NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && n.GlobalPosition.DistanceTo(W(at)) < 1.6f).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(W(at))).FirstOrDefault() is { } h) h.Tied190 = a[3]; break;
        }
    }
    void Puff(Vector3 at, int n, float speed, bool bright = false)
    {
        var p = new CpuParticles3D { OneShot = true, Explosiveness = 0.95f, Amount = n, Lifetime = bright ? 0.7f : 1.1f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up, EmissionRingRadius = bright ? 0.08f : 0.35f, EmissionRingInnerRadius = 0.02f, EmissionRingHeight = 0.05f, Direction = Vector3.Up, Spread = bright ? 180 : 82, InitialVelocityMin = speed * 0.4f, InitialVelocityMax = speed, Gravity = Vector3.Down * (bright ? 1.2f : 2.2f), DampingMin = 1.5f, DampingMax = 3, ScaleAmountMin = 0.4f, ScaleAmountMax = 1, Mesh = new BoxMesh { Size = Vector3.One * (bright ? 0.014f : 0.035f), Material = bright ? AnnexMesh.Solid(new Color(0.85f, 0.66f, 0.25f), 0.6f) : AnnexMesh.Solid(new Color(0.5f, 0.48f, 0.44f), 1f) } };
        A.AddChild(p); p.GlobalPosition = W(at) + Vector3.Up * 0.03f; p.Emitting = true; p.Finished += p.QueueFree;
    }

    // ---------------------------------------------------------------- the rooms

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.76f, 0.68f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.66f, 0.62f, 0.54f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(hw + 2.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 3.1f, 3.6f, 1.0f, 2.2f, true)); Door(new Vector3(2.4f, 0, Z1), 0, 0).Vertical = true;
        Kit.Light(new Vector3(-1.1f, H - 0.12f, 3.6f), new Color(1f, 0.93f, 0.8f), 3.6f, 7.5f); Kit.Light(new Vector3(2.4f, H - 0.12f, 2.2f), new Color(1f, 0.93f, 0.8f), 2.8f, 6.5f); Kit.Light(new Vector3(-0.8f, H - 0.12f, 8.8f), new Color(0.95f, 0.97f, 1f), 4.0f, 8f); Kit.Light(new Vector3(2.9f, H - 0.12f, 8.6f), new Color(1f, 0.94f, 0.82f), 2.2f, 5f);
        // Security Locker 23, and what was in it
        Model("locker190", new Vector3(-3.55f, 0, Z1 - WallT / 2 - 0.31f), 0, true); WallMount(Kit.Plate("SECURITY LOCKER 23", new Vector3(-3.35f, 2.35f, Z1 - WallT / 2 - 0.014f), 180, 0.95f, AnnexPlates.Style.White), "190 locker"); Model("table190", Table, 0); Kit.Collider(Table + new Vector3(0, 0.3775f, 0), new Vector3(1.5f, 0.755f, 0.85f)); _box = Model("box190", Box, 0); Kit.Collider(Box + new Vector3(0, 0.15f, 0), new Vector3(0.7f, 0.3f, 0.5f)); _lid = (Node3D)_box.FindChild("Lid", true, false);
        for (int i = 0; i < 8; i++) if (_box.FindChild("A" + i, true, false) is Node3D n) _beasts.Add((n, i < 5 ? n.Position.X : n.Position.Z, i * 1.7f)); ClickBox(Box + new Vector3(0, 0.33f, 0), new Vector3(0.34f, 0.06f, 0.24f), 2.2f, Inside); ClickBox(Box + new Vector3(0, 0.12f, -0.25f), new Vector3(0.3f, 0.1f, 0.05f), 2.2f, Lid);
        Model("desk", new Vector3(hw - 0.55f, 0, 2.6f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 2.6f), -90, 1f, true); Turn(Doc("Document SCP-190", DocText, new Vector3(hw - 0.62f, 0.79f, 2.9f)), -86); Turn(Doc("Locker 23 Night Log", NightLog, new Vector3(hw - 0.6f, 0.79f, 2.3f)), -97); WallMount(Model("board190", new Vector3(-hw + 0.004f, 1.65f, 2.4f), -90), "190 board"); ClickBox(new Vector3(-hw + 0.05f, 1.65f, 2.4f), new Vector3(0.05f, 0.44f, 0.6f), 2.6f, () => A.Ui.ShowPicture(AnnexMesh.Tex("board190.png").AlbedoTexture, "Each one works once."));
        WallMount(Kit.Plate("IF YOU HEAR AN ORGAN, STAY AT YOUR POST.\nIT'S NOT FOR YOU.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.Caution), "190 organ"); var g = Human(NpcHuman.Kind.Guard, new Vector3(1.2f, 0, 2.0f), 30, "Officer Tran"); g.PostIn(this, 30);
        // the test room: a bare wall with dents in it, a line on the floor, a shelf
        WallMount(Model("dents190", new Vector3(-0.7f, 1.45f, Depth - 0.0005f), 0), "190 dents"); foreach (var (x, z, a) in new[] { (-0.8f, 7.5f, 0f) }) Kit.Box(new Vector3(x, 0.0025f, z), new Vector3(4.6f, 0.005f, 0.07f), AnnexMesh.Solid(new Color(0.65f, 0.12f, 0.08f), 0.95f), 1, false);
        WallMount(Model("wallshelf190", new Vector3(hw - 0.004f, 1.05f, Shelf.Z), 90), "190 shelf"); Kit.Collider(new Vector3(hw - 0.164f, 1.05f, Shelf.Z), new Vector3(0.32f, 0.03f, 1.6f)); foreach (var (name, t, z, yaw) in new[] { ("Striped Ball", Ball, -0.5f, 20f), ("Felt Elephant", Elephant, 0f, 100f), ("Red Rod", Rod, 0.52f, 14f) }) Turn(Item(name, t, new Vector3(hw - 0.17f, 1.075f, Shelf.Z + z)), yaw);
        WallMount(Kit.Plate("ONE GO EACH.", new Vector3(hw - 0.014f, 1.62f, Shelf.Z), -90, 0.5f, AnnexPlates.Style.White), "190 one go"); Model("chair177", new Vector3(-3.5f, 0, 7.0f), 100, true); foreach (float z in new[] { 9.2f, 9.9f }) Model("mat190", new Vector3(-3.4f, 0, z), 90);
    }

    // ---------------------------------------------------------------- saves and tests

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("190")] = Live.Of(_open, _music);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "190", 2, out var s)) return; _open = s.B(0); _music = s.F(1); _fly = null; _et = -1; _eleph = null; }
    public override string Describe() => $"open {_open} music in {_music:0} ball {(_fly != null ? $"{_n} bounces at {_fly.P:0.0}" : "-")} elephant {_et:0.0} tied {string.Join(",", _tied.Where(t => GodotObject.IsInstanceValid(t.h)).Select(t => $"{t.h.DisplayName} {t.h.Tied190:0} gun {t.h.HasGun} band {t.band != null}"))} coming {_came.Count} toys left {A.Facility.Items.Count(i => GodotObject.IsInstanceValid(i) && i.Data.TempName is Ball or Elephant or Rod)}";
    int _tst; readonly List<NpcHuman> _row = new(); Node3D? _mon; public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 190 {arg}: {s}"); _tst++; ItemNode Get(string n, string t) { var i = Inv.Slots.FirstOrDefault(x => x?.Data.TempName == t) ?? A.Facility.Items.FirstOrDefault(x => GodotObject.IsInstanceValid(x) && x.Data.TempName == t && !x.Data.Picked) ?? Item(n, t, PlayerLocal + Vector3.Up); if (!Inv.Slots.Contains(i)) Inv.PickItem(i); Inv.SelectedItem = i; return i; }
        void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.SetPitch(0); }
        void Crowd(Vector3 at) { for (int i = 0; i < 4; i++) { var h = Human((NpcHuman.Kind)(i % 3), at + new Vector3((i % 2) * 1.4f - 0.7f, 0, i / 2 * 1.2f), 0, $"Test{i}"); h.MakeAutonomous(i % 3 == 2 ? HumanRole.Guard : i % 3 == 1 ? HumanRole.Scientist : HumanRole.ClassD, h.GlobalPosition, 2); _row.Add(h); } _mon = AnnexVoid.TestMonster(A, Player, W(at + new Vector3(-2.2f, 0.7f, 0.4f))); }
        switch (arg)
        {
            case "ball": if (_tst == 1) { Go(new Vector3(0, 0, 6.9f)); Crowd(new Vector3(0, 0, 8.6f)); } if (_tst == 3) HeldClick(Get("Striped Ball", Ball)); break;
            case "elephant": if (_tst == 1) { Go(new Vector3(0, 0, 7.0f)); Crowd(new Vector3(0, 0, 9.0f)); } if (_tst == 3) HeldClick(Get("Felt Elephant", Elephant)); break;
            case "rod": if (_tst == 1) { Go(new Vector3(0, 0, 7.4f)); var h = Human(NpcHuman.Kind.Guard, new Vector3(0, 0, 9.0f), 0, "Guard 190"); h.MakeAutonomous(HumanRole.Guard, h.GlobalPosition, 3); _row.Add(h); } if (_tst == 3) { P($"before: gun {_row[0].HasGun}"); _row[0].GlobalPosition = W(new Vector3(0, 0.64f, 9.0f)); Go(new Vector3(0, 0, 7.4f)); HeldClick(Get("Red Rod", Rod)); } if (_tst == 12) _row[0].Tied190 = Mathf.Min(_row[0].Tied190, 1); break;
            case "music": if (_tst == 1) { Entrance?.SnapOpen(); for (int i = 0; i < 2; i++) { var h = Human(i == 0 ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, new Vector3(-2 + i * 4, 0, -2), 0, "Passer-by " + i); h.MakeAutonomous(i == 0 ? HumanRole.Scientist : HumanRole.ClassD, h.GlobalPosition, 3); _row.Add(h); } } if (_tst == 2) Play(); break;
            case "box": if (_tst == 1) Go(Table + new Vector3(0, 0, -1.1f)); if (_tst is 2 or 4 or 6 or 8) Inside(); break;
        }
        P($"{Describe()} | row {string.Join(" ", _row.Where(h => GodotObject.IsInstanceValid(h)).Select(h => $"{(h.IsDead ? "dead" : h.KnockedOut > 0 ? "down" : "up")}@{L(h.GlobalPosition):0.0}"))} stunned {AnnexVoid.Stunned} | {Messages.Text}");
    }

    // ---------------------------------------------------------------- papers

    const string DocText = "Item #: SCP-190\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-190 is kept in Security Locker 23. It is taken out for testing only with the consent of the Research Supervisor. Anything that comes out of it is listed, tested once, and written off.\n\nDescription: SCP-190 is a wooden toy box, 70 by 50 by 35 cm, bound in iron. The lid and sides are carved with a circus. The carving moves, at about five millimetres a day, and faster when it's not being watched.\n\nInside it at present: seventeen glass marbles, two pieces of green chalk, and a pack of playing cards. The cards can't be taken out. Nobody has been able to say what stops them.\n\nOpened by an adult, that's all it holds, and most adults report that they'd rather not stay. Opened by a child it also holds a toy, which is always the one that they wanted. All of the toys are marked HF. Each does one remarkable thing, once.\n\nWhen it hasn't been opened by a child for about a month, it plays music. This is a steam organ, and can be heard at 50 metres.\n\nTesting with children ended on the order of the Ethics Committee. The board on the wall is all of what's left of that programme, and there will not be another.";
    const string NightLog = "LOCKER 23: NIGHTS\n\nMon  Quiet.\nTue  Quiet. There's a lion on the front of the box. There was a lion on the SIDE of the box.\nWed  Organ, 0310, about half a minute. Two people from Records came down to see. They couldn't tell me what they'd come to see.\nThu  Quiet. I've put the leftover toys in the back room, on the shelf, where I don't have to look at the elephant.\nFri  Organ again. A clerk was standing with her hand in the box when I got here. Said she'd been trying to take the cards out. Said she'd been trying for an hour.\nSat  The ball's moved to the other end of the shelf.\n\nThat ball: throw it down a long hall, and don't be IN the long hall.   - Tran";
}
