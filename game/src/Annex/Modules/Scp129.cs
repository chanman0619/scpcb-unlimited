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
/// SCP-129 "Progressive Fungal Infection" (Quikngruvn). User-approved card 2026-12-22. HCZ quarantine ward, Level 4: a decontamination
/// shower, two glass sick bays, petri racks, a cabinet of antifungals, and a fogged back room where somebody reached the last stage.
/// Caught from coughing people and from spores, unless a gas mask or hazmat suit is on. Stage 1 sniffles; 2 a cough that monsters hear;
/// 3 a short rough fever; 4 suddenly well: faster, never out of breath, no other illness takes hold, and everybody near catches it;
/// 5 swelling, and after a few minutes an end in a cloud of spores. Antifungals cure it up to stage 3, after that only SCP-500 or 006.
/// People and players run through the same stages.
/// </summary>
public sealed partial class Scp129 : AnnexModule
{
    public const string Pill = "antifungal129";
    public override string Number => "129";
    public override string Title => "Progressive Fungal Infection";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 10.4f;
    public override float Depth => 14f;
    public override int EntranceKey => 4;   // quarantine staff with Level 4 clearance (Document #129-A-2)

    const float H = 2.9f, Z1 = 3.6f, Z2 = 9.6f, Hall = 1.62f;   // (1.35 put the end doors' buttons, 1.2 m either side, inside the bay walls: user 2026-12-23)
    // seconds since it was caught at which stages 2, 3, 4 and 5 begin, and the end
    static readonly float[] At = { 100, 230, 320, 560, 700 };
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    float _inf = -1, _exp, _cough = 10, _said; int _told;                                    // each player's own
    sealed class Case { public NpcHuman H = null!; public float T, Cough = 5; }
    readonly Dictionary<NpcHuman, Case> _sick = new(); readonly Dictionary<NpcHuman, float> _exposed = new();
    sealed class Cloud { public Node3D N = null!; public CpuParticles3D P = null!; public Vector3 At; public float T; }
    readonly List<Cloud> _clouds = new(); readonly List<Node3D> _mounds = new(); List<(Node3D? n, float x)>? _breathing; NpcHuman? _p1, _p2; DoorNode _b1 = null!, _b2 = null!, _back = null!; bool _out; float _t, _slow; CpuParticles3D _shower = null!; float _wash = -1;
    static readonly Vector3 ShowerAt = new(-3.9f, 0, 2.6f);

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-3.3f, -0.15f, 1.35f), new Vector3(-3.3f, 1.12f, 0.1f));
    public override float? PhotoFov => 40;

    static int Stage(float t) { if (t < 0) return 0; int s = 1; for (int i = 0; i < 4; i++) if (t >= At[i]) s = i + 2; return s; }

    public static void RegisterItems() => ItemTemplates.Register("Antifungal Tablets", Pill, "annexgen:antifungal129", "annexgen:icon:antifungal129", "", 1f / Units.BlitzToMeters).Snd(0);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg"); var tile = AnnexKit.Mat("tilefloor.jpg");
        Shell(tile, wall, AnnexKit.Mat("ceiling.jpg"), H);
        // front: the lock. Then a hall between two glass bays, then the back room
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, Z1), 0);
        Partition(new Vector3(-hw, 0, Z2), new Vector3(hw, 0, Z2), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 2.1f, 1.5f, 1.05f, 1.95f, true));
        _back = Door(new Vector3(0, 0, Z2), 0, 4);
        float zd = 7.9f, z0 = Z1 + WallT / 2, z9 = Z2 - WallT / 2;
        foreach (int s in new[] { -1, 1 })
        {
            float D(float z) => s < 0 ? z9 - z : z - z0;    // along the partition from its first end (walls run so that both faces show)
            var a = new Vector3(s * Hall, 0, s < 0 ? z9 : z0); var b = new Vector3(s * Hall, 0, s < 0 ? z0 : z9);
            Partition(a, b, H, wall, s < 0 ? new[] { new AnnexKit.Hole(D(zd) - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(D(6.45f), 2.25f, 0.95f, 2.1f, true) } : new[] { new AnnexKit.Hole(D(4.2f), 2.25f, 0.95f, 2.1f, true), new AnnexKit.Hole(D(zd) - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) });
            var dr = Door(new Vector3(s * Hall, 0, zd), 90, 4); if (s < 0) _b1 = dr; else _b2 = dr;
            Model("bed", new Vector3(s * (hw - 0.65f), 0, 5.0f), 0, true); Model("drip129", new Vector3(s * (hw - 1.45f), 0, 4.2f), 20 * s); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(s * (hw - 0.6f), 0, 8.6f), s * 140, 1f, true);
            WallMount(Kit.Plate(s < 0 ? "BAY 1\nSTAGE 3\nKEEP THIS DOOR SHUT." : "BAY 2\nSTAGE 4\nHE FEELS FINE. HE ISN'T.", new Vector3(s * (Hall - WallT / 2 - 0.004f), 2.42f, 5.325f), s < 0 ? 90 : -90, 0.6f, s < 0 ? AnnexPlates.Style.White : AnnexPlates.Style.Danger), "129 bay" + s);
            Kit.Light(new Vector3(s * 3.3f, H - 0.15f, 6.6f), new Color(0.9f, 1f, 0.95f), 0.8f, 5.5f);
        }
        Kit.Light(new Vector3(0, H - 0.15f, 1.9f), new Color(0.95f, 1f, 0.98f), 0.9f, 6.5f); Kit.Light(new Vector3(0, H - 0.15f, 6.6f), new Color(0.95f, 1f, 0.98f), 0.6f, 4.5f); Kit.Light(new Vector3(-1.6f, H - 0.15f, 11.9f), new Color(0.75f, 0.85f, 0.6f), 0.55f, 6);

        // the lock: shower, desk, the cultures, the medicine
        var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.53f), 0.6f, 0.3f);
        Kit.Box(ShowerAt + new Vector3(0, 0.03f, 0), new Vector3(1.5f, 0.06f, 1.5f), steel, 1f, true); AnnexMesh.Cyl(Root, ShowerAt + new Vector3(0, 0.062f, 0), 0.09f, 0.006f, AnnexModels12.Dark, null, 24);
        foreach (int s in new[] { -1, 1 }) AnnexMesh.Tube(Root, new[] { ShowerAt + new Vector3(s * 0.68f, 0.06f, 0.68f), ShowerAt + new Vector3(s * 0.68f, 2.2f, 0.68f), ShowerAt + new Vector3(s * 0.4f, 2.36f, 0.3f), ShowerAt + new Vector3(0, 2.36f, 0) }, _ => 0.02f, steel, 18, 10);
        AnnexMesh.Cyl(Root, ShowerAt + new Vector3(0, 2.32f, 0), 0.16f, 0.04f, steel, null, 28); _shower = AnnexFx.Steam(Root, ShowerAt + new Vector3(0, 2.2f, 0), new Vector3(0.14f, 0.01f, 0.14f), 160, 0.55f); _shower.Direction = Vector3.Down; _shower.Spread = 12; _shower.Gravity = new Vector3(0, -6, 0); _shower.InitialVelocityMin = 1; _shower.InitialVelocityMax = 2; _shower.Lifetime = 0.75f; _shower.Preprocess = 0; _shower.ScaleAmountMin = 0.12f; _shower.ScaleAmountMax = 0.3f; _shower.Color = new Color(0.8f, 0.92f, 1f); _shower.Emitting = false;
        ClickBox(ShowerAt + new Vector3(0.68f, 1.2f, 0.62f), new Vector3(0.12f, 0.2f, 0.12f), 1.8f, Wash); Kit.Box(ShowerAt + new Vector3(0.66f, 1.2f, 0.63f), new Vector3(0.1f, 0.16f, 0.06f), AnnexMesh.Solid(new Color(0.55f, 0.13f, 0.1f), 0.8f), 1f, false);
        WallMount(Kit.Plate("DECONTAMINATION\nBOTH WAYS. EVERY TIME.", new Vector3(-hw + 0.004f, 1.65f, 2.6f), 90, 0.8f, AnnexPlates.Style.Hazard), "129 decon");
        Model("petri129", new Vector3(-3.3f, 0, 0.32f), 180, true); Model("cabinet129", new Vector3(hw - 0.005f, 1.45f, 2.7f), 90);
        foreach (float y in new[] { 1.46f, 1.22f }) Kit.Collider(new Vector3(hw - 0.105f, y, 2.7f), new Vector3(0.18f, 0.01f, 0.76f));   // the cabinet's two shelves: without them the boxes fall to the floor
        for (int i = 0; i < 3; i++) Item("Antifungal Tablets", Pill, i == 0 ? new Vector3(hw - 0.12f, 1.485f, 2.46f) : new Vector3(hw - 0.12f, 1.245f, 2.5f + (i - 1) * 0.32f)); 
        Model("desk", new Vector3(3.3f, 0, 0.55f), 180, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(3.3f, 0, 1.4f), 0, 1f, true);
        Doc("Document SCP-129", DocText, new Vector3(3.0f, 0.79f, 0.5f)); Doc("Document #129-A-1", Protocol, new Vector3(3.6f, 0.79f, 0.6f));
        Item("Gas Mask", "gasmask", new Vector3(2.55f, 0.82f, 0.6f));
        WallMount(Model("suits129", new Vector3(2.75f, 1.75f, Z1 - WallT / 2 - 0.004f), 0), "129 suits"); foreach (int s in new[] { -1, 1 }) Model("vitals129", new Vector3(s * (hw - 0.4f), 0, 6.6f), s * 90, true);
        for (int i = 0; i < 2; i++) foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 0.75f, 0.003f, (Z1 + Z2) / 2), new Vector3(0.05f, 0.004f, i == 0 ? Z2 - Z1 - 0.4f : 0.05f), AnnexMesh.Solid(s < 0 ? new Color(0.2f, 0.42f, 0.3f) : new Color(0.55f, 0.16f, 0.12f), 0.95f), 1f, false);
        // the back room: the fog and what grew there
        Model("creep129", new Vector3(-3.1f, 0, Depth - 0.004f), 0); Model("creep129", new Vector3(3.3f, 0, Depth - 0.004f), 0); Model("creep129", new Vector3(hw - 0.004f, 0, 12.3f), 90);
        foreach (var (x, z, y) in new[] { (-3.2f, 12.2f, 20f), (2.9f, 12.7f, 200f), (0.4f, 12.9f, 95f) }) _mounds.Add(Model("mound129", new Vector3(x, 0, z), y, true));
        for (int i = 0; i < 3; i++) { var fog = AnnexFx.Steam(Root, new Vector3(-3 + i * 3, 0.9f, 12), new Vector3(1.6f, 0.7f, 1.5f), 26, 0.13f); fog.Color = new Color(0.8f, 0.86f, 0.55f); }
        Doc("Note Found in Ward 129", Last, new Vector3(-hw + 0.4f, 0.79f, 10.5f)); Model("desk", new Vector3(-hw + 0.5f, 0, 10.5f), -90, true);
        Item("Antifungal Tablets", Pill, new Vector3(-hw + 0.45f, 0.79f, 10.9f));

        if (!Annex.PhotoMode)
        {
            _p1 = Human(NpcHuman.Kind.ClassD, new Vector3(-hw + 2.0f, 0, 6.3f), 90, "Patient 129-06-3"); _p2 = Human(NpcHuman.Kind.Clerk, new Vector3(hw - 2.2f, 0, 6.2f), -90, "Patient 129-09-1");
            foreach (var p in new[] { _p1, _p2 }) p.State = 99; Infect(_p1, At[1] + 5); Infect(_p2, At[2] + 5);
        }
        AnnexEffects.Contagions.Add(new("129", new Color(0.75f, 0.8f, 0.4f), () => _inf < 0 ? 0 : Stage(_inf) >= 4 ? 1 : 0.3f, () => _inf < 0 ? 0 : Mathf.Clamp(_inf / At[4], 0, 1)));
        AnnexEffects.Debuffs.Add(() => _inf < 0 ? null : (Stage(_inf) switch { 4 => "lump", 3 => "sickly", _ => "sickly" }, Stage(_inf) switch { 1 => "Sniffles", 2 => "A cough", 3 => "Fever", 4 => "Never better", _ => "Swelling" }, Stage(_inf) is 3 or 5, Mathf.Clamp(_inf / At[4], 0, 1)));
        AnnexEffects.CuredAll += () => { _inf = -1; _exp = 0; _told = 0; };
    }

    void Wash()
    {
        if (_wash >= 0) return; _wash = 0; _shower.Emitting = true; Sound(AnnexMesh.AssetPath("hose135.wav"), ShowerAt + Vector3.Up * 2, 9, 0.6f);
        if (Log) GD.Print("[129] shower");
    }

    void Infect(NpcHuman h, float t) { if (_sick.ContainsKey(h)) return; _sick[h] = new Case { H = h, T = t }; if (Log) GD.Print($"[129] {h.DisplayName} has it, stage {Stage(t)}"); }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Pill) return false;
        Inv.SelectedItem = null; Inv.RemoveItem(item); int s = Stage(_inf); _exp = 0;
        if (s is >= 1 and <= 3) { _inf = -1; _told = 0; Say("They taste of chalk and coins. Within a minute your chest loosens.", 6); }
        else if (s >= 4) Say("They taste of chalk and coins. You wait. You feel wonderful. That isn't a good sign.", 6);
        else Say("They taste of chalk and coins. Better safe.", 4);
        if (Log) GD.Print($"[129] tablets at stage {s}, now {_inf:0}"); return true;
    }

    bool Masked => Player.WearingGasMask > 0 || Player.WearingHazmat > 0;

    /// <summary>How thick the spores are at a place: the back room, a cloud, somebody coughing.</summary>
    float Spores(Vector3 g, NpcHuman? self)
    {
        float k = 0; var l = L(g); if (InsideLocal(l) && l.Z > Z2 + 0.1f) k = 0.22f; else if (InsideLocal(l) && _back.OpenState > 20 && l.Z > Z2 - 2) k = 0.08f;
        foreach (var c in _clouds) if (c.At.DistanceTo(g) < 3.2f) k = Mathf.Max(k, 0.5f);
        foreach (var c in _sick.Values)
        {
            if (c.H == self || !GodotObject.IsInstanceValid(c.H) || c.H.IsDead || Stage(c.T) < 2) continue; float r = Stage(c.T) >= 4 ? 3f : 2.2f;
            if (c.H.GlobalPosition.DistanceTo(g) < r && AnnexWorld.Clear(A, c.H.GlobalPosition + Vector3.Down * 0.6f, g + Vector3.Down * 0.6f)) k = Mathf.Max(k, Stage(c.T) >= 4 ? 0.12f : 0.07f);
        }
        return k;
    }
    /// <summary>A co-op partner who has it (each one's own state is told here as their turn comes).</summary>
    readonly Dictionary<PlayerController, float> _mates = new();

    public void Burst(Vector3 at)
    {
        at.Y = AnnexWorld.Floor(A, at); var n = new Node3D { Name = "Spores129" }; A.AddChild(n); n.GlobalPosition = at + Vector3.Up; AnnexRoomSync.Spawned.Add(n);
        var p = AnnexFx.Steam(n, Vector3.Zero, new Vector3(1.4f, 0.8f, 1.4f), 110, 0.32f); p.Color = new Color(0.42f, 0.44f, 0.24f, 0.75f); p.Preprocess = 0; _clouds.Add(new Cloud { N = n, P = p, At = at + Vector3.Up * 0.9f });
        Sfx.Play3D(n, AnnexMesh.AssetPath("burst129.wav"), 16, 1); if (Log) GD.Print($"[129] burst at {at:0.0}");
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return;
        _breathing ??= _mounds.Select(m => (m.FindChild("Breathe", true, false) as Node3D, m.Position.X)).ToList(); foreach (var (b, x) in _breathing) if (b != null) b.Scale = Vector3.One * (1 + 0.025f * Mathf.Sin(_t * 1.1f + x));
        if (_wash >= 0 && (_wash += dt) > 6) { _wash = -1; _shower.Emitting = false; }
        for (int i = _clouds.Count - 1; i >= 0; i--) { var c = _clouds[i]; c.T += dt; if (c.T > 35 && c.P.Emitting) c.P.Emitting = false; if (c.T > 42) { AnnexRoomSync.Spawned.Remove(c.N); c.N.QueueFree(); _clouds.RemoveAt(i); } }
        if (!_out && (_b1.Open || _b2.Open)) Loose();
        foreach (var c in _sick.Values.ToList())
        {
            if (!GodotObject.IsInstanceValid(c.H) || c.H.IsDead) { _sick.Remove(c.H); continue; }
            int was = Stage(c.T); if (_out || c.H != _p1 && c.H != _p2) c.T += dt; int s = Stage(c.T);          // the two in the ward are held where they are by treatment
            if (s != was && Log) GD.Print($"[129] {c.H.DisplayName} stage {s}");
            c.H.SpeedScale = s switch { 3 => 0.6f, 4 => 1.3f, 5 => 0.7f, _ => 1 };
            if (s is 2 or 3 or 5 && (c.Cough -= dt) <= 0) { c.Cough = Rnd(6, 16); Sfx.Play3D(c.H, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 10, 0.8f); NpcHuman.Noise(c.H.GlobalPosition, 7); }
            if (c.T >= At[4]) { c.H.SpeedScale = 1; c.H.Die(); Burst(c.H.GlobalPosition); _sick.Remove(c.H); }
        }
        // who else is catching it
        if ((_slow += dt) < 0.5f) return; float sd = _slow; _slow = 0;
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible || _sick.ContainsKey(h) || ScpAttack.NumberOf(h) != null || h.Pack.Any(i => GodotObject.IsInstanceValid(i) && (i.Data.TempName.Contains("gasmask") || i.Data.TempName.Contains("hazmat")))) continue;
            float k = Spores(h.GlobalPosition, h); foreach (var (p, at) in _mates) if (GodotObject.IsInstanceValid(p) && Stage(at) is 2 or 4 or 5 && p.GlobalPosition.DistanceTo(h.GlobalPosition) < 2.4f) k = Mathf.Max(k, 0.08f);
            if (k <= 0) { if (_exposed.TryGetValue(h, out var e0)) { if (e0 < 0.02f) _exposed.Remove(h); else _exposed[h] = e0 - 0.01f; } continue; }
            _exposed[h] = (_exposed.TryGetValue(h, out var e) ? e : 0) + k * sd; if (_exposed[h] >= 1) { _exposed.Remove(h); Infect(h, 0); }
        }
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; _mates[Player] = _inf; if (Player.KillTimer < 0) return;
        if (_wash >= 0 && new Vector2(PlayerLocal.X - ShowerAt.X, PlayerLocal.Z - ShowerAt.Z).Length() < 0.8f && _exp > 0) { _exp = Mathf.Max(0, _exp - dt * 0.4f); if (_exp == 0) Say("The water stings. Whatever was on you isn't any more.", 4); }
        if (_inf < 0)
        {
            float k = Masked ? 0 : Spores(Player.GlobalPosition, null);
            if (!Masked) foreach (var (p, at) in _mates) if (p != Player && GodotObject.IsInstanceValid(p) && Stage(at) is 2 or 4 or 5 && p.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.4f) k = Mathf.Max(k, 0.08f);
            _exp = k > 0 ? _exp + k * dt : Mathf.Max(0, _exp - dt * 0.02f); if ((_said -= dt) <= 0 && k > 0.15f) { _said = 20; Say("The air tastes of mushrooms and old bread.", 4); }
            if (_exp < 1) return; _exp = 0; _inf = 0; _told = 0; if (Log) GD.Print($"[129] player {Player.Slot} has it");
        }
        _inf += dt; int s = Stage(_inf);
        if (s != _told)
        {
            _told = s; if (Log) GD.Print($"[129] player {Player.Slot} stage {s}");
            Say(s switch { 1 => "Your nose has started to run.", 2 => "The cold has gone to your chest.", 3 => "You're shivering, and your eyes in the glass are yellow. You ought to be in bed.", 4 => "The fever's gone. You feel wonderful. You could run for a week.", _ => "There's a tightness under your skin. In the lamplight a fine dust is coming off your hands." }, 6);
        }
        if ((_cough -= dt) <= 0)
        {
            _cough = s switch { 1 => Rnd(18, 35), 2 => Rnd(8, 18), 3 => Rnd(7, 14), 4 => 999, _ => Rnd(5, 10) };
            if (s == 1) Sfx.Play3D(Player, AnnexMesh.AssetPath("sniff129.wav"), 4, 0.6f); else if (s != 4) { Sfx.Play3D(Player, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 12, 0.9f); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f); NpcHuman.Noise(Player.GlobalPosition, 12); }
        }
        if (s == 4 && _cough > 900) { _cough = 900; }
        else if (s == 5 && _cough > 30) _cough = 4;
        if (s == 3) { AnnexEffects.SpeedThisTick(0.68f); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 110 + 70 * Mathf.Sin(_t * 0.7f)); A.Ui.Tint(new Color(0.7f, 0.65f, 0.2f, 0.12f)); }
        if (s == 4) { AnnexEffects.SpeedThisTick(1.25f); Player.Stamina = Mathf.Max(Player.Stamina, 100); Player.Infect = 0; }
        if (s < 5) return;
        float k5 = Mathf.Clamp((_inf - At[3]) / (At[4] - At[3]), 0, 1); AnnexEffects.SpeedThisTick(1 - 0.4f * k5); A.Ui.Vignette(new Color(0.45f, 0.45f, 0.15f), 0.25f + 0.6f * k5);
        if (_inf < At[4]) return;
        _inf = -1; _told = 0; Burst(Player.GlobalPosition); Player.KillAs(DeathKind.Default, Player.GlobalPosition, "\"Remains of Subject D-9341 found in a corridor, under a mound of growth 0.9 m high. The corridor has been walled up. SCP-129 is considered to be past stage 5 here, and so are we.\"");
    }

    void Loose()
    {
        _out = true; foreach (var (p, r) in new[] { (_p1, HumanRole.ClassD), (_p2, HumanRole.Scientist) }) if (p != null && GodotObject.IsInstanceValid(p) && !p.IsDead) { p.State = 0; p.MakeAutonomous(r, p.GlobalPosition, 0); }
        if (Log) GD.Print("[129] the ward is open");
    }
    public override bool CanBreach => !_out;
    public override bool ForceBreach() { if (_out) return false; _b1.Open = _b2.Open = true; Loose(); return true; }

    public override string[] Afflictions => new[] { "_inf", "_exp" };
    public override string[] PerPlayer => new[] { "_inf", "_exp", "_cough", "_said", "_told" };
    public override void SaveLive(Dictionary<string, string> into)
    {
        into["Annex129.out"] = _out ? "1" : "0"; SavePatients(into);
        into["Annex129.sick"] = string.Join("|", _sick.Values.Where(c => GodotObject.IsInstanceValid(c.H) && c.H != _p1 && c.H != _p2).Select(c => { var p = c.H.GlobalPosition; return FormattableString.Invariant($"{p.X:0.00};{p.Y:0.00};{p.Z:0.00};{c.T:0}"); }));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (from.TryGetValue("Annex129.out", out var o) && o == "1" && !_out) Loose();
        if (!from.TryGetValue("Annex129.sick", out var s)) return;
        foreach (var e in s.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = e.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var at = new Vector3(f[0], f[1], f[2]);
            var h = NpcHuman.All.Where(x => GodotObject.IsInstanceValid(x) && !x.IsDead && x.GlobalPosition.DistanceTo(at) < 1.5f).OrderBy(x => x.GlobalPosition.DistanceTo(at)).FirstOrDefault(); if (h != null) Infect(h, f[3]);
        }
    }
    public override string Describe() => $"inf {_inf:0} stage {Stage(_inf)} exp {_exp:0.00} npcs {string.Join(",", _sick.Values.Select(c => Stage(c.T)))} clouds {_clouds.Count} out {_out}";

    int _tst; NpcHuman? _tn; ItemNode? _ti;
    public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 129 {arg}: {s}");
        _tst++;
        switch (arg)
        {
            case "catch": if (_tst == 1) Player.Teleport(W(new Vector3(0.5f, 0.7f, 11.2f)), 0); if (_tst is 3 or 8) P(Describe()); break;
            case "mask": if (_tst == 1) { Player.WearingGasMask = 1; Player.Teleport(W(new Vector3(0.5f, 0.7f, 11.2f)), 0); } if (_tst == 14) P(Describe()); break;
            case "stages": if (_tst is >= 2 and <= 6) { _inf = _tst == 2 ? 1 : At[_tst - 3] + 1; } if (_tst is >= 3 and <= 7) P(Describe() + $" speed want {Player.SpeedWantOwn:0.00} stamina {Player.Stamina:0}"); if (_tst == 8) _inf = At[4] - 1; if (_tst == 10) P($"{Describe()} kill {Player.KillTimer:0}"); break;
            case "pills": if (_tst is 2 or 6) { _inf = _tst == 2 ? At[1] + 5 : At[2] + 5; _ti = Item("Antifungal Tablets", Pill, new Vector3(0, 0.9f, 2)); Inv.PickItem(_ti); UseItem(_ti); P(Describe()); } if (_tst == 8) { AnnexEffects.CureAll(Player); P("SCP-500: " + Describe()); } break;
            case "spread": if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, 2f)), 0); _tn = Human(NpcHuman.Kind.Clerk, new Vector3(1, 0, 2.2f), 0, "Dr. Test"); _tn.State = 99; } if (_tst < 25) _inf = At[2] + 20; if (_tst is 20 or 25) P(Describe() + $" test person {_sick.ContainsKey(_tn!)}"); break;
            case "breach": if (_tst == 2) P($"breach {ForceBreach()}"); if (_tst == 12) P(Describe() + $" p1 at {L(_p1!.GlobalPosition):0.0} p2 at {L(_p2!.GlobalPosition):0.0}"); if (_tst == 13) _sick[_p2!].T = At[4] - 1; if (_tst == 17) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-129

