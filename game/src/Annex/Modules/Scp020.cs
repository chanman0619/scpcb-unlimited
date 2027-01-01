using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using System.Linq;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-020 "Unseen Mold" (Aelanna). HCZ Biological Research Area-12: an airlock with a decon
/// shower, BSL-5 suit lockers and the sealed-camera monitor bank; beyond it, the lab with the two
/// cultivation chambers (robot feeder arms, seals broken by the breach) and the hot, steamy office
/// of an infected scientist. The mold can't be seen by eye - only on camera, where it shows as
/// fuzzy grey-green growth: on the chambers, the walls, the office, and the scientist's face.
/// In the lab without a suit (a gas mask only slows it) your spore level climbs: a warm tint, then
/// sweating, then collapse and death. The airlock readout measures you; the decon shower clears an
/// early dose; past that only SCP-500 or SCP-006. The scientist greets you and asks you in. Linger
/// in his office or turn your back on him and he comes at you with a knife.
/// </summary>
public sealed class Scp020 : AnnexModule
{
    public override string Number => "020";
    public override string ObjectClass => "Keter";
    public override string Title => "Unseen Mold";
    public override string Zone => "HCZ";
    public override float Width => 14f;
    public override float Depth => 14f;
    public override int EntranceKey => 4; // Keter (Euclid in some versions): BRA-12 is Level 4

    /// <summary>Render layer the mold lives on: cameras see it, the player's eyes don't.</summary>
    public const uint MoldLayer = 1u << 17;
    const float H = 3.4f;
    const float Lock = 3.2f;               // airlock z 0..3.2, lab beyond
    static readonly Rect2 Office = new(2.2f, 8.4f, 4.8f, 5.6f); // x 2.2..7, z 8.4..14
    static readonly Vector3 SciAt = new(4.6f, 0, 12.3f);

    float _spores, _showerT, _cough, _sayT, _office, _backT;
    int _said = -1;
    NpcHuman _sci = null!;
    bool _hostile;
    Label3D _meter = null!;
    readonly List<Node3D> _arms = new();
    float _armT;
    GpuParticles3D? _shower;

