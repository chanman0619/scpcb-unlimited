using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-034 "Obsidian Ritual Knife" (SpoonOfEvil). An HCZ Level 4 secure room: the knife sheathed in
/// a locked display case under a camera. It is an item and a melee weapon. Sneak up on a living
/// person (crouched, from behind) and cut them for a sample - face to face they cry out and may fight
/// back. Then press the blade to yourself: a painful flash, and you look like them. Guards treat a
/// guard or a scientist as one of their own (no orders, no shooting for what you carry). It lasts a
/// few minutes per cut and ends early if the donor dies. You inherit their condition (SCP-016's
/// disease); a sample from an anomalous humanoid is fatal; every cut bleeds you a little; corpses
/// give nothing.
/// </summary>
public sealed class Scp034 : AnnexModule
{
    public override string Number => "034";
    public override string Title => "Obsidian Ritual Knife";
    public override string ObjectClass => "Euclid";
    public override string Zone => "HCZ";
    public override float Width => 7f;
    public override float Depth => 8f;
    public override int EntranceKey => 4; // the article: Level 4 researchers only

    const float H = 3.2f;
    const float DisguiseTicks = 70 * 180;  // a few minutes per cut (tunable)
    static readonly Vector3 CaseAt = new(0, 0, 5.6f);

    sealed class Sample { public NpcHuman Donor = null!; public string Name = ""; public HumanRole Role; public bool Anomalous, Sick; }
    Sample? _sample;          // on the blade, waiting
    Sample? _worn;            // the face you have on
    float _wornT;
    bool _caseOpen;
    Node3D _lid = null!;
    StandardMaterial3D _led = null!;
    NpcHuman? _sci, _dee;

