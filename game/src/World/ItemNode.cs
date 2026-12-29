using System.Linq;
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

    /// <summary>Where it was when this tick first asked (perf 2026-12-24: dozens of people look over every item for gear, guns, cards).</summary>
    public Vector3 At => GlobalPosition;
    /// <summary>Where it is: remembered till it moves (Core/KeptPos.cs).</summary>
    public new Vector3 GlobalPosition { get => _kept.Has(this, out var v) ? v : _kept.Keep(this, base.GlobalPosition); set { base.GlobalPosition = value; _kept.Forget(); } }
    ScpcbD.Core.KeptPos _kept;

    /// <summary>In flight (AnnexThrow moves it): its own fall waits.</summary>
    public bool Flying;
    /// <summary>Strapped or locked in place: it can't be picked up (SCP-123 on its table).</summary>
    public bool TiedDown;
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
        SeatStaticProp();
        if (t.TexPath != "" || t.Color != null) ApplyOverride(Model, t);
        if (t.TempName == "cup") AddLiquid();
        SyncFromData();
    }

    /// <summary>
    /// SCP-1123's skull (HGIB_Skull1.b3d) is a Source-engine export: its root node sits 83 units up and every vertex is
    /// skinned to a lone "static_prop" bone. Blitz's LoadMesh ignores both, so in CB it rests on its pedestal; kept,
    /// they drew it inside the pedestal (user 2026-12-14). Unskinned, unshifted, its lowest point on the surface.
    /// </summary>
    void SeatStaticProp()
    {
        if (Model is not MeshInstance3D mi || mi.Skin == null || mi.Mesh == null) return;
        var sk = mi.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault();
        if (sk == null || sk.GetBoneCount() != 1 || sk.GetBoneName(0) != "static_prop") return;
        mi.Skin = null; mi.Skeleton = new NodePath();
        float lo = float.MaxValue;
        for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            foreach (var v in (Vector3[])mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex]) lo = Mathf.Min(lo, v.Y);
        // the item's origin is 0.01 Blitz units above what it lies on (CB's EntityRadius 0.01)
        mi.Position = new Vector3(0, -lo * mi.Scale.Y - 0.01f * Units.BlitzToMeters, 0);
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

    /// <summary>Falls again from the next tick (it sleeps while carried or at rest).</summary>
    public void Wake() { _restTicks = 0; if (!IsPhysicsProcessing()) SetPhysicsProcess(true); }

    // an item carried or lying still doesn't tick (700 items at 70 Hz re-checking the floor under them every half
    // second were most of the per-tick script calls: 2026-12-17 perf pass); anything that moves it - a drop, a
    // throw, SCP-914, a module putting it somewhere, the floor it lies on moving - wakes it through the engine's
    // transform notification, which costs nothing while it lies still
    public override void _Ready() => SetNotifyTransform(true);
    public override void _Notification(int what)
    {
        _kept.Note(this, what);
        if (what == NotificationTransformChanged) Wake();
        else if (what == NotificationVisibilityChanged && Data?.TempName == ScpcbD.Annex.Scp133.Temp && Model != null) ScpcbD.Annex.AnnexModels15.ShowDots(Model, Data.State);   // put down: the dots left
        else if (what == NotificationVisibilityChanged && Data?.TempName == ScpcbD.Annex.Scp158.SoulTemp && Model != null) ScpcbD.Annex.Scp158.WriteLabel(Model, Data.State2);
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.ItemNode");
        if (Data.Picked) { SetPhysicsProcess(false); return; }   // dropping it moves it, which wakes it
        if (Flying) { SyncToData(); return; }
        if (_restTicks > 0) { _restTicks--; return; }

        float k = Units.BlitzToMeters;
        var space = GetWorld3D().DirectSpaceState;
        Data.DropSpeed -= 0.0004f;
        float dy = Data.DropSpeed;
        var from = GlobalPosition + Vector3.Up * 0.02f * k;
        var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(from, GlobalPosition + Vector3.Up * (dy - 0.01f) * k, MapMask));
        if (hit.Count > 0)
        {
            // Collided with the map: rest on it (radius 0.01). Already lying there: asleep until something moves it.
            var rest = (Vector3)hit["position"] + Vector3.Up * 0.01f * k;
            bool still = rest.DistanceSquaredTo(GlobalPosition) < 1e-6f && Data.XSpeed == 0 && Data.ZSpeed == 0;
            if (!still) GlobalPosition = rest;   // (setting it unchanged would wake it again)
            Data.DropSpeed = Data.XSpeed = Data.ZSpeed = 0;
            _restTicks = 35;
            if (still) { SyncToData(); SetPhysicsProcess(false); return; }
        }
        else
        {
            // ShouldEntitiesFall: only fall if there is ground somewhere below (LinePick 10 units).
            var below = space.IntersectRay(ScpcbD.Core.Ray.Q(GlobalPosition, GlobalPosition + Vector3.Down * 10f * k, MapMask));
            if (below.Count > 0)
                GlobalPosition += new Vector3(Data.XSpeed, dy, -Data.ZSpeed) * k;
            else { Data.DropSpeed = Data.XSpeed = Data.ZSpeed = 0; _restTicks = 35; SyncToData(); SetPhysicsProcess(false); return; }   // nothing below: stays put
        }
        SyncToData();
    }
}
