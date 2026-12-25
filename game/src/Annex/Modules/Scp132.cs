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
/// SCP-132 "Broken Desert" (Robert Sandler). User-approved card 2026-12-22 ("Approve, sandstorm only"). LCZ Level 2: lit shelves of
/// numbered glass pyramids, each a window on a piece of desert, sixteen of them joined into one view, a sorting table and the test log; a
/// few more stand on desks in the office zone. They are small, can be carried and thrown. Every one does the same when it's smashed: a
/// short blinding sandstorm that takes the people in the room off their feet and slams the doors.
/// </summary>
public sealed class Scp132 : AnnexModule
{
    public override string Number => "132";
    public override string Title => "Broken Desert";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 9f;
    public override int EntranceKey => 2;   // "no special clearance": Safe class default, Level 2

    const float H = 2.8f, Reach = 9f, StormT = 7f;
    static readonly string[] Temps = { "desert132a", "desert132b", "desert132c", "desert132d" };
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public static bool Is(string? t) => t != null && t.StartsWith("desert132");

    sealed class Storm { public Vector3 At; public float T; public CpuParticles3D Sand = null!; public AudioStreamPlayer3D? Wind; public Node3D Node = null!; public readonly HashSet<GodotObject> Down = new(); }
    readonly List<Storm> _storms = new();
    readonly List<AnnexThrow> _fly = new();
    readonly AnnexWindup _wind = new();
    static readonly Vector3 TableAt = new(0, 0, 4.9f);
    static readonly Vector3[] Views = { new(1.9f, 1.18f, 8.84f) };

    public override (Vector3 eye, Vector3 at) Photo => (TableAt + new Vector3(0.18f, -0.42f, -0.62f), TableAt + new Vector3(0, 0.96f, 0));
    public override float? PhotoFov => 34;

