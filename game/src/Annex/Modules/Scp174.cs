using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-174 "Ventriloquist's Dummy" (RichardJ28). User-approved card 2026-12-22: no wandering. A ragged wooden figure sitting on the floor
/// beside its container. From the corner of the eye, on a screen and in a mirror it looks at you, sadly; looked at straight it's a dummy.
/// In the hand it talks, in your voice: how it was left behind, a different story each time. It says when something's coming, and
/// everything hears it do so. The longer it's with you the harder it is to put down, and the more other people look like people who'd
/// take it. Class-B amnestics end that. Others who pick it up are the same, and will fight you for it.
/// </summary>
public sealed class Scp174 : AnnexModule
{
    public override string Number => "174";
    public override string Title => "Ventriloquist's Dummy";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 6.8f;
    public override float Depth => 7f;
    public override int EntranceKey => 4;   // the article: two Level-4 personnel to approve taking it out

    public const string Temp = "dummy174", Pills = "pills174"; const float H = 2.9f, Fond = 60, Mine = 150, Most = 260; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp174? _me; float _t;
    static readonly Vector3 Sits = new(0.95f, 0.02f, 5.35f), BoxAt = new(0, 0, 5.75f); ItemNode _it = null!;
    public override (Vector3 eye, Vector3 at) Photo => (Sits + new Vector3(-0.25f, -1.15f, -1.0f), Sits + new Vector3(0, 0.19f, 0));
    public override float? PhotoFov => 36;
    public static void RegisterItems() { float s = 1f / Units.BlitzToMeters; ItemTemplates.Register("SCP-174", Temp, "annexgen:dummy174", "annexgen:icon:dummy174", "", s).Snd(2); ItemTemplates.Register("Class-B Amnestics", Pills, "annexgen:pills174", "annexgen:icon:pills174", "", s).Snd(1); }

