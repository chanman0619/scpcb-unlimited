using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World.Npcs;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-015 "Pipe Nightmare" (Dr Gears; illustration Scorpion451). The warehouse is off-site; here it
/// has come through the facility's plumbing into an HCZ maintenance pipe room: among the real
/// pipes, wrong ones of bone, flesh, glass and granite burst out of the back wall and spread over
/// it and the ceiling (never the floor), some with the Foundation's caps blown off. A capping
/// station by the door (sealant canisters, the logbook) and a 2 m clearance line, as the procedures ask.
/// It grows very slowly, and only while nobody watches. Sprinting close to it or using an item
/// near it bursts a pipe (random contents: oil, mercury, rats, insects, ground glass, sea water,
/// entrails, molten iron); stepping back out of the spray stops the harm. A canister of sealant
/// caps an open pipe; trying to repair one (clicking it) bursts it. Banging and screams in the pipes.
/// </summary>
public sealed class Scp015 : AnnexModule
{
    public override string Number => "015";
    public override string Title => "Pipe Nightmare";
    public override string Zone => "HCZ";
    public override float Width => 14f;
    public override float Depth => 14f;
    public override int EntranceKey => 3; // no level in the article: Euclid, Level 3

    const float H = 3.8f;
    const float Clearance = 2f;

    sealed class Pipe
    {
        public Node3D Node = null!;
        public Vector3 Tip, Dir;
        public bool Capped, Shown;
        public ScpcbD.Sim.Map.RoomInstance? Room; // grown out into this map room (null: its own)
        public float R;
        public Node3D? Cap;
    }
    readonly List<Pipe> _pipes = new();
    int _hidden; // pipes not grown yet (the first _pipes.Count - _hidden are shown)

    // the current burst
    Pipe? _burst;
    int _content;
    float _burstT, _growT = 70 * 80, _ambT = 70 * 12;
    GpuParticles3D? _spray;
    StandardMaterial3D? _sprayMat;
    bool _warned;

    static readonly string[] Contents = { "oil", "mercury", "rats", "insects", "ground glass", "sea water", "entrails", "molten iron" };
    static readonly Color[] SprayColor =
    {
        new(0.05f, 0.04f, 0.03f), new(0.75f, 0.77f, 0.8f), new(0.3f, 0.25f, 0.2f), new(0.15f, 0.14f, 0.1f),
        new(0.85f, 0.85f, 0.88f), new(0.35f, 0.5f, 0.55f), new(0.5f, 0.12f, 0.12f), new(1f, 0.5f, 0.1f),
    };

