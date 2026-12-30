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
/// SCP-178 "3-D" Specs (91stCataclysm). User-approved card 2026-12-22 ("Approve, NO GUIDING": the beings never point anything out). White
/// cardboard glasses. Worn, there are tall two-legged beings standing about everywhere, that nobody else and no camera sees. They
/// mind their own business; walk into one and it cuts, and goes on cutting until you're well away, glasses or no glasses. The longer
/// they're worn, the more of them have turned to look. Whoever chases the wearer through them gets cut as well.
/// The host moves each wearer's beings; only the wearer's own machine draws them (AnnexHeldView.ViewLayer: no camera, no mirror).
/// </summary>
public sealed class Scp178 : AnnexModule
{
    public override string Number => "178";
    public override string Title => "\"3-D\" Specs";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.4f;
    public override float Depth => 10.4f;
    public override int EntranceKey => 3;   // the article: guarded by two with Level 3 clearance

    public const string Temp = "scp178"; const float H = 3.9f, Z1 = 3.7f, Reach = 0.62f, Away = 4.5f; const int Crowd = 10; const float Wind = 0.42f, Strike = 1.25f;
    static readonly Vector3 Stand = new(0.6f, 0, 7.6f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Stand + new Vector3(-0.1f, -0.36f, -0.36f), Stand + new Vector3(0, 1.075f, 0));
    public override float? PhotoFov => 36;

    /// <summary>Each player's own: how long they've been looking (seconds), and the time until the next cut.</summary>
    float _worn, _cut; int _told;
    public override string[] Afflictions => new[] { "_worn" }; public override string[] PerPlayer => new[] { "_worn", "_cut", "_told" };

    public static void RegisterItems() => ItemTemplates.Register("SCP-178", Temp, "annexgen:specs178", "annexgen:icon:specs178", "", 1f / Units.BlitzToMeters).Snd(0);
    static bool Wears(PlayerController p) => p.KillTimer >= 0 && p.Inv?.Slots.Any(s => s?.Data.TempName == Temp && s.Data.State > 0) == true;

    // ---------------------------------------------------------------- the room

