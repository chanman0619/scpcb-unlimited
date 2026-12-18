using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-040 "Evolution's Child" (Kain Pathos Crow, rewritten by Djoric). An LCZ two-person residential
/// module - bedroom, toys, crayon drawings, a library corner, her pets 040-1a/1c/1j - with an
/// observation lab (Schedule-B logs, the rat reanimation report) looking in.
/// The breach alarms are school lockdowns all over again: she's hiding, terrified. The right words
/// calm her (the drawings and the logs hint which). Then she offers D-9341 one change, once a run:
/// night eyes, thicker skin (less bleeding), bigger lungs (more sprint), or a new organ (two times in
/// three it fails: nausea and blurred sight). The cost is loyalty: sanity drains the further you
/// are from her room, unless you visit or carry one of her pets. A hostile animal brought to her
/// (039's monkeys) she reshapes into a friend; 040-1c's singing hides your footsteps from things that
/// hunt by sound. She can't be hurt.
/// </summary>
public sealed class Scp040 : AnnexModule
{
    public override string Number => "040";
    public override string Title => "Evolution's Child";
    public override string ObjectClass => "Euclid";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 3; // Euclid, Schedule-B access: Level 3

    const float H = 3.0f;
    const float Wall = 3.6f;              // observation lab z 0..3.6, the residence beyond
    static readonly Vector3 Bed = new(3.4f, 0, 8.6f);

    NpcHuman _girl = null!;
    AudioStreamPlayer3D? _alarm;
    enum State { Hiding, Calm, Changed }
    State _state = State.Hiding;
    int _step;                            // through the calming conversation
    string _change = "";
    float _waveT, _loyaltyT, _petT;
    readonly List<(Node3D n, Vector3 home, float t)> _pets = new();

