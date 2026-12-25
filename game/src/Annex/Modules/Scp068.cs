using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-068 "The Wire Figure" (Dr Wacey). Site-11 locker 26 in the article; here it's a transfer: Safe, no level stated, so
/// Light Containment, Level 2. A secure-storage locker hall; locker 26 has rubber matting and a painted no-metal stripe in
/// front of it, the figure in a locked PTFE box (the key on the body of the researcher who last had it out), a sparking
/// cable on the wall nearby.
/// User-approved card 2026-12-14: it wakes when the box is opened or it meets live current (the cable). Awake, it and its
/// copies make more copies from any metal they reach: lockers, door panels (those doors stay open for good), metal items
/// lying about. They swarm anyone carrying metal (guns, keycards, S-NAV, radio...) and tear at them until it's dropped
/// (and then eat it). Copies can be shot or punched; SCP-068 itself can't be hurt. 102 copies fold together into a 2 m
/// wire giant, slow and strong. 4 min 32 s after the last metal is used up, everything goes dormant: SCP-068 can be
/// picked up, carried and put back in its box. Deliberate use: a dormant figure set down by the live cable next to a
/// sealed metal door is a door-breaker.
/// </summary>
public sealed partial class Scp068 : AnnexModule
{
    public override string Number => "068";
    public override Node3D? Prowler => _giant;
    public override string Title => "The Wire Figure";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 10f;
    public override float Depth => 12f;
    public override int EntranceKey => 2;   // Safe, no level stated: the Level 2 default

