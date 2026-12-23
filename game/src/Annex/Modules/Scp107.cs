using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-107 "The Turtle Shell" (RichardJ28). User-approved card 2026-12-22. An LCZ Level 4 cell five metres square: the shell in
/// a clear perspex case on a one metre pedestal, a floor drain, plants grown too big in its rain. Any cup or found liquid poured
/// in falls as rain round whoever carries it for about a minute, with a dry spot in the middle, its edge glowing red. Water puts
/// out fires, washes blood away, covers footsteps, leaves puddles for SCP-054 and draws SCP-075; coffee and drink reach
/// everyone; acid burns people and SCPs; red ice (SCP-009) starts an outbreak.
/// </summary>
public sealed class Scp107 : AnnexModule
{
    public override string Number => "107";
    public override string Title => "The Turtle Shell";
    public override string ObjectClass => "Safe";
    public override float Width => 6.4f;
    public override float Depth => 9.2f;
    public override int EntranceKey => 4;

    const float H = 3.4f, Wall = 3.6f, Lasts = 60, Outer = 4.5f, Dry = 0.9f;
    const string Temp = "shell107";
    static readonly Vector3 PedAt = new(0, 0, 6.6f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum Kind { Plain, Water, Coffee, Alcohol, Acid, Fire, Blood, RedIce, Cure }
    Kind _kind;
    float _rainT, _tickT, _puddleT, _soak;
    string _liquid = "";
    CpuParticles3D? _rain, _splash;
    AudioStreamPlayer3D? _snd;
    Node3D? _at;                             // follows the shell: rain, sound
    ItemNode? _shell;
    Node3D _lid = null!;
    bool _open;
    readonly Dictionary<NpcHuman, float> _wet = new();
    readonly List<Vector3> _ice = new();

    public override (Vector3 eye, Vector3 at) Photo => (PedAt + new Vector3(-0.45f, 0, -1.05f), PedAt + new Vector3(0, 1.06f, 0));
    public override float? PhotoFov => 22;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, wall, new AnnexKit.Hole(hw - 1.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 0.4f, 2.2f, 1.1f, 2.2f, true));
        Door(new Vector3(-1.5f, 0, Wall), 0, keycard: 4);
        Kit.Light(new Vector3(0, H - 0.15f, 1.9f), new Color(1f, 0.97f, 0.92f), 0.9f, 6);
        Kit.Light(new Vector3(0, H - 0.15f, 6.5f), new Color(0.97f, 1f, 0.95f), 1.2f, 8);

        // the pedestal and its perspex case, the lid hinged at the back
        var st = AnnexModels12.Steel; var dk = AnnexModels12.Dark;
        Kit.Box(PedAt + new Vector3(0, 0.03f, 0), new Vector3(0.62f, 0.06f, 0.62f), dk, 1f, true);
        Kit.Box(PedAt + new Vector3(0, 0.51f, 0), new Vector3(0.46f, 0.9f, 0.46f), AnnexMesh.Solid(new Color(0.62f, 0.62f, 0.58f), 0.9f), 1f, true);
        Kit.Box(PedAt + new Vector3(0, 0.98f, 0), new Vector3(0.6f, 0.04f, 0.6f), st, 1f, true);
        var gl = AnnexMesh.Glass;
        foreach (int s in new[] { -1, 1 })
        {
            AnnexMesh.Box(Root, PedAt + new Vector3(s * 0.25f, 1.135f, 0), new Vector3(0.008f, 0.27f, 0.5f), gl);
            AnnexMesh.Box(Root, PedAt + new Vector3(0, 1.135f, s * 0.246f), new Vector3(0.492f, 0.27f, 0.008f), gl);
            foreach (int z in new[] { -1, 1 }) AnnexMesh.Box(Root, PedAt + new Vector3(s * 0.267f, 1.135f, z * 0.252f), new Vector3(0.018f, 0.278f, 0.018f), st);
        }
        _lid = new Node3D { Position = PedAt + new Vector3(0, 1.276f, 0.25f) }; Root.AddChild(_lid);
        AnnexMesh.Box(_lid, new Vector3(0, 0.004f, -0.25f), new Vector3(0.51f, 0.008f, 0.51f), gl);
        AnnexMesh.Box(_lid, new Vector3(0, 0.014f, -0.47f), new Vector3(0.1f, 0.014f, 0.02f), st);
        if (ScpcbD.Core.CmdArgs.All.Contains("--loadshot")) _lid.Visible = false;   // its glare hides the shell under the photo lamp
        Turn(Item("SCP-107", Temp, PedAt + new Vector3(0, 1.012f, 0)), 35);
        ClickBox(PedAt + new Vector3(0, 1.14f, 0), new Vector3(0.27f, 0.16f, 0.27f), 1.5f, () => { _open = true; Sound("SFX\\Interact\\LeverFlip.ogg", PedAt + Vector3.Up, 5, 0.4f); }, () => !_open);

