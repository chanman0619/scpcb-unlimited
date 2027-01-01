using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// In-game HUD: CB's message line (Msg/MsgTimer at screen centre + 200 px, Courier New, fading
/// over its last 510 ticks) and the hand icon that points toward the targeted button.
/// </summary>
public partial class GameHud : CanvasLayer
{
    public Interaction Interaction = null!;
    public Inventory Inventory = null!;
    public PlayerController Player = null!;
    public Camera3D Camera = null!;

    /// <summary>Being filmed (GameRoot.Trailer): what happens to the eyes still shows, the bars and words don't.</summary>
    public static bool Film;
    Label _msg = null!, _msgShadow = null!;
    ColorRect _dark = null!, _deathTint = null!;
    TextureRect _gasOverlay = null!, _nvOverlay = null!, _infectOverlay = null!;
    /// <summary>EntityTexture(NVOverlay, ...): null = NightVisionOverlay.jpg, else e.g. one of SCP-895's pictures.</summary>
    public static string? NvTexture;
    string? _nvTexShown;
    /// <summary>EntityAlpha InfectOverlay (0 hides it).</summary>
    public static float InfectAlpha;
    /// <summary>Top of the status HUD in screen pixels (StatusBars: the debuff row or the blink meter).</summary>
    public static float StatusTop = 600;

    TextureRect MulOverlay(string cbPath)
    {
        var r = new TextureRect
        {
            Texture = TextureCache.Load(GamePaths.Resolve(cbPath), false),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Mul },
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
            // stretched over the whole screen: filtered, not the project's nearest (user 2026-12-16: "not so pixely")
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
        r.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(r);
        return r;
    }
    Label _death = null!;
    /// <summary>"Search" under the crosshair while a body can be searched (user request 2026-12-09).</summary>
    Label _prompt = null!, _promptShadow = null!;
    TextureRect _hand = null!, _hand2 = null!;