    public override float? PhotoFov => 55;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.4f, 0, 2.6f), CaseAt + new Vector3(0, 1.0f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.6f), new Color(1f, 0.96f, 0.9f), 1.6f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 6.2f), new Color(1f, 0.96f, 0.9f), 0.9f, 7);
        // a downlight on the case
        var spot = new SpotLight3D { Position = CaseAt + new Vector3(0, H - 0.2f, 0), RotationDegrees = new Vector3(-90, 0, 0), LightEnergy = 2.0f, SpotRange = 4, SpotAngle = 22, LightColor = new Color(1f, 0.95f, 0.85f), ShadowEnabled = true };
        Root.AddChild(spot);
        Kit.Plate("SCP-034\nLEVEL 4 PERSONNEL ONLY\nCASE IS ALARMED", new Vector3(-1.4f, 1.75f, WallT + 0.004f), 0, 0.65f, AnnexPlates.Style.Danger);

        // the case on its plinth, the lid hinged at the back
        Model("case034", CaseAt, 0, true);
        _lid = new Node3D { Position = CaseAt + new Vector3(0, 1.08f, 0.225f) };
        Root.AddChild(_lid);
        // the whole glass hood, hinged at the back edge (user 2026-12-12: a pane was left behind when it opened)
        AnnexMesh.Box(_lid, new Vector3(0, -0.055f, -0.225f), new Vector3(0.6f, 0.13f, 0.45f), AnnexMesh.Glass);
        // the knife lies on the velvet (a prop until the case is open)
        var prop = new Node3D { Position = CaseAt + new Vector3(0, 0.95f, 0), RotationDegrees = new Vector3(0, 70, 0) };
        Root.AddChild(prop);
        AnnexModels6.Make("knife034", prop);
        prop.Name = "KnifeProp";
        ClickBox(CaseAt + new Vector3(0, 1.0f, 0), new Vector3(0.3f, 0.12f, 0.23f), 1.4f, OpenCase, () => !_caseOpen);

        // the camera over it, in the corner
        var cam = new Node3D { Position = new Vector3(hw - 0.3f, H - 0.3f, Depth - 0.3f), RotationDegrees = new Vector3(-30, 225, 0) };
        Root.AddChild(cam);
        var dark = AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.83f), 0.5f);
        AnnexMesh.Box(cam, new Vector3(0, 0, -0.08f), new Vector3(0.12f, 0.1f, 0.26f), dark);
        AnnexMesh.Cyl(cam, new Vector3(0, 0, -0.22f), 0.035f, 0.03f, AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.2f), new Vector3(90, 0, 0), 12);
        _led = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.1f, 0.05f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AnnexMesh.Ball(cam, new Vector3(0.04f, 0.055f, -0.18f), 0.008f, _led);
        AnnexMesh.Box(Root, new Vector3(hw - 0.15f, H - 0.12f, Depth - 0.15f), new Vector3(0.06f, 0.2f, 0.06f), dark);

        // the researcher on shift, back to the door, writing (a target to try the knife on), and a Class-D mopping
        Model("desk", new Vector3(-hw + 0.9f, 0, 4.4f), 90, true);
        _sci = Human(NpcHuman.Kind.Clerk, new Vector3(-hw + 1.75f, 0, 4.4f), -90, "Dr. Navarro");
        _dee = Human(NpcHuman.Kind.ClassD, new Vector3(2.2f, 0, 2.4f), 200, "D-6620");
        // they move about the room (user 2026-12-12); the module walks them, so their own idle mustn't override it
        _sci.State = 99; _dee.State = 99;
        _walkers.Add(new Walker { H = _sci, Spots = new[] { new Vector3(-hw + 1.75f, 0, 4.4f), new Vector3(-hw + 1.6f, 0, 6.6f), new Vector3(0.6f, 0, 6.8f), new Vector3(-1.0f, 0, 2.2f) }, Home = 0 });
        _walkers.Add(new Walker { H = _dee, Spots = new[] { new Vector3(2.2f, 0, 2.4f), new Vector3(2.6f, 0, 6.6f), new Vector3(1.2f, 0, 1.4f), new Vector3(-1.2f, 0, 3.4f), new Vector3(2.8f, 0, 4.2f) } });
        Doc("Document SCP-034", DocText, new Vector3(-hw + 0.7f, 0.79f, 4.1f));
        Doc("Experiment Log 034", LogText, new Vector3(-hw + 0.8f, 0.79f, 4.8f));
    }

    void OpenCase()
    {
        _caseOpen = true;
        Sound("SFX\\Interact\\KeycardUse1.ogg", CaseAt + Vector3.Up, 5);
        var t = Root.CreateTween();
        t.TweenProperty(_lid, "rotation_degrees", new Vector3(100, 0, 0), 0.9f);
        Root.GetNode("KnifeProp").QueueFree();
        var k = Item("SCP-034", "scp034", CaseAt + new Vector3(0, 0.96f, 0));
        Say("The case's lock releases with a thunk. Under the light the blade is so black it looks like a hole in the velvet.", 6);
        _led.AlbedoColor = new Color(1f, 0.8f, 0.1f);
    }

    // ---------------------------------------------------------------- cutting

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "scp034") return false;
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        var h = NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && n.Visible && n.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.6f)
            .OrderByDescending(n => (n.GlobalPosition + Vector3.Up * 0.5f - cam.GlobalPosition).Normalized().Dot(fwd)).FirstOrDefault();
        if (h == null || (h.GlobalPosition + Vector3.Up * 0.5f - cam.GlobalPosition).Normalized().Dot(fwd) < 0.75f)
        {
            AnnexHeldView.Swing();
            Say("You slash at nothing. The blade whispers.", 2);
            return true;
        }
        AnnexHeldView.Swing();
        Cut(h);
        return true;
    }

    void Cut(NpcHuman h)
    {
        if (h.IsDead) { Say("You draw the blade across the cold skin. Nothing. The knife wants the living.", 4); return; }
        if (ScpcbD.World.ScpAttack.Immune(h)) { ScpcbD.World.ScpAttack.Attempt(ScpcbD.World.ScpAttack.NumberOf(h) ?? ""); Say("The blade skids off as if it struck stone. It won't cut this one.", 4); return; }
        // from behind and crouched: they barely feel it; face to face, they scream
        float yaw = Mathf.DegToRad(h.Yaw);
        var hf = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
        var toMe = (Player.GlobalPosition - h.GlobalPosition).Slide(Vector3.Up).Normalized();
        bool behind = hf.Dot(toMe) < -0.3f;
        bool sneak = Player.Crouch && behind;
        h.Hurt(sneak ? 4 : 10);
        Sound("SFX\\SCP\\294\\burn.ogg", L(h.GlobalPosition + Vector3.Up), 4, 0.3f);
        var role = h.Role != HumanRole.None ? h.Role : h.Type switch { NpcHuman.Kind.Guard => HumanRole.Guard, NpcHuman.Kind.Clerk => HumanRole.Scientist, _ => HumanRole.ClassD };
        _sample = new Sample
        {
            Donor = h, Name = h.DisplayName, Role = role,
            Anomalous = h.Name.ToString().StartsWith("SCP-") || h.Undying,
            Sick = Scp016.Infected(h),
        };
        if (!sneak || Rand(0, 3) == 0)
        {
            NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec();
            SayNear(h, $"{h.DisplayName}: \"{(sneak ? "What - ow! What did you just do?" : "AAH! What the hell are you doing?!")}\"", 4);
            if (h.Autonomous && h.Role != HumanRole.Scientist && Rand(0, 1) == 0) h.AttackPlayer();
            else if (!h.Autonomous) h.Animate(1, 19, 0.3f, false);
        }
        else Say($"You nick {h.DisplayName}'s arm from behind. A bead of blood runs into the obsidian, and is gone. They don't notice.", 5);
        GD.Print($"[034] sample from {h.DisplayName} ({role}{(_sample.Anomalous ? ", anomalous" : "")}{(_sample.Sick ? ", sick" : "")}){(sneak ? " unseen" : "")}");
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "scp034") return false;
        if (_sample == null) { Say("The blade is clean. It needs a sample: cut someone first (crouch behind them).", 5); return true; }
        var s = _sample;
        _sample = null;
        Player.Injuries += 0.15f;
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 200);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 2);
        if (s.Anomalous)
        {
            GD.Print("[034] anomalous sample: fatal");
            Player.KillAs(DeathKind.Bleed, null, $"Subject D-9341 was found dead holding SCP-034, his features partially reshaped to resemble {s.Name}. Autopsy found the change had not stopped at the skin.");
            return true;
        }
        if (s.Sick) Scp016.InfectPlayer();
        _worn = s;
        _wornT = DisguiseTicks;
        NpcHuman.PlayerDisguise = s.Role;
        NpcHuman.PlayerHostile = 0;
        string look = s.Role switch { HumanRole.Guard => "a guard", HumanRole.Scientist => "one of the researchers", _ => "another Class-D" };
        Say($"You press the flat of the blade to your arm. White pain - and the hands in front of you are {s.Name}'s. You look like {look}.", 7);
        GD.Print($"[034] disguised as {s.Name} ({s.Role})");
        return true;
    }

    sealed class Walker { public NpcHuman H = null!; public Vector3[] Spots = null!; public int Home = -1, At; public float Wait = 70 * 3; public bool Going; }
    readonly List<Walker> _walkers = new();

    /// <summary>Pottering about: stand a while at a spot (the scientist mostly at her desk), then walk to another.</summary>
    void WalkTick(float ft)
    {
        if (Annex.PhotoMode) return;   // the label photo: everyone stays at their first spot, clear of the case
        foreach (var w in _walkers)
        {
            var h = w.H;
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) continue;
            if (!w.Going)
            {
                h.Animate(210, 235, 0.08f);
                if ((w.Wait -= ft) > 0) continue;
                int next = w.Home >= 0 && w.At != w.Home && Rng.NextDouble() < 0.6 ? w.Home : Rand(0, w.Spots.Length - 1);
                if (next == w.At) next = (next + 1) % w.Spots.Length;
                w.At = next; w.Going = true;
            }
            var goal = W(Detour(L(h.GlobalPosition), w.Spots[w.At]));
            var me = h.GlobalPosition;
            var d = new Vector2(goal.X - me.X, goal.Z - me.Z);
            if (d.Length() < 0.35f && goal.IsEqualApprox(W(w.Spots[w.At])))
            {
                w.Going = false;
                w.Wait = 70 * (w.At == w.Home ? Rnd(12, 25) : Rnd(4, 9));
                if (w.At == w.Home) h.Yaw = RootYawDeg - 90;   // back at the desk, facing it
                continue;
            }
            h.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(h.Yaw), Mathf.DegToRad(YawToward(me, goal)), 0.12f));
            h.ExtraMove = 0.014f;
            h.Animate(236, 260, 0.014f * 18);
        }
    }

    /// <summary>Where to head next on the way from <paramref name="from"/> to <paramref name="to"/> (room-local) without walking
    /// into the case's plinth (user 2026-12-12: they got stuck on it): round its nearer side if the straight line clips it.</summary>
    static Vector3 Detour(Vector3 from, Vector3 to)
    {
        const float Clear = 0.85f;
        var a = new Vector2(from.X, from.Z); var b = new Vector2(to.X, to.Z); var c = new Vector2(CaseAt.X, CaseAt.Z);
        var ab = b - a; float len2 = ab.LengthSquared();
        if (len2 < 0.01f) return to;
        float t = Mathf.Clamp((c - a).Dot(ab) / len2, 0, 1);
        if (t <= 0 || t >= 1 || (a + ab * t).DistanceTo(c) >= Clear) return to;
        var side = new Vector2(-ab.Y, ab.X).Normalized();
        if ((a - c).Dot(side) < 0 && (a + ab * t - c).Dot(side) < 0) side = -side;
        if ((a + ab * t - c).Dot(side) < 0) side = -side;
        var p = c + side * (Clear + 0.2f);
        return new Vector3(p.X, to.Y, p.Y);
    }

    public override void Tick(float ft)
    {
        WalkTick(ft);
        if (_worn == null) return;
        _wornT -= ft;
        bool donorGone = !GodotObject.IsInstanceValid(_worn.Donor) || _worn.Donor.IsDead;
        if (_wornT <= 0 || donorGone || Player.KillTimer < 0)
        {
            Say(donorGone && _wornT > 0 ? $"Your face itches, then burns. {_worn.Name} is dead, and their face is sliding off yours." : "The borrowed face fades. Your hands are your own again.", 5);
            GD.Print("[034] disguise ends" + (donorGone ? " (donor dead)" : ""));
            _worn = null;
            NpcHuman.PlayerDisguise = null;
        }
        else if ((int)_wornT == 70 * 20) Say("The skin on your face is starting to prickle.", 3);
    }

    public override string Describe() => $"case {(_caseOpen ? "open" : "shut")} sample {_sample?.Name ?? "-"} worn {(_worn != null ? $"{_worn.Name} {_wornT / 70:0}s" : "-")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "open": if (!_caseOpen) OpenCase(); break;
            case "hold":
                // the knife in hand, looking ahead (viewmodel check)
                if (!_caseOpen) OpenCase();
                if (Facility.Items.FirstOrDefault(i => i.Data.TempName == "scp034" && !i.Data.Picked) is { } kn) { Inv.PickItem(kn); Inv.SelectedItem = kn; }
                Player.PitchDeg = 10;
                break;
            case "rig": case "rigtop": case "rigfront":
                // the hand and knife frozen in front of where the eye was, then looked at from the side / above / the front
                if (!_caseOpen) OpenCase();
                if (Facility.Items.FirstOrDefault(i => i.Data.TempName == "scp034" && !i.Data.Picked) is { } kr) { Inv.PickItem(kr); Inv.SelectedItem = kr; }
                Player.PitchDeg = 0;
                {
                    string view = arg;
                    Root.GetTree().CreateTimer(1.0).Timeout += () =>
                    {
                        var cam = Player.Camera.GlobalTransform;
                        AnnexHeldView.Detach();
                        var focus = cam * new Vector3(0.2f, -0.2f, -0.42f);
                        var eyeOff = view == "rig" ? cam.Basis * new Vector3(0.42f, 0.04f, 0) : view == "rigtop" ? Vector3.Up * 0.45f + cam.Basis * new Vector3(0, 0, 0.04f) : cam.Basis * new Vector3(-0.08f, 0.04f, -0.45f);
                        var eye = focus + eyeOff;
                        var feet = eye - Vector3.Up * (Player.Camera.GlobalPosition.Y - Player.GlobalPosition.Y);
                        var d = focus - eye;
                        Player.Teleport(feet, Mathf.Atan2(-d.X, -d.Z));
                        Player.SetPitch(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()));
                    };
                }
                break;
            case "caseshot":
                // look at the open case from the side
                if (!_caseOpen) OpenCase();
                { var eye = W(CaseAt + new Vector3(1.3f, 0, -0.6f)); var d = W(CaseAt) - eye; Player.Teleport(eye, Mathf.Atan2(-d.X, -d.Z)); Player.PitchDeg = 22; }
                break;
            case "cut": if (_sci != null) Cut(_sci); break;
            case "npc":   // a Class-D with the blade next to a scientist: takes their face
                {
                    var at = Player.GlobalPosition + new Vector3(6, 0.2f, 0);
                    var d = Population.SpawnTest(HumanRole.ClassD, at, "D-034T", false); Population.SpawnTest(HumanRole.Scientist, at + new Vector3(0.9f, 0, 0), "S-034T", false);
                    if (d != null) d.Carried = "scp034";
                }
                break;
            case "wear":
                if (_sci != null && _sample == null) Cut(_sci);
                if (Inv.Slots.FirstOrDefault(i => i?.Data.TempName == "scp034") is { } k) UseItem(k);
                else { var kk = Item("SCP-034", "scp034", PlayerLocal + Vector3.Up); UseItem(kk); }
                break;
        }
    }

    const string DocText = @"Item #: SCP-034

