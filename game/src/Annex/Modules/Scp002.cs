using ScpcbD.Player;
using System.Collections.Generic;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-002 "The Living Room" (Unknown Author; illustration CityToast). HCZ observation corridor
/// and chamber behind an L3 door: the fleshy mass wired to the walls with a valve hatch. Power
/// flickers and X-ray/UV strobes fire in bursts. Alone in the chamber, the view drifts toward the
/// hatch and your steps drag you in; blinking or looking away weakens it, and another person in
/// the chamber stops it. Reaching the hatch: a short walk through the bone-and-hair apartment, then
/// death. Document and loot at the window.
/// </summary>
public sealed class Scp002 : AnnexModule
{
    public override int EntranceKey => 3; // lore: no personnel below Level 3
    public override string Number => "002";
    public override string Title => "The Living Room";
    public override string Zone => "HCZ";
    public override float Width => 18f;
    public override float Depth => 22f;
    public override Aabb? Realm => new Aabb(new Vector3(-4.5f, -46f, 5f), new Vector3(9f, 8f, 13f));   // measured with --annex-realms (2026-12-11)

    const float CorrZ = 5f;          // observation corridor depth
    const float H = 6f;
    static readonly Vector3 Hatch = new(0, 1.4f, 17.2f);

    DoorNode _chamberDoor = null!;
    readonly List<OmniLight3D> _lights = new();
    OmniLight3D _strobe = null!;
    AudioStreamPlayer3D? _murmur;
    float _pull;          // 0..100: how strongly it has hold of you
    float _strobeTimer = 300, _flickerTimer;
    int _vision = -1;     // >= 0 while the apartment vision plays
    float _visionT;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.2f, 0, 12.5f), new Vector3(0, 1.8f, 17.5f));

    public override void Build()
    {
        var concrete = AnnexKit.Mat("concretewall.jpg");
        var floor = AnnexKit.Mat("concretefloor.jpg");
        var ceil = AnnexKit.Mat("metal3.jpg");
        Shell(floor, concrete, ceil, H);
        // window wall between the corridor and the chamber, with the L3 door at the right end
        float hw = Width / 2;
        Partition(new Vector3(-hw, 0, CorrZ), new Vector3(hw, 0, CorrZ), H, concrete,
            new AnnexKit.Hole(3f, 7f, 1.1f, 2.6f, true),          // observation window (x -6 .. 1)
            new AnnexKit.Hole(hw * 2 - 4.4f, Annex.DoorHoleW, 0, Annex.DoorHoleH)); // door at x ~ 6
        _chamberDoor = Door(new Vector3(hw - 4.4f + Annex.DoorHoleW / 2, 0, CorrZ), 0, keycard: 3);
        Kit.Plate("OBSERVATION", new Vector3(-2.5f, 2.95f, CorrZ - 0.134f), 180, 1.1f, AnnexPlates.Style.Black);
        Kit.Plate("CAUTION\nNO PERSONNEL MAY\nENTER ALONE", new Vector3(7.25f, 1.55f, CorrZ - 0.134f), 180, 1.0f, AnnexPlates.Style.Caution);
        Kit.Plate("SCP-002\nCHAMBER", new Vector3(5.35f, 2.9f, CorrZ - 0.134f), 180, 1.0f, AnnexPlates.Style.Black);
        // corridor lights + a console under the window
        _lights.Add(Kit.Light(new Vector3(-4, H - 0.15f, 2.5f), new Color(0.9f, 0.95f, 1f), 1.0f, 9));
        _lights.Add(Kit.Light(new Vector3(4, H - 0.15f, 2.5f), new Color(0.9f, 0.95f, 1f), 1.0f, 9));
        Model("console", new Vector3(-4.4f, 0, CorrZ - 0.5f), 0, true);
        Model("console", new Vector3(-1.9f, 0, CorrZ - 0.5f), 0, true);
        Doc("Document SCP-002", DocText, new Vector3(-2.2f, 0.84f, CorrZ - 0.92f));
        Item("First Aid Kit", "firstaid", new Vector3(-4.7f, 0.84f, CorrZ - 0.92f));

        // the mass: a lumpy, veined room-sized growth filling the back of the chamber
        var flesh = AnnexMesh.Tex("flesh.png", 2f, 0.35f);
        var flesh2 = AnnexMesh.Tex("flesh.png", 1.4f, 0.45f, 0, new Color(0.85f, 0.75f, 0.75f));
        void Lump(Vector3 at, float r, int seed, Material m, Vector3 sc)
        {
            var holder = new Node3D { Position = at, Scale = sc };
            Root.AddChild(holder);
            AnnexMesh.Inst(AnnexMesh.Blob(r, 0.18f, seed, 48), m, holder);
            AnnexMesh.Collide(holder);
        }
        Lump(new Vector3(0, 2.4f, 20.6f), 4.0f, 201, flesh, new Vector3(1.6f, 0.85f, 0.75f));
        Lump(new Vector3(-5.2f, 1.6f, 19.6f), 2.4f, 202, flesh2, Vector3.One);
        Lump(new Vector3(5.0f, 1.9f, 19.9f), 2.6f, 203, flesh, Vector3.One);
        Lump(new Vector3(-2.0f, 4.6f, 19.4f), 1.8f, 204, flesh2, Vector3.One);
        Lump(new Vector3(2.6f, 0.5f, 18.4f), 1.1f, 205, flesh2, Vector3.One);
        // cables and conduits from the mass to the walls and ceiling
        var cable = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.5f);
        var rnd = new System.Random(206);
        for (int i = 0; i < 9; i++)
        {
            var from = new Vector3(-6 + i * 1.5f, 1.5f + (float)rnd.NextDouble() * 3.5f, 18.6f);
            var to = new Vector3(from.X + (float)rnd.NextDouble() * 4 - 2, i % 3 == 0 ? H : 1 + (float)rnd.NextDouble() * 3, i % 3 == 0 ? 15 + (float)rnd.NextDouble() * 4 : 21.9f);
            var path = new List<Vector3>();
            for (int k = 0; k <= 12; k++) { float t = k / 12f; path.Add(from.Lerp(to, t) + Vector3.Down * Mathf.Sin(t * Mathf.Pi) * 0.6f); }
            AnnexMesh.Inst(AnnexMesh.Tube(path, _ => 0.05f, 8), cable, Root);
        }
        // the valve hatch, set into the flesh
        var hatch = AnnexModels.Make("hatch002")!;
        hatch.Position = Hatch;
        Root.AddChild(hatch);
        // label plates, CB style: by the observation window and inside the chamber door
        Kit.LabelPlate("002", new Vector3(-7.4f, 1.75f, CorrZ - 0.134f), 180);
        BuildApartment();
        // chamber lights and the strobe array
        _lights.Add(Kit.Light(new Vector3(-5, H - 0.15f, 11), new Color(1f, 0.92f, 0.85f), 1.6f, 14));
        _lights.Add(Kit.Light(new Vector3(5, H - 0.15f, 11), new Color(1f, 0.92f, 0.85f), 1.6f, 14));
        _lights.Add(Kit.Light(new Vector3(0, H - 0.15f, 16), new Color(1f, 0.8f, 0.75f), 1.3f, 10));
        _strobe = Kit.Light(new Vector3(0, H - 0.15f, 13), new Color(0.75f, 0.6f, 1f), 0f, 18);
        _murmur = Loop("SFX\\Radio\\static.ogg", Hatch, 6f, -14);
        AnnexEffects.CuredAll += () => _pull = 0;
    }

    const string DocText =
        "Item #: SCP-002\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-002 is to remain connected to a suitable power supply at all times, " +
        "in order to keep it in a recharging state. In case of a power outage, the emergency X-ray and UV strobes " +
        "are to be fired in bursts until power is restored.\n\n" +
        "**No personnel are to enter SCP-002 alone.** Two persons of Level 3 clearance or higher must be present, and " +
        "the hatch is never to be opened.\n\n" +
        "Description: SCP-002 is a tumorous, fleshy mass about 60 cubic metres in volume, with a round valve hatch " +
        "leading to its inner chamber: a living room of furniture made from bone, skin and hair. Personnel who " +
        "enter alone are drawn to the hatch. They are later listed as missing, and a new item of furniture is " +
        "catalogued inside.\n\n" +
        "— SCP Foundation (original article: Unknown Author; illustration: CityToast; CC BY-SA 3.0)";

    bool InChamber(Vector3 local) => local.Z > CorrZ + 0.2f && local.Z < Depth && Mathf.Abs(local.X) < Width / 2;

    bool SomeoneElseInChamber()
    {
        foreach (var h in A.Humans)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && InChamber(L(h.GlobalPosition))) return true;
        return false;
    }

    public override void Tick(float ft)
    {
        var pl = PlayerLocal;
        bool near = DistTo(new Vector3(0, 1, 11)) < 25;
        if (!near && _vision < 0) return;

        // power flicker and strobe bursts
        _flickerTimer -= ft;
        if (_flickerTimer <= 0)
        {
            _flickerTimer = Rnd(4, 40);
            bool off = Rand(1, 6) == 1;
            foreach (var l in _lights) l.LightEnergy = off ? 0.05f : Rnd(0.75f, 1.05f);
        }
        _strobeTimer -= ft;
        if (_strobeTimer <= 0)
        {
            int ph = (int)(-_strobeTimer / 6f);
            _strobe.LightEnergy = ph % 2 == 0 ? 6f : 0f;
            if (ph == 0 && InChamber(pl)) Sfx.Play2D(Player, "SFX\\Door\\DoorSparks.ogg", 0.4f);
            if (-_strobeTimer > 70) { _strobeTimer = Rnd(70 * 15, 70 * 35); _strobe.LightEnergy = 0; }
        }

        if (_vision >= 0) { Vision(ft); return; }
    }

    /// <summary>Its pull on each player (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        if (_vision >= 0 || Player.KillTimer < 0) return;
        var pl = PlayerLocal;
        if (DistTo(new Vector3(0, 1, 11)) >= 25 && _pull <= 0) return;
        if (InChamber(pl) && !SomeoneElseInChamber())
        {
            float look = LookAt(Hatch);
            float gain = 0.12f;
            if (Player.EyesClosed) gain = -0.6f;
            else if (look < 0.35f) gain = -0.15f;
            _pull = Mathf.Clamp(_pull + gain * ft, 0, 100);
        }
        else _pull = Mathf.Max(0, _pull - 0.8f * ft);

        if (_murmur != null && Player.IsLocal) _murmur.VolumeDb = Mathf.Lerp(-22, 2, _pull / 100f);
        if (_pull > 5)
        {
            float t = _pull / 100f;
            // the view drifts toward the hatch
            var to = W(Hatch) - Player.Camera.GlobalPosition;
            float want = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
            float cur = Player.YawDeg;
            Player.YawDeg = cur + Mathf.Wrap(want - cur, -180, 180) * 0.012f * t * ft;
            // steps slow and drag you in
            AnnexEffects.SpeedThisTick(Mathf.Lerp(1f, 0.35f, t));
            if (_pull > 35)
            {
                var dir = new Vector3(to.X, 0, to.Z).Normalized();
                Player.GlobalPosition += dir * 0.012f * t * ft;
            }
            if (_pull > 60) A.Ui.Tint(new Color(0.25f, 0.05f, 0.03f, (t - 0.6f) * 0.8f));
            if (Rand(1, 600) == 1) Say(_pull > 60 ? "You hear a television murmuring behind the hatch." : "Something about the hatch draws your attention.", 4);
        }
        if (DistTo(Hatch with { Y = pl.Y }) < 1.3f && InChamber(pl)) StartVision();
    }

    // ---------------------------------------------------------------- the apartment inside

    static readonly Vector3 Apt = new(0, -45, 6);   // local origin of the apartment set
    Node3D _aptRoot = null!;
    OmniLight3D _aptLamp = null!;
    OmniLight3D? _tvGlow;
    Node3D? _newPiece;

    void BuildApartment()
    {
        _aptRoot = new Node3D { Name = "Apartment", Position = Apt };
        Root.AddChild(_aptRoot);
        var k = new AnnexKit(_aptRoot);
        // hair carpet, stitched-skin wallpaper (tiled to the wall height so its seams line up), a
        // flesh ceiling, bone skirting and cornice
        const float AH = 2.7f;
        var hair = AnnexMesh.Tex("hair.png", 1f, 1f, 0, new Color(0.85f, 0.75f, 0.65f));
        var skinWall = AnnexMesh.Tex("skinwall.png", 1f, 0.65f);
        var fleshCeil = AnnexMesh.Tex("flesh.png", 1f, 0.45f, 0, new Color(0.55f, 0.42f, 0.42f));
        k.Room(-3.5f, 0, 3.5f, 11, 0, AH, hair, skinWall, fleshCeil, wallTile: AH * 0.5f, floorTile: 1.5f);
        var boneTrim = AnnexMesh.Tex("bone.png", 3f, 0.6f);
        foreach (var (c, sz) in new[] {
            (new Vector3(0, 0.07f, 0.03f), new Vector3(7f, 0.14f, 0.06f)), (new Vector3(0, 0.07f, 10.97f), new Vector3(7f, 0.14f, 0.06f)),
            (new Vector3(-3.47f, 0.07f, 5.5f), new Vector3(0.06f, 0.14f, 11f)), (new Vector3(3.47f, 0.07f, 5.5f), new Vector3(0.06f, 0.14f, 11f)),
            (new Vector3(0, AH - 0.05f, 0.04f), new Vector3(7f, 0.1f, 0.08f)), (new Vector3(0, AH - 0.05f, 10.96f), new Vector3(7f, 0.1f, 0.08f)),
            (new Vector3(-3.46f, AH - 0.05f, 5.5f), new Vector3(0.08f, 0.1f, 11f)), (new Vector3(3.46f, AH - 0.05f, 5.5f), new Vector3(0.08f, 0.1f, 11f)) })
            k.Box(c, sz, boneTrim, 2f, collide: false);
        void Put(string model, Vector3 at, float yaw, float scale = 1)
        {
            var m = AnnexModels.Make(model)!;
            m.Position = at; m.RotationDegrees = new Vector3(0, yaw, 0); m.Scale = Vector3.One * scale;
            _aptRoot.AddChild(m);
        }
        // (models face -z; yaw -90 turns them to face +x, 90 to face -x)
        Put("rug002", new Vector3(-0.6f, 0, 6.2f), 0);
        Put("sofa002", new Vector3(-2.85f, 0, 6.0f), -90);
        Put("table002", new Vector3(-1.6f, 0, 6.0f), -90);
        Put("lamp002", new Vector3(-2.95f, 0, 3.6f), 0);
        Put("lamp002", new Vector3(3.0f, 0, 8.9f), 0);
        Put("shelf002", new Vector3(3.25f, 0, 3.2f), 90);
        Put("armchair002", new Vector3(2.1f, 0, 7.0f), 143);
        Put("tv002", new Vector3(-0.4f, 0, 10.45f), 0, 1.1f);
        Put("frame002", new Vector3(-3.44f, 1.65f, 8.6f), -90);
        Put("frame002", new Vector3(3.44f, 1.65f, 5.6f), 90, 0.8f);
        _tvGlow = _aptRoot.FindChild("Glow", true, false) as OmniLight3D;
        _aptLamp = new OmniLight3D { Position = new Vector3(-2.95f, 1.5f, 3.6f), LightColor = new Color(1f, 0.72f, 0.45f), LightEnergy = 2.0f, OmniRange = 8, ShadowEnabled = true };
        _aptRoot.AddChild(_aptLamp);
        _aptRoot.AddChild(new OmniLight3D { Position = new Vector3(3.0f, 1.5f, 8.9f), LightColor = new Color(1f, 0.72f, 0.45f), LightEnergy = 1.2f, OmniRange = 6 });
        // someone in the armchair, slumped, watching the static: skin over a frame that isn't quite right
        var sk = AnnexMesh.Tex("skin.png", 1f, 0.6f, 0, new Color(0.5f, 0.4f, 0.37f));
        var sitter = new Node3D { Name = "Sitter", Position = new Vector3(2.08f, 0.55f, 7.08f), RotationDegrees = new Vector3(0, 143, 0) };
        _aptRoot.AddChild(sitter);
        AnnexMesh.Inst(AnnexMesh.Blob(0.22f, 0.12f, 207, 24), sk, sitter, new Vector3(0, 0.33f, 0.08f), new Vector3(-12, 0, 0), new Vector3(1.25f, 1.6f, 0.85f)); // torso
        AnnexMesh.Inst(AnnexMesh.Blob(0.1f, 0.08f, 208, 18), sk, sitter, new Vector3(0.03f, 0.78f, 0.0f), new Vector3(25, 0, 12), new Vector3(0.95f, 1.15f, 1.05f)); // head, lolling
        foreach (float x in new[] { -0.2f, 0.2f })
        {
            AnnexMesh.Inst(AnnexMesh.Blob(0.07f, 0.1f, 209, 12), sk, sitter, new Vector3(x, 0.58f, 0.06f)); // shoulders
            AnnexMesh.Inst(AnnexMesh.Tube(new System.Collections.Generic.List<Vector3> { new(x, 0.56f, 0.06f), new(x * 1.35f, 0.3f, -0.02f), new(x * 1.25f, 0.16f, -0.25f) }, t => 0.045f - t * 0.015f, 8), sk, sitter); // arms on the armrests
            AnnexMesh.Inst(AnnexMesh.Tube(new System.Collections.Generic.List<Vector3> { new(x * 0.5f, 0.05f, -0.05f), new(x * 0.55f, 0.0f, -0.38f), new(x * 0.6f, -0.45f, -0.45f) }, t => 0.06f - t * 0.02f, 8), sk, sitter); // legs
        }
        _aptRoot.Visible = false;
    }

    void StartVision()
    {
        _vision = 0; _visionT = 0;
        Player.Playable = false;
        Sfx.Play2D(Player, "SFX\\Door\\DoorOpen079.ogg", 0.7f);
    }

    void EnterApartment()
    {
        _aptRoot.Visible = true;
        // facing into the apartment (local +z)
        Player.Teleport(W(Apt + new Vector3(0.6f, 0.05f, 0.8f)), Root.GlobalRotation.Y + Mathf.Pi);
    }

    // The vision: the hatch opens (fade), you walk slowly through the apartment toward the empty
    // space by the far wall, and the last thing you see is the new piece of furniture, darkened.
    const float StepT = 230f;
    int _piece;

    void Vision(float ft)
    {
        _visionT += ft;
        if (_visionT < 90) { A.Ui.Fade = _visionT / 90f; return; }
        if (!_aptRoot.Visible) { EnterApartment(); _piece = Rng.Next(Pieces.Length); }
        A.Ui.Fade = Mathf.Max(0, 1 - (_visionT - 90) / 60f);
        float walk = _visionT - 90;
        int line = (int)(walk / StepT);
        if (line != _vision && line < Lines.Length) { _vision = line; A.Ui.Caption(Lines[line], 3.4f); }
        A.Ui.Tint(new Color(0.25f, 0.06f, 0.03f, 0.3f));
        if (_aptRoot.GetNodeOrNull<Node3D>("Sitter") is { } sit) sit.Scale = new Vector3(1f + Mathf.Sin(_visionT * 0.05f) * 0.025f, 1f, 1f + Mathf.Sin(_visionT * 0.05f) * 0.03f);
        _aptLamp.LightEnergy = 1.8f + Mathf.Sin(_visionT * 0.3f) * 0.2f;
        if (_tvGlow != null) _tvGlow.LightEnergy = 0.6f + (float)Rng.NextDouble() * 0.5f;
        float aptZ = (PlayerLocal - Apt).Z;
        if (walk < StepT * (Lines.Length - 1))
        {
            Player.ForceMove = aptZ < 6.8f ? 1 : 0;
            AnnexEffects.SpeedThisTick(0.3f);
            Player.Sanity -= 0.6f * ft;
        }
        else
        {
            Player.ForceMove = 0;
            if (_newPiece == null)
            {
                // the empty space is filled: the new piece, darkened, right in front of you
                _newPiece = AnnexModels.Make(Pieces[_piece].model)!;
                var cam = Player.Camera;
                var fwd = -cam.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
                A.AddChild(_newPiece);
                _newPiece.GlobalPosition = new Vector3(cam.GlobalPosition.X, Player.GlobalPosition.Y - 0.65f, cam.GlobalPosition.Z) + fwd * 1.4f;
                _newPiece.LookAt(_newPiece.GlobalPosition + fwd, Vector3.Up);
                _aptLamp.LightEnergy = 0.25f;
                Player.SetPitch(-0.3f);
            }
            _aptLamp.LightEnergy = 0.25f;
            A.Ui.Tint(new Color(0, 0, 0, 0.45f));
        }
        if (walk > StepT * Lines.Length)
        {
            _vision = -1; _pull = 0;
            Player.ForceMove = 0;
            Player.KillAs(DeathKind.Vanish, null, "Subject D-9341 is listed as missing following unsupervised exposure to SCP-002. " +
                        $"A new item of furniture was catalogued inside SCP-002: {Pieces[_piece].text}.");
        }
    }

    static readonly (string model, string text)[] Pieces =
    {
        ("armchair002", "an armchair upholstered in tanned skin, its back still warm"),
        ("lamp002", "a floor lamp on a femur stand, with a shade of woven hair"),
        ("table002", "a side table set on four femurs"),
        ("shelf002", "a bookshelf built from vertebrae"),
    };

    static readonly string[] Lines =
    {
        "A living room. The carpet is soft, and coarse, like hair.",
        "A lamp on a stand of bone. A sofa of stretched skin. A bookshelf of vertebrae.",
        "The television shows static. Someone is breathing in the armchair.",
        "There's an empty space by the wall, just your size.",
        "You sit down. It's comfortable.",
    };

    public override void Test(string arg)
    {
        // "apt" or "apt:x,z,yaw": stand in the apartment (for looking at it), no vision
        if (!arg.StartsWith("apt")) return;
        _aptRoot.Visible = true;
        float x = 0.6f, z = 0.8f, yaw = 0;
        if (arg.Length > 4) { var p = arg[4..].Split(','); x = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture); z = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); yaw = float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture); }
        Player.Teleport(W(Apt + new Vector3(x, 0.05f, z)), Root.GlobalRotation.Y + Mathf.Pi + Mathf.DegToRad(yaw));
        _pull = -100000;
    }

    public override string[] Afflictions => new[] { "_pull" };   // kept by a save

    public override string Describe() => $"pull {_pull:0}";
}
