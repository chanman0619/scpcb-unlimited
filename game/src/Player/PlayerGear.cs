using System.Collections.Generic;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Player;

/// <summary>What a co-op player visibly wears and carries (user 2026-12-21: "show when players are holding a gun. also put
/// visible equipment on a player if it is in their inventory").</summary>
[System.Flags]
public enum GearBits : ushort
{
    None = 0, GasMask = 1, Hazmat = 2, Vest = 4, HeavyVest = 8, NightVision = 16, Bandolier = 32, MedBag = 64, Gun = 128, Mask1499 = 256, Remote = 512, Flamer = 1024, Isolation = 2048,
    /// <summary>SCP-180 on their head: which of its looks, counted from one, in three bits.</summary>
    HatA = 4096, HatB = 8192, HatC = 16384,
    /// <summary>SCP-189: hair that moves.</summary>
    Hair = 32768,
}

/// <summary>
/// The gear on another player's body (PlayerAvatar): a P90 in the hand, a gas mask or SCP-1499 over the face, night
/// vision goggles, a hazmat suit (the body yellow, a hood and visor), a ballistic vest, the bandolier's rounds across
/// chest and back, the medical bag on the hip on its strap. Worn things come from the player's Wearing flags, carried
/// ones (bandolier, medical bag) from the inventory, the gun from what they hold. The host works it out for everyone
/// (Of) and sends it with the world (GameRoot.Net); a joiner draws what it's told.
/// </summary>
public sealed class PlayerGear
{
    public static GearBits Of(PlayerController p, Inventory? inv)
    {
        var g = GearBits.None;
        if (p.WearingHazmat > 0) g |= GearBits.Hazmat; else if (p.Isolation) g |= GearBits.Hazmat | GearBits.Isolation;
        else if (p.WearingGasMask > 0) g |= GearBits.GasMask;
        if (p.Wearing1499 > 0) g |= GearBits.Mask1499;
        if (p.WearingVest == 1) g |= GearBits.Vest; else if (p.WearingVest > 1) g |= GearBits.HeavyVest;
        if (p.WearingNightVision > 0) g |= GearBits.NightVision;
        if (inv != null)
        {
            foreach (var s in inv.Slots)
            {
                if (s == null) continue;
                if (s.Data.TempName == ScpcbD.World.Guns.Bandolier) g |= GearBits.Bandolier;
                else if (s.Data.TempName == "medbag") g |= GearBits.MedBag;
            }
            if (ScpcbD.World.Guns.IsGun(inv.SelectedItem?.Data.TempName) || inv.SelectedItem?.Data.TempName == ScpcbD.Annex.Scp127.Temp) g |= GearBits.Gun; else if (inv.SelectedItem?.Data.TempName == ScpcbD.Annex.FlameGun.Gun) g |= GearBits.Flamer;
            if (inv.SelectedItem?.Data.TempName == ScpcbD.Annex.Scp115.RcTemp) g |= GearBits.Remote;   // SCP-115-2, in both hands
        }
        if (p.Hair189 > 0) g |= GearBits.Hair;
        if (p.Hat180 && inv != null) g |= (GearBits)(ScpcbD.Annex.Scp180.Carried(inv) * (int)GearBits.HatA);
        return g;
    }

    readonly Node3D _model;
    readonly List<Node> _made = new();
    Node3D? _gun;
    Node3D? _remote; ArmPose? _arms;
    Skeleton3D? _sk; int _hand = -2;
    public GearBits Shown { get; private set; } = GearBits.None;

    public PlayerGear(Node3D model) { _model = model; }

    static StandardMaterial3D Mat(Color c, float rough = 0.7f, float metal = 0, float alpha = 1, bool glow = false)
    {
        var m = new StandardMaterial3D { AlbedoColor = new Color(c, alpha), Roughness = rough, Metallic = metal };
        if (alpha < 1) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        if (glow) { m.EmissionEnabled = true; m.Emission = c; m.EmissionEnergyMultiplier = 1.5f; }
        return m;
    }

