using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Tools;

/// <summary>
/// --slidebench=x,y,z[;x,y,z...] (Blitz coordinates): drops a D-class-sized sphere body at each point and walks it
/// 35 physics ticks in each of 8 directions at NPC walking speed (resetting in between), timing NpcMotion.Slide.
/// Prints per point: avg and worst ms per slide, then quits.
/// </summary>
public partial class SlideBench : CharacterBody3D
{
    public List<Vector3> Points = new();
    int _tick, _point;
    readonly List<double> _times = new();
    readonly List<string> _out = new();

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.32f * Units.BlitzToMeters } });
        CollisionLayer = 0; CollisionMask = 1 | ScpcbD.World.DoorNode.DoorLayer;
        FloorMaxAngle = Mathf.DegToRad(60);
        Reset();
    }

    void Reset() { var p = Points[_point]; GlobalPosition = Units.FromBlitz(p.X, p.Y, p.Z); Velocity = Vector3.Zero; }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.SlideBench");
        if (_point >= Points.Count) return;
        int dir = _tick / 35;
        if (_tick % 35 == 0) Reset();
        float a = dir * Mathf.Pi / 4;
        Velocity = new Vector3(Mathf.Cos(a), -0.3f, Mathf.Sin(a)) * 2.1f;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        ScpcbD.World.Npcs.NpcMotion.Slide(this);
        _times.Add((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        if (++_tick < 35 * 8) return;
        var p = Points[_point];
        string line = $"slidebench {ProjectSettings.GetSetting("physics/3d/physics_engine")} at ({p.X},{p.Y},{p.Z}): avg {_times.Average():0.000} ms, worst {_times.Max():0.00} ms, total {_times.Sum():0.0} ms / {_times.Count}";
        GD.Print(line); _out.Add(line);
        _times.Clear(); _tick = 0;
        if (++_point < Points.Count) Reset();
        else
        {
            System.IO.File.AppendAllLines(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "slidebench.log"), _out);
            GetTree().Quit();
        }
    }
}
