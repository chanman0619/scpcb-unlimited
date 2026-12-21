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

    public static PlayerAvatar Attach(PlayerController p, string name = "")
    {
        var a = new PlayerAvatar { Name = "Avatar", _p = p, _tag = name.Trim() };
        p.AddChild(a);
        return a;
    }

    public override void _Ready()
    {
        TopLevel = true;   // drawn at _vis, not stuck to the body's updates
        var abs = GamePaths.Resolve("GFX\\npcs\\classd.b3d");
        _obj = ModelBuilder.Instantiate(abs);
        if (_obj == null) return;
        var data = ModelBuilder.GetData(abs);
        float w = Width(_obj);
        _obj.Scale = Vector3.One * (0.5f / Mathf.Max(w, 0.0001f)) * K;
        _obj.Position = new Vector3(0, -(0.3f * K + 0.05f), 0);
        _obj.Rotation = new Vector3(0, Mathf.Pi, 0);
        AddChild(_obj);
        _anim = data != null ? ModelAnimator.For(_obj, data) : null;
        if (_tag != "") NameShirt();
        _anim?.SetFrame(_frame);
        _last = _vis = _p.GlobalPosition;
        _visYaw = _p.GlobalRotation.Y;
    }

    // ---- the name on the shirt: CB's Class-D texture drawn again in a little viewport with the name added, and that
    // picture put on this body's shirt (only this one: the NPCs keep CB's)

    // where on classd1.jpg (1024 square): the front's right chest, above the pocket, and the back under "CLASS D". The
    // model mirrors its UVs: the text is drawn mirrored on both (user 2026-12-21: "patches are mirrored" - the front was
    // drawn straight)
    static readonly Rect2 FrontTag = new(232, 86, 118, 30);
    static readonly Rect2 BackName = new(70, 505, 290, 56);
    static readonly bool TagMirrorFront = System.Array.IndexOf(CmdArgs.All, "--tagflipfront") < 0;
    /// <summary>Test (--tagshot=front): every body drawn turned round, to see its front.</summary>
    static readonly bool TestTurn = System.Array.IndexOf(CmdArgs.All, "--tagshot=front") >= 0;
    static readonly bool TagMirrorBack = System.Array.IndexOf(CmdArgs.All, "--tagflipback") < 0;

    void NameShirt()
    {
        var texPath = GamePaths.Resolve("GFX\\npcs\\classd1.jpg");
        var baseTex = TextureCache.Load(texPath);
        if (baseTex == null || _obj == null) return;
        string text = "D-" + _tag.ToUpperInvariant();
        var size = baseTex.GetSize();
        float k = size.X / 1024f;
        var vp = new SubViewport { Size = new Vector2I((int)size.X, (int)size.Y), Disable3D = true, TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        AddChild(vp);
        vp.AddChild(new TextureRect { Texture = baseTex, Size = size, StretchMode = TextureRect.StretchModeEnum.Scale });
        Font? font = null;
        var fp = GamePaths.Resolve(@"GFX\font\courbd\Courier New.ttf");
        if (System.IO.File.Exists(fp)) { var ff = new FontFile(); ff.LoadDynamicFont(fp); font = ff; }
        Label Lbl(Rect2 r, Color c, int px, bool mirror)
        {
            var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Position = r.Position * k, Size = r.Size * k, ClipText = false };
            if (font != null) l.AddThemeFontOverride("font", font);
            // shrink until it fits the patch
            int fs = (int)(px * k);
            while (fs > 6 && font != null && font.GetStringSize(text, HorizontalAlignment.Left, -1, fs).X > r.Size.X * k * 0.94f) fs--;
            l.AddThemeFontSizeOverride("font_size", fs);
            l.AddThemeColorOverride("font_color", c);
            if (mirror) { l.PivotOffset = r.Size * k / 2; l.Scale = new Vector2(-1, 1); }
            vp.AddChild(l);
            return l;
        }
        // the front: a white ID tag with a thin dark edge, the name in black
        vp.AddChild(new ColorRect { Position = (FrontTag.Position - Vector2.One * 2) * k, Size = (FrontTag.Size + Vector2.One * 4) * k, Color = new Color(0.15f, 0.12f, 0.08f) });
        vp.AddChild(new ColorRect { Position = FrontTag.Position * k, Size = FrontTag.Size * k, Color = new Color(0.9f, 0.88f, 0.82f) });
        Lbl(FrontTag, new Color(0.05f, 0.05f, 0.05f), 24, TagMirrorFront);
        // the back: stencilled like "CLASS D" above it
        Lbl(BackName, new Color(0.17f, 0.11f, 0.05f, 0.9f), 50, TagMirrorBack);
        var vt = vp.GetTexture();
        int swapped = 0;
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                    if (mi.GetActiveMaterial(i) is BaseMaterial3D m && m.AlbedoTexture == baseTex)
                    {
                        var dup = (BaseMaterial3D)m.Duplicate();
                        dup.AlbedoTexture = vt;
                        mi.SetSurfaceOverrideMaterial(i, dup);
                        swapped++;
                    }
            foreach (var c in n.GetChildren()) Visit(c);
        }
        Visit(_obj);
        GD.Print($"[avatar] {_p.Name}: shirt reads \"{text}\" ({swapped} surfaces)");
    }

    /// <summary>Their speed in Blitz units a tick (CB's 70), averaged over the last 20 ticks.</summary>
    public float Speed { get; private set; }

    public override void _PhysicsProcess(double delta)
    {
        if (_anim == null || _obj == null) return;
        float ticks = Mathf.Clamp((float)delta * 70f, 0.25f, 4f);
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
        if (_p.KillTimer < 0) Play(1, 19, 0.25f * ticks, false);
        else if (Speed < 0.004f) Play(210, 235, 0.1f * ticks, true);
        else if (_running) Play(301, 319, Speed * 18 * ticks * dir, true);
        else Play(236, 260, Speed * 18 * ticks * dir, true);
        // crouching sinks the body a little (no crouch animation on the Class-D model)
        _obj.Position = new Vector3(0, -(0.3f * K + 0.05f) - _p.CrouchState * 0.12f * K, 0);
        // the drawn body: toward the real position at their speed (a little faster to catch up), turning smoothly
        float move = Mathf.Max(Speed * 1.3f, 0.01f) * K * ticks;
        var to = now - _vis;
        _vis = to.Length() <= move || to.Length() > 1.5f ? now : _vis + to.Normalized() * move;
        _visYaw = Mathf.LerpAngle(_visYaw, _p.GlobalRotation.Y, Mathf.Min(1f, 0.3f * ticks));
        GlobalTransform = new Transform3D(new Basis(Vector3.Up, _visYaw + (TestTurn ? Mathf.Pi : 0)), _vis);
        if (GaitLog && Engine.GetPhysicsFrames() % 35 == 0)
            GD.Print($"[gait] {_p.Name}: speed {Speed:0.000} {(_p.KillTimer < 0 ? "dead" : Speed < 0.004f ? "idle" : _running ? "RUN" : "walk")}{(_along < 0 ? " backwards" : "")} frame {_frame:0.0} (drawn {(_vis - now).Length() / K:0.00} behind)");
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
