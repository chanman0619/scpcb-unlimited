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
        public ViewHands.Grip? Hand2;   // the other hand, for something big
        public ViewHands.Grip? Aux;     // a hand that comes in for a moment (pulling SCP-109's cork)
        public bool Gloves;             // shown in insulated gloves if they're carried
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
        // SCP-104: on the open right palm, fingers cupped up round it (user 2026-12-22: "an fps viewmodel where you can toss it")
        float br = AnnexModels13.BallR;
        Specs["ball104"] = new Spec
        {
            Model = "ball104", Pos = new Vector3(0.13f, -0.25f, -0.42f), Rot = new Vector3(8, 0, 0), Scale = 1.1f, Gloves = true,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0, -0.012f, 0.012f), Dir = Vector3.Forward, Across = Vector3.Right, Normal = Vector3.Up,
                Curl = new[] { new[] { 28f, 34f, 22f }, new[] { 24f, 34f, 22f }, new[] { 26f, 36f, 24f }, new[] { 32f, 38f, 24f } },
                ThumbDir = new Vector3(0.75f, 0.65f, -0.25f), ThumbCurl = 22, Elbow = new Vector3(0.12f, -0.2f, 0.42f),
            },
        };
        // SCP-113: lying in the hollow of the (gloved) right hand
        Specs["stone113"] = new Spec
        {
            Model = "stone113", Pos = new Vector3(0.15f, -0.24f, -0.38f), Rot = new Vector3(14, 24, 0), Scale = 1.25f, Gloves = true,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0.004f, -0.002f, 0.022f), Dir = new Vector3(-0.35f, 0, -0.94f).Normalized(), Across = new Vector3(0.94f, 0, -0.35f).Normalized(), Normal = Vector3.Up,
                Curl = new[] { new[] { 30f, 48f, 30f }, new[] { 32f, 50f, 30f }, new[] { 36f, 52f, 32f }, new[] { 42f, 54f, 32f } },
                ThumbDir = new Vector3(0.1f, 0.5f, -0.86f), ThumbCurl = 28, Elbow = new Vector3(0.2f, -0.2f, 0.4f),
            },
        };
        // SCP-123: the cage held out in front in both hands, by its lower struts
        float cr = AnnexModels13.CageR;
        ViewHands.Grip Side(int s) => new()
        {
            Palm = new Vector3(s * (cr * 0.93f), cr - 0.13f, 0.06f), Dir = new Vector3(-s * 0.3f, 0.25f, -0.92f).Normalized(), Across = Vector3.Up, Normal = new Vector3(-s * 0.93f, 0.2f, -0.3f).Normalized(),
            Curl = new[] { new[] { 52f, 58f, 36f }, new[] { 50f, 60f, 38f }, new[] { 54f, 60f, 38f }, new[] { 60f, 60f, 38f } },
            ThumbDir = new Vector3(-s * 0.25f, 0.85f, -0.45f), ThumbCurl = 34, Elbow = new Vector3(s * 0.55f, -0.3f, 0.62f), Left = s < 0,
        };
        Specs["hole123"] = new Spec { Model = "hole123", Pos = new Vector3(0, -0.6f, -0.8f), Scale = 0.8f, Hand = Side(1), Hand2 = Side(-1) };
        // SCP-109: the canteen by its shoulder in the right hand; the left comes for the cork
        Specs["canteen109"] = new Spec
        {
            Model = "canteen109", Pos = CanIdle, Rot = new Vector3(4, 14, 0), Scale = 1.05f,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0.078f, 0.085f, 0.012f), Dir = new Vector3(0, 0.1f, -1).Normalized(), Across = new Vector3(0, 1, 0.1f).Normalized(), Normal = Vector3.Left,
                Curl = new[] { new[] { 46f, 46f, 26f }, new[] { 46f, 46f, 26f }, new[] { 46f, 46f, 26f }, new[] { 48f, 46f, 26f } },
                ThumbDir = new Vector3(-0.8f, 0.45f, 0.25f), ThumbCurl = 18, Elbow = new Vector3(0.2f, -0.25f, 0.42f),
            },
            Aux = new ViewHands.Grip
            {
                Palm = new Vector3(-0.056f, 0.302f, 0.022f), Dir = new Vector3(0.9f, -0.1f, -0.42f).Normalized(), Across = new Vector3(-0.42f, 0, -0.9f).Normalized(), Normal = Vector3.Down,
                Curl = new[] { new[] { 34f, 46f, 28f }, new[] { 40f, 50f, 30f }, new[] { 56f, 62f, 40f }, new[] { 64f, 66f, 42f } },
                ThumbDir = new Vector3(0.93f, -0.3f, -0.1f), ThumbCurl = 14, Elbow = new Vector3(-0.42f, 0.02f, 0.3f), Left = true,
            },
        };
        }
    /// <summary>Test hook: --heldmove=drink|pour|windup plays that move round and round at quarter speed (screenshots).</summary>
    static readonly string? SlowMove = System.Array.Find(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--heldmove="))?[11..];
    float _slowT;
    static readonly Vector3 CanIdle = new(0.2f, -0.36f, -0.42f);

    // ---------------------------------------------------------------- moves with a timeline (user 2026-12-22)

    string? _move; float _moveT; int _moveFor;
    /// <summary>The SCP's own code says how far (seconds) a move of the held thing has got, every tick it lasts.</summary>
    public static void Drive(PlayerController p, string move, float t)
    {
        if (_live == null || !p.IsLocal || t < 0) return;
        _live._move = move; _live._moveT = t; _live._moveFor = 3;
    }

    // a joined player's machine doesn't run the SCPs' code: the same clocks, started by the same click
    float _own = -1; string? _ownMove; ulong _wound;
    void OwnMoves(float dt)
    {
        bool click = Player.UseHit && Time.GetTicksMsec() - Inventory.HandsBusyMs > 300 && Inventory.ClosestItem == null;
        if (_own < 0 && click && (_shown is "canteen109" or "ball104" or "hole123"))
        { _own = 0; _ownMove = _shown != "canteen109" ? "windup" : Player.Crouch ? "pour" : "drink"; }
        if (_own < 0) return;
        if (_ownMove == "drink") Scp109.DrinkStep(ref _own, dt, Player.UseDown);
        else { _own += dt; if (_own > (_ownMove == "pour" ? Scp109.PourEnd : AnnexWindup.Secs)) { if (_ownMove == "windup") _wound = Time.GetTicksMsec(); _own = -1; } }
        if (_own >= 0) Drive(Player, _ownMove!, _own);
    }

    static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp((t - a) / (b - a), 0, 1));

    /// <summary>The canteen: the cork out, up to the mouth, three swallows, down, the cork back in; or tipped forward and poured.</summary>
    void Canteen(string move, float t)
    {
        Vector3 pos = CanIdle; var rot = new Vector3(4, 14, 0); float off, hand = 0, tip;
        if (move == "drink")
        {
            const float E = Scp109.SipEnd;
            float ready = S(0, 0.32f, t) * (1 - S(E + 0.75f, E + 1.05f, t)), up = S(0.68f, 1.15f, t) * (1 - S(E, E + 0.45f, t));
            pos = pos.Lerp(new Vector3(0.05f, -0.33f, -0.4f), ready).Lerp(new Vector3(0.004f, -0.115f, -0.33f), up);
            rot = rot.Lerp(new Vector3(0, 8, 0), ready).Lerp(new Vector3(101, 0, 0), up);
            if (t > Scp109.SipAt && t < E) { float g = Mathf.Sin((t - Scp109.SipAt) / 0.3f * Mathf.Pi); g *= g; rot.X += g * 6 * up; pos.Y += g * 0.007f; }
            off = S(0.4f, 0.55f, t) * (1 - S(E + 0.62f, E + 0.74f, t));
            hand = S(0.05f, 0.34f, t) * (1 - S(0.5f, 0.72f, t)) + S(E + 0.38f, E + 0.6f, t) * (1 - S(E + 0.76f, E + 0.95f, t));
            tip = up;
        }
        else
        {
            tip = S(0.1f, 0.42f, t) * (1 - S(1.25f, 1.65f, t)); off = S(0.05f, 0.15f, t) * (1 - S(1.55f, 1.68f, t));
            pos = pos.Lerp(new Vector3(0.12f, -0.13f, -0.5f), tip); rot = rot.Lerp(new Vector3(-112, 10, 0), tip);
            if (t > 0.4f && !_poured) { _poured = true; Stream(); }
            if (t < 0.3f) _poured = false;
        }
        _view.Position = pos; _view.RotationDegrees = rot;
        if (_view.FindChild("Cork", true, false) is Node3D ck)
        {
            _corkAt ??= ck.Position;
            ck.Position = _corkAt.Value + new Vector3(0.027f * off, Mathf.Sin(off * Mathf.Pi) * 0.03f - 0.045f * off, -0.004f * off); ck.RotationDegrees = new Vector3(0, 0, -158 * off);
        }
        if (_aux != null) { _aux.Visible = hand > 0.02f; _aux.Position = new Vector3(-0.3f, -0.22f, 0.12f) * (1 - hand); }
        // the forearm runs off the bottom of the screen however the canteen is turned
        Lean(_arm, move == "drink" ? new Vector3(0.3f, -0.62f, -0.12f) : new Vector3(0.42f, -0.4f, 0.02f), tip);
    }
    bool _poured; Vector3? _corkAt; Node3D? _aux, _arm;

    void Lean(Node3D? arm, Vector3 elbow, float k)
    {
        if (arm == null) return;
        var rest = (Vector3)arm.GetMeta("rest");
        if (k < 0.001f) { arm.Basis = Basis.Identity; return; }
        var holder = _view.GetChild<Node3D>(0); var wrist = _view.Transform * (holder.Transform * arm.Position);
        var want = ((_view.Basis * holder.Basis).Inverse() * (elbow - wrist)).Normalized();
        arm.Basis = new Basis(Quaternion.Identity.Slerp(new Quaternion(rest, want), k));
    }

    /// <summary>Water out of the spout, for as long as the pour lasts.</summary>
    void Stream()
    {
        if (_view.FindChild("Spout", true, false) is not Node3D sp) return;
        var m = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.72f, 0.78f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.08f };
        var p = new CpuParticles3D
        {
            Amount = 130, Lifetime = 0.75f, LocalCoords = false, Direction = Vector3.Up, Spread = 2.5f, InitialVelocityMin = 0.7f, InitialVelocityMax = 0.9f, Gravity = new Vector3(0, -9.8f, 0),
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.004f, Mesh = new CapsuleMesh { Radius = 0.0085f, Height = 0.05f, RadialSegments = 6, Rings = 2, Material = m }, ParticleFlagAlignY = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        sp.AddChild(p); p.Emitting = true;
        p.GetTree().CreateTimer(0.85).Timeout += () => { if (IsInstanceValid(p)) p.Emitting = false; };
        p.GetTree().CreateTimer(1.8).Timeout += () => { if (IsInstanceValid(p)) p.QueueFree(); };
    }

    float _spray;

    /// <summary>The hand's throw: the arm goes out empty for a moment (the item has just left it).</summary>
    public static void Toss(PlayerController p)
    {
        if (_live == null || _live._shown == null || !p.IsLocal || _live.Inventory.InvOpen) return;
        _live._toss = 1;
    }
    float _toss;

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
        if (ScpcbD.Game.GameRoot.NetPuppet)
        {
            OwnMoves((float)delta);
            if (_shown is "ball104" or "hole123" && want == null && Time.GetTicksMsec() - _wound < 1200) { _wound = 0; _toss = 1; }
        }
        if (--_moveFor < 0) _move = null;
        if (SlowMove != null && want != null) { _slowT += (float)delta * 0.25f; if (_slowT > 3.1f) _slowT = 0; _move = SlowMove; _moveT = _slowT; }
        if (_toss > 0 && _shown != null && want != _shown)
        {
            // the follow-through: out and up, the thing itself already gone from the fingers, then down out of view
            if (_view.GetChildCount() > 0 && _view.GetChild(0) is { } held)
                foreach (var c in held.GetChildren()) if (c is Node3D m && !m.Name.ToString().StartsWith("ViewHand") && m.HasMeta("held_item")) m.Visible = false;
            float q = 1 - _toss; _toss = Mathf.MoveToward(_toss, 0, 0.06f);
            _view.Position = Specs[_shown].Pos + Back(_shown) * Mathf.Max(0, 1 - q * 3.5f) + new Vector3(-q * 0.06f, Mathf.Sin(q * Mathf.Pi) * 0.12f - q * q * 0.35f, -Mathf.Sin(Mathf.Min(1, q * 1.6f) * Mathf.Pi / 2) * 0.28f);
            return;
        }
        _toss = 0;
        if (want != _shown) Show(want);
        if (want == null) return;
        var s = Specs[want];
        if (_move is "drink" or "pour" && want == "canteen109") { _raise = 0; Canteen(_move, _moveT); return; }
        if (want == "canteen109") Canteen("drink", 0);
        float wind = _move == "windup" ? Mathf.Sin(Mathf.Clamp(_moveT / AnnexWindup.Secs, 0, 1) * Mathf.Pi / 2) : 0;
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
        _view.Position = s.Pos + scrub + new Vector3(-k * 0.05f, -_raise * 0.25f + bob * 0.4f + k * 0.03f + kick * 0.012f, -k * 0.16f + kick * 0.03f) + Back(want) * wind;
        if (want == "hole123")
        {
            // it isn't still: a slow drag to and fro, and a faint tremor
            float ms = Time.GetTicksMsec() / 1000f;
            _view.Position += new Vector3(Mathf.Sin(ms * 1.3f) * 0.006f + Mathf.Sin(ms * 47) * 0.0004f, Mathf.Sin(ms * 0.9f + 1) * 0.005f + Mathf.Sin(ms * 53) * 0.0004f, 0);
        }
        var swing = Basis.FromEuler(new Vector3(Mathf.DegToRad(-k * 18), Mathf.DegToRad(k * 10), 0));
        if (s.Blade is { } bl && s.Back is { } bk)
        {
            var z = -bl.Normalized();
            var x = (bk - z * bk.Dot(z)).Normalized();
            _view.Basis = swing * new Basis(x, z.Cross(x), z);
        }
        else _view.RotationDegrees = s.Rot + new Vector3(-k * 18 + wind * 14, k * 10, 0);
    }

    /// <summary>How far the arm goes back before a throw.</summary>
    static Vector3 Back(string name) => name == "hole123" ? new Vector3(0, 0.07f, 0.17f) : new Vector3(0.05f, 0.06f, 0.15f);

    void Show(string? name)
    {
        foreach (var c in _view.GetChildren()) { _view.RemoveChild(c); c.QueueFree(); }
        _shown = name;
        _view.Visible = name != null;
        if (name == null) return;
        var s = Specs[name];
        var holder = new Node3D { Scale = Vector3.One * s.Scale };
        _view.AddChild(holder);
        if (AnnexModels.Make(s.Model) is { } model) { model.SetMeta("held_item", true); holder.AddChild(model); }
        ToViewModel(holder);
        _aux = _arm = null; _corkAt = null; _poured = false;
        bool glove = s.Gloves && AnnexGloves.On(Player, Inventory);
        if (s.Hand != null) { s.Hand.Glove = glove; _arm = ViewHands.Build(holder, TestGrip(s.Hand)); }
        if (s.Hand2 != null) ViewHands.Build(holder, s.Hand2);
        if (s.Aux != null) { _aux = new Node3D { Visible = false }; holder.AddChild(_aux); ViewHands.Build(_aux, s.Aux); }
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
        if (n is MeshInstance3D own && own.HasMeta("own_mat"))
        {
            if (own.MaterialOverride is ShaderMaterial sm) { var mine = (ShaderMaterial)sm.Duplicate(); mine.SetShaderParameter("depth_squash", 0.97f); own.MaterialOverride = mine; }
            own.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            return;
        }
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
