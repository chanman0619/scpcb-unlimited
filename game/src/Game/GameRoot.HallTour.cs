using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Sim.Map;

namespace ScpcbD.Game;

/// <summary>Tests of layout 12's alternate rooms (Sim/Map/HallRoomSpecs.cs). --halltour=DIR[:name,name] photographs each kind the
/// map has from a few places; --hallwalk (headless) checks the way through every one of them, and up the catwalks' stairs.</summary>
public partial class GameRoot
{
    List<(RoomInstance r, Vector3 at, float yaw, float pitch, string tag)>? _ht; int _htT; Camera3D? _htCam;

    static IEnumerable<(Vector3 at, float yaw, float pitch)> HallViews(string n)
    {
        var (w, z0, z1) = HallRoomSpecs.Size(n);
        if (HallRoomSpecs.IsCatwalk(n))
        {
            yield return (new(0.3f, 1.65f, 7.2f), 0, 8); yield return (new(-6.9f, 1.65f, -7f), 215, 12); yield return (new(6.9f, 5.05f, 7.1f), 42, -12);
            yield return (new(-5.6f, 7.5f, -5f), 215, -22); yield return (new(0.3f, 5.05f, 7.1f), 25, -2); yield return (new(4f, 1.65f, -1.5f), 205, 12);
        }
        else if (HallRoomSpecs.IsFan(n)) { yield return (new(0.2f, 1.65f, 7.2f), 0, 8); yield return (new(-6.6f, 1.65f, 4.2f), -60, 14); yield return (new(0, 0.5f, HallRoomSpecs.Of(n).Shape == RoomShape.Room3 ? 0.9f : 0.3f), 0, 86); yield return (new(6.5f, 1.65f, -3.8f), 120, 5); }
        else if (HallRoomSpecs.IsCorner(n)) { yield return (new(0.3f, 1.65f, 7f), 0, -6); yield return (new(7f, 1.65f, -0.2f), 90, -6); yield return (new(-1.2f, 1.65f, -1.4f), 225, -8); if (!n.EndsWith("in")) yield return (new(-2.3f, 1.7f, 2.6f), 42, -12); if (!n.EndsWith("corner")) yield return (new(2.4f, 1.7f, 6.9f), -52, -12); else yield return (new(1.9f, 1.7f, 1.0f), 220, -8); }
        else
        {
            yield return (new(0.2f, 1.65f, z1 - 0.5f), 0, -4); yield return (new(-w + 0.6f, 1.75f, z1 - 0.7f), -32, -10); yield return (new(w - 0.7f, 1.75f, z0 + 0.7f), 180 - 32, -10);
            yield return (new(0.6f, 1.65f, 1.5f), 75, -10); yield return (new(-0.6f, 1.65f, -1.5f), -75, -10);
        }
    }

