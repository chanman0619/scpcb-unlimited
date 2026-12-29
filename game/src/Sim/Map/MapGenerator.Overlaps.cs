using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>One overlap the full scan found: what kind, the two things, and the annex module to move (if any).</summary>
public sealed record MapOverlap(string Kind, string A, string B, (int x, int y)? Module);

/// <summary>
/// The whole-map overlap scan (user 2026-12-11: "make sure the map gen has something built in that detects room
/// overlaps and corrects it by adding halls or additional branches"). The older pass only looked at an annex
/// module's floor against CB's surface rooms; this one checks every pair that can collide:
///  - module floor vs CB room, module vs module, module vs annex hallway, hallway vs CB room;
///  - CB room vs CB room (CB's own PreventRoomOverlap should leave none; reported, never moved);
///  - the sets modules build far below their floors (SCP-002's apartment, 004's void, 024's studio, 026's
///    dream: AnnexSpec.RealmMin/Max) against each other and against CB rooms that reach that deep.
/// CompensateAnnex moves each module caught in one to free space reached by new hallway cells (a longer chain
/// when the short search fails), then GenerateLayout's retry scores whatever is left.
/// </summary>
public sealed partial class MapGenerator
{
    /// <summary>A room template's drawn triangles in raw rmesh units (set by Facility): the floor-plan test uses
    /// them to tell rooms that really run into each other from ones whose bounding boxes merely cross.</summary>
    public Func<RoomTemplate, IReadOnlyList<(Vector3, Vector3, Vector3)>?>? TemplateTris;
    readonly Dictionary<(string, int), HashSet<(int, int)>> _floorCache = new();
    /// <summary>Floor-plan grid: 0.25 Blitz units (0.5 m) per cell.</summary>
    const float FloorCell = 0.25f;

