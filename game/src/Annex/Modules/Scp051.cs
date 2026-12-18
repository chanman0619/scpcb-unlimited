using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-051 "Japanese Obstetrical Model" (mari_who). Lore only: its effect needs a pregnancy, and D-9341 can't be touched by
/// it. An LCZ archive vault: steel archive shelving, the doll's sealed crate on a table under a lamp, and SCP-051-A (the
/// 12th-century prayer) in its climate-controlled document case behind a viewing window. The access log by the door (a
/// request must be filed in advance) and the Interview 051-1 tape. Opening the crate: the doll inside, its belly cap
/// lifted off, the foetus showing - and a moment's compulsion to take it out, which costs a little sanity.
/// </summary>
public sealed class Scp051 : AnnexModule
{
    public override string Number => "051";
    public override string Title => "Japanese Obstetrical Model";
    public override string ObjectClass => "Safe";
    public override float Width => 9f;
    public override float Depth => 9f;
    public override int EntranceKey => 2;   // the article names no clearance (access by advance request): Safe class default, Level 2

    const float H = 2.9f;
    static readonly Vector3 TableAt = new(1.2f, 0, 5.6f);
    Node3D _lid = null!, _belly = null!;
    bool _open, _urged;
    float _lidT;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.2f, 0, 3.4f), TableAt + new Vector3(0, 0.95f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.0f), new Color(1f, 0.95f, 0.85f), 0.7f, 6);
        Kit.Light(TableAt + new Vector3(0, H - 0.15f, 0), new Color(1f, 0.9f, 0.75f), 0.9f, 4);
        // the archive shelving down the left wall: steel shelves of boxed files
        var steel = AnnexMesh.Solid(new Color(0.48f, 0.5f, 0.52f), 0.5f, 0.5f);
        for (int k = 0; k < 3; k++)
        {
            var c = new Vector3(-hw + 0.35f, 0, 1.6f + k * 2.1f);
            for (int i = 0; i < 5; i++) Kit.Box(c + new Vector3(0, 0.15f + i * 0.45f, 0), new Vector3(0.5f, 0.03f, 1.9f), steel, 1f, true);
            foreach (float dz in new[] { -0.93f, 0.93f }) foreach (float dx in new[] { -0.23f, 0.23f })
                Kit.Box(c + new Vector3(dx, 1.05f, dz), new Vector3(0.035f, 2.1f, 0.035f), steel, 1f, false);
            for (int i = 0; i < 4; i++)
                Kit.Prop(i % 2 == 0 ? "GFX\\map\\Props\\boxfile_a.x" : "GFX\\map\\Props\\boxfile_b.x", c + new Vector3(0.02f, 0.165f + i * 0.45f, -0.5f + (i % 3) * 0.45f), 90, 1f, false);
        }
        // the table and the crate on it
        var wood = AnnexKit.Mat("wood.jpg");
        Kit.Box(TableAt + new Vector3(0, 0.74f, 0), new Vector3(1.3f, 0.05f, 0.8f), wood, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(TableAt + new Vector3(sx * 0.6f, 0.36f, sz * 0.35f), new Vector3(0.05f, 0.72f, 0.05f), steel, 1f, false);
        Kit.Collider(TableAt + new Vector3(0, 0.38f, 0), new Vector3(1.3f, 0.76f, 0.8f));
        var crate = Model("crate051", TableAt + new Vector3(0, 0.765f, 0), 0);
        _lid = (Node3D)crate.FindChild("Lid", true, false)!;
        var doll = Model("doll051", TableAt + new Vector3(0, 0.765f + 0.24f, 0), 90);   // on the straw, inside the crate
        // rope stays from the crate sides to the lid: they go taut and hold it up when it's open
        foreach (int s in new[] { -1, 1 })
        {
            var stay = new Node3D { Name = "Stay" };
            crate.AddChild(stay);
            AnnexMesh.Box(stay, new Vector3(0, 0, -0.5f), new Vector3(0.008f, 0.008f, 1f), AnnexMesh.Solid(new Color(0.62f, 0.52f, 0.34f), 0.95f));
            stay.Visible = false;
            _stays[s < 0 ? 0 : 1] = stay;
        }
        _belly = (Node3D)doll.FindChild("Belly", true, false)!;
        doll.Visible = false;
        _doll = doll;
        ClickBox(TableAt + new Vector3(0, 1.0f, 0), new Vector3(0.46f, 0.25f, 0.27f), 1.6f, OpenCrate, () => !_open);
        Click(TableAt + new Vector3(0, 1.2f, 0), 1.6f, LookIn, () => _open && _lidT >= 1);
        // SCP-051-A: the document case behind a viewing window in a short partition at the back
        float pz = Depth - 1.4f;
        Partition(new Vector3(-hw, 0, pz), new Vector3(hw, 0, pz), H, wall, new AnnexKit.Hole(hw + 2.1f - 0.7f, 1.4f, 0.9f, 1.8f, true));
        var caseAt = new Vector3(2.1f, 0, Depth - 0.6f);
        Kit.Box(caseAt + new Vector3(0, 0.5f, 0), new Vector3(1.0f, 1.0f, 0.6f), steel, 1f, true);
        Kit.Box(caseAt + new Vector3(0, 1.02f, 0), new Vector3(0.9f, 0.04f, 0.5f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f), 1f, false);
        Kit.Box(caseAt + new Vector3(0, 1.046f, 0), new Vector3(0.36f, 0.002f, 0.26f), AnnexMesh.Solid(new Color(0.85f, 0.8f, 0.62f), 0.95f), 1f, false);   // the rice paper
        Kit.Box(caseAt + new Vector3(0, 1.15f, 0), new Vector3(0.9f, 0.2f, 0.5f), AnnexKit.GlassMat, 1f, false);
        Kit.Readout(caseAt + new Vector3(-0.35f, 0.75f, -0.298f), 180, 0.25f, 0.08f, new Color(0.3f, 1f, 0.4f), 40).Text = "18.0C 45%RH";
        Click(caseAt + new Vector3(0, 1.2f, -1.4f), 2.2f, () => ShowPrayer());
        WallMount(Kit.Plate("SCP-051-A\nCLIMATE CONTROLLED\nDO NOT OPEN", new Vector3(0.9f, 1.95f, pz - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Steel), "051-A plate");
        // by the door: the access log and the request rule
        Doc("Document SCP-051", DocText, new Vector3(-1.2f, 0.79f, 1.2f));
        Doc("Interview 051-1 Transcript", Interview, new Vector3(-1.0f, 0.79f, 1.3f));
        Kit.Box(new Vector3(-1.1f, 0.74f, 1.25f), new Vector3(0.8f, 0.04f, 0.5f), wood, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(new Vector3(-1.1f + sx * 0.35f, 0.36f, 1.25f + sz * 0.2f), new Vector3(0.04f, 0.72f, 0.04f), steel, 1f, false);
        Kit.Collider(new Vector3(-1.1f, 0.37f, 1.25f), new Vector3(0.8f, 0.74f, 0.5f));
        WallMount(Kit.Plate("ACCESS BY PRIOR REQUEST ONLY\nPREGNANT OR NON-STERILE FEMALE\nPERSONNEL MAY NOT ENTER", new Vector3(-2.2f, 1.6f, WallT + 0.004f), 0, 0.7f, AnnexPlates.Style.Black), "051 rule");
    }

    Node3D _doll = null!;
    readonly Node3D[] _stays = new Node3D[2];
    float _bellyT = -1;

    void OpenCrate()
    {
        _open = true;
        Sound("SFX\\Door\\WoodenDoorOpen.ogg", TableAt + Vector3.Up, 6);
        Say("You prise up the lid. Straw, and under it a small figure of a woman, lying on her back.", 5);
    }

    void LookIn()
    {
        if (!_urged)
        {
            _urged = true;
            Player.Sanity -= 220;
            Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f);
            _bellyT = 0;
            Say("The belly lifts away. Inside, curled, a tiny painted child. You want very badly to take it out. Your hand is halfway there before you stop it.", 7);
        }
        else Say("The little figure lies in its open belly. You don't touch it.", 4);
    }

    void ShowPrayer() => A.Ui.ShowDocument("SCP-051-A", Prayer);

    public override void Tick(float ft)
    {
        if (_bellyT >= 0 && _bellyT < 1)
        {
            // the panel lifted off and leant against the side of the crate, inside face up
            _bellyT = Mathf.Min(1, _bellyT + ft / 70 / 1.2f);
            float e = _bellyT * _bellyT * (3 - 2 * _bellyT);
            var on = new Vector3(0, 0.118f, 0.05f); var off = new Vector3(0.165f, 0.07f, 0.05f);
            _belly.Position = on.Lerp(off, e) + Vector3.Up * Mathf.Sin(e * Mathf.Pi) * 0.08f;
            _belly.RotationDegrees = new Vector3(0, 0, -105 * e);
        }
        if (!_open || _lidT >= 1) return;
        _lidT = Mathf.Min(1, _lidT + 0.02f * ft);
        float a = _lidT * _lidT * (3 - 2 * _lidT) * 95;
        _lid.RotationDegrees = new Vector3(a, 0, 0);
        _doll.Visible = _lidT > 0.3f;
        // the stays: from inside each end of the crate to the lid's underside, taut at full open
        var hinge = _lid.Position;
        for (int k = 0; k < 2; k++)
        {
            float x = k == 0 ? -0.41f : 0.41f;
            var from = new Vector3(x, 0.38f, 0.1f);
            var to = hinge + new Basis(Vector3.Right, Mathf.DegToRad(a)) * new Vector3(x, 0, -0.15f);
            var dir = to - from;
            _stays[k].Visible = a > 25;
            if (dir.Length() < 0.01f) continue;
            _stays[k].Transform = new Transform3D(Basis.LookingAt(dir.Normalized(), Vector3.Right) * Basis.FromScale(new Vector3(1, 1, dir.Length())), from);
        }
    }

    public override string Describe() => $"crate {(_open ? "open" : "sealed")} urged {_urged}";

    public override void Test(string arg)
    {
        if (arg == "open") { OpenCrate(); _lidT = 0.99f; Tick(1); LookIn(); }
    }

    const string DocText = @"Item #: SCP-051

Object Class: Safe

Special Containment Procedures: SCP-051 is kept sealed in a containment crate. SCP-051-A is kept in a locked, climate-controlled document case with a viewing window, to prevent further degradation. Any personnel may view SCP-051 if a request is filed in advance and cleared by site administration. Pregnant or non-sterile female personnel are not to be granted access under any circumstances (personnel may be unaware of an early pregnancy).

Description: SCP-051 is an ivory obstetrical model of a reclining woman, approx. 25 cm long, its abdomen a removable cap over a carved foetus. Pregnant women in its vicinity almost always miscarry. Persons handling it report a strong compulsion to remove the foetus.

SCP-051-A is a 12th-century prayer written on rice paper, a petition against demons. It is now largely illegible.

Both were delivered anonymously to the ██████████ Museum in 1938 and recovered by Foundation archive agents some sixty years later.";

    const string Interview = @"INTERVIEW 051-1 (transcript; audio degraded)

Interviewed: ██████, former curator, ██████████ Museum
Interviewer: Archive Agent ███

AGENT: When did the miscarriages start?
CURATOR: The week it came. Two of the girls in the office. Then the cleaner's wife, who only came in to bring him his lunch.
AGENT: And the paper that came with it?
CURATOR: We hung it beside the case. Things were... quieter, while it was legible. It's been fading for years. I think that's why you're here.
AGENT: Did anyone open the model?
CURATOR: Everyone wanted to. That's the thing about it. Everyone wants to take the little one out.
AGENT: Did anyone?
CURATOR: [long pause] Put it in a box. Don't look at it. That's all I can tell you.

<END TRANSCRIPT>";

    const string Prayer = @"SCP-051-A (rice paper, 12th c.)

[Under the glass the brushwork has faded almost to nothing. A conservator's card in the case gives what could still be read in 1998:]

'...that no demon ... the child in the dark of the womb ...
... let it sleep until the appointed day ...
... no hand shall open ... what is sealed ...'

[The rest is illegible. The card notes the paper loses about one character a year.]";
}
