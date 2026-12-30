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
/// SCP-133 "Instant Hole" (unknown author, rewritten by Aelanna). User-approved card 2026-12-22. LCZ Level 4 vault: the original wooden
/// crate, a test wall of materials, a memo about the missing units. The item is a sheet of FIVE single-use dots. On a wall or door: a hole
/// to look, listen and shoot through. On a card reader, palm scanner or keypad: the lock is drilled, and that door can never be locked
/// again. On a locked drawer or cabinet: it's open. On SCP-079's machine: that's the end of it. On a person: fatal - also on yourself.
/// Heavy containment and lead doors only get a dent.
/// </summary>
public sealed class Scp133 : AnnexModule
{
    public const string Temp = "holes133"; const int Dots = 5; const float Thick = 0.61f, Arm = 1.7f;
    public override string Number => "133";
    public override string Title => "Instant Hole";
    public override string ObjectClass => "Safe";
    public override float Width => 7f;
    public override float Depth => 8.4f;
    public override int EntranceKey => 4;   // two Level 4 staff must sign for a unit

    const float H = 2.8f;
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static Scp133? _me;

    sealed class HoleAt { public Node3D A = null!, B = null!; public Vector3 N; public bool Door; public Annex.Clickable? Ca, Cb; public bool Ok => GodotObject.IsInstanceValid(A) && GodotObject.IsInstanceValid(B); }
    static readonly List<HoleAt> _holes = new();
    AnnexHoleView? _view;
    readonly HashSet<int> _drilled = new(); float _t; bool _warned;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.02f, -0.18f, 3.72f), new Vector3(0.02f, 0.93f, 4.1f));
    public override float? PhotoFov => 30;

    public static void RegisterItems() => ItemTemplates.Register("SCP-133", Temp, "annexgen:holes133", "annexgen:icon:holes133", "", 1f / Units.BlitzToMeters).Snd(0);

    public override void Build()
    {
        _me = this; _holes.Clear(); float hw = Width / 2;
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("metalpanels.jpg"), AnnexKit.Mat("concrete.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(0.95f, 0.97f, 1f), 1.6f, 7.5f); Kit.Light(new Vector3(0, H - 0.15f, 6.2f), new Color(0.95f, 0.97f, 1f), 1.75f, 8);
        // the sheets signed out for testing, on a steel table; the crate of the rest is nailed shut again
        var tb = new Vector3(0, 0, 4.1f); Kit.Box(tb + new Vector3(0, 0.875f, 0), new Vector3(1.5f, 0.05f, 0.7f), AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.65f, 0.3f), 1f, true); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Kit.Box(tb + new Vector3(a * 0.68f, 0.425f, b * 0.28f), new Vector3(0.05f, 0.85f, 0.05f), AnnexModels12.Dark, 1f, false);
        for (int i = 0; i < 2; i++) { var it = Item("SCP-133", Temp, tb + new Vector3(0.02f + i * 0.4f, 0.905f, -i * 0.06f)); it.Data.State = Dots; Turn(it, 180 + i * 24); }
        Doc("SCP-133 Test Record", Tests, tb + new Vector3(-0.5f, 0.905f, 0.02f));
        Model("crate133", new Vector3(-hw + 0.85f, 0, 6.6f), 90, true); Model("crate133", new Vector3(-hw + 0.85f, 0, 4.7f), 90, true);
        var tw = Model("testwall133", new Vector3(1.55f, 0, 7.35f), 0, true);
        // every end that can be looked into, on whichever machine this is
        var marks = tw.FindChildren("HoleMark*", "Node3D", true, false).Cast<Node3D>().Concat(tw.FindChildren("@Node3D*", "Node3D", true, false).Cast<Node3D>().Where(x => x.HasMeta(Sn.Of("thick")))).Distinct().Select(x => (x, (float)x.GetMeta(Sn.Of("thick")))).ToArray();
        IEnumerable<(Node3D, float)> Ends()
        {
            foreach (var m in marks) yield return m;
            foreach (var h in _holes) if (h.Ok) { float t = h.A.GlobalPosition.DistanceTo(h.B.GlobalPosition); yield return (h.A, t); yield return (h.B, t); }
            if (ScpcbD.Game.GameRoot.NetPuppet) foreach (var r in ScpcbD.Game.Events.EventPropSync.Roots) if (r.HasMeta(Sn.Of("thick"))) yield return (r, (float)r.GetMeta(Sn.Of("thick")));   // the host's
        }
        A.AddChild(_view = new AnnexHoleView { Ends = Ends });
        Model("desk", new Vector3(hw - 0.5f, 0, 2.6f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.35f, 0, 2.6f), -90, 1f, true);
        Doc("Document SCP-133", DocText, new Vector3(hw - 0.5f, 0.79f, 2.25f)); Doc("Memo: Missing Units", Memo, new Vector3(hw - 0.55f, 0.79f, 2.85f));
        Model("camera133", new Vector3(1.2f, 0, 5.75f), 174, true); Model("shelf133", new Vector3(-hw + 0.22f, 0, 1.1f), -90, true);
        WallMount(Kit.Plate("DO NOT TOUCH THE BLACK SIDE.\nDO NOT TOUCH THE OTHER SIDE EITHER.", new Vector3(-hw + 0.004f, 1.65f, 2.6f), 90, 0.9f, AnnexPlates.Style.Danger), "133 warning");
        WallMount(Kit.Plate("INSTANT HOLES\u2122\nA PRODUCT OF THE FACTORY\n800 UNITS", new Vector3(-hw + 0.004f, 1.65f, 5.65f), 90, 0.55f, AnnexPlates.Style.White), "133 label");
    }

    // ---------------------------------------------------------------- in the hand

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Temp) return false;
        if (item.Data.State <= 0) item.Data.State = Dots;
        if (!_warned) { _warned = true; }
        Inv.SelectedItem = item;
        A.Ui.ShowDialog("SCP-133", $"{item.Data.State:0} waxy black dot{(item.Data.State > 1 ? "s" : "")} on a sheet of backing paper.", new[] { "Take one off, carefully.", "Press one to your chest.", "Put it away." }, i =>
        {
            if (i == 2) { Inv.SelectedItem = null; return; }
            if (i == 0) { Inv.SelectedItem = item; Say("Hold it up to a wall, a door, a lock... or somebody. Click to stick it on.", 5); return; }
            A.Ui.ShowDialog("SCP-133", "It would be a hole. In you.", new[] { "No.", "Do it." }, j => { if (j == 1) { Use(item); Sfx.Play3D(Player, AnnexMesh.AssetPath("hole133.wav"), 8, 1); Player.KillAs(DeathKind.Default, Player.GlobalPosition, "\"Subject D-9341 found with one application of SCP-133 to the chest. The wall behind him was also affected. Nobody has been able to say what he expected.\""); } });
        });
        return true;
    }

    /// <summary>One dot gone.</summary>
    static void Use(ItemNode it) { it.Data.State -= 1; if (it.Data.State > 0) return; if (Players.Focus is { } p && p.Inv != null) { p.Inv.SelectedItem = null; p.Inv.RemoveItem(it); } }

    /// <summary>A dot spent on a locked drawer, cabinet or box (their own rooms ask): true if one was in hand.</summary>
    public static bool Spend(PlayerController p, Node3D at)
    {
        if (_me == null || p.Inv?.SelectedItem is not { } it || it.Data.TempName != Temp) return false;
        Use(it); Sfx.Play3D(at, AnnexMesh.AssetPath("hole133.wav"), 9, 0.9f); return true;
    }

    /// <summary>A dot held to a door's reader, scanner or keypad (Interaction.Press).</summary>
    public static bool Drill(PlayerController p, DoorNode d, Node3D? button)
    {
        if (_me is not { } m || !GodotObject.IsInstanceValid(m.Root) || p.Inv?.SelectedItem is not { } it || it.Data.TempName != Temp) return false;
        using var __f = Players.FocusOn(p); int idx = m.Facility.Doors.IndexOf(d);
        if (m._drilled.Contains(idx)) return false;                      // it's only a button now
        if (d.IsElevatorDoor != 0 || d.Data.KeyCard == 0 && d.Data.Code == "") { Say("There's no lock in this one to drill.", 4); return true; }
        Use(it); Sfx.Play3D(button ?? (Node3D)d, AnnexMesh.AssetPath("hole133.wav"), 10, 1);
        if (button != null && AnnexModels.Make(d.Data.Kind == 0 ? "hole133" : "dent133") is { } mark)
        { d.AddChild(mark); mark.GlobalTransform = new Transform3D(button.GlobalBasis.Orthonormalized(), button.GlobalPosition + ToPlayer(button, p) * 0.055f); if (mark.GlobalBasis.Z.Dot(ToPlayer(button, p)) < 0) mark.RotateObjectLocal(Vector3.Up, Mathf.Pi); }
        if (d.Data.Kind != 0) { Say("The dot sinks in a few millimetres and stops. There's a good deal more steel behind this lock than behind the others.", 6); return true; }
        m._drilled.Add(idx); m.Open(d); d.Open = true;
        Sfx.Play3D(d, "SFX\\Door\\DoorOpen1.ogg", 12); Say("Where the lock was there's a clean round hole. The door opens. It won't be locked again.", 6);
        if (Log) GD.Print($"[133] drilled door {idx}");
        return true;
    }
    static Vector3 ToPlayer(Node3D b, PlayerController p) { var z = b.GlobalBasis.Z.Normalized(); return z.Dot(p.GlobalPosition - b.GlobalPosition) >= 0 ? z : -z; }
    void Open(DoorNode d) { d.Data.KeyCard = 0; d.Data.Code = ""; d.Locked = false; }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp || A.Ui.DialogOpen) return false;
        var cam = Player.Camera; var from = cam.GlobalPosition; var dir = -cam.GlobalBasis.Z.Normalized(); var space = Root.GetWorld3D().DirectSpaceState;
        using var hit = space.IntersectRay(Ray.Q(from, from + dir * Arm, 1 | DoorNode.DoorLayer)); float wall = hit.Count > 0 ? from.DistanceTo((Vector3)hit["position"]) : Arm;
        // somebody
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible) continue;
            var c = h.GlobalPosition + Vector3.Up * 0.25f; float t = Mathf.Clamp((c - from).Dot(dir), 0, wall); var q = from + dir * t; if (t >= wall && c.DistanceTo(from) > 1 || new Vector2(q.X - c.X, q.Z - c.Z).Length() > 0.3f || Mathf.Abs(q.Y - c.Y) > 0.85f) continue;
            if (ScpAttack.Immune(h)) { Say("The dot won't stick. You decide not to insist.", 4); return true; }
            Use(held); Sfx.Play3D(h, AnnexMesh.AssetPath("hole133.wav"), 12, 1); NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 30); h.Die();
            Say(Rng.Next(2) == 0 ? "It's very quick. It's very round." : "They look down at it, and then they fall.", 5); if (Log) GD.Print($"[133] {h.DisplayName} dead"); return true;
        }
        foreach (var m in NpcMtf.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(m) || m.IsDead || !m.Visible) continue;
            var c = m.GlobalPosition + Vector3.Up * 0.35f; float t = Mathf.Clamp((c - from).Dot(dir), 0, wall); var q = from + dir * t; if (t >= wall && c.DistanceTo(from) > 1 || new Vector2(q.X - c.X, q.Z - c.Z).Length() > 0.3f || Mathf.Abs(q.Y - c.Y) > 0.9f) continue;
            Use(held); Sfx.Play3D(m, AnnexMesh.AssetPath("hole133.wav"), 12, 1); NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 30); m.TakeBullet(9999); return true;
        }
        // cameras and their screens (SCP-079's own machine asks for itself: AnnexScp079.Terminal)
        foreach (var s in SecurityCam.All.ToList())
            if (GodotObject.IsInstanceValid(s) && (Off(s.GlobalPosition, from, dir) || s.ScreenHolder is { } sh && GodotObject.IsInstanceValid(sh) && s.ScreenOn && Off(sh.GlobalPosition, from, dir)))
            { Use(held); Sfx.Play3D(s, AnnexMesh.AssetPath("hole133.wav"), 10, 1); s.ScreenOn = false; Say("The picture goes out like a candle.", 4); if (Log) GD.Print("[133] camera out"); return true; }
        if (hit.Count == 0) { Say("There's nothing in reach to stick it on.", 3); return true; }
        // a wall or a door
        var at = (Vector3)hit["position"]; var n = ((Vector3)hit["normal"]).Normalized(); if (n.Dot(dir) > 0) n = -n;
        if (_holes.Any(h => h.Ok && (h.A.GlobalPosition.DistanceTo(at) < 0.09f || h.B.GlobalPosition.DistanceTo(at) < 0.09f))) { Say("There's a hole there already.", 3); return true; }
        if (Mathf.Abs(n.Y) > 0.7f) { Say("Not under your own feet.", 3); return true; }
        var door = DoorOf(hit["collider"].AsGodotObject() as Node);
        if (door != null && door.Data.Kind != 0) { Use(held); Put("dent133", at, n, (Node3D)hit["collider"].AsGodotObject()); Sfx.Play3D(door, AnnexMesh.AssetPath("hole133.wav"), 10, 0.7f); Say("The dot sinks in a few millimetres and stops. That is a very thick door.", 5); return true; }
        if (Far(at, n) is not { } b) { Say("You knock on it first. It's solid a long way in: no hole would come out the other side.", 5); return true; }
        if (Player.IsLocal) AnnexHeldView.Swing();
        Use(held); var node = Make(at, n, b, door != null ? (Node3D)hit["collider"].AsGodotObject() : null);
        Sfx.Play3D(node.A, AnnexMesh.AssetPath("hole133.wav"), 10, 1); Say("You press the dot flat, and it isn't there any more. Neither is what was behind it. Click the hole to put your eye to it.", 6);
        if (Log) GD.Print($"[133] hole {at:0.00} -> {b:0.00}, {at.DistanceTo(b) * 100:0} cm{(door != null ? " in a door" : "")}");
        return true;
    }
    static bool Off(Vector3 p, Vector3 from, Vector3 dir) { float t = (p - from).Dot(dir); return t > 0 && t < 2.2f && (from + dir * t).DistanceTo(p) < 0.24f; }
    static DoorNode? DoorOf(Node? n) { for (; n != null; n = n.GetParent()) if (n is DoorNode d) return d; return null; }

    /// <summary>The other face of what a dot is stuck on: found by looking back at it from beyond.</summary>
    Vector3? Far(Vector3 at, Vector3 n)
    {
        var space = Root.GetWorld3D().DirectSpaceState;
        for (float d = 0.08f; d <= Thick + 0.16f; d += 0.08f)
        {
            var o = at - n * d; var h = space.Cast(Ray.Q(o, at + n * 0.01f, 1 | DoorNode.DoorLayer)); if (h.Count == 0) continue;
            var p = (Vector3)h["position"]; if (((Vector3)h["normal"]).Normalized().Dot(n) > -0.8f || p.DistanceTo(at) > Thick || p.DistanceTo(o) < 0.005f) continue;
            // and there is somewhere there to look into, not the hollow inside a wall
            var open = space.Cast(Ray.Q(p - n * 0.01f, p - n * 0.5f, 1 | DoorNode.DoorLayer)); if (open.Count > 0) continue;
            return p;
        }
        return null;
    }

    Node3D Put(string model, Vector3 at, Vector3 n, Node3D? on)
    {
        var h = new Node3D { Name = "Hole133" }; if (AnnexModels.Make(model) is { } m) h.AddChild(m);
        ((Node?)on ?? A).AddChild(h); h.GlobalTransform = new Transform3D(Basis.LookingAt(-n, Vector3.Up), at); AnnexRoomSync.Spawned.Add(h); return h;
    }
    HoleAt Make(Vector3 a, Vector3 n, Vector3 b, Node3D? on)
    {
        var h = new HoleAt { A = Put("hole133", a, n, on), B = Put("hole133", b, -n, on), N = n, Door = on != null }; _holes.Add(h); Deep(h);
        h.Ca = Click(h.A, 1.4f, () => Look(h.B, h.A)); h.Cb = Click(h.B, 1.4f, () => Look(h.A, h.B)); h.Ca.Roams = h.Cb.Roams = true; h.Ca.Half = h.Cb.Half = Vector3.One * 0.05f;
        return h;
    }
    /// <summary>How thick the wall is, told to the joined players along with the hole.</summary>
    static void Deep(HoleAt h) { float t = h.A.GlobalPosition.DistanceTo(h.B.GlobalPosition); h.A.SetMeta(Sn.Of("thick"), t); h.B.SetMeta(Sn.Of("thick"), t); }
    void Look(Node3D far, Node3D near)
    {
        var d = (far.GlobalPosition - near.GlobalPosition).Normalized(); var e = far.GlobalPosition + d * 0.03f; A.Ui.Peek(e.X, e.Y, e.Z, d.X, d.Y, d.Z);
        if (Log) GD.Print($"[133] looking through at {e:0.00}");
    }

    /// <summary>A shot that struck a wall at 'hit' goes on from the returned point if it found one of the holes (PlayerGun).</summary>
    public static Vector3? Through(Vector3 hit)
    {
        foreach (var h in _holes)
        {
            if (!h.Ok) continue;
            if (h.A.GlobalPosition.DistanceTo(hit) < 0.05f) return h.B.GlobalPosition + (h.B.GlobalPosition - h.A.GlobalPosition).Normalized() * 0.02f;
            if (h.B.GlobalPosition.DistanceTo(hit) < 0.05f) return h.A.GlobalPosition + (h.A.GlobalPosition - h.B.GlobalPosition).Normalized() * 0.02f;
        }
        return null;
    }

    public override void Tick(float ft)
    {
        if (_tour >= 0 && ++_tour % 10 == 0) { _tourTick = true; Test("tour"); _tourTick = false; }
        if ((_t += ft) < 20) return; _t = 0;
        foreach (int i in _drilled) if (i >= 0 && i < Facility.Doors.Count && GodotObject.IsInstanceValid(Facility.Doors[i])) Open(Facility.Doors[i]);
    }

    public override void SaveLive(Dictionary<string, string> into)
    {
        into["Annex133.doors"] = string.Join(";", _drilled);
        into["Annex133.holes"] = string.Join("|", _holes.Where(h => h.Ok && !h.Door).Select(h => { var a = h.A.GlobalPosition; var b = h.B.GlobalPosition; return FormattableString.Invariant($"{a.X:0.000};{a.Y:0.000};{a.Z:0.000};{b.X:0.000};{b.Y:0.000};{b.Z:0.000};{h.N.X:0.000};{h.N.Y:0.000};{h.N.Z:0.000}"); }));
        into["Annex133.dholes"] = string.Join("|", _holes.Where(h => h.Ok && h.Door && DoorOf(h.A) != null).Select(h => { var d = DoorOf(h.A)!; var p = h.A.GetParent<Node3D>(); return $"{Facility.Doors.IndexOf(d)}~{d.GetPathTo(p)}~{GD.VarToStr(h.A.Transform)}~{GD.VarToStr(h.B.Transform)}"; }));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (from.TryGetValue("Annex133.doors", out var s)) { _drilled.Clear(); foreach (var f in s.Split(';', StringSplitOptions.RemoveEmptyEntries)) _drilled.Add(int.Parse(f)); _t = 99; Tick(0); }
        foreach (var h in _holes) if (h.Ok) { AnnexRoomSync.Spawned.Remove(h.A); AnnexRoomSync.Spawned.Remove(h.B); h.A.QueueFree(); h.B.QueueFree(); } _holes.Clear();
        if (from.TryGetValue("Annex133.holes", out var l))
            foreach (var e in l.Split('|', StringSplitOptions.RemoveEmptyEntries))
            { var v = e.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); Make(new Vector3(v[0], v[1], v[2]), new Vector3(v[6], v[7], v[8]), new Vector3(v[3], v[4], v[5]), null); }
        if (from.TryGetValue("Annex133.dholes", out var dl))
            foreach (var e in dl.Split('|', StringSplitOptions.RemoveEmptyEntries))
                if (e.Split('~') is { Length: 4 } f && int.Parse(f[0]) is var i && i >= 0 && i < Facility.Doors.Count && Facility.Doors[i].GetNodeOrNull<Node3D>(f[1]) is { } p)
                { var h = Make(Vector3.Zero, Vector3.Forward, Vector3.Forward * 0.1f, p); h.A.Transform = GD.StrToVar(f[2]).AsTransform3D(); h.B.Transform = GD.StrToVar(f[3]).AsTransform3D(); h.N = h.A.GlobalBasis.Z; Deep(h); }
    }
    public override string Describe() => $"holes {_holes.Count(h => h.Ok)} drilled {_drilled.Count} dots {Inv.Slots.Where(i => i?.Data.TempName == Temp).Sum(i => i!.Data.State)}";

    int _tst, _tour = -1; bool _tourTick; DoorNode? _td; NpcHuman? _tn;
    public override int StepTest => 12;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 133 {arg}: {s}");
        void Aim(Vector3 g) { var d = (g - Player.Camera.GlobalPosition).Normalized(); Player.Teleport(Player.GlobalPosition + Vector3.Down * 0.66f, Mathf.Atan2(-d.X, -d.Z)); Player.SetPitch(Mathf.Asin(d.Y)); Player.Camera.ForceUpdateTransform(); }
        if (arg == "tour") { if (_tour < 0) _tour = 0; else if (!_tourTick) return; }   // (in quick steps of its own)
        _tst++;
        if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, 2f)), Mathf.DegToRad(RootYawDeg)); var it = Item("SCP-133", Temp, new Vector3(0, 0.9f, 2)); it.Data.State = Dots; Inv.PickItem(it); Inv.SelectedItem = it; }
        switch (arg)
        {
            case "hold": if (_tst == 1 && Array.Find(CmdArgs.All, x => x.StartsWith("--dots=")) is { } dn) Inv.SelectedItem!.Data.State = int.Parse(dn[7..]); break;
            case "see":     // a hole in the front wall looked at from half a metre
                if (_tst == 2) Player.Teleport(W(new Vector3(-1.6f, 0.7f, 0.6f)), Mathf.DegToRad(RootYawDeg));
                if (_tst == 3) { Aim(W(new Vector3(-1.6f, 1.4f, 0))); P($"stuck {HeldClick(Inv.SelectedItem!)} {Messages.Text}"); }
                if (_tst > 5) { Aim(W(new Vector3(-1.6f, 1.4f, 0))); P($"views live {_view!.Live} {Describe()}"); } break;
            case "seedoor":
                if (_tst == 2) Player.Teleport(Entrance!.GlobalPosition + Root.GlobalBasis.Z * 0.75f + Vector3.Up * 0.7f, Mathf.DegToRad(RootYawDeg));
                if (_tst == 3) { Aim(Entrance!.GlobalPosition + Vector3.Up * 1.4f); P($"stuck {HeldClick(Inv.SelectedItem!)} {Messages.Text}"); }
                if (_tst > 5) { if (_holes.Count > 0) Aim(_holes[0].A.GlobalPosition); P($"views live {_view!.Live} {Describe()}"); } break;
            case "reload":  // a wall's and a door's hole written out and read back
                if (_tst == 2) { Player.Teleport(W(new Vector3(-1.6f, 0.7f, 0.65f)), Mathf.DegToRad(RootYawDeg)); }
                if (_tst == 3) { Aim(W(new Vector3(-1.6f, 1.4f, 0))); P($"wall {HeldClick(Inv.SelectedItem!)}"); Player.Teleport(W(new Vector3(0, 0.7f, 0.8f)), Mathf.DegToRad(RootYawDeg)); }
                if (_tst == 4) { Aim(W(new Vector3(0.15f, 1.5f, 0))); P($"door {HeldClick(Inv.SelectedItem!)}"); }
                if (_tst is 5 or 7) P($"{(_tst == 5 ? "before" : "after")}: " + string.Join(" | ", _holes.Select(h => $"{h.A.GlobalPosition:0.00} {h.B.GlobalPosition:0.00} thick {(float)h.A.GetMeta(Sn.Of("thick")):0.000} door {h.Door} ok {h.Ok}")));
                if (_tst == 5) { var d = new Dictionary<string, string>(); SaveLive(d); LoadLive(d); } break;
            case "tour":    // every way a hole is seen, one picture each into --shotdir=
            {
                int sc = (_tst - 2) / 6, st = (_tst - 2) % 6; if (_tst < 2 || sc > 8) break; var fwd = Mathf.DegToRad(RootYawDeg);
                void Stand(Vector3 l, float yaw = 0) => Player.Teleport(W(l), fwd + yaw);
                float eye = L(Player.Camera.GlobalPosition).Y;
                if (st == 0) switch (sc) { case 0: Stand(new Vector3(-1.6f, 0.7f, 0.65f)); break; case 1: Stand(new Vector3(-1.0f, 0.7f, 1.2f)); break; case 2: AnnexPeek.Close(); Stand(new Vector3(0, 0.7f, 0.8f)); break; case 3: Stand(new Vector3(2.37f, 0.7f, 6.35f), Mathf.Pi); break; case 4: Stand(new Vector3(0, 0.7f, 2f)); Inv.SelectedItem!.Data.State = 2; break; case 5: Stand(new Vector3(-1.6f, 0.7f, 0.65f)); break; case 6: AnnexPeek.Close(); Stand(new Vector3(-1.6f, 0.7f, -0.75f), Mathf.Pi); break;
                    case 7: Stand(new Vector3(0.1f, 0.7f, 3.35f), Mathf.Pi); if (Inv.SelectedItem is { } d7) { Inv.SelectedItem = null; Inv.DropItem(d7); d7.GlobalPosition = W(new Vector3(-0.2f, 0.93f, 4.0f)); } break;
                    case 8: if (Facility.Items.FirstOrDefault(x => x.Data.TempName == Temp && !x.Data.Picked && x.Data.State == 2) is { } p8) Inv.PickItem(p8); Inv.SelectedItem = null; Inv.ToggleInventory(); break; }
                if (st is 1 or 2 or 3) switch (sc)
                {
                    case 0: Aim(W(new Vector3(-1.6f, eye - 0.05f, 0))); if (st == 1) P($"wall {HeldClick(Inv.SelectedItem!)} {Messages.Text}"); break;
                    case 1: case 6: Aim(_holes[0].A.GlobalPosition); break;
                    case 2: if (st == 1) { Aim(W(new Vector3(0.15f, eye - 0.05f, 0))); P($"door {HeldClick(Inv.SelectedItem!)} {Messages.Text}"); } else if (_holes.Count > 1) Aim(_holes[1].A.GlobalPosition); break;
                    case 3: Aim(W(new Vector3(2.37f, 1.42f, 7.15f))); break;
                    case 7: Aim(W(new Vector3(0, 0.9f, 4.05f))); break;
                    case 5: Aim(_holes[0].A.GlobalPosition); if (st == 2) P("peek " + A.PressAt(_holes[0].A.GlobalPosition) + $" {AnnexPeek.Looking}"); break;
                }
                if (st == 5) { P($"scene {sc}: views {_view!.Live}, {Engine.GetFramesPerSecond()} fps, {Describe()}"); if (Array.Find(CmdArgs.All, x => x.StartsWith("--shotdir=")) is { } sd && DisplayServer.GetName() != "headless") Root.GetViewport().GetTexture().GetImage().SavePng($"{sd[10..]}/tour{sc}.png"); }
                break;
            }
            case "seetest": if (_tst == 2) Player.Teleport(W(new Vector3(2.37f, 0.7f, 6.45f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); if (_tst > 3) { Aim(W(new Vector3(2.37f, 1.42f, 7.15f))); P($"views live {_view!.Live}"); } break;
            case "lock":
                if (_tst == 2) { _td = Entrance!; _td.Data.KeyCard = 4; var b = _td.Buttons.FirstOrDefault(x => x != null); P($"drill {Drill(Player, _td, b)} open {_td.Open} card {_td.Data.KeyCard}"); _td.Locked = true; }
                if (_tst == 4) P($"locked again? {_td!.Locked} {Describe()}"); break;
            case "wall":
                if (_tst == 2) { Player.Teleport(W(new Vector3(-1.6f, 0.7f, 0.9f)), Mathf.DegToRad(RootYawDeg)); }
                if (_tst == 3) { Aim(W(new Vector3(-1.6f, 1.4f, 0))); P($"stuck {HeldClick(Inv.SelectedItem!)} {Messages.Text}"); }
                if (_tst == 4 && _holes.Count > 0) { P(Describe() + $" depth {_holes[0].A.GlobalPosition.DistanceTo(_holes[0].B.GlobalPosition):0.00}"); P("look " + A.PressAt(_holes[0].A.GlobalPosition) + $" peeking {AnnexPeek.Looking}"); P($"through {Through(_holes[0].A.GlobalPosition)}"); } break;
            case "npc": if (_tst == 1) _tn = Human(NpcHuman.Kind.Clerk, new Vector3(0, 0, 0.9f), 0, "Test Person"); if (_tst == 2) { _tn!.State = 99; Aim(_tn.GlobalPosition + Vector3.Up * 0.3f); P($"{HeldClick(Inv.SelectedItem!)} {Messages.Text} cam {L(Player.Camera.GlobalPosition):0.00} dir {-Player.Camera.GlobalBasis.Z:0.00} npc {L(_tn.GlobalPosition):0.00} dead {_tn.IsDead} {Describe()}"); } break;
            case "self": if (_tst == 2) { UseItem(Inv.SelectedItem!); P($"dialog {A.Ui.DialogOpen}"); } break;
        }
    }

    const string DocText = @"Item #: SCP-133

Object Class: Safe

Special Containment Procedures: Units of SCP-133 are kept in the crates they came in. A unit may be signed out for testing with the written permission of two members of staff with Level 4 clearance. Gloves do not help.

Description: SCP-133 is a collection of 613 flat black circles of a waxy material, 5 cm across, on squares of backing paper. When one is taken off its paper and pressed to a solid surface, it becomes a hole in it.

The hole is as wide as the dot. It goes up to 61 cm into structural steel, and further into softer things. Smooth or very dense surfaces give a shallower one. Under the microscope the sides show tool marks, as if somebody had drilled it.

It can't be taken off again. Each unit works once.

The crates are not affected. They are ordinary pine.

SCP-133 came to notice during the arrest of a burglar, who had been getting into bank vaults with it. In custody he pressed one to his own chest, for reasons that were not established.

The label on the crate reads: INSTANT HOLES(TM), A PRODUCT OF THE FACTORY. 800 UNITS.";

    const string Memo = @"MEMO

The label says 800. We have 613.

The burglar admitted to four. Testing has used up thirty-one, and those are all accounted for in the 613.

That leaves about 183 of these out there on somebody's shelf, and a great many people who have never understood how their safe was opened.

Please stop calling this 'the hole problem'.";

    const string Tests = @"TEST RECORD SCP-133                       (5 per sheet)

Plywood, 2 cm ........... through
Brick, 22 cm ............ through
Concrete, 40 cm ......... through
Structural steel, 61 cm . through, just
Steel, 80 cm ............ 61 cm
Polished granite ........ 4 cm
Heavy containment door .. dent
Lead-lined door ......... dent
Card reader ............. through. Door opened. Door can't be locked any more. Maintenance not amused.
Crate it came in ........ nothing. Dot falls off.

You can see through them. You can hear through them. The guard on the other side can also see and hear through them.";
}
