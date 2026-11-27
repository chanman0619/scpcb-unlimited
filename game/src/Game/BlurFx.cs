using Godot;
using ScpcbD.Player;

namespace ScpcbD.Game;

/// <summary>
/// CB's blur (Dreamfilter.bb UpdateBlur + the BlurVolume lines in Main.bb): every frame the previous
/// displayed frame is drawn over the new one with alpha BlurVolume, so moving the view smears into
/// ghost trails. BlurVolume = Max(Min(0.95, BlurTimer / 1000), CurveValue(0, BlurVolume, 20)).
/// A small SubViewport copies the root viewport's last frame; this overlay shows that copy.
/// </summary>
public partial class BlurFx : TextureRect
{
    public static float BlurVolume;
    SubViewport _copy = null!;
    TextureRect _copyRect = null!;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        StretchMode = StretchModeEnum.Scale;
        _copy = new SubViewport { RenderTargetUpdateMode = SubViewport.UpdateMode.Always, TransparentBg = false, Disable3D = true };
        _copyRect = new TextureRect { StretchMode = StretchModeEnum.Scale };
        _copy.AddChild(_copyRect);
        AddChild(_copy);
        Texture = _copy.GetTexture();
        Visible = false;
    }

    public override void _Process(double delta)
    {
        // CB updates this once per rendered frame with FPSfactor; the timer itself runs in Drinks.Tick
        float fps = (float)delta * 70f;
        BlurVolume = Mathf.Min(BlurVolume + (0 - BlurVolume) / Mathf.Max(20f / Mathf.Max(fps, 0.0001f), 1f), 0.95f);
        if (Drinks.BlurTimer > 0) BlurVolume = Mathf.Max(Mathf.Min(0.95f, Drinks.BlurTimer / 1000f), BlurVolume);
        bool on = BlurVolume > 0.01f;
        Visible = on;
        _copy.RenderTargetUpdateMode = on ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (!on) return;
        var size = (Vector2I)GetViewportRect().Size;
        if (_copy.Size != size) { _copy.Size = size; _copyRect.Size = size; }
        _copyRect.Texture ??= GetViewport().GetTexture();
        Modulate = new Color(1, 1, 1, BlurVolume);
    }
}
