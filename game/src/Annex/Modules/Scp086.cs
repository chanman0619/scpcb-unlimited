using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-086 "The Administrator" (Agent Angus Smith and Voct). Safe, no level stated: Entrance Zone, Level 2 (the Safe
/// default). Office A-19 as it was in 1978: the eight components (rotary phone, pencil sharpener, stapler, microfiche
/// reader, water cooler, filing cabinet, calculator, slide rule) on and around the administrator's desk, the feeding
/// schedule on a cork board; outside it the secretarial post, its desk phone the only line SCP-086-1 is wired to.
/// User verdict 2026-12-17: LORE ONLY. The phone rings twice the first time you walk into the office (it wakes);
/// either phone (his, or the secretary's) puts you through to Dr. [REDACTED], who talks a while; feeding is shown,
/// not played. No favours, no items, no rewards.
/// </summary>
public sealed class Scp086 : AnnexModule
{
    public override string Number => "086";
    public override string Title => "The Administrator";
    public override string Zone => "EZ";
    public override string ObjectClass => "Safe";
    public override float Width => 6f;
    public override float Depth => 9f;
    public override int EntranceKey => 2;   // Safe, no level stated: the Level 2 default

    const float H = 2.9f, OfficeZ = 3.6f;
    static readonly Vector3 PhoneAt = new(0.35f, 0.78f, 7.55f), SecPhoneAt = new(-1.6f, 0.78f, 1.6f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _phone = null!, _secPhone = null!;
    bool _woke;
    int _line;
    /// <summary>Ticks the handset stays lifted after a line (it goes back on the cradle on its own).</summary>
    float _offHook;
    float _ringT = -1;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.3f, 0, 5.2f), PhoneAt + new Vector3(0, 0.1f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("wood.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        _woke = false; _line = 0;
        // ---- the secretarial post
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(1f, 0.95f, 0.85f), 0.85f, 6);
        Model("secdesk086", new Vector3(-1.6f, 0, 1.6f), 90, true);
        _secPhone = Model("phone086", SecPhoneAt, 90);
        Click(_secPhone, 1.6f, () => Answer(_secPhone));
        Model("chair086", new Vector3(-2.3f, 0, 1.6f), 270);
        Model("typewriter086", new Vector3(-1.5f, 0.78f, 2.05f), 90);
        Model("filing046", new Vector3(hw - 0.4f, 0, 2.6f), 90, true);   // drawers to the room
        Doc("Transcript 086-T-4471", Transcript, new Vector3(-1.6f, 0.79f, 1.15f));
        WallMount(Kit.Plate("OFFICE A-19\nADMINISTRATION", new Vector3(-0.6f, 1.75f, OfficeZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel), "086 sign");
        WallMount(Kit.Plate("ALL CALLS ARE RECORDED", new Vector3(-1.6f, 1.6f, 0.15f + WallT / 2), 0, 0.5f, AnnexPlates.Style.White), "086 recorded");
        if (!Annex.PhotoMode) DeadGuard();   // the post's one armed guard (procedures), dead at his post (user 2026-12-17)
        // ---- Office A-19
        Partition(new Vector3(-hw, 0, OfficeZ), new Vector3(hw, 0, OfficeZ), H, wall,
            new AnnexKit.Hole(1.2f + hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(1.2f, 0, OfficeZ), 0, 0, open: true);
        Kit.Light(new Vector3(0, H - 0.15f, 6.4f), new Color(1f, 0.93f, 0.8f), 0.7f, 6);
        // A-19 as it was in 1978: carpet, walnut panelling to dado height, the administrator's walnut desk and his chair
        var carpet = AnnexKit.Flat(new Color(0.42f, 0.27f, 0.13f));
        Kit.Box(new Vector3(0, 0.003f, (OfficeZ + Depth) / 2 + 0.05f), new Vector3(Width - 0.06f, 0.004f, Depth - OfficeZ - 0.2f), carpet, 2f, false);
        var panel = AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.36f, 0.22f));
        float zc = (OfficeZ + Depth) / 2 + WallT / 4, zl = Depth - OfficeZ - WallT / 2 - 0.04f;
        foreach (int sx in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(sx * (hw - 0.008f), 0.5f, zc), new Vector3(0.012f, 1.0f, zl), panel, 1f, false);
            Kit.Box(new Vector3(sx * (hw - 0.016f), 1.01f, zc), new Vector3(0.03f, 0.04f, zl), panel, 1f, false);   // the dado rail
        }
        Kit.Box(new Vector3(0, 0.5f, Depth - 0.008f), new Vector3(Width - 0.06f, 1.0f, 0.012f), panel, 1f, false);
        Kit.Box(new Vector3(0, 1.01f, Depth - 0.016f), new Vector3(Width - 0.06f, 0.04f, 0.03f), panel, 1f, false);
        Model("desk086", new Vector3(0, 0, 7.6f), 180, true);
        Model("chair086", new Vector3(0, 0, 8.35f), 0);   // behind the desk, facing it
        Model("lamp086", new Vector3(0.62f, 0.78f, 7.32f), 180);   // at the desk's far edge, shade toward his chair
        Model("clock086", new Vector3(-1.4f, 2.2f, OfficeZ + WallT / 2 + 0.002f), 0);
        _phone = Model("phone086", PhoneAt, 180);
        Click(_phone, 1.6f, () => Answer(_phone));
        Model("calc086", new Vector3(-0.35f, 0.78f, 7.6f), 350);   // display away from him, as he'd use it
        Model("rule086", new Vector3(-0.6f, 0.78f, 7.7f), 95);
        Model("stapler086", new Vector3(0.2f, 0.78f, 7.9f), 200);
        Model("sharpener086", new Vector3(-0.58f, 0.78f, 7.85f), 180);
        Model("secdesk086", new Vector3(-hw + 0.4f, 0, 6.0f), 270, true);   // the side table, its drawers to the room
        Model("fiche086", new Vector3(-hw + 0.45f, 0.78f, 6.0f), 270);   // screen to the room
        Model("cooler086", new Vector3(hw - 0.35f, 0, 8.55f), 45, true);   // tap out of the corner
        Model("filing046", new Vector3(hw - 0.4f, 0, 5.2f), 90, true);
        Model("bookcase", new Vector3(-hw + 0.17f, 0, 8.2f), 270, true);   // shelves to the room
        WallMount(Kit.Plate("FEEDING - SCP-086\n-2  PENCILS (4 x HB, 16 cm)   EVERY 6 DAYS\n-3  STAPLES (BLOCK OF 200)    EVERY 7 DAYS\n-4  MICROFILM (15 SHEETS)      EVERY 20 DAYS\n-5  DRAIN WHEN HALF FULL. INCINERATE.",
            new Vector3(hw - 0.004f, 1.55f, 7.0f), 270, 1.0f, AnnexPlates.Style.White), "086 schedule");
        WallMount(Kit.Plate("KEEP ALL COMPONENTS\nWITHIN 6 M", new Vector3(-1.2f, 2.0f, Depth - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution), "086 6m");
        Doc("Document SCP-086", DocText, new Vector3(0.1f, 0.79f, 7.95f));
    }

    /// <summary>The post guard, dead: sat against the west wall where he slid down it, legs out, one knee up, head
    /// dropped to his chest, his weapon still across him; blood pooled under him and smeared on the floor.</summary>
    void DeadGuard()
    {
        var g = AnnexFigure.Make("GFX\\npcs\\guard.b3d", 210);
        g.Name = "DeadGuard086";
        g.Position = new Vector3(-Width / 2 + 0.3f, 0, 2.95f);
        Root.AddChild(g);
        // turn him to face the room (+x): measure which way his feet point and correct
        var foot = g.BoneWorld("l_foot", "foot.l"); var toe = g.BoneWorld("l_toe", "toe.l");
        var f = Root.GlobalBasis.Inverse() * (toe - foot); f.Y = 0;
        if (f.LengthSquared() > 1e-6f) g.RotationDegrees = new Vector3(0, Mathf.RadToDeg(Mathf.Atan2(f.X, f.Z) - Mathf.Atan2(1, 0)), 0);
        var fwd = Root.GlobalBasis * Vector3.Right; var dn = Vector3.Down; var side = Root.GlobalBasis * Vector3.Back;
        // legs out along the floor, the right knee drawn up
        g.AimWorld(new[] { "l_thigh", "upper leg.l" }, new[] { "l_calf", "lower leg.l" }, fwd + dn * 0.05f - side * 0.15f);
        g.AimWorld(new[] { "l_calf", "lower leg.l" }, new[] { "l_foot", "foot.l" }, fwd + dn * 0.12f - side * 0.05f);
        g.AimWorld(new[] { "r_thigh", "upper leg.r" }, new[] { "r_calf", "lower leg.r" }, fwd * 0.75f + Vector3.Up * 0.45f + side * 0.12f);
        g.AimWorld(new[] { "r_calf", "lower leg.r" }, new[] { "r_foot", "foot.r" }, fwd * 0.35f + dn);
        // arms limp: the left hand on the floor by his hip, the right forearm over his lap
        g.AimWorld(new[] { "l_upperarm", "upper arm.l" }, new[] { "l_forearm", "lower arm.l" }, dn - side * 0.35f + fwd * 0.1f);
        g.AimWorld(new[] { "l_forearm", "lower arm.l" }, new[] { "l_hand", "hand.l" }, fwd * 0.6f + dn * 0.5f - side * 0.3f);
        g.AimWorld(new[] { "r_upperarm", "upper arm.r" }, new[] { "r_forearm", "lower arm.r" }, dn + fwd * 0.25f + side * 0.15f);
        g.AimWorld(new[] { "r_forearm", "lower arm.r" }, new[] { "r_hand", "hand.r" }, fwd * 0.7f - side * 0.5f + dn * 0.2f);
        g.Nod(48);
        // down onto the floor: his hips 0.12 m up, his back to the wall
        float hipY = g.BoneWorld("l_thigh", "upper leg.l").Y - Root.GlobalPosition.Y;
        g.Obj.Position += Vector3.Down * (hipY - 0.12f);
        // tipped a little to his left, against the wall corner of his post
        g.RotationDegrees += new Vector3(0, 0, -6);
        Decals.SpawnOnFloor(Root, 3, W(new Vector3(-Width / 2 + 0.55f, 0, 2.95f)), 0.32f, 0.9f);
        Decals.SpawnOnFloor(Root, 2, W(new Vector3(-Width / 2 + 0.95f, 0, 2.6f)), 0.18f, 0.75f);
        Click(new Vector3(-Width / 2 + 0.55f, 0.6f, 2.95f), 1.4f, () => Say("The post guard. He slid down the wall where he was standing; his weapon never left its sling. No wound you can see from here.", 5));
    }

    // ---- the handset: lifted to your ear and put back, not snapped (user 2026-12-17)
    Node3D? _hsPhone;
    float _hsT;           // 0 on the cradle .. 1 at your ear
    int _hsDir;           // +1 lifting, -1 putting back, 0 still
    static readonly Vector3 HsRest = new(0, 0.125f, 0.05f);

    void HandsetStep(float ft)
    {
        if (_hsPhone == null || _hsDir == 0 || !GodotObject.IsInstanceValid(_hsPhone)) return;
        if (_hsPhone.FindChild("Handset", true, false) is not Node3D hs) { _hsDir = 0; return; }
        _hsT = Mathf.Clamp(_hsT + _hsDir * ft / (70 * 0.5f), 0, 1);
        float e = _hsT * _hsT * (3 - 2 * _hsT);   // ease in and out
        var cam = Player.Camera;
        // at your ear: a little below and to the right of the eye, turned upright along your face
        var ear = cam.GlobalPosition + cam.GlobalBasis * new Vector3(0.12f, -0.08f, -0.12f);
        var restW = _hsPhone.GlobalTransform * HsRest;
        var lift = restW + Vector3.Up * 0.18f;   // straight up off the cradle first, then across to you
        var p = e < 0.35f ? restW.Lerp(lift, e / 0.35f) : lift.Lerp(ear, (e - 0.35f) / 0.65f);
        hs.GlobalPosition = p;
        var restB = _hsPhone.GlobalBasis.Orthonormalized();
        var earB = cam.GlobalBasis.Orthonormalized() * new Basis(Vector3.Forward, Mathf.DegToRad(80));
        hs.GlobalBasis = new Basis(restB.GetRotationQuaternion().Slerp(earB.GetRotationQuaternion(), Mathf.Clamp((e - 0.2f) / 0.8f, 0, 1)));
        hs.Visible = _hsT < 0.97f;   // at the ear it's out of sight
        if (_hsT >= 1 && _hsDir > 0) _hsDir = 0;
        if (_hsT <= 0 && _hsDir < 0)
        {
            _hsDir = 0; hs.Position = HsRest; hs.Rotation = Vector3.Zero; hs.Visible = true;
            Sound("SFX\\Interact\\PickItem2.ogg", L(_hsPhone.GlobalPosition), 4, 0.6f);   // the click of the cradle
            _hsPhone = null;
        }
    }

    void Answer(Node3D phone)
    {
        _ringT = -1;
        Sound(AnnexMesh.AssetPath("pickup086.wav"), L(phone.GlobalPosition), 5, 0.8f);
        if (_hsPhone != null && _hsPhone != phone && _hsPhone.FindChild("Handset", true, false) is Node3D old) { old.Position = HsRest; old.Rotation = Vector3.Zero; old.Visible = true; _hsT = 0; }
        _hsPhone = phone; _hsDir = 1;
        _offHook = 70 * 7;
        var (line, secs) = Lines[System.Math.Min(_line, Lines.Length - 1)];
        _line++;
        Say(line, secs);
        if (Log) GD.Print($"[086] line {_line} via {(phone == _phone ? "his phone" : "the secretary's")}");
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        // the first time someone walks into A-19 it wakes: two rings
        if (!_woke && PlayerInside && PlayerLocal.Z > OfficeZ + 0.4f)
        {
            _woke = true; _ringT = 0;
            Sound(AnnexMesh.AssetPath("ring086.wav"), PhoneAt, 12, 0.9f);
            Sound(AnnexMesh.AssetPath("ring086.wav"), SecPhoneAt, 10, 0.6f);
        }
        if (_ringT >= 0)
        {
            _ringT += ft;
            if (_ringT > 70 * 1.6f) _ringT = -1;
        }
        if (_offHook > 0)
        {
            _offHook -= ft;
            if (_offHook <= 0 && _hsPhone != null) _hsDir = -1;   // he's done: you put it back
        }
        HandsetStep(ft);
    }

    public override string Describe() => $"woke {_woke} line {_line}/{Lines.Length}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "office": Player.Teleport(W(new Vector3(-0.6f, 1.4f, 5.4f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "talk": for (int i = 0; i < Lines.Length + 1; i++) Answer(_phone); break;
            case "post": Player.Teleport(W(new Vector3(0.6f, 1.4f, 0.9f)), Mathf.DegToRad(RootYawDeg + 90)); break;
        }
        GD.Print($"[086] test {arg}: {Describe()}");
    }

    // what he says, one line per pick-up; the last one repeats
    static readonly (string, float)[] Lines =
    {
        ("A dry, old man's voice in the earpiece, very close: \"Administration. ...You're not Margaret. Who authorised you to use this line?\"", 7),
        ("\"Never mind. The alarms have been going for some time. Has anyone filed an incident report? Somebody has to file an incident report.\"", 7),
        ("\"I have been the administrator of this wing since 1951. I know every door on this level and the name of every man who has walked through them. Most of them are dead now. So am I, I'm told.\"", 9),
        ("\"They gave me a commendation, you know. Posthumous. I had them read it to me twice. It was rather well worded.\"", 7),
        ("\"My clearance was revoked. I asked for that myself. A dead man shouldn't hold Level 4. I asked them to send a report to the Council. I hope somebody did.\"", 8),
        ("\"Do they still bring the pencils on Thursdays? Four HB. I can tell when it's a cheaper brand. I don't complain. One doesn't, in my position.\"", 8),
        ("\"Leave the calculator where it is. And the slide rule. Please. I don't know why. I only know that when they take them away I can't... think straight. As if a room had gone missing.\"", 9),
        ("\"Some of the young doctors think I'm not him. That I'm something else, wearing his... manner. I've considered it. I don't know what the difference would be.\"", 9),
        ("\"Go on, then. Whatever's happening out there won't be helped by you standing in my office. Close the door on your way out. Administration.\"", 7),
        ("Only the hum of the line. Then, faintly, the scratch of a pencil on paper - though nothing on the desk is moving.", 5),
    };

    const string DocText = @"Item #: SCP-086

Object Class: Safe

Special Containment Procedures: SCP-086 is contained in Office A-19. The secretarial post outside A-19 is to be staffed by one (1) armed guard at all times. All components of SCP-086 are to remain within six (6) metres of one another.

SCP-086-1 is to remain on the office desk, connected only to the secretary's telephone. All communications are recorded, transcribed and archived.

Feeding: SCP-086-2 is to be given four (4) 16 cm HB pencils every six days; if it clogs, do not empty it - wait ten minutes and resume. SCP-086-3 is given a block of 200 staples every seven days. SCP-086-4 is given fifteen sheets of cellulose acetate microfilm every twenty days. SCP-086-5 is drained when more than half full; the waste is incinerated.

Description: SCP-086 is a collective organism of eight components in the form of office equipment dating to 1978: a rotary telephone (-1), a pencil sharpener (-2), a stapler (-3), a microfiche reader (-4), a water cooler (-5), a filing cabinet (-6), a scientific calculator (-7) and a slide rule (-8). Each is partly human tissue. No physical or electromagnetic link between the components has been found.

SCP-086 identifies itself as Dr. [REDACTED] (1907-1978), formerly administrator of this facility. Its responses match his psychological profile. Whether it believes this, or is something else imitating him, is not known.

SCP-086-1 hears and speaks through its earpiece. It rings twice on waking, and rings 'SOS' in Morse code when distressed. SCP-086-6 reads and files any document placed in it. SCP-086 shows confusion and discomfort when -7 or -8 are removed; their function is not understood.";

    const string Transcript = @"Transcript 086-T-4471 (excerpt)

[SCP-086-1 rings twice. The guard on duty answers on the secretary's line.]

SCP-086: Administration. Is Margaret in today?
Guard: No, sir.
SCP-086: Pity. She always put the cream in first. Tell me, has anyone filed the incident report for the east stairwell?
Guard: I'm not cleared for that, sir.
SCP-086: Neither am I. I asked them to revoke it. A dead man shouldn't hold clearance. (pause) It's very quiet in here today. Is it raining?
Guard: I don't know, sir. We're underground.
SCP-086: Yes. Yes, of course we are.

[Call ends. SCP-086-2 is heard turning for approximately four seconds. No pencil was present.]";
}
