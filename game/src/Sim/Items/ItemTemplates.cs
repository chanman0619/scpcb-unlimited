using System.Collections.Generic;

namespace ScpcbD.Sim.Items;

/// <summary>An item type (CB ItemTemplates). Paths are CB-relative.</summary>
public sealed class ItemTemplate
{
    public int Index;
    public string Name = "", TempName = "", ObjPath = "", InvImgPath = "", ImgPath = "", TexPath = "", InvImg2Path = "";
    public float Scale;
    public bool Anim;
    public int TexFlags = 9;
    /// <summary>PickSFX index (SFX\Interact\PickItem{n}.ogg); 66 = silent.</summary>
    public int Sound = 1;
    /// <summary>EntityColor tint, or null.</summary>
    public (byte R, byte G, byte B)? Color;
    public bool Found;

    public ItemTemplate Snd(int s) { Sound = s; return this; }
    public ItemTemplate Col(int r, int g, int b) { Color = ((byte)r, (byte)g, (byte)b); return this; }
}

/// <summary>InitItemTemplates (Items.bb), generated from the original table in the same order.</summary>
public static class ItemTemplates
{
    public static readonly List<ItemTemplate> All = new();

    static ItemTemplates()
    {
        T(@"Some SCP-420-J", @"420", @"GFX\items\420.x", @"GFX\items\INV420.jpg", @"", 0.0005f).Snd(2);
        T(@"Level 1 Key Card", @"key1", @"GFX\items\keycard.x", @"GFX\items\INVkey1.jpg", @"", 0.0004f, @"GFX\items\keycard1.jpg");
        T(@"Level 2 Key Card", @"key2", @"GFX\items\keycard.x", @"GFX\items\INVkey2.jpg", @"", 0.0004f, @"GFX\items\keycard2.jpg");
        T(@"Level 3 Key Card", @"key3", @"GFX\items\keycard.x", @"GFX\items\INVkey3.jpg", @"", 0.0004f, @"GFX\items\keycard3.jpg");
        T(@"Level 4 Key Card", @"key4", @"GFX\items\keycard.x", @"GFX\items\INVkey4.jpg", @"", 0.0004f, @"GFX\items\keycard4.jpg");
        T(@"Level 5 Key Card", @"key5", @"GFX\items\keycard.x", @"GFX\items\INVkey5.jpg", @"", 0.0004f, @"GFX\items\keycard5.jpg");
        T(@"Playing Card", @"misc", @"GFX\items\keycard.x", @"GFX\items\INVcard.jpg", @"", 0.0004f, @"GFX\items\card.jpg");
        T(@"Mastercard", @"misc", @"GFX\items\keycard.x", @"GFX\items\INVmastercard.jpg", @"", 0.0004f, @"GFX\items\mastercard.jpg");
        T(@"Key Card Omni", @"key6", @"GFX\items\keycard.x", @"GFX\items\INVkeyomni.jpg", @"", 0.0004f, @"GFX\items\keycardomni.jpg");
        T(@"SCP-860", @"scp860", @"GFX\items\key.b3d", @"GFX\items\INVkey.jpg", @"", 0.001f).Snd(3);
        T(@"Document SCP-079", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc079.jpg", 0.003f).Snd(0);
        T(@"Document SCP-895", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc895.jpg", 0.003f).Snd(0);
        T(@"Document SCP-860", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc860.jpg", 0.003f).Snd(0);
        T(@"Document SCP-860-1", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc8601.jpg", 0.003f).Snd(0);
        T(@"SCP-093 Recovered Materials", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc093rm.jpg", 0.003f).Snd(0);
        T(@"Document SCP-106", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc106.jpg", 0.003f).Snd(0);
        T(@"Dr. Allok's Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc106_2.jpg", 0.0025f).Snd(0);
        T(@"Recall Protocol RP-106-N", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docRP.jpg", 0.0025f).Snd(0);
        T(@"Document SCP-682", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc682.jpg", 0.003f).Snd(0);
        T(@"Document SCP-173", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc173.jpg", 0.003f).Snd(0);
        T(@"Document SCP-372", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc372.jpg", 0.003f).Snd(0);
        T(@"Document SCP-049", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc049.jpg", 0.003f).Snd(0);
        T(@"Document SCP-096", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc096.jpg", 0.003f).Snd(0);
        T(@"Document SCP-008", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc008.jpg", 0.003f).Snd(0);
        T(@"Document SCP-012", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc012.jpg", 0.003f).Snd(0);
        T(@"Document SCP-500", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc500.png", 0.003f).Snd(0);
        T(@"Document SCP-714", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc714.jpg", 0.003f).Snd(0);
        T(@"Document SCP-513", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc513.jpg", 0.003f).Snd(0);
        T(@"Document SCP-035", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc035.jpg", 0.003f).Snd(0);
        T(@"SCP-035 Addendum", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc035ad.jpg", 0.003f).Snd(0);
        T(@"Document SCP-939", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc939.jpg", 0.003f).Snd(0);
        T(@"Document SCP-966", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc966.jpg", 0.003f).Snd(0);
        T(@"Document SCP-970", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc970.jpg", 0.003f).Snd(0);
        T(@"Document SCP-1048", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc1048.jpg", 0.003f).Snd(0);
        T(@"Document SCP-1123", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc1123.jpg", 0.003f).Snd(0);
        T(@"Document SCP-1162", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc1162.jpg", 0.003f).Snd(0);
        T(@"Document SCP-1499", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc1499.png", 0.003f).Snd(0);
        T(@"Incident Report SCP-1048-A", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc1048a.jpg", 0.003f).Snd(0);
        T(@"Drawing", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc1048.jpg", 0.003f).Snd(0);
        T(@"Leaflet", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\leaflet.jpg", 0.003f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Dr. L's Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVnote.jpg", @"GFX\items\docL1.jpg", 0.0025f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Dr L's Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVnote.jpg", @"GFX\items\docL2.jpg", 0.0025f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Blood-stained Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVnote.jpg", @"GFX\items\docL3.jpg", 0.0025f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Dr. L's Burnt Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVbn.jpg", @"GFX\items\docL4.jpg", 0.0025f, @"GFX\items\BurntNoteTexture.jpg").Snd(0);
        T(@"Dr L's Burnt Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVbn.jpg", @"GFX\items\docL5.jpg", 0.0025f, @"GFX\items\BurntNoteTexture.jpg").Snd(0);
        T(@"Scorched Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVbn.jpg", @"GFX\items\docL6.jpg", 0.0025f, @"GFX\items\BurntNoteTexture.jpg").Snd(0);
        T(@"Journal Page", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docGonzales.jpg", 0.0025f).Snd(0);
        T(@"Log #1", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\f4.jpg", 0.004f, @"GFX\items\f4.jpg").Snd(0);
        T(@"Log #2", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\f5.jpg", 0.004f, @"GFX\items\f4.jpg").Snd(0);
        T(@"Log #3", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\f6.jpg", 0.004f, @"GFX\items\f4.jpg").Snd(0);
        T(@"Strange Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVnote.jpg", @"GFX\items\docStrange.jpg", 0.0025f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Nuclear Device Document", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docNDP.jpg", 0.003f).Snd(0);
        T(@"Class D Orientation Leaflet", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docORI.jpg", 0.003f).Snd(0);
        T(@"Note from Daniel", @"paper", @"GFX\items\note.x", @"GFX\items\INVnote2.jpg", @"GFX\items\docdan.jpg", 0.0025f).Snd(0);
        T(@"Burnt Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVbn.jpg", @"GFX\items\bn.it", 0.003f, @"GFX\items\BurntNoteTexture.jpg").Snd(0);
        T(@"Mysterious Note", @"paper", @"GFX\items\paper.x", @"GFX\items\INVnote.jpg", @"GFX\items\sn.it", 0.003f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Mobile Task Forces", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docMTF.jpg", 0.003f).Snd(0);
        T(@"Security Clearance Levels", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docSC.jpg", 0.003f).Snd(0);
        T(@"Object Classes", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docOBJC.jpg", 0.003f).Snd(0);
        T(@"Document", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docRAND3.jpg", 0.003f).Snd(0);
        T(@"Addendum: 5/14 Test Log", @"paper", @"GFX\items\paper.x", @"GFX\items\INVnote.jpg", @"GFX\items\docRAND2.jpg", 0.003f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Notification", @"paper", @"GFX\items\paper.x", @"GFX\items\INVnote.jpg", @"GFX\items\docRAND1.jpg", 0.003f, @"GFX\items\notetexture.jpg").Snd(0);
        T(@"Incident Report SCP-106-0204", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docIR106.jpg", 0.003f).Snd(0);
        T(@"Ballistic Vest", @"vest", @"GFX\items\vest.x", @"GFX\items\INVvest.jpg", @"", 0.02f, @"GFX\items\Vest.png").Snd(2);
        T(@"Heavy Ballistic Vest", @"finevest", @"GFX\items\vest.x", @"GFX\items\INVvest.jpg", @"", 0.022f, @"GFX\items\Vest.png").Snd(2);
        T(@"Bulky Ballistic Vest", @"veryfinevest", @"GFX\items\vest.x", @"GFX\items\INVvest.jpg", @"", 0.025f, @"GFX\items\Vest.png").Snd(2);
        T(@"Hazmat Suit", @"hazmatsuit", @"GFX\items\hazmat.b3d", @"GFX\items\INVhazmat.jpg", @"", 0.013f).Snd(2);
        T(@"Hazmat Suit", @"hazmatsuit2", @"GFX\items\hazmat.b3d", @"GFX\items\INVhazmat.jpg", @"", 0.013f).Snd(2);
        T(@"Heavy Hazmat Suit", @"hazmatsuit3", @"GFX\items\hazmat.b3d", @"GFX\items\INVhazmat.jpg", @"", 0.013f).Snd(2);
        T(@"cup", @"cup", @"GFX\items\cup.x", @"GFX\items\INVcup.jpg", @"", 0.04f).Snd(2);
        T(@"Empty Cup", @"emptycup", @"GFX\items\cup.x", @"GFX\items\INVcup.jpg", @"", 0.04f).Snd(2);
        T(@"SCP-500-01", @"scp500", @"GFX\items\pill.b3d", @"GFX\items\INVpill.jpg", @"", 0.0001f).Snd(2).Col(255, 0, 0);
        T(@"First Aid Kit", @"firstaid", @"GFX\items\firstaid.x", @"GFX\items\INVfirstaid.jpg", @"", 0.05f);
        T(@"Small First Aid Kit", @"finefirstaid", @"GFX\items\firstaid.x", @"GFX\items\INVfirstaid.jpg", @"", 0.03f);
        T(@"Blue First Aid Kit", @"firstaid2", @"GFX\items\firstaid.x", @"GFX\items\INVfirstaid2.jpg", @"", 0.03f, @"GFX\items\firstaidkit2.jpg");
        T(@"Strange Bottle", @"veryfinefirstaid", @"GFX\items\eyedrops.b3d", @"GFX\items\INVbottle.jpg", @"", 0.002f, @"GFX\items\bottle.jpg");
        T(@"Gas Mask", @"gasmask", @"GFX\items\gasmask.b3d", @"GFX\items\INVgasmask.jpg", @"", 0.02f).Snd(2);
        T(@"Gas Mask", @"supergasmask", @"GFX\items\gasmask.b3d", @"GFX\items\INVgasmask.jpg", @"", 0.021f).Snd(2);
        T(@"Heavy Gas Mask", @"gasmask3", @"GFX\items\gasmask.b3d", @"GFX\items\INVgasmask.jpg", @"", 0.021f).Snd(2);
        T(@"Origami", @"misc", @"GFX\items\origami.b3d", @"GFX\items\INVorigami.jpg", @"", 0.003f).Snd(0);
        T(@"Electronical components", @"misc", @"GFX\items\electronics.x", @"GFX\items\INVelectronics.jpg", @"", 0.0011f);
        T(@"Metal Panel", @"scp148", @"GFX\items\metalpanel.x", @"GFX\items\INVmetalpanel.jpg", @"", 8f/2048f).Snd(2);
        T(@"SCP-148 Ingot", @"scp148ingot", @"GFX\items\scp148.x", @"GFX\items\INVscp148.jpg", @"", 8f/2048f).Snd(2);
        T(@"S-NAV 300 Navigator", @"nav", @"GFX\items\navigator.x", @"GFX\items\INVnavigator.jpg", @"GFX\items\navigator.png", 0.0008f);
        T(@"S-NAV Navigator", @"nav", @"GFX\items\navigator.x", @"GFX\items\INVnavigator.jpg", @"GFX\items\navigator.png", 0.0008f);
        T(@"S-NAV Navigator Ultimate", @"nav", @"GFX\items\navigator.x", @"GFX\items\INVnavigator.jpg", @"GFX\items\navigator.png", 0.0008f);
        T(@"S-NAV 310 Navigator", @"nav", @"GFX\items\navigator.x", @"GFX\items\INVnavigator.jpg", @"GFX\items\navigator.png", 0.0008f);
        T(@"Radio Transceiver", @"radio", @"GFX\items\radio.x", @"GFX\items\INVradio.jpg", @"GFX\items\radioHUD.png", 1.0f);
        T(@"Radio Transceiver", @"fineradio", @"GFX\items\radio.x", @"GFX\items\INVradio.jpg", @"GFX\items\radioHUD.png", 1.0f);
        T(@"Radio Transceiver", @"veryfineradio", @"GFX\items\radio.x", @"GFX\items\INVradio.jpg", @"GFX\items\radioHUD.png", 1.0f);
        // the O5 Radio (user 2026-12-20): a normal radio that needs no batteries - 914 on fine/very fine, or Ariel from two
        // radios. It's a "fineradio" underneath (CB's battery-free radio), so it works everywhere a radio does.
        // its own look (user 2026-12-21: "black with red tints"): CB's pictures recoloured, in the game's assets
        T(@"O5 Radio", @"fineradio", @"GFX\items\radio.x", O5("INVo5radio.png"), O5("o5radioHUD.png"), 1.0f, O5("o5radio.png"));
        T(@"Radio Transceiver", @"18vradio", @"GFX\items\radio.x", @"GFX\items\INVradio.jpg", @"GFX\items\radioHUD.png", 1.02f);
        T(@"Cigarette", @"cigarette", @"GFX\items\420.x", @"GFX\items\INV420.jpg", @"", 0.0004f).Snd(2);
        T(@"Joint", @"420s", @"GFX\items\420.x", @"GFX\items\INV420.jpg", @"", 0.0004f).Snd(2);
        T(@"Smelly Joint", @"420s", @"GFX\items\420.x", @"GFX\items\INV420.jpg", @"", 0.0004f).Snd(2);
        T(@"Severed Hand", @"hand", @"GFX\items\severedhand.b3d", @"GFX\items\INVhand.jpg", @"", 0.04f).Snd(2);
        T(@"Black Severed Hand", @"hand2", @"GFX\items\severedhand.b3d", @"GFX\items\INVhand2.jpg", @"", 0.04f, @"GFX\items\shand2.png").Snd(2);
        T(@"9V Battery", @"bat", @"GFX\items\Battery\Battery.x", @"GFX\items\Battery\INVbattery9v.jpg", @"", 0.008f);
        T(@"18V Battery", @"18vbat", @"GFX\items\Battery\Battery.x", @"GFX\items\Battery\INVbattery18v.jpg", @"", 0.01f, @"GFX\items\Battery\Battery 18V.jpg");
        T(@"Strange Battery", @"killbat", @"GFX\items\Battery\Battery.x", @"GFX\items\Battery\INVbattery22900.jpg", @"", 0.01f, @"GFX\items\Battery\Strange Battery.jpg");
        T(@"Eyedrops", @"fineeyedrops", @"GFX\items\eyedrops.b3d", @"GFX\items\INVeyedrops.jpg", @"", 0.0012f, @"GFX\items\eyedrops.jpg");
        T(@"Eyedrops", @"supereyedrops", @"GFX\items\eyedrops.b3d", @"GFX\items\INVeyedrops.jpg", @"", 0.0012f, @"GFX\items\eyedrops.jpg");
        T(@"ReVision Eyedrops", @"eyedrops", @"GFX\items\eyedrops.b3d", @"GFX\items\INVeyedrops.jpg", @"", 0.0012f, @"GFX\items\eyedrops.jpg");
        T(@"RedVision Eyedrops", @"eyedrops", @"GFX\items\eyedrops.b3d", @"GFX\items\INVeyedropsred.jpg", @"", 0.0012f, @"GFX\items\eyedropsred.jpg");
        T(@"SCP-714", @"scp714", @"GFX\items\scp714.b3d", @"GFX\items\INV714.jpg", @"", 0.3f).Snd(3);
        T(@"SCP-1025", @"scp1025", @"GFX\items\scp1025.b3d", @"GFX\items\INV1025.jpg", @"", 0.1f).Snd(0);
        T(@"SCP-513", @"scp513", @"GFX\items\513.x", @"GFX\items\INV513.jpg", @"", 0.1f).Snd(2);
        T(@"Clipboard", @"clipboard", @"GFX\items\clipboard.b3d", @"GFX\items\INVclipboard.jpg", @"", 0.003f, @"", @"GFX\items\INVclipboard2.jpg", 1);
        T(@"SCP-1123", @"1123", @"GFX\items\HGIB_Skull1.b3d", @"GFX\items\inv1123.jpg", @"", 0.015f).Snd(2);
        T(@"Night Vision Goggles", @"supernv", @"GFX\items\NVG.b3d", @"GFX\items\INVsupernightvision.jpg", @"", 0.02f).Snd(2);
        T(@"Night Vision Goggles", @"nvgoggles", @"GFX\items\NVG.b3d", @"GFX\items\INVnightvision.jpg", @"", 0.02f).Snd(2);
        T(@"Night Vision Goggles", @"finenvgoggles", @"GFX\items\NVG.b3d", @"GFX\items\INVveryfinenightvision.jpg", @"", 0.02f).Snd(2);
        T(@"Syringe", @"syringe", @"GFX\items\Syringe\syringe.b3d", @"GFX\items\Syringe\inv.png", @"", 0.005f).Snd(2);
        T(@"Syringe", @"finesyringe", @"GFX\items\Syringe\syringe.b3d", @"GFX\items\Syringe\inv.png", @"", 0.005f).Snd(2);
        T(@"Syringe", @"veryfinesyringe", @"GFX\items\Syringe\syringe.b3d", @"GFX\items\Syringe\inv.png", @"", 0.005f).Snd(2);
        T(@"SCP-1499", @"scp1499", @"GFX\items\SCP-1499.b3d", @"GFX\items\INVscp1499.jpg", @"", 0.023f).Snd(2);
        T(@"SCP-1499", @"super1499", @"GFX\items\SCP-1499.b3d", @"GFX\items\INVscp1499.jpg", @"", 0.023f).Snd(2);
        T(@"Emily Ross' Badge", @"badge", @"GFX\items\badge.x", @"GFX\items\INVbadge.jpg", @"GFX\items\badge1.jpg", 0.0001f, @"GFX\items\badge1_tex.jpg");
        T(@"Lost Key", @"key", @"GFX\items\key.b3d", @"GFX\items\INV1162_1.jpg", @"", 0.001f, @"GFX\items\key2.png", @"", 0, 1+2+8).Snd(3);
        T(@"Disciplinary Hearing DH-S-4137-17092", @"oldpaper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\dh.s", 0.003f).Snd(0);
        T(@"Coin", @"coin", @"GFX\items\key.b3d", @"GFX\items\INVcoin.jpg", @"", 0.0005f, @"GFX\items\coin.png", @"", 0, 1+2+8).Snd(3);
        T(@"Movie Ticket", @"ticket", @"GFX\items\key.b3d", @"GFX\items\INVticket.jpg", @"GFX\items\ticket.png", 0.002f, @"GFX\items\tickettexture.png", @"", 0, 1+2+8).Snd(0);
        T(@"Old Badge", @"badge", @"GFX\items\badge.x", @"GFX\items\INVoldbadge.jpg", @"GFX\items\badge2.png", 0.0001f, @"GFX\items\badge2_tex.png", @"", 0, 1+2+8);
        T(@"Quarter", @"25ct", @"GFX\items\key.b3d", @"GFX\items\INVcoin.jpg", @"", 0.0005f, @"GFX\items\coin.png", @"", 0, 1+2+8).Snd(3);
        T(@"Wallet", @"wallet", @"GFX\items\wallet.b3d", @"GFX\items\INVwallet.jpg", @"", 0.0005f, @"", @"", 1).Snd(2);
        T(@"SCP-427", @"scp427", @"GFX\items\427.b3d", @"GFX\items\INVscp427.jpg", @"", 0.001f);
        T(@"Upgraded pill", @"scp500death", @"GFX\items\pill.b3d", @"GFX\items\INVpill.jpg", @"", 0.0001f).Snd(2).Col(255, 0, 0);
        T(@"Pill", @"pill", @"GFX\items\pill.b3d", @"GFX\items\INVpillwhite.jpg", @"", 0.0001f).Snd(2).Col(255, 255, 255);
        T(@"Sticky Note", @"paper", @"GFX\items\note.x", @"GFX\items\INVnote2.jpg", @"GFX\items\note682.jpg", 0.0025f).Snd(0);
        T(@"The Modular Site Project", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docMSP.jpg", 0.003f).Snd(0);
        T(@"Research Sector-02 Scheme", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\docmap.jpg", 0.003f).Snd(0);
        T(@"Document SCP-427", @"paper", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", @"GFX\items\doc427.jpg", 0.003f).Snd(0);
    }

    /// <summary>Adds a template after CB's table (SCP annex items); returns the existing one if already added.</summary>
    public static ItemTemplate Register(string name, string tempName, string obj, string inv, string img, float scale, string tex = "", int anim = 0)
    {
        var old = All.Find(t => t.Name == name && t.TempName == tempName);
        return old ?? T(name, tempName, obj, inv, img, scale, tex, "", anim);
    }

    static string O5(string file) => ScpcbD.Core.GamePaths.Res("res://assets/annex/items/" + file);

    static ItemTemplate T(string name, string tempName, string obj, string inv, string img, float scale,
                          string tex = "", string inv2 = "", int anim = 0, int texFlags = 9)
    {
        var t = new ItemTemplate
        {
            Index = All.Count, Name = name, TempName = tempName, ObjPath = obj, InvImgPath = inv, ImgPath = img,
            Scale = scale, TexPath = tex, InvImg2Path = inv2, Anim = anim != 0, TexFlags = texFlags,
        };
        All.Add(t);
        return t;
    }

    /// <summary>CreateItem's lookup: case-insensitive name + tempname; CB keeps the last match.</summary>
    public static ItemTemplate? Find(string name, string tempName)
    {
        ItemTemplate? hit = null;
        foreach (var t in All)
            if (string.Equals(t.Name, name, System.StringComparison.OrdinalIgnoreCase) &&
                string.Equals(t.TempName, tempName, System.StringComparison.OrdinalIgnoreCase)) hit = t;
        return hit;
    }
}