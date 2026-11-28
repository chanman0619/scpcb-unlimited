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
    public override string Title => "Fountain of Youth";
    public override string Zone => "EZ";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 5;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.6f, 0, 4.4f), new Vector3(-1.3f, 0.5f, 6.0f));

    public override void Build()
    {
        const float H = 3.4f;
        Shell(AnnexKit.Mat("wood.jpg", new Color(0.5f, 0.32f, 0.25f)), AnnexKit.Mat("officewall.jpg", new Color(0.85f, 0.82f, 0.75f)), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 5), new Color(1f, 0.9f, 0.75f), 1.0f, 9);
        Kit.Sign("O5", new Vector3(0, 2.4f, 9.88f), 180, 0.012f, new Color(0.85f, 0.75f, 0.4f));
        Kit.LabelPlate("006", new Vector3(-3.2f, 1.75f, 9.89f), 180, 0.8f);
        Kit.LabelPlate("006", new Vector3(1.5f, 1.75f, -0.11f), 180);
        Kit.Sign("OFFICE OF THE O5 COUNCIL — LEVEL 5 ONLY", new Vector3(0, 3.0f, -0.06f), 180, 0.0018f, new Color(0.9f, 0.8f, 0.5f));
        // desk dressing: monitor, keyboard, a cold mug, files
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(0.9f, 0.84f, 7.2f), 180, 1f, false);
        Kit.Prop("GFX\\map\\Props\\keyboard.x", new Vector3(0.9f, 0.84f, 6.8f), 180, 1f, false);
        Kit.Prop("GFX\\map\\Props\\mug.x", new Vector3(-0.3f, 0.84f, 7.3f), 0, 1f, false);
        Kit.Prop("GFX\\map\\Props\\boxfile_a.x", new Vector3(-0.7f, 0.84f, 7.4f), 90, 1f, false);
        Kit.Prop("GFX\\map\\Props\\boxfile_b.x", new Vector3(-0.5f, 0.84f, 7.4f), 90, 1f, false);
        // a heavy desk, a chair knocked over, the vial at the desk's edge
        Kit.Box(new Vector3(0, 0.42f, 7), new Vector3(3f, 0.84f, 1.3f), AnnexKit.Mat("wood.jpg", new Color(0.45f, 0.3f, 0.22f)));
        var chair = Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(1.8f, 0.3f, 5.6f), 70, 1f, false);
        if (chair != null) chair.Rotation = new Vector3(Mathf.DegToRad(85), Mathf.DegToRad(70), 0);
        Item("Vial labelled SCP-006", "scp006", new Vector3(-1.2f, 0.88f, 6.5f));
        var body = Corpse(NpcHuman.Kind.ClassD, new Vector3(-1.6f, 0, 5.4f), 150, "Businessman");
        body.ChangeTexture(3); body.SetFrame(0); body.SetFrame(19);
        Doc("Document SCP-006", DocText, new Vector3(0.6f, 0.86f, 7.1f));
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(4.4f, 0, 8.5f), -90, 1f, true);
    }

    const string DocText =
        "Item #: SCP-006\nObject Class: Safe\n\n" +
        "Special Containment Procedures: SCP-006 is a spring in ██████, Russia, held by the Foundation under a " +
        "nature reserve cover. A single sample (1 vial) is kept on site in an O5-restricted office.\n\n" +
        "Description: water from SCP-006 heals the drinker of any injury or illness and halts ageing for a time. " +
        "One dose of the sample is sufficient to cure any condition known to medical staff on this site.\n\n" +
        "Note: the office's previous occupant attempted to use the sample after a breach. He did not reach it.\n\n" +
        "— original article: Unknown Author, rewritten by Epic Phail Spy, then Proxtown; images: CityToast, Yona Tientcheu (CC BY-SA 3.0)";
}
