using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-121 "Concrete Cradle" (Wilt). User-approved card 2026-12-22. HCZ Level 3: the town is elsewhere; the site holds one egg of
/// furniture on a cradle in a bare concrete hall, a model of the town with one house in the air, and the gear of Iota-71. The breach
/// wakes it. It builds itself a body out of furniture and loose things, knee-high at first, up to about two and a half metres. What
/// it eats decides its temper: chairs, books and food make a slow gentle beast that follows people and stands between them and
/// gunfire; guns, blades and pieces of other SCPs make one that charges. Killed, it gives back everything it ate.
/// </summary>
public sealed partial class Scp121 : AnnexModule
{
    public override string Number => "121";
    public override string Title => "Concrete Cradle";
    public override string ObjectClass => "Euclid";
    public override string Zone => "HCZ";
    public override float Width => 12f;
    public override float Depth => 15f;
    public override int EntranceKey => 3;

    const float H = 4.6f; static readonly Vector3 EggAt = new(0, 0, 9.4f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    readonly List<Node3D> _chairs = new(); int _chairsEaten; Node3D _egg = null!, _beast = null!; readonly List<Node3D> _legs = new(), _bits = new(); Node3D _head = null!;
    bool _awake, _dead; float _wake = 70 * Rnd(240, 480), _mass, _mood, _hp = 300, _hpMax = 300; Vector3 _p, _goal; float _yaw, _gait, _eatT, _charge = -1, _hitT, _calmT, _think, _growlT = 8, _hurtT; Vector3 _dash;
    readonly List<(string name, string temp, float s, float s2)> _eaten = new();
    ItemNode? _food; PlayerController? _friend; ScpBody _body = null!; StaticBody3D _shield = null!; CollisionShape3D _shieldShape = null!;
    readonly AnnexWorld.Walker _walk = new() { Door = d => d.Open };

    public override (Vector3 eye, Vector3 at) Photo => (EggAt + new Vector3(-1.9f, 0, -3.6f), EggAt + new Vector3(0, 1.15f, 0));
    public override float? PhotoFov => 40;
    bool Hostile => _mood <= -1; float Size => Mathf.Lerp(0.24f, 1f, Mathf.Sqrt(_mass));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("concretewall.jpg"), H);
        foreach (var (x, z) in new[] { (-3f, 3f), (3f, 3f), (-3f, 9f), (3f, 9f), (0f, 13f) }) Kit.Light(new Vector3(x, H - 0.15f, z), new Color(0.95f, 0.95f, 1f), 1.5f, 11);
        Model("cradle121", EggAt, 0, true); _egg = Model("egg121", EggAt + new Vector3(0, 0.42f, 0), 0, true);
        ClickBox(EggAt + new Vector3(0, 1.3f, 0), new Vector3(0.75f, 1.0f, 0.75f), 2.6f, () => { if (Inv.SelectedItem is { } it) Feed(it); else Say("Chair legs, drawer fronts, the arm of a sofa, packed as tightly as brick. It's warm. It smells of somebody's house.", 5); }, () => !_awake && !_dead).Takes(Offered);
        // the model of the town
        Model("town121", new Vector3(-hw + 1.3f, 0, 5.2f), -90, true);
        WallMount(Kit.Plate("CONTAINMENT SITE-83 AND TOWN\nSCALE 1:1000 - HOUSE 0412 IN FLIGHT", new Vector3(-hw + 0.004f, 1.9f, 5.2f), 90, 1.2f, AnnexPlates.Style.White), "121 town");
        // Iota-71
        for (int i = 0; i < 3; i++) Model("locker", new Vector3(hw - 0.35f, 0, 2.4f + i * 0.93f), 90, true);
        WallMount(Kit.Plate("SITE TASK FORCE IOTA-71\n\"HOME WRECKERS\"", new Vector3(hw - 0.004f, 2.4f, 3.8f), 270, 1.2f, AnnexPlates.Style.Black), "121 iota");
        Model("wreckers121", new Vector3(hw - 0.45f, 0, 5.9f), 90, true);
        WallMount(Kit.Plate("DO NOT FEED\nREMOVE ALL SHARP OBJECTS\nBEFORE APPROACHING", new Vector3(0, 2.6f, Depth - 0.004f), 180, 1.4f, AnnexPlates.Style.Danger), "121 feed");
        Model("desk", new Vector3(3.2f, 0, 1.0f), 180, true); Doc("Document SCP-121", DocText, new Vector3(2.9f, 0.79f, 1.1f)); Doc("Iota-71 Field Notes", Field, new Vector3(3.5f, 0.79f, 1.12f));
        // loose furniture brought from the houses, for it to eat
        foreach (var (n, x, z, y) in new[] { ("chair121", -2.6f, 12.4f, 30f), ("chair121", -1.4f, 13.4f, -50f), ("stool121", 0.4f, 13.2f, 0f), ("nightstand122", 1.9f, 13.6f, 10f), ("chair121", 3.4f, 12.6f, 140f), ("stool121", 4.3f, 13.3f, 0f), ("books121", -3.8f, 13.6f, 24f) }) _chairs.Add(Model(n, new Vector3(x, 0, z), y));

