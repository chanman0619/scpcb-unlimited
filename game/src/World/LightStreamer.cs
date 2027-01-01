using System.Collections.Generic;
using Godot;

namespace ScpcbD.World;

/// <summary>
/// Turns the rooms' rmesh lights on only near the camera. Godot's cost for adding or showing a light
/// grows with the lights already on, so the multi-zone map's ~2,100 room lights cost about 13 s on the
/// first frame (and ~5 ms for each annex light after them). The rooms are lightmapped; these lights
/// only light NPCs, items and other dynamic objects, which nobody sees beyond a few rooms. Room lights
/// start hidden (RMeshBuilder.MakeLight); nothing else in the game toggles them.
/// </summary>
public partial class LightStreamer : Node
{
    /// <summary>Lights within this many metres of the camera are on (CB's HideDistance is 30 m).</summary>
    public const float Radius = 40f;
    const float Cell = 16f; // one map cell (8 Blitz units)

    readonly Dictionary<(int, int), List<Light3D>> _grid = new();
    readonly HashSet<Light3D> _on = new();
    readonly List<Light3D> _next = new();
    double _t;
    public int Total { get; private set; }
    public int OnCount => _on.Count;

    /// <summary>The rooms node whose lights it streams (collected once in the tree).</summary>
    public Node? Root;

    /// <summary>--no-lightstream: every room light on, as before (comparison test).</summary>
    static readonly bool Off = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--no-lightstream") >= 0;

    public override void _Ready()
    {
        if (Root == null) return;
        if (Off) { foreach (var n in Root.FindChildren("Omni", "OmniLight3D", true, false)) ((Light3D)n).Visible = true; SetProcess(false); return; }
        Collect(Root);
    }

    void Collect(Node root)
    {
        foreach (var n in root.FindChildren("Omni", "OmniLight3D", true, false))
        {
            var l = (Light3D)n;
            var p = l.GlobalPosition;
            var k = ((int)Mathf.Floor(p.X / Cell), (int)Mathf.Floor(p.Z / Cell));
            if (!_grid.TryGetValue(k, out var list)) _grid[k] = list = new List<Light3D>();
            list.Add(l);
            Total++;
        }
    }

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: lights)");
        _t -= delta;
        if (_t > 0) return;
        _t = 0.2;
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null) return;
        var c = cam.GlobalPosition;
        _next.Clear();
        int r = (int)Mathf.Ceil(Radius / Cell);
        void Around(Vector3 at, float rad)
        {
            int cx = (int)Mathf.Floor(at.X / Cell), cz = (int)Mathf.Floor(at.Z / Cell);
            for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                    if (_grid.TryGetValue((x, z), out var list))
                        foreach (var l in list)
                            if (IsInstanceValid(l) && l.GlobalPosition.DistanceSquaredTo(at) < rad * rad) _next.Add(l);
        }
        Around(c, Radius);
        if (VisualStreamer.RemoteEye is { } re) Around(re, 24);
        var keep = new HashSet<Light3D>(_next);
        foreach (var l in _on) if (!keep.Contains(l) && IsInstanceValid(l)) l.Visible = false;
        foreach (var l in _next) if (!_on.Contains(l)) l.Visible = true;
        _on.Clear();
        _on.UnionWith(keep);
    }
}
