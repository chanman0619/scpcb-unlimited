using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// First-person models for annex items held in the hand (user 2026-12-12: "scp-034 should have an fps model of
/// the player holding it"). The item's own annexgen model plus D-9341's hand (ViewHands), both drawn with the
/// view-model shader like the P90 so walls never cut them. An item shows while it's selected, the inventory is
/// shut and the player is alive. Swing() plays a quick stab/thrust.
/// </summary>
public partial class AnnexHeldView : Node
{
    public PlayerController Player = null!;
    public Inventory Inventory = null!;

    sealed class Spec
    {
        public string Model = "";
        public Vector3 Pos, Rot;        // where the item sits in camera space
        public float Scale = 1;         // drawn bigger than life, as view models are
        public Vector3? Blade, Back;    // instead of Rot: where the item's -z (the blade) and +x (the back of the hand) point in view space
        public ViewHands.Grip? Hand;    // in the item's own space
    }

    static readonly Dictionary<string, Spec> Specs = new()
    {
        // SCP-034: held in the right fist, blade forward and a little in; the haft lies along z (blade toward -z)
        ["scp034"] = new Spec
        {
            // a hammer grip (user 2026-12-12: "does not look right" - the hand was mirrored, thumb toward the pommel): the haft
            // runs through the fist, index and thumb toward the blade, fingers up the right side and curled over the top
            // placed like a CS:GO knife (user 2026-12-12): low on the right, the forearm running in from the bottom-right
            // corner, the blade out ahead toward the middle of the view, nearly level, canted a little
            // the usual FPS knife pose (CS:GO, CoD; user 2026-12-12: "model the hand after that"): the right fist low on the right,
            // the forearm off the bottom-right of the view, the haft diagonal across the palm so the blade angles up and left
            // toward the middle of the screen, edge down; the thumb wrapped across the curled index on the near side
            // the usual FPS knife pose (CS:GO, CoD; user 2026-12-12): the right fist low on the right, blade out of the thumb and
            // index side angling up and left toward the middle, the back of the hand and its row of knuckles toward the camera
            // (not the fingertips: that read as holding it backwards), the wrist bent so the forearm runs off the bottom right
            Model = "knife034", Pos = new Vector3(0.17f, -0.205f, -0.38f), Scale = 1.3f,   // a little lower (user 2026-12-12)
            Blade = new Vector3(-0.31f, 0.62f, -0.72f), Back = new Vector3(-0.75f, -0.15f, 0.45f),   // the item's +x: its -x, the back of the hand, faces away right, so the palm side shows (user 2026-12-12)
            Hand = new ViewHands.Grip
            {
                // a right hand: palm on the left of the haft facing right, fingers up and wrapped round it, index and thumb at
                // the blade end; the forearm bends back at the wrist toward the camera
                Palm = new Vector3(-0.026f, -0.014f, 0.045f), Dir = Vector3.Up, Across = Vector3.Forward, Normal = Vector3.Right,
                Curl = new[] { new[] { 72f, 80f, 38f }, new[] { 76f, 82f, 40f }, new[] { 78f, 82f, 40f }, new[] { 80f, 80f, 40f } },
                ThumbDir = new Vector3(0.7f, 0.7f, -0.15f), ThumbCurl = 20, Elbow = new Vector3(-0.07f, -0.34f, 0.16f),   // a straighter wrist (user 2026-12-12)   // the thumb pressed along the haft toward the blade
            },
        },
    };