    public override float? PhotoFov => 50;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.5f, 0, 4.2f), new Vector3(-3.8f, 1.2f, 9.5f));

    public override void Build()
    {
        AnnexEffects.Contagions.Add(new("020", AnnexEffects.Colour020, () => _spores <= 0 ? 0 : _spores > 50 ? 1 : 0.3f, () => Mathf.Clamp(_spores / 100f, 0, 1)));   // the biohazard debuff
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        // the airlock wall, and the office walls
        Partition(new Vector3(-hw, 0, Lock), new Vector3(hw, 0, Lock), H, wall,
            new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, Lock), 0, keycard: 4);
        Partition(new Vector3(Office.Position.X, 0, Depth), new Vector3(Office.Position.X, 0, Office.Position.Y), H, wall,
            new AnnexKit.Hole(Depth - 10.8f - 0.75f, 1.5f, 0, 2.3f));
        Partition(new Vector3(Office.Position.X, 0, Office.Position.Y), new Vector3(hw, 0, Office.Position.Y), H, wall);
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(0.9f, 1f, 0.95f), 1.1f, 7);
        Kit.Light(new Vector3(-3, H - 0.15f, 6.5f), new Color(1f, 1f, 0.98f), 1.3f, 9);
        Kit.Light(new Vector3(-1, H - 0.15f, 11.5f), new Color(1f, 1f, 0.98f), 1.1f, 8);
        Kit.Light(new Vector3(4.6f, H - 0.15f, 11.2f), new Color(1f, 0.75f, 0.5f), 1.2f, 6); // the office: warm

        // airlock: suit lockers, the decon shower, the spore readout, the monitor bank
        for (int i = 0; i < 3; i++) Model("locker", new Vector3(-hw + 0.35f, 0, 0.6f + i * 0.93f), -90, true); // 0.92 m wide: no shared faces
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.95f, 0.05f, 2.2f));
        Item("Gas Mask", "gasmask", new Vector3(-hw + 1.0f, 0.05f, 1.5f));
        Kit.Plate("BSL-5 SUITS", new Vector3(-hw + 0.006f, 2.25f, 1.65f), 90, 0.45f, AnnexPlates.Style.Steel);
        var chrome = AnnexMesh.Solid(new Color(0.75f, 0.77f, 0.8f), 0.3f, 0.8f);
        AnnexMesh.Cyl(Root, new Vector3(-3.2f, H - 0.25f, 1.6f), 0.12f, 0.04f, chrome, null, 16);
        AnnexMesh.Cyl(Root, new Vector3(-3.2f, H - 0.12f, 1.6f), 0.015f, 0.22f, chrome, null, 8);
        Kit.Box(new Vector3(-3.2f, 0.02f, 1.6f), new Vector3(1.4f, 0.02f, 1.4f), AnnexMesh.Tex("grate.png", 1f, 0.6f, 0.6f), 1f, false);
        Kit.Plate("DECON SHOWER", new Vector3(-3.2f, 2.5f, Lock - WallT / 2 - 0.004f), 180, 0.45f, AnnexPlates.Style.Caution);
        _meter = Kit.Readout(new Vector3(-2.05f, 1.7f, Lock - WallT / 2 - 0.02f), 180, 0.9f, 0.3f, new Color(0.5f, 1f, 0.6f), 36);
        Kit.Plate("SPORE COUNT\n(STAND HERE)", new Vector3(-2.05f, 2.15f, Lock - WallT / 2 - 0.004f), 180, 0.42f, AnnexPlates.Style.Steel);
        Model("desk", new Vector3(3.4f, 0, 1.0f), 180, true);   // knee side to the room, not the wall (user 2026-12-11)
        Doc("Document SCP-020", DocText, new Vector3(2.85f, 0.78f, 1.22f));
        Doc("BRA-12 Notice", Notice, new Vector3(3.95f, 0.78f, 1.2f));
        // the sealed-camera bank: the chambers, and the office
        CamFeed(new Vector3(-hw + 0.4f, H + CamFlush, Lock + 0.5f), 200, 22, 20, new Vector3(3.012f, 0.78f, 0.82f), 0, 6);
        CamFeed(new Vector3(hw - 0.35f, H + CamFlush, Office.Position.Y + 0.35f), 150, 28, 15, new Vector3(3.788f, 0.78f, 0.82f), 0, 6);
        Kit.Plate("BRA-12 CAMERAS", new Vector3(3.4f, 1.7f, WallT + 0.004f), 0, 0.5f, AnnexPlates.Style.Black);

        // the cultivation chambers: sealed glass boxes on plinths, robot feeder arms, broken seals
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.92f, 0.95f, 0.25f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.7f);
        for (int i = 0; i < 2; i++)
        {
            var c = new Vector3(-4.6f, 0, 6.2f + i * 4.2f);
            Kit.Box(c + new Vector3(0, 0.4f, 0), new Vector3(3.0f, 0.8f, 2.6f), steel, 1f, true);
            Kit.Box(c + new Vector3(0, 1.86f, 0), new Vector3(2.9f, 2.1f, 2.5f), glass, 1f, true); // 1 cm above the plinth
            var crack = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.1f, 1.1f) }, MaterialOverride = AnnexMeshX.CrackOverlay(), Position = c + new Vector3(1.457f, 1.6f, 0.3f), RotationDegrees = new Vector3(0, 90, 0) };
            Root.AddChild(crack);
            Kit.Box(c + new Vector3(0, 0.834f, 0), new Vector3(1.6f, 0.06f, 1.2f), AnnexMesh.Solid(new Color(0.55f, 0.45f, 0.3f), 0.95f), 1f, false); // the growth tray
            // the feeder arm, hanging from the chamber roof
            var arm = new Node3D { Position = c + new Vector3(0, 2.75f, 0) };
            Root.AddChild(arm);
            Kit.Cylinder(new Vector3(0, -0.3f, 0), 0.04f, 0.6f, steel, false, arm);
            Kit.Box(new Vector3(0, -0.62f, 0.1f), new Vector3(0.1f, 0.08f, 0.28f), AnnexMesh.Solid(new Color(0.85f, 0.6f, 0.1f), 0.5f), 1f, false, arm);
            _arms.Add(arm);
            Kit.Plate($"CULTIVATION {i + 1}\nSEAL BREACHED", c + new Vector3(1.506f, 0.55f, 0), 90, 0.5f, AnnexPlates.Style.Danger);
            // the mold inside, all over the tray and up the glass
            Mold(c + new Vector3(0, 0.869f, 0), new Vector2(1.5f, 1.1f), Vector3.Zero);
            Mold(c + new Vector3(1.44f, 1.6f, 0), new Vector2(1.4f, 1.0f), new Vector3(0, 90, 0));
        }
        // ... and spreading: across the lab floor, the walls, round the office door
        Mold(new Vector3(-2.2f, 0.012f, 7.5f), new Vector2(2.5f, 3.5f), new Vector3(-90, 0, 0));
        Mold(new Vector3(-hw + 0.012f, 1.5f, 8.6f), new Vector2(4f, 2.4f), new Vector3(0, 90, 0));
        Mold(new Vector3(Office.Position.X - WallT / 2 - 0.012f, 1.4f, 10.8f), new Vector2(2.6f, 2.6f), new Vector3(0, -90, 0));
        Mold(new Vector3(-1, H - 0.012f, 9), new Vector2(4, 4), new Vector3(90, 0, 0));

        // the office: hot, steamy, mold on every surface
        Model("desk", new Vector3(5.2f, 0, 12.9f), 0, true);   // knee side to the room (user 2026-12-11)
        Mold(new Vector3(hw - 0.012f, 1.5f, 11.2f), new Vector2(5.4f, 2.6f), new Vector3(0, -90, 0));
        Mold(new Vector3(4.6f, 0.012f, 11.2f), new Vector2(4.5f, 5.2f), new Vector3(-90, 0, 0));
        Mold(new Vector3(4.6f, H - 0.012f, 11.2f), new Vector2(4.5f, 5.2f), new Vector3(90, 0, 0));
        // the office's steam: a low haze that swells and thins, thickest near the floor, a fainter
        // layer above it
        AnnexFx.Steam(Root, new Vector3(4.6f, 0.9f, 11.2f), new Vector3(2.1f, 0.7f, 2.4f), 80, 0.085f);
        AnnexFx.Steam(Root, new Vector3(4.6f, 1.9f, 11.2f), new Vector3(2.1f, 0.5f, 2.4f), 35, 0.045f);
        Kit.Plate("DR. A. ROSSI", new Vector3(Office.Position.X - WallT / 2 - 0.004f, 2.45f, 11.55f), -90, 0.4f, AnnexPlates.Style.White);
        Doc("Rossi's Notes", Notes, new Vector3(5.6f, 0.78f, 12.8f));
        Item("SCP-500-01", "scp500", new Vector3(4.9f, 0.78f, 12.95f));   // Keter biohazard chambers keep an SCP-500 pill (user 2026-12-14)
        _sci = Human(NpcHuman.Kind.Clerk, SciAt, 180, "Dr. Rossi");
        _sci.PunchInjury = 0.35f;
        _sci.PunchSound = "SFX\\General\\Slash1.ogg";
        // mold on his face: a mask of it, seen only on camera
        var face = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.13f, Height = 0.26f }, MaterialOverride = MoldMat(), Layers = MoldLayer, Position = new Vector3(0, 1.62f, 0) };
        _sci.AddChild(face);

        Loop("SFX\\Ambient\\Zone2\\Ambient9.ogg", new Vector3(0, 2, 9), 10f, -12);
        AnnexEffects.CuredAll += Cure;
        // the player's eyes never see the mold layer
        if (Player.Camera.CullMask is var m) Player.Camera.CullMask = m & ~MoldLayer;
    }

    static StandardMaterial3D? _moldMat;
    static StandardMaterial3D MoldMat() => _moldMat ??= AnnexMesh.Tex("mold.png", 1f, 1f, 0, null, true);

    void Mold(Vector3 at, Vector2 size, Vector3 rotDeg)
    {
        var q = new MeshInstance3D { Mesh = new QuadMesh { Size = size }, MaterialOverride = MoldMat(), Layers = MoldLayer, Position = at, RotationDegrees = rotDeg, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Root.AddChild(q);
    }

    bool InLab => PlayerInside && PlayerLocal.Z > Lock + 0.1f;
    bool InOffice => PlayerInside && Office.HasPoint(new Vector2(PlayerLocal.X, PlayerLocal.Z));

    void Cure()
    {
        if (_spores <= 0) return;
        _spores = 0;
        Say("The warmth drains out of you. You feel cold, and clear-headed, and very lucky.", 5);
    }

    public override void Tick(float ft)
    {
        SporeSpread(ft);
        _meter.Text = "STAND HERE";   // (whoever stands at it gets their reading: PlayerTick, after this)
        Feeders(ft);
        Scientist(ft);
    }

    public override string[] PerPlayer => new[] { "_spores", "_showerT", "_cough", "_sayT", "_warnedRoom", "_washedT" };
    /// <summary>The spores in each player (co-op: each their own), the shower, the readout.</summary>
    public override void PlayerTick(float ft)
    {
        var p = Player;
        // the spores: a suit keeps them out, a mask only slows them
        if (InLab && p.WearingHazmat == 0)
        {
            float rate = (InOffice ? 2.4f : 1f) * (p.WearingGasMask > 0 ? 0.3f : 1f);
            _spores += rate * ft / 70f * 1.1f; // ~90 s unprotected in the lab
        }
        if (_spores > 0 && !InLab) _spores += 0.08f * ft / 70f * (_spores > 50 ? 1 : 0); // past halfway it grows on its own
        if (_washedT > 0) _washedT -= ft;
        // out in the facility, wherever the spores have spread
        bool breathing = false;
        if (!InLab && p.WearingHazmat == 0 && _spread.Count > 0 && Facility.RoomAt(p.GlobalPosition) is { } pr && _spread.Contains(pr))
        {
            if (_spores <= 0 && !_warnedRoom) { _warnedRoom = true; Say("The air in here is oddly warm and close.", 4); }
            breathing = true;
            if (_washedT <= 0) _spores += (p.WearingGasMask > 0 ? 0.3f : 1f) * 0.35f * ft / 70f * 1.1f;
        }
        // a breath of it clears by itself in clean air; a real dose needs the shower
        if (!InLab && !breathing && _spores > 0 && _spores < 5) _spores = Mathf.Max(0, _spores - 0.25f * ft / 70f);
        Symptoms(p, ft);
        // the shower: an early dose washes off
        bool showering = PlayerInside && new Vector2(PlayerLocal.X + 3.2f, PlayerLocal.Z - 1.6f).Length() < 0.8f;
        if (showering)
        {
            if (_showerT <= 0) { Sound("SFX\\General\\Hiss.ogg", new Vector3(-3.2f, H - 0.3f, 1.6f), 6, 0.8f); ShowerFx(true); }
            _showerT += ft;
            if (_showerT > 70 * 4)
            {
                if (_spores < 50) { _washedT = Washed; _warnedRoom = false; }
                if (_spores > 0 && _spores < 50) { _spores = 0; Say("The decon spray stings. When it stops, the strange warmth is gone.", 5); }
                else if (_spores >= 50) Say("You scrub and scrub. The warmth stays. It's inside you now.", 5);
                _showerT = -70 * 6;
            }
        }
        else if (_showerT != 0) { _showerT = 0; ShowerFx(false); }
        // the readout measures whoever stands at it
        bool atMeter = PlayerInside && new Vector2(PlayerLocal.X + 1.4f, PlayerLocal.Z - (Lock - 0.6f)).Length() < 1.0f;
        if (atMeter) _meter.Text = $"SPORES {_spores:0}%";
    }

    void Symptoms(PlayerController p, float ft)
    {
        if (_spores <= 0) return;
        if (_spores > 20) A.Ui.Tint(new Color(1f, 0.55f, 0.2f, Mathf.Clamp((_spores - 20) / 300f, 0, 0.25f)));
        int stage = _spores >= 100 ? 4 : _spores >= 75 ? 3 : _spores >= 50 ? 2 : _spores >= 20 ? 1 : 0;
        if (stage > _said)
        {
            _said = stage;
            Say(stage switch
            {
                1 => "It's pleasantly warm in here.",
                2 => "You're sweating. It's so warm. You'd like to sit down for a while.",
                3 => "Your legs are heavy and your skin is burning. You feel wonderful.",
                _ => "",
            }, 5);
        }
        if (stage >= 2) { Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 2); if ((_cough -= ft) <= 0) { _cough = 70 * Rnd(10, 20); Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 0.6f); } }
        if (stage >= 3) { p.Stamina = Mathf.Min(p.Stamina, 40); AnnexEffects.SpeedThisTick(0.8f); }
        if (stage == 4 && p.KillTimer >= 0)
            p.KillAs(DeathKind.Choke, null, "Subject D-9341 collapsed in Biological Research Area-12 and could not be revived. Autopsy found SCP-020 growing throughout the lungs, the throat and the sinuses. On the morgue's security camera, the body is grey-green with mold. To the naked eye, it looks perfectly clean.");
    }

    void ShowerFx(bool on)
    {
        if (_shower == null)
        {
            _shower = new GpuParticles3D
            {
                Amount = 250, Lifetime = 0.6f, Position = new Vector3(-3.2f, H - 0.3f, 1.6f),
                ProcessMaterial = new ParticleProcessMaterial { Direction = Vector3.Down, Spread = 25, InitialVelocityMin = 3, InitialVelocityMax = 5, Gravity = new Vector3(0, -9.8f, 0) },
                DrawPass1 = new BoxMesh { Size = new Vector3(0.008f, 0.08f, 0.008f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 1f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } },
            };
            Root.AddChild(_shower);
        }
        _shower.Emitting = on;
    }

    void Feeders(float ft)
    {
        _armT += ft;
        for (int i = 0; i < _arms.Count; i++)
            _arms[i].Rotation = new Vector3(0.25f * Mathf.Sin(_armT * 0.02f + i), _armT * 0.006f + i * 2, 0);
    }

    void Scientist(float ft)
    {
        const string stabbed = "Subject D-9341 found dead in Dr. A. Rossi's office in BRA-12, with multiple stab wounds from a scalpel. Dr. Rossi was found sitting beside the body, sweating heavily, and told the recovery team it was \"lovely and warm\" in there. Both bodies are grey-green with SCP-020 on the security footage.";
        if (_hostile && Player.KillTimer >= 0)
        {
            bool alive = GodotObject.IsInstanceValid(_sci) && !_sci.IsDead;
            if (alive && Player.DeathMsg == "") Player.DeathMsg = stabbed;
            else if (!alive && Player.DeathMsg == stabbed) Player.DeathMsg = "";
        }
        if (_sci.IsDead || !GodotObject.IsInstanceValid(_sci) || _hostile) return;
        float d = DistTo2D(SciAt);
        if (PlayerInside && d < 6 && LookAt(SciAt + Vector3.Up * 1.6f) > 0.4f) _sci.Yaw = YawToward(_sci.GlobalPosition, Player.GlobalPosition);
        // talk as you approach
        if ((_sayT -= ft) <= 0 && PlayerInside && d < 5.5f)
        {
            _sayT = 70 * 9;
            string[] lines = InOffice
                ? new[] { "Dr. Rossi: \"Sit, sit. Isn't it lovely and warm in here?\"", "Dr. Rossi: \"You don't need that silly mask. Breathe.\"", "Dr. Rossi: \"Stay a while. I insist.\"" }
                : new[] { "Dr. Rossi: \"Oh! A visitor. Come in, come in - it's freezing out there.\"", "Dr. Rossi: \"Don't stand in the doorway. Come in and get warm.\"" };
            Say(lines[Rand(0, lines.Length - 1)], 5);
        }
        // linger in his office, or turn your back on him close by, and out comes the knife
        _office = InOffice ? _office + ft : Mathf.Max(0, _office - ft);
        bool back = PlayerInside && d < 3.5f && LookAt(SciAt + Vector3.Up * 1.6f) < -0.2f;
        _backT = back ? _backT + ft : 0;
        if (_office > 70 * 12 || _backT > 70 * 2)
        {
            _hostile = true;
            _sci.Role = HumanRole.Scientist;
            _sci.AttackPlayer(berserk: true);
            Say("Dr. Rossi: \"You should have STAYED!\" - there's a scalpel in his hand.", 4);
            Sound("SFX\\General\\Slash2.ogg", SciAt + Vector3.Up, 8, 0.8f);
        }
    }

    // ---------------------------------------------------------------- the facility
    // (user request 2026-12-09: map-wide, NPCs included) The spores get out: through the front door
    // once it's stood open a while, then from room to room on the air every few minutes, and with
    // anyone carrying a heavy dose. Anyone breathing them takes a dose; past halfway it grows on
    // its own; at three quarters the paranoia (Dr. Rossi's) takes them and they go for whoever is
    // nearest; at full they collapse.

    readonly HashSet<ScpcbD.Sim.Map.RoomInstance> _spread = new();
    readonly Dictionary<NpcHuman, float> _dose = new();
    readonly HashSet<NpcHuman> _turned = new();
    float _doorOpenT, _spreadT = 70 * 200, _npcT = 35;
    bool _warnedRoom;
    /// <summary>How long the decon spray still keeps loose spores off (not the lab's): the way out led straight through the corridor they'd
    /// got into, and the shower was for nothing (user 2026-12-31: "scp-020 hits the player as soon as they step outside the decon shower").</summary>
    float _washedT;
    const float Washed = 70 * 60;
    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;
    const int MaxRooms = 10;

    void Contaminate(ScpcbD.Sim.Map.RoomInstance r, string how)
    {
        if (_spread.Count >= MaxRooms || !_spread.Add(r)) return;
        if (PopLog) GD.Print($"[020] spores in {r.Template.Name} ({how}), {_spread.Count} rooms");
    }

    void SporeSpread(float ft)
    {
        // SCP-032 standing in the lab: the mould goes dormant, nothing spreads
        if (Scp032.Wards(W(new Vector3(0, 1, Depth / 2)))) return;
        // out through the front door
        if (Entrance != null && Entrance.Open && _spread.Count == 0)
        {
            _doorOpenT += ft;
            if (_doorOpenT > 70 * 20 && AnnexWorld.NearestRoom(A, W(AnnexWorld.DoorOutside)) is { } r0) Contaminate(r0, "through the open door");
        }
        // room to room on the air
        if (_spread.Count > 0 && (_spreadT -= ft) <= 0)
        {
            _spreadT = 70 * Rnd(150, 240);
            var next = _spread.SelectMany(r => Facility.Layout.Rooms.Where(o => !_spread.Contains(o) && Mathf.Abs(o.Y - r.Y) < 1
                && Mathf.Abs(Mathf.Abs(o.X - r.X) + Mathf.Abs(o.Z - r.Z) - 8) < 1.5f)).Distinct().ToList();
            if (next.Count > 0) Contaminate(next[Rand(0, next.Count - 1)], "drifting");
        }
        if ((_npcT -= ft) > 0) return;
        float step = _npcT = 35;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible || h == _sci) continue;
            var l = L(h.GlobalPosition);
            bool lab = InsideLocal(l) && l.Z > Lock + 0.1f;
            bool room = !lab && _spread.Count > 0 && Facility.RoomAt(h.GlobalPosition) is { } r && _spread.Contains(r);
            _dose.TryGetValue(h, out var d);
            if (lab) d += step / 70f * 1.1f;
            else if (room) d += step / 70f * 0.35f * 1.1f;
            if (d > 50) d += step / 70f * 0.08f;
            if (d <= 0) continue;
            _dose[h] = d;
            // a carrier brings it with them
            if (d > 60 && Facility.RoomAt(h.GlobalPosition) is { } hr) Contaminate(hr, $"carried by {h.Name}");
            if (d >= 75 && _turned.Add(h)) Turn(h);
            if (d >= 100) { h.Die(true); if (PopLog) GD.Print($"[020] {h.Name} collapsed (SCP-020)"); }
        }
    }

    /// <summary>The paranoia: a knife for whoever is nearest, the player included.</summary>
    void Turn(NpcHuman h)
    {
        var near = AnnexWorld.Nearest(A, h.GlobalPosition, 12, pr => pr.Npc != h);
        if (PopLog) GD.Print($"[020] {h.Name} turns on {(near?.Npc?.Name ?? (near != null ? "the player" : "nobody"))}");
        if (near is not { } n) return;
        if (h.Role == HumanRole.None) h.Role = HumanRole.ClassD;
        if (n.Npc != null) h.Attack(n.Npc); else h.AttackPlayer(berserk: true);
        if (h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 12)
            Say($"{h.DisplayName}, drenched in sweat: \"Why does everyone keep LEAVING? Stay. STAY!\"", 4);
    }

    public override string[] Afflictions => new[] { "_spores" };   // kept by a save

    public override string Describe() => $"rooms {_spread.Count} npcs {_dose.Count} spores {_spores:0}% stage {_said} washed {Mathf.Max(0, _washedT) / 70:0}s office {_office / 70:0.0}s back {_backT / 70:0.0}s{(_hostile ? " HOSTILE" : "")} sci {_sci.GoalName} inj {Player.Injuries:0.00}";

    int _tst; public override int StepTest => 80;
    public override void Test(string arg)
    {
        switch (arg)
        {
            case "spores": _spores = 60; break;
            case "spread": if (AnnexWorld.NearestRoom(A, W(AnnexWorld.DoorOutside)) is { } r0) Contaminate(r0, "test"); _spreadT = 70 * 5; break;
            case "late": _spores = 95; break;
            case "knife": _office = 70 * 13; break;
            case "cure": _spores = 40; Cure(); break;
            // a dose, the shower, and out into a corridor that's full of it: nothing for a minute, then it counts again. "breath": a trace clears in clean air
            case "wash": _tst++;
                if (_tst == 1) { _spores = 20; Player.Teleport(W(new Vector3(-3.2f, 0.7f, 1.6f)), 0); if (AnnexWorld.NearestRoom(A, W(AnnexWorld.DoorOutside)) is { } w0) Contaminate(w0, "test"); }
                if (_tst == 8) Player.Teleport(W(AnnexWorld.DoorOutside + new Vector3(0, 0.7f, -1.5f)), 0);
                GD.Print($"[020t] {_tst}s in {Player.Room?.Template.Name ?? "the annex"}, spread there {(Facility.RoomAt(Player.GlobalPosition) is { } w1 && _spread.Contains(w1))}: {Describe()}"); break;
            case "breath": _tst++; if (_tst == 1) { _spores = 4; Player.Teleport(W(AnnexWorld.DoorOutside + new Vector3(0, 0.7f, -1.5f)), 0); } GD.Print($"[020t] {_tst}s {Describe()}"); break;
        }
    }

    const string DocText = @"Item #: SCP-020

