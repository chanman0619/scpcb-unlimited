using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-173, ported from UpdateNPCs (NPCs.bb, Case NPCtype173). Rates are per 70 Hz tick in
/// Blitz units.
///  - It moves only while the player can't see it: eyes shut (BlinkTimer between -16 and -6)
///    or its model outside the camera's view (EntityInView: a frustum test, walls don't hide it).
///  - Far away (&gt; 50 units) it jumps to a waypoint 15-25 units from the player on each axis;
///    at 12-50 units it hops waypoint to waypoint toward the player (TeleportCloser); closer
///    than 12 it chases at 0.38 units/tick, opens plain doors, and snaps the player's neck
///    inside 0.65 units.
///  - Stone-drag loop at the speed it moved, rattles and horror stings when it's close and seen.
/// </summary>
public partial class Npc173 : CharacterBody3D
{
    public Npc173() => ScpNodes.Add(this);
    const float K = Units.BlitzToMeters;

    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;
    public Facility Facility = null!;

    public float Speed = 0.38f; // NPCs.ini speed 38 / 100
    public float State, State3, Idle, IdleTimer, DropSpeed, LastDist;
    /// <summary>n\Target: the MTF leader carrying the box (Idle = 2); IsDead once back in its chamber.</summary>
    public Node3D? Target;
    public bool IsDead;
    public float PrevX => _prevX;
    public float PrevZ => _prevZ;
    Node3D? _box;
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;
    public float EnemyX, EnemyY, EnemyZ;
    float _prevX, _prevZ;
    ulong _lastSeen;
    /// <summary>CB yaw in degrees (Blitz convention, same sign as Godot rotation_y).</summary>
    float _yaw;

