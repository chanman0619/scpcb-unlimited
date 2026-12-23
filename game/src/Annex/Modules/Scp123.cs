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
/// SCP-123 "Contained Miniature Black Hole" (sloppyjoes7). User-approved card 2026-12-22: "Carryable and throwable like the
/// lonely glass ball. equipping it gives you an fps viewmodel where you can toss it to swallow things in its path. its good for
/// three uses after that it has a 50% chance of breaking open and swallowing everything within a room before collapsing in itself
/// and disappearing. it is able to swallow everything in its path except walls." An HCZ Level 2 cell: the cage, strapped to a
/// heavy table in the middle, a locker for hair nets and loose clothing, a denied request to use it as a dustbin. Near it the
/// view leans toward it and loose things roll its way. A creature nothing can kill is only gone for a few minutes.
/// </summary>
public sealed class Scp123 : AnnexModule
{
    public override string Number => "123";
    public override string Title => "Contained Miniature Black Hole";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 10f;
    public override int EntranceKey => 2;

    const float H = 5.2f;
    const string Temp = "hole123";
    const float R = AnnexModels13.CageR, Reach = 1.0f;     // what it takes as it passes: within a metre of its middle
    const int FreeUses = 3;
    const float RoomR = 11f;                               // what the collapse empties: the room, as far as this
    static readonly Vector3 TableAt = new(0, 0, 6f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    ItemNode? _hole;
    AnnexThrow? _fly;
    readonly AnnexWindup _wind = new();
    bool _strapped = true, _gone;
    float _collapse = -1, _swallowT, _pullT;
    Vector3 _colAt;
    readonly HashSet<DoorNode> _holes = new();
    Node3D _straps = null!, _well = null!;

    public override (Vector3 eye, Vector3 at) Photo => (TableAt + new Vector3(-1.0f, 0, -1.5f), TableAt + new Vector3(0, 1.1f, 0));
    public override float? PhotoFov => 38;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.95f, 0.88f), 1.1f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 6.6f), new Color(0.92f, 0.96f, 1f), 1.5f, 9);

        Model("table123", TableAt, 0, true);
        // the straps over it, buckled to the corners
        _straps = new Node3D { Position = TableAt + new Vector3(0, 0.805f, 0) }; Root.AddChild(_straps);
        var web = AnnexMesh.Solid(new Color(0.55f, 0.42f, 0.12f), 0.9f);
        foreach (int s in new[] { -1, 1 })
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 16; i++) { float a = Mathf.Pi * i / 16; float c = Mathf.Cos(a), q = Mathf.Sin(a); pts.Add(new Vector3(c * (i is 0 or 16 ? 0.62f : R + 0.02f), i is 0 or 16 ? 0.045f : R + q * (R + 0.02f) - (1 - q) * 0.1f, c * s * (i is 0 or 16 ? 0.62f : R + 0.02f)) * new Vector3(i is 0 or 16 ? 1 : 0.7071f, 1, i is 0 or 16 ? 1 : 0.7071f)); }
            _straps.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Ribbon(pts, _ => 0.05f, new Vector3(-s, 0, 1).Normalized()), MaterialOverride = web });
        }
        Item("SCP-123", Temp, TableAt + new Vector3(0, 0.815f, 0));
        ClickBox(TableAt + new Vector3(0, 0.8f + R, 0), new Vector3(R, R, R), 1.7f, Unstrap, () => _strapped && !_gone);
        // yellow line: three metres
        var line = AnnexMesh.Solid(new Color(0.7f, 0.55f, 0.08f), 0.9f);
        for (int i = 0; i < 60; i++) { float a = i * Mathf.Tau / 60; Kit.Box(TableAt + new Vector3(Mathf.Cos(a) * 3, 0.004f + i % 2 * 0.004f, Mathf.Sin(a) * 3), new Vector3(0.08f, 0.004f, 0.32f), line, 1f, false, null, -Mathf.RadToDeg(a)); }

        // hazard posts at the line with a rope between, conduits, the scale the thing is weighed on, a drain grid of ducts
        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.DegToRad(30 + i * 60), b = Mathf.DegToRad(90 + i * 60); var p0 = TableAt + new Vector3(Mathf.Cos(a) * 3.12f, 0, Mathf.Sin(a) * 3.12f); var p1 = TableAt + new Vector3(Mathf.Cos(b) * 3.12f, 0, Mathf.Sin(b) * 3.12f);
            if (Mathf.Abs(p0.X) > hw - 0.3f) continue;
            AnnexMesh.Cyl(Root, p0 + new Vector3(0, 0.02f, 0), 0.14f, 0.04f, AnnexModels12.Dark); AnnexMesh.Cyl(Root, p0 + new Vector3(0, 0.49f, 0), 0.022f, 0.9f, line); AnnexMesh.Ball(Root, p0 + new Vector3(0, 0.95f, 0), 0.035f, AnnexModels12.Dark);
            Kit.Volume(p0 + new Vector3(0, 0.45f, 0), new Vector3(0.12f, 0.9f, 0.12f));
            if (i is 4 or 3 || Mathf.Abs(p1.X) > hw - 0.3f) continue;     // open toward the door
            AnnexMesh.Tube(Root, new[] { p0 + Vector3.Up * 0.86f, (p0 + p1) / 2 + Vector3.Up * 0.7f, p1 + Vector3.Up * 0.86f }, _ => 0.012f, web, 20, 8);
        }
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.14f), H - 0.3f, Depth / 2), 0.06f, Depth - 0.1f, AnnexModels12.Dark, new Vector3(90, 0, 0), 14); AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.09f), H - 0.48f, Depth / 2), 0.03f, Depth - 0.1f, AnnexModels12.Steel, new Vector3(90, 0, 0), 12); }
        Kit.Light(new Vector3(0, H - 0.15f, Depth - 1.6f), new Color(0.92f, 0.96f, 1f), 0.8f, 7);
        // the clothing locker and the desk by the door
        Model("locker", new Vector3(-hw + 0.3f, 0, 1.6f), -90, true);
        Kit.Plate("HAIR NETS - TIGHT CLOTHING ONLY\nNO LOOSE ITEMS PAST THE LINE", new Vector3(-hw + 0.004f, 2.25f, 1.6f), 90, 0.75f, AnnexPlates.Style.Caution);
        Model("desk", new Vector3(3.3f, 0, 1.2f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(3.3f, 0, 2.1f), 0, 1f, true);
        Doc("Document SCP-123", DocText, new Vector3(3.1f, 0.79f, 1.25f));
        Doc("Request 123-W: Waste Disposal", Request, new Vector3(3.65f, 0.79f, 1.2f));
        Item("First Aid Kit", "firstaid", new Vector3(3.95f, 0.8f, 1.1f));

        // the darkness when it breaks open
        _well = new Node3D { Visible = false }; Root.AddChild(_well);
        AnnexMesh.BallHi(_well, Vector3.Zero, 0.5f, AnnexKit.Flat(Colors.Black, true));
        AnnexMesh.Torus(_well, Vector3.Zero, 0.62f, 0.02f, AnnexKit.Flat(new Color(0.85f, 0.9f, 1f), true), new Vector3(68, 15, 0));
    }

    ItemNode? Hole()
    {
        if (_gone) return null;
        if (_hole != null && GodotObject.IsInstanceValid(_hole) && !_hole.IsQueuedForDeletion()) return _hole;
        return _hole = Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion() && i.Data.TempName == Temp);
    }

    void Unstrap()
    {
        _strapped = false; _straps.Visible = false;
        Sound("SFX\\Interact\\LeverFlip.ogg", TableAt + Vector3.Up, 6, 0.6f);
        if (Hole() is { } h) h.TiedDown = false;
        Say("You let the straps off one at a time. The cage gives a small, eager hop, and settles.", 4);
    }

    // ---------------------------------------------------------------- the throw

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Temp) return false;
        Inv.SelectedItem = item;
        Say("You hold the cage well away from you. Click to throw it.", 4);
        return true;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp || _collapse >= 0) return false;
        _wind.Start(held, Player);
        return true;
    }

    void Release(ItemNode held)
    {
        _fly?.Stop();
        _hole = held;
        held.Data.State += 1;                              // its uses, kept with the item
        int use = (int)held.Data.State;
        _fly = AnnexThrow.Throw(Inv, held, 8.5f, R);
        _fly.ThroughDoors = true; _fly.Bounce = 0.3f;
        _fly.Moved = (_, to) => Swallow(to, Reach);
        _fly.Struck = v => { Sound("SFX\\Interact\\LeverFlip.ogg", L(_fly?.P ?? Vector3.Zero), 12, Mathf.Clamp(v / 8, 0.2f, 1)); };
        Sound(AnnexMesh.AssetPath("void123.wav"), L(_fly.P), 16);
        bool breaks = use > FreeUses && (_forceBreak ?? Rng.NextDouble() < 0.5);
        _breaks = breaks;
        if (Log) GD.Print($"[123] throw {use}{(breaks ? ": it will break open" : "")}");
        // (no hint that it is wearing out, or that it has burst: user 2026-12-22)
    }
    bool _breaks; bool? _forceBreak;

    /// <summary>Everything within r of a point goes in, but the walls.</summary>
    void Swallow(Vector3 at, float r, bool all = false)
    {
        bool Near(Vector3 p, float up = 0.9f) { var d = p + Vector3.Up * up - at; return new Vector2(d.X, d.Z).Length() < r && Mathf.Abs(d.Y) < Mathf.Max(r, 1.3f) + 0.4f && (!all || SameRoom(at, p + Vector3.Up * 0.3f)); }
        void Took(string what) { if (Log) GD.Print($"[123] swallowed {what}"); if (_swallowT <= 0) { _swallowT = 0.25f; Sound(AnnexMesh.AssetPath("void123.wav"), L(at), 14, 0.6f); } }
        foreach (var it in Facility.Items.ToList())
            if (GodotObject.IsInstanceValid(it) && !it.IsQueuedForDeletion() && it != _hole && !it.Data.Picked && it.Visible && Near(it.GlobalPosition, 0)) { Took(it.Data.Name); AnnexVoid.RemoveItem(A, it); }
        foreach (var h in NpcHuman.All.ToList())
            if (GodotObject.IsInstanceValid(h) && h.Visible && Near(h.GlobalPosition, 0.2f))
            {
                Took(h.Name); SayNear(h, h.IsDead ? "The body folds up into the cage and is gone." : $"{h.DisplayName} bends in the middle, all at once, and is gone.", 3);
                if (!h.IsDead) h.Die(); h.Vanish();
            }
        foreach (var m in AnnexVoid.Monsters(A).ToList())
            if (m.Visible && !AnnexVoid.Holds(m) && m is not Npc173 { IsDead: true } && Near(m.GlobalPosition, 0.2f)) { Took(m.GetType().Name); SayNear(m, "It is pulled out of shape, thinner and thinner, and then there's nothing there. For now.", 4); AnnexVoid.Take(m, 240); }
        foreach (var t in NpcHuman.AnnexThreats.ToList())
            if (t.IsActive && t.Target != null && Near(t.Node.GlobalPosition, 0.4f) && !AnnexVoid.Monsters(A).Contains(t.Node) && t.Node != _hole) { Took("SCP-" + t.Label); t.Target.Shot(400); }
        foreach (var d in Facility.Doors)
            if (GodotObject.IsInstanceValid(d) && !_holes.Contains(d) && !d.Open && Near(d.GlobalPosition, 1f)) { Took("a door"); TakeDoor(d); SayNear(d.GlobalPosition, "The door crumples through the bars of the cage like paper.", 3); }
        foreach (var c in CbDecal.Live.ToList())
            if (GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion() && Near(c.GlobalPosition, 0)) c.QueueFree();
        AnnexWorld.BreakLight(A, at, r * 0.6f);
        if (AnnexFires.Near(at, r) != null) AnnexFires.Douse(at, r);
        foreach (var p in Players.All)
            if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && (all || _fly == null || p != _fly.By || _fly.Age > 0.8f) && Near(p.GlobalPosition, 0) && p.GlobalPosition.DistanceTo(at) < (all ? r : 0.75f))
            { Took($"player {p.Slot}"); p.KillAs(DeathKind.Vanish, null, "Subject D-9341: missing. The search of the area found a clean floor, bare walls and nothing else. SCP-123 is presumed responsible."); }
    }

    /// <summary>In the room it broke open in: an annex module, or a room of the facility.</summary>
    bool SameRoom(Vector3 at, Vector3 p)
    {
        if (A.Modules.Find(m => m.InsideLocal(m.L(at + Vector3.Up * 0.3f))) is { } mod) return mod.InsideLocal(mod.L(p));
        if (A.Modules.Any(m => m.InsideLocal(m.L(p)))) return false;
        return !A.InGrid || Population.RoomAt(at) == Population.RoomAt(p);
    }

    bool Open(Vector3 from, Vector3 to) => Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, to, 1)) is var h && (h.Count == 0 || ((Vector3)h["position"]).DistanceTo(to) < 0.6f);

    void TakeDoor(DoorNode d)
    {
        _holes.Add(d);
        d.Open = true; d.Locked = true; d.AutoClose = false;
        d.SetLeafMaterial(new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0, 0, 0, 0) });
    }

    // ---------------------------------------------------------------- standing near it, and the collapse

    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode || Player.KillTimer < 0) return;
        float dt = ft / 70f;
        if (_collapse >= 0)
        {
            var to = _colAt - Player.GlobalPosition; float d = to.Length();
            if (d > RoomR || !SameRoom(_colAt, Player.GlobalPosition)) return;
            // dragged in: hard to walk away from, harder the nearer, but the door can still be reached
            float k = Mathf.Clamp(_collapse / 5f, 0, 1) * Mathf.Clamp(1.25f - d / 9f, 0.2f, 1);
            var step = (to with { Y = 0 }).Normalized() * dt * 1.5f * k;
            if (AnnexWorld.Clear(A, Player.GlobalPosition + Vector3.Down * 0.6f, Player.GlobalPosition + Vector3.Down * 0.6f + step * 6)) Player.GlobalPosition += step;
            Player.CameraShake = Mathf.Max(Player.CameraShake, 1 + k * 4);
            return;
        }
        if (Hole() is not { } h) return;
        bool held = h.Data.Picked && Inv.SelectedItem == h;
        if (h.Data.Picked) { if (held) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.25f); return; }
        var at = h.GlobalPosition + Vector3.Up * R;
        float dist = at.DistanceTo(Player.Camera.GlobalPosition);
        if (dist > 3 || dist < 0.5f || !Open(at, Player.Camera.GlobalPosition)) return;
        // the view leans toward it
        var dir = at - Player.Camera.GlobalPosition;
        float want = Mathf.RadToDeg(Mathf.Atan2(-dir.X, -dir.Z)), lean = (1 - dist / 3) * 0.55f;
        float off = Mathf.Abs(Mathf.Wrap(want - Player.YawDeg, -180, 180));
        if (off < 100 && off > 2) Player.YawDeg = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(Player.YawDeg), Mathf.DegToRad(want), dt * lean));
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        _swallowT -= dt;
        if (Annex.PhotoMode) return;
        if (_wind.Step(dt, out var let, out var by)) using (Players.FocusOn(by)) Release(let);
        if (Hole() is { } tied) tied.TiedDown = _strapped && !tied.Data.Picked;
        if (_fly != null)
        {
            _fly.Step(dt);
            if (_fly is { } f && f.Done) { bool gone = !GodotObject.IsInstanceValid(f.Item) || f.Item.Data.Picked; _fly = null; if (_breaks && !gone) Break(f.P); _breaks = false; }
            return;
        }
        if (_collapse >= 0) { Collapse(dt); return; }
        if (Hole() is not { } h || h.Data.Picked) return;
        if (_strapped && h.GlobalPosition.DistanceTo(W(TableAt + new Vector3(0, 0.82f, 0))) > 0.5f) { _strapped = false; _straps.Visible = false; }
        // loose things roll its way and stop against the bars
        if ((_pullT += dt) < 0.1f) return;
        float t = _pullT; _pullT = 0;
        var c = h.GlobalPosition;
        foreach (var it in Inv.WorldItems.ToList())
        {
            if (!GodotObject.IsInstanceValid(it) || it == h || it.Data.Picked || !it.Visible || it.Flying) continue;
            var to = c - it.GlobalPosition; float flat = new Vector2(to.X, to.Z).Length();
            if (flat > 3 || flat < R + 0.12f || Mathf.Abs(to.Y) > 1.2f) continue;
            var next = it.GlobalPosition + (to with { Y = 0 }).Normalized() * t * (0.12f + (3 - flat) * 0.2f);
            if (AnnexWorld.Clear(A, it.GlobalPosition + Vector3.Up * 0.03f, next + Vector3.Up * 0.03f)) it.GlobalPosition = next;
        }
    }

    void Break(Vector3 at)
    {
        if (Hole() is { } h) AnnexVoid.RemoveItem(A, h);
        _hole = null; _gone = true; _collapse = 0; _colAt = at;
        _well.GlobalPosition = at; _well.Visible = true; _well.Scale = Vector3.One * 0.05f;
        Sound(AnnexMesh.AssetPath("collapse123.wav"), L(at), 40);
        NpcHuman.Noise(at, 25);
        if (Log) GD.Print("[123] the cage breaks");
    }

    void Collapse(float dt)
    {
        _collapse += dt;
        float k = _collapse / 5f;
        _well.Scale = Vector3.One * (k < 1 ? 0.05f + k * k * 1.1f : Mathf.Max(0.001f, 1.15f * (1 - (k - 1) * 10)));
        if (k < 1)
        {
            // everything loose slides in, the nearest first
            foreach (var it in Inv.WorldItems.ToList())
                if (GodotObject.IsInstanceValid(it) && !it.Data.Picked && it.Visible && it.GlobalPosition.DistanceTo(_colAt) is var d && d < RoomR && SameRoom(_colAt, it.GlobalPosition + Vector3.Up * 0.3f))
                    it.GlobalPosition += (_colAt - it.GlobalPosition).Normalized() * dt * (0.5f + k * 5);
            foreach (var h in NpcHuman.All)
                if (GodotObject.IsInstanceValid(h) && h.Visible && h.GlobalPosition.DistanceTo(_colAt) < RoomR && SameRoom(_colAt, h.GlobalPosition)) h.GlobalPosition += ((_colAt - h.GlobalPosition) with { Y = 0 }).Normalized() * dt * k * 1.6f;
            Swallow(_colAt, 0.4f + k * 1.2f);
            return;
        }
        if (_collapse - dt < 5) { Swallow(_colAt, RoomR, true); if (Log) GD.Print("[123] collapsed"); }
        if (k > 1.12f) { _collapse = -1; _well.Visible = false; foreach (var p in Players.All) using (Players.FocusOn(p)) SayNear(_colAt, "It closes on itself with a sound like a held breath let go. SCP-123 is gone.", 5); }
    }

    public override void SaveLive(Dictionary<string, string> into) { into["Annex123.s"] = $"{(_strapped ? 1 : 0)}{(_gone ? 1 : 0)}"; into["Annex123.d"] = string.Join("|", _holes.Where(GodotObject.IsInstanceValid).Select(d => FormattableString.Invariant($"{d.GlobalPosition.X:0.0};{d.GlobalPosition.Y:0.0};{d.GlobalPosition.Z:0.0}"))); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (from.TryGetValue("Annex123.s", out var s) && s.Length == 2) { _strapped = s[0] == '1'; _gone = s[1] == '1'; _straps.Visible = _strapped; }
        if (from.TryGetValue("Annex123.d", out var ds))
            foreach (var one in ds.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                var f = one.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if (f.Length == 3 && Facility.Doors.FirstOrDefault(d => GodotObject.IsInstanceValid(d) && d.GlobalPosition.DistanceTo(new Vector3(f[0], f[1], f[2])) < 0.3f) is { } d2) TakeDoor(d2);
            }
    }

    public override string Describe() => _gone ? (_collapse >= 0 ? $"COLLAPSE {_collapse:0.0}" : "gone") : $"uses {Hole()?.Data.State ?? 0:0} {(_strapped ? "strapped" : "loose")} away {AnnexVoid.Count}";

    int _tst; readonly List<NpcHuman> _tn = new();
    public override int StepTest => 16;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 123 {arg}: {s}");
        _tst++;
        var b = Hole();
        void Take() { if (_strapped) Unstrap(); Inv.PickItem(b!); Player.Teleport(W(new Vector3(-2.5f, 0.7f, 1.2f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "hold": if (_tst == 1) { Unstrap(); Inv.PickItem(b!); Inv.SelectedItem = b; } if (_tst == 3) P($"held {Inv.SelectedItem == b}"); break;
            // click: one press lets the straps off, the next picks it up, using it only takes it in hand, the next throws it
            case "click":
            {
                string Now() => $"strapped {_strapped} carried {b!.Data.Picked} held {Inv.SelectedItem == b} uses {b.Data.State:0} flying {_fly != null}";
                void Press() { PlayerController.TestHold = true; if (Inv.ClosestItem is { } ci) Inv.PickItem(ci); }   // as the mouse press does
                if (_tst == 1) { Player.Teleport(W(TableAt + new Vector3(0, 0.7f, -1.15f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = 22; }
                if (_tst == 3) { P($"closest {Inv.ClosestItem?.Data.TempName ?? "-"} (want -)"); Press(); }
                if (_tst == 4) { P($"1st press: {Now()}"); PlayerController.TestHold = false; }
                if (_tst == 6) { P($"closest {Inv.ClosestItem?.Data.TempName ?? "-"} (want hole123)"); Press(); }
                if (_tst == 8) { P($"2nd press: {Now()}"); PlayerController.TestHold = false; }
                if (_tst == 9) { PlayerController.TestHold = true; Inv.CloseForUse(); Inv.SelectedItem = b; Inv.OnUsed(); }
                if (_tst == 11) { P($"used: {Now()}"); PlayerController.TestHold = false; Player.Teleport(W(new Vector3(-2.5f, 0.7f, 1.2f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = 0; }
                if (_tst == 13) PlayerController.TestHold = true;
                if (_tst == 15) { P($"thrown: {Now()}"); PlayerController.TestHold = false; }
                break;
            }
            // path: thrown past two people, a kit and a monster: all gone, the wall stops it
            case "path":
                if (_tst == 1) { Take(); foreach (float z in new[] { 3.4f, 5f }) { var n = Human(NpcHuman.Kind.ClassD, new Vector3(-2.5f, 0, z), 0, $"D-12{z * 10:0}"); n.Compel(W(new Vector3(-2.5f, 0, z))); _tn.Add(n); } Item("First Aid Kit", "firstaid", new Vector3(-2.5f, 0.05f, 4.2f)); }
                if (_tst == 2) { P($"items {Facility.Items.Count(i => i.Data.TempName == "firstaid" && InsideLocal(L(i.GlobalPosition)))} people {_tn.Count(n => n.Visible)}"); HeldClick(b!); }
                if (_tst == 5) P($"items {Facility.Items.Count(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == "firstaid" && InsideLocal(L(i.GlobalPosition)))} people {_tn.Count(n => GodotObject.IsInstanceValid(n) && n.Visible)} ball {L(b!.GlobalPosition):0.0} uses {b.Data.State}");
                break;
            // break: the fourth throw, breaking for certain: you stand at the door, then run
            case "break": case "stay":
                if (_tst == 1) { Take(); b!.Data.State = FreeUses; _forceBreak = true; }
                if (_tst == 2) { HeldClick(b!); }
                if (_tst == 5 && arg == "break") Player.Teleport(W(new Vector3(0, 0.7f, -3f)), Mathf.DegToRad(RootYawDeg));
                if (_tst == 14) P($"gone {_gone} alive {Player.KillTimer >= 0} items left {Inv.WorldItems.Count(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && InsideLocal(L(i.GlobalPosition)))}");
                break;
            // door: thrown at the shut entrance
            case "door":
                if (_tst == 1) { Take(); Entrance!.Open = false; Player.Teleport(W(new Vector3(0, 0.7f, 3f)), Mathf.DegToRad(RootYawDeg)); }
                if (_tst == 3) HeldClick(b!);
                if (_tst == 6) P($"door taken {_holes.Contains(Entrance!)} ball {L(b!.GlobalPosition):0.0}");
                break;
            // lean: standing near it, the view turned away 40 degrees
            case "lean": if (_tst == 1) { Player.Teleport(W(TableAt + new Vector3(0, 0.7f, -1.6f)), Mathf.DegToRad(RootYawDeg + 140)); Item("9V Battery", "bat", new Vector3(TableAt.X + 1.5f, 0.05f, TableAt.Z)); } if (_tst is 2 or 6) P($"yaw off {Mathf.Abs(Mathf.Wrap(RootYawDeg + 180 - Player.YawDeg, -180, 180)):0} battery {Facility.Items.Where(i => i.Data.TempName == "bat").Select(i => L(i.GlobalPosition).DistanceTo(TableAt + new Vector3(0, 0.83f, 0))).Min():0.00} m"); break;
        }
    }

    const string DocText = @"Item #: SCP-123

Object Class: Euclid

Special Containment Procedures: SCP-123 is to be strapped and chained to a table of no less than 200 kg, bolted to the floor in the middle of a room of at least 5 m x 5 m x 5 m. No other object is to be kept within three metres of it. Staff who pass the line are to wear close-fitting clothing and a hair net, with nothing in their pockets. Hands are to be kept outside the cage at all times.

Description: SCP-123 is a black hole about a millimetre across, held in the middle of a hollow cage. The cage is a geodesic sphere 65 cm across, of a grey metal that has not been identified, made of sixty open triangles. The hole does not touch the cage, and keeps to its centre however the cage is moved.

SCP-123 weighs far less than it should. Its pull is weak outside the cage: a person three metres away feels a slight lean, and light objects roll toward it. Anything that passes between the struts is destroyed. SCP-123 has not been seen to grow.

The cage has been carried, dropped, and once kicked. It is not known how much of that it will stand.";

    const string Request = @"REQUEST 123-W

From: Facilities
To: Containment, Heavy
Subject: Use of SCP-123 for waste disposal

It takes anything, it never fills up, and it is forty metres from the incinerator that has been broken since March. We propose one supervised session a week.

---
DENIED.

You are asking to post rubbish through a hole in the world because the bin is broken.

Nobody knows what the cage is made of, how strong it is, or what happens when a strut goes. My own estimate is that it would empty the room it was in and then itself. Mend the incinerator.";
}
