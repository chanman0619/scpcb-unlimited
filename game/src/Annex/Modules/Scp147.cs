using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-147 "Anachronistic Television" (Eberstrom). User-approved card 2026-12-22, "lore room only": a living room of about 1957, with a set
/// that doesn't know what year it is. Its programmes are all made up for this room. It does nothing to anybody. LCZ Level 4.
/// </summary>
public sealed class Scp147 : AnnexModule
{
    public override string Number => "147";
    public override string Title => "Anachronistic Television";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.6f;
    public override float Depth => 9.4f;
    public override int EntranceKey => 4;   // Level 4 approval, a week ahead

    const float H = 2.8f, Z1 = 2.9f; const int Shows = 6, Frames = 3; static readonly Vector3 Set = new(0.3f, 0, 8.85f), Phone = new(-3.1f, 0, 7.3f), Player45 = new(3.2f, 0, 5.9f);
    static readonly string[] Names = { "MEET THE PRUITTS", "MARSHAL DELL HARKER", "SUPPER WITH DOT", "THE QUARTER-HOUR QUIZ", "CAPTAIN NIMBUS", "THE EVENING REPORT" };
    static readonly string[][] Lines =
    {
        new[] { "MR. PRUITT: \"Honey, why is the car in the kitchen?\"", "MRS. PRUITT: \"Because the kitchen's in the garage, dear.\" (Laughter.)", "JUNIOR: \"I didn't do it, and it was an accident!\" (Laughter.)", "MR. PRUITT: \"Well, I guess we all learned something.\" (Nobody says what.)" },
        new[] { "HARKER: \"This town's got one law, mister, and it's tired.\"", "STRANGER: \"I only came in for a glass of milk.\"", "HARKER: \"That's what the last fella said. He's still thirsty.\"", "(Hoofbeats. They seem to go on slightly longer than there is street.)" },
        new[] { "DOT: \"Now fold in the gelatin, and don't let it see you're afraid.\"", "DOT: \"Your husband's boss will never know it was tuna.\"", "DOT: \"A tablespoon of butter. That's MY tablespoon.\"", "DOT: \"There! Doesn't that look like something?\"" },
        new[] { "HOST: \"For eight dollars, sir: how many sides has a triangle?\"", "CONTESTANT: \"Could I hear the triangle again?\"", "HOST: \"Judges? The judges will accept it.\" (Applause.)", "HOST: \"You go home with a lamp! Everybody goes home with a lamp!\"" },
        new[] { "NIMBUS: \"Cadet, never open the hatch while I'm explaining the hatch.\"", "CADET: \"Golly, Captain. Is that the Moon?\"", "NIMBUS: \"It's A moon. Keep your hands where it can see them.\"", "(A pie tin crosses the stars, from left to right, on a wire.)" },
        new[] { "ANCHOR: \"Good evening. It was a mild day.\"", "ANCHOR: \"Officials say the matter is closed, and that there was no matter.\"", "ANCHOR: \"In sports, the men in white beat the men in grey.\"", "ANCHOR: \"That's how it is, and I'm told that's how it's going to stay.\"" },
    };
    float _t, _frame, _line, _roll, _switchT; int _show, _at; bool _loud, _music; float _ring = -1; Node3D _platter = null!; MeshInstance3D _screen = null!; StandardMaterial3D _pic = null!; readonly Texture2D[] _tex = new Texture2D[Shows * Frames]; OmniLight3D _glow = null!; AudioStreamPlayer3D? _voice, _tune; DoorNode _inner = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.15f, -0.35f, 6.7f), new Vector3(0.22f, 0.72f, Set.Z));
    public override float? PhotoFov => 44;

    public override void Build()
    {
        float hw = Width / 2; var paper = AnnexMesh.Tex("wallpaper147.png", 1, 0.95f); var wood = AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.44f, 0.3f)); var white = AnnexMesh.Tex("plaster146.png", 1, 0.9f, 0, new Color(0.95f, 0.92f, 0.84f)); Shell(AnnexKit.Mat("wood.jpg", new Color(0.7f, 0.5f, 0.34f)), paper, white, H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, paper, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH)); _inner = Door(new Vector3(0, 0, Z1), 0, 0); Kit.Light(new Vector3(0, H - 0.3f, 1.5f), new Color(1f, 0.86f, 0.62f), 2.1f, 6f, false, false); Model("dome147", new Vector3(0, H, 1.5f), 0); Kit.Light(new Vector3(-0.6f, H - 0.3f, 6.0f), new Color(1f, 0.84f, 0.58f), 2.7f, 8f, false, false); Model("dome147", new Vector3(-0.6f, H, 6.0f), 0);
        // a picture rail, all the way round both rooms
        foreach (var (z0, z1) in new[] { (0.27f, Z1 - 0.14f), (Z1 + 0.14f, Depth - 0.01f) }) foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.015f), 2.2f, (z0 + z1) / 2), new Vector3(0.03f, 0.045f, z1 - z0), wood, 1f, false); Kit.Box(new Vector3(0, 2.2f, Depth - 0.015f), new Vector3(Width - 0.07f, 0.045f, 0.03f), wood, 1f, false);
        // the hall: what you leave, and what you put on
        Model("tray147", new Vector3(-hw + 0.21f, 0, 1.55f), -90, true); ClickBox(new Vector3(-hw + 0.25f, 0.86f, 1.55f), new Vector3(0.18f, 0.1f, 0.3f), 2f, () => Say(Modern() is { } m ? $"A tray for things made after March 1965. You look at the {m}. You look at the tray. A telephone somebody left in it has forty-one missed calls. You decide to risk it." : "A telephone, a wristwatch, a passcard and three ball-point pens. The pens have a note on them: SORRY.", 7)); WallMount(Kit.Plate("LEAVE ALL MODERN ITEMS HERE.\nNOTHING MADE AFTER\nMARCH 1965 PAST THIS DOOR.", new Vector3(-2.35f, 1.78f, Z1 - WallT / 2 - 0.004f), 180, 0.86f, AnnexPlates.Style.Caution), "147 tray");
        WallMount(Model("coats147", new Vector3(hw - 0.004f, 0, 1.55f), 90), "147 coats"); ClickBox(new Vector3(hw - 0.2f, 1.3f, 1.55f), new Vector3(0.2f, 0.6f, 0.75f), 2f, () => Say("A trench coat, a housedress, a blue suit jacket. All of them have been worn by a great many researchers and cleaned by none of them.", 6));
        // the room
        Model("rug147", new Vector3(0.25f, 0, 6.6f), 0); Model("tv147", Set, 0, true); foreach (int s in new[] { -1, 1 }) { Model("chair147", new Vector3(0.3f + s * 1.05f, 0, 5.7f), 180 - s * 16, true); } Model("table147", new Vector3(0.3f, 0, 5.6f), 0, true); Model("lamp147", new Vector3(2.95f, 0, 8.7f), 0, true); Kit.Light(new Vector3(2.95f, 1.62f, 8.6f), new Color(1f, 0.76f, 0.45f), 1.3f, 4.2f, false, false);
        Model("table147", Phone, 20, true); Model("dial147", Phone + new Vector3(0, 0.543f, 0), -70); ClickBox(Phone + new Vector3(0, 0.62f, 0), new Vector3(0.14f, 0.1f, 0.14f), 2f, () => { if (_ring >= 0) return; _ring = 0; Sfx.Play2D(Player, "SFX\\Interact\\Button.ogg", 0.4f); Say("OPERATOR: \"Number, please.\"", 4); });
        Model("sofa142", new Vector3(-hw + 0.5f, 0, 5.0f), -90, true); Model("bookshelf114", new Vector3(hw - 0.22f, 0, 7.35f), 90, true); Model("table147", Player45, 60, true); var ph = Model("phono147", Player45 + new Vector3(0, 0.543f, 0), 90); _platter = (Node3D)ph.FindChild("Platter", true, false)!; ClickBox(Player45 + new Vector3(0, 0.66f, 0), new Vector3(0.2f, 0.15f, 0.2f), 2f, () => { _music = !_music; Sound("SFX\\Interact\\Button.ogg", Player45 + Vector3.Up * 0.6f, 4); if (_tune != null) { if (_music) _tune.Play(); else _tune.Stop(); } if (_music) Say("A dance band, some way off. Everybody on this record is having a good time and knows it.", 5); });
        WallMount(Model("window147", new Vector3(-hw + 0.004f, 1.55f, 7.35f), -90), "147 window"); WallMount(Model("clock142", new Vector3(2.1f, 2.0f, Depth - 0.004f), 0), "147 clock"); Model("laurel146b", new Vector3(-3.2f, 0, 8.75f), 30, true, 0.86f);
        _screen = (MeshInstance3D)Root.FindChild("Screen", true, false)!; for (int i = 0; i < _tex.Length; i++) _tex[i] = AnnexMesh.Tex($"tv147_{i / Frames}{(char)('a' + i % Frames)}.png", 1, 1).AlbedoTexture; _pic = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = _tex[0], AlbedoColor = new Color(0.8f, 0.86f, 0.9f) }; _screen.MaterialOverride = _pic;
        _glow = Kit.Light(Set + new Vector3(-0.1f, 0.7f, -0.75f), new Color(0.62f, 0.74f, 0.9f), 0.7f, 3.4f, false, false); ClickBox(Set + new Vector3(0.05f, 0.65f, -0.3f), new Vector3(0.42f, 0.32f, 0.12f), 2.1f, Knobs); _voice = Loop(AnnexMesh.AssetPath("show147_0.wav"), Set + new Vector3(0, 0.7f, -0.2f), 11, -14); _tune = Loop(AnnexMesh.AssetPath("band147.wav"), Player45 + Vector3.Up * 0.7f, 11, -10); _tune?.Stop();
        Turn(Doc("Document SCP-147", DocText, new Vector3(0.18f, 0.545f, 5.55f)), 170); Turn(Doc("Viewing Notes 147", Notes, new Vector3(-2.95f, 0.545f, 7.42f)), 60);
    }
    string? Modern() => Inv.Slots.FirstOrDefault(s => s?.Data.TempName is "nav" or "radio" or "fineradio" or "18vradio" or "nvgoggles" or "supernv" or "bat" or "18vbat")?.Data.Name;

    void Knobs() => A.Ui.ShowDialog("GENERAL-PURPOSE RECEIVER, 17 INCH", $"The upper knob is on channel {_show * 2 + 2}. The set is warm. The plug is lying on the floor, some way from the socket.", new[] { "Turn the channel", _loud ? "Turn it down" : "Turn it up", "Switch it off", "Leave it" }, i =>
    {
        if (i == 0) Channel((_show + 1) % Shows); else if (i == 1) { _loud = !_loud; if (_voice != null) _voice.VolumeDb = _loud ? -5 : -14; Click(); } else if (i == 2) { Click(); Say("The switch clicks. Click. Click. The people on the screen wait politely until you've finished.", 5); }
    });
    void Click() => Sound("SFX\\Interact\\Button.ogg", Set + new Vector3(0.28f, 0.8f, -0.3f), 5);
    void Channel(int n) { Fx("chan", n); Say(Names[_show] + ".", 3); }
    public override void PlayFx(string fx, float[] a) { if (fx != "chan") return; _show = (int)a[0] % Shows; _switchT = 0.35f; _at = 0; _line = 2; Click(); if (_voice != null) { _voice.Stream = Sfx.Get(AnnexMesh.AssetPath($"show147_{_show}.wav")); _voice.Play(); } }
    public override void JoinerTick(float dt) => Picture(dt);
    void Picture(float dt)
    {
        _t += dt; if (_music) _platter.RotateY(-dt * 3.49f); _switchT -= dt; _frame += dt; _roll = Mathf.Max(0, _roll - dt); int f = (int)(_frame * 2.4f) % 4; f = f == 3 ? 1 : f; _pic.AlbedoTexture = _tex[_show * Frames + f];
        float hum = 0.93f + 0.05f * Mathf.Sin(_t * 31) + 0.02f * Mathf.Sin(_t * 97); if (_switchT > 0) hum = Rnd(0.1f, 1.5f); _pic.AlbedoColor = new Color(0.8f, 0.86f, 0.9f) * hum; _pic.Uv1Offset = new Vector3(0, _switchT > 0 ? Rnd(0, 1) : _roll > 0 ? _roll * 1.7f % 1 : 0, 0); _glow.LightEnergy = 0.7f * hum * (0.85f + 0.15f * Mathf.Sin(_t * 3.1f + f));
    }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; Picture(dt); if (Annex.PhotoMode) return; if (_ring >= 0) { float w = _ring; _ring += dt; if (w < 4.5f && _ring >= 4.5f) SayNear(W(Phone), "OPERATOR: \"I'm sorry, there are no lines out of Detroit this evening. Is it still raining there?\"", 6, 4); if (_ring > 12) _ring = -1; }
        if ((_line -= dt) > 0) return; _line = Rnd(6.5f, 9); var at = W(Set + Vector3.Up * 0.7f); if (Players.All.Any(p => p.GlobalPosition.DistanceTo(at) < 4.2f && !p.CantHear && Messages.Timer < 30 && InsideLocal(L(p.GlobalPosition)))) { SayNear(at, Lines[_show][_at], 5, 4.2f); _at = (_at + 1) % Lines[_show].Length; if (_at == 0) { _line = 11; } } else _at = (_at + 1) % Lines[_show].Length;
    }
    bool _seen; public override void PlayerTick(float ft) { if (Annex.PhotoMode || _seen || PlayerLocal.Z < Z1 + 0.4f || !PlayerInside) return; if (Modern() is { } m) { _seen = true; _roll = 2.2f; Sound("SFX\\Interact\\Button.ogg", Set + Vector3.Up * 0.7f, 5, 0.4f); Say($"The picture rolls over twice. For a moment everybody on the screen is looking at the {m}. Then they get on with it.", 6); } }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex147.s"] = $"{_show};{(_loud ? 1 : 0)}";
    public override void LoadLive(Dictionary<string, string> from) { if (from.TryGetValue("Annex147.s", out var s) && s.Split(';') is { Length: 2 } f) { PlayFx("chan", new[] { float.Parse(f[0]) }); _loud = f[1] == "1"; if (_voice != null) _voice.VolumeDb = _loud ? -5 : -14; } }
    public override string Describe() => $"show {_show} {Names[_show]} loud {_loud} music {_music} text \"{Messages.Text}\"";
    int _tst; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 147 {arg}: {s}"); _tst++; if (arg == "state") { if (_tst == 4) P(Describe()); return; } if (_tst == 1) Player.Teleport(W(new Vector3(0.9f, 0.7f, 7.4f)), Mathf.DegToRad(RootYawDeg + 165)); if (_tst == 3) P(A.PressAt(W(Set + new Vector3(0.05f, 0.65f, -0.3f)))); if (_tst == 4) { A.Ui.CloseDialog(); Channel(1); } if (_tst == 9) P(Describe()); if (_tst == 11) { Player.Teleport(W(Player45 + new Vector3(-0.8f, 0.7f, 0)), 0); } if (_tst == 13) P(A.PressAt(W(Player45 + new Vector3(0, 0.66f, 0)))); if (_tst == 15) Player.Teleport(W(Phone + new Vector3(0.8f, 0.7f, 0)), 0); if (_tst == 17) P(A.PressAt(W(Phone + new Vector3(0, 0.62f, 0)))); if (_tst is 18 or 25) P(Describe());
    }

    const string DocText = @"Item #: SCP-147

