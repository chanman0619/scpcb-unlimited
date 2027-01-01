using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// CreateDecal at runtime: a sprite (SpriteViewMode 2) with one of CB's DecalTextures, rotated
/// pitch/yaw/roll (pitch 90 lays it on the floor), Size the half-width (ScaleSprite; CB's default 1.0).
/// multiply: EntityBlend 2 + EntityFX 1+8 (the pocket dimension's floor marks, bullet holes).
/// The returned <see cref="CbDecal"/> runs UpdateDecals: SizeChange growth to MaxSize, AlphaChange,
/// lifetime, and SCP-106's corrosion (id 0) spreading smaller stains around itself while it grows.
/// </summary>
public static class Decals
{
    static string TexturePath(int id) => id switch
    {
        <= 6 => $"GFX\\decal{id + 1}.png",
        7 => "GFX\\items\\INVpaperstrips.jpg",
        <= 12 => $"GFX\\decalpd{id - 7}.jpg",
        <= 14 => $"GFX\\bullethole{id - 12}.jpg",
        <= 16 => $"GFX\\blooddrop{id - 14}.png",
        17 => "GFX\\decal8.png",
        18 => "GFX\\decalpd6.dc",
        19 => "GFX\\decal19.png",
        > 20 and < 20 + 10 => ScpcbD.Annex.AnnexMesh.AssetPath($"puke198_{id - 20}.png"),   // what SCP-198 had in it, back up again (Hand198.In)
        _ => "GFX\\decal427.png",
    };

    /// <summary>A decal flat on the floor under a Godot point (MovePlayer's EntityPick straight
    /// down), just above it. Null when there's no floor below.</summary>
    public static CbDecal? SpawnOnFloor(Node3D from, int id, Vector3 at, float size, float alpha = 1)
    {
        var hit = from.GetWorld3D().DirectSpaceState.Cast(Ray.Q(at + Vector3.Up * 0.1f, at + Vector3.Down * 3f, 1));
        if (hit.Count == 0) return null;
        var p = (Vector3)hit["position"];
        var parent = from.GetParent();
        var d = Spawn(parent, id, new Vector3(p.X, p.Y + 0.006f, -p.Z) / Units.BlitzToMeters, 90, System.Random.Shared.Next(360), 0, size, alpha);
        if (d != null) d.From = from;
        return d;
    }

    /// <summary>Decals made in play (blood, bullet holes, SCP-106's stains) are capped: past <see cref="Cap"/> the oldest
    /// goes (node census, user 2026-12-21: ~30 a minute were added for good, a slow climb over a long game). The room
    /// decals and a save's are made while loading, before <see cref="Capped"/> is set, and are never counted.</summary>
    public static bool Capped;
    public const int Cap = 500;
    static readonly System.Collections.Generic.Queue<CbDecal> _runtime = new();
    /// <summary>Co-op host: those made since the last tick, still to be told to the joined players (GameRoot.SendDecals).</summary>
    public static System.Collections.Generic.List<CbDecal>? Fresh;
    public static void ResetCap() { Capped = false; _runtime.Clear(); Fresh = null; }

    public static CbDecal? Spawn(Node parent, int id, Vector3 b, float pitch, float yaw, float roll, float size = 1, float alpha = 1, bool multiply = false)
    {
        var tex = TextureCache.Load(id > 20 && id < 30 ? TexturePath(id) : GamePaths.Resolve(TexturePath(id)));
        if (tex == null) return null;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = tex, AlbedoColor = new Color(1, 1, 1, alpha),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        if (multiply)
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
            mat.BlendMode = BaseMaterial3D.BlendModeEnum.Mul;
            mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            mat.DisableFog = true;
        }
        var m = new CbDecal { Id = id, Size = size, Alpha = alpha, Mesh = new QuadMesh { Size = new Vector2(2, 2) * Units.BlitzToMeters }, MaterialOverride = mat, ProcessMode = Node.ProcessModeEnum.Pausable };
        m.Rot = ModelBuilder.BlitzEuler(pitch, yaw, roll); m.Pitch = pitch; m.Yaw = yaw; m.Roll = roll; m.Multiply = multiply;
        m.Position = Units.FromBlitz(b.X, b.Y, b.Z);
        m.ApplyScale();
        parent.AddChild(m);
        if (Capped)
        {
            Fresh?.Add(m);
            _runtime.Enqueue(m);
            while (_runtime.Count > Cap) { var old = _runtime.Dequeue(); if (GodotObject.IsInstanceValid(old) && !old.IsQueuedForDeletion()) old.QueueFree(); }
        }
        return m;
    }
}