    public override float? PhotoFov => 62;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.6f, 0, 4.4f), new Vector3(1.5f, 0.9f, 8.0f));

    /// <summary>For 039: is a creature at this world point inside her room (she reshapes it)?</summary>
    public static Scp040? Live { get; private set; }
    public bool InRoom(Vector3 world) { var l = L(world); return InsideLocal(l) && l.Z > Wall; }
    /// <summary>For 039: does the player carry 040-1c (its song masks footsteps)?</summary>
    public bool Singing => Inv.Slots.Any(i => i?.Data.TempName == "pet040c");

    public override void Build()
    {
        Live = this;
        // a new game starts with D-9341 unchanged
        PlayerController.BleedMult = 1f; PlayerController.StaminaBonus = 0; CbAtmosphere.NightEyes = 0;
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, wall,
            new AnnexKit.Hole(hw - 3.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 0.4f, 3.4f, 1.0f, 2.1f, true));
        Door(new Vector3(-3.4f, 0, Wall), 0);
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(1f, 0.97f, 0.92f), 1.0f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 6.8f), new Color(1f, 0.92f, 0.8f), 1.1f, 8);
        Kit.Plate("SCP-040\nSCHEDULE-B ACCESS ONLY", new Vector3(-1.4f, 1.75f, WallT + 0.004f), 0, 0.6f, AnnexPlates.Style.Caution);
        Kit.Plate("PLEASE KNOCK", new Vector3(-2.2f, 1.6f, Wall - WallT / 2 - 0.004f), 180, 0.4f, AnnexPlates.Style.Steel);

        // the observation lab
        Model("desk", new Vector3(2.8f, 0, Wall - 0.8f), 0, true);
        Doc("Document SCP-040", DocText, new Vector3(2.4f, 0.79f, Wall - 0.9f));
        Doc("Schedule-B Log", Schedule, new Vector3(3.2f, 0.79f, Wall - 0.8f));
        Doc("Rat Reanimation Report", RatReport, new Vector3(-hw + 0.5f, 0.02f, 1.2f));

        // the residence: a rug, the bed, a toy box, the library corner, drawings on the wall
        Kit.Box(new Vector3(0, 0.006f, 7.0f), new Vector3(3.6f, 0.008f, 2.6f), AnnexMesh.Solid(new Color(0.55f, 0.3f, 0.45f), 1f), 1f, false);
        Model("bed", Bed, 0, true);
        Kit.Box(Bed + new Vector3(0, 0.37f, 0), new Vector3(0.96f, 0.08f, 1.96f), AnnexMesh.Solid(new Color(0.85f, 0.6f, 0.75f), 0.95f), 1f, false); // the duvet
        Kit.Box(new Vector3(-3.6f, 0.3f, 9.3f), new Vector3(0.8f, 0.6f, 0.5f), AnnexMesh.Solid(new Color(0.75f, 0.55f, 0.2f), 0.8f), 1f, true);   // toy box
        Material[] toy = { AnnexMesh.Solid(new Color(0.85f, 0.15f, 0.1f), 0.6f), AnnexMesh.Solid(new Color(0.15f, 0.4f, 0.85f), 0.6f), AnnexMesh.Solid(new Color(0.95f, 0.8f, 0.15f), 0.6f) };
        for (int i = 0; i < 5; i++) Kit.Box(new Vector3(-3.0f + i * 0.31f, 0.06f, 7.6f + (i % 2) * 0.4f), new Vector3(0.12f, 0.12f, 0.12f), toy[i % 3], 1f, false, null, i * 17);
        Model("bookcase", new Vector3(-hw + 0.2f, 0, 5.4f), -90, true);
        AnnexMesh.Ball(Root, new Vector3(-hw + 1.1f, 0.2f, 6.6f), 0.36f, AnnexMesh.Solid(new Color(0.35f, 0.5f, 0.35f), 0.95f), new Vector3(1.1f, 0.6f, 1.0f)); // a beanbag
        for (int i = 0; i < 3; i++)
        {
            var q = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.56f, 0.42f) }, MaterialOverride = AnnexMesh.Tex($"drawing040_{i}.png", 1f, 0.95f), Position = new Vector3(-1.2f + i * 0.8f, 1.45f, Depth - WallT - 0.006f), RotationDegrees = new Vector3(0, 180, (i - 1) * 4) };
            Root.AddChild(q);
        }
        // her pets
        _pets.Add((Pet("a"), new Vector3(1.0f, 0, 6.2f), 0));
        _pets.Add((Pet("j"), new Vector3(-1.4f, 0, 8.4f), 0));
        Item("SCP-040-1c", "pet040c", new Vector3(-3.6f, 0.62f, 9.3f));    // asleep on the toy box

        // her: hiding beside the bed, small and still
        _girl = Human(NpcHuman.Kind.Clerk, Bed + new Vector3(-0.9f, 0, -0.4f), 90, "SCP-040");
        _girl.BodyScale = 0.68f;
        _girl.Reskin("dress040.jpg");
        _girl.Crouching = true;
        _girl.State = 99; // the module animates her (the default idle would override the crouch every tick)
        Click(_girl, 1.8f, Talk);
        _alarm = Loop("SFX\\Alarm\\Alarm3.ogg", new Vector3(0, 2.5f, 1), 6f, -24);
    }

    /// <summary>The moving parts of a pet, for the pottering animation.</summary>
    sealed class PetRig { public Node3D Body = null!; public readonly List<Node3D> Legs = new(), Ears = new(); public Node3D? Tail, Head; }
    readonly Dictionary<Node3D, PetRig> _rigs = new();
    bool _petsHeld;   // test hook: held still for a model shot

    /// <summary>040-1a "Fluffy": a fat furry lump with too many ears - a pear-shaped body in shaggy fur, a blunt face with
    /// a pink nose and two shiny black eyes, six ears of different sizes, stubby paws and a tuft of a tail.
    /// 040-1j "Bramble": a six-legged lizard - a long tapering body from a wedge of a head to a whip of a tail, a ridge
    /// of soft spines, three pairs of bent legs with splayed toes. (user 2026-12-12: "model the entities more")</summary>
    Node3D Pet(string which)
    {
        var n = new Node3D();
        Root.AddChild(n);
        var rig = new PetRig { Body = new Node3D() };
        n.AddChild(rig.Body);
        var eyeMat = AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.025f), 0.15f);
        var shine = AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.9f), 0.3f);
        if (which == "a")
        {
            var fur = AnnexKit.Mat("dirtymetal.jpg", new Color(0.95f, 0.85f, 0.68f));   // a mottled, matte coat
            fur.Roughness = 1f; fur.Metallic = 0;
            var furDark = AnnexMesh.Solid(new Color(0.55f, 0.45f, 0.36f), 1f);
            var pink = AnnexMesh.Solid(new Color(0.85f, 0.5f, 0.55f), 0.7f);
            var b = rig.Body;
            // the body: a pear lying down, heavier at the back
            AnnexMesh.Tube(b, new[] { new Vector3(0, 0.12f, 0.17f), new Vector3(0, 0.15f, 0.06f), new Vector3(0, 0.15f, -0.06f), new Vector3(0, 0.14f, -0.14f) },
                t => 0.07f + 0.075f * Mathf.Sin(Mathf.Pi * Mathf.Pow(1 - t, 0.75f)) , fur, 20, 16).Scale = new Vector3(1.15f, 0.9f, 1);
            AnnexMesh.Ball(b, new Vector3(0, 0.125f, 0.17f), 0.07f, fur, new Vector3(1.15f, 0.9f, 0.9f));   // the rump
            // shaggy tufts over the back
            var rng = new System.Random(401);
            for (int k = 0; k < 14; k++)
            {
                float z = -0.1f + (float)rng.NextDouble() * 0.26f, x = ((float)rng.NextDouble() - 0.5f) * 0.18f;
                AnnexMesh.Ball(b, new Vector3(x, 0.235f - Mathf.Abs(x) * 0.6f, z), 0.03f + (float)rng.NextDouble() * 0.015f, k % 3 == 0 ? furDark : fur, new Vector3(1, 0.55f, 1.3f));
            }
            // the head: blunt, part of the body, a little lighter round the muzzle
            var head = new Node3D { Position = new Vector3(0, 0.15f, -0.17f) };
            b.AddChild(head); rig.Head = head;
            AnnexMesh.Ball(head, Vector3.Zero, 0.085f, fur, new Vector3(1.1f, 0.95f, 0.95f));
            AnnexMesh.Ball(head, new Vector3(0, -0.025f, -0.06f), 0.045f, AnnexMesh.Solid(new Color(0.92f, 0.85f, 0.75f), 1f), new Vector3(1.2f, 0.8f, 0.9f));
            AnnexMesh.Ball(head, new Vector3(0, -0.01f, -0.1f), 0.014f, pink, new Vector3(1.3f, 0.9f, 0.9f));   // nose
            for (int sx = -1; sx <= 1; sx += 2)
            {
                AnnexMesh.Ball(head, new Vector3(sx * 0.038f, 0.022f, -0.068f), 0.013f, eyeMat);
                AnnexMesh.Ball(head, new Vector3(sx * 0.035f, 0.028f, -0.079f), 0.0035f, shine);
            }
            // too many ears: three pairs, front to back, big to small, splayed at odd angles
            float[] ez = { -0.02f, 0.03f, 0.075f }, es = { 1f, 0.8f, 0.6f };
            for (int e = 0; e < 3; e++)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var ear = new Node3D { Position = (e == 0 ? new Vector3(sx * 0.05f, 0.07f, 0.01f) + head.Position : new Vector3(sx * 0.06f, 0.2f, -0.17f + ez[e] + 0.05f)) - (e == 0 ? head.Position : Vector3.Zero), RotationDegrees = new Vector3(-15 + e * 12, 0, sx * (-25 - e * 18)) };
                    (e == 0 ? head : b).AddChild(ear);
                    float L = 0.075f * es[e];
                    AnnexMesh.Ball(ear, new Vector3(0, L * 0.5f, 0), L * 0.5f, fur, new Vector3(0.62f, 1f, 0.28f));
                    AnnexMesh.Ball(ear, new Vector3(0, L * 0.5f, -0.005f), L * 0.38f, pink, new Vector3(0.55f, 0.9f, 0.16f));
                    rig.Ears.Add(ear);
                }
            // four stubby paws, peeping out under the fur
            foreach (var (x, z) in new[] { (-0.07f, -0.1f), (0.07f, -0.1f), (-0.08f, 0.13f), (0.08f, 0.13f) })
            {
                var leg = new Node3D { Position = new Vector3(x, 0.07f, z) };
                b.AddChild(leg); rig.Legs.Add(leg);
                AnnexMesh.Tube(leg, new[] { Vector3.Zero, new Vector3(0, -0.04f, -0.005f), new Vector3(0, -0.06f, -0.015f) }, t => 0.028f - t * 0.006f, fur, 6, 10);
                AnnexMesh.Ball(leg, new Vector3(0, -0.062f, -0.022f), 0.024f, furDark, new Vector3(1, 0.55f, 1.3f));
            }
            var tail = new Node3D { Position = new Vector3(0, 0.17f, 0.23f) };
            b.AddChild(tail); rig.Tail = tail;
            AnnexMesh.Ball(tail, new Vector3(0, 0.01f, 0.02f), 0.035f, furDark, new Vector3(1, 1, 1.2f));
        }
        else
        {
            var scale = AnnexKit.Mat("tree1.jpg", new Color(0.45f, 0.75f, 0.5f));   // a scaly, bark-like hide
            scale.Roughness = 0.75f; scale.Metallic = 0;
            var belly = AnnexMesh.Solid(new Color(0.75f, 0.72f, 0.5f), 0.8f);
            var spine = AnnexMesh.Solid(new Color(0.75f, 0.35f, 0.2f), 0.7f);
            var b = rig.Body;
            // head to tail: a wedge of a head, a neck, a long body and a long, curling tail
            var path = new[] { new Vector3(0, 0.05f, -0.24f), new Vector3(0, 0.055f, -0.17f), new Vector3(0, 0.06f, -0.05f), new Vector3(0, 0.055f, 0.08f), new Vector3(0.02f, 0.04f, 0.2f), new Vector3(0.06f, 0.025f, 0.33f), new Vector3(0.03f, 0.015f, 0.45f) };
            AnnexMesh.Tube(b, path, t => t < 0.12f ? 0.018f + t * 0.15f : t < 0.42f ? 0.036f + Mathf.Sin((t - 0.12f) / 0.3f * Mathf.Pi) * 0.012f : Mathf.Lerp(0.036f, 0.004f, (t - 0.42f) / 0.58f), scale, 40, 12).Scale = new Vector3(1.25f, 0.8f, 1);
            AnnexMesh.Tube(b, new[] { new Vector3(0, 0.032f, -0.15f), new Vector3(0, 0.03f, -0.04f), new Vector3(0, 0.03f, 0.08f) }, t => 0.028f, belly, 12, 10).Scale = new Vector3(1.2f, 0.5f, 1);
            var head = new Node3D { Position = new Vector3(0, 0.058f, -0.22f) };
            b.AddChild(head); rig.Head = head;
            AnnexMesh.Ball(head, new Vector3(0, 0, -0.02f), 0.03f, scale, new Vector3(1.15f, 0.7f, 1.6f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                AnnexMesh.Ball(head, new Vector3(sx * 0.024f, 0.012f, -0.02f), 0.011f, AnnexMesh.Solid(new Color(0.85f, 0.65f, 0.1f), 0.3f));   // gold eyes
                AnnexMesh.Ball(head, new Vector3(sx * 0.031f, 0.012f, -0.021f), 0.006f, eyeMat, new Vector3(0.5f, 1.4f, 0.8f));                   // slit pupils
            }
            // a ridge of soft spines down the back
            for (int k = 0; k < 9; k++)
            {
                float z = -0.16f + k * 0.04f;
                AnnexMesh.Cyl(b, new Vector3(0, 0.088f - Mathf.Max(0, z - 0.08f) * 0.25f, z), 0.006f, 0.03f - k * 0.002f, spine, new Vector3(-25, 0, 0), 5, 0.001f);
            }
            // three pairs of legs: out to the side at the shoulder, bent down at the elbow, splayed toes
            foreach (var z in new[] { -0.12f, -0.02f, 0.08f })
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var leg = new Node3D { Position = new Vector3(sx * 0.035f, 0.05f, z) };
                    b.AddChild(leg); rig.Legs.Add(leg);
                    var knee = new Vector3(sx * 0.05f, 0.012f, -0.01f);
                    var foot = new Vector3(sx * 0.065f, -0.045f, -0.02f);
                    AnnexMesh.Tube(leg, new[] { Vector3.Zero, knee, foot }, t => 0.011f - t * 0.005f, scale, 10, 8);
                    for (int toe = -1; toe <= 1; toe++)
                        AnnexMesh.Cyl(leg, foot + new Vector3(sx * 0.008f + toe * 0.006f, -0.002f, -0.012f + Mathf.Abs(toe) * 0.004f), 0.003f, 0.022f, scale, new Vector3(-90, toe * 25, 0), 4, 0.0015f);
                }
            var tail = new Node3D { Position = new Vector3(0, 0, 0.2f) };
            b.AddChild(tail); rig.Tail = tail;
        }
        _rigs[n] = rig;
        return n;
    }

    /// <summary>Breathing, a waddle or a scuttle as it moves, ears twitching, the lizard's head tracking about.</summary>
    void AnimatePet(Node3D n, float t, bool moving, int i)
    {
        if (!_rigs.TryGetValue(n, out var r)) return;
        float s = t / 70f;
        r.Body.Scale = new Vector3(1 + Mathf.Sin(s * 2.4f + i) * 0.025f, 1 + Mathf.Sin(s * 2.4f + i) * 0.035f, 1);
        bool lizard = r.Legs.Count == 6;
        for (int k = 0; k < r.Legs.Count; k++)
        {
            float ph = s * (lizard ? 14 : 8) + (lizard ? (k / 2 + k % 2) % 2 * Mathf.Pi : (k == 0 || k == 3 ? 0 : Mathf.Pi));
            r.Legs[k].RotationDegrees = moving ? new Vector3(Mathf.Sin(ph) * (lizard ? 28 : 22), lizard ? Mathf.Sin(ph) * 20 * (k % 2 == 0 ? 1 : -1) : 0, 0) : Vector3.Zero;
        }
        if (moving) r.Body.Position = new Vector3(lizard ? 0 : Mathf.Sin(s * 8) * 0.006f, Mathf.Abs(Mathf.Sin(s * (lizard ? 14 : 8))) * (lizard ? 0.004f : 0.01f), 0);
        foreach (var e in r.Ears) e.Rotation = e.Rotation with { Y = Mathf.Sin(s * 1.7f + e.Position.Z * 40) * 0.12f + (Mathf.Sin(s * 0.9f + e.Position.X * 30) > 0.97f ? 0.3f : 0) };
        if (r.Head != null) r.Head.Rotation = new Vector3(0, Mathf.Sin(s * (lizard ? 0.8f : 0.5f) + i) * (lizard ? 0.45f : 0.2f), 0);
        if (r.Tail != null) r.Tail.Rotation = new Vector3(0, Mathf.Sin(s * (lizard ? 3 : 6)) * (lizard ? 0.15f : 0.3f), 0);
    }

    // ---------------------------------------------------------------- her

    void Talk()
    {
        if (_state == State.Hiding) Calming();
        else if (_state == State.Calm) Offer();
        else A.Ui.ShowDialog("", _change == "organ-failed"
                ? "SCP-040: \"I'm sorry. I'm sorry it didn't work. I can fix it next time. You'll come back, won't you? Bring Pip if you go away.\""
                : "SCP-040: \"Does it feel good? You can come and visit. You have to come and visit. Pip can go with you if you're going far.\"", new[] { "Goodbye." }, _ => { });
    }

    /// <summary>Two exchanges; the right answer each time is hinted by the drawings (the crossed-out school)
    /// and the Schedule-B log (she settles when you talk about her pets).</summary>
    void Calming()
    {
        if (_step == 0)
            A.Ui.ShowDialog("", "Pressed into the gap beside the bed, a little girl with her hands over her ears. She whispers: \"Is it the drill? Do we have to be quiet? They said if we're quiet nobody gets hurt.\"",
                new[] { "Come out. You have to come with me, now.", "It's not a school. Nobody's coming in here. You're safe in your room.", "Yes. Stay very quiet." }, i =>
                {
                    if (i == 1) { _step = 1; Calming(); }
                    else Say(i == 0 ? "She squeezes further into the gap and starts to cry without making a sound." : "She nods, and keeps her hands over her ears, and doesn't look at you again.", 4);
                });
        else
            A.Ui.ShowDialog("", "She lowers her hands a little. \"...Are Pip and Bramble okay? They hate the noise.\"",
                new[] { "They're fine. Pip's asleep on your toy box. Bramble's under the bed.", "Forget the animals. We have to go.", "What are they?" }, i =>
                {
                    if (i == 0)
                    {
                        _state = State.Calm;
                        _alarm?.Stop();
                        Say("She crawls out, wipes her nose on her sleeve and looks at you properly for the first time. \"You're nice. I can make you better, if you want. I'm good at it.\"", 6);
                        GD.Print("[040] calmed");
                    }
                    else { _step = 0; Say(i == 1 ? "\"No!\" She's back in the gap with her hands over her ears." : "\"They're MINE,\" she says, and won't say anything else.", 4); }
                });
    }

    void Offer()
    {
        A.Ui.ShowDialog("", "SCP-040: \"I can only do one. Pick. Don't pick the inside one unless you're brave - it doesn't always take.\"",
            new[] { "Eyes that see in the dark.", "Skin that doesn't bleed so much.", "Bigger lungs, so I can run further.", "Something new inside me.", "No, thank you." }, i =>
            {
                if (i == 4) { Say("SCP-040: \"Okay. Ask me if you change your mind.\"", 3); return; }
                Change(i);
            });
    }

    void Change(int i)
    {
        _state = State.Changed;
        Player.CameraShake = Mathf.Max(Player.CameraShake, 3);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 300);
        Player.Sanity = Mathf.Min(Player.Sanity, -150);
        Sound("SFX\\SCP\\294\\burn.ogg", L(Player.GlobalPosition) + Vector3.Up, 4, 0.3f);
        switch (i)
        {
            case 0: _change = "eyes"; CbAtmosphere.NightEyes = 1; Say("She puts her small cold hands over your eyes. When she takes them away the shadows have pulled back, grey instead of black.", 7); break;
            case 1: _change = "skin"; PlayerController.BleedMult = 0.35f; Say("She strokes your arm like a cat. The skin goes tight and leathery under her fingers. It doesn't hurt. Not much.", 7); break;
            case 2: _change = "lungs"; PlayerController.StaminaBonus = 80; Say("She presses her ear to your chest and hums. Your ribs creak outward. Breathing in feels like it goes on for ever.", 7); break;
            default:
                if (Rng.NextDouble() < 0.66)
                {
                    _change = "organ-failed";
                    Drinks.VomitTimer = Mathf.Max(Drinks.VomitTimer, 70 * 8);
                    Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 900);
                    Player.Injuries += 0.3f;
                    Say("Something knots and swells under your ribs - and then it turns on you. You double over, retching. \"Oh no,\" she says. \"Oh no oh no.\"", 7);
                }
                else
                {
                    _change = "organ";
                    Say("Something new settles under your ribs, warm and patient. Cuts close up as you watch.", 7);
                }
                break;
        }
        GD.Print($"[040] change: {_change}");
    }

    public override void Tick(float ft)
    {
        // hiding: crouched down beside the bed; calm: standing, turned to you
        if (_state == State.Hiding) _girl.Animate(366, 381, 0.05f, false);
        else
        {
            _girl.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_girl.Yaw), Mathf.DegToRad(YawToward(_girl.GlobalPosition, Player.GlobalPosition)), 0.05f));
            _girl.Animate(210, 235, 0.06f);
        }
        // the pets potter about the rug
        for (int i = 0; i < _pets.Count && !_petsHeld; i++)
        {
            var (n, home, t) = _pets[i];
            t += ft;
            var at = home + new Vector3(Mathf.Sin(t / 300f + i) * 0.7f, 0, Mathf.Cos(t / 420f + i * 2) * 0.5f);
            var dir = at - n.Position;
            bool moving = dir.LengthSquared() > 1e-8f;
            if (moving) n.Rotation = new Vector3(0, Mathf.LerpAngle(n.Rotation.Y, Mathf.Atan2(-dir.X, -dir.Z), 0.15f), 0);
            n.Position = at;
            AnimatePet(n, t, moving, i);
            _pets[i] = (n, home, t);
        }
        // the new organ heals you
        if (_change == "organ" && Player.Injuries > 0) Player.Injuries = Mathf.Max(0, Player.Injuries - ft * 0.0004f);
        // loyalty: away from her room you miss her, unless 040-1c is with you
        if (_state == State.Changed && !Singing)
        {
            float d = DistTo(new Vector3(0, 0, 7));
            if (d > 40)
            {
                Player.RestoreSanity = false;
                Player.Sanity = Mathf.Max(-600, Player.Sanity - ft * Mathf.Min(0.6f, (d - 40) / 200f));
                if ((_loyaltyT -= ft) <= 0) { _loyaltyT = 70 * 90; Say(Missing[Rand(0, Missing.Length - 1)], 4); }
            }
        }
        // 040-1c sings in your pocket now and then
        if (Singing && (_petT -= ft) <= 0) { _petT = 70 * Rnd(40, 90); Say("From your pocket, 040-1c sings a soft, burbling little song. Your footsteps seem to vanish under it.", 4); }
        // the monkeys she reshapes: any SCP-039 brought into her room
        if ((_waveT -= ft) <= 0) { _waveT = 35; A.Modules.OfType<Scp039>().FirstOrDefault()?.Reshape(this); }
    }

    static readonly string[] Missing =
    {
        "You keep thinking about the little room with the drawings. You should go back.",
        "Someone small is waiting for you. You can feel it, like a hook under the ribs she changed.",
        "You catch yourself humming her song.",
    };

    public override string Describe() => $"{_state} step {_step} change {(_change == "" ? "-" : _change)} singing {Singing}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "calm": _state = State.Calm; _alarm?.Stop(); break;
            case "pets":
                // model check: the pets and 040-1c lined up on the rug, held still, the camera crouched in front
                {
                    _petsHeld = true;
                    var c = new Vector3(0, 0, 6.6f);
                    _pets[0].n.Position = c + new Vector3(-0.35f, 0, 0); _pets[0].n.Rotation = new Vector3(0, -0.5f, 0);
                    _pets[1].n.Position = c + new Vector3(0.3f, 0, 0); _pets[1].n.Rotation = new Vector3(0, 0.9f, 0);
                    var pip = AnnexModels.Make("pet040c"); if (pip != null) { Root.AddChild(pip); pip.Position = c + new Vector3(0, 0, 0.25f); pip.Scale = Vector3.One * 1.6f; }
                    var eye = W(c + new Vector3(0, 0, -1.0f)); var d = W(c) - eye; Player.Teleport(eye, Mathf.Atan2(-d.X, -d.Z)); Player.PitchDeg = 38;
                }
                break;
            case "eyes": Change(0); break;
            case "skin": Change(1); break;
            case "lungs": Change(2); break;
            case "organ": Change(3); break;
        }
    }

    const string DocText = @"Item #: SCP-040