Object Class: Keter

Special Containment Procedures: SCP-129 is at large in the general population. Everything here is a delaying action.

All staff are to follow Document #129-A-1. Persons at Stage 3 or above are to be placed in quarantine. For Stages 4 and 5 additional measures apply; staff working with them need Level 4 clearance.

Description: SCP-129 is an infection with a chain of related fungi. Each prepares the body for the next.

Stage 1: indistinguishable from a cold. Four to six days.
Stage 2: mucus, a cough, slight fever. Two weeks to four months.
Stage 3: yellowed eyes and high fever. Three to five weeks, in bed.
Stage 4: the patient recovers completely. They are stronger, tireless, and resist other illnesses. They also shed spores, wherever they go.
Stage 5: swelling, then rupture, in a cloud of spores.

Common antifungal medicine is effective up to Stage 3. Nothing ordinary helps after that.

Most people never get beyond Stage 1, because they never meet the next one. What worries us is Stage 4. They feel well. They go back to work. They take the train.";

    const string Protocol = @"DOCUMENT #129-A-1

ALL STAFF, ALL SITES

- A cold is a cold until it isn't. Report coughs that last more than two weeks.
- Take the tablets. If in doubt, take the tablets.
- Mask on before the inner door. A hazmat suit is better.
- Shower in. Shower out. The shower takes off what is on you. It does nothing about what is in you.
- If somebody who was ill last week tells you they have never felt better, step back and call us.

(In this building everything goes a good deal faster than in the textbook. We think it's the air. - Ward 129)";

    const string Last = @"I'm fine. I said so to the others. I ran up all nine floors this morning, and I'm fifty-eight.

They've locked the inner door. I don't blame them, I wrote the rule.

It's getting tight around the ribs now. I've moved the chair away from the vent, and put wet towels along the bottom of the door. That should give them a few hours.

If you're reading this without a mask on, go and get the tablets. The cabinet by the front door. Go now.";
}
