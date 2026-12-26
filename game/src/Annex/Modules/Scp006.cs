using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-006 "Fountain of Youth" (Unknown Author, rewritten by Epic Phail Spy, then Proxtown;
/// images CityToast, Yona Tientcheu). The spring is in Russia; on site there's a sample in an EZ
/// office marked O5 whose door opens only with a Level 5 card, Key Card Omni or SCP-005. Inside,
/// a dead businessman reaches for the vial. Drinking it cures anything in the game (one dose).
/// </summary>
public sealed class Scp006 : AnnexModule
{
    public override string Number => "006";
    public override string ObjectClass => "Safe";
    public override string Title => "Fountain of Youth";
    public override string Zone => "EZ";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 5; // lore: "access is limited to those with Overseer clearance"

    // the label photo shows the object itself, the vial on the desk (user: not the dead occupant)
    public override float? PhotoFov => 14;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.45f, 0, 6.0f), new Vector3(-0.4f, 0.93f, 6.75f));

    public static float CamYaw = 180, CamSpread = 35;

    public override void Build()
    {
        const float H = 3.4f;
        Shell(AnnexKit.Mat("wood.jpg", new Color(0.5f, 0.32f, 0.25f)), AnnexKit.Mat("officewall.jpg", new Color(0.85f, 0.82f, 0.75f)), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 5), new Color(1f, 0.9f, 0.75f), 1.0f, 9);
        // under extreme surveillance (the procedures): CB's cameras in the front corners, following you
        foreach (float x in new[] { -1f, 1f })
        {
            var cam = ScpcbD.World.SecurityCam.Create(Vector3.Zero, CamYaw - x * CamSpread, 20, 50);
            Root.AddChild(cam);
            cam.Position = new Vector3(x * (Width / 2 - 0.35f), H + CamFlush, WallT + 0.35f);
            cam.Player = Player;
            cam.Close = () => PlayerInside;
        }
        Kit.Plate("O5", new Vector3(0, 2.35f, 9.985f), 180, 0.5f, AnnexPlates.Style.Steel);
        // desk dressing: monitor, keyboard, a cold mug, files
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(0.6f, 0.875f, 7.2f), 180, 1f, false); // screen toward the desk's knee side (-z); CB monitor.x faces +z at yaw 0
        Kit.Prop("GFX\\map\\Props\\keyboard.x", new Vector3(0.6f, 0.875f, 6.8f), 180, 1f, false);
        Kit.Prop("GFX\\map\\Props\\mug.x", new Vector3(-0.05f, 0.875f, 7.05f), 0, 1f, false);
        Kit.Prop("GFX\\map\\Props\\boxfile_a.x", new Vector3(-0.7f, 0.875f, 7.2f), 90, 1f, false);
        Kit.Prop("GFX\\map\\Props\\boxfile_b.x", new Vector3(-0.36f, 0.875f, 7.2f), 90, 1f, false);
        // a heavy desk, a chair knocked over, the vial at the desk's edge
        Model("desk", new Vector3(0, 0, 7), 0, true, 1.12f);   // knee side toward the knocked-over chair (user 2026-12-11: desks faced the wrong way)
        var chair = Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(1.8f, 0.3f, 5.6f), 70, 1f, false);
        if (chair != null) chair.Rotation = new Vector3(Mathf.DegToRad(85), Mathf.DegToRad(70), 0);
        Item("Vial labelled SCP-006", "scp006", new Vector3(-0.4f, 0.9f, 6.75f)); // on the desk (it used to roll off the edge)
        if (!Annex.PhotoMode)
        {
            var body = Corpse(NpcHuman.Kind.ClassD, new Vector3(-1.6f, 0, 5.4f), 150, "Businessman");
            body.ChangeTexture(3); body.SetFrame(0); body.SetFrame(19);
        }
        Doc("Document SCP-006", DocText, new Vector3(-0.2f, 0.885f, 6.82f));
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(4.4f, 0, 8.5f), 90, 1f, true); // drawers to the room
    }

    const string DocText =
        "Item #: SCP-006\nObject Class: Safe\n\n" +
        "Special Containment Procedures: SCP-006 is a spring in ██████, Russia, held by the Foundation under a " +
        "nature reserve cover. A single sample (1 vial) is kept on site in an O5-restricted office.\n\n" +
        "Description: water from SCP-006 heals the drinker of any injury or illness and halts ageing for a time. " +
        "**One dose of the sample is sufficient to cure any condition known to medical staff on this site.**\n\n" +
        "Note: the office's previous occupant attempted to use the sample after a breach. He did not reach it.\n\n" +
        "— original article: Unknown Author, rewritten by Epic Phail Spy, then Proxtown; images: CityToast, Yona Tientcheu (CC BY-SA 3.0)";
}
