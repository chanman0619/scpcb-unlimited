using Godot;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>An eye put to one of SCP-133's holes: the view (and what is heard) from the far side of the wall, through a round
/// opening. Any movement, a click or the right button steps back.</summary>
public partial class AnnexPeek : CanvasLayer
{
    static AnnexPeek? _live;
    public static bool Looking => _live != null && IsInstanceValid(_live);
    Camera3D _cam = null!; PlayerController _who = null!; float _yaw, _pitch, _t; Basis _face;

    public static void Show(Annex a, PlayerController who, Vector3 eye, Vector3 dir)
    {
        _live?.Leave();
        var up = Mathf.Abs(dir.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        var p = new AnnexPeek { Layer = 4, Name = "Peek133", _who = who, _face = Basis.LookingAt(dir, up) };
        p._cam = new Camera3D { Fov = 62, Near = 0.02f, Far = who.Camera.Far, Environment = who.Camera.Environment, CullMask = who.Camera.CullMask, TopLevel = true };
        a.AddChild(p); a.AddChild(p._cam); p._cam.GlobalTransform = new Transform3D(p._face, eye); p._cam.MakeCurrent(); _live = p;
        var r = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = @"shader_type canvas_item;
uniform float aspect = 1.78;
void fragment(){ vec2 p = (UV - 0.5) * vec2(aspect, 1.0); float r = length(p); float k = smoothstep(0.40, 0.45, r); COLOR = vec4(vec3(0.004), max(k, 0.12 + 0.35 * smoothstep(0.2, 0.42, r))); }" } } };
        r.SetAnchorsPreset(Control.LayoutPreset.FullRect); p.AddChild(r);
        var v = a.GetViewport().GetVisibleRect().Size; ((ShaderMaterial)r.Material).SetShaderParameter(Sn.Of("aspect"), v.X / v.Y);
    }

    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseMotion m && Input.MouseMode == Input.MouseModeEnum.Captured)
        { _yaw = Mathf.Clamp(_yaw - m.Relative.X * 0.0015f, -0.55f, 0.55f); _pitch = Mathf.Clamp(_pitch - m.Relative.Y * 0.0015f, -0.45f, 0.45f); GetViewport().SetInputAsHandled(); }
        else if (e is InputEventMouseButton { Pressed: true } && _t > 0.25f) { GetViewport().SetInputAsHandled(); Leave(); }
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!IsInstanceValid(_who) || _who.KillTimer < 0 || _t > 0.25f && _who.CurrSpeed > 0.005f) { Leave(); return; }
        _cam.GlobalBasis = _face * new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, _pitch);
    }

    public static void Close() { if (Looking) _live!.Leave(); }
    public void Leave()
    {
        if (_live == this) _live = null;
        if (IsInstanceValid(_who) && IsInstanceValid(_who.Camera)) _who.Camera.MakeCurrent();
        if (IsInstanceValid(_cam)) _cam.QueueFree();
        QueueFree();
    }
    public override void _ExitTree() { if (_live == this) _live = null; }
}
