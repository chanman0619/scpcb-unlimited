using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-027's tranquilizer pistol in the hand (user 2026-12-11: "give the tranquilizer gun its own fps model as well
/// as nearby darts that can be used as ammunition"). Double-click it in the inventory to hold it: a CO2 dart pistol
/// in first person. Left click fires the loaded dart (single shot), R loads a Tranquilizer Dart from the
/// inventory, right click puts it away. A dart puts a person under for a while; SCP-027-02 the module handles
/// (<see cref="OnDart"/>). Item state: Data.State = 1 with a dart in the breech.
/// </summary>
public partial class TranqGun : Node
{
    public const string Gun = "tranq027", Dart = "dart027";
    public PlayerController Player = null!;
    public Inventory Inv = null!;
    public Interaction Interaction = null!;
    /// <summary>A dart hit this person: return true if a module dealt with it (SCP-027-02's host).</summary>
    public static System.Func<NpcHuman, bool>? OnDart;
    static readonly System.Collections.Generic.Dictionary<PlayerController, TranqGun> _guns = new();
    static Node? _parent;

    /// <summary>A pistol for every player (co-op: one each, players who join later get theirs on the next check).</summary>
    public static void Ensure(Node parent, PlayerController p, Inventory inv, Interaction inter)
    {
        _parent = parent;
        foreach (var k in _guns.Keys.Where(k => !IsInstanceValid(k) || !IsInstanceValid(_guns[k])).ToList()) _guns.Remove(k);
        foreach (var pl in Players.All.Count > 0 ? Players.All : new System.Collections.Generic.List<PlayerController> { p })
        {
            if (_guns.ContainsKey(pl)) continue;
            var pinv = pl.Inv ?? (pl == p ? inv : null); var pact = pl.Act ?? (pl == p ? inter : null);
            if (pinv == null || pact == null) continue;
            var g = new TranqGun { Name = $"TranqGun{pl.Slot}", Player = pl, Inv = pinv, Interaction = pact, ProcessMode = ProcessModeEnum.Pausable };
            _guns[pl] = g;
            parent.AddChild(g);
        }
    }

    static readonly bool DartLog = System.Array.IndexOf(CmdArgs.All, "--tranqlog") >= 0;
    static readonly bool Side = System.Array.IndexOf(CmdArgs.All, "--tranqside") >= 0, Below = System.Array.IndexOf(CmdArgs.All, "--tranqback") >= 0;
    static readonly Vector3 HipPos = new(0.11f, -0.125f, -0.36f);
    const int LoadTicks = 100;
    Node3D _view = null!;
    Node3D _dartInBreech = null!;
    CanvasLayer _hud = null!;
    Label _ammo = null!;
    ItemNode? _held;
    float _kick, _raise, _bob;
    int _load, _cool;
    bool _rWas, _lWas;

    ItemNode? Held => Inv.SelectedItem is { } s && s.Data.TempName == Gun && !Inv.InvOpen && Player.KillTimer >= 0 ? s : null;

    /// <summary>Test hooks.</summary>
    public static bool ForceTrigger, ForceLoad;

    public override void _Ready()
    {
        _view = new Node3D { Name = "TranqView", Visible = false };
        Player.Camera.AddChild(_view);
        var shader = GD.Load<Shader>("res://shaders/viewmodel.gdshader");
        Material Mat(Color c, float fill = 0.3f)
        {
            var m = new ShaderMaterial { Shader = shader };
            m.SetShaderParameter(Sn.Of("tint"), c); m.SetShaderParameter(Sn.Of("fill"), fill);
            return m;
        }
        _dartInBreech = Build(_view, Mat);
        BuildHand(Mat);

        _hud = new CanvasLayer { Layer = 5, Visible = false };
        AddChild(_hud);
        _ammo = new Label { AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -230, OffsetTop = -70, OffsetRight = -24, OffsetBottom = -24, HorizontalAlignment = HorizontalAlignment.Right };
        _ammo.AddThemeFontSizeOverride("font_size", 26);
        _ammo.AddThemeColorOverride("font_color", new Color(0.9f, 0.9f, 0.9f));
        _ammo.AddThemeColorOverride("font_outline_color", Colors.Black);
        _ammo.AddThemeConstantOverride("outline_size", 5);
        _hud.AddChild(_ammo);
        var cross = new Control { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f, MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var (x, y, w, h) in new[] { (-8, -1, 5, 2), (3, -1, 5, 2), (-1, -8, 2, 5), (-1, 3, 2, 5) })
            cross.AddChild(new ColorRect { Position = new Vector2(x, y), Size = new Vector2(w, h), Color = new Color(1, 1, 1, 0.6f), MouseFilter = Control.MouseFilterEnum.Ignore });
        _hud.AddChild(cross);
    }