    Node3D _obj = null!;
    readonly List<Vector3> _boxCorners = new();
    Aabb _box3;
    AudioStreamPlayer3D _drag = null!;
    float _winX, _winZ, _winT, _winTicks, _winVol;
    static readonly bool DragLog = System.Environment.GetEnvironmentVariable("DRAG173") == "1";   // the drag's movement window
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b = 0) => a + (float)Rng.NextDouble() * (b - a);

    /// <summary>EntityTexture(Curr173\obj, ...): e.g. SCP-970's GFX\npcs\173h.pt (a JPEG despite the name).</summary>
    public void SetTexture(string cbPath)
    {
        var bytes = System.IO.File.ReadAllBytes(GamePaths.Resolve(cbPath));
        var img = new Image();
        if (img.LoadJpgFromBuffer(bytes) != Error.Ok && img.LoadPngFromBuffer(bytes) != Error.Ok) return;
        img.GenerateMipmaps();
        var mat = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img) };
        void Visit(Node n) { if (n is MeshInstance3D mi) mi.MaterialOverride = mat; foreach (var c in n.GetChildren()) Visit(c); }
        Visit(_obj);
    }

    public override void _Ready()
    {
        Speed *= ScpcbD.Core.Difficulty.SpeedMult; // NPCSpeedChange
        // EntityRadius 0.23, 0.32 (ellipsoid) -> capsule
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.23f * K, Height = 0.64f * K } });
        CollisionLayer = 8; // NPCs
        CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);

        _obj = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\npcs\\173_2.b3d")) ?? new Node3D();
        var box = MeshAabb(_obj);
        _box3 = box;
        float scale = 0.35f / Mathf.Max(box.Size.Z, 0.0001f); // scale / MeshDepth
        _obj.Scale = Vector3.One * scale * K;
        AddChild(_obj);
        _obj.Position = new Vector3(0, -0.32f * K, 0);
        _obj.Rotation = new Vector3(0, Mathf.Pi, 0); // RotateEntity obj, 0, yaw - 180, 0
        for (int i = 0; i < 8; i++)
            _boxCorners.Add(new Vector3((i & 1) == 0 ? box.Position.X : box.End.X, (i & 2) == 0 ? box.Position.Y : box.End.Y, (i & 4) == 0 ? box.Position.Z : box.End.Z));
        _boxCorners.Add(box.GetCenter());

        // obj2: the containment box (173box.b3d at RoomScale), shown while boxed
        _box = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\173box.b3d"));
        if (_box != null) { _box.Scale = Vector3.One * (8f / 2048f) * K; _box.Rotation = new Vector3(0, Mathf.Pi, 0); _box.Visible = false; AddChild(_box); }

        _drag = new AudioStreamPlayer3D
        {
            // its own copy: setting Loop on the cached stream made every one-shot StoneDrag in the game loop
            // forever (the room2closets scare attaches two to 173: the grating looped while it stood still,
            // user reports 2026-12-10/11)
            Stream = Sfx.Get("SFX\\SCP\\173\\StoneDrag.ogg")?.Duplicate() as AudioStream,
            MaxDistance = 10f * K, UnitSize = 3f, AttenuationFilterCutoffHz = 20500f, VolumeDb = -80,
        };
        if (_drag.Stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        AddChild(_drag);
    }

    public static Aabb MeshAabb(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box : new Aabb(-Vector3.One / 2, Vector3.One);
    }

    Vector3 B => GlobalPosition / K * new Vector3(1, 1, -1);      // Blitz position of the collider
    Vector3 PB => Player.GlobalPosition / K * new Vector3(1, 1, -1);

    void SetBlitzPos(Vector3 b)
    {
        GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K;
    }

    /// <summary>PositionEntity(Curr173\Collider, x, y, z) + ResetEntity, in Blitz units.</summary>
    public void PlaceAt(Vector3 blitz) { SetBlitzPos(blitz); DropSpeed = 0; Velocity = Vector3.Zero; }

    public bool ModelInView() => InView();
    readonly ScpPrey _prey = new("173");
    /// <summary>A clear line from it to a point (Godot metres).</summary>
    bool VisibleTo(Vector3 g) => GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(GlobalPosition, g, 1 | DoorNode.DoorLayer));
    /// <summary>Someone other than the player is watching it (SCP annex: a collared puppet holding a stare).</summary>
    public static System.Func<Npc173, bool>? WatchedByOthers;
    /// <summary>HideEntity/ShowEntity Curr173\obj.</summary>
    public bool ModelVisible { get => _obj.Visible; set => _obj.Visible = value; }
    public float Yaw { get => _yaw; set => _yaw = value; }

    /// <summary>EntityInView(obj, camera): any corner of the model's box inside the view frustum.</summary>
    bool InView()
    {
        var cam = Player.Camera;
        foreach (var c in _boxCorners)
            if (cam.IsPositionInFrustum(_obj.GlobalTransform * c)) return true;
        return false;
    }

    /// <summary>
    /// The player is looking at it (user rule 2026-12-18: "if he is in player view he should never move"): eyes open,
    /// some of the model on screen, and a clear line from the player's eye to its head, chest or feet. CB's
    /// feet-to-feet EntityVisible ray was blocked by floors/props while the player stared at it, and with a Class-D
    /// near it (prey) that let it creep forward and kill a watching player (173.log, 2026-12-17/18).
    /// </summary>
    public bool PlayerSees()
    {
        if (!ScpcbD.Player.Players.Multi) return SeenBy();
        // co-op: frozen while any living player has it in sight (each player's eye checked in turn)
        ulong fr = Engine.GetPhysicsFrames();
        if (fr == _anyFrame) return _anySeen;
        var keep = _pl; bool any = false;
        foreach (var p in ScpcbD.Player.Players.All)
        {
            if (!IsInstanceValid(p) || p.KillTimer < 0) continue;
            _pl = p; _eyeFrame = ulong.MaxValue;
            if (SeenBy()) { any = true; break; }
        }
        _pl = keep; _eyeFrame = ulong.MaxValue;
        _anyFrame = fr; _anySeen = any;
        return any;
    }
    ulong _anyFrame = ulong.MaxValue; bool _anySeen;

    /// <summary>The focused player (<see cref="Player"/>) is looking at it.</summary>
    bool SeenBy()
    {
        if (!Player.Huntable || !ModelVisible) return false;
        float bt = Player.BlinkTimer;
        if (bt >= -16 && bt <= -6) return false;   // eyes shut
        if (!InView()) return false;
        // asked a few times a tick (the hold, the peripheral scare, the kill check): the rays once per physics frame
        ulong f = Engine.GetPhysicsFrames();
        if (f != _eyeFrame) { _eyeFrame = f; _eyeSeen = EyeLine(); }
        return _eyeSeen;
    }
    ulong _eyeFrame = ulong.MaxValue; bool _eyeSeen;

    /// <summary>Test: the old check (the middle column only) against the whole-body one, for --173corner.</summary>
    public (bool inView, bool old, bool now) SightTest()
    {
        if (!InView()) return (false, false, false);
        var eye = Player.Camera.GlobalPosition; var space = GetWorld3D().DirectSpaceState; var box = _box3; var t = _obj.GlobalTransform; var c = box.GetCenter();
        bool old = false;
        foreach (var local in new[] { new Vector3(c.X, box.End.Y * 0.92f + box.Position.Y * 0.08f, c.Z), c, new Vector3(c.X, box.Position.Y + box.Size.Y * 0.1f, c.Z) })
            if (space.CastClear(ScpcbD.Core.Ray.Q(eye, t * local, 1 | DoorNode.DoorLayer))) { old = true; break; }
        return (true, old, EyeLine());
    }

    /// <summary>A clear line from the player's eye to any part of it on screen (map and doors only).</summary>
    bool EyeLine()
    {
        var eye = Player.Camera.GlobalPosition;
        var space = GetWorld3D().DirectSpaceState;
        var cam = Player.Camera;
        var t = _obj.GlobalTransform;
        // its outline as the camera sees it (user 2026-12-19: "if i can see even a sliver of him he should not be able to
        // move" - past a door's edge or a corner): the model's box turned to face the eye, sampled out to its very edges.
        // Points inside the box alone (a 5x5x3 grid) missed thin slivers.
        var right = cam.GlobalBasis.X; right.Y = 0;
        right = right.LengthSquared() < 1e-6f ? Vector3.Right : right.Normalized();
        float lo = float.MaxValue, hi = float.MinValue, yLo = float.MaxValue, yHi = float.MinValue;
        var mid = t * _box3.GetCenter();
        for (int i = 0; i < 8; i++)
        {
            var w = t * _boxCorners[i];
            float u = (w - mid).Dot(right);
            lo = Mathf.Min(lo, u); hi = Mathf.Max(hi, u); yLo = Mathf.Min(yLo, w.Y); yHi = Mathf.Max(yHi, w.Y);
        }
        // first the body's inside (5 heights x 5 across x 3 deep: what showed past a corner before), then the outline
        // at its front and at its middle, out to the very edges
        var box = _box3; var c = box.GetCenter();
        float[] ys = { 0.92f, 0.5f, 0.1f, 0.72f, 0.3f };
        float[] us = { 0.5f, 0.1f, 0.9f, 0.3f, 0.7f };
        float[] ds = { 0.5f, 0.1f, 0.9f };
        foreach (float fy in ys)
            foreach (float fx in us)
                foreach (float fz in ds)
                {
                    var local = new Vector3(box.Position.X + box.Size.X * fx, box.Position.Y + box.Size.Y * fy, box.Position.Z + box.Size.Z * fz);
                    if (local.DistanceTo(new Vector3(c.X, local.Y, c.Z)) > 0.01f && !cam.IsPositionInFrustum(t * local)) continue;
                    if (space.CastClear(ScpcbD.Core.Ray.Q(eye, t * local, 1 | DoorNode.DoorLayer))) return true;
                }
        var fwd = mid - eye; fwd.Y = 0;
        fwd = fwd.LengthSquared() < 1e-6f ? -cam.GlobalBasis.Z : fwd.Normalized();
        float near = 0;
        for (int i = 0; i < 8; i++) near = Mathf.Min(near, (t * _boxCorners[i] - mid).Dot(fwd));
        float[] cols = { 0.02f, 0.98f, 0.1f, 0.9f, 0.2f, 0.8f, 0.35f, 0.65f, 0.5f };
        float[] rows = { 0.85f, 0.5f, 0.15f, 0.97f, 0.7f, 0.3f, 0.04f };
        foreach (float depth in new[] { near * 0.9f, 0f })
            foreach (float fu in cols)
                foreach (float fv in rows)
                {
                    var p = mid + fwd * depth + right * Mathf.Lerp(lo, hi, fu);
                    p.Y = Mathf.Lerp(yLo, yHi, fv);
                    if (!cam.IsPositionInFrustum(p)) continue;
                    if (space.CastClear(ScpcbD.Core.Ray.Q(eye, p, 1 | DoorNode.DoorLayer))) return true;
                }
        return false;
    }

    /// <summary>Seen a moment ago: it stays put a quarter second after the last sight (unless the player blinks), so it
    /// can't dash off the instant a corner or a door's edge cuts it out of view (user 2026-12-19).</summary>
    ulong _seenMs;
    const float CornerSpeed = 0.55f;
    const ulong SeenHoldMs = 250;

    // peripheral sighting: close by, just past the edge of the view (user 2026-12-18: a scare; user 2026-12-27: "he should
    // not be able to kill right away but only scare and kill after 3 seconds")
    const float EdgeGrace = 3, EdgeWidth = 45;
    float _clock, _edgeFrom = -99, _edgeLast = -99, _edgeSting = -99;
    PlayerController? _edgeWho;
    /// <summary>Noticed out of the corner of the eye less than three seconds ago: it may come close, not kill. (A blink
    /// or a turn of the head in that time doesn't end it.)</summary>
    public string Branch => _branch;
    public bool EdgeHeld => ReferenceEquals(_edgeWho, Player) && _clock - _edgeFrom < EdgeGrace;
    void PeripheralScare(float playerDist)
    {
        if (playerDist > 4.5f || Player.KillTimer < 0 || !ModelVisible || PlayerSees()) return;
        float bt = Player.BlinkTimer; if (bt >= -16 && bt <= -6) return;   // eyes shut: nothing's noticed
        var cam = Player.Camera; var to = (_obj.GlobalPosition + new Vector3(0, 0.8f, 0) - cam.GlobalPosition).Normalized();
        float ang = Mathf.RadToDeg((-cam.GlobalBasis.Z).AngleTo(to));
        float half = Mathf.RadToDeg(Mathf.Atan(Mathf.Tan(Mathf.DegToRad(cam.Fov * 0.5f)) * Mathf.Max(1f, cam.GetViewport().GetVisibleRect().Size.Aspect())));   // to the side edge of the picture
        if (ang > half + EdgeWidth || !Visible()) return;
        // a new sighting, if it hasn't been in the corner of the eye for a second (or not of this player's)
        if (!ReferenceEquals(_edgeWho, Player) || _clock - _edgeLast > 1)
        {
            _edgeWho = Player; _edgeFrom = _clock;
            LogLine($"t={Time.GetTicksMsec() / 1000.0:0.0} PERIPHERAL sighting dist {playerDist:0.00} angle {ang:0}");
            if (_clock - _edgeSting > 8)
            {
                _edgeSting = _clock;
                Sfx.Play2D(this, $"SFX\\Horror\\Horror{new[] { 1, 2, 9, 10, 14 }[Rand(5) - 1]}.ogg");
                Player.CameraShake = Mathf.Max(Player.CameraShake, 2.5f);
            }
        }
        _edgeLast = _clock;
    }

    /// <summary>EntityVisible(collider, player collider): nothing on the map layer in between.</summary>
    bool Visible()
    {
        var q = ScpcbD.Core.Ray.Q(GlobalPosition, Player.GlobalPosition, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.CastClear(q);
    }

    /// <summary>Debug: what blocks 173's line of sight to the player, or "" when clear.</summary>
    public string SightBlocker()
    {
        var q = ScpcbD.Core.Ray.Q(GlobalPosition, Player.GlobalPosition, 1 | DoorNode.DoorLayer);
        using var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        return hit.Count == 0 ? "" : ((Node)(GodotObject)hit["collider"]).GetPath() + " @" + ((Vector3)hit["position"] / K).ToString("0.00");
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Npc173");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer) _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl;
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        using var __scp = NpcHuman.ScpScope();
        if (IsDead && CollisionLayer != 0) CollisionLayer = 0; // CB EntityType HIT_DEAD: only the map
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        TickStain();
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Npc173", __t);
    }

    // the reddish brown it leaves where it stands (user 2026-12-22)
    Vector3 _stoodAt; float _stoodT;
    readonly List<Vector3> _stained = new();
    public string TestStood => $"{GlobalPosition:0.00} still {_stoodT:0} stains {_stained.Count} caged {Caged} processing {IsPhysicsProcessing()} {ProcessMode} in tree paused {GetTree().Paused}";
    public static float StainAfter = 70 * 25;
    void TickStain()
    {
        if (GlobalPosition.DistanceTo(_stoodAt) > 0.25f) { _stoodAt = GlobalPosition; _stoodT = 0; return; }
        if (Caged || !ModelVisible || _stoodT < 0 || (_stoodT += 1) < StainAfter) return;
        _stoodT = -1;   // once a stop
        if (_stained.Exists(s => s.DistanceTo(_stoodAt) < 1f)) return;
        _stained.Add(_stoodAt); if (_stained.Count > 40) _stained.RemoveAt(0);
        var d = Decals.SpawnOnFloor(this, 3, GlobalPosition, 0.06f, 0.92f);
        if (d == null) return;
        if (d.MaterialOverride is StandardMaterial3D m) m.AlbedoColor = new Color(0.62f, 0.36f, 0.2f, 0.92f);
        d.Grow(0.00025f, 0.32f);
        LogLine($"t={Time.GetTicksMsec() / 1000.0:0.0} STAIN at {GlobalPosition:0.0}");
    }

    /// <summary>Ticks it has been in its cage with nobody of Nine-Tailed Fox near and nobody watching.</summary>
    public float CageLoose;
    /// <summary>How near (Blitz units; a room) a living NTF unit keeps the cage guarded, and how long the cage holds.</summary>
    const float CageGuard = 8, CageHolds = 70 * 3;

    /// <summary>User 2026-12-22: "if no ntf are alive around a captured 173 let 173 able to break out of his containment
    /// cage if unwatched". While one is, it has the cage: the unit that boxed it may be dead (or not known, after a load).</summary>
    void CageTick()
    {
        var me = B; NpcMtf? guard = null; float best = CageGuard;
        foreach (var m in NpcMtf.All)
        {
            if (!IsInstanceValid(m) || m.IsDead) continue;
            float d = m.B.DistanceTo(me);
            if (d < best) { best = d; guard = m; }
        }
        bool carried = Target is NpcMtf t && IsInstanceValid(t) && !t.IsDead;
        // site security can have it too (user 2026-12-31): the guard carrying it, or any left near the box
        if (!carried && guard == null)
        {
            NpcHuman? g = Target is NpcHuman c && IsInstanceValid(c) && !c.Down ? c : null;
            if (g == null) { float gb = CageGuard * 2; foreach (var h in NpcHuman.All) if (IsInstanceValid(h) && h.Role == HumanRole.Guard && h.Autonomous && !h.Down && h.Chamber == null && h.GlobalPosition.DistanceTo(GlobalPosition) is var gd && gd < gb) { gb = gd; g = h; } }
            if (g != null) { CageLoose = 0; if (g.TakesCage(this)) Target = g; return; }
        }
        if (guard != null || carried)
        {
            CageLoose = 0;
            if (!carried) Target = guard!.Leader is { } l && IsInstanceValid(l) && !l.IsDead ? l : guard;
            return;
        }
        Target = null;
        if (PlayerSees() || WatchedByOthers?.Invoke(this) == true || NpcHuman.Watching(this)) return;
        float was = CageLoose; CageLoose += 1;
        if ((int)(was / 70) != (int)(CageLoose / 70) && CageLoose < CageHolds) Sfx.Play3D(this, $"SFX\\SCP\\173\\Rattle{Rand(1, 3)}.ogg");
        if (CageLoose < CageHolds) return;
        CageLoose = 0; Idle = 0; IdleTimer = 0; IsDead = false;
        EnemyX = EnemyY = EnemyZ = 0;
        Sfx.Play3D(this, "SFX\\Door\\DoorOpen173.ogg", 15);
        LogLine($"t={Time.GetTicksMsec() / 1000.0:0.0} BROKE OUT of the cage");
    }

    /// <summary>In its containment cage (co-op: told to the joined players, whose puppet runs none of this).</summary>
    public bool Caged => Idle == 2;
    /// <summary>A joined player's machine: the cage round it or not, as the host says.</summary>
    public void ShowCage(bool on)
    {
        if (_box == null) return;
        _box.Visible = on;
        if (on) _box.Position = _obj.Position + Vector3.Down * 0.1f * K;
    }
    public bool CageShown => _box is { Visible: true };

    void PhysicsBody(double delta)
{
        const float fps = 1f;
        if (Idle == 3) return;
        _clock += (float)delta;
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        // the nearest person, the player counted (user design 2026-12-10)
        float playerDist = Player.Unhunted ? 9999 : dist;
        var prey = Idle == 0 ? _prey.Pick(me, playerDist, 12) : null;
        if (prey == null && Player.Unhunted && Idle != 2) { _branch = "body"; if (_drag.Playing) _drag.Stop(); return; }   // SCP-156: a dead man, and nobody else about
        if (prey != null) { pl = prey.B; dist = me.DistanceTo(pl); }
        _branch = Idle == 0 ? "?" : Idle == 2 ? "boxed" : "idle"; _logSees = false; _logCanMove = false;
        State3 = 1;
        Vector3 move = Vector3.Zero; // Blitz units this tick

        if (Idle != 0 && _drag.Playing)
        {
            // idle (an event holding it, after a kill, boxed): the drag fades out instead of looping on
            State = Mathf.Max(0, State - fps / 20f);
            _drag.VolumeDb = Mathf.LinearToDb(Mathf.Max(State, 0.0001f));
            if (State <= 0) _drag.Stop();
        }
        if (Idle < 2)
        {
            if (IdleTimer > 0.1f) { Idle = 1; IdleTimer = Mathf.Max(IdleTimer - fps, 0.1f); }
            else if (IdleTimer == 0.1f) { Idle = 0; IdleTimer = 0; }

            if (Idle == 0)
            {
                bool temp = false, canMove = true;
                float soundVol = 0;
                if (dist < 15)
                {
                    if (dist < 10 && (prey == null ? Visible() : VisibleTo(prey.GlobalPosition))) { temp = true; EnemyX = pl.X; EnemyY = pl.Y; EnemyZ = pl.Z; }
                    // the grating follows real movement: pressed against a door or wall the collider still
                    // jitters a little every tick, which kept the drag looping (user report 2026-12-10)
                    // ...and pressed against a wall while chasing, it jitters back and forth by more than that, so
                    // the drag looped while it stood still (user report 2026-12-11, 173.log 18:19:03): judge the
                    // NET movement over a quarter second instead, where the jitter cancels out
                    float moved = new Vector2(me.X - _prevX, me.Z - _prevZ).Length();
                    if (moved > 2f) { _winX = me.X; _winZ = me.Z; _winT = 0; _winTicks = 0; _winVol = 0; }   // a teleport
                    _winT += (float)GetPhysicsProcessDeltaTime(); _winTicks += fps;
                    if (_winT >= 0.25f)
                    {
                        float net = new Vector2(me.X - _winX, me.Z - _winZ).Length() / Mathf.Max(_winTicks, 0.001f);   // per tick
                        _winVol = net < 0.03f ? 0 : Mathf.Clamp(net * 2.5f, 0, 1);
                        _winX = me.X; _winZ = me.Z; _winT = 0; _winTicks = 0;
                    }
                    soundVol = _winVol;
                    _drag.VolumeDb = Mathf.LinearToDb(Mathf.Max(State, 0.0001f));
                    if (!_drag.Playing) _drag.Play();
                    _prevX = me.X; _prevZ = me.Z;
                }
                else if (_drag.Playing) _drag.Stop();
                // the player looking at it holds it, whoever it's after and however far (it never moves in view)
                if (playerDist < CbAtmosphere.HideDistance * 1.5f && PlayerSees()) { canMove = false; _branch = "seen"; _seenMs = Time.GetTicksMsec(); }
                else if (_seenMs != 0 && Time.GetTicksMsec() - _seenMs < SeenHoldMs && !(Player.BlinkTimer >= -16 && Player.BlinkTimer <= -6)) { canMove = false; _branch = "seen-hold"; }
                if (playerDist < 6f) PeripheralScare(playerDist);
                if (canMove && WatchedByOthers?.Invoke(this) == true) { canMove = false; _branch = "watched-by-puppet"; }
                // anyone looking at it holds it too (NPCs who know it stare it down on purpose)
                if (canMove && (dist < 15 || playerDist < 15) && NpcHuman.Watching(this)) { canMove = false; _branch = "watched-by-npc"; }
                _logSees = temp; _logCanMove = canMove;
                if (DragLog && Engine.GetPhysicsFrames() % 10 == 0) GD.Print($"drag173 f{Engine.GetPhysicsFrames()} cachedLoop={(Sfx.Get("SFX\\SCP\\173\\StoneDrag.ogg") as AudioStreamOggVorbis)?.Loop} ownLoop={(_drag.Stream as AudioStreamOggVorbis)?.Loop} {_branch} canMove={canMove} at {me.ToString("0.000")} st {State:0.000} win {_winVol:0.000} vol {(_drag.Playing ? _drag.VolumeDb.ToString("0.0") : "off")}");

                if (!canMove)
                {
                    if (_branch == "?") _branch = "frozen";
                    if (prey == null && dist < 3.5f && Time.GetTicksMsec() - _lastSeen > 60000 && temp)
                    {
                        Sfx.Play2D(this, $"SFX\\Horror\\Horror{Rand(3, 4)}.ogg");
                        _lastSeen = Time.GetTicksMsec();
                    }
                    if (dist < 1.5f && Rand(700) == 1) Sfx.Play3D(_obj, $"SFX\\SCP\\173\\Rattle{Rand(0, 2) + 1}.ogg");
                    if (prey == null && dist < 1.5f && LastDist > 2.0f && temp)
                    {
                        int[] stings = { 1, 2, 9, 10, 14 };
                        Sfx.Play2D(this, $"SFX\\Horror\\Horror{stings[Rand(5) - 1]}.ogg");
                    }
                    LastDist = dist;
                    State = Mathf.Max(0, State - fps / 20f);
                }
                else if (dist > 50)
                {
                    _branch = "far";
                    if (Rand(70) == 1)
                        foreach (var w in Facility.Waypoints)
                        {
                            if (Rand(5) != 1) continue;
                            float x = Mathf.Abs(pl.X - w.X), z = Mathf.Abs(pl.Z - w.Z);
                            if (x < 25 && x > 15 && z < 25 && z > 15) { SetBlitzPos(w + new Vector3(0, 0.25f, 0)); break; }
                        }
                }
                else if (dist > 15f * 0.8f)
                {
                    // not walking here (it only jumps closer now and then): the grating fades, or the
                    // last volume kept looping on while it stood still (user report 2026-12-09)
                    State = Units.CurveValue(0, State, 3);
                    _branch = "hopping-waypoints";
                    if (Rand(70) == 1) TeleportCloser();
                }
                else
                {
                    State = Units.CurveValue(soundVol, State, 3);
                    if (Rand(20) == 1) TryOpenDoors(me);

                    if (temp)
                    {
                        if (dist < 0.65f && prey != null)
                        {
                            _branch = "kill-npc";
                            ScpPrey.Kill(prey, this, $"SFX\\SCP\\173\\NeckSnap{Rand(0, 2) + 1}.ogg", "neck snapped");
                            EnemyX = EnemyY = EnemyZ = 0;
                        }
                        else if (dist < 0.65f && EdgeHeld) _branch = "edge-held";
                        else if (dist < 0.65f && !PlayerSees())
                        {
                            _branch = "kill";
                            LogLine($"t={Time.GetTicksMsec() / 1000.0:0.0} KILL ATTEMPT dist {dist:0.00} killTimer {Player.KillTimer:0} room {Facility.PlayerRoom?.Template.Name ?? "-"}");
                            if (Player.KillTimer >= 0)
                            {
                                string room = Facility.PlayerRoom?.Template.Name ?? "";
                                Player.Kill(room switch
                                {
                                    "lockroom" or "room2closets" or "coffin" => "Subject D-9341. Cause of death: Fatal cervical fracture. The surveillance tapes confirm that the subject was killed by SCP-173.",
                                    "173" => "Subject D-9341. Cause of death: Fatal cervical fracture. According to Security Chief Franklin who was present at SCP-173's containment chamber during the breach, the subject was killed by SCP-173 as soon as the disruptions in the electrical network started.",
                                    "room2doors" => "\"If I'm not mistaken, one of the main purposes of these rooms was to stop SCP-173 from moving further in the event of a containment breach. So, who's brilliant idea was it to put A GODDAMN MAN-SIZED VENTILATION DUCT in there?\"",
                                    _ => "Subject D-9341. Cause of death: Fatal cervical fracture. Assumed to be attacked by SCP-173.",
                                }, neckSnap: true);
                                Idle = 1;
                                Sfx.Play2D(this, $"SFX\\SCP\\173\\NeckSnap{Rand(0, 2) + 1}.ogg");
                            }
                        }
                        else
                        {
                            var to = CatwalkStep(me, pl);
                            _yaw = YawTo(to.X - me.X, to.Z - me.Z);
                            move += Forward() * Stride(me, to, Speed * fps);
                            _branch = "chasing";
                        }
                    }
                    else if (EnemyX != 0)
                    {
                        _branch = "to-last-seen";
                        bool level = !_onCatwalks || Mathf.Abs(EnemyY - me.Y) < 0.8f;
                        if (!level || new Vector2(me.X - EnemyX, me.Z - EnemyZ).Length() > 0.5f)
                        {
                            var to = CatwalkStep(me, new Vector3(EnemyX, EnemyY, EnemyZ));
                            _yaw = YawTo(to.X - me.X, to.Z - me.Z); var go = to;
                            // out of sight of its target, feeling its way round corners: slower than the straight
                            // chase (user 2026-12-19: "moves around corners too fast")
                            move += Forward() * Stride(me, go, Speed * CornerSpeed * fps);
                            if (Rand(500) == 1) EnemyX = EnemyY = EnemyZ = 0;
                        }
                        else EnemyX = EnemyY = EnemyZ = 0;
                    }
                    else
                    {
                        _branch = "wandering";
                        if (_onCatwalks && Prowl(me) is { } there) { _yaw = YawTo(there.X - me.X, there.Z - me.Z); move += Forward() * Stride(me, there, Speed * CornerSpeed * fps); }
                        else
                        {
                            if (Rand(400) == 1) _yaw = Rnd(360);
                            move += Forward() * Speed * CornerSpeed * fps;
                        }
                    }
                }
            }
        }
        else
        {
            // Idle 2: boxed by the MTF; the box follows its leader (snaps to it when out of sight)
            CageTick();
            // site security carrying it: close behind them wherever they go, stairs and all (CB's own 173 never leaves the ground floor)
            if (Idle == 2 && Target is NpcHuman hb && IsInstanceValid(hb))
            {
                float hy = Mathf.DegToRad(hb.FacingYaw); var spot = hb.GlobalPosition + new Vector3(Mathf.Sin(hy), 0, Mathf.Cos(hy)) * 1.0f + Vector3.Up * 0.25f;
                float gap = GlobalPosition.DistanceTo(spot); GlobalPosition = gap > 6 ? spot : GlobalPosition.MoveToward(spot, Mathf.Max(0.035f, gap * 0.06f)); DropSpeed = 0; Velocity = Vector3.Zero;
                _yaw = CurveAngle(YawTo((hb.GlobalPosition.X - GlobalPosition.X), -(hb.GlobalPosition.Z - GlobalPosition.Z)), _yaw, 10); Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
                if (_box != null) { _box.Visible = true; _obj.Position = new Vector3(0, 0.05f * K, 0); _box.Position = new Vector3(0, -0.05f * K, 0); }
                return;
            }
            if (Target != null && IsInstanceValid(Target))
            {
                var tb = Target.GlobalPosition / K * new Vector3(1, 1, -1);
                bool snap = dist > CbAtmosphere.HideDistance * 0.7f && !Visible();
                if (!snap)
                {
                    _yaw = CurveAngle(YawTo(tb.X - me.X, tb.Z - me.Z), _yaw, 10);
                    float d = me.DistanceTo(tb);
                    move += Forward() * 0.016f * fps * Mathf.Clamp((d * 2 - 1.0f) * 0.5f, -0.5f, 1.0f);
                }
                else { PlaceAt(tb + new Vector3(0, 0.3f, 0)); me = B; }
            }
        }
        if (_box != null)
        {
            _box.Visible = Idle == 2;
            float bob = Idle == 2 ? 0.05f + Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() * 0.08f)) * 0.02f : -0.32f;
            _obj.Position = new Vector3(0, bob * K, 0);
            _box.Position = new Vector3(0, (bob - 0.1f) * K, 0);
        }

        // Gravity (generic NPC update): -0.005/tick^2, MaxGravity 0.2, near the player only.
        bool nearPlayer = new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f;
        if (nearPlayer) DropSpeed = Mathf.Max(DropSpeed - 0.005f * fps, -0.2f);
        else DropSpeed = 0;

        Velocity = new Vector3(move.X, DropSpeed, -move.Z) * K * 70f;
        if (Velocity != Vector3.Zero) NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;

        // PositionEntity collider, x, Min(y, 0.35), z
        var after = B;
        // (its own chamber, where the guards put it back, is a floor up: that limit pulled it down through the floor there)
        bool inCell = GlobalPosition.Y > 2.5f && ScpcbD.Game.Events.EventSystem.Current?.Cell173 is { } cell && Mathf.Abs(GlobalPosition.Y - cell.Y) < 4f && new Vector2(GlobalPosition.X - cell.X, GlobalPosition.Z - cell.Z).Length() < 26f;
        bool inRoom = Catwalk(GlobalPosition);
        // (or just outside one, after somebody in it)
        _onCatwalks = inRoom || EnemyX != 0 && new Vector2(EnemyX - after.X, EnemyZ - after.Z).Length() < 8 && Catwalk(new Vector3(EnemyX, EnemyY, -EnemyZ) * K);
        if (after.Y > 0.35f && !inCell && !inRoom) SetBlitzPos(new Vector3(after.X, 0.35f, after.Z));
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
        LogTick(B.DistanceTo(PB));
    }

    /// <summary>Blitz yaw facing the (x, z) direction (PointEntity / AlignToVector).</summary>
    static float YawTo(float dx, float dz) => Mathf.RadToDeg(Mathf.Atan2(-dx, dz));

    Vector3 Forward()
    {
        float a = Mathf.DegToRad(_yaw + 90f);
        return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
    }

    // The catwalk crossroads (user 2027-01-01: "scps and npcs should be able to manuever on these catwalks during their search or
    // attacks"): CB's 173 never leaves the ground and runs straight at whoever it's after; in these it takes the stairs.
    bool Catwalk(Vector3 g) => Facility.RoomAt(g) is { } r && ScpcbD.Sim.Map.HallRoomSpecs.Is(r.Template.Name) && ScpcbD.Sim.Map.HallRoomSpecs.IsCatwalk(r.Template.Name);
    public string CatwalkState => $"{_branch} cat {_onCatwalks} enemy ({EnemyX:0.0} {EnemyY:0.0} {EnemyZ:0.0}) way {_wayAt} {(_wayAt < _way.Length && _way[_wayAt] is { } w ? w.B : Vector3.Zero):0.0} of {_way.Count(x => x != null)} res {_wayRes} to {_wayTo:0.0} prowl {_prowl:0.0} me {B:0.0} v {Velocity.Length():0.0}";
    int _wayRes; bool _onCatwalks; float _wayT; int _wayAt; Vector3 _wayTo; readonly Waypoint?[] _way = new Waypoint?[21];
    /// <summary>Where to head for to get at 'goal': itself, or on the catwalks the next point of the way there.</summary>
    Vector3 CatwalkStep(Vector3 me, Vector3 goal)
    {
        if (!_onCatwalks) return goal;
        var space = GetWorld3D().DirectSpaceState;
        if (Mathf.Abs(goal.Y - me.Y) < 0.6f)   // on its level, and no rail between them: straight there
        {
            var a = new Vector3(me.X, me.Y, -me.Z) * K; var b = new Vector3(goal.X, me.Y, -goal.Z) * K;
            if (space.CastClear(ScpcbD.Core.Ray.Q(a, b, 1)) && WaypointGraph.Wide(space, a, b, 0.4f)) { _wayT = 0; return goal; }
        }
        if ((_wayT -= 1) <= 0 || _wayTo.DistanceTo(goal) > 1)
        {
            _wayT = 70 * 3; _wayTo = goal; _wayAt = 0;
            if ((_wayRes = Facility.GetWaypointGraph(space).FindPath(me, goal, _way, (p, q) => space.CastClear(ScpcbD.Core.Ray.Q(new Vector3(p.X, p.Y, -p.Z) * K, new Vector3(q.X, q.Y, -q.Z) * K, 1)), withEnd: true)) != 1) { System.Array.Clear(_way); return goal; }
            // (not back to a point it's past already)
            int first = System.Array.FindIndex(_way, w => w != null); if (first >= 0) { _wayAt = first; if (first + 1 < _way.Length && _way[first + 1] is { } n && new Vector2(n.B.X - me.X, n.B.Z - me.Z).Length() < new Vector2(n.B.X - _way[first]!.B.X, n.B.Z - _way[first]!.B.Z).Length() && Mathf.Abs(me.Y - _way[first]!.B.Y) < 0.5f) _wayAt++; }
        }
        while (_wayAt < _way.Length && (_way[_wayAt] is not { } w || new Vector2(w.B.X - me.X, w.B.Z - me.Z).Length() < 0.15f && Mathf.Abs(w.B.Y - me.Y) < 0.8f)) _wayAt++;
        return _wayAt < _way.Length ? _way[_wayAt]!.B : goal;
    }

    /// <summary>On the catwalks it stops at a turn: at full speed (0.76 m a tick) it shot past each one into the corner behind.</summary>
    float Stride(Vector3 me, Vector3 to, float full) => _onCatwalks ? Mathf.Min(full, new Vector2(to.X - me.X, to.Z - me.Z).Length()) : full;

    /// <summary>(--catwalkscp)</summary>
    public void Forget() { EnemyX = EnemyY = EnemyZ = 0; _prowl = null; _wayT = 0; }

    Vector3? _prowl; float _prowlT;
    /// <summary>Nobody in sight on the catwalks: round the room by its walkways, up and down its stairs, instead of along a wall.</summary>
    Vector3? Prowl(Vector3 me)
    {
        if (_prowl is { } had && ((_prowlT -= 1) <= 0 || had.DistanceTo(me) < 0.6f)) _prowl = null;
        if (_prowl == null)
        {
            var room = Facility.RoomAt(GlobalPosition);
            var at = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All.Where(w => w.Room == room && w.Door == null && w.B.DistanceTo(me) > 1.5f).ToList();
            if (at.Count == 0) return null;
            _prowl = at[System.Random.Shared.Next(at.Count)].B; _prowlT = 70 * 15; _wayT = 0;
        }
        return CatwalkStep(me, _prowl.Value);
    }

    void TeleportCloser()
    {
        var me = B; var pl = PB;
        Vector3? best = null; float bestDist = 0;
        foreach (var w in Facility.Waypoints)
        {
            float xt = Mathf.Abs(w.X - me.X);
            if (xt >= 10 || xt <= 1) continue;
            float zt = Mathf.Abs(w.Z - me.Z);
            if (zt >= 10 || zt <= 1) continue;
            float d = pl.DistanceTo(w);
            if (d <= 16 - 8 * ScpcbD.Core.Difficulty.Aggressive) continue;
            if (best == null || d < bestDist) { bestDist = d; best = w; }
        }
        if (best is { } b && (ScpcbD.Core.Difficulty.Aggressive == 1 || (b.Y <= 7 && b.Y >= -10))) SetBlitzPos(b + new Vector3(0, 0.15f, 0));
    }

    void TryOpenDoors(Vector3 me)
    {
        foreach (var d in Facility.Doors)
        {
            if (d.Locked || d.Open || d.Data.Code != "" || d.Data.KeyCard != 0 || d.Moving) continue;
            for (int i = 0; i < 2; i++)
            {
                if (!d.Data.HasButton[i]) continue;
                var bp = d.Data.ButtonPos[i];
                if (Mathf.Abs(me.X - bp.X) < 0.5f && Mathf.Abs(me.Z - bp.Z) < 0.5f)
                {
                    // CB: a pivot at the collider + 0.5 up, moved Speed*0.6 toward the button, must
                    // EntityPick the button within 0.5: the button within reach and nothing in between
                    var eye = me + new Vector3(0, 0.5f, 0);
                    var to = new Vector3(bp.X, bp.Y, bp.Z) - eye;
                    if (to.Length() > 0.5f + Speed * 0.6f) continue;
                    var ge = new Vector3(eye.X, eye.Y, -eye.Z) * K; var gb = new Vector3(bp.X, bp.Y, -bp.Z) * K;
                    var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(ge, ge + (gb - ge) * 0.9f, 1 | DoorNode.DoorLayer));
                    if (hit.Count > 0) continue;
                    Sfx.Play3D(this, "SFX\\Door\\DoorOpen173.ogg");
                    d.Use(null, false);
                    return;
                }
            }
        }
    }
}
