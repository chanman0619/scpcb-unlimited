using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-054 and SCP-009 (user 2026-12-22: "if red ice reaches the fountain, the nymph freezes into a hostile red form. The
/// nitrogen flush or heat lamps can prevent it"). It gets there poured out of a cup, up the drains once SCP-009 has been
/// loose for eight minutes, or on her, from a puddle near its tank. The fountain then has ninety seconds. The flush
/// freezes the water before it turns; the lamps boil it off, so there's nothing to turn (and the heat drives her out).
/// Red, she needs no water: she hunts anyone, breaks doors, and what she touches starts to freeze. Only cold stops her:
/// the flush with her shut in the enclosure, or the coolant in SCP-009's flooded chamber.
/// Also the water she leaves about, for SCP-075 (Scp075.Trail.cs).
/// </summary>
public sealed partial class Scp054
{
    const float TaintSecs = 90, DrainWait = 70 * 60 * 8, DoorBreak = 70 * 4;
    bool _tainted, _carries, _red, _fountainRed, _lamps, _melted;
    float _taintT, _alarmT, _redT, _redHit, _redDoorT, _redPatchD, _redStuckT;
    Vector3 _redWander, _redLast;
    bool _redHasWander;
    Node3D _shards = null!;
    readonly List<MeshInstance3D> _lampHeads = new();
    readonly List<OmniLight3D> _lampLights = new();
    MeshInstance3D _lampKnob = null!;
    readonly List<(Vector3 at, float r, Node3D node, float until)> _redPatches = new();
    float _clk;
    Scp009? _s009;
    static StandardMaterial3D? _redMat, _redWater;
    /// <summary>Red ice, matte like CB's props: its rock texture in red, laid on by axis (the nymph's parts have no usable UVs).</summary>
    internal static StandardMaterial3D RedMat => _redMat ??= MakeRed();
    internal static readonly Color RedColor = new(2.6f, 0.2f, 0.24f);   // (the sheet is dark: brightened)
    static StandardMaterial3D MakeRed()
    {
        var m = new StandardMaterial3D
        {
            AlbedoTexture = ScpcbD.World.TextureCache.Load(ScpcbD.Core.GamePaths.Resolve("GFX/map/rock.jpg")), AlbedoColor = RedColor,
            Uv1Triplanar = true, Uv1Scale = Vector3.One * 1.6f, EmissionEnabled = true, Emission = new Color(0.035f, 0, 0.004f),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        AnnexMesh.MatteShading(m);
        return m;
    }

    /// <summary>--looselog: how many of her parts wear the red ice on this machine.</summary>
    internal string RedParts() => $"{_nymph.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Count(m => m.MaterialOverride == RedMat)} red parts";
    public override IEnumerable<Vector3>? LooseBodies => _nymph != null && GodotObject.IsInstanceValid(_nymph) ? new[] { _nymph.GlobalPosition } : null;

    void BuildRed(float hw)
    {
        // four heat lamps over the fountain and their switch, by the flush in the airlock
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
        {
            var at = FountainAt + new Vector3(sx * 1.2f, H - FountainAt.Y - 0.09f, sz * 1.2f);
            Kit.Box(at + new Vector3(0, 0.03f, 0), new Vector3(0.4f, 0.1f, 0.4f), AnnexMesh.Solid(new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.6f), 1f, false);
            var head = AnnexMesh.Cyl(Root, at + new Vector3(0, -0.045f, 0), 0.15f, 0.04f, LampMat(false));
            _lampHeads.Add(head);
        }
        var l = Kit.Light(FountainAt + new Vector3(0, H - 0.5f, 0), new Color(1f, 0.45f, 0.2f), 0f, 7, false, false);
        _lampLights.Add(l);
        var sw = new Vector3(hw - 0.03f, 1.3f, 3.0f);
        Kit.Box(sw, new Vector3(0.05f, 0.3f, 0.22f), AnnexMesh.Solid(new Color(0.5f, 0.3f, 0.12f), 0.6f, 0.3f), 1f, false);
        _lampKnob = AnnexMesh.Box(Root, sw + new Vector3(-0.045f, 0.03f, 0), new Vector3(0.04f, 0.09f, 0.04f), AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.6f));
        Kit.Plate("HEAT LAMPS\nDRIES THE FOUNTAIN", sw + new Vector3(0.026f, 0.3f, 0.02f), -90, 0.3f, AnnexPlates.Style.Caution);
        Click(sw, 1.5f, LampClick);
        // red ice grown out of her: hidden until it is
        _shards = new Node3D { Name = "Shards", Visible = false };
        _nymphBody.AddChild(_shards);
        int seed = 5409;
        foreach (var (at, size, rot) in new[]
        {
            (new Vector3(0, 1.32f, 0.08f), 0.3f, new Vector3(55, 0, 0)), (new Vector3(-0.2f, 1.36f, 0), 0.24f, new Vector3(0, 0, 40)), (new Vector3(0.2f, 1.36f, 0), 0.24f, new Vector3(0, 0, -40)),
            (new Vector3(0, 1.0f, 0.1f), 0.26f, new Vector3(75, 0, 0)), (new Vector3(0, 1.62f, 0.02f), 0.2f, new Vector3(15, 0, 0)),
        })
        {
            var c = AnnexMeshX.IceCluster(seed++, 5, size, RedMat);
            c.Position = at; c.RotationDegrees = rot;
            _shards.AddChild(c);
        }
    }

    static StandardMaterial3D LampMat(bool on) => on ? AnnexMesh.Solid(new Color(1f, 0.42f, 0.16f), 0.4f, 0, 2.5f) : AnnexMesh.Solid(new Color(0.3f, 0.12f, 0.08f), 0.5f);

    void LampClick()
    {
        if (_iced) { Say("The lamps click on and off again. Nothing in there is going to thaw.", 3); return; }
        SetLamps(!_lamps);
        Sound("SFX\\General\\LightSwitch.ogg", new Vector3(Width / 2 - 0.05f, 1.3f, 3.0f), 5);
        Say(_lamps ? "The heat lamps over the fountain glow orange. Steam starts to lift off the water." : "The heat lamps tick as they cool.", 4);
        if (Log) GD.Print($"[054] heat lamps {(_lamps ? "on" : "off")}");
    }

    void SetLamps(bool on)
    {
        _lamps = on;
        foreach (var h in _lampHeads) h.MaterialOverride = LampMat(on);
        foreach (var l in _lampLights) l.LightEnergy = on ? 1.4f : 0;
        _lampKnob.RotationDegrees = new Vector3(0, 0, on ? 35 : 0);
        if (on) _refilled = false;
    }

    // ---------------------------------------------------------------- red ice in the fountain

    /// <summary>SCP-009 has reached the fountain.</summary>
    public void Taint(string how)
    {
        if (_tainted || _iced || _red || _fountainRed || _melted || _level < 0.1f) return;
        _tainted = true; _taintT = 0; _alarmT = 0;
        SayNear(W(FountainAt + Vector3.Up), "A thread of red spreads through the fountain. Where it touches the stone, it stops being water.", 6);
        if (Log) GD.Print($"[054] SCP-009 in the fountain ({how})");
    }

    void TickRedIce(float ft)
    {
        _clk += ft;
        _s009 ??= A.Modules.OfType<Scp009>().FirstOrDefault();
        if (_s009 is { } nine)
        {
            if (nine.LooseFor > DrainWait && !_drained) { _drained = true; Taint("up the drains"); }
            if (_state == State.Waiting && _pool >= 0 && _pool < _pools.Count && nine.Loose && _pools[_pool].at.DistanceTo(nine.TankAt) < 30) _carries = true;
        }
        if (_carries && _state is State.Home or State.Settled && _carries) { _carries = false; Taint("she carried it home"); }
        // the lamps: the water goes off as steam, and the heat drives her out
        if (_lamps && !_iced)
        {
            _refilled = false;
            _level = Mathf.MoveToward(_level, 0, ft / 70 / 30);
            _heat = Mathf.MoveToward(_heat, 1, ft / 70 / 40);
            if (_level > 0.05f && Engine.GetPhysicsFrames() % 90 == 0) AnnexFx.Steam(Root, FountainAt + new Vector3(0, 0.7f, 0), new Vector3(0.9f, 0.1f, 0.9f), 16, 0.25f);
        }
        _water.Visible = _iced || _level > 0.05f;
        if (_tainted)
        {
            if (_level <= 0.06f)
            {
                _tainted = false;
                PaintWater(0);
                SayNear(W(FountainAt + Vector3.Up), "The last of the water boils away. What's left of the red is a rust-coloured dust in the bowl, with nothing to turn.", 6);
                if (Log) GD.Print("[054] the lamps dried the fountain: red ice stopped");
            }
            else
            {
                _taintT += ft;
                float k = _taintT / 70 / TaintSecs;
                if (Engine.GetPhysicsFrames() % 10 == 0) PaintWater(Mathf.Min(1, k));
                if ((_alarmT -= ft) <= 0) { _alarmT = 70 * 8; Sound(AnnexMesh.AssetPath("buzzer024.wav"), new Vector3(Width / 2 - 0.1f, 1.75f, 1.2f), 16, 0.6f); }
                if (k >= 1)
                {
                    _tainted = false; _fountainRed = true;
                    PaintWater(1);
                    if (Log) GD.Print($"[054] the fountain has turned ({_state})");
                    if (_state is not (State.Home or State.Settled)) SayNear(W(FountainAt + Vector3.Up), "The fountain creaks and sets. It is red all the way through, and it is waiting for her.", 6);
                }
            }
        }
        // hers too, if she's in it - or when she comes home to it
        if (_fountainRed && !_red && !_melted && _state is State.Home or State.Settled && _fountainRed && !_red && !_melted) Turn();
        for (int i = _redPatches.Count - 1; i >= 0; i--)
        {
            var p = _redPatches[i];
            float left = p.until - _clk;
            if (left <= 0) { if (GodotObject.IsInstanceValid(p.node)) p.node.QueueFree(); _redPatches.RemoveAt(i); continue; }
            if (left < 70 * 5) p.node.Scale = new Vector3(left / 350, 1, left / 350);
        }
        if (_redPatches.Count > 0 && Engine.GetPhysicsFrames() % 35 == 0)
            foreach (var h in NpcHuman.All.ToList())
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.PdState <= 0 && _redPatches.Any(p => Mathf.Abs(p.at.Y + 0.64f - h.GlobalPosition.Y) < 0.8f && new Vector2(p.at.X - h.GlobalPosition.X, p.at.Z - h.GlobalPosition.Z).Length() < p.r))
                    h.Hurt(4);
    }
    bool _drained;

    readonly List<(MeshInstance3D mi, Material? was)> _waterWas = new();
    /// <summary>The fountain's water, from its own colour (0) to solid red (1).</summary>
    void PaintWater(float k)
    {
        if (_waterWas.Count == 0)
            foreach (var part in new[] { _water, _spill })
                foreach (var mi in part.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) _waterWas.Add((mi, mi.MaterialOverride));
        if (k <= 0) { foreach (var (mi, was) in _waterWas) mi.MaterialOverride = was; return; }
        _redWater ??= new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.06f, MetallicSpecular = 0.9f, EmissionEnabled = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _redWater.AlbedoColor = new Color(0.2f, 0.4f, 0.45f, 0.5f).Lerp(new Color(0.42f, 0.02f, 0.04f, 0.95f), Mathf.Sqrt(k));
        _redWater.Emission = new Color(0.22f, 0, 0.02f) * k;
        foreach (var (mi, _) in _waterWas) mi.MaterialOverride = _fountainRed ? RedMat : _redWater;   // (turned: frozen solid)
    }

    /// <summary>The flush with red ice about: true if it was dealt with here.</summary>
    bool FlushRed()
    {
        if (_red)
        {
            if (!InEnclosure(_pos)) { Say("FLUSH INHIBITED: SUBJECT NOT IN ENCLOSURE.", 3); return true; }
            FlushFx();
            FreezeFountain(); PaintIceOver();
            _red = false; _fountainRed = false; _state = State.Frozen; _rise = 1; _nymphBody.Scale = Vector3.One; _nymph.Visible = true;
            RedLook(false);
            foreach (var mi in _nymph.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverride = _iceMat;
            Say("Liquid nitrogen floods the enclosure. SCP-009 melts in the cold: the red runs out of her across the tiles, and what's left standing is plain white ice.", 7);
            if (Log) GD.Print("[054] red form flushed: frozen");
            return true;
        }
        if (_state is State.Home or State.Settled || !(_tainted || _fountainRed)) return false;   // she's in it: the ordinary flush
        FlushFx();
        FreezeFountain(); PaintIceOver();
        _tainted = _fountainRed = false;
        Say("Liquid nitrogen floods the empty enclosure. The red melts out of the water and the fountain freezes white. She has no home to come back to, but it won't be red.", 7);
        if (Log) GD.Print("[054] tainted fountain flushed with her away");
        return true;
    }
    void FlushFx()
    {
        Sound("SFX\\General\\Hiss.ogg", FountainAt + Vector3.Up, 14, 1f);
        AnnexFx.Steam(Root, FountainAt + new Vector3(0, 1, 0), new Vector3(3, 1, 3), 120, 0.35f);
    }
    void PaintIceOver() { SetLamps(false); _water.Visible = true; }
    bool InEnclosure(Vector3 w) { var l = L(w); return InsideLocal(l, 0) && l.Z > LockZ + 0.2f; }

    // ---------------------------------------------------------------- red

    void RedLook(bool on)
    {
        _shards.Visible = on;
        if (on) foreach (var mi in _nymph.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverride = RedMat;
    }

    void Turn()
    {
        _red = true; _breached = true;
        RedLook(true);
        _state = State.Climbing; _climbOut = true; _climbT = -1.2f; _openT = 0;   // a moment, standing in it, before she steps out
        _climbFrom = W(FountainAt + new Vector3(0, 0.45f, 0)); _climbTo = W(RimOut);
        _walker.Door = _ => true;
        _redHasWander = false; _redDoorT = 0; _redT = 0;
        SayNear(W(FountainAt + Vector3.Up), "She comes up out of the fountain with a sound like a lake breaking. She is red ice from the eyes down, and she isn't singing.", 6, 16);
        Sound("SFX\\General\\GlassBreak.ogg", FountainAt + Vector3.Up, 16, 0.8f);
        if (Log) GD.Print("[054] turned: red form");
    }

    void RedWalk(float ft)
    {
        _redT += ft;
        if (_s009?.ColdAt(_pos) == true)
        {
            SayNear(_pos, "The coolant closes round her knees, and she goes soft. In a breath there's nothing of her but a red stain thinning in the cold.", 6);
            _red = false; _melted = true; _state = State.Settled; _nymph.Visible = false; _fountainRed = false;
            if (Log) GD.Print("[054] red form melted in SCP-009's coolant");
            return;
        }
        var prey = AnnexWorld.Nearest(A, _pos, 28, p => Mathf.Abs(p.At.Y - _pos.Y) < 2.5f);
        Vector3 goal;
        if (prey is { } pr) goal = pr.At with { Y = AnnexWorld.FeetY(pr) };
        else
        {
            if (!_redHasWander || new Vector2(_redWander.X - _pos.X, _redWander.Z - _pos.Z).Length() < 1.2f || _redStuckT > 70 * 6) { _redWander = RedRoam(); _redHasWander = true; _redStuckT = 0; }
            goal = _redWander;
        }
        if (BreakDoor(goal, ft)) return;
        var before = _pos;
        if (prey is not { } np || new Vector2(np.At.X - _pos.X, np.At.Z - _pos.Z).Length() > 0.75f)   // arm's length, not inside them
        _pos = MoveToward(goal, (prey != null ? 1.75f : 1.1f) * ft / 70, ft);
        float moved = new Vector2(_pos.X - before.X, _pos.Z - before.Z).Length();
        _redStuckT = moved < 0.002f * ft ? _redStuckT + ft : 0;
        Face(moved > 1e-4f ? _pos - before : goal - _pos);
        _nymph.GlobalPosition = _pos; _nymph.Visible = true; _rise = 1; _nymphBody.Scale = Vector3.One;
        float d = prey is { } q ? new Vector2(q.At.X - _pos.X, q.At.Z - _pos.Z).Length() : 99;
        Pose(moved, d < 2.2f ? 1 : 0, ft);
        if ((_stepT += moved) > 0.7f) { _stepT = 0; Sfx.Play3D(_nymph, AnnexMesh.AssetPath($"tap068_{Rng.Next(4)}.wav"), 9, 0.8f); }
        if ((_redPatchD += moved) > 5) { _redPatchD = 0; RedPatch(_pos, Rnd(0.35f, 0.55f)); }
        _redHit -= ft;
        if (prey is not { } t || d > 1.05f || _redHit > 0 || Mathf.Abs(t.At.Y - _pos.Y) > 1.8f) return;
        _redHit = 70 * 1.5f;
        Sfx.Play3D(_nymph, $"SFX\\General\\Slash{Rng.Next(1, 3)}.ogg", 10, 0.9f);
        if (t.Npc is { } h)
        {
            string who = h.Described;
            h.Hurt(45);
            if (h.IsDead) { RedPatch(h.GlobalPosition with { Y = _pos.Y }, 0.8f); SayNear(_pos, $"{who} stops moving with her hand on them. The red goes on spreading after they've fallen.", 5); }
            return;
        }
        Player.HurtBy(DeathKind.Default, _pos);
        Player.Injuries += 0.8f; Player.Bloodloss += 8;
        Player.CameraShake = 2;
        _s009?.Infect(Player.WearingHazmat > 0 ? 6 : 18);
        Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Damage{Rng.Next(1, 10)}.ogg");
        Say("Her fingers go in like icicles. They're warm. The warmth stays in you when she pulls them out.", 4);
        if (Player.Injuries > 5) Player.Kill("Subject D-9341 found with deep puncture wounds to the chest, the surrounding tissue converted to SCP-009. SCP-054 is to be considered compromised.");
    }

    /// <summary>A shut door on her way: four seconds and she's through it, and it doesn't shut again.</summary>
    bool BreakDoor(Vector3 goal, float ft)
    {
        var dir = (goal - _pos) with { Y = 0 };
        DoorNode? door = null; float bd = 1.5f;
        void Try(DoorNode x)
        {
            if (!GodotObject.IsInstanceValid(x) || x.Open) return;
            var to = (x.GlobalPosition - _pos) with { Y = 0 };
            if (Mathf.Abs(x.GlobalPosition.Y - _pos.Y) > 2 || to.Length() > bd || dir.Length() < to.Length() || to.Length() > 0.5f && _walker.Path.Count == 0 && dir.Normalized().Dot(to.Normalized()) < 0.2f) return;
            bd = to.Length(); door = x;
        }
        if (Population.HasDoorGrid) { foreach (int i in Population.DoorsNear(_pos, _pos, 1.6f)) if (i < Facility.Doors.Count) Try(Facility.Doors[i]); }
        else foreach (var x in Facility.Doors) Try(x);
        if (door == null) { _redDoorT = 0; return false; }
        float was = _redDoorT;
        _redDoorT += ft;
        Face(door.GlobalPosition - _pos);
        Pose(0, 1, ft);
        if ((int)(was / 70) != (int)(_redDoorT / 70)) Sfx.Play3D(door, AnnexMesh.AssetPath("break068.wav"), 14, 0.7f);
        if (_redDoorT < DoorBreak) return true;
        _redDoorT = 0;
        door.Locked = false; door.Open = true; door.Locked = true; door.AutoClose = false;
        SayNear(door.GlobalPosition, "Red frost runs through the door's seams, and the mechanism bursts.", 4);
        if (Log) GD.Print($"[054] red form breaks a door at {L(door.GlobalPosition):0.0}");
        return true;
    }

    Vector3 RedRoam()
    {
        const float K = Units.BlitzToMeters;
        var pts = Facility.Waypoints.Select(b => new Vector3(b.X * K, b.Y * K, -b.Z * K)).Where(p => p.DistanceTo(_pos) is > 6 and < 30 && Mathf.Abs(p.Y - _pos.Y) < 2).ToList();
        return pts.Count > 0 ? pts[Rng.Next(pts.Count)] : W(new Vector3(Rnd(-3, 3), 0, -2.5f));
    }

    void RedPatch(Vector3 at, float r)
    {
        at = new Vector3(at.X, AnnexWorld.Floor(A, at), at.Z);
        if (_redPatches.Count >= 14 || _redPatches.Any(p => p.at.DistanceTo(at) < p.r + r)) return;
        var n = new MeshInstance3D { Mesh = AnnexMeshX.Puddle(r, Rng.Next(), 24, 0.012f), MaterialOverride = RedMat, Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0) };
        A.AddChild(n);
        n.GlobalPosition = at + new Vector3(0, 0.007f, 0);
        AnnexRoomSync.Spawned.Add(n);
        _redPatches.Add((at, r, n, _clk + 70 * 150));
    }

    public override void PlayerTick(float ft)
    {
        if (_redPatches.Count == 0 || Player.KillTimer < 0 || Player.WearingHazmat > 0) return;
        var p = Player.GlobalPosition;
        foreach (var q in _redPatches)
            if (p.Y - q.at.Y is > -0.3f and < 1.0f && new Vector2(p.X - q.at.X, p.Z - q.at.Z).Length() < q.r) { _s009?.Touched(); break; }
    }

    // ---------------------------------------------------------------- the water she leaves (SCP-075 follows it)

    readonly List<(Vector3 at, float t)> _prints = new();
    void Printed(Vector3 at) { _prints.Add((at, _clk)); if (_prints.Count > 60) _prints.RemoveAt(0); }

    /// <summary>Where she is, while she's water and out of her fountain.</summary>
    public Vector3? HerAt => _red || _melted ? null : _state is State.Walking or State.Drowning || _state == State.Grabbing && _grabWalking ? _pos
        : _state is State.Waiting or State.Grabbing && _pool >= 0 && _pool < _pools.Count ? _pools[_pool].at : null;

    /// <summary>The next water worth crawling to from a point: her, close by; her freshest footprint near it; the nearest puddle.</summary>
    public Vector3? NextWater(Vector3 from, float max, HashSet<Vector3> skip)
    {
        if (HerAt is { } her && her.DistanceTo(from) < 25) return her;
        for (int i = _prints.Count - 1; i >= 0 && _clk - _prints[i].t < 70 * 30; i--)
            if (_prints[i].at.DistanceTo(from) is > 1f and < 12) return _prints[i].at;
        Vector3? best = null; float bd = max;
        foreach (var (at, _) in _pools) if (!skip.Contains(at) && at.DistanceTo(from) is var d && d < bd) { bd = d; best = at; }
        return best;
    }

    public bool WaterNear(Vector3 at, float r) => _pools.Any(p => p.at.DistanceTo(at) < r) || _prints.Any(p => _clk - p.t < 70 * 30 && p.at.DistanceTo(at) < r);

    /// <summary>SCP-075 has got to a puddle and drinks it. True if she was in it.</summary>
    public bool Drunk(Vector3 at)
    {
        bool her = HerAt is { } h && h.DistanceTo(at) < 1.2f;
        bool holding = _state == State.Grabbing;
        if (her)
        {
            SayNear(at, holding ? "The snail touches her heel. She lets go of you all at once, shudders down to nothing, and it drinks her off the floor."
                : "The snail reaches the edge of her. She shudders, thins and pours away down the drain, and it drinks what she leaves.", 6);
            _state = State.Travelling; _rise = 0; _nymph.Visible = false; _grabT = 70 * Rnd(150, 240); _openT = -70 * 60; _victim = null;
            if (Log) GD.Print("[054] SCP-075 caught her: back to the fountain");
        }
        int i = _pools.FindIndex(p => p.at.DistanceTo(at) < 0.8f);
        if (i >= 0)
        {
            AnnexWater.Spots.RemoveAll(s => s.at == _pools[i].at);
            if (GodotObject.IsInstanceValid(_pools[i].node)) _pools[i].node.QueueFree();
            _pools.RemoveAt(i);
            if (_pool == i) _pool = -1; else if (_pool > i) _pool--;
        }
        if (her) _pool = -1;
        return her;
    }

    /// <summary>Now and then she comes up outside SCP-075's door, and leaves a puddle there.</summary>
    int DoorPool()
    {
        _s075 ??= A.Modules.OfType<Scp075>().FirstOrDefault();
        if (_s075 is not { Asleep: true } s) return -1;
        var at = s.DoorStep;
        int have = _pools.FindIndex(p => p.at.DistanceTo(at) < 2);
        if (have >= 0) return have;
        int n = _pools.Count;
        AddPool(at);
        if (_pools.Count == n) return -1;
        // and a string of them leading off down the halls: what SCP-075 follows once it's out
        const float K = Units.BlitzToMeters;
        var pts = Facility.Waypoints.Select(b => new Vector3(b.X * K, b.Y * K, -b.Z * K)).Where(p => p.DistanceTo(at) < 45 && Mathf.Abs(p.Y - at.Y) < 2).ToList();
        var last = at;
        for (int i = 0; i < 5; i++)
        {
            var next = pts.Where(p => p.DistanceTo(last) is > 6 and < 18 && _pools.All(q => q.at.DistanceTo(p) > 6)).OrderBy(p => p.DistanceTo(last) - p.DistanceTo(at) * 0.5f).Select(p => (Vector3?)p).FirstOrDefault();
            if (next is not { } to) break;
            AddPool(to); last = to;
        }
        if (Log) GD.Print($"[054] comes up outside SCP-075's chamber, {_pools.Count - n} puddles");
        return n;
    }
    Scp075? _s075;

    // ---------------------------------------------------------------- saves, tests

    public override void SaveLive(Dictionary<string, string> into)
    {
        SaveOut(into);
        if (!_tainted && !_carries && !_red && !_fountainRed && !_lamps && !_melted && !_iced && !_drained) return;
        int B(bool b) => b ? 1 : 0;
        into["Annex054.red"] = System.FormattableString.Invariant($"{B(_tainted)}|{_taintT}|{B(_carries)}|{B(_red)}|{B(_fountainRed)}|{B(_lamps)}|{B(_melted)}|{B(_iced)}|{B(_state == State.Frozen)}|{_pos.X}|{_pos.Y}|{_pos.Z}|{_level}|{B(_drained)}");
    }

    public override void LoadLive(Dictionary<string, string> from)
    {
        LoadOut(from);
        if (!from.TryGetValue("Annex054.red", out var s)) return;
        var p = s.Split('|');
        float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
        bool T(int i) => p[i] == "1";
        _tainted = T(0); _taintT = F(1); _carries = T(2); _fountainRed = T(4); _melted = T(6); _level = F(12); _drained = T(13);
        if (_level < 0.95f) _refilled = false;
        SetLamps(T(5));
        if (_fountainRed) PaintWater(1);
        if (T(7)) FreezeFountain();
        if (T(8)) { _state = State.Frozen; _breached = true; _rise = 0.9f; Show(FountainAt + new Vector3(0, 0.45f, 0), 0.9f); foreach (var mi in _nymph.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverride = _iceMat; }
        else if (_melted) { _state = State.Settled; _nymph.Visible = false; _breached = true; }
        else if (T(3))
        {
            _red = true; _breached = true; RedLook(true); _walker.Door = _ => true;
            _pos = new Vector3(F(9), F(10), F(11)); _state = State.Red; _nymph.GlobalPosition = _pos;
        }
        if (Log) GD.Print($"[054] after load: {Describe()}");
    }

    bool TestRed(string arg)
    {
        void Every(int secs, int n) { for (int i = 1; i <= n; i++) Root.GetTree().CreateTimer(secs * i).Timeout += () => { if (GodotObject.IsInstanceValid(Root)) GD.Print($"[cross] {Describe()}"); }; }
        void Later(float s, System.Action a) => Root.GetTree().CreateTimer(s).Timeout += () => { if (GodotObject.IsInstanceValid(Root)) a(); };
        if (arg.StartsWith("red")) ScpcbD.Player.PlayerController.GodMode = true;
        var airlock = W(new Vector3(Width / 2 - 1.0f, 0.3f, 2.4f));
        switch (arg)
        {
            case "pour":
                Player.Teleport(W(FountainAt + new Vector3(0, 0.3f, -1.7f)), 0);
                Later(0.5f, () =>
                {
                    var c = Item("cup", "cup", PlayerLocal + Vector3.Up); c.Data.Name = "Cup of red ice"; Inv.PickItem(c);
                    GD.Print($"[cross] pour handled {UseItem(c)} tainted {_tainted} cups left {Inv.Slots.Count(x => x?.Data.TempName == "cup")}");
                });
                Every(10, 11); return true;
            case "lamps": Player.Teleport(airlock); Taint("test"); Later(5, LampClick); Every(5, 10); return true;
            case "flush": Player.Teleport(airlock); Taint("test"); Later(5, Flush); Every(3, 4); return true;
            case "carry":
                _breachT = 1; Tick(1); Player.Teleport(airlock);
                _s009 ??= A.Modules.OfType<Scp009>().FirstOrDefault(); _s009?.Test("breach");
                if (_s009 != null) AddPool(_s009.TankAt + new Vector3(3, 0, -10));
                _pool = _pools.Count - 1; _state = State.Waiting; _grabT = 70 * 3; _hops = 4; _heat = 0; _climateOk = true;
                Every(3, 6); return true;
            case "red": case "redview": case "redroom":
                _fountainRed = true; PaintWater(1); _state = State.Home;
                if (arg == "redroom") Player.Teleport(W(new Vector3(2.6f, 0.3f, LockZ + 1.2f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi * 0.9f);
                else Player.Teleport(airlock, 0);
                Every(2, 20); return true;
            case "redflush":
                _fountainRed = true; _state = State.Home; Player.Teleport(airlock); Later(4.5f, Flush); Every(2, 5); return true;
            case "redcold":
                _fountainRed = true; _state = State.Home; Player.Teleport(airlock);
                Later(6, () => { _s009 ??= A.Modules.OfType<Scp009>().FirstOrDefault(); if (_s009 == null) return; _s009.Test("breach"); _s009.Test("flood"); _pos = _s009.TankAt + new Vector3(0, 0, 0); });
                Every(4, 8); return true;
        }
        return false;
    }
}