    static AnnexHeldView? _live;
    static readonly Dictionary<string, Spec> More = new()
    {
        // the fire extinguisher (user 2026-12-13): carried low on the right by its top handle, the hose swung forward so the
        // horn points ahead past the bottle's left; the right hand over the handle and lever, fingers wrapped forward
        ["extinguisher"] = new Spec
        {
            Model = "extinguisherview", Pos = new Vector3(0.2f, -0.66f, -0.5f), Rot = new Vector3(6, 4, 0), Scale = 1f,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0.01f, 0.6f, 0.02f), Dir = Vector3.Forward, Across = Vector3.Left, Normal = Vector3.Down,
                ThumbDir = new Vector3(-0.3f, -0.2f, -1f), ThumbCurl = 15, Elbow = new Vector3(0.14f, 0.3f, 0.42f),
            },
        },
    };
    static AnnexHeldView()
    {
        foreach (var kv in More) Specs[kv.Key] = kv.Value;
        // SCP-063 (user 2026-12-14): held like the knife, low on the right, bristles forward and up toward the middle
        var k = Specs["scp034"];
        Specs["brush063"] = new Spec { Model = "brush063", Pos = new Vector3(0.22f, -0.44f, -0.36f), Scale = 1.3f, Blade = new Vector3(-0.3f, 0.45f, -0.84f), Back = k.Back, Hand = k.Hand };
    }
    float _spray;

    /// <summary>The extinguisher's burst: a cone of white powder out of the horn, and a kick.</summary>
    public static void Spray()
    {
        if (_live == null || _live._shown == null) return;
        _live._spray = 1;
        var muzzle = _live._view.FindChild("Muzzle", true, false) as Node3D;
        var cam = _live.Player.Camera;
        var from = muzzle?.GlobalPosition ?? cam.GlobalPosition + -cam.GlobalBasis.Z * 0.5f;
        var dir = -cam.GlobalBasis.Z;
        var p = new CpuParticles3D
        {
            OneShot = true, Explosiveness = 0.15f, Amount = 70, Lifetime = 1.1f, LocalCoords = false,
            Direction = Vector3.Forward, Spread = 9, InitialVelocityMin = 5.5f, InitialVelocityMax = 8f, Gravity = new Vector3(0, -0.6f, 0),
            DampingMin = 6, DampingMax = 9, ScaleAmountMin = 0.6f, ScaleAmountMax = 1.1f,
            ScaleAmountCurve = new Curve(),
            // CB's soft cloud sprite (the missing res://assets/fx/smoke.png drew plain squares, user 2026-12-14)
            Mesh = new QuadMesh { Size = new Vector2(0.35f, 0.35f), Material = AnnexFx.Sprite("GFX\\smoke2.png", false) },
            ColorRamp = new Gradient { Colors = new[] { new Color(1, 1, 1, 0.8f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } },
        };
        p.ScaleAmountCurve.AddPoint(new Vector2(0, 0.3f)); p.ScaleAmountCurve.AddPoint(new Vector2(1, 3.5f));
        _live.Player.GetParent().AddChild(p);
        p.GlobalPosition = from;
        p.GlobalBasis = Basis.LookingAt(dir, Vector3.Up);
        p.Emitting = true;
        p.GetTree().CreateTimer(2).Timeout += p.QueueFree;
    }
    Node3D _view = null!;
    string? _shown;
    float _swing, _raise, _scrub;

    /// <summary>Test hook: freeze the view model where it is in the world (its camera-space pose kept) so it can be looked at
    /// from outside, the way a modeller turns it round.</summary>
    public static void Detach()
    {
        if (_live == null) return;
        var v = _live._view;
        var anchor = new Node3D();
        _live.Player.GetParent().AddChild(anchor);
        anchor.GlobalTransform = _live.Player.Camera.GlobalTransform;
        v.Reparent(anchor, false);
        _live._detached = true;
    }
    bool _detached;

    /// <summary>Play the held item's thrust (SCP-034's cut).</summary>
    public static void Swing() { if (_live != null) _live._swing = 1; }
    /// <summary>Set each tick while something is being scrubbed (SCP-063): the hand works back and forth.</summary>
    public static float Scrubbing;
    float _scrubPh;

    public override void _Ready()
    {
        _live = this;
        _view = new Node3D { Name = "AnnexHeld", Visible = false };
        Player.Camera.AddChild(_view);
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.AnnexHeldView");
        var sel = Inventory.SelectedItem;
        string? want = sel != null && !Inventory.InvOpen && Player.KillTimer >= 0 && Specs.ContainsKey(sel.Data.TempName) ? sel.Data.TempName : null;
        if (_detached) return;
        if (want != _shown) Show(want);
        if (want == null) return;
        var s = Specs[want];
        _raise = Mathf.MoveToward(_raise, 0, 0.08f);
        float k = _swing > 0.5f ? (1 - _swing) * 2 : _swing * 2;   // out and back
        _swing = Mathf.MoveToward(_swing, 0, 0.09f);
        float kick = _spray; _spray = Mathf.MoveToward(_spray, 0, 0.12f);
        float bob = Mathf.Sin(Time.GetTicksMsec() / 160f) * Player.CurrSpeed * 0.5f;
        // scrubbing: pushed up and out toward the surface, then short hard strokes side to side and in and out
        float sc = Mathf.Clamp(Scrubbing, 0, 1); Scrubbing = Mathf.Max(0, Scrubbing - 1);
        _scrub = Mathf.MoveToward(_scrub, sc, 0.08f);
        _scrubPh += 0.33f;
        var scrub = new Vector3(Mathf.Sin(_scrubPh) * 0.045f - 0.06f, 0.17f + Mathf.Sin(_scrubPh * 2) * 0.008f, -0.1f + Mathf.Cos(_scrubPh) * 0.02f) * _scrub;
        _view.Position = s.Pos + scrub + new Vector3(-k * 0.05f, -_raise * 0.25f + bob * 0.4f + k * 0.03f + kick * 0.012f, -k * 0.16f + kick * 0.03f);
        var swing = Basis.FromEuler(new Vector3(Mathf.DegToRad(-k * 18), Mathf.DegToRad(k * 10), 0));
        if (s.Blade is { } bl && s.Back is { } bk)
        {
            var z = -bl.Normalized();
            var x = (bk - z * bk.Dot(z)).Normalized();
            _view.Basis = swing * new Basis(x, z.Cross(x), z);
        }
        else _view.RotationDegrees = s.Rot + new Vector3(-k * 18, k * 10, 0);
    }

    void Show(string? name)
    {
        foreach (var c in _view.GetChildren()) c.QueueFree();
        _shown = name;
        _view.Visible = name != null;
        if (name == null) return;
        var s = Specs[name];
        var holder = new Node3D { Scale = Vector3.One * s.Scale };
        _view.AddChild(holder);
        if (AnnexModels.Make(s.Model) is { } model) holder.AddChild(model);
        ToViewModel(holder);
        if (s.Hand != null) ViewHands.Build(holder, TestGrip(s.Hand));
        _raise = 1;
    }

    /// <summary>Test hook: --heldgrip=px,py,pz,dx,dy,dz,nx,ny,nz overrides the hand's palm, wrist-to-knuckle and palm-normal.</summary>
    static ViewHands.Grip TestGrip(ViewHands.Grip g)
    {
        var a = System.Array.Find(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--heldgrip="));
        if (a == null) return g;
        var v = System.Array.ConvertAll(a[11..].Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        g.Palm = new Vector3(v[0], v[1], v[2]); g.Dir = new Vector3(v[3], v[4], v[5]).Normalized(); g.Normal = new Vector3(v[6], v[7], v[8]).Normalized();
        g.Across = g.Normal.Cross(g.Dir).Normalized();
        if (v.Length > 9) g.Across *= v[9];
        return g;
    }

    /// <summary>Swap the model's materials for the view-model shader (same colour, texture, roughness, metal).</summary>
    static void ToViewModel(Node n)
    {
        if (n is MeshInstance3D mi)
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            var src = mi.MaterialOverride as BaseMaterial3D ?? mi.GetActiveMaterial(0) as BaseMaterial3D;
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/viewmodel.gdshader") };
            if (src != null)
            {
                m.SetShaderParameter("tint", src.AlbedoColor);
                if (src.AlbedoTexture != null) m.SetShaderParameter("albedo_tex", src.AlbedoTexture);
                m.SetShaderParameter("rough", src.Roughness);
                m.SetShaderParameter("metal", src.Metallic);
                m.SetShaderParameter("fill", 0.3f);
            }
            mi.MaterialOverride = m;
        }
        foreach (var c in n.GetChildren()) ToViewModel(c);
    }
}
