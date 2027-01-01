using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Player;

/// <summary>
/// The player's gun (user design 2026-12-09). Double-click a P90 in the inventory to hold it: it shows
/// in first person, holding the left button fires (automatic, hitscan), R reloads from the spare
/// rounds, the right button puts it away. Rounds hurt people (they react as to a punch: guards turn
/// hostile, Class-D fight back), MTF and SCP-049-2, and leave holes in walls. Item state: Data.State
/// = rounds in the magazine, Data.State2 = spare rounds.
/// </summary>
public partial class PlayerGun : Node
{
    public PlayerController Player = null!;
    public Interaction Interaction = null!;
    public Inventory Inventory = null!;

    const int FireTicks = 6;        // ~11 rounds a second
    const int ReloadTicks = 150;    // about two seconds
    const float Range = 60f;
    static readonly Vector3 HipPos = new(0.12f, -0.115f, -0.36f);
    static readonly float AimPitch = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--gunpitch=")) is { } gp ? float.Parse(gp[11..], System.Globalization.CultureInfo.InvariantCulture) : 0.19f;
    static readonly bool BigHoles = System.Array.IndexOf(CmdArgs.All, "--bigholes") >= 0;
    static readonly bool Side = System.Array.IndexOf(CmdArgs.All, "--gunside") >= 0;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--gunlog") >= 0;

    Node3D _view = null!;
    MeshInstance3D? _mesh;
    OmniLight3D _flash = null!;
    MeshInstance3D _flashQuad = null!;
    CanvasLayer _hud = null!;
    Label _ammo = null!;
    Control _cross = null!;
    ItemNode? _held;
    int _cool, _reload, _flashT, _dryClick;
    float _kick, _raise, _bob;
    bool _rWas;
    public int ShotsFired { get; private set; }
    public string LastHit { get; private set; } = "";

    /// <summary>The gun in hand right now (selected, inventory shut, alive), or null.</summary>
    public ItemNode? Held => Inventory.SelectedItem is { } s && (Guns.IsGun(s.Data.TempName) || Living(s)) && !ScpcbD.Annex.Scp101.ArmLost && !ScpcbD.Annex.Scp198.Has(Player) && !Inventory.InvOpen && Player.KillTimer >= 0 ? s : null;

    /// <summary>SCP-127, the gun that is alive: teeth instead of rounds, no reloading; R moves its selector.</summary>
    static bool Living(ItemNode g) => g.Data.TempName == ScpcbD.Annex.Scp127.Temp;
    Node3D? _live127, _flesh127, _arms; bool _wasTrigger;

    /// <summary>Test hook: fire as if the trigger were held.</summary>
    public bool ForceTrigger;
    /// <summary>Test hook: reload as if R were pressed.</summary>
    public bool ForceReload;

