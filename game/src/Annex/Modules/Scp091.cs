using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-091 "Nostalgic Tissue Box" (TroyL). Safe, no level stated: Light Containment, Level 2 (the Safe default).
/// An artifact storage room: a wall of standard lockers, SCP-091 in the one under a combination padlock (the code is on a
/// misfiled test memo in an LCZ office), a test booth with a one-way screen, the "AMNESTICS CLASS-B" cabinet.
/// User design 2026-12-17: not pickupable. When the player SEES it, the user's own video (nostalgia091.ogv, converted
/// from C:\rea-work\Videos\nostalgia.mp4) plays over the whole screen, transparent, in full (11:47), at full volume,
/// wherever the player goes. Defaults to confirm in play: ~35% opacity; seeing it again while playing doesn't
/// restart it; once it has ended, a new sighting plays it again. No buff, no NPC effect.
/// </summary>
public sealed class Scp091 : AnnexModule
{
    public override string Number => "091";
    public override string Title => "Nostalgic Tissue Box";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 8f;
    public override int EntranceKey => 2;   // Safe, no level stated: the Level 2 default

    const float H = 3.0f;
    /// <summary>Overlay opacity (registry default, to confirm in the play-test).</summary>
    const float Opacity = 0.25f;   // more see-through (user 2026-12-17; was 0.35)
    const int LockerIdx = 4;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _locker = null!, _door = null!, _padlock = null!;
    Vector3 _boxAt;
    string _code = "";
    bool _unlocked;
    float _doorT;          // 0 shut .. 1 open
    VideoStreamPlayer? _video;
    CanvasLayer? _layer;
    int _plays;

