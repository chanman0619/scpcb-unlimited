using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-031 "What is Love?" (Anonymous, rewritten by DrClef). The hotel stays off-site; this is the
/// HCZ research lab holding a transported tendril sample in a sealed tank, wired to a portable psionic
/// disruptor (a "Heaven's Blade" unit), with a flame-projector locker and the documents.
/// The breach knocked the disruptor offline: the tendrils have grown out of the tank into the air
/// ducts, and pods open at vent mouths (in the lab's duct junction, and across Heavy Containment
/// when it stands in the map). Look at a pod and it is someone you love; your feet drift toward
/// it, and reaching it you are consumed. Look away or blink to break it. Restart the disruptor
/// (pods go back to being pods) or burn them with the flame projector. NPCs can be lured too; a
/// pod that takes one keeps their face.
/// </summary>
public sealed class Scp031 : AnnexModule
{
    public override string Number => "031";
    public override string Title => "What is Love?";
    public override string ObjectClass => "Euclid";
    public override string Zone => "HCZ";
    public override float Width => 10f;
    public override float Depth => 12f;
    public override int EntranceKey => 3; // research lab, psionic equipment: Level 3

    const float H = 3.6f;
    const float Wall = 6.5f; // lab z 0..6.5, duct junction beyond
    static readonly Vector3 Tank = new(2.6f, 0, 4.4f);
    static readonly Vector3 Unit = new(4.15f, 0, 2.2f);

    sealed class Pod
    {
        public Node3D Node = null!, Bulb = null!, Figure = null!;
        public Vector3 At;           // the bulb, module-local
        public bool Dead, Face;
        public string? Who;          // whose face it kept
        public float Immune;         // ticks it can't lure the player again (after a broken lure)
    }
    readonly List<Pod> _pods = new();
    bool _unitOn;
    float _spool = -1, _growT = 70 * 25;
    Pod? _lure;
    float _lureT, _forceSet;
    int _phrase;
    Label3D _readout = null!;
    StandardMaterial3D _unitLamp = null!;
    float _npcT = 35;
    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;

    static readonly Vector3[] DuctPods = { new(-3.6f, 2.55f, 11.2f), new(3.3f, 2.55f, 11.2f), new(-4.4f, 2.55f, 9.35f) };

