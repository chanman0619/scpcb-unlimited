using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-093 "Red Sea Object" (rewritten by NekoChris). Euclid; the test materials are Level 4: Heavy Containment, Level 4.
/// A test chamber with a brass-framed mirror on a pedestal, the disc resting by it, a cable winch and harness, a camera bay;
/// the observation room holds the T-2 test reports.
/// The disc (an item): dropped, it rolls fast to the nearest mirror, smashing through closed doors on the way. Its colour comes
/// from the run's "regrets" (people who died near the player) in five bands. Pressed to a mirror, it opens that colour's world:
/// BLUE dying landscape, hole, tunnel, concrete rooms with a cot and "Cereal" (stamina rations); GREEN farmhouse and a 1950s
/// bunker with skeletons (a map); VIOLET empty city, tower floor 74, a doctor's office with "Lord's Tears" (a full heal);
/// YELLOW cubicle offices down to floor -115, a safe with a notebook and a revolver with 24 rounds; RED a round room of disc
/// copies and old computers - back with about two minutes of the facility's time gone, brute strength for the rest of the run
/// (shove locked doors open, shrug off part of every wound), bleeding green-brown, and every guard shoots on sight.
/// Hazards: slow torso-giants with elastic arms, silent watching crowds. Out through the arrival mirror. Approved 2026-12-17.
/// </summary>
public sealed partial class Scp093 : AnnexModule
{
    public override string Number => "093";
    public override string Title => "Red Sea Object";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 14f;
    public override float Depth => 16f;
    public override int EntranceKey => 4;   // the test materials are Level 4
    public override Aabb? Realm => new Aabb(new Vector3(-74f, -62f, -2f), new Vector3(148f, 14f, 28f));

    const float H = 4f, ObsZ = 5f, Y0 = -60f;
    static readonly Vector3 MirrorAt = new(0, 0, 11.5f);   // the pedestal; the glass faces -z
    static readonly Vector3 CaseAt = new(3.2f, 0.92f, 14.6f);   // the display case on the lab table (y: the table top)
    static readonly string[] Bands = { "blue", "green", "violet", "yellow", "red" };
    static readonly Color[] BandColor = { new(0.2f, 0.35f, 0.9f), new(0.2f, 0.75f, 0.3f), new(0.6f, 0.25f, 0.85f), new(0.95f, 0.85f, 0.2f), new(0.9f, 0.12f, 0.1f) };
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>People who died within 12 m of the player this run.</summary>
    public static int Regrets;
    /// <summary>1 once back from the red world: brute strength, green-brown blood, shot on sight.</summary>
    public static int RedMark;
    public override string[] Afflictions => new[] { nameof(Regrets), nameof(RedMark) };

    static int Band => Regrets switch { <= 0 => 0, <= 2 => 1, <= 4 => 2, <= 7 => 3, _ => 4 };
    static float WorldX(int i) => -60 + i * 30;

