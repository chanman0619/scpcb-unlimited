using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-038 "The Everything Tree" (Unknown Author). An LCZ greenhouse: misters, a lighting array, the
/// apple tree, hazmat suits on hooks. Hold an item to the bark and a copy buds; fifteen seconds later it drops
/// as a new item. Ordinary things (batteries, documents, keycards) copy cleanly; cloned SCP items are
/// unreliable (a cloned SCP-500 works ~30% of the time, less as it ages). A few minutes between clones.
/// Touch the bark without a hazmat suit and it grows a confused copy of you, which wanders (a decoy for
/// anything hunting) and ferments to death in a few minutes. A crate holds the partial SCP-173 clone:
/// head, an arm, part of a torso; it freezes when watched and twitches when not. Harmless.
/// </summary>
public sealed partial class Scp038 : AnnexModule
{
    public override string Number => "038";
    public override string Title => "The Everything Tree";
    public override string ObjectClass => "Safe";
    public override float Width => 10f;
    public override float Depth => 12f;
    public override int EntranceKey => 2; // Safe: Level 2

    const float H = 4.2f;
    const float Cooldown = 70 * 180, BudTicks = 70 * 15,   // a quarter of the minute it took (user 2026-12-13: growing time cut by 3/4)
        MeGrowTicks = 70 * 5, CloneLife = 70 * 240;
    static readonly Vector3 Trunk = new(0, 0, 7.4f);

    sealed class Bud { public Node3D Node = null!; public string Name = "", Temp = "", Called = ""; public float State, State2, A; public int R, G, B; public float T; public Vector3 At, Hang; }
    readonly List<Vector3> _budSpots = new();   // twig points buds can hang from (BuildTree)
    readonly List<Bud> _buds = new();
    readonly Dictionary<ItemNode, float> _clones = new();   // cloned SCP items and when they were made (msec)
    float _cool;
    NpcHuman? _me;           // the D-9341 clone
    float _meT, _meTurn, _meGrow = -1;
    Node3D _173 = null!, _173Arm = null!;
    float _173Twitch;

