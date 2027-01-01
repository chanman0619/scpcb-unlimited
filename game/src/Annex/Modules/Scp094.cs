using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-094 "Miniature Event Horizon" (rewritten by Quikngruvn). Keter, lore Level 4: Heavy Containment, Level 4. A 20 x 20 m
/// hall built round it: a reinforced plexiglass cube with the 163 cm black sphere hovering 3 m up; tether anchors on the hall
/// walls with harness clips; the cube door opened only from the O5 control panel (an Omni card); the guard post with its tranq
/// rack; the "GROWTH: +3 mm THIS MONTH" chart.
/// The lure: in the hall unclipped, every other sound dulls under its nature-and-static hum, the view slowly turns to it and
/// your steps drift toward it; leaving the hall breaks it; a clipped harness keeps you safe but on a short line. Wandering
/// D-class and scientists are now and then drawn in (the guards try to tranq them first). Touching it = gone for good: the
/// player ("You are gone." - a unique ending), thrown items, bodies, and - once the cube door is open - the SCPs that cross
/// the floor (049, 096, 939, 049-2, others; not 173, not 106). Approved as proposed 2026-12-17.
/// </summary>
public sealed partial class Scp094 : AnnexModule
{
    public override string Number => "094";
    public override string Title => "Miniature Event Horizon";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 20f;
    public override float Depth => 24f;
    public override int EntranceKey => 4;   // lore Level 4

