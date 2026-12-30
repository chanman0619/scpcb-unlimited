using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-035 off a host (user design 2026-12-12): the mask lying on the floor, a Euclid object. Anyone who sees it from
/// close enough is drawn to it. An NPC walks over, picks it up and puts it on: SCP-035 has a new host. The player's
/// eyes are pulled to it and their legs follow - unless they get something solid between them and it in time - and
/// putting it on is the end of D-9341.
/// </summary>
public partial class Scp035Mask : Node3D
{
    public Scp035Mask() => ScpNodes.Add(this);
    public static readonly List<Scp035Mask> All = new();
    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;
    int _age, _lure;
    const float NpcRange = 8f, PlayerRange = 6f;
    static bool Log => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--035log") >= 0;

    public static Scp035Mask Drop(Node parent, Vector3 floor, ScpcbD.Player.PlayerController player)
    {
        var m = new Scp035Mask { Name = "SCP-035", Player = player, ProcessMode = ProcessModeEnum.Pausable };
        parent.AddChild(m);
        m.GlobalPosition = floor + Vector3.Up * 0.03f;
        m.RotationDegrees = new Vector3(0, (float)System.Random.Shared.NextDouble() * 360, 0);
        if (Log) GD.Print($"[035] the mask lies on the floor at {floor:0}");
        return m;
    }

    public override void _Ready()
    {
        All.Add(this);
        AddChild(BuildMesh());
    }

    public override void _ExitTree()
    {
        All.Remove(this);
        foreach (var h in NpcHuman.All) if (h.CompelAt is { } c && c.DistanceTo(GlobalPosition) < 0.05f) h.CompelAt = null;
        if (_lure > 0 && IsInstanceValid(Player)) Player.ForceMove = 0;
    }

    /// <summary>The mask itself, lifted from CB's 035 body (the surface painted with 035.jpg), face up on the floor;
    /// a plain shell with the same texture if the model has no such surface.</summary>
    static Node3D BuildMesh()
    {
        var root = new Node3D();
        var tex = TextureCache.Load(ScpcbD.Core.GamePaths.Resolve(@"GFX\npcs\035.jpg"));
        var model = ModelBuilder.Instantiate(ScpcbD.Core.GamePaths.Resolve(@"GFX\npcs\035.b3d"));
        ArrayMesh? mask = null; Material? mat = null;
        if (Log) GD.Print($"[035] mask source: model {(model == null ? "null" : model.FindChildren("*", "MeshInstance3D", true, false).Count + " meshes")} tex {(tex == null ? "null" : tex.GetWidth() + "x" + tex.GetHeight())}");
        if (model != null && tex != null)
        {
            var meshes = model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
            if (model is MeshInstance3D rootMesh) meshes.Insert(0, rootMesh);   // CB models: the root is the mesh
            foreach (var mi in meshes)
                for (int i = 0; i < (mi.Mesh?.GetSurfaceCount() ?? 0); i++)
                {
                    var sm = (mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh!.SurfaceGetMaterial(i)) as StandardMaterial3D;
                    if (Log) GD.Print($"[035] 035.b3d surface {mi.Name}#{i}: tex {sm?.AlbedoTexture?.GetWidth()}x{sm?.AlbedoTexture?.GetHeight()} {sm?.AlbedoTexture?.ResourceName}");
                    // the mask: the surface painted with 035.jpg (256x256; the body is CB's 1024 Class-D sheet)
                    if (sm?.AlbedoTexture != tex && !(sm?.AlbedoTexture is { } at && at.GetWidth() == tex.GetWidth() && at.GetHeight() == tex.GetHeight() && at.GetWidth() <= 512)) continue;
                    var arr = mi.Mesh!.SurfaceGetArrays(i);
                    arr[(int)Mesh.ArrayType.Bones] = default;
                    arr[(int)Mesh.ArrayType.Weights] = default;
                    mask = new ArrayMesh();
                    mask.AddArrays(Mesh.PrimitiveType.Triangles, arr);
                    mat = sm;
                    break;
                }
            model.QueueFree();
        }
        if (Log) GD.Print($"[035] mask mesh: {(mask != null ? "from 035.b3d " + mask.GetAabb().Size.ToString("0.00") : "fallback shell")}");
        if (mask != null)
        {
            var aabb = mask.GetAabb();
            float s = 0.2f / Mathf.Max(0.001f, Mathf.Max(aabb.Size.X, aabb.Size.Z));
            var inst = new MeshInstance3D { Mesh = mask, MaterialOverride = new StandardMaterial3D { AlbedoTexture = tex, Roughness = 0.45f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic } };
            // face up: the mask's front (+Z in CB's model) turned to the ceiling
            var holder = new Node3D { RotationDegrees = new Vector3(-90, 0, 0) };
            holder.AddChild(inst);
            inst.Scale = Vector3.One * s;
            inst.Position = -aabb.GetCenter() * s;
            root.AddChild(holder);
            root.Position = Vector3.Up * aabb.Size.Z * s * 0.5f;
        }
        else
        {
            var shell = new SphereMesh { Radius = 0.1f, Height = 0.2f, IsHemisphere = true, RadialSegments = 20, Rings = 8 };
            root.AddChild(new MeshInstance3D { Mesh = shell, Scale = new Vector3(0.9f, 0.25f, 1.1f), MaterialOverride = new StandardMaterial3D { AlbedoTexture = tex, Roughness = 0.4f } });
        }
        return root;
    }

