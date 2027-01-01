using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>--stairwalk[=part/parts] (headless): every link between two levels, in one room of each kind: a Class-D and an SCP's walker
/// (AnnexWorld.Walker) go up it and down it; who doesn't get there.</summary>
public partial class GameRoot
{
    sealed class Climb { public string Room = ""; public Transform3D Inv; public Vector3 From, To, At; public NpcHuman? N; public AnnexWorld.Walker? W; public int Done = -1; }
    List<Climb>? _cl; int _clT;
    void StairWalkTick()
    {
        if (_frames < 100 || CmdArgs.All.FirstOrDefault(a => a.StartsWith("--stairwalk")) is not { } arg) return;
        if (_cl == null)
        {
            _cl = new(); if (Scp173 != null) Scp173.Idle = 3;
            var g = _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState); var seen = new HashSet<string>(); var of = arg.Length > 12 ? arg[12..].Split('/').Select(int.Parse).ToArray() : new[] { 0, 1 }; int n = 0;
            foreach (var r in _facility.Layout.Rooms.Where(r => !MapGenerator.IsAnnex(r.Template) && seen.Add(r.Template.Name)))
                foreach (var w in g.All.Where(w => w.Room == r)) foreach (var c in w.Connected)
                {
                    if (c == null || c.Annex || w.Annex || w.Stair || c.Stair || w.Lift != null || c.Lift != null || w.Door != null || c.Door != null || c.G3.Y - w.G3.Y < 0.7f || n++ % of[1] != of[0]) continue;
                    foreach (var (a, b) in new[] { (w.G3, c.G3), (c.G3, w.G3) })
                    {
                        var k = new Climb { Room = r.Template.Name, Inv = _facility.RoomNodes[r].GlobalTransform.AffineInverse(), From = a, To = b, At = a + Vector3.Down * 0.3f };
                        if (Population.SpawnTest(HumanRole.ClassD, a + Vector3.Up * 0.4f, "climber" + _cl.Count, true) is { } cd)
                        { cd.State = 99; cd.ScpTag = "test"; cd.NoGroup = true; cd.DamageHook = (_, _, _) => true; cd.CollisionLayer = 0; cd.KeyLevel = 5; k.N = cd; }
                        _cl.Add(k); _cl.Add(new Climb { Room = k.Room, Inv = k.Inv, From = a, To = b, At = k.At, W = new AnnexWorld.Walker { Door = _ => true } });
                    }
                }
            GD.Print($"[stairwalk] {_cl.Count} climbs");
        }
        _clT++;
        foreach (var k in _cl)
        {
            if (k.Done >= 0) continue;
            if (k.N is { } h) { if (!IsInstanceValid(h)) continue; h.State = 99; AnnexOmega7.Walk(h, k.To, 0.017f); k.At = h.GlobalPosition; }
            else k.At = k.W!.Advance(ScpcbD.Annex.Annex.Current!, k.At, k.To, 2.2f / 70, 1);
            if (new Vector2(k.At.X - k.To.X, k.At.Z - k.To.Z).Length() < 0.9f && Mathf.Abs(k.At.Y - k.To.Y) < 1.3f) { k.Done = _clT; k.N?.QueueFree(); }
        }
        if (_clT < 70 * 25 && _cl.Any(k => k.Done < 0)) return;
        foreach (var k in _cl.Where(k => k.Done < 0)) GD.Print($"[stairwalk] BAD {k.Room} {(k.W != null ? "SCP" : "Class-D")} {k.Inv * k.From:0.0} to {k.Inv * k.To:0.0}: at {k.Inv * k.At:0.0}{(k.N is { } h && IsInstanceValid(h) ? $" slim {WaypointGraph.Tight(h.GlobalPosition)} {h.TouchLog}" : "")}");
        GD.Print($"[stairwalk] {_cl.Count(k => k.Done >= 0)} of {_cl.Count} got there"); FastExit.Quit(GetTree());
    }
}
