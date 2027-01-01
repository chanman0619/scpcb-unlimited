using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-080 "Dark Form" (Ryebox). Euclid, no level or site stated: Light Containment, Level 3 (the Euclid default). A 4 x 4 m
/// room under one weak bulb, an antechamber, and an observation room with blackout curtains, a door interlock, a
/// "30 MINUTE LIMIT" sign and a desk of the staff's dream journals (readable; they get more violent).
/// User-approved card 2026-12-14: the chamber's doors are broken open and it is out from the start, moving only through
/// dark places (bright light turns it back). Watching it makes you drowsy (a meter: blinking comes faster, the edges of
/// the screen darken); about 40 s of it in all and you black out: time lost, the sense that something was close, and
/// nightmares after (flashes of its smoking eyes, stumbling) until SCP-500 or a long rest. People who watch it fall
/// asleep where they stand; in about one run in ten one scientist is immune. Feeding it: leave a recruited Class-D waiting
/// in its room - they're gone, it settles for a long while, and your nightmares lift.
/// </summary>
public sealed partial class Scp080 : AnnexModule
{
    public override string Number => "080";
    public override string Title => "Dark Form";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 11f;
    public override int EntranceKey => 3;   // Euclid, no level stated: the Level 3 default

    const float H = 3.0f, ObsZ = 4.0f, AnteZ = 6.4f;
    const float DrowsyMax = 70 * 40, DarkMax = 0.09f, FedFor = 70 * 60 * 20;
    static readonly Vector3 RoomCentre = new(0, 0, 8.6f), BulbAt = new(0, H - 0.1f, 8.6f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _form = null!;
    Node3D? _shadowRoot;
    readonly MeshInstance3D[] _shadows = new MeshInstance3D[4];
    readonly StandardMaterial3D[] _shadowMats = new StandardMaterial3D[4];
    readonly float[] _shadowReach = new float[4];
    int _shadowMeasure;
    readonly List<MeshInstance3D> _smoke = new();
    readonly List<(Node3D node, float phase)> _wisps = new();
    ShaderMaterial? _haze;

    static Shader? _softShader;

    /// <summary>Unshaded black that fades out toward its silhouette (alpha * facing^power): smoke, not a solid ball.</summary>
    static ShaderMaterial SoftBlack(float alpha, float power)
    {
        _softShader ??= new Shader { Code = @"shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back;
uniform float alpha = 0.4;
uniform float power = 1.5;
void fragment(){
    float f = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
    ALBEDO = vec3(0.008, 0.008, 0.012);
    ALPHA = alpha * pow(f, power);
}" };
        var m = new ShaderMaterial { Shader = _softShader };
        m.SetShaderParameter(Sn.Of("alpha"), alpha);
        m.SetShaderParameter(Sn.Of("power"), power);
        return m;
    }
    StandardMaterial3D _black = null!;
    Vector3 _g;
    Vector3 _goal;
    float _goalT, _wob;
    readonly AnnexWorld.Walker _walk = new() { Lifts = true, Buttons = true, Sidestep = true };
    /// <summary>The player's drowsiness, ticks of watching it (DrowsyMax = black out).</summary>
    float _drowsy;
    float _black0 = -1;              // the blackout (ticks), -1 none
    /// <summary>Nightmares since the blackout (true until SCP-500 or a long rest).</summary>
    public static bool Nightmares;
    float _nmT = 70 * 30, _flash, _stumble;
    float _fed;                      // ticks of being fed and settled (in its room, quiet)
    readonly Dictionary<NpcHuman, float> _npcWatch = new();
    NpcHuman? _immune;
    float _feedT;
    bool _opened;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.2f, 0, AnteZ + 0.6f), RoomCentre + new Vector3(0.4f, 1.1f, 0.6f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Nightmares = false;
        // ---- the observation room: curtained window, the interlock, the limit, the journals
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(1f, 0.95f, 0.88f), 0.75f, 7);
        Partition(new Vector3(-hw, 0, ObsZ), new Vector3(hw, 0, ObsZ), H, wall,
            new AnnexKit.Hole(hw - 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 0.4f, 2.6f, 1.0f, 2.2f, true));
        var d1 = Door(new Vector3(-2.6f, 0, ObsZ), 0, 3, open: true, locked: true);
        // blackout curtains, drawn half across the window
        Curtains(ObsZ - WallT / 2);
        WallMount(Kit.Plate("30 MINUTE LIMIT\nPER OBSERVER PER DAY", new Vector3(-hw + 0.5f, 1.75f, ObsZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution), "080 limit");
        WallMount(Kit.Plate("INTERLOCK: ONE DOOR\nOPEN AT A TIME", new Vector3(-2.6f, 2.62f, ObsZ - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Steel), "080 interlock");
        Model("desk", new Vector3(hw - 0.7f, 0, 1.6f), 90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.6f), -90, 1f, false);
        Doc("Document SCP-080", DocText, new Vector3(hw - 0.7f, 0.79f, 1.2f));
        Doc("Dream Journal - Dr. Ostrowski", Journal1, new Vector3(hw - 0.7f, 0.79f, 1.6f));
        Doc("Dream Journal - Agent Bell", Journal2, new Vector3(hw - 0.75f, 0.795f, 2.0f));
        Doc("Dream Journal - D-6672", Journal3, new Vector3(-hw + 0.5f, 0.02f, 3.2f));
        // ---- the antechamber and the 4 x 4 room: its door hangs off the track
        Partition(new Vector3(-hw, 0, AnteZ), new Vector3(hw, 0, AnteZ), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, AnteZ), 0, 3, open: true, locked: true);
        Partition(new Vector3(-2, 0, AnteZ), new Vector3(-2, 0, Depth), H, wall);
        Partition(new Vector3(2, 0, AnteZ), new Vector3(2, 0, Depth), H, wall);
        // the weak bulb (it barely touches the corners)
        Kit.Light(BulbAt + Vector3.Down * 0.1f, new Color(1f, 0.85f, 0.6f), 0.18f, 3.2f, false, false);
        var bulb = AnnexMesh.Solid(new Color(1f, 0.9f, 0.7f), 0.5f);
        bulb.EmissionEnabled = true; bulb.Emission = new Color(1f, 0.8f, 0.5f); bulb.EmissionEnergyMultiplier = 0.6f;
        AnnexMesh.Ball(Root, BulbAt + Vector3.Down * 0.12f, 0.04f, bulb);
        DressObservation(hw);
        DressAnte(hw);
        DressCell();
        // SCP-080
        _form = Form();
        Root.AddChild(_form);
        _form.Position = RoomCentre;
        _g = W(RoomCentre);
        _form.TopLevel = true;
        _form.GlobalPosition = _g;
        Shadows();
        var t = NpcHuman.AddThreat(_form, true, null, () => _fed <= 0 && !Annex.PhotoMode);
        t.Label = "080";
        AnnexEffects.CuredAll += () => { if (Nightmares) { Nightmares = false; Say("The tightness behind your eyes lets go. You feel like you could sleep - just sleep.", 5); } };
        AnnexRest.Rested += _ => { if (Nightmares) { Nightmares = false; Say("You slept, properly, without dreaming. The nightmares have let go.", 5); } };
        AnnexEffects.Debuffs.Add(() => _drowsy > 70 ? ("drowsy", "Drowsy", _drowsy > DrowsyMax * 0.6f, _drowsy / DrowsyMax) : null);
        AnnexEffects.Debuffs.Add(() => Nightmares ? ("nightmare", "Nightmares", false, -1) : null);
    }

