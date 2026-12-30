using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Game.Events;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-158 and the bodies of SCPs (user 2026-12-27): any soul goes into any empty body, an SCP's too. An unseen rider - an
/// ordinary NPC with its own model hidden - carries the mind about, and the SCP's body is drawn where the rider is, walking its
/// own walk; so every mind works in every body. The body brings what it could do (Gifts). And what's seen of it on the table:
/// the soul coming up out of somebody, or going down into them, in its own colour.
/// </summary>
public sealed partial class Scp158
{
    sealed class Ride { public string Body = ""; public NpcHuman R = null!; public Node3D N = null!; public float Off, T; public Vector3 Was; public readonly List<(CollisionObject3D o, uint l, uint m)> Col = new(); }
    readonly List<Ride> _rides = new(); readonly NpcHuman?[] _riders = new NpcHuman?[3];
    /// <summary>What the body does for whoever's in it: how fast, how hard, can it be hurt, and what they find out on waking.</summary>
    static readonly Dictionary<string, (float speed, float hit, bool proof, string note)> Gifts = new()
    {
        ["049"] = (1, 2.6f, false, "The long hands come up, and turn over. There's something in them that stops people."), ["096"] = (1.7f, 2.2f, false, "They stand up, and up. The arms reach the floor. They hide the face at once, without knowing why."),
        ["106"] = (0.9f, 1.7f, true, "The floor goes soft and black where they put their feet. They try to step off it, and it comes too."), ["173"] = (3.2f, 2, true, "Nothing moves. Then you blink, and it's looking the other way."),
        ["939"] = (1.35f, 1.9f, false, "It opens its mouth, and goes on opening it. Nobody told them about the teeth."), ["966"] = (1.1f, 1.4f, false, "They can't seem to stand up straight, and they can't close the mouth."), ["066"] = (1.1f, 0.5f, false, "It rolls over, all yarn, and says something that comes out as six notes."),
        ["076"] = (1.8f, 2.2f, false, "They get up as if they weighed nothing, and stare at what the arms look like now."), ["105"] = (1, 1, false, "They look at the hands, and then at every photograph in the room."), ["165"] = (1.3f, 1.5f, true, "The heap shivers, and tries to sit up, and pours back down. It has another go."),
        ["017"] = (1.3f, 1, true, "It stands up off the floor with no light in it anywhere, and holds a hand up in front of where a face would be."), ["023"] = (1.6f, 1.6f, false, "The great dog gets up, falls over its own legs, and gets up again."), ["053"] = (1, 0.4f, true, "\"Why's everything so high up?\""),
        ["054"] = (1.1f, 1.1f, true, "They hold up a hand, and see the table through it."), ["058"] = (1.4f, 1.7f, true, "Four tentacles go four ways. It's a while before they agree on one."), ["060"] = (1.4f, 1.5f, true, "The bones stand up, and catch. It doesn't seem to hurt them at all."),
        ["088"] = (0.9f, 1.5f, false, "They swallow, and something hisses, and they're careful about swallowing after that."), ["114"] = (1, 1, false, "They look round at the people looking at them, and take a step back."), ["121"] = (1.1f, 1.7f, false, "A chair, a dresser and half a bed get up together. A drawer slides out, and is pushed back in."),
        ["126"] = (1.1f, 1, true, "\"Hello? Is it dark in here for everybody?\" There's nobody on the floor where the voice is."), ["056"] = (1, 1.1f, false, "Whatever they were expecting to look like, it's what they look like. It suits them."), ["069"] = (1, 1, false, "They touch the face, and it's nearly a face they know."),
        ["073"] = (1.1f, 1.4f, true, "There's a mark on the forehead. They keep rubbing at it, and it keeps not coming off."), ["082"] = (1, 1.9f, false, "They stand, and the floor lets them know about it. The stomach says something, and they put both hands on it."),
    };
    Ride? Riding(NpcHuman b) { foreach (var r in _rides) if (r.R == b) return r; return null; }
    (float speed, float hit, bool proof, string note) Gift(NpcHuman b) => Riding(b) is { } r ? Gifts.GetValueOrDefault(r.Body, (1, 1, false, "")) : (1, 1, false, "");