    public override void Build()
    {
        _ = Lens; var sw = Sculpt178.Swatch(); sw.SetMeta(AnnexRoomSync.OwnAnim, true); Root.AddChild(sw); sw.Position = Stand + new Vector3(0, 0.5f, 0);
        float hw = Width / 2; var con = AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.8f, 0.8f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.72f, 0.73f, 0.72f)), con, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, con, new AnnexKit.Hole(hw - 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 0.6f, 3.4f, 1.0f, 2.2f, true)); Door(new Vector3(-2.6f, 0, Z1), 0, 3);
        foreach (var (x, z, e) in new[] { (0f, 1.8f, 4.4f), (-2.1f, 6.0f, 4.8f), (2.1f, 6.0f, 4.8f), (0f, 8.8f, 4.2f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.98f, 0.98f, 0.94f), e, 8.5f);
        // the post: a desk under the window, the pictures from inside, two people who'd rather not have been told
        Model("desk", new Vector3(1.1f, 0, Z1 - WallT / 2 - 0.45f), 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(1.0f, 0, Z1 - 1.45f), 176, 1f, true);
        CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.6f), 315, 27, 0, new Vector3(1.5f, 0.78f, Z1 - WallT / 2 - 0.36f), 0); Turn(Doc("Document SCP-178", DocText, new Vector3(0.72f, 0.79f, Z1 - 0.62f)), 6); Turn(Doc("Test File 178-E", Tests, new Vector3(1.08f, 0.79f, Z1 - 0.6f)), -9);
        Model("locker", new Vector3(hw - 0.3f, 0, 0.9f), 90, true); Human(NpcHuman.Kind.Guard, new Vector3(-3.5f, 0, 1.7f), -90, "Agent Kessler").PostIn(this, -90); Human(NpcHuman.Kind.Guard, new Vector3(2.9f, 0, 2.2f), 90, "Agent Dunmore").PostIn(this, 90);
        WallMount(Kit.Plate("TEST SUBJECTS ONLY BEYOND THIS DOOR.\nALL TESTS ARE WATCHED FROM OUT HERE.", new Vector3(-1.05f, 1.75f, Z1 - WallT / 2 - 0.014f), 180, 0.95f, AnnexPlates.Style.Danger), "178 subjects only");
        WallMount(Kit.Plate("DO NOT GREET THEM.\nDO NOT TOUCH THEM.\nDO NOT WALK INTO THEM.", new Vector3(hw - 0.014f, 1.8f, 6.0f), -90, 0.95f, AnnexPlates.Style.White), "178 do not");
        // the test chamber: the container open on its stand, cameras in the corners, what the tests used
        Model("stand178", Stand, 0, true); var it = Item("SCP-178", Temp, Stand + new Vector3(0, 1.052f, 0)); Turn(it, 0);
        foreach (int s in new[] { -1, 1 }) { Model("eye178", new Vector3(s * (hw - 0.55f), 0, 4.75f), s * -28, true); }
        Model("balls178", new Vector3(-hw + 0.55f, 0, 8.9f), 14, true); WallMount(Model("fractal178", new Vector3(-hw + 0.004f, 1.72f, 8.0f), -90), "178 fractal");
        var ph = WallMount(Model("ferris178", new Vector3(-1.5f, 1.68f, Depth - 0.004f), 0), "178 photograph"); ClickBox(new Vector3(-1.5f, 1.68f, Depth - 0.05f), new Vector3(0.45f, 0.35f, 0.05f), 2.2f, () => Say(Wears(Player) ? "The wheel stands out from the wall, nearly close enough to touch. In one of the cars there's somebody much too tall." : "A stereo photograph of a Ferris wheel, red and blue and out of true. It wants the right glasses.", 6));
        _depth = Enumerable.Range(0, 3).Select(i => (Node3D)ph.FindChild("Near" + i, true, false)).Where(n => n != null).ToArray(); foreach (var d in _depth) { Own(d); d.Visible = false; d.SetMeta(AnnexRoomSync.OwnAnim, true); }
        Model("marks178", new Vector3(0, 0, 6.9f), 0); Model("stool121", new Vector3(-2.9f, 0, 7.0f), 0, true); WallMount(Model("speaker169", new Vector3(-3.2f, 3.0f, Z1 + WallT / 2 + 0.004f), 180), "178 speaker");
        // three lines, side by side, where somebody was standing
        foreach (var (at, yaw, k) in new[] { (new Vector3(hw - 0.004f, 1.35f, 8.7f), 90f, 0), (new Vector3(2.3f, 1.1f, Depth - 0.004f), 0f, 1), (new Vector3(-hw + 0.004f, 1.2f, 5.5f), -90f, 1) }) WallMount(Model("gouge178_" + k, at, yaw), "178 gouges");
    }
    Node3D[] _depth = Array.Empty<Node3D>();

    // ---------------------------------------------------------------- the glasses

    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName != Temp) return false; bool on = it.Data.State <= 0; foreach (var o in Inv.Slots) if (o?.Data.TempName == Temp) o.Data.State = 0; it.Data.State = on ? 1 : 0; Inv.SelectedItem = null; Sfx.Play2D(Player, AnnexMesh.AssetPath(on ? "on178.wav" : "off178.wav"), 0.8f);
        if (!on) { Say(Roused(Player) ? "You pull them off. Nothing's there. Something cuts your sleeve open anyway." : "You take them off. The room is empty. It was full a moment ago.", 5); return true; }
        Player.WearingNightVision = 0; Say("You put the glasses on. Everything goes red and blue, and there are more people here than there were. They're very tall.", 6); return true;
    }

    // ---------------------------------------------------------------- them (the host's)

    sealed class Being { public Vector3 At, Goal; public float Yaw, Wait, Rouse, Cd, Blow = 9; public int Hits; public bool Here; public readonly AnnexWorld.Walker W = new() { Door = d => d.Open }; }
    readonly Dictionary<int, Being[]> _crowd = new(); readonly Dictionary<Node3D, float> _hit = new();
    static Vector3 Feet(PlayerController p) => p.GlobalPosition with { Y = p.GlobalPosition.Y - 0.65f };
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
    bool Roused(PlayerController p) => _crowd.TryGetValue(p.Slot, out var c) && c.Any(b => b.Rouse > 0);

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; var p = Player; bool on = Wears(p); if (!on && _worn <= 0 && !_crowd.ContainsKey(p.Slot)) return;
        _worn = Mathf.Clamp(_worn + (on ? dt : -2 * dt), 0, 300); if (p.KillTimer < 0) { _crowd.Remove(p.Slot); _worn = 0; return; }
        if (!_crowd.TryGetValue(p.Slot, out var c)) { if (!on) return; _crowd[p.Slot] = c = Enumerable.Range(0, Crowd).Select(_ => new Being()).ToArray(); _told = 0; }
        if (!on && !c.Any(b => b.Rouse > 0)) { _crowd.Remove(p.Slot); return; }
        var feet = Feet(p); long f = (long)Core.Tick.Frame; float look = Mathf.Clamp((_worn - 30) / 200, 0, 1); int one = (int)(f % Crowd); Being? from = null;
        // (one of them a tick thinks and walks: ten steps' worth at once, and the wearer's machine glides them)
        Walk(c, c[one], one, p, feet, look, ft * Crowd, dt * Crowd);
        foreach (var b in c)
        {
            if (!b.Here) continue; float d = Flat(b.At, feet); if (b.Rouse <= 0) { if (d < Reach && Mathf.Abs(b.At.Y - feet.Y) < 1.2f && on) Wake(c, b, p); continue; }
            // (walked into: it gives ground until it has room to swing, if there's any behind it)
            if (d < Strike - 0.05f) { var off = (b.At - feet) with { Y = 0 }; off = off.LengthSquared() > 1e-4f ? off.Normalized() : new Vector3(Mathf.Sin(b.Yaw), 0, Mathf.Cos(b.Yaw)); var chest = b.At + Vector3.Up * 0.9f; if (!A.GetWorld3D().DirectSpaceState.CastHits(Ray.Q(chest, chest + off * 0.5f, 1 | DoorNode.DoorLayer))) b.At += off * dt * 2.6f; }
            b.Rouse -= dt; if (d > Away || Mathf.Abs(b.At.Y - feet.Y) > 2) { b.Rouse = 0; b.Wait = 6; continue; } b.Rouse = Mathf.Max(b.Rouse, 0.5f);
            if (d < 2.4f && (from == null || d < Flat(from.At, feet) - (from.Blow < 5 ? 1 : 0))) from = b;
        }
        // whoever is nearest strikes: it draws back first, and what it does lands when its blades do (user 2026-12-29: "a better attacking animation")
        if (from == null) _cut = Mathf.Max(Wind, _cut - dt); else { float was = _cut; if ((_cut -= dt) <= 0) Cut(p, from); else if (was > 0.2f && _cut <= 0.2f) Sfx.Play3D(p, AnnexMesh.AssetPath($"swing178_{Rng.Next(3)}.wav"), 9); } foreach (var b in c) b.Blow = b == from && _cut <= Wind + 0.1f ? _cut : 9;
        if (on && _told == 0 && look > 0.45f) { _told = 1; Say("Some of them have stopped what they were doing. They're looking at you.", 5); } if (on && _told == 1 && look >= 1) { _told = 2; Say("All of them are looking at you.", 5); }
        if (f % 8 == 3 && on) Others(c, p); if (f % 7 == 0) Send(p, c);
    }
    void Wake(Being[] c, Being b, PlayerController p) { foreach (var o in c) if (o.Here && Flat(o.At, b.At) < 2.5f) o.Rouse = 3; if (Log) GD.Print($"[178] player {p.Slot} walked into one, {c.Count(x => x.Rouse > 0)} roused"); if (_cut <= 0 || _cut == Wind) Sfx.Play2D(p, AnnexMesh.AssetPath("wake178.wav"), 0.9f); _cut = Wind; }
    void Cut(PlayerController p, Being b)
    {
        _cut = 0.75f; b.Hits++; bool first = p.Injuries < 0.4f; p.Injuries += 0.5f; p.CameraShake = Mathf.Max(p.CameraShake, 4); p.HurtBy(DeathKind.Default, b.At + Vector3.Up * 1.6f); Sfx.Play3D(p, AnnexMesh.AssetPath($"cut178_{Rng.Next(3)}.wav"), 12);
        if (p.Injuries >= 4.4f) { p.KillAs(DeathKind.Default, null, "\"Subject D-9341 was found alone in an empty room. The cuts are in threes, evenly spaced. The recordings show him being polite about something, and then running.\""); return; }
        if (first) Say("Three cuts open across your arm, all at once. There was only the air moving. Get away from it.", 5);
    }
    void Walk(Being[] c, Being b, int i, PlayerController p, Vector3 feet, float look, float ft, float dt)
    {
        b.Cd -= dt; if (!b.Here || Flat(b.At, feet) > 32 || Mathf.Abs(b.At.Y - feet.Y) > 9)
        {
            // somewhere about: the first few close by, the rest further off, never on top of anybody
            b.Here = false; if (b.Cd > 0) return; b.Cd = 0.4f; bool near = i < 4 && _worn < 4; if ((near || i % 2 == 0 ? InSight(feet, 1.9f, near ? 7 : 16) : AnnexWorld.Somewhere(A, feet + Vector3.Up * 0.1f, _ => true, 6, 26)) is not { } at) return; if (Flat(at, feet) < 1.7f || c.Any(o => o.Here && Flat(o.At, at) < 1.1f)) return; b.At = at with { Y = AnnexWorld.Floor(A, at) }; if (Mathf.Abs(b.At.Y - at.Y) > 1.5f) return;
            b.Here = true; b.Goal = b.At; b.Wait = Rnd(2, 16); b.Yaw = Rnd(-Mathf.Pi, Mathf.Pi); b.Rouse = 0; return;
        }
        var to = feet - b.At; bool looks = i < look * Crowd; if (b.Rouse > 0) { Go(b, feet, 1.5f, ft, dt, Strike); Turn(b, to, dt * 6); return; }
        if (b.Goal.DistanceTo(b.At) > 0.45f) { var was = b.At; Go(b, b.Goal, 0.55f, ft, dt, 0); var mv = b.At - was; if (mv.Length() < 0.004f) b.Goal = b.At; else Turn(b, mv, dt * 3); return; }
        if (looks) Turn(b, to, dt * 1.6f); if ((b.Wait -= dt) > 0) return; b.Wait = Rnd(5, 22) * (1 - 0.6f * look);
        // they've nowhere to be; once they've noticed, it's mostly nearer to you (and stops short)
        if (looks && Rng.Next(2) == 0 && to.Length() is > 4 and var far) b.Goal = b.At + to * ((far - 2.6f) / far); else b.Goal = Rng.Next(4) != 0 ? InSight(b.At, 1.5f, 8) ?? b.At : AnnexWorld.Somewhere(A, b.At + Vector3.Up * 0.1f, d => d.Open, 3, 14) ?? b.At;
        if (Flat(b.Goal, feet) < 1.5f) b.Goal = b.At;   // (it's you that walks into them)
    }
    /// <summary>A bit of open floor in a straight line from here.</summary>
    Vector3? InSight(Vector3 from, float min, float max)
    {
        var sp = A.GetWorld3D().DirectSpaceState; float a = Rnd(0, Mathf.Tau), far = Rnd(min, max); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var eye = from + Vector3.Up * 0.9f;
        if (sp.Cast(Ray.Q(eye, eye + d * (far + 0.5f), 1 | DoorNode.DoorLayer)) is { Count: > 0 } hit) far = Flat(hit.Position, from) - 0.5f; if (far < min) return null; var at = from + d * far; var down = sp.Cast(Ray.Q(at + Vector3.Up * 0.9f, at + Vector3.Down * 0.6f, 1));
        if (down.Count == 0 || Mathf.Abs(down.Position.Y - from.Y) > 0.35f) return null;   // (not up on a desk, not over a drop)
        foreach (var side in new[] { new Vector3(-d.Z, 0, d.X), new Vector3(d.Z, 0, -d.X) }) if (sp.CastHits(Ray.Q(at + Vector3.Up * 0.5f, at + Vector3.Up * 0.5f + side * 0.35f, 1 | DoorNode.DoorLayer))) return null; return down.Position;
    }
    void Go(Being b, Vector3 goal, float speed, float ft, float dt, float stop) { if (Flat(b.At, goal) <= stop) return; var n = b.W.Advance(A, b.At + Vector3.Up * 0.1f, goal + Vector3.Up * 0.1f, speed * dt, ft); if (b.Rouse <= 0 && Players.All.Any(p => Flat(Feet(p), n) < 1.1f)) { b.Goal = b.At; return; } b.At = n with { Y = AnnexWorld.Floor(A, n) }; }
    static void Turn(Being b, Vector3 d, float k) { if (new Vector2(d.X, d.Z).LengthSquared() > 1e-6f) b.Yaw = Mathf.LerpAngle(b.Yaw, Mathf.Atan2(-d.X, -d.Z), Mathf.Min(1, k)); }

    /// <summary>Whoever is after the wearer doesn't know to go round them.</summary>
    void Others(Being[] c, PlayerController p)
    {
        foreach (var k in _hit.Keys.ToList()) if (!GodotObject.IsInstanceValid(k) || (_hit[k] -= 8 / 70f) <= 0) _hit.Remove(k);
        bool Meets(Vector3 at, out Being b) { b = c.FirstOrDefault(o => o.Here && Flat(o.At, at) < 0.8f && Mathf.Abs(o.At.Y - at.Y) < 1.6f)!; return b != null; }
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.FightsPlayer && !_hit.ContainsKey(h) && h.GlobalPosition.DistanceTo(p.GlobalPosition) < 16 && Meets(h.GlobalPosition with { Y = h.GlobalPosition.Y - 0.64f }, out var b))
            { _hit[h] = 0.8f; b.Rouse = Mathf.Max(b.Rouse, 0.4f); b.Hits++; h.Hurt(26); Sfx.Play3D(h, AnnexMesh.AssetPath($"cut178_{Rng.Next(3)}.wav"), 14); SayNear(h, $"{h.DisplayName} runs straight into one of them, and looks down, and can't see what did it.", 5, 9); if (Log) GD.Print($"[178] cut {h.DisplayName}, health {h.Health:0}"); }
        foreach (var n in ScpNodes.InTree()) if (n is Npc049 or Npc096 or Npc939 or Npc966 or NpcZombie or Npc860 && !_hit.ContainsKey(n) && n.GlobalPosition.DistanceTo(p.GlobalPosition) < 16 && Meets(n.GlobalPosition with { Y = AnnexWorld.Floor(A, n.GlobalPosition + Vector3.Up * 0.3f) }, out var b))
            { _hit[n] = 7; b.Rouse = Mathf.Max(b.Rouse, 0.4f); b.Hits++; AnnexVoid.Stun(n, 3); Sfx.Play3D(n, AnnexMesh.AssetPath($"cut178_{Rng.Next(3)}.wav"), 14); if (Log) GD.Print($"[178] cut and held {n.GetType().Name}"); }
    }

    // ---------------------------------------------------------------- what the wearer sees (that machine's own)

    const int Head = 3, Each = 7;
    void Send(PlayerController p, Being[] c)
    {
        var a = new float[Head + c.Length * Each]; a[0] = p.Slot; a[1] = Wears(p) ? 1 : 0; a[2] = Mathf.Clamp((_worn - 30) / 200, 0, 1);
        for (int i = 0; i < c.Length; i++) { var b = c[i]; int k = Head + i * Each; a[k] = b.At.X; a[k + 1] = b.Here ? b.At.Y : -5000; a[k + 2] = b.At.Z; a[k + 3] = b.Yaw; a[k + 4] = b.Rouse; a[k + 5] = b.Blow; a[k + 6] = b.Hits; } Fx("them", a);
    }
    public override void PlayFx(string fx, float[] a) { if (fx != "them" || Players.Local is not { } me || !Players.IsMe(a[0])) return; _seen = a; _since = 0; _new = true; }
    float[]? _seen; float _since = 9, _on; bool _new; readonly List<Sculpt178.Being> _draw = new(); readonly float[] _roof = new float[Crowd]; int _warm; CanvasLayer? _lens; ShaderMaterial _lensMat = null!;
    /// <summary>On the layer only a player's own eyes have.</summary>
    static void Own(Node3D n) { foreach (var g in n.FindChildren("*", "GeometryInstance3D", true, false).Append(n).OfType<GeometryInstance3D>()) { g.Layers = AnnexHeldView.ViewLayer; g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } }

    /// <summary>Everything the glasses show is made before they're put on, a little each tick, and kept: making it all at that moment held the game up
    /// for 0.3 s every time (user 2026-12-29). Starts when this machine's player comes near the room, or has a pair on them.</summary>
    void Prepare()
    {
        if (_warm > 4 || Players.Local is not { } me) return; bool has = me.Inv?.Slots.Any(s => s?.Data.TempName == Temp) == true;
        if (!Sculpt178.Started && !has && (Core.Tick.Frame % 20 != 0 || me.GlobalPosition.DistanceTo(W(Stand)) > 24)) return; if (!Sculpt178.Step()) return;
        if (_draw.Count < Crowd) { int i = _draw.Count; var b = Sculpt178.Make(i % 3, i); Own(b.Root); b.Root.Visible = false; b.Root.SetMeta(AnnexRoomSync.OwnAnim, true); A.AddChild(b.Root); _draw.Add(b); return; }
        if (_lens == null) { _lens = new CanvasLayer { Name = "Lens178", Layer = -1, Visible = false }; A.AddChild(_lens); _lensMat = new ShaderMaterial { Shader = Lens }; var r = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = _lensMat }; r.SetAnchorsPreset(Control.LayoutPreset.FullRect); _lens.AddChild(r); return; }
        // drawn once where nobody can tell, so that the graphics card has its programs ready: a speck in front of the eye, and a lens that changes nothing
        _warm++; if (_on > 0) { _warm = 9; return; } var n = _draw[0].Root; bool show = _warm < 5; _lens.Visible = show; _lensMat.SetShaderParameter(Sn.Of("k"), 0f); if (show) { _speck = n.Scale.X > 0.01f ? n.Scale : _speck; n.Scale = Vector3.One * 0.0004f; n.GlobalPosition = me.Camera.GlobalPosition - me.Camera.GlobalBasis.Z * 0.6f; } else n.Scale = _speck; n.Visible = show;
    }
    Vector3 _speck = Vector3.One;
    /// <summary>In the wearer's ears only: what the glasses do to a room, and under it, the more of them have turned to look, being looked at.</summary>
    AudioStreamPlayer? _humS, _stareS; float _stare;
    void Hear(float dt)
    {
        _stare = Mathf.MoveToward(_stare, _on > 0 && _seen != null ? Mathf.Max(_seen[2], Enumerable.Range(0, Crowd).Any(i => _seen[Head + i * Each + 4] > 0) ? 0.8f : 0) : 0, dt * 0.6f);
        if (_on <= 0) { if (_humS != null) { _humS.QueueFree(); _stareS?.QueueFree(); _humS = _stareS = null; } return; }
        if (_humS == null || !GodotObject.IsInstanceValid(_humS)) { AudioStreamPlayer P(string f) { var w = Loops(f); var p = new AudioStreamPlayer { Stream = w, VolumeDb = -60, Autoplay = true }; A.AddChild(p); return p; } _humS = P("hum178.wav"); _stareS = P("stare178.wav"); }
        _humS.VolumeDb = Mathf.LinearToDb(0.0001f + 0.42f * _on); _stareS!.VolumeDb = Mathf.LinearToDb(0.0001f + 0.4f * _on * _stare);
    }
    static AudioStream? Loops(string f) { var s = (AudioStream?)Sfx.Get(AnnexMesh.AssetPath(f))?.Duplicate(); if (s is AudioStreamWav w) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); } return s; }

    void Look(float dt)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Prepare(); _prep += (float)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; _since += dt; bool on = _seen != null && _since < 0.6f && _seen[1] > 0 && Players.Local is { KillTimer: >= 0 }; _on = Mathf.MoveToward(_on, on ? 1 : 0, dt * 5);
        Hear(dt); foreach (var d in _depth) if (GodotObject.IsInstanceValid(d) && d.Visible != on) d.Visible = on;
        if (_warm <= 4) return; if (_on <= 0) { if (_lens!.Visible) { _lens.Visible = false; foreach (var b in _draw) b.Root.Visible = false; } return; }
        if (_draw[0].Root.Scale.X < 0.01f) _draw[0].Root.Scale = _speck; _lens!.Visible = true;
        _lensMat.SetShaderParameter(Sn.Of("k"), _on); var v = _lens.GetViewport().GetVisibleRect().Size; _lensMat.SetShaderParameter(Sn.Of("aspect"), v.X / Mathf.Max(1, v.Y)); if (_seen == null) return; var eye = Players.Local!.Camera.GlobalPosition;
        for (int i = 0; i < _draw.Count; i++)
        {
            var b = _draw[i]; var n = b.Root; int k = Head + i * Each; var to = new Vector3(_seen[k], _seen[k + 1], _seen[k + 2]); bool here = to.Y > -4000; if (!here) { n.Visible = false; continue; }
            if (!n.Visible || n.GlobalPosition.DistanceTo(to) > 3) { n.Visible = true; n.GlobalPosition = to; n.Rotation = new Vector3(0, _seen[k + 3], 0); _roof[i] = 0; }
            var was = n.GlobalPosition; bool roused = _seen[k + 4] > 0; n.GlobalPosition = was.Lerp(to, Mathf.Min(1, dt * 5)); n.Rotation = new Vector3(0, Mathf.LerpAngle(n.Rotation.Y, _seen[k + 3], Mathf.Min(1, dt * (roused ? 9 : 5))), 0);
            if (((long)Core.Tick.Frame + i) % 24 == 0 || _roof[i] == 0) { var up = was + Vector3.Up * 0.3f; _roof[i] = A.GetWorld3D().DirectSpaceState.Cast(Ray.Q(up, up + Vector3.Up * 4, 1)) is { Count: > 0 } hit ? hit.Position.Y - was.Y : 4.3f; }
            var q = new Quaternion(Vector3.Up, -n.Rotation.Y); if (_new) b.Blow(_seen[k + 5], (int)_seen[k + 6]);
            float notice = roused ? 1 : i < _seen[2] * Crowd ? 0.9f : 0; b.Pose(dt, q * (n.GlobalPosition - was), _roof[i], roused ? 1 : 0, notice, q * (eye - n.GlobalPosition));
        }
        _new = false;
    }
    static Shader? _lensCode; static Shader Lens => _lensCode ??= new Shader { Code = LensCode };
    const string LensCode = @"shader_type canvas_item; uniform sampler2D scr : hint_screen_texture, filter_linear; uniform float k = 1.0; uniform float aspect = 1.78;