Object Class: Euclid

Special Containment Procedures: SCP-040 resides in a two-person residential module in Light Containment, with an adjoining observation lab. SCP-040 is to be provided with books, art supplies and toys appropriate to her age, and her pets (SCP-040-1a, -1c and -1j) are to remain in her care. Contact is restricted to Schedule-B personnel. All requests by SCP-040 to ""fix"" or ""make better"" personnel are to be refused and reported.

Description: SCP-040 is a human female, apparent age 8, able to restructure living organisms by touch. The changes are permanent and appear to be guided by her intent rather than any knowledge of anatomy. Her pets are the results of early, unsupervised experiments on ordinary animals.

Subjects altered by SCP-040 develop a strong attachment to her, and report distress when separated from her for long periods. The distress is relieved by the presence of one of her pets.

SCP-040 is frightened by alarms and loud noises, which she associates with lockdown drills at her former school.";

    const string Schedule = @"SCHEDULE-B LOG

Mon: Drew pictures (attached: ""my family"", ""school"", ""the man with the extra heart""). Asked when she can go back to school. Told her not yet.

Wed: Fire alarm test. She hid beside her bed for three hours and would not come out for anyone. Dr. Ross finally got her out by talking about her pets: Pip (1c) was asleep on the toy box, Bramble (1j) was under the bed. She came out to check on them.

Thu: Talked about the alarm. She asked if it was ""a drill"". I told her this isn't a school and nobody would come into her room. She liked that.

Note to all staff: DO NOT tell her to be quiet during alarms. That's what the drills taught her. It makes it worse.";

    const string RatReport = @"RAT REANIMATION REPORT - TEST 040-R4

A deceased laboratory rat (cause of death: cervical dislocation) was placed in SCP-040's room overnight.

Morning: the rat was alive, with an additional pair of lungs and fur on the inside of its mouth. SCP-040 had named it ""Mr Whiskers 2"".

The rat lived for 19 days, was unusually docile and followed SCP-040 everywhere. On day 20 SCP-040 was moved to another room for maintenance and the rat stopped eating.

Conclusion: altered organisms are loyal to her, and do not do well apart from her.";
}