        Model("drain093", new Vector3(0, 0.004f, 5.1f), 0);
        // the plants: the rain has done them good
        Tree(new Vector3(-2.3f, 0.32f, 8.1f), 0.9f, 107, H, 0.5f, 0.07f, 3);
        foreach (var (x, z, s) in new[] { (-2.3f, 8.1f, 1.15f), (2.35f, 8.3f, 1f), (2.4f, 5.0f, 0.8f), (-2.55f, 5.9f, 0.8f) })
        {
            AnnexMesh.Inst(AnnexMesh.Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.17f, 0), new Vector2(0.23f, 0.34f), new Vector2(0.25f, 0.35f), new Vector2(0.25f, 0.39f), new Vector2(0.21f, 0.39f), new Vector2(0.205f, 0.34f), new Vector2(0.001f, 0.34f) }, 24), AnnexMesh.Solid(new Color(0.5f, 0.27f, 0.17f), 0.92f), Root, new Vector3(x, 0.002f, z), null, Vector3.One * s);
            AnnexMesh.Cyl(Root, new Vector3(x, 0.335f * s, z), 0.2f * s, 0.03f, AnnexMesh.Solid(new Color(0.11f, 0.08f, 0.05f), 1f));
            Kit.Volume(new Vector3(x, 0.2f, z), new Vector3(0.45f * s, 0.4f * s, 0.45f * s));
            var rng = new Random((int)(x * 100 + z)); for (int i = 0; i < 4; i++) LeafClump(new Vector3(x + (float)rng.NextDouble() * 0.3f - 0.15f, 0.5f * s + i * 0.16f, z + (float)rng.NextDouble() * 0.3f - 0.15f), 0.75f * s, rng);
        }
        Kit.Plate("KEEP DRY\nNO LIQUIDS PAST THIS DOOR", new Vector3(-1.5f, 2.75f, Wall - WallT / 2 - 0.004f), 180, 0.95f, AnnexPlates.Style.Danger);
        Model("desk", new Vector3(2.2f, 0, 1.1f), 180, true);
        Doc("Document SCP-107", DocText, new Vector3(2.0f, 0.79f, 1.15f));
        Doc("SCP-107 Rain Test Log", TestLog, new Vector3(2.55f, 0.79f, 1.1f));
        Model("beaker107", new Vector3(2.2f, 0.765f, 0.86f), 180);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.2f, 0, 1.95f), 12, 1f, true);
        // where the last rain came down: a pale ring on the concrete, the middle dry; gutters to the drain
        var wash = AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.3f), 0.6f);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 1.55f, 0.004f, 5.1f), new Vector3(2.5f, 0.005f, 0.09f), AnnexModels12.Dark, 1f, false);
        for (int i = 0; i < 9; i++) AnnexMesh.Inst(AnnexMeshX.Puddle(0.22f + i % 3 * 0.09f, 700 + i, 20, 0.004f), wash, Root, PedAt + new Vector3(Mathf.Cos(i * 0.7f) * (1.2f + i % 2 * 0.35f), 0.003f, Mathf.Sin(i * 0.7f) * (1.2f + i % 2 * 0.3f)));
        // sprinkler pipes, capped off
        AnnexMesh.Cyl(Root, new Vector3(-1.9f, H - 0.16f, 6.4f), 0.03f, 5f, AnnexMesh.Solid(new Color(0.45f, 0.1f, 0.07f), 0.8f), new Vector3(90, 0, 0), 14);
        foreach (float z in new[] { 4.6f, 6.4f, 8.2f }) { AnnexMesh.Cyl(Root, new Vector3(-1.9f, H - 0.24f, z), 0.018f, 0.12f, AnnexModels12.Steel); AnnexMesh.Cyl(Root, new Vector3(-1.9f, H - 0.32f, z), 0.028f, 0.04f, AnnexModels12.Dark, null, 6); }
        var cup = Item("cup", "cup", new Vector3(1.55f, 0.8f, 1.05f)); Fill(cup, "Cup of Water", 180, 205, 220, 0.4f);

        var prev = Inventory.ExtraCombine;
        Inventory.ExtraCombine = (inv, sel, target) => Combine(sel, target) || prev?.Invoke(inv, sel, target) == true;
    }

    static void Fill(ItemNode cup, string name, int r, int g, int b, float a) { cup.Data.Name = name; cup.Data.R = r; cup.Data.G = g; cup.Data.B = b; cup.Data.A = a; }

    ItemNode? TheShell()
    {
        if (_shell != null && GodotObject.IsInstanceValid(_shell) && !_shell.IsQueuedForDeletion()) return _shell;
        return _shell = Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion() && i.Data.TempName == Temp);
    }

    static bool IsLiquid(ItemNode n) => n.Data.TempName is "cup" or "cup075" or "scp006" or "canteen109";

    // ---------------------------------------------------------------- pouring

    bool Combine(ItemNode sel, ItemNode target)
    {
        var shell = sel.Data.TempName == Temp ? sel : target.Data.TempName == Temp ? target : null;
        if (shell == null) return false;
        var liq = shell == sel ? target : sel;
        if (!IsLiquid(liq)) { Say(liq.Data.TempName == "emptycup" ? "The cup's empty." : "It only takes liquids.", 3); return true; }
        Pour(shell, liq);
        return true;
    }

    void Pour(ItemNode shell, ItemNode cup)
    {
        if (_rainT > 0) { Say($"It's still raining. The shell is wet with {_liquid}, and won't take any more yet.", 4); return; }
        string name = cup.Data.TempName switch { "cup075" => "scp-075 secretion", "scp006" => "scp-006", "canteen109" => "water", _ => Scp294.Strip(cup.Data.Name) };
        var col = cup.Data.TempName switch { "cup075" => new Color(0.4f, 0.45f, 0.2f), "scp006" or "canteen109" => new Color(0.7f, 0.82f, 0.88f), _ => new Color(cup.Data.R / 255f, cup.Data.G / 255f, cup.Data.B / 255f) };
        _shell = shell;
        if (cup.Data.TempName is "cup" or "cup075")
        {
            if (ItemTemplates.Find("Empty Cup", "emptycup") is { } et) { cup.Data.Template = et; cup.Data.Name = et.Name; }
            if (cup.Model.GetNodeOrNull<Node3D>("Liquid") is { } l) l.Visible = false;
        }
        else if (cup.Data.TempName == "scp006") Inv.RemoveItem(cup);
        Start(name, col);
    }

    static Kind Of(string n)
    {
        bool Has(params string[] w) => w.Any(x => n.Contains(x));
        if (n == "scp-006") return Kind.Cure;
        if (Has("red ice")) return Kind.RedIce;
        if (Has("lava", "magma", "molten")) return Kind.Fire;
        if (Has("acid", "aqua regia", "secretion", "corrosive", "bleach", "venom", "106")) return Kind.Acid;
        if (Has("coffee", "espresso", "energy", "red bull", "euroshopper", "joe")) return Kind.Coffee;
        if (Has("alcohol", "ethanol", "spirit", "vodka", "beer", "lager", "wine", "whisk", "scotch", "tequila", "gin", "champagne", "cider", "cocktail", "cosmopolitan", "grog", "colada", "wplj", "white port")) return Kind.Alcohol;
        if (Has("blood")) return Kind.Blood;
        if (Has("water", "tears", "tear", "tea")) return Kind.Water;
        return Kind.Plain;
    }

    void Start(string name, Color col)
    {
        _kind = Of(name); _liquid = name; _rainT = Lasts; _soak = 0; _wet.Clear(); _ice.Clear();
        StopFx();
        _at = new Node3D { Name = "Rain107" }; A.AddChild(_at);
        col = col.Lerp(Colors.White, 0.15f);
        var mat = new StandardMaterial3D { AlbedoColor = new Color(col.R, col.G, col.B, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = _kind == Kind.Fire ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel, Roughness = 0.3f };
        CpuParticles3D Ring(int amount, float life, Mesh mesh) => new()
        {
            Amount = amount, Lifetime = life, Preprocess = 0.3f, LocalCoords = false, Mesh = mesh, EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring,
            EmissionRingAxis = Vector3.Up, EmissionRingRadius = Outer, EmissionRingInnerRadius = Dry + 0.1f, EmissionRingHeight = 0.05f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _rain = Ring(900, 0.42f, new BoxMesh { Size = new Vector3(0.006f, 0.16f, 0.006f), Material = mat });
        _rain.Direction = Vector3.Down; _rain.Spread = 1.5f; _rain.InitialVelocityMin = 5.4f; _rain.InitialVelocityMax = 6.4f; _rain.Gravity = new Vector3(0, -5, 0);
        _splash = Ring(420, 0.22f, new SphereMesh { Radius = 0.009f, Height = 0.018f, RadialSegments = 4, Rings = 2, Material = mat });
        _splash.Direction = Vector3.Up; _splash.Spread = 55; _splash.InitialVelocityMin = 0.5f; _splash.InitialVelocityMax = 1.2f; _splash.Gravity = new Vector3(0, -8, 0);
        _at.AddChild(_rain); _at.AddChild(_splash);
        Follow();
        var snd = Sfx.Get(AnnexMesh.AssetPath("rain107.wav"))?.Duplicate() as AudioStreamWav;
        if (snd != null) { snd.LoopMode = AudioStreamWav.LoopModeEnum.Forward; snd.LoopEnd = (int)(snd.GetLength() * snd.MixRate); _snd = new AudioStreamPlayer3D { Stream = snd, MaxDistance = 18, UnitSize = 4, Autoplay = true, Position = Vector3.Up * 1.2f }; _at.AddChild(_snd); }
        Say(_kind switch
        {
            Kind.RedIce => "It goes in without a sound. Red sleet starts to fall, and where it lands it doesn't melt. It grows.",
            Kind.Acid => "The shell drinks it. The rain that starts to fall smokes where it lands. Stay in the middle.",
            Kind.Fire => "The shell drinks it. The ceiling starts to drip fire.",
            Kind.Cure => "The shell drinks it. The rain is cool and smells of nothing at all. Things stop hurting.",
            _ => $"The shell drinks it all, and its edge starts to glow. It begins to rain {_liquid}, indoors, everywhere but on you.",
        }, 6);
        if (Log) GD.Print($"[107] rain: {name} ({_kind})");
    }

    void StopFx() { if (_at != null && GodotObject.IsInstanceValid(_at)) _at.QueueFree(); _at = null; _rain = _splash = null; _snd = null; }

    PlayerController? Carrier(ItemNode s) { foreach (var p in Players.All) using (Players.FocusOn(p)) if (Inv.Slots.Contains(s)) return p; return null; }

    /// <summary>The middle of the rain, on the floor (world): whoever carries the shell, or the shell itself.</summary>
    Vector3 Middle()
    {
        if (TheShell() is not { } s) return Root.GlobalPosition;
        if (s.Data.Picked && Carrier(s) is { } p) return p.GlobalPosition + Vector3.Down * 0.66f;
        return s.GlobalPosition with { Y = AnnexWorld.Floor(A, s.GlobalPosition) };
    }

    void Follow()
    {
        if (_at == null || _rain == null || _splash == null) return;
        var m = Middle();
        _at.GlobalPosition = m;
        var up = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(m + Vector3.Up * 0.5f, m + Vector3.Up * 6, 1));
        float h = up.Count > 0 ? Mathf.Min(((Vector3)up["position"]).Y - m.Y - 0.12f, 3f) : 3f;
        _rain.Position = Vector3.Up * h; _rain.Lifetime = Mathf.Max(0.15f, (h - 0.1f) / 7f);
        _splash.Position = Vector3.Up * 0.02f;
    }

    // ---------------------------------------------------------------- what the rain does

    bool Under(Vector3 mid, Vector3 feet, out float d) { d = new Vector2(feet.X - mid.X, feet.Z - mid.Z).Length(); return d < Outer && Mathf.Abs(feet.Y - mid.Y) < 2 && AnnexWorld.Clear(A, mid + Vector3.Up * 0.3f, feet + Vector3.Up * 0.3f); }

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        _lid.RotationDegrees = new Vector3(Mathf.MoveToward(_lid.RotationDegrees.X, _open ? 100 : 0, dt * 150), 0, 0);
        TickIce(dt);
        if (_rainT <= 0) { if (_glow != 0) Glow(0); return; }
        _rainT -= dt;
        Follow(); Glow(Mathf.Min(1, _rainT / 4) * (0.8f + Mathf.Sin(Time.GetTicksMsec() * 0.004f) * 0.2f));
        if (_rainT < 0.5f && _rain != null) { _rain.Emitting = false; _splash!.Emitting = false; }
        if (_snd != null) _snd.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(_rainT / 3, 0.01f, 1));
        if (_rainT <= 0) { StopFx(); SayNear(Middle(), "The last of it patters out. The shell's edge goes dark.", 4); return; }
        var mid = Middle();
        if ((_tickT += dt) < 0.5f) return;
        _tickT = 0; _soak += 0.5f;
        bool wet = _kind is Kind.Water or Kind.Plain or Kind.Coffee or Kind.Blood or Kind.Cure;
        if (wet) { if (AnnexFires.Near(mid, Outer) != null && AnnexFires.Douse(mid, Outer) is > 0 and var n) { SayNear(mid, "The rain hisses down on the fire and puts it out.", 4); if (Log) GD.Print($"[107] {n} fires out"); } }
        else if (_kind == Kind.Alcohol && AnnexFires.Near(mid, Outer) is { } f) { AnnexFires.Start(A, f.At, Mathf.Min(1.6f, f.R + 0.15f), 12, "SCP-107"); }
        if (_kind is Kind.Water) { int w = AnnexPour.Wash(mid, Outer); if (w > 0 && Log) GD.Print($"[107] washed {w} stains"); }
        if ((_puddleT += 0.5f) >= 3)
        {
            _puddleT = 0;
            float a = Rnd(0, Mathf.Tau), r = Rnd(1.4f, Outer - 0.6f); var at = mid + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r);
            if (AnnexWorld.Clear(A, mid + Vector3.Up * 0.3f, at + Vector3.Up * 0.25f))
            {
                if (_kind == Kind.Water) AnnexPour.Water(A, at, Rnd(0.5f, 0.8f));
                else if (_kind == Kind.Fire) AnnexFires.Start(A, at, 0.45f, 10, "SCP-107");
                else if (_kind == Kind.Blood) { var b = ToBlitz(at with { Y = AnnexWorld.Floor(A, at) + 0.006f }); Decals.Spawn(A.GetParent(), 3, b, 90, Rand(0, 360), 0, Rnd(0.2f, 0.4f), 0.9f); }
            }
        }
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible || !Under(mid, h.GlobalPosition + Vector3.Down * 0.64f, out float d) || d < Dry) continue;
            float s = _wet[h] = _wet.GetValueOrDefault(h) + 0.5f;
            switch (_kind)
            {
                case Kind.Acid: h.Hurt(9); h.Fear = 100; if (s == 0.5f) SayNear(h, $"{h.DisplayName}: \"It burns! It's burning! Get it off!\"", 3); break;
                case Kind.Coffee: h.Stamina = 100; h.Fear = Mathf.Max(0, h.Fear - 2); if (s == 3) SayNear(h, $"{h.DisplayName}: \"...Is that coffee?\"", 3); break;
                case Kind.Alcohol: h.Stamina = Mathf.Max(0, h.Stamina - 6); h.Fear = Mathf.Max(0, h.Fear - 3); if (s == 16 && Rand(0, 2) == 0) { h.KnockOut(); SayNear(h, $"{h.DisplayName} sits down in the wet, laughs at something, and goes to sleep.", 4); } break;
                case Kind.Cure: h.Health = Mathf.Min(100, h.Health + 6); break;
                default: if (s == 2) SayNear(h, $"{h.DisplayName}: \"It's raining. We're indoors, and it's raining.\"", 3); break;
            }
        }
        if (_kind == Kind.Acid)
        {
            foreach (var t in NpcHuman.AnnexThreats.ToList()) if (t.IsActive && t.Target != null && Under(mid, t.Node.GlobalPosition, out _)) t.Target.Shot(16);
            foreach (var m in AnnexVoid.Monsters(A).ToList()) if (m is IShootable sh && m.Visible && Under(mid, m.GlobalPosition + Vector3.Down * 0.6f, out _)) sh.Shot(16);
        }
        if (_kind == Kind.RedIce && _soak <= 16 && _soak % 2 == 0)
        {
            float a = Rnd(0, Mathf.Tau), r = Rnd(1.3f, Outer - 0.8f); var at = mid + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (AnnexWorld.Clear(A, mid + Vector3.Up * 0.3f, at + Vector3.Up * 0.3f)) Ice(at with { Y = AnnexWorld.Floor(A, at + Vector3.Up * 0.2f) }, Rnd(0.45f, 0.8f));
        }
    }

    float _iceT;
    void Ice(Vector3 at, float r)
    {
        if (A.Modules.OfType<Scp009>().FirstOrDefault() is not { } nine) return;
        nine.IceAt(at, r); _ice.Add(at);
        if (Log) GD.Print($"[107] red ice at {at:0.0}");
    }

    /// <summary>The outbreak goes on by itself for a while, patch from patch (SCP-009's units melt it again).</summary>
    void TickIce(float dt)
    {
        if (_ice.Count == 0 || _ice.Count >= 22 || (_iceT += dt) < 9) return;
        _iceT = 0;
        var from = _ice[Rand(0, _ice.Count - 1)]; float a = Rnd(0, Mathf.Tau), r = Rnd(0.8f, 1.5f);
        var at = from + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        if (_ice.All(q => q.DistanceTo(at) > 0.6f) && AnnexWorld.Clear(A, from + Vector3.Up * 0.2f, at + Vector3.Up * 0.2f)) Ice(at with { Y = AnnexWorld.Floor(A, at + Vector3.Up * 0.2f) }, Rnd(0.4f, 0.75f));
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && _ice.Any(q => q.DistanceTo(h.GlobalPosition + Vector3.Down * 0.64f) < 0.7f)) { h.Hurt(20, false); h.Fear = 100; }
    }

    public override void PlayerTick(float ft)
    {
        if (_rainT <= 0 || Player.KillTimer < 0) return;
        var mid = Middle();
        if (!Under(mid, Player.GlobalPosition + Vector3.Down * 0.66f, out float d)) return;
        // under the patter nobody hears a footstep
        Player.PlayerSoundVolume = Mathf.Min(Player.PlayerSoundVolume, 0.35f);
        bool wet = d > Dry;
        switch (_kind)
        {
            case Kind.Coffee: Player.Stamina = Mathf.Min(100, Player.Stamina + ft * 0.12f); Player.BlinkTimer = Mathf.Min(560, Player.BlinkTimer + ft * 0.4f); break;
            case Kind.Alcohol: if (_soak > 6) Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 6); if (_soak > 25) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.4f); break;
            case Kind.Acid when wet && Player.WearingHazmat == 0: Player.Injuries += ft * 0.0032f; Player.HurtBy(DeathKind.Burn, mid); Player.DeathMsg = "Subject D-9341: extensive chemical burns, falling from above, indoors. SCP-107 was recovered nearby and has been dried."; break;
            case Kind.Fire when wet: Player.Injuries += ft * 0.004f; Player.HurtBy(DeathKind.Burn, mid); break;
            case Kind.Cure: Player.Injuries = Mathf.Max(0, Player.Injuries - ft * 0.0012f); Player.Bloodloss = Mathf.Max(0, Player.Bloodloss - ft * 0.03f); if (_soak >= 30 && _cured != (int)Player.Slot) { _cured = (int)Player.Slot; AnnexEffects.CureAll(Player); } break;
        }
    }
    int _cured = -1;

    float _glow; StandardMaterial3D? _rimMat;
    void Glow(float k)
    {
        _glow = k;
        if (TheShell()?.Model.FindChild("Rim", true, false) is not MeshInstance3D rim) return;
        if (_rimMat == null) _rimMat = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 0.08f, 0.04f), Roughness = 0.6f, EmissionEnabled = true, Emission = new Color(1f, 0.12f, 0.05f) };
        _rimMat.EmissionEnergyMultiplier = k * 1.6f; rim.MaterialOverride = _rimMat;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Temp) return false;
        Inv.SelectedItem = null;
        Say(_rainT > 0 ? $"It's raining {_liquid}. The middle, where you are, is dry." : "A hollow turtle shell, the edge stained red. Combine a liquid with it to pour it in.", 4);
        return true;
    }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex107.open"] = _open ? "1" : "0";
    public override void LoadLive(Dictionary<string, string> from) { if (from.TryGetValue("Annex107.open", out var o)) _open = o == "1"; _shell = null; }
    public override string Describe() => _rainT > 0 ? $"raining {_liquid} ({_kind}) {_rainT:0}s" : $"dry, ice {_ice.Count}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 14;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 107 {arg}: {s}");
        _tst++;
        if (_tst == 1)
        {
            var s = TheShell()!; Inv.PickItem(s);
            Player.Teleport(W(new Vector3(0, 0.7f, -3f)), Mathf.DegToRad(RootYawDeg)); Player.PitchDeg = 0;
            _tn = Human(NpcHuman.Kind.ClassD, new Vector3(2.2f, 0, -3f), 0, "D-1070"); _tn.Compel(W(new Vector3(2.2f, 0, -3f)));
            var at = W(new Vector3(-2f, 0, -3.4f));
            AnnexFires.Start(A, at with { Y = Root.GlobalPosition.Y }, 0.5f, 60, "test");
            Decals.Spawn(A.GetParent(), 3, ToBlitz(W(new Vector3(-1.4f, 0.006f, -2f))), 90, 0, 0, 0.4f, 1);
            var c = Item("cup", "cup", PlayerLocal); Fill(c, arg == "ice" ? "Cup of red ice" : "Cup of " + arg, 180, 200, 210, 0.5f); Inv.PickItem(c);
            Inv.Combine(c, s);
            P($"{_kind}, cup now {c.Data.Name}, fires {AnnexFires.All.Count(f => !f.Out)} stains {CbDecal.Live.Count(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4)}");
        }
        if (_tst == 12) P($"fires {AnnexFires.All.Count(f => !f.Out)} stains {CbDecal.Live.Count(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4)} water {AnnexWater.Spots.Count(q => q.at.DistanceTo(Player.GlobalPosition) < 6)} ice {_ice.Count} npc hp {_tn!.Health:0} me {Player.Injuries:0.0} volume {Player.PlayerSoundVolume:0.0}");
    }

    const string DocText = @"Item #: SCP-107

