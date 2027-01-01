using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// The body other players see (co-op, 2026-12-20): Class-D D-9341's model on a player who isn't at this screen,
/// with the Class-D NPC's idle, walk and run frames (NpcHuman: 210-235, 236-260, 301-319) and the dead pose (1-19).
/// The local player has no body of their own (first person), as in CB.
/// </summary>
public partial class PlayerAvatar : Node3D
{
    const float K = Units.BlitzToMeters;
    PlayerController _p = null!;
    /// <summary>The lobby customizer's preview (LookPreview): no player behind it, it stands idle and turns slowly.</summary>
    bool _preview;
    public GearBits PreviewGear;
    Node3D? _obj;
    ModelAnimator? _anim;
    float _frame = 210;
    Vector3 _last;
    // the speed over the last 20 ticks (~0.3 s): another player's position arrives in bursts - every 2nd tick on the
    // host, every 3rd on a joiner, unevenly when frame rates differ or the network jitters - so one tick's step jumps
    // between nothing and double or more, and the body flicked between idle, walking and running
    readonly float[] _steps = new float[20];
    int _stepI;
    float _along = 1;       // +1 moving the way they face, -1 backing up
    bool _running;
    Vector3 _vis;           // where the body is drawn: glides after the real position instead of jumping with each update
    float _visYaw;

    /// <summary>The name on their shirt: "D-" and the player's name, on the chest tag and across the back (user 2026-12-21).</summary>
    string _tag = "";
    /// <summary>Their look from the co-op lobby's customizer (CoopLook): body, face, skin, uniform.</summary>
    CoopLook _look = CoopLook.Default;
    PlayerGear? _gear;
    int _suitShown;   // 0 none, 1 hazmat, 2 SCP-163's isolation suit
    static int SuitOf(GearBits g) => !g.HasFlag(GearBits.Hazmat) ? 0 : g.HasFlag(GearBits.Isolation) ? 2 : 1;

    public static PlayerAvatar Attach(PlayerController p, string name = "", CoopLook? look = null)
    {
        var a = new PlayerAvatar { Name = "Avatar", _p = p, _tag = name.Trim(), _look = look ?? CoopLook.Default };
        p.AddChild(a);
        return a;
    }

    /// <summary>The local player's own body, for a camera that isn't their eyes (SCP-115's): on the layer mirrors draw and the
    /// player's own view leaves out.</summary>
    bool _own;
    /// <summary>Tops of the seats a player can sit on (SCP-142's stool). A body standing on one is drawn sitting: every machine in a
    /// co-op game has the same rooms, so nothing about it has to be sent.</summary>
    public static readonly System.Collections.Generic.List<Node3D> Seats = new();
    ArmPose? _legs; bool _noLegs;
    void SitIfSeated()
    {
        if (_p.KillTimer < 0 || Seats.Count == 0) return; var feet = _p.GlobalPosition - new Vector3(0, 0.3f * K, 0);
        foreach (var s in Seats)
        {
            if (!IsInstanceValid(s) || !s.IsInsideTree()) continue; var d = feet - s.GlobalPosition; if (Mathf.Abs(d.Y) > 0.2f || d.X * d.X + d.Z * d.Z > 0.04f) continue;
            if (_legs == null && !_noLegs) { _legs = ArmPose.For(_obj!); _noLegs = _legs == null; }
            if (_legs?.Sit(_visYaw + (TestTurn ? Mathf.Pi : 0)) is { } hip and > 0) _obj!.Position += Vector3.Up * (s.GlobalPosition.Y + 0.1f - hip);
            return;
        }
    }
    public static PlayerAvatar AttachOwn(PlayerController p, string name, CoopLook look)
    {
        var a = new PlayerAvatar { Name = "OwnBody", _p = p, _own = true, _tag = name.Trim(), _look = look };
        p.Camera.CullMask &= ~ScpcbD.Annex.AnnexMirror.ReflectionLayer;
        p.AddChild(a);
        return a;
    }
    public void ShowOwn(bool on)
    {
        if (Visible == on && on == (ProcessMode != ProcessModeEnum.Disabled)) return;
        Visible = on; ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        if (on) { _last = _vis = _p.GlobalPosition; _visYaw = _p.GlobalRotation.Y; }
    }
    void OwnLayers()
    {
        if (!_own || _obj == null) return;
        void Visit(Node n) { if (n is GeometryInstance3D v) { v.Layers = ScpcbD.Annex.AnnexMirror.ReflectionLayer; v.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } foreach (var c in n.GetChildren()) Visit(c); }
        Visit(_obj);
    }