    void HallTourTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--halltour=")) is not { } arg || _frames < 60) return;
        string v = arg[11..]; int c = v.LastIndexOf(':'); string dir = c > 1 ? v[..c] : v; var only = c > 1 ? v[(c + 1)..].Split(',') : null;
        if (_ht == null)
        {
            _ht = new(); _htCam = new Camera3D { Fov = 78, Near = 0.05f }; AddChild(_htCam);
            foreach (var g in _facility.Layout.Rooms.Where(r => HallRoomSpecs.Is(r.Template.Name)).GroupBy(r => r.Template.Name))
            {
                if (only != null && !only.Contains(g.Key[HallRoomSpecs.Prefix.Length..])) continue;
                int k = 0; foreach (var (at, yaw, pitch) in HallViews(g.Key)) _ht.Add((g.First(), at, yaw, pitch, $"{g.Key[HallRoomSpecs.Prefix.Length..]}_{k++}"));
            }
            GD.Print($"[halltour] {_ht.Count} shots");
        }
        const int Each = 45; int i = _htT / Each, t = _htT++ % Each;
        if (i >= _ht.Count) { GetTree().Quit(); return; }
        var s = _ht[i]; var node = _facility.RoomNodes[s.r];
        _player.BlinkTimer = 500; _player.WearingNightVision = 0;
        if (t == 0)
        {
            _htCam!.GlobalTransform = node.GlobalTransform * new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(s.pitch), Mathf.DegToRad(s.yaw), 0)), s.at);
        }
        { var back = _htCam!.GlobalTransform.Basis.Z; back.Y = 0; var at = _htCam.GlobalPosition + back.Normalized() * 0.6f; at.Y = node.GlobalPosition.Y + s.at.Y - 1.6f; _player.Teleport(at, 0); }   // behind the camera
        _htCam!.Far = _player.Camera.Far; _htCam.Current = true;
        if (t == Each - 2) GetViewport().GetTexture().GetImage().SavePng($"{dir}/{s.tag}.png");
    }

    bool _hwDone;
    void HallWalkTick()
    {
        if (_hwDone || !CmdArgs.All.Contains("--hallwalk") || _frames < 90) return;
        _hwDone = true; int bad = 0, n = 0;
        var space = GetWorld3D().DirectSpaceState;
        var cap = new CapsuleShape3D { Radius = 0.3f, Height = 1.7f };
        foreach (var g in _facility.Layout.Rooms.Where(r => HallRoomSpecs.Is(r.Template.Name)).GroupBy(r => r.Template.Name))
        {
            var node = _facility.RoomNodes[g.First()];
            void Leg(string what, params Vector3[] pts)
            {
                n++;
                for (int i = 1; i < pts.Length; i++)
                {
                    float len = pts[i - 1].DistanceTo(pts[i]);
                    for (float d = 0; d <= len; d += 0.1f)
                    {
                        var p = node.ToGlobal(pts[i - 1].MoveToward(pts[i], d)); 
                        var h = space.Cast(ScpcbD.Core.Ray.Q(p + Vector3.Up * 0.7f, p + Vector3.Down * 0.6f, 1u));
                        if (h.Count == 0) { bad++; GD.Print($"[hallwalk] BAD {g.Key} {what}: no floor at {node.ToLocal(p):0.0}"); return; }
                        p.Y = ((Vector3)h["position"]).Y;
                        var q = new PhysicsShapeQueryParameters3D { Shape = cap, Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 1.16f), CollisionMask = 1 };
                        if (space.IntersectShape(q, 1) is { Count: > 0 } hit) { bad++; GD.Print($"[hallwalk] BAD {g.Key} {what}: blocked at {node.ToLocal(p):0.0} by {(hit[0]["collider"].AsGodotObject() as Node)?.Name}"); return; }
                    }
                }
            }
            var sh = HallRoomSpecs.Of(g.Key).Shape; var (_, z0, z1) = HallRoomSpecs.Size(g.Key);
            Leg("in", new(0, 0, z1 - 0.4f), new(0, 0, 0)); if (sh is RoomShape.Room2 or RoomShape.Room4) Leg("out", new(0, 0, 0), new(0, 0, z0 + 0.4f));
            if (sh is RoomShape.Room3 or RoomShape.Room4) Leg("across", new(-7.4f, 0, 0), new(7.4f, 0, 0));
            if (HallRoomSpecs.IsCatwalk(g.Key))
            {
                foreach (int s in new[] { -1, 1 }) Leg($"stairs {s}", new(s * 5.55f, 0, 1.0f), new(s * 5.55f, 0, 1.45f), new(s * 5.55f, 3.4f, 6.35f), new(s * 5.55f, 3.4f, 7.05f), new(s * 7.05f, 3.4f, 7.05f), new(s * 7.05f, 3.4f, -7.05f), new(0, 3.4f, -7.05f));
                Leg("up", new(-7.05f, 3.4f, 0), new(-5.55f, 3.4f, 0), new(-5.55f, 3.4f, -0.7f), new(-5.55f, 5.9f, -4.3f), new(-5.55f, 5.9f, -5f), new(0, 5.9f, -5f), new(0, 5.9f, 7.2f));
                Leg("bridge", new(-7.05f, 3.4f, 0), new(7.05f, 3.4f, 0));
            }
        }
        GD.Print($"[hallwalk] {n} ways walked, {bad} bad");
        int spots = 0, wrong = 0;   // every place loot may lie, whether this map has something there or not
        foreach (var g in _facility.Layout.Rooms.Where(r => HallRoomSpecs.Is(r.Template.Name)).GroupBy(r => r.Template.Name))
            foreach (var s in HallRoomSpecs.Spots(g.Key))
            {
                spots++; var p = _facility.RoomNodes[g.First()].ToGlobal(new Vector3(s.X, s.Y, s.Z)); var h = space.Cast(ScpcbD.Core.Ray.Q(p + Vector3.Up * 0.4f, p + Vector3.Down * 3, 1u));
                float gap = h.Count == 0 ? 99 : p.Y - ((Vector3)h["position"]).Y; if (gap is > 0.09f or < -0.005f) { wrong++; GD.Print($"[hallwalk] SPOT {g.Key} {s}: {gap:0.000} m over what's under it"); }
            }
        GD.Print($"[hallwalk] {spots} loot spots, {wrong} wrong; kinds {_facility.Layout.Rooms.Where(r => HallRoomSpecs.Is(r.Template.Name)).Select(r => r.Template.Name).Distinct().Count()}/{HallRoomSpecs.All.Length}");
        foreach (var g in _facility.ItemFactory.Items.Where(i => i.Room != null && HallRoomSpecs.Is(i.Room.Template.Name)).GroupBy(i => (i.Room!.Zone, HallRoomSpecs.Of(i.Room.Template.Name).Kind)))
            GD.Print($"[hallwalk] loot zone {g.Key.Zone} kind {g.Key.Kind}: {string.Join(", ", g.Select(i => i.Name))}");
        // items: on something, not in it
        int items = 0, off = 0;
        foreach (var r in _facility.Layout.Rooms.Where(r => HallRoomSpecs.Is(r.Template.Name)))
        {
            var node = _facility.RoomNodes[r]; var (w, z0, z1) = HallRoomSpecs.Size(r.Template.Name);
            foreach (var it in _facility.ItemFactory.Items.Where(q => !q.Hidden))
            {
                var p = Units.FromBlitz(it.X, it.Y, it.Z); var l = node.ToLocal(p);
                if (Mathf.Abs(l.X) > w || l.Z < z0 || l.Z > z1 || l.Y < -1 || l.Y > 9) continue;
                items++;
                var h = space.Cast(ScpcbD.Core.Ray.Q(p + Vector3.Up * 0.25f, p + Vector3.Down * 3, 1u));
                float gap = h.Count == 0 ? 99 : p.Y - ((Vector3)h["position"]).Y;
                if (gap is > 0.3f or < -0.1f) { off++; GD.Print($"[hallwalk] ITEM {it.Name} in {r.Template.Name} at {l:0.00}: {gap:0.00} m over what's under it"); }
            }
        }
        GD.Print($"[hallwalk] {items} items in them, {off} not on a surface");
        GetTree().Quit();
    }
}