    public override float? PhotoFov => 55;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.5f, 0, 6.5f), new Vector3(0.5f, 2.6f, 13.5f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.5f), new Color(1f, 0.95f, 0.85f), 2.6f, 13);
        Kit.Light(new Vector3(0, H - 0.15f, 9.0f), new Color(1f, 0.88f, 0.75f), 2.2f, 12);
        // a work light on a stand by the tape, aimed at the growth
        var spot = new SpotLight3D { Position = new Vector3(3.2f, 2.0f, 8.8f), LightEnergy = 3f, SpotRange = 9, SpotAngle = 40, LightColor = new Color(1f, 0.93f, 0.8f) };
        Root.AddChild(spot);
        spot.Basis = Basis.LookingAt(new Vector3(0.4f, 2.0f, Depth) - spot.Position, Vector3.Up); // local: the module may be moved/turned
        AnnexMesh.Cyl(Root, new Vector3(3.2f, 1.0f, 8.8f), 0.025f, 2.0f, AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.2f), 0.5f), null, 8);
        Kit.Box(new Vector3(3.2f, 2.05f, 8.86f), new Vector3(0.3f, 0.22f, 0.14f), AnnexMesh.Solid(new Color(0.85f, 0.65f, 0.1f), 0.6f), 1f, false);
        Kit.Light(new Vector3(-4.6f, H - 0.15f, 2.6f), new Color(1f, 0.95f, 0.85f), 0.8f, 6);
        var red = Kit.Light(new Vector3(-3, H - 0.15f, 12.5f), new Color(1f, 0.35f, 0.25f), 0.5f, 7);

        // the real pipes: runs along both side walls and over the ceiling
        var steel = AnnexKit.Mat("Pipes.jpg");
        foreach (float sx in new[] { -1f, 1f })
            foreach (var (y, r) in new[] { (0.55f, 0.12f), (1.05f, 0.09f), (3.4f, 0.16f) })
                AnnexMesh.Cyl(Root, new Vector3(sx * (hw - 0.22f - r), y, Depth / 2), r, Depth - 0.4f, steel, new Vector3(90, 0, 0), 14);
        foreach (float x in new[] { -3.5f, -1.2f, 2.2f })
            AnnexMesh.Cyl(Root, new Vector3(x, H - 0.3f, Depth / 2 - 1.5f), 0.11f, Depth - 3.4f, steel, new Vector3(90, 0, 0), 14);

        // the breach in the back wall: a ragged dark hole with broken concrete round it
        var dark = AnnexMesh.Solid(new Color(0.03f, 0.02f, 0.02f), 1f);
        AnnexMesh.Cyl(Root, new Vector3(0.4f, 2.1f, Depth - 0.006f), 1.5f, 0.004f, dark, new Vector3(90, 0, 0), 14);
        var rng = new System.Random(15);
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * Mathf.Tau;
            var c = new Vector3(0.4f + Mathf.Cos(a) * Rnd(1.35f, 1.7f, rng), 2.1f + Mathf.Sin(a) * Rnd(1.35f, 1.6f, rng), Depth - Rnd(0.06f, 0.16f, rng));
            Kit.Box(c, new Vector3(Rnd(0.2f, 0.45f, rng), Rnd(0.15f, 0.35f, rng), Rnd(0.12f, 0.28f, rng)), wall, 1f, false, null, Rnd(0, 90, rng));
        }
        for (int i = 0; i < 9; i++)
            Kit.Box(new Vector3(Rnd(-2f, 2.5f, rng), 0.06f, Depth - Rnd(0.4f, 2.0f, rng)), new Vector3(Rnd(0.15f, 0.35f, rng), 0.12f, Rnd(0.15f, 0.3f, rng)), wall, 1f, false, null, Rnd(0, 90, rng));

        // the wrong pipes: out of the hole, over the back wall and along the ceiling (never the floor)
        BuildPipes(rng);
        // a hand on a pipe is a repair attempt
        foreach (var p in _pipes) { var pp = p; Click(p.Tip, 1.6f, () => Repair(pp), () => pp.Shown); }

        // the clearance line, 2 m out from the nearest growth
        var tape = AnnexMesh.Tex("hazard.png", 1f, 0.9f);
        Kit.Box(new Vector3(0, 0.004f, 9.6f), new Vector3(Width - 0.3f, 0.008f, 0.12f), tape, 1f, false);
        Kit.Plate("SCP-015\nMAINTAIN 2 m CLEARANCE\nNO TOOLS - NO REPAIRS", new Vector3(-hw + 0.006f, 1.8f, 9.2f), 90, 0.75f, AnnexPlates.Style.Caution);

        // the capping station by the door: steel table, sealant, the logbook
        var bench = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.5f, 0.6f);
        Kit.Box(new Vector3(-4.6f, 0.45f, 2.6f), new Vector3(1.0f, 0.9f, 2.0f), bench, 2f, true);
        for (int i = 0; i < 3; i++) Item("Sealant Canister", "sealant015", new Vector3(-4.75f + (i % 2) * 0.3f, 0.92f, 1.95f + i * 0.4f));
        Doc("SCP-015 Capping Log", CapLog, new Vector3(-4.5f, 0.92f, 3.3f));
        Doc("Document SCP-015", DocText, new Vector3(-4.35f, 0.92f, 2.9f));
        Kit.Plate("CAPPING STATION", new Vector3(-hw + 0.006f, 1.9f, 2.6f), 90, 0.6f, AnnexPlates.Style.Steel);
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(4.6f, 0, 2.2f), 15, 0.9f, true);

        // steam haze from a burst cap, and the plant's hum
        Loop("SFX\\Ambient\\Zone2\\Ambient4.ogg", new Vector3(0, 2, Depth - 1), 12f, -8);
    }

    static float Rnd(float a, float b, System.Random r) => a + (float)r.NextDouble() * (b - a);

    void BuildPipes(System.Random rng)
    {
        var mats = new[]
        {
            AnnexMesh.Tex("flesh.png", 1f, 0.55f), AnnexMesh.Tex("bone.png", 1f, 0.8f), AnnexMesh.Tex("granite.png", 1f, 0.8f),
            AnnexMesh.Tex("rust.png", 1f, 0.85f), AnnexMesh.Tex("skinwall.png", 1f, 0.6f),
        };
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.85f, 0.85f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var hole = new Vector3(0.4f, 2.1f, Depth);
        // shown now (16), then a few more that grow in later (8)
        for (int i = 0; i < 44; i++)
        {
            bool ceiling = i % 3 == 2;
            Vector3 a, dir;
            if (ceiling) { a = new Vector3(Rnd(-4.5f, 4.5f, rng), H, Depth - Rnd(0.3f, 3.2f, rng)); dir = new Vector3(Rnd(-0.4f, 0.4f, rng), -1, Rnd(-0.8f, -0.2f, rng)).Normalized(); }
            else if (i % 3 == 0) { a = hole + new Vector3(Rnd(-1.1f, 1.1f, rng), Rnd(-1.0f, 1.1f, rng), 0); dir = new Vector3(Rnd(-0.6f, 0.6f, rng), Rnd(-0.4f, 0.35f, rng), -1).Normalized(); }
            else
            {
                // out of the wall, then mostly along it (a creeping mat), turning out at the end
                a = new Vector3(Rnd(-5.8f, 5.8f, rng), Rnd(1.0f, 3.4f, rng), Depth);
                float ang = Rnd(0, Mathf.Tau, rng);
                dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.7f, -0.22f).Normalized();
            }
            float len = Rnd(1.2f, 2.8f, rng), r0 = Rnd(0.09f, 0.22f, rng);
            var path = AnnexMesh.Wander(a - dir * 0.15f, dir, len, 6, 0.18f, 150 + i);
            // keep it off the floor: nothing grows lower than 0.5 m
            for (int k = 0; k < path.Count; k++) if (path[k].Y < 0.5f) path[k] = path[k] with { Y = 0.5f + k * 0.02f };
            var node = new Node3D { Name = $"Pipe{i}" };
            Root.AddChild(node);
            bool isGlass = i % 7 == 3;
            var mesh = AnnexMesh.Tube(path, t => r0 * (1 - 0.25f * t), 10, len * 2);
            var mi = AnnexMesh.Inst(mesh, isGlass ? glass : mats[rng.Next(mats.Length)], node);
            if (!isGlass) AnnexMesh.Collide(node);
            var tip = path[^1];
            var tdir = (path[^1] - path[^2]).Normalized();
            // a ring of collar at the mouth: the open end
            AnnexMesh.Torus(node, tip, r0 * 0.74f, r0 * 0.1f, AnnexMesh.Solid(new Color(0.25f, 0.2f, 0.18f), 0.8f), RotFor(tdir));
            var p = new Pipe { Node = node, Tip = tip, Dir = tdir, Shown = i < 32, R = r0 };
            node.Visible = p.Shown;
            _pipes.Add(p);
            // a few of the first ones were capped by the Foundation (some caps since blown off)
            if (i < 32 && i % 4 == 1) CapPipe(p, quiet: true);
        }
        _hidden = _pipes.Count(p => !p.Shown);
    }

    /// <summary>Euler degrees turning a torus's axis (local y) onto dir.</summary>
    static Vector3 RotFor(Vector3 dir)
    {
        var q = new Quaternion(Vector3.Up, dir.Normalized());
        return new Basis(q).GetEuler() * (180f / Mathf.Pi);
    }

    void CapPipe(Pipe p, bool quiet = false)
    {
        p.Capped = true;
        var cap = new Node3D();
        Root.AddChild(cap);
        AnnexMesh.Cyl(cap, p.Tip + p.Dir * 0.04f, p.R * 1.25f, 0.1f, AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.45f, 0.6f), RotFor(p.Dir), 16);
        AnnexMesh.Cyl(cap, p.Tip + p.Dir * 0.1f, p.R * 0.4f, 0.04f, AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.1f), 0.6f), RotFor(p.Dir), 10);
        p.Cap = cap;
        if (!quiet) Sfx.Play3D(cap, "SFX\\General\\Hiss.ogg", 6, 0.6f);
    }

    IEnumerable<Pipe> Open => _pipes.Where(p => p.Shown && !p.Capped);

    Pipe? NearestOpen(float range)
    {
        var me = PlayerLocal + Vector3.Up * 1.0f;
        Pipe? best = null; float bd = range;
        foreach (var p in Open) { float d = p.Tip.DistanceTo(me); if (d < bd) { bd = d; best = p; } }
        return best;
    }

    float NearestGrowth()
    {
        var me = PlayerLocal + Vector3.Up * 1.0f;
        float bd = 99;
        foreach (var p in _pipes) if (p.Shown) bd = Mathf.Min(bd, p.Tip.DistanceTo(me));
        return bd;
    }

    // ---------------------------------------------------------------- bursting

    void Burst(Pipe p, string why, int content = -1)
    {
        if (_burst != null) return;
        _burst = p;
        _content = content >= 0 ? content : Rand(0, Contents.Length - 1);
        _burstT = 70 * 5;
        if (p.Capped && p.Cap != null) { p.Cap.QueueFree(); p.Capped = false; }
        Sfx.Play3D(p.Node, "SFX\\General\\Hiss.ogg", 12, 1f);
        Sfx.Play3D(p.Node, "SFX\\Room\\TunnelBurst.ogg", 12, 0.8f);
        // the spray: particles out of the mouth, coloured by what comes out
        _sprayMat = new StandardMaterial3D { AlbedoColor = SprayColor[_content], Roughness = 0.6f, VertexColorUseAsAlbedo = false, EmissionEnabled = _content == 7, Emission = new Color(1f, 0.4f, 0.05f), EmissionEnergyMultiplier = 2f };
        _spray?.QueueFree();
        _spray = new GpuParticles3D
        {
            Amount = 220, Lifetime = 0.9f, Position = p.Tip, Emitting = true, OneShot = false,
            ProcessMaterial = new ParticleProcessMaterial
            {
                Direction = p.Dir, Spread = 18, InitialVelocityMin = 3.5f, InitialVelocityMax = 6f, Gravity = new Vector3(0, -9.8f, 0),
                ScaleMin = 0.6f, ScaleMax = 1.4f,
            },
            DrawPass1 = new SphereMesh { Radius = 0.03f, Height = 0.06f, RadialSegments = 6, Rings = 3, Material = _sprayMat },
        };
        Root.AddChild(_spray);
        var sprayNode = _spray;
        ScpcbD.World.Npcs.NpcHuman.AddThreat(sprayNode, true, null, () => _spray == sprayNode && _burst != null).Label = "015";
        if (DistTo(p.Tip) < 14) Say(why + $" The pipe bursts: {Contents[_content]} pours out of it!", 5);
    }

    void BurstTick(float ft)
    {
        if (_burst == null) return;
        _burstT -= ft;
        var me = PlayerLocal + Vector3.Up * 1.0f;
        var toMe = me - _burst.Tip;
        // in the spray: within reach and roughly in front of the mouth
        bool hit = toMe.Length() < 2.6f && (toMe.Length() < 0.9f || toMe.Normalized().Dot(_burst.Dir) > 0.35f) && Player.KillTimer >= 0;
        if (hit)
        {
            float d = toMe.Length();
            switch (_content)
            {
                case 0: AnnexEffects.SpeedThisTick(0.7f); Player.CameraShake = Mathf.Max(Player.CameraShake, 1); if (!_warned) Say("Black oil coats the floor. You can barely keep your feet.", 4); break;
                case 1: Player.Injuries += 0.0025f * ft; Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 3); if (!_warned) Say("Silver beads of mercury spatter you. Your mouth tastes of metal.", 4); break;
                case 2: Player.Injuries += 0.0018f * ft; if (Rand(0, 60) == 0) Sfx.Play2D(Root, $"SFX\\SCP\\372\\Rustle{Rand(0, 2)}.ogg", 0.6f); if (!_warned) Say("Rats pour out over your feet, biting.", 4); break;
                case 3: Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 4); if (!_warned) Say("A cloud of insects swarms into your face.", 4); break;
                case 4: Player.Injuries += 0.004f * ft; if (!_warned) Say("Ground glass sprays across you. You're bleeding.", 4); break;
                case 5: Player.Stamina = Mathf.Max(0, Player.Stamina - 0.6f * ft); AnnexEffects.SpeedThisTick(0.75f); if (!_warned) Say("Freezing sea water knocks the breath out of you.", 4); break;
                case 6: Player.Sanity -= 2.5f * ft; Drinks.VomitTimer = Mathf.Max(Drinks.VomitTimer, 1); if (!_warned) Say("Warm entrails slop out of the pipe onto you.", 4); break;
                case 7:
                    if (d < 1.3f) { Kill(); return; }
                    Player.Injuries += 0.01f * ft; if (!_warned) Say("Molten iron spits out of the pipe. The heat is unbearable.", 4); break;
            }
            _warned = true;
            if (Player.Injuries > 5.5f) { Kill(); return; }
        }
        SprayNpcs(ft);
        if (_burstT <= 0)
        {
            if (_spray != null) _spray.Emitting = false;
            _burst = null; _warned = false;
        }
    }

    void Kill()
    {
        if (_burst?.Room is { } br) { Player.KillAs(DeathKind.Choke, null, $"Subject D-9341 found dead in {br.Template.Name}, beside a cluster of pipes that do not appear on any of the facility's plumbing plans. Cause of death consistent with exposure to the contents of SCP-015.\n\nSCP-015 has spread beyond its containment room. Maintenance staff are reminded that no unlisted pipe is to be touched, capped or repaired without Level 3 authorisation."); return; }
        Player.KillAs(DeathKind.Choke, null, "Subject D-9341 found dead in the HCZ pipe maintenance room. Cause of death consistent with exposure to the contents of SCP-015.\n\nNote from the recovering agent: several of the newer pipes in the room have orange fabric woven into their walls. It matches D-class jumpsuits. Recommend checking the missing personnel list against the number of new pipes.");
    }

    // ---------------------------------------------------------------- the player and the pipe

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == "sealant015")
        {
            var p = NearestOpen(1.8f);
            if (p == null) { Say("A canister of fast-setting sealant. Use it right beside an open pipe of SCP-015.", 5); Inv.SelectedItem = null; return true; }
            CapPipe(p);
            Inv.RemoveItem(item);
            Say("You hold the canister to the mouth of the pipe and empty it. The foam sets hard into a cap. Something inside thumps against it.", 6);
            return true;
        }
        // any other item used near the growth sets it off (the item still does its thing)
        if (NearestOpen(Clearance + 0.3f) is { } near) Burst(near, $"Using the {item.Data.Name} so close to it was a mistake.");
        return false;
    }

    public override void Tick(float ft)
    {
        BurstTick(ft);
        bool inside = PlayerInside;
        // growing, very slowly, only while nobody is watching
        bool watched = inside && LookAt(new Vector3(0.4f, 2.4f, Depth - 0.5f)) > 0.55f;
        if (!watched && _hidden > 0 && (_growT -= ft) <= 0)
        {
            _growT = 70 * Rnd(60, 120);
            var p = _pipes.First(q => !q.Shown);
            p.Shown = true; p.Node.Visible = true; _hidden--;
        }
        SpreadTick(ft);
        // sprinting near it (here, or wherever it has grown to)
        bool sprinting = ScpcbD.Core.KeyBinds.Held("sprint") && Player.CurrSpeed > 0.01f && Player.Stamina > 0;
        if (sprinting && _burst == null && NearestOpen(Clearance) is { } p2) Burst(p2, "Your running footsteps shake the floor.");
        if (!inside) return;
        // banging and screams down the pipes
        if ((_ambT -= ft) <= 0)
        {
            _ambT = 70 * Rnd(15, 45);
            var src = _pipes.Where(q => q.Shown).ElementAt(Rand(0, _pipes.Count(q => q.Shown) - 1));
            if (Rand(0, 2) == 0) Sound($"SFX\\Room\\895Chamber\\GuardScream{Rand(1, 3)}.ogg", src.Tip, 9, 0.35f);
            else Sound("SFX\\Room\\106Chamber\\MagnetDown.ogg", src.Tip, 9, 0.5f);
        }
        if (NearestGrowth() < Clearance && !_crossed) { _crossed = true; Say("You're inside the 2 m clearance. The pipes nearest you twitch.", 5); }
        if (NearestGrowth() > Clearance + 1) _crossed = false;
    }
    bool _crossed;

    // ---------------------------------------------------------------- spreading
    // (user request 2026-12-09: map-wide, NPCs included) It works its way into the facility's own
    // plumbing: every few minutes, while nobody's looking, a knot of wrong pipes breaks out of a wall
    // of a nearby room (pipe rooms and tunnels first). Out there they burst the same way - for
    // anyone running past, NPCs included.

    float _spreadT = 70 * 240, _npcT = 35;
    readonly HashSet<ScpcbD.Sim.Map.RoomInstance> _grown = new();
    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;
    const int MaxRooms = 6;

    static bool PipeRoom(string n) => n.Contains("pipe") || n.Contains("tunnel") || n.Contains("shaft") || n.Contains("servers") || n.Contains("fan") || n.Contains("pit");

    void SpreadTick(float ft)
    {
        if (_grown.Count < MaxRooms && (_spreadT -= ft) <= 0)
        {
            _spreadT = 70 * Rnd(240, 420);
            var door = W(AnnexWorld.DoorOutside);
            var zone = AnnexWorld.NearestRoom(A, door)?.Zone;
            const float K2 = Units.BlitzToMeters;
            var pick = Facility.Layout.Rooms
                .Where(r => !_grown.Contains(r) && (zone == null || r.Zone == zone))
                .Select(r => (r, c: new Vector3(r.X * K2, r.Y * K2, -r.Z * K2)))
                .Where(t => t.c.DistanceTo(door) < 70 && t.c.DistanceTo(Player.GlobalPosition) > 14) // never where you can see it happen
                .OrderBy(t => t.c.DistanceTo(door) * (PipeRoom(t.r.Template.Name) ? 0.4f : 1f))
                .FirstOrDefault();
            if (pick.r != null) GrowInto(pick.r, pick.c);
        }
        // anyone running close by sets one off
        if ((_npcT -= ft) > 0 || _burst != null) return;
        _npcT = 35;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible || h.CurrSpeed < 0.022f) continue;
            var at = L(h.GlobalPosition) + Vector3.Up;
            var p = Open.FirstOrDefault(q => q.Tip.DistanceTo(at) < Clearance);
            if (p == null) continue;
            if (PopLog) GD.Print($"[015] {h.Name} ran past a pipe{(p.Room != null ? " in " + p.Room.Template.Name : "")}: it bursts");
            Burst(p, $"{h.Name} runs past the pipes.");
            return;
        }
    }

    /// <summary>A knot of pipes out of a wall of a map room: rays out from its middle find the walls.</summary>
    void GrowInto(ScpcbD.Sim.Map.RoomInstance r, Vector3 centre)
    {
        var space = Root.GetWorld3D().DirectSpaceState;
        var rng = new System.Random(r.Index * 7919 + 15);
        var from = centre + Vector3.Up * 1.8f;
        var hits = new List<(Vector3 at, Vector3 n)>();
        for (int k = 0; k < 12; k++)
        {
            float ang = k * Mathf.Tau / 12 + Rnd(0, 0.3f, rng);
            var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(from, from + dir * 9, 1));
            if (hit.Count == 0) continue;
            var at = (Vector3)hit["position"]; var n = (Vector3)hit["normal"];
            if (Mathf.Abs(n.Y) > 0.3f || at.DistanceTo(from) < 1.5f) continue;
            hits.Add((at, n));
        }
        if (hits.Count == 0) { _grown.Add(r); return; }
        _grown.Add(r);
        var (wAt, wN) = hits[rng.Next(hits.Count)];
        var mats = new[] { AnnexMesh.Tex("flesh.png", 1f, 0.55f), AnnexMesh.Tex("bone.png", 1f, 0.8f), AnnexMesh.Tex("granite.png", 1f, 0.8f), AnnexMesh.Tex("rust.png", 1f, 0.85f) };
        var inv = Root.GlobalBasis.Inverse();
        var nL = (inv * wN).Normalized();
        var side = nL.Cross(Vector3.Up).Normalized();
        int count = rng.Next(4, 7);
        for (int i = 0; i < count; i++)
        {
            var aG = wAt + Vector3.Down * Rnd(-0.6f, 1.0f, rng) + (Root.GlobalBasis * side) * Rnd(-1.2f, 1.2f, rng);
            var a = L(aG);
            var dir = (nL * Rnd(0.5f, 1f, rng) + side * Rnd(-0.9f, 0.9f, rng) + Vector3.Up * Rnd(-0.3f, 0.4f, rng)).Normalized();
            float len = Rnd(1.0f, 2.2f, rng), r0 = Rnd(0.07f, 0.17f, rng);
            var path = AnnexMesh.Wander(a - dir * 0.12f, dir, len, 5, 0.16f, 900 + r.Index * 10 + i);
            var node = new Node3D { Name = $"Pipe015_{r.Template.Name}_{i}" };
            Root.AddChild(node);
            AnnexMesh.Inst(AnnexMesh.Tube(path, t => r0 * (1 - 0.25f * t), 10, len * 2), mats[rng.Next(mats.Length)], node);
            AnnexMesh.Collide(node);
            var tip = path[^1]; var tdir = (path[^1] - path[^2]).Normalized();
            AnnexMesh.Torus(node, tip, r0 * 0.74f, r0 * 0.1f, AnnexMesh.Solid(new Color(0.25f, 0.2f, 0.18f), 0.8f), RotFor(tdir));
            _pipes.Add(new Pipe { Node = node, Tip = tip, Dir = tdir, Shown = true, R = r0, Room = r });
        }
        if (PopLog) GD.Print($"[015] grew into {r.Template.Name} ({count} pipes), {_grown.Count} rooms");
    }

    /// <summary>NPCs caught in the spray of a burst: hurt by what comes out (molten iron kills).</summary>
    void SprayNpcs(float ft)
    {
        if (_burst == null) return;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible) continue;
            var to = L(h.GlobalPosition) + Vector3.Up - _burst.Tip;
            if (!(to.Length() < 2.6f && (to.Length() < 0.9f || to.Normalized().Dot(_burst.Dir) > 0.35f))) continue;
            float dmg = _content switch { 7 => to.Length() < 1.3f ? 200 : 0.3f, 4 => 0.12f, 1 or 2 => 0.08f, 6 => 0f, _ => 0.01f } * ft;
            h.Hurt(dmg, _content is 4 or 2 or 7);
            if (h.IsDead && PopLog) GD.Print($"[015] {h.Name} killed by {Contents[_content]}");
        }
    }

    void Repair(Pipe p) => Burst(p, "You try to tighten the fitting.");

    public override string Describe() => $"inj {Player.Injuries:0.00} {_pipes.Count(p => p.Shown)} pipes, {Open.Count()} open, {_hidden} to grow" + (_burst != null ? $", BURST {Contents[_content]}" : "");

    public override void Test(string arg)
    {
        if (arg == "spread") { _spreadT = 1; return; }
        if (arg.StartsWith("burst")) { _burst = null; Burst(NearestOpen(99) ?? Open.First(), "Test.", arg.Length > 5 ? int.Parse(arg[5..]) : -1); }
        if (arg == "grow") { _growT = 1; }
    }


    // ---------------------------------------------------------------- documents

    const string DocText = @"Item #: SCP-015

