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
/// SCP-159 "The Perfect Lock" (regedit). User-approved card 2026-12-22. LCZ Level 4 secure storage. A neon OPEN sign: hung in a window and
/// unplugged while it's lit, nothing gets into the room behind it, for as long as it stays unplugged (the user: no time limit). Whoever is
/// inside stays in and can go out, but not back. Switched off first, it does nothing.
/// </summary>
public sealed class Scp159 : AnnexModule
{
    public override string Number => "159";
    public override string Title => "The Perfect Lock";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8.4f;
    public override float Depth => 10.8f;
    public override int EntranceKey => 4;   // the article: access Level 4 (knowledge Level 3)

    public const string Temp = "sign159"; const float H = 3f, Z1 = 4.2f, Cell = 0.5f; const int MaxCells = 640; static readonly Vector3 Table = new(2.1f, 0, 0.5f), House = new(0, 0, 8.4f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp159? _me;
    Node3D _n = null!, _glow = null!, _cord = null!, _lamp = null!; AudioStreamPlayer3D? _buzz; Heard? _hh; Annex.Clickable _click = null!; float _t, _bodyT; bool _carried, _hung, _plug, _on = true, _lock; Vector3 _at, _face, _seed, _doorOut; float _floor;
    readonly HashSet<(int, int)> _cells = new(); readonly List<(DoorNode d, bool locked, bool auto)> _doors = new(); readonly HashSet<ulong> _in = new(); readonly Dictionary<ulong, Vector3> _last = new(); readonly List<Node3D> _bodies = new(); DoorNode? _let; float _letT;
    public override (Vector3 eye, Vector3 at) Photo => (Table + new Vector3(-0.35f, 0.05f, 1.75f), Table + new Vector3(0, 1.12f, 0));
    public override float? PhotoFov => 40;
    public static void RegisterItems() => ItemTemplates.Register("SCP-159", Temp, "annexgen:sign159", "annexgen:icon:sign159", "", 1f / Units.BlitzToMeters).Snd(2);
    /// <summary>Behind the sign: nothing outside reaches here (gas and the like ask).</summary>
    public static bool Keeps(Vector3 at) => _me is { _lock: true } m && m.In(at);

    public override void Build()
    {
        _me = this; float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg"); Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg", new Color(0.8f, 0.8f, 0.8f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, con, new AnnexKit.Hole(hw - 2.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 0.2f, 2.6f, 1.0f, 2.2f, true)); Door(new Vector3(-2.0f, 0, Z1), 0, 0);
        Kit.Light(new Vector3(0, H - 0.12f, 2.0f), new Color(1f, 0.95f, 0.86f), 4.4f, 10f); Kit.Light(new Vector3(0, H - 0.12f, 7.4f), new Color(1f, 0.95f, 0.86f), 5.2f, 11.5f);
        // the counter it lies on, its generator, the pictures of what was tried
        Model("bench159", Table, 180, true); Model("generator159", new Vector3(hw - 0.5f, 0, 3.2f), 90, true); ClickBox(new Vector3(hw - 0.6f, 0.5f, 3.2f), new Vector3(0.35f, 0.45f, 0.45f), 2.1f, () => Say("A small petrol generator, and two full cans. The sign doesn't care where the current comes from.", 5));
        WallMount(Model("shots159", new Vector3(-hw + 0.004f, 1.6f, 2.3f), -90), "159 shots"); ClickBox(new Vector3(-hw + 0.08f, 1.6f, 2.3f), new Vector3(0.08f, 0.45f, 0.7f), 2.4f, () => A.Ui.ShowDocument("TEST PHOTOGRAPHS 159", Shots));
        Model("desk", new Vector3(-hw + 0.55f, 0, 6.2f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 6.2f), 92, 1f, true); Turn(Doc("Document SCP-159", DocText, new Vector3(-hw + 0.62f, 0.79f, 6.4f)), 84); Turn(Doc("Procedure 159", Procedure, new Vector3(-hw + 0.6f, 0.79f, 6.76f)), 97);
        Model("house159", House, 0, true); ClickBox(House + new Vector3(0, 0.95f, 0), new Vector3(0.6f, 0.6f, 0.5f), 2.3f, () => Say("What's left of a house from a test range, at one to eight. The roof's gone, and three of the walls. The front window hasn't a scratch on it.", 6)); Model("locker", new Vector3(hw - 0.3f, 0, 5.6f), 90, true); Item("Level 2 Key Card", "key2", new Vector3(hw - 0.95f, 0.05f, 6.4f));
        WallMount(Kit.Plate("PLUG IN. LIGHT ON.\nTHEN PULL THE PLUG.\nNOT THE SWITCH.", new Vector3(1.5f, 2.45f, Z1 - WallT / 2 - 0.014f), 180, 0.95f, AnnexPlates.Style.Steel), "159 how"); WallMount(Kit.Plate("COUNT HEADS BEFORE YOU PULL IT.", new Vector3(0, 2.35f, Depth - 0.004f), 180, 1.3f, AnnexPlates.Style.Caution), "159 heads"); CamFeed(new Vector3(hw - 0.45f, H + CamFlush, Depth - 0.6f), 45, 26, 0, new Vector3(-hw + 0.4f, 0.78f, 5.8f), 90);
        Model("shelf133", new Vector3(-hw + 0.22f, 0, 9.4f), -90, true); Model("crate133", new Vector3(hw - 0.8f, 0, 9.9f), 6, true); Model("toolboard115", new Vector3(hw - 0.02f, 1.55f, 1.9f), 90); Model("drum135", new Vector3(hw - 0.45f, 0, 2.2f), 30, true);
        // the sign, one node wherever it is
        _n = Model("sign159", default, 0); _glow = (Node3D)_n.FindChild("Glow", true, false)!; _cord = (Node3D)_n.FindChild("Cord", true, false)!; _lamp = new Node3D(); _n.AddChild(_lamp); _lamp.AddChild(new OmniLight3D { Position = new Vector3(0, 0, -0.35f), LightColor = new Color(1f, 0.25f, 0.2f), LightEnergy = 1.1f, OmniRange = 3.2f });
        if (Loop(AnnexMesh.AssetPath("neon159.wav"), default, 5, BuzzDb) is { } s) { s.GetParent().RemoveChild(s); s.Autoplay = false; _n.AddChild(s); _buzz = s; } _hh = new Heard(_buzz, BuzzDb); _click = Click(_n, 2.3f, Touch, () => !_carried); _click.Roams = true; Stand(); AnnexWorld.SafePlaces.Add(Keeps);
    }
    const float BuzzDb = -16;
    void Stand() { _carried = _hung = _plug = _lock = false; _on = true; _at = Table + new Vector3(0, 0.904f, 0.02f); _face = W(new Vector3(0, 0, 1)) - W(default); Put(); }
    void Put()
    {
        _n.Visible = !_carried; if (_carried) { Dark(); return; } _n.Position = _at; var f = _face.LengthSquared() > 0.1f ? _face.Normalized() : Vector3.Back; _n.GlobalRotation = new Vector3(_hung ? 0 : Mathf.DegToRad(-14), Mathf.Atan2(-f.X, -f.Z), 0); if (!_hung) _n.Position = _at + new Vector3(0, 0.16f, 0); _cord.Visible = _hung; bool lit = _hung && _plug && _on; _glow.Visible = _lamp.Visible = lit; _hh!.Play(lit);
    }
    void Dark() { _glow.Visible = _lamp.Visible = false; _hh!.Play(false); }

    // ---------------------------------------------------------------- hanging, plugging and pulling

    void Touch()
    {
        if (!_hung) { TakeIt(); return; }
        if (_lock) { A.Ui.ShowDialog("SCP-159", In(Player.GlobalPosition) ? "Dark glass, and a plug on the floor. It's very quiet on the other side." : "You can see the back of the sign through the window. You can't get to it.", In(Player.GlobalPosition) ? new[] { "Plug it back in", "Leave it" } : new[] { "Leave it" }, i => { if (i == 0 && _lock && In(Player.GlobalPosition)) { _plug = true; Unlock("plugged back in"); } }); return; }
        if (!_plug) { A.Ui.ShowDialog("SCP-159", "It hangs in the window with its cord down the wall. There's a socket under it.", new[] { "Plug it in", "Take it down", "Leave it" }, i => { if (i == 0) Plug(); else if (i == 1) TakeIt(); }); return; }
        int n = Outside(); A.Ui.ShowDialog("SCP-159", _on ? "OPEN, it says, and hums. " + (n > 0 ? $"{(n == 1 ? "One of yours is" : $"{n} of yours are")} still outside." : "Everybody you came with is in here.") : "It's switched off.", new[] { "Pull the plug", _on ? "Turn off the switch" : "Turn on the switch", "Take it down", "Leave it" }, i => { if (i == 0) Pull(); else if (i == 1) { _on = !_on; Sound("SFX\\Interact\\Button.ogg", _at, 5); Put(); } else if (i == 2) TakeIt(); });
    }
    int Outside() { if (!Players.Multi || Flood(Seed(Player.GlobalPosition)) != "") return 0; return Players.All.Count(p => p.KillTimer >= 0 && !In(p.GlobalPosition)); }
    void TakeIt() { if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } if (_lock) Unlock("taken down"); _carried = true; _hung = _plug = false; _on = true; Put(); Inv.PickItem(Item("SCP-159", Temp, PlayerLocal + Vector3.Up * 0.3f)); Say("It's lighter than it looks, and warm down one side.", 4); if (Log) GD.Print("[159] taken"); }
    bool Mains(Vector3 at) => AnnexWorld.Mains(A, at);   // (the lights and the sockets go together)
    void Plug() { if (!Mains(W(_at))) { Say("Nothing. The socket's dead, like the lights.", 4); return; } _plug = true; Sound("SFX\\Interact\\Button2.ogg", _at with { Y = 0.3f }, 6); Put(); Say(_on ? "It flickers, and catches. OPEN." : "Nothing happens. The switch is off.", 4); }
    void Pull()
    {
        _plug = false; Sound(AnnexMesh.AssetPath("snap090.wav"), _at with { Y = 0.4f }, 6); if (!_on) { Put(); Say("You pull the plug on a sign that was already dark. A sign. Nothing else.", 5); return; } string why = Flood(Seed(Player.GlobalPosition)); if (why == "" && Forbidden() is { } no) why = no; if (why != "") { Put(); Say($"The light goes out, and that's all that happens. {why}", 6); if (Log) GD.Print($"[159] no lock: {why}"); return; }
        Seal(); Say("The light goes out. The room settles, like a jar when the lid takes.", 6);
    }
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName != Temp) return false; var cam = Player.Camera; var eye = cam.GlobalPosition; var look = -cam.GlobalBasis.Z; float best = 2.4f; Vector3? spot = null; Vector3 face = default;
        foreach (var (n, at, f, half) in AnnexKit.Shiny)
        {
            if (!GodotObject.IsInstanceValid(n) || !n.IsInsideTree() || !VisualStreamer.VisibleInTree(n)) continue; var p = n.ToGlobal(at); if (p.DistanceTo(eye) > 6 || half.Y < 0.2f) continue; var nr = (n.GlobalBasis * f).Normalized(); float dn = look.Dot(nr); if (Mathf.Abs(dn) < 0.2f) continue; float t = (p - eye).Dot(nr) / dn; if (t < 0.1f || t > best) continue; var h = eye + look * t; var side = nr.Cross(Vector3.Up).Normalized(); if (Mathf.Abs((h - p).Dot(side)) > half.X / 0.3f / 2 + 0.05f && Mathf.Abs((h - p).Dot(side)) > half.X + 0.6f || Mathf.Abs(h.Y - p.Y) > half.Y + 0.5f) continue;
            best = t; float s = Mathf.Sign((eye - p).Dot(nr)); face = nr * s; spot = p + side * Mathf.Clamp((h - p).Dot(side), -half.X * 0.7f, half.X * 0.7f) + face * 0.075f;
        }
        if (spot is not { } w) { Say("It wants a window. Hold it up to one and hang it there.", 4); return true; } _at = L(w); _face = face; _carried = false; _hung = true; _plug = false; _on = true; Inv.RemoveItem(it); Put(); Sound("SFX\\Interact\\PickItem2.ogg", _at, 7); Say("It hangs as if there'd always been a hook there. The cord reaches the socket under the window.", 5); if (Log) GD.Print($"[159] hung at {_at:0.0}"); return true;
    }

    // ---------------------------------------------------------------- the room behind it

    Vector3 Seed(Vector3 p) => new(p.X, AnnexWorld.Floor(A, p), p.Z);
    (int, int) Key(Vector3 p) => (Mathf.RoundToInt((p.X - _seed.X) / Cell), Mathf.RoundToInt((p.Z - _seed.Z) / Cell));
    /// <summary>Every bit of floor that can be walked to without going through a door. "" = a room; otherwise why it isn't one.</summary>
    string Flood(Vector3 seed)
    {
        _seed = seed; _floor = seed.Y; _cells.Clear(); _near = new(); var space = A.GetWorld3D().DirectSpaceState; var doors = Facility.Doors.Where(d => GodotObject.IsInstanceValid(d) && d.GlobalPosition.DistanceTo(seed) < 30 && Mathf.Abs(d.GlobalPosition.Y - seed.Y) < 2).ToList(); var q = new Queue<(int, int)>(); q.Enqueue((0, 0)); _cells.Add((0, 0));
        while (q.Count > 0)
        {
            var c = q.Dequeue(); var from = seed + new Vector3(c.Item1 * Cell, 1.15f, c.Item2 * Cell);
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var k = (c.Item1 + dx, c.Item2 + dz); if (_cells.Contains(k)) continue; var to = seed + new Vector3(k.Item1 * Cell, 1.15f, k.Item2 * Cell);
                if (doors.FirstOrDefault(d => Crosses(d, from, to)) is { } door) { if (!_near.Contains(door)) _near.Add(door); continue; } if (space.IntersectRay(Ray.Q(from, to, 1)).Count > 0 || space.IntersectRay(Ray.Q(to, to + Vector3.Down * 1.9f, 1)).Count == 0) continue;
                _cells.Add(k); q.Enqueue(k); if (_cells.Count > MaxCells) return "This isn't a room so much as a place where the corridor is wider.";
            }
        }
        if (_near.Count == 0) return "There's no door here for it to shut."; if (Log) GD.Print($"[159] room of {_cells.Count * Cell * Cell:0} m2, {_near.Count} doors"); return "";
    }
    List<DoorNode> _near = new();
    static bool Crosses(DoorNode d, Vector3 a, Vector3 b) { var la = d.GlobalTransform.AffineInverse() * a; var lb = d.GlobalTransform.AffineInverse() * b; var s = d.GlobalBasis.Scale; float za = la.Z * s.Z, zb = lb.Z * s.Z, x = (la.X + lb.X) / 2 * s.X; return Mathf.Abs(x) < 1.35f && (za <= 0 && zb > 0 || za > 0 && zb <= 0); }
    bool In(Vector3 p) { if (Mathf.Abs(p.Y - _floor - 0.7f) > 2) return false; var k = Key(p); if (_cells.Contains(k)) return true; int n = 0; foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) if (_cells.Contains((k.Item1 + dx, k.Item2 + dz))) n++; return n >= 2; }
    /// <summary>Rooms a game can't be finished without: the ways out, the checkpoints, SCP-914 and the lifts are never shut for good.</summary>
    string? Forbidden()
    {
        if (A.Modules.Any(m => m.InsideLocal(m.L(_seed), 0.2f))) return null; var r = Facility.RoomAt(_seed); string t = r?.Template.Name.ToLowerInvariant() ?? ""; return new[] { "gate", "exit", "check", "914", "elev", "tunnel", "tram", "start", "173", "079", "106", "ccont", "nuke" }.Any(t.Contains) ? "Too much depends on people getting through here." : null;
    }
    void Seal()
    {
        _lock = true; _doors.Clear(); _in.Clear(); _last.Clear(); foreach (var d in _near) { _doors.Add((d, d.Locked, d.AutoClose)); _old[d] = d.UseHook; d.Open = false; d.Locked = true; d.UseHook = inv => At(d, inv); } Bodies(); foreach (var b in _bodies) if (GodotObject.IsInstanceValid(b) && In(b.GlobalPosition)) _in.Add(b.GetInstanceId());
        Put(); Sound(AnnexMesh.AssetPath("seal159.wav"), _at, 14); if (Log) GD.Print($"[159] sealed: {_doors.Count} doors, {_in.Count} inside");
    }
    void Unlock(string why)
    {
        _lock = false; _let = null; foreach (var (d, l, _) in _doors) if (GodotObject.IsInstanceValid(d)) { d.Locked = l; d.UseHook = _old.GetValueOrDefault(d); } _doors.Clear(); foreach (var p in Players.All) p.Sealed = false; Put(); SayNear(W(_at), _plug ? "OPEN, it says again. Something in the walls lets go." : "Something in the walls lets go.", 5, 6); if (Log) GD.Print($"[159] open: {why}");
    }
    readonly Dictionary<DoorNode, Func<Inventory?, bool>?> _old = new();
    /// <summary>Its doors: whoever is inside may leave. Nobody comes back.</summary>
    bool At(DoorNode d, Inventory? inv) { if (!_lock) return false; if (!In(Player.GlobalPosition)) { Say("The button works. The light goes green. The door doesn't open, and it isn't stuck.", 5); return true; } _let = d; _letT = 2.6f; d.Locked = false; d.Open = true; Say("It lets you out. You have the feeling that it won't be letting you in.", 4); return true; }
    void Bodies() { _bodies.Clear(); foreach (var n in A.GetTree().Root.FindChildren("*", "CharacterBody3D", true, false)) if (n is Node3D b) _bodies.Add(b); }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) { _glow.Visible = true; return; } _hh!.Hear(this, dt);
        if (_carried && ((int)(_t / 2) != (int)((_t - dt) / 2)) && !Players.All.Any(p => p.Inv?.Slots.Any(s => s?.Data.TempName == Temp) == true) && !Facility.Items.Any(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == Temp)) Stand();   // (lost with whoever had it)
        if (_plug && !_lock && (int)(_t * 2) != (int)((_t - dt) * 2) && !Mains(W(_at))) { _plug = false; Put(); SayNear(W(_at), "The sign goes out with the lights.", 4, 6); } if (!_lock) { foreach (var p in Players.All) p.Sealed = false; return; }
        if (_let != null && (_letT -= dt) <= 0) { _let.Open = false; _let.Locked = true; _let = null; } foreach (var (d, _, _) in _doors) if (d != _let && GodotObject.IsInstanceValid(d)) { if (d.Open) d.Open = false; d.Locked = true; }
        if ((_bodyT -= dt) <= 0) { _bodyT = 2; Bodies(); } bool foe = false;
        foreach (var b in _bodies)
        {
            if (!GodotObject.IsInstanceValid(b) || !b.IsInsideTree()) continue; ulong id = b.GetInstanceId(); var at = b.GlobalPosition; if (!In(at)) { _last[id] = at; _in.Remove(id); continue; } if (_in.Contains(id)) { foe |= b is not (NpcHuman or NpcMtf or PlayerController) && b.Visible; continue; }
            // something that wasn't in here when the plug was pulled: it is where it was, outside
            var back = _last.TryGetValue(id, out var o) ? o : OutsideDoor(); if (b is PlayerController p) { p.Teleport(back, p.Rotation.Y); using var f = Players.FocusOn(p); Say("You're on the wrong side of the door. You don't remember turning round.", 4); } else b.GlobalPosition = back;
        }
        foreach (var p in Players.All) p.Sealed = !foe && p.KillTimer >= 0 && _in.Contains(p.GetInstanceId());
    }
    Vector3 OutsideDoor() { foreach (var (d, _, _) in _doors) foreach (int s in new[] { -1, 1 }) { var p = d.GlobalPosition + d.GlobalBasis.Z.Normalized() * s * 1.3f + Vector3.Up * 0.7f; if (!In(p)) return p; } return A.SpawnPoint(Number).pos; }
    public override void JoinerTick(float dt) { _t += dt; _hh!.Play(_glow.Visible); _hh.Hear(this, dt); }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("159")] = Live.Of(_carried, _hung, _plug, _on, _lock, _at, _face, _seed, Live.List(_in.Where(i => GodotObject.InstanceFromId(i) is Node3D).Select(i => (Node3D)GodotObject.InstanceFromId(i)), n => n.Name.ToString()).Replace('|', ','));
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "159", 9, out var s)) return; _carried = s.B(0); _hung = s.B(1); _plug = s.B(2); _on = s.B(3); if (_hung) { _at = s.V(5); _face = s.V(6); } if (s.B(4)) { _seed = s.V(7); _again = 0.5f; } if (!_hung && !_carried) Stand(); else Put(); }
    float _again = -1;
    public override void PlayerTick(float ft) { if (_again < 0) return; if ((_again -= ft / 70f) > 0) return; _again = -1; if (Flood(_seed) == "") Seal(); }   // (once everybody is where the save had them)
    public override string Describe() => $"carried {_carried} hung {_hung} plug {_plug} on {_on} lock {_lock} at {_at:0.0} cells {_cells.Count} doors {_doors.Count} in {_in.Count} let {_letT:0.0} sealed {Player.Sealed} player {PlayerLocal:0.0} huntable {Player.Huntable}";

    int _tst; NpcHuman? _tn; public override int StepTest => 24;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 159 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        var pane = new Vector3(1.5f, 1.6f, Z1); void Hang() { Go(new Vector3(1.5f, 0, Z1 + 1.1f), 0); if (!_carried) { _carried = true; Put(); Inv.PickItem(Item("SCP-159", Temp, PlayerLocal + Vector3.Up * 0.3f)); } }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe() + $" light {AnnexWorld.LightAt(A, W(new Vector3(0, 1.5f, 2))):0.000} mains {Mains(W(new Vector3(1.5f, 1.6f, 4.3f)))}"); break;
            case "take": if (_tst == 1) Go(Table + new Vector3(0, 0, 1.4f), 0); if (_tst == 3) { P(A.PressAt(_n.GlobalPosition)); P(Describe()); } break;
            case "lock": if (_tst == 1) Hang(); if (_tst == 3) { UseItem(Inv.Slots.First(s => s?.Data.TempName == Temp)!); P(Describe() + " | " + Messages.Text); } if (_tst == 4) { Plug(); P(Messages.Text); Pull(); P(Describe() + " | " + Messages.Text); } if (_tst == 6) { _tn = Human(NpcHuman.Kind.ClassD, new Vector3(2, 0, 2), 0, "D-1590"); _tn.State = 99; } if (_tst == 9) _tn!.GlobalPosition = W(new Vector3(1, 0.7f, 7)); if (_tst == 11) P($"npc put back at {L(_tn!.GlobalPosition):0.0}"); if (_tst == 12) { P($"let out: hook {At(_doors[0].d, Inv)} {Messages.Text} open {_doors[0].d.Open} inside {In(Player.GlobalPosition)}"); } if (_tst == 13) Go(new Vector3(-2, 0, 2.6f)); if (_tst == 17) Go(new Vector3(0, 0, 7)); if (_tst is 10 or 15 or 19) P(Describe() + $" door open {_doors.FirstOrDefault().d?.Open}"); if (_tst == 20) { Unlock("test"); P(Describe() + $" locked {_near[0].Locked}"); } break;
            case "off": if (_tst == 1) Hang(); if (_tst == 3) { UseItem(Inv.Slots.First(s => s?.Data.TempName == Temp)!); Plug(); _on = false; Pull(); P(Describe() + " | " + Messages.Text); } break;
        }
    }

    const string Shots = @"(four photographs, pinned in order)

