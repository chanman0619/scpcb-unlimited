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
/// SCP-104 "The Lonely Ball" (Dr Gears). User-approved card 2026-12-22: "a pickup-able item; using it gives a ball-holding fps
/// viewmodel; throwing it at another player or NPC passes the curse; it follows its holder until thrown at or given to someone
/// else; the curse gives an insanity debuff". An LCZ Level 3 handling room: a steel box with a keypad on a stand, a robot arm behind glass
/// worked from a console, and a locker of insulated gloves. Whoever last held it with bare skin is its holder. Left behind, it is
/// found within two metres of them a minute later. It can't be destroyed. Thick gloves or a hazmat suit stop it taking to you.
/// </summary>
public sealed class Scp104 : AnnexModule
{
    public override string Number => "104";
    public override string Title => "The Lonely Ball";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 10f;
    public override int EntranceKey => 3;

    const float H = 3.2f, Wall = 4.6f;
    static readonly Vector3 BoxAt = new(1.1f, 0, 7.2f), ArmAt = new(2.35f, 0, 7.2f), TrayAt = new(1.1f, 0.98f, Wall);
    const string Temp = "ball104";
    const float Away = 70 * 60;             // a minute left behind and it's back
    static bool Log => System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>This player is its holder.</summary>
    public static bool Cursed;
    static float _mad, _whisperT = 70 * 30;  // how far gone the holder is (0..1)

    ItemNode? _ball;
    AnnexThrow? _fly;
    readonly AnnexWindup _wind = new();
    NpcHuman? _npc;                          // an NPC it has taken to
    float _npcT, _awayT;
    Node3D _lid = null!, _turn = null!, _shoulder = null!, _elbow = null!;
    float _lidT, _armT = -1;
    bool _open, _armHas;