    public static PlayerAvatar Preview(Node parent, string name, CoopLook look)
    {
        var a = new PlayerAvatar { Name = "Preview", _preview = true, _tag = name.Trim(), _look = look };
        parent.AddChild(a);
        return a;
    }

    /// <summary>Someone's look changed in play (SCP-113): the body is built again.</summary>
    public void SetLook(CoopLook look)
    {
        if (look == _look) return;
        _look = look;
        if (_shirtVp != null && IsInstanceValid(_shirtVp)) { _shirtVp.QueueFree(); _shirtVp = null; }
        _bodySurfs.Clear(); _gear = null; _anim = null;
        if (_obj != null && IsInstanceValid(_obj)) { RemoveChild(_obj); _obj.QueueFree(); }
        _obj = null;
        _Ready();
    }
    public bool Female => _look.Female;

    public override void _Ready()
    {
        TopLevel = !_preview;   // drawn at _vis, not stuck to the body's updates
        var abs = GamePaths.Resolve(_look.ModelPath);
        _obj = ModelBuilder.Instantiate(abs);
        if (_obj == null) return;
        var data = ModelBuilder.GetData(abs);
        float w = Width(_obj);
        _obj.Scale = Vector3.One * (0.5f / Mathf.Max(w, 0.0001f)) * K;
        _obj.Position = new Vector3(0, -(0.3f * K + 0.05f), 0);
        _obj.Rotation = new Vector3(0, Mathf.Pi, 0);
        AddChild(_obj);
        _anim = data != null ? ModelAnimator.For(_obj, data) : null;
        ApplyBody(0);
        _gear = new PlayerGear(_obj);
        _anim?.SetFrame(_frame);
        OwnLayers();
        if (_preview) return;
        _last = _vis = _p.GlobalPosition;
        _visYaw = _p.GlobalRotation.Y;
    }

    // ---- the body's picture: CB's texture repainted for their look (CoopLook), with the name on the shirt drawn on it in
    // a little viewport, put on this body only (the NPCs keep CB's)

    // where on classd1.jpg (1024 square): the front's right chest, above the pocket, and the back under "CLASS D". The
    // model mirrors its UVs: the text is drawn mirrored on both (user 2026-12-21: "patches are mirrored" - the front was
    // drawn straight). The clerk's blouse: beside the logo, and the middle of the back.
    static readonly Rect2 FrontTag = new(232, 86, 118, 30), BackName = new(70, 505, 290, 56);
    // the clerk's blouse lies on its side in clerk_d1.jpg (the collar to the left): centre, size and turn (degrees) of
    // each patch: the front across the chest under the logo (higher up the collar flaps cover it, and the right breast is
    // too narrow to read: user 2026-12-21 "hard to read"), the back between the shoulders
    static readonly (Vector2 c, Vector2 size, float rot) FrontTagF = TagF("front", 255, 185, 96, 28, -90), BackNameF = TagF("back", 660, 178, 180, 46, -90);
    static (Vector2, Vector2, float) TagF(string which, float x, float y, float w, float h, float rot)
    {
        // (test: --tagfrontf=X,Y[,ROT] / --tagbackf=X,Y[,ROT])
        if (System.Array.Find(CmdArgs.All, a => a.StartsWith($"--tag{which}f=")) is { } a2 && a2.Split('=')[1].Split(',') is { Length: >= 2 } xy)
        { x = float.Parse(xy[0]); y = float.Parse(xy[1]); if (xy.Length > 2) rot = float.Parse(xy[2]); }
        return (new Vector2(x, y), new Vector2(w, h), rot);
    }
    static readonly bool TagMirrorFront = System.Array.IndexOf(CmdArgs.All, "--tagflipfront") < 0;
    /// <summary>Test (--tagshot=front): every body drawn turned round, to see its front.</summary>
    static readonly bool TestTurn = System.Array.IndexOf(CmdArgs.All, "--tagshot=front") >= 0;
    static readonly bool TagMirrorBack = System.Array.IndexOf(CmdArgs.All, "--tagflipback") < 0;

