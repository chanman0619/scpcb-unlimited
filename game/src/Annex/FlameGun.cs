using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-165's flamethrower in the hands (user 2026-12-27: "it should be a weapon like the tranquilizer gun or p90"). Double-click it to
/// hold it: the left mouse button burns for as long as it's held, R (or combining the two in the inventory) fits a Flame Propellant
/// canister, right click puts it away. Item state: Data.State = what's gone out of its canister, of <see cref="Full"/>; the same on a
/// canister. Co-op: one node a player on the host; a joined player's machine draws its own and leaves what it does to the host.
/// </summary>
public partial class FlameGun : Node
{
    public const string Gun = "flamer165", Fuel = "fuel165";
    /// <summary>A canister: 100 on the counter, about 13 seconds of flame.</summary>
    public const int Full = 100;
    const float Step = 0.13f, Reach = 6.2f; const int LoadTicks = 160;
    public PlayerController Player = null!; public Inventory Inv = null!; public Interaction Act = null!; public Scp165 Room = null!;
    static readonly Dictionary<PlayerController, FlameGun> _guns = new();
    /// <summary>Test hooks (the local player's).</summary>
    public static bool ForceTrigger, ForceLoad; public static PlayerController? ForceWho;
    bool Forced => ForceWho != null && IsInstanceValid(ForceWho) ? ForceWho == Player : Player.IsLocal;

    public static void Ensure(Scp165 room, PlayerController p, Inventory inv, Interaction act)
    {
        foreach (var k in _guns.Keys.Where(k => !IsInstanceValid(k) || !IsInstanceValid(_guns[k])).ToList()) _guns.Remove(k);
        foreach (var pl in Players.All.Count > 0 ? Players.All.ToList() : new List<PlayerController> { p })
        {
            if (_guns.ContainsKey(pl)) continue; var i = pl.Inv ?? (pl == p ? inv : null); var a = pl.Act ?? (pl == p ? act : null); if (i == null || a == null) continue;
            var g = new FlameGun { Name = $"FlameGun{pl.Slot}", Player = pl, Inv = i, Act = a, Room = room, ProcessMode = ProcessModeEnum.Pausable }; _guns[pl] = g; room.Root.AddChild(g);
        }
    }

    public static int Left(ItemNode it) => Mathf.Clamp(Full - (int)it.Data.State, 0, Full);

    /// <summary>What's in the canister goes into the gun (or into SCP-031's flame projector, ten bursts to a tank); an empty canister is
    /// thrown away. False: these two don't go together.</summary>
    public static bool Fill(Inventory inv, ItemNode can, ItemNode gun)
    {
        if (can.Data.TempName != Fuel || gun.Data.TempName is not (Gun or "flame031")) return false; bool old = gun.Data.TempName != Gun;
        int need = old ? (int)gun.Data.State2 * (Full / AnnexFlame.Uses) : Full - Left(gun), take = Mathf.Min(need, Left(can));
        if (need <= 0) { AnnexModule.Say("The tank's full already.", 3); return true; }
        if (old) { take -= take % (Full / AnnexFlame.Uses); if (take <= 0) { AnnexModule.Say("There isn't a burst left in the canister.", 3); return true; } gun.Data.State2 -= take / (Full / AnnexFlame.Uses); } else gun.Data.State = Mathf.Max(0, gun.Data.State - take);
        can.Data.State += take; bool dry = Left(can) <= 0; if (dry) inv.RemoveItem(can); Sfx.Play2D(inv, AnnexMesh.AssetPath("flameload165.wav"), 0.8f);
        AnnexModule.Say(dry ? $"You screw the canister in and leave the old one on the floor. {(old ? AnnexFlame.Left(gun) + " bursts" : Left(gun) + "%")} in the tank." : $"You top the tank up. The canister still sloshes: {Left(can)}% left in it.", 4); return true;
    }

