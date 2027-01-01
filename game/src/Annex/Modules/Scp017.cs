using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-017 "Shadow Person" (Sam Swicegood). An HCZ white concrete cell with an acrylic cage hung in
/// its centre and arc lamps on every surface, all aimed at the cage; a control room with the lamp
/// board, the generator readout and the spare-lamp crate looks in through a window.
/// The breach is killing the lamps one by one. While enough burn, it stays in its cage; with
/// enough dark it slips out and drifts after you through the shadows, never into a beam. Your
/// shadow on it - standing between a lit lamp and it - is fatal: it leaps and engulfs you. Fit
/// spare lamps from the crate (hold one and click a dead lamp); with the cell lit again the light
/// drives it back into its cage.
/// </summary>
public sealed partial class Scp017 : AnnexModule
{
    public override string Number => "017";
    public override string ObjectClass => "Keter";
    public override string Title => "Shadow Person";
    public override string Zone => "HCZ";
    public override float Width => 14f;
    public override float Depth => 14f;
    public override int EntranceKey => 4; // Keter, Level 4

    const float H = 4.2f;
    const float Wall = 4.5f; // control room z 0..4.5, cell beyond
    static readonly Vector3 Cage = new(0, 1.9f, 9.6f);
    const int Hold = 5; // lamps it takes to keep it in

    sealed class Lamp
    {
        public Vector3 At;
        public bool On = true;
        public SpotLight3D Light = null!;
        public StandardMaterial3D Lens = null!;
        public StandardMaterial3D Dot = null!;
    }
    readonly List<Lamp> _lamps = new();
    Node3D _shadow = null!;
    Vector3 _pos = Cage;          // where it is
    bool _out;
    float _failT = 70 * 30, _shadowT, _engulf = -1, _wobble;
    bool _started;
    // loose in the facility (user request 2026-12-09): out of the cell through an open front door,
    // after anyone alive, moving only through the dark; relighting the cell calls it home
    bool _roam;
    Vector3 _g;                        // its global position while roaming
    readonly AnnexWorld.Walker _walk = new() { Door = Slips, Lifts = true };
    static bool Slips(DoorNode d) => d.IsElevatorDoor == 0;   // under any door but a lift's
    const float DarkMax = 0.06f;       // brighter than this (a lamp's pool) it won't enter
    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;
    Label3D _readout = null!;
    OmniLight3D[] _fill = System.Array.Empty<OmniLight3D>();
    StandardMaterial3D _black = null!;