Object Class: Euclid

Special Containment Procedures: SCP-015 cannot be moved. The off-site warehouse housing its main mass is kept under guard; this room contains the portion that has reached Site-[REDACTED] through the plumbing. Nothing is to come within 2 m of SCP-015, and nothing is to be placed against it. Any new protrusion is to be capped with sealant at once. No violence, hand tools, power tools or repair work of any kind are to be used on or near SCP-015.

Description: SCP-015 is a mass of piping of no known origin, now more than 190 km in total length, which continues to grow toward sewer systems. Its pipes are made of many materials, among them steel, copper, glass, granite, bone and flesh.

When struck, cut or otherwise treated aggressively, a pipe of SCP-015 bursts, spraying its contents, which have included sea water, mercury, oil, rats, insects, ground glass, human entrails and molten iron.

Banging, and on occasion screaming, can be heard from within the pipes.

Casualties: 11 dead, 20 missing.";

    const string CapLog = @"SCP-015 CAPPING LOG - HCZ PIPE MAINTENANCE

Wk 1: 2 new protrusions, back wall. Capped.
Wk 2: 1 new, ceiling. Capped. Banging from behind the cap all shift.
Wk 3: 0 new while camera watched. 3 new over the weekend, cameras down for service. Capped.
Wk 4: Technician R. tried to re-seat a leaking cap with a wrench. Pipe burst (glass). R. in medical.
Wk 5: Do NOT run in here. Vibration sets them off. Walk.
Wk 6: Do not use ANYTHING near it. Not a radio, not a torch.
Wk 7: Count of pipes made of something we can't identify: 4. One looks woven.

Canisters on the bench. One canister per mouth. Hold it right up to the opening.";
}
