using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>SCP-068 at his iron wings (user 2026-12-22: "the wire figure tries to strip the iron wings, and the wings fight
/// back"). They wake him, they throw his chains at the wire, and they grow back what was taken if he's let be; stripped to
/// the last bar, he falls out of the air, alive, and no danger to anyone.</summary>
public sealed partial class Scp070
{
    public const int FullIron = 60;
    public int Iron { get; private set; } = FullIron;
    float _beset, _regrow;

    Vector3 WingMid => _wings.GlobalPosition;
    /// <summary>The floor under his wings while there's iron on them (dead or alive), else null.</summary>
    public Vector3? WingsAt => Iron > 0 && !Annex.PhotoMode && GodotObject.IsInstanceValid(_body) ? WingFloor : null;
    public Vector3 WingFloor => _body.GlobalPosition;
    /// <summary>A hold on the wings for a figure climbing them.</summary>
    public Vector3 WingPoint(Vector3 slot) => WingMid + _body.GlobalBasis * new Vector3(Mathf.Clamp(slot.X * 1.7f, -0.9f, 0.9f), slot.Z * 0.6f, 0.1f);

    public void Beset() { if (_beset <= 0 && Log) GD.Print($"[070] SCP-068 at the wings (iron {Iron})"); _beset = 40; }
    public void LoseIron()
    {
        if (Iron <= 0) return;
        Iron--;
        if (Iron == 40) SayNear(WingMid, "Bars are coming off SCP-070's wings, unpicked end by end and walking away on wire legs.", 5);
        if (Iron == 0) Stripped();
    }

    void TickWire(float ft)
    {
        if (_beset > 0) _beset -= ft;
        else if (Iron > 0 && Iron < FullIron && (_regrow += ft) > 70 * 3) { _regrow = 0; Iron++; }
        if (Iron <= 0 || Engine.GetPhysicsFrames() % 6 != 0) return;
        if (_st == St.Sedated) { if (_beset > 0) { SayNear(WingMid, "Wire fingers close on the iron bars. The wings wake before he does.", 5); Wake("SCP-068 at his wings"); } return; }
        if (_st == St.Stirring && _t < 70 * 3 || _lashCd > 0 || _atkT >= 0 || _pinT > 0) return;
        if (Scp068.LashTarget(_body.GlobalPosition, LashR - 0.3f) is { } p) Lash("wire", p);
    }

    void Stripped()
    {
        _st = St.Fallen; _pinT = _pinTotal = 0; _atkT = -1; ClearWhips();
        _cellChains.Visible = false; _wings.Visible = false;
        var at = _body.GlobalPosition;
        LieDown();
        Sfx.Play3D(_body, "SFX\\General\\BodyFall.ogg", 10, 1f);
        SayNear(at, "The last bar comes away. SCP-070 drops to the floor with nothing on his back but two raw seams - and he's breathing. He's just a man, asleep.", 7);
        if (Log) GD.Print("[070] stripped of his wings: fallen");
    }

    void LieDown()
    {
        FigWalk(false, 0);
        _fig.SetFrame(210); _fig.ArmsDown();
        _fig.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
        _fig.Position = new Vector3(0, 0.13f, 0.85f);   // face down, his middle where he hung
        _fig.Breathe = 0.01f;
        _hit.Position = new Vector3(0, -1.5f, 0);       // the standing hit box is out of the way
    }

    public override void SaveLive(System.Collections.Generic.Dictionary<string, string> into)
    {
        SaveOut(into);
        if (Iron >= FullIron) return;
        var p = _body.GlobalPosition;
        into["Annex070.wings"] = System.FormattableString.Invariant($"{Iron}|{p.X}|{p.Y}|{p.Z}|{_body.GlobalRotation.Y}");
    }

    public override void LoadLive(System.Collections.Generic.Dictionary<string, string> from)
    {
        LoadOut(from);
        if (!from.TryGetValue("Annex070.wings", out var s)) return;
        var p = s.Split('|');
        float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
        Iron = (int)F(0);
        if (Iron > 0) return;
        _body.Reparent(A, true);
        _body.GlobalPosition = new Vector3(F(1), F(2), F(3)); _body.GlobalRotation = new Vector3(0, F(4), 0);
        _st = St.Fallen; _cellChains.Visible = false; _wings.Visible = false; LieDown();
        if (Log) GD.Print("[070] after load: stripped, lying where he fell");
    }
}
