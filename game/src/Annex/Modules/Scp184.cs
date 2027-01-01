using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-184 "The Architect" (Dr Gears). User-approved card 2026-12-22, as written; no limit on the rooms. A hollow metal dodecahedron, 10 cm
/// across, on an electromagnet that's burnt out, in what was a small office. The room round it grows. Behind it are more: rooms it has seen,
/// which are this map's own, put together by something that never understood what any of it was for, and the worse the further in. What lies
/// about in them is wood and glass, or now and then real. The way back gets longer while anybody's inside. Carried off, it does the same
/// to wherever it's put down; lying in a hall it leads whatever is after you astray. Mend the magnet and it can be held.
/// The rooms stand off the map on a grid, and only those near a player are really there.
/// </summary>
public sealed partial class Scp184 : AnnexModule
{
    public override string Number => "184";
    public override string Title => "The Architect";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 15f;
    public override float Depth => 11f;
    public override int EntranceKey => 3;

    public const string Orb = "scp184", Coil = "coil184", WoodCard = "wood184", GlassKit = "glass184", StoneCell = "stone184";
    const float H = 4.5f, K = Units.BlitzToMeters, Pitch = 16, GrowSecs = 150, LongSecs = 200, SettleSecs = 60, LoseR = 16; static readonly Vector3 Magnet = new(0, 0, 6.2f), At = new(-4000, -300, 4000); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Magnet + new Vector3(0.16f, -0.42f, -0.36f), Magnet + new Vector3(0, 1.055f, 0)); public override float? PhotoFov => 34;
    public static void RegisterItems()
    {
        const float S = 1f / Units.BlitzToMeters; ItemTemplates.Register("SCP-184", Orb, "annexgen:orb184", "annexgen:icon:orb184", "", S).Snd(1); ItemTemplates.Register("Copper Wire", Coil, "annexgen:coil184", "annexgen:icon:coil184", "", S).Snd(2);
        ItemTemplates.Register("Key Card (?)", WoodCard, "annexgen:wood184", "annexgen:icon:wood184", "", S).Snd(1); ItemTemplates.Register("First Aid Kit (?)", GlassKit, "annexgen:glass184", "annexgen:icon:glass184", "", S).Snd(1); ItemTemplates.Register("9V Battery (?)", StoneCell, "annexgen:stone184", "annexgen:icon:stone184", "", S).Snd(1);
    }

    bool _fixed, _on, _held; float _t, _grow = GrowSecs, _long = LongSecs, _rest, _look, _send; int _sendAt, _made; Vector3 _restAt; Node3D _way = null!, _burnt = null!, _mended = null!, _arm = null!, _lamp = null!, _shown = null!; AudioStreamPlayer3D? _hum; ItemNode? _it; readonly HashSet<int> _said = new();

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.72f, 0.7f, 0.62f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.62f, 0.6f, 0.55f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        // one light fitting, remembered three times
        foreach (var (x, z, e) in new[] { (-5f, 3f, 3.6f), (0f, 3f, 3.2f), (5f, 3f, 3.6f), (-5f, 8f, 4.4f), (0f, 8.2f, 3.8f), (5f, 8f, 4.4f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(1f, 0.95f, 0.84f), e, 8.5f);
        Model("magnet184", Magnet, 0); Kit.Collider(Magnet + new Vector3(0, 0.47f, 0), new Vector3(1.0f, 0.94f, 0.72f)); var m = Root.FindChild("Mended", true, false) as Node3D; _mended = m!; _burnt = (Node3D)Root.FindChild("Burnt", true, false); _shown = Model("orb184", Magnet + new Vector3(0, 1.006f, 0)); _shown.Visible = false; Item("SCP-184", Orb, Magnet + new Vector3(0, 1.01f, 0)); Click(_burnt, 2.3f, Mend, () => true); ClickBox(Magnet + new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.42f, 0.36f), 2.3f, Mend);
        var sw = Model("switch184", new Vector3(hw - 0.004f, 1.45f, 6.2f), 90); _arm = (Node3D)sw.FindChild("Arm", true, false); _lamp = (Node3D)sw.FindChild("On", true, false); ClickBox(new Vector3(hw - 0.12f, 1.4f, 6.2f), new Vector3(0.16f, 0.32f, 0.24f), 2.2f, Throw);
        // the office, and what's become of it
        Model("desk184", new Vector3(-4.6f, 0, 2.6f), 180); Kit.Collider(new Vector3(-4.6f, 0.385f, 2.6f), new Vector3(4.4f, 0.77f, 0.76f)); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-4.4f, 0, 1.6f), 8, 1f, true); Turn(Doc("Document SCP-184", DocText, new Vector3(-4.75f, 0.79f, 2.5f)), 176); Turn(Doc("Recovery Report 184", Kowloon, new Vector3(-4.15f, 0.79f, 2.55f)), 187);
        WallMount(Model("picture184a", new Vector3(-hw + 0.004f, 1.75f, 2.2f), -90), "184 a"); WallMount(Model("picture184b", new Vector3(-hw + 0.004f, 1.75f, 4.3f), -90), "184 b"); WallMount(Model("picture184c", new Vector3(-hw + 0.004f, 1.75f, 7.6f), -90), "184 c"); ClickBox(new Vector3(-hw + 0.05f, 1.75f, 5.2f), new Vector3(0.06f, 0.3f, 4f), 2.4f, () => Say("The same lake three times. There was one picture in this office.", 5));
        foreach (float x in new[] { -4.6f, 4.6f }) WallMount(Model("blankshut184", new Vector3(x, 0, Depth - 0.004f), 0), "184 door " + x); ClickBox(new Vector3(4.6f, 1.1f, Depth - 0.1f), new Vector3(0.65f, 1.1f, 0.12f), 2.2f, () => Say("Three handles, and none of them turns. It isn't a door. It's what a door looks like.", 5)); ClickBox(new Vector3(-4.6f, 1.1f, Depth - 0.1f), new Vector3(0.65f, 1.1f, 0.12f), 2.2f, () => Say("There's no gap round it. You could knock. You'd rather not.", 5));
        // Zeta-9's things
        WallMount(Model("plan184", new Vector3(hw - 0.004f, 1.6f, 3.2f), 90), "184 plan"); ClickBox(new Vector3(hw - 0.06f, 1.6f, 3.2f), new Vector3(0.05f, 0.6f, 1f), 2.6f, () => Say(_cells.Count == 0 ? "The rooms behind the door, as far as anybody's been." : $"Zeta-9's plan of what's behind the door. It's been drawn three times. By the tape on the frame there {(_cells.Count == 1 ? "is one room" : $"are {_cells.Count} rooms")} in there now.", 6));
        Model("survey184", new Vector3(5.3f, 0, 9.0f), 24); Kit.Collider(new Vector3(5.3f, 0.6f, 9.0f), new Vector3(0.7f, 1.2f, 0.7f)); Kit.Collider(new Vector3(4.4f, 0.21f, 8.5f), new Vector3(0.74f, 0.42f, 0.6f)); Item("Copper Wire", Coil, new Vector3(5.2f, 0.79f, 2.35f)); Model("desk", new Vector3(5.1f, 0, 2.3f), 180, true);
        WallMount(Kit.Plate("DO NOT MOVE IT.\nDO NOT LEAVE IT WHERE IT IS.", new Vector3(-1.9f, 1.72f, WallT + 0.014f), 0, 0.8f, AnnexPlates.Style.Danger), "184 move"); WallMount(Kit.Plate("ONE HOUR INSIDE. TIE ON.\nIF YOU DON'T KNOW THE ROOM, GO BACK.\nIF YOU DO KNOW THE ROOM, GO BACK.", new Vector3(1.9f, 1.72f, WallT + 0.014f), 0, 0.95f, AnnexPlates.Style.White), "184 hour"); WallMount(Kit.Plate("ELECTROMAGNET SUPPLY\nWINDING 2: OPEN CIRCUIT", new Vector3(hw - 0.014f, 2.05f, 6.2f), -90, 0.52f, AnnexPlates.Style.Caution), "184 supply");
        Human(NpcHuman.Kind.Guard, new Vector3(2.4f, 0, 9.4f), 0, "Agent Tamlin").PostIn(this, 0);
        // the way in: here, until it's somewhere else
        _way = new Node3D { Name = "Way184" }; _way.SetMeta(AnnexRoomSync.OwnAnim, true); A.AddChild(_way); _way.AddChild(AnnexModels.Make("way184")!); Gloom(_way); Home();
        var floor = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = A.ToLocal(At + Vector3.Down * 0.53f) }; A.AddChild(floor);   // (placed first: added and then moved, it lay across the whole map until the next physics step, and every way down below the floor was thought blocked; 2026-12-31)
        floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1600, 1, 1600) } });
        Kinds(); for (int i = 0; i < 6; i++) Grow(true); Dress184();
    }
    void Dress184() { _burnt.Visible = !_fixed; _mended.Visible = _fixed; _lamp.Visible = _on && _fixed; _arm.Rotation = new Vector3(_on ? 0 : -1.15f, 0, 0); _shown.Visible = _held; }

    // ---------------------------------------------------------------- the magnet

    void Mend()
    {
        if (_held) { Say("It hums. The thing on top of it might have been welded there.", 4); return; } var c = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Coil);
        if (!_fixed && c != null) { AnnexVoid.RemoveItem(A, c); _fixed = true; Fx("clank", 1); Say(_on ? "You wind the new copper on and twist the ends home. It takes hold with a jerk." : "You strip off the burnt winding and lay on the new copper, turn by turn. It only wants switching on.", 6); Dress184(); if (_on) Take(); return; }
        if (!_fixed) { Say("An electromagnet, stone cold. One of its two windings has burnt through. It would want a coil of copper wire.", 6); return; }
        if (Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Orb) is { } o) { AnnexVoid.RemoveItem(A, o); if (_on) { _held = true; Fx("clank", 1); Dress184(); Say("It leaves your hand before you've let go.", 4); } else { Item("SCP-184", Orb, Magnet + new Vector3(0, 1.01f, 0)); Say("You put it back where it was.", 3); } return; }
        Say(_on ? "It's live. There's nothing on it." : "The winding's sound. It only wants switching on.", 4);
    }
    void Throw()
    {
        _on = !_on; Fx("clank", 0); if (!_fixed) { Say(_on ? "The needle doesn't move." : "Off. It makes no difference.", 4); Dress184(); return; }
        if (_on) { if (!Take()) Say("The lamp comes on, and the lights dip. Now it only wants something to hold.", 5); } else if (_held) { _held = false; Item("SCP-184", Orb, Magnet + new Vector3(0, 1.01f, 0)); Say("The hum dies. It's loose again.", 4); } Dress184();
    }
    /// <summary>The magnet has it, if it's lying near.</summary>
    bool Take() { if (It is not { } i || i.Data.Picked || i.GlobalPosition.DistanceTo(W(Magnet + Vector3.Up)) > 2.5f) return false; AnnexVoid.RemoveItem(A, i); _it = null; _held = true; Fx("clank", 1); Say("It snaps upright on the pole, and stays. For the first time since you came in the room feels finished.", 6); if (Log) GD.Print("[184] held"); return true; }
    ItemNode? It { get { if (_it != null && GodotObject.IsInstanceValid(_it) && _it.Data.TempName == Orb) return _it; return _it = A.Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == Orb); } }

    public override bool UseItem(ItemNode it)
    {
        string? s = it.Data.TempName switch
        {
            Orb => "Hollow. A round hole in every face, and no two of them the same. Through the biggest you can see the far wall of this room, and it's further off than it was.",
            Coil => "Twelve metres of new copper, varnished. Somebody has written MAGNET on the tag.",
            WoodCard => "It's pine. Somebody has carved the stripe on, and a face. It has too many eyes, all looking to the left.", GlassKit => "Glass, all of it, right through: the box, the bottles, what's in the bottles.", StoneCell => "Concrete. It has the weight exactly right.", _ => null,
        };
        if (s == null) return false; Say(s, 6); return true;
    }

    // ---------------------------------------------------------------- where the way in is

    void Home() { _way.GlobalTransform = Root.GlobalTransform * new Transform3D(new Basis(Vector3.Up, 0), new Vector3(0, 0, Depth - 0.004f)); }
    bool AtHome(Vector3 p) => InsideLocal(L(p), 0.5f); static bool Within(Vector3 p) => p.Y < -200 && Mathf.Abs(p.X - At.X) < 800 && Mathf.Abs(p.Z - At.Z) < 800;
    float WayYaw => Mathf.RadToDeg(_way.GlobalRotation.Y);
    static StandardMaterial3D Black(float a) => new() { AlbedoColor = new Color(0, 0, 0, a), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true, Transparency = a < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled };
    static StandardMaterial3D[]? _gloom;
    /// <summary>A doorway into the dark (as SCP-167's), front to -z.</summary>
    static void Gloom(Node3D under) { _gloom ??= new[] { Black(0.4f), Black(0.55f), Black(0.7f), Black(1) }; for (int i = 0; i < 4; i++) under.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.3f, 2.3f) }, MaterialOverride = _gloom[i], Position = new Vector3(0, 1.15f, -0.098f + i * 0.026f), RotationDegrees = new Vector3(0, 180, 0) }); }

    /// <summary>Put down somewhere else for a minute: a doorway in the nearest bare wall there. The old one's gone.</summary>
    bool Open(Vector3 from)
    {
        var space = A.GetWorld3D().DirectSpaceState; from += Vector3.Up * 0.3f; float best = 9; Vector3 at = default, n = default; var down = space.Cast(Ray.Q(from, from + Vector3.Down * 1.5f, 1)); float fy = down.Count > 0 ? down.Position.Y : from.Y - 0.35f;
        for (int k = 0; k < 24; k++)
        {
            float a = Mathf.Tau * k / 24; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var o = new Vector3(from.X, fy + 1.2f, from.Z); var h = space.Cast(Ray.Q(o, o + d * 9, 1)); if (h.Count == 0 || Mathf.Abs(h.Normal.Y) > 0.05f) continue; var nn = (h.Normal with { Y = 0 }).Normalized(); float dist = h.Position.DistanceTo(o); if (dist >= best) continue; if (!Flat(space, h.Position with { Y = fy }, nn)) continue; best = dist; at = h.Position with { Y = fy }; n = nn;
        }
        if (best > 8.9f) return false; float yaw = Mathf.Atan2(-n.X, -n.Z); Fx("way", at.X + n.X * 0.004f, at.Y, at.Z + n.Z * 0.004f, yaw); SayNear(at, "There's a doorway in that wall. There wasn't.", 5, 9); if (Log) GD.Print($"[184] way in at {at}, facing {n}"); return true;
    }
    /// <summary>A bare wall as wide and as high as a doorway, with floor in front of it.</summary>
    static bool Flat(PhysicsDirectSpaceState3D space, Vector3 foot, Vector3 n, float half = 0.85f, float lo = 0.25f, float hi = 2.4f)
    {
        var side = n.Cross(Vector3.Up); foreach (float x in new[] { -half, -half / 2, 0, half / 2, half }) foreach (float y in new[] { lo, (lo + hi) / 2, hi }) { var p = foot + side * x + Vector3.Up * y; var h = space.Cast(Ray.Q(p + n * 0.7f, p - n * 0.12f, 1)); if (h.Count == 0 || Mathf.Abs(h.Position.DistanceTo(p + n * 0.7f) - 0.7f) > 0.035f || h.Normal.Dot(n) < 0.99f) return false; }
        var f = space.Cast(Ray.Q(foot + n * 0.7f + Vector3.Up * 0.6f, foot + n * 0.7f + Vector3.Down * 0.3f, 1)); return f.Count > 0;
    }

    void Enter(PlayerController p)
    {
        var e = Front; if (e == null) return; var l = _way.GlobalTransform.AffineInverse() * p.GlobalPosition; float yaw = p.YawDeg - WayYaw, pitch = p.PitchDeg; Fx("door", p.GlobalPosition.X, p.GlobalPosition.Y, p.GlobalPosition.Z);
        p.Teleport(Mid(e) + new Vector3(Mathf.Clamp(l.X, -0.4f, 0.4f), 0.03f, -Pitch / 2 + 0.95f), Mathf.DegToRad(yaw)); p.PitchDeg = pitch; p.Lost184 = true; _look = 0; Stream(true); if (Log) GD.Print($"[184] slot {p.Slot} in, {_cells.Count} rooms");
        if (_said.Add(0)) Say("You know this room. You've walked through it since you woke up. It had something at the other end, then.", 7);
    }
    void Leave(PlayerController p)
    {
        var l = p.GlobalPosition - Mid(Front!); float yaw = p.YawDeg + WayYaw, pitch = p.PitchDeg; Fx("door", p.GlobalPosition.X, p.GlobalPosition.Y, p.GlobalPosition.Z); p.Teleport(_way.GlobalTransform * new Vector3(Mathf.Clamp(l.X, -0.4f, 0.4f), 0.03f, -0.95f), Mathf.DegToRad(yaw)); p.PitchDeg = pitch; p.Lost184 = false; if (Log) GD.Print($"[184] slot {p.Slot} out");
    }
    public override void PlayerTick(float ft)
    {
        if (Player.KillTimer < 0) return; var g = Player.GlobalPosition; var v = Player.Velocity with { Y = 0 }; bool inn = Within(g);
        if (inn && Front is { } f) { var l = g - Mid(f); if (Mathf.Abs(l.X) < 0.62f && l.Z < -Pitch / 2 + 0.72f && l.Z > -Pitch / 2 - 1 && v.Z < -0.2f) { Leave(Player); return; } Rooms(Player, l); }
        else if (!inn && g.DistanceSquaredTo(_way.GlobalPosition) < 6) { var l = _way.GlobalTransform.AffineInverse() * g; if (Mathf.Abs(l.X) < 0.62f && l.Z > -0.62f && l.Z < 0.4f && l.Y is > -0.3f and < 1.6f && (_way.GlobalBasis.Inverse() * v).Z > 0.2f) { Enter(Player); return; } }
        // lying in a hall: whatever's after them loses the way
        Player.Lost184 = inn || _loose && g.DistanceTo(_restAt) < LoseR && _rest > 3;
    }
    bool _loose;

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (_hum == null || !GodotObject.IsInstanceValid(_hum)) _hum = Loop(AnnexMesh.AssetPath("magnet184.wav"), Magnet + new Vector3(0, 0.6f, 0), 6); if (_hum != null) _hum.VolumeDb = _on && _fixed ? -6 : -60; if (Annex.PhotoMode) return;
        if ((_look -= dt) <= 0) { _look = 0.12f; Stream(false); if (Players.Multi) Resend(); }
        // where it is, and for how long
        _loose = false; if (_held) return; var it = It; if (it == null || it.Data.Picked) { _rest = 0; return; } var at = it.GlobalPosition; if (at.DistanceTo(_restAt) > 0.5f) { _restAt = at; _rest = 0; } _rest += dt; bool home = AtHome(at), inside = Within(at); _loose = !home && !inside; if (_loose && _rest > 4 && _said.Add(-1)) SayNear(at, "Nothing about the corridor has changed. It takes you a moment longer to be sure of it than it should.", 6);
        bool here = home ? _way.GlobalPosition.DistanceTo(W(new Vector3(0, 0, Depth))) < 1 : inside || _way.GlobalPosition.DistanceTo(at) < 12;
        if (!here && _rest > SettleSecs) { if (home) { var h = Root.GlobalTransform * new Vector3(0, 0, Depth - 0.004f); Fx("way", h.X, h.Y, h.Z, Root.GlobalRotation.Y); } else if (!Open(at)) _rest = SettleSecs - 15; here = true; }
        if (!here) return; if ((_grow -= dt * (inside ? 2 : 1)) <= 0) { _grow = GrowSecs * Rnd(0.75f, 1.3f); Grow(false); }
        bool any = false; foreach (var p in Players.All) if (p.KillTimer >= 0 && Within(p.GlobalPosition)) any = true; if (any && (_long -= dt) <= 0) { _long = Lengthen() ? LongSecs * Rnd(0.8f, 1.2f) : 8; }
    }
    public override void JoinerTick(float dt) { if ((_look -= dt) <= 0) { _look = 0.12f; Stream(false); } }

    void Resend()
    {
        if (_cells.Count > 0) { var c = _cells[_sendAt++ % _cells.Count]; Fx("cell", c.X, c.Z, c.Kind, c.Rot, c.Depth, c.Seed); } if (_sendAt % 20 == 0) { var p = _way.GlobalPosition; Fx("way", p.X, p.Y, p.Z, _way.GlobalRotation.Y); Fx("state", _fixed ? 1 : 0, _on ? 1 : 0, _held ? 1 : 0); }
    }
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "cell": Put((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); break;
            case "way": _way.GlobalTransform = new Transform3D(new Basis(Vector3.Up, a[3]), new Vector3(a[0], a[1], a[2])); break;
            case "state": _fixed = a[0] > 0; _on = a[1] > 0; _held = a[2] > 0; Dress184(); break;
            case "clank": Sound(AnnexMesh.AssetPath("clank184.wav"), a[0] > 0 ? Magnet + Vector3.Up : new Vector3(Width / 2 - 0.3f, 1.4f, 6.2f), 12); break;
            case "door": { var n = new Node3D(); A.AddChild(n); n.GlobalPosition = new Vector3(a[0], a[1], a[2]); Sfx.Play3D(n, AnnexMesh.AssetPath("door167.wav"), 6, 0.6f); n.GetTree().CreateTimer(6).Timeout += () => { if (GodotObject.IsInstanceValid(n)) n.QueueFree(); }; break; }
            case "grow": { var n = new Node3D(); A.AddChild(n); n.GlobalPosition = At + new Vector3(a[0] * Pitch, 1.5f, a[1] * Pitch); Sfx.Play3D(n, AnnexMesh.AssetPath("grow184.wav"), 60, 0.9f); n.GetTree().CreateTimer(8).Timeout += () => { if (GodotObject.IsInstanceValid(n)) n.QueueFree(); }; break; }
        }
    }

    public override void SaveLive(Dictionary<string, string> into) { string k = Live.Key("184"); var w = _way.GlobalPosition; into[k] = Live.Of(_fixed, _on, _held, _grow, _long, w, _way.GlobalRotation.Y, _rest); into[k + ".cells"] = Live.List(_cells, c => Live.Of(c.X, c.Z, c.Kind, c.Rot, c.Depth, c.Seed, c.Seen)); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "184", 8, out var s)) return; _fixed = s.B(0); _on = s.B(1); _held = s.B(2); _grow = s.F(3); _long = s.F(4); _way.GlobalTransform = new Transform3D(new Basis(Vector3.Up, s.F(6)), s.V(5)); _rest = s.F(7); _it = null; Clear();
        foreach (var g in Live.Each(from, "184", ".cells")) { Put(g.I(0), g.I(1), g.I(2), g.I(3), g.I(4), g.I(5)); _cells[^1].Seen = g.B(6); } Dress184(); Stream(true);
    }

    public override string Describe() => $"rooms {_cells.Count} live {_cells.Count(c => c.N != null)} deepest {(_cells.Count == 0 ? 0 : _cells.Max(c => c.Depth))} entry z {Front?.Z} grow {_grow:0} long {_long:0} fixed {_fixed} on {_on} held {_held} rest {_rest:0} loose {_loose} lost {Player.Lost184} in {Within(Player.GlobalPosition)} me {(Within(Player.GlobalPosition) ? Player.GlobalPosition - At : PlayerLocal)}";
    int _tst; public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 184 {arg}: {s}"); _tst++; string Txt() => Describe() + " | " + Messages.Text;
        switch (arg)
        {
            case "in": if (_tst == 2) Player.Teleport(W(new Vector3(0, 0.05f, Depth - 0.9f)), Root.GlobalRotation.Y + Mathf.Pi); if (_tst is > 2 and < 6) Player.Velocity = Root.GlobalBasis.Z * 2; if (_tst == 3 && !Within(Player.GlobalPosition)) Enter(Player); P(Txt()); break;
            case "back": if (_tst == 2) Enter(Player); if (_tst == 5) Leave(Player); P(Txt()); break;
            case "grow": if (_tst == 2) Enter(Player); if (_tst > 3) { Grow(false); if (_tst % 4 == 0) Lengthen(); } P(Txt()); break;
            case "tour": if (_tst == 2) { Enter(Player); for (int i = 0; i < 26; i++) Grow(true); } if (_tst > 3 && _tst % 3 == 0) { var c = _cells.OrderBy(x => x.Depth).ElementAt(_tst / 3 % _cells.Count); Player.Teleport(Mid(c) + new Vector3(0, 0.05f, 0), Rnd(0, 6)); } P(Txt()); break;
            case "deep": if (_tst == 2) { Enter(Player); for (int i = 0; i < 40; i++) Grow(true); } if (_tst is 3) { var c = _cells.OrderByDescending(x => x.Depth).First(); Player.Teleport(Mid(c) + new Vector3(0, 0.05f, 0), 0.4f); } P(Txt()); break;
            case "look": if (_tst == 2) { Enter(Player); for (int i = 0; i < 40; i++) Grow(true); } if (_tst >= 3 && _tst % 2 == 1) { var c = _cells[Mathf.Min(_cells.Count - 1, (_tst - 3) / 2 * 5 + 1)]; int d = Enumerable.Range(0, 4).First(q => Opens(c, q)); Player.Teleport(Mid(c) + new Vector3(Step[d].x, 0.05f, Step[d].z) * -1.5f, Mathf.Atan2(-Step[d].x, -Step[d].z)); Player.PitchDeg = 0; P($"{_kinds[c.Kind].Name} {c.Depth} deep"); } break;
            case "backs": if (_tst == 2) { Enter(Player); for (int i = 0; i < 60; i++) Grow(true); foreach (var c in _cells) if (c.N == null) Raise(c); } if (_tst == 6) Backs(); break;
            // every frame between two rooms, from three metres past it, looking back (even steps: from the side)
            case "frames": if (_tst == 2) { Enter(Player); for (int i = 0; i < 40; i++) Grow(true); } if (_tst >= 3) { var pr = _cells.SelectMany(c => Enumerable.Range(0, 4).Where(d => Joined(c, d)).Select(d => (c, d))).OrderBy(q => _kinds[Next(q.c, q.d)!.Kind].T == null ? 0 : 1).DistinctBy(q => (q.c.Kind, Next(q.c, q.d)!.Kind)).ToList(); int ix = (_tst - 3) / 2 % pr.Count; var (c, d) = pr[ix]; var sd = new Vector3(Step[d].x, 0, Step[d].z); var at = Mid(c) + sd * 8; var side = new Vector3(-sd.Z, 0, sd.X) * (_tst % 2 == 0 ? 0.8f : 0); Player.Teleport(at + sd * 2.6f + side + Vector3.Up * 0.05f, Mathf.Atan2(sd.X, sd.Z) ); Player.SetPitch(0); if (_tst % 2 == 1) GD.Print($"[184] frame {ix}: {_kinds[c.Kind].Name} seen from {_kinds[Next(c, d)!.Kind].Name}"); } break;
            case "bent": if (_tst == 2) { Enter(Player); _forceBent = true; Lengthen(true); } if (_tst == 3) { var c = Front!; Player.Teleport(Mid(c) + new Vector3(0, 0.3f, 6.9f), 0); } P(Txt()); break;
            case "mend": if (_tst == 2) { Inv.PickItem(A.Facility.Items.First(i => i.Data.TempName == Coil)); Mend(); } if (_tst == 3) Throw(); if (_tst == 6) Throw(); P(Txt()); break;
            case "carry": case "hall": if (_tst == 2) { var it = It!; it.GlobalPosition = arg == "hall" ? W(new Vector3(0, 0.3f, -2.5f)) : W(new Vector3(0, 0.3f, -2.5f)); it.Data.X = it.GlobalPosition.X / K; it.Data.Y = it.GlobalPosition.Y / K; it.Data.Z = -it.GlobalPosition.Z / K; } if (_tst == 3) { _rest = SettleSecs - 4; Player.Teleport(W(new Vector3(0.6f, 0.05f, -2f)), 0); } if (_tst == 12) Enter(Player); if (_tst == 14) Leave(Player); P(Txt()); break;
        }
    }

    const string DocText = "Item #: SCP-184\n\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-184 is to be held at the centre of an empty room by an electromagnet, touching nothing else. The room is to be measured every hour. Should the magnet fail, SCP-184 is to be moved to a new room within the hour, and the old one emptied and filled in.\n\nNobody is to go beyond the first room behind it without a line. Class 3 clearance.\n\nDescription: SCP-184 is a hollow dodecahedron of an unidentified metal, 10 cm across. There is a hole in the middle of each face, each of a different size, and a small ball at each corner.\n\nAny enclosed place it is left in begins to get bigger on the inside. At first the rooms that are there grow longer and wider. After about an hour new ones start. They are made up of what SCP-184 has been carried through, and the first of them are very good. Those further in are less so. Doors are put on walls with nothing behind them. Locks are made of wood. It copies how a thing looks, and has never found out what any of it is for.\n\nWalls that the building needs in order to stand up are, for some reason, left alone.\n\nMost of what is found in these rooms is of no use. Some of it is real. We don't know where it gets those.\n\nNOTE: The winding burnt out on Sunday. This was a two-man office. - Site engineer";
    const string Kowloon = "RECOVERY REPORT 184\nMobile Task Force Zeta-9 (\"Mole Rats\")\n\nSCP-184 was recovered from the Walled City of Kowloon, in a flat on the fourth floor, where it had been standing on a shelf for about two years. The family had thought it was a candle holder. They had been letting out the rooms.\n\nZeta-9 went in with two hundred metres of line and used all of it. The first dozen rooms were the flat, over and over. Then stairs, with the steps going the wrong way. Then streets, indoors.\n\nPeople were living in there. Some of them had not been outside for a year. They said they knew the way.\n\nThey said it wasn't far, it was only that it was further every day.\n\nOn the way out we counted the rooms. There were more than on the way in. There were more every time, and it was only ever the way OUT.\n\nRecommendation: if you find you have forgotten something in there, you have not.";
}
