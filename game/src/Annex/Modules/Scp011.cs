using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-011 "Sentient Civil War Memorial Statue" (Proxtown; image nthdayoncaprica). Brought on site
/// as an indoor park (user): grass, paths, trees, benches and lamp posts around a stepped granite
/// memorial with SCP-011, a granite Union soldier holding his musket at his side.
///  - Normally he stands still and talks (click him): period manners, birds, the caretakers.
///  - SCP-106 can rise out of his plinth, or walk through the memorial while chasing someone.
///    That sets SCP-011 off: he turns with a stone grind, raises the musket and fires at 106
///    every few seconds. The granite shot passes straight through 106 (no harm to him) and hits
///    whoever stands in line behind or in front of him: keep out of the line of fire.
///  - While 106 is under the map (cooldown) or contained (femur breaker) he stays still and talks.
/// In the annex (no global 106) the module owns a 106 that rises from the plinth some time after
/// you walk in; in the full game the facility's 106 is used.
/// </summary>
public sealed class Scp011 : AnnexModule
{
    public override int EntranceKey => 2; // lore: maintenance document 2/011
    public override string Number => "011";
    public override string ObjectClass => "Safe";
    public override string Title => "Sentient Civil War Memorial Statue";
    public override string Zone => "EZ";
    public override float Width => 20f;
    public override float Depth => 22f;

    const float H = 7f;
    static readonly Vector3 Base = new(0, 0, 13f);   // memorial centre
    const float PlinthTop = 2.05f;
    /// <summary>Where he stands to fight: on the grass beside the plinth, inside the railing.</summary>
    static readonly Vector3 StepDown = Base + new Vector3(1.9f, 0.02f, -1.9f);

