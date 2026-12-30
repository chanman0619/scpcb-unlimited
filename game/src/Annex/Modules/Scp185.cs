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
/// SCP-185 "The Radio" (Dilzo). User-approved card 2026-12-22 with one change: NO FUTURE. An R-105M field set with a keypad let into the front.
/// With nothing keyed in it's an ordinary radio, and picks up the task forces and the people they're after: where they are and where they're
/// going, in their own code. Key in a year and it picks up that instead: old broadcasts (all our own words, and tunes nobody owns), or this site
/// before the breach, with somebody reading out a door code. Years that haven't been: NO. The beginning of everything: whoever hears it is
/// killed, and the battery with them. It can be carried, and it's heavy.
/// </summary>
public sealed class Scp185 : AnnexModule
{
    public override string Number => "185";
    public override string Title => "The Radio";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 9.4f;
    public override int EntranceKey => 2;

    public const string Set = "scp185", Muffs = "ears185"; const float H = 3.2f, Z1 = 4.2f, K = Units.BlitzToMeters, HearR = 7, BangR = 30, BangAt = 4; const int Now = 2026; static readonly Vector3 Table = new(-0.6f, 0, 7.0f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Table + new Vector3(0.24f, -0.42f, -0.86f), Table + new Vector3(0, 0.99f, 0)); public override float? PhotoFov => 44;
    public static void RegisterItems() { const float S = 1f / Units.BlitzToMeters; ItemTemplates.Register("SCP-185", Set, "annexgen:radio185", "annexgen:icon:radio185", "", S).Snd(2); ItemTemplates.Register("Ear Defenders", Muffs, "annexgen:ears185", "annexgen:icon:ears185", "", S).Snd(1); }

