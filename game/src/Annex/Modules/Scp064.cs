using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-064 "Flawed von Neumann Structure" (HK-016). Brought on site by the user's redesign (2026-12-14): Heavy Containment,
/// a silica-sand growth bay behind an observation window. The brick structure grows only inside its own chamber
/// (accelerated here), and given enough time it walls off the chamber door.
/// User rules: anyone it encloses has 30 s to break free or suffocates; fists and bullets don't harm the bricks; an SCP
/// item that lets you escape - SCP-063's brush - does (held click on a brick: that brick and the column above it go to
/// dust). Kept from the article (unconfirmed): the original brick at the north, lowest corner; pulling it crumbles the whole
/// structure, and it stays down until the brick is set back.
/// Grid: 0.5 m cells, 0.31 m courses, up to 8 courses (2.48 m: the door's height). One MultiMesh draws every brick.
/// </summary>
public sealed class Scp064 : AnnexModule
{
    public override string Number => "064";
    public override string Title => "Flawed von Neumann Structure";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 10f;
    public override float Depth => 12f;
    public override int EntranceKey => 3;   // the article: location classified below Level 3

    const float H = 3.4f, ChamberZ = 3.6f, Cell = 0.5f, Course = 0.31f, DoorX = 3.0f;
    const int NX = 19, NZ = 16, NY = 8;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    readonly bool[,,] _on = new bool[NX, NZ, NY];
    readonly Dictionary<(int, int, int), StaticBody3D> _bodies = new();
    readonly List<(int x, int z, int y)> _cells = new();
    MultiMeshInstance3D _mm = null!;
    bool _dirty = true, _pulled, _sealed;
    float _growT, _trapT = -1, _punchT;
    DoorNode? _bayDoor;
    bool _woken;   // growth only starts once the bay door has been opened (user 2026-12-14)
    int _scanFrom;
    Node3D _original = null!;
    (int, int, int) _origin;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(3.0f, 0, ChamberZ + 1.0f), new Vector3(-2.5f, 0.7f, 10.5f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the observation corridor: window, desk, logs
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(0.95f, 0.96f, 1f), 0.7f, 6);
        Partition(new Vector3(-hw, 0, ChamberZ), new Vector3(hw, 0, ChamberZ), H, wall,
            new AnnexKit.Hole(hw - 3.6f, 4.0f, 1.0f, 1.3f, true), new AnnexKit.Hole(hw + DoorX - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _bayDoor = Door(new Vector3(DoorX, 0, ChamberZ), 0, 3);
        Model("desk", new Vector3(-2.0f, 0, ChamberZ - 0.75f), 0, true);
        Doc("Document SCP-064", DocText, new Vector3(-2.3f, 0.79f, ChamberZ - 0.7f));
        Doc("Growth Log 064-B", GrowthLog, new Vector3(-1.7f, 0.79f, ChamberZ - 0.8f));
        WallMount(Kit.Plate("SCP-064 GROWTH BAY\nDO NOT ENTER WHILE ACTIVE\nCHECK THE DOOR IS CLEAR", new Vector3(DoorX - 1.55f, 1.65f, ChamberZ - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution), "064 warning");
        // ---- the growth bay: sand floor, floodlights
        Kit.Box(new Vector3(0, 0.01f, (ChamberZ + Depth) / 2 + WallT / 2), new Vector3(Width - 0.1f, 0.02f, Depth - ChamberZ - WallT - 0.1f), AnnexKit.Mat("gravel.jpg"), 3f, false);
        Kit.Light(new Vector3(-2, H - 0.2f, 7.5f), new Color(1f, 0.95f, 0.85f), 0.9f, 8);
        Kit.Light(new Vector3(2.5f, H - 0.2f, 9.5f), new Color(1f, 0.95f, 0.85f), 0.7f, 7);
        // the bricks: one multimesh, up to every cell
        // brick-and-mortar laid across world space (triplanar), so neighbouring cells read as one stretch of brickwork
        // rather than separate blocks; the texture is 5 bricks (21 cm) by 14 courses (7 cm)
        var brick = new BoxMesh { Size = new Vector3(Cell - 0.004f, Course - 0.004f, Cell - 0.004f) };
        var bm = AnnexMesh.Tex("brick064.png", 1f, 1f, 0, new Color(0.92f, 0.9f, 0.88f));
        bm = (StandardMaterial3D)bm.Duplicate();
        bm.Uv1Triplanar = true; bm.Uv1WorldTriplanar = true;
        bm.Uv1Scale = new Vector3(1 / 1.05f, 1 / 0.98f, 1 / 1.05f);
        brick.Material = bm;
        _mm = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = brick, InstanceCount = NX * NZ * NY, VisibleInstanceCount = 0 } };
        Root.AddChild(_mm);
        // the original brick: north (far) corner, lowest course, a pale chalk ring round it
        _origin = (0, NZ - 1, 0);
        _original = Kit.Box(CellCenter(0, NZ - 1, 0), new Vector3(Cell - 0.01f, Course - 0.01f, Cell - 0.01f), AnnexMesh.Tex("brick064.png", 0.3f, 1f, 0, new Color(1f, 0.9f, 0.8f)), 1f, false);
        Kit.Cylinder(CellCenter(0, NZ - 1, 0) with { Y = 0.024f }, 0.42f, 0.004f, AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.88f), 1f), false);
        Click(CellCenter(0, NZ - 1, 0) + new Vector3(0.26f, 0, -0.26f), 1.6f, PullOriginal, () => !_pulled);
        // the breach: it's had the run of its bay for a while (an L-shaped spread from the corner)
        Add(0, NZ - 1, 0);
        var rng = new System.Random(64);
        for (int i = 0; i < 170; i++) GrowOnce(rng, false);
    }

    Vector3 CellCenter(int x, int z, int y) => new(-Width / 2 + Cell / 2 + 0.05f + x * Cell, Course / 2 + 0.02f + y * Course, ChamberZ + WallT / 2 + Cell / 2 + 0.05f + z * Cell);

    (int x, int z) CellOf(Vector3 local) => (Mathf.FloorToInt((local.X + Width / 2 - 0.05f) / Cell), Mathf.FloorToInt((local.Z - ChamberZ - WallT / 2 - 0.05f) / Cell));

    bool In(int x, int z, int y) => x >= 0 && x < NX && z >= 0 && z < NZ && y >= 0 && y < NY;

    void Add(int x, int z, int y)
    {
        if (!In(x, z, y) || _on[x, z, y]) return;
        _on[x, z, y] = true;
        _cells.Add((x, z, y));
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = CellCenter(x, z, y) };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Cell, Course, Cell) } });
        Root.AddChild(body);
        _bodies[(x, z, y)] = body;
        _dirty = true;
    }

    void Remove(int x, int z, int y)
    {
        if (!In(x, z, y) || !_on[x, z, y] || (x, z, y) == _origin) return;
        _on[x, z, y] = false;
        _cells.Remove((x, z, y));
        if (_bodies.Remove((x, z, y), out var b)) b.QueueFree();
        _dirty = true;
    }

    /// <summary>One new brick next to an existing one: up only on a full course below, toward the door (and round anyone
    /// standing in the bay) about half the time, never where a person stands.</summary>
    void GrowOnce(System.Random rng, bool live)
    {
        if (_cells.Count == 0 || _cells.Count >= NX * NZ * NY) return;
        var (dx, dz) = CellOf(new Vector3(DoorX, 0, ChamberZ + 0.3f));
        var pl = PlayerLocal; var (px, pz) = CellOf(pl);
        bool playerIn = live && InBay(pl);
        // a dozen random bricks first; when the bay is crowded and none of them has room, every brick (so the last
        // courses still fill: the doorway's top two never did)
        for (int tries = 0; tries < 12 + _cells.Count; tries++)
        {
            var c = tries < 12 ? _cells[rng.Next(_cells.Count)] : _cells[(tries - 12 + _scanFrom) % _cells.Count];
            (int, int, int)[] n = { (c.x + 1, c.z, c.y), (c.x - 1, c.z, c.y), (c.x, c.z + 1, c.y), (c.x, c.z - 1, c.y), (c.x, c.z, c.y + 1) };
            var cand = n.Where(t => In(t.Item1, t.Item2, t.Item3) && !_on[t.Item1, t.Item2, t.Item3] && (t.Item3 == 0 || _on[t.Item1, t.Item2, t.Item3 - 1])).ToList();
            if (!live) cand.RemoveAll(t => t.Item1 >= 10 && t.Item2 <= 4);   // the pre-grown part leaves the door clear
            if (playerIn) cand.RemoveAll(t => t.Item1 == px && t.Item2 == pz);
            if (cand.Count == 0) continue;
            (int, int, int) pick;
            if (rng.NextDouble() < 0.5)
            {
                // toward the door, or toward the person in the bay
                int gx = playerIn ? px : dx, gz = playerIn ? pz : dz;
                pick = cand.OrderBy(t => Mathf.Abs(t.Item1 - gx) + Mathf.Abs(t.Item2 - gz) - t.Item3 * 0.3f).First();
            }
            else pick = cand[rng.Next(cand.Count)];
            Add(pick.Item1, pick.Item2, pick.Item3);
            if (tries >= 12) _scanFrom = (tries - 12 + _scanFrom) % _cells.Count;
            return;
        }
    }

    bool InBay(Vector3 l) => l.Z > ChamberZ + WallT / 2 && l.Z < Depth && Mathf.Abs(l.X) < Width / 2;

    void Rebuild()
    {
        _dirty = false;
        var mm = _mm.Multimesh;
        int i = 0;
        foreach (var (x, z, y) in _cells)
        {
            // every other course offset a little, like laid brick
            var p = CellCenter(x, z, y) + new Vector3(0, 0, 0);
            mm.SetInstanceTransform(i++, new Transform3D(Basis.Identity, p));
        }
        mm.VisibleInstanceCount = i;
        // the door bricked over: the doorway cells full to the top
        var (dx, _) = CellOf(new Vector3(DoorX, 0, 0));
        bool full = true;
        for (int x = dx - 1; x <= dx + 1 && full; x++) for (int y = 0; y < NY; y++) if (!In(x, 0, y) || !_on[x, 0, y]) { full = false; break; }
        if (full && !_sealed) { _sealed = true; if (Log) GD.Print("[064] the bay door is walled off"); if (!PlayerInside) SayNear(W(new Vector3(DoorX, 1, ChamberZ)), "Behind the SCP-064 bay door, something settles with a grinding of brick on brick.", 4, 10); }
        else if (!full) _sealed = false;
    }

    /// <summary>Free floor cells reachable from the player's cell, through gaps two courses high: few = walled in.</summary>
    int Room(int px, int pz)
    {
        if (!In(px, pz, 0)) return 999;
        var seen = new HashSet<(int, int)> { (px, pz) };
        var q = new Queue<(int, int)>(); q.Enqueue((px, pz));
        while (q.Count > 0 && seen.Count < 20)
        {
            var (x, z) = q.Dequeue();
            foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
            {
                if (nz < 0) return 999;   // the doorway side: out of the bay
                if (nx < 0 || nx >= NX || nz >= NZ) continue;
                if (seen.Contains((nx, nz))) continue;
                // passable: no brick in the six lowest courses (1.86 m)
                bool open = true;
                for (int y = 0; y < 6; y++) if (_on[nx, nz, y]) { open = false; break; }
                if (!open) continue;
                seen.Add((nx, nz)); q.Enqueue((nx, nz));
            }
        }
        return seen.Count;
    }

    public override void Tick(float ft)
    {
        if (!_woken && _bayDoor != null && (_bayDoor.Open || _bayDoor.OpenState > 0)) _woken = true;
        if (_woken && !_pulled && !Annex.PhotoMode && (_growT += ft) >= 70 * 0.8f) { _growT = 0; GrowOnce(Rng, true); }
        if (_dirty) Rebuild();
        if (_punchT > 0) _punchT -= ft;
        // walled in?
        var pl = PlayerLocal;
        if (InBay(pl) && Player.KillTimer >= 0)
        {
            var (px, pz) = CellOf(pl);
            bool trapped = Room(px, pz) < 6;
            if (trapped && _trapT < 0)
            {
                _trapT = 70 * 30;
                Say("The bricks have closed round you. The air is already stale. 30 seconds - break out!", 6);
                if (Log) GD.Print("[064] player enclosed");
            }
            else if (!trapped && _trapT >= 0) { _trapT = -1; Say("You squeeze out through the gap, gulping air.", 4); }
            if (_trapT >= 0)
            {
                float before = _trapT;
                _trapT -= ft;
                if ((int)(before / 70) != (int)(_trapT / 70) && _trapT < 70 * 10) Say($"You can barely breathe... {Mathf.CeilToInt(_trapT / 70)}", 1.1f);
                Player.CameraShake = Mathf.Max(Player.CameraShake, 0.2f + (1 - _trapT / (70 * 30)) * 0.8f);
                if (_trapT <= 0) { _trapT = -1; Player.Kill("Suffocated inside a sealed enclosure of SCP-064."); }
            }
        }
        else if (_trapT >= 0) _trapT = -1;
    }

    (int x, int z, int y)? AimedBrick(float reach = 1.8f)
    {
        var cam = Player.Camera; var o = cam.GlobalPosition; var d = -cam.GlobalBasis.Z;
        using var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(o, o + d * reach, 1, new Godot.Collections.Array<Rid> { Player.GetRid() }));
        if (hit.Count == 0 || hit["collider"].AsGodotObject() is not StaticBody3D sb) return null;
        foreach (var kv in _bodies) if (kv.Value == sb) return kv.Key;
        return null;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (AimedBrick() is not { } b) return false;
        if (held.Data.TempName == "brush063")
        {
            // the brush goes through it: that brick and everything stacked on it
            for (int y = b.y; y < NY; y++) Remove(b.x, b.z, y);
            Sound("SFX\\General\\Hiss.ogg", CellCenter(b.x, b.z, b.y), 6, 1.6f);
            Say("You drag the bristles down the bricks. They sift away into grey dust, course after course.", 4);
            if (Log) GD.Print($"[064] brush broke column {b.x},{b.z}");
            return true;
        }
        if (held.Data.TempName.StartsWith("gun") || held.Data.TempName is "p90" or "usp" or "mp5k") return false;
        Say("You hammer at the brick with it. Not a mark - it's like hitting the bedrock.", 4);
        return true;
    }

    public override bool OnInput(InputEvent e)
    {
        // bare fists on the bricks
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && Inv.SelectedItem == null && _punchT <= 0 && PlayerInside && AimedBrick(1.2f) != null && !A.Ui.DialogOpen)
        {
            _punchT = 70 * 0.6f;
            Player.Injuries += 0.05f;
            Sound("SFX\\General\\Hit2.ogg", PlayerLocal + Vector3.Up, 4);
            Say(_trapT >= 0 ? "You pound the bricks until your knuckles split. They don't even crack." : "You punch the brick. Your knuckles split; the brick doesn't so much as chip.", 3);
            return true;
        }
        return false;
    }

    void PullOriginal()
    {
        _pulled = true;
        foreach (var c in _cells.ToList()) Remove(c.x, c.z, c.y);
        _original.Visible = false;
        _on[_origin.Item1, _origin.Item2, _origin.Item3] = false; _cells.Remove(_origin);
        if (_bodies.Remove(_origin, out var b)) b.QueueFree();
        _dirty = true;
        Inv.PickItem(Item("SCP-064 Original Brick", "brick064", PlayerLocal + Vector3.Up));
        Sound("SFX\\Room\\TunnelBurst.ogg", new Vector3(0, 1, 8), 16);
        Say("You work the old corner brick loose. With a long roar the whole structure slumps into heaps of crumbs and dust.", 6);
        if (Log) GD.Print("[064] original pulled: structure crumbled");
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "brick064") return false;
        if (!PlayerInside || PlayerLocal.DistanceTo(CellCenter(0, NZ - 1, 0)) > 2.2f) { Say("A light brown earthenware brick, a little heavier than it should be. It came from the far corner of SCP-064's bay.", 5); return true; }
        Inv.RemoveItem(item);
        _pulled = false; _original.Visible = true;
        Add(_origin.Item1, _origin.Item2, _origin.Item3);
        Say("You set the brick back in its corner. Within seconds a second brick has formed against it.", 5);
        return true;
    }

    public override string Describe() => $"bricks {_cells.Count} sealed {_sealed} pulled {_pulled} trap {(_trapT < 0 ? -1 : _trapT / 70):0.0}";

    public override void Test(string arg)
    {
        _woken = true;
        switch (arg)
        {
            case "seal": { var rng = new System.Random(1); for (int i = 0; i < 3000 && !_sealed; i++) { GrowOnce(rng, true); if (i % 50 == 0) Rebuild(); } Rebuild();
                var (ddx, _) = CellOf(new Vector3(DoorX, 0, 0));
                GD.Print($"[064] door cells x {ddx - 1}..{ddx + 1}: " + string.Join(" ", Enumerable.Range(ddx - 1, 3).Select(x => string.Concat(Enumerable.Range(0, NY).Select(y => In(x, 0, y) && _on[x, 0, y] ? '#' : '.')))) + $" player cell {CellOf(PlayerLocal)}");
                break; }
            case "trap":
                {
                    // the player stood in the bay, bricks round them
                    var at = CellCenter(9, 8, 0) with { Y = 0 };
                    Player.Teleport(W(at + Vector3.Up * 1.4f), Mathf.DegToRad(RootYawDeg + 180));
                    foreach (var (x, z) in new[] { (8, 8), (10, 8), (9, 7), (9, 9) }) for (int y = 0; y < 7; y++) { if (y > 0) Add(x, z, y - 1); Add(x, z, y); }
                    break;
                }
            case "brush":
                Test("trap");
                Root.GetTree().CreateTimer(3).Timeout += () => { for (int y = 0; y < NY; y++) Remove(9, 7, y); GD.Print($"[064] brushed out: {Describe()}"); };
                break;
            case "pull": PullOriginal(); break;
        }
        GD.Print($"[064] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-064

Object Class: Safe

Special Containment Procedures: SCP-064 is contained in a growth bay floored with silica sand. Staff are not to enter the bay while the structure is active, and are to check before leaving that the bay door has not been obstructed. Under no circumstances is anyone to remain inside an enclosed section of the structure. Fists, tools and small arms have no effect on it.

Description: SCP-064 is a structure of light brown earthenware bricks, each 20 x 6 x 10 cm, which grows by forming new bricks against existing ones, at an irregular but continuous rate. Since transfer to this facility the growth rate has risen sharply. Its growth follows a ""flawed"" plan: it encloses spaces and seals openings, but never completes a coherent building.

The structure appears to originate from a single brick in its north (lowest) corner. When that brick was removed during Test 064-03, the whole structure collapsed into fragments within seconds. Growth resumed only after the brick was replaced.";

    const string GrowthLog = @"Growth Log 064-B (excerpt)

Day 1: 31 courses in the north corner. Expected.
Day 4: spread along the east wall. Rate up 300%.
Day 6: the structure has started building toward the bay door. Toward the door, specifically - it ignored the open floor beside it.
Day 9: Junior Researcher █████ found walled into a 1 x 1 m cell in the middle of the bay. She had been taking soil samples for less than ten minutes. Recovered alive; just. The structure had grown round her and not toward anything else.

Note: nobody enters the bay alone. Nobody.";
}