    public override float? PhotoFov => 50;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.5f, 0, 5.6f), Cage);

    static readonly Vector3[] LampSpots =
    {
        new(-6.75f, 3.4f, 5.2f), new(6.75f, 3.4f, 5.2f), new(-6.75f, 3.4f, 13.75f), new(6.75f, 3.4f, 13.75f),
        new(-6.75f, 0.5f, 9.6f), new(6.75f, 0.5f, 9.6f), new(-2.2f, H - 0.2f, 13.7f), new(2.2f, H - 0.2f, 5.0f),
    };

    public override void Build()
    {
        float hw = Width / 2;
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), white, AnnexKit.Mat("metal3.jpg"), H);
        // the control room behind its window
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, white,
            new AnnexKit.Hole(hw - 4.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 0.2f, 4.6f, 1.0f, 2.3f, true));
        Door(new Vector3(-4.5f, 0, Wall), 0, keycard: 4);
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(1f, 0.97f, 0.92f), 1.3f, 8);
        Kit.Plate("SCP-017\nDO NOT ENTER WITH\nLESS THAN 6 LAMPS LIT", new Vector3(-6.4f, 1.75f, Wall - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Danger); // clear of the cell door's card reader
        Kit.Plate("NEVER STAND BETWEEN\nA LAMP AND THE CAGE", new Vector3(-3.0f, 1.6f, Wall - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Caution);

        // the lamp board: one light per lamp, the generator readout
        Model("console", new Vector3(2.4f, 0, Wall - 0.75f), 0, true);
        _readout = Kit.Readout(new Vector3(5.9f, 1.55f, Wall - WallT / 2 - 0.02f), 180, 1.0f, 0.3f, new Color(0.5f, 1f, 0.5f), 40);
        for (int i = 0; i < LampSpots.Length; i++)
        {
            var dot = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 1f, 0.2f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
            Kit.Sphere(new Vector3(1.75f + i * 0.18f, 1.122f, Wall - 0.5f), 0.022f, dot);
            _lamps.Add(new Lamp { At = LampSpots[i], Dot = dot });
        }
        Kit.Plate("LAMP STATUS", new Vector3(5.9f, 1.92f, Wall - WallT / 2 - 0.004f), 180, 0.45f, AnnexPlates.Style.Steel);
        Kit.Box(new Vector3(2.38f, 1.087f, Wall - 0.5f), new Vector3(1.55f, 0.04f, 0.08f), AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.6f), 1f, false);
        // the crate of spare lamps
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(-5.6f, 0, 1.4f), 0, 0.9f, true);
        for (int i = 0; i < 4; i++) Item("Arc Lamp", "lamp017", new Vector3(-5.92f + i * 0.21f, 0.6f, 1.3f + (i % 2) * 0.2f)); // on the crate lid (0.58 m)
        Kit.Plate("SPARE LAMPS", new Vector3(-hw + 0.006f, 1.7f, 1.4f), 90, 0.45f, AnnexPlates.Style.Steel);
        Doc("Document SCP-017", DocText, new Vector3(3.0f, 0.95f, Wall - 0.85f));
        Doc("Lamp Replacement Procedure", LampDoc, new Vector3(1.7f, 0.95f, Wall - 0.9f));

        // the cage: acrylic box hung on four chains
        var acrylic = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.92f, 0.95f, 0.22f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Kit.Box(Cage, new Vector3(1.6f, 2.0f, 1.6f), acrylic, 1f, true);
        var steel = AnnexMesh.Solid(new Color(0.35f, 0.37f, 0.4f), 0.4f, 0.8f);
        foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
        {
            Kit.Box(Cage + new Vector3(sx * 0.81f, 0, sz * 0.81f), new Vector3(0.05f, 2.06f, 0.05f), steel, 1f, false);
            AnnexMesh.Cyl(Root, Cage + new Vector3(sx * 0.81f, (H - Cage.Y + 1.03f) / 2, sz * 0.81f), 0.012f, H - Cage.Y - 1.03f, steel, null, 6);
        }

        // it: a shape of perfect black that light doesn't touch
        _black = new StandardMaterial3D { AlbedoColor = Colors.Black, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            // drawn before the cage's acrylic, hiding what is behind it: sorted by their middles, one inside the other, it came and went as the view moved (user 2027-01-01)
            RenderPriority = -1, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Always };
        _shadow = new Node3D { Name = "Scp017" };
        Root.AddChild(_shadow);
        AnnexMesh.Inst(AnnexMesh.Lathe(new[] { new Vector2(0.32f, 0), new Vector2(0.27f, 0.6f), new Vector2(0.22f, 1.25f), new Vector2(0.12f, 1.45f), new Vector2(0.14f, 1.62f), new Vector2(0.01f, 1.8f) }, 14), _black, _shadow, new Vector3(0, -0.95f, 0));
        foreach (float sx in new[] { -1f, 1f }) AnnexMesh.Cyl(_shadow, new Vector3(sx * 0.27f, -0.05f, 0), 0.05f, 0.9f, _black, new Vector3(0, 0, sx * 8), 6);
        _shadow.Position = Cage;
        ScpcbD.World.Npcs.NpcHuman.AddThreat(_shadow, true, null, () => _out).Label = "017";

        // the arc lamps
        foreach (var l in _lamps) BuildLamp(l);
        // the glare of eight arc lamps off white concrete: fill light that fades as they die
        _fill = new[] { Kit.Light(new Vector3(-3, H - 0.15f, 9.6f), new Color(1f, 0.98f, 0.95f), 1.6f, 11, false, false), Kit.Light(new Vector3(3, H - 0.15f, 9.6f), new Color(1f, 0.98f, 0.95f), 1.6f, 11, false, false) };
        Loop("SFX\\Ambient\\Zone2\\Ambient7.ogg", new Vector3(0, 2, 10), 10f, -12);
        UpdateBoard();
    }

    void BuildLamp(Lamp l)
    {
        var node = new Node3D { Position = l.At };
        Root.AddChild(node);
        node.Basis = Basis.LookingAt(Cage - l.At, Mathf.Abs((Cage - l.At).Normalized().Y) > 0.95f ? Vector3.Forward : Vector3.Up);
        var housing = AnnexMesh.Solid(new Color(0.22f, 0.22f, 0.24f), 0.5f, 0.6f);
        Kit.Box(Vector3.Zero, new Vector3(0.36f, 0.36f, 0.4f), housing, 1f, false, node);
        l.Lens = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.97f, 0.9f), EmissionEnabled = true, Emission = new Color(1f, 0.97f, 0.9f), EmissionEnergyMultiplier = 3f };
        AnnexMesh.Cyl(node, new Vector3(0, 0, -0.205f), 0.14f, 0.012f, l.Lens, new Vector3(90, 0, 0), 18);
        l.Light = new SpotLight3D { Position = new Vector3(0, 0, -0.25f), LightEnergy = 2.2f, SpotRange = 12, SpotAngle = 24, LightColor = new Color(1f, 0.97f, 0.92f), ShadowEnabled = true };
        node.AddChild(l.Light);
        Click(node, 2.0f, () => Say(l.On ? "An arc lamp, humming, blinding white." : "A dead arc lamp. The bulb is black inside. Hold a spare lamp and click it to fit it.", 4));
    }

    int Lit => _lamps.Count(l => l.On);

    void SetLamp(Lamp l, bool on)
    {
        l.On = on;
        l.Light.Visible = on;
        l.Lens.Emission = on ? new Color(1f, 0.97f, 0.9f) : Colors.Black;
        l.Lens.AlbedoColor = on ? new Color(1f, 0.97f, 0.9f) : new Color(0.1f, 0.1f, 0.1f);
        l.Dot.AlbedoColor = on ? new Color(0.2f, 1f, 0.2f) : new Color(1f, 0.15f, 0.1f);
        UpdateBoard();
    }

    void UpdateBoard()
    {
        foreach (var f in _fill) f.LightEnergy = 1.6f * Lit / LampSpots.Length;
        _readout.Text = $"LAMPS {Lit}/{_lamps.Count}  GEN {(Lit >= Hold ? "OK" : "LOW")}";
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "lamp017" || !PlayerInside) return false;
        var dead = _lamps.Where(l => !l.On).OrderBy(l => DistTo(l.At)).FirstOrDefault();
        if (dead == null || DistTo(dead.At) > 2.4f) { Say("Hold the spare lamp up to a dead arc lamp to fit it.", 4); return true; }
        Sound("SFX\\Interact\\LeverFlip.ogg", dead.At, 6);
        SetLamp(dead, true);
        Inv.RemoveItem(held);
        Say($"You twist the spare into the housing. It catches with a crack and a hum. {Lit} of {_lamps.Count} lamps lit.", 5);
        return true;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "lamp017") return false;
        Say("A spare arc lamp. Hold it and click a dead lamp in the SCP-017 cell to fit it.", 5);
        return true;
    }

    /// <summary>How brightly a point is lit by the lamps that can see it (0 = dark).</summary>
    float LightAt(Vector3 p)
    {
        float sum = 0;
        foreach (var l in _lamps)
        {
            if (!l.On) continue;
            var d = p - l.At;
            var fwd = -l.Light.GlobalBasis.Z;
            var dirW = W(p) - W(l.At);
            if (dirW.Normalized().Dot(fwd) < Mathf.Cos(Mathf.DegToRad(24))) continue;
            sum += 1f / (1 + d.Length() * 0.15f);
        }
        return sum;
    }

    public override void Tick(float ft)
    {
        bool inside = PlayerInside;
        if (inside && !_started) { _started = true; _failT = 70 * 20; }
        _wobble += ft;
        if (PopLog && (_logT -= ft) <= 0) { _logT = 70 * 4; GD.Print($"[017] {Describe()} alone {_alone / 70:0}s local {L(_g):0.0} path {string.Join(" ", _walk.Path.Take(4).Select(q => L(q).ToString("0.0")))} goal {(_drift is { } dw ? $"wander {dw:0}" : AnnexWorld.Nearest(A, _g, 40, AnnexWorld.OutAndAbout(this)) is { } pw ? $"{pw.Npc?.Name ?? "player"} {L(pw.At):0.0} in {A.Modules.Find(m => m.InsideLocal(m.L(pw.At)))?.Number ?? "-"}" : "none")}"); }
        // the breach: lamps die one by one while anyone is around to watch
        if (_started && (_failT -= ft) <= 0)
        {
            _failT = 70 * Rnd(25, 50);
            var on = _lamps.Where(l => l.On).ToList();
            if (on.Count > 0)
            {
                var l = on[Rand(0, on.Count - 1)];
                SetLamp(l, false);
                Sound("SFX\\General\\GlassBreak.ogg", l.At, 12, 0.6f);
                if (inside) Say(Lit < Hold ? "Another lamp blows with a pop. The cage is half in shadow now." : "With a sharp pop, one of the arc lamps goes dark.", 4);
            }
        }
        if (_engulf >= 0) { Engulf(ft); return; }
        if (_ev) return;   // (its event room has it: EventRooms/Hooks.cs)

        // in or out
        if (!_out && Lit < Hold) { _out = true; if (inside) Say("Something in the cage slides through a seam in the acrylic like smoke.", 6); }
        if (_out && !_roam && Lit >= _lamps.Count - 1) { _out = false; _pos = Cage; if (inside) Say("The light floods the cell. The shadow is driven back into its cage.", 6); }
        if (_roam) { Roam(ft); return; }

        var me = PlayerLocal + Vector3.Up * 1.0f;
        if (_out)
        {
            var prey = AnnexWorld.Nearest(A, W(_pos), 40);
            bool hunting = false;
            if (prey is { } pr && !InsideLocal(L(pr.At)) && AnnexWorld.FrontOpen(this))
            {
                hunting = true;
                // its prey is out there: through the control room to the front door
                me = AnnexWorld.DoorInside + Vector3.Up;
                if (new Vector2(_pos.X - me.X, _pos.Z - me.Z).Length() < 0.6f)
                {
                    _roam = true; _g = W(AnnexWorld.DoorOutside); _g.Y = AnnexWorld.Floor(A, _g) + 1f;
                    if (PopLog) GD.Print($"[017] left its cell after {pr.Npc?.Name ?? "the player"}");
                    return;
                }
            }
            // nobody in here with it: out through the control room and under its own front door (user 2026-12-27: "does not path
            // once breached": it kept to the dark side of a beam for good, or waited for a door that nobody opened)
            _alone = Players.All.Any(p => GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && InsideLocal(L(p.GlobalPosition))) || prey is { } near && InsideLocal(L(near.At)) ? 0 : _alone + ft;
            if (_alone > 70 * 6)
            {
                var way = _pos.Z > Wall + 0.1f && new Vector2(_pos.X + 4.5f, _pos.Z - Wall).Length() > 0.35f && !(Mathf.Abs(_pos.X + 4.5f) < 0.4f && _pos.Z < Wall + 0.8f) ? new Vector3(-4.5f, 1, Wall + 0.3f) : _pos.Z > Wall - 0.5f ? new Vector3(-4.5f, 1, Wall - 0.8f) : new Vector3(0, 1, 0.5f);
                _pos = _pos.MoveToward(way, 1.1f * Slowed(LightAt(_pos)) * ft / 70f) with { Y = 1.0f + 0.05f * Mathf.Sin(_wobble * 0.05f) };
                _shadow.Position = _pos + new Vector3(0, -0.05f, 0);
                _black.AlbedoColor = new Color(0, 0, 0, 0.75f + 0.25f * Mathf.Sin(_wobble * 0.11f));
                if (new Vector2(_pos.X, _pos.Z - 0.5f).Length() < 0.15f)
                {
                    _roam = true; _g = W(new Vector3(0, 0, -0.9f)); _g.Y = AnnexWorld.Floor(A, _g) + 1f; _alone = 0; _walk.Path.Clear();
                    if (PopLog) GD.Print($"[017] slipped out under its front door");
                }
                return;
            }
            // drift after the player through the dark, never into a beam
            var to = new Vector3(me.X, 1.0f, me.Z) - _pos;
            float speed = (inside || hunting ? 0.9f : 0.25f) / 70f * ft;
            // of a step toward you or any of eight ways round, the one that best trades darkness for
            // closing in (light counts heavily: it would rather go round a beam than through it)
            var target = new Vector3(me.X, 1.0f, me.Z);
            Vector3 best = _pos; float bestScore = LightAt(_pos) * 2 + _pos.DistanceTo(target) * 0.35f;
            for (int k = -1; k < 8; k++)
            {
                var dir = k < 0 ? (to.Length() > 0.01f ? to.Normalized() : Vector3.Zero) : new Vector3(Mathf.Cos(k * Mathf.Pi / 4), 0, Mathf.Sin(k * Mathf.Pi / 4));
                var cand = _pos + dir * speed;
                float sc = LightAt(cand) * 2 + cand.DistanceTo(target) * 0.35f;
                if (sc < bestScore - 0.0001f) { bestScore = sc; best = cand; }
            }
            _pos = best;
            _pos.X = Mathf.Clamp(_pos.X, -Width / 2 + 0.5f, Width / 2 - 0.5f);
            _pos.Z = Mathf.Clamp(_pos.Z, 0.5f, Depth - 0.5f);
            _pos.Y = 1.0f + 0.05f * Mathf.Sin(_wobble * 0.05f);
            _shadow.Position = _pos + new Vector3(0, -0.05f, 0);
            // in the dark it shows, a little: only shifting enough to notice
            _black.AlbedoColor = new Color(0, 0, 0, 0.75f + 0.25f * Mathf.Sin(_wobble * 0.11f));
            if (inside && Player.KillTimer >= 0 && new Vector2(me.X - _pos.X, me.Z - _pos.Z).Length() < 0.9f) { _engulf = 0; return; }
        }
        else
        {
            _shadow.Position = Cage + new Vector3(0.05f * Mathf.Sin(_wobble * 0.013f), 0, 0.05f * Mathf.Cos(_wobble * 0.017f));
            _black.AlbedoColor = Colors.Black;
        }

        // the shadow rule: you between a lit lamp and it
        if (inside && Player.KillTimer >= 0 && PlayerLocal.Z > Wall)
        {
            bool cast = false;
            var it = _out ? _pos : Cage;
            foreach (var l in _lamps)
            {
                if (!l.On) continue;
                var seg = it - l.At;
                float t = (me - l.At).Dot(seg) / seg.LengthSquared();
                if (t <= 0.05f || t >= 0.95f) continue;
                if ((l.At + seg * t).DistanceTo(me) < 0.4f) { cast = true; break; }
            }
            _shadowT = cast ? _shadowT + ft : 0;
            if (_shadowT > 18) _engulf = 0;
        }
    }

    System.Func<AnnexWorld.Prey, bool>? _about; float _logT, _alone, _slip, _stuckT, _astray; Vector3 _slipDir, _stuckAt; Vector3? _drift; int _slips;
    static float Slowed(float light) => light < DarkMax ? 1 : Mathf.Lerp(0.8f, 0.45f, Mathf.Clamp(light / 0.8f, 0, 1));
    Vector3? Somewhere() => AnnexWorld.Somewhere(A, _g + Vector3.Down, Slips);

    /// <summary>Out in the facility: after the nearest living thing along the corridors, under the doors, slower
    /// where it is lit; anyone it reaches is gone. With the cell relit it makes its way home.</summary>
    void Roam(float ft)
    {
        float dt = ft / 70f;
        bool home = Lit >= _lamps.Count - 1;
        Vector3 goal; AnnexWorld.Prey? prey = null;
        if (home) goal = W(AnnexWorld.DoorOutside);
        else
        {
            prey = AnnexWorld.Nearest(A, _g, 40, _about ??= AnnexWorld.OutAndAbout(this));
            if (_walk.NoWay && prey != null && _astray <= 0) _astray = 70 * 12;
            // no one near, or no way to them: off along the corridors to somewhere else
            if (prey == null || (_astray -= ft) > 0)
            {
                prey = null;
                if (_drift is not { } dr || new Vector2(dr.X - _g.X, dr.Z - _g.Z).Length() < 1.2f) _drift = Somewhere();
                goal = _drift ?? _g;
            }
            else { goal = prey.Value.At; _drift = null; }
        }
        // the lamps of the corridors only slow it (nearly all of the facility is lit: kept to the dark it never got anywhere);
        // it won't go into ultraviolet light at all
        bool NoUv(Vector3 p) => AnnexUvLamp.On(p + Vector3.Up * 0.5f) <= 0.05f && !(AnnexWorld.UvAt is { } uv && uv.DistanceTo(p) < 2.5f);
        var feet = _g + Vector3.Down;
        float pace = 1.1f * dt * Slowed(AnnexWorld.LightAt(A, _g + Vector3.Down * 0.5f));
        float held = Recontainment.Held("017", _g); pace *= held;
        Vector3 next;
        if (_slip > 0)
        {
            // under a shut door: flat on the floor, straight through to the other side
            _slip -= ft * held;
            next = feet + _slipDir * 0.7f * dt * held; next.Y = feet.Y;
        }
        else
        {
            next = _walk.Advance(A, feet, goal, pace, ft, NoUv);
            if (new Vector2(next.X - feet.X, next.Z - feet.Z).Length() < pace * 0.3f && _walk.Path.Count > 0)
            {
                var d = (_walk.Path[0] - feet) with { Y = 0 };
                if (d.LengthSquared() > 0.01f && NoUv(feet + d.Normalized()))
                {
                    d = d.Normalized();
                    var hit = Root.GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(feet + Vector3.Up * 0.3f, feet + Vector3.Up * 0.3f + d * 0.7f, DoorNode.DoorLayer));
                    if (hit.Count > 0)
                    {
                        // straight through its leaf, not along the slant it came by
                        var n = (Vector3)hit["normal"] with { Y = 0 }; if (n.LengthSquared() > 0.01f) d = -n.Normalized();
                        _slip = 70 * 1.4f / 0.7f; _slipDir = d; _slips++;
                        if (PopLog) GD.Print($"[017] slips under a door at {_g:0.0}");
                    }
                }
            }
        }
        _shadow.Scale = _shadow.Scale.Lerp(_slip > 0 ? new Vector3(1.25f, 0.06f, 1.25f) : Vector3.One, Mathf.Min(1, 0.12f * ft));
        _g = next + Vector3.Up;
        // held up for a while (a rail, someone behind a wall it can't get round): somewhere else first, then back to the hunt
        if ((_stuckT += ft) > 70 * 5)
        {
            if (_g.DistanceTo(_stuckAt) < 0.6f) { _drift = Somewhere(); _astray = 70 * 15; _walk.Path.Clear(); if (PopLog) GD.Print($"[017] held up at {_g:0.0}: off to {_drift:0.0}"); }
            _stuckT = 0; _stuckAt = _g;
        }
        _shadow.GlobalPosition = _g + new Vector3(0, 0.05f * Mathf.Sin(_wobble * 0.05f) - 0.05f - 0.9f * (1 - _shadow.Scale.Y), 0);
        _black.AlbedoColor = new Color(0, 0, 0, 0.75f + 0.25f * Mathf.Sin(_wobble * 0.11f));
        if (home)
        {
            if (_g.DistanceTo(W(AnnexWorld.DoorOutside) + Vector3.Up) < 0.8f)
            {
                _roam = false; _out = false; _pos = Cage; _slip = 0; _shadow.Scale = Vector3.One; _walk.Path.Clear();
                if (PopLog) GD.Print("[017] went back to its cage");
            }
            return;
        }
        if (prey is not { } pr || held <= 0) return;
        if (new Vector2(pr.At.X - _g.X, pr.At.Z - _g.Z).Length() > 0.8f) return;
        if (pr.Npc is { } h)
        {
            Sfx.Play3D(h, "SFX\\Room\\035Chamber\\TentacleAttack1.ogg", 8, 0.8f);
            if (PopLog) GD.Print($"[017] engulfed {h.Name}");
            h.Vanish();
        }
        else if (Player.KillTimer >= 0) _engulf = 0;
    }

    void Engulf(float ft)
    {
        if (_engulf == 0) { Sound("SFX\\Room\\035Chamber\\TentacleAttack1.ogg", PlayerLocal + Vector3.Up, 8); Say("Your shadow falls across it. It moves.", 3); }
        _engulf += ft;
        _shadow.Position = _shadow.Position.Lerp(PlayerLocal + Vector3.Up * 0.9f, 0.2f);
        A.Ui.Tint(new Color(0, 0, 0, Mathf.Clamp(_engulf / 60f, 0, 1)));
        if (_engulf > 70 && Player.KillTimer >= 0)
            Player.KillAs(DeathKind.Engulf, null, _roam ? "Subject D-9341: listed as missing. Last seen on camera in an unlit corridor of Heavy Containment; the camera's next frame shows an empty corridor.\n\nSCP-017 was not in its cell at the time." : "Subject D-9341: listed as missing after an incident in the SCP-017 containment cell. No trace of the subject was recovered.\n\nCamera footage shows the subject's shadow falling across SCP-017. The next frame shows an empty room.");
    }

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => !_out && _lamps.Count > 0;
    public override bool ForceBreach()
    {
        if (!CanBreach) return false;
        _started = true;
        foreach (var l in _lamps.Where(l => l.On).ToList()) { if (Lit < Hold) break; SetLamp(l, false); }
        return true;
    }
    public override string Describe() => _roam ? $"ROAMING at {_g.ToString("0.0")} slips {_slips} light {AnnexWorld.LightAt(A, _g):0.00}" : Describe0();
    string Describe0() => $"lamps {Lit}/{_lamps.Count} {(_out ? "OUT at " + _pos.ToString("0.0") : "caged")} light@it {LightAt(_out ? _pos : Cage):0.0}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "dark": foreach (var l in _lamps.Take(4)) SetLamp(l, false); break;
            case "relight": foreach (var l in _lamps) SetLamp(l, true); break;
            case "loose": foreach (var l in _lamps) SetLamp(l, false); _out = true; if (Entrance != null) { Entrance.Locked = false; Entrance.Open = true; } break;
            case "breach": ForceBreach(); break;   // as a real breach: its doors stay shut
            case "shadow": Player.Teleport(W((LampSpots[4] + Cage) / 2 - Vector3.Up * 0.9f), 0); break;
            case "lamp": Item("Arc Lamp", "lamp017", PlayerLocal + new Vector3(0, 0.3f, 0)); break;
        }
    }

    const string DocText = @"Item #: SCP-017