    public override void Build()
    {
        _me = this; float hw = Width / 2; Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg", new Color(0.86f, 0.86f, 0.84f)), AnnexKit.Mat("concrete.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.12f, 1.9f), new Color(0.95f, 0.96f, 1f), 2.1f, 8f); Kit.Light(new Vector3(0.3f, H - 0.12f, 5.1f), new Color(1f, 0.95f, 0.85f), 2.0f, 7.5f);
        Model("box174", BoxAt, 0); Kit.Collider(BoxAt + new Vector3(0, 0.38f, 0), new Vector3(0.82f, 0.76f, 0.57f)); foreach (float x in new[] { -2.3f, 2.3f }) { Model("unit174", new Vector3(x, 0, Depth - 0.28f), 0); Kit.Collider(new Vector3(x, 1f, Depth - 0.28f), new Vector3(1.5f, 2f, 0.5f)); }
        _it = Item("SCP-174", Temp, Sits); Turn(_it, 8);
        // the watch on it: from the camera it's always looking this way
        Model("desk", new Vector3(-hw + 0.55f, 0, 2.2f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 2.2f), 86, 1f, true); CamFeed(new Vector3(-0.75f, H + CamFlush, 3.55f), 205, 34, 0, new Vector3(-hw + 0.42f, 0.79f, 2.2f), 90, 4);
        Turn(Doc("Document SCP-174", DocText, new Vector3(-hw + 0.72f, 0.79f, 2.72f)), 84); Turn(Doc("Incident 174-A", Incident, new Vector3(-hw + 0.7f, 0.79f, 1.68f)), 97);
        WallMount(Model("medcab174", new Vector3(hw - 0.004f, 1.5f, 2.4f), 90), "174 amnestics"); WallMount(Kit.Plate("CLASS-B AMNESTICS\nIF YOU HAVE STARTED CALLING IT \"HE\",\nTAKE ONE.", new Vector3(hw - 0.014f, 2.1f, 2.4f), -90, 0.75f, AnnexPlates.Style.White), "174 pills");
        ClickBox(new Vector3(hw - 0.1f, 1.45f, 2.4f), new Vector3(0.1f, 0.26f, 0.22f), 2.2f, () => { if (_left <= 0) { Say("The bottles that are left are empty.", 3); return; } if (Inv.FreeSlot() < 0) { Say("You cannot carry any more items.", 4); return; } _left--; Inv.PickItem(Item("Class-B Amnestics", Pills, PlayerLocal + Vector3.Up * 0.3f)); });
        WallMount(Kit.Plate("STORAGE UNIT-07\nWATCHED AT ALL TIMES.\nLOOK AT IT DIRECTLY.", new Vector3(-1.9f, 1.65f, WallT + 0.014f), 0, 0.8f, AnnexPlates.Style.Caution), "174 watch"); Model("crate133", new Vector3(hw - 0.5f, 0, 4.1f), 74, true);
    }
    int _left = 2;

    // ---------------------------------------------------------------- the two faces

    /// <summary>Which face these eyes get. Its cameras' and mirrors' head is on their own layer; the plain and the sad ones only on a player's.</summary>
    void Faces()
    {
        if (!GodotObject.IsInstanceValid(_it) || _it.Model == null || _it.Data.Picked || Players.Local is not { } me || me.Camera == null) return; var m = _it.Model;
        if (m.FindChild("Cam", true, false) is not Node3D cam || m.FindChild("Sad", true, false) is not Node3D sad || m.FindChild("Plain", true, false) is not Node3D plain) return;
        if (!cam.Visible) { cam.Visible = true; void On(Node3D n, uint l) { foreach (var v in n.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>()) v.Layers = l; } On(cam, AnnexMirror.ReflectionLayer); On(plain, AnnexHeldView.ViewLayer); On(sad, AnnexHeldView.ViewLayer); }
        me.Camera.CullMask &= ~AnnexMirror.ReflectionLayer; var eye = me.Camera.GlobalPosition; var at = _it.GlobalPosition + Vector3.Up * 0.27f; var d = at - eye; float l = d.Length(); bool corner = !Annex.PhotoMode && l < 9 && (-me.Camera.GlobalBasis.Z).Dot(d / l) < 0.9f; sad.Visible = corner; plain.Visible = !corner;
        // seen from the corner of the eye, the head has turned to you; straight on, it's as it was left
        var to = _it.GlobalBasis.Inverse() * (eye - at); float yaw = Mathf.Clamp(Mathf.Atan2(-to.X, -to.Z), -1.2f, 1.2f); sad.Rotation = new Vector3(0, yaw, 0);
        if (!GodotObject.IsInstanceValid(_eye)) _eye = null; cam.Rotation = _eye != null && _eye.IsInsideTree() && l < 12 ? new Vector3(0.35f, Mathf.Clamp(To(_eye.GlobalPosition), -1.3f, 1.3f), 0) : sad.Rotation; float To(Vector3 p) { var q = _it.GlobalBasis.Inverse() * (p - at); return Mathf.Atan2(-q.X, -q.Z); }
        if (corner && l < 5 && !_sawIt) { _sawIt = true; }
    }
    Node3D? _eye; bool _sawIt;
    public override void JoinerTick(float dt) => Faces();
    static float _jawT; static bool _talk;
    /// <summary>The one on your hand: its jaw goes when you speak for it (AnnexHeldView).</summary>
    public static void Move(Node3D view) { if (view.FindChild("Jaw", true, false) is not Node3D j) return; if (_talk) _jawT += 0.3f; j.Position = new Vector3(0, -0.028f - (_talk ? 0.006f * Mathf.Abs(Mathf.Sin(_jawT) * Mathf.Sin(_jawT * 0.37f + 1)) : 0), 0); }

    // ---------------------------------------------------------------- what it does to you

    static readonly string[][] Stories =
    {
        new[] { "There was a fire. She took the cat.", "I was on the top shelf. I could see the fire engine from there.", "She came back and looked at me, and one side was black, so she put me in the bin." },
        new[] { "He had a hundred nights at the Palace Theatre. I did all the jokes.", "Then he got a microphone, and a stool, and he said people wanted something more modern.", "I was in the case under the stool. I heard him do my jokes." },
        new[] { "It was a very long train.", "They got off to look at the sea. They said, stay there and mind the bags.", "I minded them. I minded them for eleven years." },
        new[] { "My first boy was called Tom. He was going to be a soldier.", "He said he'd come back and we'd do the voice again.", "His mother couldn't look at me, after. So she turned my chair to the wall." },
        new[] { "There were four of us in the shop window. They bought the other three.", "The man used to say goodnight to me. Then he shut the shop.", "Nobody ever said anything to me in the dark." },
        new[] { "I was in a school. They all wanted a turn.", "Somebody pulled my arm too hard, and somebody else said it was me who did it.", "They put me in the cellar for lying. I can't lie. I can't even talk." },
        new[] { "A lady in a white coat used to sing to me.", "One day two men gave her a tablet and asked her what my name was.", "She looked right at me. She said, whose is that?" },
    };
    static readonly string[] Small = { "Where are we going?", "Your hand is warm.", "Don't put me in the bag. It's dark in the bag.", "You won't leave me here, will you?", "Do you want to hear a joke? No. Nobody does.", "Are you my friend?", "You're nicer than the last one." }, Warned = { "There's somebody. There! There!", "It's coming. Hide me!", "Don't let it see me!", "Behind the wall. It's coming this way." };
    float _bond, _cd = 8, _line, _pull, _afar, _jealous; int _story = -1, _part; bool _toldGone;
    public override string[] PerPlayer => new[] { "_bond", "_cd", "_line", "_pull", "_afar", "_jealous", "_story", "_part", "_toldGone", "_tries", "_triedT" };
    ItemNode? Mine174 => Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp);
    int _tries; float _triedT = -99;

    /// <summary>From the inventory: it isn't so easily put down. True: it stays where it is, for now.</summary>
    public static bool Clings(PlayerController p, ItemNode it)
    {
        if (it.Data.TempName != Temp || _me is not { } m || !GodotObject.IsInstanceValid(m.Root) || p.KillTimer < 0) return false; bool no = false;
        using (Players.FocusOn(p)) { int need = m._bond < Fond ? 0 : m._bond < Mine ? 1 : 3; if (m._t - m._triedT > 14) m._tries = 0; if (m._tries < need) { m._tries++; m._triedT = m._t; no = true; Say(m._tries == 1 ? "You were going to put him down. You're holding him tighter than you were." : m._tries == 2 ? "\"You said you wouldn't,\" says your own voice, higher. You did say that." : "One finger at a time.", 5); } else m._tries = 0; }
        return no;
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Player.KillTimer < 0) return; var it = Mine174; bool hand = it != null && Inv.SelectedItem == it; if (it != null && !_gone) _gone = true;
        if (Player.IsLocal) _talk = _line > 0 && hand; _line -= dt; _cd -= dt;
        if (it != null)
        {
            float was = _bond; _bond = Mathf.Min(Most, _bond + dt * (hand ? 1 : 0.3f)); _afar = 0; _toldGone = false; if (was < Fond && _bond >= Fond) Say("You've been stroking the hair flat where it sticks up. You don't know for how long.", 6); if (was < Mine && _bond >= Mine) Say("He's very light. Somebody ought to look after him. It might as well be you.", 6);
            if (hand && _cd <= 0) Speak(); if (!hand && _bond > Fond && _cd <= 0) { _cd = Rnd(40, 70); Say("You put your hand in the bag, to see that he's still there.", 4); }
            // the others: too near, looking at him
            if (_bond > Fond && (_jealous -= dt) < 0) { _jealous = 1; NpcHuman? near = null; foreach (var h in NpcHuman.All) if (!h.IsDead && !h.Vanished && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4.2f && AnnexWorld.Clear(A, Player.Camera.GlobalPosition, h.GlobalPosition + Vector3.Up * 0.6f)) { near = h; break; } if (near != null) { _jealous = Rnd(14, 24); Say(_bond > Mine ? $"{Cap(near.Described)} is looking at him. {Cap(near.Described)} wants him. Look at the hands." : $"{Cap(near.Described)} is standing much too close.", 5); Player.CameraShake = Mathf.Max(Player.CameraShake, 0.7f); Fx("eye", Player.Slot, NpcHuman.All.IndexOf(near)); } }
        }
        else if (_bond > 0)
        {
            bool near = GodotObject.IsInstanceValid(_it) && _it.GlobalPosition.DistanceTo(Player.GlobalPosition) < 7; _bond = Mathf.Max(0, _bond - dt * (near ? 0.25f : 0.5f)); if (near || _bond < Fond * 0.6f) { _afar = 0; return; }
            _afar += dt; Player.Stamina = Mathf.Min(Player.Stamina, 75); Player.Sanity = Mathf.Max(-190, Player.Sanity - dt * 1.6f); if (!_toldGone && _afar > 6) { _toldGone = true; Say("Who's got him? Who's looking after him?", 6); } if ((_pull -= dt) < 0) { _pull = Rnd(28, 50); if (_afar > 12) Say(Rng.Next(3) switch { 0 => "You left him. On his own, in the dark, and you left him.", 1 => "Your left hand keeps closing on nothing.", _ => "You hear a high voice, a long way back. It's only yours." }, 5); }
        }
    }
    static string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s[1..] : s;
    void Speak()
    {
        string s; float len = 5; if (Danger()) { s = Warned[Rng.Next(Warned.Length)]; _cd = Rnd(9, 15); }
        else if (_story < 0 && _bond > 18 && Rng.Next(2) == 0) { _story = Rng.Next(Stories.Length); _part = 0; Say("\"What happened to you?\" you ask it, before you've thought about it.", 4); _cd = 4.5f; return; }
        else if (_story >= 0) { s = Stories[_story][_part++]; len = 7; _cd = 8; if (_part >= Stories[_story].Length) { _story = -1; _cd = Rnd(45, 80); _bond += 12; } }
        else { s = Small[Rng.Next(Small.Length)]; _cd = Rnd(18, 34); }
        Say($"\"{s}\"", len); _line = Mathf.Min(4, 0.8f + s.Length * 0.045f); Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 5); Sfx.Play3D(Player, AnnexMesh.AssetPath($"talk174_{Rng.Next(3)}.wav"), 9);   // a voice carries, whoever's it is
    }
    bool Danger() { var p = Player.GlobalPosition; foreach (var m in AnnexVoid.Monsters(A)) if (GodotObject.IsInstanceValid(m) && m.Visible && !AnnexVoid.Holds(m) && m.GlobalPosition.DistanceTo(p) < 15) return true; foreach (var t in NpcHuman.AnnexThreats) if (t.Hostile && t.IsActive && t.Node.GlobalPosition.DistanceTo(p) < 13) return true; return false; }
    static StandardMaterial3D? _dread;
    public override void PlayFx(string fx, float[] a)
    {
        if (fx != "eye" || Players.Local is not { } me || me.Slot != (int)a[0] || (int)a[1] < 0 || (int)a[1] >= NpcHuman.All.Count) return; var n = NpcHuman.All[(int)a[1]]; _dread ??= new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0, 0, 0.72f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, MetallicSpecular = 0 };
        var ms = n.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.MaterialOverlay == null).ToList(); foreach (var m in ms) m.MaterialOverlay = _dread; var tw = A.CreateTween(); tw.TweenInterval(5); tw.TweenCallback(Callable.From(() => { foreach (var m in ms) if (GodotObject.IsInstanceValid(m) && m.MaterialOverlay == _dread) m.MaterialOverlay = null; })); Sfx.Play2D(me, AnnexMesh.AssetPath("dread174.wav"), 0.5f);
    }
    public override bool HeldClick(ItemNode held) { if (held.Data.TempName != Temp) return false; if (_line <= 0) { _cd = Mathf.Min(_cd, 0); if (_story < 0 && _bond < 18) _bond = 18.5f; Speak(); } return true; }
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName != Pills) return false; Inv.RemoveItem(it); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 9); bool had = _bond > Fond * 0.6f; _bond = 0; _story = -1; _afar = 0; _cd = 30; Say(had ? "It goes quiet, and you're standing in a corridor in a boiler suit. You've lost something. You can't think what it was." : "Bitter. For a moment you can't remember what you had for breakfast. Then you remember that you didn't.", 7); return true;
    }

    // ---------------------------------------------------------------- the others

    NpcHuman? _by; float _byT, _stare, _look = 2; bool _gone;
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; Faces(); if (!GodotObject.IsInstanceValid(_it)) { _by = null; if (A.Facility.Items.Find(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == Temp) is { } i2) _it = i2; return; }
        if (_it.Data.TempName != Temp) return; if (_by != null) { Held(dt); return; } if (_it.Data.Picked || !_gone || (_look -= dt) > 0) return; _look = 1;
        foreach (var h in NpcHuman.All) if (h.Autonomous && !h.IsDead && h.KnockedOut <= 0 && h.Role != HumanRole.Guard && !h.WearsScp && h.GlobalPosition.DistanceTo(_it.GlobalPosition) < 2.2f) { _by = h; _byT = 0; _stare = 0; SayNear(h, $"{Cap(h.Described)} bends down, and picks the dummy up as if it might be hurt.", 6, 9); if (Log) GD.Print($"[174] {h.Name} has it"); break; }
    }
    void Held(float dt)
    {
        var h = _by!; if (_it.Data.Picked) { _by = null; h.AttackPlayer(true); SayNear(h, "\"Give him BACK!\"", 5, 12); return; }
        if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished || h.KnockedOut > 0 || h.Surrendered) { _by = null; _look = 8; _it.Wake(); return; }
        _byT += dt; var f = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(h.Yaw), 0)); _it.GlobalPosition = h.GlobalPosition + Vector3.Up * 0.28f - f.Z * 0.24f; _it.Rotation = new Vector3(0, Mathf.DegToRad(h.Yaw), 0); var b = _it.GlobalPosition / K; _it.Data.X = b.X; _it.Data.Y = b.Y; _it.Data.Z = -b.Z; _it.Data.Yaw = h.Yaw; _it.Data.DropSpeed = 0;
        bool close = false; foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(h.GlobalPosition) < 2.1f) close = true; _stare = close ? _stare + dt : Mathf.Max(0, _stare - dt * 0.5f);
        if (close && _stare > 1.5f && _stare - dt <= 1.5f) SayNear(h, "\"Don't you look at him like that.\"", 4, 8); if (_stare > 6 && _byT > 20) { _stare = 0; h.AttackPlayer(true); SayNear(h, "\"You're NOT having him!\"", 5, 10); if (Log) GD.Print($"[174] {h.Name} fights for it"); }
        if (_byT > 240) { _by = null; _look = 40; _it.Wake(); SayNear(h, $"{Cap(h.Described)} sits the dummy against the wall, very carefully, and goes to fetch it something to eat.", 6, 9); }
    }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("174")] = Live.Of(_bond, _left, _gone);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "174", 3, out var s)) return; _bond = s.F(0); _left = s.I(1); _gone = s.B(2); }
    public override string Describe() => $"bond {_bond:0} afar {_afar:0} story {_story}/{_part} noise {Player.PlayerSoundVolume:0.0} sanity {Player.Sanity:0} by {_by?.Name ?? "-"} stare {_stare:0.0} tries {_tries} in pocket {Mine174 != null} pills left {_left} | {Messages.Text}";
    int _tst; NpcHuman? _tn; public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 174 {arg}: {s}"); _tst++; void Take() { if (Mine174 == null) Inv.PickItem(_it); Inv.SelectedItem = Mine174; }
        switch (arg)
        {
            case "hold": if (_tst == 1) { Take(); _bond = 17; _cd = 0; } if (_tst > 2 && _cd > 3) _cd = 2; if (_tst % 3 == 0) P(Describe()); break;
            case "drop": if (_tst == 1) { Take(); _bond = 200; } if (_tst is > 2 and < 9 && Mine174 is { } m) { Inv.DropItem(m); P($"dropped {Mine174 == null}: {Messages.Text}"); } if (_tst == 10) Player.Teleport(W(new Vector3(0, 0.7f, -9)), 0); if (_tst > 10 && _tst % 6 == 0) P(Describe()); break;
            case "pills": if (_tst == 1) { Take(); _bond = 200; } if (_tst == 3) { var b = Item("Class-B Amnestics", Pills, PlayerLocal); Inv.PickItem(b); UseItem(b); P(Describe()); } break;
            case "npc": if (_tst == 1) { _gone = true; _look = 0.1f; _tn = Human(NpcHuman.Kind.ClassD, Sits + new Vector3(0.2f, 0, -1.2f), 0, "D-1740"); _tn.MakeAutonomous(HumanRole.ClassD, _tn.GlobalPosition, 0); } if (_tst == 6 && _by != null) { _byT = 30; Player.Teleport(_by.GlobalPosition + new Vector3(1.2f, 0.3f, 0), 0); } if (_tst == 20) { if (_by != null) Inv.PickItem(_it); } if (_tst % 4 == 0) P(Describe() + $" gone {_gone} look {_look:0.0} it {L(_it.GlobalPosition):0.0} picked {_it.Data.Picked} n {L(_tn!.GlobalPosition):0.0} auto {_tn.Autonomous} role {_tn.Role} {_tn.BrainState}"); break;
        }
    }

    const string DocText = "Item #: SCP-174\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-174 is kept in Storage Unit-07, and both it and the unit are on camera at all times. Two Level 4 personnel must agree before it is taken out. Anybody who has handled it is seen by a psychologist. **Those who have grown fond of it are given Class-B amnestics.**\n\nDescription: SCP-174 is a wooden ventriloquist's figure, 53 cm from head to foot, in ragged clothes, probably made before 1930. Its eyes and mouth are worked from inside.\n\nPeople who catch sight of it at the edge of their vision say that it is looking at them, sadly. Looked at directly, it isn't. Mirrors and cameras show it more often.\n\nWith it on their hand, people talk to it, and answer for it in a child's voice. It tells them how it was abandoned. **No story has been told twice.** After that they will protect it from anyone who comes close.\n\nThe figure itself has never made a sound.\n\n— original article: RichardJ28 (CC BY-SA 3.0)";
    const string Incident = "INCIDENT 174-A\n\nThe container was sealed. Nobody had signed for it in a week.\n\nDr. A. came in at 08:10 and found the figure sitting on the floor beside it, facing the door.\n\nIt was put back. Since then there is a camera. The camera has not seen it move once.\n\nIt was on the floor again on Tuesday.\n\nWe have stopped putting it back. The container is left open, so that it can see out.\n\n- Whoever wrote \"so that HE can see out\" on the first draft of this: the cabinet is on your right.";
}
