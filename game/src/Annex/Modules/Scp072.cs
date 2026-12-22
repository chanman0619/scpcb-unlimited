using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-072 "The Foot of the Bed" (Kate McTiriss). Safe, no level or site stated: Light Containment, Level 2 (the Safe
/// default). A dim holding cell with the four-poster that is SCP-072 and three twin beds the thing has got into (user
/// 2026-12-14: no spreading - only this cell's beds are infected), a "NO BEDDING WITHIN 15 M" stencil, an observation
/// slit and a lux meter on the wall by the lamp switch.
/// User-approved card 2026-12-14: resting on a bed anywhere (AnnexRest) restores stamina, clears blur and stops light
/// bleeding. Resting on one of these beds in the dark (the lamp off, or the breach-damaged bulb flickering out) and
/// something under it takes a foot: paralysis, a fade to the taps and the cutting, then a permanent limp with no
/// sprinting. SCP-500 regrows it; SCP-427 doesn't. Tells: a pool of shadow at the foot of the bed when it's dark. A
/// hazmat suit (it covers the feet) is safe, and so is a lit lamp (over 5 lux at the bed).
/// </summary>
public sealed class Scp072 : AnnexModule
{
    public override string Number => "072";
    public override string Title => "The Foot of the Bed";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9f;
    public override float Depth => 11f;
    public override int EntranceKey => 2;   // Safe, no level stated: the Level 2 default

    const float H = 2.8f, CellZ = 3.2f;
    static readonly Vector3 PosterAt = new(0, 0, 8.9f), LampAt = new(0, H - 0.12f, 7.0f), SwitchAt = new(3.55f, 1.25f, CellZ - WallT / 2 - 0.013f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>A foot gone (the player): limps, can't sprint, until SCP-500.</summary>
    public static bool FootLost;
    bool _lampOn = true;
    float _flickerT = 70 * 25, _offFor;
    OmniLight3D _lamp = null!;
    MeshInstance3D _bulb = null!;
    StandardMaterial3D _bulbMat = null!;
    Label3D _lux = null!;
    Node3D _switch = null!;
    readonly System.Collections.Generic.List<Node3D> _beds = new();
    readonly System.Collections.Generic.List<Shade> _shades = new();
    Node3D _hand = null!;
    float _take = -1;          // the hand at work (ticks), -1 none
    float _darkRest;           // ticks rested in the dark on one of these beds
    NpcHuman? _limper;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.4f, 0, CellZ + 1.2f), PosterAt + new Vector3(0, 0.7f, -0.6f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        FootLost = false;
        // ---- the observation room: the slit, the switch and lux meter, the stencil, the duty desk
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(1f, 0.95f, 0.86f), 0.8f, 7);
        Partition(new Vector3(-hw, 0, CellZ), new Vector3(hw, 0, CellZ), H, wall,
            new AnnexKit.Hole(hw - 1.6f, 2.4f, 1.0f, 1.9f, true),                                    // the observation window
            new AnnexKit.Hole(hw + 2.3f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(2.3f, 0, CellZ), 0, 2);
        WallMount(Kit.Plate("SCP-072\nKEEP CELL LAMP LIT\nMIN. 5 LUX AT ALL TIMES", new Vector3(-2.65f, 1.75f, CellZ - WallT / 2 - 0.004f), 180, 0.62f, AnnexPlates.Style.Caution), "072 lux rule");
        // the floor stencil (user card: 'NO BEDDING WITHIN 15 M'), painted across the floor in front of the cell door
        var stencil = Kit.Plate("NO BEDDING WITHIN 15 M", new Vector3(-0.6f, 0.004f, 1.9f), 0, 2.2f, AnnexPlates.Style.Hazard);
        stencil.RotationDegrees = new Vector3(-90, 180, 0);
        // the lamp switch (the cell's own light) and the lux meter beside it
        _switch = new Node3D { Position = SwitchAt };   // its face toward the observation room (-z)
        Root.AddChild(_switch);
        AnnexMesh.Box(_switch, Vector3.Zero, new Vector3(0.09f, 0.14f, 0.02f), AnnexMesh.Solid(new Color(0.86f, 0.85f, 0.8f), 0.6f));
        var toggle = AnnexMesh.Box(_switch, new Vector3(0, 0, -0.016f), new Vector3(0.02f, 0.045f, 0.018f), AnnexMesh.Solid(new Color(0.94f, 0.93f, 0.9f), 0.5f));
        toggle.Name = "Toggle";
        Click(_switch, 1.6f, () => SetLamp(!_lampOn, true));
        // the lux meter beside the switch, flat on the wall (on the far side from the door), readable from the room
        var meter = new Node3D { Position = new Vector3(SwitchAt.X + 0.42f, 1.45f, CellZ - WallT / 2 - 0.02f) };
        Root.AddChild(meter);
        AnnexMesh.Box(meter, Vector3.Zero, new Vector3(0.3f, 0.18f, 0.04f), AnnexMesh.Solid(new Color(0.22f, 0.23f, 0.24f), 0.5f, 0.5f));
        _lux = new Label3D { Position = new Vector3(0, 0, -0.022f), RotationDegrees = new Vector3(0, 180, 0), PixelSize = 0.0018f, FontSize = 40, Modulate = new Color(0.5f, 1f, 0.55f), OutlineSize = 0, Text = "" };
        meter.AddChild(_lux);
        WallMount(meter, "072 lux meter");
        Model("desk", new Vector3(-hw + 0.7f, 0, 1.4f), -90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 1.4f), 90, 1f, false);
        Doc("Document SCP-072", DocText, new Vector3(-hw + 0.7f, 0.79f, 1.1f));
        Doc("Incident Report 072-4", Incident, new Vector3(-hw + 0.7f, 0.79f, 1.8f));
        // ---- the cell: dim, the four-poster against the back wall, three twin beds along the sides
        _lamp = Kit.Light(LampAt, new Color(1f, 0.9f, 0.72f), 0.55f, 7, false, false);
        _bulbMat = AnnexMesh.Solid(new Color(1f, 0.92f, 0.75f), 0.5f);
        _bulbMat.EmissionEnabled = true; _bulbMat.Emission = new Color(1f, 0.88f, 0.6f); _bulbMat.EmissionEnergyMultiplier = 1.6f;
        _bulb = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.1f, RadialSegments = 10, Rings = 6 }, MaterialOverride = _bulbMat, Position = LampAt + new Vector3(0, -0.06f, 0) };
        Root.AddChild(_bulb);
        Kit.Cylinder(LampAt + new Vector3(0, 0.05f, 0), 0.008f, 0.12f, AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f), false);   // the flex
        var poster = FourPoster(PosterAt);
        _beds.Add(poster);
        AnnexRest.Register(this, poster, PosterAt + new Vector3(0, 0.72f, 0.55f), 0);
        _shades.Add(new Shade(this, _beds[0], PosterAt, 0, 1.12f, 0.63f));
        foreach (var (at, yaw) in new[] { (new Vector3(-hw + 1.15f, 0, 5.0f), -90f), (new Vector3(-hw + 1.15f, 0, 7.0f), -90f), (new Vector3(hw - 1.15f, 0, 5.6f), 90f) })
        {
            var b = Model("bed", at, yaw, true);
            _beds.Add(b);
            _shades.Add(new Shade(this, b, at, yaw, 1.02f, 0.5f));
        }
        // SCP-072 itself: a shadow crouched at the foot of every bed in here, barely there; darker when the light goes
        _hand = Hand();
        _hand.Visible = false;
        Root.AddChild(_hand);
        // a Class-D who slept in here: limping, pale, by the desk (an NPC found limping, per the card)
        if (!Annex.PhotoMode)
        {
            _limper = Human(NpcHuman.Kind.ClassD, new Vector3(-1.2f, 0, 2.3f), 160, "D-4471");
            _limper.CustomTalk = () => Say("D-4471: \"Don't. Don't lie down in there. It was dark for a second - one second - and I couldn't move, and something was tapping at my feet...\" He won't look at his left shoe. It's flat at the front.", 8);
            _limper.NoGroup = true;
        }
        AnnexRest.Resting += OnRest;
        AnnexEffects.CuredAll += () => { if (FootLost) { FootLost = false; Say("You feel something move inside your shoe. Toes. Your foot is whole again.", 6); } };
        RestBody.Missing = side => side == 0 && FootLost;   // lying down again, the left foot isn't there
        AnnexEffects.Debuffs.Add(() => FootLost ? ("limp", "Lost foot", true, -1) : null);
        var prevCap = Player.StaminaCap;
        Player.StaminaCap = () => Mathf.Min(prevCap?.Invoke() ?? float.MaxValue, FootLost ? 0f : float.MaxValue);
    }

    /// <summary>The four-poster: dark wood posts, a canopy frame with heavy curtains tied back, a deep mattress.</summary>
    Node3D FourPoster(Vector3 at)
    {
        var n = new Node3D { Position = at };
        Root.AddChild(n);
        var wood = AnnexMesh.Solid(new Color(0.28f, 0.17f, 0.1f), 0.7f);
        var cloth = AnnexKit.Mat("cloth.jpg");
        var drape = AnnexMesh.Solid(new Color(0.36f, 0.1f, 0.12f), 1f);
        float w = 1.5f, l = 2.1f, top = 2.15f;
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
        {
            AnnexMesh.Cyl(n, new Vector3(sx * (w / 2 + 0.03f), top / 2, sz * (l / 2 + 0.03f)), 0.045f, top, wood, null, 12);
            AnnexMesh.Ball(n, new Vector3(sx * (w / 2 + 0.03f), top + 0.04f, sz * (l / 2 + 0.03f)), 0.06f, wood);
        }
        // canopy rails
        foreach (int sz in new[] { -1, 1 }) AnnexMesh.Box(n, new Vector3(0, top - 0.06f, sz * (l / 2 + 0.03f)), new Vector3(w + 0.06f, 0.08f, 0.06f), wood);
        foreach (int sx in new[] { -1, 1 }) AnnexMesh.Box(n, new Vector3(sx * (w / 2 + 0.03f), top - 0.06f, 0), new Vector3(0.06f, 0.08f, l - 0.02f), wood);
        AnnexMesh.Box(n, new Vector3(0, top - 0.035f, 0), new Vector3(w - 0.02f, 0.01f, l - 0.06f), drape);   // the tester
        // side rails, headboard, footboard
        foreach (int sx in new[] { -1, 1 }) AnnexMesh.Box(n, new Vector3(sx * (w / 2), 0.32f, 0), new Vector3(0.05f, 0.18f, l - 0.06f), wood);
        AnnexMesh.Box(n, new Vector3(0, 0.75f, l / 2), new Vector3(w - 0.04f, 1.0f, 0.06f), wood);
        AnnexMesh.Box(n, new Vector3(0, 0.42f, -l / 2), new Vector3(w - 0.04f, 0.42f, 0.06f), wood);
        // the mattress, the coverlet, pillows
        AnnexMesh.Box(n, new Vector3(0, 0.5f, 0.0f), new Vector3(w - 0.1f, 0.26f, l - 0.14f), AnnexMesh.Solid(new Color(0.85f, 0.83f, 0.78f), 0.9f));
        AnnexMesh.Box(n, new Vector3(0, 0.64f, -0.25f), new Vector3(w - 0.06f, 0.035f, l - 0.6f), cloth);
        foreach (float x in new[] { -0.36f, 0.36f }) AnnexMesh.Box(n, new Vector3(x, 0.69f, 0.78f), new Vector3(0.6f, 0.12f, 0.34f), AnnexMesh.Solid(new Color(0.93f, 0.92f, 0.88f), 0.9f));
        // curtains tied back at the four posts
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            AnnexMesh.Box(n, new Vector3(sx * (w / 2 - 0.02f), 1.25f, sz * (l / 2 - 0.14f)), new Vector3(0.1f, 1.7f, 0.2f), drape);
        // the dark under it: a valance to the floor all round, so nothing shows below
        foreach (int sx in new[] { -1, 1 }) AnnexMesh.Box(n, new Vector3(sx * (w / 2 + 0.035f), 0.18f, 0), new Vector3(0.012f, 0.3f, l - 0.06f), drape);
        AnnexMesh.Box(n, new Vector3(0, 0.12f, -l / 2 - 0.035f), new Vector3(w - 0.04f, 0.2f, 0.012f), drape);
        Kit.Collider(at + new Vector3(0, 0.4f, 0), new Vector3(w + 0.1f, 0.8f, l + 0.1f));
        return n;
    }

    // ---------------------------------------------------------------- the shadow at the foot of the bed

    /// <summary>Soft dark matter: unshaded black whose alpha falls away toward the silhouette's edges, so it reads as a
    /// shadow standing in the air rather than a solid thing.</summary>
    static Shader? _shadeShader, _poolShader;
    static ShaderMaterial ShadeMat()
    {
        _shadeShader ??= new Shader { Code = @"shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled;
uniform float alpha = 0.1;
uniform float edge = 3.0;
uniform float rim = 0.0;
void fragment() {
    float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
    float waver = 0.75 + 0.25 * sin(TIME * 0.7 + VERTEX.y * 9.0 + VERTEX.x * 5.0);
    // a black core; 'rim' adds a faint grey edge, so a shadow can be made out against the dark (the eye adjusting)
    float r = pow(1.0 - facing, 2.0) * rim;
    ALBEDO = vec3(0.07, 0.075, 0.08) * r;
    ALPHA = max(alpha * pow(facing, edge) * waver, r * alpha * waver);
}" };
        return new ShaderMaterial { Shader = _shadeShader };
    }
    static ShaderMaterial PoolMat()
    {
        _poolShader ??= new Shader { Code = @"shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;
uniform float alpha = 0.1;
void fragment() {
    float r = length(UV * 2.0 - 1.0);
    ALBEDO = vec3(0.0);
    ALPHA = alpha * (1.0 - smoothstep(0.15, 1.0, r));
}" };
        return new ShaderMaterial { Shader = _poolShader };
    }

    /// <summary>One bed's shadow: a hunched shape on its haunches beyond the footboard, its head just showing over it, long
    /// arms hanging on the board. 'creep' 0..1 brings it up and over toward whoever lies there.</summary>
    sealed class Shade
    {
        public readonly Node3D Bed;
        readonly Node3D _root, _head, _armL, _armR;
        readonly ShaderMaterial _body, _pool;
        readonly Vector3 _foot, _toHead;
        readonly float _boardY;
        public float Creep, Alpha;
        float _t;

        public Shade(Scp072 m, Node3D bed, Vector3 bedAt, float yawDeg, float halfLen, float boardY)
        {
            Bed = bed;
            _boardY = boardY;
            var rot = Mathf.DegToRad(yawDeg);
            _toHead = new Vector3(0, 0, 1).Rotated(Vector3.Up, rot);
            _foot = bedAt - _toHead * (halfLen + 0.14f);   // right up against the footboard
            _body = ShadeMat(); _pool = PoolMat();
            _root = new Node3D { Position = _foot, RotationDegrees = new Vector3(0, yawDeg, 0) };   // local +z = toward the head of the bed
            m.Root.AddChild(_root);
            // crouched on its haunches with its arms wrapped round its knees, the head bowed over them: waiting, not reaching
            Blob(_root, new Vector3(0, 0.4f, -0.08f), 0.28f, new Vector3(1.0f, 1.3f, 0.85f), new Vector3(14, 0, 0));
            Blob(_root, new Vector3(0, 0.2f, 0.02f), 0.25f, new Vector3(1.15f, 0.8f, 1.05f), Vector3.Zero);
            _head = Blob(_root, new Vector3(0, 0.68f, 0.04f), 0.13f, new Vector3(0.95f, 1.1f, 1f), Vector3.Zero);
            _armL = Blob(_root, new Vector3(-0.17f, 0.36f, 0.14f), 0.055f, new Vector3(1f, 4f, 1f), new Vector3(-20, 0, 25));
            _armR = Blob(_root, new Vector3(0.17f, 0.36f, 0.14f), 0.055f, new Vector3(1f, 4f, 1f), new Vector3(-20, 0, -25));
            var pool = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.3f, 1.0f) }, MaterialOverride = _pool, Position = new Vector3(0, 0.005f, 0.15f), RotationDegrees = new Vector3(-90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _root.AddChild(pool);
        }

        MeshInstance3D Blob(Node3D p, Vector3 at, float r, Vector3 scale, Vector3 rotDeg)
        {
            var mi = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 16, Rings = 8 }, MaterialOverride = _body, Position = at, Scale = scale, RotationDegrees = rotDeg, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            p.AddChild(mi);
            return mi;
        }

        /// <summary>The foot of the bed, local to the module: where the hand comes up.</summary>
        public Vector3 HandAt(float rise) => _foot + _toHead * (0.3f + 0.15f * Creep) + new Vector3(0, _boardY - 0.35f + rise, 0);

        public void Tick(float ft)
        {
            _t += ft;
            float breathe = 0.012f * Mathf.Sin(_t * 0.045f);
            float c = Mathf.SmoothStep(0, 1, Creep);
            // creeping: up off its haunches and over the footboard, toward the pillow
            _root.Position = _foot + _toHead * (0.02f + 0.5f * c) + new Vector3(0, 0.38f * c, 0);
            _head.Position = new Vector3(0, 0.68f + breathe + 0.06f * c, 0.04f + 0.06f * c);   // the head lifts a little as it comes, the arms stay folded
            _body.SetShaderParameter("alpha", Alpha);
            _pool.SetShaderParameter("alpha", Alpha * 0.7f);
        }
    }

    /// <summary>The hand: a shadow in the shape of one - no surface, no colour, just darkness with soft edges. A thin,
    /// flattened forearm with the wrist bones standing out; a long narrow palm with the metacarpals showing like tendons;
    /// four very long fingers of three tapering segments each with swollen knuckles and a pointed, hooked nail; a
    /// three-jointed thumb. Local +y runs along the fingers, +z is the back of the hand, the palm faces -z.</summary>
    ShaderMaterial _handMat = null!;
    Node3D _wrist = null!;
    readonly Node3D[] _mcp = new Node3D[4], _pip = new Node3D[4], _dip = new Node3D[4], _thumb = new Node3D[3];
    // index (by the thumb, +x), middle, ring, little: too long, all of them
    static readonly float[] FingerLen = { 0.175f, 0.195f, 0.185f, 0.15f };
    static readonly float[] KnuckleY = { 0.118f, 0.122f, 0.117f, 0.104f };

    /// <summary>Poses the fingers: 'curl' 0 straight .. 1 hooked; 'scissor' 0 shut .. 1 open (index and middle apart,
    /// the other two folded into the palm, the thumb tucked); 'tap' 0 down on the sole .. 1 lifted (index and middle).</summary>
    void PoseHand(float curl, float scissor, float tap)
    {
        bool cutting = scissor > 0;
        for (int i = 0; i < 4; i++)
        {
            bool blade = i < 2;
            float fold = cutting && !blade ? 1 : curl;
            float spread = cutting && blade ? (i == 0 ? 1 : -1) * 14f * scissor : (1.5f - i) * 3.5f;
            float lift = i == 0 ? tap : i == 1 ? tap * 0.75f : tap * 0.15f;
            if (cutting && blade)
            {
                _mcp[i].RotationDegrees = new Vector3(-6, 0, spread);
                _pip[i].RotationDegrees = new Vector3(-4, 0, 0);
                _dip[i].RotationDegrees = new Vector3(-3, 0, 0);
                continue;
            }
            _mcp[i].RotationDegrees = new Vector3(-12 - 38 * fold + 40 * lift, 0, spread);
            _pip[i].RotationDegrees = new Vector3(-22 - 58 * fold + 12 * lift, 0, 0);
            _dip[i].RotationDegrees = new Vector3(-14 - 40 * fold, 0, 0);
        }
        _thumb[0].RotationDegrees = new Vector3(-18, cutting ? -25 : 0, -48 + (cutting ? 30 : 0));
        _thumb[1].RotationDegrees = new Vector3(-12 - (cutting ? 40 : 20 * curl), 0, 0);
        _thumb[2].RotationDegrees = new Vector3(-18 - (cutting ? 30 : 0), 0, 0);
        _wrist.RotationDegrees = new Vector3(-10 + 8 * tap, 0, 0);   // the wrist cocks back as the fingers lift
    }

    Node3D Hand()
    {
        var n = new Node3D();
        _handMat = ShadeMat();
        _handMat.SetShaderParameter("alpha", 0.0f);
        _handMat.SetShaderParameter("edge", 0.6f);   // thin shapes: a gentler edge, or the fingers vanish
        _handMat.SetShaderParameter("rim", 1.0f);
        void Ball(Node3D p, Vector3 at, float r, Vector3? sc = null)
        {
            var mi = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 12, Rings = 7 }, MaterialOverride = _handMat, Position = at, Scale = sc ?? Vector3.One, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            p.AddChild(mi);
        }
        void Bone(Node3D p, float r0, float r1, params Vector3[] pts)
        {
            var mi = AnnexMesh.Tube(p, pts, t => Mathf.Lerp(r0, r1, t), _handMat, 8, 10, true);
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        // the forearm: long, thin and flattened, narrowing to a bony wrist
        var arm = new Node3D { Scale = new Vector3(1.25f, 1, 0.75f) };
        n.AddChild(arm);
        Bone(arm, 0.036f, 0.021f, new Vector3(0, -0.34f, 0), new Vector3(0, -0.05f, 0.004f), new Vector3(0, 0.25f, 0));
        Ball(n, new Vector3(0.022f, 0.236f, 0.006f), 0.011f);    // the knob of the wrist on the little-finger side
        Ball(n, new Vector3(-0.02f, 0.242f, 0.002f), 0.0095f);
        _wrist = new Node3D { Position = new Vector3(0, 0.25f, 0) };
        n.AddChild(_wrist);
        // the palm: a thin flat pad with the four metacarpals standing proud of its back
        Ball(_wrist, new Vector3(0.004f, 0.062f, -0.004f), 0.05f, new Vector3(0.86f, 1.3f, 0.26f));
        for (int i = 0; i < 4; i++)
        {
            float x = 0.036f - i * 0.024f;
            var k = new Vector3(x, KnuckleY[i], 0.004f);
            Bone(_wrist, 0.0075f, 0.0095f, new Vector3(0.012f - i * 0.008f, 0.01f, 0.007f), k + new Vector3(0, -0.012f, 0.003f));
            // the finger: three segments, each a joint node, the knuckles swollen, the last ending in a hooked nail
            float len = FingerLen[i];
            float l0 = len * 0.45f, l1 = len * 0.31f, l2 = len * 0.24f;
            var mcp = new Node3D { Position = k };
            _wrist.AddChild(mcp);
            _mcp[i] = mcp;
            Ball(mcp, Vector3.Zero, 0.0125f, new Vector3(1, 0.9f, 0.85f));
            Bone(mcp, 0.0098f, 0.0078f, Vector3.Zero, new Vector3(0, l0 * 0.5f, 0.0015f), new Vector3(0, l0, 0));
            var pip = new Node3D { Position = new Vector3(0, l0, 0) };
            mcp.AddChild(pip);
            _pip[i] = pip;
            Ball(pip, Vector3.Zero, 0.0098f, new Vector3(1, 0.9f, 0.9f));
            Bone(pip, 0.0076f, 0.0062f, Vector3.Zero, new Vector3(0, l1 * 0.5f, 0.001f), new Vector3(0, l1, 0));
            var dip = new Node3D { Position = new Vector3(0, l1, 0) };
            pip.AddChild(dip);
            _dip[i] = dip;
            Ball(dip, Vector3.Zero, 0.0074f);
            Bone(dip, 0.0062f, 0.0012f, Vector3.Zero, new Vector3(0, l2 * 0.6f, 0.0005f), new Vector3(0, l2, -0.004f));
            Bone(dip, 0.0032f, 0.0004f, new Vector3(0, l2 * 0.5f, 0.0045f), new Vector3(0, l2 + 0.008f, 0.001f), new Vector3(0, l2 + 0.016f, -0.006f));   // the nail
        }
        // the thumb: set low on the palm, three joints, angled out and under
        var t0 = new Node3D { Position = new Vector3(0.032f, 0.022f, -0.01f) };
        _wrist.AddChild(t0);
        _thumb[0] = t0;
        Ball(t0, Vector3.Zero, 0.014f, new Vector3(1, 1.2f, 0.8f));
        Bone(t0, 0.012f, 0.009f, Vector3.Zero, new Vector3(0, 0.055f, 0));
        var t1 = new Node3D { Position = new Vector3(0, 0.055f, 0) };
        t0.AddChild(t1);
        _thumb[1] = t1;
        Ball(t1, Vector3.Zero, 0.0098f);
        Bone(t1, 0.0085f, 0.007f, Vector3.Zero, new Vector3(0, 0.045f, 0));
        var t2 = new Node3D { Position = new Vector3(0, 0.045f, 0) };
        t1.AddChild(t2);
        _thumb[2] = t2;
        Ball(t2, Vector3.Zero, 0.0075f);
        Bone(t2, 0.0068f, 0.0012f, Vector3.Zero, new Vector3(0, 0.022f, 0.0005f), new Vector3(0, 0.036f, -0.003f));
        Bone(t2, 0.0034f, 0.0004f, new Vector3(0, 0.018f, 0.005f), new Vector3(0, 0.04f, 0.001f), new Vector3(0, 0.047f, -0.005f));
        PoseHand(0.15f, 0, 0);
        return n;
    }

    // ---------------------------------------------------------------- the lamp

    void SetLamp(bool on, bool byHand)
    {
        _lampOn = on;
        if (_switch.FindChild("Toggle", true, false) is Node3D t) t.RotationDegrees = new Vector3(on ? -20 : 20, 0, 0);
        if (byHand) Sound("SFX\\General\\LightSwitch.ogg", SwitchAt, 4, 0.8f);
    }

    bool LampLit => _lampOn && _offFor <= 0;
    /// <summary>Lux at the beds: the lamp's ~12 at its best; dark below 5.</summary>
    float Lux => LampLit ? 12.4f + 0.3f * Mathf.Sin(Time.GetTicksMsec() / 300f) : 0.6f;
    bool Dark => Lux < 5f;

    void TickLamp(float ft)
    {
        // the bulb has been failing since the breach: it cuts out for a few seconds at a time
        if (_offFor > 0) _offFor -= ft;
        else if ((_flickerT -= ft) <= 0)
        {
            _flickerT = 70 * Rnd(25, 50);
            _offFor = 70 * Rnd(2.5f, 6f);
            if (PlayerInside) Sound("SFX\\Room\\Blackout.ogg", LampAt, 6, 0.35f);
        }
        bool lit = LampLit && !(_offFor <= 0 && _flickerT < 40 && Rng.Next(3) == 0);   // a stutter just before it goes
        _lamp.Visible = lit;
        _bulbMat.EmissionEnabled = lit;
        _lux.Text = $"{Lux:0.0} lx";
        _lux.Modulate = Dark ? new Color(1f, 0.35f, 0.3f) : new Color(0.5f, 1f, 0.55f);
        // the shadows at the feet of the beds: barely there in the light, deeper in the dark; the one at the foot of the bed
        // you're lying on creeps up toward you (only a little in the light - it can't do anything while it's lit)
        var on = AnnexRest.RestingOn;
        foreach (var s in _shades)
        {
            bool mine = on == s.Bed;
            float goal = !mine ? 0 : _take >= 0 ? 1f : Dark ? Mathf.Clamp(0.25f + _darkRest / (70 * 2.5f) * 0.6f, 0, 0.85f) : Mathf.Min(0.3f, AnnexRest.RestedFor / (70 * 12f));
            s.Creep = Mathf.MoveToward(s.Creep, goal, ft * (goal > s.Creep ? 0.004f : 0.01f));
            float a = (Dark ? 0.11f : 0.02f) + (mine ? 0.06f * s.Creep : 0);   // barely noticeable, from any angle (user 2026-12-15)
            if (mine && _take >= 0) a = 0.3f;   // while it works on you, you can make it out behind its hand
            s.Alpha = Mathf.MoveToward(s.Alpha, a, ft * 0.008f);
            s.Tick(ft);
        }
    }

    // ---------------------------------------------------------------- resting here

    bool OnRest(Node3D bed, float t)
    {
        if (!_beds.Contains(bed)) return false;
        if (_take >= 0) { TickTake(); return true; }
        bool safe = !Dark || Player.WearingHazmat > 0;
        _darkRest = safe ? 0 : _darkRest + 1;
        if (_darkRest > 70 * 2.5f)
        {
            _take = 0;
            Say("You can't move. Not your arms, not your head. Down at the foot of the bed, something taps on the sole of your shoe. Once. Twice.", 7);
            Sound("SFX\\Horror\\Horror" + Rand(1, 4) + ".ogg", PlayerLocal, 5, 0.8f);
            if (Log) GD.Print("[072] the hand");
            return true;
        }
        return false;
    }

    // the take (user 2026-12-15, per the article): asleep, it taps on the sole of your foot until you wake; you wake unable
    // to move, and watch it cut your foot away a slice at a time, two fingers working like scissors
    const float TapEnd = 300, WakeEnd = 380, SnipEvery = 110, CutEnd = WakeEnd + SnipEvery * (RestBody.Layers + 0.6f), TakeEnd = CutEnd + 160;
    int _cutSide;

    // the tapping rhythm (ticks, 70 a second): three taps 0.4 s apart, then about a second's wait, round again; the
    // first set starts a moment after you drift off
    const int TapCycle = 150, TapGap = 28, TapStart = 30;
    /// <summary>How far the tapping fingers are lifted (0 on the sole .. 1 up) at take tick 't'; 'strike' is true on the
    /// tick they come down.</summary>
    static float TapLift(float t, out bool strike)
    {
        strike = false;
        int c = (int)t - TapStart;
        if (c < -16) return 0.3f;
        c = ((c % TapCycle) + TapCycle) % TapCycle;
        float lift = 0;
        foreach (int at in new[] { 0, TapGap, TapGap * 2, TapCycle })
        {
            int d = at - c;   // ticks until this tap lands
            if (d == 0 && at < TapCycle) strike = true;
            if (d is > 0 and <= 16)
                lift = Mathf.Max(lift, d > 4 ? Mathf.SmoothStep(0, 1, (16 - d) / 12f) : d / 4f);   // up slowly, down fast
        }
        return lift;
    }

    void TickTake()
    {
        _take += 1;
        if (_take == 1)
        {
            _cutSide = FootLost ? 1 : 0;   // the left foot first; the right one if it comes back
            RestBody.Layer(_cutSide);
            Say("Your eyes are closing on their own. Down at the foot of the bed, something taps on the sole of your shoe. Tap. Tap. Tap.", 7);
        }
        // the screen: drifting off, then snapped awake, then at the end, black
        A.Ui.Fade = _take < TapEnd ? Mathf.Clamp(_take / 60f, 0, 0.82f)
            : _take < WakeEnd ? Mathf.Lerp(0.82f, 0.1f, (_take - TapEnd) / (WakeEnd - TapEnd))
            : _take < CutEnd ? 0.1f : Mathf.Clamp((_take - CutEnd) / 140f, 0.1f, 0.97f);
        if (_take == TapEnd) { Say("You're awake. You can't move - not your arms, not your head, not your eyes. It's at the foot of the bed, and it has your foot.", 7); Player.CameraShake = 1.5f; }
        _hand.Visible = _take < CutEnd + 40;
        var foot = RestBody.FootTop(_cutSide);
        var toHead = -(RestBody.Node?.GlobalBasis.Z.Normalized() ?? Vector3.Forward);
        // the arm comes in level over the end of the bed; its fingers point back up the bed at you
        var y = toHead; var z = Vector3.Up; var x = y.Cross(z);
        _hand.GlobalBasis = new Basis(x, y, z);
        // awake, you can't look away: the view closes in on the foot of the bed (and gives it back at the end)
        float stare = _take < TapEnd ? 0 : Mathf.Clamp((_take - TapEnd) / 80f, 0, 1) * (1 - Mathf.Clamp((_take - CutEnd) / 60f, 0, 1));
        Player.FovOverride = stare > 0.001f ? Mathf.Lerp(74f, 40f, Mathf.SmoothStep(0, 1, stare)) : null;
        if (stare > 0.001f && RestBody.Node != null)
        {
            var look = RestBody.FootTop(_cutSide) - Player.Camera.GlobalPosition;
            Player.LiePitch = Mathf.Lerp(-0.3f, Mathf.Atan2(look.Y, new Vector2(look.X, look.Z).Length()), Mathf.SmoothStep(0, 1, stare));
        }
        if (Log && (int)_take % 100 == 0) GD.Print($"[072] take {_take} hand {_hand.GlobalPosition:0.00} vis {_hand.IsVisibleInTree()} foot {foot:0.00} eye {Player.Camera.GlobalPosition:0.00}");
        if (_take < WakeEnd)
        {
            // tapping on the sole like someone tapping a foot: tap ... tap ... tap, a pause, again. The index and middle
            // fingers lift, then come down hard on the sole; the sound is on the strike
            float lift = TapLift(_take, out bool strike);
            _hand.GlobalPosition = foot + Vector3.Down * 0.1f - toHead * (0.5f + 0.012f * lift);
            PoseHand(0.15f, 0, lift);
            if (strike && _take < TapEnd) Sound(AnnexMesh.AssetPath($"tap072_{Rand(0, 3)}.wav"), PlayerLocal + Vector3.Back * 1.2f, 4, 0.75f);
            _handMat.SetShaderParameter("alpha", 0.95f);
        }
        else
        {
            // the cutting: the scissor fingers around the top of the foot, open, close - a slice falls away
            float k = (_take - WakeEnd) % SnipEvery / SnipEvery;
            float open = k < 0.7f ? Mathf.SmoothStep(0, 1, k / 0.7f) : 1 - Mathf.SmoothStep(0, 1, (k - 0.7f) / 0.3f);
            _hand.GlobalPosition = foot + Vector3.Down * 0.025f - toHead * 0.52f;
            PoseHand(0, Mathf.Max(0.02f, open), 0);
            if (k > 0.99f || (int)(_take - WakeEnd) % (int)SnipEvery == (int)SnipEvery - 1)
            {
                if (RestBody.Snip(_cutSide, Root))
                {
                    Sound($"SFX\\General\\Slash{Rand(1, 2)}.ogg", PlayerLocal + Vector3.Back * 1.5f, 4, 0.6f);
                    Player.CameraShake = 1;
                    var drip = RestBody.FootTop(_cutSide) - toHead * 0.4f;
                    drip.Y = AnnexWorld.Floor(A, drip);
                    Decals.SpawnOnFloor(Root, Rng.Next(15, 17), drip, 0.15f + RestBody.Left(_cutSide) * 0.02f);
                }
            }
            if (_take == WakeEnd + SnipEvery + 20) Say("Its fingers close like the blades of a pair of scissors. A thin slice of you drops away over the end of the bed. Then it opens them again.", 7);
            if (_take == WakeEnd + SnipEvery * 3 + 20) Say("You can't scream. You can't even close your eyes. It's very careful. It takes its time.", 6);
        }
        if (_take < TakeEnd) return;
        _take = -1; _darkRest = 0;
        Player.FovOverride = null;
        _hand.Visible = false;
        if (FootLost)
        {
            AnnexRest.End();
            Player.KillAs(DeathKind.Bleed, null, "Subject D-9341 found in the SCP-072 cell, on the bed. Both feet had been removed, cleanly, at the ankle; neither was recovered. The subject bled out without moving. The cell lamp was found switched off.");
            return;
        }
        FootLost = true;
        Player.Injuries = Mathf.Max(Player.Injuries, 1.6f);
        Player.Bloodloss = Mathf.Max(Player.Bloodloss, 30);
        AnnexRest.End("The feeling comes back all at once, and with it the pain. Your left foot is gone - neatly, at the ankle, the shoe with it. You'll be limping from now on.");
        Player.CameraShake = 3;
        if (Log) GD.Print("[072] foot taken");
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { _lamp.Visible = true; return; }
        TickLamp(ft);
    }

    public override void PlayerTick(float ft) { if (FootLost) AnnexEffects.SpeedThisTick(0.62f); }   // each player's own foot

    public override string[] Afflictions => new[] { "FootLost" };   // kept by a save

    public override string Describe() => $"lamp {(_lampOn ? "on" : "off")} lit {LampLit} lux {Lux:0.0} off {_offFor / 70:0.0} next {_flickerT / 70:0} take {_take:0} shades {_shades.Count} a {(_shades.Count > 0 ? _shades[0].Alpha : 0):0.00} creep {(_shades.Count > 0 ? _shades[0].Creep : 0):0.00} dark-rest {_darkRest / 70:0.0} foot {(FootLost ? "LOST" : "ok")}";

    public override void Test(string arg)
    {
        if (arg.StartsWith("lit")) { var l = Kit.Light(PosterAt + new Vector3(0, 2.4f, -1.4f), Colors.White, 2.0f, 5); l.LightCullMask = 0xFFFFF; arg = arg[3..]; }
        switch (arg)
        {
            case "rest": case "dark":
                if (arg == "dark") SetLamp(false, false);
                Player.Teleport(W(PosterAt + new Vector3(0, 1.4f, -1.6f)), Mathf.DegToRad(RootYawDeg + 180));
                AnnexRest.StartOn(_beds[0]);
                break;
            case "foot": FootLost = true; break;
            case "hand": case "handcut": case "handtap":
                {
                    // the hand on its own, held up in front of the switch wall under a work light, to look at its shape
                    var at = new Vector3(SwitchAt.X + 0.2f, 1.05f, SwitchAt.Z - 0.6f);
                    Player.Teleport(W(at + new Vector3(0, -1.05f, -0.75f)), Mathf.DegToRad(RootYawDeg + 180));
                    Player.SetPitch(0);
                    _hand.Visible = true;
                    _hand.Position = at + new Vector3(0, 0, 0.0f);
                    _hand.RotationDegrees = new Vector3(0, arg == "hand" ? 0 : 90, 0);   // "hand" palm on, the others in profile
                    _handMat.SetShaderParameter("alpha", 0.95f);
                    PoseHand(arg == "handcut" ? 0 : 0.15f, arg == "handcut" ? 0.8f : 0, arg == "handtap" ? 1 : 0);
                    break;
                }
            case "twin": AnnexRest.StartOn(_beds[1]); break;
            case "bed": SetLamp(false, false); Player.Teleport(W(new Vector3(-Width / 2 + 3.3f, 0, 5.0f)), Mathf.DegToRad(RootYawDeg + 90)); Player.SetPitch(-0.5f); break;
            case "shade": SetLamp(false, false); Player.Teleport(W(PosterAt + new Vector3(0.3f, 0, -3.6f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "view": Player.Teleport(W(new Vector3(-2.2f, 1.4f, CellZ + 0.9f)), Mathf.DegToRad(RootYawDeg + 160)); SetLamp(false, false); break;
            case "switch": Player.Teleport(W(new Vector3(SwitchAt.X + 0.2f, 0, SwitchAt.Z - 1.3f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[072] test {arg}: {Describe()}");
        if (arg is "rest" or "dark") A.GetTree().CreateTimer(1.0).Timeout += () => GD.Print($"[072] eye above floor {Player.Camera.GlobalPosition.Y - W(PosterAt).Y:0.00}");
    }

    const string DocText = @"Item #: SCP-072

Object Class: Safe

Special Containment Procedures: SCP-072 is kept in Holding Cell 072 with the three beds it has affected. No bedding of any kind is to be kept within 15 m of the cell. The cell lamp is to be lit at all times (minimum 5 lux at the beds; see the meter beside the switch). Personnel are not to sit or lie on any bed in the cell. Testing requires a lit cell or a full hazardous-materials suit.

Description: SCP-072 is a four-poster bed of dark-stained wood, with a canopy and curtains. Subjects who lie on SCP-072, or on a bed that has stood in the same room as SCP-072 for some time, in darkness, report a sudden paralysis followed by tapping at the soles of their feet. Some time later the subject's feet are found to have been removed at the ankle, cleanly. The feet are never recovered.

No entity has been observed under SCP-072 in light. Footage in darkness shows a pooling of shadow at the foot of the bed in the seconds before an event.";

    const string Incident = @"Incident Report 072-4

During the containment breach the cell lamp failed repeatedly (see lux log: dips to 0.6 lx, 2-6 s each). D-4471, held in the observation room, entered the cell during an outage and lay down on a twin bed.

Recovered conscious, left foot removed at the ankle. D-4471 states the lamp ""went out for one second"" and that he ""couldn't move after that"".

The bulb is on order. Until it is replaced: DO NOT REST IN THE CELL.";
}