    static MeshInstance3D Part(Mesh m, Material mat, Vector3 at, Basis? b = null)
        => new() { Mesh = m, MaterialOverride = mat, Transform = new Transform3D(b ?? Basis.Identity, at), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

    static readonly Basis Face = new(Vector3.Right, Mathf.Pi / 2);   // a cylinder's axis (y) turned to point out of the face (z)

    /// <summary>A gas mask (the 1499 one darker): a rubber face piece over nose and mouth, two round eyepieces, a filter
    /// at the chin. Mark space: origin at the eyes, x right, y up, -z front.</summary>
    static Node3D GasMask(float H, bool scp1499)
    {
        var root = new Node3D { Name = scp1499 ? "Mask1499" : "GasMask" };
        var rubber = Mat(scp1499 ? new Color(0.1f, 0.09f, 0.08f) : new Color(0.16f, 0.17f, 0.16f), 0.8f);
        var lens = Mat(new Color(0.05f, 0.06f, 0.07f), 0.1f, 0.6f);
        var metal = Mat(new Color(0.13f, 0.135f, 0.13f), 0.9f);
        root.AddChild(Part(new SphereMesh { Radius = 0.052f * H, Height = 0.11f * H, RadialSegments = 16, Rings = 10 }, rubber, new Vector3(0, -0.022f * H, -0.004f * H),
            Basis.FromScale(new Vector3(1f, 1.05f, 0.72f))));
        foreach (float sd in new[] { -1f, 1f })
        {
            var c = new Vector3(sd * 0.0175f * H, 0.002f * H, -0.032f * H);
            root.AddChild(Part(new CylinderMesh { TopRadius = 0.0125f * H, BottomRadius = 0.0125f * H, Height = 0.005f * H, RadialSegments = 16 }, lens, c, Face));
            root.AddChild(Part(new TorusMesh { InnerRadius = 0.0118f * H, OuterRadius = 0.0148f * H, Rings = 16, RingSegments = 6 }, metal, c, Face));
        }
        // the filter canister, out from the chin
        root.AddChild(Part(new CylinderMesh { TopRadius = 0.017f * H, BottomRadius = 0.019f * H, Height = 0.03f * H, RadialSegments = 14 }, metal,
            new Vector3(0, -0.058f * H, -0.05f * H), new Basis(Vector3.Right, Mathf.Pi / 2 + 0.5f)));
        // the head strap
        root.AddChild(Part(new TorusMesh { InnerRadius = 0.058f * H, OuterRadius = 0.064f * H, Rings = 24, RingSegments = 4 }, rubber,
            new Vector3(0, 0.0f, 0.04f * H), Basis.FromScale(new Vector3(1, 1, 1.15f)) * new Basis(Vector3.Right, 0.25f)));
        return root;
    }

    /// <summary>Night vision goggles: a housing over the eyes, two tubes with green lenses, a strap.</summary>
    static Node3D Goggles(float H)
    {
        var root = new Node3D { Name = "Goggles" };
        var body = Mat(new Color(0.1f, 0.11f, 0.1f), 0.6f, 0.2f);
        root.AddChild(Part(new BoxMesh { Size = new Vector3(0.075f, 0.03f, 0.03f) * H }, body, new Vector3(0, 0.004f * H, -0.02f * H)));
        foreach (float sd in new[] { -1f, 1f })
        {
            root.AddChild(Part(new CylinderMesh { TopRadius = 0.012f * H, BottomRadius = 0.013f * H, Height = 0.038f * H, RadialSegments = 14 }, body, new Vector3(sd * 0.018f * H, 0.004f * H, -0.048f * H), Face));
            root.AddChild(Part(new CylinderMesh { TopRadius = 0.0105f * H, BottomRadius = 0.0105f * H, Height = 0.002f * H, RadialSegments = 14 }, Mat(new Color(0.2f, 1f, 0.3f), 0.2f, 0, 1, true),
                new Vector3(sd * 0.018f * H, 0.004f * H, -0.068f * H), Face));
        }
        root.AddChild(Part(new TorusMesh { InnerRadius = 0.058f * H, OuterRadius = 0.063f * H, Rings = 24, RingSegments = 4 }, body,
            new Vector3(0, 0.01f * H, 0.035f * H), Basis.FromScale(new Vector3(1, 1, 1.15f))));
        return root;
    }

    /// <summary>The hazmat hood's visor: a dark clear face plate.</summary>
    static Node3D Visor(float H)
    {
        var root = new Node3D { Name = "Visor" };
        root.AddChild(Part(new SphereMesh { Radius = 0.05f * H, Height = 0.1f * H, RadialSegments = 16, Rings = 8 }, Mat(new Color(0.55f, 0.62f, 0.66f), 0.05f, 0.2f, 0.35f),
            new Vector3(0, -0.018f * H, -0.03f * H), Basis.FromScale(new Vector3(0.95f, 1.1f, 0.5f))));
        return root;
    }

    /// <summary>The medical bag on the right hip: a white case with a red cross on its side.</summary>
    static Node3D MedBag(float H)
    {
        var root = new Node3D { Name = "MedBag" };
        root.AddChild(Part(new BoxMesh { Size = new Vector3(0.06f, 0.09f, 0.13f) * H }, Mat(new Color(0.78f, 0.78f, 0.74f), 0.75f), Vector3.Zero));
        var red = Mat(new Color(0.75f, 0.06f, 0.05f), 0.5f);
        root.AddChild(Part(new BoxMesh { Size = new Vector3(0.002f, 0.055f, 0.018f) * H }, red, new Vector3(0.031f * H, 0, 0)));
        root.AddChild(Part(new BoxMesh { Size = new Vector3(0.002f, 0.018f, 0.055f) * H }, red, new Vector3(0.031f * H, 0, 0)));
        return root;
    }

    /// <summary>Shows exactly <paramref name="g"/> (rebuilt when it changes). <paramref name="forward"/>: the way the body faces.</summary>
    public void Set(GearBits g, Vector3 forward)
    {
        if (g == Shown) return;
        foreach (var n in _made) if (GodotObject.IsInstanceValid(n)) n.QueueFree();
        _made.Clear();
        if (_gun != null && GodotObject.IsInstanceValid(_gun)) _gun.QueueFree();
        _gun = null; _remote = null;
        Shown = g;
        void Add(Node? n) { if (n != null) _made.Add(n); }
        if (g.HasFlag(GearBits.Hazmat))
        {
            Add(LeaderMarks.AttachShell(_model, forward, LeaderMarks.Style.Hood, Mat(g.HasFlag(GearBits.Isolation) ? new Color(0.84f, 0.88f, 0.9f) : new Color(0.84f, 0.7f, 0.12f), 0.75f)));
            Add(LeaderMarks.AttachAtEyes(_model, forward, Visor));
        }
        else if (g.HasFlag(GearBits.GasMask)) Add(LeaderMarks.AttachAtEyes(_model, forward, h => GasMask(h, false)));
        if (g.HasFlag(GearBits.Mask1499) && !g.HasFlag(GearBits.GasMask)) Add(LeaderMarks.AttachAtEyes(_model, forward, h => GasMask(h, true)));
        if (g.HasFlag(GearBits.NightVision) && !g.HasFlag(GearBits.Hazmat)) Add(LeaderMarks.AttachAtEyes(_model, forward, Goggles));
        if (((int)g >> 12 & 7) is > 0 and var hat) Add(ScpcbD.Annex.Scp180.Fitted(_model, forward, hat - 1, g.HasFlag(GearBits.Hazmat) ? 1.14f : 1));
        if (g.HasFlag(GearBits.Hair) && !g.HasFlag(GearBits.Hazmat)) Add(ScpcbD.Annex.AnnexHair.On(_model, forward, (int)(_model.GetParent()?.Name.ToString().Hash() ?? 0)));
        if (g.HasFlag(GearBits.Vest)) Add(LeaderMarks.AttachShell(_model, forward, LeaderMarks.Style.Vest, Mat(new Color(0.16f, 0.19f, 0.22f), 0.85f)));
        if (g.HasFlag(GearBits.HeavyVest)) Add(LeaderMarks.AttachShell(_model, forward, LeaderMarks.Style.HeavyVest, Mat(new Color(0.12f, 0.13f, 0.12f), 0.9f)));
        if (g.HasFlag(GearBits.Bandolier)) Add(LeaderMarks.AttachShell(_model, forward, LeaderMarks.Style.Sash, LeaderMarks.AmmoMaterial()));
        if (g.HasFlag(GearBits.MedBag))
        {
            Add(LeaderMarks.AttachShell(_model, forward, LeaderMarks.Style.Strap, Mat(new Color(0.32f, 0.22f, 0.13f), 0.8f)));
            Add(LeaderMarks.AttachAtHip(_model, forward, new Vector3(0.115f, -0.05f, 0.0f), MedBag));
        }
        if (g.HasFlag(GearBits.Gun) && ScpcbD.World.Guns.MakeMesh() is { } gun)
        {
            gun.TopLevel = true;
            gun.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _model.AddChild(gun);
            _gun = gun;
        }
        else if (g.HasFlag(GearBits.Flamer) && ScpcbD.Annex.AnnexModels.Make(ScpcbD.Annex.FlameGun.Gun) is { } fl) { fl.TopLevel = true; _model.AddChild(fl); _gun = fl; }
        if (g.HasFlag(GearBits.Remote) && ScpcbD.Annex.AnnexModels.Make("rc115") is { } rc)
        {
            _remote = new Node3D { Name = "Remote115", TopLevel = true }; _remote.AddChild(rc); rc.Scale = Vector3.One * 1.25f;
            _model.AddChild(_remote); _made.Add(_remote);
            _arms ??= ArmPose.For(_model);
        }
    }

    /// <summary>Each tick after the pose: the gun in the right hand, barrel along the way the body faces, tipped down.</summary>
    public void Follow(float yaw)
    {
        if (_remote != null && GodotObject.IsInstanceValid(_remote)) { if (_arms != null) _remote.GlobalTransform = _arms.Hold(yaw, 0.27f); else _remote.Visible = false; }
        if (_gun == null || !GodotObject.IsInstanceValid(_gun)) return;
        if (_hand == -2)
        {
            _sk = _model.FindChildren("*", "Skeleton3D", true, false).Count > 0 ? (Skeleton3D)_model.FindChildren("*", "Skeleton3D", true, false)[0] : null;
            _hand = -1;
            if (_sk != null)
                foreach (var h in new[] { "R_Hand", "Hand.R", "RHand", "R Hand", "Hand_R" })
                    for (int i = 0; i < _sk.GetBoneCount() && _hand < 0; i++)
                        if (_sk.GetBoneName(i).Contains(h, System.StringComparison.OrdinalIgnoreCase)) _hand = i;
        }
        if (_sk == null || _hand < 0) { _gun.Visible = false; return; }
        var hand = (_sk.GlobalTransform * _sk.GetBoneGlobalPose(_hand)).Origin;
        var basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -0.35f);
        var fwd = basis * Vector3.Forward;
        _gun.GlobalTransform = new Transform3D(basis, hand + fwd * 0.12f + Vector3.Up * 0.03f);
    }
}