    static readonly bool Fire1 = System.Array.IndexOf(CmdArgs.All, "--flamefire") >= 0;
    static readonly bool Side = System.Array.IndexOf(CmdArgs.All, "--flameside") >= 0;
    static readonly float LoadAt = float.TryParse(System.Array.Find(CmdArgs.All, x => x.StartsWith("--flameload="))?[12..], out float q) ? q : -1;   // held there (screenshots)
    static readonly Vector3 Hip = new(0.135f, -0.185f, -0.34f);
    Node3D _view = null!, _model = null!, _left = null!; Node3D? _can, _needle, _pilot, _trig; Vector3 _canAt; CanvasLayer _hud = null!; Label _ammo = null!; ColorRect _bar = null!;
    ItemNode? _held; float _raise, _bob, _burn, _shake, _t, _noise, _fire, _tell; int _load; bool _rWas, _lWas, _on;
    ItemNode? Held => Inv.SelectedItem is { } s && s.Data.TempName == Gun && !Inv.InvOpen && Player.KillTimer >= 0 ? s : null;
    int Spare() => Inv.SlotsAndPouches().Count(s => s.Data.TempName == Fuel);

    public override void _Ready()
    {
        _view = new Node3D { Name = "FlameView", Visible = false }; Player.Camera.AddChild(_view); if (!Player.IsLocal) return;
        _model = AnnexModels.Make(Gun)!; _view.AddChild(_model); _can = _model.FindChild("Can", true, false) as Node3D; _needle = _model.FindChild("Needle", true, false) as Node3D; _pilot = _model.FindChild("Pilot", true, false) as Node3D; _trig = _model.FindChild("Trigger", true, false) as Node3D; _canAt = _can?.Position ?? default;
        AnnexHeldView.ToViewModel(_model); if (_pilot != null) foreach (var c in _pilot.GetChildren()) if (c is MeshInstance3D { MaterialOverride: ShaderMaterial m } mi) { m.SetShaderParameter("fill", 1.6f); mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
        var up = new Vector3(0, 0.97f, -0.242f); var fwd = new Vector3(0, -0.242f, -0.97f); var grip = new Vector3(0, -0.045f, 0.058f);
        ViewHands.Build(_view, new ViewHands.Grip
        {
            Palm = grip + Vector3.Right * 0.017f, Dir = fwd, Across = up, Normal = Vector3.Left, Curl = new[] { new[] { 34f, 48f, 24f }, new[] { 85f, 80f, 30f }, new[] { 85f, 80f, 30f }, new[] { 85f, 75f, 30f } },
            ThumbDir = Vector3.Left * 0.8f + fwd * 0.5f + up * 0.15f, ThumbCurl = 15, Elbow = new Vector3(0.13f, -0.3f, 0.36f),
        });
        // the left hand under the canister, on a node of its own: it's the one that changes it
        _left = new Node3D { Name = "Left" }; _view.AddChild(_left);
        ViewHands.Build(_left, new ViewHands.Grip
        {
            Palm = new Vector3(0.004f, -0.0745f, -0.185f), Dir = new Vector3(0.96f, 0, -0.28f).Normalized(), Across = new Vector3(-0.28f, 0, -0.96f).Normalized(), Normal = Vector3.Up,
            Curl = new[] { new[] { 58f, 58f, 30f }, new[] { 60f, 60f, 30f }, new[] { 60f, 60f, 30f }, new[] { 62f, 58f, 30f } }, ThumbDir = new Vector3(-0.35f, 0.75f, -0.45f), ThumbCurl = 20, Elbow = new Vector3(-0.23f, -0.33f, 0.12f), Left = true,
        });
        void Mine(Node n) { if (n is GeometryInstance3D g) g.Layers = AnnexHeldView.ViewLayer; foreach (var c in n.GetChildren()) Mine(c); } Mine(_view);
        _hud = new CanvasLayer { Layer = 5, Visible = false }; AddChild(_hud);
        _ammo = new Label { AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -330, OffsetTop = -76, OffsetRight = -24, OffsetBottom = -36, HorizontalAlignment = HorizontalAlignment.Right }; _ammo.AddThemeFontSizeOverride("font_size", 26); _ammo.AddThemeColorOverride("font_color", new Color(0.9f, 0.9f, 0.9f)); _ammo.AddThemeColorOverride("font_outline_color", Colors.Black); _ammo.AddThemeConstantOverride("outline_size", 5); _hud.AddChild(_ammo);
        var back = new ColorRect { AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -154, OffsetTop = -34, OffsetRight = -24, OffsetBottom = -26, Color = new Color(0, 0, 0, 0.6f), MouseFilter = Control.MouseFilterEnum.Ignore }; _hud.AddChild(back); _bar = new ColorRect { Position = new Vector2(1, 1), Size = new Vector2(128, 6), Color = new Color(0.95f, 0.55f, 0.15f, 0.9f), MouseFilter = Control.MouseFilterEnum.Ignore }; back.AddChild(_bar);
        var cross = new Control { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f, MouseFilter = Control.MouseFilterEnum.Ignore }; foreach (var (x, y, w, h) in new[] { (-14, -1, 6, 2), (8, -1, 6, 2), (-1, -14, 2, 6), (-1, 8, 2, 6), (-1, -1, 2, 2) }) cross.AddChild(new ColorRect { Position = new Vector2(x, y), Size = new Vector2(w, h), Color = new Color(1, 1, 1, 0.6f), MouseFilter = Control.MouseFilterEnum.Ignore }); _hud.AddChild(cross);
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.FlameGun"); float dt = (float)delta;
        if (!IsInstanceValid(Player) || !IsInstanceValid(_view)) { QueueFree(); return; }
        using var __focus = Players.FocusOn(Player.IsLocal ? null : Player);
        if (Player.IsLocal && Engine.GetPhysicsFrames() % 70 == 0) Ensure(Room, Player, Inv, Act);   // late joiners
        var g = Held; bool mine = Player.IsLocal, puppet = mine && ScpcbD.Game.GameRoot.NetPuppet; _view.Visible = g != null && mine; if (mine) _hud.Visible = g != null;
        if (g == null) { _held = null; _load = 0; _on = false; _lWas = true; return; }
        if (g != _held) { _held = g; _raise = 1; _load = 0; if (mine) Messages.Show("Flamethrower: hold the left mouse button to burn, R to fit a propellant canister, right click to put it away.", 70 * 5); }
        bool captured = mine && Input.MouseMode == Input.MouseModeEnum.Captured; _t += dt; _raise = Mathf.Max(0, _raise - dt * 3.4f);   // (every player's: the host burns for a joiner)
        bool r = (mine ? Input.IsKeyPressed(Key.R) && captured : Player.Cmd.Reload) || Forced && ForceLoad; if (Forced) ForceLoad = false;
        if (r && !_rWas && _load == 0)
        {
            if (Left(g) >= Full) AnnexModule.Say("The tank's full.", 2); else if (Spare() == 0) AnnexModule.Say("You have no propellant canisters.", 3); else { _load = LoadTicks; Sfx.Play2D(Player, AnnexMesh.AssetPath("flameload165.wav"), 0.8f); }
        }
        _rWas = r; if (_load > 0 && --_load == 0 && !puppet && Inv.SlotsAndPouches().Where(s => s.Data.TempName == Fuel).OrderBy(Left).LastOrDefault() is { } can) { int take = Mathf.Min(Full - Left(g), Left(can)); g.Data.State = Mathf.Max(0, g.Data.State - take); can.Data.State += take; if (Left(can) <= 0) Inv.RemoveItem(can); }
        bool pull = Forced && ForceTrigger || mine && Fire1 || (mine ? Input.IsMouseButtonPressed(MouseButton.Left) && captured : Player.Cmd.UseHeld);
        bool busy = Act.ClosestLever != null || Act.EventHand != null || Act.ScreenHand != null || Inv.ClosestItem != null || Inv.ClosestBody != null;
        if (pull && !_lWas && busy && !(Forced && ForceTrigger || Fire1)) pull = false; else _lWas = pull;   // (a click that picks something up doesn't light it)
        bool can0 = pull && _load == 0 && _raise < 0.4f; if (can0 && Left(g) <= 0) { if (!_dry) { _dry = true; Sfx.Play2D(Player, "SFX\\Interact\\Button2.ogg", 0.5f); AnnexModule.Say(Spare() > 0 ? "It clicks and spits. The canister's empty. Press R to fit another." : "It clicks and spits. The canister's empty, and you haven't another.", 3); } } else if (!pull) _dry = false;
        _on = can0 && Left(g) > 0; if (_on) Burning(g, dt, puppet); else { _burn = 0; _fire = 0.3f; }
        if (mine) { Animate(g, dt); int left = Left(g), spare = Spare(); _ammo.Text = _load > 0 ? $"changing…   {spare}" : $"{left} / {spare}"; _ammo.AddThemeColorOverride("font_color", left <= 20 && _load == 0 ? new Color(1f, 0.45f, 0.3f) : new Color(0.9f, 0.9f, 0.9f)); _bar.Size = new Vector2(128 * left / (float)Full, 6); }
    }
    bool _dry;

    void Burning(ItemNode g, float dt, bool puppet)
    {
        var cam = Player.Camera; var from = cam.GlobalPosition; var dir = -cam.GlobalBasis.Z; if (Player.IsLocal) FlameJet.Feed(Room.A, Player.Slot, cam.GlobalTransform * Muzzle, dir);
        if ((_burn += dt) < Step) return; _burn -= Step; g.Data.State = Mathf.Min(Full, g.Data.State + 1); if (puppet) return;
        if ((_tell -= Step) <= 0) { _tell = 0.24f; Room.Flamed(Player.Slot, cam.GlobalTransform * Muzzle, dir); }
        var hit = cam.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, from + dir * Reach, 1 | DoorNode.DoorLayer)); float far = hit.Count > 0 ? from.DistanceTo((Vector3)hit["position"]) : Reach;
        if ((_noise -= Step) <= 0) { _noise = 0.6f; NpcHuman.Noise(from, 12); }
        foreach (var h in NpcHuman.All.ToList()) if (Live.Here(h) && !h.IsDead && In(from, dir, far, h.GlobalPosition, 0.35f) && (ScpAttack.NumberOf(h) is not { } num || ScpAttack.Allows(num))) { h.Hurt(7); NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec(); }
        Room.Burnt(from, dir, far, Step);
        if ((_fire -= Step) <= 0) { _fire = 0.4f; if (hit.Count > 0 && ((Vector3)hit["normal"]).Y > 0.7f && far > 1.6f && AnnexFires.Near((Vector3)hit["position"], 0.5f) == null) AnnexFires.Start(Room.A, (Vector3)hit["position"], 0.4f, 5, "165"); }
    }
    static readonly Vector3 Muzzle = new(0.1f, -0.13f, -0.95f);
    /// <summary>Is a point in the flame: a cone that opens as it goes.</summary>
    public static bool In(Vector3 from, Vector3 dir, float far, Vector3 p, float r)
    {
        var d = p - from; float along = d.Dot(dir); if (along < -0.2f || along > far + r) return false; return (d - dir * along).Length() < r + 0.12f + along * 0.17f;
    }

    void Animate(ItemNode g, float dt)
    {
        _shake = Mathf.MoveToward(_shake, _on ? 1 : 0, dt * 7); float moving = Mathf.Clamp(Player.CurrSpeed * 30, 0, 1); _bob += (0.09f + moving * 0.13f) * dt * 60;
        var bob = new Vector3(Mathf.Sin(_bob) * 0.007f * moving, -Mathf.Abs(Mathf.Cos(_bob)) * 0.009f * moving + Mathf.Sin(_bob * 0.23f) * 0.0022f, 0); var jit = new Vector3(Mathf.Sin(_t * 71) * 0.0011f, Mathf.Sin(_t * 83 + 1) * 0.0013f, 0.014f + Mathf.Sin(_t * 57) * 0.0016f) * _shake;
        float k = LoadAt >= 0 ? LoadAt : _load > 0 ? 1 - _load / (float)LoadTicks : 0, tip = Mathf.SmoothStep(0, 0.16f, k) * (1 - Mathf.SmoothStep(0.84f, 1, k)), away = Mathf.SmoothStep(0.2f, 0.42f, k) * (1 - Mathf.SmoothStep(0.5f, 0.68f, k));
        var pos = Hip + bob + jit + new Vector3(-0.045f, 0.035f, -0.01f) * tip + Vector3.Down * 0.3f * _raise; var rot = new Basis(Vector3.Right, 0.2f * tip - 0.55f * _raise + 0.012f * _shake) * new Basis(Vector3.Forward, 0.42f * tip) * new Basis(Vector3.Up, 0.045f - 0.16f * tip);
        _view.Transform = Side ? new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(0.25f, 0, -0.75f)) : new Transform3D(rot, pos);
        // the canister comes out backwards off its thread, goes down out of sight in the left hand, and a full one comes up
        var off = new Vector3(-0.1f, -0.34f, 0.12f) * away; _left.Position = off; if (_can != null) { _can.Position = _canAt + off; _can.Rotation = new Vector3(0, 0, Mathf.Pi * (Mathf.SmoothStep(0.1f, 0.22f, k) + Mathf.SmoothStep(0.68f, 0.82f, k))); }
        if (_needle != null) _needle.Rotation = new Vector3(0, 0, Mathf.DegToRad(220 - 260 * Left(g) / (float)Full + (_on ? 5 * Mathf.Sin(_t * 47) : 0))); if (_trig != null) _trig.Rotation = new Vector3(-0.35f * _shake, 0, 0); if (_pilot != null) { _pilot.Visible = away < 0.02f; _pilot.Scale = Vector3.One * (1 + 0.16f * Mathf.Sin(_t * 31) + 0.1f * Mathf.Sin(_t * 53)); }
    }
}

