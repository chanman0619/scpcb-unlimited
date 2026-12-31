using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-098 "Bladed Crabs" (DrEverettMann). Safe, no level stated: Light Containment, Level 2 (the Safe default). A 10 x 14 m
/// wet enclosure (tide pools, sand, driftwood nests, observation window, feeding hatch, its gate shut)
/// and Dr. Mann's office (the clicker, a bucket of fish, the "VARY YOUR ROUTE" cleaning rota).
/// About eight crabs: two stay in the nests; the rest scattered with the breach and hide in puddles, flooded floors, toilets
/// and under desks, moving as packs. One or two hiss and back off; three or more circle and close in, one darting in to cut
/// a tendon (a limp, no sprinting, a mucus bleed until treated); a player brought down is fed on. Guns and stomping kill them
/// one at a time. They parrot sounds - an NPC's "help!", footsteps round a corner - and a voice from a puddle is the tell.
/// Corridors the player keeps using get a pack lying in wait. Dr. Mann's clicker commands one nearby pack once ("stay" holds
/// it, "back" sends it to the nest); a fed pack ignores the player a few minutes. Hungry packs go after lone D-class and
/// scientists. Approved as proposed 2026-12-17.
/// </summary>
public sealed partial class Scp098 : AnnexModule
{
    public override string Number => "098";
    public override string Title => "Bladed Crabs";
    public override string ObjectClass => "Safe";
    public override float Width => 12f;
    public override float Depth => 18f;
    public override int EntranceKey => 2;   // Safe, no level stated: the Level 2 default

    const float H = 3.2f, WinZ = 4.0f, OfficeX = -2.0f;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum Mode { Lurk, Circle, Retreat, Stay, Fed, Hunt, Nest }
    sealed class Crab { public Node3D N = null!; public ScpBody Body = null!; public bool Dead; public float Angle, DartT, Speed; public bool Darting; public float Phase, Yaw, Side = 1, Snip, Up; public bool Yawed; }
    sealed class Pack
    {
        public readonly List<Crab> Crabs = new();
        public Mode Mode; public float T; public Vector3 Home; public bool Clicked; public NpcHuman? Prey; public float SoundT;
        public bool Loose; public float Away;   // out in the facility (vs the nest pack in the enclosure)
        public int Alive => Crabs.Count(c => !c.Dead);
    }
    readonly List<Pack> _packs = new();
    /// <summary>Crabs loose in the facility, hidden (not yet in a pack the player has met).</summary>
    int _loose;
    float _ambushT, _checkT;
    readonly Dictionary<ScpcbD.Sim.Map.RoomInstance, int> _passes = new();
    ScpcbD.Sim.Map.RoomInstance? _lastRoom;