    /// <summary>A tall man-shape of darkness (user 2026-12-16: "model it more"): a narrow, stooped body of soft black
    /// matter, sloping shoulders, a long head bowed forward, arms far too long with elbows and long-fingered hands hanging
    /// past its knees, legs that thin out into a pool of smoke at its feet; edges that smoke away all the time; two pale,
    /// smoking eyes. Faces -z.</summary>
    Node3D Form()
    {
        var n = new Node3D { Name = "SCP-080" };
        _black = new StandardMaterial3D { AlbedoColor = new Color(0.01f, 0.01f, 0.015f, 0.9f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        void B(Node3D p, Vector3 at, float r, Vector3 sc, Vector3? rot = null) { var m = AnnexMesh.Ball(p, at, r, _black, sc); if (rot is { } rr) m.RotationDegrees = rr; }
        void Limb(Node3D p, Vector3 a, Vector3 b, float r0, float r1) { AnnexMesh.Tube(p, new[] { a, (a + b) / 2, b }, t => Mathf.Lerp(r0, r1, t), _black, 8, 10, true); }
        // the body: stooped, narrow, a little forward of the hips
        var body = new Node3D { Name = "Body", RotationDegrees = new Vector3(-8, 0, 0) };
        n.AddChild(body);
        B(body, new Vector3(0, 1.0f, 0), 0.2f, new Vector3(1f, 1.4f, 0.75f));          // pelvis and belly
        B(body, new Vector3(0, 1.4f, -0.02f), 0.24f, new Vector3(1.15f, 1.2f, 0.7f));   // chest
        B(body, new Vector3(0, 1.62f, 0.0f), 0.2f, new Vector3(1.6f, 0.45f, 0.75f));    // sloping shoulders
        Limb(body, new Vector3(0, 1.68f, -0.02f), new Vector3(0, 1.86f, -0.09f), 0.06f, 0.05f);   // the neck, craned forward
        // the head: long, bowed, no features but the eyes
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 1.96f, -0.12f), RotationDegrees = new Vector3(18, 0, 0) };
        body.AddChild(head);
        B(head, Vector3.Zero, 0.12f, new Vector3(0.95f, 1.45f, 1.1f));
        B(head, new Vector3(0, -0.1f, -0.03f), 0.07f, new Vector3(1f, 1f, 1f));      // the long jaw
        var eye = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.82f, 0.85f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var eyeSmoke = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.6f, 0.65f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        foreach (int sd in new[] { -1, 1 })
        {
            AnnexMesh.Ball(head, new Vector3(sd * 0.045f, 0.02f, -0.118f), 0.018f, eye, new Vector3(1.3f, 0.8f, 0.6f));
        }
        // the arms: thin, jointed, hanging to below the knees, long fingers curling
        foreach (int sd in new[] { -1, 1 })
        {
            var sh = new Vector3(sd * 0.3f, 1.6f, 0);
            var el = new Vector3(sd * 0.38f, 1.12f, -0.04f);
            var wr = new Vector3(sd * 0.36f, 0.62f, -0.1f);
            // hung from the shoulder and the elbow, so that it can reach (its event room)
            var arm = new Node3D { Name = sd < 0 ? "ArmL" : "ArmR", Position = sh }; body.AddChild(arm); var fore = new Node3D { Name = "Fore", Position = el - sh }; arm.AddChild(fore); wr -= el;
            Limb(arm, Vector3.Zero, el - sh, 0.055f, 0.04f);
            B(fore, Vector3.Zero, 0.045f, Vector3.One);
            Limb(fore, Vector3.Zero, wr, 0.04f, 0.028f);
            B(fore, wr + new Vector3(0, -0.05f, 0), 0.04f, new Vector3(0.7f, 1.4f, 0.45f));   // the hand
            for (int f = 0; f < 4; f++)
            {
                var k = wr + new Vector3(sd * (-0.02f + f * 0.014f), -0.1f, -0.01f);
                Limb(fore, k, k + new Vector3(sd * (0.005f + f * 0.006f), -0.16f + f * 0.012f, 0.03f), 0.008f, 0.002f);
            }
            Limb(fore, wr + new Vector3(-sd * 0.02f, -0.04f, -0.02f), wr + new Vector3(-sd * 0.05f, -0.12f, -0.06f), 0.008f, 0.002f);   // thumb
        }
        // the legs: thin, fading into smoke below the knee
        foreach (int sd in new[] { -1, 1 })
        {
            Limb(n, new Vector3(sd * 0.1f, 0.95f, 0), new Vector3(sd * 0.13f, 0.5f, 0.02f), 0.08f, 0.055f);
            Limb(n, new Vector3(sd * 0.13f, 0.5f, 0.02f), new Vector3(sd * 0.14f, 0.12f, 0.0f), 0.055f, 0.09f);
        }
        // a haze round the dark core: its outline never quite settles, a looser layer of the same black (user 2026-12-16:
        // "model 080 more")
        // soft-edged: thick face-on, nothing at the silhouette, so no ball outline shows
        var haze = SoftBlack(0.38f, 2.6f);
        _haze = haze;
        void Hz(Node3D p, Vector3 at, float r, Vector3 sc) => AnnexMesh.Ball(p, at, r, haze, sc);
        Hz(body, new Vector3(0, 1.38f, -0.02f), 0.3f, new Vector3(1.15f, 1.35f, 0.8f));
        Hz(body, new Vector3(0, 1.0f, 0), 0.26f, new Vector3(1f, 1.3f, 0.8f));
        Hz(body, new Vector3(0, 1.63f, 0), 0.24f, new Vector3(1.65f, 0.5f, 0.85f));
        Hz(head, Vector3.Zero, 0.16f, new Vector3(0.95f, 1.35f, 1.05f));
        foreach (int sd in new[] { -1, 1 })
        {
            AnnexMesh.Tube(body, new[] { new Vector3(sd * 0.3f, 1.6f, 0), new Vector3(sd * 0.39f, 1.12f, -0.04f), new Vector3(sd * 0.36f, 0.62f, -0.1f) }, t => Mathf.Lerp(0.085f, 0.05f, t), haze, 10, 10, true);
            AnnexMesh.Tube(n, new[] { new Vector3(sd * 0.1f, 0.95f, 0), new Vector3(sd * 0.13f, 0.5f, 0.02f), new Vector3(sd * 0.15f, 0.1f, 0) }, t => Mathf.Lerp(0.11f, 0.13f, t), haze, 10, 10, true);
        }
        // wisps: long tendrils of the black streaming off the crown, the shoulders, the backs of the hands and the
        // fingertips, always drifting up and back (swayed in TickMove)
        var wispMat = SoftBlack(0.7f, 0.8f);
        var wrng = new System.Random(8080);
        void Wisp(Node3D p, Vector3 at, Vector3 dir, float len, float r)
        {
            var w = new Node3D { Position = at };
            p.AddChild(w);
            var pts = new List<Vector3>();
            for (int k = 0; k <= 4; k++)
            {
                float f = k / 4f;
                pts.Add(dir * len * f + new Vector3(Mathf.Sin(f * 4 + at.X * 9) * 0.05f * f, 0, Mathf.Cos(f * 3 + at.Y * 7) * 0.05f * f));
            }
            AnnexMesh.Tube(w, pts, t => r * (1 - t * 0.9f), wispMat, 12, 6, true);
            _wisps.Add((w, (float)wrng.NextDouble() * 6.28f));
        }
        Wisp(head, new Vector3(0, 0.12f, 0.06f), new Vector3(0, 0.35f, 0.95f).Normalized(), 0.55f, 0.06f);
        Wisp(head, new Vector3(-0.06f, 0.06f, 0.08f), new Vector3(-0.25f, 0.25f, 0.95f).Normalized(), 0.42f, 0.04f);
        Wisp(head, new Vector3(0.06f, 0.06f, 0.08f), new Vector3(0.25f, 0.3f, 0.95f).Normalized(), 0.45f, 0.04f);
        foreach (int sd in new[] { -1, 1 })
        {
            Wisp(body, new Vector3(sd * 0.26f, 1.68f, 0.05f), new Vector3(sd * 0.3f, 0.8f, 0.5f).Normalized(), 0.5f, 0.06f);
            Wisp(body, new Vector3(sd * 0.15f, 1.45f, 0.14f), new Vector3(sd * 0.1f, 0.6f, 0.8f).Normalized(), 0.45f, 0.05f);
            Wisp(body, new Vector3(sd * 0.39f, 0.95f, 0.0f), new Vector3(sd * 0.6f, 0.5f, 0.6f).Normalized(), 0.3f, 0.03f);
            for (int f = 0; f < 4; f += 2)
                Wisp(body, new Vector3(sd * (0.36f - 0.02f + f * 0.02f), 0.38f, -0.08f), new Vector3(sd * 0.2f, -0.4f, 0.4f).Normalized(), 0.22f, 0.01f);
            Wisp(n, new Vector3(sd * 0.14f, 0.2f, 0.02f), new Vector3(sd * 0.7f, 0.1f, 0.7f).Normalized(), 0.45f, 0.06f);   // the legs smoking off into the floor
        }
        // a pool of smoke round its feet
        var poolMat = SoftBlack(0.7f, 0.9f);
        AnnexMesh.Ball(n, new Vector3(0, 0.06f, 0), 0.5f, poolMat, new Vector3(1f, 0.12f, 0.85f));
        // smoke rising off it all the time (animated in TickMove)
        var smokeMat = SoftBlack(0.55f, 1.2f);
        var rng = new System.Random(80);
        for (int i = 0; i < 22; i++)
            _smoke.Add(AnnexMesh.Ball(n, new Vector3((float)rng.NextDouble() * 0.8f - 0.4f, 0.1f + (float)rng.NextDouble() * 2.0f, (float)rng.NextDouble() * 0.4f - 0.2f), 0.08f + (float)rng.NextDouble() * 0.12f, smokeMat));
        return n;
    }