    public override (Vector3 eye, Vector3 at) Photo => (BoxAt + new Vector3(-0.3f, 0, -0.95f), BoxAt + new Vector3(0, 0.97f, 0));
    public override float? PhotoFov => 20;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        const float dx = -2.6f;
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, wall,
            new AnnexKit.Hole(hw + dx - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 1.45f, 2.75f, 1.15f, 2.3f, true),
            new AnnexKit.Hole(hw + TrayAt.X - 0.25f, 0.5f, 0.72f, 1.02f));
        Door(new Vector3(dx, 0, Wall), 0, keycard: 3);
        Kit.Light(new Vector3(0, H - 0.15f, 2.3f), new Color(1f, 0.97f, 0.92f), 1f, 7);
        Kit.Light(new Vector3(0.6f, H - 0.15f, 7.3f), new Color(0.94f, 0.97f, 1f), 1.1f, 8);

        var box = Model("box104", BoxAt, 0, true);
        _lid = (Node3D)box.FindChild("Lid", true, false)!;
        var arm = Model("arm104", ArmAt, 90, false);   // folded, reaching toward the box
        Kit.Volume(ArmAt + Vector3.Up * 0.6f, new Vector3(0.6f, 1.2f, 0.6f));
        _turn = (Node3D)arm.FindChild("Turn", true, false)!; _shoulder = (Node3D)arm.FindChild("Shoulder", true, false)!; _elbow = (Node3D)arm.FindChild("Elbow", true, false)!;
        if (Annex.PhotoMode) _lid.RotationDegrees = new Vector3(100, 0, 0);
        Item("SCP-104", Temp, BoxAt + new Vector3(0, 0.915f, 0));
        ClickBox(BoxAt + new Vector3(0, 0.98f, 0), new Vector3(0.23f, 0.12f, 0.24f), 1.5f, OpenBox, () => !_open);

        // the pass-through tray under the window, and the arm's console
        Kit.Box(new Vector3(TrayAt.X, 0.74f, Wall), new Vector3(0.48f, 0.02f, 0.5f), AnnexModels12.Steel, 1f, true);
        Model("console", new Vector3(2.5f, 0, Wall - 0.75f), 0, true);
        _scr = ConsoleScreen(new Vector3(2.5f, 0, Wall - 0.75f), 0, "MANIPULATOR", () => $"BOX LID  {(_open ? "OPEN" : "SHUT")}\nARM      {(_armT < 0 ? "PARKED" : _armT < 3 ? "AT BOX" : _armT < 5.6f ? "TO HATCH" : "RETURNING")}\nCLAW     {(_armHas && _armT > 2.2f ? "HOLDING" : "EMPTY")}");
        Click(new Vector3(2.5f, 1.0f, Wall - 0.85f), 1.5f, WorkArm);
        Kit.Plate("MANIPULATOR ARM\nDO NOT TOUCH SCP-104 BY HAND", new Vector3(-0.85f, 1.6f, Wall - WallT / 2 - 0.004f), 180, 0.62f, AnnexPlates.Style.Caution);

        // the glove locker
        var lk = new Vector3(-hw + 0.3f, 0, 2.6f);
        Model("locker", lk, -90, true);
        Kit.Plate("INSULATED GLOVES", new Vector3(-hw + 0.004f, 2.2f, 2.6f), 90, 0.45f, AnnexPlates.Style.White);
        Kit.Box(new Vector3(-hw + 0.3f, 0.86f, 1.45f), new Vector3(0.42f, 0.03f, 0.8f), AnnexModels12.Steel, 1f, true);
        foreach (float z in new[] { -0.3f, 0.3f }) Kit.Box(new Vector3(-hw + 0.2f, 0.42f, 1.45f + z), new Vector3(0.04f, 0.84f, 0.04f), AnnexModels12.Dark, 1f, false);
        Item("Insulated Gloves", AnnexGloves.Temp, new Vector3(-hw + 0.3f, 0.885f, 1.3f));
        Item("Insulated Gloves", AnnexGloves.Temp, new Vector3(-hw + 0.3f, 0.885f, 1.65f));

        Model("desk", new Vector3(3.2f, 0, 1.1f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(3.2f, 0, 1.95f), 0, 1f, true);
        Doc("Document SCP-104", DocText, new Vector3(3.0f, 0.79f, 1.15f));
        Doc("SCP-104 Handling Log", LogText, new Vector3(3.55f, 0.79f, 1.1f));

        // the observation bench under the window's far side, the arm's cable tray and hoses, the reach marked on the floor
        var yel = AnnexMesh.Solid(new Color(0.6f, 0.46f, 0.08f), 0.92f); float reach = 1.75f;
        for (int i = 0; i < 44; i++) { float a = i * Mathf.Tau / 44; Kit.Box(ArmAt + new Vector3(Mathf.Cos(a) * reach, 0.004f + i % 2 * 0.004f, Mathf.Sin(a) * reach), new Vector3(0.07f, 0.004f, 0.25f), yel, 1f, false, null, -Mathf.RadToDeg(a)); }
        Kit.Box(new Vector3(ArmAt.X, H - 0.18f, Depth / 2 + 2.2f), new Vector3(0.22f, 0.06f, Depth - Wall - 0.4f), AnnexModels12.Dark, 1f, false);
        foreach (int s in new[] { -1, 1 }) AnnexMesh.Tube(Root, new[] { new Vector3(ArmAt.X + s * 0.05f, H - 0.2f, Depth - 0.4f), new Vector3(ArmAt.X + s * 0.07f, 1.6f, Depth - 0.09f), new Vector3(ArmAt.X + s * 0.06f, 0.1f, Depth - 0.2f), ArmAt + new Vector3(s * 0.08f, 0.09f, 0.32f) }, _ => 0.02f, AnnexModels12.Dark, 40, 8);
        Model("shelf109", new Vector3(-hw + 0.24f, 0, Wall + 1.6f), -90, true);
        Model("cabinet041", new Vector3(-hw + 0.4f, 0, Depth - 1.4f), 90, true);
        Kit.Plate("DO NOT LEAVE IT ALONE\nDO NOT TAKE IT WITH YOU", new Vector3(0.6f, 1.9f, Depth - 0.004f), 180, 1.0f, AnnexPlates.Style.White);

        AnnexEffects.Debuffs.Add(() => Cursed ? ("lonely", _mad > 0.6f ? "Desolate" : "Not alone", _mad > 0.6f, _mad < 1 ? 1 : 0) : null);
    }

    /// <summary>The ball, wherever it lies or whoever carries it (a load makes a new node).</summary>
    ItemNode? Ball()
    {
        if (_ball != null && GodotObject.IsInstanceValid(_ball) && !_ball.IsQueuedForDeletion()) return _ball;
        _ball = Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion() && i.Data.TempName == Temp);
        return _ball;
    }

    void OpenBox()
    {
        _open = true;
        Sound("SFX\\Interact\\Button.ogg", BoxAt + Vector3.Up, 5); Sound("SFX\\Interact\\LeverFlip.ogg", BoxAt + Vector3.Up, 6, 0.5f);
        Say("The keypad has lost its memory with the power. The lid lifts on its own.", 4);
    }

    Screen _scr = null!;
    void WorkArm()
    {
        Sound("SFX\\Interact\\Button.ogg", new Vector3(2.5f, 1f, Wall - 0.8f), 5);
        if (_armT >= 0) return;
        var b = Ball();
        bool inBox = b != null && !b.Data.Picked && L(b.GlobalPosition).DistanceTo(BoxAt + Vector3.Up * 0.93f) < 0.4f;
        if (!inBox) { Say("The arm swings over the box, opens its claw over nothing, and folds itself away again.", 4); }
        else Say("The arm unfolds, lifts the ball out of the box without a sound, and turns toward the hatch.", 4);
        _open = true; _armT = 0; _armHas = inBox; _scr.Did(inBox ? "PICKING UP 104" : "BOX IS EMPTY", !inBox);
    }

    void Arm(float dt)
    {
        _lidT = Mathf.MoveToward(_lidT, _open ? 1 : 0, dt * 1.2f);
        if (!Annex.PhotoMode) _lid.RotationDegrees = new Vector3(Mathf.SmoothStep(0, 1, _lidT) * 105, 0, 0);
        if (_armT < 0) return;
        float t0 = _armT; _armT += dt;
        if (t0 < 0.1f || (int)(t0 * 1.4f) != (int)(_armT * 1.4f)) Sound("SFX\\Door\\DoorMove1.ogg", ArmAt + Vector3.Up, 7, 0.15f);
        // down over the box, up, round to the hatch, let go, back
        float Seg(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.Clamp((_armT - a) / (b - a), 0, 1));
        float dip = Seg(0.8f, 1.8f) - Seg(2.2f, 3.0f) + Seg(4.4f, 5.2f) - Seg(5.8f, 6.6f), turn = Seg(3.0f, 4.4f) - Seg(6.6f, 8f);
        _shoulder.RotationDegrees = new Vector3(-12 - dip * 24, 0, 0); _elbow.RotationDegrees = new Vector3(-78 - dip * 26, 0, 0);
        _turn.RotationDegrees = new Vector3(0, -turn * 62, 0);
        if (_armHas && Ball() is { } b)
        {
            if (b.Data.Picked) { _armHas = false; }
            else if (_armT is > 2.2f and < 5.6f)
            {
                b.Flying = true;
                var claw = _elbow.ToGlobal(new Vector3(0, 0.95f, 0));
                var hatch = W(new Vector3(TrayAt.X, 0.76f, Wall));
                b.GlobalPosition = (claw - Vector3.Up * 0.06f).Lerp(hatch, Seg(4.2f, 5.5f));
            }
            else if (_armT >= 5.6f) { _armHas = false; _scr.Did("104 IN THE HATCH"); b.Flying = false; b.GlobalPosition = W(new Vector3(TrayAt.X, 0.77f, Wall)); b.Wake(); }
        }
        if (_armT > 8.2f) _armT = -1;
    }

    // ---------------------------------------------------------------- the holder

    /// <summary>It takes to someone new: the one before is let go.</summary>
    void PassTo(PlayerController? p, NpcHuman? n)
    {
        foreach (var q in Players.All) using (Players.FocusOn(q))
        {
            bool was = Cursed;
            Cursed = q == p;
            if (was && !Cursed) { Say("Something lets go of you. For the first time in a while, you feel alone in the ordinary way.", 5); _mad = Mathf.Min(_mad, 0.2f); }
            else if (!was && Cursed) { _whisperT = 70 * 25; Say("The glass is cold, then it isn't. It fits your hand exactly. It's very glad to see you.", 5); }
        }
        _npc = n; _npcT = 70 * Rnd(50, 90); _awayT = 0;
        if (Log) GD.Print($"[104] holder: {(p != null ? $"player {p.Slot}" : n != null ? n.Name : "nobody")}");
    }

    bool Hit(PlayerController? p, NpcHuman? n)
    {
        if (p != null)
        {
            using (Players.FocusOn(p))
            {
                if (AnnexGloves.On(p, Inv)) { Say("The ball bounces off your thick gloves and rolls away. It isn't interested.", 4); return true; }
                if (Cursed) return true;
            }
            PassTo(p, null); return true;
        }
        if (n == _npc) return true;
        Sfx.Play3D(n!, "SFX\\General\\BodyFall.ogg", 6, 0.3f);
        SayNear(n!, $"{n!.DisplayName} catches the ball without thinking, looks down at it, and forgets to look up again.", 5);
        PassTo(null, n); return true;
    }

    public override void PlayerTick(float ft)
    {
        var b = Ball();
        bool has = b != null && b.Data.Picked && Inv.Slots.Contains(b);
        if (has && !Cursed && !AnnexGloves.On(Player, Inv)) PassTo(Player, null);
        if (!Cursed)
        {
            if (_mad > 0) { _mad = Mathf.Max(0, _mad - ft / (70 * 60)); }
            return;
        }
        if (Player.KillTimer < 0) { Cursed = false; return; }
        // the insanity: four minutes from a chill to desolation, and it stays there until somebody else has the ball
        _mad = Mathf.Min(1, _mad + ft / (70 * 240));
        Player.RestoreSanity = false;
        float want = -120 - 480 * _mad;
        Player.Sanity = Player.Sanity > want ? Player.Sanity - ft * 0.5f : Mathf.Min(want, Player.Sanity + ft * 0.2f);
        if ((_whisperT -= ft) <= 0)
        {
            _whisperT = 70 * Rnd(35, 70) * (1.3f - _mad * 0.6f);
            string[] lines = _mad < 0.4f
                ? new[] { "You keep checking that the ball is still there.", "You could swear someone was walking beside you just now.", "It would be cruel to leave it on its own." }
                : new[] { "There's nobody left. There's only the two of you.", "You turn round to tell someone something. There's no one. There was never anyone.", "The lines on the glass have moved. They were closer together before.", "Nobody is coming. It doesn't mind. It has you." };
            Say(lines[Rand(0, lines.Length - 1)], 4);
            if (!Player.CantHear && _mad > 0.35f) Sfx.Play2D(Root, $"SFX\\Horror\\Horror{new[] { 1, 2, 9 }[Rand(0, 2)]}.ogg", 0.25f + _mad * 0.2f);
            if (_mad > 0.7f) Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 3);
        }
    }

    /// <summary>Where its holder stands (feet, world), or null.</summary>
    (Vector3 at, PlayerController? p)? Holder()
    {
        foreach (var q in Players.All) { bool c; using (Players.FocusOn(q)) c = Cursed; if (c && q.KillTimer >= 0) return (q.GlobalPosition + Vector3.Down * 0.66f, q); }
        if (_npc != null && GodotObject.IsInstanceValid(_npc) && !_npc.IsDead) return (_npc.GlobalPosition + Vector3.Down * 0.64f, null);
        return null;
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        Arm(dt);
        if (_wind.Step(dt, out var let, out var by)) using (Players.FocusOn(by)) Release(let);
        if (_fly != null) { _fly.Step(dt); if (_fly.Done) _fly = null; }
        if (Annex.PhotoMode) return;
        var b = Ball();
        if (b == null || _fly != null || _armHas) return;
        // the one it had is dead: it waits where it is
        if (_npc != null && (!GodotObject.IsInstanceValid(_npc) || _npc.IsDead)) _npc = null;
        NpcHolder(ft, b);
        if (Holder() is not { } h || b.Data.Picked) { _awayT = 0; return; }
        if (b.GlobalPosition.DistanceTo(h.at) < 9f) { _awayT = 0; return; }
        if ((_awayT += ft) < Away) return;
        _awayT = 0;
        Return(b, h.at, h.p);
    }

    /// <summary>Within two metres of its holder: on the floor, in the open, behind them if it can be.</summary>
    void Return(ItemNode b, Vector3 feet, PlayerController? p)
    {
        float yaw = p != null ? Mathf.DegToRad(p.YawDeg) : Rnd(0, Mathf.Tau);
        for (int i = 0; i < 24; i++)
        {
            float a = yaw + (i % 2 == 0 ? 1 : -1) * i * 0.13f; float r = 1.6f - i * 0.035f;
            var at = feet + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r + Vector3.Up * 0.1f;
            if (!AnnexWorld.Clear(A, feet + Vector3.Up * 0.05f, at)) continue;
            float y = AnnexWorld.Floor(A, at);
            if (Mathf.Abs(y - feet.Y) > 0.5f) continue;
            b.Data.DropSpeed = 0; b.GlobalPosition = at with { Y = y + 0.05f }; b.Wake();
            if (p != null) using (Players.FocusOn(p)) Say("A small clink of glass on the floor. The ball is lying behind you. You left it a long way back.", 5);
            else SayNear(b, "A small clink of glass. The ball is lying by their feet again.", 4);
            Sound("SFX\\Interact\\PickItem2.ogg", L(b.GlobalPosition), 5, 0.4f);
            if (Log) GD.Print($"[104] back beside its holder, {b.GlobalPosition.DistanceTo(feet):0.0} m");
            return;
        }
    }

    /// <summary>An NPC with it: they stop, talk to it, lose their nerve - and after a while throw it at whoever is near.</summary>
    void NpcHolder(float ft, ItemNode b)
    {
        if (_npc is not { } n || n.KnockedOut > 0) return;
        n.Fear = Mathf.Min(100, n.Fear + ft * 0.03f);
        float t0 = _npcT; _npcT -= ft;
        if ((int)(t0 / (70 * 20)) != (int)(_npcT / (70 * 20)))
            SayNear(n, new[] { $"{n.DisplayName}: \"It's all right. I'm not going anywhere.\"", $"{n.DisplayName}: \"Stop looking at me. Stop. ...No, don't stop.\"", $"{n.DisplayName}: \"There's nobody else. There's nobody else here.\"" }[Rand(0, 2)], 4);
        if (_npcT > 0 || b.Data.Picked) return;
        _npcT = 70 * 6;
        if (b.GlobalPosition.DistanceTo(n.GlobalPosition) > 3.5f) return;
        var from = n.GlobalPosition + Vector3.Up * 0.7f;
        var to = AnnexWorld.Nearest(A, n.GlobalPosition, 7, q => q.Npc != n && AnnexWorld.Clear(A, n.GlobalPosition + Vector3.Down * 0.6f, q.At + Vector3.Down * 0.6f));
        if (to is not { } t) return;
        SayNear(n, $"{n.DisplayName}: \"You have it. Please. You have it!\"", 4);
        var d = t.At + Vector3.Up * 0.4f - from; float s = d.Length();
        _fly = AnnexThrow.Launch(b, from + d.Normalized() * 0.55f, d.Normalized() * 8 + Vector3.Up * (4.9f * s / 8), AnnexModels13.BallR, Players.Nearest(n.GlobalPosition) ?? Player);
        _fly.Age = 1; Hook();
        _npcT = 70 * 30;
    }

    void Hook()
    {
        _fly!.Hit = Hit;
        _fly.Struck = v => Sound("SFX\\Interact\\PickItem2.ogg", L(_fly?.P ?? Vector3.Zero), 9, Mathf.Clamp(v / 9, 0.15f, 0.8f));
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == AnnexGloves.Temp) { Inv.SelectedItem = null; Say("Thick insulated gloves. You wear them whenever you handle something, as long as you carry them.", 4); return true; }
        if (item.Data.TempName != Temp) return false;
        Inv.SelectedItem = item;
        Say("You hold the ball. Click to throw it.", 3);
        return true;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp) return false;
        _wind.Start(held, Player);
        return true;
    }

    void Release(ItemNode held)
    {
        _fly?.Stop();
        _ball = held;
        _fly = AnnexThrow.Throw(Inv, held, 9.5f, AnnexModels13.BallR);
        Hook();
        if (Log) GD.Print($"[104] thrown by player {Player.Slot}");
    }

    public override string[] Afflictions => new[] { "Cursed", "_mad" };
    public override string[] PerPlayer => new[] { "Cursed", "_mad", "_whisperT" };
    public override void SaveLive(Dictionary<string, string> into)
    {
        into["Annex104.open"] = _open ? "1" : "0";
        if (_npc != null && GodotObject.IsInstanceValid(_npc)) { var p = _npc.GlobalPosition; into["Annex104.npc"] = FormattableString.Invariant($"{p.X:0.00};{p.Y:0.00};{p.Z:0.00}"); }
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (from.TryGetValue("Annex104.open", out var o)) { _open = o == "1"; _lidT = _open ? 1 : 0; }
        if (from.TryGetValue("Annex104.npc", out var s) && s.Split(';') is { Length: 3 } f)
        {
            float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
            var at = new Vector3(N(0), N(1), N(2));
            _npc = NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(at) < 1.5f).OrderBy(h => h.GlobalPosition.DistanceTo(at)).FirstOrDefault();
            _npcT = 70 * 40;
        }
    }

    public override string Describe() => $"cursed {Cursed} mad {_mad:0.00} npc {(_npc != null ? _npc.Name.ToString() : "-")} away {_awayT / 70:0} box {(_open ? "open" : "shut")}";

    // ---------------------------------------------------------------- tests

    int _tst; NpcHuman? _tn;
    public override int StepTest => 12;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 104 {arg}: {s}");
        var b = Ball()!;
        switch (arg)
        {
            // pick: take it bare-handed, then hold it (screenshot of the viewmodel)
            case "hold": if (_tst++ == 0) { Inv.PickItem(b); Inv.SelectedItem = b; } if (_tst == 3) P($"held {Inv.SelectedItem == b} cursed {Cursed}"); break;
            // click: used from the inventory with the button still down: it stays in hand until the button is pressed again
            case "click":
                _tst++;
                if (_tst == 1) { Inv.PickItem(b); Player.Teleport(W(new Vector3(0, 0.7f, 0.8f)), Mathf.DegToRad(RootYawDeg + 180)); }
                if (_tst == 2) { PlayerController.TestHold = true; Inv.CloseForUse(); Inv.SelectedItem = b; Inv.OnUsed(); }
                if (_tst == 4) { P($"after use: held {Inv.SelectedItem == b} (want True)"); PlayerController.TestHold = false; }
                if (_tst == 5) PlayerController.TestHold = true;
                if (_tst == 7) { P($"after a click: held {Inv.SelectedItem == b} carried {b.Data.Picked} (want False False)"); PlayerController.TestHold = false; }
                break;
            // gloves: with the gloves carried it doesn't take to you
            case "gloves": if (_tst++ == 0) { Inv.PickItem(Item("Insulated Gloves", AnnexGloves.Temp, PlayerLocal)); Inv.PickItem(b); } if (_tst == 3) P($"carried {Inv.Slots.Contains(b)} cursed {Cursed}"); break;
            // npc: thrown at a Class-D: the curse goes to him, and he throws it back later
            case "npc":
                _tst++;
                if (_tst == 1) { Inv.PickItem(b); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 3f), 0, "D-1040"); _tn.Compel(W(new Vector3(0, 0, 3f))); Player.Teleport(W(new Vector3(0, 0.7f, 0.8f)), Mathf.DegToRad(RootYawDeg + 180)); }
                if (_tst == 2) { P($"before: cursed {Cursed}"); Player.PitchDeg = 0; HeldClick(b); }
                if (_tst == 4) { P($"after: cursed {Cursed} npc {_npc?.Name} ball {L(b.GlobalPosition):0.0}"); _npcT = 1; }
                if (_tst == 8) P($"thrown back: cursed {Cursed} npc {_npc?.Name ?? "-"} ball {L(b.GlobalPosition):0.0}");
                break;
            // away: left behind, it comes back
            case "away":
                _tst++;
                if (_tst == 1) { Inv.PickItem(b); }
                if (_tst == 2) { Inv.DropItem(b); b.GlobalPosition = W(BoxAt + new Vector3(-1, 0.3f, 0)); Player.Teleport(W(new Vector3(9f, 0.7f, -3f)), Mathf.DegToRad(RootYawDeg)); _awayT = Away - 70 * 2; }
                if (_tst == 6) P($"ball {b.GlobalPosition.DistanceTo(Player.GlobalPosition + Vector3.Down * 0.66f):0.0} m from the holder, mad {_mad:0.000} sanity {Player.Sanity:0}");
                break;
            case "mad": Cursed = true; _mad = 0.9f; break;
            // arm: the console's way: the ball ends in the hatch
            case "arm": _tst++; if (_tst == 1) WorkArm(); if (_tst == 10) P($"ball at {L(b.GlobalPosition):0.00} (hatch {TrayAt.X:0.0}, 0.77, {Wall:0.0})"); break;
        }
    }

    const string DocText = @"Item #: SCP-104