Object Class: Keter

Special Containment Procedures: Samples of SCP-020 are kept in two sealed cultivation chambers in Biological Research Area-12 and fed by robot arms. They are to be observed only through sealed cameras. Personnel entering BRA-12 must wear BSL-5 suits with closed rebreathers and must pass through the decontamination shower on leaving.

Description: SCP-020 is a mold that cannot be seen with the naked eye, though it shows plainly on photographs and video. It grows on any organic matter, and in living hosts as well, raising their body temperature. Hosts report feeling pleasantly warm. They do not report feeling ill; they collapse.

Infected subjects frequently begin to seek out and maintain warm, humid places, and to invite others into them.

Addendum: Following the containment breach, both chamber seals have failed. Check the cameras before entering any room nearby. If the walls look grey and fuzzy on the monitor, do not go in.";

    const string Notice = @"BRA-12 NOTICE

The mold does not show to the eye. It shows on CAMERA.
Look at the monitor bank before you go through that door. Every time.

Suit up (BSL-5 lockers). A gas mask alone will NOT keep it out of you.
Stand at the readout on your way out. Under 50: shower. Over 50: medical, now.

Dr. Rossi has been asked three times to leave his office and report for screening. If you see him, do NOT go in there with him. Call security.";

    const string Notes = @"(handwritten, the ink smeared with damp)

Day 4 since the seals went. I have never felt better.
The cold in this facility is criminal. I have turned the heaters up as far as they go and boiled kettles all morning and at last it is comfortable.
The others are so pale. They should come in and get warm. I will ask them in. They must come in.

They keep asking me to go to medical. Why would I leave? It's warm here.

Nobody is taking me out of my warm room.";
}
