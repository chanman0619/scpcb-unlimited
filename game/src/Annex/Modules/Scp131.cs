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
/// SCP-131 "The 'Eye Pods'" (unknown author). User-approved card 2026-12-22. LCZ, no card: the room is a home base with ramps and a wheel,
/// a corridor window and the hourly check-in sheet. The two pods roll round the site from the start. Pet one and it follows, and its
/// partner usually joins; they babble and circle your feet when something dangerous is close, and while either has SCP-173 in its
/// (never blinking) eye it can't move. No brakes: they run into walls and doors, climb walls, go through vents. Left alone a few minutes
/// they wander off. Monsters pay them no attention and nothing can kill them.
/// </summary>
public sealed class Scp131 : AnnexModule
{
    public override string Number => "131";
    public override string Title => "The \"Eye Pods\"";
    public override string ObjectClass => "Safe";
    public override float Width => 7.4f;
    public override float Depth => 9f;
    public override int EntranceKey => 0;   // free to come and go: no card (approved card)

    const float H = 2.8f, Bored = 180f, SightR = 16f;
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    sealed class Pod
    {
        public string Name = ""; public Node3D N = null!, Wheel = null!, Eye = null!, Body = null!; public PlayerController? Friend; public float Left;
        public Vector3 V, Goal; public float Yaw, GoalT, BumpT, ClimbT = -1, TalkT = 3, StuckT, RestT, Spin; public Vector3 WallN; public AnnexWorld.Walker Walk = new(); public Node3D? Watch; public AudioStreamPlayer3D? Roll;
        public Vector3 P => N.GlobalPosition;
    }
    readonly List<Pod> _pods = new();
    Node3D _spin = null!; float _t, _scanT; int _said;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.4f, 0, 2.9f), new Vector3(-0.4f, 0.12f, 4.7f));
    public override float? PhotoFov => 26;

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.96f, 0.9f), 0.85f, 6); Kit.Light(new Vector3(0, H - 0.15f, 6.6f), new Color(1f, 0.96f, 0.9f), 0.85f, 6);
        Model("ramp131", new Vector3(-1.9f, 0, 7.55f), 0, true); Model("ramp131", new Vector3(-1.9f, 0, 4.74f), 180, true); Model("ramp131", new Vector3(0.3f, 0, 7.6f), 90, true);
        var tr = Model("track131", new Vector3(hw - 0.75f, 0, 6.9f), 90, true); _spin = tr.FindChild("Spin", true, false) as Node3D ?? tr;
        // two mats side by side, a letter each: they sleep (do they?) on the wrong ones
        foreach (var (x, c, l) in new[] { (1.0f, new Color(0.55f, 0.28f, 0.14f), "A"), (1.75f, new Color(0.62f, 0.5f, 0.17f), "B") })
        {
            AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.6f, 0.05f, 0.6f), 0.022f), AnnexMesh.Solid(c, 1), Root, new Vector3(x, 0.03f, Depth - 0.55f));
            WallMount(Kit.Plate(l, new Vector3(x, 0.62f, Depth - 0.004f), 180, 0.2f, AnnexPlates.Style.White), "131 mat " + l);
        }
        Kit.Box(new Vector3(-hw + 0.45f, 0.77f, 2.6f), new Vector3(0.62f, 0.04f, 1.3f), AnnexKit.Mat("wood.jpg"), 1f, true); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Kit.Box(new Vector3(-hw + 0.45f + a * 0.26f, 0.375f, 2.6f + b * 0.6f), new Vector3(0.05f, 0.75f, 0.05f), AnnexModels12.Dark, 1f, false);
        Doc("SCP-131 Check-in Sheet", Sheet, new Vector3(-hw + 0.45f, 0.795f, 2.3f)); Doc("Document SCP-131", DocText, new Vector3(-hw + 0.45f, 0.795f, 2.85f));
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.2f, 0, 2.6f), 90, 1f, true);
        WallMount(Kit.Plate("PLEASE DON'T PET THEM.\nTHEY WILL FOLLOW YOU.", new Vector3(-hw + 0.004f, 1.62f, 2.6f), 90, 0.75f, AnnexPlates.Style.Caution), "131 sign");
        WallMount(Kit.Plate("HAVE YOU SEEN BOTH THIS HOUR?\nSIGN THE SHEET", new Vector3(hw - 0.004f, 1.62f, 2.4f), -90, 0.75f, AnnexPlates.Style.White), "131 sheet sign");

        Model("balls131", new Vector3(-hw + 0.35f, 0, 4.1f), 0, false); Kit.Volume(new Vector3(-hw + 0.35f, 0.2f, 4.1f), new Vector3(0.4f, 0.4f, 0.4f)); Model("tunnel131", new Vector3(2.5f, 0, 4.3f), 12, true);
        WallMount(Model("clipboard131", new Vector3(hw - 0.004f, 1.2f, 2.4f), 90), "131 sheet");
        for (int i = 0; i < 2; i++)
        {
            var p = new Pod { Name = i == 0 ? "SCP-131-A" : "SCP-131-B" };
            p.N = Model(i == 0 ? "pod131a" : "pod131b", new Vector3(-0.62f + i * 0.44f, 0, 4.7f), 0);
            if (!Annex.PhotoMode)
            {
                p.N.Reparent(A, true); AnnexRoomSync.Spawned.Add(p.N);
                var c = Click(p.N, 2.3f, () => Pet(p)); c.Roams = true; c.Half = new Vector3(0.17f, 0.34f, 0.17f);
                p.Roll = Sound131(p.N);
            }
            p.Wheel = (Node3D)p.N.FindChild("Wheel", true, false)!; p.Eye = (Node3D)p.N.FindChild("Eye", true, false)!; p.Body = (Node3D)p.N.FindChild("Body", true, false)!;
            p.Yaw = p.N.GlobalRotation.Y; p.RestT = 4 + i * 2; p.Goal = p.P; p.Walk.Door = d => d.Open; _pods.Add(p); NavMarks.Add(p.N, "131");   // (they get about: on the S-NAV Ultimate; user 2026-12-27)
        }
        var prev = Npc173.WatchedByOthers;
        Npc173.WatchedByOthers = s => prev?.Invoke(s) == true || _pods.Any(p => p.Watch == s);
    }

    AudioStreamPlayer3D? Sound131(Node3D n)
    {
        var s = Sfx.Play3D(n, AnnexMesh.AssetPath("roll131.wav"), 9, 0.0f);
        if (s != null) s.Finished += () => { if (GodotObject.IsInstanceValid(s) && s.IsInsideTree()) s.Play(); };
        return s;
    }

    void Pet(Pod p)
    {
        var who = Player; bool was = p.Friend == who;
        p.Friend = who; p.Left = Bored; p.V *= 0.2f; p.Spin = 1; Babble(p, true);
        var o = _pods.First(x => x != p); bool joins = o.Friend != who && Rng.Next(5) != 0;
        if (joins) { o.Friend = who; o.Left = Bored * 0.9f; }
        Say(was ? "It leans into your hand and says something at length." : _said++ == 0 ? "It's warm, like something left in the sun. It looks at you, and it goes on looking at you. You have a friend now." : joins ? "It babbles at you. Somewhere close by, the other one answers." : "It babbles at you, delighted.", 4);
        if (Log) GD.Print($"[131] {p.Name} petted by {who.Slot}, partner joins {joins}");
    }

    void Babble(Pod p, bool loud = false)
    {
        Sfx.Play3D(p.N, AnnexMesh.AssetPath($"babble131_{Rng.Next(6)}.wav"), loud ? 12 : 9, loud ? 0.9f : 0.6f);
        p.TalkT = 6 + Rnd(0, 16);
    }

    /// <summary>Somewhere to go next: a room not too far off, or in the wing a door along the corridor; now and then home.</summary>
    Vector3 Somewhere(Pod p)
    {
        bool shut = Entrance is { Open: false }, home = InsideLocal(L(p.P));
        if (home && shut) return W(new Vector3(Rnd(-0.6f, 2.6f), 0, Rnd(1.2f, 6.2f)));       // shut in: about its own room
        if (Rng.Next(6) == 0 && !shut) return W(new Vector3(Rnd(-1, 1), 0, Rnd(2, 4)));
        if (!A.InGrid) { var m = A.Modules[Rng.Next(A.Modules.Count)]; return m.W(new Vector3(Rnd(-1, 1), 0, -1.4f)); }
        var near = Facility.Layout.Rooms.Where(r => { var c = new Vector3(r.X, r.Y, -r.Z) * K; return Mathf.Abs(c.Y - p.P.Y) < 1.5f && c.DistanceTo(p.P) < 45; }).ToList();
        if (near.Count == 0) return W(new Vector3(0, 0, 3));
        var g = near[Rng.Next(near.Count)]; return new Vector3(g.X, g.Y, -g.Z) * K;
    }

    bool Seen(Vector3 at) => Players.All.Any(q => Players.Usable(q, false) && q.GlobalPosition.DistanceTo(at) < 25 && AnnexWorld.Clear(A, at, q.GlobalPosition + Vector3.Down * 0.6f));

    /// <summary>Where it can see SCP-173 from: it stares, and never blinks.</summary>
    void Look173(Pod p)
    {
        p.Watch = null;
        foreach (var m in AnnexVoid.Monsters(A))
            if (m is Npc173 s && s.ModelVisible && !AnnexVoid.Holds(s) && s.GlobalPosition.DistanceTo(p.P) < SightR)
            {
                var q = Ray.Q(p.P + Vector3.Up * 0.2f, s.GlobalPosition, 1 | DoorNode.DoorLayer);
                if (Root.GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0) { p.Watch = s; return; }
            }
    }

    Node3D? Danger(PlayerController who)
    {
        Node3D? best = null; float bd = 13;
        void Try(Node3D n) { if (!GodotObject.IsInstanceValid(n) || !n.IsVisibleInTree()) return; float d = n.GlobalPosition.DistanceTo(who.GlobalPosition); if (d < bd && Mathf.Abs(n.GlobalPosition.Y - who.GlobalPosition.Y) < 3 && AnnexWorld.Clear(A, who.GlobalPosition + Vector3.Down * 0.6f, n.GlobalPosition + Vector3.Down * 0.6f)) { bd = d; best = n; } }
        foreach (var m in AnnexVoid.Monsters(A)) if (!AnnexVoid.Holds(m)) Try(m);
        foreach (var t in NpcHuman.AnnexThreats) if (t.Hostile && t.Active?.Invoke() != false) Try(t.Node);
        return best;
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt;
        if (Annex.PhotoMode) return;
        bool scan = (_scanT -= dt) <= 0; if (scan) _scanT = 0.12f;
        foreach (var p in _pods)
        {
            if (!GodotObject.IsInstanceValid(p.N)) continue;
            if (scan) Look173(p);
            Step(p, dt, ft, scan);
        }
        var w = L(_pods[0].P); var w2 = L(_pods[1].P); bool on = (w - new Vector3(Width / 2 - 0.75f, 0, 6.9f)).Length() < 1.1f || (w2 - new Vector3(Width / 2 - 0.75f, 0, 6.9f)).Length() < 1.1f;
        if (on) _spin.RotateObjectLocal(Vector3.Right, dt * 5);
    }

    readonly Dictionary<Pod, Node3D?> _scare = new();
    void Step(Pod p, float dt, float ft, bool scan)
    {
        p.BumpT -= dt; p.TalkT -= dt; p.RestT -= dt; p.Spin = Mathf.Max(0, p.Spin - dt * 0.8f);
        if (p.Friend is { } f0 && ((p.Left -= dt) <= 0 || !Players.Usable(f0, false) || f0.KillTimer < 0)) { p.Friend = null; p.Goal = Somewhere(p); p.GoalT = 30; if (Log) GD.Print($"[131] {p.Name} wanders off"); }
        // up a wall and down again
        if (p.ClimbT >= 0)
        {
            p.ClimbT += dt; float h = Mathf.Sin(Mathf.Clamp(p.ClimbT / 2.4f, 0, 1) * Mathf.Pi) * 1.5f; float fl = AnnexWorld.Floor(A, p.P with { Y = p.Goal.Y + 0.2f });
            p.N.GlobalPosition = p.P with { Y = p.V.Y + h }; Pose(p, dt, 3, 1);
            if (p.ClimbT > 2.4f) { p.ClimbT = -1; p.N.GlobalPosition = p.P with { Y = p.V.Y }; p.V = p.WallN * 1.5f; }
            return;
        }
        Vector3 goal; float want;
        if (p.Watch is { } mon && GodotObject.IsInstanceValid(mon))
        {
            // it stops where it is and stares; its friend walking off, it backs away after them without looking round
            var to = mon.GlobalPosition - p.P; p.Yaw = Mathf.LerpAngle(p.Yaw, Mathf.Atan2(-to.X, -to.Z), Mathf.Min(1, dt * 12));
            goal = p.Friend is { } fr && fr.GlobalPosition.DistanceTo(p.P) > 5 ? fr.GlobalPosition : p.P; want = goal == p.P ? 0 : 1.6f;
            Move(p, goal, want, dt, ft, true); return;
        }
        if (p.Friend is { } fw)
        {
            if (scan) _scare[p] = Danger(fw);
            var feet = fw.GlobalPosition with { Y = AnnexWorld.FeetY(new AnnexWorld.Prey(fw.GlobalPosition, null)) }; float ph = _t * 3.2f + (p == _pods[0] ? 0 : Mathf.Pi), d = feet.DistanceTo(p.P);
            if (_scare.TryGetValue(p, out var sc) && sc != null && GodotObject.IsInstanceValid(sc) && d < 6)
            {
                goal = feet + new Vector3(Mathf.Cos(ph), 0, Mathf.Sin(ph)) * 1.0f; want = 3.6f;
                if (p.TalkT > 1.2f) p.TalkT = Rnd(0.2f, 1.2f);
            }
            else { goal = feet + new Vector3(Mathf.Cos(ph * 0.15f), 0, Mathf.Sin(ph * 0.15f)) * 1.3f; want = d < 1.9f ? 0 : Mathf.Clamp(d * 1.6f, 1.5f, 9f); }
            // left a long way behind: round by the vents
            p.StuckT = d > 14 ? p.StuckT + dt : 0;
            if (p.StuckT > 12 && !Seen(p.P)) { var back = fw.GlobalPosition + fw.GlobalBasis.Z * 3.2f; back.Y = feet.Y; if (AnnexWorld.Clear(A, feet, back)) { p.N.GlobalPosition = back with { Y = AnnexWorld.Floor(A, back) }; p.StuckT = 0; Sound("SFX\\Door\\Airlock.ogg", L(back), 6, 0.25f); if (Log) GD.Print($"[131] {p.Name} out of a vent"); } }
        }
        else
        {
            p.GoalT -= dt; float gd = new Vector2(p.Goal.X - p.P.X, p.Goal.Z - p.P.Z).Length();
            if (gd < 1 || p.GoalT <= 0)
            {
                if (gd < 1 && p.RestT < -1) p.RestT = Rnd(2, 9);
                if (p.RestT <= 0) { var o = _pods.First(x => x != p); p.Goal = Rng.Next(3) != 0 && o.Friend == null && o.P.DistanceTo(p.P) > 3 ? o.Goal : Somewhere(p); p.GoalT = Rnd(12, 30); }
            }
            goal = p.Goal; want = p.RestT > 0 ? 0 : 5.5f;
        }
        Move(p, goal, want, dt, ft, false);
        if (p.TalkT <= 0) Babble(p);
    }

    void Move(Pod p, Vector3 goal, float want, float dt, float ft, bool staring)
    {
        var flat = new Vector3(p.V.X, 0, p.V.Z); Vector3 aim = Vector3.Zero;
        if (want > 0)
        {
            // the walker plans; the pod only steers after it, with no brakes to speak of
            var nx = p.Walk.Advance(A, p.P, goal = AnnexWorld.Via(this, p.P, goal), 0.05f, ft); var next = p.Walk.Path.Count > 0 ? p.Walk.Path[0] : nx; aim = (next - p.P) with { Y = 0 }; if (aim.LengthSquared() > 0.0001f) aim = aim.Normalized() * want;
        }
        flat = flat.MoveToward(aim, dt * (want > flat.Length() ? 9f : 4.5f)); float sp = flat.Length();
        if (sp > 0.02f)
        {
            var from = p.P; float dist = sp * dt; var at = AnnexWorld.Step(A, from, from + flat * 2, dist, 0.18f, 0.13f);
            float moved = new Vector2(at.X - from.X, at.Z - from.Z).Length();
            if (Mathf.Abs(at.Y - from.Y) > 0.6f) { at = from; moved = 0; }          // an edge: it turns round
            p.N.GlobalPosition = at;
            if (moved < dist * 0.35f && sp > 1.2f)
            {
                if (p.BumpT <= 0)
                {
                    p.BumpT = 0.8f; Sfx.Play3D(p.N, AnnexMesh.AssetPath("bump131.wav"), 14, Mathf.Clamp(sp / 5, 0.25f, 1)); if (sp > 3.5f) NpcHuman.Noise(p.P, 7);
                    if (Log) GD.Print($"[131] {p.Name} ran into something at {sp:0.0} m/s");
                    var dir = flat.Normalized(); var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from + Vector3.Up * 0.25f, from + Vector3.Up * 0.25f + dir * 0.6f, 1));
                    if (hit.Count > 0 && Rng.Next(3) == 0 && Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from + Vector3.Up * 0.2f, from + Vector3.Up * 2.1f, 1)).Count == 0)
                    { p.WallN = ((Vector3)hit["normal"]) with { Y = 0 }; p.ClimbT = 0; p.V = new Vector3(0, from.Y, 0); return; }
                    p.GoalT = Mathf.Min(p.GoalT, 1.5f);
                }
                flat = -flat * 0.35f;
            }
            if (!staring) p.Yaw = Mathf.LerpAngle(p.Yaw, Mathf.Atan2(-flat.X, -flat.Z), Mathf.Min(1, dt * 8));
        }
        else if (!staring && Players.Nearest(p.P) is { } who && who.GlobalPosition.DistanceTo(p.P) < 5) { var to = who.GlobalPosition - p.P; p.Yaw = Mathf.LerpAngle(p.Yaw, Mathf.Atan2(-to.X, -to.Z), Mathf.Min(1, dt * 5)); }
        p.V = flat; Pose(p, dt, sp, 0);
    }

    void Pose(Pod p, float dt, float sp, float climb)
    {
        p.N.GlobalRotation = new Vector3(0, p.Yaw + p.Spin * Mathf.Tau, 0);
        if (Players.NearestDistance(p.P) > 45) return;   // nobody near: only where it is and which way it faces
        p.Wheel.RotateObjectLocal(Vector3.Right, -sp * dt / 0.05f);
        p.Body.Rotation = new Vector3(climb > 0 ? 1.2f * Mathf.Sin(Mathf.Clamp(p.ClimbT / 2.4f, 0, 1) * Mathf.Pi) : -Mathf.Clamp(sp * 0.05f, 0, 0.35f), 0, Mathf.Sin(_t * (3 + sp) + p.Name.Length + (p == _pods[0] ? 0 : 2)) * (0.04f + sp * 0.008f));
        p.Eye.Rotation = p.Watch != null ? Vector3.Zero : new Vector3(Mathf.Sin(_t * 0.7f) * 0.12f + (sp < 0.3f ? 0.25f : 0), Mathf.Sin(_t * 0.9f + (p == _pods[0] ? 0 : 1.7f)) * 0.2f, 0);
        if (p.Roll != null && GodotObject.IsInstanceValid(p.Roll)) { p.Roll.VolumeDb = sp < 0.2f ? -80 : Mathf.LinearToDb(Mathf.Clamp(sp / 9, 0.05f, 0.5f)); p.Roll.PitchScale = 0.7f + sp * 0.09f; }
    }

    public override void SaveLive(Dictionary<string, string> into)
    {
        for (int i = 0; i < 2; i++) { var p = _pods[i]; into["Annex131." + i] = FormattableString.Invariant($"{p.P.X:0.00};{(p.ClimbT >= 0 ? p.V.Y : p.P.Y):0.00};{p.P.Z:0.00};{(p.Friend != null ? p.Left : 0):0}"); }
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        for (int i = 0; i < 2; i++)
            if (from.TryGetValue("Annex131." + i, out var s) && s.Split(';') is { Length: 4 } f)
            {
                float N(int k) => float.Parse(f[k], System.Globalization.CultureInfo.InvariantCulture); var p = _pods[i];
                p.N.GlobalPosition = p.Goal = new Vector3(N(0), N(1), N(2)); p.V = Vector3.Zero; p.ClimbT = -1; p.Left = N(3); p.Friend = p.Left > 0 ? Player : null;
            }
    }
    /// <summary>Test: both back where they start, staying put for a minute.</summary>
    public void Park() { foreach (var p in _pods) { p.N.GlobalPosition = W(new Vector3(-0.62f + (p == _pods[0] ? 0 : 0.44f), 0, 4.7f)); p.V = Vector3.Zero; p.ClimbT = -1; p.RestT = 60; p.Goal = p.P; p.GoalT = 60; } }

    public override string Describe() => string.Join(" | ", _pods.Select(p => $"{p.Name[^1]} {L(p.P):0.0} v {p.V.Length():0.0} friend {p.Friend != null} watch {p.Watch != null}"));

    int _tst; Vector3 _m0;
    public override int StepTest => 16;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 131 {arg}: {s}");
        _tst++;
        var mon = AnnexVoid.Monsters(A).OfType<Npc173>().FirstOrDefault();
        switch (arg)
        {
            case "pet": if (_tst == 1) { foreach (var p in _pods) { p.RestT = 60; p.Goal = p.P; } Player.Teleport(W(new Vector3(-0.4f, 0.7f, 3.7f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 2) P(A.PressAt(_pods[0].P + Vector3.Up * 0.15f)); if (_tst == 4) { Entrance!.Open = true; Player.Teleport(W(new Vector3(0, 0.7f, -1.6f)), 0); } if (_tst is 5 or 8 or 15) P(Describe() + $" to player {_pods[0].P.DistanceTo(Player.GlobalPosition):0.0}"); break;
            case "173": case "173ctl":
                if (mon == null) { if (_tst == 1) P("no 173 in this run"); break; }
                if (_tst == 1) { Player.Teleport(W(new Vector3(-1.4f, 0.7f, 1.2f)), Mathf.DegToRad(RootYawDeg)); foreach (var p in _pods) { p.RestT = 60; p.Goal = p.P; } mon.PlaceAt(ToBlitz(W(new Vector3(0.5f, 0.9f, 6.2f)))); mon.Idle = 0; mon.IdleTimer = 0; PlayerController.GodMode = true; }
                if (arg == "173ctl") foreach (var p in _pods) p.N.GlobalPosition = W(new Vector3(-1.4f, -20, 3)); if (_tst is 2 or 6) P($"173 at {L(mon.GlobalPosition):0.0} idle {mon.Idle} {mon.TestStood}");
                if (_tst == 3) _m0 = mon.GlobalPosition; if (_tst == 12) P($"173 moved {mon.GlobalPosition.DistanceTo(_m0):0.00} m with the player's back turned; watched {_pods.Any(p => p.Watch == mon)}"); break;
            case "roam": if (_tst == 1) Entrance!.Open = true; P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-131-A and SCP-131-B

Object Class: Safe

Special Containment Procedures: SCP-131-A and SCP-131-B may roam the site as they like, except for restricted areas. Personnel are to check on them every hour. If either can't be found, a level one lockdown is called until it is.

Contact is to be kept to a minimum. They attach themselves to people very quickly, and it can take a long time for them to lose interest.

Description: The 'Eye Pods' are a pair of teardrop-shaped creatures about 30 cm high, each with one blue eye in the middle of its body. SCP-131-A is burnt orange, SCP-131-B is mustard yellow. They have a wheel-like part underneath, and can cover 60 metres in a few seconds. They have no way to brake.

They can also climb sheer surfaces, and have more than once been lost in the ventilation.

They are about as clever as a cat. They babble to each other, and to anybody who will listen, in what may or may not be a language. They have never been seen to blink. A recording of over eighteen hours did not catch one blink.

Shown kindness, they will follow a person around with great loyalty, and try to warn them away from danger.

Addendum 131-1: While following a member of the cleaning crew they went with him into SCP-173's container. Rather than babble at him, they stopped in front of SCP-173 and stared at it. When he was done they rolled out backwards, without once looking away. It has been suggested that they might be used as wardens.";

    const string Sheet = @"SCP-131 HOURLY CHECK-IN

0800   A yes   B yes   Behind the vending machine.
0900   A yes   B yes   Racing. A won. A hit the wall.
1000   A yes   B yes   Followed Dr. Loft into a meeting.
1100   A yes   B yes   Still in the meeting. So is the meeting.
1200   A yes   B  -    B in ventilation. Level one lockdown, 14 min. B came out of a different vent and looked surprised.
1300   A yes   B yes   Somebody has been petting them. I'm not angry, I just want to know who.
1400   A yes   B yes   It was me.
1500   A  -    B  -   ";
}
