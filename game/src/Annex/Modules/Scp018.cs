using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-018 "Super Ball" (Epic Phail Spy). An HCZ chamber: a big polyethylene tank of containment
/// goo with the padded box hung inside it, an observation booth behind plate glass with racks of
/// armour plating. The breach cracked the tank and the box; the ball is loose in the chamber,
/// gaining speed with every bounce up to a cap (each thwack higher and faster). It hurts by speed:
/// a sting, a bleeding welt, at full speed death. It breaks the lights it hits and, fast enough,
/// the booth window. Goo stops it dead - the puddle from the tank, or a canister of containment
/// gel spread at your feet - and then it is a ball you can pick up. Throw it (use it) and it starts
/// over, and it can come back at you.
/// </summary>
public sealed partial class Scp018 : AnnexModule
{
    public override string Number => "018";
    public override string ObjectClass => "Keter";
    public override string Title => "Super Ball";
    public override string Zone => "HCZ";
    public override float Width => 14f;
    public override float Depth => 14f;
    public override int EntranceKey => 3; // Keter? No: Keter only when loose. Level 3 for the booth

    const float H = 4.5f;
    const float Wall = 4.5f;   // booth z 0..4.5, chamber beyond
    const float R = 0.05f;     // the ball's radius
    const float MaxSpeed = 40f;
    static readonly Vector3 TankAt = new(0, 1.25f, 10.4f), TankSize = new(3.6f, 2.5f, 3.6f);
    static readonly (float x0, float x1, float y0, float y1) WinHole = (-2.6f, 2.6f, 1.0f, 2.3f);

    Node3D? _ball;
    Vector3 _p, _v;
    float _hitCd, _spin;
    bool _windowBroken;
    Node3D _pane = null!;
    readonly List<(Vector3 c, float r, Node3D node)> _puddles = new();
    readonly List<OmniLight3D> _lights = new();
    ItemNode? _dropped;
    bool _testThrow;
    bool _seen;
    float _lastHitSpeed, _lastHitT;

    /// <summary>The death report, written for the speed it actually hit at (m/s and km/h).</summary>
    static string DeathText(float sp)
    {
        string speed = $"{sp:0.0} m/s ({sp * 3.6f:0} km/h)";
        string wound = sp switch
        {
            >= 38 => "a single clean hole through the torso, front to back. The ball was found embedded 4 cm deep in the concrete wall behind the subject",
            >= 32 => "a wound through the chest wall that shattered two ribs and the lung behind them",
            >= 24 => "a fist-sized crater in the chest: ribs broken, internal bleeding",
            >= 16 => "a deep, bleeding contusion on the torso; the subject bled out from repeated strikes",
            _ => "dozens of welts and bruises from repeated low-speed strikes; the subject collapsed and bled out",
        };
        return $"Subject D-9341 killed in the SCP-018 chamber. Cause of death: {wound}. Recovered camera footage puts SCP-018's speed at impact at {speed}.";
    }

