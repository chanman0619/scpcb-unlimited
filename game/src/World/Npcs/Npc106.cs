using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Game.Events;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-106, ported from UpdateNPCs (NPCs.bb, Case NPCtypeOldMan). Per 70 Hz tick, Blitz units.
///  - Idles far below the map while State &gt; 0 (counting down from InitNewGame's
///    70*60*Rand(12,17), i.e. 12-17 minutes), then rises out of the floor at the player
///    (frames 110-259) with a corrosion decal and the decay sound.
///  - Chases: straight at the player when visible, far (&gt; 25), or without a path; otherwise
///    along FindPath's waypoint route (re-planned every 10 s). Walk cycle 284-333, idle 334-494.
///  - Inside 0.8 units it grabs (frames 105-110); at frame 110 the player collapses and is taken
///    to the pocket dimension 250 ticks later.
///  - Teleports behind the player when out of sight and &gt; 10 away (every ~5 s on Euclid),
///    and gives up (back under the map) after ~50 s of chasing unseen.
/// Like CB it resets its collider every tick, so it passes through walls and doors.
/// </summary>
public partial class Npc106 : Node3D, IShaftUser
{
    public Vector3? ShaftNext => PathStatus == 1 && PathLocation < _path.Length ? _path[PathLocation]?.G3 : null; public bool RidesLifts => true; public void ShaftSwap(Vector3 to) => Shafts.Swap(_path, PathLocation);
    public Npc106() => ScpNodes.Add(this);

    const float K = Units.BlitzToMeters;

    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;
    public Facility Facility = null!;
    public System.Action? OnCatch;

    /// <summary>CB n\Idle: an event drives position and animation (pocket dimension).</summary>
    public bool Idle;
    public float Yaw { get => _yaw; set => _yaw = value; }
    public void AnimateExt(float start, float quit, float speed, bool loop = true) => Animate(start, quit, speed, loop);
    /// <summary>Out and after the player (not an NPC), and how far off it is (Blitz units; height beyond a floor counted).</summary>
    public bool ChasesPlayer;
    /// <summary>He came up for an NPC far from the player (saved with the game).</summary>
    public bool OutForNpc;
    /// <summary>Who he came up for (saved with the game: a load carries on after that one; user 2026-12-27).</summary>
    public string After = "";
    NpcHuman? _afterOf;
    /// <summary>What was left of his wait for the player when he came up for an NPC instead (0: none; saved with the game).</summary>
    public float Wait;
    public float PlayerDistance = 9999;
    public float State, State3, Speed = 0.012f, CurrSpeed, Frame = 110, PrevY, Reload, PathTimer;
    public int PathStatus, PathLocation;
    readonly Waypoint?[] _path = new Waypoint?[21];   // Blitz WayPoints[20]: 21 slots (0..20); CB steps to 20 before resetting
    ulong _lastSeen;
    float _yaw; // Blitz yaw of the collider

    Node3D _obj = null!;
    ModelAnimator? _anim;
    MeshInstance3D _eyes = null!;
    Node3D? _glow;

