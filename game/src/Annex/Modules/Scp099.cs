using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-099 "The Portrait" (Zaeyde, rewritten by Sorts). Safe, lore Level 2: Entrance Zone, Level 2. "Gallery 27", an art
/// vault: the painting in a wall-mounted fireproof case, the doors standing open (the breach killed the electronic lock), a
/// brass floor rail 5 m back, the "MAX 5 MIN / DAY" plaque, crates of confiscated art. The painting is our own surreal
/// still-life with a single eye (not the article's image). Looking at it from closer than 3 m, or for more than a few
/// seconds, builds Paranoia, scaled by exposure: people's heads turn to follow you (even facing away), eyes open on walls
/// and doors round you, three or more people close by drain stamina and blur the view. A short look fades; a long one lasts
/// the run. SCP-500 cures it (SCP-091's video doesn't). User 2026-12-17: no photo weapon. Approved with change 2026-12-17.
/// </summary>
public sealed partial class Scp099 : AnnexModule
{
    public override string Number => "099";
    public override string Title => "The Portrait";
    public override string Zone => "EZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 9f;
    public override int EntranceKey => 2;   // lore Level 2

    const float H = 3.2f;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    Vector3 PaintAt => new(0, 1.65f, Depth - 0.2f);

    /// <summary>0..1, and whether it has set for the run. Statics: the player's, kept by a save.</summary>
    static float Paranoia;
    static bool Lasting;
    /// <summary>Seconds of exposure so far (a long look makes it last).</summary>
    static float Exposure;
    public override string[] Afflictions => new[] { nameof(Paranoia), nameof(Lasting), nameof(Exposure) };

