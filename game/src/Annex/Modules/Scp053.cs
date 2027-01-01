using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-053 "Young Girl" (Dr Gears). An LCZ playroom at least 5 x 5 m behind a suit-up anteroom (containment suits, eye
/// shields, the steel safety line on its reel, the ten-minute timer). She plays, wanders her room, talks a little, and
/// looks at you. A hazard to route around, never an enemy:
/// - eye contact or lingering past ten minutes builds paranoia (a "Paranoid" debuff icon, user 2026-12-13: not being close); nearby people start to look
///   like threats and your aim drifts toward them; full, you lunge at her and your heart stops. A hazmat suit and an eye
///   shield (gas mask) slow it.
/// - any attack on her (a shot, a punch, SCP-034's knife) is a heart attack: she takes no harm.
/// - her toys and drawings are harmless items, but a guard who sees you carrying one treats you as contaminated.
/// - breach: once the facility's breached her line comes loose and she wanders a little way out; guards and Class-D who
///   stay near her too long turn on each other.
/// </summary>
public sealed partial class Scp053 : AnnexModule
{
    public override string Number => "053";
    public override string Title => "Young Girl";
    public override float Width => 8f;
    public override float Depth => 10f;
    public override int EntranceKey => 3;   // the article names no clearance: Euclid class default, Level 3

    const float H = 2.8f, RoomZ = 3.6f;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _girl = null!, _head = null!, _armL = null!, _armR = null!, _legL = null!, _legR = null!;
    ScpBody _body = null!;
    Label3D _timer = null!;
    DoorNode _inner = null!;
    readonly AnnexWorld.Walker _walk = new() { Door = d => d.Open, Lifts = true };
    Vector3 _goal;
    /// <summary>The player's SCP-053 paranoia, 0..100, for the HUD's debuff row.</summary>
    public static float Level;
    /// <summary>SCP-122's light calms the player being ticked: added there, used up here.</summary>
    public static float Soothe;
    float _paranoia, _inside, _idle, _gait, _breachT = 70 * Rnd(420, 900), _crowdT, _guardCheck;
    bool _loose, _lunging, _dead;
    float _lungeT;
    readonly Dictionary<NpcHuman, float> _near = new();
    int _talk;
    readonly List<ItemNode> _toys = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.6f, 0, RoomZ + 1.0f), new Vector3(0.4f, 0.7f, RoomZ + 3.6f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // the playroom wall and its door (opened from the anteroom side)
        Partition(new Vector3(-hw, 0, RoomZ), new Vector3(hw, 0, RoomZ), H, wall, new AnnexKit.Hole(hw + 1.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _inner = Door(new Vector3(1.6f, 0, RoomZ), 0);
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(1f, 0.97f, 0.92f), 0.8f, 5);
        Kit.Light(new Vector3(0, H - 0.15f, 6.8f), new Color(1f, 0.93f, 0.82f), 1.0f, 7);
        BuildAnteroom(hw);
        BuildPlayroom(hw);
        // her
        _girl = Model("girl053", new Vector3(-0.5f, 0, 7.0f), 180);
        _head = (Node3D)_girl.FindChild("Head", true, false)!;
        _armL = (Node3D)_girl.FindChild("ArmL", true, false)!; _armR = (Node3D)_girl.FindChild("ArmR", true, false)!;
        _legL = (Node3D)_girl.FindChild("LegL", true, false)!; _legR = (Node3D)_girl.FindChild("LegR", true, false)!;
        _body = ScpBody.Make(_girl, "053", 0.95f, 0.22f);
        _goal = _girl.GlobalPosition;
        ScpAttack.Attempted += OnAttempt;
        var gt = NpcHuman.AddThreat(_girl, false, null, () => _loose); gt.Label = "053"; gt.Nav = true;
    }

    void BuildAnteroom(float hw)
    {
        // the suit rack: two containment suits on hooks, eye shields on the shelf, one of each to take
        var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.55f), 0.5f, 0.5f);
        var rack = new Vector3(-hw + 0.3f, 0, 1.8f);
        Kit.Box(rack + new Vector3(0, 1.85f, 0), new Vector3(0.3f, 0.04f, 1.8f), steel, 1f, false);
        foreach (float dz in new[] { -0.85f, 0.85f }) Kit.Box(rack + new Vector3(0, 0.93f, dz), new Vector3(0.04f, 1.86f, 0.04f), steel, 1f, true);
        var suit = AnnexMesh.Solid(new Color(0.85f, 0.8f, 0.3f), 0.8f);
        foreach (float dz in new[] { -0.4f, 0.3f })
        {
            AnnexMesh.Ball(Root, rack + new Vector3(0.12f, 1.25f, dz), 0.26f, suit, new Vector3(0.6f, 1.9f, 1f));
            AnnexMesh.Ball(Root, rack + new Vector3(0.12f, 1.72f, dz), 0.16f, suit);
        }
        Item("Hazmat Suit", "hazmatsuit", rack + new Vector3(0.45f, 0.05f, 0.6f));
        Item("Gas Mask", "gasmask", rack + new Vector3(0.45f, 0.05f, -0.6f));
        WallMount(Kit.Plate("CONTAINMENT SUIT AND EYE SHIELD\nREQUIRED FOR PHYSICAL CONTACT\nNO EYE CONTACT", new Vector3(-hw + 0.004f, 2.1f, 1.8f), 90, 0.6f, AnnexPlates.Style.Black), "053 suit rule");
        // the safety line reel by the inner door and the ten-minute timer over it
        var reel = new Vector3(2.75f, 0.9f, RoomZ - WallT / 2 - 0.12f);
        Kit.Cylinder(reel, 0.18f, 0.12f, AnnexMesh.Solid(new Color(0.75f, 0.15f, 0.1f), 0.6f), false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Cylinder(reel + new Vector3(0, 0, -0.07f), 0.13f, 0.02f, steel, false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Box(reel + new Vector3(0, -0.45f, 0.06f), new Vector3(0.08f, 0.9f, 0.04f), steel, 1f, false);
        _timer = Kit.Readout(new Vector3(1.6f, 2.68f, RoomZ - WallT / 2 - 0.01f), 180, 0.6f, 0.16f, new Color(1f, 0.25f, 0.2f), 64);
        _timer.Text = "10:00";
        WallMount(Kit.Plate("ONE PERSON AT A TIME\nSAFETY LINE AT ALL TIMES\n10 MINUTES MAXIMUM", new Vector3(-0.6f, 1.6f, RoomZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Black), "053 rules");
        Model("desk", new Vector3(2.6f, 0, 1.1f), 180, true);
        Doc("Document SCP-053", DocText, new Vector3(2.4f, 0.79f, 1.0f));
        Doc("SCP-053 Incident Note", Note, new Vector3(2.8f, 0.79f, 1.1f));
    }

    void BuildPlayroom(float hw)
    {
        // a soft rug, a little table and chairs, a low bed, a shelf of books, toy blocks, crayon drawings on the wall
        Kit.Box(new Vector3(0, 0.004f, 7.0f), new Vector3(3.2f, 0.008f, 2.6f), AnnexMesh.Solid(new Color(0.55f, 0.7f, 0.55f), 0.95f), 1f, false);
        var wood = AnnexKit.Mat("wood.jpg");
        var tbl = new Vector3(2.2f, 0, 5.2f);
        Kit.Box(tbl + new Vector3(0, 0.45f, 0), new Vector3(0.8f, 0.04f, 0.6f), wood, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(tbl + new Vector3(sx * 0.35f, 0.22f, sz * 0.25f), new Vector3(0.04f, 0.44f, 0.04f), wood, 1f, false);
        Kit.Collider(tbl + new Vector3(0, 0.23f, 0), new Vector3(0.8f, 0.46f, 0.6f));
        foreach (int s in new[] { -1, 1 })
        {
            var ch = tbl + new Vector3(s * 0.62f, 0, 0);
            Kit.Box(ch + new Vector3(0, 0.25f, 0), new Vector3(0.3f, 0.03f, 0.3f), AnnexMesh.Solid(s < 0 ? new Color(0.8f, 0.3f, 0.3f) : new Color(0.3f, 0.45f, 0.8f), 0.6f), 1f, true);
            Kit.Box(ch + new Vector3(s * 0.14f, 0.42f, 0), new Vector3(0.03f, 0.34f, 0.3f), AnnexMesh.Solid(s < 0 ? new Color(0.8f, 0.3f, 0.3f) : new Color(0.3f, 0.45f, 0.8f), 0.6f), 1f, false);
        }
        // a sheet of paper and crayons on the table
        Kit.Box(tbl + new Vector3(-0.1f, 0.471f, 0), new Vector3(0.3f, 0.004f, 0.21f), AnnexMesh.Solid(new Color(0.97f, 0.97f, 0.95f), 0.9f), 1f, false);
        var colours = new[] { new Color(0.9f, 0.15f, 0.1f), new Color(0.15f, 0.4f, 0.9f), new Color(0.95f, 0.8f, 0.1f), new Color(0.2f, 0.7f, 0.3f) };
        for (int k = 0; k < 4; k++) Kit.Cylinder(tbl + new Vector3(0.2f, 0.477f, -0.12f + k * 0.05f), 0.005f, 0.08f, AnnexMesh.Solid(colours[k], 0.7f), false).RotationDegrees = new Vector3(0, 0, 90);
        // the bed in the far corner
        var bed = new Vector3(-hw + 0.55f, 0, Depth - 1.1f);
        Kit.Box(bed + new Vector3(0, 0.15f, 0), new Vector3(0.8f, 0.3f, 1.5f), wood, 1f, true);
        Kit.Box(bed + new Vector3(0, 0.34f, 0), new Vector3(0.74f, 0.1f, 1.44f), AnnexMesh.Solid(new Color(0.92f, 0.85f, 0.88f), 0.9f), 1f, false);
        Kit.Box(bed + new Vector3(0, 0.42f, 0.55f), new Vector3(0.45f, 0.08f, 0.25f), AnnexMesh.Solid(new Color(0.97f, 0.97f, 0.97f), 0.9f), 1f, false);
        // bookcase and blocks
        Model("bookcase", new Vector3(hw - 0.3f, 0, Depth - 1.2f), 90, true, 0.7f);
        var rng = new System.Random(53);
        for (int k = 0; k < 9; k++)
        {
            var at = new Vector3(0.6f + (float)rng.NextDouble() * 1.2f, 0.05f, 7.6f + (float)rng.NextDouble() * 0.9f);
            if (k > 5) at = new Vector3(0.9f + (k - 6) * 0.1f, 0.15f + (k == 8 ? 0.1f : 0), 7.4f);
            Kit.Box(at, new Vector3(0.1f, 0.1f, 0.1f), AnnexMesh.Solid(colours[k % 4], 0.6f), 1f, false, null, (float)rng.NextDouble() * 90);
        }
        // drawings taped to the walls: houses, a sun, many figures holding hands - and some of people lying down, in red
        var paper = AnnexMesh.Solid(new Color(0.97f, 0.96f, 0.9f), 0.9f);
        for (int k = 0; k < 6; k++)
        {
            var at = new Vector3(-hw + 0.008f, 1.0f + (k % 2) * 0.35f, 5.0f + k * 0.5f);
            Kit.Box(at, new Vector3(0.003f, 0.25f, 0.33f), paper, 1f, false, null, 0).RotationDegrees = new Vector3((k - 2.5f) * 3, 0, 0);
            Kit.Box(at + new Vector3(0.0025f, 0, 0), new Vector3(0.004f, 0.08f, 0.12f), AnnexMesh.Solid(colours[k % 4], 0.8f), 1f, false);
        }
        // her toys, to take
        _toys.Add(Item("Teddy Bear", "toy053", new Vector3(-hw + 0.6f, 0.47f, Depth - 0.6f)));
        _toys.Add(Item("Child's Drawing", "toy053", new Vector3(2.1f, 0.48f, 5.2f)));
    }

    // ---------------------------------------------------------------- tick

    bool PlayerNear(float d) => _girl.GlobalPosition.DistanceTo(Player.GlobalPosition) < d;

    public override void Ridden(Node3D body, float moved, float ft) { Pose(moved, ft); }
    public override void Tick(float ft)
    {
        if (_dead) return;
        if (Annex.PhotoMode) { Pose(0, ft); return; }
        float speed = Wander(ft);
        Pose(speed, ft);
        LookAtPlayer(ft);
        Crowd(ft);
        Guards(ft);
        // the line comes loose once the facility is breached (and a while after the game starts)
        if (!_loose && (_breachT -= ft) <= 0) { _loose = true; _inner.Open = true; if (Log) GD.Print("[053] loose"); }
        _timer.Text = "10:00";   // (a player in her room puts their own time on it: PlayerTick, after this)
    }

    public override string[] PerPlayer => new[] { "_paranoia", "_inside", "_lunging", "_lungeT" };
    /// <summary>Her effect on each player (co-op: each their own), and the timer over the door for whoever's inside.</summary>
    public override void PlayerTick(float ft)
    {
        if (_dead || Annex.PhotoMode) return;
        Paranoia(ft);
        // the timer over the door runs while you're in her room
        bool inRoom = PlayerInside && PlayerLocal.Z > RoomZ;
        if (inRoom) _inside += ft; else _inside = Mathf.Max(0, _inside - ft * 0.2f);
        float left = Mathf.Max(0, 600 - _inside / 70);
        if (inRoom) _timer.Text = $"{(int)left / 60:00}:{(int)left % 60:00}";
    }

    /// <summary>She potters about: a few steps to a toy, a stop, another. Loose, her stops reach a little way out of the
    /// room (the hallway outside, the next corridor) - never far.</summary>
    float Wander(float ft)
    {
        if (_lunging) return 0;
        var at = _girl.GlobalPosition;
        if ((_idle -= ft) > 0) return 0;
        if (new Vector2(at.X - _goal.X, at.Z - _goal.Z).Length() < 0.3f)
        {
            _idle = 70 * Rnd(4, 12);
            if (_loose && Rng.Next(3) == 0)
            {
                var home = W(new Vector3(0, 0, 7));
                var p = AnnexWorld.Route(A, at, home + new Vector3(Rnd(-9, 9), 0, Rnd(-9, 9)), d => d.Open);
                _goal = p.Count > 0 ? p[^1] : W(new Vector3(Rnd(-2.8f, 2.8f), 0, Rnd(RoomZ + 0.8f, Depth - 0.8f)));
                if (_goal.DistanceTo(home) > 12) _goal = home;
            }
            else _goal = W(new Vector3(Rnd(-2.8f, 2.8f), 0, Rnd(RoomZ + 0.8f, Depth - 0.8f)));
            return 0;
        }
        float step = 0.55f / 70 * ft;
        var next = _walk.Advance(A, at, _goal, step, ft);
        var d = next - at; d.Y = 0;
        if (d.LengthSquared() > 1e-6f) _girl.GlobalRotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
        else _idle = 70;
        _girl.GlobalPosition = next;
        return step;
    }

    void Pose(float speed, float ft)
    {
        _gait += speed * 14;
        float sw = speed > 0 ? Mathf.Sin(_gait) * 0.5f : 0;
        _legL.Rotation = new Vector3(sw, 0, 0); _legR.Rotation = new Vector3(-sw, 0, 0);
        _armL.Rotation = new Vector3(-sw * 0.7f, 0, 0); _armR.Rotation = new Vector3(sw * 0.7f, 0, 0);
        if (_lunging) { _armL.Rotation = new Vector3(-1.4f, 0, 0); _armR.Rotation = new Vector3(-1.4f, 0, 0); }
    }

    void LookAtPlayer(float ft)
    {
        var to = Player.GlobalPosition - _girl.GlobalPosition;
        float want = 0;
        if (to.Length() < 8)
        {
            float worldYaw = Mathf.Atan2(-to.X, -to.Z);
            want = Mathf.Clamp(Mathf.Wrap(worldYaw - _girl.GlobalRotation.Y + Mathf.Pi, 0, Mathf.Tau) - Mathf.Pi, -1.2f, 1.2f);
        }
        _head.Rotation = new Vector3(0, Mathf.Lerp(_head.Rotation.Y, want, Mathf.Min(1, 0.06f * ft)), 0);
    }

    /// <summary>Paranoia: eye contact builds it fast, overstaying the ten minutes fast; being close does not. The suit
    /// and eye shield each halve it. As it climbs, the edges redden, people nearby look like threats and your aim pulls
    /// toward them; full, you go for her.</summary>
    void Paranoia(float ft)
    {
        if (Player.KillTimer < 0) return;
        var eyes = L(_head.GlobalPosition) + new Vector3(0, 0.13f, 0);
        float d = DistTo(eyes);
        float rise = 0;
        if (d < 7 && Sees(eyes, 7) && LookAt(eyes) > 0.985f) rise += 1.4f;      // looking her in the eye
        if (_inside > 70 * 600) rise += 1.2f;
        float shield = (Player.WearingHazmat > 0 ? 0.5f : 1f) * (Player.WearingGasMask > 0 ? 0.5f : 1f);
        if (rise > 0) _paranoia = Mathf.Min(100, _paranoia + rise * shield * Telekill.Left(Player) * ft / 70 * 6);
        else _paranoia = Mathf.Max(0, _paranoia - ft / 70 * 1.5f);
        if (Soothe > 0) { _paranoia = Mathf.Max(0, _paranoia - Soothe); Soothe = 0; }
        if (_paranoia > 0.5f)
        {
            A.Ui.Vignette(new Color(0.6f, 0, 0), _paranoia / 100 * 0.8f);
        }
        Level = _paranoia;   // the "Paranoid" debuff icon (GameHud), red when it's bad
        if (_paranoia > 40)
        {
            // the aim drifts toward the nearest other person: they're the danger, aren't they
            var nearest = NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 10)
                .OrderBy(h => h.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault();
            if (nearest != null)
            {
                var to = nearest.GlobalPosition - Player.GlobalPosition;
                float want = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
                float diff = Mathf.Wrap(want - Player.YawDeg + 180, 0, 360) - 180;
                Player.YawDeg += diff * 0.004f * (_paranoia - 40) / 60 * ft;
            }
        }
        if (_paranoia >= 100 && !_lunging) Lunge();
        if (_lunging)
        {
            _lungeT += ft;
            var to = _girl.GlobalPosition - Player.GlobalPosition; to.Y = 0;
            Player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
            Player.ForceMove = 1.4f;
            if (to.Length() < 0.8f || _lungeT > 70 * 6) HeartAttack("You reached for her. Your chest seized before your hands got there.");
        }
    }

    void Lunge()
    {
        _lunging = true; _lungeT = 0;
        Say("She's the danger. She was always the danger. You have to - ", 3);
        if (Log) GD.Print("[053] lunge");
    }

    void OnAttempt(string num)
    {
        if (num != "053" || _dead || !PlayerNear(25)) return;
        HeartAttack("You attacked SCP-053. She wasn't hurt. Your heart stopped.");
    }

    void HeartAttack(string why)
    {
        if (Player.KillTimer < 0) return;
        _lunging = false; Player.ForceMove = 0;
        if (Log) GD.Print("[053] heart attack");
        Player.KillAs(DeathKind.Default, _girl.GlobalPosition, why + "\n\nCause of death: cardiac arrest.");
    }

    /// <summary>People who hang about near her too long turn on each other (guards and Class-D).</summary>
    void Crowd(float ft)
    {
        if ((_crowdT -= ft) > 0) return;
        _crowdT = 35;
        var at = _girl.GlobalPosition;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.DisplayName.StartsWith("SCP-")) continue;
            if (h.GlobalPosition.DistanceTo(at) < 4.5f) _near[h] = (_near.TryGetValue(h, out var t) ? t : 0) + 35;
            else _near.Remove(h);
        }
        foreach (var (h, t) in _near.ToList())
        {
            if (t < 70 * 20 || !GodotObject.IsInstanceValid(h) || h.IsDead) continue;
            var foe = _near.Keys.Where(o => o != h && GodotObject.IsInstanceValid(o) && !o.IsDead).OrderBy(o => o.GlobalPosition.DistanceTo(h.GlobalPosition)).FirstOrDefault();
            if (foe == null) continue;
            h.Attack(foe); foe.Attack(h);
            _near.Remove(h); _near.Remove(foe);
            SayNear(h, $"{h.DisplayName} rounds on {foe.DisplayName}, shouting about the girl.", 4);
            if (Log) GD.Print($"[053] {h.Name} and {foe.Name} turn on each other");
        }
    }

    /// <summary>A guard who sees you with one of her toys treats you as contaminated.</summary>
    void Guards(float ft)
    {
        if ((_guardCheck -= ft) > 0) return;
        _guardCheck = 50;
        if (!Inv.Slots.Any(i => i != null && i.Data.TempName == "toy053")) return;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Role != HumanRole.Guard || h.GoalName == "Fight") continue;
            var d = Player.GlobalPosition - h.GlobalPosition;
            if (d.Length() > 8) continue;
            var hit = h.GetWorld3D().DirectSpaceState.Cast(Ray.Q(h.GlobalPosition + Vector3.Up * 1.5f, Player.Camera.GlobalPosition, 1 | DoorNode.DoorLayer));
            if (hit.Count > 0) continue;
            h.AttackPlayer();
            SayNear(h, "GUARD: \"That's one of 053's! You're contaminated - get on the ground!\"", 4);
        }
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "toy053") return false;
        Say(item.Data.Name == "Teddy Bear" ? "A worn little bear. Someone has sewn its ear back on, twice." : "A crayon drawing: a house, a sun, and a lot of people holding hands. Some of them are lying down, coloured in red.", 5);
        return true;
    }

    public override bool HeldClick(ItemNode held) => false;

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => !_loose && !_dead;
    public override bool ForceBreach() { if (!CanBreach) return false; _breachT = 1; return true; }
    public override string Describe() => $"paranoia {_paranoia:0} inside {_inside / 70:0}s loose {_loose} lunging {_lunging} near {_near.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "stare": Player.Teleport(W(new Vector3(-0.5f, 0, 5.5f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); _girl.Position = new Vector3(-0.5f, 0, 7.0f); _idle = 70 * 60; break;
            case "lunge": _paranoia = 99.5f; break;
            case "shoot": ScpAttack.Attempt("053"); break;
            case "loose": _breachT = 1; break;
        }
    }

    const string DocText = @"Item #: SCP-053

