using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-087 "The Stairwell" (Zaeyde). Euclid. An Entrance Zone door disguised as a JANITORIAL closet, opened only by
/// the release key (kept in a Level 3 key safe at the security post) turned while a wall panel feeds the release
/// voltage (the panel is on the facility's remote door circuit: no power, no release). Behind it, a foam-lined top
/// landing and an unlit platform stairwell that does not end: flights of 13 steps, half-round landings, reversing.
/// Whatever light you bring, you see about a flight and a half. A child is crying, always about 200 m below; it
/// never gets nearer. The stairwell is built flight by flight around you (only the flights near the player exist).
/// Landmarks from the explorations: a residue on landing 17, a gouge
/// polished glass-smooth on 51, and on 89 a hole a metre across with a light that comes on below for two seconds.
/// Between about landings 50 and 90, SCP-087-1 may be waiting at the foot of a flight: a face, nothing else. Look
/// away and look back, and it is closer; leave it unwatched and it comes anyway. User 2026-12-17: if it reaches you,
/// you die, always. Climbing back up costs stamina, flight for flight. Loot: Exploration II's camera tape and flood
/// lamp, dropped on the way down. After a visit, someone knocks on the inside of the door.
/// </summary>
public sealed class Scp087 : AnnexModule
{
    public override string Number => "087";
    public override string Title => "The Stairwell";
    public override string Zone => "EZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8f;
    public override float Depth => 13f;
    public override int EntranceKey => 0;   // no clearance on the outer door: the JANITORIAL door is the lock
    public override Aabb? Realm => new(new Vector3(-Half - 0.35f, -Bottom, NearZ - Half - 0.35f), new Vector3(2 * Half + 0.7f, Bottom + H, Depth - (NearZ - Half - 0.35f)));

    // the article: 13 steps a flight at about 38 degrees, half-round landings 3 m across (user 2026-12-17: wider, to lore)
    const float H = 3.2f, AnteZ = 5f, NearZ = 6.4f, Tread = 0.26f, Rise = 0.2f, Half = 2.6f, Lip = 2.63f;   // (user 2026-12-17: wider, then wider again: 5.2 m landings)
    const float Well = 0.06f, RailW = 0.08f, RailH = 0.9f, Thick = 0.3f, Feet = 0.65f;
    // it has a bottom after all (user 2026-12-17: an achievement for reaching it): landing 150, about 390 m down, where
    // a wall stands where the next flight should begin
    const int BottomLanding = 150, LastChunk = BottomLanding / 2 - 1;
    const float Bottom = BottomLanding * 13 * Rise + 1f;
    const float FlightMid = (Well + RailW + Lip) / 2, FlightW = Lip - Well - RailW;
    const float Run = 12 * Tread, FarZ = NearZ + Run, Drop = 13 * Rise, ChunkH = 2 * Drop;
    const int HoleLanding = 89, ResidueLanding = 17, GougeLanding = 51, TapeLanding = 24, LampLanding = 38;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static string Asset(string f) => AnnexMesh.AssetPath(f);

    DoorNode _door = null!;
    Node3D _needle = null!, _lever = null!, _barrel = null!, _lid = null!;
    MeshInstance3D _pilot = null!;
    StandardMaterial3D _conc = null!, _concFloor = null!;
    readonly StandardMaterial3D _pilotOn = AnnexMesh.Solid(new Color(1f, 0.15f, 0.1f), 0.4f, 0, 3f), _pilotOff = AnnexMesh.Solid(new Color(0.35f, 0.05f, 0.04f), 0.4f);
    AudioStreamPlayer3D? _hum;
    float _volt, _leverA = 35, _barrelT, _lidA;
    bool _boxOpen, _released, _keyOut;

    readonly Dictionary<int, Node3D> _chunks = new();
    readonly List<MeshInstance3D> _leds = new();
    readonly List<OmniLight3D> _ledGlows = new();
    bool _inShaft, _visited, _tapeOut, _lampOut, _holeLit, _holeSeen, _tiredMsg;
    (float, float, Color, Color, float)? _savedOutdoor;
    OmniLight3D _cap = null!, _holeLight = null!;
    AudioStreamPlayer? _cry;
    float _deepest, _lastFeet, _still, _holeT, _knockT = 20, _tiredT, _blink;
    float _logT, _fatigue;
    const float FatiguePerMetre = 4.5f;
    int _chunkAt = -99, _maxFlight = -1;
    Vector3 _lastPos;

    // SCP-087-1
    MeshInstance3D? _face;
    StandardMaterial3D _faceMat = null!;
    float _faceD, _unseen, _seenFor;
    bool _faceUp, _faceWasSeen, _faceThisVisit;
    Texture2D? _faceTexFar, _faceTexNear;
    AudioStreamPlayer? _drone;
    Vector3 _twitch;
    float _twitchCd, _twitchT, _stutterT;
    /// <summary>How far above SCP-087-1 you must climb, in flights, for it to let you go.</summary>
    const float EscapeFlights = 2f;
    /// <summary>The chance, on reaching each new flight, that SCP-087-1 is waiting on the next flight or landing.</summary>
    static float FaceChanceAt(int landing) => landing switch
    {
        > 140 => 0.75f, > 130 => 0.65f, > 100 => 0.5f, > 80 => 0.3f, > 50 => 0.05f, _ => 0,
    };