    /// <summary>The pistol, in gun space (barrel along -Z, the top of the grip at the origin): a squared-off
    /// frame, a long barrel over a silver CO2 cylinder, a rubber grip raked back, trigger and guard, sights, the
    /// cocking knob, and the dart's red tail in the open breech. Returns the dart (hidden when it's empty).
    /// Shared with the item model on the floor.</summary>
    public static Node3D Build(Node3D r, System.Func<Color, float, Material> mat)
    {
        var frame = mat(new Color(0.17f, 0.18f, 0.19f), 0.3f);
        var black = mat(new Color(0.06f, 0.06f, 0.065f), 0.3f);
        var steel = mat(new Color(0.55f, 0.57f, 0.6f), 0.3f);
        var orange = mat(new Color(0.85f, 0.42f, 0.08f), 0.35f);
        AnnexMesh.Box(r, new Vector3(0, 0.03f, -0.045f), new Vector3(0.03f, 0.042f, 0.16f), frame);                 // the frame
        AnnexMesh.Box(r, new Vector3(0, 0.054f, -0.03f), new Vector3(0.022f, 0.008f, 0.11f), frame);                // its top rail
        AnnexMesh.Cyl(r, new Vector3(0, 0.04f, -0.215f), 0.0095f, 0.19f, steel, new Vector3(90, 0, 0), 14);         // the barrel
        AnnexMesh.Cyl(r, new Vector3(0, 0.04f, -0.31f), 0.012f, 0.014f, black, new Vector3(90, 0, 0), 14);          // muzzle ring
        AnnexMesh.Cyl(r, new Vector3(0, 0.009f, -0.17f), 0.0105f, 0.15f, mat(new Color(0.75f, 0.76f, 0.78f), 0.35f), new Vector3(90, 0, 0), 14);   // CO2 cylinder
        AnnexMesh.Ball(r, new Vector3(0, 0.009f, -0.245f), 0.0105f, mat(new Color(0.75f, 0.76f, 0.78f), 0.35f));
        AnnexMesh.Box(r, new Vector3(0, 0.02f, -0.24f), new Vector3(0.014f, 0.02f, 0.012f), frame);                 // the barrel band
        AnnexMesh.Box(r, new Vector3(0, -0.04f, 0.028f), new Vector3(0.028f, 0.105f, 0.042f), black, new Vector3(-16, 0, 0));   // the grip
        for (int i = 0; i < 4; i++)                                                                                    // its grooves
            AnnexMesh.Box(r, new Vector3(0, -0.012f - i * 0.022f, 0.006f + i * 0.0062f), new Vector3(0.03f, 0.004f, 0.006f), frame, new Vector3(-16, 0, 0));
        AnnexMesh.Box(r, new Vector3(0, -0.017f, -0.03f), new Vector3(0.008f, 0.006f, 0.05f), frame);               // trigger guard
        AnnexMesh.Box(r, new Vector3(0, -0.006f, -0.054f), new Vector3(0.008f, 0.024f, 0.006f), frame);
        AnnexMesh.Box(r, new Vector3(0, 0.0f, -0.018f), new Vector3(0.005f, 0.02f, 0.006f), black, new Vector3(-20, 0, 0));    // trigger
        AnnexMesh.Box(r, new Vector3(0, 0.064f, -0.29f), new Vector3(0.004f, 0.012f, 0.008f), orange);             // front sight (a hunter's orange dot)
        foreach (float sx in new[] { -0.007f, 0.007f }) AnnexMesh.Box(r, new Vector3(sx, 0.062f, 0.02f), new Vector3(0.005f, 0.01f, 0.008f), black);   // rear sight
        AnnexMesh.Cyl(r, new Vector3(0.022f, 0.038f, 0.01f), 0.006f, 0.014f, steel, new Vector3(0, 0, 90), 10);    // cocking knob
        AnnexMesh.Box(r, new Vector3(0.0155f, 0.04f, -0.06f), new Vector3(0.002f, 0.016f, 0.045f), black);        // the open breech, a slot on the right
        var dart = new Node3D { Name = "Dart" };
        r.AddChild(dart);
        AnnexMesh.Cyl(dart, new Vector3(0.012f, 0.04f, -0.06f), 0.0042f, 0.04f, mat(new Color(0.8f, 0.8f, 0.82f), 0.4f), new Vector3(90, 0, 0), 8);   // its barrel
        AnnexMesh.Cyl(dart, new Vector3(0.012f, 0.04f, -0.035f), 0.0055f, 0.012f, mat(new Color(0.85f, 0.1f, 0.1f), 0.5f), new Vector3(90, 0, 0), 8);   // its red tail
        return dart;
    }

