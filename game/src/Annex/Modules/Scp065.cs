using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-065 "Destroyed Organic Catalyst" (Aelanna). Off-site in the article (an immovable sphere on a farm); brought on site
/// as the recovered SCP-065-1 fragments - the shattered stone Kokopelli figurine (user 2026-12-14). Heavy Containment: a
/// screening room with the cancer-screening scanner, then the sealed vault, a painted Red Zone ring round the fragment tray.
/// User-approved card: standing in the Red Zone fills a mutation meter (~60 s in all = death), with the screen warping and
/// sound sliding off pitch, lingering a minute or two after; a corpse left in the zone reanimates as a crawling fused flesh
/// creature. A fragment can be taken: carried, wounds and bleeding heal fast while the meter keeps rising. SCP-500 (or the
/// screening room's scanner) clears it. The rover puzzle was dropped (user).
/// </summary>
public sealed partial class Scp065 : AnnexModule
{
    public override string Number => "065";
    public override Node3D? Prowler => _crawler;
    public override string Title => "Destroyed Organic Catalyst";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 10f;
    public override float Depth => 13f;
    public override int EntranceKey => 3;   // the only stated level: two Level 3 staff approve testing

    const float H = 3.2f, VaultZ = 4.6f, ZoneR = 2.4f;
    const float Fatal = 70 * 60;   // a minute of exposure in the zone
    static readonly Vector3 TrayAt = new(0, 0, 9.4f), ScannerAt = new(-2.6f, 0, 2.2f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>The mutation meter (ticks; Fatal = death), and the lingering warp after leaving the zone.</summary>
    float _mut, _warp;
    int _fragTaken;   // fragments taken off the tray (of 7)
    Node3D _frags = null!;
    NpcHuman? _corpse;
    float _corpseT;
    Node3D? _crawler;
    Node3D _cradle = null!;
    Node3D? _cBody;
    sealed class Leg { public Vector3 Hip, Rest, Foot, From, To; public float StepT = -1; public int Group; public Node3D Upper = null!, Lower = null!, Hand = null!; }
    readonly List<Leg> _legs = new();
    Node3D _limbs = null!;
    Vector3 _moveDir;
    bool _walkDemo;   // test: pace back and forth across the vault
    readonly List<Node3D> _heads = new();
    float _gait, _lunge;
    ScpBody? _crawlerBody;
    float _crawlerHitT;
    bool _scanning;
    float _scanT;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.6f, 0, VaultZ + 1.2f), TrayAt + new Vector3(0, 0.6f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the screening room: the scanner (a bed sliding into a ring), its console
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(0.95f, 0.98f, 1f), 0.8f, 7);
        var white = AnnexMesh.Solid(new Color(0.92f, 0.93f, 0.95f), 0.5f);
        var scanner = new Node3D { Position = ScannerAt };
        Root.AddChild(scanner);
        _cradle = AnnexModels9.Scanner065(scanner);
        Kit.Collider(ScannerAt + new Vector3(0, 0.95f, -0.1f), new Vector3(1.8f, 1.9f, 0.66f));
        Kit.Collider(ScannerAt + new Vector3(0, 0.45f, 1.1f), new Vector3(0.55f, 0.9f, 2.0f));
        // the floor marking round the table's travel, a radiation trefoil by the gantry
        Kit.Box(ScannerAt + new Vector3(0, 0.003f, 0.6f), new Vector3(2.2f, 0.004f, 2.9f), AnnexMesh.Solid(new Color(0.85f, 0.75f, 0.15f), 0.8f), 1f, false);
        Kit.Box(ScannerAt + new Vector3(0, 0.007f, 0.6f), new Vector3(2.1f, 0.003f, 2.8f), AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.9f), 1f, false);
        Model("console", new Vector3(-hw + 0.5f, 0, 1.0f), -90, true);
        _scr = ConsoleScreen(new Vector3(-hw + 0.5f, 0, 1.0f), -90, "SCREENING", () => _scanning ? $"SCANNING  {Mathf.Clamp(100 - _scanT / 14, 0, 99):0}%\nLIE STILL" : "CRADLE READY\nLIE DOWN TO BEGIN");
        Click(ScannerAt + new Vector3(0, 1.0f, 0.9f), 1.8f, Scan, () => !_scanning);
        WallMount(Kit.Plate("POST-EXPOSURE SCREENING\nLIE STILL - 20 SECONDS", new Vector3(-hw + 0.004f, 1.8f, 2.2f), 90, 0.5f, AnnexPlates.Style.Steel), "065 scan");
        Doc("Document SCP-065", DocText, new Vector3(hw - 0.6f, 0.92f, 1.4f));
        Kit.Box(new Vector3(hw - 0.6f, 0.88f, 1.6f), new Vector3(0.6f, 0.04f, 1.1f), AnnexMesh.Solid(new Color(0.4f, 0.41f, 0.43f), 0.5f, 0.6f), 1f, true);
        // ---- the vault
        Partition(new Vector3(-hw, 0, VaultZ), new Vector3(hw, 0, VaultZ), H, wall, new AnnexKit.Hole(hw + 2.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _vaultDoor = Door(new Vector3(2.4f, 0, VaultZ), 0, 3);
        WallMount(Kit.Plate("RED ZONE IN USE\nDO NOT CROSS THE RED LINE\nNO BIOLOGICAL MATERIAL INSIDE", new Vector3(0.6f, 1.7f, VaultZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution), "065 redzone");
        Kit.Light(new Vector3(0, H - 0.2f, 7.0f), new Color(1f, 0.9f, 0.85f), 0.7f, 8);
        Kit.Light(new Vector3(0, H - 0.2f, 11.0f), new Color(1f, 0.9f, 0.85f), 0.6f, 7);
        // the painted Red Zone: a red ring, hatched
        var red = AnnexMesh.Solid(new Color(0.7f, 0.08f, 0.06f), 0.9f);
        AnnexMesh.Torus(Root, TrayAt + new Vector3(0, 0.006f, 0), ZoneR, 0.06f, red, null);
        for (int i = 0; i < 24; i++)
        {
            float a = i * Mathf.Tau / 24;
            var p = TrayAt + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (ZoneR + 0.22f);
            Kit.Box(p with { Y = 0.004f }, new Vector3(0.3f, 0.004f, 0.06f), red, 1f, false, null, -Mathf.RadToDeg(a) + 45);
        }
        // the fragment tray on a steel table, under a hood
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.45f, 0.6f);
        Kit.Box(TrayAt + new Vector3(0, 0.82f, 0), new Vector3(1.2f, 0.05f, 0.7f), steel, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(TrayAt + new Vector3(sx * 0.55f, 0.4f, sz * 0.3f), new Vector3(0.05f, 0.8f, 0.05f), steel, 1f, false);
        Kit.Collider(TrayAt + new Vector3(0, 0.42f, 0), new Vector3(1.2f, 0.84f, 0.7f));
        Kit.Box(TrayAt + new Vector3(0, 0.87f, 0), new Vector3(0.6f, 0.04f, 0.4f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.7f), 1f, false);
        _frags = new Node3D { Position = TrayAt + new Vector3(0, 0.89f, 0) };
        Root.AddChild(_frags);
        var rng = new System.Random(65);
        for (int i = 0; i < 7; i++)
        {
            var f = new Node3D { Position = new Vector3((float)rng.NextDouble() * 0.44f - 0.22f, 0, (float)rng.NextDouble() * 0.28f - 0.14f), RotationDegrees = new Vector3(0, rng.Next(360), 0), Scale = Vector3.One * (0.8f + (float)rng.NextDouble() * 0.6f) };
            _frags.AddChild(f);
            AnnexModels9.Frag065(f, i % 3);
        }
        Click(TrayAt + new Vector3(0, 0.95f, 0), 1.5f, TakeFragment, () => _fragTaken < _frags.GetChildCount());
        // the researcher who went in for a sample and didn't come out
        _corpse = Corpse(NpcHuman.Kind.Clerk, TrayAt + new Vector3(-1.2f, 0, -0.9f), 140, "Dr. Hale");
        if (Annex.PhotoMode) _corpse.Visible = false;   // plate photo: the SCP only, no victims/mutants (user 2026-12-15)
        Doc("Note, blood-smudged", Note, TrayAt + new Vector3(-1.6f, 0.02f, -1.5f));
        AnnexEffects.CuredAll += () => { _mut = 0; _warp = 0; };
        AnnexEffects.Contagions.Add(new AnnexEffects.Infection("065", new Color(0.85f, 0.3f, 0.25f), () => _mut / Fatal, () => _mut / Fatal));
    }

    bool InZone(Vector3 local) => new Vector2(local.X - TrayAt.X, local.Z - TrayAt.Z).Length() < ZoneR;

    void TakeFragment()
    {
        _frags.GetChild<Node3D>(_fragTaken).Visible = false;
        _fragTaken++;
        Inv.PickItem(Item("SCP-065-1 Fragment", "frag065", PlayerLocal + Vector3.Up));
        int n = CarriedCount;
        Say(n <= 1 ? "You pick up a fragment of the figurine - a hunched flute-player, the stone warm in your palm. Your skin prickles where it touches."
                   : $"Another fragment. With {n} of them on you the warmth is a throb, and it is in your bones now, not your skin.", 6);
    }

    Screen _scr = null!;
    void Scan()
    {
        if (PlayerLocal.DistanceTo(ScannerAt) > 2.2f) return;
        _scanning = true; _scanT = 70 * 20;
        Player.Lying = true;   // on your back on the cradle, looking up at the ring (user 2026-12-14)
        Player.Teleport(W(ScannerAt + new Vector3(0, 1.25f, 0.9f)), Mathf.DegToRad(RootYawDeg));
        Player.Playable = false;
        Sound("SFX\\Ambient\\Room ambience\\pulsing.ogg", ScannerAt + Vector3.Up, 8);
        Say("You lie down on the bed and it slides you into the ring. A low pulsing hum. Lie still...", 5);
    }

    /// <summary>How many fragments the player carries: each one adds to the healing and to the mutation
    /// (user 2026-12-14). A fragment lying anywhere in the facility also works on whoever stands near it.</summary>
    int CarriedCount => Inv.Slots.Count(s => s?.Data.TempName == "frag065");
    bool Carrying => CarriedCount > 0;
    const float NearR = 3f;
    // the fragments lying about, found once a second (perf 2026-12-16: every item in the facility, ~6,700, every frame)
    readonly List<ScpcbD.World.ItemNode> _lyingFrags = new();
    int _fragScan;

    float NearExposure()
    {
        float e = 0; var p = Player.GlobalPosition;
        if (--_fragScan <= 0)
        {
            _fragScan = 70;
            _lyingFrags.Clear();
            foreach (var it in Facility.Items)
                if (GodotObject.IsInstanceValid(it) && it.Data.TempName == "frag065") _lyingFrags.Add(it);
        }
        foreach (var it in _lyingFrags)
            if (GodotObject.IsInstanceValid(it) && !it.Data.Picked)
            {
                float d = it.GlobalPosition.DistanceTo(p);
                if (d < NearR) e += 1 - d / NearR * 0.6f;   // full strength close, 40% at the edge
            }
        return e;
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickScan(ft);
        TickCorpse(ft);
        TickCrawler(ft);
    }

    /// <summary>The mutation in each player (co-op: each their own; the warped sound only for the one here).</summary>
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return;
        var pl = PlayerLocal;
        bool inZone = PlayerInside && InZone(pl) && Player.KillTimer >= 0;
        if (inZone) { _mut += ft; _warp = Mathf.Min(70 * 120, _warp + ft * 2); }
        int carried = Player.KillTimer >= 0 ? CarriedCount : 0;
        float near = Player.KillTimer >= 0 ? NearExposure() : 0;
        if (carried > 0)
        {
            _mut += ft / 3 * carried;   // ~3 minutes carrying one = a minute in the zone; each more fragment as much again
            // the catalyst knits wounds and stops bleeding, faster with more of it
            Player.Injuries = Mathf.Max(0, Player.Injuries - 0.004f * ft * carried);
            Player.Bloodloss = Mathf.Max(0, Player.Bloodloss - 0.02f * ft * carried);
        }
        if (near > 0) _mut += ft / 4 * near;   // standing by a dropped fragment, wherever it lies
        if (_mut > 0 && !inZone && carried == 0 && near <= 0) _mut = Mathf.Max(0, _mut - ft * 0.05f);   // slowly, if at all
        if (_warp > 0) _warp -= ft;
        float k = Mathf.Clamp(_mut / Fatal, 0, 1);
        float w = Mathf.Clamp(_warp / (70 * 30), 0, 1) * Mathf.Max(0.3f, k);
        if (w > 0.01f)
        {
            Player.CameraShake = Mathf.Max(Player.CameraShake, w * 1.2f);
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, w * 140);
            if (Player.IsLocal) AudioServer.PlaybackSpeedScale = 1f - w * 0.25f + Mathf.Sin(Time.GetTicksMsec() / 900f) * w * 0.06f;
        }
        else if (Player.IsLocal && AudioServer.PlaybackSpeedScale != 1f) AudioServer.PlaybackSpeedScale = 1f;
        // the stages
        if (inZone && (int)((_mut - ft) / (70 * 15)) != (int)(_mut / (70 * 15)))
            Say(k < 0.3f ? "Your skin crawls. Something under it is moving." : k < 0.55f ? "Your fingers have too many joints. You count them twice." : k < 0.8f ? "Your back splits along the spine. It doesn't hurt. That's worse." : "You can feel yourself becoming something else. GET OUT.", 4);
        if (k >= 1 && Player.KillTimer >= 0)
        {
            _mut = 0; if (Player.IsLocal) AudioServer.PlaybackSpeedScale = 1f;
            Player.Kill("Subject D-9341 found fused with surrounding organic matter; tissue mutated beyond recognition. Exposure to SCP-065.");
        }
    }

    void TickScan(float ft)
    {
        // the cradle runs into the bore over 4 s, holds, and runs back out at the end
        float inT = _scanning ? Mathf.Clamp((70 * 20 - _scanT) / (70 * 4), 0, 1) * Mathf.Clamp(_scanT / (70 * 3), 0, 1) : 0;
        _cradle.Position = new Vector3(0, 0.88f, 0.7f - inT * 1.05f);
        if (!_scanning) return;
        _scanT -= ft;
        Player.GlobalPosition = W(ScannerAt + new Vector3(0, 1.25f, 0.9f - inT * 1.05f));
        if (_scanT > 0) return;
        _scanning = false; Player.Playable = true; Player.Lying = false;
        bool had = _mut > 70 * 5;
        _mut = 0; _warp = 0; _scr.Did(had ? "GROWTHS FOUND, TREATED" : "RESULT: CLEAN", had);
        Say(had ? "The scan finds the growths early and the console doses you with something cold. The crawling under your skin stops." : "The scan comes back clean.", 5);
    }

    /// <summary>A body left in the Red Zone fuses and gets up as a crawling heap of limbs.</summary>
    void TickCorpse(float ft)
    {
        if (_crawler != null) return;
        var dead = NpcHuman.All.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && h.IsDead && h.Visible && InZone(L(h.GlobalPosition)) && L(h.GlobalPosition).Z > VaultZ);
        if (dead == null) { _corpseT = 0; return; }
        if ((_corpseT += ft) < 70 * 12) return;
        var at = L(dead.GlobalPosition);
        dead.Vanish();
        MakeCrawler(at);
        SayNear(W(at), "The body in the red circle twitches. Then it folds in on itself, bones grinding, and drags itself up on far too many arms.", 6, 12);
        if (Log) GD.Print("[065] corpse reanimated");
    }

    /// <summary>The flesh heap a body in the Red Zone becomes: several bodies fused into one torso, ribs and spine
    /// through the skin, half-sunk faces and stray eyes, a lipless mouth, rags of the clothes they wore, and six
    /// jointed limbs ending in hands that it walks on (two-bone IK: the hands plant on the floor and step).</summary>
    void MakeCrawler(Vector3 at)
    {
        _crawler = new Node3D { Name = "Crawler065", Position = at };
        Root.AddChild(_crawler); Sent(_crawler); NavMarks.Add(_crawler, "065");
        _limbs = new Node3D { Name = "Crawler065Limbs" };
        Root.AddChild(_limbs); Sent(_limbs);
        var flesh = AnnexMesh.Tex("flesh031.png", 1f, 0.55f, 0, new Color(0.85f, 0.6f, 0.55f));
        var raw = AnnexMesh.Tex("flesh031.png", 1.6f, 0.35f, 0, new Color(0.7f, 0.25f, 0.24f));
        var skin = AnnexMesh.Tex("flesh031.png", 0.7f, 0.6f, 0, new Color(1.0f, 0.8f, 0.72f));
        var pale = AnnexMesh.Tex("flesh031.png", 0.7f, 0.6f, 0, new Color(1.05f, 0.9f, 0.85f));
        var bruise = AnnexMesh.Solid(new Color(0.36f, 0.22f, 0.32f), 0.7f);
        var bone = AnnexMesh.Tex("bone.png", 1f, 0.6f, 0, new Color(0.9f, 0.86f, 0.75f));
        var dark = AnnexMesh.Solid(new Color(0.08f, 0.02f, 0.02f), 0.5f);
        var wound = AnnexMesh.Solid(new Color(0.35f, 0.03f, 0.03f), 0.25f);
        var eyeW = AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.8f), 0.2f);
        var coat = AnnexMesh.Solid(new Color(0.88f, 0.88f, 0.85f), 0.9f);
        var jump = AnnexMesh.Solid(new Color(0.85f, 0.42f, 0.12f), 0.9f);
        var hair = AnnexMesh.Solid(new Color(0.12f, 0.09f, 0.07f), 0.9f);
        var rng = new System.Random(651);
        float R() => (float)rng.NextDouble();
        _cBody = new Node3D { Position = new Vector3(0, 0.5f, 0) };
        _crawler.AddChild(_cBody);
        // the fused torso: a main mass, lumps of other bodies run into it, raw seams, bruising, tumours
        AnnexMesh.Ball(_cBody, Vector3.Zero, 0.4f, flesh, new Vector3(1.2f, 0.7f, 1.55f));
        AnnexMesh.Ball(_cBody, new Vector3(0.22f, 0.1f, 0.25f), 0.24f, pale, new Vector3(1f, 0.8f, 1.2f));
        AnnexMesh.Ball(_cBody, new Vector3(-0.25f, 0.06f, -0.2f), 0.22f, skin, new Vector3(1.1f, 0.8f, 1f));
        AnnexMesh.Ball(_cBody, new Vector3(0.05f, -0.05f, 0.5f), 0.2f, raw, new Vector3(1.3f, 0.7f, 1f));
        AnnexMesh.Ball(_cBody, new Vector3(-0.3f, 0.1f, 0.35f), 0.15f, bruise, new Vector3(1.2f, 0.5f, 1.4f));
        for (int k = 0; k < 8; k++) AnnexMesh.Ball(_cBody, new Vector3(R() * 0.7f - 0.35f, 0.1f + R() * 0.14f, R() * 0.9f - 0.45f), 0.04f + R() * 0.05f, k % 3 == 0 ? bruise : raw);
        foreach (var (wp, ws) in new[] { (new Vector3(0.36f, 0.06f, 0.1f), 0.09f), (new Vector3(-0.15f, 0.22f, 0.3f), 0.07f), (new Vector3(0.1f, 0.18f, -0.2f), 0.06f) })
            AnnexMesh.Ball(_cBody, wp, ws, wound, new Vector3(1.4f, 0.35f, 1f));   // open wounds, wet
        // a spine down the back, ribs through the skin on one flank, a shoulder blade breaking out on the other
        for (int k = 0; k < 8; k++) AnnexMesh.Ball(_cBody, new Vector3(0.04f * Mathf.Sin(k), 0.27f - Mathf.Abs(k - 3.5f) * 0.012f, -0.42f + k * 0.12f), 0.035f, bone, new Vector3(1.2f, 0.8f, 0.9f));
        for (int k = 0; k < 5; k++)
        {
            float z = -0.25f + k * 0.11f;
            AnnexMesh.Tube(_cBody, new[] { new Vector3(0.1f, 0.25f, z), new Vector3(0.38f, 0.16f, z + 0.02f), new Vector3(0.48f, -0.04f, z + 0.03f) }, t => 0.016f - t * 0.006f, bone, 8, 6);
        }
        AnnexMesh.Ball(_cBody, new Vector3(-0.36f, 0.2f, -0.1f), 0.12f, bone, new Vector3(0.3f, 1f, 1.2f));
        // the mouth across the front: lipless, ringed with teeth
        var mouth = new Node3D { Position = new Vector3(0, 0.0f, -0.6f), RotationDegrees = new Vector3(-10, 0, 0) };
        _cBody.AddChild(mouth);
        AnnexMesh.Ball(mouth, Vector3.Zero, 0.13f, dark, new Vector3(1.3f, 0.5f, 0.4f));
        for (int k = 0; k < 14; k++)
        {
            float a = k * Mathf.Tau / 14;
            AnnexMesh.Cyl(mouth, new Vector3(Mathf.Cos(a) * 0.15f, Mathf.Sin(a) * 0.06f, -0.02f), 0.009f, 0.035f, bone, new Vector3(0, 0, Mathf.RadToDeg(a) - 90), 5, 0.002f);
        }
        // the faces: three heads sunk into the mass at odd angles, eyes and mouths gaping, hair matted
        foreach (var (hp, rot) in new[] { (new Vector3(-0.12f, 0.24f, -0.45f), new Vector3(-20, 0, 10)), (new Vector3(0.3f, 0.24f, -0.3f), new Vector3(-10, -40, -30)), (new Vector3(-0.33f, 0.18f, 0.2f), new Vector3(0, 70, 40)) })
        {
            var h = new Node3D { Position = hp, RotationDegrees = rot };
            _cBody.AddChild(h);
            _heads.Add(h);
            AnnexMesh.Ball(h, Vector3.Zero, 0.12f, skin, new Vector3(0.9f, 1.05f, 1f));
            AnnexMesh.Ball(h, new Vector3(0, 0.06f, 0.03f), 0.115f, hair, new Vector3(0.95f, 0.7f, 1.0f));
            foreach (int sx in new[] { -1, 1 })
            {
                AnnexMesh.Ball(h, new Vector3(sx * 0.04f, 0.02f, -0.095f), 0.026f, dark);
                AnnexMesh.Ball(h, new Vector3(sx * 0.04f, 0.02f, -0.104f), 0.012f, eyeW);
            }
            AnnexMesh.Ball(h, new Vector3(0, -0.05f, -0.1f), 0.035f, dark, new Vector3(1.2f, 1.4f, 0.6f));
            for (int k = 0; k < 5; k++) AnnexMesh.Box(h, new Vector3(-0.024f + k * 0.012f, -0.024f, -0.112f), new Vector3(0.008f, 0.012f, 0.006f), bone);
        }
        // stray eyes opened in the flesh
        for (int k = 0; k < 4; k++)
        {
            var e = new Vector3(R() * 0.5f - 0.25f, 0.2f + R() * 0.05f, R() * 0.7f - 0.2f);
            AnnexMesh.Ball(_cBody, e, 0.03f, eyeW);
            AnnexMesh.Ball(_cBody, e + new Vector3(0, 0.022f, 0), 0.013f, dark);
        }
        // rags of their clothes: a lab coat, an orange jumpsuit; an ID badge still clipped on
        AnnexMesh.Ball(_cBody, new Vector3(0.18f, 0.12f, 0.35f), 0.2f, coat, new Vector3(1.2f, 0.45f, 1.0f));
        AnnexMesh.Ball(_cBody, new Vector3(-0.2f, -0.02f, -0.35f), 0.2f, jump, new Vector3(1.3f, 0.5f, 0.8f));
        AnnexMesh.Box(_cBody, new Vector3(0.3f, 0.05f, 0.32f), new Vector3(0.06f, 0.085f, 0.004f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.92f), 0.4f), new Vector3(10, 70, 75));
        // a dead limb trailing behind
        AnnexMesh.Tube(_cBody, new[] { new Vector3(0.05f, -0.1f, 0.6f), new Vector3(0.1f, -0.38f, 0.9f), new Vector3(0.05f, -0.46f, 1.25f) }, t => 0.05f - t * 0.02f, skin, 12, 8, true);
        // veins over the hide: thin dark tubes following the body's curve
        var vein = AnnexMesh.Solid(new Color(0.3f, 0.08f, 0.14f), 0.4f);
        Vector3 Surf(float u, float v) => new Vector3(Mathf.Cos(v) * Mathf.Cos(u) * 0.49f, Mathf.Sin(v) * 0.29f, Mathf.Cos(v) * Mathf.Sin(u) * 0.63f);
        for (int k = 0; k < 9; k++)
        {
            float u0 = R() * Mathf.Tau, v0 = 0.2f + R() * 0.9f, du = (R() - 0.5f) * 1.2f, dv = (R() - 0.5f) * 0.8f;
            var pts = new List<Vector3>();
            for (int q = 0; q <= 6; q++) { float t = q / 6f; pts.Add(Surf(u0 + du * t + Mathf.Sin(t * 7 + k) * 0.06f, Mathf.Clamp(v0 + dv * t, 0.05f, 1.4f)) * 1.01f); }
            AnnexMesh.Tube(_cBody, pts, t => 0.009f - t * 0.005f, vein, 16, 5, true);
        }
        // pustules and blisters, some burst
        for (int k = 0; k < 14; k++)
        {
            var sp = Surf(R() * Mathf.Tau, 0.15f + R() * 1.1f);
            AnnexMesh.Ball(_cBody, sp, 0.015f + R() * 0.025f, k % 4 == 0 ? wound : AnnexMesh.Solid(new Color(0.85f, 0.75f, 0.45f), 0.25f));
        }
        // an opened flank: the ribs spread and wet organs showing between them
        var organ = AnnexMesh.Solid(new Color(0.45f, 0.08f, 0.1f), 0.2f);
        AnnexMesh.Ball(_cBody, new Vector3(0.43f, 0.02f, 0.0f), 0.13f, dark, new Vector3(0.5f, 0.9f, 1.4f));
        AnnexMesh.Ball(_cBody, new Vector3(0.45f, 0.03f, -0.05f), 0.07f, organ, new Vector3(0.8f, 1, 1.3f));
        AnnexMesh.Ball(_cBody, new Vector3(0.46f, -0.02f, 0.08f), 0.055f, AnnexMesh.Solid(new Color(0.55f, 0.3f, 0.3f), 0.25f));
        // strands of tissue hanging from the belly, swaying
        _strands = new Node3D();
        _cBody.AddChild(_strands);
        for (int k = 0; k < 7; k++)
        {
            var top = new Vector3(R() * 0.6f - 0.3f, -0.17f, R() * 0.8f - 0.4f);
            float len = 0.12f + R() * 0.25f;
            AnnexMesh.Tube(_strands, new[] { top, top + new Vector3(0.02f, -len * 0.5f, 0.01f), top + new Vector3(-0.01f, -len, 0.02f) }, t => 0.016f - t * 0.012f, k % 2 == 0 ? raw : wound, 8, 6, true);
        }
        // drool from the mouth
        for (int k = 0; k < 3; k++)
            AnnexMesh.Tube(mouth, new[] { new Vector3(-0.06f + k * 0.06f, -0.05f, -0.03f), new Vector3(-0.06f + k * 0.06f, -0.15f - k * 0.04f, -0.06f), new Vector3(-0.055f + k * 0.06f, -0.25f - k * 0.08f, -0.05f) }, t => 0.005f - t * 0.003f, AnnexMesh.Solid(new Color(0.75f, 0.7f, 0.6f), 0.05f), 8, 5, true);
        // a vestigial arm growing out of the back, a hand opening and closing at the air
        _stub = new Node3D { Position = new Vector3(-0.1f, 0.25f, 0.15f) };
        _cBody.AddChild(_stub);
        AnnexMesh.Tube(_stub, new[] { Vector3.Zero, new Vector3(-0.05f, 0.18f, 0.03f), new Vector3(-0.02f, 0.34f, -0.04f) }, t => 0.04f - t * 0.018f, pale, 10, 8, true);
        AnnexMesh.Ball(_stub, new Vector3(-0.02f, 0.36f, -0.04f), 0.035f, skin, new Vector3(1, 0.6f, 1.2f));
        for (int f = 0; f < 4; f++)
            AnnexMesh.Tube(_stub, new[] { new Vector3(-0.04f + f * 0.014f, 0.37f, -0.06f), new Vector3(-0.045f + f * 0.016f, 0.42f, -0.08f), new Vector3(-0.04f + f * 0.016f, 0.44f, -0.06f) }, _ => 0.006f, skin, 6, 5);
        // six limbs: segments built along -z (oriented each frame toward the next joint), a hand at the end
        for (int i = 0; i < 6; i++)
        {
            float side = i < 3 ? 1 : -1;
            float zz = -0.42f + (i % 3) * 0.42f;
            var hip = new Vector3(side * 0.4f, 0.0f, zz);
            var rest = new Vector3(side * 0.95f, 0, zz * 1.5f);
            var leg = new Leg { Hip = hip, Rest = rest, Group = (i + (i < 3 ? 0 : 1)) % 2 };
            leg.Upper = new Node3D(); _limbs.AddChild(leg.Upper);
            AnnexMesh.Tube(leg.Upper, new[] { Vector3.Zero, new Vector3(0, 0, -LegA * 0.5f), new Vector3(0, 0, -LegA) }, t => 0.062f - t * 0.02f + Mathf.Sin(t * Mathf.Pi) * 0.012f, i % 2 == 0 ? skin : flesh, 10, 8, true);
            AnnexMesh.Ball(leg.Upper, Vector3.Zero, 0.075f, flesh);
            leg.Lower = new Node3D(); _limbs.AddChild(leg.Lower);
            AnnexMesh.Tube(leg.Lower, new[] { Vector3.Zero, new Vector3(0, 0, -LegB * 0.5f), new Vector3(0, 0, -LegB) }, t => 0.044f - t * 0.016f, i % 2 == 0 ? pale : skin, 10, 8, true);
            AnnexMesh.Ball(leg.Lower, Vector3.Zero, 0.05f, skin);
            if (i % 2 == 1) AnnexMesh.Ball(leg.Lower, new Vector3(0, 0.03f, -LegB * 0.4f), 0.03f, wound, new Vector3(1, 0.4f, 1.6f));
            leg.Hand = new Node3D(); _limbs.AddChild(leg.Hand);
            AnnexMesh.Ball(leg.Hand, new Vector3(0, 0.02f, 0), 0.05f, skin, new Vector3(1.0f, 0.4f, 1.25f));
            for (int f = 0; f < 4; f++)
            {
                float fa = (f - 1.5f) * 0.32f;
                var f0 = new Vector3(Mathf.Sin(fa) * 0.03f, 0.015f, -0.04f); var f1 = f0 + new Vector3(Mathf.Sin(fa) * 0.04f, 0.0f, -0.05f);
                AnnexMesh.Tube(leg.Hand, new[] { f0, f1, f1 + new Vector3(Mathf.Sin(fa) * 0.02f, -0.012f, -0.03f) }, t => 0.011f - t * 0.004f, skin, 6, 6);
            }
            AnnexMesh.Tube(leg.Hand, new[] { new Vector3(side * 0.04f, 0.015f, 0), new Vector3(side * 0.07f, 0.01f, -0.03f) }, _ => 0.011f, skin, 4, 6);   // thumb
            for (int f = 0; f < 4; f++)   // cracked, yellowed nails
            {
                float fa = (f - 1.5f) * 0.32f;
                AnnexMesh.Box(leg.Hand, new Vector3(Mathf.Sin(fa) * 0.11f, 0.012f, -0.115f), new Vector3(0.012f, 0.004f, 0.016f), AnnexMesh.Solid(new Color(0.75f, 0.68f, 0.45f), 0.4f), new Vector3(0, Mathf.RadToDeg(fa), 0));
            }
            // a seam of stitched-together skin round the elbow, and a bone spur at the joint
            AnnexMesh.Torus(leg.Lower, new Vector3(0, 0, -0.06f), 0.045f, 0.008f, raw, new Vector3(90, 0, 0));
            if (i % 3 == 1) AnnexMesh.Cyl(leg.Upper, new Vector3(0, 0.05f, -LegA * 0.85f), 0.014f, 0.09f, bone, new Vector3(-30, 0, 0), 6, 0.002f);
            leg.Foot = leg.From = leg.To = _crawler.Transform * rest with { Y = FootY };
            _legs.Add(leg);
        }
        _crawlerBody = ScpBody.Make(_crawler, "065", 0.8f, 0.55f);
        AnimateCrawler(0, 0);
    }

    const float LegA = 0.5f, LegB = 0.6f, FootY = 0.025f;
    Node3D _strands = null!, _stub = null!;
    DoorNode _vaultDoor = null!;
    readonly AnnexWorld.Walker _cWalk = new();
    float _growlT = 70 * 2, _idleSquishT = 70 * 3;

    /// <summary>Its noise (user 2026-12-14): a wet squelch as each hand comes down, and every few seconds a low growl
    /// or a gurgling breath, moving or still; wet shifting sounds while it stands.</summary>
    void CrawlerSounds(float ft, bool moving)
    {
        if (_crawler == null) return;
        if ((_growlT -= ft) <= 0)
        {
            _growlT = 70 * (2.5f + (float)Rng.NextDouble() * 4);
            string g = Rng.Next(4) == 0 ? "SFX\\SCP\\049\\0492Breath.ogg" : AnnexMesh.AssetPath($"growl065_{Rng.Next(3)}.wav");
            Sfx.Play3D(_cBody, g, 12, 0.85f);
        }
        if (!moving && (_idleSquishT -= ft) <= 0)
        {
            _idleSquishT = 70 * (1.2f + (float)Rng.NextDouble() * 2.5f);
            Sfx.Play3D(_cBody, AnnexMesh.AssetPath($"squish065_{Rng.Next(4)}.wav"), 7, 0.5f);
        }
    }

    /// <summary>The walk: each hand stays planted until the body has moved far enough off it, then steps (alternate
    /// tripods, never both at once) in an arc to a spot ahead; the limbs follow by two-bone IK with the knees high.
    /// The body bobs and rolls with the steps, rears on a strike, and the heads loll.</summary>
    void AnimateCrawler(float moved, float ft)
    {
        if (_cBody == null || _crawler == null) return;
        _gait += moved * 7f + ft * 0.01f;
        _lunge = Mathf.Max(0, _lunge - ft / 25f);
        var xf = _crawler.Transform;
        int stepping = -1;
        foreach (var l in _legs) if (l.StepT >= 0) stepping = l.Group;
        foreach (var l in _legs)
        {
            var rest = xf * l.Rest; rest.Y = FootY;
            var target = rest + _moveDir * 0.22f;
            if (l.StepT < 0 && (stepping < 0 || stepping == l.Group) && l.Foot.DistanceTo(target) > 0.3f)
            { l.StepT = 0; l.From = l.Foot; l.To = target; stepping = l.Group; }
            if (l.StepT >= 0)
            {
                l.StepT = Mathf.Min(1, l.StepT + ft / 13f);
                l.To = target;
                l.Foot = l.From.Lerp(l.To, Mathf.SmoothStep(0, 1, l.StepT)) + Vector3.Up * Mathf.Sin(l.StepT * Mathf.Pi) * 0.16f;
                if (l.StepT >= 1)
                {
                    l.Foot = l.To; l.StepT = -1;
                    if (Rng.Next(2) == 0) Sfx.Play3D(l.Hand, AnnexMesh.AssetPath($"squish065_{Rng.Next(4)}.wav"), 8, 0.55f);
                }
            }
            l.Foot.Y = Mathf.Max(l.Foot.Y, FootY);
        }
        // the body rides the planted hands: lower while a tripod is in the air, rolling toward it
        float air = 0; foreach (var l in _legs) if (l.StepT >= 0) air = Mathf.Max(air, Mathf.Sin(l.StepT * Mathf.Pi));
        _cBody.Position = new Vector3(0, 0.5f - air * 0.04f + _lunge * 0.14f, 0);
        _cBody.RotationDegrees = new Vector3(_lunge * 20 + Mathf.Sin(_gait * 2) * 2, 0, (stepping == 0 ? 1 : stepping == 1 ? -1 : 0) * air * 5);
        _strands.Rotation = new Vector3(Mathf.Sin(_gait * 1.3f) * 0.2f, 0, Mathf.Cos(_gait) * 0.15f);
        _stub.Rotation = new Vector3(Mathf.Sin(_gait * 0.7f + ft * 0) * 0.35f + Mathf.Sin(Time.GetTicksMsec() / 400f) * 0.25f, 0, Mathf.Sin(Time.GetTicksMsec() / 650f) * 0.3f);
        for (int i = 0; i < _heads.Count; i++)
            _heads[i].Rotation = _heads[i].Rotation with { Y = _heads[i].Rotation.Y + Mathf.Sin(_gait * 0.5f + i) * 0.004f * ft };
        // IK in the module's frame, then the segments placed in world space
        foreach (var l in _legs)
        {
            var H = Root.ToLocal(_cBody.ToGlobal(l.Hip));
            var F = l.Foot;
            var d = F - H; float len = Mathf.Clamp(d.Length(), 0.05f, LegA + LegB - 0.01f);
            var dir = d.Normalized();
            var up = (Vector3.Up - dir * Vector3.Up.Dot(dir)); up = up.LengthSquared() < 1e-4f ? Vector3.Up : up.Normalized();
            float x = (LegA * LegA - LegB * LegB + len * len) / (2 * len);
            float h = Mathf.Sqrt(Mathf.Max(0, LegA * LegA - x * x));
            var K = H + dir * x + up * h;
            var out_ = new Vector3(F.X - H.X, 0, F.Z - H.Z); out_ = out_.LengthSquared() < 1e-4f ? Vector3.Forward : out_.Normalized();
            Place(l.Upper, H, K, out_);
            Place(l.Lower, K, F, out_);
            l.Hand.GlobalTransform = new Transform3D(Basis.LookingAt(Root.GlobalBasis * out_, Vector3.Up), Root.ToGlobal(F));
        }
    }

    /// <summary>A limb segment (built along -z) from a to b, in module-local points.</summary>
    void Place(Node3D seg, Vector3 a, Vector3 b, Vector3 outward)
    {
        var wa = Root.ToGlobal(a); var wb = Root.ToGlobal(b);
        var dir = wb - wa; if (dir.LengthSquared() < 1e-6f) return;
        var upHint = Root.GlobalBasis * outward;
        if (Mathf.Abs(dir.Normalized().Dot(upHint)) > 0.98f) upHint = Vector3.Up;
        seg.GlobalTransform = new Transform3D(Basis.LookingAt(dir, upHint), wa);
    }

    /// <summary>Hunting the player round the vault: it steers round tables and props (a sphere swept ahead of it,
    /// fanning out until it finds a free line) and stays inside the vault's walls.</summary>
    Vector3 _lastKnown, _roam;
    float _memT, _roamT;

    /// <summary>A clear line from its heads to the player's eyes, and the player not straight behind it.</summary>
    bool CanSee(Vector3 at, Vector3 plw)
    {
        var fwd = -_crawler!.Basis.Z; var to = (plw - at) with { Y = 0 };
        if (to.LengthSquared() > 1e-4f && fwd.Dot(to.Normalized()) < -0.5f) return false;
        var from = W(at + Vector3.Up * 0.85f);
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, Player.Camera.GlobalPosition, 1 | DoorNode.DoorLayer));
        return hit.Count == 0;
    }

    void TickCrawler(float ft)
    {
        if (_crawler == null) return;
        var at = _crawler.Position;
        float moved = 0;
        _moveDir = Vector3.Zero;
        // the vault door left open (or the thing already through it): it gets out and hunts the player through the
        // module and beyond, routing through open doors like an NPC (user 2026-12-14)
        bool free = !_walkDemo && (_vaultDoor.Open || _vaultDoor.OpenState > 30 || at.Z < VaultZ - 0.2f);
        // its senses (user 2026-12-14: "always knows where the player is"): it sees down a clear line within 14 m
        // (its faces look most ways, not straight back), hears running within 9 m and walking within 4.5 m, and feels
        // anyone right up against it; it goes to where it last noticed you and searches there ~8 s, then roams
        var plw = PlayerLocal;
        bool alive = Player.KillTimer >= 0;
        float pd = new Vector2(plw.X - at.X, plw.Z - at.Z).Length();
        bool reachable = free || plw.Z > VaultZ + 0.3f && PlayerInside;
        bool walking = Player.CurrSpeed > 0.001f && !Player.Crouch;
        bool sprinting = walking && Player.SprintHeld;
        bool noticed = alive && reachable && (pd < 2.2f || pd < 14 && CanSee(at, plw) || sprinting && pd < 9 || walking && pd < 4.5f);
        if (noticed) { _lastKnown = plw; _memT = 70 * 8; } else _memT -= ft;
        bool tracking = alive && reachable && _memT > 0;
        if (!tracking && (_roamT -= ft) <= 0)
        {
            _roamT = 70 * (3 + (float)Rng.NextDouble() * 4);
            var r0 = at + new Vector3((float)Rng.NextDouble() * 6 - 3, 0, (float)Rng.NextDouble() * 6 - 3);
            if (!free) { r0.X = Mathf.Clamp(r0.X, -Width / 2 + 0.8f, Width / 2 - 0.8f); r0.Z = Mathf.Clamp(r0.Z, VaultZ + 0.8f, Depth - 0.8f); }
            _roam = r0;
        }
        var pl = _walkDemo ? new Vector3(Mathf.Sin(Time.GetTicksMsec() / 4000f) * 3f, 0, Depth - 1.2f) : tracking ? _lastKnown : _roam;
        var d = pl - at; d.Y = 0;
        float pace = tracking || _walkDemo ? 1f : 0.45f;
        bool atPlayer = alive && pd < 1.3f && noticed;   // its body stops it ~1 m off you: reach from there
        if (true)
        {
            if (!atPlayer && d.Length() > (tracking ? 0.6f : 0.4f) || _walkDemo)
            {
                var want = d.Normalized();
                if (free)
                {
                    var wAt = W(at);
                    var nw = _cWalk.Advance(A, wAt, Via(wAt, W(pl), (VaultZ, 2.4f)), 0.5f, ft);
                    var wd = L(nw) - at; wd.Y = 0;
                    if (wd.LengthSquared() > 1e-6f) want = wd.Normalized();
                }
                var space = Root.GetWorld3D().DirectSpaceState;
                var shape = new SphereShape3D { Radius = 0.45f };
                Vector3 best = Vector3.Zero; float bestFree = 0;
                foreach (float ang in new[] { 0f, 30, -30, 60, -60, 90, -90, 125, -125 })
                {
                    var dir = want.Rotated(Vector3.Up, Mathf.DegToRad(ang));
                    var q = new PhysicsShapeQueryParameters3D { Shape = shape, CollisionMask = 1 | DoorNode.DoorLayer, Transform = new Transform3D(Basis.Identity, W(at + Vector3.Up * 0.55f)), Motion = Root.GlobalBasis * dir * 0.9f };
                    var r = space.CastMotion(q);
                    float fr = r.Length > 0 ? r[0] : 1;
                    if (fr > 0.97f) { best = dir; bestFree = fr; break; }
                    if (fr > bestFree + 0.05f) { best = dir; bestFree = fr; }
                }
                if (bestFree > 0.05f)
                {
                    var step = best * Mathf.Min(0.85f * pace / 70 * ft, 0.9f * bestFree);
                    // the step itself, swept: never into a prop
                    var q2 = new PhysicsShapeQueryParameters3D { Shape = shape, CollisionMask = 1 | DoorNode.DoorLayer, Transform = new Transform3D(Basis.Identity, W(at + Vector3.Up * 0.55f)), Motion = Root.GlobalBasis * step };
                    var r2 = space.CastMotion(q2);
                    step *= r2.Length > 0 ? r2[0] : 1;
                    var n = at + step;
                    if (!free) { n.X = Mathf.Clamp(n.X, -Width / 2 + 0.7f, Width / 2 - 0.7f); n.Z = Mathf.Clamp(n.Z, VaultZ + 0.7f, Depth - 0.7f); }
                    moved = n.DistanceTo(at);
                    _moveDir = moved > 1e-4f ? (n - at).Normalized() : Vector3.Zero;
                    _crawler.Position = n with { Y = 0 };
                    float yaw = Mathf.Atan2(-best.X, -best.Z);
                    _crawler.Rotation = new Vector3(0, Mathf.LerpAngle(_crawler.Rotation.Y, yaw, Mathf.Min(1, 0.08f * ft)), 0);
                }
            }
            else if (atPlayer)
            {
                var dp = plw - at;
                _crawler.Rotation = new Vector3(0, Mathf.LerpAngle(_crawler.Rotation.Y, Mathf.Atan2(-dp.X, -dp.Z), Mathf.Min(1, 0.1f * ft)), 0);
                if ((_crawlerHitT -= ft) <= 0)
                {
                    _crawlerHitT = 70 * 1.1f; _lunge = 1;
                    Player.Injuries += 0.35f; Player.Bloodloss += 4;
                    Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Damage{Rng.Next(1, 10)}.ogg");
                    if (Player.Injuries > 5) Player.Kill("Subject D-9341 torn apart and partially absorbed by an amalgamated flesh entity in SCP-065's vault.");
                }
            }
        }
        AnimateCrawler(moved, ft);
        CrawlerSounds(ft, moved > 1e-4f);
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "frag065") return false;
        Say(_mut > Fatal * 0.5f ? "The fragment pulses in your hand. You can feel your bones answering it." : "A fragment of a stone Kokopelli figurine. While you hold it your cuts close almost as you watch. Something else is changing too.", 5);
        return true;
    }

    public override string[] Afflictions => new[] { "_mut", "_warp" };   // kept by a save

    public override string Describe() => $"mut {_mut / Fatal:0.00} warp {_warp / 70:0}s carrying {CarriedCount} near {NearExposure():0.0} crawler {(_crawler != null ? _crawler.Position.ToString("0.0") : "-")} mem {_memT / 70:0.0} scan {_scanning}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "zone": Player.Teleport(W(TrayAt + new Vector3(0, 1.4f, -1.2f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "crawler": _corpseT = 70 * 11.9f; Player.Teleport(W(new Vector3(2.4f, 1.4f, VaultZ + 1.2f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "carry": TakeFragment(); Player.Injuries = 2; Player.Bloodloss = 40; break;
            case "crawlout": _corpseT = 70 * 11.9f; _vaultDoor.Open = true; Player.Teleport(W(new Vector3(-2.0f, 1.4f, 2.0f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "crawlwalk": _corpseT = 70 * 11.9f; _walkDemo = true; break;
            case "carry3": TakeFragment(); TakeFragment(); TakeFragment(); Player.Injuries = 2; Player.Bloodloss = 40; break;
            case "scan": _mut = 70 * 30; Player.Teleport(W(ScannerAt + new Vector3(0.9f, 1.4f, 0.9f)), 0); Root.GetTree().CreateTimer(0.5).Timeout += Scan; break;
        }
        GD.Print($"[065] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-065

Object Class: Euclid

Special Containment Procedures: The recovered fragments of SCP-065-1 are kept on a sealed tray in the SCP-065 vault. A circle of radius 2.4 m round the tray (the ""Red Zone"") is marked on the floor; no personnel are to enter it without approval from two (2) Level 3 staff, and then for no more than 30 seconds. No biological material, living or dead, is to be left in the vault. All personnel leaving the vault pass through the screening room.

Description: SCP-065 is a phenomenon of uncontrolled biological mutation centred on SCP-065-1, a stone Kokopelli figurine shattered during recovery. Organic matter within the affected area mutates rapidly and unpredictably; organisms exposed for long enough fuse with other organic matter nearby. Dead tissue left within the area has been observed to reanimate as an amalgamated, mobile mass.

Exposed subjects report visual distortion and altered hearing which persist for some time after exposure. Growths detected early can be arrested; see screening protocol 065-S.

Fragments removed from the tray continue to act on their carrier: wounds heal at many times the normal rate, while mutation proceeds.";

    const string Note = @"[A note, smudged with blood]

Went in for the sample, 20 seconds, the way we drilled it. My watch says I was in there for 20 seconds. My arm says something else.

I can't feel the fingers on my left hand, I can feel too many of them.

If you find me inside the line: DO NOT leave me in the line.";
}