1. The house, whole, on its range. The sign can be seen in the front window, unlit.

2. The house after one 155 mm shell. The roof has gone.

3. After eleven more. The back and both sides have gone. The front wall is standing up by itself.

4. A corporal, leaning on the front door with his shoulder. He's laughing. On the back somebody has written: he walked round behind it afterwards. There was nothing there to walk into. He says he still couldn't.";
    const string Procedure = @"PROCEDURE 159

1. Choose a room with a window and a socket.
2. Hang the sign in the window. Plug it in. Wait for it to light.
3. COUNT HEADS.
4. Pull the plug.

Do not use the switch. If it's dark before the plug comes out, all you have is a dark sign.

It will hold until it's plugged in again. We haven't found the thing it doesn't hold against. The people inside can walk out when they like. They can't walk back.

It needs a live socket to begin with. If the lights are out, so are you.

Two of us are on standby whenever it's in use. One inside. The one inside brings a book.";
    const string DocText = @"Item #: SCP-159

Object Class: Safe

Special Containment Procedures: SCP-159 is to be kept in secure storage. Knowledge of its properties is limited to personnel with Level 3 clearance, and access to Level 4. When in use, two personnel are to be on standby.

Description: SCP-159 is a neon sign reading OPEN, with a power cord and a switch.

When it hangs in a window, lit, and its plug is pulled, the building or room behind the window can't be entered. Doors do not open. Walls that are knocked down leave something in their place that is as good as a wall. This goes on until the sign is plugged in again.

If it is switched off first, nothing happens.

It works on people, vehicles, artillery, gas, and at least two objects in this facility that are known to pass through walls.

It does not mind who leaves.";
}
