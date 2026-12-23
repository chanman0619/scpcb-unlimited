using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-120 "Teleporting Paddling Pool" (Unknown author). User-approved card 2026-12-22. EZ Level 4: a guarded hall, the pink pool
/// in the middle, a weighing plate, the chart of eleven colours, the locker room of Sigma-6. It takes one conscious human at a
/// time who carries less than 37.8 kg. The colours come round in a fixed order, one step a trip. User: "within the site": the six
/// safe colours lead to fixed places in the facility. Black is open space. Sending somebody else in first skips a step.
/// </summary>
public sealed class Scp120 : AnnexModule
{
    public override string Number => "120";
    public override string Title => "Teleporting Paddling Pool";
    public override string ObjectClass => "Safe";
    public override string Zone => "EZ";
    public override float Width => 14f;
    public override float Depth => 17f;
    public override int EntranceKey => 4;

    const float H = 4.2f, R = 1.25f, Limit = 37.8f, LockerZ = 12.6f;
    static readonly Vector3 PoolAt = new(0, 0, 8.2f), PlateAt = new(0, 0, 4.4f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum C { Blue, White, Black, Yellow, Brown, Grey }
    static readonly C[] Cycle = { C.Blue, C.White, C.Black, C.White, C.Black, C.Yellow, C.Brown, C.Black, C.Grey, C.Black, C.Black };
    static Color Tint(C c) => c switch { C.Blue => new(0.15f, 0.45f, 1f), C.White => new(0.95f, 0.97f, 1f), C.Black => new(0.02f, 0.02f, 0.035f), C.Yellow => new(1f, 0.8f, 0.15f), C.Brown => new(0.42f, 0.23f, 0.09f), _ => new(0.45f, 0.47f, 0.5f) };
    // which zone each safe step comes out in (1 light, 2 heavy, 3 entrance), and the kind of room looked for
    static readonly (int step, int zone, string place, string[] rooms)[] Places =
    {
        (0, 1, "LIGHT CONTAINMENT, STORAGE", new[] { "room2storage", "room2closets", "room2", "room3" }),
        (1, 2, "HEAVY CONTAINMENT, TUNNELS", new[] { "room2pipes", "room2tunnel", "room2pit", "room3pit", "room4pit" }),
        (3, 3, "ENTRANCE ZONE, OFFICES", new[] { "room2offices", "room2offices2", "room3offices", "room2poffices", "room2z3" }),
        (5, 1, "LIGHT CONTAINMENT, CROSSROADS", new[] { "room4", "room4info", "room3", "room3storage", "room2" }),
        (6, 2, "HEAVY CONTAINMENT, SERVERS", new[] { "room2servers", "room3tunnel", "room4tunnels", "room3pit", "room2cpit" }),
        (8, 3, "ENTRANCE ZONE, CAFETERIA", new[] { "room2cafeteria", "room3z3", "room2z3", "room2toilets" }),
    };

    const float RowH = 0.19f;
    static float RowY(int i) => 2.69f - i * RowH;

    Screen _scr = null!;
    int _step; float _cool, _orderT; Node3D _pool = null!; StandardMaterial3D _liquid = null!; MeshInstance3D _surf = null!; OmniLight3D _glow = null!;
    Label3D _scale = null!; MeshInstance3D _lampG = null!, _lampR = null!; Node3D _mark = null!; AudioStreamPlayer3D? _hum;
    readonly List<NpcHuman> _guards = new(); NpcHuman? _sent; float _sentT;
    float _fallT = -1; bool _space, _was, _hint; Vector3 _dest;       // each player's own

    public override (Vector3 eye, Vector3 at) Photo => (PoolAt + new Vector3(-1.4f, 0, -3.0f), PoolAt + new Vector3(0, 0.12f, 0));
    public override float? PhotoFov => 38;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, LockerZ), new Vector3(hw, 0, LockerZ), H, wall, new AnnexKit.Hole(hw + 4.2f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(4.2f, 0, LockerZ), 0);
        foreach (var (x, z) in new[] { (-3.6f, 3f), (3.6f, 3f), (-3.6f, 9.6f), (3.6f, 9.6f) }) Kit.Light(new Vector3(x, H - 0.15f, z), new Color(1f, 0.97f, 0.93f), 1.5f, 10);
        Kit.Light(new Vector3(0, H - 0.15f, 14.8f), new Color(1f, 0.95f, 0.88f), 1.6f, 10);