Object Class: Safe

Special Containment Procedures: SCP-107 is kept in a cell 5 m square, on a pedestal 1 m high, inside a clear perspex case. No liquid of any kind is to be brought into the cell. Removal requires two Level 4 staff and an approved test plan. If SCP-107 becomes active on site, two Class-D are to carry it out to the loading bay at once, whatever it is raining.

Description: SCP-107 is the hollow upper half of a turtle shell. It does nothing until liquid touches the inside. The liquid is taken up within seconds, although there is nowhere for it to go; the red edge of the shell then glows, and the same liquid begins to fall as rain all around it.

No rain falls close to the shell itself. If SCP-107 is carried, the rain and the dry place in the middle go with it. How long it lasts depends on how much was poured in. Plants grown in the rain do unusually well.

SCP-107 was found buried beside a man, thought to have been a shaman, who died about twenty thousand years ago in what is now Ethiopia.";

    const string TestLog = @"SCP-107 RAIN TESTS

Input: water, one cup, indoors.
Result: about a minute of steady rain. Smoke alarm test two rooms away put out. Nobody in the corridor heard me walk up to them.

Input: coffee, one cup.
Result: rained coffee. Everyone very awake. Carpet ruined.

Input: vodka, one cup.
Result: rained vodka. Test ended early. Guards unfit for duty. NO NAKED FLAMES.

Input: dilute acid, one cup.
Result: the man holding the shell was perfectly all right.

Proposed: SCP-009.
Result: REFUSED. Read that again. Think about what you are asking for.";
}