    /// <summary>The right hand round the raked grip, index finger along the trigger guard, thumb over on the left;
    /// the left hand wrapped over the right's fingers, its thumb forward along the frame.</summary>
    void BuildHand(System.Func<Color, float, Material> _)
    {
        // measured on the model: the grip's centre, its axis (raked 16 degrees) and "forward" across it
        var G = new Vector3(0, -0.04f, 0.028f);
        var up = new Vector3(0, 0.961f, -0.276f);
        var fwd = new Vector3(0, -0.276f, -0.961f);
        // right hand: palm flat on the right of the grip, knuckles at its front edge, fingers round the front and
        // back along the left side; index finger straight along the trigger guard; thumb over onto the left
        ViewHands.Build(_view, new ViewHands.Grip
        {
            Palm = G + Vector3.Right * 0.016f, Dir = fwd, Across = up, Normal = Vector3.Left,
            Curl = new[] { new[] { 8f, 10f, 6f }, new[] { 85f, 80f, 30f }, new[] { 85f, 80f, 30f }, new[] { 85f, 75f, 30f } },
            ThumbDir = Vector3.Left * 0.8f + fwd * 0.55f + up * 0.1f, ThumbCurl = 15, Elbow = new Vector3(0.11f, -0.3f, 0.34f),
        });
        // left hand over the right's fingers from the left, a little lower; its thumb forward along the frame
        ViewHands.Build(_view, new ViewHands.Grip
        {
            Palm = G + Vector3.Left * 0.036f - up * 0.012f - fwd * 0.004f, Dir = fwd, Across = up, Normal = Vector3.Right,
            Curl = new[] { new[] { 80f, 70f, 25f }, new[] { 82f, 72f, 25f }, new[] { 82f, 72f, 25f }, new[] { 82f, 70f, 25f } },
            ThumbDir = fwd + up * 0.25f, ThumbCurl = 5, Elbow = new Vector3(-0.2f, -0.33f, 0.26f), Left = true,
        });
    }