    /// <summary>Its shadows (user 2026-12-16: "have him cast shadows in every cardinal direction from where he is
    /// standing"): four long shadows of its shape thrown flat from its feet - north, east, south and west, whatever
    /// the light does (shadow080.png, tools/annex_assets/shadow080.py). They follow it but never turn with it, stretch
    /// and breathe a little, and stop at a wall (cut off there, the head end first, as a real shadow would be).
    /// Floor quads, not Decals: the facility's lights use up the clustered-element budget and decals drop out.</summary>
    void Shadows()
    {
        _shadowRoot = new Node3D { Name = "Shadows080", TopLevel = true };
        Root.AddChild(_shadowRoot);
        var tex = TextureCache.Load(AnnexMesh.AssetPath("shadow080.png"));
        for (int i = 0; i < 4; i++)
        {
            var m = new StandardMaterial3D
            {
                AlbedoTexture = tex, AlbedoColor = new Color(0, 0, 0, 1f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
                RenderPriority = -1,
            };
            var q = new MeshInstance3D { Name = "Shadow" + "NESW"[i], Mesh = new QuadMesh { Size = new Vector2(1.05f, 1) }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _shadowRoot.AddChild(q);
            _shadows[i] = q;
            _shadowMats[i] = m;
            _shadowReach[i] = ShadowLen;
        }
        PlaceShadows(0);
    }

    const float ShadowLen = 2.3f;

    /// <summary>Lays the four shadows out from its feet along the world's axes; every few ticks each one is measured
    /// against the walls.</summary>
    void PlaceShadows(float wob)
    {
        if (_shadowRoot == null) return;
        _shadowRoot.GlobalPosition = _g;
        _shadowRoot.GlobalRotation = Vector3.Zero;
        bool measure = _shadowMeasure-- <= 0;
        if (measure) _shadowMeasure = 8;
        for (int i = 0; i < 4; i++)
        {
            float yaw = -i * Mathf.Pi / 2;                      // 0: north (-z), then east (+x), south, west
            var dir = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
            if (measure)
            {
                float reach = ShadowLen;
                var from = _g + Vector3.Up * 0.25f;
                var hit = A.GetWorld3D().DirectSpaceState.Cast(PhysicsRayQueryParameters3D.Create(from, from + dir * ShadowLen));
                if (hit.Count > 0) reach = Mathf.Max(0.2f, from.DistanceTo((Vector3)hit["position"]) - 0.03f);
                _shadowReach[i] = reach;
            }
            float full = ShadowLen * (1 + 0.05f * Mathf.Sin(wob * 0.021f + i * 1.7f));
            float len = Mathf.Min(full, _shadowReach[i]);
            var q = _shadows[i];
            ((QuadMesh)q.Mesh).Size = new Vector2(1.05f + 0.04f * Mathf.Sin(wob * 0.033f + i), len);
            q.Position = dir * (len / 2 - 0.12f) + Vector3.Up * (0.006f + i * 0.0008f);
            q.Rotation = new Vector3(-Mathf.Pi / 2, yaw, 0);
            q.RotationOrder = EulerOrder.Yxz;
            // the texture's feet stay at its feet: crop the head end when the wall cuts it short
            var m = _shadowMats[i];
            m.Uv1Scale = new Vector3(1, len / full, 1);
            m.Uv1Offset = new Vector3(0, 1 - len / full, 0);
            var c = m.AlbedoColor; c.A = 0.9f + 0.1f * Mathf.Sin(wob * 0.05f + i * 2.3f); m.AlbedoColor = c;
        }
    }

    // ---------------------------------------------------------------- dressing (user 2026-12-16: "model it more")

    /// <summary>Two blackout curtains on a ringed rail over the observation window (x 0.4..3.0): pleated heavy cloth,
    /// one drawn half across, the other bunched at the end. 'z' is the window wall's observation-side face.</summary>
    void Curtains(float z)
    {
        var cloth = AnnexMesh.Solid(new Color(0.11f, 0.12f, 0.15f), 1f);
        var lining = AnnexMesh.Solid(new Color(0.08f, 0.085f, 0.1f), 1f);
        var metal = AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.6f);
        float zc = z - 0.09f, top = 2.4f, bottom = 0.85f;
        var n = new Node3D { Name = "Curtains" };
        Root.AddChild(n);
        AnnexMesh.Cyl(n, new Vector3(1.7f, top + 0.04f, zc), 0.015f, 3.1f, metal, new Vector3(0, 0, 90), 10);   // the rail
        foreach (float x in new[] { 0.15f, 3.25f })
        {
            AnnexMesh.Ball(n, new Vector3(x, top + 0.04f, zc), 0.028f, metal);                                     // finials
            AnnexMesh.Box(n, new Vector3(x, top + 0.04f, (zc + z) / 2), new Vector3(0.02f, 0.03f, z - zc), metal);  // brackets
        }
        void Panel(float x0, float x1, int pleats)
        {
            float w = (x1 - x0) / pleats;
            AnnexMesh.Box(n, new Vector3((x0 + x1) / 2, (top + bottom) / 2, zc + 0.045f), new Vector3(x1 - x0, top - bottom, 0.004f), lining);   // the lining, window side
            AnnexMesh.Box(n, new Vector3((x0 + x1) / 2, top - 0.02f, zc), new Vector3(x1 - x0, 0.05f, 0.08f), lining);   // the gathered heading
            for (int i = 0; i < pleats; i++)
            {
                float x = x0 + (i + 0.5f) * w;
                float depth = 0.035f * (i % 2 == 0 ? 1 : -1);
                // each pleat a pair of angled cloth faces, so the panel zigzags
                AnnexMesh.Box(n, new Vector3(x - w / 4, (top + bottom) / 2, zc + depth / 2), new Vector3(Mathf.Sqrt(w * w / 4 + depth * depth), top - bottom, 0.006f), cloth, new Vector3(0, Mathf.RadToDeg(Mathf.Atan2(depth, w / 2)), 0));
                AnnexMesh.Box(n, new Vector3(x + w / 4, (top + bottom) / 2, zc + depth / 2), new Vector3(Mathf.Sqrt(w * w / 4 + depth * depth), top - bottom, 0.006f), cloth, new Vector3(0, -Mathf.RadToDeg(Mathf.Atan2(depth, w / 2)), 0));
                AnnexMesh.Torus(n, new Vector3(x - w / 2, top + 0.04f, zc), 0.022f, 0.004f, metal, new Vector3(0, 0, 90));   // rings
            }
        }
        Panel(0.3f, 1.9f, 12);    // drawn half across the glass
        Panel(2.8f, 3.2f, 6);     // bunched at the far end
        Kit.Collider(new Vector3(1.1f, (top + bottom) / 2, zc), new Vector3(1.6f, top - bottom, 0.08f));
    }

    /// <summary>The observation room: how the staff keep awake (a coffee machine, cups, caffeine tablets, a bin of
    /// energy-drink cans), a wall clock, the observer sign-in log on a clipboard, a wall phone.</summary>
    void DressObservation(float hw)
    {
        var n = new Node3D { Name = "Obs080" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.35f, 0.7f);
        var dark = AnnexMesh.Solid(new Color(0.14f, 0.14f, 0.15f), 0.5f, 0.3f);
        var white = AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.6f);
        // a counter on the -x wall with the coffee machine
        var ct = new Vector3(-hw + 0.32f, 0, 1.6f);   // a hair off the wall and its skirting
        Kit.Box(ct + new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 1.4f), AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.5f, 0.3f), 1f, true);
        Kit.Box(ct + new Vector3(0, 0.915f, 0), new Vector3(0.62f, 0.03f, 1.42f), dark, 1f, false);
        var cm = new Node3D { Position = ct + new Vector3(0.02f, 0.93f, -0.3f) };
        n.AddChild(cm);
        AnnexMesh.Box(cm, new Vector3(0, 0.2f, 0), new Vector3(0.32f, 0.4f, 0.28f), dark);
        AnnexMesh.Box(cm, new Vector3(0.12f, 0.12f, 0), new Vector3(0.1f, 0.14f, 0.2f), AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.02f), 0.4f));   // the brewing bay
        AnnexMesh.Cyl(cm, new Vector3(0.12f, 0.06f, 0), 0.06f, 0.12f, new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.85f, 0.9f, 0.4f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f }, null, 16);   // the jug
        AnnexMesh.Cyl(cm, new Vector3(0.12f, 0.035f, 0), 0.055f, 0.06f, AnnexMesh.Solid(new Color(0.15f, 0.08f, 0.03f), 0.1f), null, 16);   // coffee in it
        AnnexMesh.Cyl(cm, new Vector3(0.162f, 0.3f, -0.08f), 0.01f, 0.006f, AnnexMesh.Solid(new Color(0.9f, 0.2f, 0.1f), 0.3f, 0f, 1f), new Vector3(0, 0, 90), 10);   // its lamp
        for (int i = 0; i < 4; i++) AnnexMesh.Cyl(n, ct + new Vector3(0.05f + (i % 2) * 0.1f, 0.98f, 0.1f + i * 0.09f), 0.035f, 0.1f, white, null, 14);   // mugs
        for (int i = 0; i < 3; i++) AnnexMesh.Cyl(n, ct + new Vector3(0.12f, 0.97f, 0.5f + i * 0.05f), 0.018f, 0.06f, AnnexMesh.Solid(new Color(0.95f, 0.6f, 0.1f), 0.4f), null, 10);   // caffeine tablets
        var lbl = new Label3D { Text = "CAFFEINE 200 mg\nMAX 4 / SHIFT", FontSize = 26, PixelSize = 0.0011f, Modulate = new Color(0.1f, 0.1f, 0.1f), OutlineSize = 0, Position = ct + new Vector3(0.12f, 1.07f, 0.55f), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(lbl);
        // a bin of crushed energy-drink cans under the desk end
        var bin = new Vector3(hw - 0.35f, 0, 2.8f);
        Kit.Cylinder(bin + new Vector3(0, 0.2f, 0), 0.16f, 0.4f, steel, true);
        var rng = new System.Random(808);
        for (int i = 0; i < 6; i++)
        {
            var can = AnnexMesh.Cyl(n, bin + new Vector3((float)rng.NextDouble() * 0.16f - 0.08f, 0.38f + i * 0.012f, (float)rng.NextDouble() * 0.16f - 0.08f), 0.03f, 0.1f, AnnexMesh.Solid(i % 2 == 0 ? new Color(0.1f, 0.5f, 0.2f) : new Color(0.15f, 0.2f, 0.7f), 0.3f, 0.7f), null, 12);
            can.RotationDegrees = new Vector3((float)rng.NextDouble() * 160, (float)rng.NextDouble() * 360, 0);
        }
        // the wall clock over the door, the sign-in clipboard and a wall phone on the -x wall
        var clock = new Node3D { Position = new Vector3(-hw + 0.02f, 2.35f, 2.8f), RotationDegrees = new Vector3(0, 0, -90) };   // face (+y) into the room
        n.AddChild(clock);
        AnnexMesh.Cyl(clock, Vector3.Zero, 0.16f, 0.04f, dark, null, 28);
        AnnexMesh.Cyl(clock, new Vector3(0, 0.022f, 0), 0.14f, 0.004f, white, null, 28);
        AnnexMesh.Box(clock, new Vector3(0.04f, 0.026f, 0.01f), new Vector3(0.09f, 0.004f, 0.01f), dark);
        AnnexMesh.Box(clock, new Vector3(-0.01f, 0.028f, -0.05f), new Vector3(0.008f, 0.004f, 0.12f), dark);
        var clip = new Node3D { Position = new Vector3(-hw + 0.012f, 1.45f, 0.9f), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(clip);
        AnnexMesh.Box(clip, Vector3.Zero, new Vector3(0.24f, 0.33f, 0.01f), AnnexMesh.Solid(new Color(0.55f, 0.4f, 0.25f), 0.8f));
        AnnexMesh.Box(clip, new Vector3(0, -0.015f, 0.0075f), new Vector3(0.21f, 0.28f, 0.001f), white);
        AnnexMesh.Box(clip, new Vector3(0, 0.15f, 0.01f), new Vector3(0.09f, 0.03f, 0.012f), steel);
        var log = new Label3D { Text = "OBSERVER LOG - 080\nNAME    IN    OUT\nOstrowski 0610 0640\nBell    0645 0712\nBell    0715 ----", FontSize = 22, PixelSize = 0.0008f, Modulate = new Color(0.1f, 0.12f, 0.3f), OutlineSize = 0, Position = new Vector3(0, -0.01f, 0.0095f) };
        clip.AddChild(log);
        WallMount(clip, "080 log");
        var ph = new Node3D { Position = new Vector3(-hw + 0.012f, 1.4f, 3.5f), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(ph);
        AnnexMesh.Box(ph, new Vector3(0, 0, 0.03f), new Vector3(0.14f, 0.22f, 0.06f), AnnexMesh.Solid(new Color(0.85f, 0.83f, 0.78f), 0.6f));
        AnnexMesh.Box(ph, new Vector3(-0.04f, 0.0f, 0.075f), new Vector3(0.04f, 0.2f, 0.04f), AnnexMesh.Solid(new Color(0.85f, 0.83f, 0.78f), 0.6f));
        WallMount(ph, "080 phone");
    }

    /// <summary>The antechamber: a "LIGHTS ON" warning, a bank of switches by the inner door (one cracked, taped over),
    /// a dead floodlight on a tripod aimed at the cell door, a rack of torches, scuffs where people backed out.</summary>
    void DressAnte(float hw)
    {
        var n = new Node3D { Name = "Ante080" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.35f, 0.7f);
        var dark = AnnexMesh.Solid(new Color(0.14f, 0.14f, 0.15f), 0.5f, 0.3f);
        var yellow = AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.15f), 0.6f);
        float face = AnteZ - WallT / 2;   // the antechamber side of the cell wall
        WallMount(Kit.Plate("ALL LIGHTS ON\nAT ALL TIMES", new Vector3(1.6f + 0.95f, 1.75f, face - 0.004f), 180, 0.55f, AnnexPlates.Style.Danger), "080 lights");
        WallMount(Kit.Plate("DO NOT ENTER\nDARK", new Vector3(-2.55f, 1.75f, face - 0.004f), 180, 0.45f, AnnexPlates.Style.Caution), "080 dark");
        // the switch bank: three toggles, the middle one cracked and taped over in the ON position
        var sw = new Node3D { Position = new Vector3(1.25f, 1.3f, face - 0.012f), RotationDegrees = new Vector3(0, 180, 0) };
        n.AddChild(sw);
        AnnexMesh.Box(sw, Vector3.Zero, new Vector3(0.3f, 0.14f, 0.02f), steel);
        for (int i = 0; i < 3; i++) AnnexMesh.Box(sw, new Vector3(-0.09f + i * 0.09f, 0.0f, 0.022f), new Vector3(0.018f, 0.045f, 0.025f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.5f), new Vector3(-20, 0, 0));
        AnnexMesh.Box(sw, new Vector3(0, 0, 0.037f), new Vector3(0.05f, 0.09f, 0.003f), yellow);   // the tape
        WallMount(sw, "080 switches");
        // a floodlight on a tripod aimed at the cell, its bulb blown (taped note)
        var fl = new Vector3(-3.2f, 0, 5.4f);
        foreach (int k in new[] { 0, 1, 2 })
        {
            float a = k * Mathf.Tau / 3;
            AnnexMesh.Tube(n, new[] { fl + new Vector3(Mathf.Cos(a) * 0.4f, 0, Mathf.Sin(a) * 0.4f), fl + new Vector3(0, 1.1f, 0) }, _ => 0.012f, dark, 2, 8);
        }
        AnnexMesh.Cyl(n, fl + new Vector3(0, 1.3f, 0), 0.015f, 0.4f, dark, null, 8);
        var head = new Node3D { Position = fl + new Vector3(0, 1.55f, 0), RotationDegrees = new Vector3(-10, -60, 0) };
        n.AddChild(head);
        AnnexMesh.Box(head, Vector3.Zero, new Vector3(0.32f, 0.24f, 0.18f), dark);
        AnnexMesh.Box(head, new Vector3(0, 0, -0.092f), new Vector3(0.28f, 0.2f, 0.006f), AnnexMesh.Solid(new Color(0.55f, 0.55f, 0.5f), 0.1f));
        var note = new Label3D { Text = "BLOWN - REPLACE", FontSize = 26, PixelSize = 0.001f, Modulate = new Color(0.1f, 0.1f, 0.1f), OutlineSize = 0, Position = new Vector3(0, 0.13f, 0), RotationDegrees = new Vector3(-90, 0, 0) };
        head.AddChild(note);
        Kit.Collider(fl + new Vector3(0, 0.7f, 0), new Vector3(0.6f, 1.4f, 0.6f));
        // a torch rack on the -x wall: three clips, one torch left
        var rack = new Node3D { Position = new Vector3(-hw + 0.012f, 1.3f, 5.3f), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(rack);
        AnnexMesh.Box(rack, new Vector3(0, 0, 0.01f), new Vector3(0.5f, 0.12f, 0.02f), steel);
        for (int i = 0; i < 3; i++) AnnexMesh.Box(rack, new Vector3(-0.15f + i * 0.15f, 0, 0.035f), new Vector3(0.05f, 0.03f, 0.03f), dark);
        AnnexMesh.Cyl(rack, new Vector3(0.15f, -0.02f, 0.05f), 0.022f, 0.24f, AnnexMesh.Solid(new Color(0.85f, 0.65f, 0.1f), 0.5f), null, 12);
        WallMount(rack, "080 torches");
        // scuffs on the floor: heels dragged backwards out of the cell
        var scuff = AnnexMesh.Solid(new Color(0.18f, 0.18f, 0.18f), 1f);
        for (int i = 0; i < 5; i++) Kit.Box(new Vector3(-0.25f + i * 0.12f, 0.0015f + i * 0.0003f, AnteZ - 0.6f - i * 0.15f), new Vector3(0.03f, 0.001f, 0.45f), scuff, 1f, false, null, 12 - i * 6);
    }

    /// <summary>The cell (x -2..2, z 6.4..11): the bulb on a cord under a wire cage, black soot-like shadows that won't
    /// scrub off the walls, a steel cot with a blanket dragged half off it, an overturned chair, an IR camera in the corner,
    /// a floor drain.</summary>
    void DressCell()
    {
        var n = new Node3D { Name = "Cell080" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.3f);
        var sootMat = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("soot080.png")), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1f, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled };
        float inner = 2f - WallT / 2;
        // the bulb's cord and cage
        AnnexMesh.Cyl(n, BulbAt + new Vector3(0, 0.03f, 0), 0.004f, 0.14f, dark, null, 6);
        for (int i = 0; i < 4; i++) AnnexMesh.Box(n, BulbAt + Vector3.Down * 0.13f, new Vector3(0.11f, 0.12f, 0.004f), steel, new Vector3(0, i * 45, 0));
        // the shadows on the walls: tall man-shaped dark stains on both side walls
        foreach (var (x, z, h) in new[] { (-inner, 8.0f, 2.0f), (inner, 9.6f, 2.2f), (-inner, 10.1f, 1.8f) })
        {
            int sd = x < 0 ? 1 : -1;
            // a soft soot shadow of it on the wall (soot080.png, tools/annex_assets/soot080.py), a few mm off the paint
            var st = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(h * 0.5f, h) }, MaterialOverride = sootMat, Position = new Vector3(x + sd * 0.006f, h / 2 + 0.05f, z), RotationDegrees = new Vector3(0, sd * 90, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            n.AddChild(st);
        }
        // the cot against the back wall, the blanket dragged half off it
        var cot = new Vector3(-1.0f, 0, Depth - 0.5f);
        Kit.Box(cot + new Vector3(0, 0.4f, 0), new Vector3(1.9f, 0.05f, 0.7f), steel, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(cot + new Vector3(sx * 0.9f, 0.2f, sz * 0.3f), new Vector3(0.04f, 0.4f, 0.04f), steel, 1f, false);
        Kit.Box(cot + new Vector3(0, 0.47f, 0), new Vector3(1.8f, 0.09f, 0.62f), AnnexMesh.Solid(new Color(0.35f, 0.38f, 0.42f), 0.9f), 1f, false);
        var blanket = AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.22f), 1f);
        AnnexMesh.Box(n, cot + new Vector3(0.3f, 0.53f, 0), new Vector3(1.0f, 0.02f, 0.64f), blanket, new Vector3(0, 0, -3));
        AnnexMesh.Box(n, cot + new Vector3(1.05f, 0.26f, -0.05f), new Vector3(0.03f, 0.5f, 0.6f), blanket, new Vector3(0, 0, 18));   // hanging over the end
        AnnexMesh.Box(n, cot + new Vector3(1.4f, 0.015f, -0.1f), new Vector3(0.55f, 0.02f, 0.62f), blanket, new Vector3(0, 12, 0));   // and puddled on the floor
        // an overturned steel chair
        var ch = new Node3D { Position = new Vector3(1.1f, 0.22f, 8.4f), RotationDegrees = new Vector3(0, 30, 90) };
        n.AddChild(ch);
        AnnexMesh.Box(ch, new Vector3(0, 0, 0), new Vector3(0.42f, 0.03f, 0.42f), steel);
        AnnexMesh.Box(ch, new Vector3(0, 0.3f, 0.19f), new Vector3(0.42f, 0.55f, 0.03f), steel);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) AnnexMesh.Box(ch, new Vector3(sx * 0.19f, -0.22f, sz * 0.19f), new Vector3(0.025f, 0.45f, 0.025f), steel);
        // an IR camera high in the corner, its red ring lit
        var cam = new Node3D { Position = new Vector3(inner - 0.15f, H - 0.25f, Depth - 0.2f), RotationDegrees = new Vector3(-30, 140, 0) };
        n.AddChild(cam);
        AnnexMesh.Box(cam, Vector3.Zero, new Vector3(0.1f, 0.1f, 0.22f), dark);
        AnnexMesh.Torus(cam, new Vector3(0, 0, -0.115f), 0.035f, 0.006f, AnnexMesh.Solid(new Color(0.6f, 0.05f, 0.05f), 0.4f, 0f, 1.2f), new Vector3(90, 0, 0));
        AnnexMesh.Box(cam, new Vector3(0, 0.12f, 0.1f), new Vector3(0.04f, 0.2f, 0.04f), dark);
        // a floor drain
        Kit.Box(new Vector3(0.6f, 0.004f, 9.6f), new Vector3(0.26f, 0.008f, 0.26f), dark, 1f, false);
        for (int i = 0; i < 4; i++) Kit.Box(new Vector3(0.505f + i * 0.065f, 0.0105f, 9.6f), new Vector3(0.018f, 0.002f, 0.24f), steel, 1f, false);
    }

    // ---------------------------------------------------------------- moving through the dark

    bool Dark(Vector3 p)
    {
        // its own cell's bulb is too weak to keep it out (user 2026-12-16: it sits in the middle of the room, not the corner)
        var l = L(p);
        if (Mathf.Abs(l.X) < 2 && l.Z > AnteZ && l.Z < Depth && Mathf.Abs(l.Y) < 2) return true;
        // inside an annex room the facility's light index doesn't see the room's own lamps: dark enough unless it's a bright room
        return AnnexWorld.LightAt(A, p + Vector3.Up) < DarkMax;
    }

    /// <summary>--doortest: on its way there, if that's dark enough.</summary>
    public Vector3 NavAt => _g;
    public bool TestGo(Vector3 at, Vector3 to) { if (!Dark(at) || !Dark(to) || !Dark((at + to) / 2)) return false; _g = at; _goal = to; _goalT = 70 * 999; _walk.Path.Clear(); _form.GlobalPosition = at; return true; }
    void TickMove(float ft)
    {
        float dt = ft / 70f;
        if (_ev) { }   // (its event room says where it goes)
        else if (_fed > 0)
        {
            // fed: it stays in its room, settled
            _fed -= ft;
            _goal = W(RoomCentre);
        }
        else if ((_goalT -= ft) <= 0 || _g.DistanceTo(_goal) < 1.0f)
        {
            _goalT = 70 * Rnd(20, 40);
            var p = Player.GlobalPosition;
            // it drifts toward people in the dark; otherwise anywhere dark
            if (Player.KillTimer >= 0 && p.DistanceTo(_g) < 35 && Dark(p) && Rng.Next(100) < 60) _goal = p;
            // otherwise home, to stand in the middle of its cell under the bulb (user 2026-12-16)
            else _goal = W(RoomCentre);
        }
        var feet = _g;
        // it never comes right up to you while you're awake: it stands off a few metres and watches
        bool close = Player.KillTimer >= 0 && new Vector2(Player.GlobalPosition.X - _g.X, Player.GlobalPosition.Z - _g.Z).Length() < 3.2f && _fed <= 0;
        var next = close ? _g : _ev ? _g.MoveToward(_goal, EvStep(dt)) : _walk.Advance(A, feet, _goal, 0.9f * dt, ft, Dark);
        var mv = next - _g; mv.Y = 0;
        if (mv.LengthSquared() > 1e-6f) _form.GlobalRotation = new Vector3(0, Mathf.LerpAngle(_form.GlobalRotation.Y, Mathf.Atan2(-mv.X, -mv.Z), 0.06f), 0);
        else if ((_goalT -= ft * 2) <= 0) _goalT = 0;   // blocked by light: pick somewhere else
        _g = next;
        _form.GlobalPosition = _g; if (_ev) EvMove(dt);
        PlaceShadows(_wob);
        // smoke
        _wob += ft;
        for (int i = 0; i < _smoke.Count; i++)
        {
            var s = _smoke[i];
            s.Position += new Vector3(Mathf.Sin(_wob * 0.03f + i) * 0.0008f, 0.0015f, 0) * ft;
            if (s.Position.Y > 2.4f) s.Position = new Vector3(Rnd(-0.4f, 0.4f), 0.05f + Rnd(0, 1.4f), Rnd(-0.2f, 0.2f));
        }
        var c = _black.AlbedoColor; c.A = 0.82f + 0.12f * Mathf.Sin(_wob * 0.05f); _black.AlbedoColor = c;
        _haze?.SetShaderParameter(Sn.Of("alpha"), 0.32f + 0.08f * Mathf.Sin(_wob * 0.037f + 1));
        foreach (var (w, ph) in _wisps) w.Rotation = new Vector3(0.25f * Mathf.Sin(_wob * 0.027f + ph), 0.3f * Mathf.Sin(_wob * 0.019f + ph * 2), 0.2f * Mathf.Sin(_wob * 0.023f + ph * 3));
    }

    // ---- its event room (EventRooms/Ev080.cs)
    bool _ev;
    public bool EvOut => _fed <= 0 && _black0 < 0 && _opened;
    /// <summary>How far it reaches for you, 0..1, and what it's squeezed to.</summary>
    public float EvReach; public Vector3 EvScale = Vector3.One; public System.Action<int>? EvStepped;
    float _evT, _evReach, _evTilt, _evTiltTo, _evTiltT; int _evN; Node3D? _evBody, _evHead, _evArmL, _evArmR, _evForeL, _evForeR;
    /// <summary>It doesn't walk, it arrives: a lurch, and a stop.</summary>
    float EvStep(float dt) { float was = Mathf.PosMod(_evT, 1.15f); _evT += dt; float at = Mathf.PosMod(_evT, 1.15f); if (at < was && _g.DistanceTo(_goal) > 0.3f) EvStepped?.Invoke(_evN++ % 3); return dt * (at < 0.5f ? 4.2f * Mathf.Sin(at / 0.5f * Mathf.Pi) : 0.1f); }
    void EvMove(float dt)
    {
        if (_evBody == null) { _evBody = (Node3D)_form.FindChild("Body", true, false); _evHead = (Node3D)_form.FindChild("Head", true, false); _evArmL = (Node3D)_form.FindChild("ArmL", true, false); _evArmR = (Node3D)_form.FindChild("ArmR", true, false); _evForeL = (Node3D)_evArmL.FindChild("Fore", true, false); _evForeR = (Node3D)_evArmR.FindChild("Fore", true, false); }
        float at = Mathf.PosMod(_evT, 1.15f), go = _g.DistanceTo(_goal) > 0.3f && at < 0.5f ? Mathf.Sin(at / 0.5f * Mathf.Pi) : 0; _evReach = Mathf.MoveToward(_evReach, EvReach, dt * 0.55f); float r = _evReach * _evReach * (3 - 2 * _evReach);
        var to = Player.GlobalPosition - _g; _form.GlobalRotation = new Vector3(0, Mathf.LerpAngle(_form.GlobalRotation.Y, Mathf.Atan2(-to.X, -to.Z), Mathf.Min(1, dt * 4)), 0);
        if ((_evTiltT -= dt) < 0) { _evTiltT = Rnd(1.4f, 3.6f); _evTiltTo = Rnd(-0.62f, 0.62f); } _evTilt = Mathf.Lerp(_evTilt, _evTiltTo, Mathf.Min(1, dt * 16));   // the head goes over, all at once, like a bird's
        _evBody.Rotation = new Vector3(-0.14f - 0.3f * go - 0.2f * r, 0, 0.09f * Mathf.Sin(_evT * 1.3f) + 0.1f * go * (_evN % 2 == 0 ? 1 : -1)); _evHead!.Rotation = new Vector3(0.31f + 0.12f * r, 0, _evTilt);
        float sw = Mathf.Sin(_evT * 2.1f) * 0.07f; _evArmL!.Rotation = new Vector3(1.02f * r + 0.35f * go + sw, 0, -0.16f * r); _evArmR!.Rotation = new Vector3(0.86f * r - 0.25f * go - sw, 0, 0.16f * r); _evForeL!.Rotation = new Vector3(0.3f * r + sw, 0, 0); _evForeR!.Rotation = new Vector3(0.42f * r - sw, 0, 0);
        _form.Scale = EvScale * new Vector3(1, 1 + 0.13f * r, 1);
    }
    void EvRest() { EvReach = _evReach = 0; EvScale = Vector3.One; EvStepped = null; _form.Scale = Vector3.One; if (_evBody == null) return; _evBody.RotationDegrees = new Vector3(-8, 0, 0); _evHead!.RotationDegrees = new Vector3(18, 0, 0); foreach (var n in new[] { _evArmL!, _evArmR!, _evForeL!, _evForeR! }) n.Rotation = Vector3.Zero; }
    public float EvSleep => _drowsy / DrowsyMax;
    public Vector3 EvBody => _g;
    public void EvPlace(Vector3 at) { _ev = true; _g = _goal = at; _walk.Path.Clear(); _form.GlobalPosition = _g; EvShow(true); }
    public void EvGo(Vector3 to) => _goal = to;
    public void EvShow(bool on) { _form.Visible = on; if (_shadowRoot != null) _shadowRoot.Visible = on; }
    /// <summary>Lit up, it isn't there: it's back in its own dark.</summary>
    public void EvEnd() { if (!_ev) return; _ev = false; EvRest(); _g = _goal = W(RoomCentre); _goalT = 70 * Rnd(20, 40); _form.GlobalPosition = _g; EvShow(true); }

    // ---------------------------------------------------------------- watching it

    bool PlayerSees()
    {
        if (Player.KillTimer < 0 || Player.EyesClosed || !_form.Visible) return false;
        var eye = Player.Camera.GlobalPosition;
        var at = _g + Vector3.Up * 1.4f;
        var to = at - eye;
        if (to.Length() > 18) return false;
        if (to.Normalized().Dot(-Player.Camera.GlobalBasis.Z) < 0.6f) return false;
        return Sees(L(at), 18);
    }

    void TickDrowsy(float ft)
    {
        if (_black0 >= 0) { TickBlackout(ft); return; }
        if (_fed <= 0 && PlayerSees()) _drowsy += _ev ? ft * 2.2f : ft;   // (its event room: it wants you asleep before you find the breaker)
        else _drowsy = Mathf.Max(0, _drowsy - ft * 0.15f);
        if (_drowsy > 70)
        {
            float k = _drowsy / DrowsyMax;
            A.Ui.Drowse(k);
            Player.BlinkTimer -= ft * k * 0.8f;   // the eyes want to close
        }
        if (_drowsy >= DrowsyMax)
        {
            _black0 = 0; _drowsy = 0;
            Player.Playable = false;
            if (Log) GD.Print("[080] blackout");
        }
    }

    void TickBlackout(float ft)
    {
        _black0 += ft; A.Ui.Drowse(1);   // (and on waking, the lids come up again)
        A.Ui.Fade = Mathf.Clamp(_black0 / 140f, 0, 1);
        if (_black0 < 70 * 7) return;
        _black0 = -1;
        A.Ui.Fade = 0;
        Player.Playable = Player.KillTimer >= 0;
        Nightmares = true;
        Player.CameraShake = 2;
        Player.Stamina = Mathf.Min(Player.Stamina, 20);
        // where it was: gone; the sense that it was close
        _goalT = 0;
        Say("You come round on the floor. Your watch has jumped - minutes gone, maybe more. Your neck prickles: something was standing very close, looking down at you, for a long time.", 8);
    }

    void TickNightmares(float ft)
    {
        if (!Nightmares || Player.KillTimer < 0) return;
        if (_flash > 0)
        {
            _flash -= ft;
            A.Ui.Tint(new Color(0, 0, 0, 0.85f));
            A.Ui.BigText("\n\n\n(  ◦  )            (  ◦  )\n", new Color(0.75f, 0.76f, 0.8f, 0.8f));
        }
        if (_stumble > 0) { _stumble -= ft; AnnexEffects.SpeedThisTick(0.25f); }
        if ((_nmT -= ft) > 0) return;
        _nmT = 70 * Rnd(40, 90);
        if (Rng.Next(2) == 0) { _flash = 18; Sound("SFX\\Horror\\Horror" + Rand(0, 16) + ".ogg", PlayerLocal, 3, 0.5f); }
        else { _stumble = 70; Player.CameraShake = 3; Say("Your foot catches on nothing and you stumble. For a second you could have sworn the floor was dark water.", 4); }
    }

    /// <summary>People who stand watching it nod off where they stand (one scientist in ten runs never does).</summary>
    void TickNpcs(float ft)
    {
        if (_fed > 0 || Engine.GetPhysicsFrames() % 20 != 0) return;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.KnockedOut > 0 || h == _immune || h.InParty) continue;
            float d = h.GlobalPosition.DistanceTo(_g);
            if (d > 9) { _npcWatch.Remove(h); continue; }
            if (!h.CanSee(_g)) continue;
            _npcWatch[h] = _npcWatch.GetValueOrDefault(h) + 20;
            if (_npcWatch[h] < 70 * 12) continue;
            _npcWatch.Remove(h);
            h.KnockOut();
            SayNear(h.GlobalPosition, $"{h.DisplayName}'s eyes go heavy. They sway, and fold down onto the floor, asleep.", 4);
        }
    }

    // ---------------------------------------------------------------- feeding it

    void TickFeed(float ft)
    {
        if (_fed > 0) return;
        var room = new Aabb(new Vector3(-2, -0.5f, AnteZ), new Vector3(4, 3, Depth - AnteZ));
        var d = NpcHuman.All.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.InParty && h.PartyWait && h.Role == HumanRole.ClassD && room.HasPoint(L(h.GlobalPosition)));
        bool away = Player.GlobalPosition.DistanceTo(W(RoomCentre)) > 7;
        if (d == null || !away) { _feedT = 0; return; }
        if ((_feedT += ft) < 70 * 8) return;
        _feedT = 0;
        var name = d.DisplayName;
        d.LeaveParty();
        d.Vanish();
        _fed = FedFor;
        _g = W(RoomCentre); _form.GlobalPosition = _g; _walk.Path.Clear();
        if (Nightmares) Nightmares = false;
        _drowsy = 0;
        Say($"Somewhere behind you a voice - {name}'s - says your name once, puzzled. Then nothing. That night-heavy pressure behind your eyes lifts, all at once.", 8);
        if (Log) GD.Print($"[080] fed {name}");
    }

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => GodotObject.IsInstanceValid(_form) ? new[] { _form.GlobalPosition } : System.Array.Empty<Vector3>();   // think-rate LOD: checked to run on elapsed time

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { _form.GlobalPosition = W(RoomCentre + new Vector3(0.3f, 0, 0.8f)); _g = _form.GlobalPosition; PlaceShadows(0); return; }
        if (!_opened && Entrance != null) { _opened = true; Entrance.Open = true; Entrance.Locked = true; }   // broken open since the breach
        if (_immune == null && Rng.Next(10) == 0 && NpcHuman.All.FirstOrDefault(h => h.Role == HumanRole.Scientist && !h.IsDead) is { } sci) _immune = sci;
        else if (_immune == null) _immune = A.Humans.FirstOrDefault() ?? NpcHuman.All.FirstOrDefault();   // (no one: only a placeholder - it never matters)
        TickMove(ft);
        TickNpcs(ft);
        TickFeed(ft);
    }

    public override string[] Afflictions => new[] { "_drowsy", "Nightmares" };   // kept by a save
    public override string[] PerPlayer => new[] { "_drowsy", "Nightmares", "_black0", "_nmT", "_flash", "_stumble" };
    /// <summary>Its pull on each player and the nightmares after (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickDrowsy(ft);
        TickNightmares(ft);
    }

    public override string Describe() => $"at {L(_g):0.0} goal {_goal.DistanceTo(_g):0.0} m dark {Dark(_g)} drowsy {_drowsy / 70:0.0}/{DrowsyMax / 70:0}s nightmares {Nightmares} fed {_fed / 70:0}s";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "watch": _g = W(RoomCentre); _goal = _g; _goalT = 70 * 60; _form.GlobalPosition = _g; Player.Teleport(W(new Vector3(0, 1.4f, AnteZ - 1.4f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "sleepy": _drowsy = DrowsyMax * 0.35f; break;
            case "sleepier": _drowsy = DrowsyMax * 0.75f; break;
            case "blackout": _drowsy = DrowsyMax - 70; _g = W(RoomCentre); _goal = _g; _goalT = 70 * 60; Player.Teleport(W(new Vector3(0, 1.4f, AnteZ - 1.4f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "nightmare": Nightmares = true; _nmT = 70; break;
            case "look": _g = W(RoomCentre); _goal = _g; _goalT = 70 * 600; _form.GlobalPosition = _g; Kit.Light(RoomCentre + new Vector3(0, 2.2f, -1.2f), Colors.White, 1.2f, 4); break;
            case "roam": Player.Teleport(W(new Vector3(0, 1.4f, -6f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[080] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-080

Object Class: Euclid

Special Containment Procedures: SCP-080 is contained in a 4 x 4 m room lit by a single 15 W bulb, which is never to be replaced with a brighter one or switched off. Observation is through the curtained window only, and is limited to thirty (30) minutes per observer per day. The antechamber doors are interlocked. Observers are to keep a dream journal for the duration of their assignment and for two weeks after.

Description: SCP-080 is a shadow-like humanoid entity approximately 2 m tall, visible only in low light. Bright light causes it to withdraw. Persons who watch SCP-080 for extended periods become drowsy and eventually lose consciousness; on waking they report the impression that SCP-080 was close to them, and subsequently suffer recurring nightmares.

SCP-080 has been observed to remain in its room, quiescent, for long periods after a person has been left alone with it. Testing of this behaviour is no longer permitted.

Note: a small number of personnel appear unaffected by SCP-080. The reason is not known.";

    const string Journal1 = @"Dream Journal - Dr. Ostrowski

Day 3: Dreamt of the room. The bulb was out. Something stood in the corner. Woke at 03:10.

Day 7: The room again. It was closer. It didn't have a face but it was looking at me. Woke at 03:10.

Day 12: The room is my bedroom now in the dream. It stands at the foot of the bed. I asked it what it wants. It leaned down.

Day 13: Requesting reassignment.";

    const string Journal2 = @"Dream Journal - Agent Bell

Night 1: nothing
Night 2: nothing
Night 3: the corridor outside the cell, all the lights off. Its eyes are like two cigarette ends in the dark, smoking. It follows me home.

Night 6: in the dream I'm the one in the room and it's watching me through the curtain. I can hear it breathing on the glass.

Night 9: I'm not going to write down what it did in this one.";

    const string Journal3 = @"[Torn from a notebook, written hard enough to tear the paper.]

it holds me down every night now it holds me down and it opens me up like a coat and climbs in and walks around in me and in the morning i'm on the floor of the cell and nobody knows how i got here

they left Kowalski in there with it. just for an hour. he's gone. it slept for a whole month after.
it's hungry again.";
}
