using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using S = ScpcbD.Sim.Map.SubLevelSpecs;

namespace ScpcbD.World;

/// <summary>
/// The monitor in a sub-level lift's car (user 2026-12-31): which floor this is, SCP-079's face while it has the lift, noise near anything that
/// upsets electronics. A Euclid game is saved at it as at any other screen.
/// </summary>
public sealed class LiftMonitor
{
    public Node3D Node = null!; Label3D _text = null!; MeshInstance3D _face = null!, _glass = null!; StandardMaterial3D _faceMat = null!; string _floor = ""; int _tick; public bool Noise { get; private set; }
    static readonly Color Green = new(0.45f, 1f, 0.55f), Red = new(1f, 0.3f, 0.2f);

    public static LiftMonitor Make(Node3D room, bool up)
    {
        // on the car's back wall, over the rail, facing its door
        var n = new Node3D { Name = "LiftMonitor", Position = new Vector3(S.Cabin.X, 1.72f, S.Cabin.Z - S.CabinHalf - 0.097f) }; room.AddChild(n);
        var shell = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.21f), 0.6f, 0.2f); var trim = AnnexMesh.Solid(new Color(0.36f, 0.37f, 0.36f), 0.5f, 0.4f);
        AnnexMesh.Box(n, new Vector3(0, 0, 0.05f), new Vector3(0.66f, 0.54f, 0.1f), shell);
        foreach (int k in new[] { -1, 1 }) { AnnexMesh.Box(n, new Vector3(0, k * 0.235f, 0.11f), new Vector3(0.664f, 0.074f, 0.03f), trim); AnnexMesh.Box(n, new Vector3(k * 0.295f, 0, 0.11f), new Vector3(0.074f, 0.396f, 0.03f), trim); }
        MeshInstance3D Quad(float z, StandardMaterial3D mat) { var q = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.52f, 0.4f) }, MaterialOverride = mat, Position = new Vector3(0, 0, z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; n.AddChild(q); return q; }
        var m = new LiftMonitor { Node = n, _floor = up ? "UPPER LEVEL\n\nv  SUB-LEVEL" : "SUB-LEVEL\n\n^  UPPER LEVEL" };
        m._glass = Quad(0.104f, new StandardMaterial3D { AlbedoColor = new Color(0.012f, 0.03f, 0.02f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
        m._faceMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\AIface.jpg")) }; m._face = Quad(0.108f, m._faceMat); m._face.Visible = false;
        n.AddChild(m._text = new Label3D { Text = m._floor, FontSize = 40, PixelSize = 0.0011f, Position = new Vector3(0, 0, 0.109f), Modulate = Green, OutlineSize = 0, Shaded = false, DoubleSided = false });
        return m;
    }

    /// <summary>Each tick, on every machine.</summary>
    public void Show(Shaft s, Vector3 eye, float interference)
    {
        if (++_tick % 6 != 0 || Node.GlobalPosition.DistanceSquaredTo(eye) > 14 * 14) return;
        Noise = interference > 0.5f; var g = System.Random.Shared;
        // SCP-079 breaks up now and then of its own accord
        bool ai = s.Ai > 0 && !Noise; _face.Visible = ai && g.Next(14) != 0; _text.Visible = !ai;
        if (ai) { if (g.Next(12) == 0) _faceMat.AlbedoTexture = TextureCache.Load(GamePaths.Resolve(g.Next(3) == 0 ? "GFX\\AIface2.jpg" : "GFX\\AIface.jpg")); _face.Position = new Vector3(g.Next(9) == 0 ? 0.012f : 0, 0, 0.108f); return; }
        if (Noise) { const string junk = "#%&/\\|=+*?<>01"; var t = new System.Text.StringBuilder(); for (int y = 0; y < 6; y++) { for (int x = 0; x < 15; x++) t.Append(junk[g.Next(junk.Length)]); t.Append('\n'); } _text.Text = t.ToString(); _text.Modulate = Green; }
        else if (s.Broken) { _text.Text = "FAULT\n\nUSE THE STAIRS"; _text.Modulate = Red; }
        else { _text.Text = _floor; _text.Modulate = Green; }
    }
}
