using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>One clash the final audit found: the two rooms and how much floor they share.</summary>
public sealed record AuditHit(RoomInstance A, RoomInstance B, float SharedM2)
{
    public override string ToString() =>
        $"{A.Template.Name}({A.GridX},{A.GridY}{(A.Y != 0 ? $",y{A.Y:0}" : "")}) x {B.Template.Name}({B.GridX},{B.GridY}{(B.Y != 0 ? $",y{B.Y:0}" : "")}) sharing {SharedM2:0.0} m2";
}

/// <summary>
/// The third overlap check (user 2026-12-18, after a room overlap on seed ewz8miow21s6: "we need to have something in
/// map gen that triple checks for overlapping rooms"). The map is checked three times:
///  1. CB's PreventRoomOverlap (bounding boxes, CB rooms only);
///  2. MapOverlaps / CompensateAnnex / FixRoomOverlaps (floor plans; annex modules, halls, CB rooms);
///  3. this audit. It is built to share nothing with the two passes' blind spots: EVERY room in the layout takes part
///     (rooms marked disableoverlapcheck such as room3storage, room049, room966, exit1, the tram hub cells, the
///     intro room, storage rooms, annex modules and halls), at every height (each floor triangle is bucketed by its
///     world height, so a room's lower level is checked as well as its main floor).
/// Clashes it finds are swapped away where a movable room is involved (layout 4+); anything left counts against the
/// layout in Facility.GenerateLayout, which then tries the next salt.
/// </summary>
public sealed partial class MapGenerator
{
    /// <summary>Audit raster: 0.5 m cells, floors bucketed by world height in 2.5 m bands.</summary>
    const float AuditBand = 1.25f;
    readonly Dictionary<(string, int), List<(int i, int k, int band)>> _auditLocal = new();

    /// <summary>The audit's floor cells of one room in world space: (x cell, z cell, height band).</summary>
    HashSet<(int, int, int)> AuditCells(RoomInstance r)
    {
        var set = new HashSet<(int, int, int)>();
        // annex modules and halls have no mesh here: their footprint box at their floor height
        if (IsAnnex(r.Template))
        {
            if (r.MaxX - r.MinX < 0.01f) return set;
            int band = (int)MathF.Floor((r.Y + 0.01f) / AuditBand);
            for (int i = (int)MathF.Floor(r.MinX / FloorCell); i <= (int)MathF.Floor(r.MaxX / FloorCell); i++)
                for (int k = (int)MathF.Floor(r.MinZ / FloorCell); k <= (int)MathF.Floor(r.MaxZ / FloorCell); k++)
                {
                    float px = (i + 0.5f) * FloorCell, pz = (k + 0.5f) * FloorCell;
                    if (px > r.MinX && px < r.MaxX && pz > r.MinZ && pz < r.MaxZ) set.Add((i, k, band));
                }
            return set;
        }
        int ang = ((RoundInt(r.Angle) % 360) + 360) % 360;
        if (!_auditLocal.TryGetValue((r.Template.Name, ang), out var local))
        {
            local = new List<(int, int, int)>();
            var seen = new HashSet<(int, int, int)>();
            if (TemplateTris?.Invoke(r.Template) is { } tris)
                foreach (var (a0, b0, c0) in tris)
                {
                    var a = TFormVector(a0, ang); var b = TFormVector(b0, ang); var c = TFormVector(c0, ang);
                    var n = Vector3.Cross(b - a, c - a);
                    if (n.Length() < 1e-6f || MathF.Abs(n.Y) / n.Length() < 0.7f) continue;   // floors and ceilings only
                    // band from the triangle's local height (the room's own Y is added per instance below)
                    int band = (int)MathF.Floor(((a.Y + b.Y + c.Y) / 3f + 0.01f) / AuditBand);
                    float x0 = MathF.Min(a.X, MathF.Min(b.X, c.X)), x1 = MathF.Max(a.X, MathF.Max(b.X, c.X));
                    float z0 = MathF.Min(a.Z, MathF.Min(b.Z, c.Z)), z1 = MathF.Max(a.Z, MathF.Max(b.Z, c.Z));
                    for (int i = (int)MathF.Floor(x0 / FloorCell); i <= (int)MathF.Floor(x1 / FloorCell); i++)
                        for (int k = (int)MathF.Floor(z0 / FloorCell); k <= (int)MathF.Floor(z1 / FloorCell); k++)
                        {
                            float px = (i + 0.5f) * FloorCell, pz = (k + 0.5f) * FloorCell;
                            if (InTri(px, pz, a, b, c) && seen.Add((i, k, band))) local.Add((i, k, band));
                        }
                }
            _auditLocal[(r.Template.Name, ang)] = local;
        }
        int ox = RoundInt(r.X / FloorCell), oz = RoundInt(r.Z / FloorCell), ob = (int)MathF.Round(r.Y / AuditBand);
        foreach (var (i, k, band) in local) set.Add((i + ox, k + oz, band + ob));
        return set;
    }

