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
/// SCP-199 "Spy Ferns" (Photosynthetic and MisterFlames, rewritten by notgull). User-approved card 2026-12-22: ferns whose bladders fill with gas, let go, drift about after people, and report on them by radio, in Mandarin, in a
/// high man's voice: how many, where, armed or not. Hold a radio near one and you hear it. So do the guards, and they come and look. Pop it; or carry a flower, and it keeps away. The green ones are full of acid, and burn.
/// The lines are plain radio talk, properly said (tools/annex_assets/voice199.py), with subtitles; nothing is made of the language.
/// </summary>
public sealed class Scp199 : AnnexModule
{
    public override string Number => "199";
    public override string Title => "Spy Ferns";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 9.0f;
    public override float Depth => 11.4f;
    public override int EntranceKey => 2;   // the log is Level 2

    public const string Flower = "flower199"; const float H = 3.6f, Z1 = 3.8f; const int Most = 7; static readonly Vector3 Hole = new(4.5f, 2.55f, 8.2f), Vase = new(-3.3f, 0.79f, 0.98f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.4f, 1.5f, 8.6f), new Vector3(0, 1.62f, Depth)); public override float? PhotoFov => 40;
    public static void RegisterItems() => ItemTemplates.Register("Cut Flower", Flower, "annexgen:flower199", "annexgen:icon:flower199", "", 1f / Units.BlitzToMeters).Snd(0);

    static readonly Dictionary<string, string> Lines = new()
    {
        ["launch"] = "Launch successful. Climbing.", ["one"] = "Target found. One person.", ["two"] = "Target found. Two people.", ["many"] = "Target found. Many people.", ["armed"] = "Target is armed. Keeping distance.", ["unarmed"] = "Target is not armed.", ["corridor"] = "Position: corridor.", ["chamber"] = "Position: containment chamber.", ["office"] = "Position: offices.",
        ["follow"] = "Continuing to follow.", ["flower"] = "Flower sighted. Withdrawing. Withdrawing.", ["nobody"] = "No target. Continuing to observe.", ["ripe"] = "It is time. Goodbye, comrades.", ["monster"] = "That is not a person. Repeat, that is not a person.",
    };

    // ---------------------------------------------------------------- the balloons

    sealed class Bag { public Node3D N = null!; public ScpBody Body = null!; public bool Green, Out, Dead; public float Age, Life, Say, Turn, Ph; public Vector3 Goal, At; public AnnexWorld.Walker Walk = new(); public PlayerController? P; public NpcHuman? H; public readonly Queue<string> Queue = new(); public string Now = ""; public float Talk; public bool Told; }
    readonly Bag[] _bags = new Bag[Most]; float _t, _grow = 6, _alert; bool _power, _patched; readonly List<(NpcHuman h, float t)> _sent = new();
    int Loose => _bags.Count(b => b.N.Visible && b.Out);
    static bool Carries(PlayerController p) => p.Act?.Inventory is { } i && i.Slots.Any(s => s?.Data.TempName == Flower);
    static bool Armed(PlayerController p) => p.Act?.Inventory is { } i && i.Slots.Any(s => s != null && (Guns.IsGun(s.Data.TempName) || s.Data.TempName is "scp034" or "knife" or "sword143" or "revolver093"));

    void Grow(bool green, Vector3 at, bool loose)
    {
        var b = _bags.FirstOrDefault(x => !x.N.Visible && x.Green == green) ?? _bags.FirstOrDefault(x => !x.N.Visible); if (b == null) return; b.Dead = false; b.Out = loose; b.Age = 0; b.Life = Rnd(240, 420); b.Say = Rnd(5, 9); b.Turn = 0; b.P = null; b.H = null; b.Queue.Clear(); b.Talk = 0; b.Now = ""; b.Told = false; b.N.GlobalPosition = at; b.At = at; b.Goal = at; b.N.Visible = true; b.Queue.Enqueue("launch"); if (Log) GD.Print($"[199] one lets go ({(b.Green ? "green" : "plain")}{(loose ? ", loose" : "")})");
    }
    void Pop(Bag b, bool fire)
    {
        if (b.Dead || !b.N.Visible) return; b.Dead = true; var at = b.N.GlobalPosition; b.N.Visible = false; Fx(b.Green ? fire ? "boom" : "acid" : "pop", at.X, at.Y, at.Z); if (Log) GD.Print($"[199] {(b.Green ? "green" : "plain")} one gone{(fire ? " in flames" : "")} at {at:0.0}"); if (!b.Green) return; float r = fire ? 3.6f : 1.7f;
        foreach (var p in Players.All) if (p.KillTimer >= 0 && Near(p.GlobalPosition, at, r)) { using var f = Players.FocusOn(p); if (fire) { p.Injuries += p.WearingVest > 0 ? 1.1f : 1.7f; p.CameraShake = 14; } bool suit = p.WearingHazmat > 0; if (!suit) { _burn = Mathf.Max(_burn, fire ? 7 : 12); p.Injuries += 0.25f; } p.HurtBy(DeathKind.Default, at); Say(suit ? "It runs down the outside of the suit, smoking." : fire ? "The whole corridor goes green, and then it's on you." : "It comes down over your shoulders like warm rain, and then it starts to work.", 6); if (p.Injuries >= 4) p.KillAs(DeathKind.Default, at, Death); }
        foreach (var h in NpcHuman.All.ToList()) if (Live.Here(h) && !h.IsDead && !h.Vanished && ScpAttack.NumberOf(h) == null && Near(h.GlobalPosition, at, r)) { h.Hurt(fire ? 75 : 45); if (Live.Here(h)) h.Fear = 100; }
        foreach (var o in _bags) if (o != b && o.N.Visible && fire && o.N.GlobalPosition.DistanceTo(at) < r) Pop(o, true);
    }
    bool Near(Vector3 who, Vector3 at, float r) => new Vector2(who.X - at.X, who.Z - at.Z).Length() < r && Mathf.Abs(who.Y - at.Y) < 3.2f && AnnexWorld.Clear(A, at, who + Vector3.Up * 0.3f);
    const string Death = "\"Subject D-9341 was found beneath a burst specimen of SCP-199-B. Burns to the head and shoulders. A radio nearby was still receiving. Translation: 'Target is no longer moving.'\"";

    void Look(Bag b)
    {
        var me = b.N.GlobalPosition; b.P = null; b.H = null; float best = 16; foreach (var p in Players.All) { float d = p.GlobalPosition.DistanceTo(me); if (d < best && p.Huntable && AnnexWorld.Clear(A, me, p.GlobalPosition + Vector3.Up * 0.3f)) { best = d; b.P = p; } } best -= 3;
        foreach (var h in NpcHuman.All) if (Live.Here(h) && !h.IsDead && !h.Vanished && ScpAttack.NumberOf(h) == null) { float d = h.GlobalPosition.DistanceTo(me); if (d < best && AnnexWorld.Clear(A, me, h.GlobalPosition + Vector3.Up * 0.4f)) { best = d; b.H = h; b.P = null; } }
    }
    void Report(Bag b)
    {
        b.Say = Rnd(17, 26) * (b.Age > b.Life * 0.7f ? 0.6f : 1); var me = b.N.GlobalPosition; if (AnnexVoid.Monsters(A).Any(m => GodotObject.IsInstanceValid(m) && m.Visible && m != b.N && m.GlobalPosition.DistanceTo(me) < 10 && AnnexWorld.Clear(A, me, m.GlobalPosition + Vector3.Up))) { b.Queue.Enqueue("monster"); return; }
        if (b.P == null && b.H == null) { b.Queue.Enqueue("nobody"); return; } var at = b.P?.GlobalPosition ?? b.H!.GlobalPosition; int n = Players.All.Count(p => p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(at) < 6) + NpcHuman.All.Count(h => Live.Here(h) && !h.IsDead && !h.Vanished && h.GlobalPosition.DistanceTo(at) < 6);
        b.Queue.Enqueue(n <= 1 ? "one" : n == 2 ? "two" : "many"); var r = AnnexWorld.NearestRoom(A, at); b.Queue.Enqueue(A.Modules.Any(m => m is not EventRoom && m.InsideLocal(m.L(at))) ? "chamber" : r?.Zone == 3 ? "office" : "corridor"); b.Queue.Enqueue(b.P != null ? Armed(b.P) ? "armed" : "unarmed" : b.H!.Type == NpcHuman.Kind.Guard ? "armed" : "unarmed"); if (b.P != null) Alert(b.P);
    }
    /// <summary>The guards have radios too: the nearest couple who aren't busy go where it says.</summary>
    void Alert(PlayerController p)
    {
        if (_alert > 0) return; _alert = 30; var at = p.GlobalPosition; int k = 0; foreach (var g in NpcHuman.All.Where(h => Live.Here(h) && !h.IsDead && h.Type == NpcHuman.Kind.Guard && h.Autonomous && h.Chamber == null && !h.InParty && h.CompelAt == null && h.GlobalPosition.DistanceTo(at) is > 9 and < 48).OrderBy(h => h.GlobalPosition.DistanceSquaredTo(at)).Take(2)) { g.Compel(at, at); _sent.Add((g, 22)); k++; SayNear(g, $"{g.DisplayName} puts a hand to one ear, listens, and turns round.", 4); } if (Log) GD.Print($"[199] {k} guards sent to {at:0.0}{(k > 0 ? "" : "; " + string.Join(", ", NpcHuman.All.Where(h => Live.Here(h) && h.Type == NpcHuman.Kind.Guard && h.GlobalPosition.DistanceTo(at) < 60).Select(h => $"{h.DisplayName} {h.GlobalPosition.DistanceTo(at):0} m auto {h.Autonomous} chamber {h.Chamber != null} party {h.InParty} dead {h.IsDead}")))}");
    }
    void Guards(float dt)
    {
        _alert -= dt; for (int i = _sent.Count - 1; i >= 0; i--) { var (h, t) = _sent[i]; t -= dt; if (!Live.Here(h) || h.IsDead) { _sent.RemoveAt(i); continue; } bool there = h.CompelAt is { } c && h.GlobalPosition.DistanceTo(c) < 2.5f || Players.All.Any(p => p.Huntable && p.GlobalPosition.DistanceTo(h.GlobalPosition) < 11 && AnnexWorld.Clear(A, h.GlobalPosition + Vector3.Up * 0.5f, p.GlobalPosition + Vector3.Up * 0.3f)); if (t <= 0 || there) { h.CompelAt = null; _sent.RemoveAt(i); } else _sent[i] = (h, t); }
    }
    void Fly(Bag b, float ft, float dt)
    {
        var me = b.N.GlobalPosition; b.Age += dt; b.Ph += dt; if (b.Age > b.Life && !b.Told) { b.Told = true; b.Queue.Clear(); b.Queue.Enqueue("ripe"); b.Talk = 0; b.Life = b.Age + 5; } else if (b.Told && b.Age > b.Life) { Pop(b, false); return; }
        if ((b.Turn -= dt) <= 0) { b.Turn = 1.2f; Look(b); if (b.P is { } q && Carries(q) && q.GlobalPosition.DistanceTo(me) < 7) { if (!b.Queue.Contains("flower") && b.Now != "flower") { b.Queue.Clear(); b.Queue.Enqueue("flower"); } b.Goal = me + (me - q.GlobalPosition) with { Y = 0 }; b.Goal = AnnexWorld.Somewhere(A, me with { Y = AnnexWorld.Floor(A, me) + 0.1f }, d => d.Open, 7, 30) ?? b.Goal; b.P = null; b.H = null; b.Turn = 9; b.Say = 30; } else if (b.P != null || b.H != null) { var at = b.P?.GlobalPosition ?? b.H!.GlobalPosition; float a = b.Ph * 0.25f + Array.IndexOf(_bags, b) * 1.7f; b.Goal = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (b.Green ? 0.5f : 1.5f); } else if (new Vector2(b.Goal.X - me.X, b.Goal.Z - me.Z).Length() < 1.4f || Rand(0, 25) == 0) b.Goal = AnnexWorld.Somewhere(A, me with { Y = AnnexWorld.Floor(A, me) + 0.1f }, d => d.Open, 6, 34) ?? me; }
        if ((b.Say -= dt) <= 0 && b.Queue.Count == 0 && !b.Told) Report(b);
        if (!b.Out) { var l = L(me); l.Y = Mathf.MoveToward(l.Y, H - 0.5f, dt * 0.28f); l.X += Mathf.Sin(b.Ph * 0.6f) * dt * 0.12f; if (_power && l.Y > H - 0.62f) { Fx("zap", me.X, me.Y, me.Z); Pop(b, b.Green); return; } if (!_power && !_patched && l.Y > 2.4f) { var to = Hole - l; l += to.Normalized() * dt * 0.35f; if (to.Length() < 0.3f) { b.Out = true; l = new Vector3(0.6f, 2.2f, -1.6f); b.At = W(l); b.Goal = b.At; if (Log) GD.Print("[199] one is out by the hole"); } } b.N.GlobalPosition = W(l); }
        else { float fl = AnnexWorld.Floor(A, me); var feet = new Vector3(me.X, fl + 0.1f, me.Z); float gap = new Vector2(b.Goal.X - me.X, b.Goal.Z - me.Z).Length(); var next = b.Walk.Advance(A, feet, b.Goal with { Y = AnnexWorld.Floor(A, b.Goal + Vector3.Up * 0.3f) + 0.1f }, (gap > 0.4f ? Mathf.Min(1.35f, 0.5f + gap * 0.2f) : 0) * dt, ft); var up = A.GetWorld3D().DirectSpaceState.Cast(Ray.Q(new Vector3(next.X, fl + 0.6f, next.Z), new Vector3(next.X, fl + 3.4f, next.Z), 1)); float c = up.Count > 0 ? ((Vector3)up["position"]).Y - fl : 3.4f, y = fl + Mathf.Min(c - 0.25f, b.Green ? 2.15f : 1.95f) + 0.07f * Mathf.Sin(b.Ph * 1.1f); b.N.GlobalPosition = new Vector3(next.X, Mathf.MoveToward(me.Y, y, dt * 0.5f), next.Z); }
        b.N.Rotation = new Vector3(0.12f * Mathf.Sin(b.Ph * 0.9f), b.Ph * 0.2f, 0.1f * Mathf.Cos(b.Ph * 0.7f)); float s = 0.95f + 0.18f * Mathf.Min(1, b.Age / 200); b.N.Scale = Vector3.One * s * (b.Told ? 1 + 0.12f * Mathf.Sin(b.Age * 18) : 1);
        if ((b.Talk -= dt) <= 0 && b.Queue.Count > 0) { b.Now = b.Queue.Dequeue(); b.Talk = 3.4f; Speak(b, b.Now); } else if (b.Talk <= 0) b.Now = "";
    }
    /// <summary>On the air: out of every radio that's on and in a hand within thirty metres, and the set on the desk; not through the cage once it's mended.</summary>
    void Speak(Bag b, string line)
    {
        var me = b.N.GlobalPosition; if (!b.Out && _patched) return; string wav = AnnexMesh.AssetPath($"radio199_{line}.wav"); Sound(wav, new Vector3(-3.2f, 1.0f, 2.35f), 7, 0.8f);
        foreach (var p in Players.All) { if (p.KillTimer < 0) continue; bool held = p.Act?.Inventory is { InvOpen: false, SelectedItem: { } s } && Radio.IsRadio(s.Data.TempName) && s.Data.State > 0; bool desk = L(p.GlobalPosition).DistanceTo(new Vector3(-3.2f, 1, 2.35f)) < 4; if (!held && !desk || held && !desk && p.GlobalPosition.DistanceTo(me) > 30) continue; using var f = Players.FocusOn(p); if (!desk) Sound(wav, L(p.GlobalPosition + Vector3.Up * 0.3f), 5, 0.9f); Say($"[Radio, in Mandarin] \"{Lines[line]}\"", 3.4f); }
    }

    // ---------------------------------------------------------------- you, the room

    float _burn; public override string[] Afflictions => new[] { "_burn" }; public override string[] PerPlayer => new[] { "_burn" };
    public override void PlayerTick(float ft) { float dt = ft / 70f; if (_burn <= 0 || Annex.PhotoMode) return; if (Player.KillTimer < 0) { _burn = 0; return; } _burn -= dt; Player.Injuries += 0.05f * dt; if (Player.Injuries >= 4) Player.KillAs(DeathKind.Default, null, Death); }
    void Grate() { _power = !_power; Fx("power", _power ? 1 : 0); Say(_power ? "The whole ceiling hums. Up in the corner something drifts against the grate and is gone with a crack." : "The ceiling goes quiet. The ferns don't mind at all.", 5); }
    void Patch() { if (_patched) { Say("Copper mesh, stapled over the hole. Nothing gets out, and nothing gets heard.", 4); return; } Fx("patch"); Say("You fold the loose mesh back over the hole and twist the ends together. On the desk the set goes quiet in the middle of a word.", 6); }
    void TakeFlower() { if (_flowers <= 0) { Say("Water, and a leaf.", 2); return; } if (Inv.Slots.All(x => x != null)) { Say("You can't carry any more.", 3); return; } Fx("flowers", _flowers - 1); Inv.PickItem(Item("Cut Flower", Flower, Vase + new Vector3(0, 0.3f, 0))); Say("You take one out of the vase. Somebody has been keeping them fresh, and not for the look of it.", 5); }
    int _flowers = 4; readonly Node3D[] _fl = new Node3D[4]; Node3D _patch = null!, _flap = null!; AudioStreamPlayer3D? _hum;

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; Guards(dt); if ((_grow -= dt) <= 0) { bool about = Players.All.Any(p => InsideLocal(L(p.GlobalPosition))); _grow = about ? 14 : Rnd(35, 60); if (_bags.Count(b => b.N.Visible) < Most && (about || !_power && !_patched)) Grow(Rand(0, 3) == 0, W(new Vector3(Rnd(-2.8f, 2.8f), Rnd(1.0f, 1.7f), Rnd(Z1 + 1.6f, Depth - 0.9f))), false); }
        foreach (var b in _bags) if (b.N.Visible) Fly(b, ft, dt); foreach (var b in _bags) { uint ly = b.N.Visible ? 8u : 0u; if (b.Body.CollisionLayer != ly) b.Body.CollisionLayer = ly; }
        if (_hum != null && _hum.Playing != _power) { if (_power) _hum.Play(); else _hum.Stop(); }
    }
    public override IEnumerable<Vector3>? LooseBodies => _bags.Where(b => b.N.Visible && b.Out).Select(b => b.N.GlobalPosition);
    public override void JoinerTick(float dt) { if (_hum != null && _hum.Playing != _power) { if (_power) _hum.Play(); else _hum.Stop(); } }
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "power": _power = a[0] > 0; Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(3.2f, 1.4f, Z1 - 0.3f), 10); break; case "patch": _patched = true; _patch.Visible = true; _flap.Visible = false; Sound("SFX\\Interact\\PickItem2.ogg", Hole, 8); break; case "flowers": _flowers = (int)a[0]; for (int i = 0; i < 4; i++) _fl[i].Visible = i < _flowers; break;
            case "zap": Sound("SFX\\Room\\Tesla\\Shock.ogg", L(new Vector3(a[0], a[1], a[2])), 12, 0.4f); Burst(new Vector3(a[0], a[1], a[2]), new Color(0.7f, 0.85f, 1f), 14, 2.2f, 0.25f, 4); break;
            case "pop": Sound(AnnexMesh.AssetPath("pop199.wav"), L(new Vector3(a[0], a[1], a[2])), 12); Burst(new Vector3(a[0], a[1], a[2]), new Color(0.6f, 0.68f, 0.42f), 16, 1.2f, 0.6f, 0); break;
            case "acid": Sound(AnnexMesh.AssetPath("acid199.wav"), L(new Vector3(a[0], a[1], a[2])), 18); Burst(new Vector3(a[0], a[1], a[2]), new Color(0.3f, 0.62f, 0.06f), 70, 2.0f, 1.0f, 0); break; case "boom": Sound(AnnexMesh.AssetPath("boom199.wav"), L(new Vector3(a[0], a[1], a[2])), 40); Burst(new Vector3(a[0], a[1], a[2]), new Color(0.55f, 0.9f, 0.2f), 110, 6.5f, 0.7f, 10); break;
        }
    }
    void Burst(Vector3 at, Color c, int n, float v, float life, float light)
    {
        var h = new Node3D(); A.AddChild(h); h.GlobalPosition = at; var p = new CpuParticles3D { Amount = n, Lifetime = life, OneShot = true, Explosiveness = 0.95f, Direction = Vector3.Up, Spread = 180, InitialVelocityMin = v * 0.3f, InitialVelocityMax = v, Gravity = new Vector3(0, -6, 0), Mesh = new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 8, Rings = 4, Material = AnnexMesh.Solid(c, 0.4f, 0, light > 0 ? 1.5f : 0) } }; h.AddChild(p); p.Emitting = true; var tw = h.CreateTween(); if (light > 0) { var l = new OmniLight3D { LightColor = c, LightEnergy = light, OmniRange = 8 }; h.AddChild(l); tw.TweenProperty(l, "light_energy", 0.0f, 0.5f); } tw.TweenInterval(life + 0.5f); tw.TweenCallback(Callable.From(h.QueueFree));
    }

    /// <summary>A crown of fronds growing up out of the soil.</summary>
    void Sprout(Vector3 at, float size, float yaw) { for (int k = 0; k < 3; k++) { var m = AnnexModels.Make(k == 1 ? "fern199b" : "fern199c")!; Root.AddChild(m); m.Position = at; m.Scale = Vector3.One * size * 0.8f; m.RotationDegrees = new Vector3(52, yaw + k * 120, 0); } }

    public override void Build()
    {
        float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg", new Color(0.78f, 0.82f, 0.78f)); Shell(AnnexKit.Mat("concretefloor.jpg", new Color(0.8f, 0.8f, 0.76f)), con, AnnexKit.Mat("concrete.jpg", new Color(0.6f, 0.62f, 0.6f)), H); Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, con, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(0.7f, 2.4f, 1.0f, 2.4f, true)); Door(new Vector3(0, 0, Z1), 0, 2);
        Kit.Light(new Vector3(0, H - 0.12f, 1.9f), new Color(1f, 0.97f, 0.9f), 3.8f, 9f); foreach (var (x, z) in new[] { (-2.4f, 5.6f), (2.4f, 7.4f), (-2.4f, 9.6f) }) { Kit.Light(new Vector3(x, H - 0.42f, z), new Color(1f, 0.88f, 0.98f), 5.2f, 8.5f, false, false); Kit.Box(new Vector3(x, H - 0.31f, z), new Vector3(1.2f, 0.05f, 0.24f), AnnexKit.Flat(new Color(0.98f, 0.8f, 0.98f), true, 1.2f), 1f, false); }
        Model("grate199", new Vector3(0, H - 0.22f, (Z1 + Depth) / 2 + 0.1f), 0); _hum = Loop("SFX\\Ambient\\Room ambience\\zone1\\Ambient1.ogg", new Vector3(0, H, 7.5f), 9, -14) ?? Loop(AnnexMesh.AssetPath("neon159.wav"), new Vector3(0, H, 7.5f), 9, -14); if (_hum != null) { _hum.Autoplay = false; _hum.Stop(); }
        // the cage: copper mesh over the walls, with the hole high up on the right
        var cu = AnnexMesh.Solid(new Color(0.5f, 0.3f, 0.17f), 0.6f, 0.3f); foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 25; i++) { float z = Z1 + 0.35f + i * 0.295f; if (s > 0 && Mathf.Abs(z - Hole.Z) < 0.4f) { Kit.Box(new Vector3(hw - 0.02f, 1.12f, z), new Vector3(0.012f, 2.24f, 0.012f), cu, 1f, false); Kit.Box(new Vector3(hw - 0.02f, 3.12f, z), new Vector3(0.012f, 0.5f, 0.012f), cu, 1f, false); } else Kit.Box(new Vector3(s * (hw - 0.02f), 1.7f, z), new Vector3(0.012f, 3.36f, 0.012f), cu, 1f, false); } for (int k = 0; k < 11; k++) { float y = 0.2f + k * 0.31f; if (s > 0 && Mathf.Abs(y - Hole.Y) < 0.32f) { Kit.Box(new Vector3(hw - 0.032f, y, (Z1 + 0.13f + Hole.Z - 0.4f) / 2), new Vector3(0.01f, 0.012f, Hole.Z - 0.4f - Z1 - 0.13f), cu, 1f, false); Kit.Box(new Vector3(hw - 0.032f, y, (Hole.Z + 0.4f + Depth) / 2), new Vector3(0.01f, 0.012f, Depth - Hole.Z - 0.42f), cu, 1f, false); } else Kit.Box(new Vector3(s * (hw - 0.032f), y, (Z1 + Depth) / 2 + 0.05f), new Vector3(0.01f, 0.012f, Depth - Z1 - 0.2f), cu, 1f, false); } }
        Kit.Box(new Vector3(hw - 0.006f, Hole.Y, Hole.Z), new Vector3(0.012f, 0.44f, 0.6f), AnnexKit.Flat(new Color(0.012f, 0.012f, 0.014f), true), 1f, false); _flap = new Node3D { Name = "Flap" }; Root.AddChild(_flap); _patch = new Node3D { Name = "Patch", Visible = false }; Root.AddChild(_patch); for (int i = 0; i < 8; i++) { AnnexMesh.Box(_patch, new Vector3(hw - 0.05f, Hole.Y, Hole.Z - 0.42f + i * 0.12f), new Vector3(0.01f, 0.7f, 0.01f), cu); AnnexMesh.Box(_patch, new Vector3(hw - 0.06f, Hole.Y - 0.32f + i * 0.092f, Hole.Z), new Vector3(0.008f, 0.01f, 0.88f), cu); AnnexMesh.Box(_flap, new Vector3(hw - 0.16f, Hole.Y - 0.4f, Hole.Z - 0.42f + i * 0.12f), new Vector3(0.01f, 0.42f, 0.01f), cu, new Vector3(0, 0, -34)); }
        ClickBox(new Vector3(hw - 0.12f, Hole.Y - 0.3f, Hole.Z), new Vector3(0.14f, 0.4f, 0.5f), 2.9f, Patch); Model("ladder093", new Vector3(hw - 0.4f, 0, Hole.Z + 1.1f), 90);
        // the ferns, everywhere
        var kinds = new[] { "fern199", "fern199b", "fern199c" }; int n = 0; foreach (float x in new[] { -3.2f, -1.6f, 0f, 1.6f, 3.2f }) { WallMount(Model(kinds[n++ % 3], new Vector3(x, 1.0f + 0.35f * (n % 3), Depth - 0.004f), 0), "199 fern"); if (n % 2 == 0) WallMount(Model(kinds[n % 3], new Vector3(x + 0.5f, 2.35f, Depth - 0.004f), 0), "199 fern"); } foreach (float z in new[] { 5.6f, 7.2f, 9.0f, 10.4f }) { WallMount(Model(kinds[n++ % 3], new Vector3(-hw + 0.045f, 1.1f + 0.3f * (n % 3), z), -90), "199 fern"); if (z != 9.0f) WallMount(Model(kinds[n++ % 3], new Vector3(hw - 0.045f, 1.0f + 0.2f * (n % 2), z), 90), "199 fern"); }
        Kit.Box(new Vector3(0, 0.16f, Depth - 0.75f), new Vector3(6.6f, 0.32f, 0.7f), AnnexKit.Mat("concretewall.jpg", new Color(0.62f, 0.6f, 0.56f)), 1f, true); Kit.Box(new Vector3(0, 0.325f, Depth - 0.75f), new Vector3(6.4f, 0.02f, 0.5f), AnnexMesh.Solid(new Color(0.12f, 0.085f, 0.055f), 1f), 1f, false); foreach (float x in new[] { -2.2f, 0f, 2.2f }) AnnexMesh.Tube(Root, new[] { new Vector3(x, H - 0.3f, 7.6f), new Vector3(x, H - 0.55f, 7.6f) }, _ => 0.012f, cu, 6, 10);
        // planted troughs down both sides, the ferns in them; the watering main, its droppers and the tank; the air duct with its two grilles
        var soil = AnnexMesh.Solid(new Color(0.12f, 0.085f, 0.055f), 1f); var trough = AnnexKit.Mat("concretewall.jpg", new Color(0.62f, 0.6f, 0.56f)); var pipe = AnnexKit.Mat("metal.jpg", new Color(0.55f, 0.6f, 0.58f));
        foreach (var (x, z0, z1) in new[] { (-hw + 0.47f, 4.9f, 10.2f), (hw - 0.47f, 9.3f, 10.2f), (hw - 0.47f, 4.9f, 6.7f) })
        {
            Kit.Box(new Vector3(x, 0.15f, (z0 + z1) / 2), new Vector3(0.62f, 0.3f, z1 - z0), trough, 1f, true); Kit.Box(new Vector3(x, 0.305f, (z0 + z1) / 2), new Vector3(0.44f, 0.02f, z1 - z0 - 0.18f), soil, 1f, false);
            for (float z = z0 + 0.45f; z < z1 - 0.3f; z += 0.85f) Sprout(new Vector3(x, 0.31f, z), 0.62f + 0.12f * (n++ % 3), n * 67);
            AnnexMesh.Tube(Root, new[] { new Vector3(x, 0.36f, z0 + 0.12f), new Vector3(x, 0.36f, z1 - 0.12f) }, _ => 0.011f, AnnexMesh.Solid(new Color(0.03f, 0.03f, 0.03f), 0.8f), 3, 10);
        }
        for (int i = 0; i < 7; i++) Sprout(new Vector3(-2.85f + i * 0.95f, 0.33f, Depth - 0.75f), 0.66f + 0.14f * (i % 3), i * 83);
        AnnexMesh.Tube(Root, new[] { new Vector3(-hw + 0.12f, 0.05f, 4.45f), new Vector3(-hw + 0.12f, 3.0f, 4.45f), new Vector3(-hw + 0.12f, 3.06f, 4.6f), new Vector3(-hw + 0.12f, 3.06f, Depth - 0.2f) }, _ => 0.028f, pipe, 24, 14); foreach (float z in new[] { 5.6f, 7.2f, 8.8f, 10.4f }) { AnnexMesh.Tube(Root, new[] { new Vector3(-hw + 0.12f, 3.06f, z), new Vector3(-hw + 0.42f, 3.02f, z), new Vector3(-hw + 0.46f, 2.93f, z) }, _ => 0.012f, pipe, 10, 10); AnnexMesh.Cyl(Root, new Vector3(-hw + 0.46f, 2.91f, z), 0.028f, 0.045f, cu, null, 16); }
        AnnexMesh.Cyl(Root, new Vector3(-hw + 0.12f, 1.25f, 4.45f), 0.055f, 0.05f, AnnexMesh.Solid(new Color(0.55f, 0.08f, 0.06f), 0.6f), new Vector3(0, 0, 90), 20);
        Kit.Box(new Vector3(hw - 0.36f, 3.12f, (4.2f + 6.6f) / 2), new Vector3(0.44f, 0.32f, 2.4f), pipe, 1f, false); foreach (float z in new[] { 4.9f, 6.0f }) Model("vent", new Vector3(hw - 0.585f, 3.12f, z), 90);
        // a walkway of steel plates down the middle to a drain, a potting bench with its pots under the window
        for (int i = 0; i < 5; i++) { Kit.Box(new Vector3(0, 0.012f, 4.75f + i * 1.02f), new Vector3(0.9f, 0.024f, 1.0f), AnnexKit.Mat("metal3.jpg", new Color(0.62f, 0.64f, 0.62f)), 1f, false); foreach (int s in new[] { -1, 1 }) foreach (float o in new[] { -0.44f, 0.44f }) AnnexMesh.Cyl(Root, new Vector3(s * 0.4f, 0.027f, 4.75f + i * 1.02f + o), 0.014f, 0.008f, pipe, null, 10); }
        Kit.Box(new Vector3(0, 0.008f, 9.75f), new Vector3(0.5f, 0.016f, 0.3f), AnnexMesh.Solid(new Color(0.03f, 0.03f, 0.03f), 1f), 1f, false); for (int i = 0; i < 9; i++) Kit.Box(new Vector3(-0.22f + i * 0.055f, 0.019f, 9.75f), new Vector3(0.02f, 0.01f, 0.3f), pipe, 1f, false);
        Kit.Box(new Vector3(-2.7f, 0.86f, Z1 + 0.42f), new Vector3(1.5f, 0.04f, 0.55f), AnnexKit.Mat("metal.jpg"), 1f, true); foreach (float x in new[] { -3.4f, -2.0f }) foreach (float z in new[] { 0.2f, 0.64f }) Kit.Box(new Vector3(x, 0.42f, Z1 + z), new Vector3(0.04f, 0.84f, 0.04f), pipe, 1f, false); Kit.Box(new Vector3(-2.7f, 0.25f, Z1 + 0.42f), new Vector3(1.36f, 0.025f, 0.44f), pipe, 1f, false);
        var clay = AnnexMesh.Solid(new Color(0.45f, 0.2f, 0.11f), 0.9f); foreach (var (x, y, z) in new[] { (-3.2f, 0.88f, 0.4f), (-2.9f, 0.88f, 0.52f), (-2.2f, 0.88f, 0.36f), (-3.1f, 0.263f, 0.42f), (-2.6f, 0.263f, 0.38f), (-2.3f, 0.263f, 0.46f) }) { AnnexMesh.Cyl(Root, new Vector3(x, y + 0.075f, Z1 + z), 0.075f, 0.15f, clay, null, 22); AnnexMesh.Cyl(Root, new Vector3(x, y + 0.14f, Z1 + z), 0.085f, 0.028f, clay, null, 22); AnnexMesh.Cyl(Root, new Vector3(x, y + 0.153f, Z1 + z), 0.07f, 0.006f, soil, null, 22); if (y > 0.5f && x != -2.9f) Sprout(new Vector3(x, y + 0.155f, Z1 + z), 0.3f, x * 90); }
        Model("bucket098", new Vector3(-1.1f, 0, 4.35f), 30, true); Model("extinguisher", new Vector3(hw - 0.2f, 0, 3.35f), -90);
        // this side: the listening desk, the vase, the grate's lever
        Model("desk", new Vector3(-hw + 0.55f, 0, 2.3f), -90, true); Model("listen199", new Vector3(-hw + 0.42f, 0.78f, 2.5f), -90); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.45f, 0, 2.3f), 88, 1f, true); Model("desk", new Vector3(-3.2f, 0, 0.75f), 180, true); Model("vase199", Vase); for (int i = 0; i < 4; i++) { _fl[i] = Model("flower199", Vase + new Vector3(0, 0.27f, 0), i * 90); _fl[i].RotationDegrees = new Vector3(62, i * 90 + 20, 0); } ClickBox(Vase + new Vector3(0, 0.24f, 0), new Vector3(0.14f, 0.22f, 0.14f), 2.2f, TakeFlower); if (!Annex.PhotoMode) Item("Radio Transceiver", "radio", new Vector3(-2.75f, 0.8f, 0.8f));
        Turn(Doc("Document SCP-199", DocText, new Vector3(-hw + 0.62f, 0.79f, 1.72f)), 84); Turn(Doc("Testing Log 199-023", LogText, new Vector3(-3.65f, 0.79f, 0.85f)), 8); WallMount(Model("console200", new Vector3(3.2f, 1.4f, Z1 - WallT / 2 - 0.01f), 0), "199 grate"); ClickBox(new Vector3(3.2f, 1.35f, Z1 - 0.32f), new Vector3(0.28f, 0.2f, 0.1f), 2.2f, Grate); WallMount(Kit.Plate("CEILING GRATE", new Vector3(3.2f, 1.76f, Z1 - WallT / 2 - 0.02f), 180, 0.6f, AnnexPlates.Style.Danger), "199 grate name"); WallMount(Kit.Plate("IT DOES NOT LIKE FLOWERS.\nTAKE ONE WITH YOU.", new Vector3(-2.2f, 1.75f, WallT + 0.02f), 0, 0.95f, AnnexPlates.Style.White), "199 flowers");
        for (int i = 0; i < Most; i++) { bool green = i >= Most - 2; var b = new Bag { Green = green, N = Model(green ? "balloon199b" : "balloon199", new Vector3(-1.5f + i * 0.5f, 1.6f, 6), 0) }; b.N.Name = "Bag" + i; b.N.Visible = Annex.PhotoMode && i < 3; if (Annex.PhotoMode && i < 3) b.N.Position = new Vector3(-0.75f + 0.7f * i, 1.75f + 0.22f * (i % 2), Depth - 1.1f); b.Body = ScpBody.Make(b.N, "199", 0.24f, 0.11f); b.Body.Position = new Vector3(0, -0.12f, 0); b.Body.CollisionLayer = 0; b.Body.IsAlive = () => b.N.Visible; b.Body.OnShot = _ => Pop(b, b.Green); b.Body.OnPunched = (_, _) => Pop(b, false); _bags[i] = b; if (green) { var th = NpcHuman.AddThreat(b.N, false, b.Body, () => b.N.Visible && b.Out); th.Label = "199"; th.Nav = true; } }
        AnnexEffects.CuredAll += () => _burn = 0; AnnexEffects.Debuffs.Add(() => _burn <= 0 ? null : ("corroding", "Acid burns", true, Mathf.Clamp(_burn / 12, 0, 1)));
    }
    public override bool UseItem(ItemNode it) { if (it.Data.TempName != Flower) return false; Say("A chrysanthemum. It doesn't have to be in your hand: having it on you is enough.", 5); return true; }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("199")] = Live.Of(_power, _patched, _flowers, Live.List(_bags.Where(b => b.N.Visible), b => FormattableString.Invariant($"{(b.Green ? 1 : 0)},{(b.Out ? 1 : 0)},{b.N.GlobalPosition.X:0.##},{b.N.GlobalPosition.Y:0.##},{b.N.GlobalPosition.Z:0.##},{b.Age:0},{b.Life:0}")));
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "199", 4, out var s)) return; _power = s.B(0); if (s.B(1)) { _patched = true; _patch.Visible = true; _flap.Visible = false; } _flowers = s.I(2); for (int i = 0; i < 4; i++) _fl[i].Visible = i < _flowers; foreach (var b in _bags) b.N.Visible = false;
        foreach (var q in s.S(3).Split('|', StringSplitOptions.RemoveEmptyEntries)) { var f = Array.ConvertAll(q.Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)); Grow(f[0] > 0, new Vector3(f[2], f[3], f[4]), f[1] > 0); if (_bags.LastOrDefault(b => b.N.Visible && b.N.GlobalPosition.DistanceTo(new Vector3(f[2], f[3], f[4])) < 0.05f) is { } n) { n.Age = f[5]; n.Life = f[6]; n.Queue.Clear(); } }
    }
    public override void OutTest() { for (int i = 0; i < 3; i++) Grow(i == 2, W(new Vector3(0.6f - 0.5f * i, 1.9f, -1.6f)), true); }
    public override string Describe() => $"up {_bags.Count(b => b.N.Visible)} loose {Loose} power {_power} mended {_patched} flowers {_flowers} burn {_burn:0.0} inj {Player.Injuries:0.00} sent {_sent.Count} [{string.Join(" ", _bags.Where(b => b.N.Visible).Select(b => $"{(b.Green ? "G" : "p")}{(b.Out ? "o" : "i")}{L(b.N.GlobalPosition):0.0}{(b.P != null ? ">you" : b.H != null ? ">" + b.H.DisplayName : "")}{(b.Now != "" ? ":" + b.Now : "")}"))}]";

    int _tst; public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P() => GD.Print($"[cross] 199 {arg} {_tst}: {Describe()} | {Messages.Text}"); _tst++; void Go(Vector3 l, float yaw = 180) => Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); void Give(string n, string t) { var i = Item(n, t, new Vector3(0, 1, 2)); Inv.PickItem(i); if (t == "radio") { i.Data.State = 100; i.Data.State2 = 2; Inv.SelectedItem = i; } }
        switch (arg)
        {
            case "out": if (_tst == 1) { Go(new Vector3(0, 0, -1.6f), 0); Give("Radio Transceiver", "radio"); OutTest(); } if (_tst == 26) Give("Cut Flower", Flower); break;
            case "acid": if (_tst == 1) { Go(new Vector3(0, 0, -1.6f), 0); Grow(true, W(new Vector3(0.2f, 1.9f, -1.7f)), true); } if (_tst == 3) _bags.First(b => b.N.Visible && b.Green).Body.Punched(false, Player.GlobalPosition); if (_tst == 6) { Grow(true, W(new Vector3(0.2f, 1.9f, -4.4f)), true); } if (_tst == 7) _bags.First(b => b.N.Visible && b.Green).Body.Shot(10); break;
            case "grate": if (_tst == 1) { Go(new Vector3(2.6f, 0, 2.6f)); Grow(false, W(new Vector3(0, 2.6f, 7)), false); Grow(true, W(new Vector3(-2, 2.6f, 8)), false); } if (_tst == 4) Grate(); if (_tst == 14) Patch(); if (_tst == 16) TakeFlower(); break;
            case "hole": if (_tst == 1) { Go(new Vector3(-2.6f, 0, 2.3f)); Grow(false, W(new Vector3(3.6f, 2.5f, 7.6f)), false); } break;
            case "guard": if (_tst == 1) { Go(new Vector3(0, 0, -1.6f), 0); Grow(false, W(new Vector3(0.5f, 1.9f, -1.6f)), true); Human(NpcHuman.Kind.Guard, new Vector3(-13, 0, -1.6f), 90, "Agent Wells").MakeAutonomous(HumanRole.Guard, W(new Vector3(-13, 0, -1.6f)), 3); } if (_tst == 2) { _alert = 0; foreach (var q in NpcHuman.All.Where(h => h.DisplayName == "Agent Wells")) q.GlobalPosition = W(new Vector3(-12, 0.8f, -1.6f)); Alert(Player); } if (_tst % 4 == 0 && _sent.Count > 0) GD.Print($"[199] Wells {_sent[0].h.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} m off"); break;
        }
        P();
    }

    const string DocText = "Item #: SCP-199\n\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-199 is grown in a ventilated garden chamber with artificial light and automatic watering. The ceiling carries an electrified grate, which destroys SCP-199-2. The chamber is enclosed in a Faraday cage. Specimens found outside are to be burned.\n\nDescription: SCP-199 is a filmy fern that will root on almost any surface and thrives on dirty air. The ends of its fronds swell into bladders about ten centimetres across (SCP-199-2), which fill with hydrogen, come away, and drift.\n\nWhile they ripen they transmit on common radio bands (SCP-199-3): a high male voice, speaking Mandarin, giving reports. The speaker has not been identified and is not believed to exist. The reports are accurate.\n\nWhen ripe, a bladder bursts. Most are empty. Some carry seed.\n\nAddendum: The green variant, SCP-199-B, releases an acid slime. It burns when lit. DO NOT SHOOT THE GREEN ONES INDOORS.\n\nMaintenance: hole in the cage, right-hand wall, high up. Reported Monday. Reported Thursday. The grate is off until somebody mends it.";
    const string LogText = "TESTING LOG 199-023 (extract, translated)\n\n00:02  \"Launch successful. Climbing.\"\n00:19  \"Target found. Many people.\"\n00:31  \"Target is not armed.\"\n\n(Subject D-1140 is given a window box of yellow chrysanthemums.)\n\n01:07  \"Flower sighted. Withdrawing. Withdrawing.\"\n\nThe specimen moved away at once, and stayed away while the flowers were there. No reason has been found. It isn't the smell: a cut one in a pocket will do.\n\n04:40  \"It is time. Goodbye, comrades.\"\n\nNOTE: Site security have asked to be kept on the frequency. I have explained that this means a plant is telling armed men where people are. They said yes, that was what they liked about it.";
}