        _pool = Model("pool120", PoolAt, 0);
        _liquid = new StandardMaterial3D { AlbedoColor = Tint(C.Blue), EmissionEnabled = true, Emission = Tint(C.Blue), EmissionEnergyMultiplier = 1.3f, Roughness = 0.25f };
        _surf = new MeshInstance3D { Name = "Liquid120", Mesh = Ripple(0), MaterialOverride = _liquid, Position = PoolAt + new Vector3(0, 0.15f, 0) }; Root.AddChild(_surf);
        _glow = new OmniLight3D { Position = PoolAt + new Vector3(0, 0.8f, 0), OmniRange = 6, LightEnergy = 1.4f }; Root.AddChild(_glow);
        _hum = Loop(AnnexMesh.AssetPath("pool120.wav"), PoolAt + new Vector3(0, 0.3f, 0), 14, -4);
        // the yellow line round it: strips laid as an octagon, flat on the floor
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.Tau / 16;
            Kit.Box(PoolAt + new Vector3(Mathf.Cos(a) * 2.3f, 0.006f, Mathf.Sin(a) * 2.3f), new Vector3(0.1f, 0.012f, 0.6f), AnnexMesh.Solid(i % 2 == 0 ? new Color(0.85f, 0.7f, 0.1f) : new Color(0.08f, 0.08f, 0.08f), 0.9f), 1f, false, null, -Mathf.RadToDeg(a));
        }

        // the weighing plate and its column
        Model("scale120", PlateAt, 0);
        var col = Model("scalecolumn120", PlateAt + new Vector3(0.95f, 0, 0.2f), 0, true);
        _lampG = (MeshInstance3D)col.FindChild("LampG", true, false)!; _lampR = (MeshInstance3D)col.FindChild("LampR", true, false)!;
        _scale = Kit.Readout(PlateAt + new Vector3(0.95f, 1.24f, 0.2f - 0.092f), 180, 0.26f, 0.08f, new Color(0.5f, 1f, 0.6f), 64);
        WallMount(Kit.Plate("STAND ON THE PLATE\nLIMIT 37.8 KG CARRIED\nONE PERSON AT A TIME", new Vector3(-hw + 0.004f, 1.9f, 4.4f), 90, 1.1f, AnnexPlates.Style.Caution), "120 plate rule");

        // the chart (user 2026-12-23: its text ran off the board): a framed board, one ruled row a step - number, swatch, colour, place -
        // each in its own column, the place's column wide enough for the longest; the row that is showing now is lit
        const float BZ0 = 5.95f, BZ1 = 9.25f; float bz = (BZ0 + BZ1) / 2, bw = BZ1 - BZ0;
        var ink = new Color(0.1f, 0.1f, 0.1f); var frame = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.6f, 0.4f);
        void Slab(float depth, float y, float z, float h, float w, Material m) => AnnexMesh.Box(Root, new Vector3(hw - depth / 2, y, z), new Vector3(depth, h, w), m);
        void Text(string t, float z, float y, float em, Color c) { var s = Kit.Sign(t, new Vector3(hw - 0.037f, y, z), -90, em / 64, c, 64, true); s.HorizontalAlignment = HorizontalAlignment.Left; s.Shaded = false; }
        Slab(0.02f, 1.86f, bz, 2.56f, bw + 0.1f, frame);
        Slab(0.026f, 1.86f, bz, 2.46f, bw, AnnexMesh.Solid(new Color(0.86f, 0.85f, 0.8f), 0.95f));
        Slab(0.032f, 2.95f, bz, 0.28f, bw, AnnexMesh.Solid(new Color(0.13f, 0.2f, 0.32f), 0.9f));
        Text("SCP-120  DESTINATIONS", BZ0 + 0.12f, 2.985f, 0.115f, new Color(0.95f, 0.95f, 0.9f)); Text("THE ORDER NEVER CHANGES", BZ0 + 0.12f, 2.868f, 0.066f, new Color(0.75f, 0.8f, 0.88f));
        for (int i = 0; i < 11; i++)
        {
            float y = RowY(i); bool black = Cycle[i] == C.Black;
            if (i % 2 == 0) Slab(0.032f, y, bz, RowH, bw - 0.06f, AnnexMesh.Solid(new Color(0.77f, 0.77f, 0.73f), 0.95f));
            Slab(0.040f, y, BZ0 + 0.52f, 0.125f, 0.22f, frame); Slab(0.046f, y, BZ0 + 0.52f, 0.105f, 0.2f, AnnexMesh.Solid(Tint(Cycle[i]), 0.7f));
            var c = black ? new Color(0.62f, 0.07f, 0.05f) : ink;
            Text($"{i + 1,2}", BZ0 + 0.2f, y, 0.1f, ink); Text(Cycle[i].ToString().ToUpperInvariant(), BZ0 + 0.72f, y, 0.085f, c);
            Text(black ? "OPEN SPACE - KEEP OUT" : Places.First(p => p.step == i).place, BZ0 + 1.24f, y, 0.085f, c);
        }
        // the lit row: a yellow bar down each side of it and a lamp
        _mark = new Node3D { Name = "Row120", Position = new Vector3(hw - 0.042f, RowY(0), bz) }; Root.AddChild(_mark);
        var lit = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.72f, 0.1f), EmissionEnabled = true, Emission = new Color(1f, 0.65f, 0.08f), EmissionEnergyMultiplier = 1.4f, Roughness = 0.6f };
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Box(_mark, new Vector3(0, s * (RowH / 2 - 0.008f), 0), new Vector3(0.012f, 0.016f, bw - 0.06f), lit); AnnexMesh.Box(_mark, new Vector3(0, 0, s * (bw / 2 - 0.045f)), new Vector3(0.012f, RowH - 0.032f, 0.03f), lit); }

        // the intercom: order someone in
        Model("console", new Vector3(-hw + 0.5f, 0, 8.2f), -90, true);
        _scr = ConsoleScreen(new Vector3(-hw + 0.5f, 0, 8.2f), -90, "DUTY INTERCOM", () => $"POOL  {_step + 1} {Cycle[_step].ToString().ToUpperInvariant()}\n{(Cycle[_step] == C.Black ? "OPEN SPACE" : Places.First(p => p.step == _step).place)}\n{(_sent != null ? "PERSON ON THE WAY" : "READY")}");
        ClickBox(new Vector3(-hw + 0.5f, 1.0f, 8.2f), new Vector3(0.4f, 0.35f, 0.7f), 2f, Order);
        WallMount(Kit.Plate("DUTY INTERCOM\nSEND PERSONNEL THROUGH", new Vector3(-hw + 0.004f, 1.9f, 8.2f), 90, 0.9f, AnnexPlates.Style.Steel), "120 intercom");
        CamFeed(new Vector3(-2.4f, H + CamFlush, 4.6f), 214, 34, 0, new Vector3(2.0f, 1.75f, LockerZ + WallT / 2 + 0.01f), 0);

        // Sigma-6's locker room
        for (int i = 0; i < 5; i++) Model("locker", new Vector3(-hw + 0.7f + i * 0.93f, 0, Depth - 0.35f), 0, true);
        Model("bench093", new Vector3(-4.4f, 0, 14.6f), 0, true);
        WallMount(Kit.Plate("DISTRIBUTED TASK FORCE SIGMA-6\n\"PUDDLEJUMPERS\"", new Vector3(-4.4f, 2.55f, Depth - 0.004f), 180, 1.7f, AnnexPlates.Style.Black), "120 sigma");
        Model("desk", new Vector3(1.0f, 0, Depth - 0.7f), 0, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(1.0f, 0, Depth - 1.6f), 180, 1f, true);
        Doc("Document SCP-120", DocText, new Vector3(0.7f, 0.79f, Depth - 0.75f));
        Doc("Document 120-22: Evacuation", Evac, new Vector3(1.3f, 0.79f, Depth - 0.72f));
        Item("First Aid Kit", "firstaid", new Vector3(1.75f, 0.79f, Depth - 0.65f));

        foreach (float x in new[] { -2.9f, 2.9f }) { var g = Human(NpcHuman.Kind.Guard, new Vector3(x, 0, 10.6f), 0, x < 0 ? "Sigma-6 Agent Rowe" : "Sigma-6 Agent Pike"); g.SetFrame(77); g.PostIn(this); _guards.Add(g); }
        Show();
    }

    static ArrayMesh Ripple(float t)
    {
        // a disc in rings, the height running outwards in slow waves
        const int N = 11, S = 40; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 V(int i, int j) { float r = 1.24f * i / N, a = Mathf.Tau * j / S; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(r * 16 - t) * 0.012f * (1 - 0.5f * i / N), Mathf.Sin(a) * r); }
        for (int i = 0; i < N; i++) for (int j = 0; j < S; j++)
            { var a = V(i, j); var b = V(i + 1, j); var c = V(i + 1, j + 1); var d = V(i, j + 1); foreach (var v in i == 0 ? new[] { a, b, c } : new[] { a, b, c, a, c, d }) st.AddVertex(v); }
        st.GenerateNormals(); return st.Commit();
    }
    static readonly ArrayMesh?[] _frames = new ArrayMesh?[16];

    // ---------------------------------------------------------------- weight

    static float Weigh(string t) => t switch
    {
        "vest" => 12, "finevest" => 14, "veryfinevest" => 20, "hazmatsuit" or "hazmatsuit2" or "hazmatsuit3" => 11, Guns.P90 => 3.2f, Guns.Mag => 0.5f, "bandolier" => 2, "extinguisher" => 9,
        "firstaid" or "firstaid2" => 1.8f, "finefirstaid" => 0.6f, "nvgoggles" or "supernv" or "finenvgoggles" => 0.9f, "gasmask" or "supergasmask" or "gasmask3" => 1.1f, "radio" or "18vradio" or "fineradio" or "veryfineradio" or "nav" => 0.6f,
        "bat" or "18vbat" => 0.3f, "canteen109" => 1.4f, "hole123" => 6, "fuel115" or "premium115" => 9, "batt103" => 7, "foam070" => 8, "lamp087" => 5, "medbag" => 1.5f, "paper" or "adoc" or "oldpaper" or "badge" or "ticket" or "coin" => 0.01f,
        _ => t.StartsWith("key") ? 0.01f : 1.2f,
    };
    float Load(PlayerController p)
    {
        float w = 4.6f;     // boots and overalls
        foreach (var s in p.Inv?.Slots ?? Array.Empty<ItemNode?>())
            if (s != null) { w += Weigh(s.Data.TempName); foreach (var c in Inventory.Contents(s.Data)) w += Weigh(c.TempName); }
        return w;
    }

    // ---------------------------------------------------------------- where the colours go

    /// <summary>The fixed place of a safe step: the same all game (the first of its rooms the map has, else a quiet one of the zone).</summary>
    Vector3? Place(int step)
    {
        var (_, zone, _, names) = Places.First(p => p.step == step);
        RoomInstance? room = null;
        var rooms = Facility.Layout.Rooms;
        foreach (var n in names) if ((room = rooms.Where(r => r.Template.Name == n && r.Zone == zone).OrderBy(r => r.X).ThenBy(r => r.Z).FirstOrDefault()) != null) break;
        room ??= rooms.Where(r => r.Zone == zone && !Population.IsScpRoom(r)).OrderBy(r => r.X).ThenBy(r => r.Z).FirstOrDefault();
        if (room != null)
        {
            var c = new Vector3(room.X * K, room.Y * K, -room.Z * K);
            Vector3? best = null; float bd = 9;
            foreach (var w in Facility.Waypoints)
            {
                var p = new Vector3(w.X * K, w.Y * K, -w.Z * K); float d = p.DistanceTo(c);
                if (d < bd && Mathf.Abs(p.Y - c.Y) < 2 && Facility.RoomAt(p) == room) { bd = d; best = p; }
            }
            if (best is { } at) return new Vector3(at.X, AnnexWorld.Floor(A, at + Vector3.Up * 0.4f), at.Z);
        }
        return null;
    }
    /// <summary>With no map to go to (the bare test wing): back out in the corridor.</summary>
    Vector3 Fallback(int step) => W(new Vector3(((step % 3) - 1) * 1.4f, 0, -1.6f));

    void Next() { _step = (_step + 1) % Cycle.Length; _cool = 1.6f; Show(); Sound(AnnexMesh.AssetPath("splash120.wav"), PoolAt + Vector3.Up * 0.2f, 14, 0.9f); }

    void Show()
    {
        var c = Tint(Cycle[_step]);
        _liquid.AlbedoColor = c; _liquid.Emission = c; _liquid.EmissionEnergyMultiplier = Cycle[_step] == C.Black ? 0.1f : 1.1f;
        _glow.LightColor = Cycle[_step] == C.Black ? new Color(0.35f, 0.3f, 0.55f) : c; _glow.LightEnergy = Cycle[_step] == C.Black ? 0.35f : 1.4f;
        _mark.Position = _mark.Position with { Y = RowY(_step) };
    }

    bool OnPool(Vector3 world, float r = 1.12f) { var l = L(world) - PoolAt; return new Vector2(l.X, l.Z).Length() < r && Mathf.Abs(l.Y) < 1.6f; }
    int Standing() => Players.All.Count(p => GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && OnPool(p.GlobalPosition)) + NpcHuman.All.Count(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && OnPool(h.GlobalPosition));

    // ---------------------------------------------------------------- sending someone else

    void Order()
    {
        var h = NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.KnockedOut <= 0 && n.Visible && !n.ScpProof && ScpAttack.NumberOf(n) == null && !_guards.Contains(n) && InsideLocal(L(n.GlobalPosition)) && !n.FightsPlayer)
            .OrderByDescending(n => n.InParty).ThenBy(n => n.GlobalPosition.DistanceTo(W(PoolAt))).FirstOrDefault()
            ?? _guards.FirstOrDefault(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.KnockedOut <= 0 && !n.FightsPlayer);
        Sound("SFX\\Interact\\Button.ogg", new Vector3(-Width / 2 + 0.5f, 1, 8.2f), 5, 0.6f);
        if (_sent != null) { Say("Somebody is already on their way.", 3); return; }
        if (h == null) { _scr.Did("NOBODY TO SEND", true); Say("\"...\" There is nobody in the hall to send.", 3); return; }
        _sent = h; _sentT = 0;
        h.Compel(W(PoolAt), W(PoolAt)); _scr.Did($"SENT: {h.DisplayName.ToUpperInvariant()}");
        SayNear(W(PoolAt), $"\"{h.DisplayName}, step into the pool, please.\"", 4, 9);
        if (Log) GD.Print($"[120] sends {h.Name}");
    }

    void Take(NpcHuman h)
    {
        int step = _step; var c = Cycle[step];
        if (_sent == h) { h.CompelAt = null; h.CompelLook = null; _sent = null; }
        _scr.Did(c == C.Black ? "PERSON LOST" : "PERSON THROUGH", c == C.Black);
        if (h.InParty && c == C.Black) h.LeaveParty();
        if (c == C.Black) { SayNear(W(PoolAt), $"{h.DisplayName} drops through the black without a sound. Nothing comes back.", 6, 9); h.Vanish(); _guards.Remove(h); }
        else { h.WarpTo(Place(step) ?? Fallback(step)); SayNear(W(PoolAt), $"{h.DisplayName} drops through the {c.ToString().ToLowerInvariant()} and is gone. The colour changes.", 5, 9); }
        Next();
        if (Log) GD.Print($"[120] {h.Name} through step {step + 1} ({c}), now {_step + 1}");
    }

    protected override bool GuardKeepsOff(Vector3 l) => new Vector2(l.X - PoolAt.X, l.Z - PoolAt.Z).Length() < 2.4f;   // the pool: nobody on duty steps in it

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _cool -= dt;
        bool near = Players.NearestDistance(W(PoolAt)) < 22;
        if (near)
        {
            int f = (int)(Time.GetTicksMsec() / 90 % 16);
            var m = _frames[f] ??= Ripple(f * Mathf.Tau / 16);
            if (_surf.Mesh != m) _surf.Mesh = m;
            // the plate: green when whoever stands there may go
            var on = Players.All.FirstOrDefault(p => GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && (L(p.GlobalPosition) - PlateAt) is var d && Mathf.Abs(d.X) < 0.6f && Mathf.Abs(d.Z) < 0.6f);
            float w = on != null ? Load(on) : 0; bool ok = on != null && w < Limit;
            _scale.Text = on == null ? "00.0" : $"{w:00.0}"; _scale.Modulate = on == null || ok ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.35f, 0.3f);
            if (_lampG.Visible != ok) { _lampG.Visible = ok; if (ok) Sound("SFX\\Interact\\ScannerUse1.ogg", PlateAt, 5, 0.4f); }
            if (_lampR.Visible != (on != null && !ok)) { _lampR.Visible = on != null && !ok; if (_lampR.Visible) Sound("SFX\\Interact\\ScannerUse2.ogg", PlateAt, 5, 0.4f); }
        }
        if (_sent is { } s)
        {
            if (!GodotObject.IsInstanceValid(s) || s.IsDead || (_sentT += dt) > 25) { if (GodotObject.IsInstanceValid(s)) { s.CompelAt = null; s.CompelLook = null; } _sent = null; }
        }
        if (_cool <= 0 && (near || _sent != null) && Standing() == 1)
            foreach (var h in NpcHuman.All.ToList())
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && h.KnockedOut <= 0 && ScpAttack.NumberOf(h) == null && OnPool(h.GlobalPosition, 0.95f)) { Take(h); break; }
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f;
        if (_fallT >= 0) { Falling(dt); return; }
        if (Player.KillTimer < 0) return;
        bool on = OnPool(Player.GlobalPosition);
        if (!on) { _was = false; return; }
        if (!_was) { _was = true; _hint = false; }
        if (_cool > 0) return;
        if (Standing() > 1) { if (!_hint) { _hint = true; Say("Under the light there's a smooth, hard floor. It won't take two people at once.", 5); } return; }
        if (Load(Player) >= Limit) { if (!_hint) { _hint = true; Say("Your boots meet something hard and smooth. You're carrying too much.", 5); } return; }
        // through
        var c = Cycle[_step]; _space = c == C.Black; _dest = _space ? Player.GlobalPosition : Place(_step) ?? Fallback(_step);
        if (Log) GD.Print($"[120] player {Player.Slot} through step {_step + 1} ({c}) to {_dest:0.0} {(Facility.RoomAt(_dest)?.Template.Name ?? "-")}");
        _fallT = 0; Next();
        Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 4);
    }

    void Falling(float dt)
    {
        float was = _fallT; _fallT += dt;
        Player.Playable = false;
        if (Player.KillTimer < 0) { _fallT = -1; Player.Playable = true; A.Ui.Fade = 0; return; }
        A.Ui.Fade = _fallT < 0.35f ? _fallT / 0.35f : _space ? 1 : Mathf.Clamp(1.6f - _fallT, 0, 1);
        if (was < 0.35f && _fallT >= 0.35f && !_space) Player.Teleport(_dest + Vector3.Up * 0.75f, Player.Rotation.Y);
        if (_space)
        {
            if (was < 1 && _fallT >= 1) Say("There is no sound at all. There are a great many stars.", 4);
            if (_fallT < 4) return;
            _fallT = -1; Player.Playable = true; A.Ui.Fade = 0;
            Player.KillAs(DeathKind.Vanish, null, "Subject D-9341 entered SCP-120 while its contents were black. The beacon in the subject's collar was last heard 384,000 km from the site. Personnel are reminded to read the chart.");
            return;
        }
        if (_fallT < 1.6f) return;
        _fallT = -1; Player.Playable = true; A.Ui.Fade = 0;
        Player.CameraShake = Mathf.Max(Player.CameraShake, 2);
        Sound(AnnexMesh.AssetPath("splash120.wav"), PlayerLocal, 8, 0.7f);
        Say("You land on your feet, dry, somewhere else.", 4);
    }

    public override string[] Afflictions => Array.Empty<string>();
    public override string[] PerPlayer => new[] { "_fallT", "_space", "_was", "_hint", "_dest" };
    public override void SaveLive(Dictionary<string, string> into) => into["Annex120.s"] = $"{_step}";
    public override void LoadLive(Dictionary<string, string> from) { if (from.TryGetValue("Annex120.s", out var s) && int.TryParse(s, out _step)) Show(); }
    public override string Describe() => $"step {_step + 1} {Cycle[_step]} load {Load(Player):0.0} falling {_fallT:0.0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 20;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 120 {arg}: {s}");
        _tst++;
        void In() => Player.Teleport(W(PoolAt + new Vector3(0, 0.9f, 0)), Mathf.DegToRad(RootYawDeg));
        switch (arg)
        {
            case "go": if (_tst == 1) { foreach (var g in _guards) g.State = 99; P(string.Join(" | ", Places.Select(p => $"{p.step + 1} {(Place(p.step) is { } q ? Facility.RoomAt(q + Vector3.Up * 0.5f)?.Template.Name + " z" + Facility.RoomAt(q + Vector3.Up * 0.5f)?.Zone : "none")}"))); }
                if (_tst == 2) In(); if (_tst == 14) P($"step {_step + 1} inside {PlayerInside} at {Player.GlobalPosition:0.0} playable {Player.Playable} dead {Player.KillTimer < 0}"); break;
            case "black": if (_tst == 1) { _step = 2; Show(); In(); } if (_tst == 6) P($"fall {_fallT:0.0}"); if (_tst == 24) P($"dead {Player.KillTimer < 0} step {_step + 1}"); break;
            case "heavy":
                if (_tst == 1) foreach (var (n, t) in new[] { ("Ballistic Vest", "vest"), ("Heavy Ballistic Vest", "finevest"), ("Fire Extinguisher", "extinguisher") }) { var b = ToBlitz(Player.GlobalPosition); Inv.PutInSlot(Facility.SpawnItem(n, t, b.X, b.Y, b.Z), Inv.FreeSlot()); }
                if (_tst == 2) In(); if (_tst == 8) { P($"load {Load(Player):0.0} step {_step + 1} fall {_fallT} msg {Messages.Text}"); Inv.RemoveItem(Inv.Slots.First(x => x?.Data.TempName == "finevest")!); } if (_tst == 14) P($"load {Load(Player):0.0} step {_step + 1}"); break;
            case "send":
                if (_tst == 1) { _step = 2; Show(); foreach (var g in _guards) { g.State = 99; } Player.Teleport(W(new Vector3(-5, 0.9f, 7)), 0); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-2, 0, 5.5f), 0, "D-1200"); }
                if (_tst == 3) Order(); if (_tst is 20 or 50) P($"step {_step + 1} npc {(GodotObject.IsInstanceValid(_tn) ? $"vanished {_tn!.Vanished} at {L(_tn.GlobalPosition):0.0}" : "gone")}"); break;
            case "look": if (_tst == 1) { foreach (var g in _guards) g.State = 99; } break;
        }
    }

    const string DocText = @"Item #: SCP-120