    public override float? PhotoFov => 50;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-3, 0, 3.6f), TankAt + new Vector3(0, 0.3f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, wall,
            new AnnexKit.Hole(hw - 5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + WinHole.x0, WinHole.x1 - WinHole.x0, WinHole.y0, WinHole.y1));
        Door(new Vector3(-5f, 0, Wall), 0, keycard: 3);
        // the window, our own pane so it can break
        _pane = new Node3D();
        Root.AddChild(_pane);
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 0.95f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Kit.Box(new Vector3(0, (WinHole.y0 + WinHole.y1) / 2, Wall), new Vector3(WinHole.x1 - WinHole.x0, WinHole.y1 - WinHole.y0, 0.04f), glass, 1f, true, _pane);
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(1f, 0.97f, 0.92f), 1.2f, 8);
        _lights.Add(Kit.Light(new Vector3(-3, H - 0.15f, 8f), new Color(1f, 0.97f, 0.92f), 1.6f, 11));
        _lights.Add(Kit.Light(new Vector3(3, H - 0.15f, 12f), new Color(1f, 0.97f, 0.92f), 1.6f, 11));

        // the tank: thick yellowed polyethylene, goo inside, the padded box hung in the middle
        var poly = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.8f, 0.6f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.3f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Kit.Box(TankAt, TankSize, poly, 1f, true);
        var goo = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.75f, 0.35f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f, Metallic = 0.1f };
        Kit.Box(TankAt + new Vector3(0, -0.55f, 0), TankSize - new Vector3(0.1f, 1.25f, 0.1f), goo, 1f, false);
        var steel = AnnexMesh.Solid(new Color(0.4f, 0.42f, 0.45f), 0.4f, 0.8f);
        foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
            Kit.Box(TankAt + new Vector3(sx * (TankSize.X / 2 + 0.04f), 0, sz * (TankSize.Z / 2 + 0.04f)), new Vector3(0.08f, TankSize.Y + 0.1f, 0.08f), steel, 1f, false);
        var pad = AnnexMesh.Tex("tufted.png", 2f, 0.9f);
        var boxAt = TankAt + new Vector3(0, 0.35f, 0);
        Kit.Box(boxAt, new Vector3(0.5f, 0.5f, 0.5f), pad, 1f, false);
        Kit.Box(boxAt + new Vector3(0, 0.3f, 0.18f), new Vector3(0.53f, 0.05f, 0.53f), pad, 1f, false, null, 0).RotationDegrees = new Vector3(-50, 0, 0); // the lid, burst open
        AnnexMesh.Cyl(Root, new Vector3(boxAt.X, (boxAt.Y + 0.25f + H) / 2, boxAt.Z), 0.015f, H - boxAt.Y - 0.25f, steel, null, 6);
        // the crack, and the goo that ran out of it: a puddle that kills the ball's energy
        var crack = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.9f, 0.9f) }, MaterialOverride = AnnexMeshX.CrackOverlay(), Position = TankAt + new Vector3(0.4f, -0.5f, -TankSize.Z / 2 - 0.01f), RotationDegrees = new Vector3(0, 180, 0) };
        Root.AddChild(crack);
        AddPuddle(new Vector3(0.5f, 0, TankAt.Z - TankSize.Z / 2 - 0.9f), 1.0f);

        // the booth: plating racks, the memo, two canisters of gel
        for (int i = 0; i < 2; i++)
        {
            var rack = new Vector3(hw - 0.4f, 0, 1.2f + i * 1.6f);
            for (int s = 0; s < 4; s++)
            {
                Kit.Box(rack + new Vector3(0, 0.3f + s * 0.45f, 0), new Vector3(0.48f, 0.03f, 1.15f), steel, 1f, false); // inside the end panels
                for (int k = 0; k < 4; k++)
                    Kit.Box(rack + new Vector3(-0.02f + k * 0.008f, 0.32f + s * 0.45f + 0.16f, -0.4f + k * 0.26f), new Vector3(0.035f, 0.3f, 0.22f), AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.3f), 0.6f, 0.5f), 1f, false, null, 0).RotationDegrees = new Vector3(0, 0, -8);
            }
            foreach (float y in new[] { 0.9f }) foreach (float z in new[] { -0.58f, 0.58f })
                Kit.Box(rack + new Vector3(0, y, z), new Vector3(0.52f, 1.8f, 0.04f), steel, 1f, true);
        }
        Kit.Plate("PLATING TEST RACK\nA5 COMPOSITE", new Vector3(hw - 0.006f, 2.35f, 2.0f), -90, 0.55f, AnnexPlates.Style.Steel);
        Model("desk", new Vector3(-1.8f, 0, 2.6f), 180, true);
        Doc("Document SCP-018", DocText, new Vector3(-1.4f, 0.78f, 2.7f));
        Doc("Memo: A5 Armour", Memo, new Vector3(-2.3f, 0.78f, 2.5f));
        Item("Containment Gel", "goo018", new Vector3(-4.6f, 0.05f, 1.0f));
        Item("Containment Gel", "goo018", new Vector3(-4.3f, 0.05f, 1.2f));
        Kit.Plate("DO NOT ENTER WHILE\nSCP-018 IS ACTIVE", new Vector3(-3.4f, 1.6f, Wall - WallT / 2 - 0.004f), 180, 0.65f, AnnexPlates.Style.Danger); // the reader is at door x - 1.2: keep this side clear

        // loose: the breach knocked it out of its box
        Launch(new Vector3(2, 2.2f, 8), new Vector3(7, 3, -4));
    }

    void AddPuddle(Vector3 c, float r)
    {
        var m = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.7f, 0.3f, 0.7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        var n = new Node3D { Position = c + new Vector3(0, 0.006f + _puddles.Count * 0.004f, 0) };
        Root.AddChild(n);
        AnnexMesh.Cyl(n, Vector3.Zero, r, 0.006f, m, null, 24);
        _puddles.Add((c, r, n));
    }

    void Launch(Vector3 at, Vector3 vel)
    {
        _ball?.QueueFree();
        _ball = new Node3D { Name = "Scp018", Position = at };
        Root.AddChild(_ball); Sent(_ball);
        // fast, it's something people see and run from (map-wide, user request 2026-12-09)
        var ballNode = _ball;
        ScpcbD.World.Npcs.NpcHuman.AddThreat(ballNode, true, null, () => _ball == ballNode && _v.Length() > 12).Label = "018";
        var red = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.08f, 0.06f), Roughness = 0.25f, EmissionEnabled = true, Emission = new Color(0.35f, 0.02f, 0.01f) }; // a touch of glow: findable in the dim chamber
        _ball.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = R, Height = R * 2, RadialSegments = 12, Rings = 6 }, MaterialOverride = red });
        _p = at; _v = vel;
    }

    bool InChamberSide(Vector3 p) => p.Z > Wall;

    /// <summary>Inside its own room's box: there it bounces off the room as built (glass, tank, gel).</summary>
    bool InRoom(Vector3 p) => Mathf.Abs(p.X) < Width / 2 && p.Z > 0 && p.Z < Depth && p.Y > -0.5f && p.Y < H;

    /// <summary>Out in the facility: a ray along this substep's move against the world (layer 1),
    /// reflected off whatever it meets.</summary>
    bool RayBounce(Vector3 from, ref Vector3 p, ref Vector3 v, out string what)
    {
        what = "";
        var gFrom = W(from); var gTo = W(p);
        var d = gTo - gFrom;
        if (d.LengthSquared() < 1e-10f) return false;
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(gFrom, gTo + d.Normalized() * R, 1));
        if (hit.Count == 0) return false;
        var n = (Root.GlobalBasis.Inverse() * (Vector3)hit["normal"]).Normalized();
        if (v.Dot(n) >= 0) return false; // already leaving that face
        v -= 2 * v.Dot(n) * n;
        p = L((Vector3)hit["position"]) + n * (R + 0.005f);
        what = n.Y > 0.7f ? "floor" : n.Y < -0.7f ? "ceiling" : "wall";
        // out in the facility it smashes the lights it hits, as it does its own room's
        if (v.Length() > 18 && what != "floor") AnnexWorld.BreakLight(A, (Vector3)hit["position"], 1.0f);
        return true;
    }

    /// <summary>Reflects off the room's walls, the partition (unless through the broken window) and the tank.</summary>
    bool Collide(ref Vector3 p, ref Vector3 v, out string what)
    {
        what = "";
        float hw = Width / 2;
        float zMin = InChamberSide(_p) ? Wall + WallT / 2 + R : WallT + R, zMax = InChamberSide(_p) ? Depth - R : Wall - WallT / 2 - R;
        bool inWin = p.X > WinHole.x0 && p.X < WinHole.x1 && p.Y > WinHole.y0 && p.Y < WinHole.y1;
        if (InChamberSide(_p) && p.Z < zMin)
        {
            if (inWin && !_windowBroken && v.Length() > 25) { BreakWindow(); }
            if (!(inWin && _windowBroken)) { p.Z = 2 * zMin - p.Z; v.Z = -v.Z; what = inWin ? "glass" : "wall"; }
        }
        else if (!InChamberSide(_p) && p.Z > zMax && !(inWin && _windowBroken)) { p.Z = 2 * zMax - p.Z; v.Z = -v.Z; what = "wall"; }
        if (p.Z < WallT + R) { p.Z = 2 * (WallT + R) - p.Z; v.Z = -v.Z; what = "wall"; }
        if (p.Z > Depth - R) { p.Z = 2 * (Depth - R) - p.Z; v.Z = -v.Z; what = "wall"; }
        if (p.X < -hw + R) { p.X = 2 * (-hw + R) - p.X; v.X = -v.X; what = "wall"; }
        if (p.X > hw - R) { p.X = 2 * (hw - R) - p.X; v.X = -v.X; what = "wall"; }
        if (p.Y < R) { p.Y = 2 * R - p.Y; v.Y = -v.Y; what = "floor"; }
        if (p.Y > H - R) { p.Y = 2 * (H - R) - p.Y; v.Y = -v.Y; what = "ceiling"; }
        // the tank: push out along the shallowest axis
        var d = p - TankAt; var e = TankSize / 2 + Vector3.One * R;
        if (Mathf.Abs(d.X) < e.X && Mathf.Abs(d.Y) < e.Y && Mathf.Abs(d.Z) < e.Z)
        {
            float ox = e.X - Mathf.Abs(d.X), oy = e.Y - Mathf.Abs(d.Y), oz = e.Z - Mathf.Abs(d.Z);
            if (ox <= oy && ox <= oz) { p.X = TankAt.X + Mathf.Sign(d.X) * e.X; v.X = Mathf.Abs(v.X) * Mathf.Sign(d.X); }
            else if (oy <= oz) { p.Y = TankAt.Y + Mathf.Sign(d.Y) * e.Y; v.Y = Mathf.Abs(v.Y) * Mathf.Sign(d.Y); }
            else { p.Z = TankAt.Z + Mathf.Sign(d.Z) * e.Z; v.Z = Mathf.Abs(v.Z) * Mathf.Sign(d.Z); }
            what = "tank";
        }
        return what != "";
    }

    void BreakWindow()
    {
        _windowBroken = true;
        _pane.QueueFree();
        Sound("SFX\\General\\GlassBreak.ogg", new Vector3(0, 1.6f, Wall), 20, 1f);
        if (PlayerInside) Say("The ball punches straight through the observation window!", 4);
    }

    public override void Tick(float ft)
    {
        _hitCd -= ft;
        // a hit that didn't kill outright can still finish you: the report names the speed it hit at
        // (bleeding out calls Kill(DeathMsg), so the text is staged there for a while after each hit)
        if (_lastHitT > 0 && Player.KillTimer >= 0)
        {
            _lastHitT -= ft;
            var mine = DeathText(_lastHitSpeed);
            if (_lastHitT > 0 && (Player.DeathMsg == "" || Player.DeathMsg.Contains("SCP-018"))) Player.DeathMsg = mine;
            else if (_lastHitT <= 0 && Player.DeathMsg.Contains("SCP-018")) Player.DeathMsg = "";
        }
        if (_testThrow && _ball == null && _dropped != null && GodotObject.IsInstanceValid(_dropped))
        {
            _testThrow = false;
            Inv.PickItem(_dropped);
            var held = System.Linq.Enumerable.FirstOrDefault(Inv.Slots, x => x?.Data.TempName == "scp018");
            GD.Print($"018 test: picked {(held != null)}");
            if (held != null) { Inv.SelectedItem = held; Inv.OnUsed(); GD.Print($"018 test: thrown {(_ball != null)}"); }
        }
        if (_ball == null) return;
        // it was knocked loose when the tank cracked, and has been rattling about since; nobody saw it
        // until you look in (so you never arrive to a ball already at full speed)
        if (!_seen) { if (!PlayerInside) return; _seen = true; _v = _v.Normalized() * 10; }
        float dt = ft / 70f;
        int n = Mathf.Clamp(Mathf.CeilToInt(_v.Length() * dt / 0.08f), 1, 40);
        float h = dt / n;
        for (int i = 0; i < n && _ball != null; i++)
        {
            _v += new Vector3(0, -9.8f, 0) * h;
            var p = _p + _v * h;
            var v = _v;
            if (InRoom(_p) ? Collide(ref p, ref v, out var what) : RayBounce(_p, ref p, ref v, out what))
            {
                // a bounce: it doesn't lose energy, it gains it
                float sp = v.Length();
                if (what == "floor" && InPuddle(p)) { v *= 0.08f; Sound("SFX\\General\\BodyFall.ogg", p, 6, 0.3f); }
                else if (sp > 1.5f) v = v.Normalized() * Mathf.Min(MaxSpeed, sp * 1.009f + 0.02f); // ~40 s from a throw to full speed, as in test 018-03
                if (sp > 1.5f) Thwack(p, v.Length());
                if (what == "ceiling" && sp > 18) foreach (var l in _lights)
                    if (l.Visible && new Vector2(l.Position.X - p.X, l.Position.Z - p.Z).Length() < 0.9f)
                    { l.Visible = false; Sound("SFX\\General\\GlassBreak.ogg", l.Position, 14, 0.8f); }
            }
            _p = p; _v = v;
            HitPlayer();
            if (_v.Length() < 0.6f && _p.Y < R + 0.02f) { Settle(); break; }
        }
        if (_ball != null) { _ball.Position = _p; _spin += _v.Length() * dt * 20; _ball.Rotation = new Vector3(_spin, _spin * 0.7f, 0); }
    }

    bool InPuddle(Vector3 p)
    {
        foreach (var (c, r, _) in _puddles) if (new Vector2(p.X - c.X, p.Z - c.Z).Length() < r) return true;
        return false;
    }

    void Thwack(Vector3 at, float speed)
    {
        var s = Sound(AnnexMesh.AssetPath("bounce018.wav"), at, 18, Mathf.Clamp(0.35f + speed / 30f, 0.35f, 1f));
        if (s.Player != null) s.Player.PitchScale = 0.8f + speed / 35f;
    }

    void HitPlayer()
    {
        HitNpcs();
        if (_hitCd > 0 || Player.KillTimer < 0) return;
        var feet = PlayerLocal + Vector3.Down * 0.6f;
        if (_p.Y < feet.Y || _p.Y > feet.Y + 1.8f || new Vector2(_p.X - feet.X, _p.Z - feet.Z).Length() > 0.32f + R) return;
        float sp = _v.Length();
        _hitCd = 20;
        Thwack(_p, sp);
        var away = new Vector3(_p.X - feet.X, 0, _p.Z - feet.Z).Normalized();
        _v = (away * sp * 0.8f + Vector3.Up * sp * 0.3f);
        Player.CameraShake = Mathf.Max(Player.CameraShake, Mathf.Clamp(sp / 3, 2, 10));
        _lastHitSpeed = Mathf.Max(sp, _lastHitT > 0 ? _lastHitSpeed : 0); _lastHitT = 70 * 20;
        if (sp >= 32) { Player.KillAs(DeathKind.Crush, null, DeathText(sp)); return; }
        if (sp >= 8) { Player.Injuries += 0.15f + sp * 0.03f; Player.Bloodloss += sp * 0.2f; Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg"); Say(sp >= 20 ? "The ball slams into you like a bullet. You're bleeding badly." : "The ball cracks into you. That will leave a bleeding welt.", 4); }
        else { Player.Stamina = Mathf.Max(0, Player.Stamina - 15); Say("The ball stings off your arm.", 3); }
    }

    readonly Dictionary<ScpcbD.World.Npcs.NpcHuman, float> _npcHit = new();

    /// <summary>Anyone else in its way (map-wide): the same harm by speed as the player takes.</summary>
    void HitNpcs()
    {
        float sp = _v.Length();
        if (sp < 3) return;
        foreach (var h in ScpcbD.World.Npcs.NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible) continue;
            var feet = L(h.GlobalPosition);
            if (_p.Y < feet.Y || _p.Y > feet.Y + 1.8f || new Vector2(_p.X - feet.X, _p.Z - feet.Z).Length() > 0.32f + R) continue;
            ulong now = Time.GetTicksMsec();
            if (_npcHit.TryGetValue(h, out var last) && now - last < 300) continue;
            _npcHit[h] = now;
            Thwack(_p, sp);
            var away = new Vector3(_p.X - feet.X, 0, _p.Z - feet.Z).Normalized();
            _v = away * sp * 0.8f + Vector3.Up * sp * 0.3f;
            if (sp >= 32) h.Die();
            else if (sp >= 8) { h.Hurt(10 + sp * 1.5f); Sfx.Play3D(h, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 8, 0.7f); }
            else h.Hurt(3, false);
            if (PopLog) GD.Print($"[018] hit {h.Name} at {sp:0} m/s{(h.IsDead ? ": killed" : "")}");
            return;
        }
    }
    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;

    void Settle()
    {
        if (_ball == null) return;
        var at = _p with { Y = 0.06f };
        _ball.QueueFree(); _ball = null;
        _dropped = Item("SCP-018", "scp018", at);
        if (PlayerInside) Say("The ball plops into the goo and stops dead. It's just a red rubber ball now.", 5);
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "goo018":
                if (!PlayerInside) { Say("A canister of containment gel for SCP-018. Spread it where the ball will land.", 5); Inv.SelectedItem = null; return true; }
                AddPuddle(PlayerLocal with { Y = 0 }, 0.9f);
                Inv.RemoveItem(item);
                Sound("SFX\\General\\Hiss.ogg", PlayerLocal, 6, 0.5f);
                Say("You empty the canister at your feet. The gel spreads into a sticky green puddle.", 5);
                return true;
            case "scp018":
                // thrown anywhere (user 2026-12-09): outside its chamber it bounces off the map itself
                var cam = Player.Camera.GlobalTransform;
                var dir = (Root.GlobalBasis.Inverse() * -cam.Basis.Z).Normalized();
                Inv.RemoveItem(item);
                Launch(L(cam.Origin) + dir * 0.4f, dir * 9f);
                _seen = true;
                Say("You throw the ball. It cracks off the floor and keeps getting faster.", 4);
                return true;
        }
        return false;
    }

    public override string Describe() => _ball == null ? "at rest" : $"ball {_v.Length():0.0} m/s at {_p:0.0}{(_windowBroken ? ", window broken" : "")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "corridor": Launch(new Vector3(0, 1.5f, -2.5f), new Vector3(9, -1, 1.5f)); _seen = true; break; // a throw out in the corridor
            case "fast": _seen = true; _v = _v.Normalized() * 30; break;
            case "settle": if (_ball != null) { _p = _puddles[0].c with { Y = 1 }; _v = Vector3.Down * 2; } break;
            // throw: settle it, then (once it's an item) pick it up and use it like a player would
            case "throw": if (_ball != null) { _p = _puddles[0].c with { Y = 1 }; _v = Vector3.Down * 2; } _testThrow = true; break;
            case "hit": if (_ball != null) { _p = PlayerLocal + new Vector3(1.5f, 0.3f, 0); _v = new Vector3(-12, 0, 0); } break;
            default:
                // hitNN: at the player at NN m/s
                if (arg.StartsWith("hit") && float.TryParse(arg[3..], out var hv) && _ball != null) { _seen = true; _p = PlayerLocal + new Vector3(1.5f, 0.3f, 0); _v = new Vector3(-hv, 0, 0); }
                break;
        }
    }

    const string DocText = @"Item #: SCP-018

