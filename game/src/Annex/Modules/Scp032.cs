using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-032 "Brothers' Bride" (Dmatix). LCZ Automated Containment Unit 535/15: a sterile white cell
/// behind a sealed door, an intercom array in the observation room outside; she talks through the
/// speaker. Ask her, and she follows you "to be stored". The breach has her cell door on emergency
/// release, so it can be opened too.
/// Near her, non-human threats fail: 019-2s collapse, 027's vermin die off, 031's pods wither,
/// 020's spores stop spreading. Humans and human-made threats are untouched. The cost is your mind:
/// sanity drains near her (flickers of something wrong at the edge of sight), faster up close.
/// </summary>
public sealed class Scp032 : AnnexModule
{
    public override string Number => "032";
    public override string Title => "Brothers' Bride";
    public override string ObjectClass => "Keter";
    public override float Width => 8f;
    public override float Depth => 9f;
    public override int EntranceKey => 3; // automated containment unit, Keter: Level 3 (the ACU does the guarding)

    const float H = 3.2f;
    const float Wall = 3.6f; // observation room z 0..3.6, ACU cell beyond

    NpcHuman _her = null!;
    DoorNode _cell = null!;
    bool _following, _spoken;
    float _flickerT, _crumbT;
    readonly List<Vector3> _crumbs = new();   // where you've walked, for her to walk it after you
    static Scp032? _live;
    const float WardR = 8f;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.2f, 0, Wall + 0.6f), new Vector3(1.2f, 1.3f, 7.2f));

    /// <summary>Is a world point inside SCP-032's field (non-human anomalies fail there)?</summary>
    public static bool Wards(Vector3 world, float extra = 0)
    {
        if (_live == null || !GodotObject.IsInstanceValid(_live._her) || _live._her.IsDead) return false;
        return _live._her.GlobalPosition.DistanceTo(world) < WardR + extra;
    }

    public override void Build()
    {
        _live = this;
        float hw = Width / 2;
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), white, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, white,
            new AnnexKit.Hole(hw + 1.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw - 3.2f, 2.0f, 1.0f, 2.1f, true));
        // the cell door: no reader of its own (the ACU runs it); the breach put it on emergency release
        _cell = Door(new Vector3(1.6f, 0, Wall), 0, keycard: 3);
        Kit.Light(new Vector3(-1.5f, H - 0.15f, 1.8f), new Color(1f, 0.97f, 0.92f), 1.0f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 6.4f), new Color(0.95f, 0.98f, 1f), 1.3f, 8);
        Kit.Plate("AUTOMATED CONTAINMENT\nUNIT 535/15", new Vector3(-1.2f, 2.2f, Wall - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel);
        Kit.Plate("SPEAK WITH SCP-032 BY\nINTERCOM ONLY", new Vector3(-2.2f, 1.75f, WallT + 0.004f), 0, 0.6f, AnnexPlates.Style.Caution);

        // the intercom array: a console under the window, a speaker grille, the TALK button
        Model("console", new Vector3(-2.1f, 0, Wall - 0.7f), 0, true);
        _scr = ConsoleScreen(new Vector3(-2.1f, 0, Wall - 0.7f), 0, "UNIT 535/15", () => $"CELL DOOR  {(_cell?.Open == true ? "OPEN" : "SHUT")}\nSUBJECT    {(_following ? "OUT" : "IN CELL")}\nINTERCOM   READY");
        var grille = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.6f);
        Kit.Box(new Vector3(-0.6f, 1.6f, Wall - WallT / 2 - 0.03f), new Vector3(0.35f, 0.35f, 0.04f), grille, 1f, false);
        for (int i = 0; i < 6; i++) Kit.Box(new Vector3(-0.6f, 1.47f + i * 0.05f, Wall - WallT / 2 - 0.052f), new Vector3(0.3f, 0.015f, 0.005f), AnnexMesh.Solid(new Color(0.35f, 0.35f, 0.36f), 0.5f), 1f, false);
        var btn = AnnexMesh.Solid(new Color(0.8f, 0.15f, 0.1f), 0.4f);
        Kit.Cylinder(new Vector3(-1.6f, 1.12f, Wall - 0.55f), 0.04f, 0.03f, btn, false);
        Kit.Sign("TALK", new Vector3(-1.6f, 1.14f, Wall - 0.64f), 0, 0.0015f, new Color(0.9f, 0.9f, 0.9f), 48).RotationDegrees = new Vector3(-90, 180, 0); // lying flat, read from the operator side
        Click(new Vector3(-1.6f, 1.12f, Wall - 0.55f), 1.5f, Talk);
        Click(new Vector3(-0.6f, 1.6f, Wall - WallT / 2 - 0.03f), 1.5f, Talk);
        Doc("Document SCP-032", DocText, new Vector3(-2.6f, 1.12f, Wall - 0.8f));
        Doc("Interview Transcript 032-4", Interview, new Vector3(2.8f, 0.02f, 1.0f));
        Model("desk", new Vector3(2.9f, 0, 1.6f), -90, true);

        // her cell: bed, a chair, nothing sharp
        Model("bed", new Vector3(hw - 0.7f, 0, 7.4f), 0, true);
        // a moulded plastic chair: seat, back and four round legs (user report 2026-12-12: the seat alone looked like a floating box)
        var plastic = AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.83f), 0.6f);
        var chair = new Vector3(-hw + 0.6f, 0, 7.6f);
        Kit.Box(chair + new Vector3(0, 0.45f, 0), new Vector3(0.44f, 0.04f, 0.42f), plastic, 1f, true);
        Kit.Box(chair + new Vector3(-0.2f, 0.72f, 0), new Vector3(0.035f, 0.5f, 0.4f), plastic, 1f, false);
        foreach (var (lx, lz) in new[] { (-0.19f, -0.18f), (-0.19f, 0.18f), (0.19f, -0.18f), (0.19f, 0.18f) })
            Kit.Cylinder(chair + new Vector3(lx, 0.214f, lz), 0.016f, 0.428f, AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.4f, 0.7f), false);
        _her = Human(NpcHuman.Kind.Clerk, new Vector3(0.6f, 0, 6.6f), 0, "SCP-032");
        _her.Reskin("gown032.jpg");
        _her.State = 99; // the module animates her: the default idle overrode the walk cycle every tick (user report 2026-12-12)
        Automaton();
        Click(_her, 1.8f, Talk);
        Loop("SFX\\Ambient\\Zone1\\Ambient2.ogg", new Vector3(0, 2, 6), 8f, -16);
    }

    // ---------------------------------------------------------------- talking

    Screen _scr = null!;
    void Talk()
    {
        _scr.Did("LINE OPENED");
        if (_following) { FollowTalk(); return; }
        bool face = !_cell.Open && !PlayerInsideCell();
        Sound("SFX\\Interact\\Button.ogg", new Vector3(-1.6f, 1.12f, Wall - 0.55f), 4);
        string open = _spoken
            ? "SCP-032: \"You came back. Are you here to store me?\""
            : "The speaker crackles. A woman's voice, soft and very close, as if she were standing beside you. SCP-032: \"Hello. Are you one of the new ones? Have you seen my husband?\"";
        _spoken = true;
        A.Ui.ShowDialog("", open, new[] { "Who is your husband?", "What do you want?", "Come with me.", "Goodbye." }, i =>
        {
            switch (i)
            {
                case 0:
                    A.Ui.ShowDialog("", "SCP-032: \"There were many brothers, but only one of them was mine. He went into the dark to see if it was safe and he hasn't come back. You'll tell me if you see him? You'll know him. He'll be looking for me.\"", new[] { "Back" }, _ => Talk());
                    break;
                case 1:
                    A.Ui.ShowDialog("", "SCP-032: \"To be stored. That's what this place is for, isn't it? Things put somewhere safe. Nothing that crawls or grows will come near me - they never do. Take me with you and you'll be safe from them too.\"", new[] { "Back" }, _ => Talk());
                    break;
                case 2:
                    if (face) A.Ui.ShowDialog("", "SCP-032: \"Open the door, then. The red button stopped working when the alarms started. You only have to ask.\"", new[] { "Back" }, _ => Talk());
                    else StartFollowing();
                    break;
            }
        });
    }

    bool PlayerInsideCell() => PlayerInside && PlayerLocal.Z > Wall + 0.2f;

    void FollowTalk()
    {
        A.Ui.ShowDialog("", "SCP-032 looks at you, waiting. Up close her face is exactly symmetrical, and her eyes don't quite track together.",
            new[] { "Stay here.", "Keep following me.", "Have you seen your husband?" }, i =>
            {
                if (i == 0) { _following = false; Say("SCP-032: \"I'll wait. Don't be long. It's cold when no one's looking.\"", 5); }
                else if (i == 2) Say("SCP-032: \"Not yet. But he's close. I can feel it. Can't you?\"", 5);
            });
    }

    void StartFollowing()
    {
        _following = true;
        _crumbs.Clear();
        if (!_cell.Open) _cell.Open = true;
        Say("SCP-032: \"Thank you. I'll be right behind you.\" She smiles. It doesn't move the rest of her face.", 6);
        GD.Print("[032] following the player");
    }

    // she's an automaton (user 2026-12-12: "needs to look more like an automaton"): glazed porcelain skin with joint
    // seams (gown032.jpg), a brass winding key turning between her shoulder blades, clockwork ticking as she moves
    Node3D _key = null!;
    AudioStreamPlayer3D? _tick;
    void Automaton()
    {
        foreach (var mi in _her.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            if (mi.MaterialOverride is StandardMaterial3D sm) { sm.Roughness = 0.35f; sm.Metallic = 0.05f; sm.MetallicSpecular = 0.7f; }
        var brass = AnnexMesh.Solid(new Color(0.72f, 0.55f, 0.22f), 0.35f, 0.85f);
        _key = new Node3D { Position = new Vector3(0, 0.86f, 0.15f) };
        _her.AddChild(_key);
        AnnexMesh.Cyl(_key, new Vector3(0, 0, 0.05f), 0.012f, 0.1f, brass, new Vector3(90, 0, 0), 10);
        for (int s = -1; s <= 1; s += 2)
            AnnexMesh.Torus(_key, new Vector3(s * 0.06f, 0, 0.12f), 0.05f, 0.012f, brass, new Vector3(90, 0, 0)); // the bow faces back
        AnnexMesh.Ball(_key, new Vector3(0, 0, 0.11f), 0.016f, brass);
        _tick = Loop("SFX\\Interact\\Button.ogg", Vector3.Zero, 3f, -18);
        if (_tick != null) { _tick.GetParent()?.RemoveChild(_tick); _her.AddChild(_tick); _tick.Position = Vector3.Up * 0.6f; _tick.PitchScale = 2.2f; }
    }

    public override void Tick(float ft)
    {
        if (!GodotObject.IsInstanceValid(_her) || _her.IsDead) return;
        // the cell door: on emergency release, so walking up to it opens it (and she can be asked face to face)
        if (!_cell.Open && PlayerInside && DistTo(new Vector3(1.6f, 0, Wall)) < 1.3f) { _cell.Open = true; Say("The cell door grinds open on its emergency release.", 3); }
        float d = _her.GlobalPosition.DistanceTo(Player.GlobalPosition);
        if (_following) FollowTick(ft);
        else _her.Animate(210, 235, 0.06f);
        // the cost: sanity drains near her, faster up close; flickers at the edge of sight
        if (d < WardR)
        {
            float k = 1 - d / WardR;
            Player.RestoreSanity = false;
            Player.Sanity = Mathf.Max(-700, Player.Sanity - ft * (0.15f + k * 1.1f));
            if ((_flickerT -= ft) <= 0)
            {
                _flickerT = 70 * Rnd(8, 20) * (1.2f - k);
                if (Player.Sanity < -150) { Player.CameraShake = Mathf.Max(Player.CameraShake, 0.6f + k); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 40 + k * 60); }
                if (Player.Sanity < -400 && Rand(0, 2) == 0) Say(Flickers[Rand(0, Flickers.Length - 1)], 3);
            }
        }
    }

    static readonly string[] Flickers =
    {
        "For an instant there are two of her.",
        "Her shadow is facing the wrong way.",
        "You could swear she was closer a moment ago.",
        "Something in the corner of your eye stands up and is gone.",
    };

    void FollowTick(float ft)
    {
        var me = _her.GlobalPosition;
        var pp = Player.GlobalPosition;
        // drop a crumb every metre you walk; she walks them in order, so she follows round corners and through doors
        if ((_crumbT -= ft) <= 0)
        {
            _crumbT = 10;
            if (_crumbs.Count == 0 || _crumbs[^1].DistanceTo(pp) > 1.0f) _crumbs.Add(pp);
            if (_crumbs.Count > 80) _crumbs.RemoveAt(0);
        }
        // skip to the newest crumb she can see straight to
        var space = _her.GetWorld3D().DirectSpaceState;
        for (int i = _crumbs.Count - 1; i > 0; i--)
        {
            var q = ScpcbD.Core.Ray.Q(me + Vector3.Up * 0.5f, _crumbs[i] + Vector3.Up * 0.3f, 1 | DoorNode.DoorLayer);
            if (space.IntersectRay(q).Count == 0) { _crumbs.RemoveRange(0, i); break; }
        }
        float dp = me.DistanceTo(pp);
        Vector3? goal = dp > 2.2f && _crumbs.Count > 0 ? _crumbs[0] : null;
        if (goal is { } g && new Vector2(g.X - me.X, g.Z - me.Z).Length() < 0.5f) { _crumbs.RemoveAt(0); goal = _crumbs.Count > 0 ? _crumbs[0] : null; }
        if (goal is { } gg && dp > 2.2f)
        {
            _her.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_her.Yaw), Mathf.DegToRad(YawToward(me, gg)), 0.15f));
            float speed = dp > 6 ? 0.028f : 0.016f;
            _her.ExtraMove = speed;
            _key.Rotation = new Vector3(0, 0, _key.Rotation.Z + speed * ft * 2.5f);
            _her.Animate(speed > 0.02f ? 301 : 236, speed > 0.02f ? 319 : 260, speed * 18);
        }
        else
        {
            _her.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_her.Yaw), Mathf.DegToRad(YawToward(me, pp)), 0.1f));
            _her.Animate(210, 235, 0.06f);
        }
        // fallen far behind (a door shut between you): she's simply there again when you look back
        if (dp > 25 && !Sees(L(me + Vector3.Up), 40))
        {
            if (_crumbs.Count > 3) { var c = _crumbs[^3]; _her.GlobalPosition = c + Vector3.Up * 0.64f; _crumbs.RemoveRange(0, _crumbs.Count - 3); }
        }
    }

    public override string Describe() => $"follow {_following} cell {(_cell.Open ? "open" : "shut")} dist {(_her.GlobalPosition.DistanceTo(Player.GlobalPosition)):0.0} san {Player.Sanity:0}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "follow": StartFollowing(); break;
            case "stay": _following = false; break;
            case "bring": _her.GlobalPosition = Player.GlobalPosition + Player.Camera.GlobalBasis.Z.Slide(Vector3.Up).Normalized() * -2f + Vector3.Up * 0.64f; StartFollowing(); break;
        }
    }

    const string DocText = @"Item #: SCP-032