    public const string CopyNumber = "068-copy";
    const float H = 3.0f, Speed = 1.4f, GiantSpeed = 0.7f, Dormancy = 70 * 272, CopyFeed = 70 * 1.2f;
    const int GiantAt = 102;
    static readonly Vector3 BoxAt = new(0, 0.12f, 10.9f), CableAt = new(3.2f, 1.1f, 11.9f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>A metal mass the figures can copy themselves out of.</summary>
    sealed class Source
    {
        public Vector3 At;                 // world
        public int Mass;                   // copies it is worth
        public Node3D? Node;               // hidden when used up
        public DoorNode? Door;             // its panel is eaten: opened for good
        public ItemNode? Item;             // an item lying about
        public float FeedT, SnipT;
        public int Variant;                // the metal: 1 locker steel, 3 door steel, 0 loose items
        public Scp070? Wings; public bool Blades;   // metal that moves: SCP-070's wings, SCP-076-2's blades
        public bool Flame;                 // a locker with a flame projector stored in it: left lying when the locker goes
    }

    sealed class Fig
    {
        public Node3D Node = null!;
        public ScpBody? Body;
        public float Hp = 1, HitT, Phase;
        public Vector3 Wander;
        public bool Gone;                  // removed from _figs
        public Vector3 Dir;
        public float Budget;               // clear distance left along Dir                // a follower's last checked heading (walls are re-checked every third tick)
        public int Tick;
        public bool Main;                  // SCP-068 itself
        public Grp? G;
        public Vector3 Slot;               // its place in the group's cluster
        public bool Arrived;               // at the rally point, waiting to fold into the giant
        public Node3D? ArmL, ArmR, LegL, LegR;
        public float FloorY, FloorT;
    }

    /// <summary>A band of up to 15 figures (user 2026-12-14): the first is its leader, who picks the nearest metal not
    /// already claimed by another band - anywhere in the facility - and routes to it through doors like an NPC; the rest
    /// cluster behind the leader and all feed together when they get there. A band past 15 splits off a new one.</summary>
    sealed class Grp
    {
        public readonly List<Fig> M = new();
        public Source? Target;
        public readonly AnnexWorld.Walker W = new() { Door = _ => true };   // closed doors are only more metal
        public Grp? Overflow;              // the band this one's extra copies go to once it is full
        // the stuck watchdog (user 2026-12-15: "standing around, stuck in a think loop"): the leader's best distance to
        // the band's goal, and how long since it last got closer
        public float BestD = float.MaxValue, StuckT;
        public object? GoalKey;            // what BestD is measured against (a Source, the rally, a roam point)
        public readonly HashSet<Source> Skip = new();   // metal this band couldn't get to
        public float TapT;                 // the next little tick of wire feet on the floor
        public Vector3? Roam;              // where it heads with nothing to eat: a doorway further off
        public bool GaveUp;                // converging and can't reach the rally: counts as there
    }
    const int GroupSize = 15;
    readonly List<Grp> _groups = new();
    bool _converge;                        // 102 reached: every band makes for the rally point
    Vector3 _rally;
    float _convergeT;

    readonly List<Source> _sources = new();
    readonly List<Fig> _figs = new();
    Fig _main = null!;
    Node3D? _giant;
    ScpBody? _giantBody;
    float _giantHp, _giantHitT;
    bool _awake, _boxOpen, _boxed = true, _held, _giantMade, _boxCarried;
    Node3D _boxNode = null!;
    float _quietT;                         // ticks since the last metal was used up (dormancy clock)
    Node3D _lid = null!;
    float _sparkT;
    readonly HashSet<DoorNode> _eaten = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.6f, 0, BoxAt.Z - 1.6f), BoxAt + new Vector3(0, 0.05f, 0));
    public override float? PhotoFov => 40;

    public override void Build()
    {
        float hw = Width / 2;
        ScpAttack.Allowed.Add(CopyNumber);   // the card (user 2026-12-14): copies can be shot and punched, 068 can't
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(0.95f, 0.97f, 1f), 1.5f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 6.4f), new Color(0.95f, 0.97f, 1f), 1.4f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 10.0f), new Color(0.95f, 0.97f, 1f), 1.3f, 7);
        // ---- the locker hall: two rows of numbered lockers down the side walls
        int n = 11;
        // three of the eight lockers hold a flame projector (user 2026-12-15): found when SCP-068 strips the locker away
        var flames = Enumerable.Range(0, 8).OrderBy(_ => Rng.Next()).Take(3).ToHashSet();
        int li = 0;
        for (int i = 0; i < 4; i++)
            foreach (int side in new[] { -1, 1 })
            {
                var at = new Vector3(side * (hw - 0.35f), 0, 2.4f + i * 1.9f);
                var lk = Model("locker", at, side < 0 ? -90 : 90, true);
                WallMount(Kit.Plate($"{n:00}", at + new Vector3(-side * 0.33f, 1.95f, 0), side < 0 ? -90 : 90, 0.16f, AnnexPlates.Style.Steel), "068 locker no");
                _sources.Add(new Source { At = W(at + Vector3.Up * 0.8f), Mass = 9, Node = lk, Flame = flames.Contains(li++) });
                n += side > 0 ? 3 : 0;
                n++;
            }
        // ---- locker 26: the open bay at the back, rubber matting, a no-metal stripe, the PTFE box on a plinth
        var rubber = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.95f);
        Kit.Box(new Vector3(0, 0.006f, BoxAt.Z - 0.2f), new Vector3(2.6f, 0.012f, 1.6f), rubber, 1f, false);
        var yellow = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.9f);
        var black = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.9f);
        for (int i = 0; i < 14; i++)
            Kit.Box(new Vector3(-1.3f + 0.2f * i + 0.1f, 0.0025f, BoxAt.Z - 1.25f), new Vector3(0.1f, 0.005f, 0.3f), i % 2 == 0 ? yellow : black, 1f, false);
        WallMount(Kit.Plate("LOCKER 26\nNO METAL BEYOND THE STRIPE\nREMOVE KEYCARDS, RADIOS, WEAPONS", new Vector3(-1.9f, 1.8f, Depth - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution), "068 stripe");
        var ptfe = AnnexMesh.Solid(new Color(0.94f, 0.94f, 0.92f), 0.4f);
        Kit.Box(new Vector3(0, 0.06f, BoxAt.Z), new Vector3(0.5f, 0.12f, 0.4f), rubber, 1f, true);   // a rubber block for a plinth
        _boxNode = new Node3D { Name = "Box068" };   // the box, lid and lock: hidden while the box is carried
        Root.AddChild(_boxNode);
        Kit.Box(BoxAt + new Vector3(0, 0.05f, 0), new Vector3(0.2f, 0.1f, 0.14f), ptfe, 1f, false, _boxNode);
        _lid = new Node3D { Position = BoxAt + new Vector3(0, 0.1f, 0.074f) };
        _boxNode.AddChild(_lid);
        AnnexMesh.Box(_lid, new Vector3(0, 0.006f, -0.074f), new Vector3(0.208f, 0.012f, 0.148f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f));
        Kit.Box(BoxAt + new Vector3(0, 0.06f, -0.072f), new Vector3(0.03f, 0.03f, 0.008f), AnnexMesh.Solid(new Color(0.6f, 0.55f, 0.3f), 0.4f, 0.8f), 1f, false, _boxNode);   // the lock
        ClickBox(BoxAt + new Vector3(0, 0.06f, 0), new Vector3(0.12f, 0.08f, 0.1f), 1.6f, ClickBox_, () => !_boxCarried);
        // SCP-068 inside the box, lying down
        _main = new Fig { Main = true, Node = new Node3D { Name = "SCP068", Position = BoxAt + new Vector3(0, 0.03f, 0), RotationDegrees = new Vector3(-90, 0, 0) } };
        Root.AddChild(_main.Node);
        AnnexModels9.Figure068(_main.Node, 1f);
        Limbs(_main);
        _main.Body = ScpBody.Make(_main.Node, "068", 0.1f, 0.05f);
        _figs.Add(_main);
        // the sparking cable: torn out of a conduit on the back wall, its end dangling
        var conduit = AnnexMesh.Solid(new Color(0.4f, 0.41f, 0.43f), 0.5f, 0.6f);
        Kit.Box(new Vector3(CableAt.X, 2.0f, Depth - 0.05f), new Vector3(0.1f, 1.6f, 0.08f), conduit, 1f, false);
        AnnexMesh.Tube(Root, new[] { new Vector3(CableAt.X, 1.2f, Depth - 0.06f), new Vector3(CableAt.X - 0.1f, 0.8f, Depth - 0.2f), new Vector3(CableAt.X - 0.05f, 0.3f, Depth - 0.35f), new Vector3(CableAt.X + 0.1f, 0.02f, Depth - 0.5f) },
            _ => 0.012f, AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.7f), 16, 6);
        WallMount(Kit.Plate("DANGER\nLIVE CABLE - MAINTENANCE\nREQUESTED", new Vector3(CableAt.X + 0.75f, 1.7f, Depth - 0.004f), 180, 0.45f, AnnexPlates.Style.Caution), "068 cable");
        Loop("SFX\\Room\\Tesla\\Idle.ogg", new Vector3(CableAt.X + 0.1f, 0.1f, Depth - 0.5f), 3, -14);
        // the researcher who had it out last: the box key in his pocket
        var doc = Corpse(NpcHuman.Kind.Clerk, new Vector3(-2.2f, 0, 4.6f), 60, "Dr. Wakefield");
        // the key fell out of his hand when he dropped (user 2026-12-14: a key only in a pocket was never found)
        Item("PTFE Box Key", "key068", new Vector3(-1.55f, 0.05f, 4.25f));
        Doc("Document SCP-068", DocText, new Vector3(hw - 0.9f, 0.92f, 1.0f));
        Kit.Box(new Vector3(hw - 0.9f, 0.45f, 1.0f), new Vector3(1.0f, 0.9f, 0.55f), conduit, 1f, true);   // a steel bench by the door
        Doc("Incident Report 068-3", Incident, new Vector3(hw - 1.2f, 0.92f, 1.1f));
        // the box opens only by putting its key to it in the inventory (user 2026-12-16)
        var prevCombine = Inventory.ExtraCombine;
        Inventory.ExtraCombine = (inv, sel, target) => CombineKey(sel, target) || prevCombine?.Invoke(inv, sel, target) == true;
    }

    // ---------------------------------------------------------------- the box

    void ClickBox_()
    {
        if (_boxCarried) return;
        if (_boxed && !_boxOpen)
        {
            // locked: it only opens with its key, in the inventory (user 2026-12-16), so clicking it picks it up
            PickBox();
            return;
        }
        if (_boxOpen && !_awake && _main.Node.Visible && _boxed)
        {
            TakeMain();
            return;
        }
        if (_boxOpen && !_boxed && Inv.Slots.FirstOrDefault(s => s?.Data.TempName == "scp068") is { } fig)
        {
            Inv.RemoveItem(fig);
            _held = false; _boxed = true;
            _main.Node.Reparent(Root, false);
            _main.Node.Position = BoxAt + new Vector3(0, 0.03f, 0); _main.Node.RotationDegrees = new Vector3(-90, 0, 0); _main.Node.Visible = true;
            _boxOpen = false; _lid.RotationDegrees = Vector3.Zero;
            Say("You lay the figure back on the rubber and shut the lid on it. It doesn't move.", 5);
            return;
        }
        PickBox();
    }

    /// <summary>The PTFE box off its plinth and into the inventory, with SCP-068 inside if it was boxed.</summary>
    void PickBox()
    {
        _boxCarried = true; _boxNode.Visible = false;
        _boxOpen = false; _lid.RotationDegrees = Vector3.Zero;
        if (_boxed) _main.Node.Visible = false;
        var it = Item("PTFE Box", "box068", PlayerLocal + Vector3.Up);
        it.Data.State = _boxed ? 1 : 0;
        Inv.PickItem(it);
        Say(_boxed ? "You pick up the PTFE box. Something very light shifts inside it." : "You pick up the empty PTFE box.", 4);
    }

    void TakeMain()
    {
        _held = true; _boxed = false;
        _main.Node.Visible = false;
        var it = Item("SCP-068", "scp068", PlayerLocal + Vector3.Up);
        if (it != null) Inv.PickItem(it);
        Say("You pick up the wire figure. It weighs nothing and lies perfectly still in your palm.", 5);
    }

    void Wake(Vector3 world)
    {
        if (_awake) return;
        _awake = true; _quietT = 0; _held = false; _boxed = false; _live = this;
        _main.Node.Reparent(Root.GetParent(), false);
        _main.Node.GlobalPosition = world with { Y = Root.GlobalPosition.Y }; _main.Node.Rotation = Vector3.Zero; _main.Node.Visible = true;
        _main.Wander = world;
        _groups.Clear();
        var g0 = new Grp(); g0.M.Add(_main); _main.G = g0; _groups.Add(g0);
        Sound("SFX\\Room\\Tesla\\Shock.ogg", L(world), 6, 0.6f);
        if (Log) GD.Print($"[068] awake at {L(world)}");
    }

    // ---------------------------------------------------------------- metal

    static bool IsMetal(string t) =>
        (t.Length == 4 && t.StartsWith("key") && char.IsDigit(t[3])) || t == "key6" || t.Contains("nav") || t.Contains("radio")
        || Guns.IsGun(t) || t is "p90mag" or "usp" or "mp5k" or "knife" or "scp034" or "scp005" or "smartwallet" or "extinguisher" or "scp148" or "bat" or "battery" or "18vbat";

    bool PlayerHasMetal => Inv.Slots.Any(s => s != null && IsMetal(s.Data.TempName));

    /// <summary>Metal lying on the floor near the swarm, or dropped guns: more food.</summary>
    void FindLooseMetal()
    {
        // what's already claimed, looked up once (scanning every door against every source cost ~600k checks a pass)
        var haveItems = new HashSet<ItemNode>(); var haveDoors = new HashSet<DoorNode>();
        foreach (var s0 in _sources) { if (s0.Item != null) haveItems.Add(s0.Item); if (s0.Door != null) haveDoors.Add(s0.Door); }
        foreach (var it in Inv.WorldItems)
        {
            if (!GodotObject.IsInstanceValid(it) || it.Data.Picked || !it.Visible || !IsMetal(it.Data.TempName)) continue;
            if (haveItems.Contains(it)) continue;
            if (!NearSwarm(it.GlobalPosition, 45)) continue;
            _sources.Add(new Source { At = it.GlobalPosition, Mass = Guns.IsGun(it.Data.TempName) ? 8 : 3, Item = it });
        }
        // closed metal doors within reach of any band: their panels count toward the 102
        foreach (var d in Facility.Doors)
            if (GodotObject.IsInstanceValid(d) && !haveDoors.Contains(d) && !_eaten.Contains(d) && !d.Open && NearSwarm(d.GlobalPosition, 30))
                _sources.Add(new Source { At = d.GlobalPosition + Vector3.Up * 0.9f, Mass = 14, Door = d, Variant = 3 });
    }

    bool NearSwarm(Vector3 p, float r)
    {
        if (_giant != null && _giant.GlobalPosition.DistanceTo(p) < r) return true;
        foreach (var g in _groups) if (g.M.Count > 0 && GodotObject.IsInstanceValid(g.M[0].Node) && g.M[0].Node.GlobalPosition.DistanceTo(p) < r) return true;
        return false;
    }

    /// <summary>A band's next meal: the nearest metal, other bands' targets counting as further off.</summary>
    Source? PickSource(Vector3 from, Grp g)
    {
        Source? best = null; float bd = float.MaxValue;
        foreach (var s in _sources)
        {
            if (s.Mass <= 0 || g.Skip.Contains(s)) continue;
            float d = s.At.DistanceTo(from) - (s.Wings != null ? 12 : 0) + (_groups.Any(o => o != g && o.Target == s) ? 10 : 0);
            if (d < bd && d < 60) { bd = d; best = s; }
        }
        return best;
    }

    // ---- sounds (user 2026-12-15): tiny metal taps as they walk, snips and twangs as they unpick metal, a rattling
    // clatter when a whole object comes apart

    void PlayAt(Vector3 world, string file, float rangeBlitz, float vol, float pitch = 1)
    {
        var n = new Node3D();
        Root.GetParent().AddChild(n);
        n.GlobalPosition = world;
        var pl = Sfx.Play3D(n, AnnexMesh.AssetPath(file), rangeBlitz, vol);
        if (pl != null) pl.PitchScale = pitch;
        Root.GetTree().CreateTimer(2.5).Timeout += () => { if (GodotObject.IsInstanceValid(n)) n.QueueFree(); };
    }

    /// <summary>A band's footsteps: one tick at a time from a walking member, faster the more of them walk.</summary>
    void BandTaps(Grp g, Fig? walker, int walking, float ft)
    {
        if (walker == null || walking == 0) return;
        if ((g.TapT -= ft) > 0) return;
        g.TapT = 70 * Rnd(0.06f, 0.2f) * (1.6f / Mathf.Sqrt(walking + 0.5f));
        float vol = Mathf.Min(0.55f, 0.22f + walking * 0.025f);
        PlayAt(walker.Node.GlobalPosition, $"tap068_{Rng.Next(4)}.wav", 3.5f, vol, Rnd(0.8f, 1.25f));
    }

    /// <summary>A doorway 8-30 m off to head for with nothing to eat (a random one, so bands spread out).</summary>
    Vector3? PickRoam(Vector3 from)
    {
        var picks = Facility.Doors.Where(d => GodotObject.IsInstanceValid(d) && d.Visible)
            .Select(d => d.GlobalPosition).Where(p => { float dd = p.DistanceTo(from); return dd > 8 && dd < 30 && Mathf.Abs(p.Y - from.Y) < 2; }).ToList();
        return picks.Count == 0 ? null : picks[Rng.Next(picks.Count)];
    }

    Source? NearestSource(Vector3 from) => _sources.Where(s => s.Mass > 0)
        .OrderBy(s => s.At.DistanceSquaredTo(from)).FirstOrDefault();

    void Feed(Source s, float ft, Grp? g = null)
    {
        if (s.Blades) return;   // torn out of his hands from where they are (AnnexAble.TickBlades)
        if (s.Wings != null) { FeedWings(s, ft, g); return; }
        if (s.Door != null && _eaten.Contains(s.Door)) { s.Mass = 0; _sources.Remove(s); return; }
        if ((s.SnipT -= ft) <= 0)
        {
            s.SnipT = 70 * Rnd(0.25f, 0.7f);
            PlayAt(s.At, $"snip068_{Rng.Next(3)}.wav", 5f, 0.5f, Rnd(0.85f, 1.2f));
        }
        if ((s.FeedT += ft) < CopyFeed) return;
        s.FeedT = 0;
        s.Mass--;
        _quietT = 0;
        if (_gFeeding) GiantGain(1);
        Spawn(s.At with { Y = FloorAt(s.At) }, g, s.Variant);
        if (s.Mass > 0) return;
        if (s.Node != null || s.Door != null) PlayAt(s.At, "break068.wav", 9f, 0.9f, Rnd(0.9f, 1.1f));
        else PlayAt(s.At, $"snip068_{Rng.Next(3)}.wav", 5f, 0.7f, 0.7f);
        // a big piece goes all at once: its whole shape stands there a moment as packed wire figures, then they spill
        // down and scatter (user 2026-12-14)
        if (s.Node != null && GodotObject.IsInstanceValid(s.Node) && VisualBox(s.Node) is { } box)
            Fill(new Transform3D(s.Node.GlobalBasis.Orthonormalized(), s.Node.GlobalTransform * box.GetCenter()), box.Size, 1);
        if (s.Door is { } dd && GodotObject.IsInstanceValid(dd))
        {
            Fill(new Transform3D(dd.GlobalBasis.Orthonormalized(), dd.GlobalPosition + Vector3.Up * 1.1f), new Vector3(1.3f, 2.2f, 0.12f), 3, door: true);
            dd.SetLeafMaterial(new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0, 0, 0, 0) });
        }
        if (s.Node != null) s.Node.QueueFree();   // the locker's gone to wire, collider and all
        if (s.Flame)
        {
            var fl = L(s.At); fl.Y = 0.05f;
            Item("Flame Projector", "flame031", fl);
            SayNear(s.At, "Where the locker stood, a flame projector clatters to the floor - it was stored inside.", 4);
        }
        if (s.Door is { } d) { _eaten.Add(d); d.Open = true; d.Locked = true; d.AutoClose = false; SayNear(d.GlobalPosition, "The door's panels are gone - unpicked into wire and walked away. It stands open for good.", 5); }
        if (s.Item is { } it && GodotObject.IsInstanceValid(it)) { Inv.WorldItems.Remove(it); it.QueueFree(); }
        _sources.Remove(s);
    }

    void Spawn(Vector3 world, Grp? g = null, int variant = 1)
    {
        if (_figs.Count >= GiantAt + 1 || _giant != null || _converge) return;
        var n = CopyNode(variant);
        Root.GetParent().AddChild(n); Sent(n);
        n.GlobalPosition = world + new Vector3(Rnd(-0.2f, 0.2f), 0, Rnd(-0.2f, 0.2f));
        var f = new Fig { Node = n, Phase = Rnd(0, 6), Wander = world, FloorY = world.Y };
        Limbs(f);
        // into the feeder's band, or a new band of its own once that one is full
        g ??= _groups.OrderBy(x => x.M.Count > 0 && GodotObject.IsInstanceValid(x.M[0].Node) ? x.M[0].Node.GlobalPosition.DistanceTo(world) : 1e9f).FirstOrDefault();
        while (g != null && g.M.Count >= GroupSize && g.Overflow != null && _groups.Contains(g.Overflow)) g = g.Overflow;
        if (g == null || g.M.Count >= GroupSize)
        {
            var ng = new Grp(); _groups.Add(ng);
            if (g != null) g.Overflow = ng;
            g = ng;
            if (Log) GD.Print($"[068] new band ({_groups.Count})");
        }
        g.M.Add(f); f.G = g;
        float a = Rnd(0, Mathf.Tau), rr = Rnd(0.15f, 0.55f);
        f.Slot = new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
        f.Body = ScpBody.Make(n, CopyNumber, 0.2f, 0.1f);
        f.Body.OnShot = _ => Kill(f);
        f.Body.OnPunched = (_, _) => Kill(f);
        f.Body.IsAlive = () => GodotObject.IsInstanceValid(f.Node);
        _figs.Add(f);
        if (_figs.Count - 1 >= GiantAt && !_giantMade && !_converge) StartConverge();
    }

    /// <summary>A follower's step. A knee-high ray finds how far the way toward the goal is clear (sliding along a
    /// wall it meets); it then walks that clear stretch without asking again until it runs out, turns, or 4 ticks
    /// pass, so a hundred of them cost a ray or two each every few ticks and never walk into a wall
    /// (user 2026-12-15: "they slip or clip thru walls").</summary>
    Vector3 FollowStep(Fig f, Vector3 at, Vector3 d, float sp)
    {
        const float Body = 0.14f;
        var want = d.Normalized();
        float step = Mathf.Min(sp, d.Length());
        if (f.Dir != Vector3.Zero && f.Budget >= step && f.Dir.Dot(want) > 0.8f && (++f.Tick % 4) != 0)
        {
            f.Budget -= step;
            return at + f.Dir * step;
        }
        f.Tick = 0;
        var space = Root.GetWorld3D().DirectSpaceState;
        var from = at + Vector3.Up * 0.25f;
        const float Look = 0.8f;
        float Clear(Vector3 dir)
        {
            var hit = space.IntersectRay(Ray.Q(from, from + dir * Look, 1 | DoorNode.DoorLayer));
            return hit.Count > 0 ? from.DistanceTo((Vector3)hit["position"]) - Body : Look - Body;
        }
        var dirs = new[] { want, want.Rotated(Vector3.Up, 0.6f), want.Rotated(Vector3.Up, -0.6f), want.Rotated(Vector3.Up, 1.3f), want.Rotated(Vector3.Up, -1.3f) };
        foreach (var dir in dirs)
        {
            float c = Clear(dir);
            if (c >= step)
            {
                f.Dir = dir; f.Budget = c - step;
                return at + dir * step;
            }
        }
        f.Dir = Vector3.Zero; f.Budget = 0;
        return at;   // boxed in: wait for the band to move
    }

    static void Limbs(Fig f)
    {
        f.ArmL = f.Node.FindChild("ArmL", true, false) as Node3D; f.ArmR = f.Node.FindChild("ArmR", true, false) as Node3D;
        f.LegL = f.Node.FindChild("LegL", true, false) as Node3D; f.LegR = f.Node.FindChild("LegR", true, false) as Node3D;
    }

    /// <summary>The count is made (user 2026-12-14): every figure knows it, stops eating, and all the bands make for one
    /// spot - the biggest band's leader - to fold together into the giant.</summary>
    void StartConverge()
    {
        _converge = true; _convergeT = 0;
        // where they meet: the band leader nearest the middle of the whole swarm (a spot one of them is standing on,
        // so reachable), weighted by band size; the old choice (the biggest band) could sit at one far end
        // (user 2026-12-15: "it took quite some time to form")
        var live = _groups.Where(g => g.M.Count > 0 && GodotObject.IsInstanceValid(g.M[0].Node)).ToList();
        var mid = live.Aggregate(Vector3.Zero, (a, g) => a + g.M[0].Node.GlobalPosition * g.M.Count) / Mathf.Max(1, live.Sum(g => g.M.Count));
        _rally = live.OrderBy(g => g.M[0].Node.GlobalPosition.DistanceSquaredTo(mid)).First().M[0].Node.GlobalPosition;
        foreach (var g in _groups) g.Target = null;
        SayNear(_rally, "All at once the wire figures stop eating. Every one of them turns the same way, and they start to stream together.", 6, 20);
        if (Log) GD.Print($"[068] 102 reached: converging on {L(_rally)}");
    }

    float FloorAt(Vector3 p)
    {
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(p + Vector3.Up * 0.5f, p + Vector3.Down * 3, 1));
        return hit.Count > 0 ? ((Vector3)hit["position"]).Y : Root.GlobalPosition.Y;
    }

    void Kill(Fig f)
    {
        if (f.Main || !_figs.Contains(f)) return;
        { _figs.Remove(f); f.Gone = true; }
        Sfx.Play3D(f.Node, "SFX\\Interact\\PickItem2.ogg", 3, 0.8f);
        f.Node.QueueFree();
    }

    // ---------------------------------------------------------------- the giant

    // the giant across a save (user 2026-12-20: "scp-068's merged instance disappears on reload"): the module is rebuilt
    // from the seed, boxed and asleep, so the giant is saved by where it stands and what's left of it, and remade there
    public override void SaveLive(Dictionary<string, string> into)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture;
        // the dormant ones it leaves behind: x,y,z,yaw,pose,hp each, ';' between
        var st = _statues.Where(GodotObject.IsInstanceValid).Select(n => string.Join(",", new float[] { n.GlobalPosition.X, n.GlobalPosition.Y, n.GlobalPosition.Z, n.Rotation.Y, (int)n.GetMeta("pose", 0), _statueHp.GetValueOrDefault(n, 3) }.Select(v => v.ToString("R", c))));
        if (st.Any()) into["Annex068.statues"] = string.Join(";", st);
        // the box and the figure (user 2026-12-21: "scp-068's box spawns in again after a reload"): carried off (it's an
        // item now, saved with the others), open, the figure taken out or awake and wandering
        var m = _main.Node.GlobalPosition;
        into["Annex068.box"] = string.Join(",", new float[] { _boxCarried ? 1 : 0, _boxOpen ? 1 : 0, _boxed ? 1 : 0, _held ? 1 : 0, _awake && _giant == null ? 1 : 0, m.X, m.Y, m.Z }.Select(v => v.ToString("R", c)));
        if (_giant == null || !GodotObject.IsInstanceValid(_giant)) return;
        var g = _giant.GlobalPosition;
        into["Annex068.giant"] = string.Join(",", new[] { g.X, g.Y, g.Z, _giant.Rotation.Y, _giantHp, _gCollected }.Select(v => v.ToString("R", c)));
    }

    public override void LoadLive(Dictionary<string, string> from)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture;
        if (from.TryGetValue("Annex068.statues", out var ss))
            foreach (var one in ss.Split(';', System.StringSplitOptions.RemoveEmptyEntries))
            {
                var f = one.Split(',').Select(x => float.Parse(x, c)).ToArray();
                var n = MakeStatue(new Vector3(f[0], f[1], f[2]), f[3], Mathf.Clamp((int)f[4], 0, Poses.Length - 1));
                _statueHp[n] = (int)f[5];
            }
        if (from.TryGetValue("Annex068.box", out var bs) && bs.Split(',').Select(x => float.Parse(x, c)).ToArray() is { Length: >= 8 } b)
        {
            _boxCarried = b[0] > 0; _boxOpen = b[1] > 0; _boxed = b[2] > 0; _held = b[3] > 0;
            _boxNode.Visible = !_boxCarried;
            // the figure: in the box on the plinth, in the carried box or a pocket (hidden), or out and awake
            _main.Node.Visible = _boxed && !_boxCarried;
            if (b[4] > 0) Wake(new Vector3(b[5], b[6], b[7]));
            if (Log) GD.Print($"[068] after load: box carried {_boxCarried} open {_boxOpen} boxed {_boxed} held {_held} awake {_awake}");
        }
        if (!from.TryGetValue("Annex068.giant", out var s)) return;
        var v = s.Split(',').Select(x => float.Parse(x, c)).ToArray();
        var at = new Vector3(v[0], v[1], v[2]);
        Wake(at);
        _converge = true; _rally = at;
        MakeGiant(quiet: true);
        _giant!.GlobalPosition = at;
        _giant.Rotation = new Vector3(0, v[3], 0);
        _giantHp = v[4]; _gCollected = (int)v[5];
        _main.Node.GlobalPosition = at + new Vector3(0.3f, 0, 0.2f);
        if (Log) GD.Print($"[068] giant back after load at {at:0.0} hp {_giantHp:0.##}");
    }

    void MakeGiant(bool quiet = false)
    {
        _giantMade = true;
        var centre = _converge ? _rally : _figs.Where(f => !f.Main).Aggregate(Vector3.Zero, (a, f) => a + f.Node.GlobalPosition) / Mathf.Max(1, _figs.Count - 1);
        _converge = false;
        // the ones already there knot into it at once; the stragglers keep coming and are taken in as they reach it
        _stragglers.Clear();
        foreach (var f in _figs.Where(f => !f.Main).ToList())
        {
            _figs.Remove(f); f.Gone = true;
            if (!f.Arrived && GodotObject.IsInstanceValid(f.Node) && f.Node.GlobalPosition.DistanceTo(centre) > 2.5f) _stragglers.Add(f);
            else f.Node.QueueFree();
        }
        foreach (var g in _groups) g.M.RemoveAll(f => !f.Main);
        _straggleT = 0;
        _giant = new Node3D { Name = "Giant068" };
        Root.GetParent().AddChild(_giant); Sent(_giant);
        _giant.GlobalPosition = centre with { Y = Root.GlobalPosition.Y };
        _giantRig = new Node3D { Name = "Rig" };
        _giant.AddChild(_giantRig);
        AnnexModels9.Giant068(_giantRig);
        BakeRig(_giantRig, RigParts);
        _gPart.Clear();
        foreach (var nm in RigParts) _gPart[nm] = _giantRig.FindChild(nm, true, false) as Node3D;
        _gRest.Clear();
        foreach (var (nm, nd) in _gPart) if (nd != null) _gRest[nm] = nd.Transform;
        if (Log) GD.Print("[068] rig: " + string.Join(" ", _gPart.Select(kv => kv.Key + (kv.Value == null ? "=null" : "@" + kv.Value.GetParent().Name))));
        _gPhase = 0; _gWalk = new AnnexWorld.Walker { Door = _ => true };
        _giantBody = ScpBody.Make(_giant, CopyNumber, 2.0f, 0.35f);
        _giantHp = 40;
        _giantBody.OnShot = d => HurtGiant(1);
        // its barbs cut whoever hits it (user 2026-12-15): a moderate bleed each blow
        _giantBody.OnPunched = (_, _) =>
        {
            HurtGiant(0.25f);
            Player.Injuries += 0.35f; Player.Bloodloss += 6;
            Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Damage{Rng.Next(1, 10)}.ogg");
            Say("You hit the giant. Its barbed wire bites deep into your hand and arm - you're bleeding.", 3);
            if (Player.Injuries > 5) Player.Kill("Subject D-9341 found with severe lacerations to the hands and forearms, consistent with repeatedly striking barbed wire. Exposure to SCP-068.");
        };
        _giantBody.IsAlive = () => _giant != null;
        if (!quiet) SayNear(_giant, "The swarm runs together - a hundred little wire bodies climbing over each other, knotting, rising - into a single figure of wire taller than you.", 7, 20);
        if (Log) GD.Print("[068] giant");
    }

    void HurtGiant(float d)
    {
        if (_giant == null) return;
        if ((_giantHp -= d) > 0) return;
        // what's left when it's burned away (user 2026-12-15): SCP-068 itself, dropped out of the wreck, dormant -
        // to be picked up and carried off
        var at = _giant.GlobalPosition;
        _giant.QueueFree(); _giant = null; _giantBody = null;
        Puddle(at, 0.7f);
        if (_awake)
        {
            _main.Node.GlobalPosition = at + new Vector3(0.3f, 0, 0.2f);
            Sleep("The giant comes apart into a tangle of loose, dead wire. In the middle of it lies one small wire figure, perfectly still.");
        }
        else SayNear(at, "The giant comes apart into a tangle of loose, dead wire.", 5);
    }

    /// <summary>The way back from a band leader's heading: followers fall in behind it.</summary>
    static Vector3 LeadBack(Fig lead) => lead.Node.GlobalBasis.Z.Normalized();

    /// <summary>A scurrying walk: legs scissor, arms swing against them, a bob and a waddle; still, the arms twitch.</summary>
    void Animate(Fig f, float ft, bool moving)
    {
        f.Phase += ft * (moving ? 0.45f : 0.05f);
        float sw = moving ? Mathf.Sin(f.Phase) * 0.7f : Mathf.Sin(f.Phase * 3) * 0.08f;
        if (f.LegL != null) f.LegL.Rotation = new Vector3(sw, 0, 0);
        if (f.LegR != null) f.LegR.Rotation = new Vector3(-sw, 0, 0);
        if (f.ArmL != null) f.ArmL.Rotation = new Vector3(-sw * 0.8f, 0, moving ? 0 : Mathf.Sin(f.Phase * 5) * 0.2f);
        if (f.ArmR != null) f.ArmR.Rotation = new Vector3(sw * 0.8f, 0, moving ? 0 : -Mathf.Sin(f.Phase * 5 + 1) * 0.2f);
        if (moving && !f.Main) f.Node.Position += Vector3.Up * Mathf.Abs(Mathf.Sin(f.Phase)) * 0.02f;
    }

    /// <summary>The bounds of everything drawn under a node, in its own space.</summary>
    static Aabb? VisualBox(Node3D n)
    {
        Aabb? box = null;
        var inv = n.GlobalTransform.AffineInverse();
        foreach (var c in n.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>())
        {
            var b = inv * c.GlobalTransform * c.GetAabb();
            box = box == null ? b : box.Value.Merge(b);
        }
        return box;
    }

    // ---- cheap copies (user 2026-12-15: "losing fps from SCP-068"): the wire figure is dozens of little meshes;
    // a copy is drawn instead from five merged meshes (the body and the four limbs), one per variant, shared by all

    static readonly Dictionary<int, (ArrayMesh body, (string name, Transform3D at, ArrayMesh mesh)[] limbs)> _copyKit = new();

    static Node3D CopyNode(int variant)
    {
        if (!_copyKit.TryGetValue(variant, out var kit))
        {
            var tmp = new Node3D();
            AnnexModels9.Figure068(tmp, 2.0f, variant);
            var limbNames = new[] { "ArmL", "ArmR", "LegL", "LegR" };
            var limbs = new List<(string, Transform3D, ArrayMesh)>();
            foreach (var ln in limbNames)
                if (tmp.FindChild(ln, true, false) is Node3D lnode)
                    limbs.Add((ln, RelTo(tmp, lnode), Merge(lnode, Transform3D.Identity, null)));
            kit = (Merge(tmp, Transform3D.Identity, nd => limbNames.Contains(nd.Name.ToString())), limbs.ToArray());
            tmp.Free();
            _copyKit[variant] = kit;
        }
        var n = new Node3D { Name = "Copy068" };
        n.AddChild(new MeshInstance3D { Mesh = kit.body, VisibilityRangeEnd = 45 });
        foreach (var (name, at, mesh) in kit.limbs)
        {
            var l = new Node3D { Name = name, Transform = at };
            l.AddChild(new MeshInstance3D { Mesh = mesh, VisibilityRangeEnd = 45 });
            n.AddChild(l);
        }
        NetAssets.TagTree(n, "g:copy068-" + variant);
        return n;
    }

    static Transform3D RelTo(Node3D root, Node3D n)
    {
        var t = Transform3D.Identity;
        for (Node? c = n; c != null && c != root; c = c.GetParent()) if (c is Node3D c3) t = c3.Transform * t;
        return t;
    }

    /// <summary>Everything drawn under n (skipping subtrees 'skip' names) as one mesh, a surface per material.</summary>
    static ArrayMesh Merge(Node3D n, Transform3D t, System.Func<Node3D, bool>? skip)
    {
        var byMat = new Dictionary<Material, SurfaceTool>();
        void Visit(Node3D x, Transform3D xt)
        {
            if (x is MeshInstance3D mi && mi.Mesh != null)
                for (int k = 0; k < mi.Mesh.GetSurfaceCount(); k++)
                {
                    var m = mi.MaterialOverride ?? mi.GetSurfaceOverrideMaterial(k) ?? mi.Mesh.SurfaceGetMaterial(k);
                    if (m == null) continue;
                    if (!byMat.TryGetValue(m, out var st)) { st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); byMat[m] = st; }
                    st.AppendFrom(mi.Mesh, k, xt);
                }
            foreach (var c in x.GetChildren()) if (c is Node3D c3 && (skip == null || !skip(c3))) Visit(c3, xt * c3.Transform);
        }
        Visit(n, t);
        var am = new ArrayMesh();
        foreach (var (m, st) in byMat) { st.Commit(am); am.SurfaceSetMaterial(am.GetSurfaceCount() - 1, m); }
        return am;
    }

    static ArrayMesh? _figMesh;
    static StandardMaterial3D? _figMat;

    /// <summary>One wire figure as a single mesh (for drawing hundreds at once).</summary>
    static ArrayMesh FigMesh()
    {
        if (_figMesh != null) return _figMesh;
        var tmp = new Node3D();
        AnnexModels9.Figure068(tmp, 2.0f, 1);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Visit(Node3D n, Transform3D t)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
            {
                _figMat ??= mi.MaterialOverride as StandardMaterial3D ?? mi.Mesh.SurfaceGetMaterial(0) as StandardMaterial3D;
                for (int k = 0; k < mi.Mesh.GetSurfaceCount(); k++) st.AppendFrom(mi.Mesh, k, t);
            }
            foreach (var c in n.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(tmp, Transform3D.Identity);
        tmp.Free();
        _figMesh = st.Commit();
        return _figMesh;
    }

    /// <summary>A consumed object's shape filled with packed wire figures: they hold its outline a moment, then let go
    /// row by row from the top, drop to the floor and scurry off, shrinking away into the swarm.</summary>
    void Fill(Transform3D xf, Vector3 size, int variant, bool door = false)
    {
        var q = xf.Basis.GetRotationQuaternion(); var o = xf.Origin;
        Fx("fill", o.X, o.Y, o.Z, q.X, q.Y, q.Z, q.W, size.X, size.Y, size.Z, variant, door ? 1 : 0);
        Sound("SFX\\Interact\\PickItem2.ogg", L(o), 8, 1f);
    }
    public override void PlayFx(string fx, float[] a)
    { if (fx == "fill") Shape(new Transform3D(new Basis(new Quaternion(a[3], a[4], a[5], a[6])), new Vector3(a[0], a[1], a[2])), new Vector3(a[7], a[8], a[9]), (int)a[10], a[11] > 0); }

    void Shape(Transform3D xf, Vector3 size, int variant, bool door)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = FigMesh() };
        const float sx = 0.07f, sy = 0.18f, sz = 0.12f;
        int nx = Mathf.Max(1, (int)(size.X / sx)), ny = Mathf.Max(1, (int)(size.Y / sy)), nz = Mathf.Clamp((int)(size.Z / sz), 1, 4);
        int count = Mathf.Min(nx * ny * nz, 600);
        mm.InstanceCount = count;
        var pos = new Vector3[count]; var vel = new Vector3[count]; var yaw = new float[count]; var delay = new float[count];
        float floor = FloorAt(xf.Origin);
        int i = 0;
        for (int z = 0; z < nz && i < count; z++)
            for (int y = 0; y < ny && i < count; y++)
                for (int x = 0; x < nx && i < count; x++, i++)
                {
                    var local = new Vector3(-size.X / 2 + sx * (x + 0.5f), -size.Y / 2 + sy * y, -size.Z / 2 + sz * (z + 0.5f)) + new Vector3(Rnd(-0.01f, 0.01f), 0, Rnd(-0.01f, 0.01f));
                    pos[i] = xf * local;
                    yaw[i] = xf.Basis.GetEuler().Y + Rnd(-0.6f, 0.6f) + (z % 2) * Mathf.Pi;
                    delay[i] = 0.5f + (1 - y / (float)ny) * 1.2f + Rnd(0, 0.4f);
                    var outw = (pos[i] - xf.Origin) with { Y = 0 };
                    // a door's figures pour out through the doorway into the rooms either side, not into the walls
                    if (door) { var nrm = (xf.Basis.Z with { Y = 0 }).Normalized(); outw = nrm * (Rnd(0, 1) < 0.5f ? -1 : 1) + (xf.Basis.X with { Y = 0 }).Normalized() * Rnd(-0.25f, 0.25f); }
                    vel[i] = (outw.LengthSquared() > 1e-4f ? outw.Normalized() : Vector3.Forward) * Rnd(0.3f, 0.9f);
                }
        // how far each may scurry before a wall: one ray each, cast once
        var room = new float[count]; var gone = new float[count];
        var space = Root.GetWorld3D().DirectSpaceState;
        for (int k = 0; k < count; k++)
        {
            var hd = vel[k] with { Y = 0 }; if (hd.LengthSquared() < 1e-6f) { room[k] = 0; continue; }
            hd = hd.Normalized();
            var from = new Vector3(pos[k].X, floor + 0.15f, pos[k].Z);
            if (door) from -= hd * 0.1f;   // from inside the door's own (now empty) plane
            var hit = space.IntersectRay(Ray.Q(from, from + hd * 3f, 1));
            room[k] = hit.Count > 0 ? Mathf.Max(0, from.DistanceTo((Vector3)hit["position"]) - 0.12f) : 3f;
        }
        var node = new MultiMeshInstance3D { Multimesh = mm, Name = "Fill068" };
        if (_figMat != null) node.MaterialOverride = variant == 3 ? AnnexMesh.Solid(new Color(0.5f, 0.36f, 0.27f), 0.45f, 0.6f) : _figMat;
        Root.GetParent().AddChild(node);
        node.GlobalTransform = Transform3D.Identity;
        float t = 0;
        void Step(double dt)
        {
            t += (float)dt;
            for (int k = 0; k < count; k++)
            {
                float lt = t - delay[k];
                var p = pos[k]; float sc = 1;
                if (lt > 0)
                {
                    if (p.Y > floor + 0.001f) { vel[k].Y -= 9.8f * (float)dt; p += vel[k] * (float)dt * new Vector3(0.3f, 1, 0.3f); if (p.Y < floor) p.Y = floor; }
                    else
                    {
                        var mv = (vel[k] with { Y = 0 }) * (float)dt * 1.5f;
                        float ml = mv.Length();
                        if (gone[k] + ml > room[k]) mv = ml > 1e-6f ? mv * Mathf.Max(0, (room[k] - gone[k]) / ml) : mv;
                        gone[k] += mv.Length();
                        p += mv;
                        sc = Mathf.Clamp(1 - (lt - 0.6f) / 1.2f, 0, 1);
                    }
                    pos[k] = p;
                }
                mm.SetInstanceTransform(k, new Transform3D(new Basis(Vector3.Up, yaw[k]).Scaled(Vector3.One * Mathf.Max(sc, 0.001f)), p));
            }
        }
        Step(0);
        var timer = new Timer { WaitTime = 1 / 60.0, Autostart = true };
        node.AddChild(timer);
        timer.Timeout += () => { Step(1 / 60.0); if (t > 5) node.QueueFree(); };
        if (Log) GD.Print($"[068] shape of {count}");
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickSpark(ft);
        if (!_awake) return;
        if (Engine.GetPhysicsFrames() % 20 == 0) FindLooseMetal();
        TickLiveMetal(ft);
        bool hunt = PlayerHasMetal && Player.KillTimer >= 0;
        var pw = Player.GlobalPosition;
        int clinging = 0;
        foreach (var f in _figs.ToList()) if (!GodotObject.IsInstanceValid(f.Node)) { _figs.Remove(f); f.Gone = true; }
        if (_converge) _convergeT += ft;
        int arrived = 0, copies = 0;
        foreach (var g in _groups.ToList())
        {
            g.M.RemoveAll(f => f.Gone || !GodotObject.IsInstanceValid(f.Node));
            if (g.M.Count == 0) { _groups.Remove(g); continue; }
            var lead = g.M[0];
            var lp = lead.Node.GlobalPosition;
            // the band's goal: the rally point, or its claimed metal (re-picked when used up); a closed door met on the
            // way is eaten through
            Vector3 bandGoal;
            if (_converge) bandGoal = _rally;
            else
            {
                if (g.Target == null || g.Target.Mass <= 0 || !_sources.Contains(g.Target)) g.Target = PickSource(lp, g);
                var blocking = _sources.FirstOrDefault(x => x.Door != null && x.Mass > 0 && x.At.DistanceTo(lp + Vector3.Up * 0.9f) < 1.3f);
                if (blocking != null && g.Target != blocking && g.Target != null && g.Target.At.DistanceTo(lp) > 1.5f) g.Target = blocking;
                if (g.Target == null)
                {
                    // nothing in reach: go looking, doorway to doorway, instead of milling on the spot
                    if (g.Roam == null || new Vector2(g.Roam.Value.X - lp.X, g.Roam.Value.Z - lp.Z).Length() < 1.2f) g.Roam = PickRoam(lp);
                    bandGoal = g.Roam ?? lead.Wander;
                }
                else { g.Roam = null; bandGoal = g.Target.At; }
            }
            // the watchdog: no closer to the goal in 8 s means it can't get there; drop it and pick again
            object key = _converge ? "rally" : g.Target != null ? g.Target : "roam";
            if (!ReferenceEquals(key, g.GoalKey) && !(key is string ks && g.GoalKey is string gs && ks == gs)) { g.GoalKey = key; g.BestD = float.MaxValue; g.StuckT = 0; }
            float ld = new Vector2(bandGoal.X - lp.X, bandGoal.Z - lp.Z).Length();
            if (ld < g.BestD - 0.3f) { g.BestD = ld; g.StuckT = 0; }
            else if (ld > 1.5f && !g.GaveUp) g.StuckT += ft;
            if (g.StuckT > 70 * (_converge ? 3 : 8))
            {
                g.StuckT = 0; g.BestD = float.MaxValue;
                if (_converge) { g.GaveUp = true; if (Log) GD.Print("[068] a band can't reach the rally: counted in"); }
                else if (g.Target != null) { g.Skip.Add(g.Target); g.Target = null; if (Log) GD.Print("[068] a band gave up on unreachable metal"); }
                else g.Roam = PickRoam(lp);
            }
            bool bandThere = new Vector2(bandGoal.X - lp.X, bandGoal.Z - lp.Z).Length() < (_converge ? 2.5f : 1.2f);
            int walking = 0; Fig? aWalker = null;
            foreach (var f in g.M.ToList())
            {
                if (f.Gone || !GodotObject.IsInstanceValid(f.Node)) continue;
                var at = f.Node.GlobalPosition;
                if (!f.Main) copies++;
                bool chase = !f.Main && !_converge && hunt && at.DistanceTo(pw) < 14;
                Vector3 goal = chase ? pw : f == lead || bandThere ? bandGoal + (f == lead ? Vector3.Zero : f.Slot * (_converge ? 1.4f : 0.8f)) : lp + f.Slot - LeadBack(lead) * 0.4f;
                var d = goal - at; d.Y = 0;
                float reach = chase ? 0.45f : f == lead ? 0.5f : 0.25f;
                bool moving = false;
                if (g.GaveUp && !f.Arrived) { f.Arrived = true; }
                if (f.Arrived) { arrived++; f.Node.Rotation = new Vector3(0, f.Node.Rotation.Y + 0.01f * ft, 0); Animate(f, ft, false); continue; }
                float toBand = new Vector2(bandGoal.X - at.X, bandGoal.Z - at.Z).Length();
                // close enough to the metal (its collider keeps them off its centre): eat
                if (!chase && !_converge && g.Target != null && bandThere && toBand < 1.3f) { Cling(f, ft); Feed(g.Target, ft, g); Animate(f, ft, false); continue; }
                if (!chase && _converge && bandThere && toBand < 3.0f) { f.Arrived = true; arrived++; continue; }
                if (d.Length() > reach)
                {
                    float sp = Speed * (f.Main ? 0.8f : 1f) * (f == lead || chase ? 1f : 1.15f) * (_converge ? 2.2f : 1f) / 70 * ft;
                    Vector3 np;
                    if (f == lead && !chase) np = g.W.Advance(A, at with { Y = f.FloorY }, goal, sp, ft);
                    else np = FollowStep(f, at with { Y = f.FloorY }, d, sp);
                    if ((f.FloorT -= ft) <= 0) { f.FloorT = 20 + Rnd(0, 10); f.FloorY = FloorAt(np); }
                    var dd = np - at; dd.Y = 0;
                    f.Node.GlobalPosition = np with { Y = f.FloorY };
                    if (dd.LengthSquared() > 1e-8f) f.Node.Rotation = new Vector3(0, Mathf.LerpAngle(f.Node.Rotation.Y, Mathf.Atan2(-dd.X, -dd.Z), Mathf.Min(1, 0.25f * ft)), 0);
                    moving = dd.LengthSquared() > 1e-8f;
                    if (moving) { walking++; if (aWalker == null || Rng.Next(walking) == 0) aWalker = f; }
                }
                else if (chase) clinging++;
                else if (_converge && bandThere) { f.Arrived = true; arrived++; }
                else if (g.Target != null && bandThere && !_converge) Feed(g.Target, ft, g);
                else if (f == lead && g.Target == null) f.Wander = at + new Vector3(Rnd(-2, 2), 0, Rnd(-2, 2));
                Animate(f, ft, moving);
            }
            BandTaps(g, aWalker, walking, ft);
        }
        if (_converge && (arrived >= copies * 0.8f || _convergeT > 70 * 25) && !_giantMade) MakeGiant();
        if (clinging > 0)
        {
            float k = Mathf.Min(clinging, 10);   // only so many can reach you at once: ~12 s from unhurt to dead under a full swarm
            Player.Injuries += 0.0006f * k * ft;
            Player.Bloodloss += 0.004f * k * ft;
            if ((int)(Time.GetTicksMsec() / 4000) != (int)((Time.GetTicksMsec() - (ulong)(ft * 14.3f)) / 4000))
                Say(clinging > 8 ? "Dozens of little wire figures swarm up your legs, tearing at your clothes and skin, clawing for the metal you're carrying - DROP IT." : "Small wire figures are climbing you, plucking and cutting, reaching for the metal in your pockets.", 3);
            if (Player.Injuries > 5) Player.Kill("Subject D-9341 found covered in hundreds of shallow lacerations; all metal items missing from their person. Exposure to SCP-068.");
        }
        TickGiant(ft, hunt);
        // the dormancy clock: 4 min 32 s with nothing left to copy
        // only metal something can still get to (user 2026-12-15: make sure it goes dormant when it can't find any) -
        // metal every band (or the giant) has given up on as out of reach doesn't keep it up
        bool anyFood = _sources.Any(s => s.Mass > 0 && (_giant != null ? !_gSkip.Contains(s) : _groups.Any(g => !g.Skip.Contains(s)))) || hunt;
        _quietT = anyFood ? 0 : _quietT + ft;
        if (_quietT >= Dormancy) Sleep();
    }

    readonly List<Fig> _stragglers = new();
    float _straggleT;

    /// <summary>Copies still on their way when the giant formed: they hurry to it and are absorbed on reaching it
    /// (any left after 20 s drop apart where they are).</summary>
    void TickStragglers(float ft)
    {
        if (_stragglers.Count == 0) return;
        _straggleT += ft;
        var to = _giant?.GlobalPosition ?? _rally;
        foreach (var f in _stragglers.ToList())
        {
            if (!GodotObject.IsInstanceValid(f.Node)) { _stragglers.Remove(f); continue; }
            var at = f.Node.GlobalPosition;
            var d = to - at; d.Y = 0;
            if (d.Length() < 1.2f || _straggleT > 70 * 20) { f.Node.QueueFree(); _stragglers.Remove(f); continue; }
            var np = FollowStep(f, at with { Y = f.FloorY }, d, Speed * 2.2f / 70 * ft);
            if ((f.FloorT -= ft) <= 0) { f.FloorT = 20; f.FloorY = FloorAt(np); }
            var dd = np - at; dd.Y = 0;
            f.Node.GlobalPosition = np with { Y = f.FloorY };
            if (dd.LengthSquared() > 1e-8f) f.Node.Rotation = new Vector3(0, Mathf.Atan2(-dd.X, -dd.Z), 0);
            Animate(f, ft, dd.LengthSquared() > 1e-8f);
        }
    }

    // ---- the merged giant: rigged, pathing like anyone else, shambling (user 2026-12-15: it walked through walls; "a
    // heavy shambling gait with loud metal noises every time it steps")
    static readonly string[] RigParts = { "Torso", "Head", "ArmL", "ArmR", "ForeL", "ForeR", "LegL", "LegR", "ShinL", "ShinR" };
    Node3D? _giantRig;
    readonly Dictionary<string, Node3D?> _gPart = new();
    readonly Dictionary<string, Transform3D> _gRest = new();
    AnnexWorld.Walker _gWalk = new() { Door = _ => true };
    float _gPhase, _gStride, _gDoorT;

    /// <summary>Merges the meshes under each rig part (and under the root) into one mesh per part, so a figure of
    /// hundreds of wires draws as a dozen meshes.</summary>
    static void BakeRig(Node3D root, string[] parts)
    {
        var rigNodes = new List<Node3D> { root };
        foreach (var nm in parts) if (root.FindChild(nm, true, false) is Node3D n) rigNodes.Add(n);
        var set = new HashSet<Node>(rigNodes);
        foreach (var rn in rigNodes)
        {
            var mesh = Merge(rn, Transform3D.Identity, c => set.Contains(c));
            // drop the originals: every child that isn't itself a rig part (or holds one)
            foreach (var c in rn.GetChildren().ToList())
                if (c is Node3D c3 && !set.Contains(c3) && !rigNodes.Any(x => c3.IsAncestorOf(x))) { rn.RemoveChild(c3); c3.QueueFree(); }
            rn.AddChild(new MeshInstance3D { Mesh = mesh, VisibilityRangeEnd = 60 });
        }
        NetAssets.TagTree(root, "g:giant068");
    }

    /// <summary>Co-op joiner: the wire giant's or a copy's meshes, made here (they went over as 3.6 MB and 0.5 MB, and what came after waited for them).</summary>
    internal static void NetKit(string what)
    {
        if (what == "giant068") { var t = new Node3D(); AnnexModels9.Giant068(t); BakeRig(t, RigParts); t.Free(); }
        else if (what.StartsWith("copy068-")) CopyNode(int.Parse(what[8..])).Free();
    }

    // each joint chases its target on a spring: arms and head loose and lagging, legs firmer (user 2026-12-15: the
    // step was "a little stiff")
    readonly Dictionary<string, Vector3> _gTgt = new(), _gCur = new(), _gVel = new();
    void SetPart(string nm, Vector3 rotDeg) => _gTgt[nm] = rotDeg;

    void ApplySprings(float ft, bool snappy)
    {
        foreach (var (nm, tgt) in _gTgt)
        {
            if (!_gPart.TryGetValue(nm, out var n) || n == null || !_gRest.TryGetValue(nm, out var rest)) continue;
            float k = nm switch { "LegL" or "LegR" or "ShinL" or "ShinR" => 0.16f, "Torso" => 0.1f, "Head" => 0.05f, "ForeL" or "ForeR" => 0.045f, _ => 0.06f };
            float damp = nm.StartsWith("Fore") || nm == "Head" ? 0.8f : 0.72f;   // loose parts overshoot and wobble
            if (snappy) { k *= 3.2f; damp = 0.6f; }
            var cur = _gCur.GetValueOrDefault(nm, tgt); var vel = _gVel.GetValueOrDefault(nm);
            float steps = Mathf.Clamp(ft, 0, 4);
            for (float t = 0; t < steps; t += 1)
            {
                float h = Mathf.Min(1, steps - t);
                vel = vel * Mathf.Pow(damp, h) + (tgt - cur) * k * h;
                cur += vel * h;
            }
            _gCur[nm] = cur; _gVel[nm] = vel;
            n.Transform = new Transform3D(rest.Basis * Basis.FromEuler(cur * (Mathf.Pi / 180)), rest.Origin);
        }
    }

    /// <summary>The shamble: a slow lurching stride, the right leg dragging; the body hunched, rolling over onto
    /// each planted foot and bobbing down on it; the arms hanging and swinging late; the head lolling. Each footfall
    /// is a crash of metal.</summary>
    void AnimateGiant(float moved, float ft)
    {
        if (_giantRig == null) return;
        bool walking = moved > 1e-4f;
        float prev = _gPhase;
        if (!_gPoseHold)
        {
            _gStride = Mathf.MoveToward(_gStride, walking ? 1 : 0, ft / 25f);
            _gPhase += walking ? moved * 3.3f : ft * 0.01f;   // ~1.9 m a full stride cycle
        }
        float k = _gStride;
        // a limp: the dragging right leg's half of the cycle takes longer than the good left leg's
        float ph = _gPhase + 0.28f * Mathf.Sin(_gPhase);
        float sn = Mathf.Sin(ph), cs = Mathf.Cos(ph);
        float plantL = Mathf.Max(0, -cs), plantR = Mathf.Max(0, cs);   // weight on each leg
        // legs (+x on a thigh swings it forward; -x on a shin bends the knee, foot going back - user 2026-12-15: bend
        // the knees for a step). Each leg swings forward while its cos is rising past 0: the thigh comes through
        // with the knee folded up under it, unfolds to reach, and the foot plants with the knee still soft, flexing
        // further as it takes the weight. The left strides; the right drags - shorter, lower, swung out round the side.
        float swL = Mathf.Max(0, cs), swR = Mathf.Max(0, -cs);
        SetPart("LegL", new Vector3((30 * sn + 14 * swL) * k + 8 * k, 0, 2 * k));
        SetPart("ShinL", new Vector3(-(16 + 62 * swL * swL + 14 * plantL * Mathf.Abs(sn)) * k - 6, 0, 0));
        SetPart("LegR", new Vector3((-20 * sn + 8 * swR) * k + 6 * k, 6 * plantL * k, -(4 + 9 * swR) * k));
        SetPart("ShinR", new Vector3(-(12 + 34 * swR * swR + 8 * plantR * Mathf.Abs(sn)) * k - 6, 0, 0));
        // the body: hunched, heaving over onto whichever leg is planted, twisting with the stride, a little twitch
        // now and then
        float idle = Mathf.Sin(_clockG * 0.03f), twitch = Mathf.Pow(Mathf.Max(0, Mathf.Sin(_clockG * 0.011f + 1.3f)), 12) * 6;
        SetPart("Torso", new Vector3(-16 - 7 * k - 2 * idle - 5 * Mathf.Abs(sn) * k, 12 * cs * k + twitch, 10 * sn * k - 3 * plantR * k));
        SetPart("Head", new Vector3(12 + 10 * Mathf.Abs(sn) * k + 3 * idle, -14 * cs * k - twitch * 2, -15 * Mathf.Sin(ph + 0.9f) * k + 4 * idle));
        // arms hang forward, swung by the body's heave more than by any will of their own; elbows loose
        float late = Mathf.Sin(ph - 0.9f);
        SetPart("ArmL", new Vector3(26 * late * k + 14, 4 * cs * k, -7 - 7 * Mathf.Abs(late) * k));
        SetPart("ArmR", new Vector3(-30 * late * k + 14, 4 * cs * k, 7 + 9 * Mathf.Abs(late) * k));
        SetPart("ForeL", new Vector3(-(16 + 30 * Mathf.Max(0, late)) * (0.5f + 0.5f * k), 0, 6 * sn * k));
        SetPart("ForeR", new Vector3(-(16 + 30 * Mathf.Max(0, -late)) * (0.5f + 0.5f * k), 0, -6 * sn * k));
        // the attack (user 2026-12-15): reared back, both hooked arms up over its head; then slammed down and forward
        // with the whole body behind it; then hauled back up
        if (_gAtkT >= 0)
        {
            float wind = _gAtkT < GAtkWind ? Mathf.SmoothStep(0, 1, _gAtkT / GAtkWind) : _gAtkT < GAtkWind + GAtkStrike ? 1 - (_gAtkT - GAtkWind) / GAtkStrike : 0;
            float strike = _gAtkT < GAtkWind ? 0 : _gAtkT < GAtkWind + GAtkStrike ? Mathf.SmoothStep(0, 1, (_gAtkT - GAtkWind) / GAtkStrike) : Mathf.Max(0, 1 - (_gAtkT - GAtkWind - GAtkStrike) / GAtkBack);
            SetPart("Torso", new Vector3(-14 + 22 * wind - 30 * strike, 0, 0));
            SetPart("Head", new Vector3(10 - 18 * wind + 14 * strike, 0, 0));
            SetPart("ArmL", new Vector3(12 + 150 * wind + 60 * strike, 0, -8 - 18 * wind));
            SetPart("ArmR", new Vector3(12 + 150 * wind + 60 * strike, 0, 8 + 18 * wind));
            SetPart("ForeL", new Vector3(-50 * wind - 10 * strike, 0, 0));
            SetPart("ForeR", new Vector3(-50 * wind - 10 * strike, 0, 0));
            // braced: knees bending as it rears, the left stepping into the blow with the knee well bent
            SetPart("LegL", new Vector3(8 + 4 * wind + 26 * strike, 0, 0));
            SetPart("ShinL", new Vector3(-10 - 14 * wind - 40 * strike, 0, 0));
            SetPart("LegR", new Vector3(6 + 10 * wind - 14 * strike, 0, 0));
            SetPart("ShinR", new Vector3(-10 - 18 * wind - 12 * strike, 0, 0));
            _giantRig.Position = new Vector3(0, _giantRig.Position.Y, -0.25f * strike);
            _giantRig.Rotation = Vector3.Zero;
            ApplySprings(ft, true);
            GroundRig(_giant!, _giantRig, ft);
            return;
        }
        // the whole frame bobs down on the footfall and sways over the standing leg
        // the frame drops hard onto each planted foot (more onto the bad leg) and rolls over it
        // (the height comes from the legs: GroundRig sets the lowest foot on the floor, so the frame dips as the knees
        // bend under the weight)
        _giantRig.Position = new Vector3(0.08f * cs * k, _giantRig.Position.Y, 0);
        _giantRig.Rotation = new Vector3(0, 0, Mathf.DegToRad((-6 * cs - 2 * plantR) * k));
        ApplySprings(ft, false);
        GroundRig(_giant!, _giantRig, ft);
        // a footfall as each swinging foot comes down (the left at ph = pi/2, the right at 3pi/2)
        float prevPh = prev + 0.28f * Mathf.Sin(prev);
        if (walking && Mathf.FloorToInt((prevPh - Mathf.Pi / 2) / Mathf.Pi) != Mathf.FloorToInt((ph - Mathf.Pi / 2) / Mathf.Pi))
        {
            PlayAt(_giant!.GlobalPosition, $"giantstep068_{Rng.Next(3)}.wav", 22f, 1f, Rnd(0.85f, 1.05f));
            float pd = Player.GlobalPosition.DistanceTo(_giant.GlobalPosition);
            if (pd < 10) Player.Shake = Mathf.Max(Player.Shake, (10 - pd) * 0.35f);
        }
    }
    // points on the underside of each foot, in the shin's frame: the three hooked toes' tips and middles, the
    // ankle knot and the heel spur (the wire is ~1.6 cm thick)
    static readonly Vector3[] FootPts =
    {
        new(-0.1f, -0.47f, -0.21f), new(0, -0.47f, -0.21f), new(0.1f, -0.47f, -0.21f), new(-0.06f, -0.49f, -0.07f), new(0.06f, -0.49f, -0.07f),
        new(0, -0.495f, 0.03f), new(0, -0.49f, 0.1f),
    };
    const float FootR = 0.016f;

    /// <summary>Lowest point of a rig's feet (and, for a sitting one, its seat) in the root's frame.</summary>
    static float LowestFoot(Node3D root, Node3D rig, bool seat)
    {
        var inv = root.GlobalTransform.AffineInverse();
        float low = float.MaxValue;
        foreach (var nm in new[] { "ShinL", "ShinR" })
            if (rig.FindChild(nm, true, false) is Node3D sh)
            {
                var t = inv * sh.GlobalTransform;
                foreach (var p in FootPts) low = Mathf.Min(low, (t * p).Y - FootR);
            }
        if (seat)
            foreach (var nm in new[] { "LegL", "LegR" })
                if (rig.FindChild(nm, true, false) is Node3D lg) low = Mathf.Min(low, (inv * lg.GlobalTransform).Origin.Y - 0.09f);
        return low;
    }

    readonly Dictionary<string, Node3D> _gShin = new();
    /// <summary>Sets the rig's height so the lowest foot rests on the floor - never through it, never floating
    /// (user 2026-12-15: "make sure his feet do not collide with the floor").</summary>
    void GroundRig(Node3D root, Node3D rig, float ft)
    {
        float low = LowestFoot(root, rig, false);
        if (low == float.MaxValue) return;
        rig.Position = rig.Position with { Y = rig.Position.Y - low };
    }

    float _clockG, _gBest, _gStuckT, _gAtkT = -1, _gAtkFreeze = -1;
    bool _gAtkLanded, _gPoseHold;
    const float GAtkWind = 70 * 0.65f, GAtkStrike = 70 * 0.22f, GAtkBack = 70 * 0.7f;

    /// <summary>Runs an attack in progress; true while it holds the giant in place.</summary>
    bool TickGiantAttack(float ft)
    {
        if (_gAtkFreeze >= 0) { _gAtkT = _gAtkFreeze; AnimateGiant(0, ft); return true; }
        if (_gAtkT < 0) return false;
        float before = _gAtkT;
        _gAtkT += ft;
        if (before < GAtkWind && _gAtkT >= GAtkWind) PlayAt(_giant!.GlobalPosition + Vector3.Up * 1.5f, "snip068_0.wav", 8f, 1f, 0.45f);   // a groan of straining wire
        if (!_gAtkLanded && _gAtkT >= GAtkWind + GAtkStrike * 0.85f)
        {
            _gAtkLanded = true;
            var at = _giant!.GlobalPosition;
            PlayAt(at + _giant.GlobalBasis * new Vector3(0, 0.3f, -0.9f), $"giantstep068_{Rng.Next(3)}.wav", 22f, 1f, 0.7f);
            float pd = Player.GlobalPosition.DistanceTo(at);
            if (pd < 10) Player.Shake = Mathf.Max(Player.Shake, (10 - pd) * 0.5f);
            // in front of it and in reach when the arms come down
            var to = (Player.GlobalPosition - at) with { Y = 0 };
            bool front = to.LengthSquared() < 1e-4f || (-_giant.GlobalBasis.Z with { Y = 0 }).Normalized().Dot(to.Normalized()) > 0.3f;
            if (Player.KillTimer >= 0 && pd < 2.0f && front)
            {
                Player.Injuries += 1.6f; Player.Bloodloss += 15;
                Player.HurtBy(DeathKind.Default, at);
                Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Damage{Rng.Next(1, 10)}.ogg");
                Say("Two fists of knotted wire come down on you. Barbs of it tear through your clothes and skin.", 4);
                if (Player.Injuries > 5) Player.Kill("Subject D-9341 torn apart by a humanoid wire construct approximately 2 m tall. Exposure to SCP-068.");
            }
            foreach (var h in NpcHuman.All.ToList())
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(at) < 2.0f) h.Hurt(60);
        }
        AnimateGiant(0, ft);
        if (_gAtkT >= GAtkWind + GAtkStrike + GAtkBack) _gAtkT = -1;
        return true;
    }
    object? _gGoal;
    readonly HashSet<Source> _gSkip = new();

    void TickGiant(float ft, bool hunt)
    {
        TickStragglers(ft);
        if (_giant == null) return;
        _clockG += ft;
        if (TickGiantAttack(ft)) return;
        if (_gPoseHold) { AnimateGiant(0, ft); return; }
        var at = _giant.GlobalPosition; var pw = Player.GlobalPosition;
        var src = _sources.Where(x => x.Mass > 0 && !_gSkip.Contains(x)).OrderBy(x => x.At.DistanceSquaredTo(at)).FirstOrDefault();
        // it swings at you when you're in reach (user 2026-12-15: it stood in front of the player and never swung)
        float pd = new Vector2(pw.X - at.X, pw.Z - at.Z).Length();
        if ((_gSeeT -= ft) <= 0)
        {
            _gSeeT = 10;
            var eye = at + Vector3.Up * 1.7f;
            _gSees = pd < 10 && Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(eye, Player.Camera.GlobalPosition, 1 | DoorNode.DoorLayer)).Count == 0;
        }
        // metal first (user 2026-12-15: "targets the player instead of metal now"): it turns on you only when you
        // carry metal, come within arm's reach, or there's no metal left it can get to and it sees you
        bool chasePl = Player.KillTimer >= 0 && Mathf.Abs(pw.Y - at.Y) < 2 && (hunt && pd < 25 || pd < 3f || src == null && _gSees);
        // nothing to eat and no one to chase: it goes looking, doorway to doorway
        if (src == null && !chasePl)
        {
            if (_gRoam == null || new Vector2(_gRoam.Value.X - at.X, _gRoam.Value.Z - at.Z).Length() < 1.2f || (_gRoamT += ft) > 70 * 20) { _gRoam = PickRoam(at); _gRoamT = 0; }
        }
        else _gRoam = null;
        var goal = chasePl ? pw : src?.At ?? _gRoam ?? at;
        var d = goal - at; d.Y = 0;
        float moved = 0;
        // no closer in 5 s: that metal's out of its reach; try the next
        if (src != null && goal == src.At)
        {
            if (!ReferenceEquals(_gGoal, src)) { _gGoal = src; _gBest = float.MaxValue; _gStuckT = 0; }
            if (d.Length() < _gBest - 0.25f) { _gBest = d.Length(); _gStuckT = 0; }
            else if ((_gStuckT += ft) > 70 * 5 && d.Length() > 0.9f) { _gSkip.Add(src); _gGoal = null; }
        }
        if (d.Length() > (goal == pw ? 1.4f : 0.9f))
        {
            // a closed door in its way: it tears the panel off and walks on through
            DoorNode? door = null;   // nearby doors from the population's grid, not all of them every tick (2026-12-16 perf)
            if (Population.HasDoorGrid)
            { foreach (int di in Population.DoorsNear(at, at, 1.6f)) if (di < Facility.Doors.Count && Facility.Doors[di] is { } x && GodotObject.IsInstanceValid(x) && !x.Open && !_eaten.Contains(x) && x.GlobalPosition.DistanceTo(at) < 1.6f) { door = x; break; } }
            else door = Facility.Doors.FirstOrDefault(x => GodotObject.IsInstanceValid(x) && !x.Open && !_eaten.Contains(x) && x.GlobalPosition.DistanceTo(at) < 1.6f);
            if (door != null)
            {
                if ((_gDoorT += ft) > 70 * 1.5f)
                {
                    _gDoorT = 0; _eaten.Add(door);
                    // it's done with that door: no longer metal to go back and eat a second time (user 2026-12-15:
                    // "deconstructs a door twice on every door")
                    foreach (var ds in _sources.Where(x => x.Door == door).ToList()) { ds.Mass = 0; _sources.Remove(ds); }
                    door.Open = true; door.Locked = true; door.AutoClose = false;
                    // the door's steel still comes apart as little brown figures, pouring out of the doorway (user
                    // 2026-12-15: it had stopped making them)
                    Fill(new Transform3D(door.GlobalBasis.Orthonormalized(), door.GlobalPosition + Vector3.Up * 1.1f), new Vector3(1.3f, 2.2f, 0.12f), 3, door: true);
                    door.SetLeafMaterial(new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0, 0, 0, 0) });
                    PlayAt(door.GlobalPosition + Vector3.Up, "break068.wav", 14f, 1f, 0.75f);
                    _quietT = 0;
                    GiantGain(14);
                    SayNear(door.GlobalPosition, "The wire giant drives its hooked hands into the door and rips the panels apart.", 5);
                }
                AnimateGiant(0, ft);
                return;
            }
            _gDoorT = 0;
            var np = _gWalk.Advance(A, at, goal, GiantSpeed / 70 * ft, ft);
            var dd = np - at; dd.Y = 0;
            moved = dd.Length();
            _giant.GlobalPosition = np;
            if (moved > 1e-4f) _giant.Rotation = new Vector3(0, Mathf.LerpAngle(_giant.Rotation.Y, Mathf.Atan2(-dd.X, -dd.Z), Mathf.Min(1, 0.06f * ft)), 0);
        }
        AnimateGiant(moved, ft);
        if (d.Length() > (goal == pw ? 1.4f : 0.9f)) return;
        if (goal == pw && (_giantHitT -= ft) <= 0)
        {
            // close enough: turn on you and swing
            _giantHitT = 70 * 2.2f;
            var tp = (pw - at) with { Y = 0 };
            if (tp.LengthSquared() > 1e-4f) _giant.Rotation = new Vector3(0, Mathf.Atan2(-tp.X, -tp.Z), 0);
            _gAtkT = 0; _gAtkLanded = false;
            SayNear(at, "The wire giant rears up, both hooked hands raised over its head.", 3, 8);
        }
        else if (src != null && goal == src.At) { _gFeeding = true; Feed(src, ft * 3); _gFeeding = false; }
    }

    float _gSeeT, _gRoamT;
    bool _gSees, _gFeeding;
    Vector3? _gRoam;
    int _gCollected;
    readonly List<Node3D> _statues = new();
    readonly Dictionary<Node3D, int> _statueHp = new();

    /// <summary>A spreading slick of melted, blackened metal on the floor.</summary>
    void Puddle(Vector3 at, float r)
    {
        var host = Root.GetParent<Node3D>();
        var m = AnnexMesh.Ball(host, Vector3.Zero, r, AnnexMesh.Solid(new Color(0.12f, 0.1f, 0.09f), 0.35f, 0.7f), new Vector3(1, 0.04f, 0.8f));
        m.GlobalPosition = at with { Y = FloorAt(at) + 0.005f };
        m.Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0); Sent(m);
    }

    /// <summary>Metal the giant has taken in. Each 102 pieces knot into a second giant that never wakes (user
    /// 2026-12-15): left standing beside it, frozen in some ridiculous pose.</summary>
    void GiantGain(int n)
    {
        if (_giant == null) return;
        _gCollected += n;
        if (Log) GD.Print($"[068] giant collected {_gCollected}/{GiantAt}");
        if (_gCollected < GiantAt) return;
        _gCollected -= GiantAt;
        var at = _giant.GlobalPosition + _giant.GlobalBasis * new Vector3(1.2f, 0, 0.4f);
        MakeStatue(at with { Y = FloorAt(at) }, _giant.Rotation.Y + Rnd(-0.8f, 0.8f), Rng.Next(Poses.Length));
        SayNear(at, "Wire spills off the giant's back and knots itself into another of it - which strikes a pose, and goes completely still.", 6, 12);
    }

    // the dormant giants' poses: part -> rotation (deg), and the rig's drop and tilt
    static readonly (string name, Dictionary<string, Vector3> parts, float drop, Vector3 tilt)[] Poses =
    {
        ("wave", new() { ["LegL"] = new(84, 0, -14), ["LegR"] = new(78, 0, 18), ["ShinL"] = new(-28, 0, 0), ["ShinR"] = new(-12, 0, 0), ["Torso"] = new(8, 0, 4),
            ["Head"] = new(6, 0, 22), ["ArmR"] = new(165, 0, 25), ["ForeR"] = new(-35, 0, 30), ["ArmL"] = new(40, 0, -10), ["ForeL"] = new(-70, 0, 0) }, 0.62f, Vector3.Zero),
        ("thinker", new() { ["LegL"] = new(80, 0, -6), ["LegR"] = new(86, 0, 6), ["ShinL"] = new(-80, 0, 0), ["ShinR"] = new(-84, 0, 0), ["Torso"] = new(-28, 0, 0),
            ["Head"] = new(14, 0, -10), ["ArmR"] = new(60, 0, 10), ["ForeR"] = new(-120, 0, 0), ["ArmL"] = new(30, 0, -12), ["ForeL"] = new(-40, 0, 0) }, 0.6f, Vector3.Zero),
        ("flamingo", new() { ["LegL"] = new(10, 0, -30), ["ShinL"] = new(-120, 0, 0), ["LegR"] = new(0, 0, 0), ["ShinR"] = new(0, 0, 0), ["Torso"] = new(4, 0, -6),
            ["Head"] = new(20, 0, 14), ["ArmL"] = new(0, 0, -95), ["ForeL"] = new(0, 0, -20), ["ArmR"] = new(0, 0, 95), ["ForeR"] = new(0, 0, 20) }, 0f, new Vector3(0, 0, 4)),
        ("shrug", new() { ["LegL"] = new(0, 0, -6), ["LegR"] = new(0, 0, 6), ["Torso"] = new(-6, 0, 0), ["Head"] = new(-4, 0, 28),
            ["ArmL"] = new(20, 0, -40), ["ForeL"] = new(-100, 0, 0), ["ArmR"] = new(20, 0, 40), ["ForeR"] = new(-100, 0, 0) }, 0f, Vector3.Zero),
        ("slump", new() { ["LegL"] = new(88, 0, -24), ["LegR"] = new(88, 0, 22), ["ShinL"] = new(-6, 0, 0), ["ShinR"] = new(-10, 0, 0), ["Torso"] = new(-48, 0, 10),
            ["Head"] = new(-30, 0, 20), ["ArmL"] = new(-8, 0, -14), ["ForeL"] = new(-10, 0, 0), ["ArmR"] = new(-4, 0, 16), ["ForeR"] = new(-6, 0, 0) }, 0.64f, Vector3.Zero),
    };
    const int SlumpPose = 4;

    Node3D MakeStatue(Vector3 at, float yaw, int pose)
    {
        var n = new Node3D { Name = "Giant068Dormant" };
        Root.GetParent().AddChild(n); Sent(n);
        n.GlobalPosition = at; n.Rotation = new Vector3(0, yaw, 0);
        var rig = new Node3D { Name = "Rig" };
        n.AddChild(rig);
        AnnexModels9.Giant068(rig);
        BakeRig(rig, RigParts);
        var (_, parts, drop, tilt) = Poses[pose];
        foreach (var (nm, rot) in parts)
            if (rig.FindChild(nm, true, false) is Node3D pn) pn.Transform = new Transform3D(pn.Transform.Basis * Basis.FromEuler(rot * (Mathf.Pi / 180)), pn.Transform.Origin);
        rig.RotationDegrees = tilt;
        rig.Position = new Vector3(0, -LowestFoot(n, rig, drop > 0), 0);   // feet (or seat) on the floor
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.45f, Height = 2.0f - drop }, Position = Vector3.Up * (1.0f - drop / 2) });
        n.AddChild(body);
        _statues.Add(n); _statueHp[n] = 3; n.SetMeta("pose", pose);
        if (Log) GD.Print($"[068] dormant giant ({Poses[pose].name}) at {L(at):0.0}");
        return n;
    }

    // ---- the flame projector (user 2026-12-15: some of the lockers hold them): burns copies to nothing and the
    // giant down
    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "flame031") return false;
        var cam = Player.Camera; var eye = cam.GlobalPosition; var fwd = -cam.GlobalBasis.Z;
        bool InCone(Vector3 p) { var dd = p - eye; return dd.Length() < 4.5f && dd.Normalized().Dot(fwd) > 0.8f; }
        var burnt = _figs.Where(f => !f.Main && !f.Gone && GodotObject.IsInstanceValid(f.Node) && InCone(f.Node.GlobalPosition + Vector3.Up * 0.1f)).ToList();
        var lost = _stragglers.Where(f => GodotObject.IsInstanceValid(f.Node) && InCone(f.Node.GlobalPosition + Vector3.Up * 0.1f)).ToList();
        // the dormant giants: three bursts melt one down (user 2026-12-15)
        var melt = _statues.Where(st => GodotObject.IsInstanceValid(st) && (InCone(st.GlobalPosition + Vector3.Up * 0.8f) || InCone(st.GlobalPosition + Vector3.Up * 0.3f))).ToList();
        bool giant = _giant != null && (InCone(_giant.GlobalPosition + Vector3.Up * 1.1f) || _giant.GlobalPosition.DistanceTo(eye) < 2.2f && (_giant.GlobalPosition + Vector3.Up * 1.1f - eye).Normalized().Dot(fwd) > 0.5f);
        if (melt.Count > 0)
        {
            if (!AnnexFlame.Spend(held, (m, t) => Say(m, t))) return true;
            Burst(eye + fwd * 0.6f - cam.GlobalBasis.Y * 0.2f, fwd);
            Sfx.Play3D(Player, "SFX\\SCP\\294\\burn.ogg", 8, 1f);
            foreach (var st in melt)
            {
                if ((_statueHp[st] -= 1) > 0)
                {
                    st.Scale = new Vector3(1.04f, 0.9f, 1.04f) * st.Scale;   // sagging
                    Say("The still wire figure glows red where the flame hits and begins to sag.", 3);
                    continue;
                }
                var at = st.GlobalPosition;
                _statues.Remove(st); _statueHp.Remove(st);
                st.QueueFree();
                Puddle(at, 0.6f);
                PlayAt(at + Vector3.Up * 0.5f, "break068.wav", 9f, 0.8f, 0.6f);
                Say("The figure slumps, runs and collapses into a smoking puddle of metal.", 4);
            }
            foreach (var f in burnt) Kill(f);
            if (giant) HurtGiant(5);
            return true;
        }
        if (burnt.Count == 0 && lost.Count == 0 && !giant && !(_awake && (_figs.Count > 1 || _giant != null) && NearSwarm(eye, 8))) return false;
        if (!AnnexFlame.Spend(held, (m, t) => Say(m, t))) return true;
        Burst(eye + fwd * 0.6f - cam.GlobalBasis.Y * 0.2f, fwd);
        Sfx.Play3D(Player, "SFX\\SCP\\294\\burn.ogg", 8, 1f);
        foreach (var f in burnt) Kill(f);
        foreach (var f in lost) { _stragglers.Remove(f); f.Node.QueueFree(); }
        if (giant)
        {
            HurtGiant(5);
            if (_giant != null) SayNear(_giant, "The flame washes over the giant. Its wire glows, sags and drips; it staggers.", 3, 8);
        }
        else if (burnt.Count + lost.Count > 0) Say(burnt.Count + lost.Count > 4 ? "The flame sweeps over them. Little wire bodies curl up, glow and slump into blobs of molten metal." : "The little wire figure curls up in the flame and slumps into a blob of metal.", 3);
        else Say("A roar of flame licks out of the nozzle and dies.", 2);
        return true;
    }

    /// <summary>A short gout of fire along a direction (as SCP-031's).</summary>
    void Burst(Vector3 world, Vector3 dir)
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, AlbedoTexture = AnnexFire.Tex,
        };
        var ps = new CpuParticles3D
        {
            Amount = 40, Lifetime = 0.6f, OneShot = true, Explosiveness = 0.6f, Emitting = true, LocalCoords = false,
            Mesh = new QuadMesh { Size = new Vector2(0.35f, 0.35f), Material = mat }, Direction = dir,
            Spread = 12, InitialVelocityMin = 3f, InitialVelocityMax = 5f, Gravity = new Vector3(0, 1.2f, 0),
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.6f, ColorRamp = AnnexFire.Ramp,
        };
        Root.GetParent().AddChild(ps); ps.GlobalPosition = world;
        var l = new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.2f), LightEnergy = 2.5f, OmniRange = 6 };
        Root.GetParent().AddChild(l); l.GlobalPosition = world;
        var t = Root.CreateTween();
        t.TweenProperty(l, "light_energy", 0f, 0.7f);
        t.TweenCallback(Callable.From(() => { l.QueueFree(); }));
        Root.GetTree().CreateTimer(1.5f).Timeout += () => { if (GodotObject.IsInstanceValid(ps)) ps.QueueFree(); };
    }

    void Sleep(string? msg = null)
    {
        _awake = false; _quietT = 0;
        foreach (var f in _figs.Where(f => !f.Main).ToList()) { { _figs.Remove(f); f.Gone = true; } f.Node.QueueFree(); }
        _groups.Clear(); _converge = false; _convergeT = 0; _giantMade = false; _gCollected = 0; _gSkip.Clear();
        foreach (var f in _stragglers) if (GodotObject.IsInstanceValid(f.Node)) f.Node.QueueFree();
        _stragglers.Clear();
        if (_giant != null)
        {
            // the giant sits down where it stands, slumps, and goes still for good
            MakeStatue(_giant.GlobalPosition, _giant.Rotation.Y, SlumpPose);
            _giant.QueueFree(); _giant = null; _giantBody = null;
        }
        // SCP-068 lies down where it stopped, to be picked up
        var at = _main.Node.GlobalPosition;
        _main.Node.Reparent(Root, true);
        _main.Node.RotationDegrees = new Vector3(-90, 0, 0);
        _dormantClick ??= Click(_main.Node, 1.4f, () => { if (!_awake && !_held && !_boxed) TakeMain(); }, () => !_awake && !_held && !_boxed);
        SayNear(at, msg ?? "The wire figures stop. One by one they fold flat and lie still, just bent wire on the floor.", 5);
        if (Log) GD.Print("[068] dormant");
    }
    Annex.Clickable? _dormantClick;

    /// <summary>The cable sparks; the figure set down near it (dropped from the inventory) wakes there.</summary>
    float _dropT;
    void TickSpark(float ft)
    {
        if ((_sparkT -= ft) <= 0)
        {
            _sparkT = 70 * Rnd(2, 6);
            if (DistTo(CableAt) < 8) Sound("SFX\\Room\\Tesla\\Shock.ogg", new Vector3(CableAt.X + 0.1f, 0.05f, Depth - 0.5f), 5, 0.25f);
        }
        if (_awake || (_dropT -= ft) > 0) return;   // (seven times a second does: it goes over every item)
        _dropT = 10;
        var dropped = Inv.WorldItems.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && i.Data.TempName == "scp068");
        if (dropped == null) return;
        var lp = L(dropped.GlobalPosition);
        if (new Vector2(lp.X - CableAt.X, lp.Z - (Depth - 0.5f)).Length() > 1.5f) return;
        var at = dropped.GlobalPosition;
        Inv.WorldItems.Remove(dropped); dropped.QueueFree();
        _held = false;
        SayNear(at, "A spark jumps from the cable to the little wire figure. It sits up.", 5);
        Wake(at);
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "scp068": Say("A little stick figure of bent wire, perfectly still. The document says not to let it near live current.", 5); Inv.SelectedItem = null; return true;
            case "key068": Say(Inv.Slots.Any(s => s?.Data.TempName == "box068") ? "A small brass key on a tag: \"068 / L26 BOX\". (Combine it with the box.)" : "A small brass key on a tag: \"068 / L26 BOX\".", 4); return true;
            // selecting it keeps it in hand (user 2026-12-15: "does not work against the merged entity" - with SCP-031's
            // room not loaded nothing claimed it, the inventory put it away, and the click became a bare-handed punch)
            case "flame031": Say($"A flame projector. Hold it, aim, and click to throw a jet of fire a few metres ahead. The gauge reads {AnnexFlame.Left(item)} of {AnnexFlame.Uses} bursts.", 4); return true;
            case "box068":
                {
                    Inv.SelectedItem = null;
                    bool full = item.Data.State >= 1;
                    // a dormant figure carried: shut it in
                    if (!full && Inv.Slots.FirstOrDefault(s => s?.Data.TempName == "scp068") is { } fig)
                    {
                        Inv.RemoveItem(fig);
                        item.Data.State = 1; _held = false; _boxed = true;
                        Say("You lay the figure on the rubber and shut the lid on it. It doesn't move.", 5);
                        return true;
                    }
                    if (!full) { Say("The PTFE box is empty.", 3); return true; }
                    Say("A white PTFE box with a rubber lid, locked. Something very light shifts inside.", 4);
                    return true;
                }
        }
        return false;
    }

    /// <summary>The key put to the box (either one dragged onto the other) in the inventory: the only way it opens.</summary>
    bool CombineKey(ItemNode sel, ItemNode target)
    {
        ItemNode? box = null;
        if (sel.Data.TempName == "key068" && target.Data.TempName == "box068") box = target;
        else if (sel.Data.TempName == "box068" && target.Data.TempName == "key068") box = sel;
        if (box == null) return false;
        Inv.SelectedItem = null;
        if (box.Data.State < 1) { Say("The key turns and the lid lifts. The PTFE box is empty.", 4); return true; }
        box.Data.State = 0; _boxed = false;
        if (Inv.InvOpen) Inv.ToggleInventory();   // back to the room to see it climb out
        var fwd = -Player.Camera.GlobalBasis.Z; fwd.Y = 0;
        Say("The key turns and the rubber lid lifts. The little wire figure inside sits up and climbs out.", 6);
        Wake(Player.GlobalPosition + (fwd.LengthSquared() > 1e-4f ? fwd.Normalized() : Vector3.Forward) * 0.7f);
        return true;
    }

    public override string Describe() => $"awake {_awake} figs {_figs.Count} bands {_groups.Count}({string.Join(",", _groups.Select(g => g.M.Count))}) conv {_converge} main@{L(_main.Node.GlobalPosition):0.0} tgt {(_groups.Count > 0 && _groups[0].Target != null ? L(_groups[0].Target.At).ToString("0.0") : "-")} giant {(_giant != null ? _giantHp.ToString("0") + "@" + L(_giant.GlobalPosition).ToString("0.0") : "-")} sources {_sources.Count(s => s.Mass > 0)} quiet {_quietT / 70:0}s boxed {_boxed} held {_held} boxcarried {_boxCarried}" + (_figs.Count > 1 && Log ? $" copy@{L(_figs[1].Node.GlobalPosition)} vis {_figs[1].Node.IsVisibleInTree()} pl {PlayerLocal}" : "") + (_converge ? " conv[" + string.Join(" ", _groups.Select(g => $"{g.M.Count(f => f.Arrived)}/{g.M.Count}:{(g.M.Count > 0 ? new Vector2(_rally.X - g.M[0].Node.GlobalPosition.X, _rally.Z - g.M[0].Node.GlobalPosition.Z).Length() : 0):0.0}m{(g.GaveUp ? "G" : "")}{g.StuckT / 70:0}s")) + $"] t{_convergeT / 70:0}" : "") + $" fps {Engine.GetFramesPerSecond()} meshes/fig {(_figs.Count > 1 ? _figs[1].Node.FindChildren("*", "MeshInstance3D", true, false).Count : 0)} ms {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.0}/{Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}";

    public override void Test(string arg)
    {
        if (TestCross(arg)) return;
        switch (arg)
        {
            case "wake": Wake(W(BoxAt)); Player.Teleport(W(new Vector3(0, 1.4f, 7.5f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "wakeview": Wake(W(BoxAt)); Player.Teleport(W(new Vector3(0f, 1.4f, 4.0f)), Mathf.DegToRad(RootYawDeg)); Player.PitchDeg = 20; break;
            case "eat": Wake(W(BoxAt)); { var src = _sources.First(x => x.Node != null); src.Mass = 1; Player.Teleport(W(L(src.At) + new Vector3(0, 0.6f, -0f) + (L(src.At).X < 0 ? new Vector3(2.4f, 0, 0) : new Vector3(-2.4f, 0, 0))), 0); } break;
            // every dormant pose in a row for screenshots
            case "statues":
                for (int i = 0; i < Poses.Length; i++) MakeStatue(W(new Vector3(-2.4f + i * 1.2f, 0, 6.5f)), Mathf.DegToRad(RootYawDeg), i);
                break;
            // a giant one meal short of 102: the next bite makes a dormant one
            case "gain": Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant(); _stragglers.Clear(); _gCollected = GiantAt - 1; break;
            // a giant with nothing left to eat, the clock nearly run out
            case "giantsleep": Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant(); _stragglers.Clear(); foreach (var s0 in _sources) s0.Mass = 0; _sources.Clear(); _quietT = Dormancy - 70 * 3; break;
            case "giantsleepnow": Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant(); _stragglers.Clear(); Sleep(); break;
            case "flamegiant":
                {
                    Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant(); _stragglers.Clear();
                    _giant!.GlobalPosition = W(new Vector3(0, 0, 7.5f));
                    Player.GlobalPosition = W(new Vector3(0, 0.1f, 4.5f)); Player.LookAt(W(new Vector3(0, 1.0f, 7.5f)));
                    var fl = Item("Flame Projector", "flame031", PlayerLocal + Vector3.Up); Inv.PickItem(fl); Inv.SelectedItem = fl;
                    Inv.OnUsed();
                    GD.Print($"[068] flamegiant: still held {Inv.SelectedItem == fl}, hp {_giantHp}");
                    bool took = HeldClick(fl);
                    GD.Print($"[068] flamegiant: handled {took}, hp {_giantHp}");
                    break;
                }
            case "burngiant":
                {
                    Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant(); _stragglers.Clear();
                    var g0 = _giant!.GlobalPosition;
                    HurtGiant(100);
                    GD.Print($"[068] burngiant: giant {(_giant == null ? "gone" : "left")}, awake {_awake}, 068 {_main.Node.GlobalPosition.DistanceTo(g0):0.0} m from it, clickable {_dormantClick != null}");
                    TakeMain();
                    GD.Print($"[068] burngiant: carried {Inv.Slots.Any(x => x?.Data.TempName == "scp068")}");
                    break;
                }
            case "meltstatue":
                {
                    var st = MakeStatue(W(new Vector3(0, 0, 6.5f)), 0, 0);
                    Player.GlobalPosition = W(new Vector3(0, 0.1f, 4.0f)); Player.LookAt(W(new Vector3(0, 0.9f, 6.5f)));
                    var fl = Item("Flame Projector", "flame031", PlayerLocal + Vector3.Up); Inv.PickItem(fl); Inv.SelectedItem = fl;
                    for (int i = 0; i < 3; i++) GD.Print($"[068] meltstatue: burst {i + 1} handled {HeldClick(fl)}, statues left {_statues.Count}");
                    for (int i = 0; i < 9; i++) { MakeStatue(W(new Vector3(0, 0, 6.5f)), 0, 1); HeldClick(fl); }
                    GD.Print($"[068] meltstatue: fuel left {AnnexFlame.Left(fl)}, statues left {_statues.Count}, msg {Messages.Text}");
                    break;
                }
            case "flame":
                {
                    Wake(W(BoxAt)); for (int i = 0; i < 30; i++) Spawn(W(new Vector3(Rnd(-0.5f, 0.5f), 0, Rnd(6, 7))));
                    Player.GlobalPosition = W(new Vector3(0, 0.1f, 4.5f)); Player.LookAt(W(new Vector3(0, 0.1f, 6.5f)));
                    var fl = Item("Flame Projector", "flame031", PlayerLocal + Vector3.Up); Inv.PickItem(fl); Inv.SelectedItem = fl;
                    int before = _figs.Count; bool took = HeldClick(fl);
                    GD.Print($"[068] flame: handled {took}, copies {before - 1} -> {_figs.Count - 1}");
                    foreach (var s0 in _sources.Where(x => x.Flame).ToList()) { s0.Mass = 1; s0.FeedT = CopyFeed; Feed(s0, 1); }
                    GD.Print($"[068] flame projectors lying: {Inv.WorldItems.Count(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == "flame031")}");
                    break;
                }
            // a giant next to the player, who carries no metal
            case "attack": Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant(); _stragglers.Clear(); _giant!.GlobalPosition = Player.GlobalPosition + Player.GlobalBasis * new Vector3(0, 0, -1.6f) with { Y = 0 } ; _giant.GlobalPosition = _giant.GlobalPosition with { Y = Root.GlobalPosition.Y }; break;
            case var gp when gp.StartsWith("giantpose"):
                // a held moment for screenshots: giantpose=walkPhase or giantpose=atk:SECONDS
                Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant();
                _stragglers.Clear();
                _giant!.GlobalPosition = W(new Vector3(0, 0, 6)); _giant.Rotation = new Vector3(0, Mathf.DegToRad(RootYawDeg), 0);
                { var v = gp.Split('=')[1]; if (v.StartsWith("atk:")) _gAtkFreeze = float.Parse(v[4..], System.Globalization.CultureInfo.InvariantCulture) * 70; else { _gPhase = float.Parse(v, System.Globalization.CultureInfo.InvariantCulture); _gStride = 1; _gPoseHold = true; } }
                break;
            case "giantnow": Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); MakeGiant(); Player.Teleport(W(new Vector3(0, 1.4f, 2.5f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "giant": Wake(W(BoxAt)); for (int i = 0; i < GiantAt; i++) Spawn(W(new Vector3(Rnd(-2, 2), 0, Rnd(6, 9)))); Player.Teleport(W(new Vector3(0, 1.4f, 2.5f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            // the box picked up (a reloaded game, where it's already carried: just how things stand) - with --loadchain=1
            case "pickbox":
                {
                    int boxes = Inv.WorldItems.Count(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == "box068");
                    if (boxes == 0) PickBox();
                    GD.Print($"[068] pickbox: box items {Inv.WorldItems.Count(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == "box068")}, plinth box shown {_boxNode.Visible}, carried {_boxCarried}, figure shown {_main.Node.Visible}");
                    break;
                }
            case "sleep": Wake(W(BoxAt)); foreach (var s in _sources) s.Mass = 0; _quietT = Dormancy - 70 * 3; break;
            // key held, box clicked: it must only be picked up, still shut; then key onto box opens it
            case "boxkey":
                {
                    Inv.PickItem(Item("PTFE Box Key", "key068", PlayerLocal + Vector3.Up));
                    ClickBox_();
                    var b = Inv.Slots.FirstOrDefault(x => x?.Data.TempName == "box068");
                    GD.Print($"068 boxkey: clicked with key -> carried {_boxCarried} open {_boxOpen} awake {_awake} boxInInv {b != null} state {b?.Data.State}");
                    if (b != null) UseItem(b);
                    GD.Print($"068 boxkey: used box alone -> awake {_awake}");
                    var k = Inv.Slots.FirstOrDefault(x => x?.Data.TempName == "key068");
                    if (b != null && k != null) Inv.Combine(k, b);
                    GD.Print($"068 boxkey: key onto box -> awake {_awake} boxed {_boxed} state {b?.Data.State}");
                    break;
                }
            case "box": { ClickBox_(); var b = Inv.Slots.FirstOrDefault(x => x?.Data.TempName == "box068"); Inv.PickItem(Item("PTFE Box Key", "key068", PlayerLocal + Vector3.Up)); if (b != null && Inv.Slots.FirstOrDefault(x => x?.Data.TempName == "key068") is { } k) CombineKey(k, b); break; }
            case "key": Inv.PickItem(Item("PTFE Box Key", "key068", PlayerLocal + Vector3.Up)); Player.Teleport(W(BoxAt + new Vector3(0, 1.4f, -1.2f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "spark":
                TakeMain();
                Player.Teleport(W(new Vector3(CableAt.X - 0.2f, 1.4f, Depth - 1.1f)), Mathf.DegToRad(RootYawDeg + 180));
                Root.GetTree().CreateTimer(1.0).Timeout += () => { var it = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == "scp068"); if (it != null) Inv.DropItem(it); };
                break;
        }
        GD.Print($"[068] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-068

Object Class: Safe

Special Containment Procedures: SCP-068 is kept in a sealed box of polytetrafluoroethylene (PTFE) lined with rubber, in Locker 26 of the secure-storage hall. No metal objects of any kind are to be brought past the marked stripe in front of Locker 26. SCP-068 is never to be exposed to electrical current.

Should SCP-068 become active, personnel are to remove all metal from their persons, withdraw, and wait. SCP-068 and all instances of SCP-068-2 become inactive approximately 4 minutes and 32 seconds after the last metal in their reach is exhausted, and may then be recovered by hand.

Description: SCP-068 is a figure of bent wire approximately 9.8 cm tall, resembling a human stick figure. On contact with electrical current, or when disturbed, it becomes active and begins to manufacture copies of itself (SCP-068-2) out of any nearby metal, including structural fittings, door panels and equipment. Copies do the same. Copies attack persons carrying metal, apparently to obtain it, and inflict numerous shallow lacerations.

SCP-068 itself has proven indestructible. Instances of SCP-068-2 are not. When the number of copies passes approximately one hundred, they have been observed to combine into a single large humanoid figure.";

    const string Incident = @"Incident Report 068-3

Dr. Wakefield signed SCP-068 out of Locker 26 for photography and returned it to its box at 16:40, per the log. At 16:52 the lights in the storage hall failed; maintenance reports a cable torn out of its conduit on the back wall.

When power came back, Locker 31 was gone. Not opened: gone. The hinges were on the floor.

Dr. Wakefield was found at 17:30 in the hall. Every metal item on his person had been removed, including the fillings in his teeth. The box key was still in his pocket; we assume it's a PTFE-coated key for a reason.

The cable has NOT been repaired. Maintenance request #4471 is still open. Do not set SCP-068 down near it.";
}

/// <summary>The flame projector's fuel (user 2026-12-15: 10 uses at most). Bursts spent are kept in the item's
/// State2, so a fresh one starts full and the count survives a save.</summary>
public static class AnnexFlame
{
    public const int Uses = 10;
    public static int Left(ItemNode it) => Uses - (int)it.Data.State2;
    /// <summary>Spends one burst; false (and the empty click) when there is none left.</summary>
    public static bool Spend(ItemNode it, System.Action<string, float> say)
    {
        if (Left(it) <= 0)
        {
            say("You squeeze the trigger. The flame projector coughs and clicks - its tank is empty.", 3);
            Sfx.Play2D(it, "SFX\\Interact\\Button.ogg");
            return false;
        }
        it.Data.State2 += 1;
        if (Left(it) == 0) say("The flame gutters and dies. The tank is dry.", 3);
        else if (Left(it) <= 3) say($"The flame projector's tank sloshes, nearly empty: {Left(it)} burst{(Left(it) == 1 ? "" : "s")} left.", 3);
        return true;
    }
}