    float _eyeT = 70 * 20, _whisperT = 70 * 40, _crowdMsg;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0, 0, Depth - 2.6f), PaintAt);
    public override float? PhotoFov => 45f;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.78f, 0.74f));
        Shell(AnnexKit.Mat("wood.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        if (Entrance != null) Entrance.Open = true;   // the electronic lock died in the breach
        Kit.Light(new Vector3(0, H - 0.15f, 2.6f), new Color(1f, 0.96f, 0.9f), 0.6f, 7);
        Kit.Light(new Vector3(0, H - 0.3f, Depth - 1.4f), new Color(1f, 0.93f, 0.82f), 0.9f, 4);   // the picture light
        Paranoia = Annex.PhotoMode ? 0 : Paranoia;

        // the painting in its fireproof case on the back wall
        Model("case099", PaintAt with { Z = Depth }, 180);
        _paint = Model("painting099", PaintAt with { Z = Depth - 0.06f }, 180);
        // the brass rail 5 m back, on posts
        float rz = Depth - 5f;
        Barrier(rz);
        WallMount(Kit.Plate("SCP-099\nVIEW FROM BEHIND THE RAIL ONLY\nMAX 5 MIN / DAY", new Vector3(-hw + 0.004f, 1.5f, rz + 0.6f), 90, 0.55f, AnnexPlates.Style.Caution), "099 plaque");
        WallMount(Kit.Plate("GALLERY 27\nCONFISCATED ARTWORKS", new Vector3(2.2f, 2.2f, WallT + 0.004f), 0, 0.6f, AnnexPlates.Style.Steel), "099 gallery");
        // crates of confiscated art along the walls, a couple opened
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(-hw + 0.7f, 0, 2.2f), 8);
        Kit.Prop("GFX\\map\\Props\\crate2.x", new Vector3(-hw + 0.7f, 0, 3.6f), -5);
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(hw - 0.7f, 0, 1.8f), 85);
        Model("frame099", new Vector3(hw - 0.12f, 0.6f, 3.4f), 270);   // a wrapped canvas leaning on the wall
        Model("frame099", new Vector3(hw - 0.16f, 0.6f, 3.7f), 265);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.2f, 0, rz - 1.2f), 0);
        Doc("Document SCP-099", DocText, new Vector3(-hw + 0.4f, 0.1f, 1.5f));
        Doc("Viewing Log 099-11", ViewLog, new Vector3(hw - 0.4f, 0.1f, 3.2f));   // the viewers' side of the barrier
        DressGallery(hw, rz);

        if (Annex.PhotoMode) return;
        AnnexEffects.CuredAll += Cure;
        AnnexEffects.Debuffs.Add(() => Paranoia > 0.05f ? ("paranoid", Lasting ? "Paranoid (lasting)" : "Paranoid", Lasting || Paranoia > 0.6f, Lasting ? -1 : Paranoia) : null);
        NpcHuman.HeadWatch = Watch;
        BuildAfterimage();
    }

    static void Cure() { Paranoia = 0; Lasting = false; Exposure = 0; }

    /// <summary>How far an NPC's head turns to the player: stronger paranoia, more of them, nearer ones first.</summary>
    float Watch(NpcHuman n)
    {
        if (Paranoia < 0.15f || n.IsDead) return 0;
        float d = n.GlobalPosition.DistanceTo(Player.GlobalPosition);
        if (d > 6 + Paranoia * 24) return 0;
        // not every head at once at low levels: a stable per-NPC pick
        if ((n.GetInstanceId() % 10) / 10f > Paranoia * 1.4f) return 0;
        return Mathf.Clamp(Paranoia * 1.5f, 0, 1);
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        FollowIris();
        if (Log && Engine.GetPhysicsFrames() % 700 == 0) GD.Print($"[099] {Describe()} sees {SeesPainting()} look {LookAt(PaintAt):0.00}");
    }

    public override string[] PerPlayer => new[] { nameof(Paranoia), nameof(Lasting), nameof(Exposure), nameof(_crowdMsg), nameof(_whisperT) };
    /// <summary>Its hold on each player (co-op: each their own; the eyes and the afterimage on the one here's screen).</summary>
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return;
        if (Player.IsLocal) Afterimage(ft);
        // ---- exposure: looking at it from close, or for long
        if (SeesPainting() && LookAt(PaintAt) > 0.9f)
        {
            float d = CamLocal.DistanceTo(PaintAt);
            Exposure += ft / 70f;
            // "close" is up at the rail now: the solid barrier keeps everyone 5 m off (user 2026-12-18: "staring at it does nothing")
            float rate = d < 5.8f ? 0.0016f : Exposure > 3 ? 0.0012f : 0.0002f;
            if (Player.EyesClosed) rate = 0;
            Paranoia = Mathf.Min(1, Paranoia + rate * ft);
            if (Exposure > 20 && !Lasting) { Lasting = true; Say("You've looked too long. You can feel it looking back, even with your eyes shut.", 6); }
        }
        else if (!Lasting && Paranoia > 0) Paranoia = Mathf.Max(0, Paranoia - 0.00025f * ft);   // a short look fades (~1 min for a full meter... nearly)
        if (Paranoia <= 0.05f) { if (Player.IsLocal) ClearEyes(); return; }

        // ---- eyes opening on walls and doors (some stay, shut, and open to stare as you pass)
        if (Player.IsLocal) TickEyes(ft);

        // ---- crowds: three or more people close by
        int near = NpcHuman.All.Count(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.GlobalPosition.DistanceTo(Player.GlobalPosition) < 6);
        if (near >= 3 && Paranoia > 0.3f)
        {
            Player.Stamina = Mathf.Max(0, Player.Stamina - 0.25f * Paranoia * ft);
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 140);
            if ((_crowdMsg -= ft) <= 0) { _crowdMsg = 70 * 30; Say("Too many of them. All looking. Which of them is really looking?", 4); }
        }

        // ---- the odd whisper of being watched
        _whisperT -= ft * Paranoia;
        if (_whisperT <= 0)
        {
            _whisperT = 70 * Rnd(40, 90);
            Say(Whispers[Rng.Next(Whispers.Length)], 4);
        }
    }

    static readonly string[] Whispers =
    {
        "You feel eyes on the back of your neck.",
        "Something just looked away when you turned.",
        "They know where you are. All of them.",
        "You catch a face turned toward you. Was it, before?",
    };

    public override string Describe() => $"paranoia {Paranoia:0.00} lasting {Lasting} exposure {Exposure:0}s eyes {_eyes.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "look": Player.Teleport(W(new Vector3(0, 0, Depth - 5.6f)), Mathf.DegToRad(RootYawDeg + 180)); break;   // at the rail
            case "max": Paranoia = 1; Exposure = 25; Lasting = true; break;
            case "eye": Paranoia = Mathf.Max(Paranoia, 0.5f); SpawnEye(false); break;
            case "watcher": Paranoia = Mathf.Max(Paranoia, 0.5f); SpawnEye(true); break;
            case "cure": AnnexEffects.CureAll(Player); break;
        }
        GD.Print($"[099] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-099

Object Class: Safe

Special Containment Procedures: SCP-099 is kept in a wall-mounted fireproof case in Gallery 27, Entrance Zone. Viewing is permitted to Level 2 personnel, from behind the brass rail (5 m) only, for no more than five minutes per day. Personnel reporting symptoms are to be relieved of duty and given SCP-500 if available; amnestics have proved ineffective.

Description: SCP-099 is an oil painting on canvas, 61 x 46 cm, of a still-life: a table, a bowl of fruit, a folded napkin, and in the centre of the arrangement a single human eye where an object would be expected. No artist is recorded.

Persons who view SCP-099 from closer than three metres, or for more than a few seconds, develop progressive paranoia: the conviction that they are being watched. Subjects report that other people's heads turn to follow them, including people facing away; that eyes open on walls and surfaces around them; and that they cannot tell which of the people around them is actually looking at them. Crowds become intolerable. Short exposures fade within minutes. Long exposures have not faded.

Photographs and copies of SCP-099 carry the effect. They are to be destroyed.";

    const string ViewLog = @"Viewing Log 099-11

Subject: Dr. Keane (voluntary, 4 min 40 s, from the rail)
- 0:00-2:00: describes the painting. ""It's a nice composition. The eye's a bit much.""
- 2:00-4:00: stops describing it. Asked why: ""It's looking at me."" Reminded that it is a painting. ""Yes. It's still looking.""
- 4:40: leaves the gallery.

Follow-up, 3 hours: Dr. Keane asked to eat alone. In the canteen she reported that ""everyone stopped and turned round"" when she sat down. Staff present deny this.

Follow-up, 2 days: symptoms resolved.

Subject: D-1180 (11 min, at the case)
Follow-up, 3 weeks: subject still refuses to leave his cell, which he says has ""eyes in the walls"". Request for SCP-500 approved.";
}
