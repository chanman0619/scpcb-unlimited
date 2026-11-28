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
        AnnexModels.Hook();
        const float S = AnnexModels.ItemScale;
        // SCP-004's keys: "SCP-004-2" .. "SCP-004-13"
        for (int i = 2; i <= 13; i++) ItemTemplates.Register($"SCP-004-{i}", "scp004key", "annexgen:key004", "annexgen:icon:key004", "", S).Snd(3);
        ItemTemplates.Register("SCP-005", "scp005", "annexgen:key005", "annexgen:icon:key005", "", S).Snd(3);
        ItemTemplates.Register("Vial labelled SCP-006", "scp006", "annexgen:vial006", "annexgen:icon:vial006", "", S).Snd(2);
        ItemTemplates.Register("SCP-010-1 Remote", "scp010remote", "annexgen:remote010", "annexgen:icon:remote010", "", S).Snd(2);
        ItemTemplates.Register("SCP-010 Collar", "scp010collar", "annexgen:collar010", "annexgen:icon:collar010", "", S).Snd(2);
    }
}