    const float H = 8f, PostZ = 3.5f, Half = 3.5f, Tether = 6.5f;
    static readonly Vector3 CubeC = new(0, 0, 14f);
    static readonly Vector3 Sphere = CubeC + new Vector3(0, 3.8f, 0);   // 163 cm across, its underside 3 m up
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _door = null!;
    bool _doorOpen;
    float _doorT;
    float _lure;              // 0..1 how hard it has you
    int _clip = -1;           // which anchor the harness is clipped to
    readonly Vector3[] _anchors = { new(-9.9f, 1.3f, 7f), new(-9.9f, 1.3f, 19f), new(9.9f, 1.3f, 7f), new(9.9f, 1.3f, 19f) };   // the hall walls (Width 20)
    AudioStreamPlayer? _hum;
    float _npcT = 70 * 90;
    NpcHuman? _drawn;
    bool _gone;
    readonly HashSet<Node3D> _taken = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.9f, 0, CubeC.Z - Half + 0.45f), Sphere);   // inside the cube: through the glass it greys out
    public override float? PhotoFov => 55f;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        _doorOpen = false; _doorT = 0; _lure = 0; _clip = -1; _gone = false; _taken.Clear();
        foreach (var x in new[] { -6f, 6f }) foreach (var z in new[] { 7f, 14f, 21f }) Kit.Light(new Vector3(x, H - 0.2f, z), new Color(0.9f, 0.95f, 1f), 0.65f, 10);

        // ---- the guard post (front left) with the tranq rack, the growth chart, the O5 panel
        Partition(new Vector3(-hw, 0, PostZ), new Vector3(-hw + 5, 0, PostZ), 3.0f, wall, new AnnexKit.Hole(1.2f, 2.6f, 1.0f, 2.2f, Glass: true));
        Partition(new Vector3(-hw + 5, 0, WallT / 2), new Vector3(-hw + 5, 0, PostZ), 3.0f, wall, new AnnexKit.Hole(1.0f, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        // the O5 control room: up/down leaves, shut at the start (user 2026-12-18)
        // the partition starts at WallT / 2, so its hole does too (user 2026-12-18: "the door does not fit its frame")
        var post = Door(new Vector3(-hw + 5, 0, WallT / 2 + 1.0f + Annex.DoorHoleW / 2), 90, 0, open: false);
        post.Vertical = true;
        // the leaves rise 3.6 m: a shutter housing over the 3 m partition takes them in
        Kit.Box(new Vector3(-hw + 5, 3.07f + 1.25f, WallT / 2 + 1.0f + Annex.DoorHoleW / 2), new Vector3(WallT + 0.04f, 2.5f, Annex.DoorHoleW + 0.5f), AnnexKit.Mat("metal3.jpg"), 1f, true);
        Kit.Box(new Vector3(-hw + 5, 3.07f + 2.52f, WallT / 2 + 1.0f + Annex.DoorHoleW / 2), new Vector3(WallT + 0.1f, 0.04f, Annex.DoorHoleW + 0.56f), AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.6f), 1f, false);   // a yellow cap
        Kit.Box(new Vector3(-hw + 2.5f, 3.03f, PostZ / 2 + WallT / 4), new Vector3(5f, 0.06f, PostZ - WallT / 2), AnnexKit.Mat("ceiling.jpg"), 2f, true);
        Model("desk", new Vector3(-hw + 2.5f, 0, PostZ - 0.6f), 0, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 2.5f, 0, PostZ - 1.3f), 180);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-hw + 2.0f, 0.78f, PostZ - 0.45f), 180, 1f, false);
        Model("rack094", new Vector3(-hw + 0.08f, 0, 1.6f), 90);
        if (!Annex.PhotoMode)
        {
            Kit.Collider(new Vector3(-hw + 0.15f, 0.85f, 1.6f), new Vector3(0.08f, 0.03f, 0.8f));   // the rack's lower bar
            Item("Tranquilizer Pistol", "tranq027", new Vector3(-hw + 0.15f, 0.885f, 1.6f));
            Item("Tranquilizer Dart", "dart027", new Vector3(-hw + 2.1f, 0.8f, PostZ - 0.7f));
            Item("Tranquilizer Dart", "dart027", new Vector3(-hw + 2.2f, 0.8f, PostZ - 0.65f));
        }
        WallMount(Kit.Plate("SCP-094\nGROWTH: +3 mm THIS MONTH\n(DIAMETER 163.4 cm)", new Vector3(-hw + 0.004f, 1.7f, 2.8f), 90, 0.55f, AnnexPlates.Style.White), "094 chart");
        // on the control room's front wall, well away from the door's own button on the partition (user 2026-12-18)
        Model("o5panel094", new Vector3(-hw + 3.2f, 1.2f, WallT + 0.004f), 0);
        WallMount(Kit.Plate("O5 CONTROL\nCUBE DOOR\nOMNI CARD ONLY", new Vector3(-hw + 3.2f, 1.8f, WallT + 0.004f), 0, 0.35f, AnnexPlates.Style.Danger), "094 o5");
        ClickBox(new Vector3(-hw + 3.2f, 1.2f, WallT + 0.08f), new Vector3(0.18f, 0.2f, 0.1f), 1.4f, O5Panel);
        Doc("Document SCP-094", DocText, new Vector3(-hw + 3.0f, 0.79f, PostZ - 0.55f));
        Doc("Incident Log 094-17", Incident, new Vector3(-hw + 2.8f, 0.79f, PostZ - 0.75f));

        // ---- the cube and the sphere
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 0.95f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var frame = AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.34f), 0.55f, 0.4f);
        float ch = 7f, t = 0.06f;
        foreach (var (c, s) in new[] {
            (CubeC + new Vector3(0, ch / 2 + 0.0025f, Half), new Vector3(Half * 2, ch - 0.005f, t)), (CubeC + new Vector3(-Half, ch / 2 + 0.0025f, 0), new Vector3(t, ch - 0.005f, Half * 2)),
            (CubeC + new Vector3(Half, ch / 2 + 0.0025f, 0), new Vector3(t, ch - 0.005f, Half * 2)), (CubeC + new Vector3(0, ch, 0), new Vector3(Half * 2, t, Half * 2)) })
            Kit.Box(c, s, glass, 1f, true);
        // the front face, round the door
        Kit.Box(CubeC + new Vector3(-(Half + 0.7f) / 2, ch / 2 + 0.0025f, -Half), new Vector3(Half - 0.7f, ch - 0.005f, t), glass, 1f, true);
        Kit.Box(CubeC + new Vector3((Half + 0.7f) / 2, ch / 2 + 0.0025f, -Half), new Vector3(Half - 0.7f, ch - 0.005f, t), glass, 1f, true);
        Kit.Box(CubeC + new Vector3(0, (ch + 2.4f) / 2, -Half), new Vector3(1.4f, ch - 2.4f, t), glass, 1f, true);
        _door = new Node3D { Position = CubeC + new Vector3(0, 0, -Half - 0.08f) };
        Root.AddChild(_door);
        Kit.Box(new Vector3(0, 1.2025f, 0), new Vector3(1.4f, 2.395f, 0.05f), glass, 1f, true, _door);
        Kit.Box(new Vector3(0, 2.42f, 0), new Vector3(1.44f, 0.05f, 0.07f), frame, 1f, false, _door);
        foreach (var x in new[] { -Half, Half }) foreach (var z in new[] { -Half, Half })
            Kit.Box(CubeC + new Vector3(x, ch / 2, z), new Vector3(0.12f, ch, 0.12f), frame, 1f, false);
        Model("sphere094", Sphere);
        WallMount(Kit.Plate("DANGER - DO NOT ENTER THE HALL\nUNLESS CLIPPED TO A TETHER POINT", new Vector3(2.5f, 2.4f, WallT + 0.004f), 0, 0.9f, AnnexPlates.Style.Danger), "094 warn");

        // ---- tether anchors
        for (int i = 0; i < _anchors.Length; i++)
        {
            int k = i;
            var a = _anchors[i];
            Model("anchor094", a with { X = Mathf.Sign(a.X) * (hw - 0.004f) }, a.X < 0 ? 90 : 270);
            WallMount(Kit.Plate("TETHER\nPOINT " + (i + 1), new Vector3(Mathf.Sign(a.X) * (hw - 0.004f), 1.85f, a.Z), a.X < 0 ? 90 : 270, 0.3f, AnnexPlates.Style.Caution), "094 tether");
            Click(a with { X = Mathf.Sign(a.X) * (hw - 0.15f) }, 1.6f, () => ClipTo(k));
        }

        DressHall(hw);

        // the label photo: light the far wall so the black sphere stands out against it
        if (Annex.PhotoMode) { Kit.Light(new Vector3(0, 3.8f, Depth - 1.2f), new Color(0.95f, 0.97f, 1f), 6f, 16, false, false); Kit.Light(new Vector3(-2.5f, 1.2f, CubeC.Z - Half - 1.5f), new Color(1f, 0.95f, 0.88f), 1.6f, 9, false, false); return; }   // backlit (the black sphere on a lit wall) and a low fill on the cube
        _hum = new AudioStreamPlayer { Stream = Looped(AnnexMesh.AssetPath("hum094.wav")), Bus = "Master", VolumeDb = -80, Autoplay = true };
        _hum.SetMeta(Sn.Of("direct"), true);   // above its own dulling of every other sound
        Root.AddChild(_hum);
        BuildRope();
    }

    static AudioStream? Looped(string path)
    {
        var s = Sfx.Get(path);
        if (s is AudioStreamWav w) { w = (AudioStreamWav)w.Duplicate(); w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); return w; }
        return s;
    }

    void O5Panel()
    {
        // the cube is O5 business: an Omni card, or anything that passes for one (SCP-005, a smart wallet set to Omni) (user 2026-12-18)
        // the card has to be used on the slot, like a door's reader: one sitting in the inventory doesn't count (user 2026-12-18:
        // "still useable with no keycard" - the test wing's kit carries an Omni card)
        var held = Inv.SelectedItem;
        if (held != null && Inv.KeyLevelOf(held) >= 0 && Inv.KeyLevelOf(held) < 6)
        {
            Sfx.Play2D(A, "SFX\\Interact\\KeyCardUse2.ogg");
            Inv.SelectedItem = null;
            Say("The card goes into the slot. A red light: \"O5 AUTHORISATION ONLY - OMNI CARD REQUIRED\".", 4); return;
        }
        if (held == null || Inv.KeyLevelOf(held) < 6)
        { Say("An O5 control panel. A card slot, a red key-guarded lever. \"O5 AUTHORISATION ONLY - OMNI CARD REQUIRED\". (Hold the card and click.)", 4); return; }
        Sfx.Play2D(A, "SFX\\Interact\\KeyCardUse1.ogg");
        Inv.SelectedItem = null;
        _doorOpen = !_doorOpen;
        Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(-Width / 2 + 3.2f, 1.2f, WallT + 0.1f), 6);
        Sound("SFX\\Door\\BigDoorStartsOpenning.ogg", CubeC + new Vector3(0, 1, -Half), 16, 0.7f);
        Say(_doorOpen ? "You turn the key. Out in the hall, the cube's door slides open. The hum swells." : "The cube's door slides shut.", 4);
        if (Log) GD.Print($"[094] cube door {(_doorOpen ? "open" : "shut")}");
    }

    void ClipTo(int k)
    {
        if (_clip == k) { _clip = -1; Sound("SFX\\Interact\\PickItem2.ogg", _anchors[k], 4, 0.6f); Say("You unclip the harness.", 2); return; }
        _clip = k;
        Sound("SFX\\Interact\\PickItem2.ogg", _anchors[k], 4, 0.8f);
        Say($"You clip the harness line to tether point {k + 1}. The pull eases to nothing - but the line is short.", 4);
    }

    bool InHall(Vector3 local) => InsideLocal(local) && !(local.X < -Width / 2 + 5 && local.Z < PostZ);

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode || _gone) return;
        float dt = ft / 70f;
        // the door slides sideways
        _doorT = Mathf.MoveToward(_doorT, _doorOpen ? 1 : 0, dt * 0.6f);
        _door.Position = CubeC + new Vector3(_doorT * 1.5f, 0, -Half - 0.08f);

        var p = PlayerLocal;
        bool hall = InHall(p) && Player.KillTimer >= 0;
        if (_clip >= 0 && !hall) _clip = -1;
        if (_clip >= 0) Leash(p);
        UpdateRope();
        float want = hall && _clip < 0 && !Player.CantHear ? Mathf.Clamp(0.35f + (14 - new Vector2(p.X - Sphere.X, p.Z - Sphere.Z).Length()) / 14f, 0, 1) : 0;
        _lure = Mathf.MoveToward(_lure, want, dt * (want > _lure ? 0.06f : 0.5f));
        Dull(Player.IsLocal ? _lure : 0);   // (co-op: the muffling is this machine's sound - only for the one here)
        if (_hum != null) _hum.VolumeDb = Player.IsLocal && _lure > 0.01f ? Mathf.LinearToDb(0.2f + _lure * 0.8f) : -80;
        if (_lure > 0.05f) Pull(p, dt);

        Things(dt);
        Npcs(ft, dt);
    }

    /// <summary>The harness line: you can't go further than its length from the anchor.</summary>
    void Leash(Vector3 p)
    {
        var a = _anchors[_clip];
        var d = new Vector2(p.X - a.X, p.Z - a.Z);
        if (d.Length() <= Tether) return;
        var back = d.Normalized() * Tether;
        Player.GlobalPosition = W(new Vector3(a.X + back.X, p.Y, a.Z + back.Y));
        if (Engine.GetPhysicsFrames() % 120 == 0) Say("The harness line snaps taut.", 2);
    }

    /// <summary>The view turns toward it and the steps drift its way; at its foot, with the door open, it takes you.</summary>
    void Pull(Vector3 p, float dt)
    {
        var to = Sphere - p; to.Y = 0;
        float d = to.Length();
        // turn the view
        var wdir = Root.GlobalBasis * to.Normalized();
        float want = Mathf.RadToDeg(Mathf.Atan2(-wdir.X, -wdir.Z));
        Player.YawDeg = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(Player.YawDeg), Mathf.DegToRad(want), dt * 0.5f * _lure));
        // drift
        var step = to.Normalized() * dt * 0.55f * _lure * _lure;
        bool inside = Mathf.Abs(p.X - CubeC.X) < Half - 0.15f && Mathf.Abs(p.Z - CubeC.Z) < Half - 0.15f;
        if (!inside && !_doorOpen)
        {
            // the plexiglass stops you: drift no closer than its face
            var next = p + step;
            if (Mathf.Abs(next.X - CubeC.X) < Half + 0.4f && Mathf.Abs(next.Z - CubeC.Z) < Half + 0.4f) step = Vector3.Zero;
        }
        if (step.LengthSquared() > 0) Player.GlobalPosition += Root.GlobalBasis * step;
        if (inside && d < 1.3f) Gone();
        else if (inside && Engine.GetPhysicsFrames() % 300 == 0) Say("Your feet are leaving the floor. You don't want to stop it. You do, but you don't.", 4);
    }

    void Gone()
    {
        _gone = true;
        _clip = -1; UpdateRope();
        Dull(0);
        Sfx.Play2D(A, AnnexMesh.AssetPath("gone094.wav"), 1f);
        WorldState.EndingNotes.Add("SCP-094: you crossed the floor of the hall, through the open door of the cube, and touched it. There was no body to recover. There never is. SCP-094's diameter was measured the next morning: 163.4 cm. Unchanged.");
        WorldState.SelectedEnding = "SCP-094";
        if (Log) GD.Print("[094] the player is gone");
        Player.KillAs(DeathKind.Vanish, null, "You are gone.");
    }

    // ---------------------------------------------------------------- the audio bus

    static AudioEffectLowPassFilter? _lp, _lpMusic;
    /// <summary>Muffles every sound but its hum (a low-pass on the Sfx and Music buses); 0 removes it.</summary>
    static void Dull(float k)
    {
        int m = AudioServer.GetBusIndex("Sfx"), mu = AudioServer.GetBusIndex("Music");
        if (k <= 0.01f) { Undull(); return; }
        if (_lp == null && m >= 0) { _lp = new AudioEffectLowPassFilter(); AudioServer.AddBusEffect(m, _lp); }
        if (_lpMusic == null && mu >= 0) { _lpMusic = new AudioEffectLowPassFilter(); AudioServer.AddBusEffect(mu, _lpMusic); }
        float hz = Mathf.Lerp(18000, 450, Mathf.Clamp(k * 1.3f, 0, 1));
        if (_lp != null) _lp.CutoffHz = hz;
        if (_lpMusic != null) _lpMusic.CutoffHz = hz;
    }

    /// <summary>Takes the muffling off (leaving the hall, a new game).</summary>
    public static void Undull()
    {
        foreach (var (bus, fx) in new[] { ("Sfx", _lp), ("Music", _lpMusic) })
        {
            int b = AudioServer.GetBusIndex(bus);
            if (fx == null || b < 0) continue;
            for (int i = AudioServer.GetBusEffectCount(b) - 1; i >= 0; i--)
                if (AudioServer.GetBusEffect(b, i) == fx) AudioServer.RemoveBusEffect(b, i);
        }
        _lp = null; _lpMusic = null;
    }

    // ---------------------------------------------------------------- what else it takes

    bool TakeTo(Node3D n, float dt, float speed)
    {
        var l = L(n.GlobalPosition);
        if (!InHall(l)) return false;   // not the control room's desk: the pull doesn't reach through its walls
        bool inside = Mathf.Abs(l.X - CubeC.X) < Half && Mathf.Abs(l.Z - CubeC.Z) < Half;
        if (!_doorOpen && !inside) return false;
        var to = Sphere - l;
        if (!inside)
        {
            // across the floor; the glass stops it, and it slides along the walls round to the open door (user 2026-12-18:
            // "items that get sucked in go thru the glass")
            to.Y = 0;
            var next = l + to.Normalized() * dt * speed;
            var moved = Glass(l, next, dt * speed);
            n.GlobalPosition = W(moved);
            // test check: nothing may get into the cube except through the door gap
            if (Log && Mathf.Abs(moved.X - CubeC.X) < Half && Mathf.Abs(moved.Z - CubeC.Z) < Half && Mathf.Abs(moved.X - CubeC.X) > 0.7f)
                GD.Print($"[094] GLASS LEAK: {n.Name} from {l} to {moved}");
            return false;
        }
        float flat = new Vector2(to.X, to.Z).Length();
        if (flat > 0.6f) to.Y = 0.5f;
        float d = to.Length();
        n.GlobalPosition += Root.GlobalBasis * (to.Normalized() * Mathf.Min(d, dt * speed));
        // under the sphere it is gone (items fall back under their own weight, so they never rose the 3 m to it)
        return L(n.GlobalPosition).DistanceTo(Sphere) < 0.9f || flat < 0.5f;
    }

    /// <summary>A move from 'from' to 'to' (local) outside the cube, kept out of the glass: against a wall it slides along it
    /// toward the front face, and along the front face to the door gap, where it may pass.</summary>
    static Vector3 Glass(Vector3 from, Vector3 to, float step)
    {
        const float Pad = 0.15f, Lane = 0.55f;   // the door gap is 1.4 m: things come through its middle
        float e = Half + Pad;
        float px = from.X - CubeC.X, pz = from.Z - CubeC.Z, nx = to.X - CubeC.X, nz = to.Z - CubeC.Z;
        if (Mathf.Abs(nx) >= e || Mathf.Abs(nz) >= e) return to;             // still clear of the glass
        // which face it is against (a tolerance: positions come back from world space a hair inside the pad - that read as
        // "behind the cube" and the item jumped through the glass, user 2026-12-18)
        const float Tol = 0.05f;
        bool front = pz <= -e + Tol, side = Mathf.Abs(px) >= e - Tol, back = pz >= e - Tol;
        if (!front && !side && !back)
        {
            // already inside the pad (dropped against the glass): it belongs to the nearest face
            float df = pz + e, db = e - pz, ds = e - Mathf.Abs(px);
            if (df <= db && df <= ds) front = true; else if (ds <= db) side = true; else back = true;
        }
        if (front && Mathf.Abs(px) < Lane) return to with { Z = Mathf.Max(to.Z, CubeC.Z - e) };   // in line with the door: in it goes
        if (front) { nz = -e; nx = Mathf.MoveToward(px, 0, step); }          // the front face: along it to the door
        else if (side) { nx = Mathf.Sign(px) * e; nz = pz - step; }           // a side wall: along it to the front corner
        else { nz = e; nx = px + (px < 0 ? -step : step); }                   // the back wall: along it to a side
        return new Vector3(CubeC.X + nx, to.Y, CubeC.Z + nz);
    }

    float _thingsT;
    void Things(float dt)
    {
        if ((_thingsT += dt) < 0.1f) return;
        float step = _thingsT; _thingsT = 0;
        if (Log && Engine.GetPhysicsFrames() % 700 < 7)
            GD.Print($"[094] things: {Inv.WorldItems.Count} world items; near the cube: " + string.Join(" ", Inv.WorldItems.Where(x => GodotObject.IsInstanceValid(x) && L(x.GlobalPosition).DistanceTo(CubeC) < 8).Select(x => L(x.GlobalPosition).ToString("0.0") + (x.Visible ? "" : "(hidden)") + (x.Data.Picked ? "(picked)" : ""))));
        // items lying in the hall, thrown or dropped
        foreach (var it in Inv.WorldItems.ToList())
        {
            if (!GodotObject.IsInstanceValid(it) || !InHall(L(it.GlobalPosition)) || it.Data.Picked || !it.Visible) continue;   // (where it lies first: most are nowhere near)
            if (TakeTo(it, step, 0.8f))
            {
                Inv.WorldItems.Remove(it); Facility.Items.Remove(it); it.QueueFree();
                if (Log) GD.Print($"[094] item reached the sphere: {it.Data.Name}");
                if (PlayerInside) Say("It touches the sphere and is simply not there any more.", 3);
            }
        }
        // bodies and SCPs, only with the door open
        if (!_doorOpen) return;
        var root = NpcHuman.All.FirstOrDefault(GodotObject.IsInstanceValid)?.GetParent();
        if (root == null) return;
        foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(root).Concat(NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && h.IsDead && h.GetParent() == root)).ToList())
        {
            if (c is not Node3D n || _taken.Contains(n) || !n.Visible) continue;
            bool scp = c is Npc049 or Npc096 or Npc939 or NpcZombie or Npc966;   // not 173 (doesn't chase), not 106 (phases)
            bool body = c is NpcHuman { IsDead: true };
            if (!scp && !body) continue;
            if (TakeTo(n, step, scp ? 1.2f : 0.6f))
            {
                _taken.Add(n);
                if (n is NpcHuman gone) gone.Vanish(); else { n.Visible = false; n.ProcessMode = Node.ProcessModeEnum.Disabled; n.GlobalPosition += Vector3.Down * 500; }
                SayNear(W(Sphere), scp ? $"{(n is NpcHuman sh ? sh.DisplayName : n.Name.ToString())} is dragged across the floor, through the door - and is gone." : "A body slides across the floor and vanishes into the sphere.", 4, 25);
                if (Log) GD.Print($"[094] took {n.Name}");
            }
        }
    }

    /// <summary>Now and then a D-class or scientist in the hall walks toward it; a guard nearby tranqs them first.</summary>
    void Npcs(float ft, float dt)
    {
        if (_drawn != null)
        {
            if (!GodotObject.IsInstanceValid(_drawn) || _drawn.IsDead || _drawn.KnockedOut > 0) { if (GodotObject.IsInstanceValid(_drawn)) _drawn.CompelAt = null; _drawn = null; return; }
            var l = L(_drawn.GlobalPosition);
            if (!InsideLocal(l)) { _drawn.CompelAt = null; _drawn = null; return; }
            bool inside = Mathf.Abs(l.X - CubeC.X) < Half && Mathf.Abs(l.Z - CubeC.Z) < Half;
            _drawn.Compel(W(_doorOpen ? CubeC : CubeC + new Vector3(0, 0, -Half - 0.6f)), W(Sphere));
            if (inside && new Vector2(l.X - CubeC.X, l.Z - CubeC.Z).Length() < 1.2f)
            {
                SayNear(_drawn, $"{_drawn.DisplayName} lifts off the floor, arms out, smiling - and is gone.", 5, 25);
                _taken.Add(_drawn);
                _drawn.Vanish();
                _drawn = null;
            }
            return;
        }
        if ((_npcT -= ft) > 0) return;
        _npcT = 70 * Rnd(80, 160);
        var cand = NpcHuman.All.FirstOrDefault(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.KnockedOut <= 0 && n.Type != NpcHuman.Kind.Guard && InHall(L(n.GlobalPosition)) && n.Visible);
        if (cand == null) return;
        var guard = NpcHuman.All.FirstOrDefault(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.Type == NpcHuman.Kind.Guard && n.GlobalPosition.DistanceTo(cand.GlobalPosition) < 15);
        if (guard != null)
        {
            cand.KnockedOut = 70 * 25;
            Sfx.Play3D(guard, "SFX\\General\\BulletHit.ogg", 8, 0.5f);
            SayNear(cand, $"{cand.DisplayName} starts walking toward the cube. A guard's tranquilliser dart drops them before they reach it.", 5, 15);
            return;
        }
        _drawn = cand;
        SayNear(cand, $"{cand.DisplayName} stops, turns toward the sphere, and starts walking.", 4, 15);
        if (Log) GD.Print($"[094] {cand.Name} drawn in");
    }

    public override string Describe() => $"door {(_doorOpen ? "open" : "shut")} lure {_lure:0.00} clip {_clip} drawn {_drawn?.Name ?? "-"} taken {_taken.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "hall": Player.Teleport(W(new Vector3(0, 0, 6f)), Mathf.DegToRad(RootYawDeg)); break;
            case "open": _doorOpen = true; break;
            case "items":   // things dropped all round the cube, the door open: they must all go in by the door
                _doorOpen = true;
                foreach (var (x, z) in new[] { (-2.5f, -4.2f), (2.5f, -4.2f), (-4.3f, 0f), (4.3f, 2.5f), (1.5f, 4.3f), (-3.2f, 3.9f), (3.6f, -3.58f) })
                    Item("Level 1 Key Card", "key1", CubeC + new Vector3(x, 0.2f, z));
                break;
            case "clip": _clip = 0; Player.Teleport(W(_anchors[0] + new Vector3(1.5f, -1.3f, 0)), Mathf.DegToRad(RootYawDeg)); break;
            case "gone": _doorOpen = true; Player.Teleport(W(CubeC + new Vector3(0.5f, 0, 0)), 0); break;
        }
        GD.Print($"[094] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-094

Object Class: Keter

Special Containment Procedures: SCP-094 is contained in a reinforced plexiglass cube, 7 m to a side, in the centre of a 20 x 20 m hall built around it. The cube's door is opened only from the O5 control panel at the guard post (O5 authorisation: Omni card). No personnel may enter the hall unless clipped by harness to one of the four tether points on the hall walls. The hall is to be kept clear of loose objects. SCP-094's diameter is measured monthly.

Description: SCP-094 is a black sphere, currently 163.4 cm in diameter, hovering approximately 3 m above the floor. It reflects no light. Its diameter increases by about 3 mm per month.

Persons in the hall who are not tethered report that ambient sound fades, replaced by a hum described as static mixed with wind and birdsong, and feel compelled to approach SCP-094. The effect ends on leaving the hall. Personnel who have reached SCP-094 have touched it and disappeared, together with their equipment. No trace has been found. Objects and animals brought into contact with it disappear in the same way.

Guard staff are issued tranquiliser weapons to stop personnel who begin to approach the cube.";

    const string Incident = @"Incident Log 094-17

09:14 - Junior researcher [REDACTED] enters the hall to take the monthly measurement. Harness clipped to tether point 2.
09:21 - Measurement taken. Researcher unclips to move to tether point 3.
09:21 - Researcher stops halfway between points. Turns toward the cube. Begins walking.
09:22 - Guard Okoro fires a tranquiliser dart. Researcher falls 4 m from the cube. Recovered.

Researcher's statement: ""It was so quiet. Then I could hear the sea. I haven't heard the sea since I was a child. I just wanted to get a little closer.""

Note: the cube door was shut. Had it been open, the researcher would not have stopped at the glass. Reminder to all staff - nobody unclips between points. Walk the line along the wall.";
}
