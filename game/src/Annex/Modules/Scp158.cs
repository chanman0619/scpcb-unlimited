using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Game.Events;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-158 "Soul Extractor" (Kain Pathos Crow). User-approved card 2026-12-22. HCZ Level 4 Operating Theater 07. A claw on a robot arm that
/// lifts whatever is in someone out of them and shuts it in a jar; the body is left breathing with nobody in it. It works on everybody, SCPs
/// included (the user): a person's jar never runs down and gives light, and any soul can be put back, or into another empty body, which wakes
/// as them. An SCP's soul in a person's body dies when that person does, for good.
/// </summary>
public sealed partial class Scp158 : AnnexModule
{
    public override string Number => "158";
    public override string Title => "Soul Extractor";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.8f;
    public override float Depth => 11.4f;
    public override int EntranceKey => 4;   // the article: Level 4 clearance

    const float H = 3.6f, Z1 = 3.8f, BootLen = 120, Work = 9, Empty = 1e6f, Reach = 4.4f; static readonly Vector3 Table = new(-0.4f, 0, 7.6f), Con = new(2.9f, 0, 5.6f), Shelf = new(-3.2f, 0, 11.16f);
    public const string JarTemp = "jar158", SoulTemp = "soul158"; static readonly string[] Takes = { "049", "096", "106", "076", "035", "105", "165", "173", "939", "966", "066", "017", "023", "053", "054", "058", "060", "088", "114", "121", "126", "056", "069", "073", "082" };
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    sealed class Soul { public int Id; public string Kind = "human", Who = ""; public HumanRole Role; public int Key; }
    readonly List<Soul> _souls = new(); readonly List<(string body, string kind)> _walk = new(); readonly Dictionary<string, Vector3> _still = new(); readonly HashSet<string> _dead = new(); readonly NpcHuman?[] _sat = new NpcHuman?[2]; readonly Annex.Clickable?[] _satClick = new Annex.Clickable?[2]; NpcHuman? _sub; Node3D _straps = null!; static Scp158? _me;
    Node3D _drop = null!, _needle = null!, _ready = null!, _boot = null!, _lit = null!, _jarN = null!, _soulN = null!; readonly Node3D[] _claw = new Node3D[3]; OmniLight3D? _lamp; AudioStreamPlayer3D? _cry; Heard? _ch;
    float _t, _power = -1, _w = -1, _bootS, _joinT; int _jar, _next = 10; Node3D? _on; string _onKind = "";   // (_jar: 0 no jar, 1 an empty one, over that a soul's id)
    public override (Vector3 eye, Vector3 at) Photo => (Table + new Vector3(0.85f, 0.55f, -1.9f), Table + new Vector3(0, 2.3f, 0));
    public override float? PhotoFov => 48;
    public static void RegisterItems()
    {
        ItemTemplates.Register("Empty Soul Jar", JarTemp, "annexgen:jar158", "annexgen:icon:jar158", "", 1f / Units.BlitzToMeters).Snd(2);
        ItemTemplates.Register("Filled Soul Jar", SoulTemp, "annexgen:soul158", "annexgen:icon:soul158", "", 1f / Units.BlitzToMeters).Snd(2);
    }

