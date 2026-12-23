using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-103 "Rhys' Head/Mara's Heart" (Spade103, rewritten by tunedtoadeadchannel, then fairydoctor and BitOddInnit, then
/// AstersQuill). User-approved card 2026-12-22. An LCZ Level 2 clean room: Dr. Ewan Mara in a coma, a rift where his stomach
/// was, on life support that the breach has left on a battery; Dr. Rhys' camera, desk, four test logs and one never handed in,
/// and Rhys' shoes beside the bed. Batteries and IV bags keep it steady. While it's steady, something let go over the bed is
/// gone for good, and each makes it grow. Let either run out and it opens past him, draws in what's loose, then people, and
/// slowly takes the room as far as its door.
/// </summary>
public sealed class Scp103 : AnnexModule
{
    public override string Number => "103";
    public override string Title => "Rhys' Head/Mara's Heart";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 12f;
    public override int EntranceKey => 2;

    const float H = 3.1f, FrontStop = 1.6f;
    static readonly Vector3 BedAt = new(0, 0, 10.75f);
    static readonly Vector3 Head = BedAt + new Vector3(0, 0.68f, 0.78f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    float _power = 0.45f, _feed = 0.6f, _spread = 0.65f, _open;   // _open: 0 inside him .. 1 a metre and a half across .. up to 2: the whole room
    bool _started; float _warnT, _beepT;
    AnnexFigure _patient = null!;
    Node3D _support = null!, _rift = null!, _ball = null!, _front = null!, _rim = null!;
    Label3D _panel = null!, _mon = null!;
    Vector3 _mouth;                          // the rift, over his abdomen
    AudioStreamPlayer3D? _hum;
    readonly List<(ItemNode it, float t)> _sink = new();

    public override (Vector3 eye, Vector3 at) Photo => (BedAt + new Vector3(-1.5f, 0, -1.7f), BedAt + new Vector3(0.0f, 0.82f, 0.35f));
    public override float? PhotoFov => 42;

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.6f), new Color(0.95f, 0.98f, 1f), 0.8f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 9.6f), new Color(0.92f, 0.97f, 1f), 1.2f, 8);
        // the bed-head wall, the bed, his support
        Model("bed", BedAt, 0, true);
        Model("headwall041", new Vector3(0, 0, Depth - 0.001f), 0);
        _support = Model("support103", BedAt + new Vector3(-1.1f, 0, 0.35f), 12, true);
        var mon = Model("monitor041", BedAt + new Vector3(1.0f, 0, 0.5f), -15, true);
        if (_support.FindChild("Panel", true, false) is Node3D pn) { var p = Root.ToLocal(pn.GlobalPosition); _panel = Kit.Readout(p + new Vector3(-0.004f, 0, -0.018f), 180 + 12, 0.4f, 0.26f, new Color(1f, 0.7f, 0.25f), 30); }
        if (mon.FindChild("Screen", true, false) is Node3D sc) { var p = Root.ToLocal(sc.GlobalPosition); _mon = Kit.Readout(p, 180 - 15, 0.3f, 0.2f, new Color(0.45f, 1f, 0.6f), 26); }
        Click(_support, 1.8f, Service, () => _open < 1);

        _patient = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, AnnexMesh.AssetPath("patient041.png"));
        _patient.RotationDegrees = new Vector3(90, 0, 0);
        Root.AddChild(_patient);
        _patient.ArmsDown(); _patient.Nod(12); _patient.Breathe = 0.004f;
        var hb = Root.ToLocal(_patient.BoneWorld("_head", "head"));
        _patient.Position += Head + new Vector3(0, -0.02f, 0) - hb;
        var spine = Root.ToLocal(_patient.BoneWorld("spine", "spine1", "spine2"));
        // blanket to the waist, and a surgical drape over the abdomen with a round opening
        var cloth = AnnexKit.Mat("cloth.jpg"); float top = BedAt.Z - 0.15f, foot = BedAt.Z - 1f;
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.9f, 0.24f, top - foot + 0.1f), 0.075f, 8, 1.5f), cloth, Root, new Vector3(0, 0.675f, (top + foot) / 2 - 0.05f));
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.44f, 0.2f, 0.34f), 0.09f, 8, 1.5f), cloth, Root, new Vector3(0, 0.755f, foot + 0.1f));       // his feet
        foreach (int s in new[] { -1, 1 }) AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.19f, 0.13f, 0.72f), 0.06f, 8, 1.5f), cloth, Root, new Vector3(s * 0.12f, 0.745f, foot + 0.5f));   // and his legs, under it
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.88f, 0.045f, 0.18f), 0.02f), AnnexMesh.Solid(new Color(0.88f, 0.88f, 0.85f), 0.92f), Root, new Vector3(0, 0.8f, top - 0.085f));
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 0.47f, 0.52f, (top + foot) / 2), new Vector3(0.02f, 0.26f, top - foot - 0.02f), cloth, 1.5f, false);
        _mouth = new Vector3(0, 0.845f, top + 0.13f);
        var drape = AnnexMesh.Solid(new Color(0.3f, 0.5f, 0.52f), 0.95f);
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.56f, 0.03f, 0.38f), 0.012f), drape, Root, _mouth + new Vector3(0, -0.018f, 0));
        foreach (int s in new[] { -1, 1 }) Kit.Box(_mouth + new Vector3(s * 0.285f, -0.13f, 0), new Vector3(0.014f, 0.23f, 0.36f), drape, 1f, false);
        AnnexMesh.Torus(Root, _mouth + new Vector3(0, 0.004f, 0), 0.125f, 0.012f, drape);
        // the rift: flat black in the opening, a thin cold edge; later a ball, later a front across the room
        var black = new StandardMaterial3D { AlbedoColor = new Color(0.004f, 0.003f, 0.008f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var edge = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.2f, 0.5f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _rift = new Node3D { Position = _mouth + new Vector3(0, 0.006f, 0) }; Root.AddChild(_rift);
        AnnexMesh.Cyl(_rift, Vector3.Zero, 0.118f, 0.005f, black, null, 40);
        AnnexMesh.Torus(_rift, Vector3.Zero, 0.117f, 0.003f, edge);
        _ball = new Node3D { Position = _mouth, Visible = false }; Root.AddChild(_ball);
        AnnexMesh.BallHi(_ball, Vector3.Zero, 1f, black);
        _rim = new Node3D(); _ball.AddChild(_rim);
        AnnexMesh.Torus(_rim, Vector3.Zero, 1.015f, 0.012f, edge);
        _front = new Node3D { Visible = false, Position = new Vector3(0, 0, BedAt.Z - 2) }; Root.AddChild(_front);
        AnnexMesh.Box(_front, new Vector3(0, H / 2, 0.5f), new Vector3(Width - 0.012f, H - 0.012f, 1f), black);
        // the lines: feed to his arm, leads to the monitor, a mains lead that goes nowhere (pulled from the wall)
        Vector3 At(Node3D m, string n) => m.FindChild(n, true, false) is Node3D q ? Root.ToLocal(q.GlobalPosition) : Root.ToLocal(m.GlobalPosition) + Vector3.Up;
        var clear = AnnexMesh.Solid(new Color(0.82f, 0.9f, 0.92f), 0.35f); var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.6f);
        var arm = Root.ToLocal(_patient.BoneWorld("r_hand", "hand.r")); var bag = At(_support, "Bag") + new Vector3(0, -0.12f, 0);
        AnnexMesh.Tube(Root, new[] { bag, bag + new Vector3(0.05f, -0.4f, 0), new Vector3(-0.56f, 0.72f, arm.Z + 0.08f), arm + new Vector3(0, 0.03f, 0.06f) }, _ => 0.0026f, clear, 40, 6);
        var lead = At(mon, "Leads");
        for (int i = 0; i < 3; i++) AnnexMesh.Tube(Root, new[] { lead, lead + new Vector3(-0.1f, -0.4f, -0.1f), new Vector3(0.48f, 0.66f, spine.Z + 0.2f + i * 0.02f), spine + new Vector3(-0.06f + i * 0.06f, 0.1f, 0.24f) }, _ => 0.0022f, dark, 24, 5);
        AnnexMesh.Tube(Root, new[] { BedAt + new Vector3(-1.2f, 0.3f, 0.6f), BedAt + new Vector3(-1.5f, 0.02f, 0.5f), BedAt + new Vector3(-1.9f, 0.01f, 0.1f), BedAt + new Vector3(-2.2f, 0.01f, 0.35f) }, _ => 0.005f, dark, 30, 6);
        AnnexMesh.Box(Root, BedAt + new Vector3(-2.23f, 0.02f, 0.37f), new Vector3(0.05f, 0.035f, 0.045f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.5f));
        // his shoes, side by side, as if to be put on again
        Model("shoes103", BedAt + new Vector3(0.75f, 0.002f, -0.55f), 90);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", BedAt + new Vector3(0.95f, 0, -0.95f), 215, 1f, true);
        // the camera on its tripod, looking at the bed
        Model("tripod093", new Vector3(-1.9f, 0, 7.6f), 180 - 35, true);
        // Rhys' desk against the left wall: the logs, the notes, the computer with a test never handed in
        Model("desk", new Vector3(hw - 0.55f, 0, 6.6f), 90, true);
        Kit.Box(new Vector3(hw - 0.40f, 0.785f, 6.95f), new Vector3(0.2f, 0.02f, 0.24f), AnnexModels12.Dark, 1f, false);
        Kit.Readout(new Vector3(hw - 0.4465f, 0.98f, 6.95f), -90, 0.42f, 0.3f, new Color(0.7f, 0.85f, 1f), 24).Text = "SCP-103  TEST #5\nNOT SUBMITTED\n\nOUTCOME:\n_";
        Doc("SCP-103 Tests #1 and #2", Tests12, new Vector3(hw - 0.62f, 0.79f, 6.5f));
        Doc("SCP-103 Tests #3 and #4", Tests34, new Vector3(hw - 0.62f, 0.79f, 6.22f));
        Doc("SCP-103 Test #5 (unsubmitted)", Test5, new Vector3(hw - 0.6f, 0.79f, 6.8f));
        // the ward end: a curtain drawn back on its rail, the scrub sink, a trolley of dressings, a second chair by the desk
        Model("curtain103", new Vector3(-1.5f, 0, 8.55f), 0);
        Model("sink103", new Vector3(-hw + 0.001f, 0, 7.2f), -90); Kit.Volume(new Vector3(-hw + 0.24f, 0.75f, 7.2f), new Vector3(0.46f, 0.3f, 0.7f));
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 6.7f), -100, 1f, true);
        Model("shelf109", new Vector3(hw - 0.24f, 0, 3.9f), 90, true);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 1.55f, 0.004f, BedAt.Z - 0.1f), new Vector3(0.05f, 0.005f, 3.0f), AnnexMesh.Solid(new Color(0.2f, 0.42f, 0.44f), 0.95f), 1f, false);
        Kit.Box(new Vector3(0, 0.004f, BedAt.Z - 1.6f), new Vector3(3.05f, 0.0052f, 0.05f), AnnexMesh.Solid(new Color(0.2f, 0.42f, 0.44f), 0.95f), 1f, false);
        // the near end: the paperwork and the spares
        Model("cabinet041", new Vector3(-hw + 0.4f, 0, 3.4f), 90, true);
        Model("desk", new Vector3(-hw + 1.2f, 0, 1.0f), 180, true);
        Doc("Document SCP-103", DocText, new Vector3(-hw + 1.0f, 0.79f, 1.05f));
        Item("Intravenous Feed Bag", "ivbag103", new Vector3(-hw + 1.55f, 0.79f, 1.0f)); Item("Intravenous Feed Bag", "ivbag103", new Vector3(hw - 0.5f, 0.02f, 3.0f));
        Item("Support Unit Battery", "batt103", new Vector3(hw - 0.7f, 0.02f, 2.6f)); Item("Support Unit Battery", "batt103", new Vector3(hw - 0.45f, 0.02f, 2.25f));
        Kit.Plate("SUPPORT UNIT\nFEED AND BATTERY: CHECK HOURLY", new Vector3(-1.9f, 1.75f, Depth - 0.004f), 180, 0.7f, AnnexPlates.Style.Caution);
        Kit.Plate("SCP-103-1 IS NOT TO DIE", new Vector3(2.3f, 1.75f, Depth - 0.004f), 180, 0.7f, AnnexPlates.Style.White);
        _hum = Loop(AnnexMesh.AssetPath("rift103.wav"), _mouth, 9, -40);
        Inventory.Dropped += OnDropped;
        Readouts();
        NpcHuman.AddThreat(_ball, true, null, () => _open > 0.05f).Label = "103";
    }

    // ---------------------------------------------------------------- keeping it steady

    void Service()
    {
        var bag = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == "ivbag103"); var bat = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == "batt103");
        // whichever it's shorter of
        bool feedFirst = _feed < _power;
        var use = feedFirst ? bag ?? bat : bat ?? bag;
        if (use == bag && bag != null && _feed > 0.85f) use = bat; if (use == bat && bat != null && _power > 0.85f) use = _feed <= 0.85f ? bag : null;
        if (use == null) { Say($"Battery {_power * 100:0}%, feed {_feed * 100:0}%.{(bag == null && bat == null ? " It needs a battery for the unit, or a fresh IV bag." : " It doesn't need anything yet.")}", 5); return; }
        if (use == bag) { _feed = 1; Say("You hang the fresh bag and open the line. He goes on breathing.", 4); }
        else { _power = 1; Say("You slide the new battery home. The unit's fan picks up again.", 4); }
        Inv.RemoveItem(use);
        Sound("SFX\\Interact\\LeverFlip.ogg", Root.ToLocal(_support.GlobalPosition) + Vector3.Up, 6, 0.5f);
        Readouts();
        if (Log) GD.Print($"[103] serviced: power {_power:0.00} feed {_feed:0.00}");
    }

    static string Stage(float s) => s < 0.3f ? "SMALL INTESTINE" : s < 0.6f ? "LARGE INTESTINE" : $"{s * 100:0}% OF ABDOMEN";

    void Readouts()
    {
        if (_panel != null) _panel.Text = $"LIFE SUPPORT\nMAINS  -- LOST --\nBATTERY {_power * 100,3:0}%\nFEED    {_feed * 100,3:0}%" + (_power <= 0 ? "\nNO POWER" : _feed <= 0 ? "\nLINE EMPTY" : "");
        if (_mon != null) _mon.Text = _open >= 1 ? "-" : $"SCP-103-1  HR {(_open > 0 ? 118 : 58)}\nSCP-103 EXTENT\n{(_open > 0 ? "OUTSIDE SUBJECT" : Stage(_spread))}";
    }

    // ---------------------------------------------------------------- letting things go

    void OnDropped(ItemNode it)
    {
        if (_open >= 1 || !GodotObject.IsInstanceValid(it)) return;
        var l = PlayerLocal;
        if (new Vector2(l.X - _mouth.X, l.Z - _mouth.Z).Length() > 1.9f || !LookAt(W(_mouth), 30)) return;
        _sink.Add((it, 0)); it.Flying = true; it.GlobalPosition = W(_mouth + Vector3.Up * 0.45f);
    }

    bool LookAt(Vector3 g, float deg) { var c = Player.Camera; return Mathf.RadToDeg((-c.GlobalBasis.Z).AngleTo((g - c.GlobalPosition).Normalized())) < deg; }

    void Sinks(float dt)
    {
        for (int i = _sink.Count - 1; i >= 0; i--)
        {
            var (it, t) = _sink[i]; t += dt;
            if (!GodotObject.IsInstanceValid(it) || it.Data.Picked) { if (GodotObject.IsInstanceValid(it)) it.Flying = false; _sink.RemoveAt(i); continue; }
            it.GlobalPosition = W(_mouth + Vector3.Up * (0.45f * (1 - t / 1.2f)));
            if (t < 1.2f) { _sink[i] = (it, t); continue; }
            _sink.RemoveAt(i);
            string name = it.Data.Name;
            AnnexVoid.RemoveItem(A, it);
            _spread = Mathf.Min(1, _spread + 0.055f);
            Sound(AnnexMesh.AssetPath("void123.wav"), _mouth, 7, 0.4f);
            SayNear(W(_mouth), _spread >= 0.98f ? $"The {name} goes down into the dark without a sound. The edge of it is at the edge of him now." : $"You let go, and the {name} goes down into the dark without a sound. The monitor's figure climbs.", 5);
            Readouts();
            if (Log) GD.Print($"[103] took {name}, spread {_spread:0.00}");
        }
    }

    // ---------------------------------------------------------------- the rift

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        if (Annex.PhotoMode) return;
        if (!_started) { if (PlayerInside) { _started = true; } else return; }
        Sinks(dt);
        float p0 = _power, f0 = _feed;
        if (_open < 1)
        {
            _power = Mathf.Max(0, _power - dt / 720); _feed = Mathf.Max(0, _feed - dt / 900);   // 12 and 15 minutes from full
            if (p0 > 0 && _power <= 0) SayNear(_support, "The support unit's fan runs down and stops.", 5);
            if (f0 > 0 && _feed <= 0) SayNear(_support, "The last of the feed runs down the line.", 5);
        }
        bool steady = _power > 0 && _feed > 0;
        if (_open < 1)
        {
            if (!steady || _spread >= 1) { _spread = Mathf.Min(1, _spread + dt / 200); if (_spread >= 1 && !steady || _spread >= 1 && _open <= 0 && _sinkOver > 0) Grow(dt / 45); }
            else if (_open > 0) _open = Mathf.Max(0, _open - dt / 12);
            if (_spread >= 1 && steady) { _sinkOver += dt; if (_sinkOver > 3) Grow(dt / 45 + dt / 12); } else _sinkOver = 0;
        }
        else if (_open < 2) Grow(dt / 170);
        if (Engine.GetPhysicsFrames() % 35 == 0) Readouts();
        if (_open <= 0 && _power < 0.15f && _power > 0 && (_beepT -= dt) <= 0) { _beepT = 2.5f; Sound("SFX\\General\\Beep.ogg", Root.ToLocal(_support.GlobalPosition) + Vector3.Up, 9, 0.5f); }
        Show();
        if (_open > 0) Pull(dt);
    }
    float _sinkOver;

    void Grow(float d)
    {
        float was = _open; _open = Mathf.Min(2, _open + d);
        if (was <= 0) { SayNear(W(_mouth), "The dark comes up over the edge of the drape. It isn't inside him any more.", 6); Sound(AnnexMesh.AssetPath("collapse123.wav"), _mouth, 16, 0.5f); if (Log) GD.Print("[103] open"); }
        if (was < 1 && _open >= 1) { SayNear(W(_mouth), "The bed is gone, and the machines, and Dr. Mara. It doesn't stop there.", 6); if (Log) GD.Print("[103] past the bed"); }
        if (was < 2 && _open >= 2) { SayNear(W(new Vector3(0, 1, 0.5f)), "It has stopped at the door. As far as you can see into SCP-103's room, there's nothing to see.", 6); if (Log) GD.Print("[103] at the door"); }
    }

    /// <summary>How far the black reaches from the back wall once it has the bed (its front's z).</summary>
    float FrontZ => Mathf.Lerp(BedAt.Z - 1.6f, FrontStop, Mathf.Clamp(_open - 1, 0, 1));

    void Show()
    {
        _rift.Scale = new Vector3(0.45f + _spread * 0.55f, 1, 0.45f + _spread * 0.55f);
        bool ball = _open > 0;
        _ball.Visible = ball;
        if (ball) { float r = _open < 1 ? 0.12f + _open * 1.35f : 1.47f + Mathf.Min(0.5f, (_open - 1) * 6); _ball.Scale = Vector3.One * r; _rim.RotateObjectLocal(new Vector3(0.6f, 1, 0.2f).Normalized(), 0.01f); }
        _front.Visible = _open >= 1;
        if (_open >= 1)
        {
            float z = FrontZ; _front.Position = new Vector3(0, 0, z); _front.Scale = new Vector3(1, 1, Mathf.Max(0.05f, Depth - 0.01f - z));
            _patient.Visible = false;
        }
        if (_hum != null) _hum.VolumeDb = _open > 0 ? -4 : -26 + _spread * 6;
    }

    bool InDark(Vector3 l) => _open >= 1 ? l.Z > FrontZ - 0.05f : l.DistanceTo(_mouth) < 0.12f + _open * 1.35f;

    void Pull(float dt)
    {
        float reach = _open < 1 ? 2f + _open * 5 : 12;
        var to = _open >= 1 ? (Vector3?)null : _mouth;
        Vector3 Toward(Vector3 l) => to is { } m ? m : l with { Z = l.Z + 5 };
        foreach (var it in Inv.WorldItems.ToList())
        {
            if (!GodotObject.IsInstanceValid(it) || it.Data.Picked) continue;
            var l = L(it.GlobalPosition); if (!InsideLocal(l, 0.1f)) continue;
            if (InDark(l)) { AnnexVoid.RemoveItem(A, it); if (Log) GD.Print($"[103] drew in {it.Data.Name}"); continue; }
            if (l.DistanceTo(Toward(l)) > reach && _open < 1) continue;
            var n = l + (Toward(l) - l).Normalized() * dt * (0.25f + _open * 0.5f);
            it.GlobalPosition = W(n);
        }
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || !h.Visible) continue;
            var l = L(h.GlobalPosition); if (!InsideLocal(l, 0)) continue;
            if (InDark(l) || _open < 1 && new Vector2(l.X - _mouth.X, l.Z - _mouth.Z).Length() < 0.12f + _open * 1.35f)
            { SayNear(h, $"{h.DisplayName} goes backwards into the dark, one hand out, and there's nobody there.", 5); if (!h.IsDead) h.Hurt(500); h.Visible = false; h.CollisionLayer = 0; if (Log) GD.Print($"[103] took {h.Name}"); continue; }
            if (_open > 0.3f && l.DistanceTo(Toward(l)) < reach) { var d = (Toward(l) - l) with { Y = 0 }; h.GlobalPosition += W(d.Normalized()) * dt * 0.35f - W(Vector3.Zero) * dt * 0.35f; h.Fear = Mathf.Max(h.Fear, 80); }
        }
        foreach (var m in AnnexVoid.Monsters(A).ToList()) { var l = L(m.GlobalPosition); if (m.Visible && InsideLocal(l, 0) && InDark(l)) { AnnexVoid.Take(m, 240); if (Log) GD.Print($"[103] took {m.Name}"); } }
    }

    public override void PlayerTick(float ft)
    {
        if (_open <= 0 || Player.KillTimer < 0 || !PlayerInside) return;
        var l = PlayerLocal; float dt = ft / 70f;
        if (InDark(l) || _open < 1 && new Vector2(l.X - _mouth.X, l.Z - _mouth.Z).Length() < 0.12f + _open * 1.35f)
        {
            Player.KillAs(DeathKind.Vanish, null, "Subject D-9341: missing. SCP-103 was found to occupy the whole of its containment room. The doorway has been bricked up on the orders of the Department of Extradimensional Studies.");
            return;
        }
        // the pull: a steady hand in the back, never faster than walking away
        if (_open > 0.3f && (_open >= 1 || l.DistanceTo(_mouth) < 2 + _open * 5))
        {
            var d = (_open >= 1 ? new Vector3(0, 0, 1) : (_mouth - l) with { Y = 0 }).Normalized();
            var step = (W(d) - W(Vector3.Zero)) * dt * (0.35f + 0.25f * Mathf.Min(1, _open));
            Player.MoveAndCollide(step);
            Player.CameraShake = Mathf.Max(Player.CameraShake, 0.25f);
        }
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName is not ("ivbag103" or "batt103")) return false;
        Inv.SelectedItem = null;
        if (PlayerInside && new Vector2(PlayerLocal.X - Root.ToLocal(_support.GlobalPosition).X, PlayerLocal.Z - Root.ToLocal(_support.GlobalPosition).Z).Length() < 2 && _open < 1) Service();
        else Say(item.Data.TempName == "ivbag103" ? "A bag of nutrient feed, for the support unit beside SCP-103-1." : "A heavy battery, for the support unit beside SCP-103-1.", 4);
        return true;
    }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex103.s"] = FormattableString.Invariant($"{(_started ? 1 : 0)};{_power:0.000};{_feed:0.000};{_spread:0.000};{_open:0.000}");
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex103.s", out var s)) return;
        var p = s.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        _started = p[0] > 0; _power = p[1]; _feed = p[2]; _spread = p[3]; _open = p[4]; Readouts(); Show();
    }
    public override string Describe() => $"power {_power:0.00} feed {_feed:0.00} spread {_spread:0.00} open {_open:0.00} front {FrontZ:0.0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 16;
    ItemNode? _tkit;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 103 {arg}: {s}");
        _tst++; _started = true;
        switch (arg)
        {
            case "service":
                if (_tst == 1) { _power = 0.1f; _feed = 0.3f; foreach (var i in Facility.Items.Where(i => i.Data.TempName is "ivbag103" or "batt103").ToList()) Inv.PickItem(i); Service(); P(Describe()); Service(); P(Describe()); Service(); P($"bags and batteries left {Inv.Slots.Count(s => s?.Data.TempName is "ivbag103" or "batt103")}"); }
                break;
            case "drop":
                if (_tst == 1) { Player.Teleport(W(_mouth with { Y = 0.7f } + new Vector3(0, 0, -1.6f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = 20; }
                if (_tst == 2) { var i = Item("First Aid Kit", "firstaid", PlayerLocal); Inv.PickItem(i); Inv.DropItem(i); _tkit = i; }
                if (_tst == 5) P($"{Describe()} kit still there {_tkit != null && GodotObject.IsInstanceValid(_tkit) && !_tkit.IsQueuedForDeletion() && Facility.Items.Contains(_tkit)}");
                break;
            case "open":
                if (_tst == 1) { _power = 0; _spread = 0.99f; _open = 0.6f; _tn = Human(NpcHuman.Kind.ClassD, _mouth with { Y = 0 } + new Vector3(0, 0, -2.2f), 0, "D-1030"); _tn.Compel(W(_mouth with { Y = 0 } + new Vector3(0, 0, -2.2f))); Player.Teleport(W(new Vector3(0, 0.7f, 5))); }
                if (_tst == 5) _open = Mathf.Max(_open, 0.97f);
                if (_tst == 10) _open = 1.9f;
                if (_tst is 3 or 8 or 12 or 14) P($"{Describe()} items {Inv.WorldItems.Count(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && InsideLocal(L(i.GlobalPosition)))} npc seen {_tn!.Visible} me z {PlayerLocal.Z:0.0} dead {Player.KillTimer < 0}");
                break;
            case "recover": if (_tst == 1) { _power = 0; _spread = 1; _open = 0.5f; } if (_tst == 3) { P(Describe()); _power = 1; _feed = 1; _spread = 0.9f; } if (_tst == 12) P(Describe()); break;
            case "half": _open = 0.5f; _power = 0; break;
            case "front": _open = Mathf.Max(_open, 1.4f); break;
        }
    }

    const string DocText = @"Item #: SCP-103

Object Class: Safe

Special Containment Procedures: SCP-103-1 is to be kept in a vegetative state indefinitely. Under no circumstances is SCP-103-1 to die. Feed and power to the support unit are to be checked every hour.

Description: SCP-103 is a phenomenon affecting Dr. Ewan Mara, Head of Extradimensional Studies. During experimental treatment for stomach cancer Dr. Mara was placed in a coma. Dr. Jacob Rhys, his research partner, reported a sharp rise in local readings and asked for him to be moved here.

Dr. Mara's stomach is missing. There is an opening of about the same size in its place. Nothing that has gone into it has been found again, and no light comes back out of it.

It has grown after every test. If it should ever pass the edge of the subject's body, it is not known what would make it stop.

A thing that must never be found again could be lowered in. Dr. Rhys has asked that it not be suggested.";

    const string Tests12 = @"SCP-103 TEST #1
Purpose: to find where things go. Trackers added to the feed.
Outcome: FAILURE. No signal. SCP-103 has spread to the small intestine.
Rhys: ""I'll see you tomorrow, Ewan. I promise I can still fix this.""

SCP-103 TEST #2
Purpose: to bind SCP-103 to SCP-103-1, so that it cannot leave him.
Outcome: SUCCESS. SCP-103 has spread to the large intestine.

(In the margin) They keep asking me to tell them about you. It isn't my story to tell.";

    const string Tests34 = @"SCP-103 TEST #3
Purpose: disposal of spent reactor fuel, at the request of the Site.
Outcome: SUCCESS. SCP-103 now takes up 65% of the abdominal cavity.
(In the margin) They called it a success.

SCP-103 TEST #4
Purpose: Ewan was close to a way of closing rifts before he was ill. The mathematics works. I only have to build it.
Proposed solution: Make this right.
Outcome: FAILURE. 98%.";

    const string Test5 = @"SCP-103 TEST #5
NOT SUBMITTED

Problem: Regret and guilt are what is left when a person is disappointed, and it was they who decided.

Proposed solution: Acceptance is said to be the last stage. A person sees where they are, clearly, and walks toward what comes next.

Outcome:

(Security note, clipped on: Found on the computer three hours after Test #4. Dr. Rhys' notes were on the desk by the camera. Dr. Rhys' shoes were beside the bed. Dr. Rhys has not been found.)";
}
