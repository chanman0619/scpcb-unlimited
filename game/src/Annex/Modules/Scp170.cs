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
/// SCP-170 "A Tube of Superglue" (far2). User-approved card 2026-12-22: five drops. A drop on a shut door seals it; a drop at somebody's
/// feet, person or SCP, and they stay where they are. No mounting things with it, and no harm in it for whoever carries it. SCP-106 walks
/// through a glued door as he does through any other, and there's nothing of SCP-165 to glue.
/// Settled 2026-12-28 by the user: "things sealed with scp-170 should never open again". No shouldering a door out, no slipping out of a
/// shoe, no strong SCP tearing loose: glued is glued, over a save too. (What eats the door itself still eats it: then there's no door.)
/// </summary>
public sealed class Scp170 : AnnexModule
{
    public override string Number => "170";
    public override string Title => "A Tube of Superglue";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 7f;
    public override float Depth => 7.6f;
    public override int EntranceKey => 2;   // the article: "any secure storage locker", nobody removes it without approval; Safe class default, Level 2

    public const string Temp = "glue170"; public const int Drops = 5; const float H = 3.6f;
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp170? _me; float _t;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.0f, 0.02f, 6.05f), new Vector3(0, 1.12f, Depth - 0.3f));
    public override float? PhotoFov => 34;
    public static void RegisterItems() => ItemTemplates.Register("SCP-170", Temp, "annexgen:glue170", "annexgen:icon:glue170", "", 1f / Units.BlitzToMeters).Snd(2);

    public override void Build()
    {
        _me = this; float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg"); Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg"), H);
        foreach (var (x, z, e) in new[] { (-2.2f, 2.0f, 2.4f), (2.2f, 2.0f, 2.3f), (-1.9f, 6.3f, 2.2f), (1.9f, 6.3f, 2.2f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.95f, 0.97f, 1f), e, 8.5f);
        for (int i = -1; i <= 1; i++) Model("lockers170", new Vector3(i * 1.42f, 0, Depth - 0.004f), 0); foreach (int s in new[] { -1, 1 }) Kit.Collider(new Vector3(s * 1.165f, 1f, Depth - 0.24f), new Vector3(1.88f, 2f, 0.48f)); Kit.Collider(new Vector3(0, 0.526f, Depth - 0.24f), new Vector3(0.45f, 1.053f, 0.48f)); Kit.Collider(new Vector3(0, 1.5f, Depth - 0.012f), new Vector3(0.45f, 1f, 0.024f));   // (the open locker is solid only up to its shelf: things lie on it)
        // the engine Test 19 left in the ceiling; nobody has found a way to take it down
        Model("engine170", new Vector3(0, H - 0.003f, 3.7f), 90); Model("chain170", new Vector3(-2.75f, H - 0.003f, 5.2f), 0); WallMount(Kit.Plate("TEST 04    BROKE AT 9 TONNES\nNOT AT THE GLUE", new Vector3(-hw + 0.014f, 1.95f, 5.2f), 90, 0.62f, AnnexPlates.Style.Steel), "170 chain");
        WallMount(Kit.Plate("MIND YOUR HEAD.\nIT IS NOT COMING DOWN.", new Vector3(hw - 0.014f, 2.05f, 3.7f), -90, 0.85f, AnnexPlates.Style.Caution), "170 engine");
        Model("desk", new Vector3(hw - 0.55f, 0, 1.75f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.75f), -88, 1f, true); Model("stand170", new Vector3(hw - 0.36f, 0.785f, 2.16f), 72); Turn(Doc("Document SCP-170", DocText, new Vector3(hw - 0.62f, 0.79f, 1.75f)), -84); Turn(Doc("Test Log 170", Tests, new Vector3(hw - 0.6f, 0.79f, 1.32f)), -97);
        WallMount(Model("xray170", new Vector3(hw - 0.004f, 1.62f, 1.75f), 90), "170 xray"); ClickBox(new Vector3(hw - 0.06f, 1.62f, 1.75f), new Vector3(0.06f, 0.28f, 0.24f), 2.3f, () => Say("Test 12. A finger, down to the first knuckle in the top of a desk. The bone is cracked where he pulled.", 6), null);
        Model("bench144", new Vector3(-hw + 0.45f, 0, 2.5f), -90, true); Model("sample170", new Vector3(-hw + 0.42f, 0.905f, 2.85f), -80); ClickBox(new Vector3(-hw + 0.42f, 0.96f, 2.85f), new Vector3(0.09f, 0.07f, 0.09f), 2f, () => Say("One gold cube. The label says there are two. You try to pick it up, and it's a good deal heavier than it looks.", 6));
        var it = Item("SCP-170", Temp, new Vector3(0, 1.09f, Depth - 0.31f)); it.Data.Yaw = RootYawDeg + 180;
    }

    // ---------------------------------------------------------------- the glue

    sealed class Seal { public DoorNode D = null!; public bool Was; public float Told = -9; public readonly List<Node3D> Beads = new(); public Func<Inventory?, bool>? Old; }
    sealed class Stuck { public Node3D N = null!; public string Num = ""; public char Kind; public Vector3 At; public Node.ProcessModeEnum Mode; public Node3D? Pool; }
    readonly List<Seal> _seals = new(); readonly List<Stuck> _stuck = new();
    /// <summary>An SCP that a module moves about itself: its room stands still while it's stuck.</summary>
    public static bool Holds(string number) => _me is { } m && GodotObject.IsInstanceValid(m.Root) && m.HasStuck(number);
    bool HasStuck(string number) { foreach (var s in _stuck) if (s.Kind == 's' && s.Num == number) return true; return false; }
    public static bool Sealed(DoorNode d) => _me is { } m && GodotObject.IsInstanceValid(m.Root) && m.HasSeal(d);
    bool HasSeal(DoorNode d) { foreach (var s in _seals) if (s.D == d) return true; return false; }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp) return false; if (Players.Focus is { KillTimer: < 0 }) return true;
        if (held.Data.State >= Drops) { Say("You squeeze it flat, from the end. Nothing. The tube is empty.", 4); return true; }
        var eye = Player.Camera.GlobalPosition; var look = -Player.Camera.GlobalBasis.Z;
        if (Whom(eye, look) is { } who) { if (Feet(who.n, who.num, who.kind)) Drop(held); return true; }
        using var hit = A.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(eye, eye + look * 2.4f, 1 | DoorNode.DoorLayer)); DoorNode? door = null; if (hit.Count > 0) for (Node? n = hit["collider"].As<Node>(); n != null && door == null; n = n.GetParent()) door = n as DoorNode;
        if (door == null) { Say("Better not waste it on that. It wants a shut door, or somebody's feet.", 4); return true; }
        if (_seals.Exists(s => s.D == door)) Say("It's sealed already. You could hang an engine off it.", 4);
        else if (door.Gone || door.Data.Kind == 3 || door.IsElevatorDoor > 0 || door.LinkedDoor != null) Say("Not this one. The works behind it would only tear themselves to pieces.", 4);
        else if (door.Open || door.OpenState > 0.5f) Say("It has to be shut first.", 3);
        else { Glue(door, door.Locked); Drop(held); Sound(AnnexMesh.AssetPath("glue170.wav"), L(door.GlobalPosition + Vector3.Up), 5); Say("You draw a line down the crack of the door. A third of a second later there is no crack.", 5); }
        return true;
    }
    void Drop(ItemNode it) { it.Data.State++; int n = Drops - (int)it.Data.State; if (n <= 1) Messages.Show(Messages.Text + (n == 1 ? " One drop left." : " That was the last of it."), Messages.Timer); }

    (Node3D n, string num, char kind)? Whom(Vector3 eye, Vector3 look)
    {
        (Node3D, string, char)? best = null; float bd = 2.6f; void See(Node3D n, string num, char kind, float tall) { if (!GodotObject.IsInstanceValid(n) || !n.IsInsideTree() || !n.IsVisibleInTree()) return; var at = n.GlobalPosition; for (int i = 0; i < 3; i++) { var d = at + Vector3.Up * (tall * (i / 2f) - 0.5f) - eye; float l = d.Length(); if (l < bd && look.Dot(d / l) > 0.94f) { bd = l; best = (n, num, kind); } } }
        foreach (var h in NpcHuman.All) if (!h.IsDead && !h.Vanished) See(h, ScpAttack.NumberOf(h) ?? "", 'n', 1.7f); foreach (var m in AnnexVoid.Monsters(A)) if (!AnnexVoid.Holds(m)) See(m, Of(m), 'c', 1.6f); foreach (var b in IMeleeable.All) if (b.Alive && b.Body is { } n && n is not NpcHuman) See(n, b.ScpNumber, 's', 1.2f); return best;
    }
    static string Of(Node3D m) => m switch { Npc173 => "173", Npc106 => "106", Npc096 => "096", Npc049 => "049", Npc939 => "939", Npc966 => "966", Npc860 => "860", _ => "049-2" };

    /// <summary>A drop at somebody's feet. False: it didn't take (no drop spent).</summary>
    bool Feet(Node3D n, string num, char kind, bool again = false, Vector3? at = null)
    {
        if (_stuck.Exists(s => s.N == n)) { Say("Already stuck fast.", 3); return false; }
        if (num is "106" or "165" or "017" or "151") { Say(num == "106" ? "The drop goes in at the shoe and out at the sole. He looks down at it, and then at you." : "There's nothing there for it to hold.", 5); return false; }
        var s = new Stuck { N = n, Num = num, Kind = kind, At = at ?? n.GlobalPosition, Mode = n.ProcessMode }; _stuck.Add(s);
        if (kind != 'n') n.ProcessMode = Node.ProcessModeEnum.Disabled; s.Pool = Sent(AnnexModels.Make("pool170")!); A.AddChild(s.Pool); s.Pool.GlobalPosition = new Vector3(s.At.X, AnnexWorld.Floor(A, s.At + Vector3.Up * 0.3f) + 0.002f, s.At.Z); if (again) return true;
        Sfx.Play3D(n, AnnexMesh.AssetPath("glue170.wav"), 6); if (n is NpcHuman h) { if (num == "" && h.Role == HumanRole.Guard) NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec(); Say(num != "" ? $"One drop, on the floor. SCP-{num} doesn't take the next step." : $"One drop, at the edge of a shoe. {Up(h.Described)} looks down, and pulls. The shoe doesn't come off either.", 5); }
        else Say("One drop, and it stops where it is. It isn't going anywhere again.", 6); if (Log) GD.Print($"[170] stuck {num} {n.Name}"); return true;
    }
    static string Up(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s[1..] : s;
    /// <summary>Dead, or gone from the world: nothing left to hold.</summary>
    void Loose(Stuck s)
    {
        _stuck.Remove(s); if (s.Pool != null && GodotObject.IsInstanceValid(s.Pool)) { AnnexRoomSync.Spawned.Remove(s.Pool); s.Pool.QueueFree(); } if (!GodotObject.IsInstanceValid(s.N)) return; if (s.Kind != 'n') s.N.ProcessMode = s.Mode; if (s.N is NpcHuman h) h.SpeedScale = 1;
    }

    void Glue(DoorNode d, bool was, bool quiet = false)
    {
        var s = new Seal { D = d, Was = was, Old = d.UseHook }; _seals.Add(s); d.SnapClosed(); d.Locked = d.Data.Locked = true; d.Glued = true;
        d.UseHook = inv => { if (inv == null) return true; Try(s); return true; };
        int k = 0; foreach (int f in new[] { -1, 1 }) { var (xs, z) = d.Cracks(f); foreach (float x in xs) { var b = AnnexModels.Make($"seal170_{k++ % 4}")!; Sent(b); d.AddChild(b); /* (the frame stands 0.7 to each side, over the leaf's own edges) */ b.Position = new Vector3(Math.Sign(x) * Mathf.Min(Mathf.Abs(x), 0.69f), 0.01f, f * (z + 0.0012f)); b.Rotation = new Vector3(0, f > 0 ? Mathf.Pi : 0, 0); s.Beads.Add(b); } if (Log && !quiet) GD.Print($"[170] side {f}: cracks {string.Join(" ", xs)} z {z:0.000}"); }
        if (Log && !quiet) GD.Print($"[170] sealed door {A.Facility.Doors.IndexOf(d)} at {d.GlobalPosition:0.0}");
    }
    void Try(Seal s)
    {
        if (_t - s.Told < 1.2f) return; bool first = _t - s.Told > 30; s.Told = _t; Sfx.Play3D(s.D, AnnexMesh.AssetPath("shove170.wav"), 9); Say(first ? "The motor strains, and stops. The door and its frame are one piece now. It won't open again, not for anybody." : "It's glued. It isn't a door any more.", 4);
    }
    void Unseal(Seal s) { _seals.Remove(s); foreach (var b in s.Beads) if (GodotObject.IsInstanceValid(b)) { AnnexRoomSync.Spawned.Remove(b); b.QueueFree(); } if (!GodotObject.IsInstanceValid(s.D)) return; s.D.Glued = false; s.D.UseHook = s.Old; s.D.Locked = s.D.Data.Locked = s.Was; }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt;
        for (int i = _seals.Count - 1; i >= 0; i--) { var s = _seals[i]; if (!GodotObject.IsInstanceValid(s.D) || s.D.Gone) { Unseal(s); continue; } if (s.D.Open) s.D.Open = false; if (!s.D.Locked) s.D.Locked = true; }   // whatever wants it open: it stays as it is
        for (int i = _stuck.Count - 1; i >= 0; i--)
        {
            var s = _stuck[i]; if (!GodotObject.IsInstanceValid(s.N) || s.N is NpcHuman { IsDead: true } or NpcHuman { Vanished: true }) { Loose(s); continue; }
            if (s.N is NpcHuman h) { h.SpeedScale = 0; var p = h.GlobalPosition; if (new Vector2(p.X - s.At.X, p.Z - s.At.Z).Length() > 0.03f) h.GlobalPosition = new Vector3(s.At.X, p.Y, s.At.Z); } else if (s.N.GlobalPosition.DistanceTo(s.At) > 0.02f) s.N.GlobalPosition = s.At;
        }
    }

    // ---------------------------------------------------------------- over a reload

    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key("170") + ".doors"] = Live.List(_seals.Where(s => A.Facility.Doors.Contains(s.D)), s => Live.Of(A.Facility.Doors.IndexOf(s.D), s.Was)); into[Live.Key("170") + ".feet"] = Live.List(_stuck, s => Live.Of(s.Num, s.Kind.ToString(), s.At, -1));
    }
    List<(string num, char kind, Vector3 at, float t)>? _again;
    public override void LoadLive(Dictionary<string, string> from)
    {
        foreach (var g in Live.Each(from, "170", ".doors")) if (g.I(0) is var i && i >= 0 && i < A.Facility.Doors.Count) Glue(A.Facility.Doors[i], g.B(1), true);
        _again = Live.Each(from, "170", ".feet").Select(g => (g.S(0), g.S(1)[0], g.V(2), g.F(3))).ToList(); _againT = 0.3f;
    }
    float _againT;
    /// <summary>The ones that were stuck, found by where they stood once everybody is back in place.</summary>
    void Again() { foreach (var (num, kind, at, t) in _again!) { var of = kind == 'n' ? NpcHuman.All.Where(h => !h.IsDead && (ScpAttack.NumberOf(h) ?? "") == num) : kind == 'c' ? AnnexVoid.Monsters(A).Where(m => Of(m) == num) : IMeleeable.All.Where(b => b.Alive && b.ScpNumber == num && b.Body != null).Select(b => b.Body); if (of.Where(GodotObject.IsInstanceValid).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault() is { } n && n.GlobalPosition.DistanceTo(at) < 3) Feet(n, num, kind, true, at); } _again = null; }
    public override void PlayerTick(float ft) { if (_again != null && (_againT -= ft / 70f) < 0) Again(); }

    public override string Describe() => $"seals {_seals.Count} [{string.Join(",", _seals.Select(s => $"#{A.Facility.Doors.IndexOf(s.D)} open {s.D.Open} locked {s.D.Locked} glued {s.D.Glued}"))}] stuck [{string.Join(", ", _stuck.Select(s => $"{(s.Num == "" ? s.N.Name : s.Num)} moved {(GodotObject.IsInstanceValid(s.N) ? s.N.GlobalPosition.DistanceTo(s.At) : -1):0.00}"))}] tube {Inv.Slots.FirstOrDefault(x => x?.Data.TempName == Temp)?.Data.State.ToString("0") ?? "-"}";
    int _tst; NpcHuman? _tn; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 170 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180, float pitch = 0) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = pitch; }
        ItemNode Tube() { var it = Inv.Slots.FirstOrDefault(x => x?.Data.TempName == Temp); if (it == null) { it = Item("SCP-170", Temp, PlayerLocal); Inv.PickItem(it); } Inv.SelectedItem = it; return it; }
        switch (arg)
        {
            case "door": if (_tst == 1) { Go(new Vector3(0, 0, 1.3f), 0); if (Entrance != null) { Entrance.Open = false; Entrance.SnapClosed(); } } if (_tst == 3) { Player.PitchDeg = 0; HeldClick(Tube()); P(Messages.Text + " | " + Describe()); } if (_tst == 5 && Entrance != null) { Entrance.Open = true; Entrance.SnapOpen(); } if (_tst == 6) P("opened by something: " + Describe()); if (_tst is >= 8 and < 14 && _seals.Count > 0) { _seals[0].D.UseHook!(Inv); P(Messages.Text); } if (_tst == 16) P(Describe() + $" open {Entrance?.Open} locked {Entrance?.Locked}"); break;
            case "real": case "npc": if (_tst == 1) { Go(new Vector3(0, 0, 2.4f)); if (arg == "real") { _tn = NpcHuman.All.First(h => !h.IsDead && !A.Humans.Contains(h) && h.Role == HumanRole.ClassD); _tn.GlobalPosition = W(new Vector3(0, 0.7f, 4.2f)); P("one of the map's own: " + _tn.Name); break; } _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 4.2f), 180, "D-1700"); _tn.MakeAutonomous(HumanRole.ClassD, _tn.GlobalPosition, 0); } if (_tst == 2) { if (arg == "real") _tn!.GlobalPosition = W(new Vector3(0, 0.7f, 4.2f)); var to = _tn!.GlobalPosition - Player.Camera.GlobalPosition; Player.Teleport(W(new Vector3(0, 0, 2.4f)), Mathf.Atan2(-to.X, -to.Z)); Player.PitchDeg = -25; HeldClick(Tube()); P(Messages.Text); } if (_tst == 4) _tn!.Fear = 100; if (_tst % 4 == 0) P(Describe() + $" npc {L(_tn!.GlobalPosition):0.0} cam {L(Player.Camera.GlobalPosition):0.0} {_tn.BrainState}"); break;
            case "scp": if (_tst == 1) { Go(new Vector3(0, 0, 2.4f)); P("brought " + Of(AnnexVoid.TestMonster(A, Player, W(new Vector3(0, 0.9f, 4.2f))))); } if (_tst == 2) { foreach (var m in AnnexVoid.Monsters(A)) if (InsideLocal(L(m.GlobalPosition))) { P($"{Of(m)} took {Feet(m, Of(m), 'c')}: {Messages.Text}"); break; } } if (_tst % 5 == 0) P(Describe()); break;
            default: if (_tst == 1) { Go(new Vector3(0, 0, 3)); Tube(); } break;
        }
    }

    const string DocText = "Item #: SCP-170\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-170 is harmless on its own and may be kept in any locked storage locker. There is very little of it left, and a great deal of harm could be done with it. **Nobody takes it out without written approval.**\n\nDescription: SCP-170 is a yellow tube of glue, 13 cm long. The only writing on it is the word SUPERGLUE.\n\nWhen it is put on something solid, and that thing touches another, both lose their hold on themselves round the place where they meet, and one can be pushed into the other. This lasts a third of a second. After that they are one piece.\n\nThe join does not break. The things on either side of it do.\n\nIt was found when a laboratory technician tried to put a drop on a glass slide, and the pipette went through the slide.\n\n— original article: far2 (CC BY-SA 3.0)";
    const string Tests = "TESTS WITH SCP-170 (extracts)\n\n04   A steel chain, its last link glued into the ceiling. Weights hung from it. Nine tonnes. It broke at the ninth link from the bottom.\n07   Two gold cubes, one pushed all the way through the other. One gold cube. Twice the weight. (Request to try this with uranium: DENIED.)\n12   D-class, right index finger, one desk. See X-ray. No pain, he said. A lot of shouting.\n19   One jet engine, four mountings, 3.2 cm into the ceiling. Forty minutes at full power. The concrete cracked. The join didn't.\n\nNotes for whoever uses it next:\n- **A door** glued shut stays shut, whoever has the card. For good. We cut round one, once, and carried it out with the wall still on it. Look which side of it you are on.\n- **Feet**: the same. Shoes don't come off; it goes through to the sock.\n- By my count there are FIVE DROPS left.";
}