    Node3D _statue = null!, _musket = null!, _muzzle = null!;
    OmniLight3D _flash = null!;
    Npc106? _106;
    bool _own106;
    float _emergeIn = 70 * Rnd(40, 75), _reload = 70 * 2, _flashT, _grind, _yawSpoken, _barkT;
    bool _forceAim; // test hook: step down and raise the musket with no target
    float _yaw, _raise, _down; // _down: 0 on the plinth, 1 stepped down beside it; statue yaw (local degrees, 0 = facing the entrance), musket raise 0..1
    bool _rampage, _wasRampage, _goodShot;
    int _talks, _shots;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.2f, 0, 8.2f), new Vector3(0, 3.1f, 13f));

    public override void Build()
    {
        var grass = Tex("lawn.png", 1f, 0.95f);
        var wall = AnnexKit.Mat("concretewall.jpg", new Color(0.9f, 0.88f, 0.84f));
        var sky = AnnexKit.Flat(new Color(0.62f, 0.74f, 0.86f));
        Shell(grass, wall, sky, H);
        float hw = Width / 2;

        // daylight: a big ceiling light panel grid over the park + warm lamp posts
        var panel = AnnexKit.Flat(new Color(0.96f, 0.98f, 1f), true);
        for (int i = -1; i <= 1; i++)
            for (int j = 0; j < 3; j++)
                Kit.Box(new Vector3(i * 6f, H - 0.03f, 5 + j * 6.5f), new Vector3(4.5f, 0.04f, 4.5f), panel, 1, false);
        foreach (var p in new[] { new Vector3(-6, H - 0.4f, 6), new Vector3(6, H - 0.4f, 6), new Vector3(-6, H - 0.4f, 17), new Vector3(6, H - 0.4f, 17), new Vector3(0, H - 0.4f, 11) })
            Root.AddChild(new OmniLight3D { Position = p, LightColor = new Color(0.95f, 0.97f, 1f), LightEnergy = 2.6f, OmniRange = 18, OmniAttenuation = 0.55f, ShadowEnabled = p.X == 0 });

        // paths: one from the door to the memorial, a ring round it, side paths to the benches
        var path = Tex("gravel.png", 1f, 0.95f);
        Kit.Box(new Vector3(0, 0.004f, 5f), new Vector3(2.4f, 0.008f, 9.6f), path, 2, false);
        Cyl(Root, Base + new Vector3(0, 0.0085f, 0), 5.3f, 0.017f, path, null, 64); // tops 9 mm apart: path, plaza, lawn
        Cyl(Root, Base + new Vector3(0, 0.016f, 0), 3.15f, 0.02f, grass, null, 64);
        Kit.Box(new Vector3(-6.5f, 0.004f, 13f), new Vector3(5.2f, 0.008f, 2f), path, 2, false);
        Kit.Box(new Vector3(6.5f, 0.004f, 13f), new Vector3(5.2f, 0.008f, 2f), path, 2, false);

        // trees and shrubs (CB's forest trees), benches, lamp posts, a low iron railing
        foreach (var (x, z, s, y) in new[] { (-7.5f, 4.5f, 1f, 20f), (7.6f, 5.5f, 0.9f, 140f), (-7.8f, 19.5f, 1.1f, 260f), (7.4f, 19.8f, 1f, 70f), (-3.5f, 20.5f, 0.85f, 200f), (3.8f, 20.6f, 0.8f, 10f) })
            Tree(new Vector3(x, 0, z), s, y);
        foreach (var (x, z, y) in new[] { (-8.8f, 13f, 90f), (8.8f, 13f, -90f), (-2.6f, 3.2f, 90f), (2.6f, 3.2f, -90f) })
            Bench(new Vector3(x, 0, z), y);
        foreach (var (x, z) in new[] { (-1.7f, 2.2f), (1.7f, 2.2f), (-5.2f, 9.2f), (5.2f, 9.2f), (-5.2f, 16.8f), (5.2f, 16.8f) })
            LampPost(new Vector3(x, 0, z));
        Railing(2.9f);
        Kit.Collider(Base + new Vector3(0, 0.6f, 0), new Vector3(3.2f, 1.2f, 3.2f));

        // the memorial: three granite steps, the die with its bronze plaques, the soldier on top
        var granite = Tex("granite.png", 1.5f, 0.75f);
        Kit.Box(Base + new Vector3(0, 0.2f, 0), new Vector3(3.0f, 0.4f, 3.0f), granite, 1.5f);
        Kit.Box(Base + new Vector3(0, 0.6f, 0), new Vector3(2.3f, 0.4f, 2.3f), granite, 1.5f);
        Kit.Box(Base + new Vector3(0, 1.35f, 0), new Vector3(1.5f, 1.1f, 1.5f), granite, 1.5f);
        Kit.Box(Base + new Vector3(0, 1.95f, 0), new Vector3(1.75f, 0.2f, 1.75f), granite, 1.5f);
        Kit.Plate("IN MEMORY OF\nTHE SOLDIERS\nAND SAILORS\n1861 - 1865", Base + new Vector3(0, 1.38f, -0.755f), 180, 0.8f, AnnexPlates.Style.Steel);
        Kit.Plate("SCP-011\nSAFE\nDO NOT CLIMB", Base + new Vector3(0, 0.62f, -1.155f), 180, 0.5f, AnnexPlates.Style.Black);
        Statue(granite);

        // caretakers' corner by the door: desk, cleaning cart, documents, the label
        Model("desk", new Vector3(-7.4f, 0, 1.4f), -90, true); // knee side toward the room (+x), back to the wall
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-6.6f, 0, 1.4f), 90, 1f, false);
        Doc("Document SCP-011", DocText, new Vector3(-7.4f, 0.8f, 1.1f));
        Doc("Maintenance Brief #011-1", BriefText, new Vector3(-7.35f, 0.8f, 1.75f));
        Doc("Caretaker's Note", NoteText, new Vector3(-2.72f, 0.5f, 3.2f));
        Model("locker", new Vector3(-9.6f, 0, 3.4f), -90, true);
        Kit.Plate("MEMORIAL PARK\nSTAFF RECREATION", new Vector3(2.9f, 2.0f, 0.264f), 0, 0.9f, AnnexPlates.Style.White);
        Kit.Plate("PLEASE DO NOT FEED\nTHE BIRDS", new Vector3(8.6f, 1.6f, 9.2f), 180, 0.55f, AnnexPlates.Style.Caution);

        Click(_statue.GetNode<Node3D>("Head"), 4.2f, Talk, () => !_rampage);

        // SCP-106: the facility's if there is one, otherwise our own, idling under the map
        var root = A.GetParent() as ScpcbD.Game.GameRoot;
        _106 = root?.Scp106;
        if (_106 == null)
        {
            _own106 = true;
            _106 = new Npc106 { Name = "SCP-106 (011)", Player = Player, Facility = Facility, ProcessMode = Node.ProcessModeEnum.Pausable, State = 999999, HuntsPeople = false };
            if (root != null) _106.OnCatch = root.MoveToPocketDimension;
            A.GetParent().AddChild(_106);
            _106.B = new Vector3(0, -30, 0);
        }
    }

    // ---------------------------------------------------------------- models

    void Tree(Vector3 at, float scale, float yaw)
    {
        var t = Kit.Prop("GFX\\map\\forest\\detail\\treetest4.b3d", at, yaw, scale * 28f, false);
        Kit.Collider(at + new Vector3(0, 1.5f, 0), new Vector3(0.5f, 3f, 0.5f));
        if (t == null) return;
        // a mulch ring
        Cyl(Root, at + new Vector3(0, 0.015f, 0), 1.1f, 0.03f, Solid(new Color(0.22f, 0.14f, 0.09f), 1f), null, 20);
    }

    void Bench(Vector3 at, float yaw)
    {
        var n = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
        Root.AddChild(n);
        var wood = AnnexKit.Mat("wood.jpg", new Color(0.8f, 0.6f, 0.45f));
        var iron = Solid(new Color(0.1f, 0.11f, 0.1f), 0.5f, 0.6f);
        for (int i = 0; i < 4; i++) Box(n, new Vector3(0, 0.45f, -0.18f + i * 0.12f), new Vector3(1.8f, 0.035f, 0.09f), wood);
        for (int i = 0; i < 3; i++) Box(n, new Vector3(0, 0.62f + i * 0.13f, 0.27f + i * 0.02f), new Vector3(1.8f, 0.09f, 0.03f), wood, new Vector3(-12, 0, 0));
        foreach (float x in new[] { -0.78f, 0.78f })
        {
            Box(n, new Vector3(x, 0.22f, -0.16f), new Vector3(0.05f, 0.44f, 0.05f), iron);
            Box(n, new Vector3(x, 0.45f, 0.26f), new Vector3(0.05f, 0.9f, 0.05f), iron, new Vector3(-8, 0, 0));
            Box(n, new Vector3(x, 0.62f, 0.02f), new Vector3(0.044f, 0.04f, 0.5f), iron);
        }
        Kit.Collider(at + new Vector3(0, 0.2345f, 0), new Vector3(yaw % 180 == 0 ? 1.8f : 0.6f, 0.469f, yaw % 180 == 0 ? 0.6f : 1.8f));
    }

    void LampPost(Vector3 at)
    {
        var iron = Solid(new Color(0.08f, 0.09f, 0.08f), 0.45f, 0.6f);
        Cyl(Root, at + new Vector3(0, 0.15f, 0), 0.14f, 0.3f, iron, null, 12, 0.1f);
        Cyl(Root, at + new Vector3(0, 1.6f, 0), 0.045f, 2.9f, iron, null, 10);
        Cyl(Root, at + new Vector3(0, 3.1f, 0), 0.09f, 0.12f, iron, null, 10);
        Ball(Root, at + new Vector3(0, 3.35f, 0), 0.22f, Solid(new Color(1f, 0.92f, 0.75f), 0.3f, 0, 0.9f));
        Root.AddChild(new OmniLight3D { Position = at + new Vector3(0, 3.35f, 0), LightColor = new Color(1f, 0.85f, 0.6f), LightEnergy = 0.5f, OmniRange = 5 });
        Kit.Collider(at + new Vector3(0, 1.6f, 0), new Vector3(0.2f, 3.2f, 0.2f));
    }

    void Railing(float r)
    {
        var iron = Solid(new Color(0.1f, 0.1f, 0.1f), 0.45f, 0.6f);
        for (int k = 0; k < 36; k++)
        {
            float a = k / 36f * Mathf.Tau;
            if (Mathf.Abs(Mathf.Wrap(a - Mathf.Pi * 1.5f, -Mathf.Pi, Mathf.Pi)) < 0.25f) continue; // gap toward the door
            var p = Base + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
            Cyl(Root, p + new Vector3(0, 0.38f, 0), 0.015f, 0.76f, iron, null, 6);
            Ball(Root, p + new Vector3(0, 0.78f, 0), 0.03f, iron);
            float a2 = (k + 1) / 36f * Mathf.Tau;
            var p2 = Base + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * r;
            if (Mathf.Abs(Mathf.Wrap(a2 - Mathf.Pi * 1.5f, -Mathf.Pi, Mathf.Pi)) < 0.25f) continue;
            var mid = (p + p2) / 2;
            Box(Root, mid + new Vector3(0, 0.7f, 0), new Vector3(0.025f, 0.025f, p.DistanceTo(p2)), iron, new Vector3(0, Mathf.RadToDeg(Mathf.Atan2(p2.X - p.X, p2.Z - p.Z)), 0));
        }
    }

    /// <summary>The soldier: CB's human model in granite, at ease, with a kepi, a cartridge box and his musket.</summary>
    void Statue(Material granite)
    {
        _statue = new Node3D { Name = "SCP-011", Position = Base + new Vector3(0, PlinthTop, 0), RotationDegrees = Vector3.Zero };
        Root.AddChild(_statue);
        var path = GamePaths.Resolve("GFX\\npcs\\classd.b3d");
        var body = ModelBuilder.Instantiate(path) ?? new Node3D();
        if (ModelBuilder.GetData(path) is { } md && ModelAnimator.For(body, md) is { } anim) anim.SetFrame(215);
        SetupArms(body);
        var stone = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(AssetPath("granite.png")), AlbedoColor = new Color(0.92f, 0.92f, 0.9f), Uv1Scale = new Vector3(3, 3, 1) };
        MatteShading(stone);
        void Paint(Node n)
        {
            if (n is MeshInstance3D mi) { mi.MaterialOverride = stone; for (int i = 0; i < (mi.Mesh?.GetSurfaceCount() ?? 0); i++) mi.SetSurfaceOverrideMaterial(i, stone); }
            foreach (var c in n.GetChildren()) Paint(c);
        }
        Paint(body);
        _statue.AddChild(body);
        // scale to 1.95 m and stand the feet on the plinth
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(body, Transform3D.Identity);
        float s = box.Size.Y > 0.001f ? 1.95f / box.Size.Y : 1f;
        body.Scale = Vector3.One * s;
        body.Position = new Vector3(0, -box.Position.Y * s, 0);
        body.RotationDegrees = new Vector3(0, 180, 0); // the model faces +z; the statue faces its -z
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 1.78f, 0) };
        _statue.AddChild(head);
        // kepi: a slanted crown and a short visor
        Cyl(head, new Vector3(0, 0.12f, 0.01f), 0.105f, 0.12f, stone, new Vector3(-8, 0, 0), 16, 0.095f);
        Box(head, new Vector3(0, 0.07f, -0.11f), new Vector3(0.17f, 0.015f, 0.08f), stone, new Vector3(12, 0, 0));
        // cartridge box and belt
        Box(_statue, new Vector3(0.17f, 0.98f, 0.12f), new Vector3(0.14f, 0.11f, 0.06f), stone);
        Box(_statue, new Vector3(0, 1.0f, 0), new Vector3(0.42f, 0.05f, 0.27f), stone);
        // the musket: at rest it stands by his right foot (butt on the stone, his right hand on the
        // barrel); raised, it points ahead with the butt in his right shoulder and his left hand under
        // the barrel. (His right is the statue's -x: the body model is turned 180°.)
        _musket = new Node3D { Name = "Musket", Position = MusketRest };
        _statue.AddChild(_musket);
        Cyl(_musket, new Vector3(0, -0.15f, 0), 0.014f, 1.05f, stone, null, 10);           // barrel (pointing up along +y)
        Box(_musket, new Vector3(0, -0.85f, 0.02f), new Vector3(0.05f, 0.55f, 0.08f), stone); // stock
        Box(_musket, new Vector3(0, -1.1f, 0.045f), new Vector3(0.056f, 0.14f, 0.12f), stone); // butt
        Cyl(_musket, new Vector3(0, 0.5f, 0), 0.006f, 0.32f, stone, null, 6, 0.002f);      // bayonet
        _muzzle = new Node3D { Position = new Vector3(0, 0.36f, 0) };
        _musket.AddChild(_muzzle);
        _flash = new OmniLight3D { LightColor = new Color(1f, 0.8f, 0.5f), LightEnergy = 0, OmniRange = 9 };
        _muzzle.AddChild(_flash);
        // the plinth's top carries the kicked-up dust of his footsteps
    }

    // ---------------------------------------------------------------- arms on the musket

    // musket pivot (statue space): the barrel runs along the node's +y, the butt is 1.17 m below it
    static readonly Vector3 MusketRest = new(-0.30f, 1.17f, -0.06f);
    static readonly Vector3 MusketAim = new(-0.15f, 1.50f, -1.10f);
    Skeleton3D? _sk;
    int _rUp = -1, _rFore, _rHand, _rTwist, _lUp = -1, _lFore, _lHand, _lTwist;
    readonly Dictionary<int, Quaternion> _armBase = new();

    /// <summary>Finds the Biped arm bones of the statue's body and remembers their posed rotations.</summary>
    void SetupArms(Node body)
    {
        _sk = FindSkeleton(body);
        if (_sk == null) return;
        int B(string n) => _sk.FindBone(n);
        _rUp = B("Bip01_R_UpperArm"); _rFore = B("Bip01_R_Forearm"); _rHand = B("Bip01_R_Hand"); _rTwist = B("Bip01_RUpArmTwist");
        _lUp = B("Bip01_L_UpperArm"); _lFore = B("Bip01_L_Forearm"); _lHand = B("Bip01_L_Hand"); _lTwist = B("Bip01_LUpArmTwist");
        foreach (int b in new[] { _rUp, _rFore, _rTwist, _lUp, _lFore, _lTwist }) if (b >= 0) _armBase[b] = _sk.GetBonePoseRotation(b);
    }

    static Skeleton3D? FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var c in n.GetChildren()) if (FindSkeleton(c) is { } f) return f;
        return null;
    }

    /// <summary>Hands on the musket: the right hand always (barrel at rest, stock wrist raised), the
    /// left hand under the barrel as it comes up. Two-bone IK on the statue's own arm bones.</summary>
    void UpdateArms(float raise)
    {
        if (_sk == null || _rUp < 0 || _lUp < 0) return;
        foreach (var (b, q) in _armBase) _sk.SetBonePoseRotation(b, q);
        var right = _musket.ToGlobal(new Vector3(0.05f, Mathf.Lerp(-0.24f, -0.70f, raise), 0.02f));
        var left = _musket.ToGlobal(new Vector3(0, -0.22f, 0.03f));
        var st = _statue.GlobalBasis;
        ArmIK(_rUp, _rFore, _rHand, _rTwist, right, st * new Vector3(-1f, -1f, 0.4f), 1f);
        ArmIK(_lUp, _lFore, _lHand, _lTwist, left, st * new Vector3(0.6f, -1f, 0.2f), raise);
    }

    void ArmIK(int up, int fore, int hand, int twist, Vector3 targetWorld, Vector3 poleWorld, float weight)
    {
        if (weight <= 0.001f || _sk == null) return;
        var inv = _sk.GlobalTransform.AffineInverse();
        var U = _sk.GetBoneGlobalPose(up); var F = _sk.GetBoneGlobalPose(fore); var H = _sk.GetBoneGlobalPose(hand);
        var T = H.Origin.Lerp(inv * targetWorld, weight);
        var pole = (inv.Basis * poleWorld).Normalized();
        float a = U.Origin.DistanceTo(F.Origin), b = F.Origin.DistanceTo(H.Origin);
        var toT = T - U.Origin;
        float d = Mathf.Clamp(toT.Length(), 0.05f * (a + b), (a + b) * 0.999f);
        var dir = toT.Normalized();
        float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1), sinA = Mathf.Sqrt(1 - cosA * cosA);
        var perp = pole - dir * pole.Dot(dir);
        if (perp.LengthSquared() < 1e-6f) perp = dir.Cross(Vector3.Up);
        perp = perp.Normalized();
        var E = U.Origin + dir * a * cosA + perp * a * sinA;
        var q1 = new Quaternion((F.Origin - U.Origin).Normalized(), (E - U.Origin).Normalized());
        SetGlobalRot(up, q1 * U.Basis.GetRotationQuaternion());
        if (twist >= 0) SetGlobalRot(twist, q1 * _sk.GetBoneGlobalPose(twist).Basis.GetRotationQuaternion());
        F = _sk.GetBoneGlobalPose(fore); H = _sk.GetBoneGlobalPose(hand);
        var q2 = new Quaternion((H.Origin - F.Origin).Normalized(), (T - F.Origin).Normalized());
        SetGlobalRot(fore, q2 * F.Basis.GetRotationQuaternion());
    }

    void SetGlobalRot(int bone, Quaternion g)
    {
        int p = _sk!.GetBoneParent(bone);
        var pg = p >= 0 ? _sk.GetBoneGlobalPose(p).Basis.GetRotationQuaternion() : Quaternion.Identity;
        _sk.SetBonePoseRotation(bone, (pg.Inverse() * g).Normalized());
    }

    // ---------------------------------------------------------------- behaviour

    bool Active106 => _106 != null && GodotObject.IsInstanceValid(_106) && !_106.Idle && _106.State <= 0 && !WorldState.Contained106;
    Vector3 Local106 => L(_106!.GlobalPosition);

    public override void Tick(float ft)
    {
        if (!GodotObject.IsInstanceValid(_statue)) return;
        bool inside = PlayerInside;

        // our own 106 rises from the plinth a while after you walk in
        if (_own106 && _106 != null && !WorldState.Contained106 && _106.State > 0)
        {
            if (inside && Player.KillTimer >= 0) _emergeIn -= ft;
            if (_emergeIn <= 0) Emerge();
        }

        _rampage = Active106 && InsideLocal(Local106, 6f);
        if (_rampage && !_wasRampage)
        {
            Sound("SFX\\SCP\\173\\StoneDrag.ogg", _statue.Position + Vector3.Up, 14);
            SayNear(_statue, "A grinding of stone: the statue turns on its plinth and brings its musket up.", 5);
            _goodShot = false;
        }
        if (!_rampage && _wasRampage && _shots > 0) _goodShot = true;
        _wasRampage = _rampage;

        // turn and aim
        float want = _rampage ? Mathf.RadToDeg(Mathf.Atan2(-(Local106.X - _statue.Position.X), -(Local106.Z - _statue.Position.Z))) : 0;
        float diff = Mathf.Wrap(want - _yaw, -180, 180);
        float step = Mathf.Clamp(diff, -1.6f * ft, 1.6f * ft);
        _yaw += step;
        _statue.RotationDegrees = new Vector3(0, _yaw, 0);
        _grind -= ft;
        if (Mathf.Abs(step) > 0.5f && _grind <= 0) { Sound("SFX\\SCP\\173\\StoneDrag.ogg", _statue.Position + Vector3.Up, 12, 0.6f); _grind = 70 * 1.4f; }
        // he steps down off the plinth to fight (and back up when it's over): a hop with a thud
        float wasDown = _down;
        bool aiming = _rampage || _forceAim;
        bool wantDown = aiming || _raise > 0.05f;
        if (wantDown || _raise <= 0.05f) _down = Mathf.MoveToward(_down, wantDown ? 1 : 0, 0.022f * ft);
        if ((wasDown < 1 && _down >= 1) || (wasDown > 0 && _down <= 0)) { Sound("SFX\\SCP\\173\\StoneDrag.ogg", _statue.Position, 14); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f); }
        var top = Base + new Vector3(0, PlinthTop, 0);
        _statue.Position = top.Lerp(StepDown, _down) + Vector3.Up * (Mathf.Sin(_down * Mathf.Pi) * 0.6f);
        _raise = Mathf.MoveToward(_raise, aiming && _down >= 1 ? 1 : 0, 0.02f * ft);
        float r = Mathf.SmoothStep(0, 1, _raise);
        _musket.RotationDegrees = new Vector3(-90 * r, 0, 0);
        _musket.Position = MusketRest.Lerp(MusketAim, r);
        UpdateArms(r);

        if (_rampage)
        {
            _reload -= ft;
            _barkT -= ft;
            if (_barkT <= 0) { SayNear(_statue, Barks[Rand(0, Barks.Length - 1)], 4); _barkT = 70 * Rnd(7, 12); }
            if (_reload <= 0 && _raise > 0.95f && Mathf.Abs(diff) < 6) Fire();
        }
        if (_flashT > 0) { _flashT -= ft; _flash.LightEnergy = Mathf.Max(0, _flashT / 6f) * 6f; }
    }

    static readonly string[] Barks =
    {
        "\"Halt! You'll not take one step more, you rotted devil!\"",
        "\"Get down, friend! Get down and stay down!\"",
        "\"Back into the ground with you!\"",
        "\"Stand clear of my line, I said!\"",
    };

    void Emerge()
    {
        var at = W(Base + new Vector3(0, 0, -1.7f));
        var b = ToBlitz(at);
        _106!.B = new Vector3(b.X, b.Y - 1.2f, b.Z);
        _106.PrevY = ToBlitz(Player.GlobalPosition).Y;
        _106.Frame = 110;
        _106.State = 0;
        _106.Yaw = YawToward(at, Player.GlobalPosition);
        Decals.Spawn(A.GetParent(), 0, new Vector3(b.X, b.Y + 0.01f, b.Z), 90, Rand(0, 360), 0, 0.05f, 0.8f)?.Grow(0.001f);
        Decals.Spawn(A.GetParent(), 0, ToBlitz(W(Base + new Vector3(0, 1.3f, -0.77f))), 0, RootYawDeg, 0, 0.6f, 0.9f);
        Sound("SFX\\SCP\\106\\Decay0.ogg", Base + new Vector3(0, 1, -1.7f), 14);
        Sound("SFX\\SCP\\106\\WallDecay1.ogg", Base + new Vector3(0, 1.3f, -0.8f), 14);
        _emergeIn = 70 * Rnd(150, 240);
        GD.Print("SCP-011: 106 rises out of the plinth");
    }

    void Fire()
    {
        _reload = 70 * Rnd(2.6f, 3.4f);
        _shots++;
        _flashT = 6;
        var from = _muzzle.GlobalPosition;
        var target = _106!.GlobalPosition + Vector3.Up * 1.3f; // his head
        var dir = (target - from).Normalized();
        Sfx.Play3D(_muzzle, Rand(0, 1) == 0 ? "SFX\\General\\Gunshot.ogg" : "SFX\\General\\Gunshot2.ogg", 30);
        // smoke puff
        var smoke = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.8f, 0.78f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var puff = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.2f, Height = 0.4f }, MaterialOverride = smoke, Position = from + dir * 0.3f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        A.GetParent().AddChild(puff);
        var tw = puff.CreateTween();
        tw.TweenProperty(puff, "scale", Vector3.One * 4f, 2.5f);
        tw.Parallel().TweenProperty(puff, "position", puff.Position + Vector3.Up * 0.8f, 2.5f);
        tw.Parallel().TweenProperty(smoke, "albedo_color:a", 0f, 2.5f);
        tw.TweenCallback(Callable.From(puff.QueueFree));

        // the ball goes through 106 and on: anyone standing near the line is hit
        // closest approach of the line to the player's body (feet to head)
        var eye = Player.Camera.GlobalPosition + Vector3.Down * 0.35f;
        var chest = eye;
        float t = 0, off = 99;
        for (float h = -1.3f; h <= 0.4f; h += 0.1f)
        {
            var p = eye + Vector3.Up * h;
            float tt = (p - from).Dot(dir);
            float d = (from + dir * tt).DistanceTo(p);
            if (d < off) { off = d; t = tt; chest = p; }
        }
        bool clear = true;
        if (t > 0)
        {
            var q = ScpcbD.Core.Ray.Q(from, chest, 1, new Godot.Collections.Array<Rid> { Player.GetRid() });
            clear = Player.GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
        }
        if (Log) GD.Print($"SCP-011 shot: muzzle {L(from):0.00} 106 {L(target):0.00} t {t:0.0} off {off:0.00} clear {clear}");
        if (t > 0 && t < 35 && off < 0.55f && clear && Player.KillTimer >= 0)
        {
            Player.Shot(1f, false, "Subject D-9341. Killed by a single spherical granite projectile, recovered from the chest cavity. The projectile matches the stone of SCP-011's musket. Agents note that SCP-106 was standing between the subject and SCP-011 at the time.");
            if (Player.KillTimer >= 0) Say("Stone dust and blood. The statue's shot went straight through the old man and into you.", 5);
        }
        else
        {
            // the ball strikes something past 106: a puff of dust there
            var q = ScpcbD.Core.Ray.Q(from + dir * 0.5f, from + dir * 40f, 1, new Godot.Collections.Array<Rid> { Player.GetRid() });
            var hit = Player.GetWorld3D().DirectSpaceState.IntersectRay(q);
            if (hit.Count > 0)
            {
                var hp = (Vector3)hit["position"];
                Decals.Spawn(A.GetParent(), Rand(13, 14), ToBlitz(hp + ((Vector3)hit["normal"]) * 0.01f), 0, 0, 0, 0.12f, 0.9f);
            }
        }
        if (_106 != null) Sfx.Play3D(_106, "SFX\\SCP\\106\\Laugh.ogg", 14, 0.6f);
    }

    // ---------------------------------------------------------------- talking

    void Talk()
    {
        _talks++;
        var opts = new List<string> { "Who are you?", "What's going on in the facility?", "The birds?" };
        if (_goodShot) opts.Insert(0, "Good shot!");
        if (_own106 || _106 != null) opts.Add("That old man who came out of your plinth...");
        opts.Add("Goodbye.");
        string hello = _talks == 1
            ? "Evening. You're not one of my caretakers. Mind the step, it's slick."
            : "Back again, friend? Pull up a bench.";
        if (_talks == 1) Say("The statue's eyes slide down to you with a faint grinding of stone.", 5);
        A.Ui.ShowDialog("SCP-011", hello, opts.ToArray(), pick =>
        {
            if (pick < 0 || pick >= opts.Count) return;
            string o = opts[pick];
            if (o.StartsWith("Good")) { _goodShot = false; A.Ui.ShowDialog("SCP-011", "Thank you. ...Doesn't do a thing to him, mind. But it gives him something to think about.", new[] { "..." }, null); }
            else if (o.StartsWith("Who")) A.Ui.ShowDialog("SCP-011", "Stood on a green in Vermont for a hundred-odd years, keeping watch for boys who never came home. Then one spring I could move my eyes. Now I read, mostly. The caretakers bring me books.", new[] { "..." }, null);
            else if (o.StartsWith("What")) A.Ui.ShowDialog("SCP-011", "Alarms, a while ago. Folks running past the door, and none of them stopped for the park. I'd not go toward the heavy doors at the far end, friend. Something dragged itself that way.", new[] { "Thanks." }, null);
            else if (o.StartsWith("The birds")) A.Ui.ShowDialog("SCP-011", "I used to shoot them. They'd settle on my hat and do their business on me, and a man can only take so much. I gave it up in oh-one. There's no birds in here anyhow. The roof's not real, you know. It's lights.", new[] { "..." }, null);
            else if (o.StartsWith("That old")) A.Ui.ShowDialog("SCP-011", WorldState.Contained106 || (_106 != null && _106.State > 0)
                ? "Rotten old fellow. Comes up through my stone like it's mud, and the smell, Lord. He's gone back down for now. When he comes, you stay out from between him and me. My shot goes right through him, and it won't stop for you."
                : "He's here! Get behind me, friend, or better, get clear!", new[] { "I will." }, null);
        });
    }

    // ---------------------------------------------------------------- documents

    const string DocText =
        "Item #: SCP-011\nObject Class: Safe\n\n" +
        "Special Containment Procedures: SCP-011 has been moved from its original site to the Memorial Park " +
        "recreation area, its plinth rebuilt stone for stone. Two caretakers clean SCP-011 and its surroundings daily " +
        "and log anything unusual. **Personnel are not to stand between SCP-011 and any target it is aiming at.**\n\n" +
        "Description: SCP-011 is a Civil War memorial statue of a young soldier holding a musket at his side, carved " +
        "from local granite, formerly of Woodstock, Vermont. It is sentient and can move, which produces a soft grinding " +
        "sound but does it no damage. It used to raise its musket to shoot birds that landed or defecated on it; it has " +
        "only ever been seen loading granite shot and granite powder, yet the shots sound like an ordinary firearm.\n\n" +
        "SCP-011 has since reached a human level of self-awareness and is polite and articulate.\n\n" +
        "Addendum 011-B: On ██/██, SCP-106 surfaced through SCP-011's plinth during a breach. SCP-011 fired on it " +
        "repeatedly. The shots had no effect on SCP-106 and passed through it, wounding a caretaker standing behind it. " +
        "SCP-011 stops firing as soon as SCP-106 leaves the area.\n\n" +
        "— original article: Proxtown (CC BY-SA 3.0); image: nthdayoncaprica";

    const string BriefText =
        "MAINTENANCE BRIEF #011-1\nClearance 2/011\n\n" +
        "Timeline of SCP-011's activity, for caretaking staff:\n\n" +
        "**1995**  Eyes first seen to move. First musket shot. Begins shooting birds from the sky.\n" +
        "**1996**  Registered as SCP-011. Containment begins.\n" +
        "**1997**  Seen moving casually and looking around.\n" +
        "**2000**  A caretaker says \"Good shot!\". It replies \"Thank you\": first speech.\n" +
        "**2001**  First conversation with a caretaker. Bird shooting stops.\n" +
        "**2002**  Steps down from its pedestal at a caretaker's request.\n" +
        "**2003-04**  Reaches human-level self-awareness.\n" +
        "**2004**  Containment procedures dropped. Constant observation continues.\n" +
        "**2006**  Latest psychological test: IQ 133.\n";

    const string NoteText =
        "Marcy -\n\nHe asked for the rest of the Grant memoirs, and the brush with the soft bristles, not the wire one. " +
        "He says the wire one tickles.\n\nAlso, he's asked me twice now whether you're working Thursday. I think he's sweet on you.\n\n- Tom";

    public override void Test(string arg)
    {
        if (arg == "106") Emerge();
        else if (arg == "aim") _forceAim = true;
        else if (arg == "bones")
        {
            void V(Node x) { if (x is Skeleton3D sk) for (int i = 0; i < sk.GetBoneCount(); i++) GD.Print($"[bone] {i} {sk.GetBoneName(i)} parent {sk.GetBoneParent(i)} rest {sk.GetBoneRest(i).Origin} global {sk.GetBoneGlobalPose(i).Origin}"); foreach (var c in x.GetChildren()) V(c); }
            V(_statue);
        }
        else Talk();
    }

    static readonly bool Log = ScpcbD.Core.CmdArgs.All.Contains("--annexlog");
    public override string Describe() =>
        $"106 {(_106 == null ? "-" : _106.State > 0 ? $"under {_106.State / 70:0}s" : "up")} emerge {_emergeIn / 70:0}s rampage {_rampage} shots {_shots}";
}