Object Class: Euclid

Special Containment Procedures: SCP-104 is to be kept in a sealed steel box with a keypad lock, inside a handling room. It is to be moved by remote manipulator only. Staff who must handle it directly are to wear thick insulated gloves or a full protective suit. No member of staff is to touch SCP-104 with bare skin. Any person who does is to be kept under observation, and SCP-104 is to be kept with them until another arrangement is made.

Description: SCP-104 is a sphere 35.5 cm around, weighing 2.3 kg. Its surface is clear glass over a pattern of fine black lines on white; the lines do not repeat, and do not appear to cross. It does not cut, chip, melt or dissolve.

SCP-104 takes to the last person to touch it with bare skin. If it is left behind it will be found, some time later, within two metres of that person. It has not been filmed in the act of moving. No door, case or distance tested so far has made any difference.

People SCP-104 has taken to describe a growing loneliness, then the conviction that no one else is left. The effect ends when SCP-104 takes to somebody else.";

    const string LogText = @"SCP-104 HANDLING LOG

03 - Moved from box to tray by arm. No change. It has nobody at present.

07 - D-1041 instructed to pick it up bare-handed, then escorted to Cell 12 (90 m, four doors). SCP-104 left in the box, box locked. Found under D-1041's bunk 58 seconds later. Box still locked. Box empty.

08 - D-1041 asks for ""a bit of company"". Has company. Does not seem to believe it.

11 - D-1041 asked to toss the ball to D-1077. D-1077 caught it. D-1041 cried, then slept for fourteen hours.
D-1077 now sits facing the wall with it.

15 - Gloved handling, forty minutes. It did not take to me. I admit I felt a little snubbed.

16 - Reminder: DO NOT 'JUST CATCH IT'. If someone throws it at you, get out of the way.";
}
