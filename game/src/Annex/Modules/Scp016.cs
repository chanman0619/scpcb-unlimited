using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using System.Linq;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-016 "Sentient Microorganism" (Dr Clef). An HCZ cold lab: the front lab (MOPP lockers, the
/// Code Sigma panel, the duty desk with a camera feed of the cold room), a decon airlock with
/// showers, and the 5 m cold room where the sample sits in a sealed cube on a pedestal (cracked by
/// the breach). Infection is by blood contact: touching the dish, or being in the cold room while
/// bleeding, unless suited. A suit that touched the dish is contaminated until it is showered in
/// the airlock; taking it off before that infects you. Stages: cold symptoms, coughing blood,
/// bleeding from everywhere, death. Stress (sprinting hard, low stamina, bad sanity) sets off one
/// mutation fitted to where you are, which costs you and speeds the disease. Code Sigma seals the
/// airlock and sends a guard who shoots the infected on sight. SCP-500 and SCP-006 cure it.
/// </summary>
public sealed class Scp016 : AnnexModule
{
    public override string Number => "016";
    public override string ObjectClass => "Keter";
    public override string Title => "Sentient Microorganism";
    public override string Zone => "HCZ";
    public override float Width => 14f;
    public override float Depth => 14f;
    public override int EntranceKey => 4; // Keter; the procedures restrict it to Level 4 staff

    const float H = 3.4f;
    const float LabEnd = 7f, LockEnd = 9.5f; // lab z 0..7, airlock 7..9.5, cold room 9.5..14
    static readonly Vector3 CubeAt = new(0, 1.156f, 11.9f); // the cube stands on the pedestal top (0.85)

    DoorNode _inner = null!, _outer = null!;
    float _inf = -1;              // ticks since infection (-1 = clean)
    float _coughT, _showerT, _sigma, _sigmaBeep, _stress;
    bool _suitDirty, _wasSuited, _mutated;
    string _mutation = "";
    NpcHuman? _sigmaGuard;
    GpuParticles3D? _shower;

    public override float? PhotoFov => 45;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.6f, 0, 10.0f), CubeAt);

    public override void Build()
    {
        AnnexEffects.Contagions.Add(new("016", AnnexEffects.Colour016, () => _inf < 0 ? 0 : _inf > 70 * 90 ? 1 : 0.3f, () => _inf < 0 ? 0 : Mathf.Clamp(_inf / (70 * 330f), 0, 1)));   // the biohazard debuff
        _live = this;
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.98f, 0.95f), 1.4f, 10);
        Kit.Light(new Vector3(-4, H - 0.15f, 5.2f), new Color(1f, 0.98f, 0.95f), 0.9f, 7);

        // the airlock: full-width walls at z 7 and 9.5, a 3 m wide passage between them
        Partition(new Vector3(-hw, 0, LabEnd), new Vector3(hw, 0, LabEnd), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Partition(new Vector3(-hw, 0, LockEnd), new Vector3(hw, 0, LockEnd), H, wall,
            new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 2.4f, 2.6f, 1.0f, 2.2f, true));
        Partition(new Vector3(-1.6f, 0, LabEnd + WallT / 2), new Vector3(-1.6f, 0, LockEnd - WallT / 2), H, wall);
        Partition(new Vector3(1.6f, 0, LockEnd - WallT / 2), new Vector3(1.6f, 0, LabEnd + WallT / 2), H, wall);
        _outer = Door(new Vector3(0, 0, LabEnd), 0, keycard: 4);
        _inner = Door(new Vector3(0, 0, LockEnd), 0);
        Kit.Light(new Vector3(0, H - 0.15f, (LabEnd + LockEnd) / 2), new Color(0.85f, 1f, 0.9f), 0.8f, 4);
        var chrome = AnnexMesh.Solid(new Color(0.75f, 0.77f, 0.8f), 0.3f, 0.8f);
        foreach (float sx in new[] { -0.6f, 0.6f })
        {
            AnnexMesh.Cyl(Root, new Vector3(sx, H - 0.25f, (LabEnd + LockEnd) / 2), 0.09f, 0.04f, chrome, null, 16);
            AnnexMesh.Cyl(Root, new Vector3(sx, H - 0.12f, (LabEnd + LockEnd) / 2), 0.015f, 0.22f, chrome, null, 8);
        }
        var grate = AnnexMesh.Tex("grate.png", 1f, 0.6f, 0.6f);
        Kit.Box(new Vector3(0, 0.02f, (LabEnd + LockEnd) / 2), new Vector3(2.9f, 0.02f, 2.1f), grate, 1f, false); // 1 cm clear of the floor
        Kit.Plate("DECONTAMINATION\nSTAND UNDER SHOWER", new Vector3(-1.6f + WallT / 2 + 0.004f, 1.8f, (LabEnd + LockEnd) / 2), 90, 0.55f, AnnexPlates.Style.Caution);
        Kit.Plate("BIOHAZARD\nMOPP LEVEL 4 BEYOND\nTHIS POINT", new Vector3(-2.3f, 1.7f, LabEnd - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Danger);

        // the cold room: blue light, frost, the pedestal and its cube
        Kit.Light(new Vector3(0, H - 0.15f, 11.9f), new Color(0.7f, 0.85f, 1f), 1.5f, 9);
        Kit.Light(new Vector3(-4.5f, H - 0.15f, 12f), new Color(0.7f, 0.85f, 1f), 0.8f, 6);
        var frost = AnnexMesh.Tex("ice.png", 1f, 0.3f, 0.2f, new Color(1, 1, 1, 0.55f), true);
        // drawn before every other see-through thing (it's one big sheet: sorted by its centre it
        // would draw over the blood decals beyond it)
        if (frost is BaseMaterial3D fm) fm.RenderPriority = -10;
        Kit.Box(new Vector3(0, 0.008f, 11.75f), new Vector3(Width - 0.4f, 0.004f, 4.3f), frost, 3f, false); // a film 6-10 mm over the tiles, under the decals
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.7f);
        AnnexMesh.Cyl(Root, new Vector3(CubeAt.X, 0.4f, CubeAt.Z), 0.32f, 0.8f, steel, null, 20);
        AnnexMesh.Cyl(Root, new Vector3(CubeAt.X, 0.825f, CubeAt.Z), 0.42f, 0.05f, steel, null, 20);
        AnnexMesh.Collide(Root);
        SealedCube(steel);
        var crack = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.3f, 0.3f) }, MaterialOverride = AnnexMeshX.CrackOverlay(), Position = CubeAt + new Vector3(0, -0.05f, -0.23f), RotationDegrees = new Vector3(0, 180, 0) };
        Root.AddChild(crack);
        Click(CubeAt, 1.4f, TouchDish);
        Kit.Plate("SCP-016\nDO NOT HANDLE", new Vector3(CubeAt.X, 0.55f, CubeAt.Z - 0.326f), 180, 0.42f, AnnexPlates.Style.Hazard);
        Corpse(NpcHuman.Kind.ClassD, new Vector3(-3.6f, 0, 12.6f), 70, "D-4127");
        // CB's own blood decals (module-local Blitz coordinates, each a few mm above the last): the pool
        // under D-4127, a spray where he fell, drops back to the pedestal he was clawing at
        void Blood(int id, float x, float y, float z, float size, float alpha = 0.95f)
            => ScpcbD.World.Decals.Spawn(Root, id, ToBlitz(new Vector3(x, y, z)), 90, Rand(0, 359), 0, size, alpha);
        Blood(17, -3.4f, 0.016f, 12.25f, 0.26f);
        Blood(3, -2.6f, 0.024f, 12.9f, 0.2f, 0.85f);
        Blood(2, -0.75f, 0.03f, 11.35f, 0.12f, 0.8f);
        for (int i = 0; i < 5; i++) Blood(15 + i % 2, -2.6f + i * 0.38f, 0.034f + i * 0.004f, 12.0f - i * 0.12f, 0.05f, 0.9f);

        // the lab: lockers, the Sigma panel, the duty desk
        for (int i = 0; i < 3; i++) Model("locker", new Vector3(-hw + 0.35f, 0, 1.3f + i * 0.93f), -90, true);
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.05f, 3.9f));
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.05f, 4.4f));
        Kit.Plate("MOPP GEAR", new Vector3(-hw + 0.006f, 2.25f, 2.35f), 90, 0.5f, AnnexPlates.Style.Steel);
        // Code Sigma: a red button under a hinged cover, on a steel plate
        var panelAt = new Vector3(hw - 0.06f, 1.35f, 5.6f);
        Kit.Box(panelAt, new Vector3(0.06f, 0.5f, 0.4f), steel, 1f, false);
        var btn = Kit.Cylinder(panelAt + new Vector3(-0.05f, 0, 0), 0.06f, 0.04f, AnnexKit.Flat(new Color(0.85f, 0.08f, 0.06f), false, 0.3f), false);
        btn.RotationDegrees = new Vector3(0, 0, 90);
        Kit.Box(panelAt + new Vector3(-0.1f, 0.0f, 0), new Vector3(0.012f, 0.18f, 0.18f), new StandardMaterial3D { AlbedoColor = new Color(1, 0.9f, 0.9f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha }, 1f, false);
        Kit.Plate("CODE SIGMA\nBREACH LOCKDOWN", panelAt + new Vector3(-0.034f, 0.42f, 0), -90, 0.5f, AnnexPlates.Style.Danger);
        Click(panelAt, 1.3f, Sigma, () => _sigma <= 0);
        Model("desk", new Vector3(3.6f, 0, 2.4f), 180, true);
        CamFeed(new Vector3(hw - 0.4f, H - 0.05f, LockEnd + 0.4f), 135, 25, 25, new Vector3(3.6f, 0.78f, 2.15f), 0);
        Doc("Document SCP-016", DocText, new Vector3(3.0f, 0.78f, 2.5f));
        Doc("SCP-016 Incident Log", Incident, new Vector3(4.2f, 0.78f, 2.6f));
        Item("Syringe", "syringe", new Vector3(4.5f, 0.78f, 2.3f));
        Item("SCP-500-01", "scp500", new Vector3(3.7f, 0.78f, 2.25f));   // Keter biohazard chambers keep an SCP-500 pill (user 2026-12-14)

        Loop("SFX\\Ambient\\Zone2\\Ambient2.ogg", new Vector3(0, 2, 11.5f), 10f, -10);
        AnnexEffects.CuredAll += Cure;
    }

    /// <summary>The containment cube, sealed: a steel base tray and a bolted lid with a valve,
    /// rubber gaskets where the glass meets them, a corner post at each edge; the dish of SCP-016
    /// on the tray (nothing coplanar: each part overlaps the next by a few mm).</summary>
    void SealedCube(Material steel)
    {
        float x = CubeAt.X, z = CubeAt.Z;
        var dark = AnnexMesh.Solid(new Color(0.28f, 0.3f, 0.33f), 0.45f, 0.8f);
        var rubber = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.9f);
        Kit.Box(new Vector3(x, 0.873f, z), new Vector3(0.54f, 0.054f, 0.54f), dark, 1f, false);   // base tray 0.846-0.900
        Kit.Box(new Vector3(x, 1.325f, z), new Vector3(0.54f, 0.05f, 0.54f), dark, 1f, false);    // lid 1.300-1.350
        Kit.Box(new Vector3(x, 0.905f, z), new Vector3(0.47f, 0.02f, 0.47f), rubber, 1f, false); // gaskets (0.895-0.915, 1.285-1.315), 5 mm off every other face
        Kit.Box(new Vector3(x, 1.3f, z), new Vector3(0.47f, 0.03f, 0.47f), rubber, 1f, false);
        foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
        {
            Kit.Box(new Vector3(x + sx * 0.236f, 1.1f, z + sz * 0.236f), new Vector3(0.028f, 0.412f, 0.028f), dark, 1f, false);
            AnnexMesh.Cyl(Root, new Vector3(x + sx * 0.235f, 1.352f, z + sz * 0.235f), 0.013f, 0.014f, steel, null, 8); // lid bolts
        }
        AnnexMesh.Cyl(Root, new Vector3(x, 1.375f, z), 0.032f, 0.06f, steel, null, 12);          // valve
        AnnexMesh.Cyl(Root, new Vector3(x, 1.41f, z), 0.06f, 0.012f, AnnexMesh.Solid(new Color(0.7f, 0.08f, 0.06f), 0.5f), null, 12); // its red handwheel
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.88f, 0.95f, 0.34f), Metallic = 0.3f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f };
        Kit.Box(new Vector3(x, 1.0975f, z), new Vector3(0.45f, 0.425f, 0.45f), glass, 1f, false); // 0.885-1.31: its ends inside tray and gasket
        AnnexMesh.Cyl(Root, new Vector3(x, 0.93f, z), 0.09f, 0.018f, new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.95f, 1f, 0.6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha }, null, 20);
        AnnexMesh.Cyl(Root, new Vector3(x, 0.935f, z), 0.075f, 0.014f, AnnexMesh.Solid(new Color(0.45f, 0.05f, 0.05f), 0.5f), null, 20);
    }

    bool Suited => Player.WearingHazmat > 0;
    bool InColdRoom => PlayerInside && PlayerLocal.Z > LockEnd + 0.1f;
    bool InAirlock => PlayerInside && PlayerLocal.Z > LabEnd + 0.1f && PlayerLocal.Z < LockEnd - 0.1f && Mathf.Abs(PlayerLocal.X) < 1.5f;
    bool Bleeding => Player.Bloodloss > 0 || Player.Injuries > 0.4f;

    void TouchDish()
    {
        if (Suited)
        {
            _suitDirty = true;
            Say("You lift the cracked lid with a gloved hand. A film of red slime clings to your glove. The suit is contaminated: shower before you take it off.", 7);
            return;
        }
        Say("You touch the rim of the dish. Something wet and cold soaks into a cut on your finger.", 6);
        Infect();
    }

    static Scp016? _live;
    /// <summary>For other modules (SCP-034's cut): is this person carrying the disease?</summary>
    public static bool Infected(NpcHuman h) => _live != null && _live._cases.ContainsKey(h);
    /// <summary>For other modules: the player catches it.</summary>
    public static void InfectPlayer() => _live?.Infect();

    void Infect()
    {
        if (_inf >= 0) return;
        _inf = 0;
        _coughT = 70 * 25;
    }

    void Cure()
    {
        if (_inf < 0 && !_suitDirty) return;
        if (_inf >= 0) Say("The fever breaks. Whatever was in your blood is gone.", 6);
        _inf = -1; _mutated = false; _mutation = ""; _stress = 0;
        AnnexEffects.SlowFactor = 1;
    }

    void Sigma()
    {
        _sigma = 70 * 40;
        Sfx.Play2D(Root, "SFX\\Interact\\Button.ogg");
        if (PlayerInside || DistTo(Vector3.Zero) < MsgRange) Say("CODE SIGMA. The airlock doors slam shut and lock. \"All personnel: Code Sigma. Infected personnel will be terminated on sight.\"", 7);
        foreach (var d in new[] { _outer, _inner }) { d.Open = false; d.Locked = true; }
        // a guard from the corridor, who knows what to look for
        if (_sigmaGuard == null || !GodotObject.IsInstanceValid(_sigmaGuard) || _sigmaGuard.IsDead)
            { _sigmaGuard = Human(NpcHuman.Kind.Guard, new Vector3(-Width / 2 + 1.5f, 0, 0.9f), 0, "Sigma Guard"); _sigmaGuard.Role = HumanRole.Guard; } // a real guard brain: shoots when PlayerHostile
    }

    public override void Tick(float ft)
    {
        SigmaTick(ft);
        PeopleTick(ft);
    }

    public override string[] PerPlayer => new[] { "_inf", "_wasSuited", "_suitDirty", "_showerT", "_coughT", "_stress", "_mutated", "_mutation" };
    /// <summary>The suit, the cold room, the showers and the disease, for each player (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        var p = Player;
        // the suit
        if (_wasSuited && !Suited && _suitDirty)
        {
            _suitDirty = false;
            Say("You peel off the contaminated suit. Red slime smears across your wrist.", 6);
            Infect();
        }
        _wasSuited = Suited;
        // the cold room: open wounds and the air from the cracked cube
        if (InColdRoom && !Suited && Bleeding && _inf < 0) { Say("Your open wound stings in the cold air of the room.", 5); Infect(); }
        if (InColdRoom) Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, Suited ? 0 : 1);
        // the showers
        if (InAirlock && (_suitDirty || _inf >= 0 && _inf < 70 * 20))
        {
            if (_showerT <= 0) { Sound("SFX\\General\\Hiss.ogg", new Vector3(0, H - 0.3f, (LabEnd + LockEnd) / 2), 6, 0.8f); ShowerFx(true); }
            _showerT += ft;
            if (_showerT > 70 * 4)
            {
                if (_suitDirty) { _suitDirty = false; Say("The spray sluices the slime off the suit. It's clean.", 5); }
                ShowerFx(false); _showerT = 0;
            }
        }
        else if (_showerT > 0) { _showerT = 0; ShowerFx(false); }
        if (_inf < 0) return;
        DiseaseTick(p, ft);
    }

    // ---------------------------------------------------------------- the facility's people
    // (user request 2026-12-09: map-wide, NPCs included) The same disease in anyone: caught by blood
    // contact - the cold room, an infected person coughing blood or bleeding beside them, their body -
    // the same stages, and the guards' Code Sigma answer to anyone visibly sick.

    sealed class Case { public float T, CoughT, DripT; public bool Shot; }
    readonly System.Collections.Generic.Dictionary<NpcHuman, Case> _cases = new();
    float _contactT = 35, _zeroT = 70 * 20;
    bool _zeroDone;
    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;

    void InfectNpc(NpcHuman h, string how)
    {
        if (h.IsDead || _cases.ContainsKey(h)) return;
        _cases[h] = new Case { CoughT = 70 * Rnd(20, 40) };
        if (PopLog) GD.Print($"[016] {h.Name} infected ({how})");
    }

    /// <summary>Stage of a case by seconds in: 0 a cold, 1 coughing blood (from 90 s), 2 bleeding out (200 s).</summary>
    static int Stage(float t) => t > 70 * 200 ? 2 : t > 70 * 90 ? 1 : 0;

    static readonly bool NoZero = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--escortcp"));   // the escort test's one scientist was shot for it
    void PeopleTick(float ft)
    {
        // patient zero: at the breach, someone who worked the lab may already carry it
        if (!_zeroDone && (_zeroT -= ft) <= 0)
        {
            _zeroDone = true;
            if (Rand(0, 1) == 0 && !NoZero)
            {
                var near = NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && h.Autonomous && !h.IsDead && h.Role != HumanRole.Guard)
                    .OrderBy(h => h.GlobalPosition.DistanceTo(W(Vector3.Zero))).FirstOrDefault();
                if (near != null && near.GlobalPosition.DistanceTo(W(Vector3.Zero)) < 120) { InfectNpc(near, "exposed in the breach"); _cases[near].T = 70 * 40; }
            }
        }
        // the course of each case
        foreach (var (h, c) in _cases.ToList())
        {
            if (!GodotObject.IsInstanceValid(h)) { _cases.Remove(h); continue; }
            if (h.IsDead) continue;
            if (!Scp032.Wards(h.GlobalPosition)) c.T += ft;
            int st = Stage(c.T);
            if ((c.CoughT -= ft) <= 0)
            {
                c.CoughT = 70 * Rnd(10, 22) / (st > 0 ? 2 : 1);
                Sfx.Play3D(h, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 6, 0.7f);
            }
            if (st >= 1 && (c.DripT -= ft) <= 0)
            {
                c.DripT = 70 * (st == 2 ? Rnd(1.5f, 3) : Rnd(6, 12));
                ScpcbD.World.Decals.SpawnOnFloor(h, Rand(15, 16), h.GlobalPosition + new Vector3(Rnd(-0.2f, 0.2f), 0, Rnd(-0.2f, 0.2f)), 0.05f + Rnd(0, 0.08f));
            }
            if (st == 2) h.Hurt(0.011f * ft, false); // ~130 s from the bleeding to death
            if (h.IsDead && PopLog) GD.Print($"[016] {h.Name} died of SCP-016");
        }
        if ((_contactT -= ft) > 0) return;
        _contactT = 35;
        var people = NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && h.Visible && h.IsInsideTree()).ToList();
        // the cold room, unsuited
        foreach (var h in people)
        {
            if (h.IsDead) continue;
            var l = L(h.GlobalPosition);
            if (InsideLocal(l) && l.Z > LockEnd + 0.1f) InfectNpc(h, "the cold room");
        }
        // blood contact: carriers coughing blood or bleeding (and their bodies) pass it to anyone pressed close
        bool playerCarrier = _inf > 70 * 90 && Player.KillTimer >= 0;
        foreach (var (h, c) in _cases.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || (!h.IsDead && Stage(c.T) < 1)) continue;
            float reach = h.IsDead ? 0.9f : 1.1f;
            foreach (var o in people)
            {
                if (o == h || o.IsDead || _cases.ContainsKey(o)) continue;
                if (o.GlobalPosition.DistanceTo(h.GlobalPosition) < reach && Rand(0, 6) == 0) InfectNpc(o, $"contact with {h.Name}");
            }
            if (_inf < 0 && Player.KillTimer >= 0 && !Suited && Player.GlobalPosition.DistanceTo(h.GlobalPosition) < reach && Rand(0, 6) == 0)
            {
                Say(h.IsDead ? "You brush against the body. Its blood is on your hands, in a scratch." : $"{Cap(h.Described)} coughs right in your face. There's blood in it.", 5);
                Infect();
            }
        }
        if (playerCarrier)
            foreach (var o in people)
                if (!o.IsDead && !_cases.ContainsKey(o) && o.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.1f && Rand(0, 6) == 0) InfectNpc(o, "contact with the player");
        // Code Sigma, informally: a guard who sees someone coughing blood shoots them
        foreach (var (h, c) in _cases)
        {
            if (c.Shot || h.IsDead || !GodotObject.IsInstanceValid(h) || Stage(c.T) < 1) continue;
            var g = people.Where(x => x.Role == HumanRole.Guard && !x.IsDead && x != h && x.GlobalPosition.DistanceTo(h.GlobalPosition) < (_sigma > 0 ? 25 : 10))
                .OrderBy(x => x.GlobalPosition.DistanceTo(h.GlobalPosition)).FirstOrDefault();
            if (g == null) continue;
            c.Shot = true;
            g.ShootAt(h);
            if (PopLog) GD.Print($"[016] {g.Name} opens fire on infected {h.Name}");
            if (Player.GlobalPosition.DistanceTo(g.GlobalPosition) < 6) Say("A guard shouts: \"That one's bleeding from the eyes - Code Sigma! Put them down!\"", 4);
        }
    }

    void ShowerFx(bool on)
    {
        if (_shower == null)
        {
            _shower = new GpuParticles3D
            {
                Amount = 300, Lifetime = 0.6f, Position = new Vector3(0, H - 0.3f, (LabEnd + LockEnd) / 2),
                ProcessMaterial = new ParticleProcessMaterial { Direction = Vector3.Down, Spread = 25, InitialVelocityMin = 3, InitialVelocityMax = 5, Gravity = new Vector3(0, -9.8f, 0), EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.7f, 0.05f, 0.2f) },
                DrawPass1 = new BoxMesh { Size = new Vector3(0.008f, 0.08f, 0.008f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 1f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } },
            };
            Root.AddChild(_shower);
        }
        _shower.Emitting = on;
    }

    void SigmaTick(float ft)
    {
        if (_sigma <= 0) return;
        _sigma -= ft;
        A.Ui.Tint(new Color(0.6f, 0, 0, 0.12f + 0.08f * Mathf.Sin(_sigma * 0.15f)));
        if ((_sigmaBeep -= ft) <= 0) { _sigmaBeep = 70 * 3; Sound("SFX\\Alarm\\Alarm3.ogg", new Vector3(0, H - 0.3f, 3), 14, 0.7f); }
        // infected on sight
        if (_inf >= 70 * 10 && _sigmaGuard != null && GodotObject.IsInstanceValid(_sigmaGuard) && !_sigmaGuard.IsDead)
            NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 5);
        if (_sigma <= 0)
        {
            foreach (var d in new[] { _outer, _inner }) d.Locked = false;
            if (PlayerInside || DistTo(Vector3.Zero) < MsgRange) Say("Code Sigma lifted. The airlock doors unlock.", 5);
        }
    }

    void DiseaseTick(PlayerController p, float ft)
    {
        // stress: hard sprinting, empty stamina, a fraying mind; it sets off one mutation
        bool sprint = p.SprintHeld && p.CurrSpeed > 0.01f;
        _stress = Mathf.Max(0, _stress + ((sprint ? 1f : 0) + (p.Stamina < 15 ? 1 : 0) + (p.Sanity < -200 ? 1 : 0) - 0.3f) * ft);
        if (!_mutated && _inf > 70 * 30 && _stress > 70 * 6) Mutate();
        float rate = _mutated ? 1.6f : 1f;
        if (!Scp032.Wards(Player.GlobalPosition)) _inf += ft * rate; // SCP-032 near: the infection pauses
        float s = _inf / 70f; // seconds in
        if ((_coughT -= ft) <= 0)
        {
            _coughT = 70 * Rnd(12, 25) / (s > 90 ? 2 : 1);
            Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 0.8f);
            p.CameraShake = Mathf.Max(p.CameraShake, 2);
            if (s > 90) { p.Bloodloss += 2; Say(s > 200 ? "You cough up a mouthful of blood. There is blood in your eyes, your ears, under your nails." : "You cough into your hand. It comes away red.", 4); }
            else if (s > 20) Say("Your throat is sore and you're shivering. A cold, maybe.", 4);
        }
        if (s > 200)
        {
            p.Bloodloss += 0.012f * ft;
            A.Ui.Vignette(new Color(0.5f, 0, 0), Mathf.Clamp((s - 200) / 120f, 0, 0.8f));
            if (Rand(0, 70 * 40) == 0) { Drinks.VomitTimer = Mathf.Max(Drinks.VomitTimer, 1); Say("You double over and vomit blood.", 4); }
        }
        switch (_mutation)
        {
            case "cold": AnnexEffects.SpeedThisTick(0.75f); break;
            case "sprint": p.Stamina = 100; p.Bloodloss += 0.004f * ft; break;
            case "gas": if (Rand(0, 70 * 30) == 0) { p.Stamina = 0; p.CameraShake = 6; Say("Your throat locks shut. For a long moment you can't breathe at all.", 4); } break;
        }
        if (s > 330 && p.KillTimer >= 0)
            p.KillAs(DeathKind.Bleed, null, "Subject D-9341 found dead near the SCP-016 containment lab. The body was bleeding from every orifice and had begun to liquefy. Body incinerated under Code Sigma procedures. All personnel who came into contact with the subject have been quarantined.");
    }

    void Mutate()
    {
        _mutated = true;
        if (InColdRoom || PlayerLocal.Z > LabEnd && PlayerInside) { _mutation = "cold"; Say("Your skin thickens and greys. You can't feel the cold any more - but your joints have gone stiff.", 7); }
        else if (Player.WearingGasMask > 0 || Player.WearingHazmat > 0) { _mutation = "gas"; Say("Something changes in your lungs. The air through the filter tastes of nothing now - but your throat keeps closing up.", 7); }
        else { _mutation = "sprint"; Say("Your heart hammers and doesn't slow. You could run forever - but the blood won't stop seeping from your pores.", 7); }
    }

    public override string[] Afflictions => new[] { "_inf" };   // kept by a save

    public override string Describe() => _inf < 0 ? $"clean{(_suitDirty ? ", suit DIRTY" : "")}{(_sigma > 0 ? ", SIGMA" : "")}" :
        $"infected {_inf / 70:0}s{(_mutated ? " mut " + _mutation : "")} blood {Player.Bloodloss:0} stress {_stress / 70:0.0}{(_sigma > 0 ? ", SIGMA" : "")}";

    public override void Test(string arg)
    {
        if (arg == "npc")
        {
            var h = NpcHuman.All.Where(x => GodotObject.IsInstanceValid(x) && x.Autonomous && !x.IsDead).OrderBy(x => x.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault();
            if (h != null) { InfectNpc(h, "test"); _cases[h].T = 70 * 95; }
            return;
        }
        switch (arg)
        {
            case "touch": TouchDish(); break;
            case "late": Infect(); _inf = 70 * 210; break;
            case "sigma": Infect(); _inf = 70 * 20; Sigma(); break;
            case "cure": Infect(); _inf = 70 * 100; Cure(); break;
            case "mutate": Infect(); _inf = 70 * 40; Mutate(); break;
        }
    }

    const string DocText = @"Item #: SCP-016

Object Class: Keter

Special Containment Procedures: Samples of SCP-016 are to be kept in sealed containers at or below -20 C in the HCZ cold laboratory. Only personnel of Level 4 clearance may handle them, and only in full MOPP gear. All personnel leaving the cold room are to pass through the decontamination airlock. Any breach of containment is to be met with Code Sigma: the laboratory is sealed and all infected personnel are terminated and incinerated.

Description: SCP-016 is a microorganism, transmitted by blood contact, which inserts its own material into the host's cells. Early symptoms resemble the common cold. These are followed by coughing blood and then by bleeding from all orifices; death follows within days, compressed to minutes in at least one documented case.

Under stress, infected hosts have shown sudden mutations suited to their surroundings: resistance to cold, to exhaustion, to toxic gas. The mutations carry heavy costs and none has been observed to save its host. SCP-016 appears to direct these changes, and to be learning from them.

Treatment: none known. [DATA EXPUNGED] Note from O5-[REDACTED]: ""Test the pill from 500 and the water from 006. Quietly.""";

    const string Incident = @"INCIDENT LOG - COLD LAB, HCZ

0412  Tremor. Cold room cube cracked along the north face.
0414  D-4127 sent in to inspect, in a torn suit. Cut his hand on the lid.
0420  D-4127 complaining of a cold.
0431  D-4127 coughing blood. Refused to leave the cold room. Says he ""can't feel the cold anymore"".
0438  D-4127's movements stiff. Skin grey. Stopped responding.
0441  Code Sigma considered. Not called - no one left to call it.

Reminder: SUIT UP. SHOWER OUT. If you touch that dish with a bare hand, or go in there bleeding, you are already dead. Press the panel and wait for the guard.";

    static string Cap(string t) => t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t[1..];
}
