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
    public override string Number => "002";
    public override string Title => "The Living Room";
    public override string Zone => "HCZ";
    public override float Width => 18f;
    public override float Depth => 22f;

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
        Kit.Sign("SCP-002 — OBSERVATION", new Vector3(-2.5f, 3.0f, CorrZ - 0.12f), 180, 0.0024f);
        Kit.Sign("NO PERSONNEL MAY ENTER ALONE", new Vector3(hw - 3.05f, 3.3f, CorrZ - 0.12f), 180, 0.0032f, new Color(1, 0.4f, 0.3f));
        // corridor lights + a console under the window
        _lights.Add(Kit.Light(new Vector3(-4, H - 0.2f, 2.5f), new Color(0.9f, 0.95f, 1f), 1.0f, 9));
        _lights.Add(Kit.Light(new Vector3(4, H - 0.2f, 2.5f), new Color(0.9f, 0.95f, 1f), 1.0f, 9));
        Kit.Box(new Vector3(-2.5f, 0.5f, CorrZ - 0.6f), new Vector3(6.5f, 1.0f, 0.9f), AnnexKit.Mat("metalpanels.jpg"));
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-4, 1.0f, CorrZ - 0.6f), 180, 1f, false);
        Doc("Document SCP-002", DocText, new Vector3(-1.5f, 1.03f, CorrZ - 0.6f));
        Item("First Aid Kit", "firstaid", new Vector3(0.5f, 1.05f, CorrZ - 0.6f));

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
        Kit.LabelPlate("002", new Vector3(-7.2f, 1.75f, CorrZ - 0.11f), 180);
        Kit.LabelPlate("002", new Vector3(hw - 2.3f, 1.75f, CorrZ + 0.11f), 0, 0.8f);
        BuildApartment();
        // chamber lights and the strobe array
        _lights.Add(Kit.Light(new Vector3(-5, H - 0.3f, 11), new Color(1f, 0.92f, 0.85f), 1.6f, 14));
        _lights.Add(Kit.Light(new Vector3(5, H - 0.3f, 11), new Color(1f, 0.92f, 0.85f), 1.6f, 14));
        _lights.Add(Kit.Light(new Vector3(0, H - 0.3f, 16), new Color(1f, 0.8f, 0.75f), 1.3f, 10));
        _strobe = Kit.Light(new Vector3(0, H - 0.4f, 13), new Color(0.75f, 0.6f, 1f), 0f, 18);
        _murmur = Loop("SFX\\Radio\\static.ogg", Hatch, 6f, -14);
        AnnexEffects.CuredAll += () => _pull = 0;
    }

    const string DocText =
        "Item #: SCP-002\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-002 is to remain connected to a suitable power supply at all times, " +
        "in order to keep it in a recharging state. In case of a power outage, the emergency X-ray and UV strobes " +
        "are to be fired in bursts until power is restored.\n\n" +
        "No personnel are to enter SCP-002 alone. Two persons of Level 3 clearance or higher must be present, and " +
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
        if (Player.KillTimer < 0) return;

        if (InChamber(pl) && !SomeoneElseInChamber())
        {
            float look = LookAt(Hatch);
            float gain = 0.12f;
            if (Player.EyesClosed) gain = -0.6f;
            else if (look < 0.35f) gain = -0.15f;
            _pull = Mathf.Clamp(_pull + gain * ft, 0, 100);
        }
        else _pull = Mathf.Max(0, _pull - 0.8f * ft);

        if (_murmur != null) _murmur.VolumeDb = Mathf.Lerp(-22, 2, _pull / 100f);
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
    Node3D? _newPiece;

    void BuildApartment()
    {
        _aptRoot = new Node3D { Name = "Apartment", Position = Apt };
        Root.AddChild(_aptRoot);
        var k = new AnnexKit(_aptRoot);
        var hair = AnnexMesh.Tex("hair.png", 3f, 1f);
        var skinWall = AnnexMesh.Tex("skin.png", 2f, 0.7f, 0, new Color(0.75f, 0.6f, 0.55f));
        var fleshCeil = AnnexMesh.Tex("flesh.png", 2f, 0.4f, 0, new Color(0.6f, 0.45f, 0.45f));
        k.Room(-3.5f, 0, 3.5f, 11, 0, 2.7f, hair, skinWall, fleshCeil);
        void Put(string model, Vector3 at, float yaw, float scale = 1)
        {
            var m = AnnexModels.Make(model)!;
            m.Position = at; m.RotationDegrees = new Vector3(0, yaw, 0); m.Scale = Vector3.One * scale;
            _aptRoot.AddChild(m);
        }
        Put("sofa002", new Vector3(-2.4f, 0, 5.5f), 90);
        Put("table002", new Vector3(-1.1f, 0, 5.5f), 90);
        Put("lamp002", new Vector3(-2.8f, 0, 3.2f), 0);
        Put("shelf002", new Vector3(3.2f, 0, 3.0f), -90);
        Put("armchair002", new Vector3(2.2f, 0, 7.2f), 210);
        Put("tv002", new Vector3(-0.3f, 0, 9.9f), 180);
        _aptLamp = new OmniLight3D { Position = new Vector3(-2.8f, 1.5f, 3.2f), LightColor = new Color(1f, 0.75f, 0.5f), LightEnergy = 2.2f, OmniRange = 9 };
        _aptRoot.AddChild(_aptLamp);
        _aptRoot.AddChild(new OmniLight3D { Position = new Vector3(-0.3f, 0.6f, 9.0f), LightColor = new Color(0.7f, 0.75f, 0.85f), LightEnergy = 0.8f, OmniRange = 4 });
        // a shape in the armchair, breathing
        var sitter = AnnexMesh.Inst(AnnexMesh.Blob(0.35f, 0.15f, 207, 20), AnnexMesh.Tex("skin.png", 1f, 0.6f, 0, new Color(0.5f, 0.4f, 0.38f)), _aptRoot, new Vector3(2.2f, 0.85f, 7.35f), null, new Vector3(0.9f, 1.5f, 0.8f));
        sitter.Name = "Sitter";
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
        if (_aptRoot.GetNodeOrNull<Node3D>("Sitter") is { } sit) sit.Scale = new Vector3(0.9f, 1.5f + Mathf.Sin(_visionT * 0.05f) * 0.04f, 0.8f);
        _aptLamp.LightEnergy = 1.2f + Mathf.Sin(_visionT * 0.3f) * 0.2f;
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
            Player.Kill("Subject D-9341 is listed as missing following unsupervised exposure to SCP-002. " +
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

    public override string Describe() => $"pull {_pull:0}";
}
