using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-194 "Thank You For Your Cooperation" (Calibold and CityToast). User-approved card 2026-12-22, YOUR ITEMS ARE SAFE: a red rowboat in a storage hall. Go out and come back, and it's a garden chair,
/// and so is the plaque, and so is the file, and the storekeeper has been dusting that chair for six years. Only the bottom drawer keeps a list. Nothing that belongs to the player is ever taken or changed.
/// </summary>
public sealed class Scp194 : AnnexModule
{
    public override string Number => "194";
    public override string Title => "Thank You For Your Cooperation";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8.8f;
    public override float Depth => 9.6f;
    public override int EntranceKey => 2;   // Safe on paper; no level named
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.9f, 0.05f, 3.4f), new Vector3(0, 0.75f, 6.3f)); public override float? PhotoFov => 64;

    sealed record Thing(string Model, float Y, float Yaw, string Name, string Plate, string What, string Keeper, string Click, string Tag);
    const float H = 3.6f, Top = 0.188f; static readonly Vector3 At = new(0, 0, 6.3f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Thing[] Things =
    {
        new("boat194", 0, 0, "rowboat", "ROWBOAT, RED.\nTWO SEATS. TWO OARS.", "a wooden rowboat, 2.6 metres long, painted red. It has two seats and two oars. It doesn't leak", "\"The boat? I've painted that boat three times. You get fond of a boat.\"", "A red rowboat, up on chocks. There's a little dry weed along the keel.", "Vehicle Storage, bay 4"),
        new("chair194", 0, 8, "garden chair", "GARDEN CHAIR.\nFOLDING. ONE SEAT.", "a folding garden chair of aluminium tube and plastic webbing, green and cream. It holds the weight of one adult", "\"The chair? I've sat in that chair. Not when anybody was looking. Six years, you're allowed.\"", "A folding garden chair. One of the arms has been mended.", "Furniture Storage, bay 4"),
        new("vending", 0, 0, "vending machine", "VENDING MACHINE.\nEXACT CHANGE ONLY.", "a vending machine. It takes coins, and gives out what's been paid for. It has never needed to be refilled, or if it has, somebody did it", "\"The machine? It owes me for a packet of crisps. Since the day I started.\"", "A vending machine. It isn't plugged in to anything, and it's lit.", "Canteen Storage, bay 4"),
        new("meter194", 0, 0, "parking meter", "PARKING METER.\nONE HOUR.", "a parking meter, coin-operated, set for one hour. It's correct to within two seconds a day", "\"The meter? I put a coin in it at Christmas. It seemed rude not to.\"", "A parking meter. There are eleven minutes left on it.", "Street Furniture, bay 4"),
        new("bath194", 0, 0, "bathtub", "BATHTUB, CAST IRON.\nFOUR FEET.", "a cast-iron bathtub on four brass feet. It holds 190 litres. The taps aren't connected and don't drip", "\"The bath? Six men to get that in here. I was one of the six. My back remembers.\"", "An old iron bath. There's a tide mark about half way up.", "Sanitary Storage, bay 4"),
        new("barrow194", 0, 14, "wheelbarrow", "WHEELBARROW, GREEN.\nONE WHEEL.", "a green steel wheelbarrow containing 40 kg of topsoil. The soil is ordinary", "\"The barrow? People ask why there's soil in it. I say, why wouldn't there be?\"", "A green wheelbarrow, half full of soil. Something small has come up in the soil.", "Grounds Storage, bay 4"),
        new("armchair187", 0, 6, "armchair", "ARMCHAIR.\nONE CUSHION.", "an upholstered armchair with one loose cushion. It is comfortable", "\"The armchair? It was my idea to put the rope round it. You'd never get anybody to leave.\"", "An armchair, a good one. The cushion has the shape of somebody in it.", "Furniture Storage, bay 4"),
    };

    int _is; readonly List<int> _was = new() { 0 }; bool _in; float _away; int _back; Node3D? _thing; Node3D? _plate; MeshInstance3D? _bayPlate; Node3D _screen = null!; bool _odd;

    // ---------------------------------------------------------------- it has always been that

    void Become(int i, bool say)
    {
        _is = i; if (_was.Count == 0 || _was[^1] != i) _was.Add(i); if (_was.Count > 14) _was.RemoveAt(0); Fx("is", i); if (Log && say) GD.Print($"[194] it has always been a {Things[i].Name}");
    }
    string File(int i) { var t = Things[i]; return $"Item #: SCP-194\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-194 is kept in {t.Tag}. It's dusted on Fridays. No other precautions are needed.\n\nDescription: SCP-194 is {t.What}.\n\nIt has no unusual properties. It was brought in by mistake, by a member of the staff who has since left, and by the time anybody noticed it had been given a number.\n\nIt has been a {t.Name} for as long as it's been here.\n\nHistory: see Addendum 194-A. [There is no Addendum 194-A in this folder.]\n\nThank you for your co-operation."; }
    string Card(int i) => $"BAY 4 - DAY BOOK\n\nMon  {Cap(Things[i].Name)}, dusted.\nTue  Nothing.\nWed  Visitor from Records, to see the {Things[i].Name}. Stayed for a minute. Went out for her pen, and came back for a minute.\nThu  Nothing.\nFri  {Cap(Things[i].Name)}, dusted. Dust sheet doesn't fit. I don't know who ordered this size. It must be for some other {Things[i].Name}."; static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];
    string List() { var l = _was.Select((w, k) => $"  {k + 1}. {Things[w].Name}{(k == _was.Count - 1 ? "   (now)" : "")}"); return "THE BOTTOM DRAWER\n(If you're reading this, you think it was something else. It was.)\n\nWhat it's been since this list was started:\n" + string.Join("\n", l) + "\n\nThe writing's the same all the way down. It looks like yours."; }
    const string Addenda = "ADDENDA 194-A TO 194-E\n(Level 4. Not to be filed with the object.)\n\nA. The class is Euclid. The file will tell you that it's Safe. The file is part of it.\n\nB. What's in Bay 4 is whatever you're told is in Bay 4. The change goes backwards: the plaque, the paperwork, the memory of the man who dusts it. It's thorough, and as far as we know it's harmless. We'd be the last to know.\n\nC. The recording was made at Site-139. Neither of the two people on it works there. Neither ever has.\n\nD. This drawer is lined with something that we were given. Don't ask what. It keeps still. That's all it does.\n\nE. There's a second one, 194-Z, which doesn't change. It is a mausoleum in New Orleans, with nobody's name on it. Somebody goes and looks at it every thirty days and rings up to say that it's still a mausoleum.\n\nWe've always sent somebody. As far as I know.";

    // ---------------------------------------------------------------- every tick

    bool Near(PlayerController p) => p.KillTimer >= 0 && L(p.GlobalPosition) is var l && l.Z > -7 && l.Z < Depth && Mathf.Abs(l.X) < Width / 2 && (l.Z > 0 || Entrance is { Open: true });
    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; Speak(dt); bool any = Players.All.Any(Near); if (any) { if (!_in) { _in = true; if (_away > 0) { _away = 0; if (_back == 1) SayNear(W(At), "You came in here to look at something. It was this. It was always this.", 6); } } return; }
        if (_in) { _in = false; _away = 0.001f; } if (_away <= 0) return; _away += dt; if (_away > 5 && !_odd) { _odd = true; } if (_odd) { _odd = false; _away = 0; _back++; if (_back == 1 || Rnd(0, 1) < 0.75f) { int k; do k = Rand(0, Things.Length - 1); while (k == _is || _was.TakeLast(3).Contains(k)); Become(k, true); } }
    }

    // ---------------------------------------------------------------- the recording

    static readonly (string who, string s, float t)[] Tape =
    {
        ("", "RECORDING 139-DC-732. SITE-139. 23 APRIL 2019. SOUND ONLY.", 4), ("Garth", "Is it on? The light's on. Right. Laura, for the tape: what's in front of you?", 6), ("Laura", "It's a boat.", 3.5f), ("Garth", "It's a boat. And when we came in this morning?", 4.5f), ("Laura", "It was a boat this morning, Garth.", 4), ("Garth", "Yes. So why've I got \"NOT A BOAT\" on the back of my hand?", 5.5f),
        ("Laura", "That's... that's my writing.", 4.5f), ("", "(Eleven seconds of nobody saying anything.)", 5), ("Garth", "Shall we go and stand in the corridor for a minute?", 5), ("Laura", "And then come back in?", 4), ("Garth", "And then we'll come back in.", 4), ("", "(A door. A door.)", 4), ("Laura", "There you are, you see. It's a bench.", 5), ("Garth", "It's always been a bench.", 5), ("", "END OF RECORDING. THANK YOU FOR YOUR CO-OPERATION.", 5),
    };
    int _line = -1; float _lt; void Play() { if (_line >= 0) { _line = -1; Fx("tape", 0); Say("You switch it off.", 2); return; } _line = 0; _lt = 0; Fx("tape", 1); }
    void Speak(float dt) { if (_line < 0) return; if ((_lt -= dt) > 0) return; if (_line >= Tape.Length) { _line = -1; Fx("tape", 0); return; } var (who, s, t) = Tape[_line++]; _lt = t; foreach (var p in Players.All) using (Players.FocusOn(p)) if (InsideLocal(L(p.GlobalPosition))) Say(who == "" ? s : $"{who}: \"{s}\"", t + 0.4f); if (who != "") Fx("voice", who == "Laura" ? 1 : 0, t); }

    AudioStreamPlayer3D? _hiss; float _voiceT; AudioStreamPlayer3D? _voice; static readonly Vector3 Screen = new(-4.396f, 1.55f, 3.2f);
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "is":
                {
                    _is = (int)a[0]; var t = Things[_is]; _thing?.QueueFree(); _thing = Model(t.Model, At + new Vector3(0, Top + t.Y, 0), t.Yaw); _plate?.QueueFree(); _plate = Kit.Plate("SCP-194\n" + t.Plate, new Vector3(1.3f, 0.62f, At.Z - 1.335f), 180, 0.62f, AnnexPlates.Style.White); AnnexItems.DocText["Document SCP-194"] = File(_is); AnnexItems.DocText["Bay 4 Day Book"] = Card(_is);
                    break;
                }
            case "tape": _screen.Visible = a[0] > 0; if (_hiss != null && GodotObject.IsInstanceValid(_hiss)) _hiss.QueueFree(); _hiss = a[0] > 0 ? Loop(AnnexMesh.AssetPath("hiss185.wav"), Screen, 4, -10) : null; if (a[0] <= 0) Hush(); break;
            case "voice": Hush(); _voice = Loop(AnnexMesh.AssetPath(a[0] > 0 ? "voice185_2.wav" : "voice185_0.wav"), Screen, 5, -8); _voiceT = a[1] - 0.8f; break;
        }
    }
    void Hush() { if (_voice != null && GodotObject.IsInstanceValid(_voice)) _voice.QueueFree(); _voice = null; }
    public override void JoinerTick(float dt) => Voices(dt); void Voices(float dt) { if (_voice != null && (_voiceT -= dt) <= 0) Hush(); }
    public override void PlayerTick(float ft) { if (Player == Players.Local) Voices(ft / 70f); }

    // ---------------------------------------------------------------- the hall

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.72f, 0.72f, 0.68f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.6f, 0.6f, 0.57f)), w, AnnexKit.Mat("ceiling.jpg"), H); Kit.Light(new Vector3(0, H - 0.12f, 6.0f), new Color(1f, 0.97f, 0.9f), 6.2f, 9f); Kit.Light(new Vector3(-2.2f, H - 0.12f, 2.4f), new Color(1f, 0.97f, 0.9f), 2.8f, 6.5f); Kit.Light(new Vector3(2.4f, H - 0.12f, 2.4f), new Color(1f, 0.97f, 0.9f), 2.8f, 6.5f);
        Model("plinth194", At, 0); Kit.Collider(At + new Vector3(0, 0.5f, 0), new Vector3(4.0f, 1.0f, 2.7f)); ClickBox(At + new Vector3(0, 0.8f, -0.4f), new Vector3(1.5f, 0.5f, 0.9f), 3f, () => Say(Things[_is].Click, 6));
        Model("lectern194", new Vector3(-1.35f, 0, 4.25f), 0); Kit.Collider(new Vector3(-1.35f, 0.55f, 4.25f), new Vector3(0.45f, 1.1f, 0.36f)); Turn(Doc("Document SCP-194", File(0), new Vector3(-1.35f, 1.078f, 4.25f)), 4);
        Model("desk", new Vector3(hw - 0.55f, 0, 2.6f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 2.6f), -90, 1f, true); Turn(Doc("Bay 4 Day Book", Card(0), new Vector3(hw - 0.62f, 0.79f, 2.8f)), -86);
        var dr = new Vector3(hw - 0.34f, 0, 4.5f); Model("drawers194", dr, 90); Kit.Collider(dr + new Vector3(0, 0.55f, 0), new Vector3(0.62f, 1.1f, 0.5f)); ClickBox(dr + new Vector3(-0.3f, 0.9f, 0), new Vector3(0.06f, 0.16f, 0.22f), 2.2f, () => Say("Dust sheets, folded. None of them is the right size for it.", 5)); ClickBox(dr + new Vector3(-0.3f, 0.55f, 0), new Vector3(0.06f, 0.16f, 0.22f), 2.2f, () => Say("Tins of red paint, one of them open. A bag of coins. A packet of seeds. You can't think what they'd be for.", 6)); ClickBox(dr + new Vector3(-0.3f, 0.2f, 0), new Vector3(0.06f, 0.16f, 0.22f), 2.4f, Drawer);
        WallMount(Model("monitor194", Screen, -90), "194 monitor"); _screen = (Node3D)Root.GetChild(Root.GetChildCount() - 1).FindChild("On", true, false) ?? new Node3D(); _screen.Visible = false; ClickBox(Screen + new Vector3(0.05f, 0, 0), new Vector3(0.05f, 0.18f, 0.25f), 2.4f, Play); WallMount(Kit.Plate("139-DC-732\nPRESS TO PLAY. SOUND ONLY.", new Vector3(-hw + 0.014f, 1.2f, 3.2f), 90, 0.5f, AnnexPlates.Style.White), "194 tape");
        WallMount(Kit.Plate("BAY 4", new Vector3(0, 2.75f, Depth - 0.014f), 180, 1.3f, AnnexPlates.Style.White), "194 bay"); WallMount(Kit.Plate("IT IS WHAT IT HAS ALWAYS BEEN.\nTHANK YOU FOR YOUR CO-OPERATION.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.White), "194 always");
        foreach (float x in new[] { -3.55f, 3.55f }) { Kit.Box(new Vector3(x, 0.45f, 8.85f), new Vector3(0.9f, 0.9f, 0.9f), AnnexMesh.Solid(new Color(0.5f, 0.42f, 0.3f), 0.95f)); } Kit.Box(new Vector3(-3.6f, 1.2f, 8.9f), new Vector3(0.6f, 0.6f, 0.6f), AnnexMesh.Solid(new Color(0.56f, 0.47f, 0.34f), 0.95f), 12);
        var k = Human(NpcHuman.Kind.Clerk, new Vector3(1.9f, 0, 2.3f), 190, "Storekeeper Pruitt"); k.PostIn(this, 190); k.CustomTalk = () => A.Ui.ShowDialog("Storekeeper Pruitt", $"\"Come to see the {Things[_is].Name}? There it is. It doesn't do anything.\"", new[] { $"How long has the {Things[_is].Name} been here?", _was.Count > 1 ? $"Wasn't it a {Things[_was[^2]].Name}?" : "Has it always been that?", "What's in the drawers?", "Thanks." }, i => { if (i == 0) Say(Things[_is].Keeper, 7); if (i == 1) Say(_was.Count > 1 ? $"\"A {Things[_was[^2]].Name}? In here?\" They look at you quite kindly. \"You want to sit down for a minute.\"" : "\"What else would it be?\"", 7); if (i == 2) Say("\"Top one's sheets. Middle one's odds and ends. I don't go in the bottom one. I open it, and then I find I've shut it.\"", 7); });
        Become(0, false);
    }
    void Drawer() => A.Ui.ShowDialog("", "The bottom drawer is heavier than the others, and lined with something grey. There are two things in it.", new[] { "The list", "The addenda", "Shut it" }, k => { if (k is 0 or 1) A.Ui.ShowDocument(k == 0 ? "The bottom drawer" : "Addenda 194-A to 194-E", k == 0 ? List() : Addenda); });

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("194")] = Live.Of(_is, string.Join('+', _was), _back, _in);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "194", 4, out var s)) return; _was.Clear(); foreach (string k in s.S(1).Split('+', StringSplitOptions.RemoveEmptyEntries)) if (int.TryParse(k, out int i) && i >= 0 && i < Things.Length) _was.Add(i); _back = s.I(2); _in = s.B(3); _away = 0; _odd = false; _line = -1; Become(Mathf.Clamp(s.I(0), 0, Things.Length - 1), false); }
    public override string Describe() => $"is {Things[_is].Name} was {string.Join('>', _was)} in {_in} away {_away:0.0} back {_back} line {_line} plate {_plate != null} doc '{(AnnexItems.DocText["Document SCP-194"].Contains(Things[_is].Name) ? "agrees" : "DISAGREES")}' items {Inv.Slots.Count(x => x != null)}";
    int _tst; public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 194 {arg}: {s}"); _tst++; void At2(Vector3 l) => Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Root.GlobalRotation.Y + Mathf.Pi);
        switch (arg) { case "back": if (_tst == 1) At2(new Vector3(0, 0, 2)); if (_tst % 18 == 4) At2(new Vector3(0, 0, -9)); if (_tst % 18 == 17) At2(new Vector3(0, 0, 2)); break; case "tape": if (_tst == 1) At2(new Vector3(-3, 0, 3.2f)); if (_tst == 2) Play(); break; default: if (_tst == 1) { At2(new Vector3(0, 0, 2)); if (int.TryParse(arg, out int n)) Become(n, true); } break; }
        P($"{Describe()} | {Messages.Text}");
    }
}