Object Class: Keter

Special Containment Procedures: SCP-018 is to be kept in a padded box, suspended inside a polyethylene tank of containment gel which absorbs its energy. Personnel are not to handle SCP-018 except during approved testing, and never in the chamber while it is in motion.

Description: SCP-018 is a red rubber ball, about 5 cm across. On impact it rebounds with greater energy than it struck with: roughly double, in the original tests. Left to bounce in a closed space it accelerates until it passes through what it hits. Thrown in an enclosed room it becomes, in a few seconds, extremely dangerous.

SCP-018 stops when it lands in a liquid, a soft gel, or anything else that absorbs its impact.

Test 018-03: dropped from 2 m into the chamber. Reached an estimated 40 m/s within 40 seconds. Destroyed both ceiling lamps and the test camera. Recovered from the gel tank after it struck the tank wall.";

    const string Memo = @"MEMO - A5 COMPOSITE PLATING

To: Armour Research
Re: Test of A5 composite against SCP-018

Three plates on the rack. Ball released at the far wall.
Plate 1: dented at 15 m/s.
Plate 2: holed at 28 m/s.
Plate 3: we never found the ball, or plate 3.

Recommendation: no armour stops it once it is moving. Do not stand in the chamber. If it gets out, put something soft and wet where it is going to land.

(Note on the bottom: ""Gel canisters by the booth door. FILL THEM BACK UP."")";
}