    // the flood lamp
    bool _lampOn, _lampMsg;
    OmniLight3D? _lamp;
    SpotLight3D? _beam;
    float _fogK;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.55f, 0, 5.45f), new Vector3(0.75f, -1.3f, 8.8f));   // the stairwell itself: the top flight going down into the dark

    public override void Build()
    {
        float hw = Width / 2;
        _chunks.Clear(); _leds.Clear(); _ledGlows.Clear(); _chunkAt = -99; _logsOut.Clear(); _pillsOut = false;
        var office = AnnexKit.Mat("officewall.jpg");
        _conc = AnnexKit.Mat("concretewall.jpg");
        _concFloor = AnnexKit.Mat("concretefloor.jpg");
        var foam = AnnexMesh.Tex("foam087.png", 1f, 1f);

        // the security post: an ordinary EZ office; only the anteroom has a floor (the stairwell is under the rest)
        WallMat = office;
        Kit.Room(-hw, 0, hw, AnteZ, 0, H, AnnexKit.Mat("tilefloor.jpg"), office, AnnexKit.Mat("ceiling.jpg"), null, true, skipSides: 1 | 4);
        Kit.Wall(new Vector3(-hw, 0, WallT), new Vector3(hw, 0, WallT), Mathf.Min(H, Annex.CorrH), office,
            new[] { new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) }, WallT, revealMat: OutsideMat);
        Partition(new Vector3(-hw, 0, AnteZ), new Vector3(hw, 0, AnteZ), H, office, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _door = Door(new Vector3(0, 0, AnteZ), 0, locked: true);
        // the key on the door itself turns the keyswitch beside it (user 2026-12-17: "the scp-087 key does not work on the door")
        _door.UseHook = inv => { if (inv?.SelectedItem?.Data.TempName != "key087" || (_released && !_door.Locked)) return false; TurnKey(); return true; };
        Kit.Light(new Vector3(0, H - 0.2f, 1.6f), new Color(0.96f, 0.96f, 1f), 0.8f, 8);
        Kit.Light(new Vector3(-2.2f, H - 0.2f, 3.6f), new Color(0.96f, 0.96f, 1f), 0.6f, 7);

        float face = AnteZ - WallT / 2;
        WallMount(Kit.Plate("JANITORIAL", new Vector3(0, Annex.DoorHoleH + 0.28f, face - 0.016f), 180, 0.62f, AnnexPlates.Style.Steel), "087 janitorial");
        var panel = Model("panel087", new Vector3(-2.7f, 1.3f, face - 0.005f), 0);
        _needle = (Node3D)panel.FindChild("Needle", true, false)!;
        _lever = (Node3D)panel.FindChild("Lever", true, false)!;
        _pilot = (MeshInstance3D)panel.FindChild("Lamp", true, false)!;
        WallMount(Kit.Plate("RELEASE VOLTAGE\nHOLD UP, THEN TURN KEY", new Vector3(-2.7f, 1.9f, face - 0.016f), 180, 0.5f, AnnexPlates.Style.Caution), "087 panel");
        var ks = Model("keyswitch087", new Vector3(2.3f, 1.3f, face - 0.005f), 0);
        _barrel = (Node3D)ks.FindChild("Barrel", true, false)!;
        WallMount(Kit.Plate("SCP-087\nRELEASE", new Vector3(2.3f, 1.62f, face - 0.016f), 180, 0.32f, AnnexPlates.Style.Danger), "087 keyswitch");
        _hum = Loop(Asset("hum087.wav"), new Vector3(-2.7f, 1.3f, face - 0.2f), 3, -80);
        ClickBox(new Vector3(-2.7f, 1.3f, face - 0.1f), new Vector3(0.27f, 0.37f, 0.12f), 1.6f, PullLever);
        ClickBox(new Vector3(2.3f, 1.3f, face - 0.03f), new Vector3(0.1f, 0.14f, 0.06f), 1.6f, TurnKey);

        // the security post: the key safe (Level 3), the desk with the document, a warning
        var box = Model("lockbox087", new Vector3(-hw + 0.003f, 1.4f, 2.2f), -90);
        _lid = (Node3D)box.FindChild("Lid", true, false)!;
        Kit.Collider(new Vector3(-hw + 0.06f, 1.14f, 2.2f), new Vector3(0.1f, 0.1f, 0.3f));   // its floor: the key rests in it
        ClickBox(new Vector3(-hw + 0.07f, 1.4f, 2.2f), new Vector3(0.08f, 0.24f, 0.26f), 1.6f, OpenBox);
        WallMount(Kit.Plate("KEY SAFE\nSECURITY - LEVEL 3", new Vector3(-hw + 0.004f, 1.85f, 2.2f), 90, 0.4f, AnnexPlates.Style.Steel), "087 keysafe");
        // the desk across the room by the entrance, out of the way of the panel (user 2026-12-17)
        Model("desk", new Vector3(2.6f, 0, 1.4f), 180, true);
        Model("chair048", new Vector3(2.6f, 0, 2.1f), 0, true);   // the drawers' side, facing the desk
        Doc("Document SCP-087", DocText, new Vector3(2.4f, 0.79f, 1.45f));
        WallMount(Kit.Plate("NO DESCENT WITHOUT O5 APPROVAL\nDO NOT ANSWER THE CHILD", new Vector3(hw - 0.004f, 1.8f, 3.3f), 270, 0.7f, AnnexPlates.Style.Danger), "087 warning");

        // the top landing, behind the door: foam-lined, one bare bulb; the stairwell's walls up to the ceiling
        float inner = AnteZ + WallT / 2;
        var top = new MeshB();
        top.Quad(new Vector3(-Lip, 0, AnteZ), new Vector3(Lip, 0, AnteZ), new Vector3(Lip, 0, NearZ), new Vector3(-Lip, 0, NearZ), Vector3.Up);
        // its underside runs on under the office floor as far as the round end of landing 2 reaches (user 2026-12-17:
        // since the stairwell was widened that end is under the office, and from below you saw up through its floor)
        top.Quad(new Vector3(-Lip, -Thick, NearZ - Half - 0.1f), new Vector3(Lip, -Thick, NearZ - Half - 0.1f), new Vector3(Lip, -Thick, NearZ), new Vector3(-Lip, -Thick, NearZ), Vector3.Down);
        top.Inst(Root, _concFloor);
        Kit.Collider(new Vector3(0, -0.1f, (AnteZ + NearZ) / 2), new Vector3(2 * Lip, 0.2f, NearZ - AnteZ));
        var walls = new MeshB();
        walls.Quad(new Vector3(Half, 0, inner), new Vector3(Half, 0, FarZ), new Vector3(Half, H, FarZ), new Vector3(Half, H, inner), Vector3.Left);
        walls.Quad(new Vector3(-Half, 0, inner), new Vector3(-Half, 0, FarZ), new Vector3(-Half, H, FarZ), new Vector3(-Half, H, inner), Vector3.Right);
        Arc(walls, FarZ, +1, 0, H);
        // the open edge of the top landing over the drop to flight 1: a knee wall
        Box(walls, new Vector3(-Lip, -Thick + 0.004f, NearZ - 0.08f), new Vector3(Well, RailH, NearZ));
        walls.Inst(Root, _conc);
        Kit.Collider(new Vector3((-Half + Well) / 2, 0.3f, NearZ - 0.04f), new Vector3(Half + Well, 1.2f, 0.08f));
        Kit.Slab(-Half, inner, Half, FarZ + Half, H, AnnexKit.Mat("ceiling.jpg"), false, 2f, false);
        // the foam lining (5 cm, clear of the door frame)
        float fz = inner + 0.03f;
        Kit.Box(new Vector3(-(Half + 0.78f) / 2, H / 2, fz + 0.025f), new Vector3(Half - 0.78f - 0.01f, H - 0.012f, 0.05f), foam, 0.4f, false);
        Kit.Box(new Vector3((Half + 0.78f) / 2, H / 2, fz + 0.025f), new Vector3(Half - 0.78f - 0.01f, H - 0.012f, 0.05f), foam, 0.4f, false);
        Kit.Box(new Vector3(0, (Annex.DoorHoleH + 0.12f + H) / 2, fz + 0.025f), new Vector3(1.56f - 0.004f, H - Annex.DoorHoleH - 0.12f - 0.012f, 0.05f), foam, 0.4f, false);
        foreach (int s in new[] { -1, 1 })
            Kit.Box(new Vector3(s * (Half - 0.03f), H / 2 + 0.05f, (fz + 0.05f + NearZ - 0.1f) / 2 + 0.003f), new Vector3(0.05f, H - 0.1f - 0.012f, NearZ - 0.1f - fz - 0.05f - 0.006f), foam, 0.4f, false);
        Kit.Light(new Vector3(0.3f, H - 0.15f, 5.9f), new Color(1f, 0.9f, 0.75f), 0.7f, 6.5f);

        // the shaft's walls and the gap between the flights as one tall collider each, all the way down
        float cy = (H - Bottom) / 2, ch = H + Bottom;
        foreach (int s in new[] { -1, 1 }) Kit.Collider(new Vector3(s * (Half + 0.1f), cy, (AnteZ + FarZ) / 2), new Vector3(0.2f, ch, FarZ - AnteZ));
        Kit.Collider(new Vector3(0, cy, (NearZ + FarZ) / 2), new Vector3(2 * (Well + RailW), ch, Run));   // nobody climbs over the rails
        for (int i = 0; i < 12; i++)
        {
            float t = Mathf.Pi * (i + 0.5f) / 12, len = 2 * (Half + 0.1f) * Mathf.Sin(Mathf.Pi / 24) + 0.08f;
            float yaw = Mathf.RadToDeg(-t) + 90;
            Kit.Collider(new Vector3(Mathf.Cos(t) * (Half + 0.1f), cy, FarZ + Mathf.Sin(t) * (Half + 0.1f)), new Vector3(len, ch, 0.2f), yaw);
            Kit.Collider(new Vector3(Mathf.Cos(t) * (Half + 0.1f), (-Thick - 0.05f - Bottom) / 2, NearZ - Mathf.Sin(t) * (Half + 0.1f)), new Vector3(len, Bottom - Thick - 0.05f, 0.2f), -yaw);
        }

        _cap = new OmniLight3D { LightColor = new Color(1f, 0.9f, 0.78f), LightEnergy = 0.75f, OmniRange = 4.4f, OmniAttenuation = 1.5f, Visible = false, LightVolumetricFogEnergy = 0 };
        Root.AddChild(_cap);
        _holeLight = new OmniLight3D { LightColor = new Color(1f, 0.95f, 0.85f), LightEnergy = 0, OmniRange = 3.5f, Visible = false };
        Root.AddChild(_holeLight);
        _faceMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(Asset("face087.png")), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            DisableFog = true, AlbedoColor = new Color(0.8f, 0.8f, 0.8f, 1f),
        };
        _faceTexFar = _faceMat.AlbedoTexture;
        _faceTexNear = TextureCache.Load(Asset("face087b.png"));
        EnsureChunks(0);
        if (Annex.PhotoMode) _door.SnapOpen();
        // the climb back: every metre up wears the legs (CB's stamina refills in seconds, so it's a cap, not a drain)
        _fatigue = 0;
        PlayerController.StaminaCaps.Add(() => _fatigue > 0 && (!Players.Multi || PlayerLocal is var q && q.Z > AnteZ && Mathf.Abs(q.X) < Half + 1) ? Mathf.Max(0, Player.MaxStamina - _fatigue) : float.MaxValue);
    }

    // ---------------------------------------------------------------- the stairwell, flight by flight

    /// <summary>Chunk m: flights 2m (x &gt; 0, down toward +z) and 2m+1 (x &lt; 0, back toward -z), the far landing
    /// 2m+1 and the near landing 2m+2, the walls between. Landing n's floor is at y = -n * Drop.</summary>
    void EnsureChunks(int m)
    {
        // co-op: the flights round everyone who's on the stairs, not just the one this is about (2026-12-24)
        _deep.Clear(); _deep.Add(m); int key = m;
        if (Players.Multi && !Building)
            foreach (var q in Players.All)
            {
                if (!GodotObject.IsInstanceValid(q) || !q.IsInsideTree()) continue;
                var l = L(q.GlobalPosition); if (Mathf.Abs(l.X) > Half + 1 || l.Z < AnteZ || l.Z > FarZ + Half + 1 || l.Y - Feet > -1 || l.Y - Feet < -Bottom - 3) continue;
                int c = Mathf.Clamp(Mathf.FloorToInt((Feet - l.Y) / ChunkH), 0, LastChunk);
                if (!_deep.Contains(c)) { _deep.Add(c); key = key * 131 + c + 1; }
            }
        if (key == _chunkAt) return;
        _chunkAt = key;
        foreach (int c in _deep) for (int k = Mathf.Max(0, c - 1); k <= Mathf.Min(c + 3, LastChunk); k++) if (!_chunks.ContainsKey(k)) _chunks[k] = BuildChunk(k);
        foreach (var k in _chunks.Keys.Where(k => _deep.TrueForAll(c => k < c - 2 || k > c + 4)).ToList()) { AnnexRoomSync.Merged.Add(_chunks[k].GetInstanceId()); _chunks[k].QueueFree(); _chunks.Remove(k); }   // (a joined player's machine builds and takes down its own)
        _leds.RemoveAll(l => !GodotObject.IsInstanceValid(l) || l.IsQueuedForDeletion());
        _ledGlows.RemoveAll(l => !GodotObject.IsInstanceValid(l) || l.IsQueuedForDeletion());
    }

    readonly List<int> _deep = new();

    /// <summary>Joined player: the flights round them, the dark and the crying are their own machine's (the stairs stopped at the eighth landing
    /// for them, and they fell for ever; 2026-12-24).</summary>
    public override void JoinerTick(float dt)
    {
        if (Annex.PhotoMode) return;
        var p = PlayerLocal; float feet = p.Y - Feet, depth = Mathf.Max(0, -feet), zMin = feet < -1f ? NearZ - Half - 0.3f : AnteZ + WallT / 2;
        bool inShaft = p.Z > zMin && Mathf.Abs(p.X) < Half + 0.3f && p.Z < FarZ + Half + 0.3f && feet < H && feet > -Bottom;
        if (inShaft != _inShaft) Enter(inShaft);
        if (inShaft || _chunkAt != 0) EnsureChunks(inShaft ? Mathf.FloorToInt(depth / ChunkH) : 0);
        _lampMsg = true; _lampOn = Inv.Slots.Any(s => s?.Data is { TempName: "lamp087", State: > 0 }); LampTick();
        if (!inShaft) return;
        _cap.Visible = true; _cap.Position = CamLocal + new Vector3(0, 0.12f, 0);
        if (_cry != null) _cry.VolumeDb = Mathf.MoveToward(_cry.VolumeDb, feet < -1 ? -24f + 1.5f * Mathf.Sin(Time.GetTicksMsec() / 2300f) : -60f, 20 * dt);
        _blink += dt; bool on = (_blink % 1.2f) < 0.15f;
        foreach (var l in _leds) if (GodotObject.IsInstanceValid(l)) l.Visible = on;
        foreach (var g in _ledGlows) if (GodotObject.IsInstanceValid(g)) g.Visible = on;
    }

    Node3D BuildChunk(int m)
    {
        var node = new Node3D { Name = $"Flights{2 * m}" };
        Root.AddChild(node);
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        node.AddChild(body);
        float y0 = -m * ChunkH;
        var floor = new MeshB();
        var conc = new MeshB();
        Flight(floor, conc, body, y0, +1);
        Flight(floor, conc, body, y0 - Drop, -1);
        Landing(floor, conc, body, node, 2 * m + 1);
        Landing(floor, conc, body, node, 2 * m + 2);
        conc.Quad(new Vector3(Half, y0 - ChunkH, NearZ), new Vector3(Half, y0 - ChunkH, FarZ), new Vector3(Half, y0, FarZ), new Vector3(Half, y0, NearZ), Vector3.Left);
        conc.Quad(new Vector3(-Half, y0 - ChunkH, NearZ), new Vector3(-Half, y0 - ChunkH, FarZ), new Vector3(-Half, y0, FarZ), new Vector3(-Half, y0, NearZ), Vector3.Right);
        Arc(conc, FarZ, +1, y0 - ChunkH, y0);
        Arc(conc, NearZ, -1, y0 - ChunkH, m == 0 ? -Thick : y0);   // under the top landing the round end starts below its slab
        floor.Inst(node, _concFloor);
        conc.Inst(node, _conc);
        Landmarks(node, 2 * m + 1);
        Landmarks(node, 2 * m + 2);
        if (m == LastChunk) BottomWall(node, body);
        AnnexRoomSync.Spawned.RemoveAll(x => GodotObject.IsInstanceValid(x) && node.IsAncestorOf(x));   // (its lights: a joined player's machine has its own)
        return node;
    }

    /// <summary>One flight of 13 risers from the landing at yTop, on the side dir (+1: x &gt; 0, going +z), with its
    /// solid rail along the well, the underside, and a ramp collider under the nosings.</summary>
    void Flight(MeshB floor, MeshB conc, StaticBody3D body, float yTop, int dir)
    {
        float s = dir, xi = s * (Well + RailW), xo = s * Lip, xw = s * Well;
        float zS = dir > 0 ? NearZ : FarZ, zE = zS + dir * Run;
        for (int k = 0; k < 13; k++)
        {
            float zk = zS + dir * k * Tread, yA = yTop - k * Rise, yB = yA - Rise;
            conc.Quad(new Vector3(xi, yA, zk), new Vector3(xo, yA, zk), new Vector3(xo, yB, zk), new Vector3(xi, yB, zk), new Vector3(0, 0, dir));
            if (k < 12)
            {
                float z1 = zk + dir * Tread;
                floor.Quad(new Vector3(xi, yB, zk), new Vector3(xo, yB, zk), new Vector3(xo, yB, z1), new Vector3(xi, yB, z1), Vector3.Up);
            }
        }
        var nU = new Vector3(0, -Run, -dir * Drop).Normalized();
        conc.Quad(new Vector3(xi, yTop - Thick, zS), new Vector3(xo, yTop - Thick, zS), new Vector3(xo, yTop - Drop - Thick, zE), new Vector3(xi, yTop - Drop - Thick, zE), nU);
        // the rail: a solid knee wall along the well, RailH over the nosings, down to the underside
        Vector3 P(float x, float z, float y) => new(x, y, z);
        float tS = yTop + RailH, tE = yTop - Drop + RailH, bS = yTop - Thick, bE = yTop - Drop - Thick;
        conc.Quad(P(xi, zS, bS), P(xi, zE, bE), P(xi, zE, tE), P(xi, zS, tS), new Vector3(s, 0, 0));
        conc.Quad(P(xw, zS, bS), P(xw, zE, bE), P(xw, zE, tE), P(xw, zS, tS), new Vector3(-s, 0, 0));
        conc.Quad(P(xw, zS, tS), P(xi, zS, tS), P(xi, zE, tE), P(xw, zE, tE), new Vector3(0, Run, dir * Drop).Normalized());
        conc.Quad(P(xw, zS, bS), P(xi, zS, bS), P(xi, zE, bE), P(xw, zE, bE), nU);
        conc.Quad(P(xw, zS, bS), P(xi, zS, bS), P(xi, zS, tS), P(xw, zS, tS), new Vector3(0, 0, -dir));
        conc.Quad(P(xw, zE, bE), P(xi, zE, bE), P(xi, zE, tE), P(xw, zE, tE), new Vector3(0, 0, dir));
        // walking: a ramp through the middle of the risers
        float ang = Mathf.Atan2(12 * Rise, Run), th = dir > 0 ? ang : -ang;
        var a = new Vector3(s * FlightMid, yTop - 0.5f * Rise, zS);
        var b = new Vector3(s * FlightMid, yTop - 12.5f * Rise, zE);
        var nTop = new Vector3(0, Mathf.Cos(th), Mathf.Sin(th));
        body.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(FlightW, 0.2f, a.DistanceTo(b) + 0.3f) },
            Position = (a + b) / 2 - nTop * 0.1f, Rotation = new Vector3(th, 0, 0),
        });
    }

    /// <summary>Landing n: a half-round slab at the far end (n odd) or the near end (n even). Landing 89 has its hole.</summary>
    void Landing(MeshB floor, MeshB conc, StaticBody3D body, Node3D node, int n)
    {
        bool far = n % 2 == 1;
        float y = -n * Drop, zc = far ? FarZ : NearZ, sz = far ? 1 : -1;
        const int N = 16;
        Vector3 Arc2(int i, float yy) { float t = Mathf.Pi * i / N; return new Vector3(Lip * Mathf.Cos(t), yy, zc + sz * Lip * Mathf.Sin(t)); }
        if (n != HoleLanding)
        {
            var c = new Vector3(0, y, zc);
            for (int i = 0; i < N; i++)
            {
                floor.Tri(c, Arc2(i, y), Arc2(i + 1, y), Vector3.Up);
                conc.Tri(c with { Y = y - Thick }, Arc2(i, y - Thick), Arc2(i + 1, y - Thick), Vector3.Down);
            }
        }
        else HoleSlab(floor, conc, node, y);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2 * Lip, 0.2f, Lip + 0.02f) }, Position = new Vector3(0, y - 0.1f, zc + sz * (Lip / 2 - 0.01f)) });
    }

    /// <summary>The bottom: on landing 150 the stairs stop. Where flight 150 would start, a plain concrete wall from the
    /// landing up to the underside of flight 148.</summary>
    void BottomWall(Node3D node, StaticBody3D body)
    {
        float y = -BottomLanding * Drop, top = -(BottomLanding - 2) * Drop - Thick, z = NearZ + 0.02f;
        var w = new MeshB();
        Box(w, new Vector3(-Well, y - 0.01f, z), new Vector3(Half - 0.004f, top, z + 0.25f));
        w.Inst(node, _conc);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Half + Well, top - y + 0.2f, 0.25f) },
            Position = new Vector3((Half - Well) / 2, (y + top) / 2, z + 0.125f) });
    }

    static readonly Vector3 HoleAt = new(0.1f, 0, FarZ + 0.62f);
    const float HoleR = 0.5f, TubeDepth = 1.9f;

    /// <summary>Landing 89: the half-round slab with a 1 m hole in it, and the hole's shaft below (a closed concrete
    /// tube, black at the bottom, where the light comes on). Seen from landing 91 it is a stub of concrete under the
    /// ceiling.</summary>
    void HoleSlab(MeshB floor, MeshB conc, Node3D node, float y)
    {
        const int N = 32;
        var c = new Vector2(HoleAt.X, HoleAt.Z);
        Vector2 Outer(Vector2 d)
        {
            // the ray from the hole's centre to the half-disc's edge (the arc, or the straight side at FarZ)
            var o = c - new Vector2(0, FarZ);
            float b = o.Dot(d), cc = o.LengthSquared() - Lip * Lip;
            float sArc = -b + Mathf.Sqrt(b * b - cc);
            float s = d.Y < -1e-4f ? Mathf.Min(sArc, (FarZ - c.Y) / d.Y) : sArc;
            return c + d * s;
        }
        for (int i = 0; i < N; i++)
        {
            float t0 = Mathf.Tau * i / N, t1 = Mathf.Tau * (i + 1) / N;
            var d0 = new Vector2(Mathf.Cos(t0), Mathf.Sin(t0));
            var d1 = new Vector2(Mathf.Cos(t1), Mathf.Sin(t1));
            Vector2 i0 = c + d0 * HoleR, i1 = c + d1 * HoleR, o0 = Outer(d0), o1 = Outer(d1);
            Vector3 V(Vector2 p, float yy) => new(p.X, yy, p.Y);
            floor.Quad(V(i0, y), V(o0, y), V(o1, y), V(i1, y), Vector3.Up);
            conc.Quad(V(i0, y - Thick), V(o0, y - Thick), V(o1, y - Thick), V(i1, y - Thick), Vector3.Down);
            // the hole's shaft: inside faces (looking in), and the outside of the stub below the slab
            var nIn = new Vector3(-d0.X - d1.X, 0, -d0.Y - d1.Y).Normalized();
            conc.Quad(V(i0, y), V(i1, y), V(i1, y - TubeDepth), V(i0, y - TubeDepth), nIn);
            Vector2 e0 = c + d0 * (HoleR + 0.12f), e1 = c + d1 * (HoleR + 0.12f);
            conc.Quad(V(e0, y - Thick), V(e1, y - Thick), V(e1, y - TubeDepth - 0.12f), V(e0, y - TubeDepth - 0.12f), -nIn);
            conc.Tri(V(c, y - TubeDepth - 0.12f), V(e0, y - TubeDepth - 0.12f), V(e1, y - TubeDepth - 0.12f), Vector3.Down);
        }
        var black = new MeshB();
        var cc3 = new Vector3(c.X, y - TubeDepth, c.Y);
        for (int i = 0; i < N; i++)
        {
            float t0 = Mathf.Tau * i / N, t1 = Mathf.Tau * (i + 1) / N;
            black.Tri(cc3, cc3 + new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)) * HoleR, cc3 + new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1)) * HoleR, Vector3.Up);
        }
        black.Inst(node, AnnexMesh.Solid(new Color(0.03f, 0.03f, 0.03f), 1f));
        // you stop at the edge: an invisible post fills the hole
        var post = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = new Vector3(c.X, y + 1.0f, c.Y) };
        post.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = HoleR - 0.05f, Height = 2f } });
        node.AddChild(post);
        _holeLight.Position = new Vector3(c.X, y - TubeDepth + 0.25f, c.Y);
    }

    /// <summary>A half-round end wall (12 flat panels, facing in) from y0 to y1, round toward sz.</summary>
    static void Arc(MeshB m, float zc, int sz, float y0, float y1)
    {
        for (int i = 0; i < 12; i++)
        {
            float t0 = Mathf.Pi * i / 12, t1 = Mathf.Pi * (i + 1) / 12, tm = (t0 + t1) / 2;
            var p0 = new Vector3(Half * Mathf.Cos(t0), 0, zc + sz * Half * Mathf.Sin(t0));
            var p1 = new Vector3(Half * Mathf.Cos(t1), 0, zc + sz * Half * Mathf.Sin(t1));
            var n = new Vector3(-Mathf.Cos(tm), 0, -sz * Mathf.Sin(tm));
            m.Quad(p0 with { Y = y0 }, p1 with { Y = y0 }, p1 with { Y = y1 }, p0 with { Y = y1 }, n);
        }
    }

    /// <summary>An axis-aligned solid (all six faces) from min to max.</summary>
    static void Box(MeshB m, Vector3 lo, Vector3 hi)
    {
        Vector3 P(float x, float y, float z) => new(x, y, z);
        m.Quad(P(lo.X, hi.Y, lo.Z), P(hi.X, hi.Y, lo.Z), P(hi.X, hi.Y, hi.Z), P(lo.X, hi.Y, hi.Z), Vector3.Up);
        m.Quad(P(lo.X, lo.Y, lo.Z), P(hi.X, lo.Y, lo.Z), P(hi.X, lo.Y, hi.Z), P(lo.X, lo.Y, hi.Z), Vector3.Down);
        m.Quad(P(lo.X, lo.Y, lo.Z), P(hi.X, lo.Y, lo.Z), P(hi.X, hi.Y, lo.Z), P(lo.X, hi.Y, lo.Z), Vector3.Forward);
        m.Quad(P(lo.X, lo.Y, hi.Z), P(hi.X, lo.Y, hi.Z), P(hi.X, hi.Y, hi.Z), P(lo.X, hi.Y, hi.Z), Vector3.Back);
        m.Quad(P(lo.X, lo.Y, lo.Z), P(lo.X, lo.Y, hi.Z), P(lo.X, hi.Y, hi.Z), P(lo.X, hi.Y, lo.Z), Vector3.Left);
        m.Quad(P(hi.X, lo.Y, lo.Z), P(hi.X, lo.Y, hi.Z), P(hi.X, hi.Y, hi.Z), P(hi.X, hi.Y, lo.Z), Vector3.Right);
    }

    /// <summary>What the explorations left on landing n (built with the flights around it).</summary>
    void Landmarks(Node3D node, int n)
    {
        float y = -n * Drop;
        // the landing's number, stencilled on the wall above the next flight down (someone counted, once)
        {
            bool far = n % 2 == 1;
            float side = far ? -1 : 1;   // the side the next flight leaves from
            var lbl = new Label3D
            {
                Text = n.ToString(), FontSize = 120, PixelSize = 0.0042f, Shaded = true, DoubleSided = false,
                Modulate = new Color(0.62f, 0.6f, 0.55f, 0.85f), OutlineSize = 0, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
                Position = new Vector3(side * (Half - 0.006f), y + 1.75f, far ? FarZ - 0.45f : NearZ + 0.45f),
                RotationDegrees = new Vector3(0, far ? 90 : -90, 0),
            };
            node.AddChild(lbl);
        }
        if (n % 2 == 0 && n >= 2 && n <= 12)
        {
            // D-9035's LED markers, one on every other landing down to 12 (put back, user 2026-12-17), each throwing a
            // little red light on the concrete when it blinks
            var led = Model("led087", new Vector3(-0.45f, y + 0.005f, NearZ - 0.95f), 20 * n);
            led.Reparent(node);
            if (led.FindChild("Led", true, false) is MeshInstance3D l) _leds.Add(l);
            var glow = new OmniLight3D { LightColor = new Color(1f, 0.12f, 0.06f), LightEnergy = 0.6f, OmniRange = 0.9f, OmniAttenuation = 1.6f,
                Position = new Vector3(-0.45f, y + 0.06f, NearZ - 0.95f), ShadowEnabled = false, LightVolumetricFogEnergy = 0 };
            node.AddChild(glow);
            _ledGlows.Add(glow);
        }
        foreach (var lg in Logs) if (lg.Landing == n && _logsOut.Add(n)) DropLog(lg, y, n);
        if (n == BottomLanding && !_pillsOut)
        {
            // at the bottom, a pile of SCP-500 (user 2026-12-17), in the middle of the landing: a heap of the red pills
            // tipped out on the concrete, a slab under them that stays when these flights are taken down
            _pillsOut = true;
            var c = new Vector3(0.2f, y, NearZ - 1.1f);
            Kit.Collider(c with { Y = y - 0.1f }, new Vector3(1.2f, 0.2f, 1.2f));
            var heap = Model("pile500", c, 0);
            heap.Reparent(node);
            // and the ones you can take, lying on and round it
            for (int k = 0; k < 12 && (Building || !ScpcbD.Game.GameRoot.NetPuppet); k++)   // (the host's reach a joined player)
            {
                float a = k * 2.39996f, r = 0.06f + 0.07f * Mathf.Sqrt(k);
                Item("SCP-500-01", "scp500", c + new Vector3(Mathf.Cos(a) * r, 0.16f - 0.03f * Mathf.Sqrt(k), Mathf.Sin(a) * r));
            }
            if (Log) GD.Print("[087] the pile of SCP-500 at the bottom");
        }
        foreach (var c in Corpses) if (c.Landing == n) Corpse(node, c, y);
        if (n == ResidueLanding)
        {
            var mi = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(1.3f, 1.3f) }, MaterialOverride = AnnexMesh.Tex("residue087.png", 1f, 0.6f, 0, null, true),
                Position = new Vector3(0.15f, y + 0.004f, FarZ + 0.55f), RotationDegrees = new Vector3(0, 37, 0) };
            node.AddChild(mi);
        }
        if (n == GougeLanding)
        {
            var mat = AnnexMesh.Tex("gouge087.png", 1f, 0.04f, 0.15f, null, true);
            var mi = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.5f, 0.34f) }, MaterialOverride = mat,
                Position = new Vector3(Half - 0.006f, y + 1.35f, FarZ - 0.75f), RotationDegrees = new Vector3(0, -90, -17) };
            node.AddChild(mi);
        }
        if (n == TapeLanding && !_tapeOut)
        {
            _tapeOut = true;
            var at = new Vector3(-0.55f, y + 0.05f, NearZ - 0.7f);
            Kit.Collider(new Vector3(at.X, y - 0.1f, at.Z), new Vector3(0.4f, 0.2f, 0.4f));   // it stays put when these flights are taken down
            Item("Videotape: Exploration II", "tape087", at);
        }
        if (n == LampLanding && !_lampOut)
        {
            _lampOut = true;
            var at = new Vector3(0.55f, y + 0.05f, NearZ - 0.8f);
            Kit.Collider(new Vector3(at.X, y - 0.1f, at.Z), new Vector3(0.4f, 0.2f, 0.4f));
            Item("Flood Lamp (Exploration II)", "lamp087", at);
        }
    }

    // ---------------------------------------------------------------- the explorers' logs (user 2026-12-17: in the stairwell)

    /// <summary>A log and what it was left as: "recorder087" (a cassette recorder), "pad087" (a pencil pad),
    /// "notebook087" (a hardback notebook). Registered as items in AnnexItems; using one reads it.</summary>
    internal record LogDoc(int Landing, string Name, string Kind, string Text);
    internal static string? LogText(string name) => System.Array.Find(Logs, l => l.Name == name)?.Text;
    readonly HashSet<int> _logsOut = new();

    /// <summary>Each log lies on the explorer's dropped kit bag on its landing, against the end wall (the bag stays when
    /// these flights are taken down).</summary>
    void DropLog(LogDoc lg, float y, int n)
    {
        bool far = n % 2 == 1;
        // against the end wall, a little to the side the next flight leaves from (clear of the hole on 89 and the bodies)
        var at = OnLanding(n, 118, 0.45f);
        float x = at.X, z = at.Z;
        var canvas = AnnexMesh.Solid(new Color(0.24f, 0.26f, 0.17f), 0.95f);
        Kit.Box(new Vector3(x, y + 0.13f + 0.002f, z), new Vector3(0.42f, 0.26f, 0.28f), canvas, 1f, true, null, far ? 12 : 192);
        Kit.Box(new Vector3(x, y + 0.27f, z), new Vector3(0.3f, 0.02f, 0.2f), AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.14f), 0.95f), 1f, false, null, far ? 12 : 192);   // the flap
        if (Building || !ScpcbD.Game.GameRoot.NetPuppet) Item(lg.Name, lg.Kind, new Vector3(x, y + 0.33f, z));
        if (Log) GD.Print($"[087] log '{lg.Name}' on landing {n}");
    }

    internal static readonly LogDoc[] Logs =
    {
        new(4, "Exploration I - Audio Log, part 1 (D-9035)", "recorder087", @"EXPLORATION I - AUDIO LOG (D-9035), TRANSCRIBED - PART 1 OF 2

[00:00] D-9035: Okay. I'm on the stairs. It's... it's just stairs. Concrete. Thirteen steps, I counted.
[01:20] D-9035: There's a kid down there. You hear that? There's a kid crying. Hello?
[01:31] Crying continues. No answer.
[05:40] D-9035: The flashlight's fine, I checked it. I just can't see past the next turn. It's like the dark is thick.
[07:15] D-9035: Landing four. Still the same distance. I go down a flight, it goes down a flight.

[Page ends. Part 2 was found on landing 12.]"),
        new(12, "Exploration I - Audio Log, part 2 (D-9035)", "recorder087", @"EXPLORATION I - AUDIO LOG (D-9035), TRANSCRIBED - PART 2 OF 2

[11:48] D-9035: Twelve. I'm not going further.
[11:52] Researcher: Please continue to descend.
[11:55] D-9035: No. Listen to it. It hasn't moved. It's been two hundred metres under me the whole time. That's not a kid.
[12:30] D-9035: I'm going back up. I'm putting this down, I'm going back up.
[12:34] D-9035: There's someone on the stairs. Above me. Between me and the door. Hello?
[12:40] D-9035 sits down. Breathing.
[12:58] D-9035: He's just standing there. He's not coming down. He's waiting.
[13:20] The crying stops.
[13:21 - 54:02] No further speech. The recording runs until the tape ends.

Note: D-9035 did not return. The recorder was found beside his body on landing 12 by Exploration II."),
        new(17, "Exploration II - Field Notes (D-9884)", "pad087", @"EXPLORATION II - FIELD NOTES (D-9884), PENCIL ON A PAD

landing 17. brown stuff all over the floor here like something burst. dry. old? smells like a basement
lamp is good. 75 watts they said. I can see one turn more than the flashlight did. one.
the kid is still under me. same distance. I asked her name. she just keeps crying
counting. 13 steps 13 steps 13 steps
if anyone finds this I went DOWN. I went down to get her"),
        new(51, "Exploration III - Audio Log, landing 51 (D-10022)", "recorder087", @"EXPLORATION III - AUDIO LOG (D-10022), LANDING 51

[38:10] D-10022: Fifty-one. The wall here is... it's smooth. Like glass. Like something leaned on it for a hundred years.
[38:44] D-10022: Something's been up and down these stairs a lot.
[39:02] Researcher: Describe the crying.
[39:05] D-10022: Same. Always the same. She's not getting closer and I'm not getting closer and I've been walking for forty minutes.
[41:30] D-10022: There's a face. No. There was a face. At the bottom of the flight. It's gone.
[41:33] Researcher: Describe it.
[41:40] D-10022: [inaudible] ...no eyes. It didn't have eyes, it had... I'm going down anyway. It's gone."),
        new(66, "Exploration IV - Recovered Notebook (D-10154)", "notebook087", @"EXPLORATION IV - NOTEBOOK (D-10154), RECOVERED FROM LANDING 66

Things I've seen on these stairs. Writing them down so I know I'm not making them up.

1. A man standing on the landing below, looking up. Dark. When I got close he wasn't there. Saw him three times.
2. Footsteps behind me, above me. When I stop, they stop. When I turn round, nothing.
3. A light, far down, going round the turns. Like a lamp. Like someone else carrying a lamp, going down ahead of me. I shouted. It kept going.
4. The face. Don't look away from the face.

I'm on 66. I don't think I'm going back up. Too tired. She sounds so close now. She isn't."),
        new(89, "Exploration III - Audio Log, landing 89 (D-10022)", "recorder087", @"EXPLORATION III - AUDIO LOG (D-10022), LANDING 89

[71:02] D-10022: There's a hole. In the floor. A metre, maybe. It just goes down.
[71:20] D-10022: There's a light down there. There's a light. Hello? HELLO?
[71:22] The light goes out.
[71:40] D-10022: It went out. I'm going back. I'm going back now.
[71:41] Crying stops.
[71:44] Crying resumes, at the same apparent distance.
[72:00] D-10022: It's behind me. Something's on the stairs behind me.
[72:04] D-10022: Don't look away. Don't look away from it. Don't
[72:06] [DATA EXPUNGED]
[72:06 - 74:51] Crying, close to the recorder. Then nothing.

End of audio. The remains of D-10022 were sighted on landing 89 by Exploration IV and not recovered."),
    };

    // ---------------------------------------------------------------- the dead (user 2026-12-17)

    /// <summary>A body on landing n, sat against the end wall at an angle round its half-circle (degrees from the +x
    /// side). Skin "a": bled from the eyes, nose and ears (SCP-087-1); "b": the face clawed, fingertips worn raw, knees
    /// torn on the steps. Hunched: knees drawn up, arms over them, head down; else slumped, legs out. Claw rakes and a
    /// scratched tally of thirteens on the wall above some of them.</summary>
    record Dead(int Landing, float Angle, string Skin, bool Hunched, bool Scratches);

    // the four explorers, each where his last log ends, and the ones before them nobody wrote down
    static readonly Dead[] Corpses =
    {
        new(12, 55, "b", true, true),      // D-9035
        new(24, 60, "a", true, false),     // D-9884, by his camera
        new(66, 50, "b", false, true),     // D-10154, by his notebook
        new(89, 155, "a", false, false),   // D-10022, by the hole
        new(9, 70, "b", true, true), new(31, 40, "a", false, false), new(44, 140, "b", true, true),
        new(58, 65, "a", true, false), new(77, 130, "b", false, true), new(103, 50, "a", true, true), new(131, 120, "b", true, false),
    };

    /// <summary>A point on landing n's half-circle, at an angle (degrees from the +x side), inset from the wall.</summary>
    static Vector3 OnLanding(int n, float angleDeg, float inset)
    {
        bool far = n % 2 == 1;
        float t = Mathf.DegToRad(angleDeg), r = Half - inset;
        return new Vector3(Mathf.Cos(t) * r, -n * Drop, (far ? FarZ : NearZ) + (far ? 1 : -1) * Mathf.Sin(t) * r);
    }

    void Corpse(Node3D node, Dead c, float y)
    {
        if (Annex.PhotoMode) return;
        var at = OnLanding(c.Landing, c.Angle, 0.24f);   // back to the wall
        var wall = OnLanding(c.Landing, c.Angle, 0);
        var inward = (at - wall) with { Y = 0 };
        inward = inward.Normalized();
        var g = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, AnnexMesh.AssetPath($"corpse087{c.Skin}.png"));
        g.Name = $"Dead087_{c.Landing}";
        g.Position = at;
        node.AddChild(g);
        // turn him so his feet point away from the wall
        var foot = g.BoneWorld("l_foot", "foot.l"); var toe = g.BoneWorld("l_toe", "toe.l");
        var f = Root.GlobalBasis.Inverse() * (toe - foot); f.Y = 0;
        if (f.LengthSquared() > 1e-6f) g.Rotation = new Vector3(0, Mathf.Atan2(inward.X, inward.Z) - Mathf.Atan2(f.X, f.Z), 0);
        var fwd = Root.GlobalBasis * inward; var dn = Vector3.Down; var up = Vector3.Up;
        var side = Root.GlobalBasis * new Vector3(inward.Z, 0, -inward.X);
        if (c.Hunched)
        {
            // knees drawn up to the chest, forearms across them, head down on them
            foreach (var (th, ca, ft, sg) in new[] { (new[] { "l_thigh", "upper leg.l" }, new[] { "l_calf", "lower leg.l" }, new[] { "l_foot", "foot.l" }, -1f),
                                                     (new[] { "r_thigh", "upper leg.r" }, new[] { "r_calf", "lower leg.r" }, new[] { "r_foot", "foot.r" }, 1f) })
            {
                g.AimWorld(th, ca, fwd * 0.55f + up * 0.75f + side * sg * 0.12f);
                g.AimWorld(ca, ft, fwd * 0.15f + dn);
            }
            g.AimWorld(new[] { "l_upperarm", "upper arm.l" }, new[] { "l_forearm", "lower arm.l" }, fwd * 0.6f + dn * 0.3f - side * 0.2f);
            g.AimWorld(new[] { "l_forearm", "lower arm.l" }, new[] { "l_hand", "hand.l" }, side * 0.9f + fwd * 0.2f);
            g.AimWorld(new[] { "r_upperarm", "upper arm.r" }, new[] { "r_forearm", "lower arm.r" }, fwd * 0.6f + dn * 0.3f + side * 0.2f);
            g.AimWorld(new[] { "r_forearm", "lower arm.r" }, new[] { "r_hand", "hand.r" }, -side * 0.9f + fwd * 0.2f);
            g.Nod(55);
        }
        else
        {
            // slid down the wall: legs out, one knee up, arms limp at his sides, head dropped and tipped
            g.AimWorld(new[] { "l_thigh", "upper leg.l" }, new[] { "l_calf", "lower leg.l" }, fwd + dn * 0.05f - side * 0.15f);
            g.AimWorld(new[] { "l_calf", "lower leg.l" }, new[] { "l_foot", "foot.l" }, fwd + dn * 0.12f - side * 0.05f);
            g.AimWorld(new[] { "r_thigh", "upper leg.r" }, new[] { "r_calf", "lower leg.r" }, fwd * 0.75f + up * 0.45f + side * 0.12f);
            g.AimWorld(new[] { "r_calf", "lower leg.r" }, new[] { "r_foot", "foot.r" }, fwd * 0.35f + dn);
            g.AimWorld(new[] { "l_upperarm", "upper arm.l" }, new[] { "l_forearm", "lower arm.l" }, dn - side * 0.35f + fwd * 0.1f);
            g.AimWorld(new[] { "l_forearm", "lower arm.l" }, new[] { "l_hand", "hand.l" }, fwd * 0.6f + dn * 0.5f - side * 0.3f);
            g.AimWorld(new[] { "r_upperarm", "upper arm.r" }, new[] { "r_forearm", "lower arm.r" }, dn + side * 0.35f + fwd * 0.1f);
            g.AimWorld(new[] { "r_forearm", "lower arm.r" }, new[] { "r_hand", "hand.r" }, fwd * 0.6f + dn * 0.5f + side * 0.3f);
            g.Nod(40);
            g.RotationDegrees += new Vector3(0, 0, c.Landing % 2 == 0 ? -7 : 7);
        }
        // down onto the floor, his back to the wall
        float hipY = g.BoneWorld("l_thigh", "upper leg.l").Y - Root.GlobalPosition.Y - y;
        g.Obj.Position += Vector3.Down * (hipY - 0.11f);
        Decals.SpawnOnFloor(node, c.Skin == "a" ? 3 : 2, W(at + inward * 0.25f), 0.3f, 0.85f);
        if (c.Scratches)
        {
            // claw rakes and the tally, on the wall above him (1 cm off the concrete)
            var mi = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(1.1f, 1.1f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(Asset("scratch087.png")), Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                    AlphaScissorThreshold = 0.3f, Roughness = 0.9f },
                Position = wall + inward * 0.012f + Vector3.Up * 1.15f,
            };
            node.AddChild(mi);
            mi.LookAt(W(mi.Position - inward), Vector3.Up);   // QuadMesh faces +z: turn its face into the stairwell
            mi.RotateObjectLocal(Vector3.Up, Mathf.Pi);
        }
    }

    // ---------------------------------------------------------------- the other things on the stairs (Exploration IV)

    AnnexFigure? _shade;
    float _shadeT, _othersCd = 25, _stepsT, _stepsTick;
    int _stepsLeft;
    OmniLight3D? _farLamp;
    MeshInstance3D? _farLampBulb;
    float _farLampD, _farLampT;

    /// <summary>Now and then, below landing 6 (never with SCP-087-1 about): the man standing on the landing below
    /// looking up, gone when you come near or look away; footsteps above you that stop when you stop; and a lamp far
    /// below, going down ahead of you around the turns.</summary>
    void OthersTick(float dt, Vector3 p, float depth, int flight, float moved)
    {
        // the man on the landing below
        if (_shade != null)
        {
            _shadeT -= dt;
            var head = _shade.Position + Vector3.Up * 1.6f;
            bool seen = Sees(head, 14) && LookAt(head) > 0.9f;
            float d = CamLocal.DistanceTo(head);
            if (seen) _shadeSeen += dt;
            if (d < 3.2f || _shadeT <= 0 || (!seen && _shadeSeen > 0.6f))
            {
                _shade.QueueFree(); _shade = null;
                if (Log) GD.Print("[087] the man on the landing is gone");
            }
            else _shade.LookAtFromPosition(_shade.Position, CamLocal with { Y = _shade.Position.Y }, Vector3.Up, true);
        }
        // the footsteps above: they keep pace and stop when you stop
        if (_stepsLeft > 0)
        {
            if ((moved > 0.006f || _othersTest) && (_stepsTick -= dt) <= 0)
            {
                _stepsTick = 0.62f;
                _stepsLeft--;
                var at = PathAt(Mathf.Max(0, depth - 4.5f)) + Vector3.Up * 0.2f;
                Sound($"SFX\\Step\\Step{Rand(1, 8)}.ogg", at, 9, 0.55f);
            }
        }
        // the lamp far below
        if (_farLamp != null)
        {
            _farLampT -= dt;
            _farLampD += 1.1f * dt;
            var lp = PathAt(_farLampD) + Vector3.Up * 1.2f;
            _farLamp.Position = lp; _farLampBulb!.Position = lp;
            float fade = Mathf.Clamp(_farLampT / 2f, 0, 1) * Mathf.Clamp((9.5f - _farLampT) / 1.5f, 0, 1);
            _farLamp.LightEnergy = 1.4f * fade;
            _farLampBulb.Transparency = 1 - fade;
            if (_farLampT <= 0) { _farLamp.QueueFree(); _farLampBulb.QueueFree(); _farLamp = null; _farLampBulb = null; }
        }
        if (_othersCd > 0) { _othersCd -= dt; return; }
        if (flight < 6 || _faceUp || _shade != null || _stepsLeft > 0 || _farLamp != null) return;
        if (!_othersTest && (moved < 0.006f || Rnd(0, 1) > 0.0025f * dt * 70)) return;   // about one a half minute of walking, after the cooldown
        _othersCd = _othersTest ? 12 : Rnd(40, 90);
        switch (_othersTest ? _othersKind++ % 3 : Rand(0, 2))
        {
            case 0:   // the man, on the next landing down, under the turn
            {
                int nl = Mathf.FloorToInt(depth / Drop) + 1;
                float yl = -nl * Drop;
                var at = nl % 2 == 1 ? new Vector3(0.1f, yl, FarZ + 0.7f) : new Vector3(-0.1f, yl, NearZ - 0.7f);
                _shade = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, new Color(0.09f, 0.09f, 0.1f));
                Root.AddChild(_shade);
                _shade.Position = at;
                _shadeT = 25; _shadeSeen = 0;
                if (Log) GD.Print($"[087] a man stands on landing {nl}");
                break;
            }
            case 1:
                _stepsLeft = Rand(6, 11); _stepsTick = 0.9f;
                if (Log) GD.Print("[087] footsteps above");
                break;
            default:
                _farLampD = depth + 1.6f * Drop; _farLampT = 9.5f;
                _farLamp = new OmniLight3D { LightColor = new Color(1f, 0.92f, 0.75f), LightEnergy = 0, OmniRange = 3.2f, OmniAttenuation = 1.4f };
                var bulbMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.95f, 0.8f), DisableFog = true };
                _farLampBulb = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.1f }, MaterialOverride = bulbMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                Root.AddChild(_farLamp); Root.AddChild(_farLampBulb);
                if (Log) GD.Print("[087] a lamp going down below");
                break;
        }
    }
    float _shadeSeen;

    void ClearOthers()
    {
        _shade?.QueueFree(); _shade = null; _stepsLeft = 0;
        _farLamp?.QueueFree(); _farLampBulb?.QueueFree(); _farLamp = null; _farLampBulb = null;
    }

    // ---------------------------------------------------------------- the release

    void PullLever()
    {
        if (_released && !_door.Locked) { Say("The release is already thrown. The door is unlocked.", 4); return; }
        Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(-2.7f, 1.3f, AnteZ - 0.3f), 5);
        if (!DoorNode.RemoteDoorOn)
        {
            _leverA = 145;
            Say("You throw the lever. The needle doesn't move: the release circuit has no power. (The remote door control is off.)", 6);
            return;
        }
        _volt = 14f;
        Say("The needle swings up and the panel starts to hum. RELEASE VOLTAGE: turn the key now.", 5);
    }

    void TurnKey()
    {
        if (_released && !_door.Locked) { Say("The keyswitch is turned to RELEASE.", 3); return; }
        if (Inv.SelectedItem?.Data.TempName != "key087")
        {
            Say("A keyswitch: SCP-087 RELEASE. It needs its key. (Hold the key and click.)", 5);
            return;
        }
        _barrelT = 1.2f;
        Sound("SFX\\Interact\\PickItem2.ogg", new Vector3(2.3f, 1.3f, AnteZ - 0.3f), 4);
        if (_volt <= 0) { Say("The key turns. Nothing happens: the release solenoid needs voltage from the panel first.", 6); return; }
        Release();
    }

    void Release()
    {
        _released = true;
        _everOpened = true;
        _door.Locked = false;
        _door.NpcOpen();
        Sound(Asset("clunk087.wav"), new Vector3(0, 1.5f, AnteZ), 8);
        Say("A heavy clunk inside the wall. The JANITORIAL door slides open onto a stairwell, going down into the dark.", 6);
        if (Log) GD.Print("[087] released");
    }

    void OpenBox()
    {
        if (_boxOpen)
        {
            if (!_keyOut) Say("The key safe is empty.", 3);
            return;
        }
        if (Inv.SelectedKeyLevel() < 3) { Say("The key safe's reader blinks red: SECURITY - LEVEL 3.", 4); return; }
        _boxOpen = true;
        Sound("SFX\\Interact\\KeyCardUse1.ogg", new Vector3(-Width / 2 + 0.2f, 1.4f, 2.2f), 4);
        Item("SCP-087 Release Key", "key087", new Vector3(-Width / 2 + 0.07f, 1.25f, 2.2f));
        _keyOut = true;
        Say("The reader beeps. Inside the key safe hangs one key on a red tag: SCP-087 RELEASE.", 5);
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        float dt = ft / 70f;
        ReleaseTick(dt);
        if (_faceTest > 0 && (_faceTest -= ft) <= 0) FaceTest();
        if (_climbTest > 0) ClimbTest(dt);
        if (_faceShow > 0 && (_faceShow -= ft) <= 0) { _maxFlight = 99; SpawnFace(60 * Drop + 1.8f, 60 * Drop); _faceD = 60 * Drop + 1.8f; _unseen = -999; _seenFor = -999; }
        LampTick();
        var p = PlayerLocal;
        float feet = p.Y - Feet, depth = Mathf.Max(0, -feet);
        // below the top landing the round ends of the even landings reach back past the door, under the office (user
        // 2026-12-17: backing into their wall counted as leaving the stairwell, and the screen went black)
        float zMin = feet < -1f ? NearZ - Half - 0.3f : AnteZ + WallT / 2;
        bool inShaft = p.Z > zMin && Mathf.Abs(p.X) < Half + 0.3f && p.Z < FarZ + Half + 0.3f && feet < H && feet > -Bottom;
        if (inShaft != _inShaft) Enter(inShaft);
        if (!inShaft && Players.Multi) EnsureChunks(0);   // (someone else may be on the stairs)
        if (!inShaft) { Outside(dt); _lastFeet = feet; _lastPos = p; if (_fatigue > 0) _fatigue = Mathf.Max(0, _fatigue - dt * 4); return; }

        EnsureChunks(Mathf.FloorToInt(depth / ChunkH));
        _cap.Position = CamLocal + new Vector3(0, 0.12f, 0);
        int flight = Mathf.FloorToInt(depth / Drop);
        if (depth > _deepest) _deepest = depth;
        if (flight >= 3) _visited = true;

        // the child, always somewhere far below
        if (_cry != null) _cry.VolumeDb = Mathf.MoveToward(_cry.VolumeDb, feet < -1 ? -24f + 1.5f * Mathf.Sin(Time.GetTicksMsec() / 2300f) : -60f, 20 * dt);

        // climbing back costs, flight for flight: every metre up lowers how much breath you can get back, and it only
        // returns slowly while you rest
        float dy = feet - _lastFeet;
        if (dy > 0 && dy < 0.5f)
        {
            _fatigue += dy * FatiguePerMetre;
            if (Player.MaxStamina - _fatigue < 5 && (_tiredT -= dt) <= 0) { _tiredT = 40; Say("Your legs are burning. It's a long way back up.", 4); }
        }
        else if (_fatigue > 0) _fatigue = Mathf.Max(0, _fatigue - dt * (dy < -0.001f ? 0.5f : 2f));

        // (the landing numbers are stencilled on the walls now: user 2026-12-17, no on-screen text)
        float moved = new Vector2(p.X - _lastPos.X, p.Z - _lastPos.Z).Length() + Mathf.Abs(dy);
        _still = moved < 0.004f ? _still + dt : 0;
        OthersTick(dt, p, depth, flight, moved);

        // the LED markers blink
        _blink += dt;
        bool on = (_blink % 1.2f) < 0.15f;
        foreach (var l in _leds) if (GodotObject.IsInstanceValid(l)) l.Visible = on;
        foreach (var g in _ledGlows) if (GodotObject.IsInstanceValid(g)) g.Visible = on;
        CryTick(dt, depth);
        BreathTick(dt, depth);
        if (_stutterT > 0)
        {
            // your light stutters as it comes (the cap glow and the lamp's beam both)
            _stutterT -= dt;
            bool lit = _stutterT <= 0 || Rnd(0, 1) > 0.55f;
            _cap.Visible = lit;
            if (_beam != null && GodotObject.IsInstanceValid(_beam) && _lampOn) _beam.Visible = lit;
        }
        HoleTick(dt, p, feet);
        if (!_bottomSaid && depth > BottomLanding * Drop - 0.3f && p.Z < NearZ + 0.2f)
        {
            _bottomSaid = true;
            Say("The stairs end. A blank concrete wall where the next flight should be. The crying is above you now - about two hundred metres above you.", 8);
            ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Bottom087);
            if (Log) GD.Print("[087] the bottom");
        }
        FaceTick(dt, depth, flight);
        if (Log && (_logT += dt) >= 1) { _logT = 0; GD.Print($"[087] at {p.ToString("0.00")} {Describe()}"); }
        _lastFeet = feet; _lastPos = p;
    }

    void Enter(bool inShaft)
    {
        _inShaft = inShaft;
        var atmo = Player.IsLocal || !inShaft ? CbAtmosphere.Instance : null;   // (co-op: the fog is this machine's view)
        if (!inShaft && _savedOutdoor == null) atmo = null;
        if (inShaft)
        {
            // whatever you carry, you see a flight and a half
            if (atmo != null) { _savedOutdoor = atmo.Outdoor; atmo.Outdoor = (0.3f, 3.2f, Colors.Black, new Color(0.05f, 0.05f, 0.055f), 4.8f); }
            _cap.Visible = true;
            if (_cry == null && Player.IsLocal && Sfx.Get(Asset("cry087.wav")) is AudioStreamWav w0)
            {
                var w = (AudioStreamWav)w0.Duplicate();
                w.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                w.LoopEnd = (int)(w.GetLength() * w.MixRate);
                _cry = new AudioStreamPlayer { Stream = w, VolumeDb = -60, Autoplay = true };
                Root.AddChild(_cry);
            }
            _faceThisVisit = false;
            _maxFlight = -1;
            _cryLanding = 0;
        }
        else
        {
            if (atmo != null) { atmo.Outdoor = _savedOutdoor; atmo.Environment.VolumetricFogEnabled = false; }
            _savedOutdoor = null; _fogK = 0; _cap.LightEnergy = 0.75f; _cap.OmniRange = 4.4f;
            _cap.Visible = false;
            if (_cry != null) { _cry.QueueFree(); _cry = null; }
            HideFace();
            ClearOthers();
            _burst?.QueueFree(); _burst = null;
        }
        if (Log) GD.Print($"[087] {(inShaft ? "into" : "out of")} the stairwell");
    }

    void Outside(float dt)
    {
        // the door re-locks once it shuts behind you
        if (_released && !_door.Open && _door.OpenState <= 0) { _released = false; _door.Locked = true; }
        // something knocks on the inside of the door: before it has ever been opened (user 2026-12-17), and after a visit
        if ((_visited || !_everOpened) && !_door.Open && DistTo(new Vector3(0, 1, AnteZ)) < 9 && (_knockT -= dt) <= 0)
        {
            _knockT = Rnd(45, 100);
            Sound(Asset("knock087.wav"), new Vector3(0, 1.4f, AnteZ + 0.2f), 10, 0.9f);
            SayNear(W(new Vector3(0, 1.4f, AnteZ)), "Three slow knocks, from the other side of the JANITORIAL door.", 4);
            if (Log) GD.Print("[087] knock");
        }
    }

    void ReleaseTick(float dt)
    {
        if (_volt > 0 && (_volt -= dt) <= 0 && !_released) Say("The panel's hum dies away. The needle falls back to zero.", 4);
        bool live = _volt > 0 && DoorNode.RemoteDoorOn;
        _leverA = Mathf.MoveToward(_leverA, live ? 145 : 35, 300 * dt);
        _lever.RotationDegrees = new Vector3(_leverA, 0, 0);
        float target = live ? -42 + 2 * Mathf.Sin(Time.GetTicksMsec() / 90f) : 50;
        var r = _needle.RotationDegrees;
        _needle.RotationDegrees = r with { Z = Mathf.MoveToward(r.Z, target, 160 * dt) };
        _pilot.MaterialOverride = live ? _pilotOn : _pilotOff;
        if (_hum != null) _hum.VolumeDb = Mathf.MoveToward(_hum.VolumeDb, live ? -6 : -80, 120 * dt);
        if (_barrelT > 0) _barrelT -= dt;
        _barrel.RotationDegrees = new Vector3(0, 0, _barrelT > 0 || (_released && !_door.Locked) ? -90 : 0);
        _lidA = Mathf.MoveToward(_lidA, _boxOpen ? 105 : 0, 200 * dt);
        _lid.RotationDegrees = new Vector3(0, _lidA, 0);
    }

    // ---------------------------------------------------------------- your own breathing (user 2026-12-17)

    float _breathT = 4;
    AudioStreamPlayer? _myBreath;

    /// <summary>The deeper you go, the louder and quicker your own breathing: silent near the top, heard now and then
    /// by landing 20, close in your ears and every couple of seconds past 100 (CB's D-9341 breaths).</summary>
    void BreathTick(float dt, float depth)
    {
        float k = Mathf.Clamp((depth / Drop - 8f) / 100f, 0, 1);   // 0 above landing 8, 1 by landing 108
        if (k <= 0 || (_breathT -= dt) > 0) return;
        if (_myBreath != null && GodotObject.IsInstanceValid(_myBreath) && _myBreath.Playing) return;
        _breathT = Mathf.Lerp(7f, 2.2f, k) * Rnd(0.85f, 1.2f);
        _myBreath = Sfx.Play2D(Root, $"SFX\\Character\\D9341\\breath{Rand(1, 4)}.ogg", Mathf.Lerp(0.08f, 0.9f, k * k * 0.5f + k * 0.5f));
    }

    // ---------------------------------------------------------------- the child, closer (user 2026-12-17)

    int _cryLanding;
    float _cryCd = 20;
    AudioStreamPlayer3D? _burst;
    float _burstT;

    /// <summary>Now and then, on reaching a new landing, the crying comes up the stairwell much closer for a few
    /// seconds: sobbing from a flight or two below, from the dark of the turn, then it falls back to its 200 m.</summary>
    void CryTick(float dt, float depth)
    {
        if (_cryCd > 0) _cryCd -= dt;
        if (_burst != null)
        {
            _burstT += dt;
            // in over a second, out over two, about 6 s in all
            _burst.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(_burstT, 0, 1) * Mathf.Clamp((6.5f - _burstT) / 2, 0, 1) + 0.0001f) - 2;
            if (_cry != null) _cry.VolumeDb = -60;   // the far crying stops while she's close
            if (_burstT > 6.5f) { _burst.QueueFree(); _burst = null; }
            return;
        }
        int n = Mathf.RoundToInt(depth / Drop);
        bool atLanding = Mathf.Abs(depth - n * Drop) < 0.3f;
        if (!atLanding || n <= _cryLanding || n < 3 || n >= BottomLanding) return;
        _cryLanding = n;
        if (_cryCd > 0 || _faceUp || Rnd(0, 1) > 0.2f) return;
        _cryCd = Rnd(45, 100);
        if (Sfx.Get(Asset("cry087.wav")) is not AudioStream st) return;
        _burst = new AudioStreamPlayer3D
        {
            Stream = st, UnitSize = 4f, MaxDistance = 25f, VolumeDb = -80, PitchScale = Rnd(0.94f, 1.06f),
            Position = PathAt((n + Rnd(1.2f, 2.2f)) * Drop) + Vector3.Up * 0.8f,
        };
        Root.AddChild(_burst);
        _burst.Play(Rnd(0, 11));
        _burstT = 0;
        if (Log) GD.Print($"[087] the crying, close, below landing {n}");
    }

    // ---------------------------------------------------------------- landing 89

    void HoleTick(float dt, Vector3 p, float feet)
    {
        float y89 = -HoleLanding * Drop;
        bool near = Mathf.Abs(feet - y89) < 0.5f && new Vector2(p.X - HoleAt.X, p.Z - HoleAt.Z).Length() < 1.6f;
        if (near && !_holeSeen)
        {
            _holeSeen = true;
            Say("A hole in the landing, a metre across. You stop at the edge.", 4);
            ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Hole087);
        }
        if (near && !_holeLit) { _holeLit = true; _holeT = 2f; _holeLight.Visible = true; if (Log) GD.Print("[087] the light below"); }
        if (_holeT > 0)
        {
            _holeT -= dt;
            _holeLight.LightEnergy = _holeT > 0 ? 1.2f * Mathf.Clamp((2f - _holeT) * 6, 0, 1) * Mathf.Clamp(_holeT * 6, 0, 1) : 0;
            if (_holeT <= 0) { _holeLight.Visible = false; Say("The light below goes out. It does not come back.", 4); }
        }
    }

    // ---------------------------------------------------------------- SCP-087-1

    static Vector3 PathAt(float d)
    {
        int n = Mathf.FloorToInt(d / Drop);
        float t = d / Drop - n;
        return n % 2 == 0 ? new Vector3(FlightMid, -d, NearZ + t * Run) : new Vector3(-FlightMid, -d, FarZ - t * Run);
    }

    Vector3 FacePos => PathAt(_faceD) + new Vector3(0, 1.55f, 0);

    void FaceTick(float dt, float depth, int flight)
    {
        if (_face == null || !_faceUp)
        {
            if (flight > _maxFlight)
            {
                _maxFlight = flight;
                // luck, rising with depth (user 2026-12-17): on reaching each new flight past landing 50 it may be waiting
                // anywhere on the next flight or landing below
                if (!_faceThisVisit && Rnd(0, 1) < FaceChanceAt(flight)) SpawnFace((flight + 1 + Rnd(0, 1)) * Drop, depth);
            }
            return;
        }
        var fp = FacePos;
        // it never quite holds still (user 2026-12-17: "more spooky"): a tremor, and now and then a twitch of the head
        _twitchCd -= dt;
        if (_twitchCd <= 0) { _twitchCd = Rnd(0.8f, 3f); _twitch = new Vector3(Rnd(-0.05f, 0.05f), Rnd(-0.03f, 0.02f), 0); _twitchT = Rnd(0.06f, 0.14f); }
        if ((_twitchT -= dt) <= 0) _twitch = Vector3.Zero;
        var tremor = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)) * 0.004f;
        _face.Position = fp + tremor + _twitch;
        float dist = W(fp).DistanceTo(Player.Camera.GlobalPosition);
        // climb two flights clear of it and it is gone (user 2026-12-17): it only lunges every 12 s while you watch it, so
        // backing up the stairs with your eyes on it gets you clear; turn and run and it keeps up. Once it's gone the
        // next flights down roll for it again.
        if (_faceD - depth > EscapeFlights * Drop)
        {
            HideFace();
            _faceThisVisit = false;
            _maxFlight = flight;
            Sound(Asset("jerk087.wav"), fp, 6, 0.4f);
            if (Log) GD.Print($"[087] the face is gone (gap {_faceD - depth:0.0})");
            return;
        }
        bool seen = Sees(fp, 12) && LookAt(fp) > 0.88f;
        if (seen)
        {
            if (!_faceWasSeen && _unseen > 0.5f) Jerk(depth, "look");
            _unseen = 0;
            if ((_seenFor += dt) > 12) { _seenFor = 0; Jerk(depth, "stare"); }
        }
        else
        {
            _seenFor = 0;
            if ((_unseen += dt) > 7) { _unseen = 3.5f; Jerk(depth, "unseen"); }
        }
        _faceWasSeen = seen;
        _faceMat.AlbedoColor = new Color(0.8f, 0.8f, 0.8f, Mathf.Clamp((11f - dist) / 4f, 0, 1));
        // close up the sockets sink deeper, and it is bigger than it should be
        _faceMat.AlbedoTexture = dist < 4f ? _faceTexNear : _faceTexFar;
        _face.Scale = Vector3.One * (1 + 0.3f * Mathf.Clamp((4.5f - dist) / 3.5f, 0, 1));
        // while it is out the crying stops, and there is only the pressure in your ears, louder the nearer it is
        if (_cry != null) _cry.VolumeDb = -60;
        if (_drone == null && Player.IsLocal && Sfx.Get(Asset("drone087.wav")) is AudioStreamWav dw0)
        {
            var dw = (AudioStreamWav)dw0.Duplicate();
            dw.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            dw.LoopEnd = (int)(dw.GetLength() * dw.MixRate);
            _drone = new AudioStreamPlayer { Stream = dw, VolumeDb = -40, Autoplay = true };
            Root.AddChild(_drone);
        }
        if (_drone != null) _drone.VolumeDb = Mathf.Lerp(-6f, -30f, Mathf.Clamp((dist - 1.5f) / 10f, 0, 1));
        if (dist < 1.0f && Player.KillTimer >= 0)
        {
            Sfx.Play2D(Root, "SFX\\Horror\\Horror3.ogg");
            Player.Kill("[DATA EXPUNGED]. Recovery of the subject's remains was not attempted.", DeathKind.Engulf, W(fp));
            if (Log) GD.Print("[087] the face reached the player");
            HideFace();
        }
    }

    void SpawnFace(float d, float depth)
    {
        if (d - depth < 2.5f) d += Drop;
        _faceD = d; _faceUp = true; _faceThisVisit = true; _unseen = 0; _seenFor = 0; _faceWasSeen = false;
        _face ??= new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.5f, 0.62f) }, MaterialOverride = _faceMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        if (_face.GetParent() == null) Root.AddChild(_face);
        _face.Visible = true;
        _face.Position = FacePos;
        if (Log) GD.Print($"[087] the face waits at depth {_faceD:0.0} (player {depth:0.0})");
    }

    void HideFace()
    {
        _faceUp = false;
        _drone?.QueueFree(); _drone = null;
        _stutterT = 0;
        if (_inShaft) _cap.Visible = true;
        if (_face != null) _face.Visible = false;
    }

    /// <summary>It lurches along the stairs toward you: a big bite of the gap, never less than a few steps.</summary>
    void Jerk(float depth, string why)
    {
        float gap = _faceD - depth, step = Mathf.Max(1.6f, Mathf.Abs(gap) * 0.45f);
        _faceD = Mathf.Abs(gap) <= step + 0.3f ? depth : _faceD - Mathf.Sign(gap) * step;
        Sound(Asset("jerk087.wav"), FacePos, 9, 0.9f);
        _stutterT = 0.45f;
        if (Log) GD.Print($"[087] jerk ({why}): gap {gap:0.0} -> {_faceD - depth:0.0}");
    }

    // ---------------------------------------------------------------- the flood lamp, the tape

    void LampTick()
    {
        bool have = _lampOn && Inv.Slots.Any(s => s?.Data.TempName == "lamp087");
        // in the stairwell only the beam sees further (user 2026-12-17: "let only the flashlight illuminate the fog"):
        // the fog's reach goes out, but the dark outside the beam gets darker to match (no ambient, the near glow
        // dimmed), so what isn't in the cone stays as hidden as before; the beam itself lights the haze it crosses
        _fogK = Mathf.MoveToward(_fogK, have && _inShaft ? 1 : 0, 0.02f);
        if (_inShaft && _savedOutdoor != null && CbAtmosphere.Instance is { } atmo)
        {
            atmo.Outdoor = (0.3f + 0.9f * _fogK, 3.2f + 3.3f * _fogK, Colors.Black, new Color(0.05f, 0.05f, 0.055f) * (1 - 0.85f * _fogK), 4.8f + 4f * _fogK);
            _cap.LightEnergy = 0.75f - 0.35f * _fogK;
            _cap.OmniRange = 4.4f - 1.6f * _fogK;
            var env = atmo.Environment;
            bool vol = _fogK > 0.01f;
            if (env.VolumetricFogEnabled != vol)
            {
                env.VolumetricFogEnabled = vol;
                env.VolumetricFogDensity = 0.06f; env.VolumetricFogAlbedo = new Color(0.7f, 0.68f, 0.64f);
                env.VolumetricFogEmission = Colors.Black; env.VolumetricFogAmbientInject = 0; env.VolumetricFogGIInject = 0;
                env.VolumetricFogLength = 14f;
            }
        }
        if (_beam != null && GodotObject.IsInstanceValid(_beam)) _beam.Visible = have && _inShaft;
        if (!have) { if (_lamp != null) _lamp.Visible = false; return; }
        if (_inShaft && (_beam == null || !GodotObject.IsInstanceValid(_beam)))
        {
            _beam = new SpotLight3D
            {
                LightColor = new Color(1f, 0.93f, 0.8f), LightEnergy = 4f, SpotRange = 13f, SpotAngle = 24f, SpotAngleAttenuation = 0.8f,
                SpotAttenuation = 1.1f, ShadowEnabled = true, Position = new Vector3(0.18f, -0.2f, -0.1f), LightVolumetricFogEnergy = 3f,
            };
            Player.Camera.AddChild(_beam);
        }
        if (_lamp == null || !GodotObject.IsInstanceValid(_lamp))
        {
            _lamp = new OmniLight3D { LightColor = new Color(1f, 0.95f, 0.85f), LightEnergy = 1.3f, OmniRange = 9f, OmniAttenuation = 1.2f, Position = new Vector3(0.15f, -0.25f, -0.3f) };
            Player.Camera.AddChild(_lamp);
        }
        _lamp.Visible = !_inShaft;   // in the stairwell: the beam instead
        if (_inShaft && !_lampMsg) { _lampMsg = true; Say("The flood lamp's beam cuts a little way into the dark. Only a little.", 5); }
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "lamp087":
                _lampOn = !_lampOn; item.Data.State = _lampOn ? 1 : 0;   // (goes to a joined player's machine with the item)
                Sound("SFX\\Interact\\LeverFlip.ogg", PlayerLocal, 3, 0.5f);
                Say(_lampOn ? "You switch on Exploration II's flood lamp. 75 watts, still working." : "You switch the flood lamp off.", 4);
                Inv.SelectedItem = null;
                return true;
            case "recorder087" or "pad087" or "notebook087":
                if (item.Data.TempName == "recorder087") Sound("SFX\\Interact\\PickItem2.ogg", PlayerLocal, 3, 0.6f);
                A.Ui.ShowDocument(item.Data.Name, LogText(item.Data.Name) ?? "");
                Inv.SelectedItem = null;
                return true;
            case "tape087":
                A.Ui.ShowDocument("Videotape: Exploration II", TapeText);
                Inv.SelectedItem = null;
                return true;
            case "key087":
                // stays in hand (it used to be put away again, so it could never be used on the switch)
                Say("You hold the SCP-087 release key. Use it on the keyswitch beside the JANITORIAL door.", 4);
                return true;
        }
        return false;
    }

    public override string Describe() =>
        $"door {(_door.Locked ? "locked" : _door.Open ? "open" : "shut")} volt {_volt:0} box {(_boxOpen ? "open" : "shut")} shaft {_inShaft} " +
        $"feet {PlayerLocal.Y - Feet:0.0} landing {(-(PlayerLocal.Y - Feet)) / Drop:0.0} deepest {_deepest / Drop:0.0} chunks [{string.Join(",", _chunks.Keys.OrderBy(k => k))}] " +
        $"dead {Player.KillTimer < 0} face {(_faceUp ? $"{_faceD - Mathf.Max(0, Feet - PlayerLocal.Y):0.0}m" : "-")} stamina {Player.Stamina:0} fatigue {_fatigue:0} fog {CbAtmosphere.Instance?.Outdoor?.Item2:0.0} visited {_visited} hole {_holeLit} drawn {Root.Visible}";

    void ToLanding(int n, Vector3 look)
    {
        float y = -n * Drop;
        var at = n == 0 ? new Vector3(0, 0, 5.8f) : n % 2 == 1 ? new Vector3(0.0f, y, FarZ + 0.35f) : new Vector3(0.0f, y, NearZ - 0.35f);
        var d = look - at;
        Player.Teleport(W(at + Vector3.Up * 0.08f), Mathf.Atan2(-d.X, -d.Z) + Mathf.DegToRad(RootYawDeg));
        _lastFeet = y; _lastPos = at;
    }

    public override void Test(string arg)
    {
        var parts = arg.Split(':');
        int n = parts.Length > 1 && int.TryParse(parts[1], out var v) ? v : 0;
        switch (parts[0])
        {
            case "release":
                _boxOpen = false;
                OpenBoxForTest();
                _volt = 14;
                Release();
                GD.Print($"[087] test release: {Describe()}");
                break;
            case "nopower":
                DoorNode.RemoteDoorOn = false; PullLever(); GD.Print($"[087] test nopower: volt {_volt} door locked {_door.Locked}"); DoorNode.RemoteDoorOn = true;
                break;
            case "deep":
                _door.Locked = false; _door.SnapOpen(); _released = true;
                ToLanding(n, n % 2 == 1 ? new Vector3(-0.7f, -n * Drop - 1, NearZ) : new Vector3(0.7f, -n * Drop - 1, FarZ));
                GD.Print($"[087] test deep {n}");
                break;
            case "up":
                _door.Locked = false; _door.SnapOpen(); _released = true;
                ToLanding(n, n % 2 == 1 ? new Vector3(0.7f, -n * Drop + 2, NearZ) : new Vector3(-0.7f, -n * Drop + 2, FarZ));
                GD.Print($"[087] test up from {n}");
                break;
            case "climb":
                _door.Locked = false; _door.SnapOpen(); _released = true;
                Player.Stamina = 100;
                _climbTest = n * Drop;
                ToLanding(n, new Vector3(-0.7f, -n * Drop + 2, FarZ));
                break;
            case "faceshow":
                _door.Locked = false; _door.SnapOpen(); _released = true;
                ToLanding(60, PathAt(60 * Drop + 1.8f) + Vector3.Up * 1.55f);
                _faceShow = 20;
                break;
            case "face":
                _door.Locked = false; _door.SnapOpen(); _released = true;
                ToLanding(60, new Vector3(0.7f, -60 * Drop - 1, FarZ));
                _faceTest = 30;
                break;
            case "others":   // stand on a deep landing and call up each of the others in turn
                _door.Locked = false; _door.SnapOpen(); _released = true;
                ToLanding(20, new Vector3(0.7f, -20 * Drop - 1, FarZ));
                _othersCd = 0.5f; _othersTest = true;
                break;
            case "bottom":
                _door.Locked = false; _door.SnapOpen(); _released = true;
                ToLanding(BottomLanding, new Vector3(0.7f, -BottomLanding * Drop + 1, FarZ));
                break;
            case "lamp":
                _door.Locked = false; _door.SnapOpen(); _released = true;
                { var it = Item("Flood Lamp (Exploration II)", "lamp087", PlayerLocal + Vector3.Up * 0.5f); Inv.PickItem(it); _lampOn = false; UseItem(it); }
                ToLanding(n, new Vector3(0.7f, -n * Drop - 2, FarZ));
                break;
            case "knock":
                _visited = true; _knockT = 0.5f;
                Player.Teleport(W(new Vector3(0, 0.05f, 2.6f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
                GD.Print("[087] test knock");
                break;
        }
    }

    float _faceTest, _climbTest = -1, _faceShow;
    bool _othersTest, _bottomSaid, _everOpened, _pillsOut;
    int _othersKind;
    /// <summary>The climb test: carried up the stairs at a walking pace (about 0.45 m a second up), flight after flight.</summary>
    void ClimbTest(float dt)
    {
        _climbTest -= 0.45f * dt;
        var at = PathAt(_climbTest);
        Player.Teleport(W(at + Vector3.Up * 0.12f), Player.Rotation.Y);
        if (_climbTest <= 0.3f) { GD.Print($"[087] climb test done: stamina {Player.Stamina:0}"); _climbTest = -1; }
    }
    void FaceTest()
    {
        float depth = Mathf.Max(0, Feet - PlayerLocal.Y);
        SpawnFace(62 * Drop, depth);
        GD.Print($"[087] test face: {Describe()}");
        for (int i = 0; i < 12 && Mathf.Abs(_faceD - depth) > 0.01f; i++) Jerk(depth, "test");
        GD.Print($"[087] test face after jerks: {Describe()}");
    }
    void OpenBoxForTest()
    {
        _boxOpen = true; _keyOut = true;
        var key = Item("SCP-087 Release Key", "key087", PlayerLocal + Vector3.Up * 0.5f);
        Inv.PickItem(key);
    }

    const string DocText = @"Item #: SCP-087

Object Class: Euclid

Special Containment Procedures: SCP-087 is located in an Entrance Zone maintenance corridor behind a door disguised as a janitorial closet. The door is lined with sound-dampening foam and held by an electrical release: it can only be opened with the SCP-087 release key, kept in the Level 3 key safe at the security post, turned while the wall panel supplies the release voltage. No personnel are to descend without O5 approval. All explorations are to be recorded.

Description: SCP-087 is an unlit platform staircase. Each flight has thirteen steps at an angle of about 38 degrees; each landing is a half-circle, and the stairs reverse direction at each one. No bottom has been reached. Whatever lighting a subject carries, no more than about one and a half flights below can be seen.

From the moment the door is opened, a voice resembling a child's, crying and asking for help, can be heard. It appears to come from approximately 200 m below the subject, wherever the subject is, and does not get closer however far the subject descends.

Exploration records (I-IV): none of the four exploration subjects returned. Their audio logs and notes were not recovered and are believed to remain in SCP-087 with them, on the landings where they stopped. D-9035 left LED markers on the landings he passed. Personnel retrieving them do so on the same terms as any other descent.

Between landings 50 and 90, an entity designated SCP-087-1 has been encountered: a face, without eyes, nose or mouth in the ordinary sense, appearing at the foot of a flight. It approaches when the subject looks away. Contact is fatal.

Note: knocking has been reported from the inside of the door after explorations. No one is inside.";

    const string TapeText = @"VIDEOTAPE: EXPLORATION II (D-9884) - TRANSCRIPT

[00:00] Door opens. Flood lamp on. The beam lights the first flight and a half and nothing further.
D-9884: That's a big lamp. Why can't I see?
[00:41] Crying, faint. D-9884 calls out. The crying continues, unchanged.
[06:12] Landing 12. Exploration I's recorder, where D-9035 left it.
[11:58] Landing 17. Brown residue on the landing, dried, spread in a wide splash. D-9884 steps around it.
[19:30] Landing 24. D-9884 is breathing hard.
D-9884: It's still the same. It's still right under me. It hasn't moved.
[22:04] D-9884 sets the camera down to rest. Static.
[22:09] The image returns. The camera is lying on its side. D-9884 is sitting against the wall, the lamp beside him.
[22:40] D-9884, whispering: There's someone on the landing below. Standing. Looking up at me.
[23:11] The crying stops for three seconds. It resumes.
[23:30] D-9884 puts his hands over his face. He does not move again.
[23:52] The lamp, on, moves off down the stairs. Nothing is seen carrying it.
[24:00] End of tape.

Note: the camera and tape were found on landing 24 by Exploration III, beside the body of D-9884. The flood lamp was found fourteen landings further down, still switched on.";
}

/// <summary>A one-material mesh built face by face, each face wound to show toward the normal it is given.</summary>
sealed class MeshB
{
    readonly SurfaceTool _st = new();
    bool _any;
    public MeshB() { _st.Begin(Mesh.PrimitiveType.Triangles); }

    public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, float tile = 2f)
    {
        var (u, v) = Axes(n);
        Add(a, b, c, n, new Vector2(a.Dot(u), -a.Dot(v)) / tile, new Vector2(b.Dot(u), -b.Dot(v)) / tile, new Vector2(c.Dot(u), -c.Dot(v)) / tile);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float tile = 2f)
    {
        Tri(a, b, c, n, tile);
        Tri(a, c, d, n, tile);
    }

    static (Vector3 u, Vector3 v) Axes(Vector3 n)
    {
        // texture axes in the face's plane: horizontal faces use x/z, the rest run along their horizontal direction
        if (Mathf.Abs(n.Y) > 0.7f) return (Vector3.Right, Vector3.Back);
        var u = new Vector3(-n.Z, 0, n.X).Normalized();
        return (u, n.Cross(u).Normalized());
    }

    void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        // Godot front faces are clockwise seen from the front (double-sided materials flip the normal on back faces)
        if ((b - a).Cross(c - a).Dot(n) > 0) { (b, c) = (c, b); (ub, uc) = (uc, ub); }
        _st.SetNormal(n); _st.SetUV(ua); _st.AddVertex(a);
        _st.SetNormal(n); _st.SetUV(ub); _st.AddVertex(b);
        _st.SetNormal(n); _st.SetUV(uc); _st.AddVertex(c);
        _any = true;
    }

    public MeshInstance3D? Inst(Node3D parent, Material m)
    {
        if (!_any) return null;
        var mi = new MeshInstance3D { Mesh = _st.Commit(), MaterialOverride = m };
        parent.AddChild(mi);
        return mi;
    }
}
