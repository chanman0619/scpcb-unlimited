using Godot;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-066's gift kitten (user-approved card 2026-12-14): a grey kitten that trots after the player for a few minutes,
/// and arches and hisses when an SCP is near (a warning), then wanders off.
/// </summary>
public partial class Kitten066 : Node3D
{
    public Kitten066() => ScpNodes.Add(this);
    PlayerController _pl = null!;
    float _life = 70 * 60 * 4, _hissT;
    Node3D _body = null!;
    float _step;

    public static Kitten066 Spawn(Node parent, Vector3 at, PlayerController pl)
    {
        var k = new Kitten066 { _pl = pl, Name = "Kitten066" };
        parent.AddChild(k);
        k.GlobalPosition = at;
        k.Build();
        return k;
    }

    void Build()
    {
        var fur = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.45f, 0.47f), Roughness = 1 };
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.08f), Roughness = 1 };
        _body = new Node3D();
        AddChild(_body);
        void Ball(Vector3 c, float r, Vector3 s, Material m) => _body.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 2 }, Position = c, Scale = s, MaterialOverride = m });
        Ball(new Vector3(0, 0.1f, 0), 0.07f, new Vector3(0.8f, 0.75f, 1.4f), fur);         // body
        Ball(new Vector3(0, 0.16f, -0.11f), 0.05f, Vector3.One, fur);                       // head
        foreach (int s in new[] { -1, 1 })
        {
            _body.AddChild(new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(0.03f, 0.035f, 0.01f) }, Position = new Vector3(s * 0.025f, 0.21f, -0.11f), MaterialOverride = fur });   // ears
            Ball(new Vector3(s * 0.018f, 0.17f, -0.155f), 0.007f, Vector3.One, dark);          // eyes
            foreach (float z in new[] { -0.06f, 0.06f }) Ball(new Vector3(s * 0.035f, 0.035f, z), 0.018f, new Vector3(1, 2, 1), fur);   // legs
        }
        _body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.012f, Height = 0.14f }, Position = new Vector3(0, 0.17f, 0.12f), RotationDegrees = new Vector3(-30, 0, 0), MaterialOverride = fur });   // tail
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Kitten066");
        if (!IsInstanceValid(_pl)) { QueueFree(); return; }
        float ft = (float)delta * 70;
        _life -= ft;
        var to = _pl.GlobalPosition - GlobalPosition; to.Y = 0;
        bool leaving = _life <= 0;
        if (leaving) to = -to;
        float d = to.Length();
        if (d > 0.8f || leaving)
        {
            float sp = Mathf.Min(d, 6f) * 0.9f * (float)delta + 0.01f;
            var n = GlobalPosition + to.Normalized() * sp;
            var hit = GetWorld3D().DirectSpaceState.Cast(PhysicsRayQueryParameters3D.Create(n + Vector3.Up * 0.6f, n + Vector3.Down * 3f, 1));
            if (hit.Count > 0) n.Y = ((Vector3)hit["position"]).Y;
            GlobalPosition = n;
            Rotation = new Vector3(0, Mathf.Atan2(-to.X, -to.Z) + Mathf.Pi, 0);
            _step += sp * 25;
            _body.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_step)) * 0.015f, 0);
        }
        if (d > 40) { GlobalPosition = _pl.GlobalPosition with { Y = _pl.GlobalPosition.Y - 1.0f }; }   // lost: catches up
        if (leaving && _life < -70 * 20) { QueueFree(); return; }
        // an SCP close by: it arches and hisses
        if ((_hissT -= ft) <= 0 && NearScp())
        {
            _hissT = 70 * 6;
            _body.Scale = new Vector3(1, 1.25f, 1);
            Sfx.Play3D(this, "SFX\\General\\Hiss.ogg", 6);
            ScpcbD.Core.Messages.Show("The kitten arches its back and hisses at something you can't see.", 70 * 3);
        }
        else if (_hissT < 70 * 4) _body.Scale = Vector3.One;
    }

    bool NearScp()
    {
        foreach (var n in GetTree().GetNodesInGroup("scp"))
            if (n is Node3D s && s.IsInsideTree() && s.Visible && s.GlobalPosition.DistanceTo(GlobalPosition) < 10) return true;
        foreach (var n in ScpNodes.Under(GetParent()))
            if (n is Npc173 or Npc106 or Npc096 or Npc049 or NpcZombie && n is Node3D s3 && s3.Visible && s3.GlobalPosition.DistanceTo(GlobalPosition) < 10) return true;
        return false;
    }
}
