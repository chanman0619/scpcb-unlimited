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

    /// <summary>A comic book (AnnexComics.Books): read like a document, but on the floor and in the inventory it's a comic
    /// with its own cover.</summary>
    public static void Comic(string name, string text)
    {
        DocText[name] = text;
        int id = AnnexComics.Id(name);
        ItemTemplates.Register(name, "adoc", $"annexgen:comicbook{id}", $"annexgen:icon:comicbook{id}", "", AnnexModels.ItemScale).Snd(0);
    }

    const string Log066 = @"Experiment Log 066-Beta (torn page)

...subject (D-4211) instructed to pluck the strands of SCP-066 in a set order. Strands numbered 1 to 6 from the top, as marked in tape on the specimen.

Sequence 1-1-2-1-4-3 (the opening phrase of ""Happy Birthday to You""): SCP-066 played along, made a sound researchers described as ""a giggle"", and produced a small baked confection from within its mass. Analysis: a cupcake, blue icing. Fresh. Harmless.

Sequence 6-6-6-5: [the rest of the page is torn away]";

    public static void RegisterAll()
    {
        if (_done) return;
        _done = true;
        AnnexModels.Hook();
        const float S = AnnexModels.ItemScale;
        // a Level 0 keycard (not in CB): CB's card model with tools/annex_assets/keycard0.py's grey art;
        // the elevator janitor carries one (user request 2026-12-09). Absolute paths pass GamePaths.Resolve.
        string items = ScpcbD.Core.GamePaths.Res("res://assets/annex/items/");
        ItemTemplates.Register("Level 0 Key Card", "key0", @"GFX\items\keycard.x", items + "INVkey0.png", "", 0.0004f, items + "keycard0.jpg");
        // SCP-022's storeroom: a keycard that sat 183 s in the morgue comes back eaten through (opens nothing)
        ItemTemplates.Register("Corroded Key Card", "misc", @"GFX\items\keycard.x", items + "INVkeyrust.png", "", 0.0004f, items + "keycardrust.jpg");
        // SCP-004's keys: "SCP-004-2" .. "SCP-004-13"
        for (int i = 2; i <= 13; i++) ItemTemplates.Register($"SCP-004-{i}", "scp004key", "annexgen:key004", "annexgen:icon:key004", "", S).Snd(3);
        ItemTemplates.Register("SCP-005", "scp005", "annexgen:key005", "annexgen:icon:key005", "", S).Snd(3);
        ItemTemplates.Register("Vial labelled SCP-006", "scp006", "annexgen:vial006", "annexgen:icon:vial006", "", S).Snd(2);
        ItemTemplates.Register("SCP-010-1 Remote", "scp010remote", "annexgen:remote010", "annexgen:icon:remote010", "", S).Snd(2);
        ItemTemplates.Register("Blue Lady Cigarette", "scp013", "annexgen:cig013", "annexgen:icon:cig013", "", S).Snd(2);
        ItemTemplates.Register("Book of Matches", "matches", "annexgen:matches013", "annexgen:icon:matches013", "", S).Snd(2);
        ItemTemplates.Register("Containment Gel", "goo018", "annexgen:goo018", "annexgen:icon:goo018", "", S).Snd(2);
        ItemTemplates.Register("SCP-018", "scp018", "annexgen:ball018", "annexgen:icon:ball018", "", S).Snd(2);
        ItemTemplates.Register("Arc Lamp", "lamp017", "annexgen:lamp017", "annexgen:icon:lamp017", "", S).Snd(2);
        ItemTemplates.Register("Sealant Canister", "sealant015", "annexgen:sealant015", "annexgen:icon:sealant015", "", S).Snd(2);
        ItemTemplates.Register("SCP-010 Collar", "scp010collar", "annexgen:collar010", "annexgen:icon:collar010", "", S).Snd(2);
        // SCP-025's garments (one tempname: the module tells them apart by name)
        ItemTemplates.Register("1970s Sweater Vest", "scp025", "annexgen:vest025", "annexgen:icon:vest025", "", S).Snd(0);
        ItemTemplates.Register("Wool Scarf", "scp025", "annexgen:scarf025", "annexgen:icon:scarf025", "", S).Snd(0);
        ItemTemplates.Register("Leather Work Gloves", "scp025", "annexgen:gloves025", "annexgen:icon:gloves025", "", S).Snd(0);
        ItemTemplates.Register("Old Work Boots", "scp025", "annexgen:boots025", "annexgen:icon:boots025", "", S).Snd(0);
        ItemTemplates.Register("Tranquilizer Pistol", "tranq027", "annexgen:tranq027", "annexgen:icon:tranq027", "", S).Snd(2);
        ItemTemplates.Register("Tranquilizer Dart", "dart027", "annexgen:dart027", "annexgen:icon:dart027", "", S).Snd(2);
        ItemTemplates.Register("Videotape: STUDIO 024", "tape024", "annexgen:tape024", "annexgen:icon:tape024", "", S).Snd(2);
        ItemTemplates.Register("Apple", "apple026", "annexgen:apple026", "annexgen:icon:apple026", "", S).Snd(0);
        ItemTemplates.Register("SCP-030", "scp030", "annexgen:ariel030", "annexgen:icon:ariel030", "", S).Snd(0);
        ItemTemplates.Register("UV Lamp", "uvlamp030", "annexgen:uvlamp030", "annexgen:icon:uvlamp030", "", S).Snd(2);
        ItemTemplates.Register("Ariel's Tincture", "tincture030", "annexgen:tincture030", "annexgen:icon:tincture030", "", S).Snd(2);
        ItemTemplates.Register("Copper Wire", "wire030", "annexgen:wire030", "annexgen:icon:wire030", "", S).Snd(2);
        ItemTemplates.Register("Novelty Foam Finger", "misc", "annexgen:foam024", "annexgen:icon:foam024", "", S).Snd(0);
        ItemTemplates.Register("Magnesium Ribbon", "misc", "annexgen:wire030", "annexgen:icon:wire030", "", S).Snd(2);
        ItemTemplates.Register("Flame Projector", "flame031", "annexgen:flame031", "annexgen:icon:flame031", "", S).Snd(2);
        ItemTemplates.Register("SCP-033", "scp033", "annexgen:sheet033", "annexgen:icon:sheet033", "", S).Snd(0);
        ItemTemplates.Register("Pulped Paper", "misc", Paper, InvPaper, "", 0.003f).Snd(0);
        ItemTemplates.Register("SCP-034", "scp034", "annexgen:knife034", "annexgen:icon:knife034", "", S).Snd(2);
        ItemTemplates.Register("SCP-040-1c", "pet040c", "annexgen:pet040c", "annexgen:icon:pet040c", "", S).Snd(4);
        ItemTemplates.Register("Violet Crystal", "crystal030", "annexgen:crystal030", "annexgen:icon:crystal030", "", S).Snd(2);
        ItemTemplates.Register("Euthanasia Kit", "kit042", "annexgen:kit042", "annexgen:icon:kit042", "", S).Snd(2);
        ItemTemplates.Register("SCP-043", "scp043", "annexgen:record043", "annexgen:icon:record043", "", S).Snd(0);
        ItemTemplates.Register("SCP-048 Catalog Card", "card048", "annexgen:card048", "annexgen:icon:card048", "", S).Snd(0);
        // carriers (user 2026-12-14): a bag for first aid kits, and two wallets made into one with a third row
        ItemTemplates.Register("Medical Bag", "medbag", "annexgen:medbag", "annexgen:icon:medbag", "", S).Snd(2);
        ItemTemplates.Register("Trifold Wallet", "wallet", @"GFX\items\wallet.b3d", items + "INVtrifold.png", "", 0.0005f, "", 1).Snd(2).Col(55, 55, 58);   // the wallet, in black
        // a wallet with a keycard in it, through 914 on fine or very fine: reads its one card at any reader (user 2026-12-14)
        // the Storage Clipboard (user 2026-12-19): 914 Fine on a clipboard, or Ariel's two clipboards; CB's clipboard in steel blue,
        // icon from tools/annex_assets/storageclip.py
        ItemTemplates.Register(ScpcbD.Player.StorageClip.Name, ScpcbD.Player.StorageClip.Temp, @"GFX\items\clipboard.b3d", items + "INVstorageclip.png", "", 0.003f).Snd(0).Col(110, 140, 200);
        ItemTemplates.Register("Smart Wallet", "smartwallet", @"GFX\items\wallet.b3d", items + "INVsmartwallet.png", "", 0.0005f, "", 1).Snd(2).Col(45, 62, 105);
        ItemTemplates.Register("Lavender Sprig", "lavender049", "annexgen:lavender049", "annexgen:icon:lavender049", "", S).Snd(0);
        // SCP-051 .. SCP-060
        ItemTemplates.Register("Teddy Bear", "toy053", "annexgen:bear053", "annexgen:icon:bear053", "", S).Snd(0);
        ItemTemplates.Register("Child's Drawing", "toy053", Paper, InvPaper, "", 0.003f).Snd(0);
        ItemTemplates.Register("Silica Desiccant Pack", "silica054", "annexgen:silica054", "annexgen:icon:silica054", "", S).Snd(0);
        ItemTemplates.Register("Door Wedge", "wedge055", "annexgen:wedge055", "annexgen:icon:wedge055", "", S).Snd(0);
        ItemTemplates.Register("Fungicide Sprayer", "spray059", "annexgen:spray059", "annexgen:icon:spray059", "", S).Snd(2);
        ItemTemplates.Register("Griseofulvin", "griseo059", @"GFX\items\pill.b3d", @"GFX\items\INVpillwhite.jpg", "", 0.0001f).Snd(2).Col(170, 200, 255);
        // SCP-061 .. SCP-070 (2026-12-14)
        ItemTemplates.Register("Blank External Drive", "drive062", "annexgen:drive062", "annexgen:icon:drive062", "", S).Snd(2);
        ItemTemplates.Register("062 Data Drive", "drive062data", "annexgen:drivedata062", "annexgen:icon:drivedata062", "", S).Snd(2);
        ItemTemplates.Register("062 Data Drive (Voynich)", "drive062data", "annexgen:drivedata062", "annexgen:icon:drivedata062", "", S).Snd(2);
        ItemTemplates.Register("062 Data Drive (Akkadian)", "drive062data", "annexgen:drivedata062", "annexgen:icon:drivedata062", "", S).Snd(2);
        ItemTemplates.Register("062 Data Drive (Site ███)", "drive062site", "annexgen:drivedata062", "annexgen:icon:drivedata062", "", S).Snd(2);
        ItemTemplates.Register("SCP-063", "brush063", "annexgen:brush063", "annexgen:icon:brush063", "", S).Snd(2);
        ItemTemplates.Register("SCP-064 Original Brick", "brick064", "annexgen:brick064", "annexgen:icon:brick064", "", S).Snd(3);
        ItemTemplates.Register("SCP-065-1 Fragment", "frag065", "annexgen:frag065", "annexgen:icon:frag065", "", S).Snd(3);
        ItemTemplates.Register("Cupcake", "cupcake066", "annexgen:cupcake066", "annexgen:icon:cupcake066", "", S).Snd(1);
        Doc("Experiment Log 066-Beta (torn page)", Log066);
        ItemTemplates.Register("SCP-067", "pen067", "annexgen:pen067", "annexgen:icon:pen067", "", S).Snd(2);
        ItemTemplates.Register("Blank Notepad", "notepad067", "annexgen:notepad067", "annexgen:icon:notepad067", "", S).Snd(0);
        ItemTemplates.Register("SCP-068", "scp068", "annexgen:figure068", "annexgen:icon:figure068", "", S).Snd(1);
        ItemTemplates.Register("PTFE Box", "box068", "annexgen:box068", "annexgen:icon:box068", "", S).Snd(1);
        ItemTemplates.Register("PTFE Box Key", "key068", "annexgen:key068", "annexgen:icon:key068", "", S).Snd(1);
        ItemTemplates.Register("Sticky Foam Gun", "foam070", "annexgen:foam070", "annexgen:icon:foam070", "", S).Snd(2);
        ItemTemplates.Register("Food Tray", "tray070", "annexgen:tray070", "annexgen:icon:tray070", "", S).Snd(1);
        // 072-080
        ItemTemplates.Register("Desiccant Pack", "desiccant075", "annexgen:desiccant075", "annexgen:icon:desiccant075", "", S).Snd(0);
        ItemTemplates.Register("SCP-075", "scp075", "annexgen:snail075", "annexgen:icon:snail075", "", S).Snd(2);
        ItemTemplates.Register("Cup of SCP-075 Secretion", "cup075", "annexgen:cup075", "annexgen:icon:cup075", "", S).Snd(2);
        ItemTemplates.Register("SCP-079 Copy", "drive079", "annexgen:drivedata062", "annexgen:icon:drivedata062", "", S).Snd(2);
        ItemTemplates.Register("SCP-061 CD-ROM", "cd061", "annexgen:cd061", "annexgen:icon:cd061", "", S).Snd(2);
        ItemTemplates.Register("Fire Extinguisher", "extinguisher", "annexgen:extinguisher", "annexgen:icon:extinguisher", "", S).Snd(2);
        ItemTemplates.Register("Insulin Ampoule", "insulin081", "annexgen:insulin081", "annexgen:icon:insulin081", "", S).Snd(2);
        ItemTemplates.Register("Ration Bar", "ration081", "annexgen:ration081", "annexgen:icon:ration081", "", S).Snd(2);
        ItemTemplates.Register("Cassy's Drawing Pad", "pad085", "annexgen:pad085", "annexgen:icon:pad085", "", S).Snd(0);
        ItemTemplates.Register("SCP-087 Release Key", "key087", "annexgen:key087", "annexgen:icon:key087", "", S).Snd(1);
        ItemTemplates.Register("SCP-090", "cube090", "annexgen:cube090", "annexgen:icon:cube090", "", S).Snd(1);
        ItemTemplates.Register("Videotape: Exploration II", "tape087", "annexgen:tape087", "annexgen:icon:tape087", "", S).Snd(2);
        foreach (var lg in Scp087.Logs) ItemTemplates.Register(lg.Name, lg.Kind, $"annexgen:{lg.Kind}", $"annexgen:icon:{lg.Kind}", "", S).Snd(lg.Kind == "recorder087" ? 2 : 0);
        ItemTemplates.Register("Flood Lamp (Exploration II)", "lamp087", "annexgen:lamp087", "annexgen:icon:lamp087", "", S).Snd(2);
        // 091-099
        ItemTemplates.Register("Combination Padlock", "misc", "annexgen:padlock091", "annexgen:icon:padlock091", "", S).Snd(3);
        ItemTemplates.Register("Training Clicker", "clicker098", "annexgen:clicker098", "annexgen:icon:clicker098", "", S).Snd(2);
        ItemTemplates.Register("Mackerel", "fish098", "annexgen:fish098", "annexgen:icon:fish098", "", S).Snd(0);
        ItemTemplates.Register("Saltwater Sprayer", "spray097", "annexgen:spray097", "annexgen:icon:spray097", "", S).Snd(2);
        ItemTemplates.Register("Filing Cabinet Key", "key095", "annexgen:key087", "annexgen:icon:key087", "", S).Snd(1);
        ItemTemplates.Register("SCP-092 Disc", "cd092", "annexgen:cd092", "annexgen:icon:cd092", "", S).Snd(1);
        ItemTemplates.Register("Portable CD Player", "player092", "annexgen:player092", "annexgen:icon:player092", "", S).Snd(2);
        ItemTemplates.Register("SCP-093", "disc093", "annexgen:disc093", "annexgen:icon:disc093", "", S).Snd(1);
        ItemTemplates.Register("Cereal", "cereal093", "annexgen:cereal093", "annexgen:icon:cereal093", "", S).Snd(0);
        ItemTemplates.Register("Lord's Tears", "tears093", "annexgen:tears093", "annexgen:icon:tears093", "", S).Snd(1);
        ItemTemplates.Register("Revolver", "revolver093", "annexgen:revolver093", "annexgen:icon:revolver093", "", S).Snd(2);
        // 101-123
        ItemTemplates.Register("SCP-104", "ball104", "annexgen:ball104", "annexgen:icon:ball104", "", S).Snd(1);
        ItemTemplates.Register("Insulated Gloves", AnnexGloves.Temp, "annexgen:gloves104", "annexgen:icon:gloves104", "", S).Snd(0);
        ItemTemplates.Register("SCP-107", "shell107", "annexgen:shell107", "annexgen:icon:shell107", "", S).Snd(2);
        ItemTemplates.Register("SCP-109", "canteen109", "annexgen:canteen109", "annexgen:icon:canteen109", "", S).Snd(1);
        Scp101.RegisterItems(); Scp137.RegisterItems(); Scp138.RegisterItems(); Scp140.RegisterItems(); Scp141.RegisterItems(); Scp143.RegisterItems(); Scp144.RegisterItems();
        Scp198.RegisterItems(); Scp199.RegisterItems(); Scp189.RegisterItems(); Scp190.RegisterItems(); Scp195.RegisterItems(); Scp197.RegisterItems(); Scp178.RegisterItems(); Scp180.RegisterItems(); Scp183.RegisterItems(); Scp184.RegisterItems(); Scp185.RegisterItems(); Scp149.RegisterItems(); Scp151.RegisterItems(); Scp152.RegisterItems(); Scp154.RegisterItems(); Scp155.RegisterItems(); Scp156.RegisterItems(); Scp158.RegisterItems(); Scp159.RegisterItems(); Scp162.RegisterItems(); Scp163.RegisterItems(); Scp164.RegisterItems(); Scp165.RegisterItems(); Scp167.RegisterItems(); Scp168.RegisterItems(); Scp170.RegisterItems(); Scp172.RegisterItems(); Scp174.RegisterItems(); Scp175.RegisterItems();
        Scp115.RegisterItems(); Scp117.RegisterItems(); Scp119.RegisterItems(); Scp122.RegisterItems(); Scp124.RegisterItems(); Scp125.RegisterItems(); Scp127.RegisterItems(); Scp129.RegisterItems(); Scp132.RegisterItems(); Scp133.RegisterItems();
        ItemTemplates.Register("Bread and Dates", "meal114", "annexgen:meal114", "annexgen:icon:meal114", "", S).Snd(0);
        ItemTemplates.Register("Dragon-Snail Egg", "egg111", "annexgen:egg111", "annexgen:icon:egg111", "", S).Snd(2);
        ItemTemplates.Register("Intravenous Feed Bag", "ivbag103", "annexgen:ivbag103", "annexgen:icon:ivbag103", "", S).Snd(0);
        ItemTemplates.Register("Support Unit Battery", "batt103", "annexgen:batt103", "annexgen:icon:batt103", "", S).Snd(2);
        ItemTemplates.Register("Iceberg Lettuce", "lettuce111", "annexgen:lettuce111", "annexgen:icon:lettuce111", "", S).Snd(0);
        ItemTemplates.Register("SCP-113", "stone113", "annexgen:stone113", "annexgen:icon:stone113", "", S).Snd(1);
        ItemTemplates.Register("SCP-123", "hole123", "annexgen:hole123", "annexgen:icon:hole123", "", S).Snd(3);
        foreach (var c in new[] { "Velvet Cape", "Plumed Hat", "Jewelled Sash" }) ItemTemplates.Register(c, "costume082", "annexgen:costume082", "annexgen:icon:costume082", "", S).Snd(0);
    }
}