Object Class: Keter

Special Containment Procedures: SCP-017 is kept in a 6 m x 6 m x 6 m concrete cell, inside an acrylic cage hung at its centre, under arc lamps fitted on every surface and aimed at the cage so that it is lit from all sides at all times. No object may be placed so as to cast a shadow on SCP-017. Personnel may enter the cell only when at least six lamps are lit, and must never stand between a lamp and the cage.

Description: SCP-017 is a humanoid figure about 1.4 m tall, entirely black, whose surface reflects no light at all. It does not appear to move while under direct light.

Any object or person whose shadow falls across SCP-017 is engulfed by it within a fraction of a second, and disappears without any trace. Losing direct lighting allows SCP-017 to move freely; it seeks out darkness and anything in it.

Incident 017-1: A power failure left the cell unlit for 3.2 seconds. Agent ████ was not recovered.";

    const string LampDoc = @"ARC LAMP REPLACEMENT - SCP-017 CELL

1. Check the LAMP STATUS board. Green: lit. Red: dead.
2. If six or more are lit, you may enter. Fewer: DO NOT ENTER. Call for an emergency lighting team.
3. Take a spare lamp from the crate. Keep to the walls. Keep your shadow OFF the cage.
   Look at the floor: if your shadow points toward the cage, MOVE.
4. Hold the spare up to the dead lamp. It seats itself.
5. Leave the way you came.

If it is out of the cage: stay in the light. It will not cross a beam. Relight the cell and it goes back.";
}