    public static void RegisterItems() { foreach (var t in Temps) ItemTemplates.Register("SCP-132", t, "annexgen:" + t, "annexgen:icon:" + t, "", 1f / Units.BlitzToMeters).Snd(1); }

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(1f, 0.96f, 0.9f), 0.8f, 6);
        Kit.Light(new Vector3(0, H - 0.15f, 6.4f), new Color(1f, 0.92f, 0.8f), 0.9f, 7);
        // the shelves down both sides, each place with its number
        int n = 1; var rng = new Random(132);
        foreach (int s in new[] { -1, 1 })
            for (int k = 0; k < 3; k++)
            {
                var at = new Vector3(s * (hw - 0.2f), 0, 3.3f + k * 1.85f);
                Model("rack132", at, s > 0 ? 90 : -90, true);
                for (int y = 0; y < 4; y++) for (int i = 0; i < 5; i++)
                {
                    var p = new Vector3(at.X - s * 0.04f, 0.501f + y * 0.4f, at.Z + (i - 2) * 0.27f); int no = n++;
                    WallNumber(p + new Vector3(-s * 0.112f, -0.0135f, 0), s > 0 ? -90 : 90, no);
                    if (no == 71 || rng.Next(6) == 0) continue;                      // out on somebody's desk, or broken (132-71)
                    string t = Temps[no % 23 == 0 ? 3 : (no * 7 + y) % 3];
                    if (y == 1 && (i == 1 || i == 3) || y == 2 && i == 2) Turn(Item("SCP-132", t, p + new Vector3(0, 0.004f, 0)), rng.Next(360));
                    else Model(t, p, rng.Next(360));
                }
            }
        // the sorting table: the sixteen that belong together, one upside down in a cradle, one with its corner filed
        Kit.Box(TableAt + new Vector3(0, 0.76f, 0), new Vector3(1.8f, 0.05f, 0.9f), AnnexKit.Mat("wood.jpg"), 1f, true);
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Kit.Box(TableAt + new Vector3(a * 0.82f, 0.367f, b * 0.37f), new Vector3(0.06f, 0.734f, 0.06f), AnnexModels12.Dark, 1f, false);
        Kit.Collider(TableAt + new Vector3(0, 0.37f, 0), new Vector3(1.7f, 0.74f, 0.8f));
        Model("panorama132", TableAt + new Vector3(0, 0.786f, 0.06f), 0);
        Model("cradle132", TableAt + new Vector3(-0.7f, 0.786f, 0.12f), 0);
        var inv = Model("desert132a", TableAt + new Vector3(-0.7f, 0.786f + 0.124f, 0.12f), 20); inv.RotationDegrees = new Vector3(180, 20, 0);
        Item("SCP-132", "desert132b", TableAt + new Vector3(0.62f, 0.79f, 0.1f)); Item("SCP-132", "desert132c", TableAt + new Vector3(0.76f, 0.79f, -0.12f)); Item("SCP-132", "desert132d", TableAt + new Vector3(0.5f, 0.79f, -0.24f));
        Doc("SCP-132 Test Log", TestLog, TableAt + new Vector3(-0.55f, 0.79f, -0.25f));
        Kit.Light(TableAt + new Vector3(0, 2.0f, 0), new Color(1f, 0.93f, 0.8f), 0.45f, 2.4f, false, false);
        // the back wall: what the joined ones show, drawn out as one strip, and the light-cycle notes
        foreach (var v in Views) { Kit.Box(v + new Vector3(0, 0.4f, 0.1f), new Vector3(2.2f, 0.9f, 0.03f), AnnexMesh.Solid(new Color(0.42f, 0.33f, 0.24f), 1), 1f, false); }
        Horizon(new Vector3(1.9f, 1.58f, 8.915f), 2.0f, 0.7f);
        WallMount(Kit.Plate("SECTION 1 - 16 INSTANCES, CONTIGUOUS\nLOCATION: UNKNOWN", new Vector3(1.9f, 0.98f, Depth - 0.004f), 180, 0.9f, AnnexPlates.Style.White), "132 section");
        Model("desk", new Vector3(-1.7f, 0, Depth - 0.5f), 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.6f, 0, Depth - 1.35f), 170, 1f, true);
        Doc("Document SCP-132", DocText, new Vector3(-1.95f, 0.79f, Depth - 0.6f)); Doc("Incident Log 132-01", Incident, new Vector3(-1.4f, 0.79f, Depth - 0.55f));
        Item("SCP-132", "desert132a", new Vector3(-1.0f, 0.79f, Depth - 0.4f));
        Model("shards132", new Vector3(2.6f, 0.002f, 1.7f), 40); Kit.Box(new Vector3(2.6f, 0.006f, 1.25f), new Vector3(0.9f, 0.004f, 0.05f), AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.15f), 0.95f), 1f, false);
        WallMount(Kit.Plate("HANDLE WITH BOTH HANDS\nDO NOT DROP", new Vector3(-hw + 0.004f, 1.6f, 1.4f), 90, 0.7f, AnnexPlates.Style.Caution), "132 drop sign");
        Model("loupe132", TableAt + new Vector3(0.8f, 0.786f, 0.34f), -22); Model("stool132", new Vector3(-hw + 0.45f, 0, 2.15f), -90, true); Model("packing132", new Vector3(0.05f, 0, Depth - 0.42f), 0, true);
        // a few on desks in the office zone, as the article allows (in the map only)
        if (A.InGrid) { Office("room2offices", 330, 154, 880, 0); Office("room2offices2", -384, -47, 118, 1); Office("room2offices3", 330, 154, 880, 2, true); }
    }

    void Office(string room, float dx, float dy, float dz, int look, bool skip = false)
    {
        const float RS = 8f / 2048f;
        if (skip || Facility.FindRoom(room) is not { } r || !Facility.RoomNodes.TryGetValue(r, out var n)) return;
        var b = n.GlobalPosition / K;
        Facility.SpawnItem("SCP-132", Temps[look], b.X + dx * RS, b.Y + dy * RS, -b.Z + dz * RS);
    }

    void WallNumber(Vector3 at, float yaw, int no)
    {
        var l = Kit.Sign($"{no:000}", at, yaw, 0.00045f, new Color(0.88f, 0.84f, 0.7f), 48); l.DoubleSided = false;
    }

    /// <summary>A painted strip of dunes under a pale sky, on a wall facing -z.</summary>
    void Horizon(Vector3 at, float w, float h)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void Quad(float x0, float x1, float b0, float b1, float t0, float t1, Color cb, Color ct)
        {
            void P(float x, float y, Color c) { st.SetNormal(Vector3.Forward); st.SetColor(c); st.AddVertex(new Vector3(x, y, 0)); }
            P(x0, b0, cb); P(x0, t0, ct); P(x1, b1, cb); P(x1, b1, cb); P(x0, t0, ct); P(x1, t1, ct);
        }
        float Dune(int k, float x) => k switch { 0 => 0.05f + 0.05f * Mathf.Sin(x * 2.2f + 1), 1 => -0.06f + 0.06f * Mathf.Sin(x * 1.7f + 2.6f), _ => -0.18f + 0.05f * Mathf.Sin(x * 3.1f) };
        var sands = new[] { new Color(0.92f, 0.76f, 0.53f), new Color(0.85f, 0.64f, 0.4f), new Color(0.72f, 0.52f, 0.31f) };
        const int N = 40;
        for (int i = 0; i < N; i++)
        {
            float x0 = -w / 2 + w * i / N, x1 = -w / 2 + w * (i + 1) / N;
            Quad(x0, x1, Dune(0, x0), Dune(0, x1), h / 2, h / 2, new Color(0.95f, 0.91f, 0.8f), new Color(0.55f, 0.7f, 0.88f));
            for (int k = 0; k < 3; k++) Quad(x0, x1, k == 2 ? -h / 2 : Dune(k + 1, x0), k == 2 ? -h / 2 : Dune(k + 1, x1), Dune(k, x0), Dune(k, x1), sands[k].Darkened(0.12f), sands[k]);
        }
        AnnexMesh.Inst(st.Commit(), new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.5f, 0.48f, 0.45f), CullMode = BaseMaterial3D.CullModeEnum.Disabled }, Root, at);
    }

    // ---------------------------------------------------------------- the throw

    public override bool UseItem(ItemNode item)
    {
        if (!Is(item.Data.TempName)) return false;
        Inv.SelectedItem = item;
        Say(item.Data.TempName switch
        {
            "desert132a" => "Dunes, a high sun, and a line of prints going away from you. You could look at it for hours. (Click to throw it.)",
            "desert132b" => "Stones and hard light. Something small with a tail walks through, out of one side of the glass, and is gone. (Click to throw it.)",
            "desert132c" => "It's evening in there. A cactus, and the first stars. (Click to throw it.)",
            _ => "Red ground, a brown sky. The sun is the wrong size. (Click to throw it.)",
        }, 5);
        return true;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (!Is(held.Data.TempName)) return false;
        _wind.Start(held, Player);
        return true;
    }

    void Release(ItemNode held)
    {
        var f = AnnexThrow.Throw(Inv, held, 9f, 0.035f); f.Bounce = 0.2f;
        f.Struck = v => { if (v > 2.2f) Smash(f); };
        f.Hit = (p, n) => { Smash(f); return true; };
        _fly.Add(f);
    }

    void Smash(AnnexThrow f)
    {
        if (f.Done) return;
        var at = f.P; f.Stop();
        if (GodotObject.IsInstanceValid(f.Item)) AnnexVoid.RemoveItem(A, f.Item);
        Break(at);
    }

    public void Break(Vector3 at)
    {
        Sound("SFX\\General\\GlassBreak.ogg", L(at), 14);
        var bits = new Node3D { Name = "Shards132" }; A.AddChild(bits); if (AnnexModels.Make("shards132") is { } m) bits.AddChild(m);
        bits.GlobalPosition = new Vector3(at.X, AnnexWorld.Floor(A, at) + 0.003f, at.Z); bits.RotationDegrees = new Vector3(0, Rand(0, 359), 0); AnnexRoomSync.Spawned.Add(bits);
        // the wind that was behind the glass
        var n = new Node3D { Name = "Storm132" }; A.AddChild(n); n.GlobalPosition = at with { Y = bits.GlobalPosition.Y + 1.1f }; AnnexRoomSync.Spawned.Add(n);
        var sand = AnnexFx.Steam(n, Vector3.Zero, new Vector3(3.6f, 0.9f, 3.6f), 220, 0.75f);
        sand.Color = new Color(0.72f, 0.56f, 0.36f); sand.Lifetime = 1.4f; sand.Preprocess = 0; sand.OrbitVelocityMin = 0; sand.TangentialAccelMin = 6; sand.TangentialAccelMax = 14; sand.InitialVelocityMin = 3; sand.InitialVelocityMax = 7; sand.Spread = 180;
        var s = new Storm { At = at, Sand = sand, Node = n };
        s.Wind = Sfx.Play3D(n, AnnexMesh.AssetPath("sand132.wav"), 30, 1f);
        _storms.Add(s);
        NpcHuman.Noise(at, 28);
        // the doors of the room
        foreach (var d in Facility.Doors)
            if (GodotObject.IsInstanceValid(d) && d.Open && d.Data.Kind is 0 or 2 && d.IsElevatorDoor == 0 && !d.Locked && d.GlobalPosition.DistanceTo(at) < Reach + 1 && Mathf.Abs(d.GlobalPosition.Y - at.Y) < 3)
            { d.SnapClosed(); Sfx.Play3D(d, "SFX\\Door\\DoorClose1.ogg", 16, 1f); if (Log) GD.Print($"[132] slammed door at {d.GlobalPosition:0.0}"); }
        if (Log) GD.Print($"[132] broken at {at:0.0}");
    }

    bool InStorm(Storm s, Vector3 feet) => feet.DistanceTo(s.At) < Reach && Mathf.Abs(feet.Y - s.At.Y) < 2.6f && Root.GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(s.Node.GlobalPosition + Vector3.Up * 0.5f, feet with { Y = s.Node.GlobalPosition.Y + 0.5f }, 1 | DoorNode.DoorLayer)).Count == 0;

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        if (_wind.Step(dt, out var it, out var by)) using (Players.FocusOn(by)) Release(it);
        for (int i = _fly.Count - 1; i >= 0; i--) { _fly[i].Step(dt); if (_fly[i].Done) _fly.RemoveAt(i); }
        for (int i = _storms.Count - 1; i >= 0; i--)
        {
            var s = _storms[i]; s.T += dt;
            if (s.T > StormT - 1.4f && s.Sand.Emitting) s.Sand.Emitting = false;
            if (s.T < 1.2f)
                foreach (var h in NpcHuman.All.ToList())
                    if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && !s.Down.Contains(h) && ScpAttack.NumberOf(h) == null && InStorm(s, h.GlobalPosition + Vector3.Down * 0.64f)) { s.Down.Add(h); h.KnockOut(); h.Fear = 90; if (Log) GD.Print($"[132] {h.DisplayName} off their feet"); }
            if (s.T < StormT) continue;
            AnnexRoomSync.Spawned.Remove(s.Node); s.Node.QueueFree(); _storms.RemoveAt(i);
        }
    }

    public override void PlayerTick(float ft)
    {
        foreach (var s in _storms)
        {
            if (Player.KillTimer < 0 || !InStorm(s, Player.GlobalPosition + Vector3.Down * 0.66f)) continue;
            float k = Mathf.Clamp(s.T * 5, 0, 1) * Mathf.Clamp((StormT - s.T) / 1.5f, 0, 1);
            bool eyes = Player.WearingGasMask > 0 || Player.WearingHazmat > 0;
            A.Ui.Tint(new Color(0.55f, 0.41f, 0.25f, k * (eyes ? 0.72f : 0.94f)));
            if (!eyes) Player.EyeIrritation = Mathf.Max(Player.EyeIrritation, 90 * k);
            Player.CameraShake = Mathf.Max(Player.CameraShake, 1.2f * k);
            AnnexEffects.SpeedThisTick(0.45f);
            if (!s.Down.Add(Player)) continue;
            // off your feet
            Player.Crouch = true; Player.HoldFeet = Mathf.Max(Player.HoldFeet, 160); Player.SetPitch(-1.0f); Player.CameraShake = 8;
            if (Player.CurrSpeed > 0 || Rng.Next(2) == 0) Sfx.Play2D(Root, "SFX\\General\\BodyFall.ogg", 0.7f);
            Say("The glass bursts and a whole desert's worth of wind comes out of it. It takes your legs from under you.", 6);
            if (Log) GD.Print($"[132] player {Player.Slot} off their feet");
        }
    }

    public override void SaveLive(Dictionary<string, string> into) { }
    public override string Describe() => $"storms {_storms.Count} flying {_fly.Count} items {Facility.Items.Count(i => GodotObject.IsInstanceValid(i) && Is(i.Data.TempName))}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 14;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 132 {arg}: {s}");
        _tst++;
        if (_tst == 1) Player.Teleport(W(new Vector3(0, 0.7f, 2.0f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "throw":
                if (_tst == 1) { _tn = Human(NpcHuman.Kind.Clerk, new Vector3(1.7f, 0, 3.4f), 0, "Dr. Test"); Entrance!.Open = true; var it = Item("SCP-132", Temps[1], new Vector3(0, 0.9f, 2)); Inv.PickItem(it); Inv.SelectedItem = it; Inv.OnUsed(); P($"in hand {Inv.SelectedItem == it}"); }
                if (_tst == 4) P($"click taken {HeldClick(Inv.SelectedItem!)} door open {Entrance!.Open}");
                if (_tst is 5 or 7 or 13) P($"{Describe()} door open {Entrance!.Open} npc down {_tn!.KnockedOut > 0} tint/hold {Player.HoldFeet} crouch {Player.Crouch}"); break;
            case "outside": if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, -1.6f)), 0); Entrance!.SnapClosed(); } if (_tst == 2) Break(W(new Vector3(0, 1, 4))); if (_tst == 4) P($"behind a shut door: hold {Player.HoldFeet} crouch {Player.Crouch}"); break;
            case "hold": if (_tst == 1) { var it = Item("SCP-132", Temps[0], new Vector3(0, 0.9f, 2)); Inv.PickItem(it); Inv.SelectedItem = it; } break;
            case "storm": if (_tst == 2) Break(W(new Vector3(0, 0.3f, 3.4f))); break;
        }
    }

    const string DocText = @"Item #: SCP-132