    int Spare() => Inv.SlotsAndPouches().Count(s => s.Data.TempName == Dart);

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.TranqGun");
        // its player left the game (v0.18.1: their pistol went on, on a freed camera, throwing every frame)
        if (!IsInstanceValid(Player) || !IsInstanceValid(_view)) { if (_guns.TryGetValue(Player, out var mine) && mine == this) _guns.Remove(Player); QueueFree(); return; }
        using var __focus = Players.FocusOn(Player.IsLocal ? null : Player);
        if (Player.IsLocal && Engine.GetPhysicsFrames() % 70 == 0 && _parent != null && IsInstanceValid(_parent)) Ensure(_parent, Player, Inv, Interaction);   // late joiners
        var g = Held;
        _view.Visible = g != null && Player.IsLocal;   // another player's pistol: their own screen draws it
        _hud.Visible = g != null && Player.IsLocal;
        if (g == null) { _held = null; _load = 0; return; }
        if (g != _held) { _held = g; _raise = 1; _load = 0; Messages.Show("Tranquilizer pistol: left click to fire a dart, R to load one, right click to put it away.", 70 * 4); }
        if (_cool > 0) _cool--;
        bool captured = Player.IsLocal && Input.MouseMode == Input.MouseModeEnum.Captured;
        bool force = Player.IsLocal;   // the test hooks drive the local pistol
        // loading: a dart from the inventory into the breech
        bool r = (Player.IsLocal ? Input.IsKeyPressed(Key.R) && captured : Player.Cmd.Reload) || (force && ForceLoad);
        if (r && !_rWas && _load == 0)
        {
            if (g.Data.State >= 1) Messages.Show("There's already a dart in the breech.", 70 * 2);
            else if (Inv.SlotsAndPouches().FirstOrDefault(s => s.Data.TempName == Dart) is not { } dart) Messages.Show("You have no tranquilizer darts.", 70 * 3);
            else { Inv.RemoveItem(dart); _load = LoadTicks; Sfx.Play2D(Player, AnnexMesh.AssetPath("tranq027_load.wav"), 0.8f); }
        }
        _rWas = r; if (force) ForceLoad = false;
        if (_load > 0 && --_load == 0) g.Data.State = 1;
        // firing: one dart, then load another
        bool trigger = (force && ForceTrigger) || (Player.IsLocal ? Input.IsMouseButtonPressed(MouseButton.Left) && captured : Player.Cmd.UseHeld);
        bool busy = Interaction.ClosestDoor != null || Interaction.ClosestLever != null || Interaction.EventHand != null || Interaction.ScreenHand != null
                    || Inv.ClosestItem != null || Inv.ClosestBody != null;
        if (trigger && !_lWas && (!busy || (force && ForceTrigger)) && _load == 0 && _raise < 0.35f && _cool <= 0)
        {
            if (g.Data.State >= 1) Fire(g);
            else { Sfx.Play2D(Player, "SFX\\Interact\\Button2.ogg", 0.5f); Messages.Show(Spare() > 0 ? "No dart loaded. Press R to load one." : "No dart loaded, and you have none left.", 70 * 2); }
            _cool = 25;
        }
        _lWas = trigger; if (force) ForceTrigger = false;
        _dartInBreech.Visible = g.Data.State >= 1 || _load > 0 && _load < LoadTicks / 2;
        Animate();
        int spare = Spare();
        _ammo.Text = _load > 0 ? $"reloading…   {spare}" : $"{g.Data.State:0} / {spare}";   // the P90's counter (user 2026-12-11)
    }

    void Animate()
    {
        _kick = Mathf.Max(0, _kick - 0.12f);
        _raise = Mathf.Max(0, _raise - 0.06f);
        float moving = Mathf.Clamp(Player.CurrSpeed * 30, 0, 1);
        _bob += 0.12f + moving * 0.12f;
        var bob = new Vector3(Mathf.Sin(_bob) * 0.006f * moving, -Mathf.Abs(Mathf.Cos(_bob)) * 0.008f * moving + Mathf.Sin(_bob * 0.25f) * 0.002f, 0);
        float dip = 0;
        if (_load > 0) { float t = 1 - _load / (float)LoadTicks; dip = Mathf.Sin(Mathf.Clamp(t, 0, 1) * Mathf.Pi); }
        var pos = HipPos + bob + new Vector3(-0.03f * dip, -0.06f * dip - 0.25f * _raise, 0.04f * _kick);
        var rot = new Basis(Vector3.Right, -0.25f * dip - 0.6f * _raise + 0.12f * _kick) * new Basis(Vector3.Forward, -0.7f * dip) * new Basis(Vector3.Up, 0.05f);
        _view.Transform = new Transform3D(rot, pos);
        if (Side) _view.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(0, 0, -0.55f));   // --tranqside: profile (model check)
        if (Below) _view.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi * 0.85f), new Vector3(0, 0, -0.5f));   // --tranqback: from in front, left
    }

    void Fire(ItemNode g)
    {
        g.Data.State = 0;
        _kick = 1;
        Sfx.Play2D(Player, AnnexMesh.AssetPath("tranq027_fire.wav"), 0.9f);
        NpcHuman.Noise(Player.GlobalPosition, 8);
        var cam = Player.Camera;
        var from = cam.GlobalPosition;
        var dir = -cam.GlobalBasis.Z;
        const float Range = 25f;
        var space = cam.GetWorld3D().DirectSpaceState;
        var wall = space.IntersectRay(Ray.Q(from, from + dir * Range, 1 | DoorNode.DoorLayer));
        float best = wall.Count > 0 ? from.DistanceTo((Vector3)wall["position"]) : Range;
        Node3D? who = null;
        foreach (var h in NpcHuman.All)
        {
            if (!IsInstanceValid(h) || !h.Visible || h.IsDead || h.KnockedOut > 0) continue;
            float t = RayCapsule(from, dir, h.GlobalPosition + Vector3.Down * 0.2f, h.GlobalPosition + Vector3.Up * 1.3f, 0.28f);
            if (t > 0 && t < best) { best = t; who = h; }
        }
        foreach (var m in NpcMtf.All)
        {
            if (!IsInstanceValid(m) || !m.Visible || m.IsDead) continue;
            float t = RayCapsule(from, dir, m.GlobalPosition + Vector3.Down * 0.2f, m.GlobalPosition + Vector3.Up * 1.3f, 0.28f);
            if (t > 0 && t < best) { best = t; who = m; }
        }
        if (DartLog) GD.Print($"[tranq] player {Player.Slot} fires: wall {(wall.Count > 0 ? ((Node)wall["collider"]).Name + " at " + from.DistanceTo((Vector3)wall["position"]).ToString("0.00") + "m" : "none")}, hit {(who as Node)?.Name ?? "nobody"}, nearest npc {NpcHuman.All.Where(IsInstanceValid).OrderBy(h => h.GlobalPosition.DistanceTo(from)).Select(h => h.Name + " " + h.GlobalPosition.DistanceTo(from).ToString("0.0") + "m").FirstOrDefault()}");
        switch (who)
        {
            case NpcHuman h when OnDart?.Invoke(h) == true: break;
            case NpcHuman h:
                // a dart: they stagger, and go down for the better part of a minute
                h.KnockedOut = Mathf.Max(h.KnockedOut, 70 * 45);
                Sfx.Play3D(h, "SFX\\General\\BodyFall.ogg", 10);
                Messages.Show($"The dart takes {h.DisplayName} in the side. They stagger, and go down.", 70 * 4);
                NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec();
                break;
            case NpcMtf m:
                Sfx.Play3D(m, "SFX\\General\\BulletHit.ogg", 8, 0.4f);
                Messages.Show("The dart snaps off the MTF operative's armour.", 70 * 3);
                break;
            default:
                if (wall.Count > 0) Sfx.Play3D(Player, "SFX\\Interact\\Button2.ogg", 6, 0.3f);
                break;
        }
    }

    static float RayCapsule(Vector3 o, Vector3 d, Vector3 a, Vector3 b, float r)
    {
        var ab = b - a; var w = o - a;
        float bb = d.Dot(ab), cc = ab.Dot(ab), dd = d.Dot(w), ee = ab.Dot(w);
        float denom = cc - bb * bb;
        float u = denom > 1e-6f ? Mathf.Clamp((ee - bb * dd) / denom, 0, 1) : 0;
        var c = a + ab * u; var oc = o - c;
        float b2 = oc.Dot(d), c2 = oc.Dot(oc) - r * r, disc = b2 * b2 - c2;
        if (disc < 0) return -1;
        float t = -b2 - Mathf.Sqrt(disc);
        return t > 0 ? t : -1;
    }
}
