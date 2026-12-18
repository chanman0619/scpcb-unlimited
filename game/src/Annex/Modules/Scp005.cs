using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-005 "The Skeleton Key" (Unknown Author; image Brian Uhreen). EZ Safe-class storage office:
/// a display case behind a Level 4 door, the document and the lost-pass sign-out clipboard. The
/// key opens any keycard door like an Omni card; keypad locks count as disguised locks and open
/// half the time; it never opens lockdown/sealed doors; lockers and vending machines refuse it
/// deadpan. On SCP-004's door it opens safely into the -7 room. This module also has a test
/// keypad door, a sealed door and a vending machine to try it on.
/// </summary>
public sealed class Scp005 : AnnexModule
{
    public override int EntranceKey => 2; // no level in the article: Safe, Level 2; removing it needs Level 4
    public override string Number => "005";
    public override string ObjectClass => "Safe";
    public override string Title => "The Skeleton Key";
    public override string Zone => "EZ";
    public override float Width => 14f;
    public override float Depth => 14f;

    const float H = 3.6f;
    bool _taken;
    Node3D _keyModel = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-4, 0, 11.1f), new Vector3(-4, 1.05f, 12.5f));

    public override void Build()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg", new Color(0.85f, 0.85f, 0.8f));
        var wall = AnnexKit.Mat("officewall.jpg");
        var ceil = AnnexKit.Mat("ceiling.jpg");
        Shell(floor, wall, ceil, H);
        float hw = Width / 2;
        // vault (x -7..-1, z 8..14) behind an L3 door; test closets on the right
        Partition(new Vector3(-hw, 0, 8), new Vector3(-1, 0, 8), H, wall, new AnnexKit.Hole(3f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Partition(new Vector3(-1, 0, 8), new Vector3(-1, 0, 14), H, wall);
        Door(new Vector3(-4, 0, 8), 0, keycard: 4); // lore: removal needs a Level 4's approval
        Kit.Plate("SAFE-CLASS STORAGE\nLEVEL 4", new Vector3(-4, 2.92f, 7.866f), 180, 0.7f, AnnexPlates.Style.Black);
        // right side: a keypad closet and a sealed (lockdown) closet
        Partition(new Vector3(2, 0, 8), new Vector3(hw, 0, 8), H, wall,
            new AnnexKit.Hole(1.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Partition(new Vector3(2, 0, 8), new Vector3(2, 0, 14), H, wall);
        Door(new Vector3(3.5f, 0, 8), 0, code: "7291");
        Kit.Plate("STORE ROOM", new Vector3(3.5f, 2.92f, 7.866f), 180, 0.6f, AnnexPlates.Style.Black);
        Door(new Vector3(hw - 0.05f, 0, 1.6f), 90, locked: true, pocket: 0, mirrorButton: 0, noButton: 1); // set against the wall: nothing behind it, so no reader outside (AnnexSeat 2026-12-11)
        Kit.Plate("SEALED\nLOCKDOWN", new Vector3(hw - 0.03f, 2.85f, 1.6f), -90, 0.5f, AnnexPlates.Style.Danger);
        Kit.Light(new Vector3(0, H - 0.15f, 4), new Color(1f, 0.97f, 0.9f), 1.1f, 10);
        Kit.Light(new Vector3(-4, H - 0.15f, 11), new Color(1f, 0.97f, 0.9f), 0.9f, 7);
        Kit.Light(new Vector3(4.5f, H - 0.15f, 11), new Color(1f, 0.97f, 0.9f), 0.7f, 7);

        // the display case in the vault: velvet, glass, brass; the key on a stand
        Model("case005", new Vector3(-4, 0, 12.5f), 0, true);
        _keyModel = Model("key005", new Vector3(-4, 1.03f, 12.5f), 30, false, 2.2f);
        _keyModel.RotationDegrees = new Vector3(0, 30, 0);
        Kit.LabelPlate("005", new Vector3(-6.45f, 1.75f, 7.866f), 180, 0.75f);
        Click(new Vector3(-4, 1.2f, 12.1f), 1.8f, TakeKey, () => !_taken);
        Kit.Plate("SCP-005", new Vector3(-4, 0.78f, 12.145f), 180, 0.26f, AnnexPlates.Style.Steel);
        // office: desk with the document and the sign-out clipboard, a vending machine
        Model("desk", new Vector3(0, 0, 5), 180, true);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(0.5f, 0.78f, 4.85f), 0, 1f, false); // screen toward the chair
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(0, 0, 5.9f), 0, 1f, false); // faces the desk
        Doc("Document SCP-005", DocText, new Vector3(-0.5f, 0.85f, 5));
        Doc("Lost Pass Sign-Out Sheet", SignOut, new Vector3(0.15f, 0.85f, 4.85f));
        Item("Level 4 Key Card", "key4", new Vector3(-0.2f, 0.85f, 5.2f)); // annex test card
        Model("vending", new Vector3(-6.5f, 0, 3), -90, true);

        Click(new Vector3(-6.05f, 1.2f, 3), 1.8f, Vending);
        // a note with the store room code, for comparing the key against the keypad
        Doc("Sticky note", "Store room: 7291\n(don't tell Facilities)", new Vector3(4.5f, 0.05f, 6.5f));
        Item("Gas Mask", "gasmask", new Vector3(4.5f, 0.05f, 11.5f));
    }

    const string DocText =
        "Item #: SCP-005\nObject Class: Safe\n\n" +
        "Special Containment Procedures: SCP-005 is kept in a display case in a Safe-class storage room. Removing it from containment requires the approval of at least one Level 4 staff member. " +
        "Its use requires the approval of two Level 4 personnel and must be signed out.\n\n" +
        "Description: SCP-005 is an ornate key. It opens any lock it is held up to, mechanical or electronic, " +
        "including keycard readers. Keypad locks are less reliable: the key appears to find a hidden keyhole about " +
        "half of the time. **It has never opened a door sealed by a lockdown or by remote command.**\n\n" +
        "Testing on lockers, safes with no keyhole and vending machines has been discontinued.\n\n" +
        "— original article: Unknown Author; image: Brian Uhreen (CC BY-SA 3.0)";

    const string SignOut =
        "SCP-005 — SIGN-OUT SHEET\n\n" +
        "Dr. ██████  — returned\n" +
        "Agent Lament — returned\n" +
        "Dr. Glass   — returned, 'opened my car'\n" +
        "Researcher Vance — NOT RETURNED. Reported lost pass. See incident 005-03.\n" +
        "Dr. ██████  — 'it opened the vending machine' — STRUCK THROUGH: it did not.\n";

    void TakeKey()
    {
        _taken = true;
        _keyModel.Visible = false;
        var it = Item("SCP-005", "scp005", new Vector3(-4, 1.05f, 12.3f));
        Inv.PickItem(it);
        Say("You lift the case lid and take the key.", 4);
    }

    void Vending()
    {
        if (Inv.SelectedItem?.Data.TempName == "scp005")
        {
            Inv.SelectedItem = null;
            Say("You hold the key up to the vending machine. Nothing happens. The vending machine declines.", 6);
            return;
        }
        Say("The vending machine is empty.");
    }

    public override string Describe() => _taken ? "key taken" : "key in case";
}