    void MakeRiders() { for (int i = 0; i < _riders.Length; i++) { var n = _riders[i] = Human(NpcHuman.Kind.ClassD, new Vector3(-2 + i, 0, 9), 0, "Rider 158-" + (i + 1)); n.BodyHidden = true; Park(n); } }
    void Park(NpcHuman n) { n.State = 99; n.Role = HumanRole.None; n.KnockedOut = 0; n.PoseHook = null; n.SpeedScale = 1; n.PunchInjury = 0.07f; n.DamageHook = null; n.AnimByMotion = false; n.Disguise = null; n.ProcessMode = Node.ProcessModeEnum.Disabled; n.GlobalPosition = W(Table) + Vector3.Down * 60; n.Hide(); }

    /// <summary>The empty bodies of SCPs by the table.</summary>
    IEnumerable<(string kind, Node3D n)> Husks() { foreach (var k in _still.Keys.ToList()) if (!_rides.Any(r => r.Body == k) && !_dead.Contains("body" + k) && Frozen(k) is { } n && Near(n) < Reach) yield return (k, n); }

    bool Mount(string kind, Node3D n, Soul s)
    {
        if (_riders.FirstOrDefault(q => q != null && GodotObject.IsInstanceValid(q) && !q.IsDead && !_rides.Any(x => x.R == q)) is not { } r) return false;
        var at = _still[kind]; float floor = AnnexWorld.Floor(A, at + Vector3.Up * 0.5f); r.ProcessMode = Node.ProcessModeEnum.Pausable; r.Show(); r.Health = r.MaxHealth = kind is "173" or "106" or "058" or "121" ? 250 : 150; r.GlobalPosition = new Vector3(at.X, floor + 0.66f, at.Z); r.Velocity = Vector3.Zero; r.Yaw = Mathf.RadToDeg(n.GlobalRotation.Y);
        Climb(kind, r, n, at.Y - floor); Wake(r, s); Strong(r, kind); r.KnockedOut = 0; SayNear(r, Gifts.GetValueOrDefault(kind).note ?? "", 7); return true;
    }
    /// <summary>What the body gives a person (the minds take it from Gift as they go).</summary>
    static void Strong(NpcHuman r, string kind) { var g = Gifts.GetValueOrDefault(kind, (1, 1, false, "")); r.SpeedScale = Mathf.Clamp(g.Item1, 0.85f, 1.6f); r.PunchInjury = 0.07f * g.Item2; if (g.Item3) r.DamageHook = (_, _, _) => true; }
    void Climb(string kind, NpcHuman r, Node3D n, float off)
    {
        var d = new Ride { Body = kind, R = r, N = n, Off = off, Was = r.GlobalPosition }; foreach (var o in n.FindChildren("*", "CollisionObject3D", true, false).OfType<CollisionObject3D>().Concat(n is CollisionObject3D c ? new[] { c } : Array.Empty<CollisionObject3D>())) { d.Col.Add((o, o.CollisionLayer, o.CollisionMask)); o.CollisionLayer = 0; o.CollisionMask = 0; }
        _rides.Add(d); if (Log) GD.Print($"[158] {r.Name} rides {kind} off {off:0.00}");
    }
    /// <summary>Nobody in it any more: it stands where it stopped.</summary>
    void Dismount(Ride d, bool park = true) { _rides.Remove(d); foreach (var (o, l, m) in d.Col) if (GodotObject.IsInstanceValid(o)) { o.CollisionLayer = l; o.CollisionMask = m; } if (park) { if (d.R.IsDead) d.R.Hide(); else Park(d.R); } }