/// <summary>The jet itself, one a player, on every machine: a bright root, rolling flame, smoke off the end, the light it throws, its
/// roar. Fed while it burns; it dies by itself.</summary>
public partial class FlameJet : Node3D
{
    static readonly Dictionary<int, FlameJet> _all = new();
    float _left, _t; int _slot; CpuParticles3D _root = null!, _flame = null!, _smoke = null!; OmniLight3D _light = null!; AudioStreamPlayer3D? _roar; Vector3 _dir = Vector3.Forward; bool _was;

    public static void Feed(Annex a, int slot, Vector3 at, Vector3 dir, float keep = 0.12f)
    {
        if (!_all.TryGetValue(slot, out var j) || !IsInstanceValid(j)) { _all[slot] = j = new FlameJet { _slot = slot }; a.AddChild(j); }
        j.GlobalPosition = at; j._dir = dir.Normalized(); j._left = Mathf.Max(j._left, keep); var b = Basis.LookingAt(j._dir, Mathf.Abs(j._dir.Y) > 0.98f ? Vector3.Right : Vector3.Up); j.GlobalBasis = b;
    }
    public override void _Ready()
    {
        static Curve Cu(params (float t, float v)[] p) { var c = new Curve { MaxValue = 4 }; foreach (var (t, v) in p) c.AddPoint(new Vector2(t, v)); return c; }
        static Gradient Gr(params (float t, Color c)[] p) => new() { Offsets = p.Select(x => x.t).ToArray(), Colors = p.Select(x => x.c).ToArray() };
        CpuParticles3D Make(int n, float life, float v0, float v1, float spread, float size, Curve grow, Gradient ramp, string tex, bool add, float rise) { var p = new CpuParticles3D { Amount = n, Lifetime = life, Emitting = false, LocalCoords = false, Direction = Vector3.Forward, Spread = spread, InitialVelocityMin = v0, InitialVelocityMax = v1, Gravity = new Vector3(0, rise, 0), DampingMin = 1.5f, DampingMax = 3.5f, AngleMin = 0, AngleMax = 360, AngularVelocityMin = -160, AngularVelocityMax = 160, ScaleAmountMin = 0.75f, ScaleAmountMax = 1.25f, ScaleAmountCurve = grow, ColorRamp = ramp, Mesh = new QuadMesh { Size = Vector2.One * size, Material = AnnexFx.Sprite(tex, add) } }; AddChild(p); return p; }
        _root = Make(34, 0.2f, 9, 12, 1.5f, 0.12f, Cu((0, 0.5f), (1, 1.6f)), Gr((0, new Color(0.55f, 0.7f, 1f, 0.5f)), (0.35f, new Color(1f, 0.95f, 0.75f, 0.7f)), (1, new Color(1f, 0.7f, 0.25f, 0))), "GFX\\smoke2.png", true, 0);
        _flame = Make(170, 0.62f, 10.5f, 13.5f, 5f, 0.6f, Cu((0, 0.22f), (0.35f, 1f), (1, 2.3f)), Gr((0, new Color(1f, 0.92f, 0.6f, 0.5f)), (0.2f, new Color(1f, 0.66f, 0.18f, 0.55f)), (0.6f, new Color(1f, 0.36f, 0.05f, 0.42f)), (0.88f, new Color(0.7f, 0.13f, 0.02f, 0.2f)), (1, new Color(0.2f, 0.03f, 0, 0))), "GFX\\smoke2.png", true, 2.2f);
        _smoke = Make(34, 1.5f, 6.5f, 9f, 8, 0.6f, Cu((0, 0.3f), (0.4f, 1.1f), (1, 2.6f)), Gr((0, new Color(0.1f, 0.08f, 0.07f, 0)), (0.35f, new Color(0.1f, 0.08f, 0.07f, 0)), (0.5f, new Color(0.09f, 0.08f, 0.075f, 0.3f)), (1, new Color(0.08f, 0.08f, 0.08f, 0))), "GFX\\smoke.png", false, 1.6f);
        _light = new OmniLight3D { LightColor = new Color(1, 0.58f, 0.24f), LightEnergy = 0, OmniRange = 9, Position = new Vector3(0, 0.1f, -2.2f), Visible = false }; AddChild(_light);
        if (Sfx.Get(AnnexMesh.AssetPath("flameloop165.wav"))?.Duplicate() is AudioStreamWav w) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); _roar = new AudioStreamPlayer3D { Stream = w, MaxDistance = 26, UnitSize = 3f, VolumeDb = -60 }; AddChild(_roar); }
    }
    public override void _Process(double delta)
    {
        float dt = (float)delta; _t += dt; _left -= dt; bool on = _left > 0; _root.Emitting = _flame.Emitting = _smoke.Emitting = on;
        if (on != _was) { Sfx.Play3D(this, AnnexMesh.AssetPath(on ? "flamestart165.wav" : "flamestop165.wav"), 16, on ? 0.8f : 0.6f); if (on && _roar is { Playing: false }) _roar.Play(); } _was = on;
        float e = _light.LightEnergy = Mathf.MoveToward(_light.LightEnergy, on ? 3.2f + 0.7f * Mathf.Sin(_t * 37) + 0.5f * Mathf.Sin(_t * 61) : 0, dt * (on ? 30 : 9)); _light.Visible = e > 0.02f;
        if (_roar != null) { _roar.VolumeDb = Mathf.MoveToward(_roar.VolumeDb, on ? -4 : -60, dt * (on ? 500 : 200)); if (!on && _roar.Playing && _roar.VolumeDb <= -55) _roar.Stop(); }
        if (!on && _left < -6) { _all.Remove(_slot); QueueFree(); }
    }
}