    /// <summary>The surfaces wearing CB's body texture (found once: what gets the repainted one).</summary>
    readonly System.Collections.Generic.List<(MeshInstance3D mi, int surf, BaseMaterial3D mat)> _bodySurfs = new();
    SubViewport? _shirtVp;

    void ApplyBody(int hazmat)
    {
        if (_obj == null) return;
        _suitShown = hazmat;
        if (_bodySurfs.Count == 0)
        {
            var cbTex = TextureCache.Load(GamePaths.Resolve(_look.Female ? "GFX\\npcs\\clerk_d1.jpg" : "GFX\\npcs\\classd1.jpg"));
            void Visit(Node n)
            {
                if (n is MeshInstance3D mi && mi.Mesh != null)
                    for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                        if (mi.GetActiveMaterial(i) is BaseMaterial3D m && cbTex != null && m.AlbedoTexture == cbTex) _bodySurfs.Add((mi, i, m));
                foreach (var c in n.GetChildren()) Visit(c);
            }
            Visit(_obj);
        }
        var baseTex = _look.BodyTexture(hazmat);
        if (baseTex == null) return;
        Texture2D tex = baseTex;
        if (_tag != "") tex = NameShirt(baseTex);
        foreach (var (mi, i, m) in _bodySurfs)
        {
            var dup = (BaseMaterial3D)m.Duplicate();
            dup.AlbedoTexture = tex;
            mi.SetSurfaceOverrideMaterial(i, dup);
        }
        GD.Print($"[avatar] {(_preview ? "preview" : _p.Name)}: {(_look.Female ? "female" : "male")} look {_look}{(hazmat == 1 ? " in a hazmat suit" : hazmat == 2 ? " in an isolation suit" : "")}{(_tag != "" ? $", shirt reads \"D-{_tag.ToUpperInvariant()}\"" : "")} ({_bodySurfs.Count} surfaces)");
    }

    Texture2D NameShirt(Texture2D baseTex)
    {
        string text = "D-" + _tag.ToUpperInvariant();
        var size = baseTex.GetSize();
        float k = size.X / 1024f;
        _shirtVp?.QueueFree();
        var vp = _shirtVp = new SubViewport { Size = new Vector2I((int)size.X, (int)size.Y), Disable3D = true, TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        AddChild(vp);
        vp.AddChild(new TextureRect { Texture = baseTex, Size = size, StretchMode = TextureRect.StretchModeEnum.Scale });
        Font? font = null;
        var fp = GamePaths.Resolve(@"GFX\font\courbd\Courier New.ttf");
        if (System.IO.File.Exists(fp)) { var ff = new FontFile(); ff.LoadDynamicFont(fp); font = ff; }
        // a patch: a box at the centre given, turned, mirrored (the model's UVs are), holding the text and its backing
        void Patch(Vector2 c, Vector2 sz, float rot, bool mirror, Color ink, int px, bool tag)
        {
            var box = new Control { Position = (c - sz / 2) * k, Size = sz * k, PivotOffset = sz * k / 2, RotationDegrees = rot, Scale = mirror ? new Vector2(-1, 1) : Vector2.One };
            vp.AddChild(box);
            if (tag)
            {
                // a white ID tag with a thin dark edge
                box.AddChild(new ColorRect { Position = -Vector2.One * 2 * k, Size = (sz + Vector2.One * 4) * k, Color = new Color(0.15f, 0.12f, 0.08f) });
                box.AddChild(new ColorRect { Size = sz * k, Color = new Color(0.9f, 0.88f, 0.82f) });
            }
            var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Size = sz * k, ClipText = false };
            if (font != null) l.AddThemeFontOverride("font", font);
            int fs = (int)(px * k);   // shrunk until it fits the patch
            while (fs > 6 && font != null && font.GetStringSize(text, HorizontalAlignment.Left, -1, fs).X > sz.X * k * 0.94f) fs--;
            l.AddThemeFontSizeOverride("font_size", fs);
            l.AddThemeColorOverride("font_color", ink);
            box.AddChild(l);
        }
        // the front: the ID tag, the name in black; the back: stencilled like "CLASS D" above it (50 px was a bit big: user 2026-12-21)
        if (_look.Female)
        {
            Patch(FrontTagF.c, FrontTagF.size, FrontTagF.rot, TagMirrorFront, new Color(0.02f, 0.02f, 0.02f), 26, true);
            Patch(BackNameF.c, BackNameF.size, BackNameF.rot, TagMirrorBack, new Color(0.07f, 0.05f, 0.03f), 36, false);
        }
        else
        {
            Patch(FrontTag.GetCenter(), FrontTag.Size, 0, TagMirrorFront, new Color(0.05f, 0.05f, 0.05f), 24, true);
            Patch(BackName.GetCenter(), BackName.Size, 0, TagMirrorBack, new Color(0.17f, 0.11f, 0.05f, 0.9f), 40, false);
        }
        return vp.GetTexture();
    }

    int NetSlot => _own ? ScpcbD.Net.CoopNet.MySlot : _p.Slot;   // (a joined player's own body has slot 0 on their machine)

    /// <summary>Their speed in Blitz units a tick (CB's 70), averaged over the last 20 ticks.</summary>
    public float Speed { get; private set; }

    public override void _PhysicsProcess(double delta)
    {
        // SCP-113: their look changed while playing
        if (!_preview && Engine.GetPhysicsFrames() % 30 == 0 && ScpcbD.Net.CoopNet.I is { } net && ScpcbD.Player.Players.Multi && net.Members.Exists(m => m.Slot == NetSlot)) SetLook(net.LookOf(NetSlot));
        if (_anim == null || _obj == null) return;
        float ticks = Mathf.Clamp((float)delta * 70f, 0.25f, 4f);
        if (_preview)
        {
            Play(210, 235, 0.1f * ticks, true);
            _anim.SetFrame(_frame);
            Rotation = new Vector3(0, Rotation.Y + 0.006f * ticks, 0);
            if (SuitOf(PreviewGear) != _suitShown) ApplyBody(SuitOf(PreviewGear));
            if (_gear != null && PreviewGear != _gear.Shown) _gear.Set(PreviewGear, GlobalBasis * Vector3.Forward);
            _gear?.Follow(Rotation.Y);
            return;
        }
        var now = _p.GlobalPosition;
        var step = now - _last; step.Y = 0;
        _last = now;
        if (step.Length() > 1.5f) { _vis = now; step = Vector3.Zero; }   // a teleport (tram, pocket dimension): no sprint across the map
        _steps[_stepI] = step.Length() / K / ticks; _stepI = (_stepI + 1) % _steps.Length;
        float sum = 0; foreach (var v in _steps) sum += v;
        Speed = sum / _steps.Length;
        // which way along their facing (they face -Z): backing up plays the walk backwards
        var fwd = -_p.GlobalBasis.Z; fwd.Y = 0;
        if (step.LengthSquared() > 1e-8f && fwd.LengthSquared() > 1e-6f) _along = Mathf.Lerp(_along, Mathf.Sign(step.Normalized().Dot(fwd.Normalized()) + 0.2f), 0.3f);
        float dir = _along < 0 ? -1 : 1;
        // walk 0.018, sprint 0.045 (PlayerController): running from 0.032, back to walking under 0.026
        _running = _running ? Speed > 0.026f : Speed > 0.032f;
        if (_p.KillTimer < 0 || _p.PlayingDead) Play(1, 19, 0.25f * ticks, false);
        else if (Speed < 0.004f) Play(210, 235, 0.1f * ticks, true);
        else if (_running) Play(301, 319, Speed * 18 * ticks * dir, true);
        else Play(236, 260, Speed * 18 * ticks * dir, true);
        // brought back: they get up off the floor (user 2027-01-01), quicker if they're already walking off
        bool lies = _p.KillTimer < 0 || _p.PlayingDead; if (_lay && !lies) RiseFrom(); _lay = lies && _frame is >= 18.5f and <= 19; if (lies) _rise = null;
        // crouching sinks the body a little (no crouch animation on the Class-D model)
        _obj.Position = new Vector3(0, -(0.3f * K + 0.05f) - _p.CrouchState * 0.12f * K, 0);
        // the drawn body: toward the real position at their speed (a little faster to catch up), turning smoothly
        float move = Mathf.Max(Speed * 1.3f, 0.01f) * K * ticks;
        var to = now - _vis;
        _vis = to.Length() <= move || to.Length() > 1.5f ? now : _vis + to.Normalized() * move;
        _visYaw = Mathf.LerpAngle(_visYaw, _p.GlobalRotation.Y, Mathf.Min(1f, 0.3f * ticks));
        GlobalTransform = new Transform3D(new Basis(Vector3.Up, _visYaw + (TestTurn ? Mathf.Pi : 0)), _vis);
        SitIfSeated(); RiseOn(ticks * (Speed > 0.004f ? 3 : 1));
        // what they wear and carry (PlayerGear): a hazmat suit repaints the body as well
        if (_own) _p.Gear = PlayerGear.Of(_p, ScpcbD.Annex.Annex.Current?.Inventory ?? _p.Inv);   // (nobody else works it out for us)
        var gear = _p.KillTimer < 0 ? _p.Gear & ~(GearBits.Gun | GearBits.Remote | GearBits.Flamer) : _p.Gear;
        if (SuitOf(gear) != _suitShown) ApplyBody(SuitOf(gear));
        if (_gear != null)
        {
            if (gear != _gear.Shown) { _gear.Set(gear, GlobalBasis * Vector3.Forward); OwnLayers(); GD.Print($"[avatar] {_p.Name}: gear {gear}"); }
            _gear.Follow(_visYaw + (TestTurn ? Mathf.Pi : 0));
        }
        if (GaitLog && Engine.GetPhysicsFrames() % 35 == 0)
            GD.Print($"[gait] {_p.Name}: speed {Speed:0.000} {(_p.KillTimer < 0 ? "dead" : Speed < 0.004f ? "idle" : _running ? "RUN" : "walk")}{(_along < 0 ? " backwards" : "")} frame {_frame:0.0} (drawn {(_vis - now).Length() / K:0.00} behind)");
    }
    bool _lay; ScpcbD.World.Npcs.GetUp? _rise; ScpcbD.World.Npcs.RisenBody.Rig? _riseRig; Transform3D[]? _riseLay, _riseG; float _riseU;
    Skeleton3D? Bones => _obj?.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() as Skeleton3D;
    void RiseFrom()
    {
        if (Bones is not { } sk) return; int n = sk.GetBoneCount(); var inv = GlobalTransform.AffineInverse(); _anim!.Invalidate(); _anim.SetFrame(19);
        var at = inv * sk.GlobalTransform; var g = new Transform3D[n]; _riseLay = new Transform3D[n]; _riseG = new Transform3D[n]; for (int b = 0; b < n; b++) { g[b] = sk.GetBoneGlobalPose(b); _riseLay[b] = sk.GetBonePose(b); }
        _anim.Invalidate(); _anim.SetFrame(210); _riseRig = ScpcbD.World.Npcs.RisenBody.Rig.Measure(sk, at, _obj!.Position.Y); _anim.Invalidate(); _anim.SetFrame(_frame); if (_riseRig == null) return;
        _rise = ScpcbD.World.Npcs.RisenBody.RiseOf(_riseRig, at, b => g[b], _obj.Position.Y, null, false, NetSlot); _rise.Onto = (new Vector3(0, _obj.Position.Y, 0), _riseRig.Front); _riseU = 0; GD.Print($"[avatar] {_p.Name} gets up, off their {_rise.How}");
    }
    void RiseOn(float ticks)
    {
        if (_rise == null || _riseRig == null || Bones is not { } sk) return; if (sk.GetBoneCount() != _riseG!.Length || _riseRig.Sk != sk || (_riseU += ticks / 190) >= 1) { _rise = null; _anim!.Invalidate(); return; }
        _rise.Solve(_riseU); _riseRig.Write(_rise, GlobalTransform.AffineInverse() * sk.GlobalTransform, _riseLay!, Mathf.SmoothStep(0, 1, Mathf.Clamp(_riseU / 0.3f, 0, 1)), _riseG); _anim!.Invalidate();
    }
    static readonly bool GaitLog = System.Array.IndexOf(CmdArgs.All, "--netgaitlog") >= 0;

    void Play(float a, float b, float speed, bool loop)
    {
        if (_frame < a || _frame > b) _frame = speed < 0 ? b : a;
        _frame += speed;
        if (speed >= 0 && _frame >= b) _frame = loop ? a + (_frame - b) : b;
        if (speed < 0 && _frame <= a) _frame = loop ? b - (a - _frame) : a;
        _frame = Mathf.Clamp(_frame, a, b);
        _anim!.SetFrame(_frame);
    }

    static float Width(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var bb = t * mi.Mesh.GetAabb(); box = any ? box.Merge(bb) : bb; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size.X : 1f;
    }
}