    public override void _Ready()
    {
        Font? font = null;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); font = ff; }

        // Blink darkness first so everything else draws over it (CB's Dark sprite sits in front of the camera).
        _deathTint = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _deathTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_deathTint);
        _dark = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _dark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_dark);
        // Gas mask / hazmat and night vision overlays: full-screen multiply sprites (EntityBlend 2).
        _gasOverlay = MulOverlay("GFX\\GasmaskOverlay.jpg");
        _nvOverlay = MulOverlay("GFX\\NightVisionOverlay.jpg");
        // InfectOverlay: additive full-screen sprite (EntityBlend 3) whose alpha UpdateInfect sets.
        _infectOverlay = MulOverlay("GFX\\InfectOverlay.jpg");
        _infectOverlay.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        AddChild(new StatusBars { Name = "Bars", Hud = this });

        _msgShadow = MakeLabel(font, Colors.Black);
        _msg = MakeLabel(font, Colors.White);
        _promptShadow = MakeLabel(font, Colors.Black);
        _prompt = MakeLabel(font, Colors.White);
        _prompt.Visible = _promptShadow.Visible = false;

        _death = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        if (font != null) _death.AddThemeFontOverride("font", font);
        _death.AddThemeFontSizeOverride("font_size", 18);
        AddChild(_death);

        _hand = new TextureRect { Texture = LoadMasked("GFX\\handsymbol.png"), Visible = false, Size = new Vector2(64, 64) };
        AddChild(_hand);
        _hand2 = new TextureRect { Texture = LoadMasked("GFX\\handsymbol2.png"), Visible = false, Size = new Vector2(64, 64) };
        AddChild(_hand2);
    }

    /// <summary>LoadImage: Blitz2D images use pure black (0,0,0) as the default mask colour.</summary>
    static Texture2D? LoadMasked(string cbPath) => TextureCache.LoadMasked(GamePaths.Resolve(cbPath));

    Label MakeLabel(Font? font, Color c)
    {
        var l = new Label { HorizontalAlignment = HorizontalAlignment.Center, Modulate = c };
        if (font != null) l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", Mathf.Max(14, (int)(19 * GetViewport().GetVisibleRect().Size.Y / 1024f) + 4));
        AddChild(l);
        return l;
    }

    public override void _PhysicsProcess(double delta) {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.GameHud"); if (!GetTree().Paused) Messages.Tick(); } // FPSfactor 0 while paused

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: hud)");
        var screen = GetViewport().GetVisibleRect().Size;
        _dark.Color = new Color(0, 0, 0, Player.DarkA);
        _deathTint.Color = Player.KillTimer < 0 && !Player.Spectating ? Player.DeathTint : new Color(0, 0, 0, 0);
        _gasOverlay.Visible = !Player.Spectating && (Player.WearingGasMask > 0 || Player.WearingHazmat > 0 || Player.Wearing1499 > 0 || Player.Isolation || Player.Gear.HasFlag(GearBits.Isolation));
        _nvOverlay.Visible = !Player.Spectating && Player.WearingNightVision > 0;
        if (NvTexture != _nvTexShown)
        {
            _nvTexShown = NvTexture;
            _nvOverlay.Texture = TextureCache.Load(GamePaths.Resolve(NvTexture ?? @"GFX\NightVisionOverlay.jpg"));
        }
        _infectOverlay.Visible = InfectAlpha > 0;
        _infectOverlay.Modulate = new Color(1, 1, 1, Mathf.Min(InfectAlpha, 1));
        _nvOverlay.Modulate = Player.WearingNightVision switch { 2 => Color.Color8(0, 100, 255), 3 => Color.Color8(255, 0, 0), _ => Color.Color8(0, 255, 0) };
        // Death menu (CB: MenuOpen once KillTimer < -360): YOU DIED + DeathMSG.
        _death.Visible = false;   // now the pause menu's death page (PauseMenu.ShowDeath)
        if (_death.Visible)
        {
            _death.Size = new Vector2(Mathf.Min(600, screen.X - 40), screen.Y);
            _death.Position = new Vector2((screen.X - _death.Size.X) / 2, 0);
            _death.Text = "YOU DIED\n\n" + Player.DeathMsg + "\n\n[R] restart this seed";
        }

        float a = Mathf.Min(Messages.Timer / 2f, 255f) / 255f;
        _msg.Visible = _msgShadow.Visible = Messages.Timer > 0 && !Film;
        if (_msg.Visible)
        {
            _msg.Text = _msgShadow.Text = Messages.Text;
            // wrapped to 70% of the screen: a long line (SCP-028's knowledge) ran off both sides (user 2026-12-11)
            float mw = Mathf.Min(screen.X * 0.7f, 1200f);
            _msg.AutowrapMode = _msgShadow.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _msg.Size = _msgShadow.Size = new Vector2(mw, 0);
            _msg.Position = new Vector2((screen.X - mw) / 2, screen.Y / 2 + 200 - _msg.Size.Y / 2);
            _msgShadow.Position = _msg.Position + Vector2.One;
            _msg.Modulate = new Color(1, 1, 1, a);
            _msgShadow.Modulate = new Color(0, 0, 0, a);
        }

        // Hand icon: offset toward the button by the sine of the yaw/pitch difference (clamped to 90).
        bool gui = !Inventory.InvOpen && !ScpcbD.Core.Menus.Paused(GetTree()) && !ScpcbD.Annex.Annex.PhotoMode; // no hand icons in the inventory, keypad or a label photo
        PlaceHand(_hand, gui ? (Interaction.ClosestButton ?? Interaction.Grabbed?.Handle ?? Interaction.ClosestLever?.Handle ?? Interaction.EventHand ?? Interaction.ScreenHand) : null, screen);
        PlaceHand(_hand2, gui ? (Inventory.ClosestItem ?? Inventory.ClosestBody?.Body) : null, screen);
        bool search = gui && Inventory.ClosestItem == null && Inventory.ClosestBody != null;
        _prompt.Visible = _promptShadow.Visible = search;
        if (search)
        {
            _prompt.Text = _promptShadow.Text = "Search";
            _prompt.Size = _promptShadow.Size = new Vector2(screen.X, 0);
            _prompt.Position = new Vector2(0, screen.Y / 2 + 28);
            _promptShadow.Position = _prompt.Position + Vector2.One;
        }
    }

    /// <summary>CB's HUD bars (DrawGUI, HUDenabled): blink meter at (80, H-95) and stamina at
    /// (80, H-55), 204x20 white outlines filled with 10px meter tiles, icons in 30x30 boxes.</summary>
    internal partial class StatusBars : Control
    {
        public GameHud Hud = null!;
        Texture2D? _blinkMeter, _staminaMeter, _blinkIcon, _sprintIcon, _crouchIcon;

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            Texture2D? L(string p) => TextureCache.LoadMasked(GamePaths.Resolve(p));
            _blinkMeter = L("GFX\\blinkmeter.jpg"); _staminaMeter = L("GFX\\staminameter.jpg");
            _blinkIcon = L("GFX\\blinkicon.png"); _sprintIcon = L("GFX\\sprinticon.png"); _crouchIcon = L("GFX\\sneakicon.png");
        }

        public override void _Process(double delta) => QueueRedraw();
        float _s = 1;

        public override void _Draw()
        {
            var p = Hud.Player;
            if (p.Spectating || Film) return;   // co-op, dead and watching someone: their bars aren't ours
            // options: HUD size - drawn at CB's size in a screen shrunk (or grown) by the scale, then scaled back up, so
            // everything keeps its distance from the screen's edges in proportion
            _s = Mathf.Clamp(ScpcbD.Core.GameSettings.HudScale, 0.5f, 2f);
            DrawSetTransform(Vector2.Zero, 0, new Vector2(_s, _s));
            var screen = GetViewportRect().Size / _s;
            const int width = 204, height = 20;
            float x = 80, y = screen.Y - 95;
            Bar(x, y, width, height, (int)((width - 2) * (p.BlinkTimer / p.BlinkFreq) / 10), _blinkMeter);
            IconBox(x, y, _blinkIcon, p.EyeIrritation > 0);
            y = screen.Y - 55;
            Bar(x, y, width, height, (int)((width - 2) * Mathf.Clamp(p.Stamina / p.MaxStamina, 0, 1) / 10), _staminaMeter);
            IconBox(x, y, p.Crouch ? _crouchIcon : _sprintIcon, false);
            DrawDebuffs(screen);
            DrawHeldReadout(screen);
        }

        /// <summary>The fire extinguisher's contents while it's in hand (user 2026-12-14: "a percentage readout on the
        /// hud"): bottom right, CB's white-on-black box with a bar under the figure.</summary>
        void DrawHeldReadout(Vector2 screen)
        {
            var sel = Hud.Inventory?.SelectedItem;
            if (sel == null || sel.Data.TempName != "extinguisher" || Hud.Inventory!.InvOpen || Hud.Player.KillTimer < 0) return;
            float left = Mathf.Clamp(1 - sel.Data.State / (float)ScpcbD.Annex.AnnexExtinguisher.Bursts, 0, 1);
            int pct = Mathf.RoundToInt(left * 100);
            _small ??= ThemeDB.FallbackFont;
            const float w = 204, h = 20;
            float x = screen.X - 80 - w, y = screen.Y - 55;
            var font = _small!;
            DrawString(font, new Vector2(x + 1, y - 7), "FIRE EXTINGUISHER", HorizontalAlignment.Left, -1, 15, Colors.Black);
            DrawString(font, new Vector2(x, y - 8), "FIRE EXTINGUISHER", HorizontalAlignment.Left, -1, 15, Colors.White);
            DrawRect(new Rect2(x, y, w, h), Colors.White, false, 1);
            var fill = pct > 25 ? new Color(0.85f, 0.85f, 0.85f) : new Color(0.85f, 0.25f, 0.2f);
            if (left > 0) DrawRect(new Rect2(x + 3, y + 3, (w - 6) * left, h - 6), fill);
            DrawString(font, new Vector2(x + w + 9, y + 16), $"{pct}%", HorizontalAlignment.Left, -1, 18, Colors.Black);
            DrawString(font, new Vector2(x + w + 8, y + 15), $"{pct}%", HorizontalAlignment.Left, -1, 18, Colors.White);
        }

        // ---- debuffs (user 2026-12-12: "above the eye bar ... cb icons that show the player what debuffs
        // they may be afflicted with"): a row of CB-style 30x30 icon boxes above the blink meter, each
        // named in small type above it; a red box for the serious ones.

        /// <summary>Top of the status HUD (the debuff row, or the blink meter when there are none) in
        /// screen pixels: other HUD stacks (SCP-010's subject meters) sit above it.</summary>
        public static float Top { get => StatusTop; set => StatusTop = value; }

        readonly System.Collections.Generic.Dictionary<string, Texture2D?> _debuffTex = new();
        Font? _small;
        readonly System.Collections.Generic.List<(string icon, string label, bool severe, float build)> _list = new();
        /// <summary>A debuff without a build-up (no blue wrap round its outline).</summary>
        const float NoBuild = -1;

        Texture2D? Debuff(string name)
        {
            if (_debuffTex.TryGetValue(name, out var t)) return t;
            var path = ScpcbD.Core.GamePaths.Res($"res://assets/hud/debuff_{name}.png");
            return _debuffTex[name] = System.IO.File.Exists(path) && Image.LoadFromFile(path) is { } img ? ImageTexture.CreateFromImage(img) : null;
        }

        static readonly string[] Diseases = { "Common cold", "Chickenpox", "Cancer of the lungs", "Appendicitis", "Asthma", "Heart condition" };

        // build-up (user 2026-12-14): the icon's white outline is wrapped in blue, clockwise from the top, as the
        // affliction builds toward its worst (bleeding: blood lost; biohazard: the infection; paranoia: SCP-053's
        // dread; radiation: SCP-059 exposure, then the fungus once it has you)
        void Afflictions(PlayerController p) { if (p.KillTimer >= 0) BioLayers(p); Collect(p, _list); }

        /// <summary>Everything wrong with the player just now, as the row shows it (DebuffVoice hears it from here too).</summary>
        public static void Collect(PlayerController p, System.Collections.Generic.List<(string icon, string label, bool severe, float build)> _list)
        {
            _list.Clear();
            if (p.KillTimer < 0) return;
            if (p.Injuries > 1f) _list.Add(("bleeding", "Bleeding", p.Injuries > 2.5f, Mathf.Clamp(p.Bloodloss / 100f, 0, 1)));
            else if (p.Injuries > 0.05f) _list.Add(("injured", "Injured", false, NoBuild));
            if (p.Bloodloss > 25) _list.Add(("weak", "Blood loss", p.Bloodloss > 60, NoBuild));
            if (p.Infect > 0) _list.Add(("sickly", "Sickly", p.Infect > 60, NoBuild));
            // contagious: SCP-008 (p.Infect) or an annex infection that spreads (016, 020, 047)
            bool net = ScpcbD.Game.GameRoot.NetPuppet;   // a joined player: the annex's part comes from the host
            float contagion = net ? System.Linq.Enumerable.Aggregate(ScpcbD.Annex.AnnexEffects.NetBio, 0f, (m, b) => System.MathF.Max(m, b.severity)) : ScpcbD.Annex.AnnexEffects.Contagion();
            float bio = System.MathF.Max(p.Infect > 0 ? (p.Infect > 60 ? 1 : 0.3f) : 0, contagion);
            if (bio > 0) _list.Add(("biohazard", "Biohazard", bio > 0.5f, 0));   // its outline: BioLayers, one colour per SCP
            if (!net && ScpcbD.Annex.Scp059.Radiation is { } rad) _list.Add(("radiation", "Radiation", rad.infected, rad.build));
            if (p.EyeIrritation > 0) _list.Add(("irritated", "Irritated eyes", false, NoBuild));
            if (p.Deaf) _list.Add(("deafened", "Deafened", false, NoBuild));
            else if (p.EarsCovered || p.EarMuffs) _list.Add(("deafened", p.EarsCovered ? "Ears covered" : "Ear defenders on", false, NoBuild));
            if (p.StaminaEffect > 1.01f) _list.Add(("fatigued", "Fatigued", false, NoBuild));
            if (Drinks.BlurTimer > 0) _list.Add(("blurred", "Blurred vision", false, NoBuild));
            if (Drinks.VomitTimer > 0) _list.Add(("nauseous", "Nauseous", false, NoBuild));
            if (Drinks.CameraShakeTimer > 0) _list.Add(("shaken", "Shaking", false, NoBuild));
            for (int i = 0; i < p.Scp1025State.Length; i++)
                if (p.Scp1025State[i] > 0) _list.Add(("disease", Diseases[i], i is 2 or 3 or 5, NoBuild));
            if (!net && ScpcbD.Annex.Scp053.Level > 1) _list.Add(("paranoid", "Paranoid", ScpcbD.Annex.Scp053.Level > 70, Mathf.Clamp(ScpcbD.Annex.Scp053.Level / 100f, 0, 1)));   // SCP-053
            if (p.Sanity < -200) _list.Add(("unnerved", "Unnerved", p.Sanity < -800, NoBuild));
            if (p.CurrStepSFX == 1) _list.Add(("corroding", "Corroding", true, NoBuild)); // the pocket dimension
            // the annex modules' own afflictions (072's lost foot, 074's egg lump, 078's guilt, 080's drowsiness, ...)
            if (net) foreach (var x in ScpcbD.Annex.AnnexEffects.NetDebuffs) _list.Add((x.icon, x.label, x.severe, x.build < 0 ? NoBuild : x.build));
            else foreach (var d in ScpcbD.Annex.AnnexEffects.Debuffs)
            {
                (string icon, string label, bool severe, float build)? v = null;
                try { v = d(); } catch { }
                if (v is { } x) _list.Add((x.icon, x.label, x.severe, x.build < 0 ? NoBuild : x.build));
            }
        }

        static readonly Color BuildBlue = Color.Color8(70, 140, 255);

        // the biohazard icon's layers (user 2026-12-14): each contagious SCP the player carries wraps the outline in
        // its own colour, as far as it has got, the lines overlapping. How fast each is building is measured here.
        readonly System.Collections.Generic.List<(string scp, Color colour, float build, float rate)> _bio = new();
        readonly System.Collections.Generic.Dictionary<string, (float last, float rate)> _bioRate = new();

        void BioLayers(PlayerController p)
        {
            _bio.Clear();
            float dt = Mathf.Max((float)GetProcessDeltaTime(), 1e-4f);
            void Add(string scp, Color c, float build)
            {
                if (build <= 0) { _bioRate.Remove(scp); return; }
                float rate = 0;
                if (_bioRate.TryGetValue(scp, out var r)) rate = Mathf.Lerp(r.rate, Mathf.Max(0, (build - r.last) / dt), 0.02f);
                _bioRate[scp] = (build, rate);
                _bio.Add((scp, c, build, rate));
            }
            if (p.Infect > 0) Add("008", ScpcbD.Annex.AnnexEffects.Colour008, Mathf.Clamp(p.Infect / 100f, 0, 1));
            if (ScpcbD.Game.GameRoot.NetPuppet) foreach (var nb in ScpcbD.Annex.AnnexEffects.NetBio) Add(nb.scp, nb.colour, Mathf.Max(nb.build, 0.01f));
            else foreach (var inf in ScpcbD.Annex.AnnexEffects.Contagions)
            {
                float b; try { b = inf.Severity() > 0 ? Mathf.Max(inf.Build(), 0.01f) : 0; } catch { b = 0; }
                Add(inf.Scp, inf.Colour, b);
            }
            // furthest along first (underneath), the shortest on top, so each colour shows from where the one above it ends;
            // when two are level, the faster one goes underneath (it's about to show past the other)
            _bio.Sort((a, b) => Mathf.Abs(a.build - b.build) > 0.01f ? b.build.CompareTo(a.build) : b.rate.CompareTo(a.rate));
        }

        void BuildOutline(Rect2 r, float f) => BuildOutline(r, f, BuildBlue);

        /// <summary>The blue build-up line: 'f' of the way round a box's outline, clockwise from the top centre.</summary>
        void BuildOutline(Rect2 r, float f, Color colour)
        {
            if (f <= 0) return;
            float w = r.Size.X, h = r.Size.Y, total = 2 * (w + h), left = Mathf.Min(f, 1) * total;
            var o = r.Position;
            // the corners, in order, starting at the top centre
            var pts = new[] { o + new Vector2(w / 2, 0), o + new Vector2(w, 0), o + new Vector2(w, h), o + new Vector2(0, h), o, o + new Vector2(w / 2, 0) };
            for (int i = 0; i + 1 < pts.Length && left > 0; i++)
            {
                float seg = pts[i].DistanceTo(pts[i + 1]);
                var end = left >= seg ? pts[i + 1] : pts[i] + (pts[i + 1] - pts[i]) * (left / seg);
                DrawLine(pts[i], end, colour, 2.5f);
                left -= seg;
            }
        }

        static readonly bool DebuffLog = System.Environment.GetEnvironmentVariable("DEBUFFLOG") == "1";

        void DrawDebuffs(Vector2 screen)
        {
            var p = Hud.Player;
            Afflictions(p);
            if (DebuffLog && Engine.GetProcessFrames() % 300 == 0) GD.Print($"[debuffs] {string.Join(", ", _list.ConvertAll(d => d.label))}");
            float blinkTop = screen.Y - 95;
            if (_list.Count == 0) { Top = (blinkTop - 8) * _s; return; }   // Top: in real screen pixels
            _small ??= ThemeDB.FallbackFont;
            float y = blinkTop - 48;
            for (int i = 0; i < _list.Count; i++)
            {
                var (icon, label, severe, build) = _list[i];
                float x = 30 + i * 42;
                if (severe) DrawRect(new Rect2(x - 3, y - 3, 36, 36), Color.Color8(200, 0, 0));
                DrawRect(new Rect2(x, y, 30, 30), Colors.Black);
                DrawRect(new Rect2(x - 1, y - 1, 32, 32), Colors.White, false, 1);
                if (icon == "biohazard") foreach (var layer in _bio) BuildOutline(new Rect2(x - 1, y - 1, 32, 32), layer.build, layer.colour);
                else if (build >= 0) BuildOutline(new Rect2(x - 1, y - 1, 32, 32), build);
                if (Debuff(icon) is { } tex) DrawTexture(tex, new Vector2(x, y));
                // no names over the icons (user 2026-12-12: "dont put any text above the debuff icons")
            }
            Top = (y - 8) * _s;
        }

        void Bar(float x, float y, int w, int h, int tiles, Texture2D? tile)
        {
            DrawRect(new Rect2(x, y, w, h), Colors.White, false, 1);
            if (tile == null) return;
            for (int i = 1; i <= tiles; i++) DrawTexture(tile, new Vector2(x + 3 + 10 * (i - 1), y + 3));
        }

        void IconBox(float x, float y, Texture2D? icon, bool irritated)
        {
            if (irritated) DrawRect(new Rect2(x - 53, y - 3, 36, 36), Color.Color8(200, 0, 0));
            DrawRect(new Rect2(x - 50, y, 30, 30), Colors.Black);
            DrawRect(new Rect2(x - 51, y - 1, 32, 32), Colors.White, false, 1);
            if (icon != null) DrawTexture(icon, new Vector2(x - 50, y));
        }
    }

    void PlaceHand(TextureRect hand, Node3D? target, Vector2 screen)
    {
        if (target != null && !IsInstanceValid(target)) target = null;   // taken away this very tick (SCP-103, SCP-123)
        if (Player.Spectating) target = null;   // co-op, dead: nothing's in reach
        hand.Visible = target != null;
        if (target == null) return;
        var local = Camera.GlobalTransform.AffineInverse() * target.GlobalPosition;
        float yaw = Mathf.Clamp(Mathf.Atan2(local.X, -local.Z), -Mathf.Pi / 2, Mathf.Pi / 2);
        float pitch = Mathf.Clamp(Mathf.Atan2(local.Y, new Vector2(local.X, local.Z).Length()), -Mathf.Pi / 2, Mathf.Pi / 2);
        hand.Position = new Vector2(screen.X / 2 + Mathf.Sin(yaw) * screen.X / 3 - 32, screen.Y / 2 - Mathf.Sin(pitch) * screen.Y / 3 - 32);
    }
}
