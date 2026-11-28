using System.Collections.Generic;
using ScpcbD.Sim.Items;

namespace ScpcbD.Annex;

/// <summary>
/// Item templates the annex adds after CB's table, and the text of its documents. Documents use
/// the tempname "adoc": double-clicking one opens the annex's text reader instead of an image.
/// </summary>
public static class AnnexItems
{
    public static readonly Dictionary<string, string> DocText = new();
    static bool _done;

    const string Paper = @"GFX\items\paper.x", InvPaper = @"GFX\items\INVpaper.jpg";

    public static void Doc(string name, string text)
    {
        DocText[name] = text;
        ItemTemplates.Register(name, "adoc", Paper, InvPaper, "", 0.003f).Snd(0);
    }

    public static void RegisterAll()
    {
        if (_done) return;
        _done = true;
        // SCP-004's keys: "SCP-004-2" .. "SCP-004-13"
        for (int i = 2; i <= 13; i++) ItemTemplates.Register($"SCP-004-{i}", "scp004key", @"GFX\items\key.b3d", @"GFX\items\INVkey.jpg", "", 0.001f).Snd(3);
        ItemTemplates.Register("SCP-005", "scp005", @"GFX\items\key.b3d", @"GFX\items\INVkey.jpg", "", 0.001f).Snd(3).Col(200, 170, 90);
        ItemTemplates.Register("Vial labelled SCP-006", "scp006", @"GFX\items\eyedrops.b3d", @"GFX\items\INVbottle.jpg", "", 0.0012f).Snd(2).Col(150, 200, 255);
        ItemTemplates.Register("SCP-010-1 Remote", "scp010remote", @"GFX\items\electronics.x", @"GFX\items\INVelectronics.jpg", "", 0.0015f).Snd(2);
        ItemTemplates.Register("SCP-010 Collar", "scp010collar", @"GFX\items\badge.x", @"GFX\items\INVoldbadge.jpg", "", 0.0002f).Snd(2);
    }
}