    float _rideT;
    /// <summary>After a load: back into the bodies, once each one's own module has it standing again.</summary>
    void Remount(float dt)
    {
        _rideT += dt; for (int i = _rideIn.Count - 1; i >= 0; i--)
        {
            var (body, who, off) = _rideIn[i]; if (who < 0 || who >= _riders.Length || _riders[who] is not { } r || !GodotObject.IsInstanceValid(r)) { _rideIn.RemoveAt(i); continue; } if (Frozen(body) is not { } husk) { if (_rideT > 20) { _rideIn.RemoveAt(i); Park(r); } continue; }
            _rideIn.RemoveAt(i); r.BodyHidden = true; r.ProcessMode = Node.ProcessModeEnum.Pausable; r.Show(); if (_still.TryGetValue(body, out var at)) r.GlobalPosition = at - Vector3.Up * (off - 0.64f); husk.ProcessMode = Node.ProcessModeEnum.Disabled; Climb(body, r, husk, off); if (!_walk.Any(w => w.body == r.Name.ToString())) Strong(r, body);
        }
    }
    void Rides(float dt, float ft)
    {
        if (_rideIn.Count > 0) Remount(dt);
        if ((_still.ContainsKey("966") || _onKind == "966" && _w >= 0) && Frozen("966") is Npc966 thin) thin.Unseen(Players.Local is { WearingNightVision: > 0 });
        for (int i = _rides.Count - 1; i >= 0; i--)
        {
            var d = _rides[i]; if (!GodotObject.IsInstanceValid(d.R) || !GodotObject.IsInstanceValid(d.N)) { _rides.RemoveAt(i); continue; }
            if (d.R.IsDead) { _dead.Add("body" + d.Body); SayNear(d.R, $"SCP-{Num(d.Body)}'s body goes over, and there's nobody left in it to get it up.", 7, 12); d.N.RotateObjectLocal(Vector3.Right, 0.25f); Dismount(d); continue; }
            var p = d.R.GlobalPosition; float step = Flat(p, d.Was); d.Was = p; var at = p + Vector3.Up * (d.Off - 0.64f); if (d.Body == "173" && Players.All.Any(o => GodotObject.IsInstanceValid(o) && Watched(d.R, o))) { d.R.ExtraMove = 0; d.R.Velocity = Vector3.Zero; if (d.R.State != 99) { d.R.State = 99; d.T = -1; } if (step > 0) { d.R.GlobalPosition = _still[d.Body] - Vector3.Up * (d.Off - 0.64f); d.Was = d.R.GlobalPosition; } continue; }
            if (d.T < 0 && !_walk.Any(w => w.body == d.R.Name.ToString())) { d.T = 0; d.R.State = 0; }   // (a person in the statue: they can go on)
            _still[d.Body] = at; d.N.GlobalPosition = at; d.N.GlobalRotation = new Vector3(0, Mathf.DegToRad(d.R.Yaw), 0); Gait(d, step, ft);
            if ((d.T += dt) > 2.5f) { d.T = 0; if (d.Body == "106") Decals.SpawnOnFloor(d.R, 0, p, 0.14f); if (d.Body == "060" && step > 0.004f) AnnexFires.Start(A, p + Vector3.Down * 0.6f, 0.25f, 4, "158"); }
        }
    }
    /// <summary>The body's own walk: the SCP's animation, moved on by how far the rider went.</summary>
    void Gait(Ride d, float step, float ft)
    {
        float v = step / Units.BlitzToMeters; bool go = v > 0.002f;
        switch (d.N)
        {
            case Npc049 n: if (go) n.Animate(Mathf.Clamp(n.Frame, 346, 358), 393, v * 38); else n.Animate(269, 345, 0.2f); break;
            case Npc096 n: if (v > 0.035f) n.AnimateExt(907, 935, v * 8); else if (go) n.AnimateExt(1383, 1456, v * 45); else n.AnimateExt(423, 471, 0.2f); break;
            case Npc106 n: if (go) n.AnimateExt(284, 333, v * 43); else n.AnimateExt(334, 494, 0.3f); break;
            case Npc939 n: if (go) n.AnimateExt(644, 683, v * 28); else n.AnimateExt(290, 405, 0.1f); break;
            case Npc966 n: if (go) n.Animate(580, 628, v * 25); else n.Animate(2, 214, 0.25f); break;
            case Npc173: break;
            case Npc066 n: if (go) foreach (var c in n.GetChildren()) if (c is Node3D m) { m.RotateObjectLocal(Vector3.Right, -step * 3); break; } break;
            case NpcHuman n: if (n.ScpTag == "076") { AnnexAble.RidePose(ft, v); break; } bool guard = n.Type == NpcHuman.Kind.Guard; if (!go) n.Animate(guard ? 77 : 210, guard ? 201 : 235, guard ? 0.2f : 0.1f); else if (v > 0.024f) n.Animate(guard ? 39 : 301, guard ? 76 : 319, v * (guard ? 40 : 18)); else n.Animate(guard ? 1 : 236, guard ? 38 : 260, v * (guard ? 40 : 18)); n.PuppetPose(); break;
            default: A.Modules.Find(m => m.Number == d.Body)?.Ridden(d.N, step, ft); break;
        }
    }

    // ---------------------------------------------------------------- a soul's colour