    /// <summary>The cells a room's floor and ceiling cover on its main level (-3..8 m), in world grid cells.</summary>
    HashSet<(int, int)>? FloorCells(RoomInstance r)
    {
        if (TemplateTris == null) return null;
        int ang = ((RoundInt(r.Angle) % 360) + 360) % 360;
        if (!_floorCache.TryGetValue((r.Template.Name, ang), out var local))
        {
            local = new HashSet<(int, int)>();
            if (TemplateTris(r.Template) is { } tris)
                foreach (var (a0, b0, c0) in tris)
                {
                    var a = TFormVector(a0, ang); var b = TFormVector(b0, ang); var c = TFormVector(c0, ang);
                    var n = Vector3.Cross(b - a, c - a);
                    if (n.Length() < 1e-6f || MathF.Abs(n.Y) / n.Length() < 0.7f) continue;
                    if (MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) < -1.5f || MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) > 4f) continue;
                    float x0 = MathF.Min(a.X, MathF.Min(b.X, c.X)), x1 = MathF.Max(a.X, MathF.Max(b.X, c.X));
                    float z0 = MathF.Min(a.Z, MathF.Min(b.Z, c.Z)), z1 = MathF.Max(a.Z, MathF.Max(b.Z, c.Z));
                    for (int i = (int)MathF.Floor(x0 / FloorCell); i <= (int)MathF.Floor(x1 / FloorCell); i++)
                        for (int k = (int)MathF.Floor(z0 / FloorCell); k <= (int)MathF.Floor(z1 / FloorCell); k++)
                        {
                            float px = (i + 0.5f) * FloorCell, pz = (k + 0.5f) * FloorCell;
                            if (InTri(px, pz, a, b, c)) local.Add((i, k));
                        }
                }
            _floorCache[(r.Template.Name, ang)] = local;
        }
        int ox = RoundInt(r.X / FloorCell), oz = RoundInt(r.Z / FloorCell);
        return local.Select(q => (q.Item1 + ox, q.Item2 + oz)).ToHashSet();
    }

    static bool InTri(float px, float pz, Vector3 a, Vector3 b, Vector3 c)
    {
        float d1 = (px - b.X) * (a.Z - b.Z) - (a.X - b.X) * (pz - b.Z);
        float d2 = (px - c.X) * (b.Z - c.Z) - (b.X - c.X) * (pz - c.Z);
        float d3 = (px - a.X) * (c.Z - a.Z) - (c.X - a.X) * (pz - a.Z);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    /// <summary>Floor area two rooms share, in square metres (0 when either has no floor plan).</summary>
    float SharedFloorM2(RoomInstance a, RoomInstance b)
    {
        if (FloorCells(a) is not { } fa || FloorCells(b) is not { } fb) return float.NaN;
        int n = fa.Count < fb.Count ? fa.Count(fb.Contains) : fb.Count(fa.Contains);
        return n * (FloorCell * 2) * (FloorCell * 2);
    }
    /// <summary>Shared floor this large is two rooms inside each other, not frames touching.</summary>
    const float MinSharedM2 = 3f;

    /// <summary>Overlaps the scan found and CompensateAnnex cleared by moving a module.</summary>
    public int OverlapsFixed;

    /// <summary>A module's below-ground set as a Blitz-unit box, placed as the module is (local x along the
    /// side direction p, z along d from the cell edge; metres are 2 Blitz units).</summary>
    static (Vector3 mn, Vector3 mx)? RealmBox(int cx, int cy, int dx, int dy, AnnexSpec s)
    {
        if (s.RealmMin is not { } a || s.RealmMax is not { } b) return null;
        var d = new Vector2(dx, dy); var p = new Vector2(-dy, dx);
        var edge = new Vector2(cx * 8, cy * 8) - d * 4f;
        Vector2 mn = new(float.MaxValue), mx = new(float.MinValue);
        foreach (var x in new[] { a.X, b.X })
            foreach (var z in new[] { a.Z, b.Z })
            {
                var q = edge + p * (x * 0.5f) + d * (z * 0.5f);
                mn = Vector2.Min(mn, q); mx = Vector2.Max(mx, q);
            }
        return (new Vector3(mn.X, a.Y * 0.5f, mn.Y), new Vector3(mx.X, b.Y * 0.5f, mx.Y));
    }

    /// <summary>Overlaps shallower than this are faces touching (rounding), not rooms inside each other.</summary>
    const float MinDepthM = 0.1f;
    static bool Deep((Vector2, Vector2) a, (Vector2, Vector2) b) => Hit(a, b) && Depth2(a, b) > MinDepthM;
    static bool Hit3((Vector3 mn, Vector3 mx) a, (Vector3 mn, Vector3 mx) b) =>
        a.mn.X < b.mx.X && a.mx.X > b.mn.X && a.mn.Y < b.mx.Y && a.mx.Y > b.mn.Y && a.mn.Z < b.mx.Z && a.mx.Z > b.mn.Z;

    List<(Vector2, Vector2)> HallRectsAt((int x, int y) c, HallCell h)
    {
        var arms = new List<(int, int)>(h.Links);
        if (h.Entry is { } e) arms.Add(e);
        foreach (var d in Dirs4)
            if (_annexAt.TryGetValue((c.x + d.Item1, c.y + d.Item2), out var am) && (am.dx, am.dy) == d) arms.Add(d);
        return HallRects(c.x, c.y, h.Hub, arms);
    }

    /// <summary>How far two boxes run into each other (the smaller of the two in-plane overlaps), in metres.</summary>
    static float Depth2((Vector2 mn, Vector2 mx) a, (Vector2 mn, Vector2 mx) b) =>
        Math.Min(Math.Min(a.mx.X, b.mx.X) - Math.Max(a.mn.X, b.mn.X), Math.Min(a.mx.Y, b.mx.Y) - Math.Max(a.mn.Y, b.mn.Y)) * 2;
    static string Depth((Vector2, Vector2) a, (Vector2, Vector2) b) => Depth(Depth2(a, b));
    static string Depth(float m) => $" by {m:0.00} m";
    static string Label(RoomInstance r) => $"{r.Template.Name}({r.GridX},{r.GridY})";

    /// <summary>CB's own rooms that take part in overlap checks.</summary>
    List<RoomInstance> CbRooms() => _map.Rooms.Where(r => !IsAnnex(r.Template) && !r.Template.DisableOverlapCheck && r.MaxX - r.MinX > 0.01f).ToList();

    /// <summary>True when a module put here would clear every other module's realm and every CB room's 3D box.</summary>
    bool RealmClear(AnnexSpec s, int cx, int cy, int dx, int dy, (int, int)? ignore)
    {
        if (RealmBox(cx, cy, dx, dy, s) is not { } me) return true;
        foreach (var (c, a) in _annexAt)
            if (c != ignore && c != (cx, cy) && RealmBox(c.Item1, c.Item2, a.dx, a.dy, a.spec) is { } other && Hit3(me, other)) return false;
        foreach (var r in CbRooms())
            if (Hit3(me, (new Vector3(r.MinX, r.Y + r.MinY, r.MinZ), new Vector3(r.MaxX, r.Y + r.MaxY, r.MaxZ)))) return false;
        return true;
    }

    /// <summary>Every overlap on the map now (see the class summary).</summary>
    public List<MapOverlap> MapOverlaps()
    {
        var list = new List<MapOverlap>();
        var cb = CbRooms();
        var surface = cb.Where(r => r.Y == 0).ToList();
        (Vector2, Vector2) Box(RoomInstance r) => (new Vector2(r.MinX, r.MinZ), new Vector2(r.MaxX, r.MaxZ));
        string Mod((int, int) c) => $"SCP-{_annexAt[c].spec.Number}@({c.Item1},{c.Item2})";

        // CB vs CB (reported only: CB's own pass owns these)
        for (int i = 0; i < cb.Count; i++)
            for (int j = i + 1; j < cb.Count; j++)
                if (cb[i].Y == cb[j].Y && Overlaps(cb[i], cb[j]) && Deep(Box(cb[i]), Box(cb[j])))
                {
                    // the boxes cross: do the floors? (big irregular rooms' boxes take in a lot of empty space)
                    float shared = SharedFloorM2(cb[i], cb[j]);
                    if (float.IsNaN(shared) || shared >= MinSharedM2)
                        list.Add(new("room/room", Label(cb[i]), Label(cb[j]) + (float.IsNaN(shared) ? Depth(Box(cb[i]), Box(cb[j])) : $" sharing {shared:0.0} m2 of floor"), null));
                }

        var mods = _annexAt.OrderBy(k => k.Key.Item2).ThenBy(k => k.Key.Item1).ToList();
        var fps = mods.Select(m => AnnexFootprint(m.Key.Item1 * 8, m.Key.Item2 * 8, m.Value.dx, m.Value.dy, m.Value.spec)).ToList();
        for (int i = 0; i < mods.Count; i++)
        {
            foreach (var r in surface)
                if (Deep(fps[i], Box(r))) list.Add(new("module/room", Mod(mods[i].Key), Label(r), mods[i].Key));
            for (int j = i + 1; j < mods.Count; j++)
                if (Deep(fps[i], fps[j])) list.Add(new("module/module", Mod(mods[i].Key), Mod(mods[j].Key), mods[j].Key));
            foreach (var (hc, h) in _hallAt)
                if (HallRectsAt(hc, h).Any(r => Deep(r, fps[i]))) list.Add(new("module/hall", Mod(mods[i].Key), $"hall({hc.Item1},{hc.Item2})", mods[i].Key));
            if (RealmBox(mods[i].Key.Item1, mods[i].Key.Item2, mods[i].Value.dx, mods[i].Value.dy, mods[i].Value.spec) is { } ri)
            {
                for (int j = i + 1; j < mods.Count; j++)
                    if (RealmBox(mods[j].Key.Item1, mods[j].Key.Item2, mods[j].Value.dx, mods[j].Value.dy, mods[j].Value.spec) is { } rj && Hit3(ri, rj))
                        list.Add(new("realm/realm", Mod(mods[i].Key), Mod(mods[j].Key), mods[j].Key));
                foreach (var r in cb)
                    if (Hit3(ri, (new Vector3(r.MinX, r.Y + r.MinY, r.MinZ), new Vector3(r.MaxX, r.Y + r.MaxY, r.MaxZ))))
                        list.Add(new("realm/room", Mod(mods[i].Key), Label(r), mods[i].Key));
            }
        }
        foreach (var (hc, h) in _hallAt)
        {
            var rects = HallRectsAt(hc, h);
            if (surface.FirstOrDefault(r => rects.Any(hr => Deep(hr, Box(r)))) is { } hit)
                list.Add(new("hall/room", $"hall({hc.Item1},{hc.Item2})", Label(hit) + Depth(rects.Where(hr => Deep(hr, Box(hit))).Select(hr => Depth2(hr, Box(hit))).Max()), null));
        }
        return list;
    }

    /// <summary>Overlaps that count against a layout (CB's own room/room ones are CB's business).</summary>
    public int AnnexProblemCount() => MapOverlaps().Count(o => o.Kind != "room/room");

    // ---------------- CB room vs CB room: swap one away ----------------

    /// <summary>CB rooms the overlap fix moved (swapped with a same-shaped room of their zone), and clashes it
    /// could not clear (reported by --annex-mapcheck).</summary>
    public int RoomsSwapped, RoomClashesLeft;

    bool Movable(RoomInstance r) => !IsAnnex(r.Template) && !Pinned(r) && !r.Template.DisableOverlapCheck && r.Y == 0
        && r.MaxX - r.MinX > 0.01f && !_fixedName.ContainsKey((r.GridX, r.GridY)) && r.Template.Name is not ("gateaentrance" or "exit1" or "173");

    /// <summary>The most floor r shares with anything: another CB room, an annex module or an annex hallway.</summary>
    float Clash(RoomInstance r)
    {
        float worst = 0;
        foreach (var o in CbRooms())
            if (o != r && o.Y == r.Y && Overlaps(r, o))
            {
                float sh = SharedFloorM2(r, o);
                if (!float.IsNaN(sh)) worst = MathF.Max(worst, sh);
            }
        if (FloorCells(r) is { } cells && cells.Count > 0)
        {
            var rects = new List<(Vector2 mn, Vector2 mx)>();
            foreach (var (c, a) in _annexAt) rects.Add(AnnexFootprint(c.Item1 * 8, c.Item2 * 8, a.dx, a.dy, a.spec));
            foreach (var (c, h) in _hallAt) rects.AddRange(HallRectsAt(c, h));
            var rb = (new Vector2(r.MinX, r.MinZ), new Vector2(r.MaxX, r.MaxZ));
            foreach (var rc in rects)
            {
                if (!Hit(rc, rb)) continue;
                int n = cells.Count(q => { float px = (q.Item1 + 0.5f) * FloorCell, pz = (q.Item2 + 0.5f) * FloorCell; return px > rc.mn.X && px < rc.mx.X && pz > rc.mn.Y && pz < rc.mx.Y; });
                worst = MathF.Max(worst, n * (FloorCell * 2) * (FloorCell * 2));
            }
        }
        return worst;
    }

    void Swap(RoomInstance a, RoomInstance b)
    {
        (int ax, int ay, int bx, int by) = (a.GridX, a.GridY, b.GridX, b.GridY);
        (a.X, b.X) = (b.X, a.X); (a.Z, b.Z) = (b.Z, a.Z); (a.Angle, b.Angle) = (b.Angle, a.Angle); (a.Region, b.Region) = (b.Region, a.Region);
        CalculateRoomExtents(a); CalculateRoomExtents(b);
        bool In(int x, int y) => x >= 0 && y >= 0 && x < _map.Names.GetLength(0) && y < _map.Names.GetLength(1);
        if (In(ax, ay) && In(bx, by)) (_map.Names[ax, ay], _map.Names[bx, by]) = (_map.Names[bx, by], _map.Names[ax, ay]);
    }

    /// <summary>Layout 5: SCP-106's chamber and the office in front of it are pinned, so the overlap passes can't part
    /// them; if the chamber clashes with something (an annex module beside it), the pair moves together: to another
    /// dead end of the zone whose way out is a straight room, swapping places with those two.</summary>
    void MovePair106()
    {
        var r106 = _map.Rooms.FirstOrDefault(r => r.Template.Name == "room106" && r.Y == 0);
        var off = _map.Rooms.FirstOrDefault(r => r.Template.Name == StorageRoomSpecs.Office106);
        // judged as the map check judges (a module touching the chamber corner to corner counts there, not in Clash)
        string Key(RoomInstance r) => $"{r.Template.Name}({r.GridX},{r.GridY})";
        bool Bad(params RoomInstance[] rs)
        {
            if (rs.Any(r => Clash(r) >= MinSharedM2)) return true;
            var keys = rs.Select(Key).ToHashSet();
            return MapOverlaps().Any(o => o.Kind != "room/room" && (keys.Contains(o.A) || keys.Contains(o.B)));
        }
        if (r106 == null || off == null || !Bad(r106, off)) return;
        var at = new Dictionary<(int, int), RoomInstance>();
        foreach (var r in _map.Rooms) if (r.Y == 0 && !IsAnnex(r.Template)) at[(r.GridX, r.GridY)] = r;
        bool Free(RoomInstance r) => !IsAnnex(r.Template) && !IsCheckpointOrStart(r) && !r.Extra.ContainsKey("gate") && !_fixedName.ContainsKey((r.GridX, r.GridY))
            && !StorageRoomSpecs.IsShz(r.Template.Name) && !TramHubSpecs.Is(r.Template.Name) && r.Template.Name != HallName;
        foreach (var r1 in _map.Rooms.Where(r => r != r106 && r.Y == 0 && r.Zone == r106.Zone && r.Template.Shape == RoomShape.Room1 && Free(r)
                     && r.Region >= 0 && r.Region < _regions.Count && _regions[r.Region].Kind != KindShz)
                     .Where(r => LayoutVersion < 12 || Clear106(r.GridX, r.GridY))
                     .OrderBy(r => MathF.Abs(r.X - r106.X) + MathF.Abs(r.Z - r106.Z)).Take(40).ToList())
        {
            if (FrontOf(r1.GridX, r1.GridY) is not { } f || !at.TryGetValue(f, out var r2) || r2 == off || r2.Template.Shape != RoomShape.Room2 || !Free(r2)) continue;
            Swap(r106, r1); Swap(off, r2);
            if (!Bad(r106, off, r1, r2)) return;
            Swap(off, r2); Swap(r106, r1);
        }
    }

    /// <summary>Moves r somewhere it clashes with nothing: a half turn first (a straight corridor room), then a
    /// swap with a same-shaped room of its zone (its own region first, then the nearest), as CB's
    /// PreventRoomOverlap does but judged by real floor plans, so it finds swaps CB's box test refuses.</summary>
    bool Resolve(RoomInstance r)
    {
        if (r.Template.Shape == RoomShape.Room2)
        {
            r.Angle += 180; CalculateRoomExtents(r);
            if (Clash(r) < MinSharedM2) return true;
            r.Angle -= 180; CalculateRoomExtents(r);
        }
        var cands = _map.Rooms.Where(o => o != r && Movable(o) && o.Template.Shape == r.Template.Shape && o.Zone == r.Zone)
            .OrderBy(o => o.Region == r.Region ? 0 : 1).ThenBy(o => MathF.Abs(o.X - r.X) + MathF.Abs(o.Z - r.Z)).ToList();
        foreach (var o in cands)
        {
            Swap(r, o);
            if (Clash(r) < MinSharedM2 && Clash(o) < MinSharedM2) return true;
            Swap(r, o);
        }
        return false;
    }

    /// <summary>Layout 8: an SCP's room that still runs into a CB room and found nowhere to go (CompensateAnnex): the CB room
    /// trades places with a same-shaped one of its zone instead. SCP-079's stairwell reaches into the cell beside it, which
    /// some SCP took on every try: 96 tries, near two minutes of loading, and the overlap still there (1 seed in 36).</summary>
    void MoveRoomsOffAnnex()
    {
        string Key(RoomInstance r) => $"{r.Template.Name}({r.GridX},{r.GridY})";
        var left = MapOverlaps().Where(o => o.Kind == "module/room").ToList();
        if (left.Count == 0) return;
        int Kind(RoomInstance r) => r.Region >= 0 && r.Region < _regions.Count ? _regions[r.Region].Kind : -1;
        foreach (var name in left.Select(o => o.B).Distinct())
        {
            var r = _map.Rooms.FirstOrDefault(q => q.Y == 0 && Key(q) == name);
            if (r == null || !Movable(r) || Kind(r) < 0) continue;
            int before = AnnexProblemCount();
            foreach (var o in _map.Rooms.Where(q => q != r && Movable(q) && q.Template.Shape == r.Template.Shape && q.Zone == r.Zone && Kind(q) == Kind(r))
                         .OrderBy(q => q.Region == r.Region ? 0 : 1).ThenBy(q => MathF.Abs(q.X - r.X) + MathF.Abs(q.Z - r.Z)).Take(30).ToList())
            {
                Swap(r, o);
                if (Clash(r) < MinSharedM2 && Clash(o) < MinSharedM2 && AnnexProblemCount() < before) { RoomsSwapped++; break; }
                Swap(r, o);
            }
        }
    }

    /// <summary>Runs after CompensateAnnex, before doors: every CB room pair whose floors run into each other has
    /// one of the two moved away (the movable one; checkpoints, the start room and gates stay).</summary>
    void FixRoomOverlaps()
    {
        if (TemplateTris == null) return;
        if (Office106Placed) MovePair106();
        var cb = CbRooms().Where(r => r.Y == 0).ToList();
        for (int i = 0; i < cb.Count; i++)
            for (int j = i + 1; j < cb.Count; j++)
            {
                var a = cb[i]; var b = cb[j];
                if (!Overlaps(a, b) || !(SharedFloorM2(a, b) >= MinSharedM2)) continue;
                bool done = false;
                foreach (var r in new[] { b, a })
                    if (Movable(r) && Resolve(r)) { RoomsSwapped++; done = true; break; }
                if (!done) RoomClashesLeft++;
            }
        if (LayoutVersion >= 8) MoveRoomsOffAnnex();
        BringHome();
    }
}