    public override void _Ready()
    {
        _view = new Node3D { Name = "GunView", Visible = false };
        Player.Camera.AddChild(_view);
        if (Guns.GunMesh is { } m)
        {
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/viewmodel.gdshader") };
            if (Guns.Texture is { } t) mat.SetShaderParameter(Sn.Of("albedo_tex"), t);
            _mesh = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Name = "P90" };
            _view.AddChild(_mesh);
        }
        if (System.Array.IndexOf(CmdArgs.All, "--noarms") < 0) BuildArms();
        Build127();
        if (System.Array.IndexOf(CmdArgs.All, "--gunmarks") >= 0)   // model check: markers at gun-space points, 2 cm apart
            for (int y = -7; y <= 3; y++) for (int z = -10; z <= 6; z++)
                _view.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = y == 0 || z == 0 ? 0.003f : 0.0018f, Height = y == 0 || z == 0 ? 0.006f : 0.0036f }, Position = new Vector3(0.03f, y * 0.02f, z * 0.02f), MaterialOverride = new StandardMaterial3D { AlbedoColor = (y % 5 == 0 || z % 5 == 0) ? Colors.Red : Colors.Yellow, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true } });
        _flash = new OmniLight3D { LightColor = new Color(1, 0.8f, 0.45f), OmniRange = 6, LightEnergy = 0, ShadowEnabled = false, Position = new Vector3(0, 0.02f, -0.34f) };
        _view.AddChild(_flash);
        var fmat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoColor = new Color(1, 0.75f, 0.35f, 0.9f), NoDepthTest = true,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, RenderPriority = 10,
            AlbedoTexture = FlashTexture(),   // a starburst, not a bare square (user 2026-12-11)
        };
        _flashQuad = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.13f, 0.13f) }, MaterialOverride = fmat, Visible = false, Position = new Vector3(0, 0.02f, -0.36f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _view.AddChild(_flashQuad);

        _hud = new CanvasLayer { Layer = 5, Visible = false };
        AddChild(_hud);
        _ammo = new Label { AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -230, OffsetTop = -70, OffsetRight = -24, OffsetBottom = -24, HorizontalAlignment = HorizontalAlignment.Right };
        _ammo.AddThemeFontSizeOverride("font_size", 26);
        _ammo.AddThemeColorOverride("font_color", new Color(0.9f, 0.9f, 0.9f));
        _ammo.AddThemeColorOverride("font_outline_color", Colors.Black);
        _ammo.AddThemeConstantOverride("outline_size", 5);
        _hud.AddChild(_ammo);
        _cross = new Control { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f, MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var (x, y, w, h) in new[] { (-9, -1, 6, 2), (3, -1, 6, 2), (-1, -9, 2, 6), (-1, 3, 2, 6) })
            _cross.AddChild(new ColorRect { Position = new Vector2(x, y), Size = new Vector2(w, h), Color = new Color(1, 1, 1, 0.7f), MouseFilter = Control.MouseFilterEnum.Ignore });
        _hud.AddChild(_cross);
        if (System.Array.Exists(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--trailer="))) _ammo.Modulate = _cross.Modulate = Colors.Transparent;   // filming
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.PlayerGun");
        using var __focus = Players.FocusOn(Player.IsLocal ? null : Player);
        var g = Held;
        _view.Visible = g != null;
        _hud.Visible = g != null && Player.IsLocal;
        // another player's gun: only its muzzle light shows in the world (the first-person gun is drawn over everything)
        if (!Player.IsLocal) foreach (var c in _view.GetChildren()) if (c is Node3D n && c != _flash) n.Visible = false;
        if (_flashT > 0 && --_flashT == 0) { _flash.LightEnergy = 0; _flashQuad.Visible = false; }
        if (g == null) { _held = null; _reload = 0; return; }
        bool live = Living(g);
        if (Player.IsLocal) { if (_mesh != null) _mesh.Visible = !live; if (_arms != null) _arms.Visible = !live; if (_live127 != null) _live127.Visible = live; }
        if (g != _held && live) { _held = g; _raise = 1; _reload = 0; Messages.Show("SCP-127: hold the left mouse button to fire, R for semi or automatic, right click to put it away.", 70 * 4); }
        if (g != _held) { _held = g; _raise = 1; _reload = 0; Messages.Show("P90: hold the left mouse button to fire, R to reload, right click to put it away.", 70 * 4); }
        if (_cool > 0) _cool--;
        if (_dryClick > 0) _dryClick--;

        // reload
        bool r = (Player.IsLocal ? Input.IsKeyPressed(Key.R) && Input.MouseMode == Input.MouseModeEnum.Captured : Player.Cmd.Reload) || ForceReload;
        if (r && !_rWas && live) { if (!(Player.IsLocal && ScpcbD.Game.GameRoot.NetPuppet)) ScpcbD.Annex.Scp127.Toggle(Player, g); }
        else if (r && !_rWas && _reload == 0) StartReload(g);
        _rWas = r; ForceReload = false;
        if (_reload > 0)
        {
            _reload--;
            if (_reload == 45)
            {
                int take = (int)Mathf.Min(Guns.P90Mag - g.Data.State, g.Data.State2);
                g.Data.State += take; g.Data.State2 -= take;
                Sfx.Play2D(Player, "SFX\\Interact\\PickItem1.ogg", 0.6f);
            }
        }

        // fire
        bool trigger = ForceTrigger || (Player.IsLocal ? Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured : Player.Cmd.UseHeld);
        bool busy = Interaction.ClosestDoor != null || Interaction.ClosestLever != null || Interaction.EventHand != null || Interaction.ScreenHand != null
                    || Inventory.ClosestItem != null || Inventory.ClosestBody != null;
        if (live)
        {
            bool spent = ScpcbD.Annex.Scp127.Spent(g), semi = ScpcbD.Annex.Scp127.Semi(g);
            if (trigger && !busy && _raise < 0.35f && _cool <= 0 && !(semi && _wasTrigger))
            {
                if (!spent && g.Data.State >= 1) { Fire(g); _cool = ShotsFired % 2 == 0 ? 6 : 5; if (g.Data.State < 1 && !(Player.IsLocal && ScpcbD.Game.GameRoot.NetPuppet)) ScpcbD.Annex.Scp127.Dry(Player, g); }
                else if (_dryClick <= 0) { Sfx.Play2D(Player, ScpcbD.Annex.AnnexMesh.AssetPath("whine127.wav"), 0.4f); _dryClick = 90; }
            }
            _wasTrigger = trigger;
            Animate();
            _ammo.Text = spent ? $"resting…   {Mathf.FloorToInt(g.Data.State)} / {ScpcbD.Annex.Scp127.Rested}" : $"{Mathf.FloorToInt(g.Data.State)} teeth{(semi ? "   semi" : "")}";
            return;
        }
        if (trigger && !busy && _reload == 0 && _raise < 0.35f && _cool <= 0)
        {
            if (g.Data.State > 0) { Fire(g); _cool = FireTicks; }
            else if (_dryClick <= 0)
            {
                Sfx.Play2D(Player, "SFX\\Interact\\Button2.ogg", 0.5f);
                _dryClick = 20;
                if (Spare(g) > 0) StartReload(g);
            }
        }
        Animate();
        _ammo.Text = _reload > 0 ? $"reloading…   {Spare(g)}" : $"{g.Data.State:0} / {Spare(g)}";
    }

    /// <summary>
    /// D-9341's forearms and hands holding the P90 (in the gun's own space: barrel along -Z, centred):
    /// the right hand round the rear grip, the left supporting the front, orange jumpsuit sleeves running
    /// back and down out of view. Simple matte shapes, drawn like the gun so walls never cut them.
    /// </summary>
    void BuildArms()
    {
        var arms = _arms = new Node3D { Name = "Arms" };
        _view.AddChild(arms);
        // measured on the model (--gunside --gunmarks): it sits 15 degrees nose-down; the pistol grip, behind the
        // front loop and in front of the thumbhole, centred about (0, -0.07, 0.035), raked with it
        var G = new Vector3(0, -0.07f, 0.035f);
        var up = new Vector3(0, 0.966f, -0.259f);
        var fwd = new Vector3(0, -0.259f, -0.966f);
        ViewHands.Build(arms, new ViewHands.Grip
        {
            Palm = G + Vector3.Right * 0.02f, Dir = fwd, Across = up, Normal = Vector3.Left,
            Curl = new[] { new[] { 35f, 40f, 20f }, new[] { 85f, 80f, 30f }, new[] { 85f, 80f, 30f }, new[] { 85f, 75f, 30f } },
            ThumbDir = Vector3.Left * 0.8f + fwd * 0.5f + up * 0.15f, ThumbCurl = 15, Elbow = new Vector3(0.13f, -0.30f, 0.36f),
        });
        // the left hand under the front, palm up, fingers curling up its right side, thumb up the left into the loop
        ViewHands.Build(arms, new ViewHands.Grip
        {
            Palm = new Vector3(0.008f, -0.07f, -0.07f), Dir = Vector3.Right, Across = fwd, Normal = up,
            Curl = new[] { new[] { 70f, 60f, 30f }, new[] { 72f, 62f, 30f }, new[] { 72f, 62f, 30f }, new[] { 74f, 60f, 30f } },
            ThumbDir = Vector3.Right * 0.55f + fwd * 0.25f + up * 0.6f, ThumbCurl = 35, Elbow = new Vector3(-0.22f, -0.32f, 0.2f), Left = true,   // thumb hugs the left side
        });
    }

    /// <summary>SCP-127 in the hands: the same stance as the P90, the left hand round its foregrip.</summary>
    void Build127()
    {
        if (ScpcbD.Annex.AnnexModels.Make("gunheld127") is not { } m) return;
        // (user 2026-12-23: "give scp-127 a better viewmodel") nearer, a little on its side: the mouth in its left flank shows
        _live127 = new Node3D { Name = "Living127", Visible = false, Position = new Vector3(0.012f, -0.012f, -0.075f), Rotation = new Vector3(0, -0.02f, -0.3f), Scale = Vector3.One * 1.2f }; _flesh127 = m.FindChild("Flesh", true, false) as Node3D; _view.AddChild(_live127); _live127.AddChild(m); ScpcbD.Annex.AnnexHeldView.ToViewModel(m);
        if (System.Array.IndexOf(CmdArgs.All, "--noarms") >= 0) return;
        var arms = new Node3D { Name = "Arms127" }; _live127.AddChild(arms); var up = new Vector3(0, 0.966f, 0.259f); var fwd = new Vector3(0, 0.1f, -0.995f);
        ViewHands.Build(arms, new ViewHands.Grip
        {
            Palm = new Vector3(0.018f, -0.068f, 0.046f), Dir = fwd, Across = up, Normal = Vector3.Left, Curl = new[] { new[] { 30f, 45f, 25f }, new[] { 85f, 82f, 34f }, new[] { 86f, 82f, 34f }, new[] { 86f, 78f, 34f } },
            ThumbDir = Vector3.Left * 0.8f + fwd * 0.5f + up * 0.15f, ThumbCurl = 15, Elbow = new Vector3(0.13f, -0.30f, 0.36f),
        });
        ViewHands.Build(arms, new ViewHands.Grip
        {
            Palm = new Vector3(-0.018f, -0.058f, -0.122f), Dir = Vector3.Forward, Across = Vector3.Up, Normal = Vector3.Right, Curl = new[] { new[] { 80f, 80f, 34f }, new[] { 84f, 82f, 34f }, new[] { 86f, 82f, 34f }, new[] { 86f, 78f, 34f } },
            ThumbDir = Vector3.Right * 0.7f + Vector3.Forward * 0.4f + Vector3.Up * 0.3f, ThumbCurl = 20, Elbow = new Vector3(-0.2f, -0.32f, 0.2f), Left = true,
        });
    }

    /// <summary>Spare rounds: the gun's own and every magazine in the inventory.</summary>
    int Spare(ItemNode g) => (int)g.Data.State2 + Inventory.SlotsAndPouches().Where(s => Guns.IsMag(s.Data.TempName)).Sum(s => (int)s.Data.State);

    /// <summary>The muzzle flash: a hot round core and five ragged spikes fading out, transparent at the edges.</summary>
    static ImageTexture FlashTexture()
    {
        const int N = 96;
        var img = Image.CreateEmpty(N, N, false, Image.Format.Rgba8);
        var rng = new System.Random(90);
        var spikeLen = new float[5]; var spikeAt = new float[5];
        for (int i = 0; i < 5; i++) { spikeAt[i] = i * Mathf.Tau / 5 + (float)rng.NextDouble() * 0.4f; spikeLen[i] = 0.75f + (float)rng.NextDouble() * 0.25f; }
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1;
                float r = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx);
                float core = Mathf.Clamp(1 - r / 0.32f, 0, 1);
                float spikes = 0;
                for (int i = 0; i < 5; i++)
                {
                    float da = Mathf.Abs(Mathf.Wrap(ang - spikeAt[i], -Mathf.Pi, Mathf.Pi));
                    float width = 0.22f * (1 - r / spikeLen[i]);
                    if (width > 0) spikes = Mathf.Max(spikes, Mathf.Clamp(1 - da / width, 0, 1) * (1 - r / spikeLen[i]));
                }
                float glow = Mathf.Clamp(1 - r, 0, 1) * 0.25f;
                float a = Mathf.Clamp(core * core * 1.2f + spikes * 0.85f + glow * glow, 0, 1);
                var c = new Color(1, 0.85f + 0.15f * core, 0.55f + 0.45f * core * core, a);
                img.SetPixel(x, y, c);
            }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    void StartReload(ItemNode g)
    {
        if (g.Data.State >= Guns.P90Mag) return;
        // out of loose spare rounds: a magazine from the inventory (user 2026-12-11: guards carry one)
        if (g.Data.State2 <= 0) Guns.TakeMag(g, Inventory.SlotsAndPouches().ToArray(), m => Inventory.RemoveItem(m));   // a bandolier's pouches too
        if (g.Data.State2 <= 0) return;
        _reload = ReloadTicks;
        Sfx.Play2D(Player, "SFX\\Interact\\PickItem2.ogg", 0.7f);
    }

    void Animate()
    {
        _kick = Mathf.Max(0, _kick - 0.18f);
        _raise = Mathf.Max(0, _raise - 0.06f);
        float moving = Mathf.Clamp(Player.CurrSpeed * 30, 0, 1);
        _bob += 0.12f + moving * 0.12f;
        var bob = new Vector3(Mathf.Sin(_bob) * 0.006f * moving, -Mathf.Abs(Mathf.Cos(_bob)) * 0.008f * moving + Mathf.Sin(_bob * 0.25f) * 0.002f, 0);
        // reload: the gun dips and tilts, then comes back up
        float dip = 0;
        if (_reload > 0) { float t = 1 - _reload / (float)ReloadTicks; dip = Mathf.Sin(Mathf.Clamp(t, 0, 1) * Mathf.Pi); }
        var pos = HipPos + bob + new Vector3(0, -0.12f * dip - 0.25f * _raise, 0.05f * _kick);
        // AimPitch tips the muzzle up so its line meets the crosshair, not under it (user 2026-12-14: "aim the p90 a bit higher")
        var rot = new Basis(Vector3.Right, AimPitch - 0.6f * dip - 0.6f * _raise + 0.06f * _kick) * new Basis(Vector3.Forward, 0.35f * dip) * new Basis(Vector3.Up, 0.07f);
        _view.Transform = new Transform3D(rot, pos);
        // SCP-127 breathes, and winces at every shot
        if (_flesh127 != null && _live127!.Visible) { float b = 1 + 0.022f * Mathf.Sin(Time.GetTicksMsec() / 520f) + 0.07f * _kick; _flesh127.Scale = new Vector3(b, 1 + (b - 1) * 0.25f, 1); }
        if (Side) _view.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(0, 0, -0.75f)); // --gunside: profile view (model check)
    }

    void Fire(ItemNode g)
    {
        g.Data.State--;
        ShotsFired++;
        _kick = 1;
        _flashT = 2; _flash.LightEnergy = 2.5f; _flashQuad.Visible = true;
        _flashQuad.Rotation = new Vector3(0, 0, (float)System.Random.Shared.NextDouble() * 6.28f);
        bool live = Living(g);
        Sfx.Play2D(Player, live ? ScpcbD.Annex.AnnexMesh.AssetPath("shot127.wav") : System.Random.Shared.Next(2) == 0 ? "SFX\\General\\Gunshot.ogg" : "SFX\\General\\Gunshot2.ogg", 0.8f);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 0.6f);
        // network co-op, a joined player's own gun: the flash, kick and sound here; the shot itself (hits, the round
        // spent) is the host's, from the trigger they sent
        if (Player.IsLocal && ScpcbD.Game.GameRoot.NetPuppet) { g.Data.State++; return; }
        NpcHuman.Noise(Player.GlobalPosition, 30);
        NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec();
        // gunfire in the facility: security treats the shooter as hostile
        NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 20);

        var cam = Player.Camera;
        var from = cam.GlobalPosition;
        float spread = (live ? 0.025f : 0.008f) + Mathf.Clamp(Player.CurrSpeed * 30, 0, 1) * 0.025f; spread *= Player.Steady;
        var dir = (-cam.GlobalBasis.Z + cam.GlobalBasis.X * Rnd(-spread, spread) + cam.GlobalBasis.Y * Rnd(-spread, spread)).Normalized();
        var to = from + dir * Range;
        var space = cam.GetWorld3D().DirectSpaceState;
        var wall = space.IntersectRay(Ray.Q(from, to, 1 | DoorNode.DoorLayer));
        // a hole of SCP-133's right where it struck: on through it
        for (int k = 0; k < 4 && wall.Count > 0 && ScpcbD.Annex.Scp133.Through((Vector3)wall["position"]) is { } far; k++) wall = space.IntersectRay(Ray.Q(far, far + dir * Range, 1 | DoorNode.DoorLayer));
        float wallT = wall.Count > 0 ? from.DistanceTo((Vector3)wall["position"]) : Range;

        // people: a body-sized capsule (their collision sphere only covers the legs)
        float best = wallT; Node3D? who = null;
        void Test(Node3D body, bool down, float radius)
        {
            float feet = body.GlobalPosition.Y - radius;
            float t = down ? RaySphere(from, dir, body.GlobalPosition with { Y = feet + 0.2f }, 0.45f)
                           : RayCapsule(from, dir, body.GlobalPosition with { Y = feet + 0.3f }, body.GlobalPosition with { Y = feet + 1.6f }, 0.27f);
            if (t > 0 && t < best) { best = t; who = body; }
        }
        foreach (var h in NpcHuman.All) if (IsInstanceValid(h) && h.Visible && !h.IsDead) Test(h, h.KnockedOut > 0, h.Type == NpcHuman.Kind.Guard ? 0.2f * Units.BlitzToMeters : 0.32f * Units.BlitzToMeters);
        // SCP-114's anger, in co-op: this player's bullets find their friends (user-approved card 2026-12-22)
        if (Players.Multi && ScpcbD.Annex.Scp114.Enraged(Player)) foreach (var p in Players.All) if (p != Player && IsInstanceValid(p) && p.KillTimer >= 0) Test(p, false, 0.32f * Units.BlitzToMeters);
        foreach (var m in NpcMtf.All) if (IsInstanceValid(m) && m.Visible && !m.IsDead) Test(m, false, 0.2f * Units.BlitzToMeters);
        // anything else solid on the NPC layer (SCPs, SCP-049-2)
        var npcHit = space.IntersectRay(Ray.Q(from, from + dir * best, 8));
        if (npcHit.Count > 0 && npcHit["collider"].AsGodotObject() is Node3D other && other is not NpcHuman && other is not NpcMtf)
        { best = from.DistanceTo((Vector3)npcHit["position"]); who = other; }

        ScpcbD.Annex.Scp183.Bullet(from, from + dir * best);
        float dmg = live ? 20 : Guns.RoundDamage();
        switch (who)
        {
            // SCPs can't be hurt unless the user allowed it (ScpAttack)
            case NpcHuman h when ScpAttack.Immune(h): Sfx.Play3D(h, "SFX\\General\\BulletHit.ogg", 10); LastHit = h.Name; ScpAttack.Attempt(ScpAttack.NumberOf(h) ?? ""); break;
            case NpcHuman h: h.TakeBullet(dmg, byPlayer: true); LastHit = h.Name; break;
            case NpcMtf m: m.TakeBullet(dmg); LastHit = m.Name; break;
            case PlayerController mate:
                LastHit = "player " + mate.Slot;
                using (Players.FocusOn(mate))
                {
                    mate.Injuries += dmg / 60f * mate.Through(0.5f); mate.HurtBy(DeathKind.Default, from); mate.CameraShake = Mathf.Max(mate.CameraShake, 2);
                    if (mate.Injuries > 4) mate.KillAs(DeathKind.Default, from, "Subject was shot by another member of the group. Every survivor within fifteen metres of SCP-114 described the argument as perfectly reasonable.");
                }
                break;
            case NpcZombie z when ScpAttack.Allows("049-2"): z.TakeBullet(dmg); LastHit = z.Name; break;
            case Npc966 s966 when !s966.SeenByPlayer: break;   // unseen (no night vision): the round goes through nothing
            case IShootable sh when ScpAttack.Allows(sh.ScpNumber): sh.Shot(dmg); LastHit = ((Node3D)who).Name; break;
            case IShootable sh: ScpAttack.Attempt(sh.ScpNumber); break;
            case Node3D scp:
                // SCPs shrug it off
                Sfx.Play3D(scp, "SFX\\General\\BulletHit.ogg", 10); LastHit = scp.Name; break;
            default:
                LastHit = wall.Count > 0 ? "wall" : "-";
                if (wall.Count > 0) BulletHole((Vector3)wall["position"], (Vector3)wall["normal"], wall["collider"].AsGodotObject() as Node);
                break;
        }
        if (Log) GD.Print($"gun: fired ({g.Data.State}/{g.Data.State2}) hit {LastHit} at {best:0.0} m");
    }

    void BulletHole(Vector3 at, Vector3 normal, Node? collider)
    {
        if (System.Random.Shared.Next(3) == 0) Sfx.Play3D(Player, "SFX\\General\\BulletMiss.ogg", 8, 0.5f);
        var parent = Player.GetParent();
        var d = Decals.Spawn(parent, 13 + System.Random.Shared.Next(2), new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters, 0, 0, 0, Rnd(0.03f, 0.045f) * (BigHoles ? 8 : 1), 1, multiply: true);
        if (d == null) return;
        // flat against the surface it hit (Decals.Spawn faces it with pitch/yaw; here straight from the normal)
        var z = normal.Normalized();
        var x = Mathf.Abs(z.Dot(Vector3.Up)) > 0.9f ? Vector3.Right : Vector3.Up.Cross(z).Normalized();
        var y = z.Cross(x);
        d.Rot = new Basis(x, y, z).Rotated(z, Rnd(0, 6.28f));
        d.ApplyScale();
        d.GlobalPosition = at + z * 0.004f;
        d.Lifetime = 70 * 120;
        if (Log) GD.Print($"gun: hole at {d.GlobalPosition} n {normal} scale {d.Basis.Scale} parent {d.GetParent()?.Name} tex {(d.MaterialOverride as StandardMaterial3D)?.AlbedoTexture?.ResourceName}");
    }

    static float Rnd(float a, float b) => a + (float)System.Random.Shared.NextDouble() * (b - a);

    /// <summary>Distance along a (unit) ray to a sphere, or -1.</summary>
    static float RaySphere(Vector3 o, Vector3 d, Vector3 c, float r)
    {
        var oc = o - c;
        float b = oc.Dot(d), cc = oc.Dot(oc) - r * r, disc = b * b - cc;
        if (disc < 0) return -1;
        float t = -b - Mathf.Sqrt(disc);
        return t > 0 ? t : -1;
    }

    /// <summary>Distance along a (unit) ray to a capsule (segment a-b, radius r), or -1: closest approach of
    /// the ray to the segment, then the sphere at that point of the segment.</summary>
    static float RayCapsule(Vector3 o, Vector3 d, Vector3 a, Vector3 b, float r)
    {
        var ab = b - a; var w = o - a;
        float bb = d.Dot(ab), cc = ab.Dot(ab), dd = d.Dot(w), ee = ab.Dot(w);
        float denom = cc - bb * bb;               // d is unit length
        float u = denom > 1e-6f ? (ee - bb * dd) / denom : 0;
        u = Mathf.Clamp(u, 0, 1);
        return RaySphere(o, d, a + ab * u, r);
    }
}