    public override float? PhotoFov => 62;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.5f, 0, 1.8f), Trunk + new Vector3(0, 2.0f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), white, AnnexKit.Mat("metal3.jpg"), H);
        // the soil bed round the tree
        var soil = AnnexMesh.Solid(new Color(0.22f, 0.15f, 0.09f), 1f);
        Kit.Box(Trunk + new Vector3(0, 0.12f, 0), new Vector3(4.4f, 0.24f, 4.4f), AnnexMesh.Solid(new Color(0.45f, 0.45f, 0.43f), 0.8f), 1f, true);
        Kit.Box(Trunk + new Vector3(0, 0.245f, 0), new Vector3(4.2f, 0.01f, 4.2f), soil, 1f, false);
        BuildTree();
        Inventory.Dropped -= OnDropped; Inventory.Dropped += OnDropped;
        // the lighting array: violet grow-bars over the canopy
        var grow = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.4f, 1f), EmissionEnabled = true, Emission = new Color(0.9f, 0.45f, 1f), EmissionEnergyMultiplier = 2.5f };
        for (int i = -1; i <= 1; i++)
        {
            Kit.Box(Trunk + new Vector3(i * 1.3f, H - 0.25f, 0), new Vector3(0.12f, 0.05f, 3.8f), grow, 1f, false);
            Kit.Box(Trunk + new Vector3(i * 1.3f, H - 0.12f, 0), new Vector3(0.02f, 0.2f, 0.02f), AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.3f), 0.5f), 1f, false);
        }
        Kit.Light(Trunk + new Vector3(0, H - 0.5f, 0), new Color(0.95f, 0.75f, 1f), 1.4f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 2.0f), new Color(1f, 0.98f, 0.92f), 0.9f, 7);
        // misters along both walls
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.7f);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(s * (hw - 0.1f), 3.2f, 7.4f), new Vector3(0.05f, 0.05f, 6f), steel, 1f, false);
            for (int k = 0; k < 5; k++) Kit.Box(new Vector3(s * (hw - 0.22f), 3.15f, 5.0f + k * 1.2f), new Vector3(0.2f, 0.03f, 0.03f), steel, 1f, false);
        }
        Loop("SFX\\General\\Hiss.ogg", new Vector3(0, 3, 7.4f), 6f, -26);
        // the hazmat hooks by the door
        Kit.Plate("HAZMAT SUITS MUST BE\nWORN PAST THIS POINT", new Vector3(-1.6f, 1.75f, WallT + 0.004f), 0, 0.65f, AnnexPlates.Style.Caution);
        for (int i = 0; i < 2; i++)
        {
            Kit.Box(new Vector3(-hw + 0.08f, 1.8f, 1.2f + i * 0.8f), new Vector3(0.12f, 0.03f, 0.03f), steel, 1f, false);
            Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.45f, 0.02f, 1.2f + i * 0.8f));
        }
        Kit.Plate("SCP-038", new Vector3(hw - 0.006f, 2.0f, 2.6f), -90, 0.45f, AnnexPlates.Style.Steel);
        Doc("Document SCP-038", DocText, new Vector3(2.5f, 0.02f, 1.2f));
        Doc("038 Cloning Log", LogText, new Vector3(3.2f, 0.02f, 1.5f));
        Item("9V Battery", "bat", new Vector3(3.6f, 0.02f, 3.0f));

        // the crate with the partial 173 (user 2026-12-12: "model the mini 173 more closely to a partial 173"): CB's
        // own 173 at two-fifths size, rising out of an open-topped crate from the chest up, one shoulder unfinished
        // (bare rebar where the arm should be), rebar through the top of the head
        var crateAt = new Vector3(hw - 1.2f, 0, Depth - 1.3f);
        var plank = AnnexKit.Mat("GFX\\map\\Props\\crtrec.jpg");
        var crate = new Node3D { Position = crateAt, RotationDegrees = new Vector3(0, 15, 0) };
        Root.AddChild(crate);
        AnnexMesh.Box(crate, new Vector3(0, 0.03f, 0), new Vector3(0.9f, 0.06f, 0.9f), plank);
        foreach (var (o, sz) in new[] { (new Vector3(0, 0.33f, 0.43f), new Vector3(0.9f, 0.6f, 0.04f)), (new Vector3(0, 0.33f, -0.43f), new Vector3(0.9f, 0.6f, 0.04f)),
                                        (new Vector3(0.43f, 0.33f, 0), new Vector3(0.04f, 0.6f, 0.82f)), (new Vector3(-0.43f, 0.33f, 0), new Vector3(0.04f, 0.6f, 0.82f)) })
            AnnexMesh.Box(crate, o, sz, plank);
        Kit.Collider(crateAt + new Vector3(0, 0.33f, 0), new Vector3(0.9f, 0.66f, 0.9f));
        _173 = new Node3D { Position = crateAt + new Vector3(0, 0.05f, 0), RotationDegrees = new Vector3(0, 200, 0) };
        Root.AddChild(_173);
        var body = ScpcbD.World.ModelBuilder.Instantiate(ScpcbD.Core.GamePaths.Resolve("GFX\\npcs\\173_2.b3d"));
        if (body != null)
        {
            var bb = ScpcbD.World.Npcs.Npc173.MeshAabb(body);
            float sc = 1.25f / Mathf.Max(bb.Size.Y, 0.001f);
            body.Scale = Vector3.One * sc;
            body.Position = new Vector3(0, -bb.Position.Y * sc, 0);
            body.RotationDegrees = new Vector3(0, 180, 0);
            _173.AddChild(body);
        }
        var rebar = AnnexMesh.Solid(new Color(0.35f, 0.22f, 0.15f), 0.7f, 0.5f);
        var stump = AnnexMesh.Tex("bone.png", 0.6f, 0.95f, 0, new Color(0.72f, 0.7f, 0.64f));
        _173Arm = new Node3D { Position = new Vector3(0.17f, 0.95f, 0) };
        _173.AddChild(_173Arm);
        AnnexMesh.Blob(_173Arm, Vector3.Zero, 0.07f, stump, new Vector3(1, 0.8f, 1), 173, 0.35f);   // a rough concrete stump
        for (int i = 0; i < 3; i++)
            AnnexMesh.Tube(_173Arm, new[] { new Vector3(0, 0, (i - 1) * 0.03f), new Vector3(0.12f, -0.03f - i * 0.02f, (i - 1) * 0.04f), new Vector3(0.22f + i * 0.03f, -0.1f - i * 0.05f, (i - 1) * 0.06f) }, _ => 0.006f, rebar, 6, 6);
        AnnexMesh.Tube(_173, new[] { new Vector3(0.02f, 1.16f, 0.02f), new Vector3(0.03f, 1.3f, 0.0f), new Vector3(0.05f, 1.38f, -0.03f) }, _ => 0.006f, rebar, 6, 6);
        AnnexMesh.Tube(_173, new[] { new Vector3(-0.04f, 1.15f, 0), new Vector3(-0.07f, 1.27f, 0.02f) }, _ => 0.005f, rebar, 4, 6);
        // on the back wall itself, behind the crate (user report 2026-12-12: it floated a wall's thickness off it)
        Kit.Plate("SCP-038-173\nHARMLESS (PARTIAL)", new Vector3(crateAt.X - 0.9f, 1.6f, Depth - 0.004f), 180, 0.45f, AnnexPlates.Style.Steel);

        // the whole trunk, roots to crown (user 2026-12-12: pressing only worked from the bottom)
        ClickBox(Trunk + new Vector3(0, 1.0f, 0), new Vector3(0.36f, 0.95f, 0.36f), 2.0f, TouchBark).Takes(i =>
        {
            // anything used from the inventory while looking at the trunk is pressed to it (user 2026-12-23: every item can be
            // copied; many can't be held in the hand). Not what is being worn, nor the suit that has to go on first.
            if (i.Data.TempName.StartsWith("hazmatsuit") || Inv.IsWorn(i)) return false;
            Inv.SelectedItem = null; Press(i, false); return true;
        }).TakesFirst = true;
    }

    /// <summary>SCP-038 (user 2026-12-12: "model scp-038 into more of a tree"): a gnarled trunk with flared roots
    /// gripping the soil, limbs forking into branches and twigs (bark from CB's forest), crowned with leaf clusters
    /// (crossed alpha cards) and hung with its odd fruit.</summary>
    void BuildTree()
    {
        var bark = AnnexKit.Mat("tree1.jpg");
        var rng = new System.Random(38);
        float R() => (float)rng.NextDouble();
        var basePt = Trunk + new Vector3(0, 0.25f, 0);
        // the trunk: a slight lean and twist up to the crown
        var trunkPts = new[] { basePt, basePt + new Vector3(0.05f, 0.7f, -0.03f), basePt + new Vector3(-0.06f, 1.4f, 0.05f), basePt + new Vector3(0.04f, 1.95f, 0.02f) };
        AnnexMesh.Tube(Root, trunkPts, t => 0.24f - t * 0.1f + (t < 0.12f ? (0.12f - t) * 1.2f : 0), bark, 24, 14);
        Kit.Collider(Trunk + new Vector3(0, 1.3f, 0), new Vector3(0.45f, 2.6f, 0.45f));
        // the roots face the violet grow-bars overhead where the trunk doesn't, so the same bark read pinker and brighter on
        // them; a tint takes that back out so they match the trunk (user 2026-12-12: "the same color as the tree")
        var rootBark = AnnexKit.Mat("tree1.jpg", new Color(0.7f, 0.78f, 0.68f));
        // roots (user 2026-12-12: "expose roots in the ground"): thick roots snaking out from the flared base across the
        // bed, humping up out of the soil and diving back in, tapering, each throwing a rootlet or two to the side
        for (int i = 0; i < 11; i++)
        {
            float a = i * Mathf.Tau / 11 + (R() - 0.5f) * 0.35f;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var side = new Vector3(-d.Z, 0, d.X);
            float reach = 1.1f + R() * 0.8f, r0 = 0.08f + R() * 0.05f;
            var pts = new List<Vector3> { basePt + Vector3.Up * 0.32f + d * 0.14f, basePt + Vector3.Up * 0.08f + d * 0.34f };
            for (int k = 1; k <= 4; k++)
            {
                float f = k / 4f;
                float up = (k % 2 == 1 ? 0.05f : -0.03f) * (1 - f * 0.5f);   // over, under, over...
                pts.Add(basePt + d * (0.34f + (reach - 0.34f) * f) + side * (R() - 0.5f) * 0.22f + Vector3.Up * up);
            }
            pts.Add(pts[^1] + d * 0.12f + Vector3.Down * 0.08f);   // diving in for good
            AnnexMesh.Tube(Root, pts, tt => r0 * (1 - tt * 0.8f) + 0.012f, rootBark, 22, 9);
            for (int b = 0; b < 1 + rng.Next(2); b++)
            {
                var from = pts[2 + b];
                var sd = (side * (R() < 0.5f ? -1 : 1) + d * 0.6f).Normalized();
                AnnexMesh.Tube(Root, new[] { from, from + sd * 0.25f + Vector3.Up * 0.03f, from + sd * 0.5f + Vector3.Down * 0.06f }, tt => r0 * 0.45f * (1 - tt * 0.7f) + 0.006f, rootBark, 8, 6);
            }
        }
        var leafMat = new StandardMaterial3D
        {
            AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("leaf038.png")), Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.75f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        var fruitMats = new[] { AnnexMesh.Solid(new Color(0.7f, 0.08f, 0.06f), 0.4f), AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.15f), 0.4f), AnnexMesh.Solid(new Color(0.4f, 0.15f, 0.45f), 0.4f) };
        void Leaves(Vector3 at, float size)
        {
            for (int k = 0; k < 3; k++)
                AnnexMesh.Inst(new QuadMesh { Size = new Vector2(size, size) }, leafMat, Root, at, new Vector3(R() * 40 - 20, k * 60 + R() * 20, R() * 30 - 15));
        }
        void Branch(Vector3 from, Vector3 dir, float len, float r, int depth)
        {
            var mid = from + dir * len * 0.5f + new Vector3(R() - 0.5f, R() * 0.3f, R() - 0.5f) * len * 0.25f;
            var to = from + dir * len + new Vector3(R() - 0.5f, 0, R() - 0.5f) * len * 0.15f;
            if (to.Y > H - 0.35f) to.Y = H - 0.35f;
            AnnexMesh.Tube(Root, new[] { from, mid, to }, t => r * (1 - t * 0.45f), bark, 8, depth > 1 ? 10 : 6);
            // a bud hangs from a point on a twig, a little in from its tip (user 2026-12-12: buds floated in the air)
            if (depth == 0 && to.Y > 1.6f) _budSpots.Add(from.Lerp(mid, 0.6f) - Vector3.Up * r * 0.6f);
            if (depth == 0)
            {
                Leaves(to, 0.9f + R() * 0.4f);
                if (R() < 0.35f) AnnexMesh.Ball(Root, to - Vector3.Up * 0.18f, 0.05f, fruitMats[rng.Next(fruitMats.Length)]);
                return;
            }
            int kids = depth == 2 ? 3 : 2 + rng.Next(2);
            for (int k = 0; k < kids; k++)
            {
                var nd = (dir + new Vector3(R() - 0.5f, R() * 0.6f - 0.1f, R() - 0.5f) * 1.1f).Normalized();
                Branch(to, nd, len * 0.68f, r * 0.6f, depth - 1);
            }
            if (depth == 1) Leaves(to + Vector3.Up * 0.1f, 1.1f);
        }
        var top = trunkPts[^1];
        for (int b = 0; b < 4; b++)
        {
            float a = b * Mathf.Tau / 4 + 0.4f + R() * 0.4f;
            var dir = new Vector3(Mathf.Cos(a), 0.75f + R() * 0.3f, Mathf.Sin(a)).Normalized();
            Branch(top - Vector3.Up * (b * 0.18f), dir, 0.9f, 0.1f, 2);
        }
        Leaves(top + Vector3.Up * 0.5f, 1.4f);
    }

    bool Hazmat => Inv.Slots.Any(i => i != null && i.Data.TempName.StartsWith("hazmatsuit") && Inv.IsWorn(i));

    // ---------------------------------------------------------------- cloning

    /// <summary>Clicking the trunk (user 2026-12-12): an item in your hand is pressed to the bark and budded; an empty
    /// hand is the only thing that counts as touching it yourself, and so the only way to grow your own clone.</summary>
    void TouchBark()
    {
        if (Inv.SelectedItem is { } held) { Press(held, false); return; }
        if (!Hazmat) { Say("You lay your bare hand on the bark. It's warm, and it gives slightly, like skin.", 5); GrowMe(null); return; }
        Say("The bark is warm even through the suit's glove. Hold an item to it to clone it.", 4);
    }

    /// <summary>An item pressed to the bark, by hand or (dropped) lying on the roots: a bud of it swells in the branches.</summary>
    void Press(ItemNode held, bool dropped)
    {
        if (_cool > 0) { Say(dropped ? "The roots don't stir. The tree is resting." : "Nothing happens. The bark is still, as if the tree is resting.", 4); return; }
        // hung from a twig on a short stalk; the node sits at the twig, so the bud swells downward from it
        var free = _budSpots.Where(p => !_buds.Any(b => b.Hang.DistanceTo(p) < 0.3f)).ToList();
        var hang = free.Count > 0 ? free[Rand(0, free.Count - 1)] : Trunk + new Vector3(0.3f, 1.9f, 0);
        var at = hang - Vector3.Up * 0.26f;   // the full-grown bud's centre
        var d = held.Data;
        var bud = new Bud { Name = d.Template.Name, Temp = d.TempName, Called = d.Name, State = Charge(d), State2 = d.State2, R = d.R, G = d.G, B = d.B, A = d.A, At = at, Hang = hang, Node = new Node3D { Position = hang, Scale = Vector3.One * 0.1f } };
        Root.AddChild(bud.Node);
        var budMat = AnnexMesh.Solid(new Color(0.5f, 0.55f, 0.25f), 0.8f);
        AnnexMesh.Tube(bud.Node, new[] { new Vector3(0, 0.02f, 0), new Vector3(0.01f, -0.06f, 0), new Vector3(0, -0.12f, 0) }, t => 0.018f - t * 0.006f, budMat, 6, 6);
        AnnexMesh.Ball(bud.Node, new Vector3(0, -0.26f, 0), 0.12f, budMat, new Vector3(1, 1.3f, 1));
        _buds.Add(bud);
        _cool = Cooldown;
        Sound("SFX\\SCP\\294\\burn.ogg", Trunk + Vector3.Up, 4, 0.2f);
        Say(dropped ? $"The {held.Data.Name.ToLowerInvariant()} lands among the roots, and the bark under it flexes like a tongue. Something stirs up in the branches. A bud is swelling."
                    : $"You press the {held.Data.Name.ToLowerInvariant()} to the bark. Something stirs up in the branches. A bud is swelling.", 5);
        GD.Print($"[038] budding a {held.Data.Name}{(dropped ? " (dropped on the roots)" : "")}");
    }

    /// <summary>What a copy starts with: the same charge, rounds or wear. Only the object itself is copied, not what is inside it:
    /// bags and wallets come out empty, and the PTFE box without SCP-068.</summary>
    static float Charge(ScpcbD.Sim.Items.ItemInstance d) => d.InvSlots > 0 || d.TempName == "box068" ? 0 : d.State;

    ItemNode Copy(Bud b, Vector3 at)
    {
        var it = Item(b.Name, b.Temp, at); var d = it.Data;
        d.Name = b.Called; d.State = b.State; d.State2 = b.State2; d.R = b.R; d.G = b.G; d.B = b.B; d.A = b.A;
        return it;
    }

    // who the next clone copies: the player (null) or an NPC that brushed the bark
    StandardMaterial3D? _meBark;
    string _meName = "D-9341", _meSkin = "", _meNum = ScpcbD.Player.PlayerController.DNumber;
    NpcHuman.Kind _meKind = NpcHuman.Kind.ClassD;
    bool _meOfPlayer = true;
    readonly HashSet<NpcHuman> _touched = new();
    readonly HashSet<ItemNode> _falling = new();   // dropped by the player in this room, not yet landed
    int _fallT;

    void GrowMe(NpcHuman? who)
    {
        if (_me != null || _meGrow >= 0) return;
        _meGrow = MeGrowTicks; _meSave = null; _meDeadT = 0; _meSaveT = 0; _meReloads.Clear();
        _meOfPlayer = who == null;
        _meName = who?.DisplayName ?? "D-9341";
        _meKind = who?.Type ?? NpcHuman.Kind.ClassD;
        _meSkin = who?.Skin ?? "";
        _meNum = who?.DNumber ?? ScpcbD.Player.PlayerController.DNumber;
        GD.Print($"[038] a {_meName} bud starts");
    }

    /// <summary>NPCs that brush the trunk start a clone of themselves; items dropped onto the roots count as pressed to it.</summary>
    void TouchTick()
    {
        foreach (var n in NpcHuman.All)
        {
            if (n == _me || n.IsDead || !GodotObject.IsInstanceValid(n) || _touched.Contains(n)) continue;
            var l = L(n.GlobalPosition);
            if (new Vector2(l.X - Trunk.X, l.Z - Trunk.Z).Length() > 0.85f || l.Y > 1.5f) continue;
            _touched.Add(n);
            GrowMe(n);
            if (DistTo(Trunk) < 10) SayNear(n, $"{n.DisplayName} steadies themselves on the tree's trunk, then snatches the hand back. The bark is warm.", 4);
        }
        // dropped items (Inventory.Dropped): once one has landed on the bed among the roots, it counts as pressed to the bark
        foreach (var it in _falling.ToList())
        {
            if (!GodotObject.IsInstanceValid(it) || it.Data.Picked) { _falling.Remove(it); continue; }
            if (it.Data.DropSpeed != 0) continue;   // still in the air
            var l = L(it.GlobalPosition);
            if (l.Y < 0.7f || ++_fallT > 70 * 4) _falling.Remove(it);
            if (l.Y > 0.7f) continue;
            if (new Vector2(l.X - Trunk.X, l.Z - Trunk.Z).Length() <= 1.95f && !_clones.ContainsKey(it)) Press(it, true);
        }
    }

    void OnDropped(ItemNode it) { if (PlayerInside && DistTo(Trunk) < 5) { _falling.Add(it); _fallT = 0; } }

    public override void Tick(float ft)
    {
        if (_cool > 0) _cool -= ft;
        foreach (var b in _buds.ToList())
        {
            b.T += ft;
            float k = Mathf.Min(1, b.T / BudTicks);
            b.Node.Scale = Vector3.One * (0.1f + k * 0.9f);
            if (b.T < BudTicks) continue;
            _buds.Remove(b);
            b.Node.QueueFree();
            var drop = new Vector3(b.At.X * 0.8f + Trunk.X * 0.2f, 0.27f, b.At.Z * 0.8f + Trunk.Z * 0.2f);
            var it = Copy(b, drop + Vector3.Up * 0.3f);
            if (b.Temp.StartsWith("scp")) _clones[it] = Time.GetTicksMsec();
            Sound("SFX\\Interact\\PickItem2.ogg", drop, 6);
            if (DistTo(drop) < 12) Say($"The bud splits and drops: a {b.Called.ToLowerInvariant()}, still wet with sap.", 4);
            GD.Print($"[038] clone dropped: {b.Called}");
        }
        MeTick(ft);
        TouchTick();
        // the partial 173: still while you look at it, twitching the moment you don't
        bool watched = Sees(L(_173.GlobalPosition) + new Vector3(0, 0.3f, 0), 12) && Player.BlinkTimer > 0;
        if (!watched && (_173Twitch -= ft) <= 0)
        {
            _173Twitch = Rnd(20, 90);
            _173Arm.RotationDegrees = new Vector3(0, Rnd(-40, 40), Rnd(-30, 30));
            _173.RotationDegrees = new Vector3(0, _173.RotationDegrees.Y + Rnd(-25, 25), 0);
            if (Rand(0, 3) == 0) Sound("SFX\\SCP\\173\\StoneDrag.ogg", L(_173.GlobalPosition), 5, 0.4f);
        }
    }

    void MeTick(float ft)
    {
        CopyTestTick(ft);
        if (_meGrow >= 0)
        {
            // the copy grows out of the trunk (user 2026-12-12): sunk into the bark and the roots at first, small and
            // wooden, it pushes out and up over the twenty seconds, the bark colour draining out of it into skin
            var outDir = new Vector3(0.5f, 0, -0.866f);
            if (_me == null)
            {
                _me = Human(_meKind, Trunk, Mathf.RadToDeg(Mathf.Atan2(-outDir.X, -outDir.Z)), _meName + "?");
                if (_meSkin != "") _me.Reskin(_meSkin);
                _me.DNumber = _meNum;   // the copy wears the same number patch as whoever touched the bark
                _me.State = 99; _me.SetFrame(210);
                _me.ProcessMode = Node.ProcessModeEnum.Disabled;   // posed by hand until it steps free
                _meBark = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.22f, 0.14f, 0.9f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1f,
                                                   AlbedoTexture = AnnexKit.Mat("tree1.jpg").AlbedoTexture };
                foreach (var mi in _me.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverlay = _meBark;
                if (DistTo(Trunk) < 12) Say("The bark over the trunk bulges, then splits along a seam. Something the shape of a person is pushing out of the wood.", 6);
            }
            _meGrow -= ft;
            float k = Mathf.Clamp(1 - _meGrow / MeGrowTicks, 0, 1);
            float ke = k * k * (3 - 2 * k);
            _me.BodyScale = 0.55f + 0.45f * ke;
            _me.GlobalPosition = W(Trunk + outDir * (0.02f + 0.5f * ke) + Vector3.Up * (-0.75f + 0.75f * ke + 0.3f));
            if (_meBark != null) _meBark.AlbedoColor = _meBark.AlbedoColor with { A = 0.9f * (1 - Mathf.Clamp((k - 0.5f) / 0.45f, 0, 1)) };
            if (_meGrow < 0)
            {
                foreach (var mi in _me.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverlay = null;
                _meBark = null;
                _me.BodyScale = 1;
                _me.ProcessMode = Node.ProcessModeEnum.Pausable;
                _me.PlaceAt(ToBlitz(W(Trunk + outDir * 0.75f + Vector3.Up * 0.7f)));
                _meT = CloneLife;
                _me.State = 0;   // (99, posed from outside, kept its brain off for good: user 2026-12-24, copies who joined the player just stood there)
                // it gets the facility NPCs' own brain (user 2026-12-12: no walk animation, poor pathing): real routes,
                // doors, walk/run cycles; a confused Class-D with no fight in it and no keycard
                _me.MakeAutonomous(HumanRole.ClassD, _me.GlobalPosition, 0);
                _me.Aggression = 0;
                _me.CopyOfPlayer = _meOfPlayer; HookCopy();
                if (DistTo(Trunk) < 15) Say(_meOfPlayer ? "The thing tears itself free of the trunk and stumbles out onto the soil. It's wearing your face, and your jumpsuit, number and all. It looks around, confused, and starts to wander."
                                                        : $"The thing tears itself free of the trunk and stumbles out onto the soil. It's {_meName}, down to the clothes. It looks around, confused, and starts to wander.", 7);
                GD.Print($"[038] a {_meName} clone walks");
            }
            return;
        }
        if (_me == null || !CopyLives(ft)) return;
        _meT -= ft;
        if (_meT <= 0)
        {
            _me.InParty = false; _me.Die();
            if (_me.GlobalPosition.DistanceTo(Player.GlobalPosition) < 14) SayNear(_me, "Your copy sways, sweet-smelling, and folds up on the floor. It's gone soft all through, like old fruit.", 5);
            GD.Print("[038] the clone ferments and dies");
            _me = null; _meSave = null;
            return;
        }
        // the chamber has no waypoints of its own: once its brain gives up (idle, the door shut on it), it drifts
        // round the greenhouse, clear of the planter and the crate
        if (_me.GoalName == "Idle" && !_me.InParty && _me.State != 99 && InsideLocal(L(_me.GlobalPosition)) && (_meTurn -= ft) <= 0)
        {
            _meTurn = Rnd(70 * 4, 70 * 9);
            var spot = MeSpots[Rand(0, MeSpots.Length - 1)];
            if (L(_me.GlobalPosition).DistanceTo(spot) > 1.2f) _me.GoVia(W(spot));
        }
        if (Rand(0, 1800) == 0 && _me.GlobalPosition.DistanceTo(Player.GlobalPosition) < 10) SayNear(_me, $"{_me.DisplayName}: \"{Mumbles[Rand(0, Mumbles.Length - 1)]}\"", 4);
    }

    static readonly Vector3[] MeSpots = { new(-3.8f, 0, 2.4f), new(3.8f, 0, 2.4f), new(0, 0, 2.0f), new(-3.8f, 0, 6.6f), new(3.8f, 0, 6.6f), new(-3.8f, 0, 10.6f), new(0.5f, 0, 11.0f), new(-1.8f, 0, 3.6f) };

    static readonly string[] Mumbles = { "Where... is this my cell?", "I was just... I was just here.", "Why do you have my face?", "It smells like apples." };

    public override bool UseItem(ItemNode item)
    {
        if (!_clones.TryGetValue(item, out var made)) return false;
        // a cloned SCP item: 30 % when fresh, falling with age (half that after ten minutes)
        float ageMin = (Time.GetTicksMsec() - made) / 60000f;
        float p = 0.3f / (1 + ageMin / 10f);
        if (Rng.NextDouble() < p) { GD.Print($"[038] clone of {item.Data.Name} works (p {p:0.00})"); _clones.Remove(item); return false; }
        _clones.Remove(item);
        Inv.RemoveItem(item);
        Say($"The cloned {item.Data.Name} is soft and pulpy. It smells of apples, and it does nothing at all.", 5);
        GD.Print($"[038] clone of {item.Data.Name} fails (p {p:0.00})");
        return true;
    }

    public override string Describe() => $"buds {_buds.Count} cool {_cool / 70:0}s clones {_clones.Count} me {(_me != null ? $"{_meT / 70:0}s" : _meGrow >= 0 ? "growing" : "-")}";

    int _tst;
    public override void Test(string arg)
    {
        if (CopyTest(arg)) return;
        switch (arg)
        {
            case "me": _meGrow = 1; break;
            case "growshot":
                // a copy half grown out of the trunk, the camera on it (model check)
                GrowMe(null); _meGrow = MeGrowTicks * 0.45f;
                { var eye = W(Trunk + new Vector3(1.2f, 0, -2.4f)); var d = W(Trunk + new Vector3(0.25f, 0, -0.4f)) - eye;
                  Player.Teleport(eye, Mathf.Atan2(-d.X, -d.Z)); Player.PitchDeg = 5; } break;
            case "all":
                // every item in the game, present and future: used on the trunk from the inventory, its copy compared with it
                if (_tst++ == 0)
                {
                    Player.Teleport(W(Trunk + new Vector3(0, 0.7f, -1.2f)), Mathf.DegToRad(RootYawDeg + 180));
                    int ok = 0, bad = 0;
                    foreach (var t in ScpcbD.Sim.Items.ItemTemplates.All.ToArray())
                        try
                        {
                            var a = Item(t.Name, t.TempName, Trunk + new Vector3(3, 0.5f, -3)); a.Data.State = 37; a.Data.State2 = 12; a.Data.R = 90; a.Data.Name = t.Name + " *";
                            Inv.PickItem(a); _cool = 0; int n = _buds.Count;
                            if (t.TempName.StartsWith("hazmatsuit")) Press(a, true); else { var u = A.UseAt(a, W(Trunk + new Vector3(0, 1, 0))); if (_buds.Count == n) throw new System.Exception("not taken: " + u); }
                            var b = _buds[^1]; _buds.Remove(b); b.Node.QueueFree();
                            var c = Copy(b, Trunk + new Vector3(3, 0.5f, -3)); bool box = a.Data.InvSlots > 0 || t.TempName == "box068";
                            if (c.Data.Template != a.Data.Template || c.Data.Name != a.Data.Name || c.Data.State != (box ? 0 : a.Data.State) || c.Data.State2 != 12 || c.Data.R != 90 || c.Data.InvSlots != a.Data.InvSlots || c.Model == null) throw new System.Exception($"differs: {c.Data.Name} {c.Data.TempName} {c.Data.State}");
                            Inv.PickItem(c); if (!Inv.Slots.Contains(c) && !t.TempName.Contains("vest") && !t.TempName.StartsWith("hazmat")) throw new System.Exception("can't be picked up");
                            ok++; Inv.RemoveItem(a); Inv.RemoveItem(c); Facility.RemoveItem(a); Facility.RemoveItem(c);
                        }
                        catch (System.Exception e) { bad++; GD.Print($"[cross] 038 all: {t.Name} ({t.TempName}) FAILED {e.Message}"); foreach (var s in Inv.Slots.ToArray()) if (s != null) Inv.RemoveItem(s); }
                    GD.Print($"[cross] 038 all: {ok} items copied, {bad} failed");
                }
                break;
            case "bud": foreach (var b in _buds) b.T = BudTicks; break;
            case "drop":
                // stand beside the trunk and drop the first thing held: it should bud as if pressed
                { var eye = W(Trunk + new Vector3(0, 0, -1.0f)); var d = W(Trunk) - eye; Player.Teleport(eye, Mathf.Atan2(-d.X, -d.Z)); Player.PitchDeg = 40; }
                if (Inv.Slots.FirstOrDefault(i => i != null) is { } drop) { _cool = 0; Inv.DropItem(drop); GD.Print($"[038] test: dropped {drop.Data.Name}"); }
                break;
            case "budshot":
                // three buds at near full size, the camera on the canopy (model check)
                foreach (var held in Inv.Slots.Where(i => i != null).Take(3).ToList()) { _cool = 0; Press(held!, false); }
                foreach (var b in _buds) b.T = BudTicks * 0.95f;
                { var eye = W(Trunk + new Vector3(0, 0, -3.2f)); var d = W(Trunk) - eye;
                  Player.Teleport(eye, Mathf.Atan2(-d.X, -d.Z)); Player.PitchDeg = -30; } break;
            case "clone500":
                var it = Item("SCP-500-01", "scp500", Trunk + new Vector3(1, 0.6f, -1.5f));
                _clones[it] = Time.GetTicksMsec();
                break;
        }
    }

    const string DocText = @"Item #: SCP-038

Object Class: Safe

Special Containment Procedures: SCP-038 is kept in Greenhouse 38 under a standard lighting and misting schedule. Personnel approaching within 2 m of SCP-038 must wear hazmat suits. Cloning tests require Level 2 approval; cloning of anomalous objects requires Level 4 approval and is discouraged (see log).

Description: SCP-038 is an apple tree (Malus domestica) approximately 4 m tall. Any object pressed against its bark is reproduced as a growth on its branches over approximately fifteen seconds; the growth then detaches as a copy of the object. Mundane objects are reproduced exactly. Copies of anomalous objects are unreliable and degrade over time.

Living tissue in contact with the bark is also reproduced. Copies of persons are confused, short-lived, and smell strongly of fermenting fruit.

The partial clone of SCP-173 produced in Test 038-17 is retained in the greenhouse for study. It is harmless.";

    const string LogText = @"038 CLONING LOG

Test 3: AA battery. Copy identical, holds full charge.
Test 8: Level 3 keycard. Copy opens Level 3 doors. (Security has been informed. Security is unhappy.)
Test 12: SCP-500 pill. Three copies. One cured a test subject's pneumonia. Two dissolved into sugary pulp in the subject's mouth. The working copy was the freshest.
Test 17: SCP-173 (fragment, under full containment protocol). Produced a partial copy: head, one arm, part of the torso. It moves when unobserved. It cannot go anywhere. We have put it in a crate.
Test 21: Researcher ███ touched the bark without gloves. Copy of researcher emerged after 5 s, asked for its mother, and died of what the autopsy calls ""fermentation"" four minutes later.

ONE CLONE EVERY THREE MINUTES. The tree needs to rest.";
}
