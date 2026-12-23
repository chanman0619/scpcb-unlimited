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
/// SCP-111 "Dragon-Snails" (Adam Henderson; image: stephlynch, Ian Hubert). User-approved card 2026-12-22. An LCZ Level 2
/// plexiglass enclosure, five metres each way: a warm piece of forest under misting pipes, six kinds of snail in it, a lettuce
/// crate, an extinguisher, Dr. Wondertainment's leaflet. The breach cracked the front. Rushed at, they give a warning puff of
/// flame that burns; crouched to, or fed, they're calm. One egg is about to hatch and takes the first person it sees for its
/// mother: a hatchling on the shoulder that whistles when a monster's near (monsters hear it too) and, once for each feeding,
/// breathes on whatever goes for them. Flame sets off SCP-081 and makes red ice (SCP-009) spread.
/// </summary>
public sealed class Scp111 : AnnexModule
{
    public override string Number => "111";
    public override string Title => "Dragon-Snails";
    public override string ObjectClass => "Safe";
    public override float Width => 8.4f;
    public override float Depth => 13f;
    public override int EntranceKey => 2;

    const float H = 5.4f, Z0 = 6.4f, Z1 = 11.4f, Half = 2.5f, Soil = 0.12f;
    const float GapX = 0.5f;                                   // the broken panel in the front: from -GapX .. GapX
    const string Food = "lettuce111";
    static readonly string[] Kinds = { "Slimybelly", "Oozedrake", "Goowyvern", "Blobworm", "Glowdrake", "Gunkwyvern" };
    static readonly Vector3 EggAt = new(1.5f, Soil + 0.03f, 7.6f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    sealed class Snail { public int Kind; public Node3D N = null!, Head = null!; public Vector3 P, To; public float Yaw, Wait, Calm, Warn = -1, Cool, Shy, Hot; public object? At; }
    readonly List<Snail> _snails = new();
    readonly List<(Node3D n, float t)> _leaves = new();
    Node3D _egg = null!; float _hatchT; bool _hatched;
    // the hatchling
    Node3D? _pet; Node3D? _petHead; int _petKind = -1, _petOwner = -1; bool _petFlame; float _petWhistle, _petFlameT;
    float _hootT = 70 * 6;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.45f, 0, Z0 - 1.1f), new Vector3(-0.35f, Soil + 0.1f, Z0 + 1.05f));
    public override float? PhotoFov => 11;

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, 3.0f, 2.6f), new Color(1f, 0.97f, 0.9f), 0.9f, 8);
        Kit.Light(new Vector3(0, H - 0.35f, (Z0 + Z1) / 2), new Color(1f, 0.93f, 0.75f), 1.6f, 9);
        foreach (int s in new[] { -1, 1 }) Kit.Light(new Vector3(s * 1.5f, 3.6f, (Z0 + Z1) / 2 + s * 0.8f), new Color(1f, 0.9f, 0.7f), 1.0f, 5);

        // ---- the enclosure: steel frame, clear panels, the middle front one broken through at the bottom
        var st = AnnexModels12.Steel; var gl = AnnexMesh.Glass; float cz = (Z0 + Z1) / 2, top = 5.0f;
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float z in new[] { Z0, Z1 }) Kit.Box(new Vector3(s * Half, top / 2, z), new Vector3(0.09f, top, 0.09f), st, 1f, true);
            Kit.Box(new Vector3(s * 0.85f, top / 2, Z0), new Vector3(0.06f, top, 0.07f), st, 1f, true);
            Pane(new Vector3(s * Half, top / 2, cz), new Vector3(0.03f, top - 0.1f, Z1 - Z0 - 0.105f));
            Pane(new Vector3(s * 1.667f, top / 2, Z0), new Vector3(1.56f, top - 0.1f, 0.03f));
            Kit.Box(new Vector3(s * Half, top - 0.03f, cz), new Vector3(0.07f, 0.06f, Z1 - Z0 - 0.09f), st, 1f, false);
            Kit.Box(new Vector3(s * Half, 0.06f, cz), new Vector3(0.1f, 0.12f, Z1 - Z0 - 0.09f), st, 1f, true);
            Kit.Box(new Vector3(s * 1.667f, 0.06f, Z0), new Vector3(1.57f, 0.12f, 0.1f), st, 1f, true);
        }
        Pane(new Vector3(0, top / 2, Z1), new Vector3(2 * Half - 0.12f, top - 0.1f, 0.03f));
        Pane(new Vector3(0, (top + 2.1f) / 2, Z0), new Vector3(1.64f, top - 2.2f, 0.03f));
        foreach (float z in new[] { Z0, Z1 }) Kit.Box(new Vector3(0, top - 0.03f, z), new Vector3(2 * Half - 0.09f, 0.07f, 0.084f), st, 1f, false);
        // what's left of the broken panel: teeth round the hole, pieces on the floor
        var rng = new Random(111);
        var shardM = (StandardMaterial3D)AnnexMesh.Glass.Duplicate(); shardM.CullMode = BaseMaterial3D.CullModeEnum.Disabled; shardM.AlbedoColor = shardM.AlbedoColor with { A = Mathf.Min(1, shardM.AlbedoColor.A * 1.8f) };
        // a pointed splinter: base on an edge, tip into the hole
        void Splinter(Vector3 a, Vector3 b, Vector3 tip)
        {
            var st2 = new SurfaceTool(); st2.Begin(Mesh.PrimitiveType.Triangles); var n = (b - a).Cross(tip - a).Normalized() * 0.006f;
            foreach (var q in new[] { a + n, b + n, tip, b - n, a - n, tip, a - n, a + n, tip, b + n, b - n, tip }) st2.AddVertex(q);
            st2.GenerateNormals(); Root.AddChild(new MeshInstance3D { Mesh = st2.Commit(), MaterialOverride = shardM });
        }
        float R0() => (float)rng.NextDouble();
        for (float x = -0.82f; x < 0.8f;) { float w = 0.1f + R0() * 0.2f, x1 = Mathf.Min(0.82f, x + w); Splinter(new Vector3(x, 2.12f, Z0), new Vector3(x1, 2.12f, Z0), new Vector3((x + x1) / 2 + R0() * 0.2f - 0.1f, 2.1f - 0.12f - R0() * 0.5f, Z0)); x = x1 + (R0() < 0.3f ? 0.05f : 0); }
        foreach (int s in new[] { -1, 1 })
            for (float y = 0.14f; y < 1.95f;) { float w = 0.14f + R0() * 0.3f, y1 = Mathf.Min(2.0f, y + w); Splinter(new Vector3(s * 0.82f, y, Z0), new Vector3(s * 0.82f, y1, Z0), new Vector3(s * (0.82f - 0.07f - R0() * 0.24f), (y + y1) / 2 + R0() * 0.2f - 0.1f, Z0)); y = y1; }
        for (int i = 0; i < 20; i++)
        {
            var c = new Vector3(R0() * 1.8f - 0.9f, 0.008f + i * 0.0006f, Z0 - 0.3f - R0() * 1.2f); float a = R0() * 6.28f, q = 0.05f + R0() * 0.12f;
            Splinter(c, c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * q, c + new Vector3(Mathf.Cos(a + 0.8f), 0, Mathf.Sin(a + 0.8f)) * q * 1.4f);
        }

        // ---- the forest
        var soil = AnnexMesh.Solid(new Color(0.15f, 0.11f, 0.07f), 1f); var moss = AnnexMesh.Solid(new Color(0.17f, 0.25f, 0.09f), 1f); var bark = AnnexMesh.Solid(new Color(0.27f, 0.2f, 0.13f), 1f);
        Kit.Box(new Vector3(0, Soil / 2, cz), new Vector3(2 * Half - 0.11f, Soil, Z1 - Z0 - 0.11f), soil, 1f, true);
        Kit.Box(new Vector3(0, 0.03f, Z0 - 0.12f), new Vector3(1.5f, 0.06f, 0.16f), soil, 1f, false);   // spilled over the sill
        for (int i = 0; i < 16; i++)
        {
            float x = (float)rng.NextDouble() * 4.2f - 2.1f, z = Z0 + 0.5f + (float)rng.NextDouble() * 4f, r = 0.2f + (float)rng.NextDouble() * 0.35f;
            AnnexMesh.Inst(AnnexMeshX.Puddle(r, 1110 + i, 26, 0.012f), moss, Root, new Vector3(x, Soil + 0.003f + i * 0.0006f, z));
        }
        Tree(new Vector3(-1.4f, Soil, 9.9f), 1.9f, 111, top - 0.1f, 0.62f, 0.13f, 4);
        Tree(new Vector3(1.55f, Soil, 10.4f), 1.5f, 1112, top - 0.1f, 0.5f, 0.09f, 3);
        Kit.Volume(new Vector3(-1.4f, 1, 9.9f), new Vector3(0.3f, 2, 0.3f)); Kit.Volume(new Vector3(1.55f, 1, 10.4f), new Vector3(0.24f, 2, 0.24f));
        AnnexMesh.Tube(Root, new[] { new Vector3(-1.9f, Soil + 0.1f, 7.7f), new Vector3(-1.2f, Soil + 0.13f, 8.1f), new Vector3(-0.3f, Soil + 0.11f, 8.2f) }, t => 0.12f - t * 0.03f, bark, 16, 12);
        Kit.Volume(new Vector3(-1.1f, Soil + 0.1f, 8.05f), new Vector3(1.5f, 0.24f, 0.3f), 14);
        foreach (var (x, z, r) in new[] { (0.6f, 9.6f, 0.26f), (2.0f, 8.9f, 0.2f), (-2.05f, 9.0f, 0.18f), (0.95f, 9.95f, 0.16f) }) AnnexMesh.Blob(Root, new Vector3(x, Soil + r * 0.4f, z), r, AnnexMesh.Solid(new Color(0.36f, 0.37f, 0.34f), 0.95f), new Vector3(1.2f, 0.75f, 1), (int)(x * 50 + 200), 0.18f);
        for (int i = 0; i < 26; i++)
        {
            float x = (float)rng.NextDouble() * 4.4f - 2.2f, z = Z0 + 0.4f + (float)rng.NextDouble() * 4.3f;
            if (Mathf.Abs(x) < 0.9f && z < Z0 + 1.7f) continue;
            LeafClump(new Vector3(x, Soil + 0.14f, z), 0.3f + (float)rng.NextDouble() * 0.3f, rng);
        }
        // the misting pipes under the top, their mist
        foreach (int s in new[] { -1, 1 })
        {
            AnnexMesh.Cyl(Root, new Vector3(s * 1.2f, top - 0.1f, cz), 0.022f, Z1 - Z0 - 0.1f, st, new Vector3(90, 0, 0), 14);
            foreach (float z in new[] { 7.4f, 8.9f, 10.4f }) Model("mister111", new Vector3(s * 1.2f, top - 0.12f, z), 0);
        }
        AnnexFx.Steam(Root, new Vector3(0, top - 0.7f, cz), new Vector3(2.1f, 0.25f, 2.1f), 26, 0.1f);
        Loop(AnnexMesh.AssetPath("rain107.wav"), new Vector3(0, 3, cz), 9, -30);
        // the nest
        for (int i = 0; i < 14; i++) { float a = i * Mathf.Tau / 14; AnnexMesh.Tube(Root, new[] { EggAt + new Vector3(Mathf.Cos(a) * 0.13f, 0.01f + i % 3 * 0.012f, Mathf.Sin(a) * 0.13f), EggAt + new Vector3(Mathf.Cos(a + 0.9f) * 0.12f, 0.035f + i % 2 * 0.012f, Mathf.Sin(a + 0.9f) * 0.12f) }, _ => 0.006f, bark, 4, 5); }
        _egg = Model("egg111", EggAt, 0);
        Item("Dragon-Snail Egg", "egg111", EggAt + new Vector3(0.05f, 0.04f, -0.24f));   // one that needs help: SCP-119's oven or SCP-124's soil (user-approved cards 2026-12-22)

        // ---- the near end
        Model("crate111", new Vector3(-2.6f, 0, 5.2f), 8, true);
        for (int i = 0; i < 3; i++) Item("Iceberg Lettuce", Food, new Vector3(-2.75f + i * 0.28f, 0.06f, 4.65f + i % 2 * 0.12f));
        Item("Fire Extinguisher", "extinguisher", new Vector3(3.3f, 0.05f, 5.4f));
        Model("desk", new Vector3(3.0f, 0, 1.2f), 180, true);
        Doc("Document SCP-111", DocText, new Vector3(2.75f, 0.79f, 1.25f));
        Doc("Document SCP-111-a", Leaflet, new Vector3(3.3f, 0.79f, 1.2f));
        WallMount(Kit.Readout(new Vector3(hw - 0.004f, 1.6f, 4.4f), -90, 0.6f, 0.4f, new Color(0.5f, 1f, 0.6f), 30), "climate readout").Text = "HABITAT 111\nTEMP     30°C\nHUMIDITY 50%\nPANEL 2  FAULT";
        WallMount(Kit.Plate("DO NOT STARTLE\nNO RUNNING", new Vector3(-hw + 0.004f, 1.6f, 4.4f), 90, 0.7f, AnnexPlates.Style.Caution), "startle sign");

        // the keeper's corner: a stool, the feeding rota, a hose reel; fallen leaves, ferns against the glass
        Model("shelf109", new Vector3(hw - 0.24f, 0, 3.0f), 90, true); Model("cabinet041", new Vector3(-hw + 0.4f, 0, 2.2f), 90, true);
        for (int i = 0; i < 4; i++) AnnexMesh.Torus(Root, new Vector3(-hw + 0.065f + i * 0.041f, 1.1f, 5.9f), 0.2f - i % 2 * 0.014f, 0.016f, AnnexMesh.Solid(new Color(0.16f, 0.32f, 0.2f), 0.85f), new Vector3(0, 0, 90));
        AnnexMesh.Cyl(Root, new Vector3(-hw + 0.1f, 1.1f, 5.9f), 0.06f, 0.2f, AnnexModels12.Dark, new Vector3(0, 0, 90));
        var dead = AnnexMesh.Solid(new Color(0.36f, 0.22f, 0.09f), 1f);
        for (int i = 0; i < 70; i++) AnnexMesh.Box(Root, new Vector3(R0() * 4.5f - 2.25f, Soil + 0.034f + i * 0.0002f, Z0 + 0.3f + R0() * 4.4f), new Vector3(0.05f, 0.003f, 0.03f), dead, new Vector3(R0() * 30 - 15, R0() * 360, R0() * 30 - 15));

        for (int k = 0; k < 6; k++)
        {
            var n = Model($"snail111_{k}", Vector3.Zero, 0);
            var s = new Snail { Kind = k, N = n, Head = (Node3D)(n.FindChild("Head", true, false) ?? n), P = Spot(k), Yaw = k * 60, Wait = k * 90 };
            if (k == 0) { s.P = new Vector3(-0.35f, Soil, Z0 + 1.0f); s.Yaw = 25; }                // the one in the photograph
            s.To = s.P; _snails.Add(s); Put(s);
            if (k == 4) n.AddChild(new OmniLight3D { Position = new Vector3(0, 0.12f, 0), LightColor = new Color(0.4f, 0.75f, 1f), LightEnergy = 0.35f, OmniRange = 1.3f });
            NpcHuman.AddThreat(n, false, null, () => s.Hot > 0 || s.P.Z < Z0).Label = "111";
            NpcHuman.AnnexThreats[^1].Nav = true;
        }
        AnnexExtinguisher.Sprayed += OnSpray;
    }

    void Pane(Vector3 c, Vector3 s) { AnnexMesh.Box(Root, c, s, AnnexMesh.Glass); Kit.Collider(c, s); }

    Vector3 Spot(int i) => new(Rnd(-2.0f, 2.0f), Soil, Rnd(Z0 + 0.6f, Z1 - 0.7f));
    void Put(Snail s) { s.N.Position = s.P with { Y = s.P.Z > Z0 - 0.02f ? Soil : 0.004f }; s.N.RotationDegrees = new Vector3(0, s.Yaw, 0); }

    // ---------------------------------------------------------------- the six

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        if (Annex.PhotoMode) return;
        for (int i = _leaves.Count - 1; i >= 0; i--) { var (n, t) = _leaves[i]; t -= dt; if (t <= 0) { AnnexRoomSync.Spawned.Remove(n); n.QueueFree(); _leaves.RemoveAt(i); } else _leaves[i] = (n, t); }
        bool near = Players.All.Any(p => GodotObject.IsInstanceValid(p) && p.GlobalPosition.DistanceTo(Root.GlobalPosition) < 40);
        if (near) { foreach (var s in _snails) Snailing(s, dt); Hatching(dt); }
        Pet(dt);
        if (near && (_hootT -= ft) <= 0) { _hootT = 70 * Rnd(12, 30); var s = _snails[Rand(0, 5)]; Sound(AnnexMesh.AssetPath("whistle111.wav"), s.P, 7, 0.35f); }
    }

    /// <summary>Someone who'd startle it: moving fast and upright, or right on top of it standing.</summary>
    static bool Rushes(Vector3 at, PlayerController p) => !p.Crouch && (p.CurrSpeed > 0.03f || p.CurrSpeed > 0.012f && p.GlobalPosition.DistanceTo(at) < 1.6f);

    void Snailing(Snail s, float dt)
    {
        s.Calm -= dt; s.Cool -= dt; s.Hot -= dt; s.Shy -= dt;
        float nod = Mathf.Sin(Time.GetTicksMsec() * 0.0015f + s.Kind) * 6;
        if (s.Shy > 0) { s.Head.Scale = Vector3.One * Mathf.MoveToward(s.Head.Scale.X, 0.25f, dt * 3); return; }
        s.Head.Scale = Vector3.One * Mathf.MoveToward(s.Head.Scale.X, 1, dt);
        var g = W(s.P + Vector3.Up * 0.1f);
        // a warning on its way: head up, a hiss, then flame
        if (s.Warn >= 0)
        {
            s.Warn += dt;
            s.Head.RotationDegrees = new Vector3(Mathf.Min(28, s.Warn * 60), 0, Mathf.Sin(s.Warn * 40) * 3);
            if (s.At is PlayerController p0 && GodotObject.IsInstanceValid(p0)) s.Yaw = Turn(s.Yaw, s.P, L(p0.GlobalPosition), dt * 260);
            else if (s.At is NpcHuman n0 && GodotObject.IsInstanceValid(n0)) s.Yaw = Turn(s.Yaw, s.P, L(n0.GlobalPosition), dt * 260);
            Put(s);
            if (s.Warn > 0.7f) { s.Warn = -1; s.Cool = 5; s.Hot = 6; Flame(W(s.P + new Vector3(0, 0.12f, 0)), Fwd(s.Yaw), 1.5f, s.Kind, null); }
            return;
        }
        s.Head.RotationDegrees = new Vector3(nod, nod * 0.6f, 0);
        if (s.Calm <= 0 && s.Cool <= 0)
        {
            foreach (var p in Players.All)
                if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(g) < 2.4f && Rushes(g, p) && AnnexWorld.Clear(A, g + Vector3.Down * 0.05f, p.GlobalPosition + Vector3.Down * 0.6f)) { Startle(s, p); return; }
            foreach (var h in NpcHuman.All)
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && h.CurrSpeed > 0.03f && h.GlobalPosition.DistanceTo(g) < 1.8f && AnnexWorld.Clear(A, g + Vector3.Down * 0.05f, h.GlobalPosition + Vector3.Down * 0.6f)) { Startle(s, h); return; }
        }
        // after lettuce, else about its business
        var leaf = _leaves.OrderBy(q => q.n.Position.DistanceTo(s.P)).FirstOrDefault();
        if (leaf.n != null && leaf.n.Position.DistanceTo(s.P) < 4) { s.To = leaf.n.Position; s.Wait = 0; if (s.P.DistanceTo(s.To) < 0.2f) { s.Calm = 180; s.Head.RotationDegrees = new Vector3(-18 + nod * 1.5f, 0, 0); return; } }
        if (s.Wait > 0) { s.Wait -= dt * 70; return; }
        var d = (s.To - s.P) with { Y = 0 };
        if (d.Length() < 0.06f)
        {
            s.Wait = 70 * Rnd(3, 14);
            // mostly at home; now and then out through the broken panel and back
            s.To = s.P.Z < Z0 ? new Vector3(Rnd(-0.4f, 0.4f), 0, Rand(0, 1) == 0 ? Z0 + 0.8f : Rnd(4.6f, 5.8f)) : Mathf.Abs(s.P.X) < 0.45f && s.P.Z < Z0 + 1.2f && Rand(0, 2) == 0 ? new Vector3(s.P.X, 0, Z0 - 0.9f) : Rand(0, 5) == 0 ? new Vector3(Rnd(-0.4f, 0.4f), 0, Z0 + 0.8f) : Spot(0);
            return;
        }
        s.Yaw = Turn(s.Yaw, s.P, s.To, dt * 70);
        var step = Fwd0(s.Yaw) * dt * 0.09f; var np = s.P + step;
        // the front only opens in the middle; the log and the trunks are gone round
        bool cross = (s.P.Z - Z0) * (np.Z - Z0) <= 0 && Mathf.Abs(np.X) > GapX;
        if (cross || Mathf.Abs(np.X) > Half - 0.2f && np.Z > Z0 - 0.1f || np.Z > Z1 - 0.25f) { s.To = Spot(0); if (s.P.Z < Z0) s.To = new Vector3(0, 0, Z0 - 0.5f); return; }
        s.P = np; Put(s);
    }

    static float Turn(float yaw, Vector3 from, Vector3 to, float max)
    {
        float want = Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z)));
        float d = Mathf.Wrap(want - yaw, -180, 180); return yaw + Mathf.Clamp(d, -max, max);
    }
    static Vector3 Fwd0(float yaw) { float a = Mathf.DegToRad(yaw); return new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)); }
    Vector3 Fwd(float yaw) => (W(Fwd0(yaw)) - W(Vector3.Zero)).Normalized();

    void Startle(Snail s, object who)
    {
        s.Warn = 0; s.At = who;
        Sound(AnnexMesh.AssetPath("whistle111.wav"), s.P, 9, 0.8f);
        SayNear(W(s.P), $"The {Kinds[s.Kind]} rears up, throat swelling, and whistles at {(who is NpcHuman h ? h.DisplayName : "you")}.", 3);
        if (Log) GD.Print($"[111] {Kinds[s.Kind]} startled by {(who as Node)?.Name}");
    }

    /// <summary>A short jet of flame from a point: burns whoever's in it but the one it belongs to, and what's touchy about heat.</summary>
    void Flame(Vector3 from, Vector3 dir, float reach, int kind, PlayerController? owner)
    {
        Sound(AnnexMesh.AssetPath("puff111.wav"), L(from), 10);
        var (fl, so) = AnnexFx.Fire(A, Vector3.Zero, new Vector3(0.05f, 0.04f, 0.05f), 46, 0.5f);
        fl.GlobalPosition = from + dir * 0.12f; so.GlobalPosition = from + dir * 0.7f + Vector3.Up * 0.2f;
        fl.Direction = dir; fl.Spread = 12; fl.InitialVelocityMin = reach * 1.8f; fl.InitialVelocityMax = reach * 2.8f; fl.Gravity = new Vector3(0, 1f, 0);
        fl.Emitting = so.Emitting = true;
        var li = new OmniLight3D { LightColor = new Color(1f, 0.6f, 0.25f), LightEnergy = 1.4f, OmniRange = 3 }; A.AddChild(li); li.GlobalPosition = from + dir * 0.5f;
        var tree = Root.GetTree();
        tree.CreateTimer(0.45).Timeout += () => { if (GodotObject.IsInstanceValid(fl)) fl.Emitting = so.Emitting = false; if (GodotObject.IsInstanceValid(li)) li.QueueFree(); };
        tree.CreateTimer(2.5).Timeout += () => { if (GodotObject.IsInstanceValid(fl)) { fl.QueueFree(); so.QueueFree(); } };
        bool In(Vector3 feet) { var d = (feet - from) with { Y = 0 }; return d.Length() < reach + 0.3f && Mathf.Abs(feet.Y - from.Y) < 1.6f && (d.Length() < 0.5f || dir.Dot(d.Normalized()) > 0.8f); }
        var s081 = A.Modules.OfType<Scp081>().FirstOrDefault();
        foreach (var p in Players.All)
        {
            if (p == owner || !GodotObject.IsInstanceValid(p) || p.KillTimer < 0 || !In(p.GlobalPosition + Vector3.Down * 0.66f)) continue;
            using (Players.FocusOn(p))
            {
                if (s081?.Ignite() == true) { if (Log) GD.Print("[111] lit SCP-081"); continue; }
                if (Player.WearingHazmat > 0) { Say("The flame washes over the suit.", 3); continue; }
                Player.Injuries += 0.45f; Player.HurtBy(DeathKind.Burn, from);
                Player.DeathMsg = "Subject D-9341: burns to the shins and hands, one after another. SCP-111 specimens were found in the vicinity, unharmed.";
                Say("A puff of flame catches your legs. It's a warning. It still burns.", 4);
            }
        }
        foreach (var h in NpcHuman.All.ToList())
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && In(h.GlobalPosition + Vector3.Down * 0.64f)) { h.Hurt(12); h.Fear = 100; if (Log) GD.Print($"[111] burned {h.Name}"); }
        if (A.Modules.OfType<Scp009>().FirstOrDefault()?.Heat(from + dir * 0.8f, 0.9f) == true) SayNear(from, "Where the flame touches the red ice, the ice creaks and spreads.", 4);
    }

    void OnSpray(Vector3 from, Vector3 dir)
    {
        foreach (var s in _snails) { var d = W(s.P) - from; if (d.Length() < 4 && dir.Dot(d.Normalized()) > 0.8f) { s.Shy = 15; s.Warn = -1; s.Hot = 0; } }
    }

    // ---------------------------------------------------------------- the egg and the hatchling

    void Hatching(float dt)
    {
        if (_hatched) return;
        PlayerController? who = null;
        foreach (var p in Players.All) if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(W(EggAt)) < 2.2f) who = p;
        if (who == null) { _egg.RotationDegrees = new Vector3(0, 0, 0); return; }
        float t0 = _hatchT; _hatchT += dt;
        _egg.RotationDegrees = new Vector3(Mathf.Sin(_hatchT * 9) * 5, 0, Mathf.Sin(_hatchT * 13) * 7);
        if (t0 <= 0.5f && _hatchT > 0.5f) SayNear(W(EggAt), "In the nest, the golden egg with the red spots is rocking. Something is tapping on the inside.", 5);
        if (_hatchT < 7) return;
        Hatch(who, 4);
    }

    void Hatch(PlayerController who, int kind)
    {
        _hatched = true; _egg.Visible = false;
        _petOwner = who.Slot; _petKind = kind; _petFlame = true; MakePet();
        Sound(AnnexMesh.AssetPath("whistle111.wav"), EggAt, 8, 0.7f);
        SayNear(W(EggAt), "The shell splits. A Glowdrake the size of your thumb looks up at the first face it has ever seen, hoots, and climbs your sleeve to the shoulder.", 7);
        if (Log) GD.Print($"[111] hatched: player {who.Slot}");
    }

    float _petSize = 0.45f;
    /// <summary>An egg hatched somewhere else (SCP-119's oven, SCP-124's soil): it takes to whoever is nearest.</summary>
    public void HatchFor(PlayerController who, int kind, float size)
    {
        _petOwner = who.Slot; _petKind = kind; _petFlame = true; _petSize = size; MakePet();
        Sfx.Play3D(who, AnnexMesh.AssetPath("whistle111.wav"), 8, 0.7f);
        if (Log) GD.Print($"[111] an egg hatched elsewhere: player {who.Slot} kind {kind} size {size}");
    }

    bool? _petOwn;
    void MakePet()
    {
        _petOwn = null;
        if (_pet != null && GodotObject.IsInstanceValid(_pet)) { AnnexRoomSync.Spawned.Remove(_pet); _pet.QueueFree(); }
        _pet = new Node3D { Name = $"Hatchling111_{_petOwner}_{_petKind}", Scale = Vector3.One * _petSize }; A.AddChild(_pet);
        if (AnnexModels.Make($"snail111_{_petKind}") is { } body) _pet.AddChild(body);
        _petHead = _pet.FindChild("Head", true, false) as Node3D;
        if (_petKind == 4) _pet.AddChild(new OmniLight3D { Position = new Vector3(0, 0.3f, 0), LightColor = new Color(0.45f, 0.78f, 1f), LightEnergy = 0.5f, OmniRange = 3.2f });
        AnnexRoomSync.Spawned.Add(_pet);
    }

    PlayerController? Owner => _petOwner < 0 ? null : Players.All.FirstOrDefault(p => GodotObject.IsInstanceValid(p) && p.Slot == _petOwner);

    void Pet(float dt)
    {
        if (_petOwner < 0) return;
        var o = Owner;
        if (o == null || o.KillTimer < 0) { if (_pet != null && GodotObject.IsInstanceValid(_pet)) _pet.Visible = false; return; }
        if (_pet == null || !GodotObject.IsInstanceValid(_pet)) MakePet();
        _pet!.Visible = true;
        if (o.IsLocal) AnnexHeldView.OnShoulder(_petKind, _petSize, _petWhistle > 4.6f, _petFlame);
        if (_petOwn != o.IsLocal) { _petOwn = o.IsLocal; if (o.IsLocal) o.Camera.CullMask &= ~AnnexMirror.ReflectionLayer; foreach (var v in _pet.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>()) if (v is not Light3D) v.Layers = _petOwn == true ? AnnexMirror.ReflectionLayer : 1u; }
        var b = o.GlobalBasis; float bob = Mathf.Sin(Time.GetTicksMsec() * 0.003f) * 0.004f;
        _pet.GlobalPosition = o.Camera.GlobalPosition - b.X * 0.2f - b.Y * 0.21f + b.Z * 0.02f + Vector3.Up * bob;
        _pet.GlobalRotation = o.GlobalRotation;
        _petWhistle -= dt; _petFlameT -= dt;
        if (Engine.GetPhysicsFrames() % 12 != 0) return;
        // what's near that means harm
        Node3D? m = null; float md = 15; ScpcbD.World.IShootable? tgt = null;
        foreach (var x in AnnexVoid.Monsters(A))
        {
            if (!x.Visible || x is NpcZombie { IsDead: true }) continue;
            float d = x.GlobalPosition.DistanceTo(o.GlobalPosition); if (d < md) { md = d; m = x; tgt = x as ScpcbD.World.IShootable; }
        }
        foreach (var t in NpcHuman.AnnexThreats)
        {
            if (!t.IsActive || !t.Hostile) continue;
            float d = t.Node.GlobalPosition.DistanceTo(o.GlobalPosition); if (d < md) { md = d; m = t.Node; tgt = t.Target; }
        }
        if (m == null) return;
        if (_petWhistle <= 0)
        {
            _petWhistle = Rnd(5, 8);
            using (Players.FocusOn(o))
            {
                if (!Player.CantHear) Sfx.Play3D(_pet, AnnexMesh.AssetPath("whistle111.wav"), 12, 0.6f);
                Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 3.5f);
                NpcHuman.Noise(o.GlobalPosition, 9);
                if (md > 5) Say("The hatchling presses against your neck and whistles.", 3);
            }
            if (Log) GD.Print($"[111] whistles: {m.Name} {md:0.0} m");
        }
        if (_petFlame && _petFlameT <= 0 && md < 1.9f && m is not Npc173 && AnnexWorld.Clear(A, o.GlobalPosition + Vector3.Down * 0.6f, m.GlobalPosition + Vector3.Down * 0.6f))
        {
            _petFlame = false; _petFlameT = 4;
            var at = o.Camera.GlobalPosition + Vector3.Down * 0.2f;
            Flame(at, (m.GlobalPosition + Vector3.Up * 0.2f - at).Normalized(), 1.6f, _petKind, o);
            tgt?.Shot(4);
            if (m is not Npc106 { State: > 0 }) AnnexVoid.Stun(m, 2.6f);
            using (Players.FocusOn(o)) Say("The hatchling breathes in and spits a jet of fire past your ear. The thing flinches back. Run.", 4);
            if (Log) GD.Print($"[111] pet flames {m.Name}");
        }
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Food) return false;
        Inv.SelectedItem = null;
        if (_petOwner == Player.Slot && !_petFlame)
        {
            Inv.RemoveItem(item); _petFlame = true;
            Say("The hatchling eats the leaf from the edge in, very fast, and burps a spark.", 4);
            return true;
        }
        var l = PlayerLocal;
        if (!PlayerInside || l.Z < 4) { Say(_petOwner == Player.Slot ? "It isn't hungry. It leans on your ear." : "A head of iceberg lettuce.", 3); return true; }
        // laid down in front of the feet
        Inv.RemoveItem(item);
        var f = -Player.GlobalBasis.Z; var at = L(Player.GlobalPosition + (f with { Y = 0 }).Normalized() * 0.7f);
        at.X = Mathf.Clamp(at.X, -Half + 0.3f, Half - 0.3f); at.Z = Mathf.Min(at.Z, Z1 - 0.4f); at.Y = at.Z > Z0 ? Soil : 0;
        var n = Model("lettuce111", at, Rand(0, 360)); AnnexRoomSync.Spawned.Add(n); _leaves.Add((n, 60));
        foreach (var s in _snails) if (s.P.DistanceTo(at) < 4.5f) { s.Calm = Mathf.Max(s.Calm, 60); s.Warn = -1; }
        Sound(AnnexMesh.AssetPath("whistle111.wav"), at, 6, 0.4f);
        Say("You put the lettuce down. Six small heads come up, all at once.", 4);
        if (Log) GD.Print($"[111] fed at {at:0.0}");
        return true;
    }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex111.pet"] = $"{(_hatched ? 1 : 0)};{_petOwner};{_petKind};{(_petFlame ? 1 : 0)};{_petSize.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex111.pet", out var s)) return;
        var p = s.Split(';'); _hatched = p[0] == "1"; _petOwner = int.Parse(p[1]); _petKind = int.Parse(p[2]); _petFlame = p[3] == "1"; if (p.Length > 4) _petSize = float.Parse(p[4], System.Globalization.CultureInfo.InvariantCulture); _egg.Visible = !_hatched;
    }
    public override string Describe() => $"pet {(_petOwner < 0 ? "-" : Kinds[_petKind])} flame {_petFlame} calm {_snails.Count(s => s.Calm > 0)} out {_snails.Count(s => s.P.Z < Z0)}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 14;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 111 {arg}: {s}");
        _tst++;
        switch (arg)
        {
            case "rush":
                if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.85f, Z0 + 0.6f)), Mathf.DegToRad(RootYawDeg)); _snails[0].P = new Vector3(0.1f, Soil, Z0 + 1.7f); Startle(_snails[0], Player); }
                if (_tst is 2 or 4) P($"injuries {Player.Injuries:0.00} cool {_snails[0].Cool:0.0}"); break;
            case "feed":
                if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.85f, Z0 + 0.6f)), Mathf.DegToRad(RootYawDeg + 180)); var i = Facility.Items.First(x => x.Data.TempName == Food); Inv.PickItem(i); _snails[0].P = new Vector3(0.3f, Soil, Z0 + 2.2f); UseItem(i); }
                if (_tst is 2 or 13) P($"{Describe()} nearest {_snails.Min(s => _leaves.Count > 0 ? s.P.DistanceTo(_leaves[0].n.Position) : 9):0.00}"); break;
            case "egg":
                if (_tst == 1) { Player.Teleport(W(EggAt + new Vector3(-0.8f, 0.8f, 0)), 0); }
                if (_tst is 5 or 10) P(Describe()); break;
            case "joinpet": if (_tst == 2 && Players.All.FirstOrDefault(p => !p.IsLocal) is { } jp) { Hatch(jp, 4); P($"pet of slot {_petOwner}"); } break;
            case "pet":
                if (_tst == 1) Hatch(Player, 4);
                if (_tst == 3) { var z = new NpcZombie { Player = Player, Facility = Facility }; A.Facility.AddChild(z); z.GlobalPosition = Player.GlobalPosition + new Vector3(1.4f, 0.1f, 0); }
                if (_tst is 6 or 9) P($"{Describe()} pet at {_pet!.GlobalPosition.DistanceTo(Player.Camera.GlobalPosition):0.00} stunned {AnnexVoid.Stunned}");
                if (_tst == 10) { var i = Facility.Items.First(x => x.Data.TempName == Food); Inv.PickItem(i); UseItem(i); P($"fed: {Describe()}"); } break;
            case "ice": if (_tst == 1) { var n = A.Modules.OfType<Scp009>().FirstOrDefault(); n?.IceAt(W(new Vector3(0, 0, 5)), 0.6f); } if (_tst == 3) Flame(W(new Vector3(0, 0.2f, 4.2f)), (W(Vector3.Back) - W(Vector3.Zero)).Normalized(), 1.5f, 0, Player); if (_tst == 4) P($"{A.Modules.OfType<Scp009>().FirstOrDefault()?.Describe()}"); break;
            case "npc": if (_tst == 1) { _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 3), 0, "D-1110"); _snails[1].P = new Vector3(0, 0, 5); _tn.Compel(W(new Vector3(0, 0, 6))); Startle(_snails[1], _tn); } if (_tst is 4 or 12) P($"npc hp {_tn!.Health:0} at {L(_tn.GlobalPosition):0.0}"); break;
        }
    }

    const string DocText = @"Item #: SCP-111