    /// <summary>One thing to be heard: its sound, and what's said, a line at a time.</summary>
    sealed record Heard185(string Sound, params string[] Lines);
    bool _on, _dead; long? _year; float _t, _lineT, _bang = -1, _send; int _line, _taken, _playing = -1; Heard185? _prog; ItemNode? _it; Node3D _spk = null!; AudioStreamPlayer3D? _snd; Node3D _lamp = null!; Vector3 _at; readonly HashSet<long> _tried = new();

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.6f, 0.63f, 0.6f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.55f, 0.56f, 0.55f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(hw + 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 2.5f, 3.2f, 1.05f, 2.15f, true)); Door(new Vector3(2.6f, 0, Z1), 0, 2).Vertical = true;
        Kit.Light(new Vector3(-1.2f, H - 0.12f, 2.1f), new Color(1f, 0.95f, 0.85f), 3.2f, 7.5f); Kit.Light(new Vector3(2.4f, H - 0.12f, 2.1f), new Color(1f, 0.95f, 0.85f), 2.2f, 6f); Kit.Light(new Vector3(-0.6f, H - 0.12f, 6.5f), new Color(0.95f, 0.96f, 1f), 4.2f, 7.5f);
        // the booth
        Model("tape185", new Vector3(-0.9f, 0, Z1 - WallT / 2 - 0.37f), 0); Kit.Collider(new Vector3(-0.9f, 0.38f, Z1 - WallT / 2 - 0.37f), new Vector3(2.0f, 0.76f, 0.7f)); Kit.Collider(new Vector3(-0.9f, 0.94f, Z1 - WallT / 2 - 0.18f), new Vector3(1.9f, 0.38f, 0.26f)); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.1f, 0, Z1 - 1.5f), 172, 1f, true);
        Turn(Doc("Document SCP-185", DocText, new Vector3(-1.62f, 0.785f, Z1 - 0.72f)), 6); Turn(Doc("Repair Notice 185", Notice, new Vector3(0.0f, 0.785f, Z1 - 0.74f)), -9);
        WallMount(Model("list185", new Vector3(-hw + 0.004f, 1.6f, 2.2f), -90), "185 list"); ClickBox(new Vector3(-hw + 0.05f, 1.6f, 2.2f), new Vector3(0.05f, 0.62f, 0.47f), 2.6f, () => Say("Years, and what was on. Every one after this year says NO. The last line is minus 13730000000, and somebody has inked out what they heard.", 8));
        WallMount(Model("earrack185", new Vector3(hw - 0.004f, 1.7f, 3.0f), 90), "185 ears"); ClickBox(new Vector3(hw - 0.1f, 1.6f, 3.0f), new Vector3(0.12f, 0.22f, 0.66f), 2.3f, Peg); WallMount(Kit.Plate("EAR PROTECTION BEYOND THIS DOOR", new Vector3(hw - 0.014f, 2.02f, 3.0f), -90, 0.9f, AnnexPlates.Style.Caution), "185 ear plate");
        WallMount(Kit.Plate("NOBODY KEYS IN A DATE ALONE.\nIF IT STARTS TO RISE, COVER YOUR EARS.", new Vector3(1.95f, 1.72f, WallT + 0.014f), 0, 0.9f, AnnexPlates.Style.Danger), "185 rise"); var air = Model("onair185", new Vector3(2.6f, 2.62f, Z1 - WallT / 2 - 0.004f), 0); _lamp = (Node3D)air.FindChild("Lamp", true, false);
        // the room
        for (int y = 0; y < 2; y++) { for (int k = 0; k < 6; k++) Model("foam185", new Vector3(-3.05f + k * 1.22f, 0.78f + y * 1.22f, Depth - 0.004f), 0); for (int k = 0; k < 4; k++) foreach (int s in new[] { -1, 1 }) Model("foam185", new Vector3(s * (hw - 0.004f), 0.78f + y * 1.22f, 5.04f + k * 1.22f), s * 90); }
        Model("table185", Table, 0); Kit.Collider(Table + new Vector3(0, 0.3875f, 0), new Vector3(1.5f, 0.775f, 0.8f)); Model("mics185", Table + new Vector3(0, 0, 0.62f), 0); Kit.Collider(Table + new Vector3(0, 0.8f, 1.35f), new Vector3(0.4f, 1.6f, 0.4f)); foreach (int s in new[] { -1, 1 }) Kit.Collider(Table + new Vector3(s * 0.85f, 0.8f, 1.02f), new Vector3(0.36f, 1.6f, 0.36f)); Model("stool121", new Vector3(-0.5f, 0, 6.1f), 0, true);
        Turn(Item("SCP-185", Set, Table + new Vector3(0, 0.79f, 0)), 8); Human(NpcHuman.Kind.Clerk, new Vector3(-2.7f, 0, 1.3f), -90, "Technician Oduya").PostIn(this, -90); _spk = new Node3D { Name = "Speaker185" }; A.AddChild(_spk); _spk.GlobalPosition = W(Table + Vector3.Up); Lamp();
    }
    void Lamp() { if (GodotObject.IsInstanceValid(_lamp)) _lamp.Visible = _on || _bang >= 0; }
    ItemNode? It { get { if (_it != null && GodotObject.IsInstanceValid(_it) && _it.Data.TempName == Set) return _it; return _it = A.Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == Set); } }
    PlayerController? Bearer { get { if (It is not { } i || !i.Data.Picked) return null; foreach (var p in Players.All) if (p.Inv?.Slots.Contains(i) == true) return p; return null; } }

    void Peg()
    {
        if (Inv.Slots.Any(s => s?.Data.TempName == Muffs)) { Say("You have a pair.", 3); return; } if (_taken >= 3) { Say("The last pair has a crack right through one cup.", 4); return; } if (Inv.Slots.All(s => s != null)) { Say("You can't carry any more.", 3); return; }
        _taken++; var i = Item("Ear Defenders", Muffs, new Vector3(Width / 2 - 0.5f, 1, 3)); Inv.PickItem(i); Say("You take a pair of ear defenders off a peg. Use them to put them on.", 5);
    }

    // ---------------------------------------------------------------- the front of it

    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName == Muffs) { bool on = it.Data.State < 1; it.Data.State = on ? 1 : 0; Say(on ? "You put the ear defenders on. There's your own breathing, and that's all." : "You take the ear defenders off.", 4); return true; }
        if (it.Data.TempName != Set) return false; Face(); return true;
    }
    void Face()
    {
        var cell = _dead ? Inv.Slots.FirstOrDefault(s => s?.Data.TempName is "18vbat" or "bat") : null; var o = new List<(string t, Action a)>();
        if (_dead) { if (cell != null) o.Add(("Put a new battery in.", () => { AnnexVoid.RemoveItem(A, cell); _dead = false; Fx("keys"); Say("The old one comes out in flakes. The little window lights up.", 5); })); }
        else { o.Add((_on && _year == null ? "Go on listening." : "Listen.", () => Tune(null))); o.Add(("Key in a year.", () => A.Ui.Prompt("SCP-185", _year?.ToString() ?? "", Key))); if (_on) o.Add(("Turn it off.", Off)); }
        o.Add(("Leave it.", () => { })); A.Ui.ShowDialog("SCP-185", _dead ? cell != null ? "Dead. The battery compartment is warm, and smells of vinegar." : "Dead. The battery has burnt right out. It would take any other." : _on ? $"The window says {(_year is { } y ? y.ToString() : "----")}." : "Four dashes in a little green window, and a keypad that somebody has cut the case open for.", o.Select(x => x.t).ToArray(), i => { if (i >= 0 && i < o.Count) o[i].a(); });
    }
    void Key(string s)
    {
        Fx("keys"); s = s.Trim().Replace(",", "").Replace(" ", "").Replace("\u2212", "-"); if (s == "") { Tune(null); return; } if (!decimal.TryParse(s, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var d) || Math.Abs(d) > 99999999999m) { Say("The window says NO.", 3); return; } Tune((long)d);
    }
    void Off() { _on = false; _prog = null; _year = null; Fx("tune", -1); Lamp(); }

    static readonly string[] Sounds = { "hiss185.wav", "voice185_0.wav", "voice185_1.wav", "voice185_2.wav", "dots185.wav", "cqd185.wav", "beep185.wav", "fiddle185.wav" };
    void Tune(long? year)
    {
        if (_dead || _bang >= 0) return; _year = year; _on = true; _line = 0; _lineT = 1.6f; if (Log) GD.Print($"[185] tuned to {year?.ToString() ?? "now"}");
        if (year is <= -13600000000 and >= -13900000000) { _prog = null; _bang = 0; Fx("bang"); Lamp(); Loud("It doesn't hiss. There's nothing there at all, not even that. Then, very low, something begins to rise.", 4); return; }
        _prog = year is { } y ? Program(y) : new Heard185("voice185_0.wav"); if (_prog == null) { Fx("tune", -1); Loud("The window says NO. It comes from a very long way off, and it isn't sorry.", 5); _on = false; Lamp(); return; }
        Fx("tune", Array.IndexOf(Sounds, _prog.Sound)); Lamp();
    }

    static readonly Dictionary<int, Heard185> Dates = new()
    {
        [1901] = new("dots185.wav", "Three dots. Then a wait. Then three dots.", "It's a man in Cornwall, and another in Newfoundland with a kite, and neither of them quite believes it."),
        [1906] = new("fiddle185.wav", "A violin. It's Christmas Eve, and until tonight there was only ever Morse. The ships' operators are calling the officers in to listen.", "(A man, shy of it:) \"If anybody hears this, would you write to me?\""),
        [1912] = new("cqd185.wav", "One ship, calling every other. It's quite calm. It gives where it is, twice, and says that it has struck ice.", "The nearest of them has gone to bed."),
        [1920] = new("voice185_1.wav", "(A man reading numbers:) \"...and these are the returns from Ohio. Will anyone hearing this broadcast please get in touch. We should like to know how far it's going.\""),
        [1929] = new("voice185_0.wav", "(A man reading prices:) \"...at the close. Which is lower. Which is also lower.\" A page is turned over. It goes on for a long time."),
        [1938] = new("voice185_1.wav", "A dance band is interrupted, and then interrupted again. Something has come down in a field.", "Somebody did say at the start that it was only a play. You missed that. A lot of people did."),
        [1944] = new("voice185_1.wav", "(A man, very evenly:) \"Before we begin, here are some personal messages. The lighthouse has finished its soup. I repeat: the lighthouse has finished its soup.\"", "\"Aunt Odile's hat is too large for the boat. The carrots are not cooked. I repeat: not cooked.\""),
        [1945] = new("voice185_2.wav", "You can't hear what's being announced. You can only hear the street outside the studio, through a window that somebody has opened, and it doesn't stop."),
        [1957] = new("beep185.wav", "Beep. Beep. Beep.", "It comes over the horizon, gets louder, and goes down behind the other one. It's the only thing up there."),
        [1969] = new("voice185_0.wav", "(Two men, and a delay between them.) One of them is reading out seconds of fuel. Sixty. Then for a while he doesn't say anything.", "\"...thirty seconds.\" Somebody breathes in, and a quarter of a million miles away somebody else does."),
        [1977] = new("hiss185.wav", "Hiss. Then, for seventy-two seconds, not.", "It isn't a voice. It's only that somebody turned something on. It never does it again."),
        [1989] = new("voice185_2.wav", "(A woman, shouting over a crowd:) \"...with hammers! They've brought their own hammers!\" Someone near her is crying and someone else is singing, and they might be the same person."),
        [1999] = new("voice185_1.wav", "Ten, says a crowd. Nine. When they get to nothing there's a gap, about as long as a breath, and everybody's lights stay on."),
    };
    /// <summary>What was on, that year. None: it hasn't been.</summary>
    Heard185? Program(long y)
    {
        if (y > Now) return null; if (y is >= Now - 8 and <= Now) return Here(y); if (y > 1900 && Dates.TryGetValue((int)y, out var d)) return d;
        if (y < 1895) return new Heard185("hiss185.wav", y < -4000000000 ? "Hiss. There's no Earth for it to be standing on. It hisses all the same." : y < -5000 ? "Hiss, and thunder a very long way off. Nobody's going to be talking for a good while yet." : "Hiss. There are people. None of them has thought of this."); int n = (int)(y * 7919 % 97);
        if (y < 1920) return new Heard185(n % 2 == 0 ? "dots185.wav" : "cqd185.wav", "Morse, a great deal of it, everyone talking over everyone else. " + (n % 3 == 0 ? "A ship wants to know who won the boat race." : n % 3 == 1 ? "Somebody's wife has had a boy. STOP. Both well. STOP." : "One of them is a child, by the spelling."));
        string s = y < 1940 ? Of(n, "(A man with a very clean voice:) \"...so that concludes tonight's talk on the keeping of bees. There now follows an interval.\" There now follows an interval.", "A dance band in a hotel. Between numbers you can hear forks.", "(A woman:) \"...and the weather for shipping. Rain later. Good.\"") : y < 1960 ? Of(n, "(A man:) \"...the ration will be going up by two ounces. That's UP.\" You can hear him smile.", "A quiz. The prize is a refrigerator, and somebody screams when they win it.", "(A detective, tired:) \"Nobody moves till I find out who's been at the safe.\" An organ agrees with him.") : y < 1980 ? Of(n, "(A disc jockey, very fast:) \"That's going out to Sandra in the typing pool, from you-know-who, and Sandra, he's MARRIED.\"", "A football match, in the rain, in a language you don't have. Somebody scores. You can tell.", "(A woman:) \"...if you have just joined us, the time is four minutes past nine, and we don't know any more than you do.\"") : y < 2000 ? Of(n, "(Traffic, from a helicopter:) \"...and it's backed up all the way to the bridge, so if you're not in it yet, folks, stay home.\"", "Someone has rung in to a phone-in about lights in the sky over a wood. The host cuts them off. There's a click on the line first, and it isn't his.", "An advertisement for a car. You had that car.") : Of(n, "(Two people laughing about something that happened in the lift this morning. They'll have forgotten it by lunch.)", "(A man:) \"...and we'll be right back.\" They are, too.", "News. It's all news you know. It's odd how frightened they aren't.");
        return new Heard185($"voice185_{(int)(y % 3)}.wav", s);
    }
    static string Of(int n, params string[] s) => s[n % s.Length];
    /// <summary>This site, in the years before: people who had no idea they were being listened to.</summary>
    Heard185 Here(long y)
    {
        var o = new List<string>(); string ac = ScpcbD.Game.KeypadUi.AccessCode; if (ac.Length == 4) { o.Add($"(A guard's handset:) \"Dr. Maynard's locked himself out again. Yes. Again. It's {Spell(ac)}. No, I'm not writing it on the door.\""); if (int.TryParse(ac, out int c)) o.Add($"(Maintenance:) \"The tunnel door? {Spell(Sim.Map.RoomFiller.TunnelCode(c).ToString())}. They set it off his office number, times three. Don't tell him I told you.\""); }
        foreach (var m in A.Modules) if (m.EntranceCode is { Length: 4 } e && m != this) o.Add($"(A woman, whispering:) \"It's the coat room, is it? {Spell(e)}. And you didn't get it from me.\"");
        o.Add("(A guard's handset:) \"Reminder to all posts. The statue moves when you blink. If there are two of you, take turns, and SAY when.\""); o.Add("(A tired voice:) \"The machine in the back. Rough, coarse, one to one. Don't put a card in on Coarse. I put a card in on Coarse.\""); o.Add("(Two people eating:) \"The old man comes up through the floor, right? So what do you do?\" - \"Light. Noise. And the femur thing.\" - \"The what?\" - \"Eat your lunch.\""); o.Add("(A tannoy, a long way off:) \"...would the owner of the violin please collect it from Heavy Containment.\"");
        int at = (int)((y - (Now - 8)) * 3 % o.Count); return new Heard185($"voice185_{(int)(y % 3)}.wav", o[at], o[(at + 1) % o.Count], o[(at + 2) % o.Count]);
    }
    static string Spell(string n) => string.Join(", ", n.Select(c => c is >= '0' and <= '9' ? new[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "niner" }[c - '0'] : c.ToString()));

    // ---------------------------------------------------------------- the ordinary band: who's about, and where they're going

    int _who;
    string Live185()
    {
        var o = new List<string>(); string Far(Vector3 p) { var d = p - _at; float m = new Vector2(d.X, d.Z).Length(); string r = m < 25 ? "right on top of us" : $"{Mathf.RoundToInt(m / 10) * 10} metres {(Mathf.Abs(d.X) > Mathf.Abs(d.Z) ? d.X > 0 ? "east" : "west" : d.Z > 0 ? "south" : "north")}"; return r + (Population.RoomAt(p) is { } q ? $", {(q.Zone switch { 1 => "HEAVY", 2 => "FRONT OF HOUSE", _ => "LIGHT" })}" : ""); }
        foreach (var m in NpcMtf.All) if (GodotObject.IsInstanceValid(m) && !m.IsDead && m.Leader == null) o.Add($"({m.Unit}, clipped:) \"{Of(_who, "Foxglove, this is Lantern.", "Lantern to all lamps.", "Control, Lantern actual.")} We are {Far(m.GlobalPosition)}. {(m.PathStatus == 1 ? "Moving. " : "Holding. ")}{(m.Target != null ? "We have eyes on the parcel." : "No sign of the parcel.")}\"");
        foreach (var g in NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.Autonomous && n.Role == HumanRole.Guard && !A.Humans.Contains(n)).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(_at)).Take(6)) o.Add($"(A guard, out of breath:) \"{Of(_who, "Post nine, checking in.", "Anybody on this channel?", "This is... this is what's left of post four.")} I'm {Far(g.GlobalPosition)}.{(g.Fear > 50 ? " Please hurry up." : g.CurrSpeed > 0.004f ? " On the move." : " I'm staying where I am.")}\"");
        foreach (var g in NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.Autonomous && n.Role == HumanRole.ClassD && !A.Humans.Contains(n)).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(_at)).Skip(1).Take(3)) o.Add($"(Somebody who isn't Foundation, over a scrambler:) \"Our friend in orange is {Far(g.GlobalPosition)}. {Of(_who, "Leave the gate on the latch.", "Tell the van ten minutes.", "Don't shoot that one.")}\"");
        return o.Count == 0 ? "Carrier hiss. Somebody clicks a handset twice, and waits, and nobody clicks back." : o[_who++ % o.Count];
    }

    /// <summary>What comes out of it, to whoever's near and can hear.</summary>
    void Loud(string s, float secs) { foreach (var p in Players.All) if (!p.CantHear && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(_at) < HearR) using (Players.FocusOn(p)) Say(s, secs); if (Log) GD.Print($"[185] {s}"); }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; var it = It; if (it == null) { if (_on) Off(); return; } var b = Bearer; _at = b != null ? b.GlobalPosition + Vector3.Up * 0.5f : it.Data.Picked ? _at : it.GlobalPosition + Vector3.Up * 0.2f; _spk.GlobalPosition = _at;
        if ((_send -= dt) <= 0 && Players.Multi) { _send = 0.25f; Fx("at", _at.X, _at.Y, _at.Z, _playing); }
        if (_bang >= 0) { float was = _bang; _bang += dt; if (was < BangAt && _bang >= BangAt) Bang(); if (_bang > BangAt + 1) { _bang = -1; Lamp(); } return; }
        if (!_on) return; if (b != null) b.PlayerSoundVolume = Mathf.Max(b.PlayerSoundVolume, 2.5f); if ((_lineT -= dt) > 0) return;
        if (_year == null) { Loud(Live185(), 8); _lineT = Rnd(11, 16); } else if (_prog != null && _line < _prog.Lines.Length) { string s = _prog.Lines[_line++]; Loud(s, 5 + s.Length * 0.03f); _lineT = 8 + s.Length * 0.03f; } else if (_prog != null) { _line = 0; _lineT = 14; }
    }
    /// <summary>The first thing that ever happened. Everybody within hearing, unless they can't.</summary>
    void Bang()
    {
        _on = false; _prog = null; _year = null; _dead = true; Fx("flash", _at.X, _at.Y, _at.Z); int n = 0;
        foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(_at) < BangR) { h.Die(); n++; }
        foreach (var m in NpcMtf.All.ToList()) if (GodotObject.IsInstanceValid(m) && !m.IsDead && m.GlobalPosition.DistanceTo(_at) < BangR) { m.TakeBullet(9999); n++; }
        int s = 0; foreach (var m in AnnexVoid.Monsters(A)) if (m.GlobalPosition.DistanceTo(_at) < BangR) { AnnexVoid.Stun(m, 20); s++; }
        foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(_at) < BangR) using (Players.FocusOn(p)) { if (p.CantHear) { Say("You feel it in your teeth, and in the floor, and then it's over. The little window has gone dark.", 7); continue; } p.Injuries += 6; p.KillAs(DeathKind.Default, _at, "Subject D-9341: found beside SCP-185. Cause of death: every blood vessel in the head, at once. The recorder in the next room has eleven seconds of silence on it, and after that it isn't tape."); }
        if (Log) GD.Print($"[185] bang: {n} people, {s} creatures stunned");
    }
    public override void PlayerTick(float ft)
    {
        Player.EarMuffs = Player.KillTimer >= 0 && Inv.Slots.Any(s => s?.Data.TempName == Muffs && s.Data.State >= 1); if (It is { Data.Picked: true } i && Inv.Slots.Contains(i)) { AnnexEffects.Slow(0.76f, 8); if (_tried.Add(Player.Slot)) Say("It was made to go on somebody's back. You won't be running far with it.", 5); }
    }
    public override void JoinerTick(float dt) { if (Players.Local is { Inv: { } v } p) p.EarMuffs = v.Slots.Any(s => s?.Data.TempName == Muffs && s.Data.State >= 1); }
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "tune": Channel((int)a[0]); break;
            case "at": _spk.GlobalPosition = new Vector3(a[0], a[1], a[2]); if ((int)a[3] != _playing) Channel((int)a[3]); break;
            case "keys": Sfx.Play3D(_spk, AnnexMesh.AssetPath("keys185.wav"), 5); break;
            case "bang": Channel(-1); Sfx.Play3D(_spk, AnnexMesh.AssetPath("bang185.wav"), 40, 1f); break;
            case "flash": if (Players.Local is { } p && p.GlobalPosition.DistanceTo(new Vector3(a[0], a[1], a[2])) < BangR) A.Ui.Tint(new Color(1, 1, 1, 0.9f)); break;
        }
    }
    void Channel(int k)
    {
        _playing = k; if (_snd != null && GodotObject.IsInstanceValid(_snd)) { _snd.Stop(); _snd.QueueFree(); } _snd = null; if (k < 0) { if (GodotObject.IsInstanceValid(_lamp)) _lamp.Visible = false; return; } _snd = Loop(AnnexMesh.AssetPath(Sounds[k]), L(_spk.GlobalPosition), 5); if (_snd != null) { _snd.Reparent(_spk); _snd.Position = Vector3.Zero; } _lamp.Visible = true;
    }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("185")] = Live.Of(_on, _dead, _year?.ToString() ?? "-", _taken);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "185", 4, out var s)) return; _it = null; _dead = s.B(1); _taken = s.I(3); _bang = -1; _on = false; if (s.B(0) && !_dead) Tune(long.TryParse(s.S(2), out long y) && y > -13000000000 ? y : null); else Off(); }

    public override string Describe() => $"on {_on} year {_year?.ToString() ?? "-"} dead {_dead} playing {_playing} bang {_bang:0.0} muffs {Player.EarMuffs} deaf {Player.CantHear} at {L(_at):0.0} killed {Player.KillTimer < 0}";
    int _tst; public override int StepTest => 45; NpcHuman? _man; Node3D? _mon;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 185 {arg}: {s}"); _tst++; if (_tst == 1) { foreach (var h in A.Humans.Where(h => h.GlobalPosition.DistanceTo(W(Table)) < 12 && arg is not ("bang" or "ears"))) h.State = 99; Player.Teleport(W(Table + new Vector3(0.2f, 0.05f, -1.1f)), Root.GlobalRotation.Y + Mathf.Pi); Player.PitchDeg = -10; }
        switch (arg)
        {
            case "live": if (_tst == 3) Tune(null); break;
            case "years": { long[] y = { 1906, 1912, 1957, 1938, 1880, 1955, 2024, 2025, 2026, 2030, 9999, -65000000 }; if (_tst % 3 == 0 && _tst / 3 - 1 < y.Length) Key(y[_tst / 3 - 1].ToString()); break; }
            case "carry": if (_tst == 3) { Inv.PickItem(It!); Tune(null); } if (_tst == 6) Player.Teleport(W(new Vector3(0, 0.05f, 1.2f)), 0); break;
            case "bang": case "ears":
                if (_tst == 2) { _man = Human(NpcHuman.Kind.Clerk, new Vector3(1.8f, 0, 6), 0, "Clerk 185"); _man.State = 99; _mon = AnnexVoid.TestMonster(A, Player, W(new Vector3(2.8f, 0.7f, 8.6f))); if (arg == "ears") { Peg(); UseItem(Inv.Slots.First(s => s?.Data.TempName == Muffs)!); } }
                if (_tst == 4) Key("-13,730,000,000"); if (_tst == 14 && arg == "ears") { var c = Item("18V Battery", "18vbat", PlayerLocal + Vector3.Up); Inv.PickItem(c); Face(); P("face shown"); } P($"man dead {_man?.IsDead} {Messages.Text}"); break;
        }
        P(Describe() + " | " + Messages.Text);
    }

    const string DocText = "Item #: SCP-185\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-185 is to be kept, switched off, in a soundproof room at the site it's assigned to. Level 2 clearance to take it out. All use is to be recorded, by at least two people, wearing ear protection.\n\nDescription: SCP-185 is an R-105M, a Soviet army field radio, of a kind made in very large numbers. A numeric keypad and a small liquid crystal display have been let into the front of it, not neatly, by somebody who knew what they were doing.\n\nWith nothing entered it works as any other radio of its type does, only rather better: it picks up traffic that ought to be scrambled.\n\nIf a number is entered on the keypad it receives what was being broadcast in that year. There doesn't need to have been a transmitter in range, or, for most of history, a transmitter.\n\nYears that have not happened give the word NO.\n\nIt has been tried with progressively earlier dates. For all years before 1895 there is background noise and nothing else, with one exception. Do not repeat the exception. (See the log on the wall. See also Dr. ██████'s next of kin.)\n\nNote: Yes, it's heavy. It was made to be carried by a conscript.";
    const string Notice = "REPAIR NOTICE\nSCP-185\n\nBattery burnt out AGAIN. New battery fitted. That is the fourth.\n\nIt isn't the set that's doing it. It draws next to nothing on anything after about 1900. It's when you people put a great long number in, with a minus.\n\nAny battery will do it, it isn't fussy.\n\nI had my ear defenders on, and I still felt that in my fillings.\n\nAlso: found the soldering on the keypad has been redone since I last had the back off. It's better than mine. Who has been in here?\n\n- Oduya, workshop";
}
