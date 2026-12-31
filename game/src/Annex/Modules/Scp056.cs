using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-056 "A Beautiful Person" (Unknown Author). An EZ luxury suite behind a three-guard post (tranquilizer pistols on
/// the desk). It is whatever is better than whoever's looking: every time you blink, it's someone else. Its tell: it
/// never blinks (NPCs do). Any attack on it is instant death.
/// It is already out when you arrive (user 2026-12-13): both doors open, the three guards dead against the walls.
/// Loose: it walks out into the Entrance Zone as one of the staff (never near a gate), and changes form whenever nobody's looking. When it finds a group of people it
/// takes their faction and joins them; after a while the group turns on itself, each with whatever they have - guns,
/// knives, fists - and it walks away as someone else (user addition, 2026-12-13).
/// </summary>
public sealed partial class Scp056 : AnnexModule
{
    public override string Number => "056";
    public override Node3D? Prowler => _walker;
    public override string Title => "A Beautiful Person";
    public override string Zone => "EZ";
    public override float Width => 10f;
    public override float Depth => 11f;
    public override int EntranceKey => 1;   // the suite's design (user 2026-12-13): Level 1 and up may interact

    const float H = 3.0f, SuiteZ = 3.4f;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    static readonly (string model, string? tex, HumanRole role)[] Forms =
    {
        ("GFX\\npcs\\clerk.b3d", null, HumanRole.Scientist),
        ("GFX\\npcs\\guard.b3d", null, HumanRole.Guard),
        ("GFX\\npcs\\classd.b3d", null, HumanRole.ClassD),
        ("GFX\\npcs\\classd.b3d", "GFX\\npcs\\scientist.jpg", HumanRole.Scientist),
        ("GFX\\npcs\\classd.b3d", "GFX\\npcs\\scientist2.jpg", HumanRole.Scientist),
        ("GFX\\npcs\\classd.b3d", "GFX\\npcs\\janitor.jpg", HumanRole.ClassD),
    };

    AnnexFigure? _fig;
    ScpBody _body = null!;
    int _form;
    bool _wasShut, _loose;
    float _breachT = 70 * 2, _groupT, _swapT, _check, _unseenT;   // out from the start (user 2026-12-13)
    NpcHuman? _walker;
    DoorNode _suiteDoor = null!;
    int _logN;
    readonly List<NpcHuman> _guards = new();
    static readonly Vector3 StandAt = new(0.6f, 0, 7.4f);

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.4f, 0, SuiteZ + 0.7f), StandAt + new Vector3(0, 1.4f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, SuiteZ), new Vector3(hw, 0, SuiteZ), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _suiteDoor = Door(new Vector3(0, 0, SuiteZ), 0, 1, open: true);
        BuildPost(hw);
        BuildSuite(hw);
        MakeFigure(0);
        _body = ScpBody.Make(Root, "056", 1.75f, 0.3f);
        _body.Position = StandAt;
        ScpAttack.Attempted += OnAttempt;
    }

    void BuildPost(float hw)
    {
        Kit.Light(new Vector3(0, H - 0.15f, 1.7f), new Color(1f, 0.97f, 0.9f), 0.8f, 6);
        Model("desk", new Vector3(-2.6f, 0, 1.6f), 90, true);
        Item("Tranquilizer Pistol", "tranq027", new Vector3(-2.7f, 0.8f, 1.3f));
        Item("Tranquilizer Dart", "dart027", new Vector3(-2.5f, 0.8f, 1.9f));
        Doc("Document SCP-056", DocText, new Vector3(-2.5f, 0.8f, 1.6f));
        Doc("SCP-056 Guard Post Orders", Orders, new Vector3(-2.7f, 0.8f, 2.0f));
        // the post is already dead when you get there (user 2026-12-13): two slumped against the walls, one face down
        // on the floor between them. They turned on each other; their pistols are still on the desk.
        foreach (var (x, z, yaw, sit) in new[] { (-4.25f, 2.7f, -90f, true), (4.25f, 1.4f, 90f, true), (1.3f, 2.2f, 150f, false) })
        {
            var g = Human(NpcHuman.Kind.Guard, new Vector3(x, 0, z), yaw);
            g.NoGroup = true; g.Gravity = !sit;
            g.State = 8; g.CurrSpeed = 0; g.IsDead = true;
            if (sit) { g.SetFrame(100); var seat = W(new Vector3(x, 0.12f, z)); g.PoseHook = n => SitSlumped(n, seat); }
            else g.SetFrame(288);   // the end of guard.b3d's death fall
            _guards.Add(g);
        }
        WallMount(Kit.Plate("DO NOT ENGAGE SCP-056\nDO NOT LOOK AWAY FROM IT\nTRANQUILIZE ON ANY BREACH", new Vector3(2.2f, 1.7f, SuiteZ - WallT / 2 - 0.004f), 180, 0.65f, AnnexPlates.Style.Black), "056 orders");
    }

    /// <summary>Sitting upright on a chair or the edge of a bed (Class-D and clerk rigs, from their standing frame), hands on the knees.</summary>
    internal static void SitChair(NpcHuman n, Vector3 seat, float slump = 0.12f)
    {
        var f = n.Forward3(); var r = f.Cross(Vector3.Up).Normalized();
        n.AimBone("Bip01_Spine1", "Bip01_Spine2", (Vector3.Up + f * slump * 0.4f).Normalized(), 1);
        n.AimBone("Bip01_Spine2", "Bip01_Neck", (Vector3.Up + f * slump).Normalized(), 1);
        n.AimBone("Bip01_Neck", "Bip01_Head", (Vector3.Up + f * (0.2f + slump * 2)).Normalized(), 1);
        foreach (var (s, k) in new[] { ("L", -1f), ("R", 1f) })
        {
            n.AimBone($"Bip01_{s}_Thigh", $"Bip01_{s}_Calf", (f + r * k * 0.12f).Normalized(), 1);
            n.AimBone($"Bip01_{s}_Calf", $"Bip01_{s}_Foot", (Vector3.Down + f * 0.06f).Normalized(), 1);
            n.AimBone($"Bip01_{s}_UpperArm", $"Bip01_{s}_Forearm", (Vector3.Down + r * k * 0.16f + f * 0.3f).Normalized(), 1);
            n.AimBone($"Bip01_{s}_Forearm", $"Bip01_{s}_Hand", (f + Vector3.Down * 0.35f - r * k * 0.2f).Normalized(), 1);
            n.AimBone($"Bip01_{s}_Hand", $"Bip01_{s}_Finger0", (f + Vector3.Down * 0.3f).Normalized(), 1);
        }
        if (n.BonePos("Bip01_Pelvis") is { } pelvis) n.GlobalPosition += seat - pelvis;
    }
    /// <summary>A dead guard sitting on the floor with his back to the wall (guard.b3d's own rig): legs out in front,
    /// knees a little up, torso leaning back, head dropped forward onto one shoulder, arms hanging to the floor.</summary>
    internal static void SitSlumped(NpcHuman n, Vector3 seat)
    {
        var f = n.Forward3(); var r = f.Cross(Vector3.Up).Normalized();
        n.AimBone("Torso", "Chest", (Vector3.Up - f * 0.35f).Normalized(), 1);
        n.AimBone("Chest", "Neck", (Vector3.Up - f * 0.2f).Normalized(), 1);
        n.AimBone("Neck", "Head", (Vector3.Up * 0.4f + f * 0.7f + r * 0.35f).Normalized(), 1);
        foreach (var (s, k) in new[] { ("L", -1f), ("R", 1f) })
        {
            n.AimBone($"Upper Leg.{s}", $"Lower Leg.{s}", (f + Vector3.Up * 0.08f + r * k * 0.14f).Normalized(), 1);
            n.AimBone($"Lower Leg.{s}", $"Foot.{s}", (f + Vector3.Down * 0.12f + r * k * 0.08f).Normalized(), 1);
            n.AimBone($"Upper Arm.{s}", $"Lower Arm.{s}", (Vector3.Down + r * k * 0.35f + f * 0.1f).Normalized(), 1);
            n.AimBone($"Lower Arm.{s}", $"Hand.{s}", (Vector3.Down * 0.5f + f * 0.8f + r * k * 0.1f).Normalized(), 1);
            n.AimBone($"Hand.{s}", $"Fingers01.{s}", (f + Vector3.Down * 0.4f).Normalized(), 1);
        }
        if (n.BonePos("Torso") is { } pelvis) n.GlobalPosition += seat - pelvis;
    }

    void BuildSuite(float hw)
    {
        Kit.Light(new Vector3(-2, H - 0.15f, 7.2f), new Color(1f, 0.9f, 0.75f), 0.9f, 7);
        Kit.Light(new Vector3(2.5f, H - 0.15f, 9.5f), new Color(1f, 0.88f, 0.7f), 0.6f, 5);
        Model("rug002", new Vector3(-1.2f, 0, 7.4f), 0);
        Model("sofa002", new Vector3(-3.6f, 0, 7.6f), -90, true);   // front (-z) out into the room, off the -x wall
        Model("table002", new Vector3(-1.8f, 0, 7.6f), 0, true);
        Model("armchair002", new Vector3(-1.6f, 0, 5.4f), 180, true);   // facing the table and the TV (+z)
        Model("lamp002", new Vector3(-4.2f, 0, 9.6f), 0);
        Model("tv002", new Vector3(-1.8f, 0, 10.4f), 0, true);
        Model("shelf002", new Vector3(3.4f, 0, 10.4f), 180, true);
        Model("frame002", new Vector3(hw - 0.02f, 1.5f, 6.8f), -90);
        Model("bed", new Vector3(3.2f, 0, 7.2f), 0, true);
        // a full-length mirror on the wall that shows nothing worth remembering
        Kit.Box(new Vector3(hw - 0.03f, 1.1f, 4.6f), new Vector3(0.03f, 1.7f, 0.7f), AnnexMesh.Solid(new Color(0.75f, 0.8f, 0.85f), 0.05f, 0.9f), 1f, false);
    }

    void MakeFigure(int form)
    {
        if (_fig != null && GodotObject.IsInstanceValid(_fig)) _fig.QueueFree();
        var (model, tex, _) = Forms[form];
        _fig = AnnexFigure.Make(model, model.EndsWith("guard.b3d") ? 100 : 210, null, tex);   // guard.b3d idles at 77-201
        _fig.Position = StandAt;
        _fig.Rotation = new Vector3(0, Mathf.Pi, 0);
        Root.AddChild(_fig); Sent(_fig);
        _form = form;
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        if (!_loose)
        {
            // it turns to face whoever's in the room, and is someone else every time you blink
            if (_fig != null && PlayerInside)
            {
                var to = Player.GlobalPosition - _fig.GlobalPosition;
                _fig.GlobalRotation = new Vector3(0, Mathf.Atan2(to.X, to.Z), 0);
                bool shut = Player.EyesClosed;
                if (shut && !_wasShut) MakeFigure((_form + 1 + Rng.Next(Forms.Length - 1)) % Forms.Length);
                _wasShut = shut;
            }
            if ((_breachT -= ft) <= 0) Breach();
            return;
        }
        Loose(ft);
    }

    void Breach()
    {
        _loose = true;
        if (_fig != null) { _fig.QueueFree(); _fig = null; }
        _body.CollisionLayer = 0;
        // both doors stand open: it walks out on its own
        if (Entrance != null) Entrance.Open = true;
        _suiteDoor.Open = true;
        Spawn(W(StandAt + Vector3.Up * 0.3f), Forms[Rng.Next(Forms.Length)].role);
        if (Log) GD.Print("[056] breach");
    }

    /// <summary>A new body for it. It's no guard: as one it carries no P90 (user 2026-12-14) - only what it picked up
    /// itself, which passes from each form to the next ('carry': the last form's pack; null on the first).</summary>
    void Spawn(Vector3 at, HumanRole role, List<ItemNode>? carry = null)
    {
        _walker = Population.SpawnTest(role, at, "SCP-056", false);
        if (_walker == null) return;
        A.Humans.Add(_walker);   // the annex's: left out of saves, so a load doesn't free it under this module
        _walker.ShowLids = false;   // whatever it is, it never blinks (user 2026-12-14)
        _walker.NoGun = true;
        _walker.OnlyRetaliates = true;   // it harms no one unless they go for it first (user 2026-12-14)
        // the loadout the role came with: none of it on a later form (it has its own things), no gun on the first
        foreach (var it in _walker.Pack.ToList())
            if (carry != null || ScpcbD.World.Guns.IsGun(it.Data.TempName) || ScpcbD.World.Guns.IsMag(it.Data.TempName))
            {
                _walker.Pack.Remove(it);
                A.Facility.RemoveItem(it);
            }
        if (carry != null) foreach (var it in carry) if (GodotObject.IsInstanceValid(it)) _walker.Stash(it);
        _walker.PackChanged();
        _walker.DisplayName = "SCP-056";
        _groupT = 0; _swapT = 70 * Rnd(150, 260);
        WalkOut();
        if (Log) GD.Print($"[056] walks as a {role} at {at:0}");
    }

    void Loose(float ft)
    {
        if (_walker == null || !GodotObject.IsInstanceValid(_walker)) return;
        _walker.BlinkTimer = 70 * 100; _walker.BlinkShut = 0;   // the tell: it never blinks
        if ((_check -= ft) > 0) return;
        _check = 35; if (_ev) return;   // (its event room has it)
        if (Log && ++_logN % 10 == 0) GD.Print($"[056] {_walker.Type} at {L(_walker.GlobalPosition):0.0} goal {_walker.GoalName}");
        WalkOut();
        // in a group: after a while, the group turns on itself
        var g = _walker.Group;
        if (g != null && g.Members.Count(m => m != _walker && GodotObject.IsInstanceValid(m) && !m.IsDead) >= 2)
        {
            if ((_groupT += 35) > 70 * 90)
            {
                var ms = g.Members.Where(m => m != _walker && GodotObject.IsInstanceValid(m) && !m.IsDead).ToList();
                for (int i = 0; i < ms.Count; i++) ms[i].Attack(ms[(i + 1) % ms.Count]);
                SayNear(_walker, "Somebody in the group says something about somebody else. Then they're all at each other's throats.", 5);
                if (Log) GD.Print($"[056] group of {ms.Count} turns on itself");
                _walker.Shun(120);
                _groupT = 0; _swapT = 70 * 40;
            }
        }
        // whenever nobody's looking (out of view, or the player blinks), it's someone else (user 2026-12-13)
        var wp = _walker.GlobalPosition + Vector3.Up * 1.5f;
        bool seen = !Player.EyesClosed && Sees(L(wp), 40) && LookAt(L(wp)) > 0.45f;
        if (seen) _unseenT = 0;
        else if ((_unseenT += 35) > 70 * Rnd(4, 10) && _walker.Group == null && _walker.KnockedOut <= 0)
        {
            var at = _walker.GlobalPosition + Vector3.Up * 0.1f; float yaw = _walker.GlobalRotation.Y;
            var role = Forms[Rng.Next(Forms.Length)].role;
            var carry = TakePack();
            _walker.QueueFree(); _walker = null; _unseenT = 0;
            float keepSwap = _swapT;
            Spawn(at, role, carry);
            _swapT = keepSwap;
            if (_walker != null) _walker.GlobalRotation = new Vector3(0, yaw, 0);
            return;
        }
        // now and then, out of sight, it's someone else somewhere else in the zone (never near a gate)
        if ((_swapT -= 35) <= 0 && _walker.GlobalPosition.DistanceTo(Player.GlobalPosition) > 12)
        {
            var spot = SomewhereInZone();
            var role = Forms[Rng.Next(Forms.Length)].role;
            var carry = TakePack();
            _walker.QueueFree(); _walker = null;
            if (spot != null) Spawn(spot.Value, role, carry);
        }
    }

    // ---- its event room (EventRooms/Ev056.cs)
    bool _ev; int _evForm = -1;
    public bool EvOut => _loose && _walker is { } w && GodotObject.IsInstanceValid(w) && !w.IsDead && w.KnockedOut <= 0 && w.Group == null;
    public NpcHuman? EvBody => _walker;
    public void EvTake(Vector3 at, float yaw, bool inPlace = false)
    {
        _ev = true; var roles = new[] { HumanRole.Scientist, HumanRole.Guard, HumanRole.ClassD }; int f = Rng.Next(roles.Length); if (f == _evForm) f = (f + 1) % roles.Length; _evForm = f;
        if (inPlace && _walker != null) { at = _walker.GlobalPosition; yaw = _walker.Yaw; }
        var carry = _walker != null ? TakePack() : null; _walker?.QueueFree(); _walker = null; Spawn(at, roles[f], carry);
        if (_walker != null) { _walker.State = 99; _walker.AnimByMotion = true; _walker.Yaw = yaw; _walker.BlinkTimer = 70 * 100; }
    }
    public void EvEnd() { if (!_ev) return; _ev = false; if (_walker != null && GodotObject.IsInstanceValid(_walker)) { _walker.State = 0; _walker.AnimByMotion = false; _walker.Shun(60); } _swapT = 70 * Rnd(60, 120); _unseenT = 0; }

    /// <summary>What the current form carries, taken off it before it's dropped for the next.</summary>
    List<ItemNode> TakePack()
    {
        var l = _walker!.Pack.ToList();
        _walker.Pack.Clear();
        return l;
    }

    /// <summary>Still inside the chamber: there are no waypoints in here, so lead it through the open doors and out;
    /// past the entrance its own wandering takes over (user 2026-12-13: "pathing on its own").</summary>
    void WalkOut()
    {
        if (_walker == null) return;
        float z = L(_walker.GlobalPosition).Z;
        if (z < 0.3f) return;
        var pts = new[] { new Vector3(-0.3f, 0, SuiteZ + 0.9f), new Vector3(0, 0, SuiteZ - 0.9f), new Vector3(0, 0, 0.9f), new Vector3(0.4f, 0, -1.6f) }
            .Where(p => p.Z < z - 0.3f).Select(W).ToArray();
        if (pts.Length > 0) _walker.GoVia(pts);
    }

    Vector3? SomewhereInZone()
    {
        const float K = Units.BlitzToMeters;
        var home = Root.GlobalPosition;
        var gates = Facility.Layout.Rooms.Where(r => r.Template.Name.StartsWith("gate") || r.Template.Name.StartsWith("exit")).Select(r => new Vector3(r.X * K, r.Y * K, -r.Z * K)).ToList();
        var pts = Facility.Waypoints.Select(b => new Vector3(b.X * K, b.Y * K, -b.Z * K))
            .Where(p => p.DistanceTo(home) < 60 && Mathf.Abs(p.Y - home.Y) < 2 && gates.All(gp => gp.DistanceTo(p) > 25) && p.DistanceTo(Player.GlobalPosition) > 15).ToList();
        return pts.Count == 0 ? null : pts[Rng.Next(pts.Count)];
    }

    void OnAttempt(string num)
    {
        if (num != "056") return;
        Player.KillAs(DeathKind.Default, (_walker ?? (Node3D?)_fig)?.GlobalPosition, "You raised your hand against SCP-056.\n\nIt was the most beautiful thing you had ever seen. You didn't feel it happen.");
    }

    public override string Describe() => _loose ? $"loose as {(_walker != null ? _walker.Type.ToString() + " at " + L(_walker.GlobalPosition).ToString("0.0") + " goal " + _walker.GoalName : "-")} group {_walker?.Group?.Members.Count ?? 0} t {_groupT / 70:0}s" : $"in suite, form {_form}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "blink": Player.Teleport(W(new Vector3(0, 0, SuiteZ + 1.2f)), 0); break;
            case "breach": _breachT = 1; break;
            case "guard":   // loose, as a guard, in front of the player: it should carry no P90
                Breach();
                if (_walker != null) { _walker.QueueFree(); _walker = null; }
                Spawn(W(StandAt + Vector3.Up * 0.3f), HumanRole.Guard);
                Player.Teleport(W(new Vector3(0.6f, 0, SuiteZ - 1.6f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
                GD.Print($"[056] test guard: gun {(_walker?.Gun != null)} pack [{string.Join(", ", _walker?.Pack.Select(i => i.Data.TempName) ?? new string[0])}]");
                break;
            case "attack": ScpAttack.Attempt("056"); break;
        }
    }

    const string DocText = @"Item #: SCP-056

Object Class: Euclid

Special Containment Procedures: SCP-056 is kept in a furnished suite of its choosing in the Entrance Zone. Access is open to Level 1 personnel and above for interaction. A post of three security personnel armed with tranquilizer weapons is maintained outside at all times. No member of staff is to strike, threaten or otherwise attack SCP-056.

Description: SCP-056 has no fixed appearance. Each observer sees it as a person or object slightly superior to themselves - better dressed, more qualified, more attractive. Its form changes whenever it is not being observed. It is invariably described as beautiful.

Individuals who attack SCP-056 die. No mechanism has been identified.

NOTE: SCP-056 does not blink.";

    const string Orders = @"GUARD POST ORDERS - SCP-056

1. Three on post. Never two. Never one.
2. Do not look away from it for longer than a blink. You will have to blink. It doesn't. Watch for that.
3. If it's out, it will look like one of us. Count heads. If there is one more of us than there should be, do NOT try to work out which. Tranquilize the lot and sort it out later.
4. Do not touch it. Do not raise a hand to it. Officer ████ did.
5. If you find yourself agreeing with it, leave the post.";
}