    public override void Build()
    {
        float hw = Width / 2; var tile = AnnexKit.Mat("tilefloor.jpg", new Color(0.8f, 0.84f, 0.82f)); var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.82f, 0.8f)); Shell(tile, wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw + 2.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 3.2f, 3.4f, 0.95f, 2.4f, true)); Door(new Vector3(2.0f, 0, Z1), 0, 4);
        Kit.Light(new Vector3(0, H - 0.12f, 1.9f), new Color(1f, 0.95f, 0.86f), 1.7f, 6.6f); Kit.Light(new Vector3(2.6f, H - 0.12f, 6.4f), new Color(0.88f, 0.96f, 1f), 2.3f, 8f); Kit.Light(new Vector3(-2.6f, H - 0.12f, 9.2f), new Color(0.88f, 0.96f, 1f), 2.2f, 8f);
        // outside: two guards' chairs, the desk with what's left of the manual
        Model("desk", new Vector3(-hw + 0.55f, 0, 1.5f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 1.5f), 92, 1f, true); Turn(Doc("Document SCP-158", DocText, new Vector3(-hw + 0.62f, 0.79f, 1.7f)), 84); Turn(Doc("Notes 158, Dr. Halloran", Notes, new Vector3(-hw + 0.6f, 0.79f, 2.06f)), 98); Model("chair158", new Vector3(3.6f, 0, 3.35f), 0, true);
        WallMount(Kit.Plate("OPERATING THEATER 07\nTWO GUARDS AT THIS DOOR.\nNOBODY GOES IN ALONE.", new Vector3(0.75f, 1.98f, Z1 - WallT / 2 - 0.014f), 180, 0.72f, AnnexPlates.Style.Steel), "158 theater"); CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.7f), 315, 30, 0, new Vector3(-hw + 0.4f, 0.78f, 1.1f), 90);
        // the theater
        Model("table158", Table, 0, true); var arm = Model("arm158", new Vector3(Table.X, H - 0.004f, Table.Z), 0); _drop = (Node3D)arm.FindChild("Drop", true, false)!; _lit = (Node3D)arm.FindChild("Lit", true, false)!; for (int i = 0; i < 3; i++) _claw[i] = (Node3D)arm.FindChild("Claw" + i, true, false)!;
        var con = Model("console158", Con, 180, true); _needle = (Node3D)con.FindChild("Needle", true, false)!; _ready = (Node3D)con.FindChild("Ready", true, false)!; _boot = (Node3D)con.FindChild("Boot", true, false)!; var slot = Con + new Vector3(0.42f, 0.882f, 0.16f); _jarN = Model("jar158", slot, 0); _soulN = Model("soul158", slot, 0); ClickBox(Con + new Vector3(0, 1.05f, 0.1f), new Vector3(0.62f, 0.4f, 0.24f), 2.2f, Touch);
        Model("manual158", Con + new Vector3(-1.05f, 0.78f, 0), 170); Kit.Collider(Con + new Vector3(-1.05f, 0.38f, 0), new Vector3(0.44f, 0.76f, 0.44f)); RBoxStand(Con + new Vector3(-1.05f, 0, 0)); ClickBox(Con + new Vector3(-1.05f, 0.82f, 0), new Vector3(0.14f, 0.07f, 0.17f), 2, () => A.Ui.ShowDocument("OPERATING MANUAL (BURNT)", Manual));
        Model("trolley150", new Vector3(-2.2f, 0, 6.3f), 40, true); Model("sink103", new Vector3(-hw + 0.001f, 0, 6.6f), -90); Model("drip129", new Vector3(0.75f, 0, 8.7f), 30); Model("cabinet129", new Vector3(hw - 0.005f, 1.45f, 8.4f), 90); Model("bin125", new Vector3(-hw + 0.35f, 0, 5.6f), 0, true);
        Model("shelf158", Shelf, 0, true); const float top = 1.06f; for (int i = 0; i < 3; i++) Item("Empty Soul Jar", JarTemp, new Vector3(Con.X + 0.55f - i * 0.0f, 0.05f, Con.Z + 1.0f + i * 0.22f));
        foreach (var (id, who, role, x) in new[] { (2, "D-1583", HumanRole.ClassD, 1.0f), (3, "Dr. Amsel", HumanRole.Scientist, 2.0f) })
        {
            _souls.Add(new Soul { Id = id, Who = who, Role = role, Key = role == HumanRole.Scientist ? 3 : 0 }); int k = id - 2; var it = Item("Filled Soul Jar", SoulTemp, Shelf + new Vector3(-0.25f + k * 0.5f, top + 0.01f, -0.02f)); it.Data.State = id; it.Data.State2 = Code(_souls[^1]);
            Model("chair158", new Vector3(x, 0, 10.6f), 0, true); var n = _sat[k] = Human(role == HumanRole.Scientist ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, new Vector3(x, 0, 10.5f), 0, "Empty 158-" + (k + 1)); Seat(k); if (Annex.PhotoMode) n.Visible = false; int kk = k; (_satClick[k] = Click(n, 2, () => Say("They're warm, and they're breathing. The eyes are open. There's nobody in there to look back.", 5), () => _sat[kk] is { IsDead: false, State: 99 })).Roams = true;
        }
        // somebody to start with: a sedated D-class strapped down (user 2026-12-27: nobody was ever on the table, and nothing said how it's worked)
        _me = this; _sub = Human(NpcHuman.Kind.ClassD, Table + OnTable, -90, "D-1590"); _sub.MakeAutonomous(HumanRole.ClassD, _sub.GlobalPosition, 0); _sub.NoGroup = true; _sub.KnockedOut = Sedated; _sub.SetFrame(19); if (Annex.PhotoMode) _sub.Visible = false; Click(_sub, 2.2f, () => Say("D-1590. Asleep: somebody has given them something. They've been signed for, and there's a jar ordered.", 5), () => _sub is { IsDead: false, DisplayName: "D-1590" } n && n.KnockedOut is > 0 and <= Empty && Near(n) < 1.6f).Roams = true;
        MakeRiders(); MakeWisp(); _straps = Model("straps158", Table, 0); if (Annex.PhotoMode) _straps.Visible = false;
        WallMount(Kit.Plate("1  SWITCH ON. WAIT FOR THE GREEN LAMP.\n2  EMPTY JAR IN THE SLOT.\n3  SUBJECT ON THE TABLE. (AN ITEM IN CUSTODY:\n    WITHIN 2 METRES OF IT. IT COMES TO THE NOISE.)\n4  LOWER THE CLAW.\nTO PUT BACK: FULL JAR IN, EMPTY BODY BY THE TABLE.", new Vector3(hw - 0.004f, 1.75f, 5.75f), -90, 1.15f, AnnexPlates.Style.White), "158 steps");
        if (Loop("SFX\\Music\\096.ogg", Table, 7, -9) is { } c) { c.Autoplay = false; _cry = c; } _ch = new Heard(_cry, -9);
        var prev = Inventory.ExtraCombine; Inventory.ExtraCombine = (inv, a, b) => Charge(a, b) || Charge(b, a) || prev?.Invoke(inv, a, b) == true; Show();
    }
    void RBoxStand(Vector3 at) => Kit.Box(at + new Vector3(0, 0.38f, 0), new Vector3(0.42f, 0.75f, 0.42f), AnnexKit.Mat("metal3.jpg", new Color(0.6f, 0.6f, 0.6f)));
    static readonly Vector3 OnTable = new(0.75f, 0.8f + 0.72f, 0); const float Sedated = 9e5f;   // (three and a half hours)
    void Seat(int k) { if (_sat[k] is not { } n) return; n.State = 99; n.SetFrame(210); var seat = W(new Vector3(k == 0 ? 1.0f : 2.0f, 0.56f, 10.52f)); n.PoseHook = m => Scp056.SitChair(m, seat, 0.3f); }
    static bool Charge(ItemNode jar, ItemNode to)
    {
        if (jar.Data.TempName != SoulTemp) return false; string n = to.Data.Template.Name, t = to.Data.TempName; float full = n is "S-NAV Navigator" or "S-NAV 300 Navigator" or "S-NAV 310 Navigator" || n is "Radio Transceiver" or "O5 Radio" && t is not ("fineradio" or "veryfineradio") || t == "scp010remote" ? 100 : t is "nvgoggles" or "supernv" ? 1000 : 0;
        if (full == 0) return false; to.Data.State = full; Say("You hold them together. The jar dims, and brightens again. The battery's full.", 5); return true;
    }
    Soul? Of(int id) => _souls.Find(s => s.Id == id);

    // what the jar's label says goes with the item (State2, saved and sent to joiners): 1-3 people, 1000 + number an SCP, its
    // suffix in the hundredths (.02 "-2", .50 "-A")
    static float Code(Soul s)
    {
        string scp = s.Kind != "human" ? Num(s.Kind) : s.Who.StartsWith("SCP-") ? s.Who[4..] : "";
        var p = scp.Split('-'); if (!int.TryParse(p[0], out int num)) return s.Role switch { HumanRole.Scientist => 2, HumanRole.Guard => 3, _ => 1 };
        float tail = p.Length < 2 || p[1] == "" ? 0 : int.TryParse(p[1], out int k) ? Mathf.Clamp(k, 0, 49) : char.IsAsciiLetterUpper(p[1][0]) ? 50 + p[1][0] - 'A' : 0; return 1000 + num + tail / 100f;
    }
    /// <summary>What a filled jar's label reads: "D-Class", "Researcher", "MTF Guard", "SCP-096"; nothing if it isn't known.</summary>
    public static string LabelOf(float code)
    {
        if (code < 1000) return (int)code switch { 1 => "D-Class", 2 => "Researcher", 3 => "MTF Guard", _ => "" };
        int all = Mathf.RoundToInt(code * 100), num = all / 100 - 1000, tail = all % 100; return $"SCP-{num:000}" + (tail == 0 ? "" : tail < 50 ? $"-{tail}" : $"-{(char)('A' + tail - 50)}");
    }
    /// <summary>Writes it on the paper band round a jar, a letter at a time so that it bends with the glass; a jar without one has no band.</summary>
    public static void WriteLabel(Node3D jar, float code, bool inHand = false)
    {
        if (jar.FindChild("Tag", true, false) is not Node3D tag) return; string t = LabelOf(code); if (tag.Visible != (t != "")) tag.Visible = t != ""; if (t == "" || t == tag.GetMeta(Sn.Of("reads"), "").AsString()) return; tag.SetMeta(Sn.Of("reads"), t); if (jar.FindChild("Soul", true, false) is { } glow) Tint(glow, Hue(code), inHand);
        for (int k = 0; k < 3; k++) for (int i = 0; i < LabelLen; i++) if (tag.GetNodeOrNull<Label3D>("C" + (k * LabelLen + i)) is { } l) { if (inHand) { l.NoDepthTest = true; l.AlphaCut = Label3D.AlphaCutMode.Disabled; l.RenderPriority = 20; } l.Text = i < t.Length ? t[i].ToString() : ""; float a = k * Mathf.Tau / 3 + (i - (t.Length - 1) / 2f) * 0.155f; l.Position = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.0418f; l.Rotation = new Vector3(0, a, 0); }
    }
    public const int LabelLen = 10;
    float _labT;
    void Labels(float dt)
    {
        if ((_labT -= dt) > 0) return; _labT = 0.5f; bool host = !ScpcbD.Game.GameRoot.NetPuppet;
        foreach (var it in Inv.WorldItems) if (GodotObject.IsInstanceValid(it) && it.Data.TempName == SoulTemp) { if (host && it.Data.State2 == 0 && Of((int)it.Data.State) is { } s) it.Data.State2 = Code(s); if (it.Visible) WriteLabel(it, it.Data.State2); }   // (jars of older saves get theirs here)
    }
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName != SoulTemp || Of((int)it.Data.State) is not { } s) return false; Say(s.Kind == "human" ? $"Somebody has scratched a name into the collar: {s.Who}. It comes over to your side of the glass." : s.Kind == "096" ? "It keeps to the far side of the glass, and shakes." : "It doesn't move the way the others do. It's waiting for you to put it down.", 6); return true;
    }

    // ---------------------------------------------------------------- the console

    bool _mains = true; float _mt; bool Mains => (_mt = 0) == 0 && (_mains = AnnexWorld.Mains(A, W(Con + Vector3.Up))); bool Ready => _power >= BootLen;
    /// <summary>Is the machine running, with this spot in its room? Its noise covers everything SCP-165 minds about the lamps.</summary>
    public static bool Hums(Vector3 at) => _me is { } m && GodotObject.IsInstanceValid(m._drop) && m._power >= 0 && m.InsideLocal(m.L(at), 0.6f);
    /// <summary>The way in through this room's own two doors, for something heading for a spot in here (its doors are no part of the waypoint net).</summary>
    public static Vector3 WayIn(Vector3 at, Vector3 goal) => _me is { } m && GodotObject.IsInstanceValid(m._drop) && (m.InsideLocal(m.L(goal)) || m.InsideLocal(m.L(at), 0.6f)) ? AnnexWorld.Via(m, at, goal, new Vector2(2.0f, Z1)) : goal;
    /// <summary>Where the noise calls it to, for something that listens to the floor: by the table.</summary>
    public static Vector3? Call(Vector3 from) => _me is { } m && GodotObject.IsInstanceValid(m._drop) && m._power >= 0 && !m._still.ContainsKey("165") && m.W(Table + new Vector3(0, 0.1f, -1.35f)) is var t && t.DistanceTo(from) < 45 && Mathf.Abs(t.Y - from.Y) < 3 ? t : null;
    string Next() => "\n\nNEXT: " + (_power < 0 ? "switch it on." : !Ready ? $"wait for the green lamp (about {(int)Mathf.Ceil((BootLen - _power) / 10) * 10} seconds)." : _jar == 0 ? "put a jar in the slot: an empty one to take a soul out, a full one to put it back." : _jar == 1 ? Subject().n is { } n ? $"lower the claw. It will take {(n is NpcHuman h ? h.Is035 ? "SCP-035" : h.DisplayName : "SCP-" + Num(Subject().kind))}." : "get somebody living, or an SCP that thinks, within two metres of the table." : Bodies().Any() ? "put it into the empty body, or take the jar out and keep it." : "bring an empty body to the table, or take the jar out and keep it.");
    void Touch()
    {
        if (_w >= 0) { A.Ui.ShowDialog("SCP-158", "The arm is working.", new[] { "Cut the power", "Leave it" }, i => { if (i == 0) Off(true); }); return; }
        var opt = new List<(string, Action)>(); string text;
        if (_power < 0) { text = "The dial's at nothing."; opt.Add(("Switch it on", On)); }
        else if (!Ready) { text = $"Something behind the panel is winding itself up. The dial's about {(int)(_power / BootLen * 10)} tenths of the way round."; opt.Add(("Switch it off", () => Off(false))); }
        else
        {
            text = "The dial's all the way round, and a green lamp is lit. " + (_jar == 0 ? "The jar slot is empty." : _jar == 1 ? "There's an empty jar in the slot." : Of(_jar) is { } s ? (s.Kind == "human" ? $"There's a jar in the slot. The collar says {s.Who}." : "There's a jar in the slot, and what's in it is watching the arm.") : "");
            if (_jar == 1) opt.Add(("Lower the claw", Lower)); if (_jar > 1) { if (Bodies().FirstOrDefault() is { } empty) opt.Add(("Put it into the empty person", () => Give(empty, ""))); foreach (var (k, n) in Husks().OrderBy(h => h.kind == Of(_jar)?.Kind ? 0 : 1).Take(3)) opt.Add((k == Of(_jar)?.Kind ? "Put it back where it came from" : $"Put it into SCP-{Num(k)}'s body", () => Give(n, k))); }
            if (_jar == 1 && Players.Multi && Players.All.Any(p => p != Player && Near(p) < 2.2f && p.KillTimer >= 0)) opt.Add(("Move your friend into the empty body", Swap)); opt.Add(("Switch it off", () => Off(false)));
        }
        if (_jar == 0) foreach (var it in Inv.Slots.Where(s => s?.Data.TempName is JarTemp or SoulTemp).Select(s => s!).DistinctBy(s => s.Data.TempName == JarTemp ? 1 : s.Data.State).Take(4)) opt.Add((it.Data.TempName == JarTemp ? "Put in an empty jar" : Of((int)it.Data.State) is { Kind: "human" } s ? $"Put in {s.Who}'s jar" : LabelOf(it.Data.State2) is { Length: > 0 } nm ? $"Put in the {nm} jar" : "Put in the other jar", () => { if (_jar != 0 || !Inv.Slots.Contains(it)) return; _jar = it.Data.TempName == JarTemp ? 1 : (int)it.Data.State; Inv.RemoveItem(it); Sound(AnnexMesh.AssetPath("jar158.wav"), Con + Vector3.Up, 7); Show(); }));
        else opt.Add(("Take the jar out", TakeJar)); opt.Add(("Leave it", () => { })); A.Ui.ShowDialog("SCP-158", text + Next(), opt.Select(o => o.Item1).ToArray(), i => { if (i >= 0 && i < opt.Count) opt[i].Item2(); });
    }
    void TakeJar() { if (_jar == 0 || _w >= 0) return; if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } var it = Item(_jar == 1 ? "Empty Soul Jar" : "Filled Soul Jar", _jar == 1 ? JarTemp : SoulTemp, PlayerLocal + Vector3.Up * 0.3f); it.Data.State = _jar == 1 ? 0 : _jar; if (Of(_jar) is { } inside) it.Data.State2 = Code(inside); _jar = 0; Inv.PickItem(it); Sound(AnnexMesh.AssetPath("jar158.wav"), Con + Vector3.Up, 7); Show(); }
    void On() { if (!Mains) { Say("Nothing. There's no power in here.", 4); return; } _power = 0; _bootS = 0; Sound("SFX\\Interact\\Button.ogg", Con + Vector3.Up, 6); Say("It starts up. It's very loud, and it isn't in any hurry.", 5); Show(); }
    void Off(bool cut) { bool was = _w >= 0; _power = -1; if (was) { Settle(); _wisp.Visible = false; _give = null; Free(); _w = -1; SayNear(W(Table), "The claw opens. Whatever it had goes back where it came from.", 5); } else if (cut) SayNear(W(Con), "SCP-158 goes dark.", 4); Show(); }
    float Near(Node3D n) { var l = L(n.GlobalPosition); return new Vector2(l.X - Table.X, l.Z - Table.Z).Length(); }
    IEnumerable<NpcHuman> Bodies() => NpcHuman.All.Where(n => Live.Here(n) && !n.IsDead && (n.KnockedOut > Empty || _sat.Contains(n) && n.State == 99) && Near(n) < Reach && InsideLocal(L(n.GlobalPosition), 0.2f)).OrderBy(Near);
    static Node3D? Frozen(string kind) => (Node3D?)(kind switch { "049" => (Node3D?)EventSystem.Current?.Scp049, "096" => EventSystem.Current?.Scp096, "106" => EventSystem.Current?.Scp106, "076" => AnnexAble.Body, "105" => AnnexOmega7.Iris, "165" => Scp165.Body, _ => Outside(kind) }) is { } n && GodotObject.IsInstanceValid(n) ? n : null;
    void Lower()
    {
        (_on, _onKind) = Subject(); if (_on is NpcHuman h) { if (_onKind == "human" && ScpAttack.NumberOf(h) != null && !h.Is035) { Say("The claw comes down, feels about, and goes up again. There's nothing in there it knows how to hold.", 6); _on = null; return; } }
        if (_on == null)
        {
            if (EventSystem.Current is { } ev && new Node3D?[] { ev.Scp173 }.Any(s => s != null && Near(s) < 2.4f)) Say("The claw taps on it, twice, and goes up again. There's nothing in it.", 5); else if (Near(Player) < 2.4f) Say("You could reach the lever and the table both. But there'd be nobody to put you back.", 6); else Say("There's nobody under the claw. It needs somebody living, or an SCP that thinks, within two metres of the table.", 6); return;
        }
        _w = 0; Hold(); WispColour(CodeOf(_onKind, _on as NpcHuman)); Sound(AnnexMesh.AssetPath("arm158.wav"), Table + Vector3.Up * 2, 12); if (Log) GD.Print($"[158] lowering on {_on.Name} ({_onKind})"); Show();
    }
    /// <summary>What the claw would go for: an SCP by the table first, then the nearest person who has anything in them.</summary>
    (Node3D? n, string kind) Subject()
    {
        foreach (var k in Takes) if (k != "035" && !_still.ContainsKey(k) && Frozen(k) is { Visible: true } s && Near(s) < 2.4f && Mathf.Abs(L(s.GlobalPosition).Y) < 3) return (s, k);
        return NpcHuman.All.Where(n => Live.Here(n) && !n.IsDead && !_still.Keys.Any(k => Frozen(k) == n) && n.KnockedOut <= Empty && !(_sat.Contains(n) && n.State == 99) && Near(n) < 2.4f && Mathf.Abs(L(n.GlobalPosition).Y) < 3).OrderBy(Near).FirstOrDefault() is { } h ? (h, h.Is035 ? "035" : "human") : (null, "human");
    }
    void Hold() { if (_on is NpcHuman q && Riding(q) != null) q.KnockedOut = 70 * (Work + 4); else if (_onKind is "human" or "035") { var n = (NpcHuman)_on!; n.KnockedOut = 70 * (Work + 4); n.GlobalPosition = W(Table + OnTable); n.Yaw = RootYawDeg - 90; n.Velocity = Vector3.Zero; } else _on!.ProcessMode = Node.ProcessModeEnum.Disabled; }
    void Free() { if (_on != null && GodotObject.IsInstanceValid(_on)) { if (_onKind is "human" or "035") ((NpcHuman)_on).KnockedOut = 70 * 3; else _on.ProcessMode = Node.ProcessModeEnum.Pausable; } _on = null; }
    void Lifted()
    {
        _w = -1; Settle(); _wisp.Visible = false; if (_on == null || !GodotObject.IsInstanceValid(_on)) { Show(); return; } var s = new Soul { Id = _next++, Kind = _onKind };
        if (_onKind is "human" or "035") { var n = (NpcHuman)_on; if (n.IsDead) { _on = null; Show(); return; } s.Who = n.DisplayName; s.Role = n.Role != HumanRole.None ? n.Role : n.Type == NpcHuman.Kind.Clerk ? HumanRole.Scientist : n.Type == NpcHuman.Kind.Guard ? HumanRole.Guard : HumanRole.ClassD; s.Key = n.KeyLevel; if (n.Is035) { n.Is035 = false; n.WearsScp = false; s.Who = ""; } _walk.RemoveAll(w => { if (w.body != n.Name.ToString()) return false; s.Kind = w.kind; return true; }); _folk.Remove(n.Name); if (Riding(n) is { } ridden) Dismount(ridden); else { n.KnockedOut = Empty * 100; n.Berserk = false; n.State = 0; n.Disguise = null; n.DisplayName = "Empty body"; } } else { _still[_onKind] = _on.GlobalPosition; if (_onKind == "096" && _on is Npc096 calm) calm.State = 0; }
        _souls.Add(s); _jar = s.Id; _on = null; Sound(AnnexMesh.AssetPath("jar158.wav"), Con + Vector3.Up, 9); SayNear(W(Table), s.Kind == "human" ? "It comes up out of them like breath on a cold day, and the jar takes it. They go on breathing." : s.Kind == "165" ? "It comes up out of the sand in one long thread, buzzing, and goes on coming. Then the jar is shut, and there's a heap of sand on the floor." : "It doesn't come easily. It takes hold of the table, and of the floor. Then it's in the jar, and what's left just stands there.", 7); if (Log) GD.Print($"[158] soul {s.Id} {s.Kind} {s.Who}"); Show();
    }
    void Thaw(string kind) { _still.Remove(kind); if (Frozen(kind) is { } n) n.ProcessMode = Node.ProcessModeEnum.Pausable; }
    void PutIn(NpcHuman? b) => Give(b, "");
    void Wake(NpcHuman b, Soul s)
    {
        for (int k = 0; k < 2; k++) if (_sat[k] == b) { b.PoseHook = null; b.PlaceAt(ToBlitz(W(new Vector3(k + 1.0f, 0.75f, 9.7f)))); }
        b.KnockedOut = 55; b.State = 0; b.Fear = 0; b.Berserk = false; b.SpeedScale = 1; b.Health = Mathf.Max(b.Health, 80); b.DisplayName = s.Kind == "human" ? s.Who : s.Kind == "105" ? "Iris" : "Subject 158-" + s.Kind; b.MakeAutonomous(s.Role == HumanRole.None ? HumanRole.ClassD : s.Role, b.GlobalPosition, s.Key); if (Log) GD.Print($"[158] {b.Name} wakes as {s.Kind} {s.Who}");
        if (s.Kind == "human") { b.Disguise = Riding(b) == null && Looks(b) != b.Role ? Looks(b) : null; _folk[b.Name] = (14, 0); SayNear(b, $"{s.Who}: \"I was in a very small room. I could see you. I could see all of you.\"", 6); return; }
        _walk.Add((b.Name, s.Kind)); b.NoGroup = true; b.State = 99; b.MaxHealth = b.Health = Mathf.Max(b.Health, s.Kind is "076" or "121" or "082" ? 200 : s.Kind == "106" ? 150 : 100);
        SayNear(b, s.Kind switch
        {
            "049" => "They look at their hands, both sides. \"This one is not cured,\" they say, in a voice you know.", "096" => "They slide down onto the floor and start to cry. You can look at them all you like.", "106" => "They get up slowly, smiling, and try to walk through the table. They can't. They stop smiling.", "076" => "They're off the table before the claw's all the way up.",
            "105" => "Iris: \"These aren't my hands.\"", "165" => "They lie with their ear to the floor. \"You're loud,\" they say, and there's sand in it. \"You're all so loud.\"", "173" => "They sit up, and see you looking, and stop. They've stopped halfway.", "939" => "\"Is somebody there?\" they say, in a woman's voice. They're a man. They open their eyes, very wide.",
            "966" => "They stand up and go and wait behind you, perfectly happy, in plain sight.", "066" => "They sit up. \"Eric?\"", "017" => "They get up without a sound, and look at the floor, and flinch away from the shape that's lying on it.", "023" => "They get up on all fours, think better of it, and stand. Don't look at their eyes.",
            "053" => "\"I've got big hands,\" they say, delighted.", "054" => "They cough, and cough, and look about for water.", "058" => "They start talking before they've started breathing.", "060" => "There's smoke coming up off them already.", "088" => "They stand, and wait for everybody else to stop standing.",
            "114" => "\"Oh,\" she says, out loud. She looks as if she'd dropped something.", "121" => "They try all four corners, one at a time, and there are only two.", "126" => "She holds a hand up in front of her face. \"Is that ME?\"", "056" => "They look down at themselves. \"No,\" they say. \"Absolutely not. Another one.\"",
            "069" => "\"Nobody died?\" they say. \"Nobody died, for this one?\"", "073" => "They touch their forehead, and sigh. \"Yes,\" he says. \"Still.\"", "082" => "\"Mon Dieu,\" they say, taking hold of what used to be a stomach. \"I have been robbed.\"", _ => "\"Oh,\" they say, touching their face. \"Oh, this is much better.\"",
        }, 6);
    }
    /// <summary>Co-op: a teammate goes across to an empty body in one piece; nobody waits in a jar with nothing to do.</summary>
    void Swap() { var p = Players.All.Where(q => q != Player && q.KillTimer >= 0).OrderBy(Near).FirstOrDefault(); var b = Bodies().FirstOrDefault(); if (p == null || Near(p) > 2.2f) return; if (b == null) { Say("There's no empty body near the table.", 4); return; } for (int k = 0; k < 2; k++) if (_sat[k] == b) { b.PoseHook = null; b.State = 0; } var at = b.GlobalPosition; var from = p.GlobalPosition; b.KnockedOut = Empty * 100; b.GlobalPosition = from + Vector3.Up * 0.05f; p.Teleport(at + Vector3.Up * 0.1f, p.Rotation.Y); p.Injuries = 0; p.Bloodloss = 0; p.Disguise = b.Role is HumanRole.Guard or HumanRole.Scientist || b.Type == NpcHuman.Kind.Clerk ? HumanRole.Scientist : null; Sound(AnnexMesh.AssetPath("lift158.wav"), Table + Vector3.Up, 12); using var f = Players.FocusOn(p); Say("For a moment there's glass all round you. Then there isn't, and nothing hurts, and your hands are the wrong size.", 7); }

    // ---------------------------------------------------------------- every tick

    void Strap() => _straps.Visible = !Annex.PhotoMode && Live.Here(_sub) && _sub!.KnockedOut > 0 && !_sub.IsDead && Near(_sub) < 1.4f && L(_sub.GlobalPosition).Y > 0.9f;
    void Show() { _jarN.Visible = _jar == 1; _soulN.Visible = _jar > 1; if (Of(_jar) is { } lab) WriteLabel(_soulN, Code(lab)); _ready.Visible = Ready; _boot.Visible = _power >= 0 && !Ready; _lit.Visible = Ready; }
    void Pose() { float k = _w < 0 ? 0 : _w < 3 ? _w / 3 : _w < 6 ? 1 : Mathf.Max(0, 1 - (_w - 6) / 3); _drop.Position = new Vector3(0, -1.05f * Mathf.SmoothStep(0, 1, k), 0); float c = _w < 2.4f ? 0 : _w < 3.6f ? (_w - 2.4f) / 1.2f : 1; if (_w < 0) c = 0.25f; foreach (var n in _claw) n.RotationDegrees = new Vector3(Mathf.Lerp(-16, 13, c), 0, 0); _needle.RotationDegrees = new Vector3(0, 0, _power < 0 ? 120 : Mathf.Lerp(120, -120, Mathf.Min(1, _power / BootLen)) + 3 * Mathf.Sin(_t * 17)); }
    void Lamp()
    {
        var me = Players.Local; if (me?.Camera == null) return; bool on = me.Inv?.SelectedItem?.Data.TempName == SoulTemp && me.KillTimer >= 0; if (on && (_lamp == null || !GodotObject.IsInstanceValid(_lamp))) { _lamp = new OmniLight3D { LightColor = new Color(1f, 0.86f, 0.62f), LightEnergy = 1.1f, OmniRange = 7, LightCullMask = ~AnnexHeldView.ViewLayer, Position = new Vector3(0.17f, -0.2f, -0.3f) }; me.Camera.AddChild(_lamp); } if (_lamp != null && GodotObject.IsInstanceValid(_lamp)) { _lamp.Visible = on; if (on) _lamp.LightColor = Hue(me.Inv!.SelectedItem!.Data.State2).Lerp(Colors.White, 0.25f); if (on) _lamp.LightEnergy = 1.05f + 0.12f * Mathf.Sin(_t * 2.1f) * Mathf.Sin(_t * 0.7f); }
    }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; Pose(); Lamp(); Labels(dt); if (!Annex.PhotoMode) { Minds(dt); Folk(dt); } if (Annex.PhotoMode) { _lit.Visible = true; return; } if ((int)(_t * 2) != (int)((_t - dt) * 2)) Strap();
        if (_power >= 0) { bool was = Ready; _power += dt; if ((_mt += dt) > 0.5f && !Mains) { Off(true); return; } if (!Ready) foreach (var p in Players.All) if (InsideLocal(L(p.GlobalPosition))) p.PlayerSoundVolume = Mathf.Max(p.PlayerSoundVolume, 5); if (!Ready && (_bootS -= dt) <= 0) { _bootS = 8.6f; Sound(AnnexMesh.AssetPath("boot158.wav"), Con + Vector3.Up, 24); } if (!was && Ready) { Show(); Sound("SFX\\Interact\\Beep.ogg", Con + Vector3.Up, 12); SayNear(W(Con), "The noise settles to a hum. A green lamp comes on.", 5, 8); } }
        if (_w >= 0 && _give != null) { _w += dt; if (!GodotObject.IsInstanceValid(_give)) { _give = null; _w = -1; Show(); } else if (_w >= Work) Given(); else Working(_give, _giveKind == "" ? "human" : _giveKind, true, dt); } else if (_w >= 0) { float w0 = _w; _w += dt; if (_on == null || !GodotObject.IsInstanceValid(_on)) { _w = -1; Show(); } else { if (w0 < 3.4f && _w >= 3.4f) Sound(AnnexMesh.AssetPath("lift158.wav"), Table + Vector3.Up, 13); if (_w >= Work) Lifted(); else if (_w >= 0) Working(_on, _onKind, false, dt); } }
        foreach (var (k, at) in _still) if (Frozen(k) is { } n) { if (n.ProcessMode != Node.ProcessModeEnum.Disabled) n.ProcessMode = Node.ProcessModeEnum.Disabled; if (n.GlobalPosition.DistanceSquaredTo(at) > 0.01f && n != _fxN) n.GlobalPosition = at; } Rides(dt, ft);
        NpcHuman? crying = null; for (int i = _walk.Count - 1; i >= 0; i--)
        {
            var (name, kind) = _walk[i]; var b = Body(name); if (b == null || !b.IsDead) { if (kind == "096" && b != null) crying = b; continue; } _walk.RemoveAt(i); _dead.Add(kind); SayNear(b, kind == "105" ? "Iris is dead. The body she was born in goes on standing where you left it." : $"It takes a long breath, and that's the last of it. SCP-{Num(kind)} is dead. The thing it used to walk about in goes on standing there.", 8, 12); if (Log) GD.Print($"[158] SCP-{kind} dead for good");
        }
        if (crying != null && _cry != null) _cry.GlobalPosition = crying.GlobalPosition; _ch!.Play(crying != null); _ch.Hear(this, dt);
    }
    static NpcHuman? Body(string name) => NpcHuman.All.FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.Name.ToString() == name);
    public override void JoinerTick(float dt) { _t += dt; Lamp(); Labels(dt); _ch!.Hear(this, dt); }

    public override void SaveLive(Dictionary<string, string> into)
    {
        into[Live.Key("158")] = Live.Of(_power, _jar, _next, string.Join(",", _dead)); into[Live.Key("158") + ".souls"] = Live.List(_souls, s => Live.Of(s.Id, s.Kind, s.Who, s.Role, s.Key)); into[Live.Key("158") + ".walk"] = Live.List(_walk, w => Live.Of(w.body, w.kind)); into[Live.Key("158") + ".still"] = Live.List(_still, s => Live.Of(s.Key, s.Value));
        for (int k = 0; k < 2; k++) into[Live.Key("158") + ".sat" + k] = Live.Person(_sat[k]); into[Live.Key("158") + ".sub"] = Live.Person(_sub); into[Live.Key("158") + ".ride"] = Live.List(_rides, r => Live.Of(r.Body, Array.IndexOf(_riders, r.R), r.Off)); for (int k = 0; k < _riders.Length; k++) into[Live.Key("158") + ".rider" + k] = Live.Person(_riders[k]); into[Live.Key("158") + ".folk"] = string.Join(",", _folk.Keys);
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "158", 4, out var g)) return; _power = g.F(0); _jar = g.I(1); _next = g.I(2); _dead.Clear(); foreach (var d in g.S(3).Split(',', StringSplitOptions.RemoveEmptyEntries)) _dead.Add(d); _souls.Clear(); foreach (var s in Live.Each(from, "158", ".souls")) _souls.Add(new Soul { Id = s.I(0), Kind = s.S(1), Who = s.S(2), Role = s.E<HumanRole>(3), Key = s.I(4) });
        _rideIn.Clear(); foreach (var w in Live.Each(from, "158", ".ride")) _rideIn.Add((w.S(0), w.I(1), w.F(2))); _walk.Clear(); foreach (var w in Live.Each(from, "158", ".walk")) _walk.Add((w.S(0), w.S(1))); _still.Clear(); foreach (var s in Live.Each(from, "158", ".still")) _still[s.S(0)] = s.V(1); Show();
    }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { Live.Back(this, from, ".sub", ref _sub, items); for (int k = 0; k < 2; k++) if (Live.Back(this, from, ".sat" + k, ref _sat[k], items) && _sat[k] is { } n) { if (n.State == 99 && !n.IsDead && !n.Autonomous) Seat(k); else n.PoseHook = null; } foreach (var r in _rides.ToList()) Dismount(r); for (int k = 0; k < _riders.Length; k++) if (Live.Back(this, from, ".rider" + k, ref _riders[k], items) && _riders[k] is { } r) { r.BodyHidden = true; if (!_rideIn.Any(x => x.who == k) || r.IsDead) { _rideIn.RemoveAll(x => x.who == k); Park(r); } } _rideT = 0; _folk.Clear(); if (from.TryGetValue(Live.Key("158") + ".folk", out var fs)) foreach (var f in fs.Split(',', StringSplitOptions.RemoveEmptyEntries)) _folk[f] = (20, 0); }
    readonly List<(string body, int who, float off)> _rideIn = new();
    public override string Describe() => $"power {_power:0.0} jar {_jar} work {_w:0.0} on {_on?.Name} souls [{string.Join(", ", _souls.Select(s => $"{s.Id}:{s.Kind}:{s.Who}"))}] walk [{string.Join(", ", _walk)}] still [{string.Join(",", _still.Keys)}] dead [{string.Join(",", _dead)}] bodies {Bodies().Count()} sub {(Live.Here(_sub) ? $"{_sub!.DisplayName}@{L(_sub.GlobalPosition):0.00} ko {_sub.KnockedOut:0}" : "gone")} next '{Next().Trim()}' sat {string.Join("/", _sat.Select(n => n == null ? "-" : $"{n.State}{(n.IsDead ? "x" : "")}{n.DisplayName}@{L(n.GlobalPosition):0.0}"))}";

    int _tst; NpcHuman? _tn; public override int StepTest => 24;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 158 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        void Full() { _power = BootLen; _jar = 1; Show(); } if (_tst == 1) Go(Con + new Vector3(0, 0, 1.2f), 0);
        switch (arg)
        {
            case { Length: 4 } when arg[0] == 'm': MindTest(arg[1..], P); break;
            case { Length: 4 } when arg[0] == 'b': BodyTest(arg[1..], P); break;
            case "lifts": LiftShots(new[] { "173", "076", "106", "105", "966", "human" }, P); break;
            case "minds": MindShots(new[] { "096", "939", "165", "082", "017", "049" }, P); break;
            case { Length: 4 } when arg[0] == 'c': _mix = arg[1..] == "053" ? "076" : "053"; BodyTest(arg[1..], P); break;
            case "state": if (_tst == 3) { P(A.PressAt(W(Con + new Vector3(0, 1.05f, 0.2f)))); P(Describe()); } break;
            case "labels":
                if (_tst == 2) { foreach (var (k, w, r) in new[] { ("human", "D-1", HumanRole.ClassD), ("human", "Dr. A", HumanRole.Scientist), ("human", "B", HumanRole.Guard), ("human", "SCP-039-A", HumanRole.None), ("human", "SCP-084-1", HumanRole.None), ("076", "", HumanRole.None), ("165", "", HumanRole.None) }) P($"{k} {w} {r} -> '{LabelOf(Code(new Soul { Kind = k, Who = w, Role = r }))}'"); foreach (var (id, kind, x) in new[] { (50, "076", -0.12f), (51, "165", 0.12f) }) { _souls.Add(new Soul { Id = id, Kind = kind }); Item("Filled Soul Jar", SoulTemp, Shelf + new Vector3(x, 1.07f, -0.02f)).Data.State = id; } }
                if (_tst == 9) { var j = Item("Filled Soul Jar", SoulTemp, PlayerLocal + Vector3.Up); j.Data.State = 50; Inv.PickItem(j); Inv.SelectedItem = j; }
                if (_tst == 6) foreach (var it in Inv.WorldItems.Where(i => i.Data.TempName == SoulTemp)) P($"{ScpcbD.Player.Inventory.ShownName(it.Data)} band '{it.FindChild("Tag", true, false)?.GetMeta(Sn.Of("reads"), "")}'"); break;
            case "boot": if (_tst == 2) { On(); P(Describe()); _power = BootLen - 3; } if (_tst == 14) P(Describe() + " | " + Messages.Text); if (_tst == 15) { Off(false); P(Describe()); } break;
            case "npc":
                if (_tst == 2) { Full(); _tn = Human(NpcHuman.Kind.ClassD, Table + new Vector3(0, 0, -1.2f), 0, "D-1589"); _tn.State = 99; Lower(); P(Describe()); } if (_tst == 14) _w = Work - 1; if (_tst == 14) P($"on the table at {L(_tn!.GlobalPosition):0.00}");
                if (_tst == 18) { P(Describe() + " | " + Messages.Text); TakeJar(); var r = Item("Radio Transceiver", "radio", PlayerLocal + Vector3.Up); r.Data.State = 3; P($"charge {Charge(Inv.Slots.First(s => s?.Data.TempName == SoulTemp)!, r)} radio {r.Data.State}"); var j = Inv.Slots.First(s => s?.Data.TempName == SoulTemp)!; _jar = (int)j.Data.State; Inv.RemoveItem(j); PutIn(_sat[0]); } if (_tst is 21 or 25) P(Describe() + $" | {Messages.Text} | {_sat[0]!.BrainState}"); break;
            case "scp":
                if (_tst == 2) { Full(); P($"scps {string.Join(",", Takes.Where(k => Frozen(k) != null))}"); if (EventSystem.Current?.Spawn096(ToBlitz(W(Table + new Vector3(0, 0.7f, -1.3f)))) is { } o) { o.GlobalPosition = W(Table + new Vector3(0, 0.7f, -1.3f)); o.Visible = true; } Lower(); P(Describe() + " | " + Messages.Text); } if (_tst == 6 && _w >= 0) _w = Work - 1; if (_tst == 11) { P(Describe()); if (_jar > 1) PutIn(Bodies().FirstOrDefault()); } if (_tst == 15) P(Describe() + $" inj {Player.Injuries:0.0}"); if (_tst == 18 && _walk.Count > 0) Body(_walk[0].body)?.Hurt(500); if (_tst == 22) P(Describe() + " | " + Messages.Text); break;
            case "table": if (_tst == 2) { P(Describe()); Full(); P(Next().Trim()); Lower(); } if (_tst == 6) _w = Work - 1; if (_tst == 10) P(Describe() + " | " + Messages.Text); if (_tst == 11) { PutIn(Bodies().FirstOrDefault()); } if (_tst == 14) P(Describe() + " | " + Messages.Text + " | " + _sub?.BrainState); break;
            case "sand":
                if (_tst == 1) { A.Modules.Find(m => m.Number == "165")?.OutTest(); _sub?.Vanish(); _power = BootLen - 8; PlayerController.GodMode = true; } if (_tst % 3 == 0 && _w < 0 && _jar < 2) { if (Ready && Subject().kind == "165") { _jar = 1; P(Next().Trim()); Lower(); _w = Work - 2; } P($"sand near table {(Scp165.Body is { } b ? Near(b) : -1):0.0} | {Messages.Text}"); } if (_jar > 1 && _walk.Count == 0 && _tst % 3 == 1) { P(Describe() + " | " + Messages.Text); PutIn(_sat[0]); P("then: " + Describe() + " | " + Messages.Text); } break;
            case "solo": if (_tst == 2) { Go(Table + new Vector3(0, 0, -1.2f)); Full(); } if (_tst == 4) { Lower(); P(Describe() + " | " + Messages.Text); } break;
            case "cut": if (_tst == 2) { Full(); _tn = Human(NpcHuman.Kind.ClassD, Table + new Vector3(0, 0, -1.2f), 0, "D-1589"); Lower(); } if (_tst == 10) Off(true); if (_tst is 11 or 24) P(Describe() + $" ko {_tn!.KnockedOut:0} | {Messages.Text}"); break;
        }
    }

    const string Manual = @"(the first pages are ash)