    float LockerX(int i) => -3.0f + i * 0.95f + 0.05f;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(_boxAt.X + 0.15f, 0, _boxAt.Z - 1.3f), _boxAt + new Vector3(0, 0.08f, 0));
    public override float? PhotoFov => 32f;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.0f), new Color(0.95f, 0.97f, 1f), 0.9f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 6.4f), new Color(0.95f, 0.97f, 1f), 0.7f, 6);
        _code = Rng.Next(1000).ToString("000");
        _unlocked = Annex.PhotoMode; _doorT = Annex.PhotoMode ? 1 : 0;

        // ---- the locker wall along the back
        float lz = Depth - 0.3f;
        for (int i = 0; i < 7; i++)
        {
            if (i == LockerIdx) continue;
            Model("locker", new Vector3(LockerX(i), 0, lz), 0, true);
        }
        _locker = Model("locker091", new Vector3(LockerX(LockerIdx), 0, lz));
        Kit.Collider(new Vector3(LockerX(LockerIdx), 1.0f, lz + 0.02f), new Vector3(0.9f, 2.0f, 0.5f));
        _door = (Node3D)_locker.FindChild("Door", true, false)!;
        if (Annex.PhotoMode) _door.RotationDegrees = new Vector3(0, 105, 0);   // the label photo: the box in the open locker
        _boxAt = new Vector3(LockerX(LockerIdx), 1.36f, lz + 0.02f);
        Model("tissue091", _boxAt, 8);
        _padlock = Model("padlock091", new Vector3(LockerX(LockerIdx) + 0.35f, 1.2f, lz - 0.3f));
        _padlock.Visible = !_unlocked;
        ClickBox(new Vector3(LockerX(LockerIdx) + 0.2f, 1.1f, lz - 0.3f), new Vector3(0.3f, 0.4f, 0.05f), 1.6f, ClickLocker, () => _doorT < 0.5f);
        WallMount(Kit.Plate("ARTIFACT STORAGE L-7\nSAFE ITEMS ONLY - SIGN OUT AT DESK", new Vector3(-1.4f, 2.45f, Depth - 0.004f), 180, 0.9f, AnnexPlates.Style.Steel), "091 storage");

        // ---- test booth (front-left corner) with a one-way screen facing the lockers
        float bx = -hw + 2.4f;   // the booth's inner wall
        Partition(new Vector3(bx, 0, WallT / 2), new Vector3(bx, 0, 3.2f), H, wall,
            new AnnexKit.Hole(0.9f, 1.6f, 0.95f, 1.9f, Glass: true));
        Partition(new Vector3(-hw, 0, 3.2f), new Vector3(bx, 0, 3.2f), H, wall,
            new AnnexKit.Hole(0.7f, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        // up/down leaves - the booth's short wall has no room for sliding leaves (user 2026-12-17)
        var booth = Door(new Vector3(-hw + 0.7f + Annex.DoorHoleW / 2, 0, 3.2f), 0, 0);
        booth.Vertical = true;
        // the booth wall ends just past the doorway: both buttons go on the side wall's end instead of in mid-air (user 2026-12-17)
        foreach (var b in booth.Buttons) if (b != null) b.Position = b.Position with { X = -Mathf.Abs(b.Position.X) };
        // tint on the glass: the screen's mirrored face to the room
        Kit.Box(new Vector3(bx + 0.135f, 1.425f, WallT / 2 + 0.9f + 0.8f), new Vector3(0.004f, 0.95f, 1.6f), AnnexMesh.Solid(new Color(0.12f, 0.13f, 0.15f, 0.75f), 0.08f, 0.4f), 1f, false);
        Kit.Light(new Vector3(-hw + 1.2f, H - 0.15f, 1.6f), new Color(1f, 0.92f, 0.8f), 0.4f, 4);
        Model("desk", new Vector3(bx - 0.45f, 0, 1.7f), 90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(bx - 1.2f, 0, 1.7f), 270);   // facing the desk and the screen
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(bx - 0.5f, 0.78f, 2.1f), 270);
        WallMount(Kit.Plate("TEST BOOTH\nOBSERVE THROUGH SCREEN ONLY", new Vector3(-hw + 1.45f, 2.78f, 3.2f + WallT / 2 + 0.004f), 0, 0.6f, AnnexPlates.Style.White), "091 booth");
        Doc("Document SCP-091", DocText, new Vector3(bx - 0.4f, 0.79f, 1.4f));

        // ---- the amnestics cabinet on the right wall
        Model("amnestic091", new Vector3(hw - 0.004f, 1.5f, 3.0f), 270);
        WallMount(Kit.Plate("AMNESTICS CLASS-B\nISSUE ONLY ON SIGNED ORDER", new Vector3(hw - 0.004f, 2.15f, 3.0f), 270, 0.55f, AnnexPlates.Style.Caution), "091 amnestics");
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(hw - 0.7f, 0, 5.6f), 15);
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(hw - 0.3f, 0, 1.3f), 90);

        // ---- the misfiled memo with the code: an LCZ office in the map, else the booth desk
        if (!Annex.PhotoMode) { PlaceMemo(bx); DutyResearcher(); }
    }

    void PlaceMemo(float bx)
    {
        string text = Memo.Replace("{CODE}", _code);
        AnnexItems.Doc("Memo: Locker L-7/5 re-test", text);
        foreach (var room in new[] { "room4info", "room1archive", "room2closets", "room2sl" })
        {
            if (Facility.FindRoom(room) is not { } r || !Facility.RoomNodes.TryGetValue(r, out var n)) continue;
            const float RS = 8f / 2048f;
            var b = n.GlobalPosition / K;
            Facility.SpawnItem("Memo: Locker L-7/5 re-test", "adoc", b.X + 60 * RS, b.Y + 120 * RS, -b.Z + 40 * RS);
            if (Log) GD.Print($"[091] memo (code {_code}) in {room}");
            return;
        }
        Item("Memo: Locker L-7/5 re-test", "adoc", new Vector3(bx - 0.6f, 0.79f, 2.0f));
        if (Log) GD.Print($"[091] memo (code {_code}) on the booth desk");
    }

    void ClickLocker()
    {
        if (_unlocked) { _doorT = 0.001f; return; }
        // held up close like CB's keypad (user 2026-12-17)
        AnnexDialLock.Show(A, _code, "LOCKER L-7/5 - three-dial combination padlock", () =>
        {
            _unlocked = true; _doorT = 0.001f;
            _padlock.Visible = false;
            Sound("SFX\\Interact\\PickItem2.ogg", L(_padlock.GlobalPosition), 4, 0.8f);
            Item("Combination Padlock", "misc", L(_padlock.GlobalPosition) with { Y = 0.05f });
            Say("The padlock clicks open.", 3);
        });
    }

    // ---- the duty researcher (user 2026-12-17: "i dont see the on duty researcher at all"): the procedures say the duty
    // researcher holds the combination, so one stands by the test booth. Talk to them for it; if they're gone, there's the memo.
    NpcHuman? _researcher;
    int _talks;

    void DutyResearcher()
    {
        var at = W(new Vector3(-Width / 2 + 3.6f, 0.05f, 4.2f));
        var n = new NpcHuman { Type = NpcHuman.Kind.Clerk, Name = "Researcher091", Player = Player, Facility = Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
        A.AddChild(n);
        A.Humans.Add(n);
        n.PlaceAt(new Vector3(at.X / K, at.Y / K, -at.Z / K));
        n.DisplayName = "Dr. Halvorsen";
        n.NoGroup = true;
        n.State = 99;
        n.Yaw = RootYawDeg + 180;
        n.CustomTalk = Talk;
        _researcher = n;
    }

    // she walks the chamber between spots, never the booth or the locker row (user 2026-12-17: "the npc does not path within the
    // chamber"); stops and turns to you when you come close
    static readonly Vector3[] PaceSpots = { new(0, 0, 4.2f), new(2.6f, 0, 2.2f), new(2.6f, 0, 5.8f), new(-2.8f, 0, 5.8f), new(0.6f, 0, 1.4f), new(-0.4f, 0, 6.0f) };
    Vector3? _paceGoal;
    float _paceWait = 70 * 4, _paceStuck;
    Vector3 _paceLast;

    void Pace(NpcHuman h, float ft)
    {
        var at = L(h.GlobalPosition);
        if (PlayerInside && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.2f)
        {
            h.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(h.Yaw), Mathf.DegToRad(YawToward(h.GlobalPosition, Player.GlobalPosition)), 0.1f));
            h.Animate(210, 235, 0.1f);
            return;
        }
        if (_paceGoal == null)
        {
            if ((_paceWait -= ft) > 0) { h.Animate(210, 235, 0.1f); return; }
            Vector3 g;
            do g = PaceSpots[Rng.Next(PaceSpots.Length)]; while (new Vector2(g.X - at.X, g.Z - at.Z).Length() < 1f);
            _paceGoal = g; _paceStuck = 0; _paceLast = at;
        }
        var goal = _paceGoal.Value;
        if (new Vector2(goal.X - at.X, goal.Z - at.Z).Length() < 0.3f || (_paceStuck += ft) > 70 * 12)
        {
            _paceGoal = null; _paceWait = 70 * Rnd(4, 10);
            return;
        }
        h.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(h.Yaw), Mathf.DegToRad(YawToward(h.GlobalPosition, W(goal with { Y = at.Y }))), 0.12f));
        h.ExtraMove = 0.009f;
        h.Animate(236, 260, 0.009f * 18);   // a clerk's idle and walk frames (NpcHuman)
    }

    void Talk()
    {
        _talks++;
        if (_unlocked) { Say("Dr. Halvorsen: \"You've opened it, then. Don't stare at it. And don't come crying to me about your grandmother's kitchen.\"", 5); return; }
        Say(_talks == 1
            ? $"Dr. Halvorsen glances at the locker, then at you. \"Locker five? It's harmless. Mostly.\" She checks her clipboard. \"{_code[0]}-{_code[1]}-{_code[2]}. Look at it from the booth if you've any sense.\""
            : $"Dr. Halvorsen: \"{_code[0]}-{_code[1]}-{_code[2]}. Same as a minute ago.\"", 6);
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        if (_researcher is { } rs && GodotObject.IsInstanceValid(rs) && rs.State == 99 && rs.Health > 0) Pace(rs, ft);
        if (_doorT > 0 && _doorT < 1)
        {
            _doorT = Mathf.Min(1, _doorT + ft / (70 * 0.8f));
            float e = Mathf.SmoothStep(0, 1, _doorT);
            _door.RotationDegrees = new Vector3(0, 105 * e, 0);
            if (_doorT >= 1) Sound("SFX\\Door\\DoorOpen1.ogg", _boxAt, 4, 0.25f);
        }
        if (_doorT > 0.55f && Player.IsLocal && (_video == null || !_video.IsPlaying()) && Sees(_boxAt + new Vector3(0, 0.08f, 0), 14f))
            StartVideo();
    }

    void StartVideo()
    {
        if (_video == null)
        {
            string path = AnnexMesh.AssetPath("video/nostalgia091.ogv");
            if (!System.IO.File.Exists(path)) { GD.PushWarning("[091] video missing: " + path); _doorT = 1; return; }
            _layer = new CanvasLayer { Layer = 6, Name = "Nostalgia091" };
            A.AddChild(_layer);
            _video = new VideoStreamPlayer
            {
                Stream = new VideoStreamTheora { File = path }, Expand = true, MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = new Color(1, 1, 1, Opacity), VolumeDb = 8, ProcessMode = Node.ProcessModeEnum.Pausable,   // +8 dB: louder twice over (user 2026-12-17)
            };
            _layer.AddChild(_video);
            _video.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            // the bouncing box over the film, like a DVD screensaver logo (user 2026-12-17)
            var bounce = new TissueBounce091 { Video = _video, Modulate = new Color(1, 1, 1, Opacity), MouseFilter = Control.MouseFilterEnum.Ignore, ProcessMode = Node.ProcessModeEnum.Pausable };
            _layer.AddChild(bounce);
            bounce.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        _video.Play();
        _plays++;
        if (_plays == 1) Say("A faded tissue box on the shelf. For a moment you are somewhere else entirely.", 5);
        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Nostalgia091);   // "The Good Old Times" (user 2026-12-17)
        if (Log) GD.Print($"[091] video starts (play {_plays})");
    }

    public override string Describe() => $"code {_code} unlocked {_unlocked} door {_doorT:0.00} video {(_video?.IsPlaying() == true ? $"{_video.StreamPosition:0}s" : "off")} plays {_plays}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "open": _unlocked = true; _padlock.Visible = false; _doorT = 0.001f; Player.Teleport(W(new Vector3(LockerX(LockerIdx), 0, Depth - 2.2f)), Mathf.DegToRad(RootYawDeg)); break;
            case "lock":   // the padlock view, then clicks on the dials and the shackle by simulated mouse input
                Player.Teleport(W(new Vector3(LockerX(LockerIdx) + 0.2f, 0, Depth - 1.4f)), Mathf.DegToRad(RootYawDeg));
                ClickLocker();
                AnnexDialLock.SelfTest = _code;
                break;
            case "play": StartVideo(); break;
            case "skip": if (_video != null) _video.StreamPosition = _video.GetStreamLength() - 5; break;
            case "booth": Player.Teleport(W(new Vector3(-2.6f, 0, 1.7f)), Mathf.DegToRad(RootYawDeg - 90)); break;
        }
        GD.Print($"[091] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-091

Object Class: Safe

Special Containment Procedures: SCP-091 is kept in locker 5 of Artifact Storage L-7, Light Containment, under a combination padlock. The combination is held by the duty researcher. Testing is to be carried out from the test booth only, with subjects viewing the object through the one-way screen. Personnel are not to look at SCP-091 outside approved tests. Class-B amnestics are stocked in the storage room for staff who report persistent effects.

Description: SCP-091 is a cardboard tissue box of a style common in the 1970s, printed with a faded floral pattern. It contains an apparently inexhaustible supply of ordinary paper tissues.

Any person who sees SCP-091 experiences a vivid and complete recollection of a period from their past, which they describe as overlaid on their surroundings without blocking them. The episode runs its full length regardless of where the subject goes or whether they continue to look at the object. Subjects remain aware and able to act throughout. Episodes do not repeat while one is in progress.

No physical or psychological harm has been recorded beyond mild distraction. Several subjects asked to see it again.";

    const string Memo = @"MEMO - ARTIFACT STORAGE L-7

To: Duty researcher, L-7
Re: Locker 5 re-test

The padlock on locker 5 was reset after Thursday's session. New combination: {CODE}

Please keep this with the test schedule and NOT in the general office tray. Last time this went missing for a week.

Also - D-8812 asked again whether he can ""see the box"" before his transfer. Request denied. Note it in the log.

- Dr. Halvorsen";
}

