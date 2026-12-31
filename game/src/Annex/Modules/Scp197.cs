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
/// SCP-197 "The Greenhouse" (Sorts). User-approved card 2026-12-22: an old glasshouse, taken down and put up again indoors, where every plant is awake, and kind, and wants to know how you are. It's quiet in here:
/// your nerves and your legs come back. Water them and they'll give you something for it. What has been grown elsewhere (SCP-038's copies, SCP-143's wood) wakes up too. The ivy on the back wall is every bit as
/// friendly as the others, and it does like company, and you shouldn't stand near it for long. It isn't particular about whether it's you.
/// </summary>
public sealed class Scp197 : AnnexModule
{
    public override string Number => "197";
    public override string Title => "The Greenhouse";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8.8f;
    public override float Depth => 12.0f;
    public override int EntranceKey => 2;   // Safe, no level named

    public const string Fruit = "fruit197", Primrose = "primrose197"; const float H = 3.7f, Reach = 1.9f; static Scp197? _me; public static readonly HashSet<ItemInstance> Grown = new(); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.3f, 0.05f, 5.0f), new Vector3(3.12f, 0.85f, 7.6f)); public override float? PhotoFov => 36;
    public static void RegisterItems() { const float S = 1f / Units.BlitzToMeters; ItemTemplates.Register("Orange Fruit", Fruit, "annexgen:fruit197", "annexgen:icon:fruit197", "", S).Snd(0); ItemTemplates.Register("Potted Primrose", Primrose, "annexgen:primrose197", "annexgen:icon:primrose197", "", S).Snd(1); }
    public static bool Holds(Vector3 at) => _me is { } m && GodotObject.IsInstanceValid(m.Root) && m.Root.IsInsideTree() && m.InsideLocal(m.L(at));

    // ---------------------------------------------------------------- who lives here

    sealed class Plant { public string Name = "", Model = ""; public Vector3 At; public float Top; public string[] Hello = null!, Chat = null!; public Node3D Node = null!; public Node3D? Fruit; public float Wet; public bool Ripe; public int Said; }
    readonly List<Plant> _plants = new()
    {
        new() { Name = "Maud", Model = "fern197", At = new(-2.9f, 0.82f, 3.2f), Top = 0.4f, Hello = new[] { "\"Oh, it's a person! Mind the drip, dear. Sit down, you look all in.\"", "\"There you are. I said that you'd be back, didn't I say?\"" }, Chat = new[] { "\"I was in a dentist's for eleven years. You hear it all, in a dentist's.\"", "\"Is it still going on out there? The shouting? You stay as long as you like.\"", "\"You want to drink more water. I tell everybody. It's the secret, it really is.\"" } },
        new() { Name = "Constance", Model = "rose197", At = new(-2.9f, 0.82f, 4.2f), Top = 0.5f, Hello = new[] { "\"You may look. That's what it's for.\"", "\"You've brought mud in. I don't mind. I like it.\"" }, Chat = new[] { "\"I was given away at a wedding. It didn't last. I did.\"", "\"Don't tell Maud, but she's going brown at the back.\"", "\"Smell. Go on. There. Now you've had one good thing today, whatever else happens.\"" } },
        new() { Name = "The Colonel", Model = "cactus197", At = new(-2.85f, 0.82f, 5.3f), Top = 0.45f, Hello = new[] { "\"Halt! Who goes... ah. One of ours. Carry on.\"", "\"Report.\"" }, Chat = new[] { "\"Sixty years on one window sill. Never gave an inch. Well. Four inches.\"", "\"Water? Once a month. Any more is showing off.\"", "\"If one of those things comes through that door, get behind me. I mean it. I've got spines.\"" } },
        new() { Name = "The Twins", Model = "tomato197", At = new(2.95f, 0.82f, 3.4f), Top = 0.9f, Hello = new[] { "\"It's somebody!\" \"It's SOMEBODY!\"", "\"Tell us a joke!\" \"No, we'll tell YOU one!\"" }, Chat = new[] { "\"Why did the tomato go red?\" \"Because it saw the salad dressing!\" They have to be left for a while, after that.", "\"What's outside?\" \"Is it bigger than this?\" \"Is it ALL inside?\"", "\"You can have one of ours if you water us.\" \"Have one of HIS.\"" } },
        new() { Name = "Seymour", Model = "seymour197", At = new(3.15f, 0, 7.6f), Top = 1.35f, Hello = new[] { "The big head comes round, and opens. \"Hello, love. You're not a fly, are you? No. Silly of me.\"", "\"Mind your fingers. I'd never forgive myself.\"" }, Chat = new[] { "\"People hear 'carnivorous' and they stop listening. It's flies. It's nearly all flies.\"", "\"I had a sandwich once. A lad called Tim dropped it. I think about that sandwich.\"", "\"You keep away from that back wall, love. She's lovely, and I'm very fond of her. Keep away.\"" } },
    };

    int _can, _pot = -1; readonly string[] _planted = { "", "" }; readonly Node3D?[] _potSprout = new Node3D?[2]; static readonly Vector3[] Pots = { new(2.95f, 0.82f, 4.42f), new(2.95f, 0.82f, 4.88f) }; Node3D _head = null!, _jaw = null!, _canNode = null!; float _t, _chat = 20;

    void Meet(Plant p)
    {
        if (p.Ripe) { p.Ripe = false; Fx("fruit", _plants.IndexOf(p), 0); var i = Item("Orange Fruit", Fruit, p.At + new Vector3(0, p.Top, -0.3f)); if (Inv.Slots.Any(x => x == null)) Inv.PickItem(i); Say($"{p.Name} lets go of it into your hand. \"There. You've earned that.\"", 5); return; }
        var o = new List<(string, Action)> { ("Talk for a bit.", () => Say($"{p.Name}: {p.Chat[p.Said++ % p.Chat.Length]}", 7)), ("What have you heard?", () => Say($"{p.Name}: {Gossip()}", 8)) }; if (_can > 0 && p.Wet <= 0) o.Add(("Water them.", () => { _can--; p.Wet = 30; Fx("water", p.At.X, p.At.Y + 0.2f, p.At.Z); Say(p.Model == "cactus197" ? "The Colonel: \"If you must. ...I say. That's rather good.\"" : $"{p.Name}: \"Ohh. Oh, that's the stuff. You're a good one. Wait there a minute.\"", 6); if (Log) GD.Print($"[197] {p.Name} is watered"); })); o.Add(("I should go.", () => { }));
        A.Ui.ShowDialog(p.Name, p.Hello[Mathf.Min(1, p.Said)], o.Select(x => x.Item1).ToArray(), k => { if (k >= 0 && k < o.Count) o[k].Item2(); });
    }
    /// <summary>What comes in through the vents: true, and about as exact as gossip ever is.</summary>
    string Gossip()
    {
        var me = Player.GlobalPosition; var m = AnnexVoid.Monsters(A).Where(x => GodotObject.IsInstanceValid(x) && x.Visible && x.GlobalPosition.DistanceTo(me) < 70).OrderBy(x => x.GlobalPosition.DistanceSquaredTo(me)).FirstOrDefault(); int dead = NpcHuman.All.Count(h => GodotObject.IsInstanceValid(h) && h.IsDead), folk = NpcHuman.All.Count(h => Live.Here(h) && !h.IsDead && h.Autonomous && h.GlobalPosition.DistanceTo(me) < 40);
        string What(Node3D n) => n switch { Npc173 => "something made of stone, that only walks when you're not looking", Npc106 => "that old man who leaves stains", Npc096 => "the tall one who's crying. Don't look at his face, dear, he's shy", Npc049 => "a gentleman in a beak. Very well spoken", Npc939 => "the red ones who do voices", _ => "somebody who isn't well" };
        string Near(float d) => d < 18 ? "just outside, the ferns say" : d < 40 ? "not far off" : "a good way away"; return (_g++ % 3) switch { 0 when m != null => $"\"There's {What(m)}. {char.ToUpper(Near(m.GlobalPosition.DistanceTo(me))[0]) + Near(m.GlobalPosition.DistanceTo(me))[1..]}.\"", 1 => folk == 0 ? "\"It's gone ever so quiet in the corridor. I don't care for it.\"" : $"\"I can feel feet. {(folk == 1 ? "One pair" : folk + " pairs")}, near enough to count. Some of them are running.\"", 2 when dead > 0 => $"\"The moss in the drains says that {(dead == 1 ? "one has" : dead + " have")} gone still, so far. We're sorry. We're always sorry.\"", _ => "\"Nothing at all today. Isn't that nice?\"" };
    }
    int _g;
    void Tap() { if (_can >= 3) { Say("It's full.", 2); return; } _can = 3; Fx("tap"); Say("You fill the can. Every leaf in the place turns to look.", 4); }

    // ---------------------------------------------------------------- the pots, and the primrose

    static bool Wakes(ItemNode? i) => i != null && (i.Data.TempName is Scp143.Sword or Scp143.Armour or Primrose || Grown.Contains(i.Data));
    void Plot(int k)
    {
        if (_planted[k] != "") { Say(_planted[k] switch { Scp143.Sword or Scp143.Armour => Of("\"I was a tree for three hundred years, and then a blade for one afternoon,\" the blossom says. \"I preferred the tree. Thank you.\"", "\"Is there rain here?\" it asks. \"I should like to hear some rain.\""), Primrose => Of("Beryl: \"I'm home! Did you miss me? I went ABROAD. I couldn't say a word the whole time.\"", "Beryl: \"You carried me so carefully. I noticed.\""), _ => Of("\"I'm a copy,\" says the thing in the pot. \"I know I am. But I'm the one who's here, so I'm making the best of it.\"", "\"It's nice to have roots again,\" it says. \"I was all edges.\"") }, 7); return; }
        var it = Inv.SelectedItem; if (!Wakes(it)) { Say(it == null ? "An empty pot, with good earth in it. Somebody's written ANYBODY? on the label." : "You hold it over the pot. Nothing in there wants it.", 5); return; }
        _planted[k] = it!.Data.TempName; string n = it.Data.Name; Inv.SelectedItem = null; AnnexVoid.RemoveItem(A, it); Fx("sprout", k, 1); Player.Injuries = Mathf.Max(0, Player.Injuries - 0.5f); Say(_planted[k] == Primrose ? "You put her back. The leaves shiver, and then they're off: \"I'm HOME! Oh, wait till I tell you, wait till I tell you...\"" : $"You press the {n.ToLowerInvariant()} into the earth. For a moment, nothing. Then it puts out a leaf, and the leaf looks at you.", 8); if (Log) GD.Print($"[197] {n} wakes in pot {k}");
    }
    static string Of(params string[] s) => s[Rand(0, s.Length - 1)];
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName == Fruit) { Inv.SelectedItem = null; AnnexVoid.RemoveItem(A, it); Player.Injuries = Mathf.Max(0, Player.Injuries - 1.2f); Player.Bloodloss = Mathf.Max(0, Player.Bloodloss - 35); Player.Stamina = 100; Say("It tastes like the best orange you ever had, on the best day you ever had it. The cuts on your hands have closed.", 7); return true; }
        if (it.Data.TempName != Primrose) return false; Say(PlayerInside ? Of("Beryl: \"Where are we going? Are we going OUT?\"", "Beryl: \"Not too near the ivy, if you don't mind. She's a dear, but she's a grabber.\"") : "It's a primrose in a pot. It doesn't say anything. You find that you're holding it carefully, all the same.", 6); return true;
    }

    // ---------------------------------------------------------------- she does like company

    // user 2026-12-30: it winds itself round whoever it has, and pulls them in. Round the ankles first (a few steps still get you out of that), then all the way up, then the wall
    const float Ankles = 6.5f, Grip = 11.5f, Pulls = 3.4f; float _by, _pull = -1, _fx, _fy, _fz; bool _warned, _vined; public override string[] PerPlayer => new[] { "_by", "_warned", "_pull", "_fx", "_fy", "_fz", "_vined" };
    sealed class Hold { public int Key, Slot = -1, Stage = 1; public Vector3 From; public float T; public IvyVines V = null!; } readonly List<Hold> _holds = new(); sealed class Caught { public Node3D N = null!; public Vector3 From; public float T; public int Key; } readonly List<Caught> _caught = new(); int _key = 100;
    /// <summary>The way of somebody being pulled in: held a moment, a tug, and then steadily to the wall and a little off the floor.</summary>
    Vector3 Way(Vector3 from, float t) { var l = L(from); float k = Mathf.Clamp((t - 0.9f) / (Pulls - 1.1f), 0, 1); k = k * k * (3 - 2 * k); float tug = t < 0.9f ? 0.05f * Mathf.Sin(t * 14) * (t / 0.9f) : 0.025f * Mathf.Sin(t * 17) * (1 - k); return W(new Vector3(l.X, l.Y + 0.22f * k * k, Mathf.Lerp(l.Z, Mathf.Max(l.Z, Depth - 0.36f), k) + tug)); }
    void Wind(float dt)
    {
        for (int i = _holds.Count - 1; i >= 0; i--)
        {
            var h = _holds[i]; h.T += dt; h.V.Grow = h.Stage == 0 ? h.V.Grow - dt * 1.1f : h.Stage == 1 ? Mathf.MoveToward(h.V.Grow, 0.56f, dt * 0.24f) : Mathf.MoveToward(h.V.Grow, 1, dt * (h.V.Grow < 0.45f ? 1.6f : 0.6f)); if (h.Stage == 2 && h.T > Pulls + 1.5f) h.Stage = 0; if (h.Stage == 0 && h.V.Grow <= 0) { h.V.Free(); _holds.RemoveAt(i); continue; }
            var at = h.From; if (h.Slot >= 0) { var p = Players.IsMe(h.Slot) ? Players.Local : Players.All.FirstOrDefault(q => q.Slot == h.Slot); if (p != null && p.KillTimer >= 0) h.From = at = p.GlobalPosition; } else at = Way(h.From, h.T); var l = L(at); h.V.Set(W(new Vector3(l.X, h.Slot >= 0 ? l.Y - 0.6f : l.Y - L(h.From).Y, l.Z)), dt);
        }
    }
    void Vine(int key, int slot, Vector3 at, int stage) => Fx("vine", key, slot, at.X, at.Y, at.Z, stage);
    void LetGo() { _by = 0; _pull = -1; _warned = false; if (_vined) { _vined = false; Vine(Player.Slot, Player.Slot, Player.GlobalPosition, 0); } }
    void Pull(float dt)
    {
        float was = _pull; _pull += dt; var at = Way(new Vector3(_fx, _fy, _fz), _pull); AnnexEffects.SpeedThisTick(0); Player.GlobalPosition = at; Player.Velocity = Vector3.Zero; Player.DropSpeed = 0; Player.CameraShake = Mathf.Max(Player.CameraShake, 1.2f + _pull);
        var d = W(new Vector3(L(at).X, 0, Depth + 1)) - at; float want = Mathf.Atan2(-d.X, -d.Z), yaw = Mathf.DegToRad(Player.YawDeg); Player.YawDeg = Mathf.RadToDeg(yaw + Mathf.Wrap(want - yaw, -Mathf.Pi, Mathf.Pi) * Mathf.Min(1, dt * 2.2f)); if ((int)(was / 0.6f) != (int)(_pull / 0.6f)) Fx("rustle", at.X, at.Y, at.Z);
        if (Player.BlinkTimer < 200) Player.BlinkTimer = 200;   // (no blinking through it)
        // the eyes: down at the legs as it climbs them, then dragged up to the leaves
        float look = _pull < 1.7f ? -1.0f : Mathf.Lerp(-1.0f, -0.05f, Mathf.Clamp((_pull - 1.7f) / 1.3f, 0, 1)); Player.SetPitch(Mathf.Lerp(Player.Pitch, look, Mathf.Min(1, dt * 4)));
        if (_pull < Pulls) return; _pull = -1; _by = 0; _vined = false; Player.KillAs(DeathKind.Engulf, W(new Vector3(L(at).X, 1, Depth)), "Subject D-9341 not found. The ivy in SCP-197 has asked for the lights to be left on a little longer at night. It says that its new friend is afraid of the dark."); if (Log) GD.Print("[197] the ivy picks the player");
    }
 readonly Dictionary<ulong, float> _close = new();
    bool Close(Vector3 at) => InsideLocal(L(at)) && L(at).Z > Depth - Reach;
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Player.KillTimer >= 0 && _pull >= 0) { Pull(dt); return; } if (Player.KillTimer < 0 || !PlayerInside) { LetGo(); return; } Player.Sanity = Mathf.MoveToward(Player.Sanity, 0, dt * 14); Player.Stamina = Mathf.Min(100, Player.Stamina + dt * 7);
        if (!Close(Player.GlobalPosition)) { _by = Mathf.Max(0, _by - dt * 2); if (_by <= 0) _warned = false; if (_vined && _by < Ankles) { _vined = false; Vine(Player.Slot, Player.Slot, Player.GlobalPosition, 0); } return; } _by += dt; if (_by > 4 && !_warned) { _warned = true; Say(Of("Seymour: \"Come away from there, love. Now, please.\"", "Maud: \"Not so near the back wall, dear! She doesn't mean it, but she doesn't let go!\"", "The Colonel: \"You there! Fall back! That's an order!\""), 5); Fx("rustle", Player.GlobalPosition.X, Player.GlobalPosition.Y, Player.GlobalPosition.Z); }
        if (_by > Ankles && !_vined) { _vined = true; Vine(Player.Slot, Player.Slot, Player.GlobalPosition, 1); } if (_by > 8) { AnnexEffects.SpeedThisTick(Mathf.Lerp(1f, 0.4f, Mathf.Clamp((_by - 8) / 3, 0, 1))); if (_by - dt <= 8) Say("Something soft has hold of your ankle. \"Don't go,\" it says, right by your ear. It sounds so pleased. \"You've only just got here.\"", 4); }
        if (_by > Grip) { var at = Player.GlobalPosition; (_fx, _fy, _fz) = (at.X, at.Y, at.Z); _pull = 0; Vine(Player.Slot, Player.Slot, at, 2); Fx("pull", at.X, at.Y, at.Z); Say("\"There,\" it says. \"There. That's better.\"", 4); }
    }
    void Reel(float dt)
    {
        for (int i = _caught.Count - 1; i >= 0; i--)
        {
            var c = _caught[i]; if (!GodotObject.IsInstanceValid(c.N)) { _caught.RemoveAt(i); continue; } c.T += dt; c.N.GlobalPosition = Way(c.From, c.T); if (c.T < Pulls) continue; _caught.RemoveAt(i); var p = c.N.GlobalPosition;
            if (c.N is NpcHuman h) { h.ProcessMode = Node.ProcessModeEnum.Inherit; SayNear(p, $"The ivy closes over {h.DisplayName} like a curtain. The other plants have all turned round to face the front.", 7); h.Die(true); h.Visible = false; } else { AnnexVoid.Take(c.N, 180); SayNear(p, "The whole wall leans out, and takes it in, and shuts. \"Oh,\" says the ivy, delighted. \"You're COLD.\"", 7); } if (Log) GD.Print($"[197] the ivy takes {c.N.Name}");
        }
    }
    void Ivy(float dt)
    {
        foreach (var n in AnnexVoid.Monsters(A).Where(m => GodotObject.IsInstanceValid(m) && m.Visible).Concat(NpcHuman.All.Where(h => Live.Here(h) && !h.IsDead && !h.Vanished && !h.Undying)).ToList())
        {
            ulong id = n.GetInstanceId(); if (!Close(n.GlobalPosition)) { _close.Remove(id); continue; } float t = _close[id] = _close.GetValueOrDefault(id) + dt; if (t < (n is NpcHuman ? 9 : 2.5f)) continue; _close.Remove(id); if (_caught.Any(c => c.N == n)) continue; var p = n.GlobalPosition; Fx("pull", p.X, p.Y, p.Z); Vine(++_key, -1, p, 2); if (n is NpcHuman h) { if (h.InParty) h.LeaveParty(); h.ProcessMode = Node.ProcessModeEnum.Disabled; } else AnnexVoid.Stun(n, Pulls + 1); _caught.Add(new Caught { N = n, From = p, Key = _key });
        }
        // people calm down in here
        foreach (var h in NpcHuman.All) if (Live.Here(h) && !h.IsDead && h.Fear > 0 && InsideLocal(L(h.GlobalPosition))) h.Fear = Mathf.Max(0, h.Fear - dt * 25);
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; Show(dt); Wind(dt); if (Annex.PhotoMode) return; Ivy(dt); Reel(dt); for (int i = 0; i < _plants.Count; i++) { var p = _plants[i]; if (p.Wet > 0 && (p.Wet -= dt) <= 0) { p.Ripe = true; Fx("fruit", i, 1); SayNear(W(p.At), $"{p.Name}: \"Here. This is for you.\"", 5); } }
        if (PlayerInside && (_chat -= dt) <= 0) { _chat = Rnd(28, 55); var p = _plants[Rand(0, _plants.Count - 1)]; if (Messages.Text == "") SayNear(W(p.At), _me038() ?? Of($"{p.Name} is humming something.", "The Twins: \"Are you still there?\" \"They're STILL there!\"", "Maud: \"Shoulders down, dear. That's it.\"", "\"Lovely light today,\" somebody says, and everybody agrees."), 5); }
    }
    string? _me038() { var c = NpcHuman.All.FirstOrDefault(h => Live.Here(h) && !h.IsDead && h.CopyOfPlayer && InsideLocal(L(h.GlobalPosition))); return c == null ? null : "Your copy puts a hand against the glass. \"It doesn't hurt in here,\" they say. \"I could stay in here.\""; }
    public override void JoinerTick(float dt) { Show(dt); Wind(dt); }
    void Show(float dt)
    {
        if (!PlayerInside) return; _t += dt; var to = Player.GlobalPosition; for (int i = 0; i < _plants.Count; i++) { var p = _plants[i]; p.Node.Rotation = p.Node.Rotation with { Z = 0.025f * Mathf.Sin(_t * 0.9f + i * 2), X = 0.02f * Mathf.Sin(_t * 0.7f + i) }; } for (int k = 0; k < 2; k++) if (_potSprout[k] is { Visible: true } s) s.Rotation = new Vector3(0, 0, 0.06f * Mathf.Sin(_t * 1.6f + k));
        var se = _plants[4]; var d = L(to) - (se.At + Vector3.Up * 1.2f); float yaw = Mathf.Atan2(-d.X, -d.Z) - se.Node.Rotation.Y; yaw = Mathf.Wrap(yaw, -Mathf.Pi, Mathf.Pi); _head.Rotation = new Vector3(Mathf.LerpAngle(_head.Rotation.X, 0.12f * Mathf.Sin(_t * 0.8f), dt * 3), Mathf.LerpAngle(_head.Rotation.Y, Mathf.Clamp(yaw, -1.7f, 1.7f), dt * 1.8f), 0.08f * Mathf.Sin(_t * 0.5f)); bool talk = Messages.Text.StartsWith("Seymour"); _jaw.Rotation = new Vector3(-(0.1f + 0.05f * Mathf.Sin(_t * 1.1f) + (talk ? 0.22f + 0.2f * Mathf.Sin(_t * 11) : 0)), 0, 0);
    }
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "fruit": if (_plants[(int)a[0]].Fruit is { } f) f.Visible = a[1] > 0; if (a[1] > 0) Sound("SFX\\Interact\\PickItem0.ogg", _plants[(int)a[0]].At, 4, 0.5f); break;
            case "water": Sound(AnnexMesh.AssetPath("water197.wav"), new Vector3(a[0], a[1], a[2]), 6); break;
            case "tap": Sound(AnnexMesh.AssetPath("water197.wav"), new Vector3(-Width / 2 + 0.3f, 0.9f, 7.4f), 6); break;
            case "vine": { int key = (int)a[0]; if (Log) GD.Print($"[197] vines {key} slot {a[1]} stage {a[5]}"); var at = new Vector3(a[2], a[3], a[4]); var h = _holds.FirstOrDefault(x => x.Key == key && x.Stage > 0); if (h == null) { if (a[5] < 1) break; var l = L(at); _holds.Add(h = new Hold { Key = key, Slot = (int)a[1], V = new IvyVines(Root, W(new Vector3(l.X, 0, Depth - 0.05f)), Root.GlobalBasis * Vector3.Forward) }); } h.From = at; h.Stage = (int)a[5]; h.T = 0; break; }
            case "pull": Sound(AnnexMesh.AssetPath("pull197.wav"), L(new Vector3(a[0], a[1], a[2])), 12); break;
            case "rustle": Sound(AnnexMesh.AssetPath("ivy197.wav"), L(new Vector3(a[0], a[1], a[2])), 10); break;
            case "sprout": { int k = (int)a[0]; _potSprout[k]?.QueueFree(); _potSprout[k] = a[1] > 0 ? Model("sprout197", Pots[k], k * 80) : null; Sound(AnnexMesh.AssetPath("ivy197.wav"), Pots[k], 4, 0.4f); break; }
        }
    }

    // ---------------------------------------------------------------- the glasshouse

    public override void Build()
    {
        _me = this; IvyVines.Ready(Root, new Vector3(0, 0.3f, Depth - 0.1f)); if (Building) Grown.Clear(); float hw = Width / 2; Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.72f, 0.62f, 0.5f)), AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.86f, 0.8f)), AnnexKit.Mat("ceiling.jpg", new Color(0.9f, 0.96f, 0.9f)), H);
        foreach (float z in new[] { 2.6f, 5.1f, 7.6f }) foreach (int s in new[] { -1, 1 }) Model("frame197", new Vector3(s * (hw - 0.002f), 0, z), s > 0 ? 90 : -90); foreach (float z in new[] { 3.0f, 6.2f, 9.4f }) { Model("daylamp197", new Vector3(0, H - 0.6f, z), 0); Kit.Light(new Vector3(0, H - 0.75f, z), new Color(1f, 0.97f, 0.84f), 5.0f, 8.5f, false, false); }
        Model("staging197", new Vector3(-2.95f, 0, 4.2f), -90); Kit.Collider(new Vector3(-2.95f, 0.41f, 4.2f), new Vector3(0.6f, 0.82f, 2.4f)); Model("staging197", new Vector3(2.95f, 0, 4.0f), 90); Kit.Collider(new Vector3(2.95f, 0.41f, 4.0f), new Vector3(0.6f, 0.82f, 2.4f));
        foreach (var p in _plants) { p.Node = Model(p.Model, p.At, p.At.X < 0 ? -90 : 90); p.Fruit = p.Node.FindChild("Fruit", true, false) as Node3D; if (p.Fruit == null) { p.Fruit = Model("fruit197", p.At + new Vector3(-0.32f, 0.72f, 0.05f), 0); } p.Fruit.Visible = false; var q = p; bool big = p.Model == "seymour197"; if (big) Kit.Collider(p.At + new Vector3(0, 0.6f, 0), new Vector3(0.55f, 1.2f, 0.55f)); ClickBox(p.At + new Vector3(0, p.Top * 0.6f, 0), big ? new Vector3(0.3f, 0.75f, 0.35f) : new Vector3(0.2f, p.Top * 0.6f, p.Model == "tomato197" ? 0.34f : 0.2f), 2.4f, () => Meet(q)); }
        _head = (Node3D)_plants[4].Node.FindChild("Head", true, false); _jaw = (Node3D)_plants[4].Node.FindChild("Jaw", true, false); for (int k = 0; k < 2; k++) { int i = k; Model("emptypot197", Pots[k], k * 40); ClickBox(Pots[k] + new Vector3(0, 0.15f, 0), new Vector3(0.14f, 0.16f, 0.14f), 2.4f, () => Plot(i)); } Turn(Item("Potted Primrose", Primrose, new Vector3(-2.9f, 0.825f, 3.7f)), 40);
        Model("tap197", new Vector3(-hw + 0.1f, 0.95f, 9.15f), -90); _canNode = Model("can197", new Vector3(-hw + 0.42f, 0, 9.15f), 20); ClickBox(new Vector3(-hw + 0.3f, 0.55f, 9.15f), new Vector3(0.3f, 0.6f, 0.25f), 2.2f, Tap); var be = Model("bench197", new Vector3(-3.6f, 0, 7.4f), -90); Kit.Collider(new Vector3(-3.6f, 0.23f, 7.4f), new Vector3(0.5f, 0.46f, 1.4f)); ClickBox(new Vector3(-3.6f, 0.55f, 7.4f), new Vector3(0.3f, 0.15f, 0.7f), 2.2f, () => { Player.Sanity = Mathf.MoveToward(Player.Sanity, 0, 250); Player.Stamina = 100; Drinks.BlurTimer = 0; Say("You sit down for a minute. Nobody wants anything. Somebody tucks a leaf over your knee.", 6); });
        Model("ivy197", new Vector3(0, 0, Depth - 0.004f), 0); Kit.Box(new Vector3(0, 0.0025f, Depth - Reach), new Vector3(Width - 0.5f, 0.005f, 0.08f), AnnexMesh.Solid(new Color(0.7f, 0.12f, 0.08f), 0.95f), 1, false); ClickBox(new Vector3(0, 1.3f, Depth - 0.12f), new Vector3(3.4f, 0.9f, 0.1f), 2.6f, () => Say(Of("\"Hello,\" says the ivy. It has a lovely voice. \"You're warm. Come a bit nearer, I can't see you properly.\"", "\"You've got such nice hands,\" says the ivy. \"I'd look after them.\"", "\"There was somebody here before,\" says the ivy. \"I'm still ever so fond of her.\""), 6));
        Model("desk", new Vector3(hw - 0.8f, 0, 1.35f), 180, true); Turn(Doc("Document SCP-197", DocText, new Vector3(hw - 0.6f, 0.79f, 1.3f)), 172); Turn(Doc("Experiment 197-63", Notes, new Vector3(hw - 1.1f, 0.79f, 1.35f)), 190); WallMount(Kit.Plate("SAY HELLO. THEY NOTICE.\nSTAY THIS SIDE OF THE RED LINE.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.White), "197 hello");
        var g = Human(NpcHuman.Kind.Clerk, new Vector3(0.4f, 0, 2.2f), -15, "Dr. Farrow"); g.PostIn(this, -15); if (Annex.PhotoMode) g.Visible = false; g.CustomTalk = () => A.Ui.ShowDialog("Dr. Farrow", "\"Beta-5. Green Thumbs. Yes, that's the real name. They've been asking about you.\"", new[] { "Are they really talking?", "What's wrong with the ivy?", "Can I take one with me?", "Thanks." }, k => { if (k is >= 0 and < 3) Say(new[] { "\"In here they are. Carry one out through that door, and it's a plant. Carry it back, and it's the same person, and it wants to tell you all about it.\"", "\"Nothing's wrong with it. That's what I'd like people to understand. It's just as kind as the rest of them. It just hasn't got the hang of letting go.\"", "\"The primrose likes an outing. Bring her home again. There's an empty pot on the right.\"" }[k], 8); });
    }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("197")] = Live.Of(_can, _planted[0], _planted[1], string.Join('+', _plants.Select(p => p.Ripe ? "r" : p.Wet > 0 ? "w" : "d")));
    public override void LoadLive(Dictionary<string, string> from) { _close.Clear(); _caught.Clear(); foreach (var h in _holds) h.V.Free(); _holds.Clear(); if (!Live.In(from, "197", 4, out var s)) return; _can = s.I(0); for (int k = 0; k < 2; k++) { _planted[k] = s.S(k + 1); Fx("sprout", k, _planted[k] != "" ? 1 : 0); } var q = s.S(3).Split('+'); for (int i = 0; i < _plants.Count && i < q.Length; i++) { _plants[i].Ripe = q[i] == "r"; _plants[i].Wet = q[i] == "w" ? 20 : 0; Fx("fruit", i, _plants[i].Ripe ? 1 : 0); } }
    public override string Describe() => $"can {_can} pots '{_planted[0]}' '{_planted[1]}' plants {string.Join(",", _plants.Select(p => $"{(p.Ripe ? "ripe" : p.Wet > 0 ? "wet" : "-")}"))} by {_by:0.0} pull {_pull:0.0} vines {string.Join("/", _holds.Select(h => $"{h.Stage}:{h.V.Grow:0.00}"))} sanity {Player.Sanity:0} hurt {Player.Injuries:0.00} dead {Player.KillTimer < 0} me {PlayerLocal:0.0}";
    int _tst; public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 197 {arg}: {s}"); _tst++; void At(Vector3 l, float y = 180) => Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + y));
        switch (arg)
        {
            case "talk": if (_tst == 1) { At(new Vector3(0, 0, 4)); Player.Sanity = -400; } if (_tst > 1 && _tst % 5 == 0) { Meet(_plants[_tst / 5 % 5]); A.Ui.Answer(_tst / 5 % 2); } break;
            case "water": if (_tst == 1) { At(new Vector3(0, 0, 4)); Player.Injuries = 2; } if (_tst == 2) { Tap(); Meet(_plants[0]); A.Ui.Answer(2); _plants[0].Wet = 3; } if (_tst == 12) Meet(_plants[0]); if (_tst == 14 && Inv.Slots.FirstOrDefault(x => x?.Data.TempName == Fruit) is { } f) UseItem(f); break;
            case "ivy": if (_tst == 1) At(new Vector3(0, 0, 11.0f)); break;
            case "lure": if (_tst == 1) { At(new Vector3(0, 0, 9.2f)); AnnexVoid.TestMonster(A, Player, W(new Vector3(1, 0.7f, 11))); var h = Human(NpcHuman.Kind.ClassD, new Vector3(-1.5f, 0, 11), 0, "Test197"); h.State = 99; } break;
            case "pot": if (_tst == 1) At(new Vector3(1.4f, 0, 4.7f)); if (_tst == 2) { var i = Item("Bladewood Sword", Scp143.Sword, PlayerLocal + Vector3.Up); Inv.PickItem(i); Inv.SelectedItem = i; Plot(0); } if (_tst == 6) Plot(0); if (_tst == 8) { var i = A.Facility.Items.First(x => GodotObject.IsInstanceValid(x) && x.Data.TempName == Primrose); Inv.PickItem(i); Inv.SelectedItem = i; Plot(1); } if (_tst == 12) Plot(1); break;
        }
        P($"{Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-197\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-197 was moved here pane by pane. Team Beta-5 (\"Green Thumbs\") checks it once a week, and sprays the outside of the frame once a month so that nothing gets a hold in the building. Nobody goes within two metres of the back wall.\n\nDescription: SCP-197 is a Victorian glasshouse. Any plant inside it is awake. They can see and hear, and they speak, in whatever language they've been spoken to in. They have different characters, and keep them. All of them are friendly, including the ones which eat meat.\n\nA plant taken outside is an ordinary plant. Brought back, it's the same person, and remembers.\n\nThe ivy on the back wall is as well disposed to people as the rest. It becomes attached to anybody who stays near it. We mean that in both senses. The other plants give warning, and should be listened to.\n\nAddendum: The glasshouse belonged to a Miss Dahila Kingsley, who lived alone. It came to our notice after her death. The plants had rung nobody, having no way to. They asked the postman to come in.";
    const string Notes = "EXPERIMENT 197-63\n\nPurpose: to find out if they mind.\n\nI told them that it's likely that we'll never let them go anywhere else. Maud asked if there'd be people. I said, a few. She said, well then.\n\nI asked the ivy about Miss Kingsley. I won't write down all of it. It said that she used to read to them. It said that it had only wanted her to stay for the end of the chapter.\n\nThe others didn't talk for the rest of the day. Seymour asked me, on my way out, if I was getting enough to eat.\n\nConclusion: they mind. They'd just rather look after somebody.";
}
