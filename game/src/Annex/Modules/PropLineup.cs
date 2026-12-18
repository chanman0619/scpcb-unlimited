using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Debug only (--annex-lineup): every directional prop the modules use, at yaw 0, each with a red floor arrow pointing
/// local -z, so the model's front can be read off a top-down screenshot (used by the prop-orientation check).
/// </summary>
public sealed class PropLineup : AnnexModule
{
    public override string Number => "999";
    public override string Title => "Prop Lineup";
    public override string ObjectClass => "Safe";
    public override float Width => 24f;
    public override float Depth => 20f;
    public override int EntranceKey => 0;

    public static readonly string[] Names =
    {
        "desk", "console", "locker", "bookcase", "bed", "breakerbox", "vent", "vending", "sink", "tv002", "chesstable",
        "armchair014", "sidetable014", "gramophone014", "locker010", "lifesupport041", "turntable043", "case034", "case005",
        "cig013", "records014",
        "GFX\\map\\Props\\officeseat_a.x", "GFX\\map\\Props\\cabinet_a.x", "GFX\\map\\Props\\monitor.x", "GFX\\map\\Props\\keyboard.x",
        "GFX\\map\\Props\\boxfile_a.x", "GFX\\map\\Props\\crate1.x",
    };

    public override void Build()
    {
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), 6f);
        Kit.Light(new Vector3(0, 5.5f, 10), new Color(1, 1, 1), 3f, 30);
        var red = AnnexMesh.Solid(new Color(0.9f, 0.05f, 0.05f), 0.9f);
        for (int i = 0; i < Names.Length; i++)
        {
            var at = new Vector3(-9.6f + (i % 7) * 3.2f, 0, 2.6f + (i / 7) * 4.2f);
            var n = Names[i];
            if (n.StartsWith("GFX")) Kit.Prop(n, at, 0, 1f, false); else Model(n, at, 0);
            Kit.Box(at + new Vector3(0, 0.01f, -0.9f), new Vector3(0.06f, 0.01f, 1.8f), red, 1f, false);
            Kit.Box(at + new Vector3(0, 0.012f, -1.8f), new Vector3(0.3f, 0.01f, 0.1f), red, 1f, false);
            Kit.Sign(System.IO.Path.GetFileNameWithoutExtension(n), at + new Vector3(0, 0.02f, 1.3f), 0, 0.006f, new Color(0, 0, 0), 48).RotationDegrees = new Vector3(-90, 180, 0);
        }
    }
}
