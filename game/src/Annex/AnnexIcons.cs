using System.Collections.Generic;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Inventory icons for annex items, rendered once from the item's own model in an off-screen
/// viewport (CB's INV*.jpg look: the object on black, lit from the top left; user 2026-12-12: the grey card read as whitish).
/// </summary>
public static class AnnexIcons
{
    static readonly Dictionary<string, Texture2D> Cache = new();

    public static Texture2D? Get(string model)
    {
        if (Cache.TryGetValue(model, out var t)) return t;
        var tree = Engine.GetMainLoop() as SceneTree;
        var m = AnnexModels.Make(model);
        if (tree == null || m == null) return null;
        var vp = new SubViewport { Size = new Vector2I(64, 64), OwnWorld3D = true, TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Once, Msaa3D = Viewport.Msaa.Msaa4X };
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.55f, 0.55f, 0.55f) };
        vp.AddChild(new WorldEnvironment { Environment = env });
        vp.AddChild(m);
        // frame the model from its bounds
        var box = new Aabb(); bool first = true;
        foreach (var n in m.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            var t3 = Transform3D.Identity;
            for (Node? c = mi; c != null && c != m; c = c.GetParent()) if (c is Node3D n3) t3 = n3.Transform * t3;
            var b = t3 * mi.GetAabb();
            box = first ? b : box.Merge(b); first = false;
        }
        float size = Mathf.Max(box.Size.X, Mathf.Max(box.Size.Y, box.Size.Z));
        var center = box.GetCenter();
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = size * 1.25f, Near = 0.001f, Far = 100 };
        var eye = center + new Vector3(0.6f, 1.0f, -0.7f).Normalized() * (size * 3 + 0.2f);
        cam.Transform = new Transform3D(Basis.Identity, eye).LookingAt(center, Vector3.Up);
        vp.AddChild(cam);
        var sun = new DirectionalLight3D { LightEnergy = 1.4f };
        sun.Transform = new Transform3D(Basis.Identity, center + new Vector3(-1, 2, -1)).LookingAt(center, Vector3.Up);
        vp.AddChild(sun);
        tree.Root.CallDeferred(Node.MethodName.AddChild, vp);
        var tex = vp.GetTexture();
        Cache[model] = tex;
        return tex;
    }
}