Object Class: Keter

Special Containment Procedures: SCP-032 is held in Automated Containment Unit 535/15. No personnel are to enter the unit. Communication is by intercom only, and is limited to personnel with Level 3 clearance and a psychological evaluation on file within the last 30 days. Exposure sessions are capped at 15 minutes.

Should SCP-032 leave containment, she is not to be restrained by force. Ask her to return. She will comply.

Description: SCP-032 appears to be a human female of indeterminate age. Its face is exactly bilaterally symmetrical. SCP-032 is unfailingly polite, and expresses a wish ""to be stored"".

Non-human anomalous organisms within approximately 8 m of SCP-032 cease functioning: insects and vermin die, fungal and parasitic growths go dormant, and several anomalous predators have been observed to collapse. Human beings are unaffected physically. Personnel report a growing sense of wrongness in its presence, progressing to visual and auditory hallucination; see Interview 032-4.

SCP-032 repeatedly asks after its ""husband"", described only as one of ""the brothers"". No such individual has been identified.";

    const string Interview = @"INTERVIEW TRANSCRIPT 032-4

Interviewer: Dr. Hale
(by intercom)

Hale: Good morning. How are you feeling?
SCP-032: Stored. Thank you. Is it morning?
Hale: It is. You asked to speak to someone.
SCP-032: I wanted to ask if you'd seen my husband.
Hale: Can you describe him?
SCP-032: He's one of the brothers. You'd know him. He's tall, and he's very patient. He went ahead into the dark to see if it was safe.
Hale: Safe for what?
SCP-032: For me. For all of us. [pause] Why are you shaking, doctor?
Hale: I'm not -
SCP-032: There's someone standing behind you. No, don't turn round. It's only a reflection.

[Dr. Hale terminated the interview. Dr. Hale has since requested reassignment.]";
}
