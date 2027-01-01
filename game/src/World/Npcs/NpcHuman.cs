using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The human NPCs of UpdateNPCs (NPCs.bb): Class-D/scientists (NPCtypeD), the clerk, and guards.
/// Events drive them by setting State/frames, as in CB.
///  D/clerk: 0 idle (210-235), 1 walk (236-260; State2=1 faster), 2 run (301-319); frames 19 and
///  60 are dead poses.
///  Guard: 1 aim and shoot at the player, 2 shoot animation, 3 follow a path, 4 stand watch and
///  start shooting when the player is in front, 5 follow EnemyX/Z, 7/9 idle, 8 frozen, 10 walk,
///  11 hunt the player, 12 aim, 13 idle 202-244, 14 path then idle; default: idle looking around.
/// </summary>
public partial class NpcHuman : CharacterBody3D, ILootable, IShaftUser
{
    public enum Kind { ClassD, Clerk, Guard }
    const float K = Units.BlitzToMeters;

    public Kind Type;
    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    int _grudgeT;
    int _retargetIn = System.Random.Shared.Next(8);   // co-op: whose player is nearest is looked at every 8 ticks (0.1 s), not every one (perf 2026-12-22)
    /// <summary>Co-op: a player hit it - it's about them (not whoever is nearest) for the next 20 s.</summary>
    /// <summary>A player hurt this one a moment ago (or just before it died): whose doing it was (SCP-146, SCP-152).</summary>
    public bool HurtByPlayer => _grudgeT > 0; public ScpcbD.Player.PlayerController? HurtBy => _pl;
    void HitByPlayer() { if (ScpcbD.Player.Players.Focus is { } p) { _pl = p; _grudgeT = 70 * 20; } }
    /// <summary>A Class-D following a player, or partying with one, stays with that player.</summary>
    bool RetargetPlayer => !(_leader == null && _goal is Goal.Comply or Goal.Follow or Goal.Party);
    public Facility Facility = null!;
    public float State, State2, State3, Frame, CurrSpeed, Speed, Angle, PrevState, Reload, DropSpeed, PathTimer;
    public int PathStatus, PathLocation;
    public bool IsDead;
    public float EnemyX, EnemyZ;
    /// <summary>Gravity on/off (CB GravityMult).</summary>
    public bool Gravity = true;
    /// <summary>A MoveEntity an event applies this tick (along the NPC's facing, Blitz units).</summary>
    public float ExtraMove;
    /// <summary>A driven (State 99) body whose walk, run or stand is picked from how far it really moved each tick,
    /// not from what its script meant to do: a push from the player or a stalled route step no longer slides it along
    /// in a frozen pose (user 2026-12-17: SCP-082 "frozen sliding", SCP-084-1's "weird walk").</summary>
    public bool AnimByMotion;
    Vector3 _motionFrom; bool _motionInit; float _motionV;
    /// <summary>The name shown in messages. Node names can't hold "." (Godot turns "Dr. Navarro" into "Dr_ Navarro":
    /// user report 2026-12-12), so a module's named NPC keeps its real name here.</summary>
    public string DisplayName { get => _displayName ?? ShownName(); set { _displayName = RealName(value); if (!_dNumSet) { _dNum = null; ApplyPatch(); } } }

    string? _dNum; bool _dNumSet;
    string? _tex;   // the CB texture LoadModel put on (null = the model's own)
    /// <summary>The Class-D designation on this person's number patch: from a lore name ("D-4127"), else a random one
    /// that stays with them; setting it (an SCP-038 copy wearing its original's number) repaints the patch.</summary>
    public string DNumber
    {
        get
        {
            if (_dNum != null) return _dNum;
            var m = System.Text.RegularExpressions.Regex.Match(_displayName ?? NodeName, @"^D-(\d{2,5})");
            return _dNum = m.Success ? m.Groups[1].Value : (1000 + System.Random.Shared.Next(9000)).ToString();
        }
        set { _dNum = value; _dNumSet = true; ApplyPatch(); }
    }

