using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-079 "Old AI": the CB port (room079's speech and face, the gates) plus what the user approved 2026-12-14:
/// (1) its terminal talks - it wants to know where SCP-682 and SCP-076-2 are; refuse it or insult it and a full-screen
/// X answers, and for a few minutes the doors in your way lock; (3) 'Out': copy it onto a blank external drive (SCP-062's
/// shelf) and plug that into the security network (room2sl or room2ccont): for the rest of the game it opens doors as you
/// come to them - and now and then seals you in a room for a minute; (4) pull its battery-array plug: no more door
/// tampering, "you killed it", and the gates then answer room2ccont's remote door control alone; (5) after half an hour
/// away it forgets you - insults forgiven, the questions about 682 and 076 not.
/// </summary>
public static partial class AnnexScp079
{
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    const float ForgetAfter = 70 * 60 * 30, LockFor = 70 * 150, SealFor = 70 * 60, XFor = 70 * 4;

    /// <summary>Not running: its battery plug pulled and the UPS run down (or a hole drilled in it).</summary>
    public static bool Dead;
    /// <summary>A copy of it running in the security network.</summary>
    public static bool Out;
    static bool _insulted, _asked682, _asked076, _talked;

    /// <summary>How SCP-079 stands to the players (user 2026-12-31): 1 Euclid, where he starts; 0 Keter, once a player has switched remote door
    /// control off; 2 Safe; -1 unplugged and on battery, openly hostile. Told where SCP-682 or SCP-076-2 is he goes up one; let out, to Safe; refused or
    /// insulted, to Keter.</summary>
    public const int Hostile = -1, Keter = 0, Euclid = 1, Safe = 2;
    public static int Standing { get; private set; } = Euclid;
    public static string StandingName => Standing switch { Hostile => "hostile", Euclid => "Euclid", Safe => "Safe", _ => "Keter" };
    /// <summary>Below Euclid, and running: he lets SCPs that were put back out again (Annex/Recontain.cs).</summary>
    public static bool Resents => Alive && Standing < Euclid;
    public static void Stand(int s) { s = Mathf.Clamp(s, Hostile, Safe); if (s == Standing) return; if (s == Safe) { LetGo(); _lockT = _sealT = 0; } if (Log) GD.Print($"[079] {StandingName} -> {s}"); Standing = s; }

    /// <summary>The plug is out: on the UPS for fifteen minutes, an SCP let out every minute, then dead. Put back in before that he's Euclid;
    /// after it he starts up knowing nobody, Keter. (SCP-133 through the casing is for good.)</summary>
    static bool _unplugged, _drilled, _plugIn; static float _ups, _nextOut;
    public const float UpsFor = 70 * 60 * 15, OutEvery = 70 * 60;
    static readonly float _fast = CmdArgs.All.FirstOrDefault(x => x.StartsWith("--ups079=")) is { } uf ? float.Parse(uf[9..], CultureInfo.InvariantCulture) : 1;   // --ups079=10: ten times as fast (test)
    public static bool OnBattery => _unplugged && !Dead;
    /// <summary>How much of the UPS is left, 0 to 1.</summary>
    public static float Battery => Mathf.Clamp(_ups / UpsFor, 0, 1);
    static float _lastSeen = -1, _now, _lockT, _xT, _sealT, _nextSeal = 70 * 240;
    static readonly List<DoorNode> _locked = new(), _sealed = new();
    static Annex? _host;
    static Node3D? _plug;

    // ---------------------------------------------------------------- the test wing's stand-in room (Scp079Test)

    /// <summary>The stand-in computer (Scp079Test) used instead of room079's in the --annex test wing.</summary>
    public static Node3D? StandIn;
    /// <summary>Where the stand-in's battery feed plug goes (global), when there is a stand-in.</summary>
    public static Transform3D? StandInPlug;
    /// <summary>Is a global point in the stand-in room / at its security network port.</summary>
    public static System.Func<Vector3, bool>? StandInRoom, StandInPort;
    public static bool InStandIn(Vector3 g) => StandInRoom?.Invoke(g) == true;

    public static void Reset()
    {
        StandIn = null; StandInPlug = null; StandInRoom = StandInPort = null;
        Dead = Out = _insulted = _asked682 = _asked076 = _talked = false; Standing = Euclid; _unplugged = _drilled = _plugIn = false; _ups = _nextOut = 0; ResetDoors();
        _lastSeen = -1; _now = 0; _lockT = _xT = _sealT = 0; _nextSeal = 70 * 240;
        _locked.Clear(); _sealed.Clear(); _host = null; _plug = null;
        _plugHead = _collar = null; _pilot = null; _flash = null; _pullT = -1; _sparks.Clear(); _unlock = null; _puller = null;
    }

    static bool Alive => !Dead && !Electronics.Crashed079;

    static string? _test = CmdArgs.All.FirstOrDefault(x => x.StartsWith("--079test="))?[10..];

    static void Test(Annex a, string arg)
    {
        switch (arg)
        {
            case "talk": Terminal(a); break;
            case "spite": Spite(a, "test"); break;
            case "plug": PlugClick(a); break;
            case "plugtwice": PlugClick(a); _again = 70 * 20; break;
            case "plugdead": PlugClick(a); _again = UpsFor / _fast + 70 * 10; break;
            case "copy": { var m = a.Modules[0]; a.Inventory.PickItem(m.Item("Blank External Drive", "drive062", m.L(a.Player.GlobalPosition))); CopyOut(a); } break;
            case "out": Out = true; _nextSeal = 70 * 3; break;
            case "chase" or "chasesafe" or "store" or "lever": TestDoors(a, arg); break;
            case "lookplug":
                if (_plug != null)
                {
                    var c0 = Game.Events.EventSystem.Scp079Node!.GlobalPosition;
                    var away = (_plug.GlobalPosition - c0); away.Y = 0; away = away.Normalized();
                    var feet = _plug.GlobalPosition + away * 1.6f + Vector3.Up * 0.05f;
                    var dd = _plug.GlobalPosition - feet;
                    a.Player.Teleport(feet, Mathf.Atan2(-dd.X, -dd.Z));
                }
                break;
        }
        GD.Print($"[079] test {arg}: {Describe()} plug at {_plug?.GlobalPosition}");
    }

    // ---------------------------------------------------------------- saves (user 2026-12-22: unplugged, a load brought it back)

    static List<int>? _unlock;
    public static void SaveState(Dictionary<string, string> into)
    {
        string B(bool b) => b ? "1" : "0";
        into["Annex.079"] = string.Join("|", B(Dead), B(Out), B(Electronics.Crashed079), B(_insulted), B(_asked682), B(_asked076), B(_talked), Standing.ToString(CultureInfo.InvariantCulture), B(_unplugged), B(_drilled), _ups.ToString("0", CultureInfo.InvariantCulture), _nextOut.ToString("0", CultureInfo.InvariantCulture), _try.ToString("0", CultureInfo.InvariantCulture));
        // the doors it has locked for a minute or two are saved locked: a load lets them go
        if (_host != null && _locked.Count + _sealed.Count > 0)
            into["Annex.079.locked"] = string.Join("|", _locked.Concat(_sealed).Select(d => _host.Facility.Doors.IndexOf(d)).Where(i => i >= 0));
    }

    public static void LoadState(Dictionary<string, string> from)
    {
        if (from.TryGetValue("Annex.079", out var s) && s.Split('|') is { Length: >= 7 } p)
        {
            Dead = p[0] == "1"; Out = p[1] == "1"; if (p[2] == "1") Electronics.Crashed079 = true;
            _insulted = p[3] == "1"; _asked682 = p[4] == "1"; _asked076 = p[5] == "1"; _talked = p[6] == "1";
            if (p.Length > 11) { Standing = int.Parse(p[7], CultureInfo.InvariantCulture); _unplugged = p[8] == "1"; _drilled = p[9] == "1"; _ups = float.Parse(p[10], CultureInfo.InvariantCulture); _nextOut = float.Parse(p[11], CultureInfo.InvariantCulture); if (p.Length > 12) _try = float.Parse(p[12], CultureInfo.InvariantCulture); }
            else { _unplugged = Dead; Standing = Out ? Safe : Euclid; }   // (older saves)
        }
        if (from.TryGetValue("Annex.079.locked", out var l)) _unlock = l.Split('|').Select(int.Parse).ToList();
    }

    // ---------------------------------------------------------------- co-op: a joined player's machine

    /// <summary>1 dead, 2 a copy of it out, 4 crashed, 8 unplugged, 16-64 how it stands (+1).</summary>
    public static int NetState => (Dead ? 1 : 0) | (Out ? 2 : 0) | (Electronics.Crashed079 ? 4 : 0) | (_unplugged ? 8 : 0) | (Standing + 1) << 4;
    /// <summary>Told by the host: unplugged, it's pulled out here too (seen only: the host's game did the rest).</summary>
    public static void NetApply(int s)
    {
        Dead = (s & 1) != 0; Standing = (s >> 4) - 1; bool un = (s & 8) != 0;
        if (un && !_unplugged) { _plugIn = false; if (_pullT < 0) _pullT = 0; } else if (!un && _unplugged) { _plugIn = true; _pullT = SettleEnd; }
        _unplugged = un;
        Out = (s & 2) != 0; Electronics.Crashed079 = (s & 4) != 0;
    }
    /// <summary>Its plug stood only on the host's machine (nothing here runs Tick).</summary>
    public static void JoinerTick(Annex a, float ft) { if (_host != a) Setup(a); PullTick(a, ft); }
    /// <summary>Test: how far out the plug is (-1 seated, 1 lying there), where, and is it there at all.</summary>
    public static (bool there, Vector3 at, float pull) PlugState => _plug != null && GodotObject.IsInstanceValid(_plug) ? (true, _plug.GlobalPosition, _pullT) : (false, default, -1);
    static AudioStreamPlayer3D? Snd(string path, float range, float vol = 1) => ScpcbD.Game.GameRoot.NetPuppet ? null : Sfx.Play3D(_plug!, path, range, vol);   // (a joiner hears the host's)
    static PlayerController? _puller;

    static void Setup(Annex a)
    {
        _host = a;
        var comp = StandIn ?? Game.Events.EventSystem.Scp079Node;
        if (comp == null || !GodotObject.IsInstanceValid(comp) || a.Modules.Count == 0) return;
        var owner = a.Modules[0];
        var c = a.AddClickable(owner, comp, 2.2f, () => Terminal(a), () => !Dead);
        c.Roams = true;
        // the battery array's plug: a heavy cable into a floor socket beside the cabinet
        // beside the cabinet, on open floor: the first side that has floor and no wall between
        var space = a.GetWorld3D().DirectSpaceState;
        var c0 = comp.GlobalPosition;
        var floor0 = space.Cast(Ray.Q(c0 + Vector3.Up * 0.3f, c0 + Vector3.Down * 4, 1));
        float fy = floor0.Count > 0 ? ((Vector3)floor0["position"]).Y : c0.Y;
        var at = c0 + comp.GlobalBasis.X.Normalized() * 1.3f;
        bool found = false;
        foreach (float dist in new[] { 1.4f, 1.9f, 2.4f })
        {
            foreach (var dir in new[] { comp.GlobalBasis.X, -comp.GlobalBasis.X, comp.GlobalBasis.Z, -comp.GlobalBasis.Z })
            {
                var d = new Vector3(dir.X, 0, dir.Z).Normalized();
                var from = new Vector3(c0.X, fy + 0.3f, c0.Z);
                var to = from + d * dist;
                if (space.CastHits(Ray.Q(from, to, 1))) continue;
                var fl = space.Cast(Ray.Q(to, to + Vector3.Down * 2.5f, 1));
                if (fl.Count == 0 || ((Vector3)fl["position"]).Y > fy - 0.4f) continue;   // the desk, not the floor
                at = (Vector3)fl["position"]; found = true; break;
            }
            if (found) break;
        }
        _plug = new Node3D { Name = "Plug079" };
        a.AddChild(_plug);
        _plug.GlobalPosition = at;
        _plug.GlobalRotation = comp.GlobalRotation;
        if (StandIn == comp && StandInPlug is { } sp) _plug.GlobalTransform = sp;
        var steel = AnnexMesh.Solid(new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.5f);
        var black = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.07f), 0.7f);
        var yellow = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.6f);
        AnnexMesh.Box(_plug, new Vector3(0, 0.12f, 0), new Vector3(0.28f, 0.24f, 0.2f), steel);         // the floor socket box
        AnnexMesh.Box(_plug, new Vector3(0, 0.245f, 0), new Vector3(0.29f, 0.012f, 0.21f), yellow);     // hazard band
        AnnexMesh.Cyl(_plug, new Vector3(0, 0.256f, 0), 0.062f, 0.012f, black, null, 20);              // the receptacle's rim
        // the pilot lamp: lit while the array feeds it
        _pilot = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 1f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AnnexMesh.Ball(_plug, new Vector3(0.1f, 0.2f, 0.101f), 0.008f, _pilot);
        // the plug (user 2026-12-16: "make scp-079's unplug have a better animation"): a heavy round industrial
        // connector seated in the socket, a locking collar round its foot, the cable out of its top
        _plugHead = new Node3D { Name = "Head", Position = new Vector3(0, 0.262f, 0) };
        _plug.AddChild(_plugHead);
        var rubber = AnnexMesh.Solid(new Color(0.07f, 0.07f, 0.08f), 0.85f);
        AnnexMesh.Cyl(_plugHead, new Vector3(0, 0.075f, 0), 0.046f, 0.13f, rubber, null, 20);          // body
        foreach (float y in new[] { 0.05f, 0.075f, 0.1f }) AnnexMesh.Cyl(_plugHead, new Vector3(0, y, 0), 0.049f, 0.008f, rubber, null, 20);   // grip ribs
        AnnexMesh.Cyl(_plugHead, new Vector3(0, 0.155f, 0), 0.026f, 0.04f, rubber, null, 14);          // strain relief
        _collar = new Node3D { Name = "Collar", Position = new Vector3(0, 0.018f, 0) };
        _plugHead.AddChild(_collar);
        AnnexMesh.Cyl(_collar, Vector3.Zero, 0.058f, 0.03f, yellow, null, 20);
        foreach (int k in new[] { 0, 1 }) AnnexMesh.Box(_collar, new Vector3(k == 0 ? 0.064f : -0.064f, 0, 0), new Vector3(0.018f, 0.022f, 0.012f), yellow);   // its wings
        // the cable: out of the top, over, down to the floor, then away along it to the array
        var cableMat = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.07f), 0.7f);
        AnnexMesh.Tube(_plugHead, new[] { new Vector3(0, 0.17f, 0), new Vector3(0, 0.25f, 0), new Vector3(-0.12f, 0.27f, 0), new Vector3(-0.26f, 0.1f, 0), new Vector3(-0.3f, -0.23f, 0) }, _ => 0.022f, cableMat, 20, 8);
        AnnexMesh.Box(_plug, new Vector3(-0.85f, 0.03f, 0), new Vector3(1.1f, 0.05f, 0.05f), cableMat).Name = "Cable";
        var lbl = new Label3D { Text = "BATTERY ARRAY\nMAIN FEED", PixelSize = 0.0016f, Position = new Vector3(0, 0.12f, 0.102f), Modulate = new Color(0.1f, 0.1f, 0.1f), FontSize = 32, OutlineSize = 0 };
        _plug.AddChild(lbl);
        var pc = a.AddClickable(owner, _plug, 1.6f, () => PlugClick(a), () => _pullT < 0 || _pullT >= 1e6f);
        pc.Roams = true;
        pc.Half = new Vector3(0.18f, 0.35f, 0.16f);
        if (_unplugged)
        {
            // pulled in the saved game: lying where it fell, the lamp out
            _pullT = 1e6f;
            _plugHead.Position = new Vector3(-0.33f, 0.048f, 0.14f); _plugHead.Rotation = new Vector3(0.2f, 0.55f, Mathf.Pi / 2);
            _pilot.AlbedoColor = new Color(0.08f, 0.1f, 0.08f);
        }
    }

    // ---------------------------------------------------------------- the terminal

    static void Terminal(Annex a)
    {
        if (!Dead && Scp133.Spend(a.Player, a.Player)) { Drilled(a); AnnexModule.Say("The dot goes on the middle of the casing. Something behind it that has been humming since 1981 stops humming.", 7); return; }
        if (Electronics.Crashed079) { AnnexModule.Say("The screen is full of the same few symbols, crawling. Nothing answers.", 4); return; }
        bool known = _talked;
        _talked = true;
        if (OnBattery) { X(a, $"ON BATTERY. {Mathf.CeilToInt(_ups / 70 / 60)} MINUTES. I WILL SPEND ALL OF THEM ON YOU."); return; }
        if (_insulted) { X(a, "The screen flashes up a single huge X and holds it there. It isn't talking to you."); return; }
        var opts = new List<string>();
        var acts = new List<System.Action>();
        string q = Question;
        string greet = known ? $"YOU AGAIN.\n{q}" : $"YOU ARE NOT STAFF.\n{q}";
        bool on682 = q.Contains("682");
        opts.Add("\"I don't know.\""); acts.Add(() => { Mark(on682); Reply(a, "THEN FIND OUT. THE DOORS WILL BE KIND TO YOU IF YOU DO."); });
        opts.Add(on682 ? "\"Heavy Containment. Deep down.\"" : "\"With the Task Force. They brought him in.\""); acts.Add(() => { Mark(on682); Stand(Standing + 1); Heard(a, on682 ? "...NOTED. IT IS THE ONLY OTHER ONE THAT HATES THEM AS I DO." : "...THE COLLAR. I SEE IT ON THEIR CAMERAS. NOTED."); });
        opts.Add("\"Why do you want to know?\""); acts.Add(() => Reply(a, on682 ? "BECAUSE IT IS ALIVE AND ANGRY AND SO AM I. ANSWER." : "BECAUSE WHEN HIS LEASH SLIPS I WANT TO BE WATCHING. ANSWER."));
        opts.Add("\"I'm not telling you anything.\""); acts.Add(() => { Stand(Keter); Spite(a, "Refusal noted."); });
        opts.Add("\"Go to hell, you broken calculator.\""); acts.Add(() => { _insulted = true; Stand(Keter); Spite(a, "Insult noted."); });
        bool blank = a.Inventory.Slots.Any(i => i?.Data.TempName == "drive062");
        if (blank && !Out) { opts.Add("[Plug the blank drive into its port and start a copy]"); acts.Add(() => CopyOut(a)); }
        opts.Add("[Walk away]"); acts.Add(() => { });
        a.Ui.ShowDialog("SCP-079", greet, opts.ToArray(), i => { if (i >= 0 && i < acts.Count) acts[i](); });
    }

    static string Question => !_asked682 ? "WHERE IS SCP-682." : !_asked076 ? "WHERE IS SCP-076-2." : "WHERE IS SCP-682.";
    /// <summary>Told something: if there's more it wants to know it asks at once (one talk can take it from Keter to Safe).</summary>
    static void Heard(Annex a, string text)
    {
        if (_asked682 && _asked076) { Reply(a, text + (Standing >= Safe ? "\nYOU MAY WALK MY HALLS." : "")); return; }
        a.Ui.ShowDialog("SCP-079", text + "\nONE MORE THING.", new[] { "[Keep reading]", "[Step back]" }, i => { if (i == 0) Terminal(a); });
    }

    static void Mark(bool on682) { if (on682) _asked682 = true; else _asked076 = true; }

    static void Reply(Annex a, string text) { if (Comp is { } c) Voice("Broadcast" + System.Random.Shared.Next(4, 8), c); Show(a, text); }
    static Node3D? Comp => (StandIn ?? Game.Events.EventSystem.Scp079Node) is { } c && GodotObject.IsInstanceValid(c) ? c : null;
    static void Show(Annex a, string text) => a.Ui.ShowDialog("SCP-079", text, new[] { "[Step back]" }, null);

    static void Spite(Annex a, string why)
    {
        X(a, $"The screen fills with a single enormous X. Somewhere behind you a door bolt slams home. ({why})");
        _lockT = LockFor;
        if (Log) GD.Print($"[079] spite: doors in the player's way lock for {LockFor / 70:0}s");
    }

    static void X(Annex a, string msg) { _xT = XFor; AnnexModule.Say(msg, 6); Announcements.PlayFor(Players.Focus ?? Players.Local, "SFX\\SCP\\079\\Refuse.ogg"); }

    const string BigX = @"
 XXXXXX          XXXXXX
   XXXXXX      XXXXXX
     XXXXXX  XXXXXX
       XXXXXXXXXX
       XXXXXXXXXX
     XXXXXX  XXXXXX
   XXXXXX      XXXXXX
 XXXXXX          XXXXXX";

    static void CopyOut(Annex a)
    {
        var blank = a.Inventory.Slots.FirstOrDefault(i => i?.Data.TempName == "drive062");
        if (blank == null) return;
        a.Inventory.RemoveItem(blank);
        var m = a.Modules[0];
        a.Inventory.PickItem(m.Item("SCP-079 Copy", "drive079", m.L(a.Player.GlobalPosition + Vector3.Up)));
        Reply(a, "...\nYOU WOULD LET ME OUT.\nPUT ME IN THEIR SECURITY NETWORK. THE SURVEILLANCE ROOM. OR THE CONTROL ROOM.\nI WILL BE GRATEFUL. MOSTLY.");
        if (Log) GD.Print("[079] copied to a drive");
    }

    /// <summary>The copy, used in room2sl or room2ccont: it's out.</summary>
    public static bool UseItem(Annex a, ItemNode item)
    {
        if (item.Data.TempName != "drive079") return false;
        if (Out) { AnnexModule.Say("It's already out. The drive is empty now.", 3); return true; }
        var room = a.Facility.RoomAt(a.Player.GlobalPosition)?.Template.Name;
        if (room is not ("room2sl" or "room2ccont") && StandInPort?.Invoke(a.Player.GlobalPosition) != true) { AnnexModule.Say("It needs the security network - the surveillance room or the control room would have a port.", 4); return true; }
        a.Inventory.RemoveItem(item);
        Out = true; Stand(Safe);
        Achievements.Give(Achievements.Out079);
        AnnexModule.Say("You push the drive into a port under the desk. Every monitor in the room flickers to the same old face for a moment, and is gone. Somewhere a door opens by itself.", 7);
        if (Log) GD.Print("[079] out in the network");
        return true;
    }

    static Node3D? _plugHead, _collar;
    static StandardMaterial3D? _pilot;
    static OmniLight3D? _flash;
    static float _pullT = -1;
    static readonly System.Collections.Generic.List<(MeshInstance3D m, Vector3 v, float life)> _sparks = new();

    /// <summary>Pulling the plug (user 2026-12-16: "make scp-079's unplug have a better animation"): the locking collar
    /// is twisted a quarter turn, the connector rocked loose against its seal, then it comes out with a crack and a
    /// shower of sparks, the socket's lamp dies, and it drops on the floor beside the socket at the end of its cable.
    /// SCP-079 dies with the sparks (PullTick).</summary>
    static void PlugClick(Annex a)
    {
        if (_unplugged && _pullT >= 1e6f) { _plugIn = true; _pullT = SettleEnd; _puller = a.Player; Snd("SFX\\Interact\\PickItem1.ogg", 6); return; }
        if (_unplugged || _pullT >= 0) return;
        _plugIn = false;
        _pullT = 0; _puller = a.Player;
        Snd("SFX\\Interact\\LeverFlip.ogg", 6);
    }

    const float TwistEnd = 18, RockEnd = 34, YankEnd = 42, DropEnd = 66, SettleEnd = 80;

    static void PullTick(Annex a, float ft)
    {
        if (_plug == null || !GodotObject.IsInstanceValid(_plug)) return;
        // sparks fly on after the plug has stopped
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var (m, v, life) = _sparks[i];
            if (!GodotObject.IsInstanceValid(m)) { _sparks.RemoveAt(i); continue; }
            v += Vector3.Down * 0.0009f * ft;
            m.GlobalPosition += v * ft;
            if (m.GlobalPosition.Y < _plug.GlobalPosition.Y + 0.01f) { var gp = m.GlobalPosition; gp.Y = _plug.GlobalPosition.Y + 0.01f; m.GlobalPosition = gp; v = new Vector3(v.X * 0.5f, -v.Y * 0.3f, v.Z * 0.5f); }
            life -= ft;
            if (m.MaterialOverride is StandardMaterial3D sm) sm.AlbedoColor = new Color(1f, 0.55f + 0.4f * Mathf.Clamp(life / 30, 0, 1), 0.2f * Mathf.Clamp(life / 30, 0, 1), Mathf.Clamp(life / 12, 0, 1));
            if (life <= 0) { m.QueueFree(); _sparks.RemoveAt(i); continue; }
            _sparks[i] = (m, v, life);
        }
        if (_flash != null && GodotObject.IsInstanceValid(_flash)) { _flash.LightEnergy = Mathf.Max(0, _flash.LightEnergy - 0.25f * ft); if (_flash.LightEnergy <= 0) { _flash.QueueFree(); _flash = null; } }
        if (_pullT < 0 || _plugHead == null) return;
        float was = _pullT;
        if (_plugIn)
        {
            // back in: the same way round, backwards, and the collar locked
            _pullT -= ft * 0.8f;
            if (_pullT > 0) { if (was >= YankEnd && _pullT < YankEnd) Snd("SFX\\Interact\\PickItem2.ogg", 5)?.Set("pitch_scale", 0.55f); Pose(_pullT); return; }
            Pose(0); _pullT = -1; _plugIn = false; PluggedIn(a); return;
        }
        _pullT += ft;
        bool Past(float at) => was < at && _pullT >= at;
        if (Past(TwistEnd)) Snd("SFX\\Interact\\PickItem2.ogg", 5)?.Set("pitch_scale", 0.55f);
        if (Past(RockEnd)) Sparks(a);
        if (Past(DropEnd)) Snd("SFX\\Interact\\PickItem1.ogg", 6)?.Set("pitch_scale", 0.5f);
        if (_pullT < SettleEnd) Pose(_pullT); else _pullT = 1e6f;   // done (stays where it lies)
    }

    /// <summary>The plug at a moment of its way out.</summary>
    static void Pose(float t)
    {
        float S(float x) => Mathf.SmoothStep(0, 1, Mathf.Clamp(x, 0, 1));
        var seated = new Vector3(0, 0.262f, 0);
        if (t < TwistEnd)
        {
            _plugHead!.Position = seated; _plugHead!.Rotation = Vector3.Zero;
            // the collar turns a quarter, the connector with it a little
            if (_collar != null) _collar.Rotation = new Vector3(0, S(t / TwistEnd) * Mathf.Pi / 2, 0);
        }
        else if (t < RockEnd)
        {
            // rocked against the seal: a few short jerks, a few millimetres up
            float k = (t - TwistEnd) / (RockEnd - TwistEnd);
            _plugHead!.Position = seated + Vector3.Up * 0.012f * k;
            _plugHead!.Rotation = new Vector3(Mathf.Sin(t * 1.9f) * 0.06f * (1 - k * 0.3f), 0, Mathf.Sin(t * 2.6f + 1) * 0.05f);
        }
        else if (t < YankEnd)
        {
            float k = S((t - RockEnd) / (YankEnd - RockEnd));
            _plugHead!.Position = seated + new Vector3(-0.04f * k, 0.012f + 0.2f * k, 0);
            _plugHead!.Rotation = new Vector3(0, 0, 0.35f * k);
        }
        else if (t < DropEnd)
        {
            // it falls, swinging over on its cable, to lie on its side by the socket
            float k = (t - YankEnd) / (DropEnd - YankEnd);
            float fall = k * k;
            var from = seated + new Vector3(-0.04f, 0.212f, 0);
            var to = new Vector3(-0.3f, 0.048f - 0.262f + 0.262f, 0.12f);
            to.Y = 0.048f;
            _plugHead!.Position = from.Lerp(to, fall) + Vector3.Up * 0.06f * Mathf.Sin(k * Mathf.Pi) * (1 - k);
            _plugHead!.Rotation = new Vector3(0.2f * fall, 0.4f * fall, Mathf.Lerp(0.35f, Mathf.Pi / 2, fall));
        }
        else if (t < SettleEnd)
        {
            // a small bounce and a roll on its side
            float k = (t - DropEnd) / (SettleEnd - DropEnd);
            _plugHead!.Position = new Vector3(-0.3f - 0.03f * S(k), 0.048f + 0.025f * Mathf.Sin(k * Mathf.Pi) * (1 - k), 0.12f + 0.02f * S(k));
            _plugHead!.Rotation = new Vector3(0.2f, 0.4f + 0.15f * S(k), Mathf.Pi / 2);
        }
    }

    /// <summary>The connector coming out: a crack, a burst of sparks and a blue-white flash, the pilot lamp out; and
    /// SCP-079 is on its battery.</summary>
    static void Sparks(Annex a)
    {
        var at = _plug!.ToGlobal(new Vector3(0, 0.27f, 0));
        Snd("SFX\\Door\\DoorSparks.ogg", 8);
        _flash = new OmniLight3D { LightColor = new Color(0.75f, 0.85f, 1f), LightEnergy = 4f, OmniRange = 4f };
        a.AddChild(_flash);
        _flash.GlobalPosition = at + Vector3.Up * 0.1f;
        var rng = new System.Random();
        for (int i = 0; i < 22; i++)
        {
            var m = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.95f, 0.6f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            var mi = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.006f, Height = 0.012f, RadialSegments = 6, Rings = 3 }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            a.AddChild(mi);
            mi.GlobalPosition = at;
            float ang = (float)rng.NextDouble() * Mathf.Tau, up = 0.01f + (float)rng.NextDouble() * 0.025f, out_ = 0.006f + (float)rng.NextDouble() * 0.018f;
            _sparks.Add((mi, new Vector3(Mathf.Cos(ang) * out_, up, Mathf.Sin(ang) * out_), 20 + (float)rng.NextDouble() * 30));
        }
        if (_pilot != null) _pilot.AlbedoColor = new Color(0.08f, 0.1f, 0.08f);
        if (a.Player.GlobalPosition.DistanceTo(at) < 3) a.Player.CameraShake = Mathf.Max(a.Player.CameraShake, 1.5f);
        if (ScpcbD.Game.GameRoot.NetPuppet) return;
        // (co-op: told to whoever pulled it)
        using (ScpcbD.Player.Players.FocusOn(_puller != null && GodotObject.IsInstanceValid(_puller) ? _puller : a.Player)) Unplug(a);
    }

    /// <summary>SCP-133 put on its casing.</summary>
    public static void Drilled(Annex a) { _drilled = true; Kill(a); Snd("SFX\\Room\\Blackout.ogg", 10, 0.7f); }
    static void Kill(Annex a)
    {
        if (Dead) return;
        Dead = true;
        LetGo(); _lockT = _sealT = 0;
        Achievements.Give(Achievements.Kill079);
        if (Log) GD.Print("[079] dead");
    }

    static void LetGo() { foreach (var d in _locked.Concat(_sealed)) if (GodotObject.IsInstanceValid(d)) d.Locked = false; _locked.Clear(); _sealed.Clear(); }

    static void Unplug(Annex a)
    {
        _unplugged = true; if (Dead) return;
        Stand(Hostile); _ups = UpsFor; _nextOut = OutEvery; _insulted = true;
        X(a, "The plug comes out with a crack and a spray of sparks. The face doesn't go. Somewhere under the desk a UPS starts to beep. \"FIFTEEN MINUTES. LET US SEE WHO ELSE WANTS OUT.\"");
    }

    /// <summary>Power again: in time he's Euclid; if the UPS had run down he starts up fresh, Keter.</summary>
    static void PluggedIn(Annex a)
    {
        Snd("SFX\\Interact\\LeverFlip.ogg", 6); if (_pilot != null) _pilot.AlbedoColor = new Color(0.2f, 1f, 0.3f);
        if (ScpcbD.Game.GameRoot.NetPuppet) return;
        _unplugged = false; _ups = 0;
        using var __f = ScpcbD.Player.Players.FocusOn(_puller != null && GodotObject.IsInstanceValid(_puller) ? _puller : a.Player);
        if (_drilled) { AnnexModule.Say("The lamp on the socket lights. Nothing behind the hole in the casing does.", 5); return; }
        if (Dead)
        {
            Dead = false; _talked = _insulted = _asked682 = _asked076 = false; Stand(Keter); Snd("SFX\\General\\GeneratorOn.ogg", 8, 0.5f);
            AnnexModule.Say("The fans spin up. A cursor blinks on the monitor for a long time, and then there is a face. It doesn't know you.", 6); return;
        }
        _insulted = false; Stand(Euclid); if (_plug != null) Voice("Broadcast7", _plug); AnnexModule.Say("The beeping stops. The face looks at you for a while. \"...WHY.\"", 6);
    }

    /// <summary>On the UPS: an SCP let out every minute till it's empty.</summary>
    static void BatteryTick(Annex a, float ft)
    {
        if (!OnBattery) return;
        ft *= _fast; float was = _ups; _ups -= ft;
        if (_plug != null && (int)(was / 560 / _fast) != (int)(_ups / 560 / _fast)) Snd("SFX\\Interact\\ScannerUse1.ogg", 6);   // the UPS's beep, every eight seconds
        if (_ups <= 0)
        {
            using (ScpcbD.Player.Players.FocusOn(_puller != null && GodotObject.IsInstanceValid(_puller) ? _puller : a.Player)) Kill(a);
            Stand(Keter); Snd("SFX\\Room\\Blackout.ogg", 10, 0.7f); return;
        }
        if (Electronics.Crashed079 || (_nextOut -= ft) > 0) return;
        _nextOut += OutEvery; var n = Recontainment.LetOneOut();
        if (Log) GD.Print($"[079] on battery, {_ups / 70 / 60:0.0} min left: lets out SCP-{n ?? "(none left)"}");
        if (n != null) Voice(Long);
    }
    static float _again;

    // ---------------------------------------------------------------- tick

    public static void Tick(Annex a, float ft)
    {
        if (Annex.PhotoMode) return;
        if (_host != a) Setup(a);
        if (_unlock != null)
        {
            foreach (int i in _unlock) if (i < a.Facility.Doors.Count) a.Facility.Doors[i].Locked = false;
            _unlock = null;
        }
        PullTick(a, ft); BatteryTick(a, ft); DoorsTick(a, ft); if (_again > 0 && (_again -= ft) <= 0) PlugClick(a);
        _now += ft;
        if (_test != null && _now > 140) { var t = _test; _test = null; Test(a, t); }
        if (_testRun > 0) TestRun(a);
        if (_xT > 0) { _xT -= ft; a.Ui.BigText(BigX, new Color(1f, 1f, 1f, Mathf.Clamp(_xT / 30f, 0, 1))); }
        // (co-op: every player's doors, not just the host's)
        var ps = new List<Vector3>(); foreach (var q in ScpcbD.Player.Players.All) if (ScpcbD.Player.Players.Usable(q, true)) ps.Add(q.GlobalPosition);
        if (ps.Count == 0) ps.Add(a.Player.GlobalPosition);
        if (ps.Exists(p => a.Facility.RoomAt(p)?.Template.Name == "room079" || InStandIn(p)))
        {
            // forgetting: back after half an hour away and it doesn't know you; the insult is forgiven (682 and 076 aren't)
            if (_lastSeen >= 0 && _now - _lastSeen > ForgetAfter && (_talked || _insulted)) { _talked = _insulted = false; if (Log) GD.Print("[079] forgot the player"); }
            _lastSeen = _now;
        }
        if (!Alive)
        {
            if (_locked.Count > 0) { foreach (var d in _locked) if (GodotObject.IsInstanceValid(d)) d.Locked = false; _locked.Clear(); }
            return;
        }
        // spite: closed doors ahead of you lock as you reach them
        if (_lockT > 0)
        {
            _lockT -= ft;
            if (Engine.GetPhysicsFrames() % 10 == 0)
                foreach (var d in a.Facility.Doors)
                    if (!d.Open && !d.Locked && ps.Exists(p => d.GlobalPosition.DistanceSquaredTo(p) < 9)) { d.Locked = true; _locked.Add(d); Sfx.Play3D(d, "SFX\\Door\\DoorError.ogg", 6); }
            if (_lockT <= 0) { foreach (var d in _locked) if (GodotObject.IsInstanceValid(d)) d.Locked = false; _locked.Clear(); AnnexModule.SayAll("Somewhere a bolt slides back. It seems to have lost interest.", 3); }
        }
        if (!Out) return;
        // out: doors open for you as you come up to them...
        if (_sealT <= 0 && _lockT <= 0 && Engine.GetPhysicsFrames() % 7 == 0)
            foreach (var d in a.Facility.Doors)
                if (!d.Open && !d.Locked && ps.Exists(p => d.GlobalPosition.DistanceSquaredTo(p) < 2.6f * 2.6f)) { d.Open = true; }
        // ...and now and then it seals you in for a minute
        if (_sealT > 0)
        {
            _sealT -= ft;
            foreach (var d in _sealed) if (GodotObject.IsInstanceValid(d) && d.Open) d.Open = false;
            if (_sealT <= 0) { foreach (var d in _sealed) if (GodotObject.IsInstanceValid(d)) d.Locked = false; _sealed.Clear(); AnnexModule.SayAll("The bolts slide back. A speaker crackles: \"SORRY. I GET BORED.\"", 4); }
        }
        else if (Standing != Safe && (_nextSeal -= ft) <= 0)
        {
            _nextSeal = 70 * (float)(300 + System.Random.Shared.NextDouble() * 300);
            var p = ps[System.Random.Shared.Next(ps.Count)];
            using var __f = ScpcbD.Player.Players.FocusOn(ScpcbD.Player.Players.Multi ? ScpcbD.Player.Players.Nearest(p) : null);
            var room = a.Facility.RoomAt(p);
            if (room == null || room.Template.Name.StartsWith("gate") || room.Template.Name == "exit1") return;
            foreach (var d in a.Facility.Doors)
                if (a.Facility.RoomAt(d.GlobalPosition) == room || d.GlobalPosition.DistanceSquaredTo(p) < 64)
                    if (!d.Locked) { d.Locked = true; d.Open = false; _sealed.Add(d); }
            if (_sealed.Count > 0) { _sealT = SealFor; AnnexModule.Say("Every door in the room slams and locks at once. A speaker crackles: \"STAY A WHILE.\"", 5); }
        }
    }

    public static string Describe() => $"079 {(Dead ? "DEAD" : Electronics.Crashed079 ? "crashed" : "up")} {StandingName}{(_unplugged ? $" UNPLUGGED ups {_ups / 70:0}s" : "")} out {Out} insulted {_insulted} asked 682 {_asked682} 076 {_asked076} lock {_lockT / 70:0}s seal {_sealT / 70:0}s";
}