        _beast = new Node3D { Name = "Beast121", Visible = false }; A.AddChild(_beast);
        if (AnnexModels.Make("beast121") is { } m)
        {
            _beast.AddChild(m); _head = (Node3D)m.FindChild("Head", true, false)!;
            foreach (var l in new[] { "LegFL", "LegFR", "LegBL", "LegBR" }) _legs.Add((Node3D)m.FindChild(l, true, false)!);
            foreach (var b in m.FindChildren("Bit*", "Node3D", true, false)) _bits.Add((Node3D)b);
        }
        Grow(0);   // (its small self is how it's built, on every machine)
        AnnexRoomSync.Spawned.Add(_beast);
        _body = ScpBody.Make(_beast, "121", 1.7f, 0.6f); _body.IsAlive = () => _awake && !_dead; _body.CollisionLayer = 0; _body.OnShot = d => Hurt(d); _body.OnPunched = (_, _) => Hurt(6);
        // something solid to stand behind (layer 1 stops bullets and sight, like a wall)
        _shield = new StaticBody3D { Name = "Shield121", CollisionLayer = 0, CollisionMask = 0 }; _shieldShape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.0f, 1.7f, 1.7f) }, Position = new Vector3(0, 0.95f, 0) }; _shield.AddChild(_shieldShape); _beast.AddChild(_shield);
        _p = W(EggAt); _yaw = Mathf.DegToRad(RootYawDeg);
        var spot = new Node3D { Position = new Vector3(0, 1.0f, -0.7f) }; _beast.AddChild(spot);
        A.AddClickable(this, spot, 3f, () => { if (Inv.SelectedItem is { } it) Feed(it); else Say(Hostile ? "It doesn't want to be touched." : "You lay a hand on it. Under the wood something is going slowly up and down, like breathing.", 4); }, () => _awake && !_dead).Takes(Offered).Roams = true;
        var t = NpcHuman.AddThreat(_beast, true, _body, () => _awake && !_dead && Hostile); t.Label = "121"; t.Nav = true;
        NavMarks.Add(_beast, "121", () => _beast.Visible && !_dead && !(_awake && Hostile));   // calm too: it gets about all the same (user 2026-12-27)
    }

    // ---------------------------------------------------------------- food

    static float Mood(ItemNode i)
    {
        string t = i.Data.TempName, n = i.Data.Template.Name;
        if (Guns.IsGun(t) || Guns.IsAmmo(t) || NpcHuman.WeaponItems.Contains(t) || t is "revolver093" or "cutter117" or "hand" or "hand2") return -1.6f;
        if (n.StartsWith("SCP-") || t.StartsWith("scp")) return -1.1f;
        if (t is "paper" or "adoc" or "oldpaper" || t.StartsWith("comic") || t is "toy053" or "sandwich119" or "fruit124" or "meal114" or "cupcake066" or "ration081" or "candy124" or "lettuce111" or "cereal093" or "apple026") return 0.9f;
        return 0.25f;
    }

    /// <summary>Used from the inventory while looking at it: only what couldn't be held out to it any other way (food, batteries).</summary>
    bool Offered(ItemNode i) { if (Mood(i) < 0.5f && (Inventory.CanUse(i.Data.TempName) || Mood(i) < 0 || i.Data.InvSlots > 0)) return false; Feed(i); return true; }

    void Feed(ItemNode it)
    {
        string name = it.Data.Template.Name; float m = Mood(it);
        if (it.Data.InvSlots > 0 || it.Data.TempName.StartsWith("key")) { Inv.SelectedItem = null; Say("It turns the thing over once and pushes it back into your hand.", 4); return; }
        Swallow(it);
        Say(m < -1 ? $"The {name} is dragged in between the boards. Something inside it grinds, and does not stop grinding." : m > 0.5f ? $"The {name} is taken from your hand, quite gently, and folded away inside." : $"It takes the {name}, and it fits it in somewhere.", 5);
        if (m > 0) _friend = Player;
        if (Hostile && _awake && m < 0) { _friend = null; _hitT = Mathf.Max(_hitT, 1.1f); _growlT = 6; Sfx.Play3D(_beast, AnnexMesh.AssetPath("growl065_1.wav"), 18, 1f); }
        if (!_awake) Wake();
    }

    void Swallow(ItemNode it)
    {
        // one weapon is enough, however many chairs it has had (user 2026-12-23: "giving 121 a gun did not make him hostile")
        float m = Mood(it); _mood = Mathf.Clamp(m <= -1.5f ? Mathf.Min(_mood + m, -1.6f) : _mood + m, -5, 5); _eaten.Add((it.Data.Template.Name, it.Data.TempName, it.Data.State, it.Data.State2));
        if (Log) GD.Print($"[121] eats {it.Data.Template.Name}: mood {_mood:0.0} mass {_mass:0.00}");
        AnnexVoid.RemoveItem(A, it); Grow(0.09f); _eatT = 0.7f;
        Sfx.Play3D(_awake ? _beast : _egg, AnnexMesh.AssetPath("creak121.wav"), 10, 0.8f);
    }

    void Grow(float n)
    {
        float was = _hpMax; _mass = Mathf.Min(1, _mass + n); _hpMax = 300 + 700 * _mass; _hp += _hpMax - was;
        for (int i = 0; i < _bits.Count; i++) { bool v = i < 5 + _mass * (_bits.Count - 5) + 0.01f; if (_bits[i].Visible != v) _bits[i].Visible = v; }
        _beast.Scale = Vector3.One * Size;
    }

    public override bool CanBreach => true;
    public override bool ForceBreach() { if (_awake || _dead) return false; Wake(); return true; }
    void Wake()
    {
        _awake = true; _egg.Visible = false; foreach (var c in _egg.FindChildren("*", "CollisionShape3D", true, false)) ((CollisionShape3D)c).Disabled = true;
        _p = W(EggAt + new Vector3(0, 0, -1.7f)); _beast.Visible = true; _body.CollisionLayer = 8; Grow(0.02f); Place();
        Sound(AnnexMesh.AssetPath("creak121.wav"), EggAt + Vector3.Up, 18, 1f);
        SayNear(W(EggAt), "The egg unfolds. A drawer front, two chair legs and part of a sofa get to their feet.", 6, 12);
        if (Log) GD.Print($"[121] awake, mood {_mood:0.0}");
    }

    void Hurt(float d)
    {
        if (!_awake || _dead) return;
        _hp -= d; _hurtT = 0.2f; Sfx.Play3D(_beast, "SFX\\General\\BulletHit.ogg", 10);
        if (_hp > 0) { if (_mood > -1 && _hp < _hpMax * 0.5f && Rand(0, 3) == 0) _mood -= 0.5f; return; }
        Fall();
    }

    void Fall()
    {
        _dead = true; _awake = false; _body.CollisionLayer = 0; _shield.CollisionLayer = 0; _beast.Visible = false;
        var heap = new Node3D { Name = "Heap121" }; A.AddChild(heap); if (AnnexModels.Make("heap121") is { } m) { m.Scale = Vector3.One * Mathf.Max(0.4f, Size); heap.AddChild(m); } heap.GlobalPosition = _p; AnnexRoomSync.Spawned.Add(heap); _heapAt = _p;
        Sound(AnnexMesh.AssetPath("smash115.wav"), L(_p), 20, 0.8f);
        int k = 0;
        foreach (var (n, t, s, s2) in _eaten)
        {
            float a = k++ * 2.4f; var at = AnnexWorld.Step(A, _p, _p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2, 0.5f + 0.1f * (k % 6)); var b = ToBlitz(at + Vector3.Up * 0.4f);
            var it = Facility.SpawnItem(n, t, b.X, b.Y, b.Z); it.Data.State = s; it.Data.State2 = s2;
        }
        SayNear(_p + Vector3.Up, _eaten.Count > 0 ? "It comes apart all at once. Everything it ever swallowed goes rolling across the floor." : "It comes apart all at once: only furniture, after all.", 6, 12);
        if (Log) GD.Print($"[121] dead, gives back {_eaten.Count}");
        _eaten.Clear();
    }
    Vector3? _heapAt;

    // ---------------------------------------------------------------- what it does

    ItemNode? NearFood()
    {
        ItemNode? best = null; float bd = 7;
        foreach (var i in Facility.Items)
        {
            if (i.Data.Picked || i.Flying || i.TiedDown || !i.Visible) continue;
            float d = i.GlobalPosition.DistanceTo(_p); if (d >= bd) continue;
            string t = i.Data.TempName; if (t.StartsWith("key") || t.StartsWith("scp") || i.Data.Template.Name.StartsWith("SCP-") || i.Data.InvSlots > 0 || t is "adoc" or "paper") continue;      // what somebody may still need is left alone; it can be fed on purpose
            if (A.Modules.Any(m => m != this && m.InsideLocal(m.L(i.GlobalPosition)))) continue;
            if (!AnnexWorld.Clear(A, _p + Vector3.Up * 0.4f, i.GlobalPosition + Vector3.Up * 0.2f)) continue;
            bd = d; best = i;
        }
        return best;
    }

    public override void Ridden(Node3D body, float moved, float ft) { _p = body.GlobalPosition; Gait(moved, ft); }
    public override void Tick(float ft)
    {
        if (Annex.PhotoMode || _dead) return;
        float dt = ft / 70f;
        if (!_awake)
        {
            if ((_wake -= ft) <= 0) Wake();
            else if (_wake < 70 * 20) _egg.Rotation = new Vector3(0, 0, Mathf.Sin(_wake * 0.15f) * 0.015f);
            return;
        }
        _eatT -= dt; _hitT -= dt; _hurtT -= dt; _calmT -= dt;
        if (_ev) { EvTick(ft); return; }   // (its event room has it: EventRooms/Hooks.cs)
        if ((_think -= dt) <= 0) { _think = 1; Think(); }
        float speed = 0; Vector3 goal = _p;
        var prey = Hostile ? AnnexWorld.Nearest(A, _p, 14, p => p.Npc == null || ScpAttack.NumberOf(p.Npc) == null) : null;
        if (_charge >= 0) { Charging(dt); return; }
        if (_food != null && (!GodotObject.IsInstanceValid(_food) || _food.Data.Picked)) _food = null;
        // the furniture in its own hall first
        Node3D? ch = _chairsEaten < _chairs.Count && InsideLocal(L(_p)) ? _chairs.Skip(_chairsEaten).First() : null;
        if (prey is { } v)
        {
            goal = v.At; speed = 1.5f; float d = Flat(v.At, _p);
            if (d is < 6.5f and > 1.6f && _hitT <= 0 && AnnexWorld.Clear(A, _p + Vector3.Up * 0.6f, v.At)) { _charge = 0; _dash = ((v.At - _p) with { Y = 0 }).Normalized(); Sfx.Play3D(_beast, AnnexMesh.AssetPath("growl065_0.wav"), 16, 1f); return; }
            if (d < 1.0f + 0.4f * Size && _hitT <= 0) { Strike(v, 0.3f); _hitT = 1.6f; }
        }
        else if (_food != null) { goal = _food.GlobalPosition; speed = 1.1f; if (Flat(goal, _p) < 0.7f) { Swallow(_food); _food = null; } }
        else if (ch != null) { goal = ch.GlobalPosition; speed = 1.0f; if (Flat(goal, _p) < 0.8f) { ch.Visible = false; _chairsEaten++; if (!Hostile) _mood += 0.15f; _eatT = 0.7f; Grow(0.055f); Sfx.Play3D(_beast, AnnexMesh.AssetPath("creak121.wav"), 10, 0.7f); } }
        else if (!Hostile && Friend() is { } f)
        {
            // gentle: it comes along, and it puts itself between its friend and whoever is shooting at them
            var foe = NpcHuman.All.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.FightsPlayer && h.GlobalPosition.DistanceTo(f.GlobalPosition) < 14);
            float d = Flat(f.GlobalPosition, _p);
            if (foe != null) { var to = ((foe.GlobalPosition - f.GlobalPosition) with { Y = 0 }).Normalized(); goal = f.GlobalPosition + to * 1.9f; speed = 2.6f; if (Flat(goal, _p) < 0.3f) speed = 0; }
            else if (d > 3) { goal = f.GlobalPosition; speed = Mathf.Min(2f, 0.7f + d * 0.18f); }
        }
        else { goal = _goal; speed = Flat(_goal, _p) > 1.2f ? 0.7f : 0; }
        if (speed > 0) Move(goal, speed * dt, ft); else Gait(0, ft);
        bool solid = !Hostile && Size > 0.55f && Players.NearestDistance(_p + Vector3.Up * 0.6f) > 1.25f;
        uint want = solid ? 1u : 0;
        if (solid && _shieldShape.Shape is BoxShape3D box)
        {
            // 2.5 m tall whatever its size: a guard fires from 2.1 m at the eyes, and shot over the back of anything smaller
            float h = 2.5f / Size;
            if (Mathf.Abs(box.Size.Y - h) > 0.02f) { box.Size = new Vector3(1.0f, h, 1.7f); _shieldShape.Position = new Vector3(0, h / 2 + 0.1f, 0); }
        }
        if (_shield.CollisionLayer != want) _shield.CollisionLayer = want;
        if ((_growlT -= dt) <= 0) { _growlT = Rnd(7, 14); Sfx.Play3D(_beast, AnnexMesh.AssetPath("creak121.wav"), 9, 0.4f); }
        Place();
    }

    PlayerController? Friend() => _friend != null && GodotObject.IsInstanceValid(_friend) && _friend.KillTimer >= 0 && Mathf.Abs(_friend.GlobalPosition.Y - _p.Y) < 3 && _friend.GlobalPosition.DistanceTo(_p) < 30 ? _friend
        : Players.Nearest(_p) is { } n && n.GlobalPosition.DistanceTo(_p) < 9 ? _friend = n : null;

    void Think()
    {
        _food = _food ?? (_mass < 1 || _mood < 1 ? NearFood() : null);
        if (Flat(_goal, _p) < 1.5f || _goal == Vector3.Zero)
        {
            if (Facility.Waypoints.Count == 0) { _goal = W(new Vector3(Rnd(-3, 3), 0, Rnd(3, 11))); return; }
            for (int i = 0; i < 12; i++) { var b = Facility.Waypoints[Rng.Next(Facility.Waypoints.Count)]; var q = new Vector3(b.X * K, b.Y * K, -b.Z * K); if (Mathf.Abs(q.Y - _p.Y) < 2 && q.DistanceTo(_p) < 35) { _goal = q; break; } }
        }
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    void Move(Vector3 goal, float dist, float ft)
    {
        uint keep = _shield.CollisionLayer; _shield.CollisionLayer = 0;      // not in its own way
        var n = _walk.Advance(A, _p, goal, dist, ft); var d = n - _p; d.Y = 0;
        _p = new Vector3(n.X, AnnexWorld.Floor(A, n + Vector3.Up * 0.3f), n.Z); _shield.CollisionLayer = keep;
        if (d.LengthSquared() > 1e-8f) _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(-d.X, -d.Z), 0.08f * ft);
        Gait(d.Length(), ft);
    }

    void Gait(float moved, float ft)
    {
        _gait += moved / Mathf.Max(0.25f, Size) * 4.2f; bool on = moved > 1e-5f; float a = on ? 0.38f : 0;
        for (int i = 0; i < _legs.Count; i++) { float ph = _gait + (i is 0 or 3 ? 0 : Mathf.Pi); _legs[i].Rotation = new Vector3(Mathf.Lerp(_legs[i].Rotation.X, Mathf.Sin(ph) * a, 0.3f), 0, 0); }
        float dip = _eatT > 0 ? Mathf.Sin(_eatT / 0.7f * Mathf.Pi) * 0.7f : 0;
        _head.Rotation = new Vector3(Mathf.Lerp(_head.Rotation.X, -dip + Mathf.Sin(Time.GetTicksMsec() / 900f) * 0.06f + (Hostile ? -0.2f : 0), 0.15f), Mathf.Sin(Time.GetTicksMsec() / 1700f) * 0.15f, 0);
    }

    void Charging(float dt)
    {
        float was = _charge; _charge += dt;
        if (_charge < 0.55f) { Gait(0, dt * 70); _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(-_dash.X, -_dash.Z), 0.2f); Place(); return; }
        var from = _p; float step = 5.6f * dt; var n = AnnexWorld.Step(A, _p, _p + _dash * 2, step, 0.4f, 0.35f);
        bool stopped = Flat(n, from) < step * 0.4f; _p = new Vector3(n.X, AnnexWorld.Floor(A, n + Vector3.Up * 0.3f), n.Z); Gait(Flat(n, from), dt * 70); Place();
        foreach (var pr in AnnexWorld.Living(A).ToList()) if (Flat(pr.At, _p) < 0.55f + 0.45f * Size && Mathf.Abs(pr.At.Y - _p.Y) < 1.8f && _hitT <= 0 && (pr.Npc == null || ScpAttack.NumberOf(pr.Npc) == null)) { Strike(pr, 0.75f * Mathf.Max(0.5f, Size) + 0.2f); _hitT = 2.4f; stopped = true; break; }
        if (stopped || _charge > 2.1f) { _charge = -1; _hitT = Mathf.Max(_hitT, 1.8f); if (stopped) { Sound(AnnexMesh.AssetPath("clunk087.wav"), L(_p), 16, 1f); NpcHuman.Noise(_p, 18); } }
    }

    void Strike(AnnexWorld.Prey v, float n)
    {
        Sfx.Play3D(_beast, "SFX\\General\\BodyFall.ogg", 12, 1f);
        if (v.Npc is { } h) { h.Hurt(n * 70); if (Log) GD.Print($"[121] hits {h.Name}: hp {h.Health:0}"); return; }
        Player.Injuries += n * Player.Through(0.6f); Player.CameraShake = Mathf.Max(Player.CameraShake, 5); Player.HurtBy(DeathKind.Pounce, _p);
        Say("A dining table hits you at the speed of a car.", 3);
        if (Player.Injuries > 4) Player.KillAs(DeathKind.Pounce, _p, "Subject D-9341: killed by blunt force. Splinters recovered from the wounds were matched to a three-piece suite.");
        if (Log) GD.Print($"[121] hits the player: {Player.Injuries:0.0}");
    }

    void Place()
    {
        float bob = Mathf.Abs(Mathf.Sin(_gait)) * 0.03f * Size;
        _beast.GlobalPosition = _p + Vector3.Up * bob; _beast.GlobalRotation = new Vector3(0, _yaw, _hurtT > 0 ? 0.04f : 0); _beast.Scale = Vector3.One * Size;
    }

    public override IEnumerable<Vector3>? CoastBodies => _awake ? new[] { _p } : null;
    static string Enc(string s) => Uri.EscapeDataString(s);
    public override void SaveLive(Dictionary<string, string> into)
    {
        into["Annex121.s"] = FormattableString.Invariant($"{(_awake ? 1 : 0)};{(_dead ? 1 : 0)};{_wake};{_mass};{_mood};{_hp};{_p.X};{_p.Y};{_p.Z};{_chairsEaten};{_friend?.Slot ?? -1};{_yaw}");
        into["Annex121.e"] = string.Join("|", _eaten.Select(e => FormattableString.Invariant($"{Enc(e.name)};{e.temp};{e.s};{e.s2}")));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        static float N(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        if (from.TryGetValue("Annex121.e", out var es)) { _eaten.Clear(); foreach (var one in es.Split('|', StringSplitOptions.RemoveEmptyEntries)) { var g = one.Split(';'); _eaten.Add((Uri.UnescapeDataString(g[0]), g[1], N(g[2]), N(g[3]))); } }
        if (!from.TryGetValue("Annex121.s", out var s)) return; var f = s.Split(';'); if (f.Length < 11) return;
        bool awake = f[0] == "1"; _dead = f[1] == "1"; _wake = N(f[2]); _mood = N(f[4]); _chairsEaten = int.Parse(f[9]); for (int i = 0; i < _chairsEaten && i < _chairs.Count; i++) _chairs[i].Visible = false;
        if (awake && !_awake) { Wake(); } _mass = 0; Grow(N(f[3])); _hp = N(f[5]); _p = new Vector3(N(f[6]), N(f[7]), N(f[8])); _friend = Players.All.FirstOrDefault(p => p.Slot == int.Parse(f[10]));
        if (f.Length > 11) _yaw = N(f[11]);
        if (awake) Place();
        if (_dead) { _egg.Visible = false; foreach (var c in _egg.FindChildren("*", "CollisionShape3D", true, false)) ((CollisionShape3D)c).Disabled = true; var heap = new Node3D { Name = "Heap121" }; A.AddChild(heap); if (AnnexModels.Make("heap121") is { } m) { m.Scale = Vector3.One * Mathf.Max(0.4f, Size); heap.AddChild(m); } heap.GlobalPosition = _p; }
    }
    public override string Describe() => $"{(_dead ? "dead" : _awake ? "awake" : $"egg {_wake / 70:0}s")} mass {_mass:0.00} mood {_mood:0.0} hp {_hp:0}/{_hpMax:0} at {L(_p):0.0} eaten {_eaten.Count} chairs {_chairsEaten} charge {_charge:0.0} shield {_shield.CollisionLayer}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 112;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 121 {arg}: {s}");
        _tst++;
        ItemNode Give(string n, string t, float st = 0) { var b = ToBlitz(Player.GlobalPosition); var i = Facility.SpawnItem(n, t, b.X, b.Y, b.Z); i.Data.State = st; Inv.PickItem(i); return i; }
        if (_tst == 1) Player.Teleport(W(new Vector3(-1.5f, 0.7f, 5)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "wake": if (_tst == 1) Wake(); if (_tst is 2 or 60 or 110) P(Describe()); break;
            case "gentle": if (_tst == 1) { Feed(Give("Sandwich", "sandwich119")); Feed(Give("Bread and Dates", "meal114")); _chairsEaten = _chairs.Count; Player.Teleport(W(new Vector3(-4, 0.7f, 1.6f)), 0); } if (_tst is 2 or 40) P($"{Describe()} {Flat(_p, Player.GlobalPosition):0.0} m from the player, injuries {Player.Injuries:0.0}"); break;
            case "angry": if (_tst == 1) { Feed(Give("P90", "p90", 20)); Grow(0.5f); } if (_tst is 2 or 25 or 50) P($"{Describe()} injuries {Player.Injuries:0.0}"); break;
            case "play":      // the gun held out with a real click
                if (_tst == 1) { Wake(); _chairsEaten = _chairs.Count; _mood = 1.05f; Grow(0.4f); }
                if (_tst == 2) { Inv.SelectedItem = Give("P90", "p90", 20); P(A.PressAt(_beast.ToGlobal(new Vector3(0, 1f, -0.7f))) + $": mood {_mood:0.0} hostile {Hostile} holding {Inv.SelectedItem?.Data.TempName ?? "nothing"}"); } if (_tst == 14) P($"{Describe()} injuries {Player.Injuries:0.0}"); break;
            case "gun":      // the user's case: awake, every chair eaten, fed twice, then a P90 out of the hand
                if (_tst == 1) { Wake(); _chairsEaten = _chairs.Count; _mood = 1.05f; Grow(0.4f); Feed(Give("Sandwich", "sandwich119")); Inv.SelectedItem = Give("P90", "p90", 20); P($"before: mood {_mood:0.0} holding {Inv.SelectedItem?.Data.TempName}"); Feed(Inv.SelectedItem!); P($"after: mood {_mood:0.0} hostile {Hostile} holding {Inv.SelectedItem?.Data.TempName ?? "nothing"}"); }
                if (_tst == 14) P($"{Describe()} injuries {Player.Injuries:0.0}"); break;
            case "kill": if (_tst == 1) { Feed(Give("P90", "p90", 20)); Feed(Give("First Aid Kit", "firstaid")); _body.Shot(5000); P(Describe()); } if (_tst == 4) P($"on the floor: {string.Join(", ", Facility.Items.Where(i => !i.Data.Picked && i.GlobalPosition.DistanceTo(_p) < 2.5f).Select(i => $"{i.Data.Template.Name} {i.Data.State:0}"))}"); break;
            case "loose": if (_tst == 1) { Wake(); _chairsEaten = _chairs.Count; var i = Give("First Aid Kit", "firstaid"); Inv.DropItem(i); i.GlobalPosition = W(new Vector3(2, 0.3f, 6)); var g = ToBlitz(i.GlobalPosition); i.Data.X = g.X; i.Data.Y = g.Y; i.Data.Z = g.Z; } if (_tst == 30) P(Describe()); break;
            case "shield": if (_tst == 1) { _mood = 2; Wake(); _chairsEaten = _chairs.Count; Grow(0.8f); _friend = Player; Player.Teleport(W(new Vector3(0, 0.7f, 2.2f)), 0); _tn = Human(NpcHuman.Kind.Guard, new Vector3(0, 0, 13.5f), 0, "Agent Test"); _tn.MakeAutonomous(HumanRole.Guard, _tn.GlobalPosition, 3); _p = W(new Vector3(0.6f, 0, 4.4f)); } if (_tst == 4) _tn!.AttackPlayer(); if (_tst is 5 or 6 or 7 or 9 or 12 or 30 or 60) P($"{Describe()} guard {_tn!.GoalName} clear shot {A.GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(_tn.GlobalPosition + Vector3.Up * 1.5f, Player.Camera.GlobalPosition, 1))} injuries {Player.Injuries:0.0} dead {Player.KillTimer < 0}"); break;
            case "look": if (_tst == 1) { _mood = 1; Wake(); _chairsEaten = 3; Grow(1); _p = W(new Vector3(0.6f, 0, 6.6f)); _yaw = Mathf.DegToRad(RootYawDeg + 35); Place(); _dead = true; } break;
            case "small": if (_tst == 1) { _mood = 1; Wake(); Grow(0.1f); _p = W(new Vector3(0.6f, 0, 5.4f)); _yaw = Mathf.DegToRad(RootYawDeg + 35); Place(); _dead = true; } break;
        }
    }

    const string DocText = @"Item #: SCP-121