...TWENTY MINUTES from cold. We have it down to two. It complains.

...jar, 7.6 by 17.8 cm. No other jar. We tried another jar.

...the points go THROUGH the clothing and do NOT go through the skin. If there is any mark at all you have done it wrong and you must

...will continue to breathe, swallow and blink. It will not eat unless fed. It is NOT dead. Do not sign for it as dead.

...any vacant body. It needn't be the one it came from. The person will be...

IN AN ACCIDENT: CUT THE POWER. The claw opens. It goes back by itself, it wants to go ba

(the rest is burnt)";
    const string Notes = @"NOTES 158, DR. HALLORAN

A jar runs a wristwatch, a radio, or the lights in this room. We haven't found out for how long. The first one has been on my desk lamp for three years.

They come to the side of the glass you're on.

Amsel volunteered. I want it written down that he volunteered. He's third from the left and he's on the chair at the back, and I say good morning to both.

It doesn't ask what it's lifting. I put that in my report and got a one-line answer. They wanted to know how strong the glass was.";
    const string DocText = @"Item #: SCP-158

Object Class: Euclid

Special Containment Procedures: SCP-158 is kept in Operating Theater 07. Two guards are to be posted outside it at all times. Level 4 clearance is required to enter. In the event of an accident the power is to be cut at once.

Description: SCP-158 is a robotic arm fixed to a ceiling, ending in a claw with three points, and a console that runs it. It arrived with a manual, about half of which has burnt.

It removes something from a living person and stores it in a glass jar. The something gives off light and a small, steady current. We have a word for it, and the word isn't in the budget.

The person goes on breathing. They don't respond to anything.

What has been taken out can be put back. It can also be put into somebody else who has been emptied, and then they get up, and answer to the other name.

Addendum: it has been asked whether this would work on other items in our custody. Permission has not been given. The question has been asked four times.";
}