Object Class: Euclid

Special Containment Procedures: SCP-053 is kept in a room no smaller than 5 m x 5 m, furnished as a child's playroom. Toys, books and games are rotated every three months. She is fed three meals a day and up to two snacks on request.

Personnel having physical contact must wear a full atmosphere-containment suit and eye shield, and must not make eye contact. Items SCP-053 gives to staff are to be quarantined. Only one person may enter at a time, attached to a steel safety line, and must leave within ten minutes. Any personnel who act erratically, scream, grab at SCP-053 or try to remove their suit are to be removed and quarantined. No sharp objects or firearms are permitted in the room.

Description: SCP-053 appears to be a girl of about three. She speaks and is of pleasant disposition. Any human over the age of three who makes eye contact with her, touches her, or remains near her for more than ten minutes becomes paranoid and homicidal toward her. Those who harm her die of heart attacks or seizures. Her own injuries heal almost at once.";

    const string Note = @"INCIDENT NOTE - SCP-053 ANTEROOM

Reminder to all security: anything that has been in that room - toys, drawings, so much as a crayon - is to be treated as contaminated, and so is whoever is carrying it. Detain on sight. Do not argue with them. They will tell you she is lovely. She is.

D-4410 and D-4417 were left in the anteroom together for twenty minutes during the shift change. Clean-up is ongoing.

She asked where they went. Nobody answered her.";
}