Object Class: Safe

Special Containment Procedures: Each instance of SCP-132 is to be catalogued and marked with its number. Instances not in use are stored on the shelves in this room. No special clearance is needed to read about them.

Instances may be requested as desk decoration at any installation that is not a Command installation.

[Struck through] Instances may be taken off site. [Handwritten: Not since 132-01. Ask the Sector Director, and expect to be told no.]

Description: SCP-132 is a set of glass tetrahedrons, 10.3 cm to a side. In each is a patch of desert. Scorpions and other animals wander in and out of view as if the desert went on beyond the glass.

Nothing done to the glass has any effect on what is inside, and nothing inside appears to know that it is being looked at.

Many instances fit together. Side by side in the right order they show one unbroken piece of country. The largest such section has sixteen. Between them the sections show every great desert there is. No location has ever been confirmed.

Addendum 132-03: A crate arrived at Dr. Richardson's home with thirty-seven instances that nobody had catalogued. Twelve joined up with sections we already had. Eighteen of them show the soil of Mars.";

    const string TestLog = @"TEST LOG SCP-132                                Dr. Peterson

Turned onto another side: no change.

Upside down, in a cradle: no change. The sand stays where it was. It's the glass that is upside down.

Shaken hard: a few grains moved, as if in a light wind.
Shaken hard again: no change. I guess it was just the wind. Better to be sure anyway.

One corner filed: scuffs like ordinary glass.

Blowtorch on one side: the side melted and I cut a hole. The desert was still there. I put my finger in and felt the inside of a glass pyramid. So it's a picture. But it is a picture of somewhere. It gets dark in there, and it gets light again.

Not yet tested: breaking one.";

    const string Incident = @"INCIDENT LOG 132-01

Dr. R. knocked SCP-132-71 off the corner of her desk. It broke.

Her office was hit by extreme wind for some seconds. Everybody in it was thrown to the floor. The door slammed and could be heard on the next level. It took two days to get the sand out of the ventilation.

The owners of the instances on either side of 71 report that at the time there was a sandstorm on in theirs.

All instances are to be kept away from the edges of desks.

Note from Dr. Peterson: so it IS a window. I would like to try it again. - Refused.";
}