    public override float? PhotoFov => 60;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.0f, 0, 1.2f), new Vector3(Tank.X, 1.3f, Tank.Z));

    public override void Build()
    {
        float hw = Width / 2;
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), white, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, AnnexKit.Mat("concretewall.jpg"),
            new AnnexKit.Hole(hw - 3.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 0.6f, 2.8f, 1.1f, 2.2f, true));
        Door(new Vector3(-3.0f, 0, Wall), 0, keycard: 3);
        Kit.Light(new Vector3(0, H - 0.15f, 3.2f), new Color(0.95f, 0.97f, 1f), 1.2f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 9.3f), new Color(1f, 0.8f, 0.8f), 0.6f, 8);
        Kit.Plate("SCP-031 SAMPLE\nKEEP DISRUPTOR ACTIVE\nAT ALL TIMES", new Vector3(-1.4f, 1.7f, WallT + 0.004f), 0, 0.7f, AnnexPlates.Style.Danger);
        Kit.Plate("DUCT JUNCTION 4-C", new Vector3(-1.2f, 2.2f, Wall - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Steel);
        Kit.Plate("DO NOT LOOK AT\nGROWTHS IN DUCTS", new Vector3(-1.2f, 1.6f, Wall + WallT / 2 + 0.004f), 0, 0.6f, AnnexPlates.Style.Caution);

        // the sample tank: a glass cylinder on a steel base, the pink mass inside
        var steel = AnnexMesh.Solid(new Color(0.45f, 0.47f, 0.5f), 0.45f, 0.7f);
        Kit.Cylinder(Tank + new Vector3(0, 0.2f, 0), 0.55f, 0.4f, steel);
        AnnexMesh.Cyl(Root, Tank + new Vector3(0, 1.05f, 0), 0.48f, 1.3f, AnnexMesh.Glass, null, 28);
        Kit.Cylinder(Tank + new Vector3(0, 1.78f, 0), 0.55f, 0.16f, steel);
        Kit.Collider(Tank + new Vector3(0, 1.0f, 0), new Vector3(1.0f, 2.0f, 1.0f));
        Sculpt031.SampleIn(Root, Tank + new Vector3(0, 0.4f, 0));
        foreach (float y in new[] { 0.42f, 1.68f }) AnnexMesh.Torus(Root, Tank + new Vector3(0, y, 0), 0.49f, 0.022f, steel);
        // its tendril: up through the tank lid, along the ceiling to the duct grille above the partition
        Tendril(new[] { Tank + new Vector3(0.02f, 1.7f, 0), Tank + new Vector3(0, 1.95f, 0), Tank + new Vector3(0, H - 0.25f, 0.2f), new Vector3(Tank.X - 0.15f, H - 0.35f, (Tank.Z + Wall) / 2), new Vector3(Tank.X, H - 0.33f, Wall - 0.3f) }, 0.05f, 31);
        var vent = Model("vent", new Vector3(Tank.X, H - 0.35f, Wall - WallT / 2 - 0.02f), 180);
        // the disruptor: a cabinet with a dish emitter on top, cabled to the tank
        _unitLamp = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.15f, 0.1f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AnnexPanel.Box(Root, Unit + new Vector3(0, 0.6f, 0), new Vector3(0.9f, 1.2f, 0.7f), new AnnexPanel.Face(AnnexPanel.Cb("metalpanels.jpg", new Color(0.55f, 0.58f, 0.6f)), 1f),
            new AnnexPanel.Face(AnnexPanel.Cb("controlpanel2.jpg"), 1f));
        Kit.Collider(Unit + new Vector3(0, 0.6f, 0), new Vector3(0.9f, 1.2f, 0.7f));
        AnnexMesh.Cyl(Root, Unit + new Vector3(0, 1.32f, 0), 0.05f, 0.24f, steel, null, 10);
        // a parabolic dish aimed at the tank, a feed horn on three struts at its focus
        var dish = new Node3D { Position = Unit + new Vector3(0, 1.46f, 0) };
        Root.AddChild(dish);
        var aim = (Tank + new Vector3(0, 1.0f, 0) - dish.Position).Normalized();
        dish.Quaternion = new Quaternion(Vector3.Up, (aim + Vector3.Up * 1.2f).Normalized());
        var dishMat = AnnexMesh.Solid(new Color(0.7f, 0.72f, 0.74f), 0.4f, 0.6f);
        dishMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        var prof = new List<Vector2>();
        for (int i = 0; i <= 8; i++) { float rr = 0.012f + 0.4f * i / 8; prof.Add(new Vector2(rr, rr * rr * 0.9f)); }
        prof.Add(new Vector2(0.415f, 0.135f));
        AnnexMesh.Inst(AnnexMesh.Lathe(prof, 32), dishMat, dish);
        AnnexMesh.Cyl(dish, new Vector3(0, -0.02f, 0), 0.07f, 0.06f, steel, null, 12);
        var focus = new Vector3(0, 0.3f, 0);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3;
            AnnexMesh.Tube(dish, new[] { new Vector3(Mathf.Cos(a) * 0.36f, 0.12f, Mathf.Sin(a) * 0.36f), focus }, _ => 0.007f, steel, 2, 6);
        }
        AnnexMesh.Cyl(dish, focus, 0.035f, 0.09f, AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.5f, 0.5f), null, 12, 0.02f);
        Kit.Sphere(Unit + new Vector3(-0.3f, 1.1f, -0.36f), 0.03f, _unitLamp);
        _readout = Kit.Readout(Unit + new Vector3(0.05f, 1.02f, -0.37f), 180, 0.6f, 0.14f, new Color(1f, 0.4f, 0.3f), 32);
        Kit.Plate("HEAVEN'S BLADE\nPSIONIC DISRUPTOR", new Vector3(hw - 0.004f, 1.9f, Unit.Z), -90, 0.6f, AnnexPlates.Style.Steel);
        AnnexMesh.Cyl(Root, (Unit + Tank) / 2 + new Vector3(0, 0.03f, 0), 0.025f, (Unit - Tank).Length(), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.7f),
            new Vector3(90, Mathf.RadToDeg(Mathf.Atan2(Unit.X - Tank.X, Unit.Z - Tank.Z)), 0), 8);
        ClickBox(Unit + new Vector3(0, 0.95f, -0.3f), new Vector3(0.45f, 0.3f, 0.1f), 1.6f, UnitClick);

        // the flame-projector locker and the desk
        Model("locker", new Vector3(-hw + 0.35f, 0, 2.6f), -90, true);
        Kit.Plate("FLAME PROJECTOR\nFOR SCP-031 GROWTHS", new Vector3(-hw + 0.006f, 2.2f, 2.6f), 90, 0.55f, AnnexPlates.Style.Caution);
        Item("Flame Projector", "flame031", new Vector3(-hw + 0.95f, 0.02f, 2.3f));
        // against the side wall, clear of the junction door (user report 2026-12-12: it stood in front of the door)
        Model("desk", new Vector3(-hw + 0.45f, 0, 4.6f), -90, true);
        Doc("Document SCP-031", DocText, new Vector3(-hw + 0.45f, 0.8f, 4.2f));
        Doc("031 Sample Transport Log", LogText, new Vector3(-hw + 0.5f, 0.8f, 4.95f));

        // the duct junction: open grilles on the back walls, a pod at each
        foreach (var p in DuctPods)
        {
            bool side = p.X < -4f;
            var g = new Vector3(side ? -hw + 0.03f : p.X, p.Y + 0.55f, side ? p.Z : Depth - 0.03f);
            Model("vent", g, side ? 90 : 180);
            var mouth = g + new Vector3(side ? 0.08f : 0, -0.05f, side ? 0 : -0.08f);
            Tendril(new[] { mouth, mouth + new Vector3(side ? 0.25f : 0.1f, 0.12f, side ? 0.1f : -0.25f), p + new Vector3(0, 0.6f, 0), p + new Vector3(0, 0.4f, 0) }, 0.045f, (int)(p.X * 10 + p.Z));
            // it has come round the grille, and spread on the wall
            var root = new Node3D { Position = mouth + (side ? new Vector3(0.1f, 0, 0) : new Vector3(0, 0, -0.1f)), RotationDegrees = side ? new Vector3(0, 0, 90) : new Vector3(90, 0, 0) }; Root.AddChild(root);
            Sculpt031.Roots(root, 0.165f, (int)(p.X * 10)); Sculpt031.Puddle(Root, new Vector3(p.X, 0, p.Z), 0.17f, (int)(p.X * 7));
            AddPod(p);
        }
        Ductwork(hw);
        Loop("SFX\\Ambient\\Zone2\\Ambient3.ogg", new Vector3(0, 2, 9), 10f, -14);
        UpdateUnit();
    }

    /// <summary>The junction's trunk duct, along the ceiling inside the partition: flanged sections on straps, one hatch burst off, and what burst it.</summary>
    void Ductwork(float hw)
    {
        var tin = AnnexKit.Mat("metalpanels.jpg", new Color(0.62f, 0.64f, 0.66f)); var rib = AnnexMesh.Solid(new Color(0.34f, 0.35f, 0.36f), 0.7f, 0.3f); var dark = AnnexMesh.Solid(new Color(0.02f, 0.015f, 0.015f), 1f);
        const float y = H - 0.34f, z = 7.35f; Kit.Box(new Vector3(0, y, z), new Vector3(Width - 0.02f, 0.44f, 0.6f), tin, 1f, false);
        for (int i = 0; i < 6; i++) { float x = -hw + 0.9f + i * 1.64f; AnnexMesh.Box(Root, new Vector3(x, y, z), new Vector3(0.05f, 0.5f, 0.66f), rib); foreach (int k in new[] { -1, 1 }) AnnexMesh.Cyl(Root, new Vector3(x + 0.3f, H - 0.06f, z + k * 0.33f), 0.008f, 0.12f, rib, null, 8); AnnexMesh.Box(Root, new Vector3(x + 0.3f, y - 0.232f, z), new Vector3(0.04f, 0.006f, 0.68f), rib); }
        // the hatch: a dark opening in the underside, its cover hanging by a corner, a rope of it out of the hole and along the duct
        const float hx = 1.15f; AnnexMesh.Box(Root, new Vector3(hx, y - 0.224f, z), new Vector3(0.49f, 0.009f, 0.39f), dark); foreach (int k in new[] { -1, 1 }) { AnnexMesh.Box(Root, new Vector3(hx, y - 0.23f, z + k * 0.21f), new Vector3(0.54f, 0.02f, 0.025f), rib); AnnexMesh.Box(Root, new Vector3(hx + k * 0.262f, y - 0.23f, z), new Vector3(0.025f, 0.02f, 0.4f), rib); }
        AnnexMesh.Box(Root, new Vector3(hx - 0.27f, y - 0.44f, z + 0.03f), new Vector3(0.48f, 0.012f, 0.38f), tin, new Vector3(9, 0, 74));
        Tendril(new[] { new Vector3(hx - 0.05f, y - 0.2f, z), new Vector3(hx + 0.05f, y - 0.42f, z + 0.1f), new Vector3(hx + 0.45f, y - 0.3f, z + 0.36f), new Vector3(hx + 1.1f, y - 0.05f, z + 0.35f), new Vector3(hx + 1.9f, y + 0.1f, z + 0.34f), new Vector3(hx + 2.6f, y + 0.02f, z + 0.33f) }, 0.05f, 7);
        Tendril(new[] { new Vector3(hx + 0.08f, y - 0.2f, z + 0.05f), new Vector3(hx + 0.12f, y - 0.6f, z + 0.08f), new Vector3(hx + 0.02f, y - 0.95f, z + 0.04f) }, 0.028f, 3); Sculpt031.Puddle(Root, new Vector3(hx + 0.02f, 0, z + 0.04f), 0.13f, 4);
    }

    static StandardMaterial3D? _flesh, _fleshPale;
    /// <summary>Wet veined flesh (tools/annex_assets/batch031.py flesh031.png + its normal map).</summary>
    static StandardMaterial3D Flesh() => _flesh ??= FleshMat(Colors.White);
    static StandardMaterial3D FleshPale() => _fleshPale ??= FleshMat(new Color(1.15f, 1.05f, 1.0f));
    static StandardMaterial3D FleshMat(Color tint) => new()
    {
        AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("flesh031.png")), AlbedoColor = tint,
        NormalEnabled = true, NormalTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("flesh031_n.png")), NormalScale = 1.2f,
        Roughness = 0.32f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    /// <summary>A growth tendril through the given points: thicker at the root, swelling and thinning along its length.</summary>
    void Tendril(Vector3[] pts, float r, int seed)
    {
        float ph = seed * 1.37f;
        AnnexMesh.Tube(Root, pts, t => r * (1.15f - t * 0.35f) * (1 + 0.22f * Mathf.Sin(t * 19 + ph) * Mathf.Sin(t * 7 + ph * 0.5f)), Flesh(), 18 * (pts.Length - 1), 10);
    }

    Pod AddPod(Vector3 at, string? who = null)
    {
        var p = new Pod { At = at, Who = who, Face = who != null };
        p.Node = new Node3D { Position = at };
        Root.AddChild(p.Node); Sent(p.Node);   // (one grown since: a joined player never had it)
        p.Bulb = new Node3D();
        p.Node.AddChild(p.Bulb);
        Sculpt031.PodIn(p.Bulb, _pods.Count + 5, p.Face);
        // what you see when it has you: someone you know, standing under it
        p.Figure = new Node3D { Visible = false };
        p.Node.AddChild(p.Figure);
        var her = new Node3D { Position = new Vector3(0, -at.Y, 0) }; p.Figure.AddChild(her); Sculpt031.Woman(her, at.Y + 0.42f);
        her.AddChild(new OmniLight3D { Position = new Vector3(0, 1.5f, -0.75f), LightColor = new Color(1f, 0.85f, 0.7f), LightEnergy = 0.55f, OmniRange = 3 });
        _pods.Add(p);
        return p;
    }

    // ---------------------------------------------------------------- the disruptor

    void UnitClick()
    {
        if (_unitOn) { Say("The disruptor hums. Every needle on the panel sits in the green.", 4); return; }
        if (_spool >= 0) { Say("The disruptor is spooling up. Keep clear of the dish.", 3); return; }
        _spool = 70 * 9;
        Sound("SFX\\Interact\\LeverFlip.ogg", Unit + new Vector3(0, 1, 0), 6);
        Sound("SFX\\General\\Hiss.ogg", Unit + new Vector3(0, 1.4f, 0), 8, 0.6f);
        Say("You reset the breaker and hold down RESTART. The disruptor whines up through its frequencies.", 5);
        UpdateUnit();
    }

    void SetUnit(bool on)
    {
        _unitOn = on;
        _spool = -1;
        if (on)
        {
            EndLure();
            foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && h.CompelAt != null && _pods.Any(p => Flat(W(p.At), h.CompelAt.Value) < 0.5f)) h.Release();
        }
        UpdateUnit();
    }

    void UpdateUnit()
    {
        _unitLamp.AlbedoColor = _unitOn ? new Color(0.2f, 1f, 0.3f) : _spool >= 0 ? new Color(1f, 0.8f, 0.1f) : new Color(1f, 0.15f, 0.1f);
        _readout.Modulate = _unitOn ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.4f, 0.3f);
        _readout.Text = _unitOn ? "FIELD ACTIVE" : _spool >= 0 ? $"SPOOLING {100 - (int)(_spool / (70 * 9) * 100)}%" : "FIELD OFFLINE";
    }

    // ---------------------------------------------------------------- the pods

    IEnumerable<Pod> Live => _pods.Where(p => !p.Dead);

    /// <summary>The breach spreads the growth: pods open at vent mouths in nearby rooms of its zone.</summary>
    void Grow(float ft)
    {
        if (_unitOn || !A.InGrid || (_growT -= ft) > 0) return;
        _growT = 70 * Rnd(40, 70);
        if (_pods.Count >= DuctPods.Length + 7) return;
        var me = W(new Vector3(0, 0, Depth / 2)); int zone = Facility.RoomAt(W(new Vector3(0, 1, -2)))?.Zone ?? 2;   // the zone its lab is in (1 to 3: "1" here was light)
        var rooms = Facility.Layout.Rooms.Where(r => r.Zone == zone && !r.Template.Name.StartsWith("annex"))
            .Select(r => (r, c: new Vector3(r.X * K, r.Y * K, -r.Z * K))).Where(t => t.c.DistanceTo(me) < 70 && !_pods.Any(p => W(p.At).DistanceTo(t.c) < 6))
            .OrderBy(t => t.c.DistanceTo(me)).Take(6).ToList();
        if (rooms.Count == 0) return;
        var (room, c) = rooms[Rand(0, rooms.Count - 1)];
        // a vent mouth: up to the ceiling from the room's floor
        var space = Root.GetWorld3D().DirectSpaceState;
        var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(c + new Vector3(0, 1.2f, 0), c + new Vector3(0, 8, 0), 1));
        float ceil = hit.Count > 0 ? ((Vector3)hit["position"]).Y : c.Y + 3.2f;
        var at = new Vector3(c.X, Mathf.Max(c.Y + 2.1f, ceil - 0.45f), c.Z);
        var pod = AddPod(L(at));
        var cap = new Node3D { Position = new Vector3(0, ceil - at.Y - 0.02f, 0) };
        pod.Node.AddChild(cap);
        AnnexMesh.Box(cap, Vector3.Zero, new Vector3(0.6f, 0.03f, 0.6f), AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 1f));
        Sculpt031.Roots(pod.Node, ceil - at.Y - 0.035f, _pods.Count);
        if (PopLog) GD.Print($"[031] a pod opens in {room.Template.Name}");
    }

    public override void Tick(float ft)
    {
        if (_spool >= 0)
        {
            _spool -= ft;
            if (_spool <= 0) { SetUnit(true); Sound("SFX\\Interact\\LeverFlip.ogg", Unit, 6); if (DistTo(Unit) < 12) Say("The disruptor settles into a deep, even hum. The pods in the ducts slacken and go grey.", 6); }
            else if ((int)_spool % 35 == 0) UpdateUnit();
        }
        Grow(ft);
        foreach (var p in _pods)
        {
            if (p.Immune > 0) p.Immune -= ft;
            if (p.Dead) continue;
            if (Scp032.Wards(W(p.At))) { Wither(p); continue; }
            // the pods breathe while the field is down
            float s = _unitOn ? 0.85f : 1f + Mathf.Sin(Time.GetTicksMsec() / 600f + p.At.X) * 0.05f;
            p.Bulb.Scale = new Vector3(s, s, s);
        }
        LurePlayer(ft);
        if ((_npcT -= ft) <= 0) { _npcT = 35; LureNpcs(); }
    }

    void LurePlayer(float ft)
    {
        if (_unitOn || Player.KillTimer < 0) { EndLure(); return; }
        bool blink = Player.BlinkTimer < 0;
        if (_lure == null)
        {
            if (blink) return;
            var cand = Live.Where(p => p.Immune <= 0 && DistTo(p.At) < 14 && LookAt(p.At + new Vector3(0, -0.8f, 0)) > 0.9f && Sees(p.At + new Vector3(0, -0.6f, 0), 14) && Clear(p))
                .OrderBy(p => DistTo(p.At)).FirstOrDefault();
            if (cand == null) return;
            _lure = cand; _lureT = 0;
            FaceYou(_lure); _lure.Figure.Visible = true;
            _lure.Bulb.Visible = false;
            Say(Phrases[_phrase++ % Phrases.Length], 5);
            return;
        }
        var pod = _lure;
        _lureT += ft; FaceYou(pod);
        var foot = new Vector3(pod.At.X, PlayerLocal.Y, pod.At.Z);
        // look away (hard) or blink and it's a growth again
        float look = LookAt(pod.At + new Vector3(0, -0.8f, 0));
        if (blink || (look < 0.55f && _lureT > 35) || pod.Dead)
        {
            if (ScpcbD.Core.CmdArgs.All.Contains("--lurelog")) GD.Print($"[031] lure broken: blink {blink} look {look:0.00} t {_lureT:0} dead {pod.Dead}");
            if (!pod.Dead) Say(blink ? "You blink, and for a moment it's only a swollen pink sac hanging from the vent." : "You tear your eyes away. There's no one there. There never was.", 4);
            pod.Immune = 70 * 4;
            EndLure();
            return;
        }
        // it can't walk you through a doorway (user report 2026-12-12: "scp-031 is able to pull the player thru the
        // door"): reaching a door that stands between you and the pod - or a closed one in the way - breaks it
        var pg = Player.GlobalPosition;
        var podW = W(pod.At);
        foreach (var d in A.Facility.Doors)
        {
            var dp = d.GlobalPosition;
            if (new Vector2(dp.X - pg.X, dp.Z - pg.Z).Length() > 1.3f) continue;
            var n = d.GlobalBasis.Z; n.Y = 0;
            if (n.LengthSquared() < 1e-6f) continue;
            float a = (pg - dp).Dot(n), b = (podW - dp).Dot(n);
            if (a * b < 0)
            {
                Say("Your shoulder knocks the door frame. The jolt shakes it loose: there's only a swollen pink sac in the duct.", 4);
                pod.Immune = 70 * 6;
                EndLure();
                return;
            }
        }
        // nor through a wall (user report 2026-12-12: "can still pull the player thru walls"): with anything solid
        // between you and it the spell breaks - and it can never take you through one
        if (!Clear(pod))
        {
            Say("Your face meets cold concrete. The voice is behind the wall... and then it's nowhere.", 4);
            pod.Immune = 70 * 6;
            EndLure();
            return;
        }
        // the eyes pull the head round, the legs follow the eyes
        var wf = W(foot);
        float want = Mathf.RadToDeg(Mathf.Atan2(-(wf.X - pg.X), -(wf.Z - pg.Z)));
        float diff = Mathf.Wrap(want - Player.YawDeg, -180, 180);
        Player.YawDeg += diff * Mathf.Min(1, 0.02f * ft);
        float facing = Mathf.Abs(diff);
        Player.ForceMove = _forceSet = facing < 40 ? Mathf.Clamp((40 - facing) * 0.012f, 0, 0.45f) : 0;
        if (_lureT % 140 < ft && _lureT > 100) Say(Phrases[_phrase++ % Phrases.Length], 4);
        if (DistTo2D(foot) < 0.7f) Consume();
        if (ScpcbD.Core.CmdArgs.All.Contains("--lurelog") && (int)(_lureT / 35) != (int)((_lureT - ft) / 35)) GD.Print($"[031] lure t={_lureT / 70:0.0} player {PlayerLocal:0.00} pod {pod.At:0.00} force {_forceSet:0.00}");
    }

    /// <summary>She is always turned to you.</summary>
    void FaceYou(Pod p) { var d = PlayerLocal - p.At; if (new Vector2(d.X, d.Z).LengthSquared() > 0.04f) p.Figure.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0); }

    /// <summary>Nothing solid between the player and the pod: a ray from the player's chest to the point under the
    /// pod at the same height, and one from the eyes to the pod itself (Sees allows hits near the target, which let
    /// a pod behind a thin wall count as seen).</summary>
    bool Clear(Pod pod)
    {
        var space = Root.GetWorld3D().DirectSpaceState;
        var chest = Player.GlobalPosition + Vector3.Up * 0.2f;
        var podW = W(pod.At);
        bool Blocked(Vector3 a, Vector3 b)
        {
            var d = b - a; float len = d.Length();
            if (len < 0.35f) return false;
            var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(a, a + d / len * (len - 0.3f), 1 | ScpcbD.World.DoorNode.DoorLayer));
            if (hit.Count > 0 && ScpcbD.Core.CmdArgs.All.Contains("--lurelog")) GD.Print($"[031] blocked {a:0.00}->{b:0.00} by {((GodotObject)hit["collider"])} at {(Vector3)hit["position"]:0.00}");
            return hit.Count > 0;
        }
        return !Blocked(chest, new Vector3(podW.X, chest.Y, podW.Z)) && !Blocked(Player.Camera.GlobalPosition, podW + Vector3.Down * 0.5f);
    }

    void EndLure()
    {
        if (_lure != null) { _lure.Figure.Visible = false; _lure.Bulb.Visible = !_lure.Dead; }
        _lure = null;
        if (_forceSet > 0) { Player.ForceMove = 0; _forceSet = 0; }
    }

    void Consume()
    {
        var pod = _lure!;
        EndLure();
        GD.Print("[031] the player was consumed");
        Player.KillAs(DeathKind.Fuse, W(pod.At), "Subject D-9341 was found fused into an SCP-031 growth in Heavy Containment. The mass has been burned; EEG readings taken beforehand suggest the subject remained conscious within it for some time. The subject's last recorded words were \"I knew you'd come.\"");
        pod.Bulb.Visible = true;
    }

    static readonly string[] Phrases =
    {
        "\"It's me. Come here, you're safe now.\"",
        "\"I've been looking everywhere for you. Please. Come home.\"",
        "\"Don't look at the walls. Look at me. Just keep walking.\"",
        "\"You don't have to be afraid any more. I'm right here.\"",
        "\"They told me you were dead. I knew they were lying.\"",
    };

    /// <summary>Distance on the floor plane: a lured NPC's point is the pod's spot at their own feet' height, the pod is
    /// up at the vent (a 3D test never matched, so no NPC was ever taken; user 2026-12-13).</summary>
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    void LureNpcs()
    {
        if (_unitOn) return;
        var space = Root.GetWorld3D().DirectSpaceState;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible) continue;
            var hp = h.GlobalPosition;
            if (h.CompelAt is { } c && _pods.FirstOrDefault(p => !p.Dead && Flat(W(p.At), c) < 0.5f) is { } mine)
            {
                // right under it, or as close as the wall lets them get (the pods open at vent mouths up on the wall:
                // walking at one, an NPC stops at the wall and stood there staring for ever; user 2026-12-13 "allow npcs
                // to die from pods")
                float d2 = new Vector2(hp.X - c.X, hp.Z - c.Z).Length();
                if (PopLog) GD.Print($"[031] {h.Name} at the pod: {d2:0.00} m, held {h.CompelHeld:0}");
                if (d2 < 0.8f || (h.CompelHeld > 70 && d2 < 2.0f)) Absorb(h, mine);
                continue;
            }
            if (h.CompelAt != null) continue;
            foreach (var p in Live)
            {
                var pw = W(p.At);
                if (pw.DistanceTo(hp) > 12) continue;
                var eye = hp + new Vector3(0, 1.1f, 0);
                if (space.IntersectRay(ScpcbD.Core.Ray.Q(eye, pw, 1)).Count > 0) continue;
                h.Compel(new Vector3(pw.X, hp.Y, pw.Z), pw);
                if (PopLog) GD.Print($"[031] {h.Name} is lured toward a pod");
                if (hp.DistanceTo(Player.GlobalPosition) < 12) SayNear(h, $"{h.Name} stops dead, staring up at the vent. \"...Mom?\"", 4);
                break;
            }
        }
    }

    void Absorb(NpcHuman h, Pod p)
    {
        if (PopLog) GD.Print($"[031] {h.Name} absorbed");
        if (h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 14) SayNear(h, $"The growth folds around {h.Name}. The muffled sound inside goes on for a long time.", 5);
        var at = p.At;
        p.Dead = true;
        p.Node.QueueFree();
        _pods.Remove(p);
        h.Release();
        h.Vanish();
        AddPod(at, h.Name);
    }

    // ---------------------------------------------------------------- the flame projector

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "flame031") return false;
        var target = Live.Where(p => DistTo(p.At) < 4.5f && LookAt(p.At) > 0.85f).OrderBy(p => DistTo(p.At)).FirstOrDefault();
        if (target == null && !PlayerInside) return false;   // nothing of 031's out here: another module may want it (068)
        if (!AnnexFlame.Spend(held, (m, t) => Say(m, t))) return true;
        var cam = Player.Camera;
        Burst(L(cam.GlobalPosition - cam.GlobalBasis.Z * 0.6f - cam.GlobalBasis.Y * 0.2f), -cam.GlobalBasis.Z);
        Sound("SFX\\SCP\\294\\burn.ogg", L(cam.GlobalPosition), 8);
        if (target == null) { Say("A roar of flame licks out of the nozzle and dies.", 2); return true; }
        Burn(target);
        return true;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "flame031") return false;
        Say($"A flame projector. Hold it, look at an SCP-031 growth within a few metres and click to burn it. The gauge reads {AnnexFlame.Left(item)} of {AnnexFlame.Uses} bursts.", 5);
        return true;
    }

    void Burn(Pod p)
    {
        if (p == _lure) EndLure();
        p.Dead = true;
        p.Figure.Visible = false;
        Burst(p.At + new Vector3(0, -0.2f, 0), Vector3.Up);
        Sound("SFX\\SCP\\294\\burn.ogg", p.At, 10);
        // what's left: a blackened, shrivelled husk
        foreach (var mi in p.Bulb.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
            mi.MaterialOverride = AnnexMesh.Solid(new Color(0.08f, 0.06f, 0.05f), 1f);
        p.Bulb.Scale = new Vector3(0.6f, 0.5f, 0.6f);
        Say(p.Who != null ? $"The growth shrieks as it burns. For a moment you see {p.Who}'s face in it, then only char." : "The growth shrieks - a sound like a kettle - and shrivels to a black husk.", 4);
        if (PopLog) GD.Print("[031] pod burned");
    }

    /// <summary>SCP-032 nearby: the pod greys, sags and dies.</summary>
    void Wither(Pod p)
    {
        if (p == _lure) EndLure();
        p.Dead = true;
        foreach (var mi in p.Bulb.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
            mi.MaterialOverride = AnnexMesh.Solid(new Color(0.45f, 0.42f, 0.4f), 1f);
        p.Bulb.Scale = new Vector3(0.7f, 0.55f, 0.7f);
        if (DistTo(p.At) < 12) Say("The growth greys and sags, like fruit left in the sun.", 3);
    }

    /// <summary>A short gout of fire: orange billboards streaming along a direction.</summary>
    void Burst(Vector3 local, Vector3 dirWorld)
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, AlbedoTexture = AnnexFire.Tex,
        };
        var ps = new CpuParticles3D
        {
            Position = local, Amount = 40, Lifetime = 0.6f, OneShot = true, Explosiveness = 0.6f, Emitting = true,
            Mesh = new QuadMesh { Size = new Vector2(0.35f, 0.35f), Material = mat }, Direction = Root.GlobalBasis.Inverse() * dirWorld,
            Spread = 12, InitialVelocityMin = 3f, InitialVelocityMax = 5f, Gravity = new Vector3(0, 1.2f, 0),
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.6f, ColorRamp = AnnexFire.Ramp,
        };
        Root.AddChild(ps);
        var l = new OmniLight3D { Position = local, LightColor = new Color(1f, 0.55f, 0.2f), LightEnergy = 2.5f, OmniRange = 6 };
        Root.AddChild(l);
        var t = Root.CreateTween();
        t.TweenProperty(l, "light_energy", 0f, 0.7f);
        t.TweenCallback(Callable.From(() => { l.QueueFree(); }));
        Root.GetTree().CreateTimer(1.5f).Timeout += () => { if (GodotObject.IsInstanceValid(ps)) ps.QueueFree(); };
    }

    public override string Describe() => $"unit {(_unitOn ? "on" : _spool >= 0 ? "spool" : "off")} pods {Live.Count()}/{_pods.Count} lure {(_lure != null ? (int)(_lureT / 70) + "s" : "-")}";

    int _tst; public override int StepTest => 16;
    public override void Test(string arg)
    {
        _tst++;
        if (arg == "far")   // a pod grown in another room, looked at from 5 m: the sac, then (the lure let loose) the figure
        {
            if (_tst == 1) { SetUnit(false); _growT = 0; for (int i = 0; i < 6; i++) { _growT = 0; Grow(1); } }
            var f = _pods.Skip(DuctPods.Length).OrderBy(p => p.At.Y > 3.3f).ThenByDescending(p => W(p.At).DistanceTo(W(new Vector3(0, 0, Depth / 2)))).FirstOrDefault();
            if (f == null) { GD.Print("[cross] 031 far: no pod grew"); return; }
            if (_tst == 2)
            {
                f.Immune = 70 * 7; var w = W(f.At); var space = Root.GetWorld3D().DirectSpaceState;
                var d = Enumerable.Range(0, 8).Select(i => new Vector3(Mathf.Sin(i * Mathf.Pi / 4), 0, Mathf.Cos(i * Mathf.Pi / 4))).OrderByDescending(v => { var h = space.IntersectRay(ScpcbD.Core.Ray.Q(w + Vector3.Down, w + Vector3.Down + v * 6, 1 | ScpcbD.World.DoorNode.DoorLayer)); return h.Count > 0 ? w.DistanceTo((Vector3)h["position"]) : 9; }).First();
                Player.Teleport(w + d * 4 + Vector3.Down * 1.2f, Mathf.Atan2(d.X, d.Z)); Player.PitchDeg = 0;
            }
            GD.Print($"[cross] 031 far {_tst}: {_pods.Count - DuctPods.Length} grown, this one {W(f.At).DistanceTo(W(new Vector3(0, 0, Depth / 2))):0} m off, player {Player.GlobalPosition.DistanceTo(W(f.At)):0.0} m from it, look {LookAt(f.At + new Vector3(0, -0.8f, 0)):0.00} | sac drawn {f.Bulb.IsVisibleInTree()} figure drawn {f.Figure.IsVisibleInTree()}");
            return;
        }
        if (_tst > 1) return;
        switch (arg)
        {
            case "on": SetUnit(true); break;
            case "off": SetUnit(false); break;
            case "grow": _growT = 0; Grow(1); break;
            case "show":   // (pictures) her under the first, a face in the second
                SetUnit(true); _pods[0].Bulb.Visible = false; _pods[0].Figure.Visible = true; { var at = _pods[1].At; _pods[1].Node.QueueFree(); _pods.RemoveAt(1); AddPod(at, "D-0311"); }
                break;
            case "burn": if (Live.FirstOrDefault() is { } p) Burn(p); break;
            case "npc":   // a Class-D a few metres from the first duct pod, to be lured and taken
                if (Live.FirstOrDefault() is { } np)
                {
                    var hd = Human(NpcHuman.Kind.ClassD, new Vector3(np.At.X, 0, np.At.Z - 3.5f), 180, "D-031test");
                    GD.Print($"[031] test npc {hd.Name} placed 3.5 m from the pod at {np.At}");
                    _npcT = 0;
                }
                break;
            case "lure":
                if (Live.FirstOrDefault() is { } q) { _lure = q; _lureT = 0; q.Figure.Visible = true; q.Bulb.Visible = false; }
                break;
        }
    }

    const string DocText = @"Item #: SCP-031