/// <summary>A Scotties tissue box drifting over SCP-091's film like a DVD screensaver logo: straight lines at a steady speed, a
/// bounce off each screen edge and a new colour every time it hits one (user 2026-12-17). The layer's Modulate gives it the
/// film's transparency; it only shows while the film plays.</summary>
public partial class TissueBounce091 : Control
{
    public VideoStreamPlayer? Video;
    static readonly Color[] Colours =
    {
        new(0.95f, 0.25f, 0.25f), new(0.25f, 0.6f, 1f), new(0.3f, 0.95f, 0.35f), new(1f, 0.85f, 0.2f),
        new(0.85f, 0.35f, 1f), new(1f, 0.55f, 0.15f), new(0.2f, 0.95f, 0.9f), new(1f, 0.4f, 0.75f),
    };
    Vector2 _pos = new(-1, -1), _vel;
    int _colour;
    readonly System.Random _rng = new();

    Vector2 BoxSize => new Vector2(240, 150) * Mathf.Max(0.5f, GetViewportRect().Size.Y / 1080f);

    public override void _Process(double delta)
    {
        bool on = Video != null && GodotObject.IsInstanceValid(Video) && Video.IsPlaying();
        Visible = on;
        if (!on) { _pos = new Vector2(-1, -1); return; }
        var view = GetViewportRect().Size;
        var box = BoxSize;
        if (_pos.X < 0)
        {
            _pos = new Vector2((float)_rng.NextDouble() * (view.X - box.X), (float)_rng.NextDouble() * (view.Y - box.Y));
            float speed = 160 * view.Y / 1080f;
            _vel = new Vector2(_rng.Next(2) == 0 ? -speed : speed, (_rng.Next(2) == 0 ? -speed : speed) * 0.8f);
            _colour = _rng.Next(Colours.Length);
        }
        _pos += _vel * (float)delta;
        bool hit = false;
        if (_pos.X <= 0) { _pos.X = 0; _vel.X = Mathf.Abs(_vel.X); hit = true; }
        if (_pos.X + box.X >= view.X) { _pos.X = view.X - box.X; _vel.X = -Mathf.Abs(_vel.X); hit = true; }
        if (_pos.Y <= 0) { _pos.Y = 0; _vel.Y = Mathf.Abs(_vel.Y); hit = true; }
        if (_pos.Y + box.Y >= view.Y) { _pos.Y = view.Y - box.Y; _vel.Y = -Mathf.Abs(_vel.Y); hit = true; }
        if (hit) { int c; do c = _rng.Next(Colours.Length); while (c == _colour); _colour = c; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_pos.X < 0) return;
        var col = Colours[_colour];
        float u = BoxSize.X / 240f;
        var o = _pos;
        Vector2 P(float x, float y) => o + new Vector2(x, y) * u;
        var ink = col.Darkened(0.68f);
        var light = col.Lightened(0.5f);

        // shadow under the carton
        DrawColoredPolygon(new[] { P(16, 148), P(210, 148), P(238, 136), P(238, 141), P(212, 153), P(16, 153) }, new Color(0, 0, 0, 0.25f));

        // the carton's top in perspective, shaded front to back, with a rounded oval opening
        DrawPolygon(new[] { P(10, 46), P(40, 34), P(236, 34), P(206, 46) },
            new[] { col.Darkened(0.1f), col.Darkened(0.3f), col.Darkened(0.3f), col.Darkened(0.1f) });
        var slot = new Vector2[20];
        for (int k = 0; k < 20; k++) { float a = k * Mathf.Tau / 20; slot[k] = P(124 + Mathf.Cos(a) * 46, 40 + Mathf.Sin(a) * 4.2f); }
        DrawColoredPolygon(slot, col.Darkened(0.8f));

        // the tissue: three soft folds rising out of the slot, lightest at the top, with crease lines
        Vector2[] Fold(float x0, float x1, float peakX, float peakY, float lean)
        {
            var pts = new System.Collections.Generic.List<Vector2>();
            for (int k = 0; k <= 10; k++)
            {
                float t = k / 10f;
                float x = Mathf.Lerp(x0, x1, t);
                float bulge = Mathf.Sin(t * Mathf.Pi);
                pts.Add(P(x + lean * bulge, 41 - bulge * (41 - peakY) - Mathf.Sin(t * Mathf.Pi * 3) * 2.5f * bulge));
            }
            pts.Add(P(x1 - 3, 42)); pts.Add(P(x0 + 3, 42));
            return pts.ToArray();
        }
        var shades = new[] { light.Darkened(0.12f), light, light.Lightened(0.35f) };
        var folds = new[] { Fold(86, 132, 104, 14, -6), Fold(112, 166, 140, 4, 4), Fold(98, 150, 122, 10, 0) };
        for (int f = 0; f < 3; f++)
        {
            DrawColoredPolygon(folds[f], shades[f]);
            DrawPolyline(folds[f][..11], col.Darkened(0.2f), 1.5f * u, true);
        }
        DrawLine(P(118, 36), P(126, 14), col.Lightened(0.1f), 1.2f * u, true);
        DrawLine(P(134, 38), P(142, 10), col.Lightened(0.1f), 1.2f * u, true);

        // the side panel, darker, with a vertical leaf stripe
        DrawPolygon(new[] { P(206, 46), P(236, 34), P(236, 132), P(206, 146) },
            new[] { col.Darkened(0.35f), col.Darkened(0.5f), col.Darkened(0.6f), col.Darkened(0.45f) });
        for (int k = 0; k < 5; k++)
        {
            var c = P(221, 58 + k * 18 - k * 0.4f);
            DrawColoredPolygon(new[] { c + new Vector2(0, -6) * u, c + new Vector2(4, 0) * u, c + new Vector2(0, 6) * u, c + new Vector2(-4, 0) * u }, col.Darkened(0.2f));
        }

        // the front: a vertical shade, a band of flowers along the bottom, the brand, the small print
        DrawPolygon(new[] { P(10, 46), P(206, 46), P(206, 146), P(10, 146) },
            new[] { col.Lightened(0.15f), col.Lightened(0.05f), col.Darkened(0.12f), col.Darkened(0.05f) });
        DrawRect(new Rect2(P(10, 112), new Vector2(196, 34) * u), col.Darkened(0.3f));
        for (int k = 0; k < 7; k++)
        {
            var c = P(24 + k * 28, 129);
            float r = 6.5f * u;
            for (int pe = 0; pe < 5; pe++) { float a = pe * Mathf.Tau / 5 + k; DrawCircle(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.9f, r * 0.55f, k % 2 == 0 ? light : col.Lightened(0.25f)); }
            DrawCircle(c, r * 0.35f, ink);
            DrawLine(c + new Vector2(8, 4) * u, c + new Vector2(13, 9) * u, col.Lightened(0.2f), 2 * u, true);   // a leaf
        }
        var font = ThemeDB.FallbackFont;
        int big = (int)(36 * u);
        var brand = "Scotties";
        var w = font.GetStringSize(brand, HorizontalAlignment.Left, -1, big).X;
        var at = P(108, 92) - new Vector2(w / 2, 0);
        foreach (var d in new[] { new Vector2(-1.5f, 0), new Vector2(1.5f, 0), new Vector2(0, -1.5f), new Vector2(0, 1.5f) })
            DrawString(font, at + d * u, brand, HorizontalAlignment.Left, -1, big, light.Lightened(0.3f));
        DrawString(font, at, brand, HorizontalAlignment.Left, -1, big, ink);
        DrawLine(P(40, 99), P(176, 99), ink, 1.5f * u, true);   // the swash under the name
        DrawString(font, P(10, 64), "FACIAL TISSUE", HorizontalAlignment.Center, 196 * u, (int)(11 * u), ink);
        DrawString(font, P(10, 109), "100 TISSUES  -  2 PLY", HorizontalAlignment.Center, 196 * u, (int)(9 * u), ink);

        // edges: a highlight along the top front edge, outlines
        DrawLine(P(10, 46), P(206, 46), light.Lightened(0.4f), 2 * u, true);
        DrawLine(P(206, 46), P(236, 34), light, 1.5f * u, true);
        DrawPolyline(new[] { P(10, 46), P(10, 146), P(206, 146), P(236, 132), P(236, 34), P(40, 34), P(10, 46) }, ink, 2 * u, true);
        DrawLine(P(206, 46), P(206, 146), ink, 1.5f * u, true);
    }
}
