using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-179 Sauelsuesor (Dr Reach). User-approved card 2026-12-22 as a LORE ROOM ONLY: a dark observatory with one large picture in it, of
/// somebody standing over the Sun. She warns of nothing here, points at nothing, and doesn't answer the radio. She is only ever seen from
/// a long way off: a dark outline with light round it, and the signs on her forehead and chest.
/// </summary>
public sealed class Scp179 : AnnexModule
{
    public override string Number => "179";
    public override string Title => "Sauelsuesor";
    public override string Zone => "EZ";
    public override string ObjectClass => "Thaumiel";
    public override float Width => 9.4f;
    public override float Depth => 11.6f;
    public override int EntranceKey => 5;   // the article: further data is Level 5 (Thaumiel)

    const float H = 5.4f; static readonly Vector3 Pic = new(0, 2.75f, 11.6f), Orr = new(0, 0, 5.2f), Desk = new(2.55f, 0, 8.9f);
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0, 1.15f, 7.7f), new Vector3(0, 2.95f, Depth)); public override float? PhotoFov => 46;
    ShaderMaterial _sun = null!; OmniLight3D[] _glow = null!; readonly Node3D[] _arm = new Node3D[7]; AudioStreamPlayer3D? _hiss; Heard? _hh; int _knob = 1; float _t; Node3D? _knobN; bool _called;

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("metalpanels.jpg", new Color(0.3f, 0.31f, 0.34f)); Shell(AnnexKit.Mat("cloth.jpg", new Color(0.32f, 0.33f, 0.4f)), wall, AnnexKit.Mat("metalpanels.jpg", new Color(0.16f, 0.165f, 0.18f)), H);
        // the picture is most of the light there is
        var s = Model("screen179", Pic - new Vector3(0, 0, 0.004f), 0); _sun = (ShaderMaterial)((MeshInstance3D)s.FindChild("Sun", true, false)).MaterialOverride; Kit.Collider(Pic - new Vector3(0, 0, 0.06f), new Vector3(7.2f, 4.2f, 0.12f));
        _glow = new[] { (-2.2f, 1.5f), (2.2f, 1.5f), (0f, 3.4f) }.Select(p => Kit.Light(new Vector3(p.Item1, p.Item2, Depth - 1.1f), new Color(1f, 0.6f, 0.26f), 5.5f, 11f, false, false)).ToArray();
        Kit.Light(Orr + new Vector3(0, 2.6f, 0), new Color(1f, 0.86f, 0.66f), 1.8f, 4.2f, false, false); Kit.Light(new Vector3(0, H - 0.12f, 1.3f), new Color(0.75f, 0.82f, 1f), 3.2f, 7.5f); foreach (int k in new[] { -1, 1 }) { Model("strip179", new Vector3(k * (hw - 0.006f), 0.16f, 6.2f), k * 90); Kit.Light(new Vector3(k * (hw - 0.4f), 0.35f, 6.2f), new Color(0.35f, 0.5f, 0.95f), 1.6f, 5.5f, false, false); }
        // where everything is: nine worlds on rods, and a gold pin nobody has labelled
        var o = Model("orrery179", Orr, 0, true); for (int i = 0; i < 7; i++) _arm[i] = (Node3D)o.FindChild("Arm" + i, true, false); ClickBox(Orr + new Vector3(0, 1.0f, 0), new Vector3(0.75f, 0.35f, 0.75f), 2.4f, () => Say("The planets on their rods, and the Sun in brass. Under the Sun, so close that it's nearly touching, there's one gold pin.", 6));
        // the listening desk: one receiver, always on, and the lamp that has been lit once
        var d = Model("console179", Desk, 180, true); _knobN = (Node3D?)d.FindChild("Knob", true, false); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", Desk + new Vector3(-0.1f, 0, -0.95f), 172, 1f, true); ClickBox(Desk + new Vector3(0.36f, 0.95f, -0.12f), new Vector3(0.2f, 0.16f, 0.22f), 2.2f, Turn179);
        ClickBox(Desk + new Vector3(-0.42f, 0.86f, -0.16f), new Vector3(0.16f, 0.12f, 0.16f), 2.2f, Call); Turn(Doc("Document SCP-179", DocText, Desk + new Vector3(-0.05f, 0.79f, -0.2f)), 176); _hiss = Loop(AnnexMesh.AssetPath("sun179.wav"), Desk + new Vector3(0.35f, 1.1f, 0), 8, -17); _hh = new Heard(_hiss, -17);
        Model("desk", new Vector3(-hw + 0.55f, 0, 8.6f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.45f, 0, 8.5f), 96, 1f, true); Turn(Doc("Addendum 179-01: Movements", Moves, new Vector3(-hw + 0.62f, 0.79f, 8.85f)), 86); Turn(Doc("Addendum 179-02: 16/10/2003", Words, new Vector3(-hw + 0.6f, 0.79f, 8.35f)), 97);
        WallMount(Model("chart179", new Vector3(-hw + 0.004f, 2.1f, 5.4f), -90), "179 chart"); ClickBox(new Vector3(-hw + 0.05f, 2.1f, 5.4f), new Vector3(0.05f, 0.7f, 1.5f), 2.6f, () => Say("Eighty years on one strip of paper, and a mark for every time she moved. The last mark is a long way from the end.", 6));
        WallMount(Kit.Plate("COEWS-179\nIF SHE MOVES, SAY SO OUT LOUD.\nTHEN PICK UP THE RED PHONE.", new Vector3(hw - 0.014f, 1.9f, 5.0f), -90, 1.0f, AnnexPlates.Style.Steel), "179 watch"); WallMount(Kit.Plate("PERSONNEL BELOW 5/179:\nYOU WERE NEVER IN THIS ROOM.\nPLEASE SEE THE MEDIC ON YOUR WAY OUT.", new Vector3(2.6f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.Danger), "179 clearance");
        foreach (float x in new[] { -3.0f, 3.0f }) Model("rack169", new Vector3(x < 0 ? -hw + 0.3f : hw - 0.3f, 0, 2.4f), x < 0 ? -90 : 90, true); foreach (int k in new[] { -1, 1 }) Model("bench179", new Vector3(k * 2.1f, 0, 6.6f), 0, true);
        ClickBox(Pic - new Vector3(0, 0, 0.1f), new Vector3(3.4f, 2.0f, 0.06f), 5f, () => Say("Somebody is standing over the Sun, with her back to nothing and her hair thirty-four kilometres long. She's looking this way.", 7));
    }
    /// <summary>The receiver: off, on, up.</summary>
    void Turn179() { _knob = (_knob + 1) % 3; Knob(); Sound("SFX\\General\\LightSwitch.ogg", Desk + new Vector3(0.36f, 1, 0), 4, 0.6f); Say(_knob switch { 0 => "The speaker goes quiet.", 1 => "Low. Hiss, and something under it that rises and falls every few minutes.", _ => "Up. It's the Sun. There's nobody talking." }, 5); }
    void Knob() { if (_knobN != null) _knobN.RotationDegrees = new Vector3(0, 0, 90 - _knob * 80); if (_hh != null) _hh.Db = _knob == 0 ? -80 : _knob == 1 ? -17 : -8; }
    void Call()
    {
        if (_called) { Say("You put the handset down again. She has had plenty of messages.", 4); return; }
        A.Ui.ShowDialog("RELAY 179 - ROUND TRIP 16 min 39 s", "The handset is warm. The relay light is on: whatever you say will get there.", new[] { "\"Hello?\"", "\"Bonjour.\"", "Put it down." }, k => { if (k == 2) return; _called = true; Say("Eight minutes there, and eight minutes back. The log says nobody has had an answer since 2003.", 7); });
    }
    public override void Tick(float ft) => See(ft / 70f);
    public override void JoinerTick(float dt) => See(dt);
    void See(float dt)
    {
        _t += dt; if (Players.Local is not { } me || L(me.GlobalPosition) is var l && (Mathf.Abs(l.X) > 18 || l.Z < -12 || l.Z > Depth + 12)) return; _hh?.Hear(this, dt);
        float k = 1 + 0.06f * Mathf.Sin(_t * 0.7f) + 0.04f * Mathf.Sin(_t * 1.9f + 1); foreach (var g in _glow) g.LightEnergy = 5.5f * k; for (int i = 0; i < 7; i++) if (_arm[i] != null) _arm[i].Rotation = new Vector3(0, i * 0.9f + _t * 0.16f / Mathf.Pow(1 + i, 1.5f), 0);
    }
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("179")] = Live.Of(_knob, _called ? 1 : 0);
    public override void LoadLive(Dictionary<string, string> from) { if (Live.In(from, "179", 2, out var s)) { _knob = s.I(0); _called = s.I(1) != 0; Knob(); } }
    public override string Describe() => $"knob {_knob} hiss {_hiss?.VolumeDb:0} called {_called}";
    public override void Test(string arg) { if (arg == "knob") Turn179(); else if (arg == "call") Call(); GD.Print($"[cross] 179 {arg}: {Describe()} | {Messages.Text}"); }

    const string DocText = "Item #: SCP-179\nObject Class: Thaumiel (was Safe)\n\nSpecial Containment Procedures: SCP-179 cannot be reached, by us or by anybody else. What is contained is the knowledge of it. Missions meant to study the space inside the orbit of Mercury are to be discouraged, delayed or lost. Personnel without 5/179 clearance who learn of SCP-179 are promoted, or reassigned with their memory of it removed.\n\nDescription: SCP-179 is a humanoid entity about 40,000 km from the south pole of the Sun. It keeps that place exactly: it turns with the Sun, and goes round the galaxy with it. It looks like a woman between twenty and forty. All of her, hair as well, is a dull black material. The hair is more than 34 km long, and streams out in the solar wind; the light it throws back is how she was first noticed, in 1940. There are metal signs down the middle of her, each the old alchemist's mark for a planet and made of that planet's metal. The first, on the forehead, is the Sun's, in gold.\n\nSCP-179 is aware of every kind of radiation, and faces the Earth nearly all the time. When something is on its way that could do serious harm, she points at it, with as many arms as it takes. She has not yet been wrong. She is the reason for the Composite Orbital Early Warning System, and the largest part of it.\n\nIt isn't known who asked her to.";
    const string Moves = "ADDENDUM 179-01: MOVEMENTS (extracts)\n\n1st, 13/12/1940. Points at an object nobody else had seen. It came down on a city. 1,300 dead. SCP-179 went back to how she had been standing.\n\n6th, 22/09/1942. Points. Twelve days later something breaks up over Auckland, and the pieces turn out to be machinery.\n\n18th. The right arm goes out toward [REDACTED]. It has not come down since. When she needs a right arm for something else she makes another one.\n\n23rd, 01/03/1949. An asteroid. This time we had two years, and we used them: it was towed. Staff on watch say that she nodded. This has been struck from the record twice and put back twice.\n\n403rd, 13/12/1998. For two days and thirteen hours she looks away from Earth, at Jupiter. No reason was found. Nobody on this desk slept.\n\n487th, 09/09/2002. A test: a weapon of ours, launched without telling her or this desk. She pointed at it. It was 3,670 km up. The weapon was then sent on to something she was already pointing at.\n\nSince 16/10/2003: nothing further to report. We look every day.";
    const string Words = "ADDENDUM 179-02: 16/10/2003\n\n17:34. The probe is near enough for a clear picture. She turns her head to it. Her lips move, and the probe's radio says, in French, good day.\n\nShe says that she is the lookout. She gives a name, Sauelsuesor.\n\nA relay is set up. Every question takes eight minutes to get there and every answer eight to get back. Researcher Graham, who speaks French, asks them.\n\nWhat we have from her: that she was born a child and grew to be a woman. That she won't say where, or how long ago, or who made her what she is. That she isn't anybody's. That she's too big for us to keep.\n\nAsked to explain, she says that she has no words left.\n\nThat was the last message. We've sent four hundred since. So, we understand, have others.\n\nNote (T.G.): I keep being asked what she sounded like. She sounded like somebody at the end of a long shift who was glad of the company and didn't want us to worry.";
}
