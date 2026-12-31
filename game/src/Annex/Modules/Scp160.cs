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
/// SCP-160 "Predator Drone" (Aelanna). User-approved card 2026-12-22, with the user's Breach numbers (1000 health, 20 to 100 a hit). HCZ
/// Level 3, a tall aviary with a feeding chute on a timer. A quadrotor about 1.1 m across with an appetite: heard long before it's seen, it
/// circles and dives. It leaves healthy people alone; it hunts the crouching, the bleeding, the ones by themselves, and small creatures.
/// Low ceilings and shut doors stop it, bullets bring it down for a few minutes, a burst of current for good, and food brings it home.
/// </summary>
public sealed partial class Scp160 : AnnexModule
{
    public override string Number => "160";
    public override string Title => "Predator Drone";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 11f;
    public override float Depth => 16f;
    public override int EntranceKey => 3;   // the article: two Level 3 personnel; the card says Level 3

    const float H = 4.6f, Z1 = 3.6f, Full = 1000, DownFor = 170, Acid = 16, Room = 2.45f;
    static readonly Vector3 Perch = new(-3.2f, 3.05f, 12.6f), Chute = new(4.6f, 0, 13.4f), Fuse = new(-5.5f, 1.5f, 10.9f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    enum St { Perched, Launch, Roam, Circle, Wind, Dive, Rise, Down, Dead }
    St _st = St.Perched; Node3D _n = null!, _hatch = null!, _box = null!; readonly List<Node3D> _rot = new(); ScpBody _body = null!; DoorNode _inner = null!; readonly AnnexWorld.Walker _w = new();
    Vector3 _at, _goal, _from, _aim, _vel; float _t, _hp = Full, _s, _yaw, _ang, _think, _alone, _feed = 95, _baited, _fuse = -1, _spin = 1, _hot; int _tries; bool _out, _blown; NpcHuman? _npc; PlayerController? _pc; ScpBody? _small; AudioStreamPlayer3D? _hum; Heard? _hh;
    // each player's own
    float _acid; public override string[] Afflictions => new[] { "_acid" }; public override string[] PerPlayer => new[] { "_acid" };
    public override (Vector3 eye, Vector3 at) Photo => (Perch + new Vector3(1.35f, -0.95f, -1.5f), Perch + new Vector3(0, 0.14f, 0));
    public override float? PhotoFov => 38;

    public override void Build()
    {
        float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg", new Color(0.82f, 0.84f, 0.84f)); Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg", new Color(0.75f, 0.75f, 0.76f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, con, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 1.5f, 3.0f, 1.0f, 2.7f, true)); _inner = Door(new Vector3(0, 0, Z1), 0, 3);
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(0.95f, 0.97f, 1f), 5.2f, 11f); foreach (var (x, z) in new[] { (-2.8f, 6.4f), (2.8f, 7.8f), (-2.6f, 11.4f), (2.6f, 13.6f) }) Kit.Light(new Vector3(x, H - 0.15f, z), new Color(0.86f, 0.93f, 1f), 5.6f, 13f);
        // the airlock: two armoured suits, the watch desk
        Model("suits160", new Vector3(-hw + 0.004f, 0, 1.6f), -90, true); ClickBox(new Vector3(-hw + 0.35f, 1.1f, 1.6f), new Vector3(0.3f, 0.8f, 0.8f), 2.2f, () => Say("Two suits of plate over canvas. One has a row of round holes down the back, about the width of a pencil.", 5));
        Model("desk", new Vector3(hw - 0.55f, 0, 1.5f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.5f), -92, 1f, true); Turn(Doc("Document SCP-160", DocText, new Vector3(hw - 0.62f, 0.79f, 2.06f)), -86); Turn(Doc("Feeding Schedule 160", Feeding, new Vector3(hw - 0.6f, 0.79f, 1.7f)), -98); CamFeed(new Vector3(hw - 0.5f, H - 0.3f + CamFlush, Depth - 0.7f), 45, 28, 0, new Vector3(hw - 0.4f, 0.78f, 1.1f), -90);
        WallMount(Kit.Plate("TWO AT A TIME. STAY ON YOUR FEET.\nIT DOES NOT TAKE THE HEALTHY.", new Vector3(3.0f, 3.1f, Z1 - WallT / 2 - 0.014f), 180, 1.3f, AnnexPlates.Style.Danger), "160 stand"); WallMount(Kit.Plate("IF YOU CAN HEAR IT, DON'T KNEEL.", new Vector3(-3.4f, 2.0f, Z1 - WallT / 2 - 0.014f), 180, 1.1f, AnnexPlates.Style.Caution), "160 kneel");
        // the aviary
        foreach (var at in new[] { new Vector3(Perch.X, 0, Perch.Z), new Vector3(2.0f, 0, 9.4f) }) { Model("perch160", at, 0); Kit.Collider(at + new Vector3(0, 1.35f, 0), new Vector3(0.44f, 2.7f, 0.44f)); } Model("bones160", new Vector3(-1.2f, 0, 9.6f), 0); Model("bones160", new Vector3(0.9f, 0, 13.7f), 130); Model("bones160", new Vector3(-4.1f, 0, 14.6f), 220); foreach (var (x, z, a) in new[] { (-4.6f, 5.0f, 20), (4.4f, 5.4f, -70), (-4.4f, 9.8f, 160) }) { Model("crate133", new Vector3(x, 0, z), a, true); }
        Model("bucket098", new Vector3(4.4f, 0, 12.4f)); foreach (var (x, z) in new[] { (4.95f, 14.55f), (4.9f, 15.3f) }) Model("drum135", new Vector3(x, 0, z), z * 70, true); Model("mop116", new Vector3(hw - 0.4f, 0, 11.7f), 0);
        _hatch = (Node3D)Model("chute160", Chute + new Vector3(0.9f, 0, 0), 90, true).FindChild("Hatch", true, false)!; ClickBox(Chute + new Vector3(0.35f, 1.15f, 0), new Vector3(0.2f, 0.4f, 0.35f), 2.3f, Refill);
        _box = WallMount(Model("fusebox160", Fuse + new Vector3(0.004f, 0, 0), -90), "160 fuse box"); ClickBox(Fuse + new Vector3(0.14f, 0, 0), new Vector3(0.12f, 0.3f, 0.24f), 2.1f, Overload); WallMount(Kit.Plate("CHUTE SUPPLY\nSTAND WELL BACK IF IT HUMS", new Vector3(-hw + 0.014f, 1.9f, Fuse.Z - 0.85f), 90, 0.75f, AnnexPlates.Style.Hazard), "160 fuse");
        _n = Model("drone160", Perch, 160); for (int i = 0; i < 4; i++) _rot.Add((Node3D)_n.FindChild("Rotor" + i, true, false)!); _at = W(Perch with { Y = 0.1f }); _yaw = RootYawDeg + 160;
        _body = ScpBody.Make(_n, "160", 0.5f, 0.42f); _body.Position = new Vector3(0, -0.2f, 0); _body.IsAlive = () => _st < St.Down; _body.OnShot = Shot; _body.OnPunched = (_, _) => { if (_st < St.Down) { Shot(25); Rise(); } };
        if (Loop(AnnexMesh.AssetPath("rotor160.wav"), Vector3.Zero, 26, HumDb) is { } s) { s.GetParent().RemoveChild(s); _n.AddChild(s); _hum = s; } _hh = new Heard(_hum, HumDb);
        var th = NpcHuman.AddThreat(_n, true, _body, () => _st < St.Down && (_out || PlayerInside)); th.Label = "160"; th.Nav = true;
        AnnexEffects.CuredAll += () => _acid = 0; AnnexEffects.Debuffs.Add(() => _acid <= 0 ? null : ("corroding", "Acid burns", true, _acid / Acid));
    }
    const float HumDb = -5;

    // ---------------------------------------------------------------- the room

    void Refill()
    {
        if (_baited > 0) { Say("The chute is still emptying.", 3); return; } _baited = 60; _feed = 210; Fx("feed"); Sound("SFX\\Interact\\LeverFlip.ogg", Chute + Vector3.Up, 10); Say(_out ? "You fill the hopper and pull the lever. Somewhere out there the note of the rotors changes." : "You pull the lever. Something heavy slides down the chute and lands.", 5); if (Log) GD.Print("[160] chute filled");
    }
    void Overload() { if (_blown) { Say("Black, and still warm. It won't do that twice.", 4); return; } if (_fuse >= 0) return; _fuse = 4; Sound(AnnexMesh.AssetPath("neon159.wav"), Fuse, 10); Say("You wedge the breaker shut. It starts to hum. You have a few seconds to be somewhere else.", 5); }
    void Burst()
    {
        _fuse = -1; _blown = true; Fx("burst"); var at = W(Fuse + new Vector3(0.4f, 0, 0)); if (Log) GD.Print($"[160] fuse box blown, drone {_n.GlobalPosition.DistanceTo(at):0.0} m off");
        foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(at) < 2.2f) { using var f = Players.FocusOn(p); p.Injuries += 1.2f; p.CameraShake = 10; Say("Everything goes white, and your teeth meet.", 4); } foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && ScpAttack.NumberOf(h) == null && h.GlobalPosition.DistanceTo(at) < 2.2f) h.Hurt(45);
        if (_st != St.Dead && _n.GlobalPosition.DistanceTo(at) < 9f) { _st = St.Dead; _s = 0; SayNear(_n, "Every light on it comes on at once, and then none of them do. It drops.", 6, 12); }
    }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx == "burst") { Sound("SFX\\Room\\Blackout.ogg", Fuse, 40); var l = new OmniLight3D { Position = Fuse + new Vector3(0.5f, 0, 0), LightColor = new Color(0.7f, 0.85f, 1), LightEnergy = 9, OmniRange = 9 }; Root.AddChild(l); var tw = l.CreateTween(); tw.TweenProperty(l, "light_energy", 0.0f, 0.7f); tw.TweenCallback(Callable.From(l.QueueFree)); }
        else if (fx == "feed") { var tw = _hatch.CreateTween(); tw.TweenProperty(_hatch, "rotation_degrees", new Vector3(-55, 0, 0), 0.4f); tw.TweenInterval(2); tw.TweenProperty(_hatch, "rotation_degrees", Vector3.Zero, 0.6f); Sound("SFX\\General\\BodyFall.ogg", Chute + new Vector3(0, 0.4f, 0), 14); }
        else if (fx == "spit") Spit(new Vector3(a[0], a[1], a[2]));
    }
    void Spit(Vector3 at)
    {
        var n = new Node3D(); A.AddChild(n); n.GlobalPosition = at; Sfx.Play3D(n, AnnexMesh.AssetPath("acid160.wav"), 14); var p = new CpuParticles3D { Amount = 26, Lifetime = 0.8f, OneShot = true, Explosiveness = 0.9f, Direction = Vector3.Up, Spread = 80, InitialVelocityMin = 0.6f, InitialVelocityMax = 2.0f, Gravity = new Vector3(0, -7, 0), Mesh = new SphereMesh { Radius = 0.014f, Height = 0.028f, RadialSegments = 8, Rings = 4, Material = AnnexMesh.Solid(new Color(0.62f, 0.66f, 0.2f), 0.4f) } }; n.AddChild(p); p.Emitting = true; var tw = n.CreateTween(); tw.TweenInterval(3); tw.TweenCallback(Callable.From(n.QueueFree));
    }

    // ---------------------------------------------------------------- the animal

    public override bool CanBreach => !_out && _st < St.Down; public override bool ForceBreach() { if (!CanBreach) return false; Out("breach"); return true; }
    public override Node3D? Prowler => _out && _st < St.Down ? _n : null;
    void Out(string why) { _out = true; if (_inner != null) { _inner.Open = true; _inner.AutoClose = false; } if (Entrance is { } e) e.Open = true; if (_st == St.Perched) Launch(); if (Log) GD.Print($"[160] out ({why})"); }
    void Launch() { _st = St.Launch; _s = 0; _from = _n.GlobalPosition; _aim = W(Perch + new Vector3(1.5f, 0.15f, -1.6f)); }
    void Shot(float d) { if (_st >= St.Down) return; _hp -= d; _spin = 0.6f; if (_hp > 0) { if (_st is St.Circle or St.Wind && _hp < Full * 0.5f && _hot <= 0) { _hot = 20; Rise(); } return; } _st = St.Down; _s = 0; _hp = 0; SayNear(_n, "One rotor stops, and the other three can't agree. It comes down hard, ticking.", 6, 10); if (Log) GD.Print("[160] shot down"); }
    /// <summary>The floor under it, however high it is (AnnexWorld.Floor looks three metres down).</summary>
    float Ground(Vector3 at)
    {
        // level with where it last was, first: flying at a doorway the ray from its own height found the top of the frame, and it hung there
        float was = _at.Y - 0.1f; if (at.Y > was - 0.5f && at.Y < was + 5) { var low = A.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(new Vector3(at.X, was + 0.65f, at.Z), new Vector3(at.X, was - 0.7f, at.Z), 1)); if (low.Count > 0) return ((Vector3)low["position"]).Y; }
        var skip = new Godot.Collections.Array<Rid>(); float? first = null; var from = at + Vector3.Up * 0.15f; var to = at + Vector3.Down * 7;   // (not the top of a perch or a crate: whatever is level with where it last was)
        for (int i = 0; i < 4; i++) { var hit = A.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, to, 1, skip)); if (hit.Count == 0) break; float y = ((Vector3)hit["position"]).Y; if (Mathf.Abs(y - (_at.Y - 0.1f)) < 0.7f) return y; first ??= y; skip.Add((Rid)hit["rid"]); }
        return first ?? AnnexWorld.Floor(A, at);
    }
    /// <summary>Headroom: the height it can fly at here, or 0 where the ceiling is too low for it.</summary>
    float Air(Vector3 at, out float floor)
    {
        floor = Ground(at); var hit = A.GetWorld3D().DirectSpaceState.Cast(Ray.Q(new Vector3(at.X, floor + 0.4f, at.Z), new Vector3(at.X, floor + 5.6f, at.Z), 1)); float c = hit.Count > 0 ? ((Vector3)hit["position"]).Y - floor : 5.6f; return c < Room ? 0 : Mathf.Min(c - 0.42f, 3.3f);
    }
    /// <summary>How much it wants this one: nothing for the healthy in company, most for the bleeding and the small.</summary>
    float Want(PlayerController p) { if (!p.Huntable) return 0; float w = 0; if (p.Injuries > 0.9f || p.Bloodloss > 8) w += 2; if (p.Crouch) w += 1.4f; bool company = NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(p.GlobalPosition) < 7) || Players.All.Any(q => q != p && q.KillTimer >= 0 && q.GlobalPosition.DistanceTo(p.GlobalPosition) < 7); if (!company) w += _alone > 24 ? 1.1f : 0.35f; return w; }
    bool Wall(Vector3 to) => !AnnexWorld.Clear(A, _n.GlobalPosition, to);
    void Pick()
    {
        _npc = null; _pc = null; _small = null; if (_baited > 0) return; float best = 0.3f; bool lone = false; var me = _n.GlobalPosition;
        foreach (var p in Players.All) { float d = p.GlobalPosition.DistanceTo(me); if (d > 17 || !p.Huntable) continue; float w = Want(p); if (w <= 0 || Wall(p.GlobalPosition + Vector3.Up * 0.3f)) continue; lone = true; w *= 1 - d / 30; if (w > best) { best = w; _pc = p; } }
        _alone = lone ? _alone + 0.5f : Mathf.Max(0, _alone - 1);
        foreach (var h in NpcHuman.All) { if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished || ScpAttack.NumberOf(h) != null) continue; float d = h.GlobalPosition.DistanceTo(me); if (d > 17) continue; float w = (h.Health < 60 ? 2 : 0) + (h.KnockedOut > 0 ? 1.5f : 0); if (w <= 0 && !NpcHuman.All.Any(q => q != h && GodotObject.IsInstanceValid(q) && !q.IsDead && q.GlobalPosition.DistanceTo(h.GlobalPosition) < 7) && !Players.All.Any(q => q.GlobalPosition.DistanceTo(h.GlobalPosition) < 7)) w = 0.7f; w *= 1 - d / 30; if (w > best && !Wall(h.GlobalPosition + Vector3.Up * 0.4f)) { best = w; _npc = h; _pc = null; } }
        foreach (var c in IMeleeable.All) if (c is ScpBody { Number: "098" or "131" or "111" } b && GodotObject.IsInstanceValid(b) && b.Alive && VisualStreamer.VisibleInTree(b) && b.GlobalPosition.DistanceTo(me) is < 15 and var d && 2.2f * (1 - d / 30) is var w && w > best && !Wall(b.GlobalPosition + Vector3.Up * 0.2f)) { best = w; _small = b; _npc = null; _pc = null; }
    }
    Vector3? Target => _small is { } b && GodotObject.IsInstanceValid(b) && b.Alive ? b.GlobalPosition + Vector3.Up * 0.15f : _npc is { } h && GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished ? h.GlobalPosition + Vector3.Up * 0.55f : _pc is { } p && GodotObject.IsInstanceValid(p) && p.Huntable ? p.GlobalPosition + Vector3.Up * 0.35f : null;
    void Rise() { _st = St.Rise; _s = 0; }

    void Fly(float ft, float dt)
    {
        _s += dt; _hot -= dt; var me = _n.GlobalPosition; if ((_think -= dt) <= 0) { _think = 0.5f; if (_st is St.Roam or St.Circle) { Pick(); if (_st == St.Roam && Target != null) { _st = St.Circle; _s = 0; _ang = Mathf.Atan2(me.X - Target.Value.X, me.Z - Target.Value.Z); } } }
        switch (_st)
        {
            case St.Launch: { float k = Mathf.Min(1, _s / 1.1f); _n.GlobalPosition = _from.Lerp(_aim, Mathf.SmoothStep(0, 1, k)) + Vector3.Up * 0.3f * Mathf.Sin(k * Mathf.Pi); Face(_aim - _from, dt * 3); if (k >= 1) { _st = St.Roam; _s = 0; _goal = _n.GlobalPosition; _think = 0; } break; }
            case St.Roam:
                if (_baited > 0) { _goal = W(new Vector3(Chute.X - 1.4f, 0.1f, Chute.Z)); if (new Vector2(me.X - _goal.X, me.Z - _goal.Z).Length() < 1.6f) { _vel = Vector3.Zero; if (_baited < 48 && _out) Home(); break; } }
                else if (new Vector2(me.X - _goal.X, me.Z - _goal.Z).Length() < 1.2f || _s > 26) { _s = 0; _goal = _out ? AnnexWorld.Somewhere(A, me with { Y = Ground(me) + 0.1f }, d => d.Open, 8, 40) ?? Leave(me) : W(new Vector3(Rnd(-4.2f, 4.2f), 0.1f, Rnd(Z1 + 1.4f, Depth - 1.4f))); }
                Cruise(_goal, 2.9f, ft, dt); break;
            case St.Circle:
                if (Target is not { } t) { _st = St.Roam; _s = 0; _goal = me; break; } _ang += dt * 1.15f; var ring = t + new Vector3(Mathf.Sin(_ang), 0, Mathf.Cos(_ang)) * 2.9f; Cruise(ring with { Y = Ground(t) + 0.1f }, 3.6f, ft, dt); if (_s > 3.8f && me.DistanceTo(t) < 5.2f && me.Y > t.Y + 0.7f && !Wall(t)) { _st = St.Wind; _s = 0; Sfx.Play3D(_n, AnnexMesh.AssetPath("shriek160.wav"), 26); }
                break;
            case St.Wind: { if (Target is not { } w) { _st = St.Roam; break; } _aim = w; Face(w - me, dt * 9); _n.GlobalPosition = me + Vector3.Up * dt * 0.35f; if (_s > 0.85f) { _st = St.Dive; _s = 0; _from = _n.GlobalPosition; } break; }
            case St.Dive: { float k = Mathf.Min(1, _s / 0.62f); var to = _aim + (_aim - _from) with { Y = 0 } * 0.12f; _n.GlobalPosition = _from.Lerp(to, k * k); if (k >= 1 || me.DistanceTo(_aim) < 0.5f) { Strike(); Rise(); } break; }
            case St.Rise: { float air = Air(me, out var fl); if (air <= 0) air = 1.6f; var up = me with { Y = Mathf.MoveToward(me.Y, fl + air, dt * 3.2f) }; _n.GlobalPosition = up; _at = up with { Y = fl + 0.1f }; if (_s > 1.6f) { _st = Target != null ? St.Circle : St.Roam; _s = 0; _goal = me; } break; }
        }
    }
    /// <summary>No way to anywhere from here: still in its own room the waypoints don't lead out, so out by the doors first (it hung over its perch for good).</summary>
    Vector3 Leave(Vector3 me) => InsideLocal(L(me), 0f) && _inner.Open && Entrance?.Open != false ? W(new Vector3(0, 0.1f, -3)) : me;
    void Cruise(Vector3 goal, float speed, float ft, float dt)
    {
        var me = _n.GlobalPosition; float air = Air(me, out var fl); var feet = new Vector3(me.X, fl + 0.1f, me.Z); var next = _w.Advance(A, feet, Via(feet, goal with { Y = Ground(goal) + 0.1f }, (Z1, 0f)), speed * dt, ft, q => air <= 0 || Air(q, out _) > 0); if (air > 0 && Air(next, out _) <= 0) { next = feet; _goal = me; _s += dt * 8; }   // (it won't go in under a low ceiling)
        var step = next - feet; if (step.LengthSquared() > 1e-7f) Face(step, dt * 4); float bob = 0.09f * Mathf.Sin(_t * 1.9f); _n.GlobalPosition = new Vector3(next.X, Mathf.Lerp(me.Y, fl + (air > 0 ? air : 1.7f) + bob, Mathf.Min(1, dt * 2)), next.Z); _at = feet;
    }
    void Face(Vector3 d, float k) { if (d.X * d.X + d.Z * d.Z < 1e-6f) return; _yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_yaw), Mathf.Atan2(-d.X, -d.Z), Mathf.Min(1, k))); }
    void Strike()
    {
        var me = _n.GlobalPosition; _tries++; float hit = 20 + 80 * (float)Rng.NextDouble(); bool got = false; Fx("spit", me.X, me.Y, me.Z);
        if (_small is { } b && GodotObject.IsInstanceValid(b) && b.GlobalPosition.DistanceTo(me) < 1) { got = true; b.Punched(true, _from); b.Shot(b.Number == "131" ? 0 : hit); }
        foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && ScpAttack.NumberOf(h) == null && (h.GlobalPosition + Vector3.Up * 0.4f).DistanceTo(me) < 0.95f) { got = true; h.Hurt(hit); h.Fear = 100; if (Log) GD.Print($"[160] hits {h.DisplayName} for {hit:0}: {h.Health:0}"); }
        foreach (var p in Players.All) if (p.KillTimer >= 0 && !p.PlayingDead && (p.GlobalPosition + Vector3.Up * 0.3f).DistanceTo(me) < 0.95f)
        {
            using var f = Players.FocusOn(p); got = true; float d = hit / 100 * 2.1f * (p.WearingVest > 0 ? 0.6f : 1); p.Injuries += d; _acid = Acid; p.CameraShake = 9; p.HurtBy(DeathKind.Default, me); Say("It hits you between the shoulders and holds on for a second. Then it's gone, and your back is burning.", 5); if (Log) GD.Print($"[160] hits player for {d:0.00}");
            if (p.Injuries >= 4) p.KillAs(DeathKind.Pounce, me, Death);
        }
        if (!got && _pc != null) SayNear(me, "It goes past your ear and scrapes the floor. The floor is smoking.", 3, 4); if (_tries % 3 == 0) _hot = 6;
    }
    const string Death = "\"Subject D-9341 was found some way above the floor. SCP-160 had taken what it could carry and returned for the rest. The remains weighed eleven kilograms.\"";
    void Home() { _out = false; _st = St.Perched; _s = 0; _n.GlobalPosition = W(Perch); _yaw = RootYawDeg + 160; _inner.Open = false; _inner.AutoClose = true; _alone = 0; _pc = null; _npc = null; _small = null; SayNear(_n, "It has gone home to eat. The door shuts behind it.", 5, 12); if (Log) GD.Print("[160] home"); }

    public override void PlayerTick(float ft) { float dt = ft / 70f; if (_acid <= 0 || Annex.PhotoMode) return; if (Player.KillTimer < 0) { _acid = 0; return; } _acid -= dt; Player.Injuries += 0.035f * dt; Player.Bloodloss = Mathf.Min(100, Player.Bloodloss + 0.4f * dt); if (Player.Injuries >= 4) Player.KillAs(DeathKind.Default, null, Death); }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; if (_fuse >= 0 && (_fuse -= dt) < 0) Burst(); if (_baited > 0) _baited -= dt;
        if (!_out && _st < St.Down && (_feed -= dt) < 0) { _feed = 210; if (Players.All.Any(p => InsideLocal(L(p.GlobalPosition)))) { SayNear(W(Chute + Vector3.Up), "The chute clanks, and nothing comes down it. On its perch the thing lifts its head.", 5, 14); _hungry = true; } }
        if (!_out && _st == St.Perched && Players.All.Any(p => L(p.GlobalPosition) is var l && InsideLocal(l) && l.Z > Z1)) Launch();
        if (_hungry && !_out && _inner.Open) Out("nobody shut the door"); bool active = _st is not (St.Perched or St.Down or St.Dead); if (active) { bool shut = !_out && !Players.All.Any(p => InsideLocal(L(p.GlobalPosition))); if (shut) { _st = St.Perched; _n.GlobalPosition = W(Perch); } else if (!_ev) Fly(ft, dt); else _s += dt; }
        if (_st is St.Down or St.Dead)
        {
            _s += dt; float fl = Ground(_n.GlobalPosition); _n.GlobalPosition = _n.GlobalPosition with { Y = Mathf.MoveToward(_n.GlobalPosition.Y, fl + 0.16f, dt * 5) }; if (_st == St.Down && _s > DownFor && EvAwake()) { _hp = Full; SayNear(_n, "Behind you, something starts to spin.", 5, 10); Rise(); }
        }
        bool fly = _st is not (St.Perched or St.Down or St.Dead); float tilt = _ev ? _evTilt : _st is St.Dive ? -38 : _st is St.Roam or St.Circle ? -8 : 0; _n.GlobalRotationDegrees = new Vector3(tilt, _yaw, _st is St.Down or St.Dead ? 17 : 2 * Mathf.Sin(_t * 2.3f) * (fly ? 1 : 0)); Rotors(fly, dt); _hh!.Hear(this, dt);
    }
    bool _hungry; float _rs;
    void Rotors(bool on, float dt) { _rs = Mathf.MoveToward(_rs, on ? 1 : 0, dt * (on ? 1.5f : 0.6f)); if (_rs > 0) for (int i = 0; i < 4; i++) _rot[i].RotateObjectLocal(Vector3.Up, dt * 38 * _rs * (i % 2 == 0 ? 1 : -1)); if (_hum != null) { _hh!.Play(_rs > 0.05f); _hum.PitchScale = 0.55f + 0.45f * _rs + (_st == St.Dive ? 0.35f : 0); } }
    Vector3 _seen; public override void JoinerTick(float dt) { bool moving = _n.GlobalPosition.DistanceTo(_seen) > 0.0004f; _seen = _n.GlobalPosition; _still = moving ? 0 : _still + dt; Rotors(_still < 1.2f, dt); _hh!.Hear(this, dt); }
    float _still = 9;

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("160")] = Live.Of(_st, _out, _ev || _evNet ? _evHome : _n.GlobalPosition, _hp, _s, _blown, _hungry, _yaw);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "160", 8, out var s)) return; _st = s.E<St>(0); if (_st is St.Wind or St.Dive or St.Circle or St.Launch) _st = St.Rise; _out = s.B(1); _n.GlobalPosition = s.V(2); _hp = s.F(3); _s = s.F(4); _blown = s.B(5); _hungry = s.B(6); _yaw = s.F(7); _goal = s.V(2); _at = _goal with { Y = AnnexWorld.Floor(A, _goal) + 0.1f }; if (_out) { _inner.Open = true; _inner.AutoClose = false; } }
    public override void OutTest() { Out("test"); _st = St.Roam; _at = W(new Vector3(0.5f, 0.1f, -3)); _n.GlobalPosition = W(new Vector3(0.5f, 1.9f, -3)); _goal = _n.GlobalPosition; }
    public override string Describe() => $"{_st} {_s:0.0} out {_out} doors {Entrance?.Open} {_inner.Open} at {L(_n.GlobalPosition):0.0} hp {_hp:0} want {Want(Player):0.0} alone {_alone:0} target {(_pc != null ? "player" : _npc?.DisplayName ?? (_small != null ? "SCP-" + _small.Number : "-"))} feed {_feed:0} bait {_baited:0} fuse {_fuse:0.0} blown {_blown} acid {_acid:0.0} inj {Player.Injuries:0.00} kill {Player.KillTimer:0} tries {_tries}";

    int _tst; NpcHuman? _tn; public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 160 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "hunt": if (_tst == 1) { Go(new Vector3(0, 0, 8.4f)); Player.Injuries = 1.0f; } if (_tst % 2 == 0) P(Describe()); break;
            case "calm": if (_tst == 1) { Go(new Vector3(0, 0, 8.4f)); _tn = Human(NpcHuman.Kind.Guard, new Vector3(1, 0, 9), 180, "Agent Rowe"); _tn.State = 99; } if (_tst % 4 == 0) P(Describe()); break;
            case "npc": if (_tst == 1) { Go(new Vector3(3.6f, 0, 4.4f)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-1.5f, 0, 9.4f), 0, "D-1600"); _tn.State = 99; _tn.Health = 55; } if (_tst % 3 == 0) P(Describe() + $" npc hp {_tn!.Health:0} dead {_tn.IsDead}"); break;
            case "shot": if (_tst == 1) Go(new Vector3(0, 0, 8.4f)); if (_tst == 5) Shot(600); if (_tst == 7) Shot(600); if (_tst == 12) _s = DownFor; if (_tst % 3 == 0) P(Describe()); break;
            case "fuse": if (_tst == 1) { Go(new Vector3(-4f, 0, 9f)); Refill(); P(A.PressAt(W(Fuse + new Vector3(0.14f, 0, 0)))); Go(new Vector3(3.6f, 0, 4.4f)); } if (_tst == 3) _n.GlobalPosition = W(Fuse + new Vector3(2.5f, 1.2f, 1.5f)); if (_tst % 4 == 0) P(Describe()); break;
            case "out": if (_tst == 1) { Go(new Vector3(0, 0, 1.4f), 0); ForceBreach(); } if (_tst == 14) { Refill(); } if (_tst % 4 == 0) P(Describe()); break;
        }
    }

    const string Feeding = @"FEEDING, SCP-160