    /// <summary>Every pair of rooms in the layout whose floors (or ceilings) cover the same ground at the same
    /// height, over MinSharedM2. Rooms more than two cells apart are never compared unless one is big.</summary>
    public List<AuditHit> OverlapAudit()
    {
        var hits = new List<AuditHit>();
        if (TemplateTris == null) return hits;
        var rooms = _map.Rooms;
        var cells = new HashSet<(int, int, int)>[rooms.Count];
        // owner map: raster cell -> rooms covering it (cheaper than all pairs over ~1500 rooms)
        var owners = new Dictionary<(int, int, int), List<int>>();
        for (int i = 0; i < rooms.Count; i++)
        {
            cells[i] = AuditCells(rooms[i]);
            foreach (var c in cells[i])
            {
                if (!owners.TryGetValue(c, out var l)) owners[c] = l = new List<int>(2);
                l.Add(i);
            }
        }
        // counted per height band: a doorway two rooms both floor (and roof) over is a thin strip at each height,
        // never the threshold at one height; rooms inside each other are
        var shared = new Dictionary<(int, int, int), int>();
        foreach (var (cell, l) in owners)
            if (l.Count > 1)
                for (int a = 0; a < l.Count; a++)
                    for (int b = a + 1; b < l.Count; b++)
                    {
                        var key = l[a] < l[b] ? (l[a], l[b], cell.Item3) : (l[b], l[a], cell.Item3);
                        shared[key] = shared.GetValueOrDefault(key) + 1;
                    }
        const float CellM2 = FloorCell * 2 * FloorCell * 2;
        var worst = new Dictionary<(int, int), int>();
        foreach (var ((a, b, _), n) in shared) worst[(a, b)] = Math.Max(worst.GetValueOrDefault((a, b)), n);
        foreach (var ((a, b), n) in worst)
        {
            float m2 = n * CellM2;
            if (m2 < MinSharedM2 || Intended(rooms[a], rooms[b])) continue;
            hits.Add(new AuditHit(rooms[a], rooms[b], m2));
        }
        return hits.OrderByDescending(h => h.SharedM2).ToList();
    }

    /// <summary>Pairs built to share ground: an annex module and the hall that serves it reach into each other's
    /// doorway by design only at the touching edge, which the threshold already lets through; nothing else is
    /// exempt.</summary>
    static bool Intended(RoomInstance a, RoomInstance b) => false;

    /// <summary>How much floor r shares with any other room, by the audit's raster.</summary>
    float AuditClash(RoomInstance r)
    {
        var mine = AuditCells(r);
        float worst = 0;
        const float CellM2 = FloorCell * 2 * FloorCell * 2;
        foreach (var o in _map.Rooms)
        {
            if (o == r || MathF.Abs(o.X - r.X) > 40 || MathF.Abs(o.Z - r.Z) > 40) continue;
            int n = AuditCells(o).Where(mine.Contains).GroupBy(c => c.Item3).Select(g => g.Count()).DefaultIfEmpty(0).Max();
            worst = MathF.Max(worst, n * CellM2);
        }
        return worst;
    }

    /// <summary>Clashes the audit found and swapped away, and clashes it had to leave (counted against the layout).</summary>
    public int AuditFixed, AuditLeft;
    public List<AuditHit> AuditHits = new();

    /// <summary>Runs the audit and (layout 4+) swaps a movable room off each clash: a straight room is turned round
    /// first, then swapped with a same-shaped room of its zone, nearest first.</summary>
    void AuditAndFix()
    {
        AuditHits = OverlapAudit();
        if (LayoutVersion < 4 || AuditHits.Count == 0) { AuditLeft = AuditHits.Count; return; }
        foreach (var h in AuditHits.ToList())
        {
            if (AuditCells(h.A).Intersect(AuditCells(h.B)).GroupBy(c => c.Item3).Select(g => g.Count()).DefaultIfEmpty(0).Max() * (FloorCell * 2) * (FloorCell * 2) < MinSharedM2) continue;   // an earlier swap cleared it
            bool done = false;
            foreach (var r in new[] { h.B, h.A })
                if (MovableForAudit(r) && AuditResolve(r)) { AuditFixed++; done = true; break; }
            _ = done;
        }
        AuditHits = OverlapAudit();
        AuditLeft = AuditHits.Count;
    }

    bool MovableForAudit(RoomInstance r) => !IsAnnex(r.Template) && !Pinned(r) && r.Y == 0 && !TramHubSpecs.Is(r.Template.Name)
        && !_fixedName.ContainsKey((r.GridX, r.GridY)) && r.Template.Name is not ("gateaentrance" or "exit1" or "173" or "gatea" or "pocketdimension" or "dimension1499");

    bool AuditResolve(RoomInstance r)
    {
        if (r.Template.Shape == RoomShape.Room2)
        {
            r.Angle += 180; CalculateRoomExtents(r);
            if (AuditClash(r) < MinSharedM2) return true;
            r.Angle -= 180; CalculateRoomExtents(r);
        }
        var cands = _map.Rooms.Where(o => o != r && MovableForAudit(o) && o.Template.Shape == r.Template.Shape && o.Zone == r.Zone)
            .OrderBy(o => o.Region == r.Region ? 0 : 1).ThenBy(o => MathF.Abs(o.X - r.X) + MathF.Abs(o.Z - r.Z)).Take(60).ToList();
        foreach (var o in cands)
        {
            Swap(r, o);
            if (AuditClash(r) < MinSharedM2 && AuditClash(o) < MinSharedM2) return true;
            Swap(r, o);
        }
        return false;
    }
}