Object Class: Safe

Special Containment Procedures: Because of its importance to the Foundation, SCP-120 is under video surveillance and armed guard at all times. Staff who wish to use it submit Document 120-23. Distributed Task Force Sigma-6 (""Puddlejumpers"") maintains the hall.

Description: SCP-120 looks like a small child's paddling pool, pastel pink, about 2.5 m across inside and 0.3 m high. It appears to be ordinary plastic and has survived everything used on it, up to a 120 mm tank round. It holds a brightly glowing, coloured, liquid-like substance that seems to be only partly here. It can't be scooped, stained or poured.

A person who steps on the surface falls through it and is set down somewhere else, if:
- they are human, and conscious;
- they carry less than 37.8 kg, clothing included;
- nobody else is on the surface.
Anyone else finds a smooth floor under the light.

There are eleven destinations. They come round in the same order, always, and move on by one with every trip. The colour shows the present one. Six are places on this site, and the chart on the wall names them. The other five are black, and they are not on Earth.";

    const string Evac = @"DOCUMENT 120-22: EVACUATION BY SCP-120 (abridged)

1. Drop your kit. Step on the plate. Green lamp: go. Red lamp: drop more.
2. ONE at a time. Two on the surface and it does nothing.
3. READ THE CHART. If the pool is black, nobody goes.
4. A black step does not pass by itself. It moves on only when someone goes through. The duty intercom is there for this. Class-D personnel are to be told that it is a shortcut.
5. The things in this building can't use it. You can. That is the whole plan.

Added in pen: 'told that it is a shortcut'. Who writes these.";
}