    // ---- a faint white glow in his eyes (user 2026-12-13: "noticeable enough" in the dark, not bright): two small
    // additive dots with a soft halo, on the head bone so they follow every animation
    public static Vector3 GlowOffset = new(0, 0.1f, -0.2f);   // from the head bone, along 106's own up and forward (-Z), metres
    Node3D? _headBone;
    void EyeGlow()
    {
        var skel = _obj.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault();
        Node3D parent = _obj; Transform3D at = Transform3D.Identity;
        if (skel != null && skel.GetBoneCount() > 0)
        {
            // the head: the highest bone of the rest pose near the body's middle (the bones are only numbered)
            int head = -1; float top = float.MinValue;
            for (int i = 0; i < skel.GetBoneCount(); i++)
            {
                var o = skel.GetBoneGlobalRest(i).Origin;
                if (Mathf.Abs(o.X) < 0.15f * Mathf.Max(1, Mathf.Abs(o.Y)) && o.Y > top) { top = o.Y; head = i; }
            }
            if (head >= 0)
            {
                var ba = new BoneAttachment3D { BoneIdx = head, Name = "HeadGlow" };
                skel.AddChild(ba);
                _headBone = ba;
                if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--glow106log") >= 0) GD.Print($"106 glow: head bone {skel.GetBoneName(head)} rest {skel.GetBoneGlobalRest(head).Origin}");
            }
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--glowoff=")) is { } go)
        { var v = go[10..].Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); GlowOffset = new Vector3(v[0], v[1], v[2]); }
        // on 106 itself (unscaled), moved onto the head bone every frame (GlowFollow): the bone's own axes are
        // tilted, so the offset goes along 106's up and forward instead
        _glow = new Node3D { Name = "EyeGlow" };
        AddChild(_glow);
        _glow.Position = new Vector3(0, 8.6f * 0.11f * K, 0) + GlowOffset;
        StandardMaterial3D Mat(float a) { var m = MakeMat(a); _glowMats.Add((m, a)); return m; }
        StandardMaterial3D MakeMat(float a) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0.92f, 0.95f, 1f, a),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, DisableReceiveShadows = true, NoDepthTest = false,
            AlbedoTexture = GlowDot(),
        };
        foreach (float x in new[] { -0.032f, 0.032f })
        {
            _glow.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.035f, 0.035f) }, MaterialOverride = Mat(0.6f), Position = new Vector3(x, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _glow.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.12f, 0.12f) }, MaterialOverride = Mat(0.14f), Position = new Vector3(x, 0, 0.005f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--glow106log") >= 0) CallDeferred(nameof(LogGlow));
        _glow.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.3f, 0.16f) }, MaterialOverride = Mat(0.04f), Position = new Vector3(0, 0, 0.01f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    readonly System.Collections.Generic.List<(StandardMaterial3D m, float a)> _glowMats = new();
    float _glowK = -1, _glowWant;
    int _glowTick;
    /// <summary>Light level at the head below which the eyes start to show, and at which they're full (AnnexWorld.LightAt).</summary>
    public static float GlowLitFrom = 0.35f, GlowDarkAt = 0.12f;
    /// <summary>Metres from the player inside which they don't glow at all, and past which they glow fully.</summary>
    public static float GlowNear = 3.5f, GlowFar = 5.5f;

    void GlowFollow()
    {
        if (_glow == null || _headBone == null) return;
        _glow.Position = ToLocal(_headBone.GlobalPosition) + GlowOffset;
        // only in the dark, and not up close (user 2026-12-14): how dark it is round his head, checked a few times a second
        if (_glowTick-- <= 0)
        {
            _glowTick = 6;
            // the rooms' lamps (their light is baked into the lightmaps), plus real lights in the annex halls
            float light = Mathf.Max(CbAtmosphere.LightAt(_glow.GlobalPosition), 0f);
            if (ScpcbD.Annex.Annex.Current is { } ax) light += ScpcbD.Annex.AnnexWorld.LightAt(ax, _glow.GlobalPosition);
            float dark = 1f - Mathf.SmoothStep(GlowDarkAt, GlowLitFrom, light);
            float far = Mathf.SmoothStep(GlowNear, GlowFar, _glow.GlobalPosition.DistanceTo(Player.Camera.GlobalPosition));
            _glowWant = dark * far;
            if (_glowLog && !_glowDist)
            {
                _glowDist = true;
                foreach (float r in new[] { 2f, 4f, 8f })
                {
                    var lv = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All.Select(w => CbAtmosphere.LightAt(w.G3 + Vector3.Up * 1.7f, r)).OrderBy(v => v).ToList();
                    GD.Print($"106 glow: radius {r} light at waypoints " + string.Join(" ", new[] { 0.05f, 0.1f, 0.25f, 0.5f, 0.75f, 0.9f }.Select(q => $"p{q * 100:0}={lv[(int)(q * (lv.Count - 1))]:0.00}")));
                }
            }
            if (_glowLog && Engine.GetProcessFrames() % 70 < 7) GD.Print($"106 glow: room {RoomName} light {light:0.00} (r2 {CbAtmosphere.LightAt(_glow.GlobalPosition, 2):0.00} r8 {CbAtmosphere.LightAt(_glow.GlobalPosition, 8):0.00}) dark {dark:0.00} dist {_glow.GlobalPosition.DistanceTo(Player.Camera.GlobalPosition):0.0} m -> {_glowWant:0.00}");
        }
        _glowK = _glowK < 0 ? _glowWant : Mathf.MoveToward(_glowK, _glowWant, 0.05f);
        foreach (var (m, a) in _glowMats) { var c = m.AlbedoColor; c.A = a * _glowK; m.AlbedoColor = c; }
        _glow.Visible = _obj.Visible && _glowK > 0.01f;
    }
    static bool _glowDist;
    static readonly bool _glowLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--glow106log") >= 0;

    void LogGlow() => GD.Print($"106 glow: world scale {_glow!.GlobalTransform.Basis.Scale}, at {_glow.GlobalPosition - GlobalPosition}");

    static ImageTexture? _dot;
    /// <summary>A soft round falloff for the glow sprites.</summary>
    static ImageTexture GlowDot()
    {
        if (_dot != null) return _dot;
        const int N = 64;
        var img = Image.CreateEmpty(N, N, false, Image.Format.Rgba8);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = new Vector2(x - N / 2f + 0.5f, y - N / 2f + 0.5f).Length() / (N / 2f);
                float a = Mathf.Clamp(1 - d, 0, 1); a = a * a * (3 - 2 * a); a *= a;
                img.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        return _dot = ImageTexture.CreateFromImage(img);
    }
    AudioStreamPlayer3D _breath = null!;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b = 0) => a + (float)Rng.NextDouble() * (b - a);

    public Vector3 B { get => new(Position.X / K, Position.Y / K, -Position.Z / K); set => Position = new Vector3(value.X, value.Y, -value.Z) * K; }
    Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K, -Player.GlobalPosition.Z / K);

    public override void _Ready()
    {
        Speed *= ScpcbD.Core.Difficulty.SpeedMult; // NPCSpeedChange
        var path = GamePaths.Resolve("GFX\\npcs\\106_2.b3d");
        _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
        _obj.Scale = Vector3.One * (0.25f / 2.2f) * K; // NPCs.ini scale / 2.2
        AddChild(_obj);
        if (ModelBuilder.GetData(path) is { } md) _anim = ModelAnimator.For(_obj, md);
        EyeGlow();

        // obj2: the glowing eyes seen beyond the fog (0.03-scale sprite, additive).
        _eyes = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.06f, 0.06f) * K },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\oldmaneyes.jpg")),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                DisableFog = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
            Visible = false,
        };
        AddChild(_eyes);

        _breath = new AudioStreamPlayer3D { Stream = Sfx.Get("SFX\\SCP\\106\\Breathing.ogg")?.Duplicate() as AudioStream,   /* own copy: Loop on the cached one leaked to one-shots */ MaxDistance = 8 * K, UnitSize = 3, VolumeDb = Mathf.LinearToDb(0.8f), AttenuationFilterCutoffHz = 20500 };
        if (_breath.Stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        AddChild(_breath);
        SetFrame(110);
    }

    void SetFrame(float f) { if (Mathf.Abs(Frame - f) < 0.001f && _anim?.Frame >= 0) return; Frame = f; _anim?.SetFrame(f); }

    /// <summary>AnimateNPC(n, start, quit, speed, loop).</summary>
    float _swingCd;
    static readonly bool PdLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--pdlog") >= 0;

    void Animate(float start, float quit, float speed, bool loop = true)
    {
        float t;
        if (speed > 0)
        {
            t = Mathf.Max(Mathf.Min(Frame + speed, quit), start);
            if (loop && t >= quit) t = start;
        }
        else
        {
            if (start < quit) (start, quit) = (quit, start);
            if (loop) { t = Frame + speed; if (t < quit) t = start; else if (t > start) t = quit; }
            else t = Mathf.Max(Mathf.Min(Frame + speed, start), quit);
        }
        SetFrame(t);
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth)
    {
        float diff = Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f;
        return old + diff / smooth;
    }

    bool InView(Vector3 godot) => Player.Camera.IsPositionInFrustum(godot);

    bool Visible(Vector3 aB, Vector3 bB)
    {
        var q = ScpcbD.Core.Ray.Q(new Vector3(aB.X, aB.Y, -aB.Z) * K, new Vector3(bB.X, bB.Y, -bB.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.CastClear(q);
    }

    void MoveForward(float d)
    {
        float a = Mathf.DegToRad(_yaw + 90f);
        if (Shafts.IsHeld(this)) return;
        B += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d;
    }

    /// <summary>Back under the map to wait, CB's 5-6 minutes. A trip after an NPC leaves the wait for the player as it was: it used to cut
    /// the first 12-17 minutes short (user report 2026-12-23: "106 is spawning in far too often"), and then started it over each time, so he
    /// came three times less than CB's (user report 2026-12-28).</summary>
    void GoUnder()
    {
        float left = Wait;
        State = Wait > 0 ? Mathf.Max(Wait, 70 * 20) : Rand(22000, 27000); Wait = 0;
        if (Trace106) GD.Print($"[106] back under: {left:0} was left of the wait, now {State:0}");
        B = new Vector3(0, 500, 0);
    }

    /// <summary>How much of the wait goes by in a tick. CB stops it in the rooms marked DisableDecals; ours are marked so for their floors
    /// only: it goes on there.</summary>
    float Passing() => Facility.PlayerRoom is { } r && r.Template.Name != "gatea" && (!r.Template.DisableDecals || OurOwn(r.Template.Name)) ? 1 + ScpcbD.Core.Difficulty.Aggro : 0;
    static bool OurOwn(string n) => _ours.TryGetValue(n, out var o) ? o : _ours[n] = n.StartsWith("tramhub") || ScpcbD.Sim.Map.HallRoomSpecs.Is(n) || ScpcbD.Sim.Map.StorageRoomSpecs.Is(n);
    static readonly System.Collections.Generic.Dictionary<string, bool> _ours = new();

    string RoomName => Facility.PlayerRoom?.Template.Name ?? "";

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Npc106");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer)
        {
            var t = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl);
            // never after someone it can't reach while another player is in the facility (or its own dimension)
            if (t == null || !Reachable(t))
                t = ScpcbD.Player.Players.All.Where(p => ScpcbD.Player.Players.Usable(p, true) && Reachable(p))
                    .OrderBy(p => p.GlobalPosition.DistanceSquaredTo(GlobalPosition)).FirstOrDefault() ?? t;
            _pl = t ?? _pl;
        }
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        using var __scp = NpcHuman.ScpScope();
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Npc106", __t);
    }

    void PhysicsBody(double delta)
{
        const float fps = 1f;
        if (Idle) { Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0); _eyes.Visible = false; if (_glow != null) _glow.Visible = false; if (_breath.Playing) _breath.Stop(); return; }
        if (HuntsPeople && !Reachable(Player))
        {
            // its target is in another dimension (SCP-1499's, SCP-860's forest): CB's spawn106 = False - back under the map
            // and wait there until someone is in reach (user report 2026-12-21: it walked up to the player in 1499's
            // dimension). With Gate A going it only holds still where it is, as CB's Idle did.
            if (State <= 0 && EventSystem.Current?.Find("gatea") is not { State: not 0 })
            { GoUnder(); _prey.Prey = null; CurrSpeed = 0; }
            if (Trace106 && Engine.GetPhysicsFrames() % 70 == 0) GD.Print($"[106] out of reach ({Player.Room?.Template.Name}): st={State:0} me={B.ToString("0.0")}");
            ChasesPlayer = false; PlayerDistance = 9999;
            _eyes.Visible = false; if (_glow != null) _glow.Visible = false; if (_breath.Playing) _breath.Stop();
            Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
            return;
        }
        if (Test106 >= 0 && HuntsPeople && ++_testT % 70 == 0)
        {
            if (_testT == 70) { State = Test106;}
            // --grab106: someone steps in his way as he comes up for the player
            if (_grab && State <= 0 && State > -10 && !OutForNpc && Frame > 200 && NpcHuman.All.FirstOrDefault(h => IsInstanceValid(h) && h.Autonomous && !h.IsDead) is { } g) { _grab = false; g.GlobalPosition = Player.GlobalPosition + new Vector3(0, 0.05f, 0.4f); Player.GlobalPosition += Player.GlobalBasis.Z * -7; GD.Print($"[106t] {g.Name} put in his way"); }
            GD.Print($"[106t] {_testT / 70} s: wait {State:0} kept {Wait:0} room {(RoomName == "" ? "-" : RoomName)} {(State > 0 ? "under" : OutForNpc ? "out for " + _prey.Prey?.Name : "OUT FOR THE PLAYER, " + PlayerDistance * K + " m, after " + (_prey.Prey?.Name.ToString() ?? "the player"))}");
        }
        TickStains();
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        string room = RoomName;
        bool attacking = State <= 0;
        // the nearest person, the player counted (user design 2026-12-10); and now and then, while
        // it's away, it rises under someone far from the player
        float playerDist = dist;
        NpcHuman? prey = null;
        if (!attacking && HuntsPeople && !ScpcbD.Core.WorldState.Contained106 && !ScpPrey.Off && room != "pocketdimension" && Rand(70 * AmbushEvery) == 1 && AmbushTarget() is { } amb)
        { _prey.Prey = amb; OutForNpc = true; Wait = State; if (Trace106) GD.Print($"[106] up for an NPC with {Wait:0} of the wait left"); State = 0; attacking = true; B = amb.B + new Vector3(0, -25, 0); me = B; }
        if (Ambush106 && HuntsPeople)
        {
            _ambT++;
            if (!attacking && _ambT == AmbushAt && EventSystem.Current is not null && AmbushTarget() is { } tst) { _prey.Prey = tst; OutForNpc = true; Wait = State; if (Trace106) GD.Print($"[106] up for an NPC with {Wait:0} of the wait left"); State = 0; attacking = true; B = tst.B + new Vector3(0, -25, 0); me = B; GD.Print($"[cross] 106 ambush: after {tst.Name}, {tst.GlobalPosition.DistanceTo(Player.GlobalPosition):0} m from the player"); }
            if (_ambT % 70 == 0) GD.Print($"[cross] 106 t {_ambT / 70}: state {State:0.0} player {playerDist * K:0.0} m, chases player {ChasesPlayer}, prey {_prey.Prey?.Name ?? "-"}");
        }
        if (attacking && HuntsPeople && room != "pocketdimension" && room != "gatea")
        {
            // still under the floor: whoever is nearest across the floor (it comes up under them)
            // (at the height of the one he's after: they were looked for at the player's, so anyone on another level was
            // dropped at once and he came up under the player instead; user report 2026-12-22)
            if (OutForNpc && _prey.Prey == null && _afterOf == null && After != "")
            {
                // just loaded: the same one again, if they're still about
                _prey.Prey = NpcHuman.All.FirstOrDefault(h => IsInstanceValid(h) && !h.IsDead && h.Name.ToString() == After);
                After = "";
            }
            float floorY = _prey.Prey is { } at && IsInstanceValid(at) ? at.B.Y : pl.Y;
            bool under = me.Y < floorY - 5;
            var from = under ? new Vector3(me.X, floorY, me.Z) : me;
            float pd = Player.Unhunted && !Player.InFoam ? 9999 : under ? new Vector2(me.X - pl.X, me.Z - pl.Z).Length() : playerDist;
            prey = _prey.Pick(from, _prey.Prey != null && under ? 9999 : pd, 14);
            if (prey != _afterOf) { _afterOf = prey; After = prey?.Name.ToString() ?? ""; }
            if (prey != null) { pl = prey.B + new Vector3(0, 0.3f, 0); dist = me.DistanceTo(pl); }
            else if (Player.Unhunted && !Player.InFoam)
            {   // SCP-156: he has no use for a body
                OutForNpc = false; GoUnder(); attacking = false;
            }
            else if (OutForNpc)
            {
                // the one he came up for is gone (or this is a loaded game, which doesn't know who it was): he takes the
                // player if they're close by, else he goes back under to wait, as after taking someone - never across the
                // map to the player (user report 2026-12-22: "106 would spawn in randomly on load in")
                OutForNpc = false;
                if (under || playerDist > 28) { GoUnder(); attacking = false; }
                else Wait = 0;
            }
        }

        if (!attacking) { OutForNpc = false; Wait = 0; }
        else if (OutForNpc && Wait > 1) Wait = Mathf.Max(1, Wait - Passing());   // the wait for the player goes on meanwhile

        // for the music: CB played 106's theme whenever it was out, but it hunts NPCs too now (user 2026-12-11:
        // "106's theme plays at all times ... even if he isnt near him")
        ChasesPlayer = attacking && prey == null && room != "pocketdimension";
        PlayerDistance = new Vector2(me.X - PB.X, me.Z - PB.Z).Length() + Mathf.Max(0, Mathf.Abs(me.Y - PB.Y) - 6);
        if (Trace106 && Engine.GetPhysicsFrames() % 70 == 0) GD.Print($"[106] att={attacking} st={State:0} fr={Frame:0} ps={PathStatus} pt={PathTimer:0} sp={CurrSpeed:0.000} me={me.ToString("0.0")} pl={pl.ToString("0.0")} prey={prey?.Name}");
        if (attacking)
        {
            if (me.Y < pl.Y - 20f - 0.55f)
            {
                // Rise out of the floor under the player, the corrosion spreading where it comes up.
                if (prey != null || Facility.PlayerRoom is not { Template.DisableDecals: true })
                    Decals.Spawn(GetParent(), 0, new Vector3(pl.X, prey != null ? prey.B.Y - 0.29f : 0.01f, pl.Z), 90, Rand(0, 360), 0, 0.05f, 0.8f)?.Grow(0.001f);
                Stain(new Vector3(pl.X, 0, -pl.Z) * K + Vector3.Up * ((prey != null ? prey.B.Y - 0.29f : 0.01f) * K), false);
                PrevY = pl.Y;
                SetFrame(110);
                if (room != "coffin" || prey != null) B = new Vector3(pl.X, pl.Y - 15, pl.Z);
                if (prey == null) Sfx.Play2D(this, "SFX\\SCP\\106\\Decay0.ogg"); else Sfx.Play3D(prey, "SFX\\SCP\\106\\Decay0.ogg", 14);
                me = B; dist = me.DistanceTo(pl);
            }
            if (Rand(500) == 1) Sfx.Play3D(this, $"SFX\\SCP\\106\\Corrosion{Rand(0, 2) + 1}.ogg");
            if (!_breath.Playing) _breath.Play();

            if (State > -10)
            {
                if (Frame < 259)
                {
                    B = new Vector3(me.X, PrevY - 0.15f, me.Z);
                    _yaw = Units.CurveValue(YawTo(me, pl), _yaw, 100f);
                    Animate(110, 259, 0.15f, false);
                }
                else State = -10;
            }
            else
            {
                bool visible = dist < 8 && Visible(me + new Vector3(0, 0.3f, 0), pl);
                // seen from another level (a catwalk over them): the way there, not straight at them through the air at his own height
                bool level = Mathf.Abs(pl.Y - 0.14f - me.Y) < 0.7f || PathStatus == 2 || room is "pocketdimension" or "gatea";
                if (visible)
                {
                    if (room != "gatea" && level) PathTimer = 0;
                    if (InView(GlobalPosition + Vector3.Up)) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A106);
                    if (InView(GlobalPosition + Vector3.Up) && Time.GetTicksMsec() - _lastSeen > 60000)
                    {
                        Sfx.Play2D(this, "SFX\\Horror\\Horror6.ogg");
                        _lastSeen = Time.GetTicksMsec();
                    }
                }
                else State -= fps;

                if (dist > 0.8f)
                {
                    if ((dist > 25 || room == "pocketdimension" || visible && level || PathStatus != 1) && room != "gatea")
                    {
                        if (dist > 40 || room == "pocketdimension") B += new Vector3(0, ((pl.Y - 0.14f) - me.Y) / 50f, 0);
                        CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        if (Player.KillTimer >= 0) WalkCycle(); else CurrSpeed = 0;
                        PathTimer = Mathf.Max(PathTimer - fps, 0);
                        // no route needed while it walks straight at someone it sees (CB planned one every frame then:
                        // PathTimer is zeroed while visible)
                        if (PathTimer <= 0 && !(visible && level)) { PathStatus = FindPath(pl); PathTimer = 70 * 10; }
                    }
                    else
                    {
                        if (PathTimer <= 0) { PathStatus = FindPath(pl); PathTimer = 70 * 10; CurrSpeed = 0; }
                        else
                        {
                            PathTimer = Mathf.Max(PathTimer - fps, 0);
                            if (PathStatus == 2 && prey != null)
                            {
                                // no route to someone it's after: it walks through the walls to them
                                B += new Vector3(0, ((pl.Y - 0.14f) - me.Y) / 50f, 0);
                                _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                                CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
                                WalkCycle();
                            }
                            else if (PathStatus == 2) CurrSpeed = 0;
                            else if (PathStatus == 1)
                            {
                                while (_path[PathLocation] == null)
                                {
                                    if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; break; }
                                    PathLocation++;
                                    if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; break; }
                                }
                                if (PathStatus == 1 && _path[PathLocation] is { } w)
                                {
                                    B += new Vector3(0, ((w.B.Y - 0.11f) - me.Y) / 50f, 0);
                                    float d2 = me.DistanceTo(w.B);
                                    _yaw = CurveAngle(YawTo(me, w.B), _yaw, Mathf.Min(20f, d2 * 10f));
                                    CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
                                    WalkCycle();
                                    if (d2 < 0.2f) PathLocation++;
                                }
                            }
                            else
                            {
                                if (State3 == 0) Animate(334, 494, 0.3f);
                                CurrSpeed = Units.CurveValue(0, CurrSpeed, 10);
                            }
                        }
                    }
                }
                else if (prey != null)
                {
                    // caught: pulled down through the floor
                    CurrSpeed = 0;
                    Animate(105, 110, 0.15f, false);
                    _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                    if (Mathf.CeilToInt(Frame) == 110)
                    {
                        Decals.Spawn(GetParent(), 0, new Vector3(pl.X, prey.B.Y - 0.29f, pl.Z), 90, Rand(0, 360), 0, 0.05f, 0.8f)?.Grow(0.001f);
                        Sfx.Play3D(this, "SFX\\SCP\\106\\Laugh.ogg", 14);
                        ScpPrey.Kill(prey, this, $"SFX\\SCP\\106\\Corrosion{Rand(0, 2) + 1}.ogg", "taken by 106");
                        _prey.Prey = null;
                        // back down to wait, as after taking the player; but if it was the player he came for, he isn't done
                        if (OutForNpc) GoUnder(); else { State = -11; PathTimer = 0; Frame = 284; }
                    }
                }
                else if (room != "gatea")
                {
                    CurrSpeed = dist > 0.5f ? Units.CurveValue(Speed * 2.5f, CurrSpeed, 10) : 0;
                    // one hit per swing (user 2026-12-20: in the pocket dimension under god mode the swing held on its last
                    // frame and re-hit every tick - the hit sounds looped and it never got anywhere): a swing that didn't
                    // finish them winds up again after a pause
                    // (told by the pause alone: coming from the walk, frames 284-333, Animate lands on 110 at once as in CB,
                    // and asking for a frame below 110 first meant he never caught anyone; user 2026-12-22)
                    if (_swingCd > 0 && (_swingCd -= fps) <= 0) Frame = 105;
                    Animate(105, 110, 0.15f, false);
                    if (Player.KillTimer >= 0 && Player.FallTimer >= 0)
                    {
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        if (Mathf.CeilToInt(Frame) == 110 && _swingCd <= 0)
                        {
                            _swingCd = 70 * 2;
                            if (PdLog) GD.Print($"[106] swing hits in {room}");
                            Sfx.Play2D(this, "SFX\\Character\\D9341\\Damage2.ogg");
                            Sfx.Play2D(this, "SFX\\Horror\\Horror5.ogg");
                            if (room == "pocketdimension")
                                Player.KillAs(DeathKind.Sink, GlobalPosition, "Subject D-9341. Body partially decomposed by what is assumed to be SCP-106's \"corrosion\" effect. Body disposed of via incineration.");
                            else
                            {
                                Sfx.Play2D(this, "SFX\\SCP\\106\\Laugh.ogg");
                                Player.Fall();
                            }
                        }
                    }
                }
            }

            MoveForward(CurrSpeed * fps * Barrier(dist, room, prey == null));

            if (State <= Rand(-3500, -3000) && !InView(GlobalPosition + Vector3.Up) && dist > 5)
            {
                GoUnder();
            }
            if (Player.FallTimer < -250f)
            {
                OnCatch?.Invoke(); // MoveToPocketDimension
                State = 250;
            }
            if (prey == null && Reload == 0 && dist > 10 && room != "pocketdimension" && room != "gatea" && State < -5 && !InView(GlobalPosition + Vector3.Up))
            {
                // Pick 5 units behind the player; appear there, facing them, 2 units further back.
                var back = Player.GlobalBasis.Z.Normalized();
                var from = Player.GlobalPosition;
                var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(from, from + back * 5 * K, 1 | DoorNode.DoorLayer));
                if (hit.Count > 0)
                {
                    var hp = (Vector3)hit["position"];
                    B = new Vector3(hp.X / K, hp.Y / K, -hp.Z / K);
                    _yaw = YawTo(B, pl);
                    MoveForward(-2);
                    Sfx.Play3D(this, "SFX\\SCP\\106\\Laugh.ogg");
                    Sfx.Play3D(this, $"SFX\\SCP\\106\\WallDecay{Rand(0, 2) + 1}.ogg");
                    PathTimer = 0;
                    Reload = 70 * 10f / (ScpcbD.Core.Difficulty.Other + 1);
                }
            }
            Reload = Mathf.Max(0, Reload - fps);
        }
        else
        {
            // Idling under the map.
            if (_breath.Playing) _breath.Stop();
            CurrSpeed = 0;
            B += new Vector3(0, ((pl.Y - 30) - me.Y) / 200f, 0);
            Frame = 110;
            State -= Passing();
        }

        // obj follows the collider (0.15 lower), turned to its yaw; the eyes sit at its head.
        _obj.Position = new Vector3(0, -0.15f * K, 0);
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
        // RotateEntity obj2, yaw-180; MoveEntity obj2, 0, 8.6*0.11, -1.5*0.11 => 0.165 ahead of the head.
        _eyes.Position = _obj.Position + new Vector3(0, 8.6f * 0.11f * K, -1.5f * 0.11f * K);
        GlowFollow();
        float fogFar = 6f * 1.5f; // CameraFogFar * LightVolume (approx.)
        if (!attacking || room == "pocketdimension" || room == "gatea" || dist < fogFar * 0.6f) _eyes.Visible = false;
        else
        {
            _eyes.Visible = true;
            ((StandardMaterial3D)_eyes.MaterialOverride).AlbedoColor = new Color(1, 1, 1, Mathf.Min(dist - fogFar * 0.6f, 1f));
        }
    }

    /// <summary>Whether 106 can get to this player: anywhere in the facility or in its own pocket dimension, never in
    /// another dimension - SCP-1499's, or SCP-860's forest while it's open (CB's spawn106 rule, per player in co-op).</summary>
    public static bool Reachable(ScpcbD.Player.PlayerController? p)
    {
        if (p == null) return true;
        string rn = p.Room?.Template.Name ?? "";
        if (rn == "dimension1499") return false;
        if (rn == "room860" && EventSystem.Current?.Find("room860") is { State: 1 }) return false;
        return true;
    }

    // ---- lead, heavy doors and what he leaves behind (user 2026-12-22)

    readonly PhysicsRayQueryParameters3D _wallQ = new() { CollisionMask = 1 | DoorNode.DoorLayer, HitFromInside = true };
    float _inWall, _wallScan, _clearT; bool _dragged, _through;
    /// <summary>The speed he keeps: next to none for a few seconds while he goes through a containment room's lead-lined
    /// wall or a heavy door; ordinary walls and doors don't hold him at all, as in CB. Where he comes out, a stain.</summary>
    float Barrier(float dist, string room, bool player)
    {
        if (room == "pocketdimension" || room == "gatea" || CurrSpeed < 0.001f || !HuntsPeople) return 1;
        if ((_wallScan -= 1) <= 0)
        {
            _wallScan = 4;
            float a = Mathf.DegToRad(_yaw + 90f); var fwd = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
            var at = GlobalPosition + Vector3.Up * 0.5f;
            // (its own query: Ray.Q's is shared by the whole game)
            _wallQ.From = at - fwd * 0.3f; _wallQ.To = at + fwd * 0.35f;
            using var hit = GetWorld3D().DirectSpaceState.IntersectRay(_wallQ);
            bool was = _through;
            _through = hit.Count > 0;
            _dragged = _through && (GodotObject)hit["collider"] is Node n && Heavy(n);
            if (_through && !was && Trace106) GD.Print($"[106] into {((Node)(GodotObject)hit["collider"]).GetPath()} heavy {_dragged}");
            if (_through && !was && _clearT <= 0) Sfx.Play3D(this, $"SFX\\SCP\\106\\WallDecay{Rand(1, 3)}.ogg", 10);
            if (_through) _clearT = 40;
            else if (was) Stain(GlobalPosition, true);
        }
        if (_clearT > 0 && !_through) { _clearT -= 1; if (_clearT <= 0) _inWall = 0; }
        if (!_dragged) return 1;
        if (_inWall == 0 && Trace106) GD.Print("[106] held up by lead");
        return (_inWall += 1) < 70 * 4 ? 0.12f : 1;   // never more than four seconds
    }

    /// <summary>A big or heavy containment door, or the lead-lined shell of an annex containment room.</summary>
    static bool Heavy(Node n)
    {
        for (Node? p = n; p != null; p = p.GetParent())
        {
            if (p is DoorNode d) return d.Data.Kind is 1 or 2 || ScpcbD.Annex.Annex.Current?.Modules.Exists(m => m.Entrance == d) == true;
            if (p is ScpcbD.Annex.Annex) return true;
        }
        return false;
    }

    static readonly System.Collections.Generic.List<(Vector3 at, ulong until)> _stains = new();
    public static int Stains => _stains.Count;
    public static void ClearStains() => _stains.Clear();
    /// <summary>Corrosion he leaves on the floor for a few minutes: it slows whoever steps in it and tells him where they are.</summary>
    void Stain(Vector3 g, bool decal)
    {
        var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(g + Vector3.Up * 0.6f, g + Vector3.Down * 1.5f, 1));
        if (hit.Count > 0) g.Y = ((Vector3)hit["position"]).Y;
        foreach (var s in _stains) if (s.at.DistanceTo(g) < 0.8f) return;
        if (_stains.Count >= 24) _stains.RemoveAt(0);
        _stains.Add((g, Time.GetTicksMsec() + 180000));
        if (decal) Decals.Spawn(GetParent(), 0, new Vector3(g.X, g.Y + 0.02f, -g.Z) / K, 90, Rand(0, 360), 0, 0.05f, 0.8f)?.Grow(0.002f, 0.5f);
        if (Trace106) GD.Print($"[106] stain at {g:0.0}");
    }

    public void TestStain(Vector3 g) => Stain(g, true);
    float _feltT;
    void TickStains()
    {
        if (_stains.Count == 0 || !HuntsPeople) return;
        _feltT -= 1;
        ulong now = Time.GetTicksMsec();
        _stains.RemoveAll(s => now > s.until);
        foreach (var p in ScpcbD.Player.Players.All)
        {
            if (!IsInstanceValid(p) || p.KillTimer < 0) continue;
            var feet = p.GlobalPosition + Vector3.Down * 0.66f;
            if (!_stains.Exists(s => Mathf.Abs(s.at.Y - feet.Y) < 0.8f && new Vector2(s.at.X - feet.X, s.at.Z - feet.Z).Length() < 0.75f)) continue;
            using var _ = ScpcbD.Player.Players.FocusOn(p);
            ScpcbD.Annex.AnnexEffects.SpeedThisTick(0.55f);
            if (State > 0) State = Mathf.Max(1, State - 30);           // waiting below: he'll be up that much sooner
            if (_feltT > 0) continue;
            _feltT = 70 * 8;
            Sfx.Play3D(p, $"SFX\\SCP\\106\\Decay{Rand(1, 3)}.ogg", 8, 0.6f);
            ScpcbD.Core.Messages.Show("The floor is soft here, and holds on to your shoes. Something knows you're standing in it.", 70 * 5);
            if (State <= 0) { _pl = p; PathTimer = 0; State = Mathf.Max(State, -500); }   // out already: straight here
            if (Trace106) GD.Print($"[106] felt player {p.Slot}, state {State:0}");
        }
        if (Engine.GetPhysicsFrames() % 20 != 0) return;
        foreach (var h in NpcHuman.All)
            if (IsInstanceValid(h) && !h.IsDead && _stains.Exists(s => s.at.DistanceTo(h.GlobalPosition + Vector3.Down * 0.64f) < 0.75f))
            {
                // (only when he's out already: it ran his wait down too, and with the wait over he comes up under the
                // player, so people walking through his stains kept bringing him back; user report 2026-12-23)
                h.Stamina = 0;
                if (State <= 0 && _prey.Prey == null && !ChasesPlayer) _prey.Prey = h;
            }
    }

    readonly ScpPrey _prey = new("106");
    static readonly bool Trace106 = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--trace106") >= 0;
    /// <summary>Goes after NPCs too (false for scripted copies, like SCP-011's vision).</summary>
    public bool HuntsPeople = true;
    /// <summary>On average, minutes between 106 rising under someone away from the player.</summary>
    const int AmbushEvery = 60 * 3;
    static readonly bool Ambush106 = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--ambush106"));
    /// <summary>--ambush106=N: the tick he's sent after someone (default 780; the save is at 840, and he's saved with -1).</summary>
    static readonly int AmbushAt = int.Parse(System.Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--ambush106="))?[12..] ?? "780");
    bool _grab = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--grab106") >= 0; int _ambT, _testT;
    /// <summary>--wait106=N: his wait set to N ticks a second in, and a line a second on what he's up to.</summary>
    static readonly int Test106 = int.Parse(System.Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--wait106="))?[10..] ?? "-1");
    /// <summary>Someone of the population well away from the player, where 106 can rise.</summary>
    NpcHuman? AmbushTarget()
    {
        if (Player.KillTimer < 0) return null;
        NpcHuman? pick = null; int n = 0;
        foreach (var h in NpcHuman.All)
        {
            if (!IsInstanceValid(h) || h.IsDead || !h.Autonomous || !ScpcbD.World.VisualStreamer.VisibleInTree(h) || h.GlobalPosition.Y < -20 || h.GlobalPosition.Y > 60) continue;
            if (h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 40) continue;
            if (Rng.Next(++n) == 0) pick = h;
        }
        if (pick != null && (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--preylog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--learnlog") >= 0)) GD.Print($"[PREY] SCP-106 rises under {pick.Name} ({pick.Role}), far from the player");
        return pick;
    }

    void WalkCycle()
    {
        float prev = Frame;
        Animate(284, 333, CurrSpeed * 43);
        if ((prev <= 286 && Frame > 286) || (prev <= 311 && Frame > 311))
            Sfx.Play3D(this, $"SFX\\Step\\StepPD{Rand(0, 2) + 1}.ogg", 6f, Rnd(0.8f, 1f));
    }

    int FindPath(Vector3 targetB)
    {
        PathLocation = 0;
        var graph = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState);
        return graph.FindPath(B, targetB, _path, (a, b) => Visible(a, b), lifts: true);
    }
}