Object Class: Euclid

Special Containment Procedures: The primary SCP-031 instance remains under quarantine at its original site (see attached). The sample held at this facility (designated SCP-031-S) is to be kept in its sealed tank within range of a portable psionic disruption unit at all times. The unit is to be checked at every shift change. A flame projector is to be kept in the lab, fuelled.

Should the disruption unit fail, personnel are not to look at any growth emerging from the lab's ductwork. Growths are to be destroyed by fire.

Description: SCP-031 is a mass of pink, fibrous tissue capable of rapid growth through enclosed spaces such as plumbing and air ducts. Growths produce pods which present a powerful psionic lure: an observer perceives the pod as a person they love - most often a parent, partner or child - who calls them by name and urges them closer.

Subjects who reach a pod are absorbed. Absorbed subjects remain neurologically active within the mass for an undetermined period.

The lure is broken by interrupting line of sight. Blinking has been found sufficient in most cases.";

    const string LogText = @"SAMPLE TRANSPORT LOG - SCP-031-S

Day 1: Sample arrived under disruptor escort. Tank seal intact. Field at 100%.
Day 4: Growth of 2 mm along the inside of the glass. Disruptor tuned up a step.
Day 9: Dr. ███ reports hearing her daughter in the duct junction. Her daughter is in Ohio. Disruptor checked: 97%. She is to be rotated off.
Day 15: Breaker on the unit tripped during the power test. Took 9 seconds to spool back up. In those nine seconds the sample put a tendril through the lid seal. Junction 4-C now off-limits.

IF THE FIELD DROPS: RESET THE BREAKER, HOLD RESTART, DO NOT LOOK UP.";
}

/// <summary>A soft round flame sprite and its colour ramp, shared by fire effects.</summary>
public static class AnnexFire
{
    static ImageTexture? _tex;
    public static ImageTexture Tex
    {
        get
        {
            if (_tex != null) return _tex;
            var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = new Vector2(x - 15.5f, y - 15.5f).Length() / 15.5f;
                    float a = Mathf.Clamp(1 - d, 0, 1);
                    img.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
            return _tex = ImageTexture.CreateFromImage(img);
        }
    }

    public static readonly Gradient Ramp = new()
    {
        Offsets = new[] { 0f, 0.3f, 0.75f, 1f },
        Colors = new[] { new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.55f, 0.1f, 0.9f), new Color(0.6f, 0.15f, 0.05f, 0.5f), new Color(0.1f, 0.1f, 0.1f, 0f) },
    };
}