    /// <summary>Puts the number patch on an inmate's jumpsuit (DPatch): the male Class-D model in CB's orange (classd1/2,
    /// the m_d and D-139 variant skins) or a woman in the orange f_d skins; anyone else wears none.</summary>
    void ApplyPatch()
    {
        if (_obj == null) return;
        if (_model.Contains("035")) return;   // SCP-035's body: its own model and textures
        DPatch.Layout? lay = Type == Kind.ClassD && (_tex == null || _tex == "classd2.jpg") && (Skin == "" || Skin.StartsWith("m_d") || Skin.StartsWith("d139")) ? DPatch.Layout.Male
                           : Type == Kind.Clerk && Skin.StartsWith("f_d") ? DPatch.Layout.Female : null;
        var pass = lay is { } l ? DPatch.Material(DNumber, l) : null;
        // the eyelids (Eyelids.cs): the faces of classd.b3d and clerk.b3d; guards are masked
        Eyelids.Layout? lids = !ShowLids ? null : Type == Kind.ClassD ? Eyelids.Layout.Male : Type == Kind.Clerk ? Eyelids.Layout.Female : null;
        Material? Want(StandardMaterial3D sm) => lids is { } ll && sm.AlbedoTexture != null ? Eyelids.For(sm, ll, pass) : pass;
        _lidMeshes.Clear(); _lidShown = -1;
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
            {
                if (mi.MaterialOverride is StandardMaterial3D ov) { var w = Want(ov); if (ov.NextPass != w) { var c = (StandardMaterial3D)ov.Duplicate(); c.NextPass = w; mi.MaterialOverride = c; } }
                else
                    for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                        if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is StandardMaterial3D sm && sm.AlbedoTexture != null && sm.NextPass != Want(sm))
                        { var c = (StandardMaterial3D)sm.Duplicate(); c.NextPass = Want(sm); mi.SetSurfaceOverrideMaterial(i, c); }
                if (lids != null) _lidMeshes.Add(mi);
            }
            foreach (var ch in n.GetChildren()) Visit(ch);
        }
        Visit(_obj);
        ShowLid();
    }

    /// <summary>Whether this NPC's eyelids are drawn (SCP-056 has none: it never blinks).</summary>
    public bool ShowLids { get => _showLids; set { if (_showLids == value) return; _showLids = value; ApplyPatch(); } }
    bool _showLids = true;
    readonly List<MeshInstance3D> _lidMeshes = new();
    float _lidShown = -1;
    /// <summary>--lidtest=0..1 holds every NPC's lids at that much closed (to line the eye ellipses up).</summary>
    static readonly float LidTest = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--lidtest=")) is { } la ? float.Parse(la[10..], System.Globalization.CultureInfo.InvariantCulture) : -1;

    /// <summary>How far the lids are down: closing over 3 ticks, shut, opening over 3 (BlinkShut runs 14 -> 0); shut when dead.</summary>
    void ShowLid()
    {
        if (_lidMeshes.Count == 0) return;
        float v = IsDead ? 1 : BlinkShut <= 0 ? 0 : Mathf.Clamp(Mathf.Min(14 - BlinkShut + 1, BlinkShut) / 3f, 0, 1);
        if (LidTest >= 0) v = LidTest;
        if (Mathf.IsEqualApprox(v, _lidShown)) return;
        _lidShown = v;
        foreach (var mi in _lidMeshes) if (GodotObject.IsInstanceValid(mi)) mi.SetInstanceShaderParameter(Sn.Of("blink"), v);
    }
    string? _displayName;
    public void MoveLocal(float right, float forward)
    {
        float a = Mathf.DegToRad(_yaw);
        var b = B + new Vector3(right * Mathf.Cos(a) - forward * Mathf.Sin(a), 0, right * Mathf.Sin(a) + forward * Mathf.Cos(a));
        GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K;
    }
    float _yaw;
    readonly Waypoint?[] _path = new Waypoint?[21];   // Blitz WayPoints[20]: 21 slots (0..20); CB steps to 20 before resetting

    Node3D _obj = null!;
    /// <summary>The body model's placement inside the NPC (position and turn, scale left out): to attach props that
    /// follow a posed body.</summary>
    public Transform3D ModelFrame => _obj == null ? Transform3D.Identity : new Transform3D(new Basis(_obj.Quaternion), _obj.Position);
    /// <summary>Model size multiplier (SCP-040 is a child); applied whenever the model is (re)built.</summary>
    public float BodyScale
    {
        get => _bodyScale;
        set { if (_obj != null && _bodyScale > 0) _obj.Scale *= value / _bodyScale; _bodyScale = value; }
    }
    float _bodyScale = 1f;
    ModelAnimator? _anim;
    string _model = "";
    /// <summary>Wearing SCP-035's own model.</summary>
    public bool Has035Body => _model.Contains("035");
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    static readonly string[] DTextures = { "", "gonzales.jpg", "corpse.jpg", "scientist.jpg", "scientist2.jpg", "janitor.jpg", "106victim.jpg", "classd2.jpg", "035victim.jpg" };

    public float Yaw { get => _yaw; set => _yaw = value; }

    /// <summary>Ticks until the next blink, and the blink itself (eyes shut while BlinkShut &gt; 0).</summary>
    public float BlinkTimer = 70 * 8 + (float)System.Random.Shared.NextDouble() * 70 * 6, BlinkShut;
    public const float BlinkFreq = 70 * 11;
    public bool EyesClosed => BlinkShut > 0 || IsDead;
    void UpdateBlink()
    {
        ShowLid();
        if (BlinkShut > 0) { BlinkShut -= 1; return; }
        if (BlinkTimer <= 1 && HoldBlink()) return; // the only one watching 173: not now
        BlinkTimer -= 1;
        if (BlinkTimer is <= 32 and > 31) CallBlink();
        if (BlinkTimer <= 0) { BlinkShut = 14; BlinkTimer = BlinkFreq * (0.75f + (float)System.Random.Shared.NextDouble() * 0.5f); }
    }
    static ulong _blinkCallMs;
    /// <summary>Watching SCP-173 beside the player: they say so before they blink (user 2026-12-22).</summary>
    void CallBlink()
    {
        if (_goal != Goal.Counter || _tactic != Tactic.Stare || _counterScp is not Npc173 || Down || Time.GetTicksMsec() - _blinkCallMs < 2500) return;
        if (!IsInstanceValid(Player) || GlobalPosition.DistanceTo(Player.GlobalPosition) > 5) return;
        _blinkCallMs = Time.GetTicksMsec();
        Shout($"{DisplayName}: \"Blinking!\"", 70 * 1.5f);
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0) GD.Print($"[173] {Name} calls a blink");
    }
    /// <summary>SCP-113 on someone else: a Class-D's body changes over (theirs only; the staff's models have no other). A guard
    /// who was after them no longer knows them.</summary>
    public bool SwitchSex()
    {
        bool woman = Skin.StartsWith("f_");
        if (Role != HumanRole.ClassD && Type != Kind.ClassD) return false;
        string skin = Population.PickSkin(woman ? "m_d" : "f_d") ?? "";
        Type = woman ? Kind.ClassD : Kind.Clerk;
        LoadModel(woman ? "GFX\\npcs\\classd.b3d" : "GFX\\npcs\\clerk.b3d", null);
        if (skin != "") Reskin(skin);
        HostileTimer = 0;
        return true;
    }
    public Vector3 B { get { var g = GlobalPosition; return new(g.X / K, g.Y / K, -g.Z / K); } }   // one engine call, not three
    Vector3 PB { get { var g = Player.GlobalPosition; return new(g.X / K, g.Y / K, -g.Z / K); } }
    public void PlaceAt(Vector3 b) { _pKept = false; GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; Velocity = Vector3.Zero; DropSpeed = 0; }

    static readonly System.Collections.Generic.List<NpcHuman> _all = new();
    static readonly System.Collections.Generic.List<NpcHuman> _prey = new();
    static ulong _preyFrame = ulong.MaxValue;
    static int _preyCount = -1;
    /// <summary>Every NPC human; while SCP code runs (<see cref="ScpActing"/>), those it can't touch (<see cref="ScpProof"/>) are left
    /// out, so no SCP sees, chases or hurts them.</summary>
    public static System.Collections.Generic.List<NpcHuman> All
    {
        get
        {
            if (ScpActing <= 0) return _all;
            ulong f = Engine.GetPhysicsFrames();
            if (f != _preyFrame || _preyCount != _all.Count)
            {
                _preyFrame = f; _preyCount = _all.Count;
                _prey.Clear();
                foreach (var h in _all) if (!h.ScpProof) _prey.Add(h);
            }
            return _prey;
        }
    }
    /// <summary>Nothing an SCP does reaches this one (SCP-069's body, user 2026-12-16: "cannot interact with any scp or get killed by any
    /// scp"): hidden from SCP code, immune to annex SCP harm, and it pays SCPs no attention itself.</summary>
    public bool ScpProof;
    /// <summary>Above zero while SCP code runs: the annex modules' ticks, the SCP NPCs' physics, the map events.</summary>
    public static int ScpActing;
    /// <summary>A using-scope marking SCP code: <c>using var _ = NpcHuman.ScpScope();</c></summary>
    public static ScpScopeT ScpScope() { ScpActing++; return default; }
    public readonly struct ScpScopeT : System.IDisposable { public void Dispose() => ScpActing--; }
    public override void _EnterTree() => ILootable.InWorld.Add(this);
    public override void _ExitTree() { _all.Remove(this); ILootable.InWorld.Remove(this); }

    public override void _Ready()
    {
        _all.Add(this);
        float radius = Type == Kind.Guard ? 0.2f : 0.32f;
        AddChild(_bodyShape = new CollisionShape3D { Shape = _roundBody = new SphereShape3D { Radius = radius * K } });
        CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);
        Speed = Type == Kind.Guard ? 0.02f : 0.02f;
        LoadModel(Type switch { Kind.Guard => "GFX\\npcs\\guard.b3d", Kind.Clerk => "GFX\\npcs\\clerk.b3d", _ => "GFX\\npcs\\classd.b3d" }, null);
    }

    LeaderMarks? _marks; bool _marksTried;
    /// <summary>Group leader's marks (LeaderMarks): built the first time, then shown or hidden; the
    /// badge shows the best keycard held (0 = none).</summary>
    public void ShowLeader(bool on, int card)
    {
        if (on && _marks == null && !_marksTried && !LeaderMarks.Seeable(GlobalPosition)) return;
        if (on && _marks == null && !_marksTried)
        {
            _marksTried = true;
            _marks = LeaderMarks.Attach(_obj, GlobalBasis * Vector3.Forward, Role switch { HumanRole.Scientist => LeaderMarks.Style.Glasses, HumanRole.Guard => LeaderMarks.Style.GuardHelmet, HumanRole.ClassD => LeaderMarks.Style.Sash,
                _ => Type switch { Kind.ClassD => LeaderMarks.Style.Sash, Kind.Clerk => LeaderMarks.Style.Glasses, _ => LeaderMarks.Style.GuardHelmet } });
        }
        if (_marks == null) return;
        _marks.Visible = on; if (on && Hatted && Type == Kind.Guard) _marks.Bare();
        _marks.SetCard(on ? System.Math.Min(card, BestCard(Pack)) : 0);
    }

    void LoadModel(string path, string? texture)
    {
        _marks = null; _marksTried = false; // they hang off the old model's skeleton
        _obj?.QueueFree();
        _model = path;
        _tex = texture; Skin = ""; LookVer++;   // (a new model wears no variant until Reskin)
        var abs = GamePaths.Resolve(path);
        using (ScpcbD.Core.LoadProf.T("Npc.Instantiate")) _obj = ModelBuilder.Instantiate(abs) ?? new Node3D();
        var data = ModelBuilder.GetData(abs);
        if (Type == Kind.Guard) _obj.Scale = Vector3.One * (0.29f / 2.5f) * K;
        else
        {
            float w; using (ScpcbD.Core.LoadProf.T("Npc.MeshWidth")) w = MeshWidth(_obj);
            _obj.Scale = Vector3.One * (0.5f / Mathf.Max(w, 0.0001f)) * K;
        }
        _obj.Scale *= _bodyScale;
        if (texture != null)
        {
            var tex = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\" + texture));
            var mat = new StandardMaterial3D { AlbedoTexture = tex };
            void Visit(Node n) { if (n is MeshInstance3D mi) mi.MaterialOverride = mat; foreach (var c in n.GetChildren()) Visit(c); }
            Visit(_obj);
        }
        using (ScpcbD.Core.LoadProf.T("Npc.AddChild")) AddChild(_obj);
        using (ScpcbD.Core.LoadProf.T("Npc.Animator")) _anim = data != null ? ModelAnimator.For(_obj, data) : null;
        float f = Frame; Frame = -1; using (ScpcbD.Core.LoadProf.T("Npc.SetFrame")) SetFrame(f);
        _skel = _obj.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() as Skeleton3D;
        using (ScpcbD.Core.LoadProf.T("Npc.ApplyPatch")) ApplyPatch();
        _neckBone = _handBone = _headBone = -1;
        if (_skel != null)
        {
            if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--bones") >= 0)
                GD.Print($"bones {path}: " + string.Join(", ", Enumerable.Range(0, _skel.GetBoneCount()).Select(i => $"{i}:{_skel.GetBoneName(i)}<{_skel.GetBoneParent(i)}")));
            _neckBone = FindBone("neck", "head");
            _headBone = FindBone("_head", "head");
            _handBone = FindBone("R_Hand", "Hand.R");
            _arm[0] = FindBone("R_UpperArm", "Upper Arm.R"); _arm[1] = FindBone("R_Forearm", "Lower Arm.R"); _arm[2] = _handBone;
            _arm[3] = FindBone("L_UpperArm", "Upper Arm.L"); _arm[4] = FindBone("L_Forearm", "Lower Arm.L"); _arm[5] = FindBone("L_Hand", "Hand.L");
        }
    }

    Skeleton3D? _skel;

    // ---------------------------------------------------------------- scripted poses (annex: SCP-022-1 sitting on a tray's edge, its shamble)
    /// <summary>Runs after the animation frame is applied while the NPC is seen: bend bones with <see cref="AimBone"/>.</summary>
    public System.Action<NpcHuman>? PoseHook;
    bool _hookWas;
    /// <summary>Walking speed factor (below 1 also never runs): a shamble.</summary>
    public float SpeedScale = 1f;
    public int BoneIndex(string name) => _skel?.FindBone(name) ?? -1;
    public Vector3? BonePos(string name) => BoneGlobal(BoneIndex(name))?.Origin;
    /// <summary>Turns a bone so the line to its child points along a world direction (by w).</summary>
    public void AimBone(string bone, string child, Vector3 worldDir, float w)
    {
        if (_skel == null) return;
        int b = _skel.FindBone(bone), c = _skel.FindBone(child);
        if (b < 0 || c < 0 || w <= 0) return;
        Point(b, c, _skel.GlobalTransform.Basis.Orthonormalized().Inverse() * worldDir, w);
    }
    int _neckBone = -1, _handBone = -1, _headBone = -1;

    int FindBone(params string[] hints)
    {
        if (_skel == null) return -1;
        foreach (var h in hints)
            for (int i = 0; i < _skel.GetBoneCount(); i++)
                if (_skel.GetBoneName(i).Contains(h, System.StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    /// <summary>World transform of a bone of the posed model (null without a skeleton or that bone).</summary>
    public Transform3D? BoneGlobal(int bone) => _skel == null || bone < 0 ? null : _skel.GlobalTransform * _skel.GetBoneGlobalPose(bone);
    public Transform3D? NeckGlobal => BoneGlobal(_neckBone);
    public Transform3D? HandGlobal => BoneGlobal(_handBone);

    /// <summary>A model dressed as one of these people (<see cref="Look"/>'s parts and their number) without being one: a body that gets up again
    /// (RisenBody). Its eyes are open and it carries no gun. type 9: an MTF soldier, as the model is.</summary>
    public static void DressBody(Node3D o, int type, string model, string tex, string skin, string number)
    {
        if (type == 9) return; var kind = (Kind)type; if (kind == Kind.Guard) o.Scale = Vector3.One * (0.29f / 2.5f) * K; else o.Scale = Vector3.One * (0.5f / Mathf.Max(MeshWidth(o), 0.0001f)) * K;
        DPatch.Layout? lay = model.Contains("035") ? null : kind == Kind.ClassD && (tex == "" || tex == "classd2.jpg") && (skin == "" || skin.StartsWith("m_d") || skin.StartsWith("d139")) ? DPatch.Layout.Male : kind == Kind.Clerk && skin.StartsWith("f_d") ? DPatch.Layout.Female : null;
        var pass = lay is { } l && number != "" ? DPatch.Material(number, l) : null; var body = tex != "" ? TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\" + tex)) : null; var face = skin != "" ? TextureCache.Load(ScpcbD.Core.GamePaths.Res("res://assets/annex/npc/" + skin)) : null;
        var orig = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\" + (kind switch { Kind.Guard => "guard_diffuse.jpg", Kind.Clerk => "clerk_d1.jpg", _ => "classd1.jpg" }))); StandardMaterial3D? none = null;
        foreach (var n in o.FindChildren("*", "MeshInstance3D", true, false).Prepend(o))
        {
            if (n is not MeshInstance3D mi || mi.Mesh == null) continue; int gun = kind == Kind.Guard ? ScpcbD.World.Guns.SurfaceOn(mi) : -1;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                if (i == gun) { mi.SetSurfaceOverrideMaterial(i, none ??= new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0, 0, 0, 0), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }); continue; }
                if (mi.Mesh.SurfaceGetMaterial(i) is not StandardMaterial3D sm) continue; var c = body != null ? new StandardMaterial3D { AlbedoTexture = body } : (StandardMaterial3D)sm.Duplicate();
                if (face != null && (sm.AlbedoTexture == orig || kind != Kind.Guard)) c.AlbedoTexture = face; if (c.AlbedoTexture != null) c.NextPass = pass; mi.SetSurfaceOverrideMaterial(i, c);
            }
        }
    }

    static float MeshWidth(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size.X : 1f;
    }

    /// <summary>ChangeNPCTextureID: a Class-D model with another skin (0 Gonzales, 1 corpse,
    /// 2 scientist, 3 scientist 2, 4 janitor, 5 106 victim, 6 Class-D 2, 7 035 victim).</summary>
    /// <summary>Replaces the model (e.g. SCP-035's host, GFX\NPCs\035.b3d), keeping the frame.</summary>
    public void SwapModel(string path) => LoadModel(path, null);

    public void ChangeTexture(int id) => LoadModel("GFX\\npcs\\classd.b3d", DTextures[id + 1]);

    /// <summary>The variant skin this person wears (assets/annex/npc, made by tools/annex_assets/npcvariants.py), or "".</summary>
    public string Skin { get; private set; } = "";
    /// <summary>Goes up each time the look changes (co-op: the host sends it on).</summary>
    public int LookVer { get; private set; }

    static string LookText(Kind type, string model, string? tex, string skin) => $"{(int)type}|{model}|{tex}|{skin}";
    /// <summary>All that decides what this person looks like: body, model, CB texture, variant skin. Saved with them (user 2026-12-28:
    /// "on some reloads scientists become dclass"): women of either side share one body and men the other, so without the skin a
    /// loaded Dr. looks like a Class-D and a Class-D woman like a scientist.</summary>
    public string Look
    {
        get => LookText(Type, _model, _tex, Skin);
        set
        {
            var p = value.Split('|');
            if (p.Length != 4 || p[1] == "" || !int.TryParse(p[0], out int k) || value == Look) return;
            Type = (Kind)k; LoadModel(p[1], p[2] == "" ? null : p[2]); if (p[3] != "") Reskin(p[3]);
        }
    }
    /// <summary>The look to save: a face borrowed with SCP-034 isn't theirs (the borrowing itself ends with a load).</summary>
    public string OwnLook => _ownLook is { } o ? LookText(o.type, o.model, o.tex, o.skin) : Look;

    /// <summary>A look for someone from a save older than <see cref="Look"/>: their own side's clothes, the same face each load.</summary>
    public void GuessLook()
    {
        if (Role == HumanRole.None || Is035 || Skin != "" || _tex != null) return;
        if (Type == Kind.Guard && Role != HumanRole.Guard) { Type = Kind.ClassD; LoadModel("GFX\\npcs\\classd.b3d", null); }   // (a guard's face, borrowed)
        if (Population.SkinFor(Role, Type, Name) is { } skin) Reskin(skin);
    }

    /// <summary>
    /// A variant skin (face, skin tone, hair; a guard's unit colours) on the current model: only the
    /// surfaces painted with the model's body texture change, so a guard's helmet and gun keep theirs.
    /// </summary>
    public void Reskin(string file)
    {
        var tex = TextureCache.Load(ScpcbD.Core.GamePaths.Res("res://assets/annex/npc/" + file));
        if (tex == null || _obj == null) return;
        Skin = file; LookVer++;
        string body = Type switch { Kind.Guard => "guard_diffuse.jpg", Kind.Clerk => "clerk_d1.jpg", _ => "classd1.jpg" };
        var orig = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\" + body));
        void Visit(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
            {
                if (mi.MaterialOverride is StandardMaterial3D ov) { var c = (StandardMaterial3D)ov.Duplicate(); c.AlbedoTexture = tex; mi.MaterialOverride = c; }
                else
                    for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                        if (mi.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D sm && (sm.AlbedoTexture == orig || Type != Kind.Guard))
                        { var c = (StandardMaterial3D)sm.Duplicate(); c.AlbedoTexture = tex; mi.SetSurfaceOverrideMaterial(i, c); }
            }
            foreach (var ch in n.GetChildren()) Visit(ch);
        }
        Visit(_obj);
        ApplyPatch();
    }

    /// <summary>The animation clock always runs (steps, deaths and attacks key off Frame); the skeleton
    /// is only posed to it while the NPC can be seen (<see cref="PoseIfSeen"/>), since posing every
    /// bone of every NPC each tick was most of the population's cost.</summary>
    public void SetFrame(float f) { if (Mathf.Abs(Frame - f) < 0.001f) return; Frame = f; }

    /// <summary>A co-op joiner's puppet (its processing is off: the host runs it): the skeleton posed to the frame the
    /// host sent. Nothing did that before (2026-12-21): NPCs the host made mid-game stood in a T-pose on the joiners,
    /// the rest frozen in the pose they loaded with.</summary>
    public void PuppetPose() { _yaw = Mathf.RadToDeg(Rotation.Y); PoseIfSeen(); }   // (which way it faces is the host's too: poses made in code bent the wrong way)
      // the model's placement comes from the host (GameRoot.Net ObjOf)

    /// <summary>In the camera's view last tick (the brain's think-rate LOD keeps full rate for anyone you can see).</summary>
    public bool CamSeen = true;
    /// <summary>Posed even while nobody looks: something needs to know where its bones are (SCP-082's meal).</summary>
    public bool PoseAlways;

    static readonly bool _shots = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--annex-shots="));   // (the shots have their own camera)
    void PoseIfSeen()
    {
        if (_anim == null) return;
        var cam = Player.Camera;
        var chest = GlobalPosition + Vector3.Up * 0.9f;
        float d = cam.GlobalPosition.DistanceTo(chest);
        bool seen = d < 6f || PoseAlways || Rising && RiseLog || _shots || (d < cam.Far + 2f && (cam.IsPositionInFrustum(chest) || cam.IsPositionInFrustum(GlobalPosition) || cam.IsPositionInFrustum(chest + Vector3.Up * 0.9f)));
        CamSeen = seen;
        if (seen)
        {
            float watch = HeadWatch?.Invoke(this) ?? 0;
            bool punching = MeleeShows, reaching = ReachR != null || ReachL != null, hooked = PoseHook != null || BareGuard || watch > 0;
            if (punching || _punchWas || reaching || _reachWas || hooked || _hookWas) _anim.Invalidate();
            if (RisePose()) { FollowBones(); ShowGun(); _hookWas = true; return; }
            _anim.SetFrame(Frame);
            PoseHook?.Invoke(this);
            if (BareGuard && PoseHook == null) ArmsDown();
            _hookWas = hooked;
            if (reaching) ApplyReach();
            else if (punching) ApplyFight();
            _punchWas = punching; _reachWas = reaching;
            if (watch > 0) LookHead(cam.GlobalPosition, watch);
            if (_riseFade > 0) RiseFade();
            FollowBones(); ShowGun();
        } // a no-op when already posed at Frame
    }

    // ---------------------------------------------------------------- punches
    // (NpcHuman.Melee.cs)
    /// <summary>--punchhold: punches freeze at full extension (to look at the pose).</summary>
    static readonly bool PunchHold = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--punchhold") >= 0;
    readonly int[] _arm = { -1, -1, -1, -1, -1, -1 };
    bool _punchWas; Vector3 _punchAt;

    // ---------------------------------------------------------------- reaching (two-bone arm IK)
    /// <summary>World points the right / left hand reaches for (null = the animation's own arm).</summary>
    public Vector3? ReachR, ReachL;
    bool _reachWas;

    void ApplyReach()
    {
        if (_skel == null) return;
        var toSk = _skel.GlobalTransform.AffineInverse();
        // the elbow bends down and out, behind the line from shoulder to hand
        var poleW = Vector3.Down * 0.7f - Forward3() * 0.4f;
        void Arm(int o, Vector3 target, float side)
        {
            if (_arm[o] < 0 || _arm[o + 1] < 0 || _arm[o + 2] < 0) return;
            var t = toSk * target;
            var sh = _skel.GetBoneGlobalPose(_arm[o]).Origin;
            // the elbow goes out on the side the shoulder is actually on (the converted models are mirrored: the
            // bone named R can be on the body's left), not into the chest
            float real = (_skel.GlobalTransform * sh - GlobalPosition).Dot(Right3());
            if (Mathf.Abs(real) > 0.01f) side = Mathf.Sign(real);
            var el = _skel.GetBoneGlobalPose(_arm[o + 1]).Origin;
            var ha = _skel.GetBoneGlobalPose(_arm[o + 2]).Origin;
            float a = sh.DistanceTo(el), b = el.DistanceTo(ha);
            var st = t - sh; float d = Mathf.Clamp(st.Length(), Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            var n = st.Normalized();
            var pole = (toSk.Basis * (poleW + Right3() * side * 0.5f)).Normalized();
            pole = (pole - n * pole.Dot(n)).Normalized();
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1);
            var elbow = sh + n * a * cosA + pole * a * Mathf.Sqrt(1 - cosA * cosA);
            Point(_arm[o], _arm[o + 1], (elbow - sh).Normalized(), 1);
            var el2 = _skel.GetBoneGlobalPose(_arm[o + 1]).Origin;
            Point(_arm[o + 1], _arm[o + 2], (sh + n * d - el2).Normalized(), 1);
        }
        if (ReachR is { } r) Arm(0, r, 1);
        if (ReachL is { } l) Arm(3, l, -1);
    }
    /// <summary>True when the arm bones named R are on the body's left (a mirrored model): ReachR then reaches with
    /// the left hand. Callers that mean "her right hand" swap their targets.</summary>
    public bool ArmsMirrored => _skel != null && _arm[0] >= 0 && (_skel.GlobalTransform * _skel.GetBoneGlobalPose(_arm[0]).Origin - GlobalPosition).Dot(Right3()) < 0;
    public Vector3 Forward3() => new(-Mathf.Sin(Mathf.DegToRad(_yaw)), 0, -Mathf.Cos(Mathf.DegToRad(_yaw)));
    Vector3 Right3() => Forward3().Cross(Vector3.Up);
    /// <summary>The right / left wrist (world), for effects at the hands.</summary>
    public Vector3? Wrist(bool right) => _skel != null && _arm[right ? 2 : 5] >= 0 ? _skel.GlobalTransform * _skel.GetBoneGlobalPose(_arm[right ? 2 : 5]).Origin : null;

    /// <summary>SCP-099's paranoia (annex): how far (0..1) this NPC's head turns to the player's eye, whichever way the
    /// body faces - even right round. Null or 0 = not at all. Cleared with the annex hooks.</summary>
    public static System.Func<NpcHuman, float>? HeadWatch;

    /// <summary>Turns the neck about the body's up axis so the face looks toward a world point (by w, any angle).</summary>
    internal void LookHead(Vector3 target, float w)
    {
        if (_skel == null || _neckBone < 0) return;
        var toSk = _skel.GlobalTransform.AffineInverse();
        var gb = _skel.GetBoneGlobalPose(_neckBone);
        var up = (toSk.Basis * Vector3.Up).Normalized();
        var f = toSk.Basis * Forward3(); f = (f - up * f.Dot(up)).Normalized();
        var t = toSk * target - gb.Origin; t = (t - up * t.Dot(up)).Normalized();
        if (f.LengthSquared() < 0.5f || t.LengthSquared() < 0.5f) return;
        var rot = new Basis(up, f.SignedAngleTo(t, up) * w);
        int p = _skel.GetBoneParent(_neckBone);
        var gp = p >= 0 ? _skel.GetBoneGlobalPose(p).Basis : Basis.Identity;
        _skel.SetBonePoseRotation(_neckBone, (gp.Inverse() * (rot * gb.Basis)).GetRotationQuaternion());
    }

    /// <summary>Turns a bone so that the line to its child points along a skeleton-space direction (by w).</summary>
    void Point(int b, int child, Vector3 dir, float w)
    {
        var gb = _skel!.GetBoneGlobalPose(b);
        var cur = _skel.GetBoneGlobalPose(child).Origin - gb.Origin;
        if (cur.LengthSquared() < 1e-10f || dir.LengthSquared() < 1e-10f) return;
        var q = Quaternion.Identity.Slerp(new Quaternion(cur.Normalized(), dir), w);
        int p = _skel.GetBoneParent(b);
        var gp = p >= 0 ? _skel.GetBoneGlobalPose(p).Basis : Basis.Identity;
        var local = gp.Inverse() * (new Basis(q) * gb.Basis);
        _skel.SetBonePoseRotation(b, local.GetRotationQuaternion());
    }

    Node3D? _collar, _nameTag;
    static readonly bool CollarDebug = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--collardebug") >= 0;
    /// <summary>Things worn on the body follow the posed skeleton (a crouch lowers the collar and the
    /// name tag with the head), rather than sitting at a fixed standing height.</summary>
    void FollowBones()
    {
        if (_collar == null || !IsInstanceValid(_collar)) _collar = GetNodeOrNull<Node3D>("Collar");
        if (_nameTag == null || !IsInstanceValid(_nameTag)) _nameTag = GetNodeOrNull<Node3D>("NameTag");
        if (_collar == null && _nameTag == null) return;
        if (BoneGlobal(_neckBone) is not { } neck) return;
        var head = BoneGlobal(_headBone)?.Origin ?? neck.Origin + Vector3.Up * 0.15f;
        if (_collar != null)
        {
            _collar.GlobalPosition = neck.Origin.Lerp(head, 0.25f) + CollarOffset;
        }
        if (_nameTag != null) _nameTag.GlobalPosition = head + Vector3.Up * 0.38f;
        if (CollarDebug && Engine.GetPhysicsFrames() % 70 == 0) GD.Print($"collar {Name}: feet {GlobalPosition.Y:0.00} neck {neck.Origin.Y - GlobalPosition.Y:0.00} head {head.Y - GlobalPosition.Y:0.00} collar {(_collar?.GlobalPosition.Y - GlobalPosition.Y):0.00}");
    }
    /// <summary>A guard whose P90 was taken (user 2026-12-13: "have them have nothing in their hands"): CB's guard
    /// animations all carry the gun, so the arms are posed hanging at the sides instead of gripping air.</summary>
    bool BareGuard => Type == Kind.Guard && Autonomous && !IsDead && KnockedOut <= 0 && Gun == null;

    void ArmsDown()
    {
        // guard.b3d has its own rig (Upper Arm.L / Lower Arm.L / Hand.L / Fingers01.L), not the Bip01 one
        var f = Forward3(); var r = f.Cross(Vector3.Up).Normalized();
        float sw = 0.12f * Mathf.Sin(Frame * 0.45f);   // a little swing with the walk
        AimBone("Upper Arm.L", "Lower Arm.L", (Vector3.Down + f * sw - r * 0.12f).Normalized(), 1);
        AimBone("Upper Arm.R", "Lower Arm.R", (Vector3.Down - f * sw + r * 0.12f).Normalized(), 1);
        AimBone("Lower Arm.L", "Hand.L", (Vector3.Down + f * 0.18f - r * 0.04f).Normalized(), 1);
        AimBone("Lower Arm.R", "Hand.R", (Vector3.Down + f * 0.18f + r * 0.04f).Normalized(), 1);
        AimBone("Hand.L", "Fingers01.L", (Vector3.Down + f * 0.1f).Normalized(), 1);
        AimBone("Hand.R", "Fingers01.R", (Vector3.Down + f * 0.1f).Normalized(), 1);
    }

    MeshInstance3D? _bodyMesh;
    int _p90Surface = -2;
    bool _p90Shown = true;
    MeshInstance3D? _heldGun;
    static Material? _hidden;

    /// <summary>The gun is seen only while it's really carried: a guard's model has its P90 built in
    /// (hidden once the gun is dropped or taken); anyone else holding one gets the gun in the right hand.</summary>
    void ShowGun()
    {
        bool has = !IsDead && KnockedOut <= 0 && Gun != null;
        if (Type == Kind.Guard)
        {
            if (!Autonomous) return; // CB's scripted guards keep the gun their model was made with
            if (_p90Surface == -2)
            {
                _p90Surface = -1;
                foreach (var n in _obj.FindChildren("*", "MeshInstance3D", true, false).Prepend(_obj))
                    if (n is MeshInstance3D mi && ScpcbD.World.Guns.SurfaceOn(mi) is var sidx and >= 0) { _bodyMesh = mi; _p90Surface = sidx; break; }
            }
            if (_bodyMesh != null && _p90Surface >= 0 && has != _p90Shown)
            {
                _p90Shown = has;
                _bodyMesh.SetSurfaceOverrideMaterial(_p90Surface, has ? null : _hidden ??= new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0, 0, 0, 0), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
            }
            return;
        }
        if (!has) { if (_heldGun != null) { _heldGun.QueueFree(); _heldGun = null; } return; }
        if (_heldGun == null)
        {
            _heldGun = ScpcbD.World.Guns.MakeMesh();
            if (_heldGun == null) return;
            _heldGun.TopLevel = true;
            AddChild(_heldGun);
        }
        if (HandGlobal is not { } hand) return;
        // barrel along the way they face, tipped down a little unless they're shooting
        float yaw = Mathf.DegToRad(_yaw);
        var basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Aiming ? 0 : -0.35f);
        var fwd = basis * Vector3.Forward;
        _heldGun.GlobalTransform = new Transform3D(basis, hand.Origin + fwd * 0.12f + Vector3.Up * 0.03f);
    }

    /// <summary>Fine adjustment of the collar from the neck bone (world metres).</summary>
    public static Vector3 CollarOffset = new(0, -0.02f, 0);

    public void Animate(float start, float quit, float speed, bool loop = true)
    {
        float t;
        if (speed > 0) { t = Mathf.Max(Mathf.Min(Frame + speed, quit), start); if (loop && t >= quit) t = start; }
        else
        {
            if (start < quit) (start, quit) = (quit, start);
            if (loop) { t = Frame + speed; if (t < quit) t = start; else if (t > start) t = quit; }
            else t = Mathf.Max(Mathf.Min(Frame + speed, start), quit);
        }
        SetFrame(t);
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;

    bool Visible(Vector3 a, Vector3 b)
    {
        var q = ScpcbD.Core.Ray.Q(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.CastClear(q);
    }

    public int FindPath(Vector3 targetB)
    {
        PathLocation = 0;
        PathStatus = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(B, targetB, _path, Visible, lifts: true);
        return PathStatus;
    }

    void Step(int set, float vol0, float vol1)
    {
        if (BodyHidden) return;   // a body of its own (SCP-076-2): its model makes its own footfalls
        if (!Sfx.InEarshot(this, 8f)) return;   // 150 people walking about: a sound player each step for nobody
        string f = set == 2 ? $"SFX\\Character\\MTF\\Step{Rand(0, 2) + 1}.ogg" : set == 1 ? $"SFX\\Step\\Run{Rand(0, 2) + 1}.ogg" : $"SFX\\Step\\Step{Rand(0, 2) + 1}.ogg";
        Sfx.Play3D(this, f, 8f, Rnd(vol0, vol1));
    }

    /// <summary>A guard-model NPC who isn't armed (SCP-027-02: security once, not now).</summary>
    public bool NoGun;
    bool _gunChecked;

    void PhysicsTick(double delta)   // (_PhysicsProcess: NpcHuman.0First.cs)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.NpcHuman");
        if (_grudgeT > 0) _grudgeT--;
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && _grudgeT <= 0 && (--_retargetIn <= 0 || _pl == null || _pl.KillTimer < 0) && RetargetPlayer) { _retargetIn = 8; _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl; }
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        // every guard starts with a P90 in its pack if it hasn't been given one (user 2026-12-11): the annex's own
        // guards (SCP-010, 016, 030...) were made without the population's loadout
        if (!_gunChecked)
        {
            _gunChecked = true;
            if (Type == Kind.Guard && !NoGun && !IsDead && Gun == null)
            {
                Population.Give(this, ScpcbD.World.Guns.P90Name, ScpcbD.World.Guns.P90, ScpcbD.World.Guns.P90Mag, 0);
                Population.Give(this, ScpcbD.World.Guns.MagName, ScpcbD.World.Guns.Mag, ScpcbD.World.Guns.P90Mag);
            }
        }
        if (IsDead && (CollisionLayer != 0 || CollisionMask != 1)) { CollisionLayer = 0; CollisionMask = 1; } // CB EntityType HIT_DEAD: only the map (the player can't shove a body along)
        if (IsDead && WearsScp) DropCollar();
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (!_coasted) using (ScpcbD.Core.LoadProf.T("h.pose")) PoseIfSeen();
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add(ScpcbD.Core.Prof.Detail ? $"NpcHuman {Name} {Type} s{State} path{PathStatus} dead{IsDead}" : "NpcHuman", __t);
    }

    // a body bleeds a pool onto the floor under it (user request 2026-12-09): CB's decal 3, the one it
    // lays under its own corpses, growing out once the body has gone down
    float _deadFor;
    bool _pooled;
    void BloodPool()
    {
        if (!IsDead || _pooled || !IsInsideTree() || !ScpcbD.World.VisualStreamer.VisibleInTree(this)) return;
        if ((_deadFor += 1) < 70) return;   // let it finish falling
        _pooled = true;
        var at = GlobalPosition;
        if (_skel != null && _neckBone >= 0) at = at.Lerp((_skel.GlobalTransform * _skel.GetBoneGlobalPose(_neckBone)).Origin, 0.5f); // under the chest
        at.Y = GlobalPosition.Y + 0.3f;
        Decals.SpawnOnFloor(this, 3, at, 0.08f)?.Grow(0.0007f, (float)(0.32 + System.Random.Shared.NextDouble() * 0.12));
    }

    void PhysicsBody(double delta)
{
        _coasted = false;
        BloodPool();
        const float fps = 1f;
        UpdateBlink();
        MeleeTick();
        float move = 0;
        float prev = Frame;
        long __b = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        if (PdState > 0 && !IsDead) move = PdTick(prev);
        // talked to: stop, turn to face whoever's talking and hold it while they talk (user 2026-12-16)
        else if (FaceTalker > 0 && !IsDead && KnockedOut <= 0)
        {
            if (!(ScpcbD.Annex.Annex.Current?.Ui.DialogOpen ?? false)) FaceTalker -= 1;
            TurnTo(PlayerPos, 5);
            if (Type == Kind.Guard) Animate(77, 201, 0.2f); else Animate(210, 235, 0.1f);
        }
        else if (CompelAt is { } compel && !IsDead && KnockedOut <= 0) move = CompelTick(compel, prev);
        // State 99: driven from outside (SCP-010's collar sets speed and animation itself); CB's guard
        // update fell through to its idle pose every tick, so collared guards slid along unanimated
        else if (State == 99 && !IsDead && KnockedOut <= 0) { }
        // a driven body (an annex host, a collared guard) that dies still falls down (user 2026-12-11: SCP-027's
        // host stayed standing)
        else if (State == 99 && IsDead && !Autonomous) { Gravity = true; if (Type == Kind.Guard) { if (Frame < 288) { Animate(249, 287, 0.3f, false); if (Frame >= 286.9f) SetFrame(288); } } else Animate(1, 19, 0.25f, false); }
        else if (Autonomous) { BrainTick(ref move, prev); if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(npc brain)", __b); if (!IsDead) { uint cl = KnockedOut > 0 ? 0u : 8u, cm = KnockedOut > 0 ? 1u : 1u | DoorNode.DoorLayer | 4; if (cl != _clWas || cm != _cmWas || ((ScpcbD.Core.Tick.Frame + Iid) & 7) == 0) { _clWas = cl; _cmWas = cm; if (CollisionLayer != cl) CollisionLayer = cl; if (CollisionMask != cm) CollisionMask = cm; } } }
        else if (Type == Kind.Guard) UpdateGuard(ref move, prev);
        else UpdateD(ref move, prev);
        // coasting (CoastTick has walked it on): on its feet, nothing pushing it, it has nothing more to do till its next full tick
        if (Autonomous && _coasted && DropSpeed == 0 && ExtraMove == 0 && _sink < 0 && PdState <= 0 && !IsDead && KnockedOut <= 0)
        {
            if (_sinkAge < 70 * 4) _sinkAge++;
            return;
        }
        _coasted = false;
        move += ExtraMove; ExtraMove = 0;
        if (Sinkhole(ref move)) return;

        var me = B; var pl = PB;
        bool falls = false;
        if (Gravity && !Anchored && PdState <= 0 && base.Visible && !Vanished)   // (someone an SCP took is kept far below, out of sight)
        {
            falls = NpcMotion.Falls(this, !IsDead, out bool back);
            if (back) { _route.Clear(); DropSpeed = 0; }
        }
        if (Gravity && (falls || PdState > 0 || new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f)) DropSpeed = Mathf.Max(DropSpeed - 0.005f * fps, -0.2f);
        else DropSpeed = 0;
        float ya = Mathf.DegToRad((_moveYaw ?? _yaw) + 90); // (backing away from 173: going one way, facing another)
        Velocity = new Vector3(Mathf.Cos(ya) * move, DropSpeed, -Mathf.Sin(ya) * move) * K * 70f;
        if (Mathf.Abs(move) < 0.0005f && !Anchored) Velocity += Nudge();
        long __s = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        // a body on the floor stays where it fell (user report 2026-12-09: bodies could be moved): it
        // only collides with the map (above) and only ever falls, never slides sideways
        if (IsDead || KnockedOut > 0) { Velocity = new Vector3(0, Velocity.Y, 0); if (IsOnFloor() && DropSpeed > -0.01f) Velocity = Vector3.Zero; }
        if (Velocity != Vector3.Zero) using (ScpcbD.Core.LoadProf.T("h.slide")) NpcMotion.Slide(this);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(npc slide)", __s);
        if (AnimByMotion && State == 99 && !IsDead && KnockedOut <= 0)
        {
            var now = GlobalPosition;
            var d = now - _motionFrom; d.Y = 0;
            float v = _motionInit ? d.Length() / K : 0;   // Blitz units this tick
            _motionFrom = now; _motionInit = true;
            _motionV = Mathf.Lerp(_motionV, v, 0.3f);
            if (Type == Kind.Guard) { if (_motionV < 0.004f) Animate(77, 201, 0.2f); else if (_motionV > 0.024f) Animate(39, 76, _motionV * 40); else Animate(1, 38, _motionV * 40); }
            else { if (_motionV < 0.004f) Animate(210, 235, 0.1f); else if (_motionV > 0.024f) Animate(301, 319, _motionV * 18); else Animate(236, 260, _motionV * 18); }
        }
        if (IsOnFloor()) DropSpeed = 0;

        // (written only when it changes: a write moves the whole skeleton under it, and most people are standing about)
        var face = new Vector3(0, Mathf.DegToRad(_yaw), 0);
        if (Rotation != face) Rotation = face;
        PlaceModel();
    }

    /// <summary>The model in the body: lowered to the floor and turned to face the way it walks (also for a co-op
    /// joiner's puppet, which never runs its own tick: one made after the joiner loaded floated, facing backwards).</summary>
    uint _clWas = uint.MaxValue, _cmWas = uint.MaxValue;   // what they were last set to (looked at again every eighth tick, in case something else changed them)
    void PlaceModel()
    {
        if (_obj == null) return;
        // D: obj at y-0.32 turned yaw-180; guard: y-0.2 turned yaw+180.
        Vector3 at = new(0, (Type == Kind.Guard ? -0.2f : -0.32f) * K, 0), turn = new(0, Mathf.Pi, 0);
        if (BodyHidden && _obj.Visible) _obj.Visible = false;
        // CB's guard death ends slumped sitting: a driven body topples on over onto its back from there
        if (DeadTip > 0)
        {
            float t = Mathf.SmoothStep(0, 1, DeadTip);
            turn = new Vector3(TipAngle * t, Mathf.Pi, 0);
            at += new Vector3(0, TipDrop * t, TipBack * t) * K;
        }
        // a module posing the whole body (SCP-074's host curled on his side): the model turned and shifted as a piece
        if (ModelTilt is { } mt) { turn = mt; at += ModelShift; }
        // knocked out: still breathing, the body rising and falling a little (user 2026-12-13)
        if (KnockedOut > RiseTicks && !Rising && !IsDead) at += Vector3.Up * 0.008f * (0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 640f + GetInstanceId() % 7));
        if (_obj.Position != at) _obj.Position = at;
        if (_obj.Rotation != turn) _obj.Rotation = turn;
        if (ModelScale != 1 || ModelBulk != 1)
        {
            _objScale0 ??= _obj.Scale;
            var size = _objScale0.Value * ModelScale * new Vector3(ModelBulk, 1, ModelBulk);
            if (!_obj.Scale.IsEqualApprox(size)) _obj.Scale = size;
        }
    }
    public float DeadTip;
    /// <summary>The body drawn this much bigger or smaller, about the feet (SCP-105 is 1.54 m tall).</summary>
    public float ModelScale = 1;
    /// <summary>Width and depth on top of ModelScale: a heavier build (SCP-082).</summary>
    public float ModelBulk = 1;
    Vector3? _objScale0;
    /// <summary>The CB body is hidden: a module draws its own (SCP-076-2's AbleModel) as a child of the NPC.</summary>
    public bool BodyHidden;
    public Node3D? BodyNode => _obj;
    /// <summary>When set, the model's local rotation (radians, applied in place of the usual turn) and an extra shift
    /// (metres): lets a module lay a held pose on its side, e.g. a crouch rolled over into a curled-up body.</summary>
    public Vector3? ModelTilt;
    public Vector3 ModelShift;

    // ---- the player squeezing past (user 2026-12-13: "moving against an npc should slightly move them if they are
    // standing still, allowing the player to pass by them"): someone standing still who the player walks into steps
    // aside, mostly out of the player's way, a little ahead of them
    /// <summary>Never shoved aside by the player walking into it (a body posed on the floor, SCP-074's Dr. Iwu).</summary>
    public bool Anchored;

    Vector3 Nudge()
    {
        var pp = Player.GlobalPosition;
        if (IsDead || KnockedOut > 0 || Player.KillTimer < 0) return Vector3.Zero;
        var d = (GlobalPosition - pp) with { Y = 0 };
        float dist = d.Length();
        if (dist > 1.2f || dist < 1e-3f || Mathf.Abs(GlobalPosition.Y - pp.Y) > 1.2f) return Vector3.Zero;   // (the two bodies touch at ~0.95 m)
        // where the player is trying to go (their own body stops them against ours, so their actual motion is nil)
        var dir = Player.WishDir with { Y = 0 };
        if (dir.LengthSquared() < 0.25f) return Vector3.Zero;
        dir = dir.Normalized(); var to = d / dist;
        if (dir.Dot(to) < 0.2f) return Vector3.Zero;   // not walking into them
        var side = new Vector3(-dir.Z, 0, dir.X); if (side.Dot(to) < 0) side = -side;
        float press = Mathf.Clamp((1.2f - dist) / 0.25f, 0.3f, 1f);
        return (side * 0.85f + dir * 0.35f).Normalized() * 1.1f * press;   // metres a second
    }
    public static float TipAngle = 1.35f, TipDrop = 0.0f, TipBack = 0.0f;

    // ---------------------------------------------------------------- SCP-106's sinkholes
    // (user report 2026-12-09: NPCs walked over the holes unharmed) Like the player: within 2 units of
    // the middle the corroded floor drags at their feet; within half a unit they sink into it and are
    // gone into the pocket dimension. Scientists and guards steer round (Brain: AvoidHoles).

    float _sink = -1, _sinkAge;

    bool Sinkhole(ref float move)
    {
        if (_sink >= 0)
        {
            // going down: sink through the floor, then gone
            _sink += 1;
            CollisionLayer = 0; CollisionMask = 0; Velocity = Vector3.Zero;
            GlobalPosition += Vector3.Down * 0.012f;
            if (_sink > 150) EnterPocketDimension(); // alive, into the hub (NpcHuman.Pd.cs)
            return true;
        }
        if (_sinkAge < 70 * 4) _sinkAge++;
        if (IsDead || ScpcbD.Game.Events.EventSystem.Sinkholes.Count == 0) return false;
        var g = GlobalPosition;   // one engine call, not three per hole
        foreach (var h in ScpcbD.Game.Events.EventSystem.Sinkholes)
        {
            if (Mathf.Abs(g.Y - h.Y) > 2.5f) continue;
            float d = new Vector2(g.X - h.X, g.Z - h.Z).Length() / K; // Blitz units, as the event measures
            if (d >= 2.0f) continue;
            move *= Mathf.Clamp(d / 2f, 0.35f, 1f);
            if (d < 0.5f && _sinkAge < 70 * 4)
            {
                // spawned on the hole (a junction's middle waypoint): put them by its edge instead
                var away = new Vector2(GlobalPosition.X - h.X, GlobalPosition.Z - h.Z);
                if (away.LengthSquared() < 1e-4f) away = Vector2.Right;
                away = away.Normalized() * (1.2f * K);
                GlobalPosition = new Vector3(h.X + away.X, GlobalPosition.Y, h.Z + away.Y);
                return false;
            }
            if (d < 0.5f)
            {
                _sink = 0; KnockedOut = 0; CompelAt = null; ReachR = ReachL = null;
                Sfx.Play3D(this, "SFX\\Room\\SinkholeFall.ogg", 12);
                Sfx.Play3D(this, $"SFX\\Character\\D9341\\Damage{Rand(1, 4)}.ogg", 10);
                if (Type == Kind.Guard) SetFrame(249); else SetFrame(1);
                if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0) GD.Print($"[106] {Name} fell into a sinkhole");
                return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- compulsion
    // An SCP's pull (012's composition, ...): the NPC walks straight to a point and stays there,
    // facing CompelLook, whatever its brain wanted. CompelHeld counts ticks spent there.

    /// <summary>Where something compels this NPC to go (null = free).</summary>
    public Vector3? CompelAt;
    /// <summary>What it faces once there (defaults to CompelAt).</summary>
    public Vector3? CompelLook;
    public float CompelHeld;
    float _compelBest = 999, _compelStuck;
    Vector3 _compelLast;

    public void Compel(Vector3 at, Vector3? look = null) { CompelAt = at; CompelLook = look; CompelHeld = 0; _compelBest = 999; _compelStuck = 0; }
    public void Release() { CompelAt = null; CompelLook = null; CompelHeld = 0; }

    float CompelTick(Vector3 at, float prev)
    {
        var d = new Vector2(at.X - GlobalPosition.X, at.Z - GlobalPosition.Z);
        // as close as it gets (something in the way, it isn't moving any more): that counts as there
        if (CompelHeld == 0)
        {
            if (GlobalPosition.DistanceTo(_compelLast) < 0.006f) _compelStuck++; else _compelStuck = 0;
            _compelLast = GlobalPosition;
        }
        if (d.Length() > 0.5f && _compelStuck < 45 && CompelHeld == 0)
        {
            _yaw = CurveAngle(Mathf.RadToDeg(Mathf.Atan2(-d.X, d.Y * -1)), _yaw, 6);
            CurrSpeed = Units.CurveValue(0.011f, CurrSpeed, 10);
            if (Type == Kind.Guard) Animate(1, 38, CurrSpeed * 40); else Animate(236, 260, CurrSpeed * 18);
            CompelHeld = 0;
            return CurrSpeed;
        }
        var l = (CompelLook ?? at) - GlobalPosition;
        if (l.X * l.X + l.Z * l.Z > 0.0004f) _yaw = CurveAngle(Mathf.RadToDeg(Mathf.Atan2(-l.X, -l.Z)), _yaw, 8);
        CurrSpeed = 0;
        if (Type == Kind.Guard) Animate(77, 201, 0.2f); else Animate(210, 235, 0.1f);
        CompelHeld += 1;
        return 0;
    }

    void UpdateD(ref float move, float prev)
    {
        switch ((int)State)
        {
            case 0: CurrSpeed = Units.CurveValue(0, CurrSpeed, 5); Animate(210, 235, 0.1f); break;
            case 1:
                CurrSpeed = State2 == 1 ? Units.CurveValue(Speed * 0.7f, CurrSpeed, 20) : Units.CurveValue(0.015f, CurrSpeed, 5);
                Animate(236, 260, CurrSpeed * 18);
                break;
            case 2: CurrSpeed = Units.CurveValue(0.03f, CurrSpeed, 5); Animate(301, 319, CurrSpeed * 18); break;
        }
        if (State2 != 2 && CurrSpeed > 0.01f)
        {
            if (State == 1 && ((prev < 244 && Frame >= 244) || (prev < 256 && Frame >= 256))) Step(0, 0.3f, 0.5f);
            if (State == 2 && ((prev < 309 && Frame >= 309) || (prev <= 319 && Frame <= 301 && prev > Frame))) Step(1, 0.3f, 0.5f);
        }
        if (Frame == 19 || Frame == 60) IsDead = true;
        move = CurrSpeed;
    }

    void UpdateGuard(ref float move, float prev)
    {
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        switch ((int)State)
        {
            case 1: case 11:
                {
                    if (Frame < 39 || (Frame > 76 && Frame < 245) || (Frame > 248 && Frame < 302) || Frame > 344)
                    {
                        Animate(345, 357, 0.2f, false);
                        if (Frame >= 356) SetFrame(302);
                    }
                    if (Player.KillTimer < 0) { State = 0; break; }
                    bool hunt = State == 11;
                    // ShootAccuracy 0.4 (+0.5 aggressive); at Gate B they see 21 units and aim by how slow you are
                    bool gateB = !hunt && Facility.PlayerRoom?.Template.Name == "exit1";
                    float accuracy = Mathf.Min(0.4f + 0.5f * ScpcbD.Core.Difficulty.Aggro, 0.95f), detect = 11;
                    if (gateB) { detect = 21; accuracy = Rand(1, 8 - ScpcbD.Core.Difficulty.Aggressive * 4) < 2 ? 0.03f : 0; accuracy += 0.5f - Player.CurrSpeed * 20; }
                    bool sees = hunt ? dist < 11 && Visible(me, pl) : dist < detect;
                    if (sees)
                    {
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        if (Reload == 0)
                        {
                            if (Visible(me + new Vector3(0, 0.8f, 0), pl) || State3 == 1)
                            {
                                string room = Facility.PlayerRoom?.Template.Name ?? "";
                                bool insta = !hunt && room == "start";
                                string msg = room == "start" && !hunt
                                    ? "Subject D-9341. Cause of death: Gunshot wound to the head. The surveillance tapes confirm that the subject was terminated by Agent Ulgrin shortly after the site lockdown was initiated."
                                    : room == "exit1" && !hunt ? "\"Agent G. to control. Eliminated a Class D escapee in Gate B's courtyard.\"" : "";
                                Sfx.Play3D(this, "SFX\\General\\Gunshot.ogg", 35);
                                Player.Shot(hunt ? 1.0f : accuracy, insta, msg);
                                Reload = 7;
                            }
                            else CurrSpeed = Speed;
                        }
                        if (Reload > 0 && Reload <= 7) Animate(245, 248, 0.35f);
                        else if (Frame < 302) Animate(302, 344, 0.35f);
                    }
                    else if (!hunt) { Animate(302, 344, 0.35f); }
                    else FollowPath(ref move, 39, 76, () => { if (PathTimer == 0) FindPath(pl + new Vector3(0, 0.5f, 0)); });
                    break;
                }
            case 2:
                Animate(245, 248, 0.35f);
                if (Reload == 0) { Sfx.Play3D(this, "SFX\\General\\Gunshot.ogg", 20); Reload = 7; }
                break;
            case 3:
                if (PathStatus == 2) { State = 0; CurrSpeed = 0; }
                else if (PathStatus == 1) FollowPath(ref move, 1, 38, null);
                else { CurrSpeed = 0; State = 4; }
                break;
            case 4:
                Animate(77, 201, 0.2f);
                if (Rand(400) == 1) Angle = Rnd(-180, 180);
                _yaw = CurveAngle(Angle + Mathf.Sin(Time.GetTicksMsec() / 50f * Mathf.Pi / 180f) * 2, _yaw, 150);
                if (dist < 15)
                {
                    float d = Mathf.Wrap(YawTo(me, pl) - _yaw, 0, 360);
                    if ((d < 90 || d > 270) && Visible(me, pl)) State = 1;
                }
                break;
            case 5:
                {
                    _yaw = CurveAngle(YawTo(me, new Vector3(EnemyX, me.Y, EnemyZ)) + Angle, _yaw, 20);
                    float d = new Vector2(me.X - EnemyX, me.Z - EnemyZ).Length();
                    Animate(1, 38, CurrSpeed * 40);
                    CurrSpeed = d > 2 || d < 1 ? Units.CurveValue(Speed * Mathf.Sign(d - 1.5f) * 0.75f, CurrSpeed, 10) : Units.CurveValue(0, CurrSpeed, 10);
                    move = CurrSpeed;
                    break;
                }
            case 7: case 9: Animate(77, 201, 0.2f); break;
            case 8: break;
            case 10:
                Animate(1, 38, CurrSpeed * 40);
                CurrSpeed = Units.CurveValue(Speed * 0.7f, CurrSpeed, 20);
                move = CurrSpeed;
                break;
            case 12:
                if (Frame < 39 || (Frame > 76 && Frame < 245) || (Frame > 248 && Frame < 302) || Frame > 344) { Animate(345, 357, 0.2f, false); if (Frame >= 356) SetFrame(302); }
                if (Frame < 345) Animate(302, 344, 0.35f);
                _yaw = CurveAngle(State2 == 1 ? YawTo(me, pl) : Angle, _yaw, 10);
                break;
            case 13: Animate(202, 244, 0.35f); break;
            case 14:
                if (PathStatus == 2) { State = 13; CurrSpeed = 0; }
                else if (PathStatus == 1) FollowPath(ref move, 39, 76, null);
                else { CurrSpeed = 0; State = 13; }
                break;
            default:
                if (Rand(400) == 1) PrevState = Rnd(-30, 30);
                PathStatus = 0;
                Animate(77, 201, 0.2f);
                _yaw = CurveAngle(Angle + PrevState + Mathf.Sin(Time.GetTicksMsec() / 50f * Mathf.Pi / 180f) * 2, _yaw, 50);
                break;
        }
        if (CurrSpeed > 0.01f && ((prev < 5 && Frame >= 5) || (prev < 23 && Frame >= 23) || (prev < 43 && Frame >= 43) || (prev < 61 && Frame >= 61))) Step(2, 0.5f, 0.7f);
        if (Frame > 286.5f && Frame < 288.5f) IsDead = true;
        Reload = Mathf.Max(0, Reload - 1);
    }

    void FollowPath(ref float move, float a0, float a1, System.Action? whenNoPath)
    {
        if (PathStatus == 1)
        {
            if (_path[PathLocation] == null) { if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; } else PathLocation++; return; }
            var w = _path[PathLocation]!;
            _yaw = CurveAngle(YawTo(B, w.B), _yaw, 20);
            Animate(a0, a1, CurrSpeed * 40);
            CurrSpeed = Units.CurveValue(Speed * 0.7f, CurrSpeed, 20);
            move = CurrSpeed;
            if (B.DistanceTo(w.B) < 0.2f) PathLocation++;
        }
        else whenNoPath?.Invoke();
    }
}