    /// <summary>The cut tendon: limping, no sprint, bleeding until treated (statics: the player's, kept by a save).</summary>
    static bool Cut;
    static float CutInjuries, CutBlood;
    public override string[] Afflictions => new[] { nameof(Cut), nameof(CutInjuries), nameof(CutBlood) };
    public override void PlayerTick(float ft) { if (!Annex.PhotoMode) CutTick(ft); }   // each player's own ankle

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.9f, 0, WinZ + 3.0f), new Vector3(0.6f, 0.05f, WinZ + 4.2f));
    public override float? PhotoFov => 28f;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        _packs.Clear(); _passes.Clear(); _lastRoom = null;
        _loose = 6; _ambushT = 70 * Rnd(60, 120);

        // ---- the observation strip and Dr. Mann's office (front, z 0..4)
        Kit.Light(new Vector3(2, H - 0.15f, 2), new Color(0.95f, 0.97f, 1f), 0.8f, 7);
        Partition(new Vector3(-hw, 0, WinZ), new Vector3(hw, 0, WinZ), H, wall,
            new AnnexKit.Hole(hw + OfficeX + 0.6f, 5.2f, 0.9f, 2.2f, Glass: true),          // the observation window
            new AnnexKit.Hole(hw + 4.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        // the enclosure gate: shut at the start; its window-side reader on the wall beyond it, not on the glass (user 2026-12-18)
        Door(new Vector3(4.6f, 0, WinZ), 0, 0, open: false, mirrorButton: 1).Vertical = true;
        WallMount(Kit.Plate("ENCLOSURE GATE\nKEEP SHUT AT ALL TIMES", new Vector3(3.2f, 2.3f, WinZ - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Danger), "098 gate");
        Partition(new Vector3(OfficeX, 0, WallT / 2), new Vector3(OfficeX, 0, WinZ), H, wall,
            new AnnexKit.Hole(1.6f, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(OfficeX, 0, WallT / 2 + 1.6f + Annex.DoorHoleW / 2), 90, 0, open: false).Vertical = true;   // the hole starts at WallT / 2 too   // Dr. Mann's office: up/down leaves, shut (user 2026-12-18)
        Kit.Light(new Vector3(-4f, H - 0.15f, 2f), new Color(1f, 0.95f, 0.85f), 0.7f, 5);
        Model("desk", new Vector3(-4.2f, 0, 2.9f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-4.2f, 0, 3.6f), 0);
        Model("bucket098", new Vector3(-2.6f, 0, 3.4f), 0, true);
        Item("Training Clicker", "clicker098", new Vector3(-3.9f, 0.8f, 2.7f));
        for (int i = 0; i < 3; i++) Item("Mackerel", "fish098", new Vector3(-2.6f + (i - 1) * 0.08f, 0.32f, 3.4f));
        WallMount(Kit.Plate("CLEANING ROTA - ENCLOSURE 098\nVARY YOUR ROUTE.\nNEVER THE SAME PATH TWICE IN A WEEK.\nTHEY LEARN.", new Vector3(-hw + 0.004f, 1.6f, 1.8f), 90, 0.7f, AnnexPlates.Style.White), "098 rota");
        Doc("Document SCP-098", DocText, new Vector3(-4.5f, 0.79f, 2.7f));
        Doc("Dr. Mann's Notes", Notes, new Vector3(-3.6f, 0.79f, 3.0f));
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.3f, 0, 3.4f), 270);

        // ---- the enclosure: sand, tide pools, driftwood nests, the feeding hatch
        Kit.Light(new Vector3(0, H - 0.15f, 8.5f), new Color(0.85f, 0.95f, 1f), 0.75f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 14.5f), new Color(0.85f, 0.95f, 1f), 0.65f, 9);
        var sand = AnnexKit.Flat(new Color(0.68f, 0.6f, 0.45f));
        Kit.Box(new Vector3(0, 0.02f, (WinZ + Depth) / 2 + WallT / 4), new Vector3(Width - 0.04f, 0.04f, Depth - WinZ - WallT / 2 - 0.04f), sand, 2f, false);
        var water = AnnexMesh.Solid(new Color(0.14f, 0.22f, 0.24f, 0.85f), 0.05f, 0.1f);
        foreach (var (at, r, seed) in new[] { (new Vector3(-2.8f, 0, 8.5f), 1.3f, 1), (new Vector3(2.5f, 0, 12.5f), 1.6f, 2), (new Vector3(-1.5f, 0, 15.5f), 1.0f, 3) })
        {
            AnnexMesh.Inst(AnnexMeshX.Puddle(r, seed + 98, 40, 0.01f), water, Root, at + new Vector3(0, 0.045f, 0));
            if (!Annex.PhotoMode) AnnexWater.Spots.Add((W(at), r));
        }
        foreach (var (at, yaw) in new[] { (new Vector3(4.2f, 0, 7.5f), 20f), (new Vector3(-4.3f, 0, 13.2f), -35f), (new Vector3(3.6f, 0, 16.2f), 70f) })
            Model("nest098", at, yaw, true);
        Model("hatch098", new Vector3(hw - 0.004f, 1.3f, 10.5f), 270);
        WallMount(Kit.Plate("FEEDING HATCH", new Vector3(hw - 0.004f, 1.85f, 10.5f), 270, 0.4f, AnnexPlates.Style.White), "098 hatch");
        Decals.SpawnOnFloor(Root, 2, W(new Vector3(4.6f, 0, 5.2f)), 0.25f, 0.6f);
        DressEnclosure(hw);

        if (Annex.PhotoMode)
        {
            var c = AnnexModels.Make("crab098")!; c.Position = new Vector3(0.6f, 0.04f, WinZ + 4.2f); c.RotationDegrees = new Vector3(0, 200, 0); Root.AddChild(c);
            return;
        }
        // the two that stayed: in the nests
        var nest = new Pack { Mode = Mode.Nest, Home = W(new Vector3(-4.3f, 0.05f, 13.2f)) };
        for (int i = 0; i < 2; i++) AddCrab(nest, W(new Vector3(-4.0f + i * 0.4f, 0.05f, 12.6f)));
        _packs.Add(nest);

        AnnexEffects.CuredAll += () => Cut = false;
        PlayerController.SprintBlocks.Add(() => Cut);
        AnnexEffects.Debuffs.Add(() => Cut ? ("limp", "Cut tendon", true, -1) : null);
    }

    int _crabNo;
    Crab AddCrab(Pack p, Vector3 at)
    {
        var n = AnnexModels.Make("crab098")!; n.Name = $"Crab098_{++_crabNo}";
        A.AddChild(n);
        n.GlobalPosition = at;
        var c = new Crab { N = n, Angle = Rnd(0, Mathf.Tau), DartT = 70 * Rnd(1.5f, 4), Speed = Rnd(2.6f, 3.4f), Side = Rnd(0, 1) < 0.5f ? -1 : 1, Phase = Rnd(0, Mathf.Tau) };
        c.Body = ScpBody.Make(n, "098", 0.25f, 0.16f);
        c.Body.OnShot = _ => Kill(c, "The crab bursts apart in a spray of shell and mucus.");
        c.Body.OnPunched = (_, _) => Kill(c, "You bring your heel down on it. It crunches.");
        p.Crabs.Add(c); ScpcbD.World.Npcs.NavMarks.Add(n, "098", () => !c.Dead);
        AnnexRoomSync.Spawned.Add(n);   // (joined players: theirs never moved, and the packs weren't there at all; 2026-12-24)
        return c;
    }

    void Kill(Crab c, string msg)
    {
        if (c.Dead) return;
        c.Dead = true;
        c.Body.IsAlive = () => false;
        Sfx.Play3D(c.N, AnnexMesh.AssetPath("crunch098.wav"), 8, 1f);
        Decals.SpawnOnFloor(A, 2, c.N.GlobalPosition, 0.15f, 0.5f);
        c.N.RotationDegrees += new Vector3(0, 0, 180);   // on its back
        c.N.Position += Vector3.Up * 0.06f;
        SayNear(c.N, msg, 3);
        if (Log) GD.Print("[098] a crab killed");
    }

    Vector3 Feet => Player.GlobalPosition + Vector3.Down * (0.3f * K + 0.05f);

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        float dt = ft / 70f;
        RouteMemory();
        if ((_checkT -= ft) <= 0) { _checkT = 140; MaybeAmbush(); }
        for (int i = _packs.Count - 1; i >= 0; i--)
        {
            var p = _packs[i];
            PackTick(p, ft, dt);
            if (p.Alive == 0 && p.Mode != Mode.Nest) _packs.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- ambushes

    /// <summary>Remembers how often the player walks through each room: a room used three times or more gets a pack lying in wait.</summary>
    void RouteMemory()
    {
        var r = Facility.RoomAt(Player.GlobalPosition);
        if (r == null || r == _lastRoom) return;
        _lastRoom = r;
        _passes[r] = _passes.GetValueOrDefault(r) + 1;
    }

    static readonly HashSet<string> WetRooms = new() { "room2toilets", "room2tunnel", "room2pipes", "room2pipes2", "room3pit" };

    void MaybeAmbush()
    {
        if (_loose <= 0 || Player.KillTimer < 0 || _packs.Any(p => p.Loose)) return;
        var room = Facility.RoomAt(Player.GlobalPosition);
        if (room != null && room.Zone != 0) return;   // they stayed in Light Containment
        if (!CrabArea(Player.GlobalPosition)) return;   // only round their chamber (user 2026-12-17)
        if (PlayerInside && A.InGrid) return;
        _ambushT -= 140;
        bool wet = AnnexWater.Near(Player.GlobalPosition, 2.5f) || (room != null && WetRooms.Contains(room.Template.Name));
        bool learned = room != null && _passes.GetValueOrDefault(room) >= 3;
        float chance = learned ? 0.35f : wet ? 0.2f : _ambushT <= 0 ? 0.5f : 0;
        if (Rng.NextDouble() >= chance) return;
        _ambushT = 70 * Rnd(90, 180);
        int size = Mathf.Min(_loose, Rng.NextDouble() < 0.5 ? Rand(1, 2) : Rand(3, 4));
        Spawn(size, learned ? "waiting" : wet ? "water" : "random");
    }

    // ---- their range (user 2026-12-17: "the crabs should not be able to move beyond their chamber and a few rooms just like the
    // rats. for the annex have them keep to their chamber only"): in a real map the chamber, the room its door opens onto and that
    // room's neighbours; in the annex test wing the chamber alone
    HashSet<ScpcbD.Sim.Map.RoomInstance>? _range;
    bool CrabArea(Vector3 global)
    {
        if (InsideLocal(L(global), 0.3f) || _evArea?.Invoke(global) == true) return true;
        if (!A.InGrid) return false;
        if (_range == null)
        {
            _range = new();
            if (Facility.RoomAt(W(new Vector3(0, 0, -2))) is { } outside)
            {
                _range.Add(outside);
                foreach (var adj in outside.Adjacent) if (adj != null) _range.Add(adj);
            }
        }
        return Facility.RoomAt(global) is { } r && _range.Contains(r);
    }

    // ---- their event room (EventRooms/Ev098.cs): a pack comes up out of its drains, one to a drain
    System.Func<Vector3, bool>? _evArea; Pack? _evPack;
    public bool EvOut => _loose >= 3 && !_packs.Any(p => p.Loose);
    public int EvAlive => _evPack == null || !_packs.Contains(_evPack) ? 0 : _evPack.Alive;
    public bool EvFed => _evPack is { Mode: Mode.Fed or Mode.Stay };
    public void EvPack(IList<Vector3> holes, System.Func<Vector3, bool> room)
    {
        _evArea = room; int n = Mathf.Min(_loose, holes.Count); var p = _evPack = new Pack { Mode = Mode.Lurk, Home = holes[0], Loose = true, T = 70 * 2.2f, SoundT = 35 };
        for (int i = 0; i < n; i++) AddCrab(p, holes[i] with { Y = AnnexWorld.Floor(A, holes[i]) + 0.02f });
        for (int i = 0; i < p.Crabs.Count; i++) { p.Crabs[i].Up = 0.62f + 0.13f * i; p.Crabs[i].N.Visible = false; } _packs.Add(p); _loose -= n; _ambushT = 70 * Rnd(120, 240); if (Log) GD.Print($"[098] {n} up out of the drains; {_loose} still loose");
    }
    public void EvEnd() => _evArea = null;   // (they don't leave with you: left alone, the pack slips off)

    void Spawn(int size, string why)
    {
        var feet = Feet;
        var behind = Player.Camera.GlobalBasis.Z; behind.Y = 0; behind = behind.Normalized();
        for (int tries = 0; tries < 14; tries++)
        {
            float a = Mathf.Atan2(behind.X, behind.Z) + Rnd(-1.2f, 1.2f), d = Rnd(5, 8);
            var at = feet + new Vector3(Mathf.Sin(a) * d, 0, Mathf.Cos(a) * d);
            float fy = AnnexWorld.Floor(A, at + Vector3.Up * 0.5f);
            if (Mathf.Abs(fy - feet.Y) > 0.4f) continue;
            at.Y = fy + 0.02f;
            if (!CrabArea(at)) continue;
            var p = new Pack { Mode = Mode.Lurk, Home = at, Loose = true, T = 70 * Rnd(3, 6), SoundT = 70 * 0.5f };
            for (int i = 0; i < size; i++) AddCrab(p, at + new Vector3(Rnd(-0.5f, 0.5f), 0, Rnd(-0.5f, 0.5f)));
            _packs.Add(p);
            _loose -= size;
            // the lure: a voice (from a puddle, if there is one) or the player's own footsteps round the corner
            if (AnnexWater.Near(at, 1.5f) || why == "water" || Rng.NextDouble() < 0.5)
            {
                Parrot(Sfx.Play3D(p.Crabs[0].N, Lure(), 14, 0.9f));
                if (AnnexWater.Near(at, 1.5f)) SayNear(at, "Someone is calling for help - from down in the water?", 4, 9);
            }
            else for (int s = 0; s < 3; s++) Sfx.Play3D(p.Crabs[0].N, $"SFX\\Step\\Step{Rand(1, 8)}.ogg", 10, 0.6f);
            if (Log) GD.Print($"[098] a pack of {size} ({why}) at {at}; {_loose} still loose");
            return;
        }
    }

    // ---------------------------------------------------------------- packs

    void PackTick(Pack p, float ft, float dt)
    {
        p.T -= ft;
        var feet = Feet;
        var live = p.Crabs.Where(c => !c.Dead).ToList();
        if (live.Count == 0) return;
        if (p.Loose && !CrabArea(Player.GlobalPosition))
        {
            if ((p.Away += ft) > 70 * 20 && live.All(c => !Sees(L(c.N.GlobalPosition), 30)))
            {
                foreach (var c in live) c.N.QueueFree();
                _loose += live.Count; p.Crabs.Clear();
                if (Log) GD.Print($"[098] a pack of {live.Count} slipped back into hiding");
            }
            return;
        }
        p.Away = 0;
        var centre = live.Aggregate(Vector3.Zero, (s, c) => s + c.N.GlobalPosition) / live.Count;
        float toPlayer = new Vector2(centre.X - feet.X, centre.Z - feet.Z).Length();

        // the nest pair: still until someone comes into the enclosure, then they act as a small pack there
        if (p.Mode == Mode.Nest)
        {
            if (PlayerInside && PlayerLocal.Z > WinZ && toPlayer < 6) { p.Mode = Mode.Lurk; p.T = 70; }
            return;
        }
        // hungry: a lone person nearer than the player
        if (p.Mode is Mode.Lurk or Mode.Circle)
        {
            var prey = NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.Type != NpcHuman.Kind.Guard && n.GlobalPosition.DistanceTo(centre) < 8
                && n.GlobalPosition.DistanceTo(centre) < toPlayer && !NpcHuman.All.Any(o => o != n && GodotObject.IsInstanceValid(o) && !o.IsDead && o.GlobalPosition.DistanceTo(n.GlobalPosition) < 5)).FirstOrDefault();
            if (prey != null) { p.Prey = prey; p.Mode = Mode.Hunt; if (Log) GD.Print($"[098] a pack goes after {prey.Name}"); }
        }
        // out of range: they slip away and hide again
        if (p.Loose && toPlayer > 18 && p.Mode != Mode.Hunt) { Disband(p, true); return; }

        if ((p.SoundT -= ft) <= 0) { p.SoundT = 70 * Rnd(2, 5); Sfx.Play3D(live[0].N, AnnexMesh.AssetPath("chitter098.wav"), 8, 0.7f); }

        switch (p.Mode)
        {
            case Mode.Lurk:
                foreach (var c in live) Move(c, feet, 0.55f, dt);
                if (toPlayer < 3.2f || p.T <= 0)
                {
                    if (live.Count <= 2) { p.Mode = Mode.Retreat; p.T = 70 * 6; Sfx.Play3D(live[0].N, AnnexMesh.AssetPath("hiss098.wav"), 8, 1f); SayNear(centre, "A crab rears up, scything blades spread, and hisses at you.", 3, 6); }
                    else { p.Mode = Mode.Circle; Sfx.Play3D(live[0].N, AnnexMesh.AssetPath("hiss098.wav"), 8, 1f); SayNear(centre, "Crabs - a whole pack of them - spread out to surround you.", 4, 8); }
                }
                break;
            case Mode.Circle:
                if (live.Count <= 2) { p.Mode = Mode.Retreat; p.T = 70 * 6; break; }
                for (int i = 0; i < live.Count; i++)
                {
                    var c = live[i];
                    c.Angle += dt * 0.9f;
                    var spot = feet + new Vector3(Mathf.Cos(c.Angle + i * Mathf.Tau / live.Count), 0, Mathf.Sin(c.Angle + i * Mathf.Tau / live.Count)) * 1.7f;
                    if (c.Darting) Move(c, feet, 1.6f, dt); else Move(c, spot, 1f, dt);
                    Stomp(c);
                    if (!c.Darting && (c.DartT -= ft) <= 0 && !live.Any(o => o.Darting)) { c.Darting = true; c.DartT = 70 * 1.2f; }
                    if (c.Darting)
                    {
                        c.DartT -= ft;
                        if (Dist2D(c.N.GlobalPosition, feet) < 0.5f) { Slash(p); c.Darting = false; c.DartT = 70 * Rnd(2, 3.5f); }
                        else if (c.DartT <= 0) { c.Darting = false; c.DartT = 70 * Rnd(1.5f, 3); }
                    }
                }
                break;
            case Mode.Retreat:
                foreach (var c in live) { var away = centre + (centre - feet).Normalized() * 6; Move(c, away, 1f, dt); Stomp(c); }
                if (p.T <= 0) Disband(p, true);
                break;
            case Mode.Stay:
                foreach (var c in live) Stomp(c);
                if (p.T <= 0) { p.Mode = Mode.Lurk; p.T = 70 * 3; }
                break;
            case Mode.Fed:
                foreach (var c in live) { if (Rand(0, 120) == 0) c.Angle = Rnd(0, Mathf.Tau); Move(c, p.Home + new Vector3(Mathf.Cos(c.Angle), 0, Mathf.Sin(c.Angle)), 0.3f, dt); }
                if (p.T <= 0) { p.Mode = Mode.Lurk; p.T = 70 * 4; }
                break;
            case Mode.Hunt:
                if (p.Prey == null || !GodotObject.IsInstanceValid(p.Prey) || p.Prey.IsDead) { p.Prey = null; p.Mode = toPlayer < 10 ? Mode.Lurk : Mode.Retreat; p.T = 70 * 5; break; }
                var pf = p.Prey.GlobalPosition + Vector3.Down * 0.64f;
                foreach (var c in live)
                {
                    Move(c, pf, 1f, dt);
                    if (Dist2D(c.N.GlobalPosition, pf) < 0.5f && (c.DartT -= ft) <= 0)
                    {
                        c.DartT = 70 * Rnd(1, 2);
                        p.Prey.Hurt(6);
                        Sfx.Play3D(c.N, AnnexMesh.AssetPath("snip098.wav"), 8, 0.9f);
                        if (p.Prey.IsDead) SayNear(p.Prey, $"The crabs bring {p.Prey.DisplayName} down and swarm over the body.", 4, 8);
                    }
                }
                break;
        }
    }

    static float Dist2D(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    static int _said;
    /// <summary>What they call with (user 2026-12-30): somebody they once heard through the drains, the man CB keeps in SCP-106's chamber for bait.
    /// Never the same line twice running.</summary>
    internal static string Lure() { int k = Rand(1, 5); if (k >= _said && _said > 0) k++; _said = k; return $"SFX\\Character\\LureSubject\\Idle{k}.ogg"; }
    /// <summary>Nearly his voice.</summary>
    internal static void Parrot(AudioStreamPlayer3D? s) { if (s != null) s.PitchScale = Rnd(0.93f, 1.03f); }

    void Move(Crab c, Vector3 goal, float pace, float dt)
    {
        var at = c.N.GlobalPosition;
        // coming up out of a drain: hidden till its turn, then up over the lip, legs everywhere, and a hop on to the floor
        if (c.Up > 0) { c.Up -= dt; float u = Mathf.Clamp(1 - c.Up / 0.5f, 0, 1), y = AnnexWorld.Floor(A, at + Vector3.Up * 0.6f) + 0.02f; c.N.Visible = u > 0; c.N.GlobalPosition = at with { Y = y - 0.3f * (1 - u) * (1 - u) + 0.17f * Mathf.Sin(u * Mathf.Pi) }; c.Phase += dt * 26; c.Snip += dt * 12; Scuttle(c, Vector3.Zero, dt); c.N.Rotation = new Vector3(0.75f * (1 - u), c.N.Rotation.Y, 0.3f * Mathf.Sin(u * 9) * (1 - u)); return; }
        var next = AnnexWorld.Step(A, at, goal with { Y = at.Y }, c.Speed * pace * dt, 0.06f, 0.1f);
        if (!CrabArea(next)) next = at;   // the edge of their range: they won't go further
        float fy = AnnexWorld.Floor(A, next + Vector3.Up * 0.3f);
        if (Mathf.Abs(fy - at.Y) < 0.35f) next.Y = fy + 0.02f;
        var mv = next - at;
        c.N.GlobalPosition = next;
        Scuttle(c, mv, dt);
    }

    float _stompT;
    /// <summary>Walking right over one: a chance to crush it (else it cuts you).</summary>
    void Stomp(Crab c)
    {
        if (c.Dead || Player.CurrSpeed < 0.005f || Dist2D(c.N.GlobalPosition, Feet) > 0.38f) return;
        if (Engine.GetPhysicsFrames() < _stompT) return;
        _stompT = Engine.GetPhysicsFrames() + 35;
        if (Rng.NextDouble() < 0.55) Kill(c, "Something crunches under your boot.");
    }

    /// <summary>A crab's blades across the back of the ankle.</summary>
    void Slash(Pack p)
    {
        Sfx.Play2D(A, AnnexMesh.AssetPath("snip098.wav"), 1f);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 3);
        Player.Injuries += Cut ? 0.55f : 0.35f;
        if (!Cut)
        {
            Cut = true; CutInjuries = Player.Injuries; CutBlood = Player.Bloodloss;
            Say("Blades scissor across the back of your ankle. Your leg folds - you can still walk, barely. It won't stop bleeding.", 6);
        }
        else Say("Another one gets in under you. Blades. Again.", 3);
        // brought down: fed on
        if (Player.Injuries > 3.2f && p.Alive >= 3 && Player.KillTimer >= 0)
            Player.KillAs(DeathKind.Swarm, null, "Subject D-9341 was found in a Light Containment corridor. The body had been stripped to the bone below the knees by a pack of SCP-098 instances. Blade marks on both Achilles tendons suggest the subject was brought down before being fed upon.");
    }

    void Disband(Pack p, bool hide)
    {
        foreach (var c in p.Crabs) if (GodotObject.IsInstanceValid(c.N) && !c.Dead) c.N.QueueFree();
        if (hide) _loose += p.Alive;
        p.Crabs.RemoveAll(c => !c.Dead);
        _packs.Remove(p);
        if (Log) GD.Print($"[098] a pack slips away ({_loose} loose)");
    }

    // ---------------------------------------------------------------- the tendon

    void CutTick(float ft)
    {
        if (!Cut) return;
        AnnexEffects.SpeedThisTick(0.62f);
        Player.Bloodloss += 0.0035f * ft;   // the mucus keeps the wound open
        // treated: a first aid kit (injuries or blood loss brought down) closes it
        if (Player.Injuries < CutInjuries - 0.25f || Player.Bloodloss < CutBlood - 8) { Cut = false; Say("You bind the ankle tight. The bleeding stops; you can put weight on it again.", 4); }
        CutInjuries = Mathf.Max(CutInjuries, Player.Injuries);
        CutBlood = Mathf.Max(CutBlood, Player.Bloodloss);
    }

    // ---------------------------------------------------------------- Dr. Mann's clicker and fish

    Pack? NearestPack(float max)
    {
        var feet = Feet;
        return _packs.Where(p => p.Mode != Mode.Nest && p.Alive > 0).OrderBy(p => Dist2D(p.Crabs.First(c => !c.Dead).N.GlobalPosition, feet))
            .FirstOrDefault(p => Dist2D(p.Crabs.First(c => !c.Dead).N.GlobalPosition, feet) < max);
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "clicker098":
            {
                Sfx.Play2D(A, AnnexMesh.AssetPath("clicker098.wav"), 1f);
                var p = NearestPack(10);
                if (p == null) { Say("Click. Nothing answers.", 2); return true; }
                if (p.Clicked) { Say("Click. The crabs don't even turn. They've learned the trick only works once.", 4); return true; }
                p.Clicked = true;
                A.Ui.ShowDialog("Training Clicker", "The crabs freeze at the click, blades half-raised, waiting.", new[] { "Click once: STAY", "Click twice: BACK" }, i =>
                {
                    if (i == 0) { p.Mode = Mode.Stay; p.T = 70 * 60; Say("They settle where they are, still as stones.", 3); }
                    else { Say("They turn as one and scuttle off toward the enclosure.", 3); foreach (var c in p.Crabs) if (!c.Dead && GodotObject.IsInstanceValid(c.N)) c.N.QueueFree(); p.Crabs.RemoveAll(c => !c.Dead); _packs.Remove(p); }
                });
                return true;
            }
            case "fish098":
            {
                var p = NearestPack(6);
                if (p == null) { Say("A cold, oily mackerel. Something would want this.", 3); return true; }
                Inv.RemoveItem(item);
                p.Mode = Mode.Fed; p.T = 70 * 180; p.Home = p.Crabs.First(c => !c.Dead).N.GlobalPosition;
                Say("You toss the fish. The crabs fall on it, snipping it apart, and forget all about you.", 4);
                return true;
            }
        }
        return false;
    }

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => _ambushT > 0 && _loose > 0;
    public override bool ForceBreach() { if (!CanBreach) return false; _ambushT = 0; return true; }
    public override string Describe() => $"loose {_loose} packs {string.Join(",", _packs.Select(p => $"{p.Mode}:{p.Alive}"))} cut {Cut} learned {_passes.Count(kv => kv.Value >= 3)}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "pack": Spawn(Mathf.Max(3, Mathf.Min(4, _loose)), "random"); _loose = Mathf.Max(_loose, 0); break;
            case "small": Spawn(2, "random"); break;
            case "cut": if (!Cut) { Cut = true; CutInjuries = Player.Injuries; CutBlood = Player.Bloodloss; } break;
            case "office": Player.Teleport(W(new Vector3(-3.6f, 0, 1.6f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "pen": Player.Teleport(W(new Vector3(4.6f, 0, 5.5f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[098] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-098

Object Class: Safe

Special Containment Procedures: SCP-098 is kept in a 10 x 14 m wet enclosure in Light Containment, kept between 18 and 22 C with tide pools, sand and driftwood. The enclosure gate is to be kept shut at all times. Instances are fed fish through the feeding hatch twice daily. Cleaning staff are to vary their routes through the enclosure and the surrounding corridors.

In the event of a breach, instances are to be located and returned or destroyed. Personnel are reminded that instances hide in standing water, flooded floors, toilets, ventilation and under furniture.

Description: SCP-098 is a population of eight crabs of an unknown species, carapace width approximately 25 cm, whose claws and the leading edges of their legs end in sharpened blades.

Instances hunt as packs. A lone instance or pair will threaten and withdraw. Groups of three or more surround prey and attack the legs, cutting the tendons; the mucus coating the blades keeps the wounds bleeding. Downed prey is fed upon.

SCP-098 instances can reproduce sounds they have heard, including human speech and footsteps, to lure prey. They remember the routes prey uses and will wait along them.

Instances respond to a training clicker (see Dr. Mann's notes). Instances that have recently fed are docile.";

    const string Notes = @"Dr. E. Mann - SCP-098 notes

They know the clicker. One click: stay. Two clicks: back to the nest. They'll do it for me ONCE per encounter. After that they've decided I'm bluffing and nothing works till next feed.

Fish settles them. A fed pack will walk past you. Give it a few minutes and they're hungry again.

Never take the same corridor twice in a row. I mean it. Rodriguez used the east corridor four days running. On the fifth, eight of them were waiting under the vending machine.

If you hear someone calling for help from a drain or a puddle - it isn't someone.

They can be killed. A boot does it if you're quick. A gun does it better. Don't let them get behind you.";
}
