using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>Water poured or rained onto the floor (SCP-107, SCP-109): a puddle SCP-054 can use and SCP-075 follows when
/// SCP-054 is in this facility, one that dries up by itself otherwise. Never enough to flood anything.</summary>
public static class AnnexPour
{
    static readonly List<(Vector3 at, Node3D n, ulong until)> _own = new();
    public static void Clear() => _own.Clear();

    public static void Water(Annex a, Vector3 at, float r = 0.7f)
    {
        AnnexFires.Douse(at, r + 0.4f);
        Wash(at, r + 0.3f);
        if (a.Modules.OfType<Scp054>().FirstOrDefault() is { } nymph && nymph.AddWater(at)) return;
        at.Y = AnnexWorld.Floor(a, at + Vector3.Up * 0.2f);
        if (_own.Any(q => q.at.DistanceTo(at) < 1.2f) || _own.Count >= 14) return;
        var n = new Node3D { Position = at - a.GlobalPosition + new Vector3(0, 0.007f + _own.Count % 3 * 0.003f, 0), Rotation = new Vector3(0, at.X * 7, 0) };
        a.AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(r, 1070 + _own.Count, 32, 0.01f), MaterialOverride = Mat });
        AnnexRoomSync.Spawned.Add(n);
        AnnexWater.Spots.Add((at, r));
        _own.Add((at, n, Time.GetTicksMsec() + 120000));
    }

    static StandardMaterial3D? _mat;
    static StandardMaterial3D Mat => _mat ??= new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.28f, 0.3f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f };

    /// <summary>Blood and drops washed off the floor.</summary>
    public static int Wash(Vector3 at, float r)
    {
        int n = 0;
        foreach (var c in CbDecal.Live.ToList())
            if (GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion() && c.Id is 2 or 3 or 5 or 6 or 15 or 16 or 17 && c.GlobalPosition.DistanceTo(at) < r) { c.QueueFree(); n++; }
        return n;
    }

    public static void Tick()
    {
        if (_own.Count == 0 || Engine.GetPhysicsFrames() % 70 != 0) return;
        ulong now = Time.GetTicksMsec();
        for (int i = _own.Count - 1; i >= 0; i--)
            if (now > _own[i].until)
            {
                var o = _own[i];
                AnnexWater.Spots.RemoveAll(s => s.at == o.at);
                if (GodotObject.IsInstanceValid(o.n)) { AnnexRoomSync.Spawned.Remove(o.n); o.n.QueueFree(); }
                _own.RemoveAt(i);
            }
    }
}