    /// <summary>What colour a soul is, by its label's code: people by what they did, SCPs each their own.</summary>
    public static Color Hue(float code) => LabelOf(code) switch
    {
        "D-Class" => new(1f, 0.55f, 0.16f), "Researcher" => new(0.75f, 0.92f, 1f), "MTF Guard" => new(0.25f, 0.45f, 1f),
        "SCP-049" => new(0.35f, 0.8f, 0.45f), "SCP-096" => new(1f, 0.93f, 0.9f), "SCP-106" => new(0.32f, 0.38f, 0.12f), "SCP-173" => new(0.75f, 0.62f, 0.42f), "SCP-939" => new(0.95f, 0.12f, 0.08f), "SCP-966" => new(0.6f, 0.45f, 0.75f), "SCP-066" => new(0.2f, 0.85f, 0.95f),
        "SCP-035" => new(0.55f, 0.1f, 0.75f), "SCP-076-2" => new(0.75f, 0.02f, 0.12f), "SCP-105" => new(1f, 0.8f, 0.3f), "SCP-165" => new(0.9f, 0.7f, 0.35f), "SCP-017" => new(0.12f, 0.1f, 0.2f), "SCP-023" => new(1f, 0.3f, 0.02f), "SCP-053" => new(1f, 0.55f, 0.75f),
        "SCP-054" => new(0.1f, 0.5f, 0.9f), "SCP-058" => new(0.6f, 0.02f, 0.05f), "SCP-060-A" => new(1f, 0.4f, 0.05f), "SCP-088" => new(0.45f, 0.75f, 0.1f), "SCP-114" => new(0.95f, 0.25f, 0.4f), "SCP-121" => new(0.5f, 0.33f, 0.2f), "SCP-126" => new(0.9f, 0.95f, 1f),
        "SCP-056" => new(0.95f, 0.85f, 0.35f), "SCP-069" => new(0.55f, 0.65f, 0.7f), "SCP-073" => new(0.2f, 0.6f, 0.55f), "SCP-082" => new(0.7f, 0.25f, 0.8f), _ => new(1f, 0.86f, 0.6f),
    };
    static void Tint(Node soul, Color c, bool inHand)
    {
        foreach (var n in soul.GetChildren()) if (n is MeshInstance3D m)
        {
            if (inHand && m.MaterialOverride is ShaderMaterial sm) { sm = (ShaderMaterial)sm.Duplicate(); sm.SetShaderParameter(Sn.Of("tint"), c); m.MaterialOverride = sm; }
            else { float dark = c.R + c.G + c.B < 0.8f ? 0.9f : 2.0f; m.MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.5f, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = dark }; }
        }
    }

    // ---------------------------------------------------------------- the soul going up, and coming down

    const int Beads = 30; Node3D _wisp = null!; OmniLight3D _wispL = null!; readonly Node3D[] _wispN = new Node3D[Beads]; Node3D? _give; string _giveKind = ""; string _wispCol = ""; Transform3D _fxAt; Vector3 _fxScale; bool _fxLie; Node3D? _fxN; float _fxSnd;
    void MakeWisp()
    {
        _wisp = new Node3D { Name = "Wisp", Visible = false }; Root.AddChild(_wisp); for (int i = 0; i < Beads; i++) { var n = _wispN[i] = new Node3D { Name = "W" + i }; _wisp.AddChild(n); const float r = 0.06f; n.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 2.6f, RadialSegments = 12, Rings = 6 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); }
        _wispL = new OmniLight3D { OmniRange = 4, LightEnergy = 1.4f }; _wisp.AddChild(_wispL);
    }
    /// <summary>The colour goes by the writing on the jar in the machine: a joined player's machine has that too.</summary>
    void WispColour(float code) { string t = LabelOf(code); if (t == _wispCol) return; _wispCol = t; var c = Hue(code); foreach (var n in _wispN) Tint(n, c, false); _wispL.LightColor = c; Fx("hue", code); }
    public override void PlayFx(string fx, float[] a) { if (fx == "hue" && ScpcbD.Game.GameRoot.NetPuppet) { var c = Hue(a[0]); foreach (var n in _wispN) Tint(n, c, false); _wispL.LightColor = c; } }

    float CodeOf(string kind, NpcHuman? n)
    {
        if (n != null && _walk.Find(w => w.body == n.Name.ToString()).kind is { Length: > 0 } k) kind = k; else if (n != null && kind == "human") return Code(new Soul { Who = n.DisplayName, Role = Was(n) }); return Code(new Soul { Kind = kind });
    }
    static HumanRole Was(NpcHuman n) => n.Role != HumanRole.None ? n.Role : Looks(n);

    /// <summary>The arm at work on somebody, each tick: k through it, up or down.</summary>
    void Working(Node3D on, string kind, bool giving, float dt)
    {
        var person = on as NpcHuman; bool lying = person != null && kind is "human" or "035" && Riding(person!) == null; if (person != null && Riding(person) is { } rd) { on = rd.N; kind = rd.Body; lying = false; }
        if (_fxN != on) { Settle(); _fxN = on; _fxLie = lying; _fxAt = on.GlobalTransform; _fxScale = on.Scale; _fxSnd = 0; }
        var chest = (lying ? on.GlobalPosition + W(Vector3.Zero).DirectionTo(W(Vector3.Right)) * 0.95f : _fxAt.Origin with { Y = AnnexWorld.Floor(A, _fxAt.Origin + Vector3.Up * 0.4f) } + Vector3.Up * 1.0f); var claw = W(Table + new Vector3(0, 1.75f, 0)); if (lying) chest = W(Table + new Vector3(0.1f, 1.05f, 0));
        // how far the soul is on its way, and how hard it pulls at the body
        float k = giving ? 1 - Mathf.SmoothStep(2.6f, 6.2f, _w) : Mathf.SmoothStep(3.6f, 7.4f, _w), pull = giving ? Mathf.SmoothStep(5.2f, 6.4f, _w) * (1 - Mathf.SmoothStep(7.4f, 8.8f, _w)) : Mathf.SmoothStep(2.6f, 3.8f, _w) * (1 - Mathf.SmoothStep(6.6f, 7.4f, _w));
        bool seen = giving ? _w is > 2.2f and < 6.6f : _w is > 3.5f and < 8.2f; _wisp.Visible = seen; Vector3 head = chest;
        // one strand, from where it's leaving to where it's got to: thick at the head, thin where it's still holding on
        for (int i = 0; i < Beads; i++) { float u = i / (Beads - 1f), q = giving ? Mathf.Lerp(k, Mathf.Min(1, k + 0.75f), u) : Mathf.Lerp(k, Mathf.Max(0, k - 0.75f), u); var at = chest.Lerp(claw, q) + new Vector3(Mathf.Sin(_t * 3.1f + q * 7), 0.4f * Mathf.Sin(_t * 2.3f + q * 9), Mathf.Cos(_t * 2.6f + q * 6)) * 0.13f * Mathf.Sin(q * Mathf.Pi); if (i == 0) head = at; _wispN[i].GlobalPosition = at; _wispN[i].Scale = Vector3.One * Mathf.Lerp(1.25f, 0.3f, Mathf.Pow(u, 0.7f)) * (1 + 0.12f * Mathf.Sin(_t * 8 - i * 0.9f)); }
        _wispL.GlobalPosition = head;
        if (pull <= 0.001f) { Settle(); return; } float shake = Mathf.Sin(_t * 43) * pull, slow = Mathf.Sin(_t * 7) * pull;
        if ((_fxSnd -= dt) <= 0) { _fxSnd = 1.1f; string? s = kind switch { "173" => $"SFX\\SCP\\173\\Rattle{1 + Rng.Next(3)}.ogg", "106" => $"SFX\\SCP\\106\\Corrosion{1 + Rng.Next(3)}.ogg", "096" => "SFX\\SCP\\096\\ElevatorSlam.ogg", "939" => $"SFX\\SCP\\939\\0Alert{1 + Rng.Next(3)}.ogg", "966" => "SFX\\SCP\\966\\Idle1.ogg", "066" => $"SFX\\SCP\\066\\Notes{1 + Rng.Next(6)}.ogg", "121" => Ax("creak121.wav"), "165" => Ax("hiss165.wav"), "023" or "058" or "088" => Ax("growl065_0.wav"), _ => $"SFX\\Character\\D9341\\breath{Rng.Next(5)}.ogg" }; if (s != null) Sfx.Play3D(on, s, 14, 0.8f); }
        if (lying)
        {
            // on the table: the back comes up off it after what's leaving, both arms go up and shake, and it all drops
            person!.ModelTilt = new Vector3(shake * 0.03f, Mathf.Pi, 0); person.ModelShift = new Vector3(0, 0.055f * pull + 0.012f * shake, 0); var up = W(Table + new Vector3(0.45f, 1.05f + 0.75f * pull, 0)); var side = W(Vector3.Forward) - W(Vector3.Zero); person.ReachR = up + side * (0.2f + 0.03f * shake); person.ReachL = up - side * (0.2f - 0.03f * shake); return;
        }
        // an SCP goes in its own way
        var pos = _fxAt.Origin; var rot = _fxAt.Basis.Orthonormalized().GetEuler(); var size = _fxScale;
        switch (kind)
        {
            case "173": rot.Y += shake * 0.09f; rot.Z += shake * 0.02f; break;   // stone: it only rattles
            case "106": pos.Y -= 0.55f * pull; rot.Y += slow * 0.5f; break;   // he tries to go down through the floor
            case "096": pos.Y += 0.16f * pull; rot.X -= 0.38f * pull; rot.Z += shake * 0.05f; break;
            case "049": pos.Y += 0.3f * pull; rot.X -= 0.2f * pull; rot.Z += slow * 0.07f; break;
            case "076": rot.X += 0.35f * pull; rot.Y += shake * 0.05f; break;   // he leans into it
            case "939" or "023" or "058": rot.X -= 0.45f * pull; pos.Y += 0.12f * pull; rot.Z += shake * 0.04f; break;   // up on the back legs
            case "066": pos.Y += 0.5f * pull; rot.Y += _w * 9 * pull; break;
            case "017": size *= new Vector3(1 - 0.35f * pull, 1 + 0.45f * pull, 1 - 0.35f * pull); break;   // drawn out thin
            case "165": size *= new Vector3(1 - 0.4f * pull, 1 + 1.3f * pull, 1 - 0.4f * pull); rot.Y += _w * 2 * pull; break;   // a pillar of sand
            case "121": rot.Z += shake * 0.06f; rot.X += slow * 0.06f; size *= 1 + 0.05f * shake; break;   // every drawer rattling
            case "054": size *= new Vector3(1 + 0.12f * slow, 1 + 0.25f * pull, 1 - 0.12f * slow); break;
            case "060" or "088": pos.Y += 0.2f * pull; rot.Y += shake * 0.12f; break;
            case "053" or "126": pos.Y += 0.22f * pull; break;
            default: pos.Y += 0.25f * pull; rot.X -= 0.25f * pull; rot.Z += shake * 0.04f; break;
        }
        on.GlobalTransform = new Transform3D(Basis.FromEuler(rot).Scaled(size), pos); if (on is NpcHuman h) { var r = h.GlobalBasis.X.Normalized() * 0.3f; h.ReachR = pos + r + Vector3.Up * (0.4f + 0.9f * pull); h.ReachL = pos - r + Vector3.Up * (0.4f + 0.9f * pull); h.PuppetPose(); }
    }
    void Settle() { if (_fxN is { } n && GodotObject.IsInstanceValid(n)) { if (n is NpcHuman h) { h.ReachR = h.ReachL = null; h.ModelTilt = null; h.ModelShift = Vector3.Zero; } if (!_fxLie) n.GlobalTransform = new Transform3D(_fxAt.Basis.Orthonormalized().Scaled(_fxScale), _fxAt.Origin); } _fxN = null; _wisp.Visible = _wisp.Visible && _w >= 0; }

    /// <summary>The claw comes down with the jar's soul in it, for this body ("" a person's; else the SCP whose body it is).</summary>
    void Give(Node3D? to, string kind)
    {
        if (to == null) { Say("There's nobody empty near the table to put it into.", 5); return; } if (_w >= 0 || Of(_jar) is not { } s) return; _give = to; _giveKind = kind; _on = null; _w = 0; WispColour(Code(s)); Sound(Ax("arm158.wav"), Table + Vector3.Up * 2, 12); if (Log) GD.Print($"[158] giving {s.Kind} {s.Who} to {(kind == "" ? to.Name : "SCP-" + kind)}"); Show();
    }
    void Given()
    {
        _w = -1; Settle(); _wisp.Visible = false; var to = _give; string kind = _giveKind; _give = null; if (to == null || !GodotObject.IsInstanceValid(to) || Of(_jar) is not { } s) { Show(); return; }
        if (kind == "") { if (((NpcHuman)to).IsDead) { Show(); return; } _souls.Remove(s); _jar = 1; Wake((NpcHuman)to, s); } else if (kind == s.Kind) { _souls.Remove(s); _jar = 1; Thaw(kind); SayNear(to, $"SCP-{Num(kind)} is itself again. It doesn't look grateful.", 5); } else if (Mount(kind, to, s)) { _souls.Remove(s); _jar = 1; } else Say("The claw comes down, and nothing in that body takes hold.", 5);
        Sound(Ax("lift158.wav"), Table + Vector3.Up, 12); Show();
    }

    // ---------------------------------------------------------------- tests: 158:m049 his mind in a person, 158:b049 a person in his body

    void MindTest(string k, Action<string> p)
    {
        if (_tst == 2) { _tn = Human(NpcHuman.Kind.ClassD, Table + new Vector3(0, 0, -1.6f), 0, "D-1589"); _sub?.Vanish(); foreach (var s in _sat) s?.Vanish(); Player.Teleport(W(new Vector3(2.4f, 0.7f, 8.4f)), 0); Wake(_tn, new Soul { Id = 90, Kind = k }); }
        if (_tst > 2 && Live.Here(_tn)) { var to = _tn!.GlobalPosition - Player.GlobalPosition; bool away = k == "173" && _tst is > 12 and < 24; Player.Teleport(Player.GlobalPosition, Mathf.Atan2(-to.X, -to.Z) + (away ? Mathf.Pi : 0)); if (k == "165" && _tst == 14) Player.PlayerSoundVolume = 5; }
        if (_tst > 3 && _tst % 2 == 0) p($"{(_tn is { } b && GodotObject.IsInstanceValid(b) ? $"at {L(b.GlobalPosition):0.0} hp {b.Health:0} ko {b.KnockedOut:0} dead {b.IsDead}" : "gone")} d {Near(Player):0.0} inj {Player.Injuries:0.00} sta {Player.Stamina:0} kill {Player.KillTimer:0} | {Messages.Text}");
    }
    /// <summary>For the camera: each kind held halfway through having it taken out, four seconds each.</summary>
    void LiftShots(string[] kinds, Action<string> p)
    {
        int i = (_tst - 2) / 4; if (_tst < 2 || i >= kinds.Length) return; string k = kinds[i]; PlayerController.GodMode = true; if ((_tst - 2) % 4 == 1 && k is not ("human" or "give")) { Stand(k, p); return; } if ((_tst - 2) % 4 > 0) { if (_w >= 0) _w = k == "give" ? 4.4f : 5.6f; return; }
        if (_w >= 0) Off(false); Full158(); Player.Teleport(W(new Vector3(2.9f, 0.7f, 10.6f)), Mathf.DegToRad(RootYawDeg)); p("now " + k);
        if (k == "human") { Lower(); return; } if (k == "give") { _souls.Add(new Soul { Id = 91, Kind = "017" }); _jar = 91; if (_sub != null) { _sub.KnockedOut = Empty * 100; Give(_sub, ""); } return; } _sub?.Vanish();
        foreach (var o in kinds) if (Frozen(o) is { } was && o != k) { was.GlobalPosition += Vector3.Down * 40; was.Visible = false; } _tst = 1; BodySpawn(k); _tst = i * 4 + 2; 
    }
    void Stand(string k, Action<string> p)
    {
        if (Frozen(k) is not { } n) { p("NO BODY"); return; } n.ProcessMode = Node.ProcessModeEnum.Disabled; n.Visible = true; n.GlobalPosition = W(Table + new Vector3(0, k is "096" or "076" ? 0.4f : 0.64f, -1.5f)); n.GlobalRotation = new Vector3(0, Mathf.DegToRad(RootYawDeg - 55), 0); _on = n; _onKind = k; _w = 0; WispColour(CodeOf(k, null));
    }
    /// <summary>For the camera: each mind in a person, five seconds each, going for the player.</summary>
    void MindShots(string[] kinds, Action<string> p)
    {
        int i = (_tst - 2) / 5; if (_tst < 2 || i >= kinds.Length) return; PlayerController.GodMode = true; if ((_tst - 2) % 5 > 0) { if (Live.Here(_tn)) { var to = _tn!.GlobalPosition - Player.GlobalPosition; Player.Teleport(Player.GlobalPosition, Mathf.Atan2(-to.X, -to.Z)); Player.PitchDeg = -14; Player.Injuries = 0; } return; }
        _tn?.Vanish(); _walk.Clear(); _sub?.Vanish(); foreach (var s in _sat) s?.Vanish(); Player.Teleport(W(new Vector3(2.4f, 0.7f, 8.6f)), 0); _tn = Human(i % 2 == 0 ? NpcHuman.Kind.ClassD : NpcHuman.Kind.Clerk, new Vector3(0.9f, 0, 6.2f), 0, "D-1589"); Wake(_tn, new Soul { Id = 90 + i, Kind = kinds[i] }); p("now " + kinds[i]);
    }
    string _mix = "";
    void BodyTest(string k, Action<string> p)
    {
        if (_tst == 2)
        {
            BodySpawn(k);
        }
        BodySteps(k, p);
    }
    void BodySpawn(string k)
    {
        {
            Full158(); PlayerController.GodMode = true; var ev = EventSystem.Current; if (k == "096") ev?.Spawn096(ToBlitz(W(Table + new Vector3(0, 0.7f, -1.3f)))); if (k == "076") AnnexAble.TestSpawn(A);
            if (k == "165") A.Modules.Find(m => m.Number == "165")?.OutTest(); if (k == "106" && ev is { Scp106: null }) { ev.Scp106 = new Npc106 { Name = "SCP-106-T", Player = Player, Facility = ev.Facility, ProcessMode = Node.ProcessModeEnum.Pausable }; ev.AddChild(ev.Scp106); }
            if (k == "173" && ev is { Scp173: null }) { ev.Scp173 = new Npc173 { Name = "SCP-173-T", Player = Player, Facility = ev.Facility, ProcessMode = Node.ProcessModeEnum.Pausable }; ev.AddChild(ev.Scp173); }
            if (k == "049" && ev is { Scp049: null }) ev.Spawn049Public(ToBlitz(W(Table + new Vector3(0, 0.7f, -1.3f)))); if (k == "939") { var n = new Npc939 { Name = "SCP-939-T", Player = Player, Facility = ev!.Facility, Room = ev.Facility.RoomAt(Player.GlobalPosition)!, Voice = 1, ProcessMode = Node.ProcessModeEnum.Pausable }; ev.AddChild(n); } if (k == "966") { var n = new Npc966 { Name = "SCP-966-T", Player = Player, Facility = ev!.Facility, ProcessMode = Node.ProcessModeEnum.Pausable }; ev.AddChild(n); }
        }
    }
    void BodySteps(string k, Action<string> p)
    {
        if (_tst == 3) { if (Frozen(k) is not { } n) { p("NO BODY"); return; } n.ProcessMode = Node.ProcessModeEnum.Disabled; n.Visible = true; float up = n is NpcHuman or Npc049 or Npc096 or Npc106 or Npc939 or Npc966 or Npc173 ? 0.64f : 0; n.GlobalPosition = W(Table + new Vector3(0, up, -1.5f)); A.Modules.Find(m => m.Number == k)?.Ridden(n, 0, 1); _on = n; _onKind = k; _w = 0; WispColour(CodeOf(k, null)); p($"lifting from {n.Name}"); }
        if (_tst == 5 && _w >= 0) _w = 4; if (_tst == 8 && _w >= 0) _w = Work - 0.5f;
        if (_tst == 10) { p(Describe()); _souls.Add(_mix != "" ? new Soul { Id = 91, Kind = _mix } : new Soul { Id = 91, Kind = "human", Who = "D-1589", Role = HumanRole.ClassD }); _jar = 91; var h = Husks().FirstOrDefault(); p($"husks {string.Join(",", Husks().Select(x => x.kind))}"); if (h.n != null) Give(h.n, h.kind); }
        if (_tst == 12 && _w >= 0) _w = 5; if (_tst == 14 && _w >= 0) _w = Work - 0.5f;
        if (_tst >= 16 && _tst % 3 == 0) p(_rides.Count > 0 && _rides[0] is { } r ? $"rider {L(r.R.GlobalPosition):0.0} body {L(r.N.GlobalPosition):0.0} vis {r.N.IsVisibleInTree()} state {r.R.State} {r.R.BrainState} | {Messages.Text}" : "no ride | " + Messages.Text);
    }
    void Full158() { _power = BootLen; _jar = 1; Show(); }
}