Object Class: Euclid

Special Containment Procedures: SCP-121 is an evacuated town in Colorado, enclosed by Containment Site-83. The object in this hall is a single recovered SCP-121-1 core. It is kept on a cradle in a bare concrete room. Nothing loose is to be left within ten metres of it. Site Task Force Iota-71 (""Home Wreckers"") attends whenever it is moved.

Description: Buildings in SCP-121 come away from their foundations now and then and rise into the air, 45 metres or more. Their doors lock and their furniture barricades the way in. After ten weeks or longer they fall.

In the wreckage there is always an egg, about 1.2 by 1.2 by 2 metres, packed out of the furniture of the house. It draws things to itself, builds a body out of them, and gets up. In the town they reach nine metres. We believe that this one would be limited by the ceiling.

Most are docile. They wander, they stand in doorways, they follow people about. Some are not. Firearms, blades and, on one occasion, a stuffed bear's head have been found inside the ones that were not.

It does not need to eat. It eats in order to be bigger.";

    const string Field = @"IOTA-71 FIELD NOTES

- What goes in is what comes out. Chairs, books, somebody's dinner: big dumb friendly lump. Follows you round like a dog. Sergeant Hale had one that stood between him and a brush fire.
- One kitchen knife and it's a different animal.
- NEVER let it get at your rifle. You will meet your rifle again.
- They're only furniture. Enough rounds and they fall apart, and everything it swallowed falls out, not a scratch on it. Got my watch back.
- If it stands in a door, it's not blocking you. It thinks it's a door.
- We don't shoot the nice ones unless the order's in writing.";
}
