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
/// SCP-165 "The Creeping, Hungry Sands of Tule" (FritzWillie). User-approved card 2026-12-22. HCZ Level 4. A dune of mites with a grain of
/// sand on every back. Its microwave fence has failed: it slides out at a walk, under doors and along dark halls, after breath and running
/// feet; stand still or crouch and it goes by. Its touch numbs, and what it's touching goes. Light, warmth and fire keep it off, a flame turns
/// it to glass a piece at a time, and the fence switched back on calls the rest of it home.
/// </summary>
public sealed partial class Scp165 : AnnexModule
{
    public override string Number => "165";
    public override string Title => "The Creeping, Hungry Sands of Tule";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 10f;
    public override float Depth => 15f;
    public override int EntranceKey => 4;   // no level in the article: Keter class default, Level 4

    public const string Flame = FlameGun.Gun; const float H = 3.8f, Z1 = 4.4f, Walk = 1.15f, Burn = 0.14f; static readonly Vector3 Home = new(0, 0, 11f), Con = new(-3.4f, 0, 3.75f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; enum St { Fenced, Loose, Return, Glass }
    St _st = St.Fenced; Node3D _n = null!, _dune = null!, _field = null!; readonly AnnexWorld.Walker _w = new() { Door = _ => true }; Vector3 _at, _goal; float _t, _mass = 1, _think, _rest, _numbSay, _fence = 1, _bite, _yaw; string _whom = ""; AudioStreamPlayer3D? _hiss, _hum; Heard? _hh, _fh; readonly List<(Vector3 at, Node3D n)> _glass = new(); readonly Dictionary<NpcHuman, float> _eat = new(); Node3D[] _lamps = Array.Empty<Node3D>();
    float _numb; public override string[] Afflictions => new[] { "_numb" }; public override string[] PerPlayer => Afflictions;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.3f, 0.35f, 7.8f), Home + new Vector3(0, 0.35f, 0));
    public override float? PhotoFov => 52;
    public static void RegisterItems()
    {
        ItemTemplates.Register("Flamethrower", Flame, "annexgen:flamer165", "annexgen:icon:flamer165", "", 1f / Units.BlitzToMeters).Snd(2);
        ItemTemplates.Register("Flame Propellant", FlameGun.Fuel, "annexgen:fuel165", "annexgen:icon:fuel165", "", 1f / Units.BlitzToMeters).Snd(2);
    }

    public override void Build()
    {
        float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg", new Color(0.95f, 0.88f, 0.76f)); Shell(AnnexKit.Mat("concretefloor.jpg", new Color(0.95f, 0.87f, 0.73f)), con, AnnexKit.Mat("concrete.jpg", new Color(0.7f, 0.66f, 0.6f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, con, new AnnexKit.Hole(hw + 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 4.3f, 4.6f, 1.0f, 2.5f, true)); Door(new Vector3(2.6f, 0, Z1), 0, 4);
        Kit.Light(new Vector3(0, H - 0.12f, 2.2f), new Color(1f, 0.93f, 0.8f), 5f, 11f); Kit.Light(new Vector3(0, H - 0.12f, 8.6f), new Color(1f, 0.82f, 0.66f), 5.5f, 12f);
        // the gallery: the fence's console, the flamethrowers, a sign carried out of a town that isn't there now
        Model("console", Con, 0, true); ClickBox(Con + new Vector3(0, 0.95f, -0.1f), new Vector3(0.55f, 0.35f, 0.35f), 2.2f, Fence); Model("rack165", new Vector3(hw - 0.045f, 0, 1.6f), 90, true); foreach (float z in new[] { 1.22f, 1.98f }) Item("Flamethrower", Flame, new Vector3(hw - 0.4f, 0.93f, z)); foreach (var (x, z) in new[] { (0.24f, 1.5f), (0.4f, 1.62f), (0.24f, 1.74f) }) Item("Flame Propellant", FlameGun.Fuel, new Vector3(hw - x, 0.93f, z)); WallMount(Model("sign165", new Vector3(-hw + 0.004f, 1.75f, 1.9f), -90), "165 sign"); ClickBox(new Vector3(-hw + 0.08f, 1.75f, 1.9f), new Vector3(0.08f, 0.35f, 0.75f), 2.4f, () => Say("Vorsicht vor dem kriechenden, hungrigen Sand. Beware of the creeping, hungry sand. It's been cut from a hotel door.", 6));
        Turn(Doc("Document SCP-165", DocText, new Vector3(Con.X + 1.5f, 0.79f, Con.Z - 0.08f)), 176); Turn(Doc("Letter, Fredricksburg 1908", Letter, new Vector3(Con.X + 1.18f, 0.79f, Con.Z - 0.05f)), 187); CamFeed(new Vector3(hw - 0.5f, H - 0.3f + CamFlush, Depth - 0.7f), 45, 26, 0, new Vector3(Con.X + 2.12f, 0.78f, Con.Z + 0.2f), 180); Model("desk", new Vector3(Con.X + 1.76f, 0, Con.Z + 0.08f), 0, true); foreach (float z in new[] { 2.9f, 3.6f }) Model("drum135", new Vector3(hw - 0.45f, 0, z), z * 60, true); Kit.Light(new Vector3(-2.2f, H - 0.12f, 12.4f), new Color(1f, 0.82f, 0.66f), 5.5f, 12f);
        WallMount(Kit.Plate("IT HEARS YOU BREATHE.\nSTAND STILL. GET LOW. WAIT.", new Vector3(1.3f, 3.0f, Z1 - WallT / 2 - 0.014f), 180, 1.4f, AnnexPlates.Style.Danger), "165 still"); WallMount(Kit.Plate("FEEDING GATE\nEVERY 9 DAYS", new Vector3(hw - 0.004f, 2.55f, 12.6f), -90, 0.8f, AnnexPlates.Style.Hazard), "165 feed"); WallMount(Model("gate165", new Vector3(hw - 0.045f, 0, 12.6f), 90), "165 gate");
        // the hall: four emitters round the dune
        _lamps = new[] { (-3.6f, 7.0f), (3.6f, 7.0f), (-3.6f, 14.3f), (3.6f, 14.3f) }.Select(p => { var e = Model("emitter165", new Vector3(p.Item1, 0, p.Item2), Mathf.RadToDeg(Mathf.Atan2(-(Home.X - p.Item1), -(Home.Z - p.Item2))), true); return (Node3D)e.FindChild("On", true, false)!; }).ToArray(); Model("bones160", new Vector3(-2.3f, 0, 13.2f), 60); Model("bones160", new Vector3(2.4f, 0, 9.0f), 200);
        _n = new Node3D { Name = "Dune165", Position = Home }; Root.AddChild(_n); _dune = AnnexModels.Make("dune165")!; _n.AddChild(_dune); Sand(); _me = this; _field = _n; _at = W(Home);
        if (Loop(AnnexMesh.AssetPath("hiss165.wav"), Vector3.Zero, 11, HissDb) is { } s) { s.GetParent().RemoveChild(s); s.Autoplay = false; _n.AddChild(s); _hiss = s; } _hh = new Heard(_hiss, HissDb); _hum = Loop(AnnexMesh.AssetPath("field165.wav"), Home + Vector3.Up, 9, HumDb); _fh = new Heard(_hum, HumDb);
        FlameGun.Ensure(this, Player, Inv, A.Interaction); var prev = Inventory.ExtraCombine; Inventory.ExtraCombine = (inv, a, b) => FlameGun.Fill(inv, a, b) || FlameGun.Fill(inv, b, a) || prev?.Invoke(inv, a, b) == true;
        var th = NpcHuman.AddThreat(_n, true, null, () => _st is St.Loose or St.Return && !Held); th.Label = "165"; th.Nav = true; AnnexExtinguisher.Sprayed += (from, dir) => { if (_st == St.Loose && AnnexExtinguisher.Hits(from, dir, _at)) _rest = 6; };
        AnnexEffects.CuredAll += () => _numb = 0; AnnexEffects.Debuffs.Add(() => _numb <= 0.5f ? null : ("limp", "Can't feel your feet", _numb > 5, Mathf.Clamp(_numb / 9, 0, 1)));
    }
    const float HissDb = -7, HumDb = -14;

    // ---------------------------------------------------------------- the fence, and fire

    void Fence()
    {
        if (_st == St.Glass) { Say("Four green lamps, round a floor with some glass on it.", 4); return; } if (_st == St.Fenced) { A.Ui.ShowDialog("MICROWAVE FENCE", "Four green lamps. FIELD: HOLDING.", new[] { "Leave it alone", "Switch it off" }, i => { if (i == 1 && _st == St.Fenced) Out("switched off"); }); return; }
        if (_st == St.Return) { Say("FIELD: HOLDING. CONTENTS: RETURNING.", 4); return; } _st = St.Return; _fence = 1; Sound("SFX\\Interact\\LeverFlip.ogg", Con + Vector3.Up, 10); Say("You hold the reset down until all four lamps come up. A long way off, something changes its mind.", 6); if (Log) GD.Print("[165] fence back on");
    }
    public override bool CanBreach => _st == St.Fenced; public override bool ForceBreach() { if (!CanBreach) return false; Out("breach"); return true; } public override Node3D? Prowler => _st == St.Loose ? _n : null;
    /// <summary>SCP-158's claw: what it can lower onto, and whether it has already (it holds a node still by switching it off).</summary>
    static Scp165? _me; public static Node3D? Body => _me is { } m && GodotObject.IsInstanceValid(m._n) && m._st is St.Loose or St.Return ? _me!._n : null; bool Held => _n.ProcessMode == Node.ProcessModeEnum.Disabled;
    void Out(string why) { _st = St.Loose; _fence = 0; _think = 0; _goal = W(new Vector3(2.6f, 0.1f, 2.2f)); SayNear(W(Con), "The four lamps go out, one after another. Behind the glass the dune leans over.", 6, 9); if (Log) GD.Print($"[165] out ({why})"); }
    // the flamethrower: a weapon of its own (FlameGun); here is what it does to the sand, and the jet on the other machines
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName == Flame) return true; if (it.Data.TempName != FlameGun.Fuel) return false; Say($"A canister of thickened fuel and something to push it out with, {FlameGun.Left(it)}% full. Hold the flamethrower and press R, or combine the two.", 5); Inv.SelectedItem = null; return true;
    }
    internal void Flamed(int slot, Vector3 at, Vector3 dir) => Fx("flame", slot, at.X, at.Y, at.Z, dir.X, dir.Y, dir.Z);
    public override void PlayFx(string fx, float[] a) { if (fx == "flame" && !Players.IsMe(a[0])) FlameJet.Feed(A, (int)a[0], new Vector3(a[1], a[2], a[3]), new Vector3(a[4], a[5], a[6]), 0.36f); }
    float _heat;
    /// <summary>A moment (dt) of flame from here, this way, stopped by a wall at 'far'.</summary>
    internal void Burnt(Vector3 from, Vector3 dir, float far, float dt)
    {
        if (_st is not (St.Loose or St.Return) || Held) return; bool on = false; for (float h = 0.1f; h < 0.8f; h += 0.3f) on |= FlameGun.In(from, dir, far, _at + Vector3.Up * h, 0.45f + 0.75f * _mass); if (!on || (_heat += dt) < 0.45f) return; _heat = 0; Scorch(_at.Lerp(Player.GlobalPosition with { Y = _at.Y }, 0.25f));
    }
    void Scorch(Vector3 at)
    {
        _mass -= Burn; _rest = 2.2f; _goal = _at + (_at - Player.GlobalPosition) with { Y = 0 } * 2; Sfx.Play3D(_n, AnnexMesh.AssetPath("glass165.wav"), 12); Glass(at with { Y = AnnexWorld.Floor(A, at) + 0.005f }); if (Log) GD.Print($"[165] scorched: {_mass:0.00} left"); if (_mass > 0.12f) return; _st = St.Glass; _n.Visible = false; _hh!.Play(false); SayNear(at, "The last of it runs together, and shines, and is a green glass puddle with a wind-mark in it.", 7, 10);
    }
    void Glass(Vector3 at) { var g = AnnexModels.Make("glass165")!; Sent(g); A.AddChild(g); g.GlobalPosition = at; g.RotationDegrees = new Vector3(0, _glass.Count * 73, 0); _glass.Add((at, g)); if (_glass.Count > 12) { _glass[0].n.QueueFree(); _glass.RemoveAt(0); } }

    // ---------------------------------------------------------------- the dune

    static readonly StringName Nbite = "bite", Ngap = "gap", Nnow = "now", Nphase = "phase", Nspeed = "speed", Nspread = "spread", Nswell = "swell";   // (a name made anew each time is an engine object each time)
    static bool Quiet(PlayerController p) => new Vector2(p.Velocity.X, p.Velocity.Z).Length() < 0.25f || p.Crouch;
    /// <summary>How far off it notices this one: breath close by, footsteps from a long way.</summary>
    static float Hears(PlayerController p) { float v = new Vector2(p.Velocity.X, p.Velocity.Z).Length(); return !p.Huntable ? 0 : Quiet(p) ? 0 : v > 3.2f ? 26 : 15; }
    /// <summary>Too bright and warm for it, or on fire.</summary>
    bool Shuns(Vector3 at) => AnnexFires.Near(at, 2.4f) != null || !Scp158.Hums(at) && AnnexWorld.LightAt(A, at + Vector3.Up * 0.6f) > 1.1f;
    void Think()
    {
        _think = 0.7f; _whom = ""; float best = 27; Vector3? to = null; foreach (var p in Players.All) if (p.KillTimer >= 0) { float d = p.GlobalPosition.DistanceTo(_at); if (d < Hears(p) && d < best && Mathf.Abs(p.GlobalPosition.Y - _at.Y) < 2.4f) { best = d; to = p.GlobalPosition; _whom = "player"; } }
        foreach (var h in NpcHuman.All) if (Live.Here(h) && !h.IsDead && ScpAttack.NumberOf(h) == null && h.Autonomous) { float d = h.GlobalPosition.DistanceTo(_at); if (d < (h.KnockedOut > 0 ? 12 : h.CurrSpeed > 0.004f ? 15 : 5) && d < best && Mathf.Abs(h.GlobalPosition.Y - _at.Y) < 2.4f) { best = d; to = h.GlobalPosition; _whom = h.DisplayName; } }
        if (to == null && Scp158.Call(_at) is { } call) { to = call; _whom = "SCP-158"; }   // (running, it shakes the floor)
        if (to is { } t) { _goal = t with { Y = AnnexWorld.Floor(A, t) + 0.1f }; _still = 5; } else if ((_still -= 0.7f) <= 0 && (_at.DistanceTo(_goal) < 1.2f || _w.NoWay || _still < -30)) { _goal = AnnexWorld.Somewhere(A, _at + Vector3.Up * 0.1f, d => true, 8, 40) ?? _at; _still = 0; }
    }
    float _still;
    void Slide(float ft, float dt)
    {
        if (_rest > 0) { _rest -= dt; } if (_st == St.Return) { _goal = W(Home); if (new Vector2(_at.X - _goal.X, _at.Z - _goal.Z).Length() < 0.6f) { _st = St.Fenced; _at = _goal; _mass = Mathf.Min(1, _mass + 0.1f); SayNear(W(Con), "The dune settles back between its four lamps, and combs itself flat.", 5, 12); if (Log) GD.Print("[165] home"); return; } } else if ((_think -= dt) <= 0 && _rest <= 0) Think();
        var feet = _at + Vector3.Up * 0.1f; float v = Walk * (_whom != "" ? 1.15f : 0.8f) * (0.7f + 0.3f * _mass); Under(dt); var next = _w.Advance(A, feet, Scp158.WayIn(feet, Via(feet, _goal, (Z1, 2.6f))), v * dt * (_st == St.Loose ? Recontainment.Held("165", _at) : 1), ft); if (_st == St.Loose && Shuns(next) && !Shuns(_at)) { next = feet; _still = 0; _think = 0; _goal = _at; } _at = next with { Y = AnnexWorld.Floor(A, next) };
    }
    /// <summary>Closed doors don't stop it: it goes underneath.</summary>
    void Under(float dt)
    {
        if ((_doorT -= dt) > 0) return; _doorT = 0.5f; var skip = new Godot.Collections.Array<Rid>(); foreach (var d in AnnexAble.NearDoors(A, _at, 4)) if (GodotObject.IsInstanceValid(d) && !d.Open && d.GlobalPosition.DistanceTo(_at) < 4) foreach (var c in d.FindChildren("*", "CollisionObject3D", true, false)) skip.Add(((CollisionObject3D)c).GetRid()); _w.Skip = skip;
    }
    float _doorT;
    void Feed(float dt)
    {
        float r = 0.55f + 0.65f * _mass; foreach (var p in Players.All) if (p.KillTimer >= 0 && !p.PlayingDead) { var d = p.GlobalPosition - _at; using var f = Players.FocusOn(p); if (_st == St.Loose && Mathf.Abs(d.Y) < 1.5f && new Vector2(d.X, d.Z).Length() < r && !p.Sealed) { if (Quiet(p) && _numb <= 0.01f && _whom != "player") { if ((_numbSay -= dt) <= 0) { _numbSay = 7; Say("Sand runs over the tops of your shoes. Don't breathe.", 4); } continue; } _numb = Mathf.Min(12, _numb + dt * 1.6f); p.Injuries += dt * (0.09f + 0.05f * _mass); AnnexEffects.SpeedThisTick(0.62f); if ((_numbSay -= dt) <= 0) { _numbSay = 5; Say(_numb < 3 ? "Your feet have gone to sleep. There's sand in your shoes." : "It doesn't hurt. That's what's wrong with it. MOVE.", 4); } if (p.Injuries >= 4) p.KillAs(DeathKind.Default, null, "\"Only a skeleton was recovered, in a standard issue uniform, sitting against the wall with its hands in its lap. There was sand in the pockets.\""); } }
        foreach (var h in NpcHuman.All.ToList()) if (Live.Here(h) && !h.IsDead && ScpAttack.NumberOf(h) == null && !_w149(h) && (h.GlobalPosition - _at) is var q && Mathf.Abs(q.Y) < 1.5f && new Vector2(q.X, q.Z).Length() < r) { float e = _eat[h] = _eat.GetValueOrDefault(h) + dt; if (e > 3 && h.KnockedOut <= 0) h.KnockOut(); if (h.KnockedOut > 0) h.KnockedOut = Mathf.Max(h.KnockedOut, 140); if (e < 10) continue; _eat.Remove(h); var at = h.GlobalPosition with { Y = AnnexWorld.Floor(A, h.GlobalPosition) }; h.Spill(h.Pack.ToList()); h.Vanish(); var b = AnnexModels.Make("bones160")!; Sent(b); A.AddChild(b); b.GlobalPosition = at; SayNear(at, "There's a uniform on the floor with nothing much in it. It's very clean.", 6, 8); _mass = Mathf.Min(1, _mass + 0.15f); if (Log) GD.Print($"[165] ate {h.DisplayName}"); }
    }
    static bool _w149(NpcHuman h) => Scp159.Keeps(h.GlobalPosition);

    public override void PlayerTick(float ft) { if (_numb > 0) { _numb = Mathf.Max(0, _numb - ft / 70f * 0.35f); if (_numb > 4) AnnexEffects.SpeedThisTick(0.8f); } }
    public override void Ridden(Node3D body, float moved, float ft) { _rode = 0.2f; _at = body.GlobalPosition; Show(ft / 70f); }
    float _rode;   // somebody else is in the sand (SCP-158) and has just moved it
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; foreach (var l in _lamps) l.Visible = _st != St.Loose; _fh!.Play(_st != St.Loose); _fh.Hear(this, dt); bool go = _st is St.Loose or St.Return && !Held; if (go && !_ev) Slide(ft, dt); if (go && (!_ev || _evBites)) Feed(dt * (_st == St.Loose ? Recontainment.Held("165", _at) : 1)); if ((_rode -= dt) <= 0) Show(dt); _hh!.Play(go); _hh.Hear(this, dt);
    }
    void Show(float dt)
    {
        if (_st == St.Glass) return; var was = _n.GlobalPosition; _n.GlobalPosition = _at + Vector3.Up * 0.004f; float k = 0.45f + 0.55f * _mass, low = _st == St.Fenced ? 1 : 0.8f; if (_ev) { k *= _evSize; low = 0.8f; } _dune.Scale = _dune.Scale.Lerp(new Vector3(k, k * low, k), Mathf.Min(1, dt * (_ev ? 8 : 3)));
        // its steep side goes first, and it comes round to a new heading rather than spinning
        var d = (_at - was) with { Y = 0 }; if (d.Length() > 0.0015f && d.Length() < 1) _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(-d.X, -d.Z) - _n.GlobalRotation.Y, Mathf.Min(1, dt * 2.6f)); _dune.Rotation = new Vector3(0, _yaw, 0); View(dt);
    }

    // ---- how it looks on the move, on every machine: from where it is and what's round it (shaders/dune165.gdshader draws it)
    const int Ways = 24; const float Edge = 1.42f; ShaderMaterial? _sand; CpuParticles3D _grit = null!; readonly float[] _free = new float[Ways], _spread = new float[Ways]; int _ray; float _speed, _roll, _swell, _gapK, _biteK, _sound; Vector3 _seen, _biteAt; Vector4 _gap;
    void Sand()
    {
        _sand = (_dune.FindChild("Sand", true, false) as MeshInstance3D)?.MaterialOverride as ShaderMaterial; Array.Fill(_free, 9f); _seen = W(Home);
        _grit = new CpuParticles3D { Amount = 46, Lifetime = 0.8f, Emitting = false, LocalCoords = false, Position = new Vector3(0, 0.42f, 0), EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.6f, 0.06f, 0.35f), Direction = Vector3.Up, Spread = 50, InitialVelocityMin = 0.3f, InitialVelocityMax = 1.0f, Gravity = new Vector3(0, -3.2f, 0), ScaleAmountMin = 0.5f, ScaleAmountMax = 1.3f, Mesh = new BoxMesh { Size = Vector3.One * 0.009f, Material = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.51f, 0.35f), Roughness = 1 } } }; _n.AddChild(_grit);
    }
    /// <summary>Somebody it's in the middle of.</summary>
    Vector3? Prey(float r)
    {
        foreach (var p in Players.All) if (p.KillTimer >= 0 && !p.PlayingDead && !p.Sealed && Mathf.Abs(p.GlobalPosition.Y - _seen.Y) < 2.2f && new Vector2(p.GlobalPosition.X - _seen.X, p.GlobalPosition.Z - _seen.Z).Length() < r && !Quiet(p)) return p.GlobalPosition;
        foreach (var h in NpcHuman.All) if (Live.Here(h) && !h.IsDead && ScpAttack.NumberOf(h) == null && Mathf.Abs(h.GlobalPosition.Y - _seen.Y) < 1.5f && new Vector2(h.GlobalPosition.X - _seen.X, h.GlobalPosition.Z - _seen.Z).Length() < r && !_w149(h)) return h.GlobalPosition; return null;
    }
    void View(float dt)
    {
        if (_sand == null || dt <= 0) return; var at = _n.GlobalPosition; float v = (at - _seen).Length() / dt; if (v > 12) v = 0; _seen = at; bool loose = !_lamps[0].Visible || v > 0.05f; if (Held && _rode <= 0) loose = false; _speed = Mathf.MoveToward(_speed, loose ? Mathf.Clamp(v / 0.9f, 0, 1) : 0, dt * 1.6f); _roll += dt * (v * 3.4f + 0.25f); _sand.SetShaderParameter(Nnow, _t); _grit.Emitting = _speed > 0.3f; float scale = Mathf.Max(0.2f, _dune.Scale.X);
        // what's round it: eight feelers a tick, a full turn three times over in a quarter of a second
        if (loose || _speed > 0 || _swell > 0.01f)
        {
            var b = _dune.GlobalBasis.Orthonormalized(); var sp = A.GetWorld3D().DirectSpaceState; float reach = Edge * 2.4f * scale; var from = at + Vector3.Up * 0.16f;
            for (int i = 0; i < 8; i++) { _ray = (_ray + 7) % Ways; float a = _ray * Mathf.Tau / Ways; _free[_ray] = Ray.Hit(sp, from, from + b * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * reach, out var hit, out _, 1) ? from.DistanceTo(hit) / scale : 99; }
            float shut = 0; foreach (float f in _free) { float q = Mathf.Min(1, f / Edge); shut += 1 - q * q; } shut /= Ways; float room = Mathf.Min(1.25f, shut * 1.7f); _swell = Mathf.Lerp(_swell, shut * 0.55f, Mathf.Min(1, dt * 4));
            for (int i = 0; i < Ways; i++) { float to = Mathf.Clamp(_free[i] - 0.04f, 0.16f, Edge * (1 + room)) / Edge - 1; _spread[i] = Mathf.Lerp(_spread[i], to, Mathf.Min(1, dt * (to < _spread[i] ? 14 : 4))); } _sand.SetShaderParameter(Nspread, _spread); _sand.SetShaderParameter(Nswell, _swell);
            // a shut door across it
            DoorNode? door = null; float best = 1.9f * scale; foreach (var d in AnnexAble.NearDoors(A, at, best)) if (GodotObject.IsInstanceValid(d) && !d.Open && Mathf.Abs(d.GlobalPosition.Y - at.Y) < 1.5f && d.GlobalPosition.DistanceTo(at) is var dd && dd < best) { best = dd; door = d; }
            if (door != null) { var nrm = (b.Inverse() * door.GlobalBasis.Z.Normalized()) with { Y = 0 }; nrm = nrm.Normalized(); _gap = new Vector4(nrm.X, nrm.Z, nrm.Dot(b.Inverse() * (door.GlobalPosition - at)) / scale, 0); } _gapK = Mathf.MoveToward(_gapK, door != null ? 1 : 0, dt * 5); _gap.W = _gapK; _sand.SetShaderParameter(Ngap, _gap);
        }
        _sand.SetShaderParameter(Nspeed, _speed); _sand.SetShaderParameter(Nphase, _roll); var meal = loose && _n.Visible ? Prey((0.75f + 0.65f * (scale - 0.45f) / 0.55f)) : null; if (meal is { } m) { var l = _dune.ToLocal(m with { Y = at.Y }); _biteAt = _biteK < 0.05f ? l : _biteAt.Lerp(l, Mathf.Min(1, dt * 6)); } _biteK = Mathf.MoveToward(_biteK, meal != null ? 1 : 0, dt * 2.2f); _sand.SetShaderParameter(Nbite, new Vector3(_biteAt.X, _biteAt.Z, _biteK));
        // and it can be heard at it (each machine its own: nothing to send)
        if (meal is { } w && (_sound -= dt) <= 0) { _sound = Rnd(0.85f, 1.35f); int n; do n = Rand(0, 3); while (n == _last); _last = n; Sfx.Play3D(_n, AnnexMesh.AssetPath($"bite165_{n}.wav"), 14, 0.95f); }
    }
    int _last = -1;
    Vector3 _was; float _idle = 9; public override void JoinerTick(float dt) { _t += dt; _idle = _n.GlobalPosition.DistanceTo(_was) > 0.0005f ? 0 : _idle + dt; _was = _n.GlobalPosition; _hh!.Play(_n.Visible && _idle < 1.5f); _hh.Hear(this, dt); _fh!.Play(_lamps[0].Visible); _fh.Hear(this, dt); View(dt); }

    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("165")] = Live.Of(_st, _at, _mass, _goal); into[Live.Key("165") + ".glass"] = Live.List(_glass, g => Live.Of(g.at)); }
    public override void LoadLive(Dictionary<string, string> from) { foreach (var g in Live.Each(from, "165", ".glass")) Glass(g.V(0)); if (!Live.In(from, "165", 4, out var s)) return; _st = s.E<St>(0); _at = s.V(1); _mass = s.F(2); _goal = s.V(3); _n.Visible = _st != St.Glass; if (_st != St.Glass) _n.GlobalPosition = _at; }
    public override void OutTest() { Out("test"); _at = W(new Vector3(0.5f, 0, 2.4f)); }
    public override string Describe() => $"{_st} at {L(_at):0.0} goal {L(_goal):0.0} mass {_mass:0.00} whom '{_whom}' noway {_w.NoWay} light {AnnexWorld.LightAt(A, _at + Vector3.Up * 0.6f):0.00} numb {_numb:0.0} glass {_glass.Count} player {PlayerLocal:0.0} v {Player.Velocity.Length():0.0} inj {Player.Injuries:0.00}";

    ItemNode Gun0() => Inv.Slots.First(s => s?.Data.TempName == Flame)!;
    int _tst; NpcHuman? _tn; public override int StepTest => 24;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 165 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 3) P(Describe()); break;
            case "out": if (_tst == 1) { Go(new Vector3(0, 0, 1.2f)); ForceBreach(); } if (_tst is > 3 and < 12) Player.ForceMove = _tst % 2 == 0 ? 0.6f : -0.6f; if (_tst == 12) Player.ForceMove = 0; if (_tst % 3 == 0) P(Describe() + " | " + Messages.Text); break;
            case "still": if (_tst == 1) { Go(new Vector3(2.6f, 0, 3.2f)); ForceBreach(); } if (_tst % 3 == 0) P(Describe() + " | " + Messages.Text); break;
            case "touch": if (_tst == 1) { Go(new Vector3(0, 0, 8)); ForceBreach(); _at = W(new Vector3(0, 0, 8)); } if (_tst < 8) { Player.ForceMove = _tst % 2 == 0 ? 0.5f : -0.5f; _at = Player.GlobalPosition with { Y = _at.Y }; } else Player.ForceMove = 0; if (_tst % 3 == 0) P(Describe() + " | " + Messages.Text); break;
            case "npc": if (_tst == 1) { Go(new Vector3(-4, 0, 1)); ForceBreach(); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 8), 0, "D-1650"); _tn.MakeAutonomous(HumanRole.ClassD, _tn.GlobalPosition, 0); _tn.KnockOut(); _tn.KnockedOut = 70 * 60; } if (_tst % 4 == 0) P(Describe() + $" npc gone {!Live.Here(_tn)}"); break;
            case "burn":
                if (_tst == 1) { Go(new Vector3(0, 0, 8), 180); ForceBreach(); _at = W(new Vector3(0, 0, 10.5f)); var f = Item("Flamethrower", Flame, PlayerLocal); f.Data.State = 40; Inv.PickItem(f); Inv.PickItem(Item("Flame Propellant", FlameGun.Fuel, PlayerLocal)); Inv.SelectedItem = f; FlameGun.ForceWho = Player; } if (_tst is > 2 and < 20 && _st != St.Glass) { Go(L(_at) + new Vector3(0, -0.65f, -2.4f), 180); Player.PitchDeg = 33; } FlameGun.ForceTrigger = _tst is > 2 and < 30 && _st != St.Glass || _tst is > 32 and < 60 && FlameGun.Left(Gun0()) > 0;
                if (_tst == 62) { P($"R pressed at {FlameGun.Left(Gun0())}"); FlameGun.ForceLoad = true; } if (_tst % 4 == 0) P(Describe() + $" fuel {FlameGun.Left(Gun0())} cans {string.Join(",", Inv.Slots.Where(s => s?.Data.TempName == FlameGun.Fuel).Select(s => FlameGun.Left(s!)))} | {Messages.Text}"); break;
            case "fill":
                if (_tst == 1) { var f = Item("Flamethrower", Flame, PlayerLocal); f.Data.State = 30; var c1 = Item("Flame Propellant", FlameGun.Fuel, PlayerLocal); var old = Item("Flame Projector", "flame031", PlayerLocal); old.Data.State2 = 9; foreach (var x in new[] { f, c1, old }) Inv.PickItem(x); Inv.Combine(c1, f); P($"gun {FlameGun.Left(f)} can {FlameGun.Left(c1)} | {Messages.Text}"); Inv.Combine(f, c1); P($"again: gun {FlameGun.Left(f)} can {FlameGun.Left(c1)} | {Messages.Text}"); Inv.Combine(c1, old); P($"projector {AnnexFlame.Left(old)} can {FlameGun.Left(c1)} kept {Inv.Slots.Contains(c1)} | {Messages.Text}"); f.Data.State = 100; Inv.Combine(c1, f); P($"last: gun {FlameGun.Left(f)} can kept {Inv.Slots.Contains(c1)} | {Messages.Text}"); } break;
            case "glide": if (_tst == 1) { ForceBreach(); _at = W(new Vector3(2.6f, 0, 8.6f)); } _still = 9; _think = 9; if (_at.DistanceTo(_goal) < 1.3f || _tst == 1) _goal = W(new Vector3(2.6f, 0.1f, L(_at).Z > 4.4f ? 1.3f : 8.6f)); if (_tst % 8 == 0) P($"{L(_at):0.0}"); break;   // (pictures: to and fro under the door)
            case "door": if (_tst == 1) { Go(new Vector3(-4.2f, 0, 1)); ForceBreach(); _at = W(new Vector3(2.6f, 0, 6.6f)); } _still = 9; _think = 9; _goal = W(new Vector3(2.6f, 0.1f, 1.2f)); if (_tst % 2 == 0) P($"at {L(_at):0.00} speed {_speed:0.00} swell {_swell:0.00} gap {_gap:0.00} spread {string.Join(" ", _spread.Select(x => x.ToString("0.0")))}"); break;
            case "home": if (_tst == 1) { Go(new Vector3(-4, 0, 1)); ForceBreach(); } if (_tst == 5) { P(Describe()); Fence(); } if (_tst > 5 && _tst % 3 == 0) P(Describe() + " | " + Messages.Text); break;
        }
    }

    const string Letter = @"(copied from the original)

FREDRICKSBURG, March 1908

They have eaten the dog now. Papa says eaten. There was the collar.

We have put the beds up on bricks and there is a lamp in every room, and we have oil until Friday. Frau Keller says that it only wants us to be quiet. She sat on her porch all of Tuesday evening and it went by her steps like a cat.

But the baby won't be quiet.

If the soldiers come tell them not to sleep on the ground.";
    const string DocText = @"Item #: SCP-165

Object Class: Keter

Special Containment Procedures: SCP-165 is held inside a microwave field with an emitter at each corner. It is fed once every nine days, through the gate, with cattle of at least 750 kg. Highest quarantine procedures apply. In a breach MTF Epsilon-9 is to be called.

Description: SCP-165 is a colony of mites, each three quarters of a millimetre long, each carrying a grain of sand on its back. There are enough of them to make a dune.

They find their food by its breath. They will follow somebody running for a long way. They don't seem to notice somebody who isn't moving and isn't breathing much.

The bite numbs. People have slept through it.

They don't like heat, and they don't like light. Above a certain temperature the sand turns to glass, and what's in it stops being a problem.

If the field drops, get it up again: they'd sooner be warm on their terms than on ours, and what's left will come home.";
}
