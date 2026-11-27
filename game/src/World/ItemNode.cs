using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Items;

namespace ScpcbD.World;

/// <summary>
/// An item lying in the world (CB Items: collider pivot + CopyEntity of the template mesh).
/// Falls under CB's item gravity (DropSpeed -0.0004 units/tick^2) until it touches the map;
/// hidden while it sits in an inventory.
/// </summary>
public partial class ItemNode : Node3D
{
    public ItemInstance Data = null!;
    public Node3D Model = null!;

    int _restTicks;
    static readonly Dictionary<string, Material> OverrideMats = new();

    /// <summary>Collision layer the item rays test (rooms, props, doors; the player is on another).</summary>
    public const uint MapMask = 1 | DoorNode.DoorLayer;

    public static ItemNode Create(ItemInstance item)
    {
        var n = new ItemNode { Data = item, Name = $"Item{item.Id}_{item.Template.TempName}" };
        n.Build();
        return n;
    }

    void Build()
    {
        var t = Data.Template;
        Model = ModelBuilder.Instantiate(GamePaths.Resolve(t.ObjPath)) ?? new Node3D();
        Model.Scale = Vector3.One * t.Scale * Units.BlitzToMeters;
        AddChild(Model);
        if (t.TexPath != "" || t.Color != null) ApplyOverride(Model, t);
        if (t.TempName == "cup") AddLiquid();
        SyncFromData();
    }

    /// <summary>CreateItem's cup: a copy of cupliquid.x tinted r,g,b with alpha |a| (fullbright when a &lt; 0).</summary>
    void AddLiquid()
    {
        var liquid = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\items\cupliquid.x"));
        if (liquid == null) return;
        var m = new StandardMaterial3D
        {
            AlbedoColor = new Color(Data.R / 255f, Data.G / 255f, Data.B / 255f, Mathf.Abs(Data.A)),
            Transparency = Mathf.Abs(Data.A) < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
            ShadingMode = Data.A < 0 ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi) mi.MaterialOverride = m;
            foreach (var c in n.GetChildren()) Visit(c);
        }
        Visit(liquid);
        liquid.Name = "Liquid";
        liquid.Visible = Data.A != 0;
        Model.AddChild(liquid);
    }

    /// <summary>EntityTexture(obj, tex) replaces every surface's texture; EntityColor tints it.</summary>
    static void ApplyOverride(Node3D model, ItemTemplate t)
    {
        string key = $"{t.TexPath}|{t.TexFlags}|{t.Color}";
        if (!OverrideMats.TryGetValue(key, out var mat))
        {
            var m = new StandardMaterial3D { TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
            if (t.TexPath != "")
                m.AlbedoTexture = TextureCache.Load(GamePaths.Resolve(t.TexPath));
            if (t.Color is { } c) m.AlbedoColor = Color.Color8(c.R, c.G, c.B);
            if ((t.TexFlags & 4) != 0) { m.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor; m.AlphaScissorThreshold = 0.5f; }
            else if ((t.TexFlags & 2) != 0) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            OverrideMats[key] = mat = m;
        }
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
            {
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    if (t.TexPath != "") mi.SetSurfaceOverrideMaterial(s, mat);
                    else if (mi.Mesh.SurfaceGetMaterial(s) is StandardMaterial3D orig)
                    {
                        // EntityColor only: keep the model's own texture, tint it.
                        var tinted = (StandardMaterial3D)orig.Duplicate();
                        tinted.AlbedoColor = ((StandardMaterial3D)mat).AlbedoColor;
                        mi.SetSurfaceOverrideMaterial(s, tinted);
                    }
                }
            }
            foreach (var c in n.GetChildren()) Visit(c);
        }
        Visit(model);
    }

    public void SyncFromData()
    {
        Position = Units.FromBlitz(Data.X, Data.Y, Data.Z);
        Rotation = new Vector3(0, Mathf.DegToRad(Data.Yaw), 0);
        Visible = !Data.Picked;
    }

    void SyncToData()
    {
        var b = Position / Units.BlitzToMeters;
        Data.X = b.X; Data.Y = b.Y; Data.Z = -b.Z;
    }

    public void Wake() => _restTicks = 0;

    public override void _PhysicsProcess(double delta)
    {
        if (Data.Picked) return;
        if (_restTicks > 0) { _restTicks--; return; }

        float k = Units.BlitzToMeters;
        var space = GetWorld3D().DirectSpaceState;
        Data.DropSpeed -= 0.0004f;
        float dy = Data.DropSpeed;
        var from = GlobalPosition + Vector3.Up * 0.02f * k;
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(from, GlobalPosition + Vector3.Up * (dy - 0.01f) * k, MapMask));
        if (hit.Count > 0)
        {
            // Collided with the map: rest on it (radius 0.01).
            GlobalPosition = (Vector3)hit["position"] + Vector3.Up * 0.01f * k;
            Data.DropSpeed = Data.XSpeed = Data.ZSpeed = 0;
            _restTicks = 35;
        }
        else
        {
            // ShouldEntitiesFall: only fall if there is ground somewhere below (LinePick 10 units).
            var below = space.IntersectRay(PhysicsRayQueryParameters3D.Create(GlobalPosition, GlobalPosition + Vector3.Down * 10f * k, MapMask));
            if (below.Count > 0)
                GlobalPosition += new Vector3(Data.XSpeed, dy, -Data.ZSpeed) * k;
            else { Data.DropSpeed = Data.XSpeed = Data.ZSpeed = 0; _restTicks = 35; }
        }
        SyncToData();
    }
}