    /// <summary>The mask worn: upright, looking along -z (SCP-076-2's face).</summary>
    public static Node3D FaceMesh()
    {
        var up = new Node3D { Name = "Mask035" };
        var m = BuildMesh();
        m.Position = Vector3.Zero;
        // on the floor it lies face up (its front to +y): stood up, the front goes to -z
        m.RotationDegrees = new Vector3(-90, 0, 0);
        up.AddChild(m);
        return up;
    }

    bool Clear(Vector3 from)
    {
        var to = GlobalPosition + Vector3.Up * 0.1f;
        var d = to - from; float len = d.Length();
        if (len < 0.4f) return true;
        var q = ScpcbD.Core.Ray.Q(from, from + d / len * (len - 0.3f), 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.CastClear(q);
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Scp035Mask");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer) _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl;
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        if (++_age < 70 * 3) return;   // a moment where it lands, before it starts to call
        var here = GlobalPosition;
        // NPCs: whoever sees it close enough walks to it; the first to reach it puts it on
        if (_age % 15 == 0)
            foreach (var h in NpcHuman.All)
            {
                if (!IsInstanceValid(h) || h.IsDead || !h.Autonomous || h.KnockedOut > 0 || h.Is035 || h.PdState > 0) continue;
                float d = h.GlobalPosition.DistanceTo(here);
                if (h.CompelAt is { } c && c.DistanceTo(here) < 0.05f)
                {
                    if (new Vector2(h.GlobalPosition.X - here.X, h.GlobalPosition.Z - here.Z).Length() < 0.8f)
                    {
                        if (IsInstanceValid(Player) && Player.GlobalPosition.DistanceTo(here) < 14)
                            ScpcbD.Core.Messages.Show($"{h.Described} kneels, picks up the mask and, slowly, puts it on.", 70 * 5);
                        if (Log) GD.Print($"[035] {h.Name} puts the mask on");
                        h.CompelAt = null;
                        h.Become035();
                        QueueFree();
                        return;
                    }
                    continue;
                }
                if (h.CompelAt == null && d < NpcRange && Clear(h.GlobalPosition + Vector3.Up * 0.6f))
                {
                    h.CompelAt = here;
                    if (Log) GD.Print($"[035] {h.Name} is drawn to the mask");
                    if (IsInstanceValid(Player) && Player.GlobalPosition.DistanceTo(here) < 14)
                        ScpcbD.Core.Messages.Show($"{h.Described} stops dead, staring at the mask on the floor, and starts to walk toward it.", 70 * 4);
                }
            }
        PlayerTick();
    }

    static readonly string[] Whispers =
    {
        "The mask's expression seems to shift as you look at it. You can't look away.",
        "\"Pick me up,\" says something, quite reasonably. \"You'll never be afraid again.\"",
        "Your feet are carrying you toward it. You're not sure you told them to.",
    };

    /// <summary>The player: looked at from close enough, it draws them in (the head turned to it, the legs walking);
    /// a wall or a shut door between them breaks it, and so does getting far enough away.</summary>
    void PlayerTick()
    {
        var p = Player;
        if (!IsInstanceValid(p) || p.KillTimer < 0) { if (_lure > 0) { _lure = 0; if (IsInstanceValid(p)) p.ForceMove = 0; } return; }
        var eye = p.Camera.GlobalPosition;
        float d = p.GlobalPosition.DistanceTo(GlobalPosition);
        bool seen = Clear(eye);
        if (_lure == 0)
        {
            var to = (GlobalPosition - eye).Normalized();
            if (d > PlayerRange || !seen || (-p.Camera.GlobalBasis.Z).Dot(to) < 0.55f || p.BlinkTimer <= 0) return;
            _lure = 1;
            ScpcbD.Core.Messages.Show(Whispers[0], 70 * 4);
            if (Log) GD.Print("[035] the player is drawn to the mask");
        }
        if (!seen || d > PlayerRange + 3)
        {
            _lure = 0; p.ForceMove = 0;
            ScpcbD.Core.Messages.Show("With the mask out of sight, your head clears.", 70 * 3);
            return;
        }
        _lure++;
        float want = Mathf.RadToDeg(Mathf.Atan2(-(GlobalPosition.X - p.GlobalPosition.X), -(GlobalPosition.Z - p.GlobalPosition.Z)));
        float diff = Mathf.Wrap(want - p.YawDeg, -180, 180);
        p.YawDeg += diff * 0.03f;
        p.ForceMove = Mathf.Abs(diff) < 40 ? Mathf.Clamp((40 - Mathf.Abs(diff)) * 0.01f, 0, 0.35f) : 0;
        if (Log && _lure % 70 == 0) GD.Print($"[035] lure {_lure / 70}s dist {d:0.00} yawdiff {diff:0} force {p.ForceMove:0.00}");
        if (_lure % 210 == 0) ScpcbD.Core.Messages.Show(Whispers[1 + (_lure / 210) % 2], 70 * 4);
        if (new Vector2(p.GlobalPosition.X - GlobalPosition.X, p.GlobalPosition.Z - GlobalPosition.Z).Length() < 0.9f)
        {
            p.ForceMove = 0; _lure = 0;
            if (Log) GD.Print("[035] the player puts the mask on");
            p.Kill("Subject D-9341 was found wearing SCP-035. The body showed advanced decay within hours of containment. SCP-035 was retrieved and returned to its chamber; it describes D-9341 as \"a willing host.\"");
            QueueFree();
        }
    }
}