Object Class: Safe

Special Containment Procedures: All specimens live in a plexiglass enclosure, 5 m x 5 m x 5 m, planted as temperate forest and kept at 30 °C. 3 kg of iceberg lettuce is to be put in once a week. An automatic misting system keeps the humidity at 50%, for the animals to drink and so that nothing catches fire. Eggs are to be collected and frozen.

Description: SCP-111 is an animal resembling a snail, apparently made by someone. Adults are about 20 cm long, 12 cm wide and 15 cm high. Unlike snails they are warm-blooded and clever, with good eyes, jaws, small horns and hard-shelled eggs.

A sac under the jaw holds methane from digestion, which the animal can light as it breathes out. It does this when it is frightened or angry, as a warning. It needs time and starchy food before it can do it again.

They whistle and hoot. Parents look after their young. A hatchling takes the first creature it sees for its parent.

Staff: walk. Do not run in front of the glass. Get down to their height and offer them something.";

    const string Leaflet = @"New from Dr. Wondertainment,
DRAGON-SNAILS™!

The perfect pets for the fantasy-loving child.

Put the eggs in a warm, safe place and wait 7 to 10 days. Hold your newly hatched Dragon-Snail™ so it gets a good look at you!

Collect all SIX:
1. Slimybellies® - fire-engine red, with a speckled tan shell!
2. Oozedrakes® - banana yellow, curly horns, striped shells!
3. Goowyverns® - dark blue-grey, like tiny sea monsters!
4. Blobworms® - green and gold, one horn, fuzzy tails!
5. Glowdrakes® - they glow in the dark! Golden eggs with little red dots!
6. Gunkwyverns® - chubby, green and dome-shelled!

Feed them lettuce, sprouts, beans - any salad stuff you don't want!

Parental notice: Dragon-Snails™ breathe fire. They have been known to cause house fires. Keep a fire extinguisher handy. Enjoy your purchase!";
}
