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
/// SCP-142 "One-Armed Bandit" (Lumancer). User-approved card 2026-12-22. LCZ Level 4. A 1940s slot machine which takes anything small. A win
/// pays out copies picked at random from what was put in, two to ten times as many. After 5-8 pulls your hand won't let go of the lever, and
/// the bets grow (user 2026-12-25); bet all you have then and it is the third stage. Go broke like that and you're left with a
/// dread of holes: doorways shake you, and you can't put anything down or away. SCP-500 cures it; a teammate can drag you off in time.
/// </summary>
public sealed class Scp142 : AnnexModule
{
    public override string Number => "142";
    public override string Title => "One-Armed Bandit";
    public override string ObjectClass => "Safe";
    public override float Width => 9f;
    public override float Depth => 9.4f;
    public override int EntranceKey => 4;   // "Dr. ████ or other level 4 personnel"

    const float H = 3f; 
    static readonly Vector3 Table = new(0.2f, 0, 7.4f), Slot = Table + new Vector3(0, 0.781f, 0.1f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _slot = null!, _handle = null!; readonly Node3D[] _reel = new Node3D[3]; readonly Node3D[] _hands = new Node3D[3]; readonly float[] _ang = new float[3], _to = new float[3]; float _t, _spin = -1, _dry; PlayerController? _by; readonly List<(string name, string temp)> _bet = new(); int _win; bool _allIn; Label3D _sign = null!; OmniLight3D _glow = null!; Node3D _lines = null!; float _show = -1; int _paid; readonly int[] _sym = new int[3]; bool _rig; int _rigWin;
    // each player's own
    int _pulls, _hookAt, _deep; bool _hooked, _fear; float _hx, _hz, _door, _last, _shiver; static readonly HashSet<PlayerController> Fearful = new();
    /// <summary>Afraid of holes: can't put anything down, or into anything (Inventory asks).</summary>
    public static bool Afraid(PlayerController? p) => p != null && Fearful.Contains(p);

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.6f, -0.3f, Table.Z - 1.0f), Slot + new Vector3(0, 0.33f, 0));
    public override float? PhotoFov => 42;

    public override void Build()
    {
        Fearful.Clear(); float hw = Width / 2; var wood = AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.36f, 0.26f)); Shell(AnnexKit.Mat("carpet.jpg", new Color(0.52f, 0.2f, 0.2f)), AnnexKit.Mat("whitewall.jpg", new Color(0.62f, 0.5f, 0.38f)), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(1f, 0.84f, 0.6f), 1.53f, 7.2f); Kit.Light(Table + new Vector3(0, H - 0.3f, -0.7f), new Color(1f, 0.82f, 0.55f), 2.29f, 6.6f);
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * (hw - 0.012f), 0.5f, Depth / 2), new Vector3(0.022f, 0.96f, Depth - 0.06f), wood, 1f, false); Kit.Box(new Vector3(s * (hw - 0.02f), 1.0f, Depth / 2), new Vector3(0.038f, 0.05f, Depth - 0.07f), wood, 1f, false); }
        Model("desk", Table, 0, true); _slot = Model("slot142", Slot, 0); _handle = (Node3D)_slot.FindChild("Handle", true, false)!; for (int i = 0; i < 3; i++) _reel[i] = (Node3D)_slot.FindChild("Reel" + i, true, false)!; Model("stool142", Stool, 0, true);
        _seat = new Node3D { Name = "Seat", Position = Stool + Vector3.Up * SeatH }; Root.AddChild(_seat); PlayerAvatar.Seats.RemoveAll(x => !GodotObject.IsInstanceValid(x)); PlayerAvatar.Seats.Add(_seat);
        ClickBox(Stool + Vector3.Up * 0.72f, new Vector3(0.18f, 0.07f, 0.18f), 2.1f, Sit, () => !_sat);
        ClickBox(Slot + new Vector3(0, 0.35f, 0), new Vector3(0.36f, 0.4f, 0.3f), 2.1f, Lever).Takes(Load);
        // the sign on top says what it holds and what came up; a win lights the window, the sign and the table (user 2026-12-25: "give visual clarity when the player has won")
        _sign = Kit.Readout(Slot + new Vector3(0, 0.86f, 0.01f), 180, 0.36f, 0.1f, Amber, 92); _lines = new Node3D { Name = "WinLines", Position = Slot, Visible = false }; Root.AddChild(_lines);
        var gold = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.8f, 0.25f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        foreach (int s in new[] { -1, 1 }) { _lines.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.34f, 0.012f, 0.008f) }, Position = new Vector3(0, 0.47f + s * 0.067f, -0.215f), MaterialOverride = gold }); _lines.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.146f, 0.008f) }, Position = new Vector3(s * 0.152f, 0.47f, -0.2155f), MaterialOverride = gold }); }
        _glow = Kit.Light(Slot + new Vector3(0, 0.75f, -0.55f), new Color(1f, 0.78f, 0.25f), 0, 3.2f, false, false); if (Annex.PhotoMode) ((Node3D)_sign.GetParent()).Visible = false;
        var clock = WallMount(Model("clock142", new Vector3(0.2f, 2.35f, Depth - 0.004f), 0), "142 clock"); int k = 0; foreach (var n in new[] { "Hour", "Minute", "Second" }) _hands[k++] = (Node3D)clock.FindChild(n, true, false)!;
        Model("sofa142", new Vector3(-hw + 0.55f, 0, 4.3f), -90, true); Model("nightstand122", new Vector3(-hw + 0.4f, 0, 5.9f), -90, true); Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(hw - 0.385f, 0, 4.2f), 90, 1f, true); Model("desk", new Vector3(2.4f, 0, 0.75f), 180, true); Turn(Doc("Document SCP-142", DocText, new Vector3(1.88f, 0.79f, 0.87f)), 5); Turn(Doc("Duplication Requests", Requests, new Vector3(2.58f, 0.79f, 0.89f)), -5);
        WallMount(Kit.Plate("IF YOU OR ANYONE IN YOUR FAMILY\nHAS EVER LIKED THIS,\nLEAVE THE ROOM.", new Vector3(-1.85f, 1.75f, WallT + 0.004f), 0, 0.85f, AnnexPlates.Style.Caution), "142 gambling"); WallMount(Kit.Plate("WATCH THE CLOCK.", new Vector3(-0.35f, 2.35f, Depth - 0.004f), 180, 0.5f, AnnexPlates.Style.White), "142 clock sign");
        for (int i = 0; i < 4; i++) Item("Coin", "coin", new Vector3(2.0f + i * 0.09f, 0.8f, 0.52f + i % 2 * 0.05f)); CamFeed(new Vector3(hw - 0.4f, H + CamFlush, Depth - 0.4f), 45, 26, 0, new Vector3(2.79f, 0.78f, 0.58f), 0);
        AnnexEffects.Debuffs.Add(() => _fear ? ("paranoid", "Fear of holes", true, 1) : _hooked ? ("paranoid", "Can't let go", true, Mathf.Clamp(_pulls / 10f, 0, 1)) : null); AnnexEffects.CuredAll += () => { if (_fear) Say("There's a drain in the corner of the floor. You look at it. It's a drain.", 5); _fear = _hooked = false; _pulls = _hookAt = 0; Fearful.Remove(Player); };
    }

    // the stool: you can play sitting down (user 2026-12-25). The body stands on the seat with the eye lowered; the first step gets you off it.
    static readonly Vector3 Stool = Table + new Vector3(0.05f, 0, -0.95f); const float SeatH = 0.775f, SatDrop = 1.0f; Node3D _seat = null!;
    bool _sat, _still; float _sitT, _sx, _sy, _sz;

    void Sit()
    {
        if (_sat) return; var at = _seat.GlobalPosition; foreach (var q in Players.All) if (q != Player && q.KillTimer >= 0 && new Vector2(q.GlobalPosition.X - at.X, q.GlobalPosition.Z - at.Z).Length() < 0.3f) { Say("There's somebody on it.", 3); return; }
        var g = Player.GlobalPosition; (_sx, _sy, _sz) = (g.X, g.Y, g.Z); _sat = true; _still = false; _sitT = 0; Player.Crouch = false; Player.Teleport(at, Mathf.DegToRad(RootYawDeg + 180)); Player.SeatDrop = SeatH; if (_hooked) { _hx = at.X; _hz = at.Z; }
        Say(_fear ? "You sit down with your back very straight, and don't look at the machine." : "You sit down. It's exactly the right height. Walk to get up.", 4); if (Log) GD.Print("[142] sits");
    }
    void StandUp() { _sat = false; Player.Teleport(new Vector3(_sx, _sy - 0.66f, _sz), Mathf.DegToRad(Player.YawDeg)); Player.SeatDrop = 0.23f; if (Log) GD.Print("[142] stands up"); }
    void Seated(float dt)
    {
        if (!_sat) { if (Player.SeatDrop > 0) Player.SeatDrop = Mathf.MoveToward(Player.SeatDrop, 0, dt * 0.8f); return; }
        var d = Player.GlobalPosition - _seat.GlobalPosition; if (new Vector2(d.X, d.Z).Length() > 0.5f || Mathf.Abs(d.Y) > 1.2f) { _sat = false; Player.SeatDrop = 0; return; }   // (taken somewhere else)
        _sitT += dt; Player.SeatDrop = Mathf.Lerp(SeatH, SatDrop, Mathf.SmoothStep(0f, 1f, Mathf.Min(1, _sitT / 0.4f))); AnnexEffects.SpeedThisTick(0.001f); Player.Crouch = false; Player.NoStepsUntil = Time.GetTicksMsec() + 200;
        bool walk = (_walk ?? (Player.IsLocal ? Input.GetVector("move_left", "move_right", "move_forward", "move_back") : Player.Cmd.Stick)).Length() > 0.4f; if (!walk) _still = true; else if (_still && !_hooked) StandUp();   // (still walking when they sat: not yet; hooked: they can't)
    }
    Vector2? _walk;   // (tests)

    static readonly Color Amber = new(1f, 0.66f, 0.2f), Green = new(0.35f, 1f, 0.4f), Red = new(1f, 0.28f, 0.2f);

    /// <summary>The sign, and the lights of a win: gold round the reels and over the table, blinking for six seconds.</summary>
    void Sign(float dt)
    {
        if (_show >= 0 && (_show += dt) > (_win > 0 ? 6 : 2.5f)) _show = -1; bool won = _show >= 0 && _win > 0, on = won && (int)(_show * 5) % 2 == 0;
        var (t, c) = _spin >= 0 ? ("- - -", Amber) : won ? ((int)(_show / 0.8f) % 2 == 0 ? $"WIN x{_win}" : $"PAYS {_paid}", Green) : _show >= 0 ? ("NO WIN", Red) : _in.Count > 0 ? ($"{_in.Count} IN: PULL", Green) : ("USE AN ITEM", Amber);
        if (_sign.Text != t) _sign.Text = t; if (_sign.Modulate != c) _sign.Modulate = c; if (_lines.Visible != on) _lines.Visible = on; _glow.LightEnergy = won ? on ? 3.2f : 0.9f : 0;
    }
    /// <summary>The place on reel k that shows a symbol (0 cherries, 1 orange, 2 plum, 3 pear, 4 bar). Each reel has them in its own order.</summary>
    static int Stop(int k, int sym) { int i = Mathf.PosMod(2 * (sym - 2 * k), 5) + (Rng.Next(2) == 0 ? 5 : 0); return (10 - i) % 10; }

    // the chute is as wide as a key card and not much deeper: coins, keys, cards, pills, batteries, little bottles (user 2026-12-25: "only small items", "key cards should be allowed").
    // Anything not named here is too big, new items included.
    static readonly HashSet<string> Small = new() { "key0", "key1", "key2", "key3", "key4", "key5", "key6", "coin", "25ct", "ticket", "key", "scp860", "scp005", "key068", "key087", "key095", "key115", "scp714", "scp427",
        "scp500", "scp500death", "pill", "griseo059", "antifungal129", "candy124", "seeds124", "silica054", "desiccant075", "insulin081", "scp006", "tears093", "eyedrops", "fineeyedrops", "supereyedrops",
        "bat", "18vbat", "coarsebat", "killbat", "flat119", "cigarette", "420", "420s", "scp013", "matches", "crystal030", "frag065", "dart027" };
    static readonly HashSet<string> SmallNames = new() { "Corroded Key Card", "Playing Card", "Mastercard", "Origami", "Magnesium Ribbon", "Expired SCP-500" };   // (kinds shared with bigger things)
    bool Fits(ItemNode i) => (Small.Contains(i.Data.TempName) || SmallNames.Contains(i.Data.Name)) && !Inv.IsWorn(i);
    ItemNode? NextBet() => Inv.Slots.Where(s => s != null && Fits(s)).OrderBy(s => s!.Data.TempName is "coin" or "25ct" ? 0 : s.Data.Name.Contains("Key Card") ? 2 : 1).FirstOrDefault();
    // what has been put down the chute and not played yet: the lever stakes all of it at once (user 2026-12-25: "should require the item be used
    // on it first and take the item itself. multiple items should be able to be used if the player has them")
    readonly List<(string name, string temp)> _in = new(); const int Most = 10;

    /// <summary>An item used on the machine: it goes down the chute, and stays there.</summary>
    bool Load(ItemNode i)
    {
        if (_fear) { Say("There's a slot in the top of it. You can't look at the slot.", 4); return true; }
        if (!Fits(i)) { Say(Inv.IsWorn(i) ? "You'd have to take it off first." : $"The {i.Data.Name} won't go in. The chute's as wide as a key card, and not much deeper.", 5); return true; }
        if (_in.Count >= Most) { Say("The chute's full. It'll have to be played down first.", 4); return true; }
        string n = i.Data.Name; Feed(i); _show = -1; Say(_in.Count == 1 ? $"The {n} goes down the chute. Pull the lever to play it, or put in some more first." : $"The {n} goes down after the others. {_in.Count} in there now, all on the one pull.", 5); return true;
    }
    void Feed(ItemNode i) { _in.Add((i.Data.Name, i.Data.TempName)); if (Inv.SelectedItem == i) Inv.SelectedItem = null; AnnexVoid.RemoveItem(A, i); Sfx.Play3D(_slot, "SFX\\Interact\\PickItem2.ogg", 4, 0.8f); if (Log) GD.Print($"[142] took {_in[^1].temp}, {_in.Count} in"); }

    void Lever()
    {
        if (_spin >= 0) return; if (_fear) { Say("There's a slot in the top of it. You can't look at the slot.", 4); return; }
        if (_in.Count == 0) { Say("The lever won't move with nothing in the chute. It takes anything about the size of a thumb: use an item on it.", 5); return; }
        Pull();
    }

    /// <summary>What a pull pays, in times the stake. A fair-ish casino machine: a win about one pull in three, and 96% of what goes in
    /// comes back in the long run (user 2026-12-25: "casino odds but not too in favour of the house"). In the second stage it pays a
    /// little less often, as the article has it, while the player is sure of the opposite: 88%.</summary>
    static int Roll(bool hooked)
    {
        double x = Rng.NextDouble() / (hooked ? 0.92 : 1); return x < 0.01 ? 10 : x < 0.04 ? 5 : x < 0.13 ? 3 : x < 0.35 ? 2 : 0;
    }
    const int MostPaid = 40;

    void Pull()
    {
        if (_spin >= 0 || _in.Count == 0) return; _bet.Clear(); _bet.AddRange(_in); _in.Clear(); _allIn = _hooked && NextBet() == null; _by = Player; _spin = 0; _pulls++; _last = 0; Sound(AnnexMesh.AssetPath("lever142.wav"), Slot + Vector3.Up * 0.3f, 10);
        _win = _rig ? _rigWin : Roll(_hooked); _rig = false; _show = -1; int sym = Rng.Next(5); for (int i = 0; i < 3; i++) { _sym[i] = _win > 0 ? sym : i == 2 ? (sym + 1 + Rng.Next(4)) % 5 : i == 1 && Rng.Next(3) == 0 ? Rng.Next(5) : sym; int s = Stop(i, _sym[i]); _to[i] = _ang[i] + 360 * (3 + i * 2) + Mathf.PosMod(s * 36 - _ang[i], 360); } if (Log) GD.Print($"[142] pull {_pulls} with {string.Join(",", _bet.Select(x => x.temp))}: {(_win > 0 ? $"pays x{_win}" : "nothing")}{(_allIn ? " (all in)" : "")}");
        if (_hookAt == 0) _hookAt = Rng.Next(5, 9); if (_pulls >= _hookAt && !_hooked) { _hooked = true; _deep = 0; _hx = Player.GlobalPosition.X; _hz = Player.GlobalPosition.Z; Say("One more, you think, and go to take your hand off the lever. Your hand thinks one more, too.", 7); if (Log) GD.Print("[142] hooked"); }
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; double s = Time.GetUnixTimeFromSystem() % 43200; if (_hands[0] != null) { _hands[0].Rotation = new Vector3(0, 0, (float)(s / 43200 * Math.Tau)); _hands[1].Rotation = new Vector3(0, 0, (float)(s % 3600 / 3600 * Math.Tau)); _hands[2].Rotation = new Vector3(0, 0, (float)(Math.Floor(s % 60) / 60 * Math.Tau)); } if (Annex.PhotoMode) return; Sign(dt); if (_spin < 0) return; float was = _spin; _spin += dt;
        _handle.RotationDegrees = new Vector3(-75 * (_spin < 0.35f ? _spin / 0.35f : Mathf.Clamp(1 - (_spin - 0.5f) / 0.5f, 0, 1)), 0, 0); for (int i = 0; i < 3; i++) { float end = 1.7f + i * 0.55f, k = Mathf.Clamp((_spin - 0.3f) / (end - 0.3f), 0, 1); _reel[i].RotationDegrees = new Vector3(Mathf.Lerp(_ang[i], _to[i], 1 - (1 - k) * (1 - k)), 0, 0); if (was < end && _spin >= end) Sound(AnnexMesh.AssetPath("reel142.wav"), Slot + Vector3.Up * 0.35f, 8); } if (_spin < 3.1f) return;
        _spin = -1; _show = 0; _paid = Math.Min(_win * _bet.Count, MostPaid); for (int i = 0; i < 3; i++) _ang[i] = Mathf.PosMod(_to[i], 360); if (_by is not { } p || !GodotObject.IsInstanceValid(p)) return; using var __f = Players.FocusOn(p); if (_win <= 0) { Say(new[] { "Nothing. It takes it very politely.", "Two cherries and a bell. So close.", "Nothing. But the next one, surely." }[Rng.Next(3)], 3); return; }
        Sound(AnnexMesh.AssetPath("payout142.wav"), Slot + Vector3.Up * 0.2f, 14); int paid = _paid; for (int i = 0; i < paid; i++) { var (bn, bt) = _bet[Rng.Next(_bet.Count)]; Sent(Item(bn, bt, Slot + new Vector3(Rnd(-0.3f, 0.3f), 0.05f - 0.02f * i % 0.06f, -0.34f - Rnd(0, 0.16f)))); } if (Log) GD.Print($"[142] paid {paid}"); Say($"YOU WIN. Three alike, {_win} times the stake: it pays {paid}. They're warm, and you couldn't tell which {(_bet.Count > 1 ? "were" : "was")} yours.", 5); if (_win >= 5 && _hooked && !_allIn) { _hooked = false; _pulls = _hookAt = 0; Say("JACKPOT. Bells. Your hand opens in surprise, and you take it back while you can.", 6); }
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (Player.KillTimer < 0) { _hooked = _sat = false; Player.SeatDrop = 0; Fearful.Remove(Player); return; } Seated(dt); if (_fear) Fearful.Add(Player); else Fearful.Remove(Player); var g = Player.GlobalPosition;
        if (_hooked)
        {
            _last += dt; float d = new Vector2(g.X - _hx, g.Z - _hz).Length(); if (d > 0.35f) { AnnexEffects.SpeedThisTick(0.12f); if (d > 0.8f) { var b = new Vector3(_hx, g.Y, _hz); Player.GlobalPosition = g.MoveToward(b, dt * 2.4f); } } if (_spin >= 0) return;
            // a teammate pulling at you
            bool pal = false; foreach (var q in Players.All) if (q != Player && q.KillTimer >= 0 && q.GlobalPosition.DistanceTo(g) < 1.2f) pal = true; if (pal && (_dry += dt) > 4) { _dry = 0; _hooked = false; _pulls = 0; if (_sat) StandUp(); Say("Somebody has you round the waist, and pulls. Your fingers come off the lever one by one.", 6); if (Log) GD.Print("[142] dragged off"); return; } else if (!pal) _dry = 0;
            if (_in.Count == 0 && NextBet() == null && (_allIn || _last > 7)) { _hookAt = 0; _hooked = false; _fear = true; _pulls = 0; Player.Sanity = Mathf.Max(-840, Player.Sanity - 250); Say("Nothing left that fits. It's all gone down the hole. Everything goes down the hole, if you let it. There are so many holes in this building.", 9); if (Log) GD.Print("[142] broke: afraid of holes"); return; }
            if (_last > 4.5f && (_in.Count > 0 || NextBet() != null))
            {
                // each one bigger than the last
                _last = 0; _deep++; int want = Math.Min(Most, 1 + _deep), fed = 0; while (_in.Count < want && NextBet() is { } nb) { Feed(nb); fed++; }
                Say(fed == 0 ? "Again. There's still some in there." : fed == 1 ? "You feed it again. You don't remember picking up the next one." : $"You feed it {fed} this time. It has to be more, or you'll never get the rest back.", 4); Pull();
            } return;
        }
        if (_pulls > 0 && !InsideLocal(PlayerLocal)) _pulls = 0; if (!_fear) return;
        // doorways: anything you'd go through
        _door = Mathf.Max(0, _door - dt); float near = 9; foreach (var dn in Facility.Doors) if (GodotObject.IsInstanceValid(dn) && dn.Open) near = Mathf.Min(near, dn.GlobalPosition.DistanceTo(g - Vector3.Up * 0.35f)); if (near < 2.4f) { float k = 1 - near / 2.4f; Player.CameraShake = Mathf.Max(Player.CameraShake, k * 2.6f); Player.Sanity = Mathf.Max(-780, Player.Sanity - dt * 40 * k); Player.RestoreSanity = false; AnnexEffects.SpeedThisTick(1 - 0.4f * k); A.Ui.Vignette(Colors.Black, k * 0.65f); if (_door <= 0 && near < 1.5f) { _door = 25; Say(new[] { "It's a doorway. It's a hole with a frame round it. Something of yours will be left on the other side.", "You count your pockets before you step through, and again after.", "You go through it with your arms wrapped round yourself." }[Rng.Next(3)], 5); } }
    }

    public override void SaveLive(Dictionary<string, string> into) { if (_in.Count > 0) into["Annex142.in"] = string.Join("|", _in.Select(x => x.name + ";" + x.temp)); }
    public override void LoadLive(Dictionary<string, string> from) { _in.Clear(); if (from.TryGetValue("Annex142.in", out var s)) foreach (var x in s.Split('|')) if (x.Split(';') is { Length: 2 } f) _in.Add((f[0], f[1])); }

    public override string[] Afflictions => new[] { "_fear" };
    public override string[] PerPlayer => new[] { "_sat", "_still", "_sitT", "_sx", "_sy", "_sz", "_pulls", "_hookAt", "_deep", "_hooked", "_fear", "_hx", "_hz", "_door", "_last", "_shiver" };
    public override string Describe() => $"sign '{_sign.Text}' lit {_glow.LightEnergy:0.0} reels {string.Join("-", _sym)} in chute {_in.Count} pulls {_pulls}/{_hookAt} hooked {_hooked} fear {_fear} spin {_spin:0.0} last win {_win} coins {Inv.Slots.Count(i => i?.Data.TempName == "coin")} items {Inv.Slots.Count(i => i != null)} on floor {Facility.Items.Count(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && InsideLocal(L(i.GlobalPosition)))} sanity {Player.Sanity:0}";

    int _tst;
    public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 142 {arg}: {s}"); _tst++; if (_tst == 1) { Player.Teleport(W(Table + new Vector3(-0.55f, 0.7f, -1.15f)), Mathf.DegToRad(RootYawDeg + 180)); if (arg == "broke") for (int i = 0; i < Inv.Slots.Length; i++) if (Inv.Slots[i] is { } own) AnnexVoid.RemoveItem(A, own); int n = arg == "broke" ? 6 : arg == "win" ? 1 : 0; for (int i = 0; i < n; i++) Inv.PickItem(Item("Coin", "coin", PlayerLocal + Vector3.Up)); if (arg == "win") Inv.PickItem(Item("SCP-500-01", "scp500", PlayerLocal + Vector3.Up)); }
        switch (arg)
        {
            case "fits": if (_tst == 1) { var ok = new List<string>(); var no = new List<string>(); foreach (var t in ScpcbD.Sim.Items.ItemTemplates.All) { var i = Item(t.Name, t.TempName, PlayerLocal + Vector3.Up); (Fits(i) ? ok : no).Add(t.Name); AnnexVoid.RemoveItem(A, i); } P($"TAKES {ok.Count}: {string.Join(", ", ok.Distinct())}"); P($"REFUSES {no.Count}: {string.Join(", ", no.Distinct().Where(x => !x.StartsWith("Document")))}"); } break;
            case "sit": case "sitbody":
                string At() => $"sat {_sat} at {PlayerLocal} eye {L(Player.Camera.GlobalPosition).Y:0.00} drop {Player.SeatDrop:0.00}"; if (_tst == 1) { P("standing " + At()); if (arg == "sitbody") PlayerAvatar.Attach(Player, "Test"); }
                if (_tst == 2) { P(A.PressAt(W(Stool + Vector3.Up * 0.72f))); } if (_tst == 4) { P(At()); _rig = true; _rigWin = 0; _in.Add(("Coin", "coin")); P("lever " + A.PressFromHere(W(Slot + new Vector3(0, 0.35f, 0))) + $" spin {_spin:0.0} " + At()); }
                if (arg == "sitbody") break; if (_tst == 9) { _hooked = true; _hx = Player.GlobalPosition.X; _hz = Player.GlobalPosition.Z; _hookAt = 9; _last = 0; _in.Clear(); _walk = new Vector2(0, 1); } if (_tst == 10) { P("hooked, walking: " + At()); _hooked = false; } if (_tst == 11) { P("let go, walking: " + At()); _walk = null; } if (_tst == 13) P("after " + At()); break;
            case "win": if (_tst == 2) { _rig = true; _rigWin = 5; P("empty: " + A.PressAt(W(Slot + new Vector3(0, 0.35f, 0))) + " " + Describe()); foreach (var tn in new[] { "scp500", "coin" }) P(A.UseAt(Inv.Slots.First(i => i?.Data.TempName == tn)!, W(Slot + new Vector3(0, 0.35f, 0))) + " " + Describe()); P(A.PressAt(W(Slot + new Vector3(0, 0.35f, 0))) + " " + Describe()); } if (_tst == 10) P(Describe() + $" coins out {Facility.Items.Count(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && i.Data.TempName == "coin" && InsideLocal(L(i.GlobalPosition)))} pills {Facility.Items.Count(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == "scp500")}"); break;
            case "look": case "lose": if (_tst == 1) { PlayerController.GodMode = true; _in.Add(("Coin", "coin")); _in.Add(("Coin", "coin")); _rig = true; _rigWin = arg == "look" ? 5 : 0; Pull(); } if (_tst is 3 or 5 or 7 or 14) P(Describe()); break;
            case "odds": if (_tst == 1) foreach (bool hk in new[] { false, true }) { double back = 0; int hits = 0; const int N = 1000000; for (int i = 0; i < N; i++) { int w = Roll(hk); back += w; if (w > 0) hits++; } P($"hooked {hk}: returns {back / N:P1}, wins {(double)hits / N:P1}"); } break;
            case "broke": if (_tst == 1) { _pulls = 3; _hookAt = 5; } if (_hooked) { _rig = true; _rigWin = 0; } if (_tst is 2 or 8) { _rig = true; _rigWin = 0; if (Inv.Slots.FirstOrDefault(i => i?.Data.TempName == "coin") is { } cn) Load(cn); Pull(); } if (_tst % 7 == 0) P(Describe()); if (_tst == 30) { var i0 = Item("Coin", "coin", PlayerLocal + Vector3.Up); Inv.PickItem(i0); int c = Inv.Slots.Count(i => i != null); Inv.DropItem(i0); P($"drop refused: {Inv.Slots.Count(i => i != null) == c}"); } if (_tst == 34) { AnnexEffects.CureAll(Player); P("cured " + Describe()); } break;
        }
    }

    const string DocText = @"Item #: SCP-142