/// <summary>One decal and its UpdateDecals state.</summary>
public partial class CbDecal : MeshInstance3D
{
    public int Id;
    public float Pitch, Yaw, Roll;
    public bool Multiply;
    /// <summary>Whose it is (a player's own blood drops are made on their machine too).</summary>
    public Node3D? From;
    /// <summary>Every decal in the world, for the save (CB saves its decals; without them a loaded game lost
    /// SCP-106's sinkhole marks, user report 2026-12-12).</summary>
    public static readonly System.Collections.Generic.List<CbDecal> Live = new();
    public override void _EnterTree() => Live.Add(this);
    public override void _ExitTree() => Live.Remove(this);
    public float Size = 1, MaxSize = 1, Alpha = 1, Timer;
    // (one that's done growing, fading and ageing stops ticking until one of these is set again: a hundred stains lay about doing
    // nothing seventy times a second; perf 2026-12-24)
    float _sizeChange, _alphaChange, _lifetime;
    public float SizeChange { get => _sizeChange; set { _sizeChange = value; if (value != 0) SetPhysicsProcess(true); } }
    public float AlphaChange { get => _alphaChange; set { _alphaChange = value; if (value != 0) SetPhysicsProcess(true); } }
    public float Lifetime { get => _lifetime; set { _lifetime = value; if (value > 0) SetPhysicsProcess(true); } }
    public Basis Rot = Basis.Identity;
    static readonly System.Random Rng = new();

    public void ApplyScale() => Basis = Rot.Scaled(Vector3.One * Size);

    /// <summary>Grow: de\Size = s : de\SizeChange = c (: de\MaxSize = m : de\Timer = t).</summary>
    public CbDecal Grow(float sizeChange, float maxSize = 1, float timer = 0)
    {
        SizeChange = sizeChange; MaxSize = maxSize; Timer = timer;
        return this;
    }

    /// <summary>Fade in: d\Alpha = a : d\AlphaChange = c.</summary>
    public CbDecal Fade(float alpha, float alphaChange)
    {
        Alpha = alpha; AlphaChange = alphaChange;
        SetAlpha();
        return this;
    }

    void SetAlpha() { if (MaterialOverride is StandardMaterial3D m) m.AlbedoColor = m.AlbedoColor with { A = Alpha }; }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Decals");
        const float fps = 1f;
        if (SizeChange != 0)
        {
            Size += SizeChange * fps;
            ApplyScale();
            if (Id == 0)
            {
                // the corrosion spreads: another stain at a random point within its radius, with a decay sound
                if (Timer <= 0)
                {
                    float angle = Rng.Next(0, 361), r = (float)Rng.NextDouble() * Size, k = Units.BlitzToMeters;
                    var p = Position / k;
                    var d2 = Decals.Spawn(GetParent(), 1, new Vector3(p.X + Mathf.Cos(Mathf.DegToRad(angle)) * r, p.Y - 0.0005f, -p.Z + Mathf.Sin(Mathf.DegToRad(angle)) * r),
                        Pitch, Rng.Next(0, 360), Roll, 0.1f + (float)Rng.NextDouble() * 0.4f);
                    if (d2 != null) { Sfx.Play3D(d2, $"SFX\\SCP\\106\\Decay{Rng.Next(1, 4)}.ogg", 10, 0.1f + (float)Rng.NextDouble() * 0.4f); }
                    Timer = Rng.Next(50, 101);
                }
                else Timer -= fps;
            }
            if (Size >= MaxSize) { SizeChange = 0; Size = MaxSize; ApplyScale(); }
        }
        if (AlphaChange != 0)
        {
            Alpha = Mathf.Min(Alpha + fps * AlphaChange, 1);
            SetAlpha();
        }
        if (Lifetime > 0) Lifetime = Mathf.Max(Lifetime - fps, 5);
        if (Size <= 0 || Alpha <= 0 || Lifetime == 5) QueueFree();
        else if (SizeChange == 0 && (AlphaChange == 0 || AlphaChange > 0 && Alpha >= 1) && Lifetime <= 0) SetPhysicsProcess(false);
    }
}