Object Class: Euclid

Special Containment Procedures: SCP-147 is kept in a furnished living room of about 1957. Nothing made after March 1965 may be brought in. This includes clothes, spectacles, and pens.

Staff who wish to watch it for pleasure must apply to a Level 4 supervisor one week ahead. The waiting list is longer than it ought to be.

Description: SCP-147 is a seventeen-inch black-and-white receiver, American, 1957. It has been running since it was found, in Detroit, in 1983. It isn't plugged in. The switch does nothing. The channels and the volume can be changed, and it seems to like that.

It shows programmes. They are of the right period and nobody remembers any of them. There are no commercials.

Should it see something it doesn't recognise, the picture rolls. Should it go on seeing it, the item is afterwards found not to have been in the room. This is usually all right.

It's asked that nobody tell it.";

    const string Notes = @"(a steno pad)

Ch. 2 - The Pruitts. The boy has been twelve for all nine seasons.

Ch. 4 - Harker. There's one street. I've counted the windows. There's one more every week.

Ch. 6 - Dot. I made the thing with the tuna. Don't make the thing with the tuna.

Ch. 8 - The Quiz. A contestant had my grandfather's name and didn't know any of the answers. I was very proud.

Ch. 10 - Nimbus. You can see the wire. You can't see what the wire's tied to.

Ch. 12 - The news. He said 'mild'. It was mild.

PENS: it was the pens. We'd done everything right, the suits, the shoes, the haircuts, and it was the BALL-POINT PENS. Fourteen people had to write their reports in pencil because we no longer had any pens, and nor did stores, and nor, for about a week, did the town.";
}