    int _world = -1;               // the world the player is in (-1 = none)
    Vector3 _returnTo;             // where to come back out (global)
    float _returnYaw;
    ItemNode? _rolling;
    List<Vector3> _route = new();
    readonly List<(Node3D n, Vector3 home, float stun, int world)> _giants = new();
    readonly List<(Node3D n, int world)> _watchers = new();
    bool _safeOpen, _redTaken;
    float _lastInjuries, _shoveT, _cerealT;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(CaseAt.X - 0.25f, 0, CaseAt.Z - 0.95f), CaseAt + new Vector3(0, 0.06f, 0));
    public override float? PhotoFov => 26f;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        _world = -1; _rolling = null; _route.Clear(); _giants.Clear(); _watchers.Clear(); _safeOpen = false; _redTaken = false; _greenDown = false;
        Kit.Light(new Vector3(0, H - 0.2f, 2.5f), new Color(1, 0.97f, 0.9f), 0.9f, 8);
        Kit.Light(new Vector3(0, H - 0.2f, 11), new Color(1, 0.95f, 0.85f), 1.0f, 9);

        // ---- the observation room (front), a window onto the chamber
        Partition(new Vector3(-hw, 0, ObsZ), new Vector3(hw, 0, ObsZ), H, wall,
            new AnnexKit.Hole(2.0f, 4.0f, 1.0f, 2.3f, Glass: true), new AnnexKit.Hole(10.5f, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-hw + 10.5f + Annex.DoorHoleW / 2, 0, ObsZ), 0, 3, open: false);
        Model("desk", new Vector3(-3, 0, ObsZ - 0.7f), 0, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-3, 0, ObsZ - 1.4f), 180);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-3.4f, 0.78f, ObsZ - 0.55f), 180, 1f, false);
        Doc("Document SCP-093", DocText, new Vector3(-2.5f, 0.79f, ObsZ - 0.6f));
        Doc("Test Log T-2 (Blue, Green)", TestLog1, new Vector3(-2.7f, 0.79f, ObsZ - 0.8f));
        Doc("Test Log T-2 (Violet, Yellow, Red)", TestLog2, new Vector3(-2.36f, 0.79f, ObsZ - 0.85f));
        WallMount(Kit.Plate("SCP-093 TEST CHAMBER\nTHE OBJECT IS TO BE KEPT\nAWAY FROM ALL MIRRORS", new Vector3(1.5f, 2.2f, ObsZ - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Caution), "093 sign");

        // ---- the chamber: pedestal + brass mirror, the winch and harness, the camera bay
        Model("mirror093", MirrorAt, 180);
        Model("winch093", new Vector3(hw - 0.08f, 0, 10), 270);
        Model("camera093", new Vector3(-hw + 0.4f, 2.8f, 14.8f), 135);
        // the disc's locked display case on a steel lab table beside the mirror (the procedures: kept in a locked case)
        Model("table093", CaseAt with { Y = 0 }, 0, true);
        Model("case093", CaseAt, 0);
        CaseCollider();
        if (Annex.PhotoMode) Model("disc093", CaseAt + new Vector3(0, 0.055f, 0), 0);
        else Item("SCP-093", "disc093", CaseAt + new Vector3(0, 0.08f, 0));
        WallMount(Kit.Plate("SCP-093\nKEEP CASE LOCKED\nAWAY FROM REFLECTIVE SURFACES", new Vector3(CaseAt.X, 1.75f, Depth - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution), "093 case");
        // hazard tape square round the mirror, the winch cable run along the floor to it, the harness bench
        var tape = AnnexMesh.Solid(new Color(0.95f, 0.78f, 0.1f), 0.8f);
        foreach (var (c, sz) in new[] { (MirrorAt + new Vector3(0, 0.004f, -1.4f), new Vector3(3.0f, 0.004f, 0.1f)), (MirrorAt + new Vector3(0, 0.004f, 1.4f), new Vector3(3.0f, 0.004f, 0.1f)),
                                        (MirrorAt + new Vector3(-1.45f, 0.004f, 0), new Vector3(0.1f, 0.004f, 2.7f)), (MirrorAt + new Vector3(1.45f, 0.004f, 0), new Vector3(0.1f, 0.004f, 2.7f)) })
            Kit.Box(c, sz, tape, 1, false);
        var cable = AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.7f);
        AnnexMesh.Cyl(Root, new Vector3((hw - 0.4f + 0.6f) / 2, 0.02f, 10.2f), 0.018f, hw - 1.0f, cable, new Vector3(0, 0, 90), 8);
        Model("bench093", new Vector3(hw - 0.5f, 0, 13.2f), 270);
        // the instrument rack (light meters, spectrometer, the recorder) and a tripod camera aimed at the glass
        Model("rack093", new Vector3(-hw + 0.004f, 0, 10.0f), 90);
        Model("tripod093", MirrorAt + new Vector3(-2.4f, 0, -1.6f), AimAt(MirrorAt + new Vector3(-2.4f, 0, -1.6f), MirrorAt));   // lens on the glass
        foreach (var x in new[] { -4f, 4f }) Model("cage093", new Vector3(x, H - 0.02f, 12.5f), 0);
        // the observation room's live feed of the chamber, and its filing
        CamFeed(new Vector3(hw - 0.5f, H + CamFlush, 7.0f), 125, 25, 0, new Vector3(-3.0f, 1.25f, ObsZ - WallT / 2 - 0.03f), 180);
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.3f, 0, 2.0f), 270);
        Model("lamp093", new Vector3(2.8f, 2.6f, ObsZ - WallT / 2 - 0.004f), 180);
        Dress(hw);
        Click(MirrorAt + new Vector3(0, 1.3f, -0.1f), 1.6f, () =>
        {
            if (Inv.SelectedItem?.Data.TempName == "disc093") Enter(Inv.SelectedItem, MirrorAt + new Vector3(0, 0, -1));
            else Say("A tall mirror in a heavy brass frame. Your reflection looks tired.", 3);
        });

        if (Annex.PhotoMode) return;
        AnnexItems.Doc("Notebook (Yellow)", Notebook);
        BuildWorlds();
        NpcHuman.OnDied -= OnDied;
        NpcHuman.OnDied += OnDied;
        Inventory.Dropped += OnDropped;
        _lastInjuries = Player.Injuries;
    }

    static float AimAt(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z)));

    /// <summary>The rest of the chamber (user 2026-12-17: "model scp-093's room more"): the overhead tether rail to the test
    /// spot, stage lights on the glass, the first-aid post for returnees, pipe runs, a drain, the walkway from the door, supply
    /// crates; in the observation room the test schedule board and a mug.</summary>
    void Dress(float hw)
    {
        Model("rail093", new Vector3(0, 0, MirrorAt.Z - 1.0f), 0);   // the trolley's harness hangs over the spot you step through from
        foreach (var at in new[] { new Vector3(2.6f, 0, 8.4f), new Vector3(-3.0f, 0, 8.2f) })
        {
            Model("spot093", at, AimAt(at, MirrorAt), true);
            var sp = new SpotLight3D { LightColor = new Color(1f, 0.93f, 0.8f), LightEnergy = 9f, SpotRange = 9f, SpotAngle = 20f, SpotAttenuation = 0.6f };
            Root.AddChild(sp);
            sp.Position = at + new Vector3(0, 1.78f, 0);
            sp.LookAt(W(MirrorAt + new Vector3(0, 1.2f, 0)), Vector3.Up);
        }
        Kit.Light(new Vector3(0, H - 0.2f, 7.4f), new Color(1, 0.97f, 0.9f), 0.8f, 8);
        Kit.Light(new Vector3(-hw + 1.4f, H - 0.2f, 8.0f), new Color(1, 0.97f, 0.9f), 0.7f, 6);   // the first-aid post and the rack
        Kit.Light(new Vector3(hw - 1.4f, H - 0.2f, 7.0f), new Color(1, 0.97f, 0.9f), 0.7f, 6);    // the crates and the winch
        Kit.Light(new Vector3(0, H - 0.2f, Depth - 1.4f), new Color(1, 0.95f, 0.85f), 0.7f, 7);   // the back wall and the case
        // first aid for whoever comes back out of the glass
        Model("medkit093", new Vector3(-hw + 0.004f, 1.5f, 7.4f), 90);
        Model("stretcher093", new Vector3(-hw + 0.45f, 0, 7.6f), 0, true);
        WallMount(Kit.Plate("RETURNING SUBJECTS:\nMEDICAL CHECK BEFORE\nLEAVING THE CHAMBER", new Vector3(-hw + 0.004f, 2.05f, 7.4f), 90, 0.5f, AnnexPlates.Style.White), "093 medical");
        // pipe runs along the back and left walls, on brackets
        var pipeMats = new[] { AnnexMesh.Solid(new Color(0.45f, 0.47f, 0.5f), 0.55f, 0.4f), AnnexMesh.Solid(new Color(0.7f, 0.12f, 0.08f), 0.6f, 0.2f), AnnexMesh.Solid(new Color(0.8f, 0.65f, 0.1f), 0.6f, 0.2f) };
        float zb = Depth - 0.12f, xl = -hw + 0.12f, z0 = ObsZ + WallT / 2;
        for (int k = 0; k < 3; k++)
        {
            float y = 3.3f + k * 0.16f;
            AnnexMesh.Cyl(Root, new Vector3(0, y, zb - k * 0.004f), 0.05f - k * 0.008f, Width - 0.01f, pipeMats[k], new Vector3(0, 0, 90), 14);
            AnnexMesh.Cyl(Root, new Vector3(xl + k * 0.004f, y, (z0 + zb) / 2), 0.05f - k * 0.008f, zb - z0, pipeMats[k], new Vector3(90, 0, 0), 14);
        }
        var bracket = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.21f), 0.6f, 0.3f);
        for (float x = -hw + 1.5f; x < hw; x += 2.5f) Kit.Box(new Vector3(x, 3.45f, Depth - 0.075f), new Vector3(0.04f, 0.5f, 0.15f), bracket, 1, false);
        for (float z = z0 + 1.9f; z < zb; z += 2.5f) Kit.Box(new Vector3(-hw + 0.075f, 3.45f, z), new Vector3(0.15f, 0.5f, 0.04f), bracket, 1, false);
        // the floor: a drain, and the painted walkway from the door to the tape
        Model("drain093", new Vector3(-1.2f, 0, 7.6f), 0);
        var paint = AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.8f), 0.85f);
        float dx = -hw + 10.5f + Annex.DoorHoleW / 2;
        for (float z = ObsZ + 0.6f; z < MirrorAt.Z - 1.9f; z += 0.6f) Kit.Box(new Vector3(dx, 0.002f, z), new Vector3(0.08f, 0.004f, 0.35f), paint, 1, false);
        for (float x = dx - 0.4f; x > 1.7f; x -= 0.6f) Kit.Box(new Vector3(x, 0.002f, MirrorAt.Z - 1.9f), new Vector3(0.35f, 0.004f, 0.08f), paint, 1, false);
        // supply crates in the corner by the door (harness spares, light meters, film)
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(hw - 0.9f, 0, ObsZ + 1.1f), 8, 1.5f, true);
        Kit.Prop("GFX\\map\\Props\\crate2.x", new Vector3(hw - 0.85f, 0, ObsZ + 2.5f), -5, 1.5f, true);
        // the observation room: the test schedule, a mug by the monitor
        WallMount(Kit.Plate("TEST SCHEDULE - SCP-093\nT-2 BLUE ........ COMPLETE\nT-2 GREEN ....... COMPLETE\nT-2 VIOLET ...... COMPLETE\nT-2 YELLOW ...... COMPLETE\nT-2 RED ......... O5 ONLY\nNO TESTS WITHOUT A TETHER", new Vector3(-hw + 0.004f, 1.6f, 3.4f), 90, 1.0f, AnnexPlates.Style.White), "093 schedule");
        Kit.Prop("GFX\\map\\Props\\mug.x", new Vector3(-2.3f, 0.78f, ObsZ - 0.45f), 30, 1f, false);
        DressChamber(hw);
    }

    void OnDied(NpcHuman h)
    {
        if (!GodotObject.IsInstanceValid(h) || h.GlobalPosition.DistanceTo(Player.GlobalPosition) > 12) return;
        Regrets++;
        if (Log) GD.Print($"[093] regret {Regrets} ({h.Name}); band {Bands[Band]}");
    }

    public override string Describe() => $"regrets {Regrets} band {Bands[Band]} world {(_world < 0 ? "-" : Bands[_world])} red {RedMark} rolling {_rolling != null}";

    // ---------------------------------------------------------------- the disc

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "disc093") return UseConsumable(item);
        var m = NearestMirror(Player.GlobalPosition, 2.2f);
        if (m == null)
        {
            Say($"A thin disc of something like glass, faintly {Bands[Band]}. It hums against your palm, wanting to move. Hold it to a mirror.", 4);
            return true;
        }
        Enter(item, L(m.Value));
        return true;
    }

    /// <summary>Mirrors it can reach: the chamber's, and the facility's washrooms.</summary>
    IEnumerable<Vector3> Mirrors()
    {
        yield return W(MirrorAt + new Vector3(0, 0, -0.6f));
        if (!A.InGrid) yield break;
        const float K = Units.BlitzToMeters;
        foreach (var r in Facility.Layout.Rooms)
            if (r.Template.Name.Contains("toilet") && Facility.RoomNodes.TryGetValue(r, out var n)) yield return n.GlobalPosition;
        _ = K;
    }

    Vector3? NearestMirror(Vector3 from, float within)
    {
        Vector3? best = null; float bd = within;
        foreach (var m in Mirrors()) { float d = m.DistanceTo(from); if (d < bd) { bd = d; best = m; } }
        return best;
    }

    void OnDropped(ItemNode it)
    {
        if (!GodotObject.IsInstanceValid(it) || it.Data.TempName != "disc093") return;
        var target = NearestMirror(it.GlobalPosition, 70);
        if (target == null) return;
        _rolling = it;
        _route = AnnexWorld.Route(A, it.GlobalPosition, target.Value, _ => true);
        Sfx.Play3D(it, "SFX\\Interact\\PickItem2.ogg", 8, 0.6f);
        Say("The disc lands on its edge - and rolls away, fast, as if something were calling it.", 3);
        if (Log) GD.Print($"[093] disc rolling to {target.Value} ({_route.Count} legs)");
    }

    void Roll(float dt)
    {
        if (_rolling == null) return;
        if (!GodotObject.IsInstanceValid(_rolling) || _rolling.Data.Picked || _route.Count == 0) { _rolling = null; return; }
        var at = _rolling.GlobalPosition;
        var goal = _route[0] with { Y = at.Y };
        var to = goal - at;
        float step = dt * 5f;
        if (to.Length() <= step) { _rolling.GlobalPosition = goal; _route.RemoveAt(0); if (_route.Count == 0) { Say("Somewhere ahead, glass rings like a struck bell.", 3); _rolling = null; } }
        else _rolling.GlobalPosition = at + to.Normalized() * step;
        _rolling?.RotateObjectLocal(Vector3.Right, dt * 20);
        // closed doors in its way burst open
        foreach (var d in Facility.Doors)
        {
            if (!GodotObject.IsInstanceValid(d) || d.Open || d.GlobalPosition.DistanceTo(at) > 1.1f) continue;
            d.Locked = false; d.Open = true;
            Sfx.Play3D(d, "SFX\\Door\\DoorOpenFast.ogg", 14);
            SayNear(d.GlobalPosition, "The disc hits the door - and the door slams open as if rammed.", 3, 12);
        }
    }

    // ---------------------------------------------------------------- the worlds

    void Enter(ItemNode disc, Vector3 localStand)
    {
        int b = Band;
        _returnTo = Player.GlobalPosition; _returnYaw = Player.YawDeg;
        _world = b;
        Sfx.Play2D(A, "SFX\\SCP\\012\\Converging.ogg", 0.5f);
        Say($"You press the disc to the glass. It's warm. The mirror goes {Bands[b]} - then your hand goes through it, and the rest of you follows.", 5);
        Player.Teleport(W(new Vector3(WorldX(b), Y0, 2.2f)), Root.GlobalRotation.Y + Mathf.Pi);
        if (Log) GD.Print($"[093] entered the {Bands[b]} world");
    }

    void Leave(string msg)
    {
        Player.Teleport(_returnTo, Mathf.DegToRad(_returnYaw));
        _world = -1;
        Say(msg, 5);
    }

    bool InWorld(int i)
    {
        var p = PlayerLocal;
        return p.Y < Y0 + 8 && p.Y > Y0 - 2 && Mathf.Abs(p.X - WorldX(i)) < 13;
    }

    void BuildWorlds()
    {
        var black = AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.03f), 1f);
        for (int i = 0; i < 5; i++)
        {
            float cx = WorldX(i);
            int k = i;
            // the arrival mirror, and the way out
            Model("mirror093", new Vector3(cx, Y0, 0.9f), 0);
            Click(new Vector3(cx, Y0 + 1.3f, 1.0f), 1.6f, () => Leave("You step back through the glass. The chamber, the hum of the lights. The disc is cold in your hand."));
            Kit.Light(new Vector3(cx, Y0 + 2.6f, 1.5f), BandColor[i].Lerp(Colors.White, 0.5f), 0.8f, 6);
            Kit.Box(new Vector3(cx, Y0 + 9.6f, 12), new Vector3(28, 0.2f, 28), black, 4, false);   // a lid of nothing over every world
        }
        BuildBlue(WorldX(0)); BuildGreen(WorldX(1)); BuildViolet(WorldX(2)); BuildYellow(WorldX(3)); BuildRed(WorldX(4));
        DetailBlue(WorldX(0)); DetailGreen(WorldX(1)); DetailViolet(WorldX(2)); DetailYellow(WorldX(3)); DetailRed(WorldX(4));
    }

    void Tree(Vector3 at)
    {
        var bark = AnnexMesh.Solid(new Color(0.18f, 0.15f, 0.13f), 0.95f);
        var t = new Node3D { Position = at }; Root.AddChild(t);
        AnnexMesh.Cyl(t, new Vector3(0, 2, 0), 0.15f, 4, bark, null, 8, 0.06f);
        AnnexMesh.Cyl(t, new Vector3(0.4f, 3, 0), 0.04f, 1.2f, bark, new Vector3(0, 0, -50), 6);
        AnnexMesh.Cyl(t, new Vector3(-0.3f, 2.5f, 0.1f), 0.04f, 1f, bark, new Vector3(20, 0, 45), 6);
    }

    void BuildBlue(float cx)
    {
        // a dying grey landscape under a dark sky, a hole in the ground, a tunnel, concrete rooms
        var ground = AnnexKit.Mat("gravel.jpg");
        Kit.Room(cx - 12, 0, cx + 12, 13, Y0, 9, ground, AnnexKit.Mat("rock.jpg"), AnnexMesh.Solid(new Color(0.08f, 0.1f, 0.16f), 1f), new AnnexKit.Openings().Door(2, cx, 2.0f, 2.4f));
        foreach (var (x, z) in new[] { (-8f, 4f), (-5f, 9f), (6f, 3.5f), (9f, 8f), (2.5f, 10.5f) }) Tree(new Vector3(cx + x, Y0, z));
        Kit.Light(new Vector3(cx, Y0 + 7, 7), new Color(0.5f, 0.6f, 0.9f), 0.5f, 18, false, false);
        Model("hole093", new Vector3(cx, Y0 + 0.005f, 11.4f));
        Kit.Room(cx - 0.98f, 13, cx + 0.98f, 17, Y0, 2.38f, AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("rock.jpg"), AnnexKit.Mat("rock.jpg"), null, skipSides: 1 | 4);   // open ends: the full-width door reveals sat flush with the side walls
        Kit.Room(cx - 6, 17, cx + 6, 24, Y0, 3, AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("ceiling.jpg"), new AnnexKit.Openings().Door(0, cx, 2.0f, 2.4f));
        Kit.Light(new Vector3(cx, Y0 + 2.8f, 20.5f), new Color(0.85f, 0.9f, 1f), 0.7f, 8);
        Model("bed", new Vector3(cx - 4, Y0, 22.5f), 90, true);   // collides: resting on it sank you through the mattress (user 2026-12-18)
        Model("cereal093", new Vector3(cx + 3.5f, Y0, 23.4f));
        if (!Annex.PhotoMode) { Item("Cereal", "cereal093", new Vector3(cx + 3.2f, Y0 + 0.2f, 22.8f)); Item("Cereal", "cereal093", new Vector3(cx + 3.8f, Y0 + 0.2f, 22.7f)); }
        Giant(new Vector3(cx + 7, Y0, 7), 0);
    }

    void BuildGreen(float cx)
    {
        // a field, a farmhouse, and under it the bunker
        Kit.Room(cx - 12, 0, cx + 12, 24, Y0, 9, AnnexKit.Mat("forestfloor.jpg"), AnnexKit.Mat("tree1.jpg"), AnnexMesh.Solid(new Color(0.55f, 0.7f, 0.55f), 1f));
        Kit.Light(new Vector3(cx, Y0 + 8, 10), new Color(0.85f, 1f, 0.8f), 0.8f, 24, false, false);
        Kit.Room(cx - 5, 8, cx + 5, 15, Y0 + 0.01f, 3, AnnexKit.Mat("wood.jpg"), AnnexKit.Mat("wood.jpg"), AnnexKit.Mat("wood.jpg"), new AnnexKit.Openings().Door(0, cx, 1.2f, 2.2f));
        Kit.Light(new Vector3(cx, Y0 + 2.7f, 11.5f), new Color(1f, 0.85f, 0.6f), 0.6f, 7);
        Model("hatch098", new Vector3(cx + 3, Y0 + 0.01f, 13.5f));
        Kit.Room(cx - 5, 17, cx + 5, 23.5f, Y0 + 0.01f, 2.6f, AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("ceiling.jpg"), new AnnexKit.Openings().Door(0, cx + 3, 1.0f, 2.2f));
        Kit.Room(cx + 2.52f, 15.2f, cx + 3.48f, 17, Y0 + 0.01f, 2.4f, AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("ceiling.jpg"), null, skipSides: 4);   // its +z side is the farmhouse wall, door and all   // the ladder shaft under the hatch (DetailGreen)
        Kit.Light(new Vector3(cx, Y0 + 2.4f, 20), new Color(0.9f, 0.85f, 0.6f), 0.5f, 7);
        Model("skeleton093", new Vector3(cx - 3, Y0, 21), 30);
        Model("skeleton093", new Vector3(cx - 1, Y0, 22.6f), 200);
        Doc("Bunker Map (Green)", BunkerMap, new Vector3(cx + 1.5f, Y0 + 0.8f, 22.8f));
        Model("desk", new Vector3(cx + 1.5f, Y0, 23), 180, true);
        foreach (var (x, z) in new[] { (-9f, 4f), (-8f, 5.5f), (-10f, 6f), (8f, 3f), (9.5f, 4.5f), (10f, 2.5f), (-6f, 18f), (8f, 20f) }) Watcher(new Vector3(cx + x, Y0, z), 1);
    }

    void BuildViolet(float cx)
    {
        // an empty city street, a tower lobby ("FLOOR 74"), a doctor's office
        Kit.Room(cx - 12, 0, cx + 12, 24, Y0, 9, AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexMesh.Solid(new Color(0.25f, 0.18f, 0.32f), 1f));
        Kit.Light(new Vector3(cx, Y0 + 8, 12), new Color(0.75f, 0.6f, 0.95f), 0.7f, 24, false, false);
        var bld = AnnexKit.Mat("metalpanels.jpg");
        foreach (var (x, z, w, d, h) in new[] { (-9f, 6f, 5f, 6f, 8.5f), (9f, 6f, 5f, 6f, 8.5f), (-9f, 18f, 5f, 8f, 8.5f) }) Kit.Box(new Vector3(cx + x, Y0 + h / 2, z), new Vector3(w, h, d), bld, 2, true);
        Kit.Room(cx + 4, 14, cx + 11.5f, 23.5f, Y0 + 0.01f, 3, AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), new AnnexKit.Openings().Door(3, 16, 1.2f, 2.2f));
        Kit.Light(new Vector3(cx + 7.7f, Y0 + 2.8f, 19), new Color(1, 1, 0.95f), 0.8f, 8);
        WallMount(Kit.Plate("FLOOR 74\nDR. ███████ - GENERAL PRACTICE", new Vector3(cx + 4 - 0.12f, Y0 + 2.5f, 17.5f), 270, 0.6f, AnnexPlates.Style.White), "093 74");
        Model("desk", new Vector3(cx + 9, Y0, 22.6f), 180, true);
        Model("bed", new Vector3(cx + 10.5f, Y0, 16), 0, true);
        if (!Annex.PhotoMode) { Item("Lord's Tears", "tears093", new Vector3(cx + 8.7f, Y0 + 0.8f, 22.5f)); Item("Lord's Tears", "tears093", new Vector3(cx + 9.2f, Y0 + 0.8f, 22.4f)); }
        foreach (var (x, z) in new[] { (-2f, 20f), (-1f, 21f), (0f, 20.5f), (1.2f, 21.3f), (-6f, 12f), (2f, 9f) }) Watcher(new Vector3(cx + x, Y0, z), 2);
        Giant(new Vector3(cx - 4, Y0, 14), 2);
    }

    void BuildYellow(float cx)
    {
        // cubicle offices, floor after floor; "FLOOR -115"; the safe in the manager's corner
        Kit.Room(cx - 12, 0, cx + 12, 24, Y0, 3, AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"));
        for (int z = 0; z < 3; z++) for (int x = 0; x < 4; x++) Kit.Light(new Vector3(cx - 9 + x * 6, Y0 + 2.8f, 4 + z * 8), new Color(1f, 0.95f, 0.75f), 0.55f, 7);
        var part = AnnexMesh.Solid(new Color(0.55f, 0.52f, 0.45f), 0.9f);
        for (int r = 0; r < 4; r++) for (int c = 0; c < 5; c++)
        {
            float x = cx - 9 + c * 4.2f, z = 5 + r * 4.2f;
            if (c == 2 && r == 0) continue;   // the aisle from the mirror
            Kit.Box(new Vector3(x, Y0 + 0.75f, z), new Vector3(2.6f, 1.5f, 0.06f), part, 1, true);
            Kit.Box(new Vector3(x - 1.3f, Y0 + 0.75f, z + 1), new Vector3(0.06f, 1.5f, 2f), part, 1, true);
            Model("desk", new Vector3(x, Y0, z + 0.6f), 0, true);
        }
        WallMount(Kit.Plate("FLOOR -115", new Vector3(cx - 4, Y0 + 2.2f, 0.12f), 0, 0.5f, AnnexPlates.Style.White), "093 -115");
        Model("safe093", new Vector3(cx + 11, Y0, 23), 180);
        Click(new Vector3(cx + 11, Y0 + 0.6f, 22.5f), 1.6f, () =>
        {
            if (_safeOpen) { Say("The safe is empty now.", 2); return; }
            _safeOpen = true;
            Sfx.Play3D(Player, "SFX\\Interact\\LeverFlip.ogg", 5);
            Say("The dial spins by itself and stops. The door swings open: a notebook, a revolver and a box of rounds.", 4);
            var at = W(new Vector3(cx + 11, Y0 + 0.3f, 22.2f));
            var b = at / Units.BlitzToMeters;
            Facility.SpawnItem("Notebook (Yellow)", "adoc", b.X, b.Y, -b.Z);
            var gun = Facility.SpawnItem("Revolver", "revolver093", b.X + 30, b.Y, -b.Z);
            gun.Data.State = 6; gun.Data.State2 = 18;   // 24 rounds
        });
        Giant(new Vector3(cx - 6, Y0, 20), 3);
        Giant(new Vector3(cx + 7, Y0, 12), 3);
    }

    void BuildRed(float cx)
    {
        // a round room of disc copies and old computers
        var red = AnnexMesh.Solid(new Color(0.35f, 0.06f, 0.05f), 0.8f);
        Kit.Slab(cx - 11, 0, cx + 11, 24, Y0, AnnexKit.Mat("dirtymetal.jpg"), true);
        Kit.Slab(cx - 11, 0, cx + 11, 24, Y0 + 4, red, false);
        for (int s = 0; s < 20; s++)
        {
            float a = s * Mathf.Tau / 20, r = 9.5f;
            if (s == 15) continue;   // the doorway from the arrival mirror (framed in DetailRed)
            var p = new Vector3(cx + Mathf.Cos(a) * r, Y0 + 2, 12 + Mathf.Sin(a) * r);
            Kit.Box(p, new Vector3(3.1f, 4, 0.3f), red, 2, true, null, -Mathf.RadToDeg(a) + 90);
            if (s % 2 == 0) Model("shelf093", p with { Y = Y0 } - new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.35f, -Mathf.RadToDeg(a) - 90);
            else Kit.Prop("GFX\\map\\Props\\monitor.x", p with { Y = Y0 + 0.8f } - new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.7f, -Mathf.RadToDeg(a) - 90, 1f, false);
        }
        Kit.Light(new Vector3(cx, Y0 + 3.6f, 12), new Color(1f, 0.35f, 0.3f), 1.2f, 14);
        Model("console093", new Vector3(cx, Y0, 12));
        Click(new Vector3(cx, Y0 + 1.0f, 12), 1.8f, RedTouch);
    }

    void RedTouch()
    {
        if (_redTaken) return;
        _redTaken = true;
        RedMark = 1;
        Player.Injuries = 0; Player.Bloodloss = 0;
        Leave("You touch the console. Every screen in the round room lights at once - and you're standing at the mirror again. Your watch is two minutes on. Your arms feel like they belong to someone much stronger. There's a cut on your hand; the blood is greenish-brown.");
        WorldState.MtfTimer += 70 * 120;   // two minutes of the facility's time gone
        if (Log) GD.Print("[093] red: brute strength, shot on sight");
    }

    // ---------------------------------------------------------------- the inhabitants

    void Giant(Vector3 at, int world)
    {
        var n = Model("giant093", at);
        if (n != null) _giants.Add((n, at, 0, world));
    }

    void Watcher(Vector3 at, int world)
    {
        var n = Model("watcher093", at, Rand(0, 359));
        if (n != null) _watchers.Add((n, world));
    }

    void Inhabitants(float dt)
    {
        if (_world < 0) return;
        var pg = Player.GlobalPosition;
        foreach (var (n, w) in _watchers)
        {
            if (w != _world || !GodotObject.IsInstanceValid(n)) continue;
            WatcherPose(n, pg, dt);
        }
        for (int i = 0; i < _giants.Count; i++)
        {
            var g = _giants[i];
            if (g.world != _world || !GodotObject.IsInstanceValid(g.n)) continue;
            if (g.stun > 0) { g.stun -= dt; _giants[i] = g; continue; }
            var d = pg - g.n.GlobalPosition; d.Y = 0;
            float dist = d.Length();
            if (dist < 14)
            {
                var step = d.Normalized() * dt * 0.7f;
                var next = g.n.GlobalPosition + step;
                if (AnnexWorld.Clear(A, g.n.GlobalPosition + Vector3.Up, next + Vector3.Up)) g.n.GlobalPosition = next;
                // the models face -z: the old "+ pi" turned them their backs to you, reaching away (user 2026-12-18)
                g.n.GlobalRotation = g.n.GlobalRotation with { Y = Mathf.Atan2(-d.X, -d.Z) };
                GiantPose(g.n, dt);
                // the arms stretch out the closer it gets
                if (g.n.GetNodeOrNull<Node3D>("Arms") is { } arms) arms.Scale = new Vector3(1, 1, Mathf.Clamp(5 - dist, 1, 3.2f));
                if (dist < 3.2f && Player.KillTimer >= 0)
                {
                    Sfx.Play2D(A, AnnexMesh.AssetPath("strangle097.wav"), 0.8f);
                    Player.KillAs(DeathKind.Lift, null, "The arms kept stretching. The thing they belonged to didn't need to come any closer.");
                }
                if (dist < 8 && Engine.GetPhysicsFrames() % 400 == 0) Say("A huge pale torso drags itself toward you, its arms unspooling across the floor.", 3);
            }
            _giants[i] = g;
        }
    }

    // ---------------------------------------------------------------- the revolver, Cereal, Lord's Tears

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "revolver093") return false;
        if (held.Data.State <= 0)
        {
            if (held.Data.State2 > 0) { int n = (int)Mathf.Min(6, held.Data.State2); held.Data.State += n; held.Data.State2 -= n; Sfx.Play2D(A, "SFX\\Interact\\PickItem2.ogg", 0.6f); Say($"You reload. {held.Data.State + held.Data.State2} rounds left.", 2); }
            else Say("Click. It's empty.", 2);
            return true;
        }
        held.Data.State--;
        Sfx.Play2D(A, "SFX\\General\\Gunshot.ogg", 0.9f);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 0.8f);
        NpcHuman.Noise(Player.GlobalPosition, 30);
        var cam = Player.Camera;
        var from = cam.GlobalPosition; var dir = -cam.GlobalBasis.Z;
        // the giants flinch and stop for a while; people are hit like any bullet
        for (int i = 0; i < _giants.Count; i++)
        {
            var g = _giants[i];
            if (!GodotObject.IsInstanceValid(g.n)) continue;
            var c = g.n.GlobalPosition + Vector3.Up * 1.4f;
            float t = (c - from).Dot(dir);
            if (t > 0 && t < 30 && (from + dir * t).DistanceTo(c) < 0.9f) { g.stun = 5; _giants[i] = g; Say("The torso jerks back and goes still - for now.", 3); return true; }
        }
        NpcHuman? best = null; float bt = 30;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible) continue;
            var c = h.GlobalPosition + Vector3.Up * 0.9f;
            float t = (c - from).Dot(dir);
            if (t > 0 && t < bt && (from + dir * t).DistanceTo(c) < 0.4f && AnnexWorld.Clear(A, from, c)) { bt = t; best = h; }
        }
        if (best != null && !ScpAttack.Immune(best)) best.TakeBullet(60, byPlayer: true);
        NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec();
        NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 20);
        return true;
    }

    bool UseConsumable(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "cereal093":
                Player.Stamina = Player.MaxStamina; _cerealT = 70 * 90;
                Inv.RemoveItem(item);
                Say("Dry, bland, oddly filling. Your legs stop aching.", 3);
                return true;
            case "tears093":
                Player.Injuries = 0; Player.Bloodloss = 0;
                Inv.RemoveItem(item);
                Say("The capsule tastes of salt. Warmth runs through you; every cut and bruise is simply gone.", 4);
                return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- the tick

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        float dt = ft / 70f;
        Roll(dt);
        if (_world >= 0 && !InWorld(_world)) _world = -1;
        Inhabitants(dt);
    }

    public override string[] PerPlayer => new[] { nameof(Regrets), nameof(RedMark), nameof(_lastInjuries), nameof(_shoveT), nameof(_cerealT) };
    /// <summary>The cereal's energy and the red mark, for each player (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return;
        if (_cerealT > 0) { _cerealT -= ft; Player.Stamina = Mathf.Max(Player.Stamina, Player.MaxStamina * 0.5f); }
        Red(ft / 70f);
    }

    /// <summary>The red world's mark: wounds take less, locked doors give to a shove, and security shoots on sight.</summary>
    void Red(float dt)
    {
        if (RedMark == 0) { _lastInjuries = Player.Injuries; return; }
        if (Player.Injuries > _lastInjuries) Player.Injuries -= (Player.Injuries - _lastInjuries) * 0.45f;
        _lastInjuries = Player.Injuries;
        NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 5);
        // shove: walk into a closed door for a second and it bursts open, locked or not
        var fwd = -Player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
        bool pushing = Player.WishDir.Dot(fwd) > 0.7f && Player.KillTimer >= 0;   // (WishDir: a joined player's input too)
        var door = pushing ? Facility.Doors.FirstOrDefault(d => GodotObject.IsInstanceValid(d) && !d.Open && d.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.3f && (d.GlobalPosition - Player.GlobalPosition).Normalized().Dot(fwd) > 0.6f) : null;
        if (door == null) { _shoveT = 0; return; }
        if ((_shoveT += dt) < 1f) return;
        _shoveT = 0;
        door.Locked = false; door.Open = true;
        Sfx.Play3D(door, "SFX\\Door\\DoorOpenFast.ogg", 14);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 1f);
        Say("You put your shoulder into the door. Metal shrieks and it gives.", 2);
    }

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "chamber": Player.Teleport(W(MirrorAt + new Vector3(0, 0, -2)), Root.GlobalRotation.Y); break;
            case "blue": case "green": case "violet": case "yellow": case "red":
                Regrets = new[] { 0, 1, 3, 5, 9 }[System.Array.IndexOf(Bands, arg)];
                Enter(null!, MirrorAt); break;
            case "roll":
                if (Facility.Items.FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.Data.TempName == "disc093" && !n.Data.Picked) is { } d)
                { d.GlobalPosition = W(new Vector3(0, 0.1f, 2)); OnDropped(d); }
                break;
            case "mark": RedMark = 1; break;
        }
        GD.Print($"[093] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-093

Object Class: Euclid

Special Containment Procedures: SCP-093 is kept in a locked case in the Heavy Containment test chamber, away from all reflective surfaces. Testing requires Level 4 authorisation, a harness on the chamber winch, and camera coverage from the observation room. No one is to carry SCP-093 near a mirror outside a sanctioned test.

Description: SCP-093 is a disc about 15 cm across, made of a material resembling glass. When it is dropped, it rolls toward the nearest mirror at speed, and has broken through closed doors on the way.

When SCP-093 is pressed against a mirror, the glass takes on the disc's colour, and the person holding it can pass through. The disc's colour has varied between subjects. Researchers believe it reflects the holder's regrets. Five colours have been recorded: blue, green, violet, yellow and red. Each leads to a different, consistent location (see Test Log T-2).

Subjects return through the point where they arrived, or another reflective surface if it is blocked. Subjects returning from the red location have shown abnormal strength, blood of a greenish-brown colour, and extreme hostility toward security staff.";

    const string TestLog1 = @"Test Log T-2 (excerpt)

BLUE - Subject D-1138. Arrives in a grey, dying landscape under a black sky. Dead trees. Finds a hole in the ground, follows a tunnel to a set of concrete rooms. A cot. Boxes labelled ""Cereal"". Subject eats; reports feeling ""like I could run forever"". A large figure, a torso with very long arms, is seen moving slowly across the landscape. Subject returns.

GREEN - Subject D-0915. A farmhouse in an empty field. A hatch in the floor leads to a 1950s-style bunker containing two skeletons and a hand-drawn map. Subject reports ""people"" standing in the field, watching, never moving. They were not there when the subject looked back from the hatch.";

    const string TestLog2 = @"Test Log T-2 (excerpt, continued)

VIOLET - Subject D-2008. An empty city. Inside the tallest building, the lift goes only to floor 74: a doctor's office. A bottle of capsules marked ""Lord's Tears"". Subject takes one; a deep cut on the subject's arm closes within seconds.

YELLOW - Subject D-1599. Cubicle offices, floor after floor, going down. Floor -115: a manager's office with a safe. Inside, a notebook and a revolver with 24 rounds. Two of the long-armed figures follow the subject back to the arrival point. Subject uses six rounds; the figures stop, but do not fall.

RED - Subject D-4107. A round room lined with copies of SCP-093 and old computers. Subject touches the central console and returns at once - two minutes after leaving, by the chamber clock. Subject breaks his restraints, bleeds greenish-brown when cut, and attacks the guard detail. The guards fired first.

Note: no further red tests are authorised.";

    const string BunkerMap = @"(a hand-drawn map, pencil on yellowed paper)

FARM ---- FIELD ---- ROAD (GONE)
  |
HATCH
  |
BUNKER: 2 beds, water (bad), radio (dead)

Written along the edge: ""The mirror is the way home. Don't let the long ones see you. The people in the field are not people.""";

    const string Notebook = @"(a small black notebook, the handwriting getting worse page by page)

Day 1. The lifts only go down. Every floor is the same. Every desk has my name on the nameplate.

Day 4. Floor -60. Found water in a cooler. Found the safe on -115 in a dream, then found it for real.

Day 9. They follow if you run. They stop if you shoot them, but they don't fall. Six rounds left in the gun. I'll leave the rest for whoever comes through next.

Day ?. The mirror by the lifts on the top floor. I think it was always the way out. I think I didn't want to leave.";
}