float box(vec2 p, vec2 b, float r){ vec2 d = abs(p) - b + r; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - r; }
void fragment(){ vec2 p = (SCREEN_UV - 0.5) * vec2(aspect, 1.0); float sh = 0.0042 * k; vec3 l = texture(scr, SCREEN_UV + vec2(sh, 0.0)).rgb, r = texture(scr, SCREEN_UV - vec2(sh, 0.0)).rgb, m = texture(scr, SCREEN_UV).rgb;
 float gl = dot(l, vec3(0.3, 0.59, 0.11)), gr = dot(r, vec3(0.3, 0.59, 0.11)); vec3 st = vec3(gr * 1.18, gl * 0.72, gl * 1.22 + 0.006); st = mix(st, st * vec3(m.r + 0.35, m.g + 0.35, m.b + 0.35), 0.45); float side = smoothstep(-0.55, 0.55, p.x); st *= mix(vec3(0.72, 0.95, 1.22), vec3(1.22, 0.86, 0.78), side);
 float d = box(p, vec2(aspect * 0.5 - 0.035, 0.455), 0.13); float nose = length((p - vec2(0.0, 0.66)) * vec2(1.0, 0.62)) - 0.20; float e = smoothstep(-0.028, 0.03, max(d, -nose)); vec3 card = vec3(0.30, 0.29, 0.27) * (0.35 + 1.6 * dot(texture(scr, vec2(0.5)).rgb, vec3(0.33)));
 COLOR = vec4(mix(m, mix(st, card, e), k), 1.0); }";

    float _prep, _lookMs, _think; public override void Tick(float ft) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Look(ft / 70f); _lookMs += (float)System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds; }
    public override void JoinerTick(float dt) => Look(dt);
    public override string Describe() => $"worn {Wears(Player)} for {_worn:0} s, told {_told}, here {(_crowd.TryGetValue(Player.Slot, out var c) ? $"{c.Count(b => b.Here)} roused {c.Count(b => b.Rouse > 0)} nearest {c.Where(b => b.Here).Select(b => Flat(b.At, Feet(Player))).DefaultIfEmpty(99).Min():0.0} m" : "none")} drawn {_draw.Count(d => d.Root.Visible)} ready {_warm > 4} injuries {Player.Injuries:0.00} fps ticks {Core.Tick.Frame}";

    // ---------------------------------------------------------------- tests

    readonly List<float> _gaps = new(); double _gpu; float _all; int _tst; NpcHuman? _tn; public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 178 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.SetPitch(0); }
        void Wear() { var it = Item("SCP-178", Temp, PlayerLocal + Vector3.Up); Inv.PickItem(it); Inv.SelectedItem = it; Inv.OnUsed(); P($"worn {Wears(Player)} marked {Inv.IsWorn(it)}"); } Being[] C() => _crowd[Player.Slot];
        void Set(Being b, Vector3 l) { b.Here = true; b.At = b.Goal = W(l) with { Y = Feet(Player).Y }; b.Wait = 30; b.Rouse = 0; }
        switch (arg)
        {
            case "wear": case "shot": if (_tst == 1) { Go(new Vector3(-1.6f, 0, 4.6f), 200); Wear(); } if (_tst == 3 && arg == "shot") { Set(C()[0], new Vector3(0.9f, 0, 8.6f)); Set(C()[1], new Vector3(-0.8f, 0, 7.4f)); Set(C()[2], new Vector3(2.6f, 0, 7.2f)); foreach (var b in C()) b.Yaw = Rnd(-3, 3); C()[1].Yaw = Mathf.DegToRad(RootYawDeg); } if (_tst % 3 == 0) P(Describe()); break;
            // the longest frames before and after they go on, for the first time and for the second (user 2026-12-29: "a small freeze")
            case "freeze":
                if (_tst == 1) { Go(new Vector3(-1.6f, 0, 4.6f), 200); ulong last = Time.GetTicksUsec(); RenderingServer.ViewportSetMeasureRenderTime(A.GetViewport().GetViewportRid(), true); A.GetTree().ProcessFrame += () => { ulong n = Time.GetTicksUsec(); _gaps.Add((n - last) / 1000f); _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(A.GetViewport().GetViewportRid()); _all += _lookMs; if (n - last > 40000) P($"slow frame {(n - last) / 1000f:0} ms at step {_tst}, warm {_warm}, drawn {_draw.Count}, prepared in {_prep:0.0} ms, looked in {_lookMs:0.0} ms, thinking {_think:0.0} ms, {(Sculpt178.Started ? Sculpt178.Sizes : "not started")}"); _prep = _lookMs = _think = 0; last = n; }; }
                if (_tst is 8 or 14 or 18) { P($"frames so far: worst {string.Join(" ", _gaps.OrderByDescending(x => x).Take(4).Select(x => x.ToString("0.0")))} ms of {_gaps.Count}; a frame: {_all / _gaps.Count:0.00} ms to move them, {_gpu / _gaps.Count:0.00} ms of graphics card in all; ready {_warm > 4}, {(Sculpt178.Started ? Sculpt178.Sizes : "not started")}"); _gaps.Clear(); _all = 0; _gpu = 0; }
                if (_tst == 8) Item("SCP-178", Temp, PlayerLocal + Vector3.Up); if (_tst == 10) { var it = A.Facility!.Items.First(i => i.Data.TempName == Temp && L(i.GlobalPosition).DistanceTo(Stand) > 2); Inv.PickItem(it); } if (_tst is 12 or 14 or 16) { var w = System.Diagnostics.Stopwatch.StartNew(); Inv.SelectedItem = Inv.Slots.First(s => s?.Data.TempName == Temp); Inv.OnUsed(); P($"used in {w.Elapsed.TotalMilliseconds:0.0} ms, worn {Wears(Player)}"); } break;
            // the moments of a blow, side by side, for pictures: from the front (strip), or from the side (stripside)
            case "strip": case "stripside":
                if (_tst == 1) { Sculpt178.Step(true); Go(new Vector3(0, 0, 1.4f)); float[] at = { -0.8f, -0.3f, -0.1f, -0.02f, 0.05f, 0.2f }; for (int i = 0; i < 6; i++) { var b = Sculpt178.Make(i % 3, 0); A.AddChild(b.Root); b.Root.GlobalPosition = W(new Vector3(-3.1f + i * 1.25f, 0, 6.6f)); b.Root.Rotation = new Vector3(0, Mathf.DegToRad(RootYawDeg + (arg == "strip" ? 180 : 90)), 0); for (float t = -1.6f; t < at[i]; t += 1 / 70f) { b.Blow(t < 0 ? (t > -0.45f ? -t : 9) : 0.75f - t, t < 0 ? 1 : 2); b.Pose(1 / 70f, default, 3.9f, i == 0 ? 0 : 1, i == 0 ? 0 : 1, new Vector3(0, 1.65f, -1.1f)); } } P(Sculpt178.Sizes); } break;
            // one of them, roused, straight in front, for pictures through the glasses
            case "fight": if (_tst == 1) { Go(new Vector3(0.2f, 0, 5.0f)); Wear(); } if (_tst == 6) { foreach (var b in C()) { b.Here = false; b.Cd = 60; } Set(C()[1], L(Feet(Player)) + new Vector3(0, 0, 0.6f)); C()[1].Rouse = 3; } if (_tst is > 5 and < 16) P(Describe()); break;
            case "touch": if (_tst == 1) { Go(new Vector3(0, 0, 5.2f)); Wear(); } if (_tst == 4) Set(C()[0], L(Feet(Player)) + new Vector3(0, 0, 0.5f)); if (_tst == 7) { P("away"); Go(new Vector3(0, 0, 1.4f)); foreach (var b in C()) if (Flat(b.At, Feet(Player)) < 5) b.Here = false; } if (_tst == 11) Inv.DropItem(Inv.Slots.First(s => s?.Data.TempName == Temp)!); if (_tst > 3 && _tst < 16) P(Describe()); break;
            case "off": if (_tst == 1) { Go(new Vector3(0, 0, 5.2f)); Wear(); } if (_tst == 4) Set(C()[0], L(Feet(Player)) + new Vector3(0, 0, 0.5f)); if (_tst == 5) { var it = Inv.Slots.First(s => s?.Data.TempName == Temp)!; Inv.SelectedItem = it; Inv.OnUsed(); } if (_tst is > 3 and < 12) P(Describe() + " | " + Messages.Text); break;
            case "long": if (_tst == 1) { Go(new Vector3(0, 0, 5.2f)); Wear(); } if (_tst == 5) _worn = 228; if (_tst % 4 == 0) { P(Describe()); if (_crowd.TryGetValue(Player.Slot, out var cc)) P("facing " + string.Join(" ", cc.Where(b => b.Here).Select(b => { var d = Feet(Player) - b.At; return $"{Mathf.RadToDeg(Mathf.Abs(Mathf.AngleDifference(b.Yaw, Mathf.Atan2(-d.X, -d.Z)))):0}"; }))); } break;
            case "chase": if (_tst == 1) { Go(new Vector3(0, 0, 9.4f), 0); Wear(); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 4.6f), 180, "D-1780"); _tn.MakeAutonomous(HumanRole.ClassD, _tn.GlobalPosition, 3); } if (_tst == 3) { for (int i = 0; i < 5; i++) Set(C()[i], new Vector3(-1.6f + i * 0.8f, 0, 7)); _tn!.AttackPlayer(); } if (_tst is > 2 and < 16) P($"{Describe()} D health {_tn!.Health:0} dead {_tn.IsDead} fights {_tn.FightsPlayer} at {L(_tn.GlobalPosition):0.0}"); break;
            default: if (_tst == 1) Go(new Vector3(0, 0, 5)); P(Describe()); break;
        }
    }

    // ---------------------------------------------------------------- papers

    const string DocText = "Item #: SCP-178\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-178 is stored in a Class 3 container. When it isn't being tested, at least two armed personnel with Level 3 clearance stand guard over it. Taking it out needs written permission from Level 4 or higher. Since Incident 178-14-Alpha every test is watched remotely: nobody but the test subject is in the room.\n\nDescription: SCP-178 is a pair of white cardboard stereoscopic glasses, the left lens blue and the right lens red. The card has yellowed a little with age. Nothing about the object itself is unusual, and stereo pictures look the way they should through it.\n\nWhoever wears it also sees large two-legged beings, standing about or walking among everybody else. They are docile. Some are curious, and will lean over a person's shoulder to see what they're reading.\n\nAny attempt to deal with one - to touch it, to speak to it - ends with deep cuts appearing on the person, in threes, side by side, and they go on appearing. No instrument has ever recorded anything there. Wearers say the beings make no sound.\n\nAddendum 1: Recovered in Tennessee by an agent placed with the Fish and Wildlife Service, sent after an animal attack on the second floor of a house. The glasses were under a bed. He put them on. One of them was an inch from his face. He took them off again, very slowly, and walked out.";
    const string Tests = "FILE 178-E (extracts)\n\nTest 1. The subject was told nothing. He threw the glasses across the room and would only say that it had too many eyes. He wouldn't wear them again.\n\nTest 2. The subject describes a smooth head, and a second pair of arms that end in points. It looked at her for two minutes and thirty-seven seconds, and then it looked at something else. She sat quite still for a further eighteen minutes. No injuries.\n\nTest 3. The subject threw a tennis ball at one. The ball went through. It took less than a second.\n\nTest 4. The subject was told to say hello.\n\nTest 6. The subject counts nine of them in the chamber. Then he counts three in here with us. One is leaning over the\n\n[The rest of the page has been removed. See Incident Report 178-14-Alpha.]\n\nTest 7. Chamber divided by glass. The subject reports four of them beating on it. We heard nothing. He took the glasses off, as he had been told to. That made no difference.\n\nTest 8. The glasses were held to a camera. She says three of them are crouching in front of the monitor.\n\nNote, by hand: They only mind if you mind them. Walk round. - K.";
}
