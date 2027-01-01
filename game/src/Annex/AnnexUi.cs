using System;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// The annex's screen layer: a dialog box with numbered replies (keys 1-4, Esc closes), a text
/// document reader (click or Esc closes), a full-screen tint that modules request each tick, a
/// fade-to-black, and a centred caption for visions.
/// </summary>
public partial class AnnexUi : CanvasLayer
{
    public PlayerController Player = null!;

    PanelContainer _dialog = null!, _doc = null!;
    Label _dialogText = null!, _docText = null!, _docTitle = null!, _caption = null!;
    ColorRect _tint = null!, _fade = null!, _vignette = null!;
    ShaderMaterial _vigMat = null!;
    Color _vigColor; float _vigWant, _vigA;
    Action<int>? _onPick;
    int _options;
    public bool DialogOpen => _dialog.Visible;
    public bool DocOpen => _doc.Visible;

    Color _tintWant; float _tintA;
    /// <summary>Test (--netscp): what this machine's screen shows of the annex's effects (tint, vignette, fade).</summary>
    public (float tint, float vig, float fade) LocalFx => (_tintA, _vigA, _fadeV);
    Font? _font;
    sealed class MeterRow { public Control Root = null!; public Label Name = null!, Status = null!; public TextureRect Bar = null!, Icon = null!; public ReferenceRect Frame = null!; public float Seen; }
    readonly System.Collections.Generic.List<MeterRow> _meters = new();
    PanelContainer _remote = null!, _prompt = null!;
    Label _remoteText = null!, _promptTitle = null!;
    LineEdit _promptEdit = null!;
    float _remoteSeen;
    System.Action<string>? _promptDone;
    public bool PromptOpen => _prompt.Visible;
    /// <summary>The chessboard (SCP-007's games).</summary>
    public ChessUi Chess { get; private set; } = null!;
    public bool ChessOpen => Chess != null && Chess.Visible;
    /// <summary>SCP-090 held up to twist (CubeUi).</summary>
    public CubeUi Cube { get; private set; } = null!;
    public bool CubeOpen => Cube != null && Cube.Visible;
    /// <summary>Fade to black: 0 clear .. 1 black.</summary>
    public float Fade { get => _fadeV; set { if (ForOther("SetFade", value)) return; _fadeV = value; } }
    float _fadeV;
    /// <summary>Co-op, joined player: the host's fade for them, held while it keeps coming (it lapses on its own).</summary>
    public void SetFade(float v) { _netFade = v; _netFadeUntil = Time.GetTicksMsec() + 400; }
    float _netFade; ulong _netFadeUntil;
    /// <summary>Keep the screen black under the death menu (SCP-022: the player vanished, there's nothing to see).</summary>
    public bool HoldBlack;
    float _captionTimer;

