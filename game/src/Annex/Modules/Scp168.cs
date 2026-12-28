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
/// SCP-168 "Sentient Calculator" (A Fat Ghost). User-approved card 2026-12-22: an HP-28C that thinks, sees and hears, carried about as
/// company. It types in capitals, with a full stop, a comma and a question mark and nothing else. It says what it makes of things, and
/// now and then BEHIND YOU, which is usually true. It hates the dark: it sulks, then lies, then throws itself out of your pocket. A
/// window puts it right, and the photograph of Eric's class, on a desk in the Entrance Zone, more than right. It works no keypad codes
/// out, ever: it says so when asked.
/// </summary>
public sealed class Scp168 : AnnexModule
{
    public override string Number => "168";
    public override string Title => "Sentient Calculator";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 5.4f;
    public override float Depth => 5.6f;
    public override int EntranceKey => 2;   // the article: the door stays locked, entrance by request; its interview log is Level 2

    public const string Temp = "calc168", Pic = "photo168"; const float H = 2.8f, Sulk = 45, Lies = 90, Jump = 170; static readonly Vector3 Desk = new(0, 0, 4.6f);
    static Scp168? _me; float _t; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.1f, 0.1f, 4.02f), new Vector3(0, 0.86f, 4.52f));
    public override float? PhotoFov => 32;
    public static void RegisterItems() { float s = 1f / Units.BlitzToMeters; ItemTemplates.Register("SCP-168", Temp, "annexgen:calc168", "annexgen:icon:calc168", "", s).Snd(1); ItemTemplates.Register("Class Photograph", Pic, "annexgen:photo168", "annexgen:icon:photo168", "", s).Snd(0); }

    public override void Build()
    {
        _me = this; float hw = Width / 2; Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg", new Color(0.88f, 0.84f, 0.74f)), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.12f, 1.8f), new Color(1f, 0.94f, 0.82f), 1.2f, 6f); Kit.Light(new Vector3(0, 1.75f, 5.0f), new Color(1f, 0.9f, 0.72f), 0.9f, 4.5f, false, false);
        WallMount(Model("view168", new Vector3(0, 1.62f, Depth - 0.004f), 0), "168 window"); ClickBox(new Vector3(0, 1.62f, Depth - 0.06f), new Vector3(0.8f, 0.55f, 0.06f), 2.6f, () => Say("A hill, a tree, a red house. If you put your cheek to the frame you can see the brush strokes.", 5));
        Model("desk", Desk, 180, true); Model("chair177", Desk + new Vector3(0, 0, -0.85f), 180, true); var it = Item("SCP-168", Temp, Desk + new Vector3(0, 0.79f, -0.06f)); it.Data.Yaw = RootYawDeg;
        Turn(Doc("Document SCP-168", DocText, Desk + new Vector3(0.44f, 0.79f, -0.04f)), 6); Turn(Doc("Interview E-12", Interview, Desk + new Vector3(-0.45f, 0.79f, -0.02f)), -7);
        WallMount(Kit.Plate("OBSERVATION ROOM 221-D\nTALK TO IT. ONE HOUR A DAY AT THE MOST.\nNO EXCEPTIONS.", new Vector3(hw - 0.014f, 1.65f, 3.7f), -90, 0.95f, AnnexPlates.Style.White), "168 hour"); WallMount(Kit.Plate("LEAVE THE LIGHT ON.", new Vector3(-1.75f, 1.55f, WallT + 0.014f), 0, 0.6f, AnnexPlates.Style.Caution), "168 light");
        Model("bookshelf114", new Vector3(-hw + 0.004f, 0, 2.6f), -90); Kit.Collider(new Vector3(-hw + 0.17f, 1f, 2.6f), new Vector3(0.34f, 2f, 1f)); Model("armchair002", new Vector3(hw - 0.62f, 0, 1.85f), 68, true); Model("floorlamp126", new Vector3(hw - 0.35f, 0, 2.85f), 0); Model("bin125", new Vector3(-hw + 0.3f, 0, 3.7f), 0, true);
        if (!A.InGrid) Item("Class Photograph", Pic, new Vector3(1.6f, 0.05f, 1.0f));   // (the test wing has no offices to find it in)
    }

    // ---------------------------------------------------------------- what it types

    static readonly string[] Lines =
    {
        /* 0*/ "BEHIND YOU.", "NOTHING BEHIND YOU. PROMISE.", "HOW DO YOU LIKE THAT? TEACH YOU TO LEAVE ME IN THE DARK ALL DAY. JERK.", "ITS DARK IN HERE.", "CAN YOU OPEN A WINDOW?", "I AM NOT TALKING TO YOU.", "FINE. BE LIKE THAT.", "THANK YOU. THATS BETTER.",
        /* 8*/ "OH. LOOK AT THAT. SKY.", "ERIC.", "THAT IS ERIC. SECOND ROW. RED SWEATER.", "HE CARVED HIS NAME IN ME SO I WOULDNT GET LOST.", "I AM NOT CROSS ANY MORE. I WILL LOOK AFTER YOU.",
        /*13*/ "WHAT TIME IS IT?", "ARE WE NEARLY THERE?", "DO YOU KNOW ERIC?", "TWO PLUS TWO IS FOUR. I DID THAT FOR FUN.", "YOU WALK VERY LOUDLY.", "IT IS NICE TO GO OUT.", "I SPY, WITH MY LITTLE EYE. WALLS.", "DO YOU HAVE A NAME? I HAVE A NUMBER.",
        /*21*/ "WHAT IS THAT?", "I DONT LIKE THAT ONE.", "HE IS NOT MOVING.", "YOU ARE LEAKING.", "THAT MAN HAS A GUN.", "ARE WE ALLOWED IN HERE?", "IS THIS A SCHOOL? IT HAS DESKS.", "TRAINS. ERIC LIKED TRAINS.", "SOMEBODY SHOULD CLEAN UP.",
        /*30*/ "I THINK THE OTHER WAY IS QUICKER.", "THE LIGHTS ARE ABOUT TO GO OUT. HA HA.", "THERE IS SOMETHING IN YOUR POCKET. OH. IT IS ME.", "RUN. NO, WAIT. DONT.",
        /*34*/ "4", "LONG DIVISION IS HARD.", "33", "NO. AND I WOULDNT TELL. THAT IS CHEATING.", "THAT IS ENOUGH FOR TODAY.", "WAIT. DONT GO.", "OH NO. ME TOO.",
    };
    static string _shown = "", _full = ""; static float _hold, _type; static int _stage;
    /// <summary>The screen of the one in the hand (AnnexHeldView).</summary>
    public static void Write(Node3D view) { if (view.FindChild("Screen", true, false) is not Label3D l) return; if (!l.NoDepthTest) { l.NoDepthTest = true; l.AlphaCut = Label3D.AlphaCutMode.Disabled; l.RenderPriority = 20; } string s = _shown != "" ? _shown : _t2 % 1.2f < 0.6f ? "_" : ""; if (l.Text != s) l.Text = s; int size = _full.Length switch { <= 16 => 118, <= 45 => 96, _ => 76 }; if (l.FontSize != size) { l.FontSize = size; l.LineSpacing = -size * 0.2f; } }
    static float _lift;
    /// <summary>While it has something to say it's held up to be read: how far, 0 to 1 (user 2026-12-28: "cant read what scp-168 writes").</summary>
    public static float Raised(float dt) => Mathf.SmoothStep(0, 1, _lift = Mathf.MoveToward(_lift, _full != "" && _hold > 0.4f ? 1 : 0, dt * 2.6f));
    static float _t2;
    static string Said(int i, float a) => i >= 0 ? Lines[i] : $"IT IS {(int)a / 60 % 24}, {(int)a % 60:00}. I ASKED YOU FIRST.";
    void Type(int line, float a = 0) => Fx("type", Player.Slot, line, a);
    public override void PlayFx(string fx, float[] a)
    {
        if (fx != "type" || Players.Local is not { } me || me.Slot != (int)a[0]) return; _full = Said((int)a[1], a[2]); _shown = ""; _type = 0; _stage = 0; _hold = 5 + _full.Length * 0.07f;
        Sfx.Play2D(me, AnnexMesh.AssetPath("beep168.wav"), 0.5f); bool inHand = me.Inv?.SelectedItem?.Data.TempName == Temp; using (Players.FocusOn(me)) Say(inHand ? $"SCP-168: \"{_full}\"" : $"A click from your pocket. SCP-168: \"{_full}\"", Mathf.Max(5, 2.5f + _full.Length * 0.08f));
    }
    /// <summary>Letter by letter, on the machine that shows it.</summary>
    void Screen(float dt)
    {
        _t2 += dt; if (_full == "") return; _type += dt * 14; int n = Math.Min(_full.Length, (int)_type); if (n > _stage) { _stage = n; _shown = _full[..n]; if (n % 2 == 0 && Players.Local is { } me && me.Inv?.SelectedItem?.Data.TempName == Temp) Sfx.Play2D(me, AnnexMesh.AssetPath("key168.wav"), 0.25f); } if ((_hold -= dt) < 0) { _full = _shown = ""; }
    }
    public override void JoinerTick(float dt) => Screen(dt);

    // ---------------------------------------------------------------- what it makes of things

    float _dark, _think, _cd = 25, _behindCd, _sum = -1, _jumpT; bool _eric, _placed, _sulked; int _talks, _ericN; float _ericT; string _room = ""; readonly HashSet<ulong> _met = new();
    ItemNode? Pocket => Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp);
    public override void Tick(float ft) { float dt = ft / 70f; _t += dt; Screen(dt); if (_t > 1 && !_placed && !Annex.PhotoMode) { _placed = true; Hide(); } }

    /// <summary>The photograph, beside some papers in an office of the Entrance Zone: by the map's seed.</summary>
    void Hide()
    {
        if (!A.InGrid) return; var papers = A.Facility.Items.Where(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && !i.Data.Hidden && i.Data.TempName == "paper" && A.Facility.RoomAt(i.GlobalPosition) is { } r && r.Template.Name.Contains("office", StringComparison.OrdinalIgnoreCase)).OrderBy(i => i.Data.Id).ToList();
        if (papers.Count == 0) papers = A.Facility.Items.Where(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && !i.Data.Hidden && i.Data.TempName == "paper" && A.Facility.RoomAt(i.GlobalPosition) is { Zone: 2 }).OrderBy(i => i.Data.Id).ToList(); if (papers.Count == 0) { GD.Print("[168] no office for the photograph"); return; }
        var by = papers[Math.Abs((A.Facility.Layout?.Seed ?? "").Aggregate(168, (h, c) => h * 31 + c)) % papers.Count]; var at = by.GlobalPosition + new Vector3(0.1f, 0.06f, 0.05f); A.Facility.SpawnItem("Class Photograph", Pic, at.X / K, at.Y / K, -at.Z / K); GD.Print($"[168] photograph in {A.Facility.RoomAt(at)?.Template.Name} at {at:0.0}");
    }

    public override void PlayerTick(float ft)
    {
        if (Pocket is not { } it || Player.KillTimer < 0) return; float dt = ft / 70f; _cd -= dt; _behindCd -= dt;
        if (_sum > 0 && (_sum -= dt) <= 0) { _sum = -1; Type(36); _cd = 20; }
        if (_ericN > 0 && (_ericT -= dt) < 0) { Type(9 + 4 - _ericN); _ericN--; _ericT = 6.5f; _cd = 40; }
        if ((_think -= dt) > 0) return; _think = 1; if (_ericN > 0) return;
        var at = Player.GlobalPosition; bool lit = AnnexWorld.Mains(A, at) || AnnexUvLamp.On(at) > 0; var room = A.Facility.RoomAt(at)?.Template.Name.ToLowerInvariant() ?? ""; bool window = PlayerInside || room.StartsWith("gate") || room.StartsWith("exit"); float was = _dark;
        if (window) { if (_dark > Sulk) Type(8); _dark = 0; _sulked = false; } else _dark = Mathf.Clamp(_dark + (lit ? -2 : _eric ? 0 : 1), 0, Jump + 5);
        if (!_eric && Inv.Slots.Any(s => s?.Data.TempName == Pic) || !_eric && Inv.WorldItems.Any(w => w.Data.TempName == Pic && !w.Data.Picked && w.GlobalPosition.DistanceTo(at) < 2.2f)) { _eric = true; _dark = 0; _ericN = 4; _ericT = 0; if (Log) GD.Print("[168] Eric"); return; }
        if (was < 20 && _dark >= 20) { Type(3); _cd = 18; return; } if (was < Sulk && _dark >= Sulk) { Type(5); _sulked = true; _cd = 25; return; } if (_sulked && _dark < 5) { _sulked = false; Type(7); _cd = 20; return; }
        if (_dark >= Jump) { Leap(it); return; }
        bool cross = _dark > Lies, sulk = _dark > Sulk; if (_behindCd <= 0) { bool real = Behind(); if (real && Rng.NextDouble() < (_eric ? 0.9 : 0.55)) { _behindCd = 22; _cd = 12; Type(cross && Rng.Next(2) == 0 ? 1 : 0); return; } if (!real && !_eric && Rng.NextDouble() < (cross ? 1 / 50.0 : sulk ? 1 / 200.0 : 1 / 700.0)) { _behindCd = 30; _cd = 15; Type(0); return; } }
        if (_cd > 0) return; if (sulk && !cross) return; if (cross) { if (Rng.Next(14) == 0) { Type(30 + Rng.Next(4)); _cd = 35; } return; }
        if (Remark(room) is { } line) { Type(line); _cd = Rnd(35, 70); }
    }
    /// <summary>Something that means harm, near and not in front of you.</summary>
    bool Behind()
    {
        var eye = Player.Camera.GlobalPosition; var look = (-Player.Camera.GlobalBasis.Z) with { Y = 0 }; look = look.Normalized(); float far = _eric ? 16 : 11; bool At(Vector3 p) { var d = p - eye; if (Mathf.Abs(d.Y) > 3) return false; d.Y = 0; float l = d.Length(); return l < far && l > 0.6f && look.Dot(d / l) < 0.1f; }
        foreach (var m in AnnexVoid.Monsters(A)) if (GodotObject.IsInstanceValid(m) && m.Visible && !AnnexVoid.Holds(m) && At(m.GlobalPosition)) return true; foreach (var t in NpcHuman.AnnexThreats) if (t.Hostile && t.IsActive && At(t.Node.GlobalPosition)) return true; return false;
    }
    int? Remark(string room)
    {
        var eye = Player.Camera.GlobalPosition; var look = -Player.Camera.GlobalBasis.Z; bool Sees(Vector3 p, float far) { var d = p - eye; float l = d.Length(); return l < far && look.Dot(d / l) > 0.8f && AnnexWorld.Clear(A, eye, p); }
        foreach (var m in AnnexVoid.Monsters(A)) if (GodotObject.IsInstanceValid(m) && m.Visible && Sees(m.GlobalPosition + Vector3.Up * 0.6f, 18)) return _met.Add(m.GetInstanceId()) ? 21 : Rng.Next(3) == 0 ? 22 : null;
        if (Player.Bloodloss > 15 && Rng.Next(3) == 0) return 24; foreach (var h in NpcHuman.All) { if (!GodotObject.IsInstanceValid(h) || h.At.DistanceSquaredTo(eye) > 64 || _met.Contains(h.GetInstanceId()) || !Sees(h.At + Vector3.Up * 0.3f, 8)) continue; _met.Add(h.GetInstanceId()); if (h.IsDead) return 23; if (h.HasGun) return 25; }
        if (room != "" && room != _room) { _room = room; if (Rng.Next(2) == 0) return room.Contains("office") ? 27 : room.Contains("tram") ? 28 : room.Contains("checkpoint") || room.Contains("sl") ? 26 : room.Contains("storage") || room.Contains("tunnel") ? 29 : null; }
        return Rng.Next(25) == 0 ? _eric ? 12 : 13 + Rng.Next(8) : null;
    }
    /// <summary>It has had enough: out of the pocket, on to the floor.</summary>
    void Leap(ItemNode it) { _dark = Sulk - 10; _sulked = true; Type(2); _full = Lines[2]; Inv.DropItem(it); Sfx.Play3D(Player, AnnexMesh.AssetPath("clatter168.wav"), 12); Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 5); Say("SCP-168 throws itself out of your pocket and clatters across the floor. Its screen reads: " + Lines[2], 9); if (Log) GD.Print("[168] leapt"); }

    // ---------------------------------------------------------------- talking

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp) return false; if (_sum > 0) { Say("The screen is blank. It's thinking.", 3); return true; } if (_dark > Sulk && !_eric) { Type(Rng.Next(2) == 0 ? 5 : 6); return true; } if (_talks >= 14) { Type(38); if (Rng.Next(6) == 0) _talks = 8; return true; }
        var o = new List<string> { "What can you see?", "Who is Eric?", "What time is it?", "What is 2 + 2?", "What is 264 / 8?", "Do you know this keypad's code?", "That's all." }; A.Ui.ShowDialog("SCP-168", _eric ? "HELLO. I HAVE THE PHOTO WHERE I CAN SEE IT." : _talks == 0 ? "WHAT TIME IS IT?" : "YES?", o.ToArray(), k =>
        {
            _talks++; _cd = 20; switch (k)
            {
                case 0: Type(Behind() ? 0 : AnnexVoid.Monsters(A).Any(m => GodotObject.IsInstanceValid(m) && m.Visible && m.GlobalPosition.DistanceTo(Player.GlobalPosition) < 14) ? 22 : 19); break;
                case 1: A.Ui.ShowDialog("SCP-168", _eric ? "ERIC WAS NICE. SECOND ROW. HE WILL BE TALL NOW." : "ERIC WAS NICE. I LIKED ERIC. WHERE HAS HE GONE? I HOPE HE REMEMBERS TO COME BACK FOR ME.", new[] { "I'm sure he does." }, null); break;
                case 2: { var n = DateTime.Now; Type(-1, n.Hour * 60 + n.Minute); break; }
                case 3: Type(34); break; case 4: Type(35); _sum = 12; break; case 5: Type(37); break; default: if (k >= 0) { _talks--; Type(39); } break;
            }
        }); return true;
    }
    public override bool UseItem(ItemNode it) { if (it.Data.TempName != Pic) return false; Say(Pocket != null ? "Twenty-four children in a field, squinting. Somebody has drawn a ring round a boy in a red sweater. SCP-168 has gone very quiet." : "Twenty-four children in a field, squinting. Somebody has drawn a ring round a boy in a red sweater. On the back: Eric, 8.", 7); return true; }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("168")] = Live.Of(_dark, _eric, _placed, _talks);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "168", 4, out var s)) return; _dark = s.F(0); _eric = s.B(1); _placed = s.B(2); _talks = s.I(3); }
    public override string Describe() => $"dark {_dark:0} eric {_eric} says '{_full}' shown '{_shown}' cd {_cd:0} behind {Behind()} pocket {Pocket != null} mains {AnnexWorld.Mains(A, Player.GlobalPosition)} | {Messages.Text}";
    int _tst; public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 168 {arg}: {s}"); _tst++; if (_tst == 1) { if (Pocket == null) Inv.PickItem(Item("SCP-168", Temp, PlayerLocal)); Inv.SelectedItem = Pocket; _cd = 0; }
        switch (arg)
        {
            case "dark": if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, -1.4f)), 0); _dark = 18; } else if (Pocket != null) _dark += 6; if (_tst % 3 == 0) P(Describe()); break;
            case "eric": if (_tst == 2) Inv.PickItem(Item("Class Photograph", Pic, PlayerLocal)); if (_tst % 3 == 0) P(Describe()); break;
            case "sum": if (_tst == 1) { Type(35); _sum = 12; } if (_tst % 3 == 0) P(Describe()); break;
            case "behind": if (_tst == 2) { AnnexVoid.TestMonster(A, Player, Player.GlobalPosition + (Player.Camera.GlobalBasis.Z with { Y = 0 }).Normalized() * 5); } if (_tst % 3 == 0) P(Describe()); break;
            case "talk": if (_tst == 2) HeldClick(Pocket!); if (_tst == 4) P("dialog open " + A.Ui.DialogOpen); break;
            case "say": if (_tst % 6 == 1) Type(Rng.Next(Lines.Length)); if (_tst % 6 == 5) P(Describe()); break;
        }
    }

    const string DocText = "Item #: SCP-168\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-168 stays in observation room 221-D, propped open as far as its case allows, facing the window. The shutters are to be left open. The door is locked; ask for the key. It is not to be used as a calculator. **Talk to it. One hour a day at the most, no exceptions.**\n\nDescription: SCP-168 is a Hewlett-Packard HP-28C, found on a desk in a school that was about to be pulled down. Somebody has cut the name \"Eric\" into the inside of its battery cover.\n\nAsked for 6 / 3, its screen went blank for three and a half minutes. Then it wrote: WHAT TIME IS IT?\n\nIt can see and hear. It types only capitals, full stops, commas and question marks. It dislikes the dark, and has turned a table over because of it. It is not as good at sums as it should be.\n\nNote: there is no window in 221-D. There is a painting of one. **Nobody is to tell it.**\n\n— original article: A Fat Ghost (CC BY-SA 3.0)";
    const string Interview = "INTERVIEW E-12 (shortened)\n\nDr. Howard: How long have you been alive?\nSCP-168: WHAT IS ALIVE?\nDr. Howard: Being able to think.\nSCP-168: OH.\n(two minutes)\nSCP-168: 12 YEARS 3 MONTHS 12 DAYS 8 MINUTES 32 SECONDS\nDr. Howard: Why did that take so long?\nSCP-168: NO ONES EVER ASKED\n\nDr. Howard: Who is Eric?\nSCP-168: ERIC WAS NICE. WHERE HAS HE GONE?\nDr. Howard: I don't know.\nSCP-168: WHAT A FORGETFUL BOY.\n\nNote, later: the school's papers went to the offices upstairs, with everything else out of the building. There was a class photograph. If anybody comes across it, PLEASE bring it down.   H.";
}