Object Class: Safe

Special Containment Procedures: SCP-142 is kept in a locked room with one table, one stool of adjustable height, and one electric wall clock, which must be running and in view whenever the machine is in use.

Access is by written consent of Level 4 staff. Nobody assigned to it may have a history of gambling, or a family history of it. Staff are not to touch the machine.

Description: SCP-142 looks like a 'Black Beauty' slot machine of the 1940s. The one oddity outside is the coin slot, which has been altered to take anything that fits a cylinder 5 cm by 2.45 cm.

When it loses, the bet is gone. When it wins, it pays out perfect copies of the bet, usually around ten. They can't be told from the original.

Those who pull the lever are affected in three stages. At first they're giddy, and lose track of the time. Later they must go on, and are sure they're winning more. (They are winning less.)

When the last bet is gone comes the third stage: a fear of anything going through a hole. Doorways. Pockets. Drains. It is permanent.

If taken away from it early, subjects recover.

Recovered from a closed antique shop in Ohio. The owner had starved, in front of it, five years before.";

    const string Requests = @"DUPLICATION REQUESTS

- AA batteries. APPROVED. Paid 12.
- Aspirin. APPROVED. Paid nothing. Requested again. Paid nothing. Requested again. Handwriting gets worse from here.
- One SCP-500 tablet. DENIED. Then approved. Then it lost.
- My wedding ring. DENIED. Go home, Paul.

FOUR PULLS, THEN SOMEBODY ELSE HAS A GO. Somewhere between the fifth and the eighth they don't let go of the handle, and I mean that they CANNOT let go. After that they bet more every time. If they put in all they have, it's over, win or lose. If there are two of you, take them round the waist and pull.

If there's only one of you: a big win will do it. That's the joke, I think.";
}