Weekly, by the chute. Live. Nobody carries it in.

The timer has been wrong since the spring. If the chute runs empty, fill the hopper by hand and pull the lever, and DO NOT open the inner door until you've heard it land.

If it does get out: fill the chute. It can hear that from anywhere on the level, and it would sooner eat here than work for a living.

Fuse box: do not wedge the breaker. The last time, it blew, and everything with a motor in it within nine metres stopped for good. That would be a waste of a perfectly good specimen.

(added in another hand)  Would it?";
    const string DocText = @"Item #: SCP-160

Object Class: Euclid

Special Containment Procedures: SCP-160 is to be kept in a chamber no less than four metres high, with perches. It is to be fed weekly by the automated chute. Entry requires two personnel of Level 3 clearance in armoured suits.

Description: SCP-160 is an unmanned aircraft with four rotors, a little over a metre across, and an animal. Its housing is grown over with something like horn. It feeds.

SCP-160 circles its prey, climbs, and dives on it from behind. It injects a strong acid and drinks what results. What it leaves is light and dry.

It will not usually take a healthy adult in company. It takes the ones who are hurt, the ones who are by themselves, the ones who are kneeling down, and anything small.

It needs height. It will not follow under a low ceiling, and it can't open a door.

It is always heard first.

Addendum: Gunfire has brought it down four times. On each occasion it was in the air again within three minutes. An electrical discharge is believed to be permanent. This has not been tested, as we have only the one.";
}