    public override void _Ready()
    {
        Layer = 5;
        Font? font = null;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); font = ff; }

        _tint = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _tint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_tint);
        // a vignette that creeps in from the screen edges (SCP-009's frost)
        // smooth (user 2026-12-16: "make the screen overlays not look so pixely"): soft value noise, not blocky cells,
        // drifting slowly so the edge breathes; the grain is per screen pixel and faint
        _vigMat = new ShaderMaterial { Shader = new Shader { Code = @"shader_type canvas_item;
uniform vec4 tint : source_color = vec4(0.7, 0.0, 0.05, 1.0);
uniform float amount = 0.0;
float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898,78.233))) * 43758.5453); }
float vnoise(vec2 p){
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(h(i), h(i + vec2(1.0, 0.0)), u.x), mix(h(i + vec2(0.0, 1.0)), h(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p){ float a = 0.5, s = 0.0; for (int k = 0; k < 4; k++) { s += a * vnoise(p); p *= 2.03; a *= 0.5; } return s; }
void fragment(){
    vec2 d = UV - 0.5; d.x *= 1.6;
    float r = length(d);
    float t = TIME * 0.05;
    float n = fbm(UV * vec2(6.0, 3.75) + vec2(t, -t * 0.7));
    float edge = smoothstep(0.95 - amount * 0.85, 1.25 - amount * 0.6, r + (n - 0.5) * 0.16 * amount);
    float grain = h(FRAGCOORD.xy + fract(TIME) * 61.0);
    float shade = 0.72 + 0.22 * fbm(UV * vec2(14.0, 8.75) - vec2(t * 0.6, t)) + 0.06 * grain;
    COLOR = vec4(tint.rgb * shade, edge * clamp(amount * 1.5, 0.0, 0.95));
}" } };
        _vignette = new ColorRect { Material = _vigMat, MouseFilter = Control.MouseFilterEnum.Ignore };
        _vignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_vignette);
        // falling asleep (SCP-080; user 2026-12-30: "too blocky"): two heavy lids with soft edges that sag and are dragged up again, and the
        // view between them losing its focus. No noise in it anywhere, and dithered, so that the dark doesn't fall into steps
        _drowseMat = new ShaderMaterial { Shader = new Shader { Code = @"shader_type canvas_item;
uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;
uniform float amount = 0.0;
void fragment(){
    float k = clamp(amount, 0.0, 1.0);
    float sag = pow(0.5 + 0.5 * sin(TIME * 0.95 + 0.8 * sin(TIME * 0.31)), 3.0);
    vec2 p = SCREEN_UV * 2.0 - 1.0;
    float open = mix(1.75, 0.42, k) - 0.55 * k * sag;
    float y = p.y < 0.0 ? -p.y : p.y * 1.18;
    float over = y - open * (1.0 - 0.32 * p.x * p.x);
    float soft = 0.55;
    float lid = clamp((over + soft) / (2.0 * soft), 0.0, 1.0);
    lid = lid * lid * lid * (lid * (lid * 6.0 - 15.0) + 10.0);
    float r = (0.35 + 0.65 * sag) * k * k * 0.0075;
    vec2 aspect = vec2(SCREEN_PIXEL_SIZE.x / SCREEN_PIXEL_SIZE.y, 1.0);
    vec3 c = vec3(0.0);
    for (int i = 0; i < 32; i++) {
        float a = float(i) * 2.39996;
        c += textureLod(screen, SCREEN_UV + vec2(cos(a), sin(a)) * sqrt((float(i) + 0.5) / 32.0) * r * aspect, 0.0).rgb;
    }
    c = c / 32.0 * (1.0 - 0.3 * k) * (1.0 - 0.985 * lid);
    float d = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715)))) - 0.5;
    COLOR = vec4(c + d / 255.0, smoothstep(0.0, 0.08, k));
}" } };
        _drowse = new ColorRect { Material = _drowseMat, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _drowse.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); AddChild(_drowse);
        // vines growing in over the view (SCP-046's sleep): the texture's blue channel holds each pixel's growth order
        _vinesMat = new ShaderMaterial { Shader = new Shader { Code = @"shader_type canvas_item;
uniform sampler2D vines : filter_linear;
uniform float grow = 0.0;
void fragment(){
    vec4 v = texture(vines, UV);
    float shown = smoothstep(v.b - 0.015, v.b + 0.015, grow * 1.02);
    COLOR = vec4(v.r, v.g, v.r * 0.45, v.a * shown);
}" } };
        var vt = ScpcbD.Annex.AnnexMesh.Tex("vines046.png", 1, 0) is { } m && m.AlbedoTexture != null ? m.AlbedoTexture : null;
        _vinesMat.SetShaderParameter(Sn.Of("vines"), vt);
        _vines = new ColorRect { Material = _vinesMat, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _vines.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_vines);
        _fade = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_fade);

        _caption = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _caption.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _caption.OffsetLeft = -420; _caption.OffsetRight = 420; _caption.OffsetTop = -120; _caption.OffsetBottom = 120;
        Style(_caption, font, 22);
        AddChild(_caption);

        _font = font;
        _remote = Panel(new Color(0.02f, 0.06f, 0.03f, 0.85f));
        _remote.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        _remote.OffsetLeft = -560; _remote.OffsetTop = -96; _remote.OffsetRight = -16; _remote.OffsetBottom = -16;
        _remoteText = new Label();
        Style(_remoteText, font, 14, new Color(0.5f, 1f, 0.6f));
        _remote.AddChild(_remoteText);
        _remote.Visible = false;
        AddChild(_remote);

        _prompt = Panel(new Color(0.05f, 0.05f, 0.05f, 0.92f));
        _prompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _prompt.OffsetLeft = -260; _prompt.OffsetRight = 260; _prompt.OffsetTop = -60; _prompt.OffsetBottom = 60;
        var pv = new VBoxContainer();
        _promptTitle = new Label();
        Style(_promptTitle, font, 16);
        _promptEdit = new LineEdit { MaxLength = 24, CustomMinimumSize = new Vector2(480, 34) };
        if (font != null) _promptEdit.AddThemeFontOverride("font", font);
        _promptEdit.AddThemeFontSizeOverride("font_size", 18);
        _promptEdit.TextSubmitted += t => ClosePrompt(true);
        var ph = new Label { Text = "[Enter] confirm   [Esc] cancel" };
        Style(ph, font, 12, new Color(0.6f, 0.6f, 0.6f));
        pv.AddChild(_promptTitle); pv.AddChild(_promptEdit); pv.AddChild(ph);
        _prompt.AddChild(pv);
        _prompt.Visible = false;
        AddChild(_prompt);

        _dialog = Panel(new Color(0.05f, 0.05f, 0.05f, 0.88f));
        _dialog.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _dialog.OffsetLeft = -360; _dialog.OffsetRight = 470; _dialog.OffsetTop = -470; _dialog.OffsetBottom = -250;
        _dialogText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        Style(_dialogText, font, 17);
        _dialog.AddChild(_dialogText);
        AddChild(_dialog);
        Chess = new ChessUi { Name = "Chess", TextFont = font };
        AddChild(Chess);
        Cube = new CubeUi { Name = "Cube090", TextFont = font };
        AddChild(Cube);

        _doc = Panel(new Color(0.93f, 0.91f, 0.84f, 0.98f));
        _doc.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _doc.OffsetLeft = -360; _doc.OffsetRight = 360; _doc.OffsetTop = -330; _doc.OffsetBottom = 330;
        var vb = new VBoxContainer();
        _docTitle = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        Style(_docTitle, font, 20, Colors.Black);
        _docText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        Style(_docText, font, 14, new Color(0.1f, 0.1f, 0.1f));
        var hint = new Label { Text = "[click or Esc to close]", HorizontalAlignment = HorizontalAlignment.Right };
        Style(hint, font, 12, new Color(0.3f, 0.3f, 0.3f));
        vb.AddChild(_docTitle); vb.AddChild(_docText); vb.AddChild(hint);
        _doc.AddChild(vb);
        AddChild(_doc);
        _dialog.Visible = _doc.Visible = false;
    }

    static PanelContainer Panel(Color bg)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = new Color(0.5f, 0.5f, 0.5f), ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 14, ContentMarginBottom = 14 };
        sb.SetBorderWidthAll(2);
        p.AddThemeStyleboxOverride("panel", sb);
        return p;
    }

    static void Style(Label l, Font? f, int size, Color? c = null)
    {
        if (f != null) l.AddThemeFontOverride("font", f);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", c ?? new Color(0.9f, 0.9f, 0.9f));
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    /// <summary>A line from someone, with numbered replies (empty = just "[1] ..." to continue).</summary>
    /// <summary>Co-op: the code calling is about another player (Players.Focus isn't the local one) - their screen
    /// isn't this one; logged with --mpclicklog until the network carries it to them.</summary>
    /// <summary>Network co-op (host): what this screen would have shown a joined player, sent to their machine to show
    /// there (the method's name and arguments; a dialog's or prompt's answer comes back and runs its callback here).</summary>
    public static System.Action<ScpcbD.Player.PlayerController, string, object?[]>? Relay;

    /// <summary>Co-op: an answer that can come back more than once (the SCP-090 cube's twists), until one starting with
    /// 'C' (closed) or 'S' (solved).</summary>
    public sealed record Keep(System.Action<string> Act);

    /// <summary>Co-op host: a screen of the module's own (chess, the cube) for a joined player - sent to their machine
    /// when the code is about them. True when it isn't the local player's (nothing to show here).</summary>
    public static bool ForRemote(string what, params object?[] args) => ForOther(what, args);

    static bool ForOther(string what, params object?[] args)
    {
        if (ScpcbD.Player.Players.Focus is not { IsLocal: false } p) return false;
        Relay?.Invoke(p, what, args);
        if (OtherLog && Engine.GetPhysicsFrames() % 35 == 0) GD.Print($"[annexui] {what} for player {p.Slot} (not shown here)");
        return true;
    }
    static readonly bool OtherLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--mpclicklog") >= 0;

    public void ShowDialog(string speaker, string text, string[] options, Action<int>? onPick)
    { if (ForOther("ShowDialog", speaker, text, options, onPick)) return;
        _onPick = onPick;
        _options = options.Length;
        var s = speaker != "" ? $"{speaker}:\n\"{text}\"\n" : text + "\n";
        for (int i = 0; i < options.Length; i++) s += $"\n  [{i + 1}] {options[i]}";
        if (options.Length == 0) s += "\n  [1] ...";
        _dialogText.Text = s;
        _dialog.Visible = true;
    }

    /// <summary>Waypoints onto the navigator of whoever the code is about (SCP-155's cradle).</summary>
    public void NavGive(string packed) { if (ForOther("NavGive", packed)) return; ScpcbD.Game.NavWaypoints.Give(packed); GD.Print($"[nav] {packed.Split('|').Length} waypoints given, {ScpcbD.Game.NavWaypoints.All.Count} on the map"); }

    /// <summary>SCP-150's arm, in front of whoever the code is about; and one of its own small movements.</summary>
    public void ShellArm(bool on, bool look) { if (ForOther("ShellArm", on, look)) return; ShellArmView.Set(on, look); }
    public void ShellFidget(int which) { if (ForOther("ShellFidget", which)) return; ShellArmView.Fidget(which); }

    /// <summary>Picks an answer, for the tests.</summary>
    public void Answer(int i) { var f = _onPick; CloseDialog(); f?.Invoke(i); }
    public void CloseDialog() { _dialog.Visible = false; _onPick = null; }

    TextureRect? _docPage;
    AnnexPaperOverlay? _docOverlay;


    // the pages of the document being read: click the bottom-right corner for the next, bottom-left for the one before
    // (user 2026-12-18: "multi layered documents that when clicked on the bottom right and left flip thru the pages")
    readonly System.Collections.Generic.List<(Texture2D tex, string body)> _pages = new();
    int _pageIx;
    string _pageTitle = "";
    /// <summary>The Storage Clipboard's binder (ShowBinder): each page's document title and the page each document
    /// starts on; empty when an ordinary document is open.</summary>
    readonly System.Collections.Generic.List<string> _binderTitles = new();
    readonly System.Collections.Generic.List<int> _binderStarts = new();
    /// <summary>Binder pages that are a CB picture paper: page -> its name (DocCodes writes on them).</summary>
    readonly System.Collections.Generic.Dictionary<int, string> _binderPapers = new();
    Label? _binderBar;
    bool Binder => _binderStarts.Count > 0;
    AnnexPageMarks? _marks;

    /// <summary>Shows a document as a CB-style page (AnnexDocs), centred and scaled to the screen like CB's; a long one (or one
    /// with form feeds) as pages to flip through, a comic (AnnexComics.Books) as its drawn pages.</summary>
    public void ShowDocument(string title, string body)
    { if (ForOther("ShowDocument", title, body)) return;
        if (DocFilter != null) body = DocFilter(title, body);
        _pages.Clear(); _pageIx = 0; _pageTitle = title;
        _binderTitles.Clear(); _binderStarts.Clear();
        if (title != "" && AnnexComics.Books.TryGetValue(title, out var book))
        {
            var pgs = book();
            for (int i = 0; i < pgs.Count; i++) _pages.Add((AnnexComics.Render($"{title}#{i}", pgs[i]), ""));
        }
        else if (title != "")
        {
            var pgs = AnnexDocs.Pages(title, body);
            for (int i = 0; i < pgs.Count; i++) _pages.Add((AnnexDocs.Render(title, pgs[i], i == 0 ? title : $"{title}\u0001{i}"), pgs[i]));
        }
        else _pages.Add((AnnexDocs.Render(title, body), body));
        ShowPage();
    }

    void ShowPage()
    {
        var (tex, pbody) = _pages[_pageIx];
        string title = Binder ? _binderTitles[_pageIx] : _pageTitle;
        UpdateBinderBar();
        if (_docPage == null)
        {
            _docPage = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
            _docPage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _docPage.OffsetTop = 24; _docPage.OffsetBottom = -24;
            AddChild(_docPage);
        }
        _docPage.Texture = tex;
        _docPage.Visible = true;
        if (_docOverlay == null) { _docOverlay = new AnnexPaperOverlay { MouseFilter = Control.MouseFilterEnum.Ignore }; _docOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); _docPage.AddChild(_docOverlay); }
        _docOverlay.Title = AnnexComics.Books.ContainsKey(title) ? "" : title; _docOverlay.Body = pbody; _docOverlay.Page = tex.GetSize();
        _docOverlay.Paper = Binder ? (_binderPapers.TryGetValue(_pageIx, out var bp) ? bp : "") : ""; _docOverlay.QueueRedraw();
        if (_marks == null) { _marks = new AnnexPageMarks { MouseFilter = Control.MouseFilterEnum.Ignore }; _marks.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); _docPage.AddChild(_marks); }
        _marks.Page = tex.GetSize(); _marks.Index = _pageIx; _marks.Count = _pages.Count; _marks.QueueRedraw();
        _doc.Visible = true;
        _doc.Modulate = new Color(1, 1, 1, 0); // the old text panel stays only as the open/close state
    }

    /// <summary>The Storage Clipboard opened (user 2026-12-19): every filed item as pages in one reader. The mouse wheel
    /// (or W/S, Up/Down) goes to the next or previous item, the page corners (or A/D, Left/Right) turn pages, a click
    /// elsewhere or Esc closes it.</summary>
    public void ShowBinder(System.Collections.Generic.List<ScpcbD.Sim.Items.ItemInstance> items)
    { if (ForOther("ShowBinder", new object?[] { System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(items, i => i.Id.ToString())) })) return;
        if (items.Count == 0) return;
        _pages.Clear(); _binderTitles.Clear(); _binderStarts.Clear(); _binderPapers.Clear(); _pageIx = 0; _pageTitle = "";
        foreach (var it in items)
        {
            _binderStarts.Add(_pages.Count);
            string name = it.Name;
            if (it.TempName == "adoc")
            {
                string body = AnnexItems.DocText.TryGetValue(name, out var t) ? t : "(blank)";
                if (DocFilter != null) body = DocFilter(name, body);
                if (AnnexComics.Books.TryGetValue(name, out var book))
                {
                    var pgs = book();
                    for (int i = 0; i < pgs.Count; i++) { _pages.Add((AnnexComics.Render($"{name}#{i}", pgs[i]), "")); _binderTitles.Add(""); }
                }
                else
                {
                    var pgs = AnnexDocs.Pages(name, body);
                    for (int i = 0; i < pgs.Count; i++) { _pages.Add((AnnexDocs.Render(name, pgs[i], i == 0 ? name : $"{name}\u0001{i}"), pgs[i])); _binderTitles.Add(name); }
                }
                continue;
            }
            // CB's picture documents (papers, badges, tickets) as their picture; anything without one (keycards,
            // playing cards) as its inventory icon on a blank sheet
            Texture2D? tex = it.Template.ImgPath != "" ? ScpcbD.World.TextureCache.LoadMasked(GamePaths.Resolve(it.Template.ImgPath), 255, 0, 255) : null;
            tex ??= IconSheet(it);
            _binderPapers[_pages.Count] = it.Template.ImgPath != "" ? name : "";   // (a code is written on it: DocCodes)
            _pages.Add((tex, "")); _binderTitles.Add("");
        }
        ShowPage();
    }

    /// <summary>An item's inventory icon, enlarged on a blank page-sized sheet (a filed keycard in the binder).</summary>
    static Texture2D IconSheet(ScpcbD.Sim.Items.ItemInstance it)
    {
        var sheet = Image.CreateEmpty(581, 819, false, Image.Format.Rgba8);
        sheet.Fill(new Color(0.88f, 0.86f, 0.8f));
        var icon = ScpcbD.World.TextureCache.Load(GamePaths.Resolve(it.Template.InvImgPath))?.GetImage();
        if (icon != null)
        {
            icon = (Image)icon.Duplicate();
            if (icon.IsCompressed()) icon.Decompress(); icon.Convert(Image.Format.Rgba8);
            // CB's inventory icons sit on black: let the sheet show through it
            for (int y = 0; y < icon.GetHeight(); y++)
                for (int x = 0; x < icon.GetWidth(); x++)
                    if (icon.GetPixel(x, y) is var px && px.R + px.G + px.B < 0.12f) icon.SetPixel(x, y, new Color(0, 0, 0, 0));
            icon.Resize(320, 320, Image.Interpolation.Nearest);
            sheet.BlendRect(icon, new Rect2I(0, 0, 320, 320), new Vector2I((581 - 320) / 2, 200));
        }
        return ImageTexture.CreateFromImage(sheet);
    }

    /// <summary>Which item of the binder a page belongs to.</summary>
    int BinderItem(int page) { int k = 0; for (int i = 0; i < _binderStarts.Count; i++) if (_binderStarts[i] <= page) k = i; return k; }

    void BinderJump(int d)
    {
        int to = Mathf.Clamp(BinderItem(_pageIx) + d, 0, _binderStarts.Count - 1);
        if (_binderStarts[to] == _pageIx) return;
        _pageIx = _binderStarts[to];
        ScpcbD.World.Sfx.Play2D(this, "SFX\\Interact\\PickItem0.ogg", 0.6f);
        ShowPage();
    }

    /// <summary>The facility's SCP documents the player has had in hand this run (Paper Trail).</summary>
    static int DocsFound() => Annex.Current is { } a ? ScpcbD.Player.DocCollection.FoundInFacility(a.Facility.Items) : 0;

    void UpdateBinderBar()
    {
        if (_binderBar == null)
        {
            _binderBar = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            _binderBar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
            _binderBar.OffsetTop = 2; _binderBar.OffsetBottom = 24;
            Style(_binderBar, _font, 15);
            _binderBar.AddThemeColorOverride("font_outline_color", Colors.Black);
            _binderBar.AddThemeConstantOverride("outline_size", 4);
            AddChild(_binderBar);
        }
        _binderBar.Visible = Binder;
        if (!Binder) return;
        int k = BinderItem(_pageIx);
        string docs = ScpcbD.Player.DocCollection.Total > 0 ? $"   SCP documents found: {DocsFound()} / {ScpcbD.Player.DocCollection.Total}" : "";
        _binderBar.Text = $"STORAGE CLIPBOARD  {k + 1} / {_binderStarts.Count}{docs}   |   wheel: next / previous   corners or A / D: turn page   click: close";
    }

    /// <summary>Co-op: a picture made in the game (SCP-105's photos have no file) as JPEG bytes for the other player's
    /// screen, at most 768 px across; empty when it has a file to load there instead.</summary>
    static byte[] NetPicture(Texture2D? tex)
    {
        if (tex == null || tex.ResourcePath != "" || tex.GetImage() is not { } img) return System.Array.Empty<byte>();
        img = (Image)img.Duplicate();
        if (img.IsCompressed()) img.Decompress();
        int big = System.Math.Max(img.GetWidth(), img.GetHeight());
        if (big > 768) img.Resize(img.GetWidth() * 768 / big, img.GetHeight() * 768 / big, Image.Interpolation.Bilinear);
        return img.SaveJpgToBuffer(0.85f);
    }

    /// <summary>A picture held up to read like a document (SCP-105's thrown-away Polaroids); closed the same way.</summary>
    public void ShowPicture(Texture2D tex, string caption)
    { if (ScpcbD.Player.Players.Focus is { IsLocal: false } && ForOther("ShowPicture", tex?.ResourcePath ?? "", caption, NetPicture(tex))) return;
        ShowDocument("", "");
        if (_docPage != null) _docPage.Texture = tex;
        _pages[0] = (tex, "");
        if (_marks != null) _marks.Page = tex.GetSize();
    }

    /// <summary>Where the page is drawn on screen (the TextureRect keeps the page's aspect, centred).</summary>
    Rect2 PageRect()
    {
        if (_docPage == null || _pages.Count == 0) return new Rect2();
        var pg = _pages[_pageIx].tex.GetSize();
        var r = _docPage.GetGlobalRect();
        float s = Mathf.Min(r.Size.X / pg.X, r.Size.Y / pg.Y);
        var sz = pg * s;
        return new Rect2(r.Position + (r.Size - sz) / 2, sz);
    }

    /// <summary>Test hook: straight to a page of the open document.</summary>
    public void GoToPage(int i) { if (_pages.Count == 0) return; _pageIx = Mathf.Clamp(i, 0, _pages.Count - 1); ShowPage(); }

    void Flip(int d)
    {
        int to = Mathf.Clamp(_pageIx + d, 0, _pages.Count - 1);
        if (to == _pageIx) return;
        _pageIx = to;
        ScpcbD.World.Sfx.Play2D(this, "SFX\\Interact\\PickItem0.ogg", 0.6f);
        ShowPage();
    }

    /// <summary>Rewrites a document as it is read (SCP-078's extra lines in the margin); reset per game.</summary>
    public static System.Func<string, string, string>? DocFilter;

    Control? _bar; ColorRect? _barFill; Label? _barText; float _barSeen;
    /// <summary>A progress bar in the middle of the screen for this frame (SCP-078: hands that won't do it).</summary>
    public void Progress(string text, float frac)
    { if (ForOther("Progress", text, frac)) return;
        if (_bar == null)
        {
            _bar = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            _bar.SetAnchorsPreset(Control.LayoutPreset.Center);
            _bar.Position = new Vector2(-160, 60); _bar.Size = new Vector2(320, 46);
            var frame = new ReferenceRect { Position = new Vector2(0, 22), Size = new Vector2(320, 20), BorderWidth = 2, BorderColor = new Color(0.85f, 0.85f, 0.85f), EditorOnly = false, MouseFilter = Control.MouseFilterEnum.Ignore };
            _barFill = new ColorRect { Position = new Vector2(3, 25), Size = new Vector2(0, 14), Color = new Color(0.85f, 0.85f, 0.85f), MouseFilter = Control.MouseFilterEnum.Ignore };
            _barText = new Label { Position = new Vector2(0, 0), Size = new Vector2(320, 20), HorizontalAlignment = HorizontalAlignment.Center };
            Style(_barText, _font, 14);
            _bar.AddChild(frame); _bar.AddChild(_barFill); _bar.AddChild(_barText);
            AddChild(_bar);
        }
        _barSeen = 0.15f;
        _barText!.Text = text;
        _barFill!.Size = new Vector2(314 * Mathf.Clamp(frac, 0, 1), 14);
        _bar.Visible = true;
    }

    Label? _big; float _bigSeen;
    /// <summary>Big text over the whole screen for this frame (SCP-079's ASCII X).</summary>
    public void BigText(string text, Color color)
    { if (ForOther("BigText", text, color)) return;
        if (_big == null)
        {
            _big = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            _big.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var mono = new SystemFont { FontNames = new[] { "Courier New", "Consolas", "monospace" } };
            _big.AddThemeFontOverride("font", mono);
            _big.AddThemeFontSizeOverride("font_size", 22);
            AddChild(_big);
        }
        _bigSeen = 0.12f;
        _big.Text = text;
        _big.AddThemeColorOverride("font_color", color);
        _big.Visible = true;
    }

    /// <summary>Request a full-screen tint for this tick; the strongest request wins.</summary>
    Reticle154? _reticle;
    /// <summary>SCP-154's sight (called every tick it's in the hand): 0 slack to 1 drawn, and how far the arm shakes.</summary>
    public void Reticle(float drawn, float shake) { if (_reticle == null) { _reticle = new Reticle154 { Name = "Reticle154" }; AddChild(_reticle); MoveChild(_reticle, 0); } _reticle.Set(drawn, shake); }
    EyeDots? _eyeDots;
    /// <summary>SCP-125 in the eye, 0..1 (called every tick it's there).</summary>
    public void Dots125(float amount) { if (ForOther("Dots125", amount)) return; if (_eyeDots == null) { _eyeDots = new EyeDots { Name = "EyeDots" }; AddChild(_eyeDots); MoveChild(_eyeDots, 0); } _eyeDots.Set(amount); }
    /// <summary>An eye to one of SCP-133's holes: the view from its far side.</summary>
    public void Peek(float x, float y, float z, float dx, float dy, float dz) { if (ForOther("Peek", x, y, z, dx, dy, dz)) return; if (Annex.Current is { } a) AnnexPeek.Show(a, ScpcbD.Player.Players.Local ?? Player, new Vector3(x, y, z), new Vector3(dx, dy, dz)); }
    public void Tint(Color c) { if (ForOther("Tint", c)) return; if (c.A > _tintWant.A) _tintWant = c; }
    ShaderMaterial _vinesMat = null!;
    ColorRect _vines = null!;
    float _vinesWant;
    /// <summary>Vines grown over the view, 0 none .. 1 covered; call every tick while it should show.</summary>
    public void Vines(float grow) { if (ForOther("Vines", grow)) return; _vinesWant = Mathf.Max(_vinesWant, grow); }

    ShaderMaterial _drowseMat = null!; ColorRect _drowse = null!; float _drowseWant, _drowseA;
    /// <summary>Eyes falling shut, 0 awake .. 1 all but asleep; call every tick while it should show.</summary>
    public void Drowse(float k) { if (ForOther("Drowse", k)) return; _drowseWant = Mathf.Max(_drowseWant, k); }

    /// <summary>Request an edge vignette for this tick (0..1 how far it has crept in).</summary>
    public void Vignette(Color c, float amount) { if (ForOther("Vignette", c, amount)) return; if (amount > _vigWant) { _vigWant = amount; _vigColor = c; } }

    /// <summary>
    /// A controlled NPC's meter row for this frame, stacked above the player's meters: its name and
    /// status in its own colour, its blink bar tinted that colour (the player's stays white).
    /// frac = share of its blink interval left (0 = eyes shut).
    /// </summary>
    public void NpcMeter(int row, string name, Color color, float frac, string status)
    { if (ForOther("NpcMeter", row, name, color, frac, status)) return;
        while (_meters.Count <= row) _meters.Add(MakeRow(_meters.Count));
        var m = _meters[row];
        m.Seen = 0.2f;
        m.Name.Text = name;
        m.Name.AddThemeColorOverride("font_color", color);
        m.Status.Text = status;
        m.Frame.BorderColor = color;
        m.Icon.Modulate = color;
        m.Bar.Size = new Vector2(Mathf.Floor(200 * Mathf.Clamp(frac, 0, 1) / 10f) * 10, 16);
        m.Bar.Modulate = frac <= 0 ? color.Darkened(0.6f) : color;
    }

    /// <summary>Kept for single-NPC callers: row 0 in white-blue.</summary>
    public void NpcBlink(string name, float frac) => NpcMeter(0, name, new Color(0.6f, 0.85f, 1f), frac, "");

    MeterRow MakeRow(int i)
    {
        var m = new MeterRow();
        m.Root = new Control { Position = new Vector2(28, 566 - i * 52), Size = new Vector2(420, 46), MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Name = new Label { Position = new Vector2(52, -2) };
        Style(m.Name, _font, 14);
        m.Status = new Label { Position = new Vector2(262, 21) };
        Style(m.Status, _font, 12, new Color(0.75f, 0.75f, 0.75f));
        m.Frame = new ReferenceRect { Position = new Vector2(51, 19), Size = new Vector2(206, 22), BorderWidth = 2, EditorOnly = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Bar = new TextureRect { Position = new Vector2(54, 22), Size = new Vector2(200, 16), Texture = ScpcbD.World.TextureCache.Load(GamePaths.Resolve("GFX" + System.IO.Path.DirectorySeparatorChar + "BlinkMeter.jpg")), StretchMode = TextureRect.StretchModeEnum.Tile, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Icon = new TextureRect { Position = new Vector2(0, 14), Size = new Vector2(32, 32), Texture = ScpcbD.World.TextureCache.LoadMasked(GamePaths.Resolve("GFX" + System.IO.Path.DirectorySeparatorChar + "BlinkIcon.png")), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Root.AddChild(m.Name); m.Root.AddChild(m.Frame); m.Root.AddChild(m.Bar); m.Root.AddChild(m.Icon); m.Root.AddChild(m.Status);
        AddChild(m.Root);
        return m;
    }

    // SCP-115-2's little screen: the truck's own camera, above the bottom edge
    PanelContainer? _truck; SubViewport? _truckVp; Camera3D? _truckEye; SpotLight3D? _truckLamp; Label? _truckText; float _truckSeen; PlayerAvatar? _driverBody;
    /// <summary>The view from the truck for this frame: when (the host's clock), where it is, its heading and slope, speed (km/h),
    /// diesel and the controller's charge.</summary>
    public void TruckCam(float t, float x, float y, float z, float yaw, float pitch, float kmh, float fuel, float charge)
    {
        if (ForOther("TruckCam", t, x, y, z, yaw, pitch, kmh, fuel, charge)) return;
        bool joined = ScpcbD.Game.GameRoot.NetPuppet;
        if (joined) Scp115.Told(t, new Vector3(x, y, z), yaw, pitch);
        // hands and eyes on the controller: their feet stay where they are (user 2026-12-23)
        Player.HoldFeet = joined ? 24 : 3;
        if (_truck == null)
        {
            _truck = Panel(new Color(0.03f, 0.03f, 0.03f, 0.96f));
            _truck.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
            _truck.OffsetLeft = -330; _truck.OffsetRight = 330; _truck.OffsetTop = -470; _truck.OffsetBottom = -70;
            var col = new VBoxContainer(); _truck.AddChild(col);
            _truckVp = new SubViewport { Size = new Vector2I(640, 344), OwnWorld3D = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            _truckEye = new Camera3D { Fov = 78, Near = 0.03f, Far = 24, Current = true, CullMask = 0xFFFFF & ~AnnexHeldView.ViewLayer }; _truckVp.AddChild(_truckEye);
            _truckLamp = new SpotLight3D { SpotRange = 9, SpotAngle = 42, LightEnergy = 1.6f, LightColor = new Color(1, 0.95f, 0.82f) }; _truckEye.AddChild(_truckLamp);
            AddChild(_truckVp);
            col.AddChild(new TextureRect { Texture = _truckVp.GetTexture(), CustomMinimumSize = new Vector2(640, 344), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore });
            _truckText = new Label(); Style(_truckText, _font, 14, new Color(1f, 0.72f, 0.35f)); col.AddChild(_truckText);
            AddChild(_truck); _truckSeen = 0;
        }
        if (_truckSeen <= 0)
        {
            _truckVp!.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
            // the driver, for the truck to see: their own body, the controller in its hands (user 2026-12-23). Not once SCP-013 has
            // put somebody else in every reflection and on every camera: then she is what stands there
            if (!Scp013.Smoked)
            {
                bool net = ScpcbD.Net.CoopNet.I != null && Players.Multi | joined; int slot = ScpcbD.Net.CoopNet.MySlot;
                if (_driverBody == null || !IsInstanceValid(_driverBody)) _driverBody = PlayerAvatar.AttachOwn(Player, net ? ScpcbD.Net.CoopNet.I!.NameOf(slot) : "", net ? ScpcbD.Net.CoopNet.I!.LookOf(slot) : CoopLook.Default);
                _driverBody.ShowOwn(true); Reflection.StoodIn = true;
            }
        }
        _truckSeen = 0.4f;
        _truckText!.Text = $"SCP-115-2     {kmh,3:0} KM/H     DIESEL {Bar(fuel)}     BATTERY {Bar(charge / 2)}";
        static string Bar(float v) { int n = Mathf.Clamp(Mathf.CeilToInt(v / 10), 0, 10); return new string('|', n) + new string('.', 10 - n); }
    }
    void TruckTick(float dt)
    {
        if (_truck == null) return;
        bool on = (_truckSeen -= dt) > 0; _truck.Visible = on;
        if (!on) { if (_truckVp!.RenderTargetUpdateMode != SubViewport.UpdateMode.Disabled) { _truckVp.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled; ScpcbD.World.VisualStreamer.RemoteEye = null; if (_driverBody != null && IsInstanceValid(_driverBody)) _driverBody.ShowOwn(false); Reflection.StoodIn = false; } return; }
        // just behind and over the cab, the bonnet in the bottom of the picture: on the truck as it's drawn this frame
        if (Scp115.Eye is not { } eye) return;
        _truckEye!.GlobalTransform = eye;
        _truckEye.Environment = GetViewport()?.GetCamera3D()?.Environment;
        ScpcbD.World.VisualStreamer.RemoteEye = eye.Origin;
    }

    /// <summary>The held remote's screen for this frame (bottom right).</summary>
    public void RemoteScreen(string text, Color color)
    { if (ForOther("RemoteScreen", text, color)) return;
        _remoteSeen = 0.2f;
        _remoteText.Text = text;
        _remoteText.AddThemeColorOverride("font_color", color.Lightened(0.2f));
    }

    /// <summary>Ask for a line of text (e.g. a name). The game stops taking movement while it's open.</summary>
    public void Prompt(string title, string initial, System.Action<string> done)
    { if (ForOther("Prompt", title, initial, done)) return;
        _promptTitle.Text = title;
        _promptEdit.Text = initial;
        _promptDone = done;
        _prompt.Visible = true;
        Player.Playable = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _promptEdit.CallDeferred(Control.MethodName.GrabFocus);
        _promptEdit.CallDeferred(LineEdit.MethodName.SelectAll);
    }

    void ClosePrompt(bool ok)
    {
        if (!_prompt.Visible) return;
        _prompt.Visible = false;
        Player.Playable = true;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        var cb = _promptDone; _promptDone = null;
        if (ok) cb?.Invoke(_promptEdit.Text);
    }

    public void Caption(string text, float seconds)
    { if (ForOther("Caption", text, seconds)) return;
        if (Annex.PhotoMode && System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--loadshot") >= 0) return;   // no subtitles on a loading-screen shot
        _caption.Text = text; _captionTimer = seconds;
    }

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: annex ui)");
        // dead: let go of the screen before CB's death menu opens (KillTimer < -360), which is drawn
        // under this layer (SCP-017's engulf left it black, so the death screen never showed)
        if (Player.KillTimer < -300) { _tintWant.A = 0; _vigWant = 0; if (!HoldBlack) _fadeV = Mathf.Min(_fadeV, 0); }
        // the black stays, but drops under the game HUD so the death menu shows on it
        Layer = HoldBlack && Player.KillTimer < -360 ? 0 : 5;
        _tintA = Mathf.MoveToward(_tintA, _tintWant.A, (float)delta * 2.5f);
        _tint.Color = new Color(_tintWant.R, _tintWant.G, _tintWant.B, _tintA);
        _tintWant = new Color(_tintWant.R, _tintWant.G, _tintWant.B, 0);
        _fade.Color = new Color(0, 0, 0, Mathf.Clamp(Mathf.Max(_fadeV, Time.GetTicksMsec() < _netFadeUntil ? _netFade : 0), 0, 1));
        _vigA = Mathf.MoveToward(_vigA, _vigWant, (float)delta * 0.8f);
        _vigMat.SetShaderParameter(Sn.Of("amount"), _vigA);
        _vigMat.SetShaderParameter(Sn.Of("tint"), _vigColor);
        _vigWant = 0;
        if (Player.KillTimer < -300) _drowseWant = _drowseA = 0;
        _drowseA = Mathf.MoveToward(_drowseA, _drowseWant, (float)delta * 0.6f); _drowseWant = 0; _drowse.Visible = _drowseA > 0.002f; if (_drowse.Visible) _drowseMat.SetShaderParameter(Sn.Of("amount"), _drowseA);
        _vines.Visible = _vinesWant > 0.001f && Player.KillTimer >= -300;
        if (_vines.Visible) _vinesMat.SetShaderParameter(Sn.Of("grow"), _vinesWant);
        _vinesWant = 0;
        if (_bar != null && (_barSeen -= (float)delta) <= 0) _bar.Visible = false;
        if (_big != null && (_bigSeen -= (float)delta) <= 0) _big.Visible = false;
        if (_captionTimer > 0) _captionTimer -= (float)delta;
        // stacked up from the top of the status HUD (the debuff row above the blink meter), so they never cover it
        for (int i = 0; i < _meters.Count; i++)
        {
            var m = _meters[i];
            m.Seen -= (float)delta; m.Root.Visible = m.Seen > 0;
            m.Root.Position = new Vector2(28, ScpcbD.Game.GameHud.StatusTop - 50 - i * 52);
        }
        TruckTick((float)delta);
        _remoteSeen -= (float)delta;
        _remote.Visible = _remoteSeen > 0;
        _caption.Modulate = new Color(1, 1, 1, Mathf.Clamp(_captionTimer, 0, 1));
        // walking away closes a dialog
        if (_dialog.Visible && Player.KillTimer < 0) CloseDialog();
    }

    public override void _Input(InputEvent e)
    {
        if (_prompt.Visible)
        {
            if (e is InputEventKey { Pressed: true, Keycode: Key.Escape } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) { ClosePrompt(false); GetViewport().SetInputAsHandled(); }
            return;
        }
        if (_doc.Visible && Binder)
        {
            int jump = e switch
            {
                InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } => 1,
                InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } => -1,
                InputEventKey { Pressed: true, Keycode: Key.S or Key.Down or Key.Pagedown } => 1,
                InputEventKey { Pressed: true, Keycode: Key.W or Key.Up or Key.Pageup } => -1,
                _ => 0,
            };
            int turn = e is InputEventKey { Pressed: true } tk ? tk.Keycode switch { Key.D or Key.Right => 1, Key.A or Key.Left => -1, _ => 0 } : 0;
            if (jump != 0) { BinderJump(jump); GetViewport().SetInputAsHandled(); return; }
            if (turn != 0) { Flip(turn); GetViewport().SetInputAsHandled(); return; }
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.WheelDown or MouseButton.WheelUp } or InputEventMouseMotion) return;
        }
        if (_doc.Visible && _pages.Count > 1 && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
        {
            // a left click on a bottom corner turns the page; in a comic a left click anywhere reads on, the bottom-left corner
            // goes back, and a click on the last page closes it (user 2026-12-18: "make left click go thru the comic")
            var r = PageRect();
            var u = (mb.Position - r.Position) / r.Size;
            bool low = u.Y > 0.78f && u.Y <= 1.04f, left = low && u.X >= -0.04f && u.X < 0.32f, right = low && u.X > 0.68f && u.X <= 1.04f;
            bool comic = AnnexComics.Books.ContainsKey(_pageTitle);
            int d = left && _pageIx > 0 ? -1 : (right || comic && !left) && _pageIx < _pages.Count - 1 ? 1 : 0;
            if (d != 0) { Flip(d); GetViewport().SetInputAsHandled(); return; }
        }
        if (_doc.Visible && (e is InputEventMouseButton { Pressed: true } || e is InputEventKey { Pressed: true, Keycode: Key.Escape }))
        {
            _doc.Visible = false;
            if (_docPage != null) _docPage.Visible = false;
            _binderTitles.Clear(); _binderStarts.Clear();
            if (_binderBar != null) _binderBar.Visible = false;
            GetViewport().SetInputAsHandled();
            return;
        }
        // right-click backs out of a menu (the SCP-010 remote, a conversation), like closing a document
        if (_dialog.Visible && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            var back = _onPick;
            CloseDialog();
            GetViewport().SetInputAsHandled();
            back?.Invoke(-1);
            return;
        }
        if (!_dialog.Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = k.Keycode switch { >= Key.Key1 and <= Key.Key9 => (int)(k.Keycode - Key.Key0), >= Key.Kp1 and <= Key.Kp9 => (int)(k.Keycode - Key.Kp0), Key.Escape => -1, _ => 0 };
        if (n == 0) return;
        if (n > Mathf.Max(_options, 1)) return;
        var pick = _onPick;
        CloseDialog();
        GetViewport().SetInputAsHandled();
        pick?.Invoke(n == -1 ? -1 : n - 1);
    }
}

/// <summary>Draws InventoryUi.PaperOverlay over the page as the TextureRect shows it (aspect kept, centred).</summary>
public partial class AnnexPaperOverlay : Control
{
    public string Title = "", Body = "";
    /// <summary>A CB picture paper's name (its code or designation is written on the page: DocCodes), else "".</summary>
    public string Paper = "";
    public Vector2 Page = new(581, 819);
    public override void _Process(double delta) { if (IsVisibleInTree() && ScpcbD.Game.InventoryUi.PaperOverlay != null) QueueRedraw(); }
    public override void _Draw()
    {
        if (Page.X <= 0) return;
        float s = Mathf.Min(Size.X / Page.X, Size.Y / Page.Y);
        var sz = Page * s;
        if (Paper != "") ScpcbD.Game.DocCodes.Draw(this, new Rect2((Size - sz) / 2, sz), Paper);
        if (ScpcbD.Game.InventoryUi.PaperOverlay is not { } ov || Title == "") return;
        ov(this, new Rect2((Size - sz) / 2, sz), Title, Body);
    }
}

/// <summary>The page-turn marks over a document with more than one page: a turned-up corner bottom-right (next) and
/// bottom-left (back), and "2 / 5" under the page.</summary>
public partial class AnnexPageMarks : Control
{
    public Vector2 Page = new(581, 819);
    public int Index, Count = 1;
    public override void _Draw()
    {
        if (Count <= 1 || Page.X <= 0) return;
        float s = Mathf.Min(Size.X / Page.X, Size.Y / Page.Y);
        var sz = Page * s;
        var r = new Rect2((Size - sz) / 2, sz);
        float c = Mathf.Min(sz.X, sz.Y) * 0.09f;
        var shade = new Color(0, 0, 0, 0.35f);
        var flap = new Color(0.86f, 0.83f, 0.74f);
        var ink = new Color(0.15f, 0.12f, 0.1f);
        if (Index < Count - 1)
        {
            var br = r.End;
            DrawColoredPolygon(new[] { br - new Vector2(c, 0), br - new Vector2(0, c), br }, new Color(0.08f, 0.08f, 0.08f, 0.9f));
            DrawColoredPolygon(new[] { br - new Vector2(c, 0), br - new Vector2(0, c), br - new Vector2(c, c) }, flap);
            DrawPolyline(new[] { br - new Vector2(c, 0), br - new Vector2(c, c), br - new Vector2(0, c) }, shade, 2);
            DrawString(ThemeDB.FallbackFont, br - new Vector2(c * 0.78f, c * 0.3f), ">", HorizontalAlignment.Left, -1, (int)(c * 0.45f), ink);
        }
        if (Index > 0)
        {
            var bl = new Vector2(r.Position.X, r.End.Y);
            DrawColoredPolygon(new[] { bl + new Vector2(c, 0), bl - new Vector2(0, c), bl }, new Color(0.08f, 0.08f, 0.08f, 0.9f));
            DrawColoredPolygon(new[] { bl + new Vector2(c, 0), bl - new Vector2(0, c), bl + new Vector2(c, -c) }, flap);
            DrawPolyline(new[] { bl + new Vector2(c, 0), bl + new Vector2(c, -c), bl - new Vector2(0, c) }, shade, 2);
            DrawString(ThemeDB.FallbackFont, bl + new Vector2(c * 0.5f, -c * 0.3f), "<", HorizontalAlignment.Left, -1, (int)(c * 0.45f), ink);
        }
        var txt = $"{Index + 1} / {Count}";
        var font = ThemeDB.FallbackFont;
        var tsz = font.GetStringSize(txt, HorizontalAlignment.Left, -1, 18);
        DrawString(font, new Vector2(r.GetCenter().X - tsz.X / 2, r.End.Y + 19), txt, HorizontalAlignment.Left, -1, 18, new Color(0.9f, 0.9f, 0.88f));
    }
}

/// <summary>SCP-154's sight: a dot, and four arcs that close on it as the bow is drawn; shut and bright, it's ready.</summary>
public partial class Reticle154 : Control
{
    float _k, _shake; double _keep, _t, _full; public void Set(float k, float shake) { _k = k; _shake = shake; _keep = 0.08; }
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); }
    public override void _Process(double delta) { _t += delta; _full = _k >= 1 ? _full + delta : 0; bool on = (_keep -= delta) > 0; if (on || Visible) QueueRedraw(); Visible = on; }
    public override void _Draw()
    {
        var size = GetViewportRect().Size; float s = size.Y / 720f, k = Mathf.SmoothStep(0, 1, _k), pop = Mathf.Exp(-(float)_full * 9) * (_k >= 1 ? 1 : 0); var c = size / 2 - GlobalPosition; if (_shake > 0) c += new Vector2(Mathf.Sin((float)_t * 5.1f), Mathf.Cos((float)_t * 3.7f)) * 5 * s * k;
        var gold = new Color(1f, 0.8f, 0.42f); var ink = new Color(0, 0, 0, 0.45f); float dot = _k >= 1 ? 2.3f : 1.7f; DrawCircle(c, (dot + 1.1f) * s, ink, true, -1, true); DrawCircle(c, dot * s, gold with { A = 0.55f + 0.45f * k }, true, -1, true); if (_k < 0.02f) return;
        float r = (Mathf.Lerp(46, 13, k) + 7 * pop) * s, half = Mathf.DegToRad(Mathf.Lerp(16, 33, k)); for (int i = 0; i < 4; i++) { float a = Mathf.Pi / 4 + i * Mathf.Pi / 2; DrawArc(c, r, a - half, a + half, 20, ink, 4.2f * s, true); DrawArc(c, r, a - half, a + half, 20, gold with { A = 0.3f + 0.7f * k }, 2 * s, true); }
        if (_k < 1) return; foreach (var d in new[] { Vector2.Left, Vector2.Right, Vector2.Down }) { DrawLine(c + d * (r + 4 * s), c + d * (r + 11 * s), ink, 4.2f * s, true); DrawLine(c + d * (r + 4 * s), c + d * (r + 11 * s), gold, 2 * s, true); }
    }
}