Object Class: Euclid

Special Containment Procedures: SCP-034 is to be kept sheathed in a locked display case in Secure Room 34, under continuous camera observation. Only Level 4 researchers may open the case, and only with a second researcher present. Testing on personnel requires O5 approval.

Description: SCP-034 is a knife of knapped obsidian bound to a wooden haft, of apparent Mesoamerican origin. Blood drawn by the blade is absorbed into it. If the blade is then pressed to the skin of a second person, that person's appearance changes to match the first: face, build, voice and fingerprints. The change lasts approximately three minutes per sample and reverses early if the first person dies.

The recipient acquires the first person's medical condition, infections included. Samples taken from anomalous humanoids have proven uniformly fatal.

SCP-034 has been used as a weapon. It is very sharp.";

    const string LogText = @"EXPERIMENT LOG 034

Test 1: Sample from D-4410, applied to D-4411. D-4411 indistinguishable from D-4410 to all staff and to D-4410's own mother (by video). Reverted after 3 min 12 s.

Test 2: Sample from Agent ███, applied to D-4411. D-4411 walked past three security checkpoints. Guards saluted. Reverted after 2 min 58 s, inside the Site Director's anteroom. D-4411 terminated.

Test 3: Sample from SCP-049-2 instance. Applied to D-4412. D-4412 deceased within seconds. Do not repeat.

Test 4: Sample from D-4413 (influenza). Applied to D-4414. D-4414 developed influenza symptoms immediately.

Note: the recipient bleeds a little every time. Keep the gauze handy.";
}