/// <summary>SCP-125 in your own eye: hard black dots that weren't there, more and bigger until there's hardly anything between them.</summary>
public partial class EyeDots : Control
{
    float _want, _a; double _keep; readonly System.Collections.Generic.List<(Vector2 at, float r, float ph)> _dots = new();
    public void Set(float amount) { _want = amount; _keep = 0.6; }
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; SetAnchorsPreset(LayoutPreset.FullRect); var rng = new System.Random(125); float F() => (float)rng.NextDouble();
        // the first ones lie to the side; the middle goes last
        for (int i = 0; i < 260; i++) { float k = i / 260f; var p = new Vector2(F() * 2 - 1, F() * 2 - 1); if (k < 0.75f && p.Length() < 0.62f * (1 - k)) p = p.Normalized() * (0.62f * (1 - k) + F() * 0.3f); _dots.Add((p, 0.012f + F() * 0.02f + k * 0.075f, F() * 6.28f)); }
    }
    public override void _Process(double delta)
    {
        if ((_keep -= delta) <= 0) _want = 0; float was = _a; _a = Mathf.MoveToward(_a, _want, (float)delta * (_want <= 0 ? 0.8f : 0.4f)); Visible = _a > 0.001f; if (Visible || was > 0) QueueRedraw();
    }
    public override void _Draw()
    {
        var s = Size; float t = Time.GetTicksMsec() / 1000f; int n = (int)Mathf.Ceil(_dots.Count * Mathf.Clamp(_a, 0, 1));
        for (int i = 0; i < n; i++)
        {
            var (p, r, ph) = _dots[i]; float grow = Mathf.Clamp((_a * _dots.Count - i) / 12f, 0, 1); var at = (p * 0.52f + new Vector2(0.5f, 0.5f)) * s + new Vector2(Mathf.Sin(t * 0.7f + ph), Mathf.Cos(t * 0.6f + ph * 2)) * s.Y * 0.006f;
            DrawCircle(at, r * s.Y * grow, new Color(0.004f, 0.004f, 0.006f), true, -1, true);
        }
    }
}
