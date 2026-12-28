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
/// What SCP-158 puts into a body goes on being itself (user 2026-12-27): it thinks as it always did, says what it always said
/// out of whatever mouth it's been given, and tries on people what it always tried. Some of it no longer works in a person's
/// body; some of it works better. One mind a soul, run on the host; the SCP's own module rests meanwhile (Annex.Tick, Holds).
/// </summary>
public sealed partial class Scp158
{
    sealed class Vessel { public NpcHuman B = null!; public string Kind = ""; public float T, Cd, Snd, Say, Act, Look, Hp, Rest; public int N, Line, Phase; public bool Hurt; public Vector3 From, Dash; }
    readonly Dictionary<string, Vessel> _ves = new();

    /// <summary>What the claw can find somebody in. The ones made by a module go by their mark on the threat list or their tag.</summary>
    static readonly string[] Cb = { "049", "096", "106", "173", "939", "966", "066" }, Made = { "017", "023", "053", "054", "058", "060", "088", "114", "121", "126" }, Tagged = { "056", "069", "073", "082" };
    static string Num(string kind) => kind switch { "076" => "076-2", "060" => "060-A", _ => kind };
    /// <summary>Is this SCP's soul out of it (in a jar, or walking about in somebody else)?</summary>
    public static bool Holds(string number) => _me is { } m && GodotObject.IsInstanceValid(m._drop) && (m._still.ContainsKey(number) || m._w >= 0 && m._onKind == number);

    static Node3D? Pick(IEnumerable<Node3D> of, string kind) { if (_me is not { } m) return null; var at = m._still.TryGetValue(kind, out var s) ? s : m.W(Table); return of.Where(n => GodotObject.IsInstanceValid(n) && n.IsInsideTree()).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault(); }
    static Node3D? Outside(string kind) => kind switch
    {
        "173" => EventSystem.Current?.Scp173 is { Caged: false } s ? s : null,
        "966" => Pick(Npc966.All.Where(n => !n.Dead), kind),
        "939" or "066" => _me is { } m ? Pick(m.Loose(kind), kind) : null,
        _ when Made.Contains(kind) => Pick(NpcHuman.AnnexThreats.Where(t => t.Label == Num(kind)).Select(t => t.Node), kind),
        _ when Tagged.Contains(kind) => NpcHuman.All.FirstOrDefault(n => Live.Here(n) && !n.IsDead && (n.ScpTag == kind || n.DisplayName == "SCP-" + kind)),
        _ => null,
    };
    readonly Dictionary<string, List<Node3D>> _cbLoose = new(); float _cbT;
    List<Node3D> Loose(string kind)
    {
        // (the events make these mid-game: looked for now and then, only while the machine is of any use)
        if (_t > _cbT || !_cbLoose.ContainsKey(kind)) { _cbT = _t + 3; _cbLoose["939"] = new(); _cbLoose["066"] = new(); void Look(Node n, int deep) { foreach (var c in n.GetChildren()) { if (c is Npc939) _cbLoose["939"].Add((Node3D)c); else if (c is Npc066) _cbLoose["066"].Add((Node3D)c); else if (deep > 0) Look(c, deep - 1); } } Look(A.GetTree().Root, 5); }
        return _cbLoose[kind];
    }

    // ---------------------------------------------------------------- what every mind has to work with

    const string Sc = "SFX\\SCP\\"; static string Ax(string f) => AnnexMesh.AssetPath(f);
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
    static Vector3 Feet(PlayerController p) => p.GlobalPosition with { Y = p.GlobalPosition.Y - 0.6f };
    static void Face(NpcHuman b, Vector3 at) { var d = at - b.GlobalPosition; if (new Vector2(d.X, d.Z).Length() > 0.05f) b.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(b.Yaw), Mathf.Atan2(-d.X, -d.Z), 0.12f)); }
    void Go(NpcHuman b, Vector3 at, float speed) { if (b.PuppetWalk(at)) b.ExtraMove = Mathf.Min(0.16f, speed * Gift(b).speed); }
    /// <summary>A person's own origin is 0.64 m up.</summary>
    static Vector3 Foot(NpcHuman b) => b.GlobalPosition + Vector3.Down * 0.64f;
    void Tell(Vessel v, string text, float secs = 6, float again = 9) { v.Say = again + Rnd(0, 5); SayNear(v.B, text, secs, 5.5f); }
    /// <summary>One of its lines, in turn, when it's time for another.</summary>
    void Chat(Vessel v, float again, params string[] lines) { if (v.Say > 0) return; Tell(v, lines[v.Line++ % lines.Length], 6, again); }
    void Voice(Vessel v, float again, float vol, params string[] clips) { if (v.Snd > 0) return; var p = Sfx.Play3D(v.B, clips[Rng.Next(clips.Length)], 16, vol); v.Snd = again + (float)(p?.Stream?.GetLength() ?? 1); }
    static string[] Clips(string f, int n, string ext = ".ogg") => Enumerable.Range(1, n).Select(i => f + i + ext).ToArray();
    void Strike(Vessel v, PlayerController? p, NpcHuman? n, float inj, string death, string? snd = null, bool shove = false)
    {
        var at = p != null ? p.GlobalPosition : n!.GlobalPosition + Vector3.Up * 0.5f; inj *= Gift(v.B).hit; v.B.StartPunch(at, shove); Sfx.Play3D(v.B, snd ?? $"SFX\\Character\\D9341\\Damage{1 + Rng.Next(9)}.ogg", 12, 0.9f);
        if (n != null) { n.Hurt(inj * 45); return; } if (p == null || !p.Huntable) return; p.Injuries += inj; p.CameraShake = Mathf.Max(p.CameraShake, 4); if (p.Injuries >= 5) p.Kill(death);
    }
    void Hands(NpcHuman b, Vector3? at) { if (at is { } a) { var side = b.GlobalBasis.X * 0.09f; b.ReachR = a + side; b.ReachL = a - side; } else b.ReachR = b.ReachL = null; }
    /// <summary>On hands and knees, the hands going out by turns as far as it went (guards' bodies have no crouch: they only stoop).</summary>
    void Crawl(NpcHuman b, bool on)
    {
        if (!on || b.BodyHidden) { if (b.ModelTilt != null) { b.ModelTilt = null; b.ModelShift = Vector3.Zero; Hands(b, null); b.AnimByMotion = true; } _pace.Remove(b); return; }
        if (b.Type == NpcHuman.Kind.Guard) { b.ModelTilt = new Vector3(0.35f, Mathf.Pi, 0); return; }
        var (was, way) = _pace.GetValueOrDefault(b, (b.GlobalPosition, 0f)); float step = Flat(b.GlobalPosition, was); if (step > 0.5f) step = 0; way += step; _pace[b] = (b.GlobalPosition, way); b.AnimByMotion = false; b.Animate(382, 406, step * 22); b.ModelTilt = new Vector3(0.8f, Mathf.Pi, 0); b.ModelShift = new Vector3(0, -0.02f, 0);
        float k = way * 6; var side = b.GlobalBasis.X * 0.17f; Vector3 Palm(float a) => b.GlobalPosition + b.Forward3() * (0.7f + 0.16f * Mathf.Sin(a)) + Vector3.Down * (0.62f - 0.1f * Mathf.Max(0, Mathf.Cos(a))); b.ReachR = Palm(k) + side; b.ReachL = Palm(k + Mathf.Pi) - side;
    }
    readonly Dictionary<NpcHuman, (Vector3 at, float way)> _pace = new();
    /// <summary>Down on the heels.</summary>
    static void Squat(NpcHuman b) { b.AnimByMotion = false; if (b.Type != NpcHuman.Kind.Guard) b.Animate(366, 381, 0.25f, false); else b.Animate(77, 201, 0.2f); }
    /// <summary>Has this player got it in sight, eyes open?</summary>
    bool Watched(NpcHuman b, PlayerController p) { if (p.KillTimer < 0 || p.BlinkTimer is >= -16 and <= -6) return false; var c = b.GlobalPosition + Vector3.Up * 0.35f; return p.Camera.IsPositionInFrustum(c) && p.Camera.GlobalPosition.DistanceTo(c) < 22 && AnnexWorld.Clear(A, p.Camera.GlobalPosition, c); }

    /// <summary>Every body with something in it, each tick (host).</summary>
    void Minds(float dt)
    {
        foreach (var k in _ves.Keys.Where(k => !_walk.Any(w => w.body == k)).ToList()) { if (_ves[k].B is { } o && GodotObject.IsInstanceValid(o)) { Hands(o, null); Crawl(o, false); if (!o.IsDead) { o.DamageHook = null; o.AnimByMotion = false; } } _ves.Remove(k); }
        foreach (var (name, kind) in _walk)
        {
            if (Body(name) is not { } b || b.IsDead || b.KnockedOut > 0) { if (_ves.TryGetValue(name, out var d) && GodotObject.IsInstanceValid(d.B)) { Hands(d.B, null); Crawl(d.B, false); } continue; }
            if (!_ves.TryGetValue(name, out var v)) { _ves[name] = v = new Vessel { B = b, Kind = kind, Hp = b.Health, Say = 7, Snd = 3, From = b.GlobalPosition }; b.AnimByMotion = true; b.NoGroup = true; b.Berserk = false; }
            b.State = 99; b.Fear = 0; if (Gift(b).proof && b.DamageHook == null && kind != "073") b.DamageHook = (_, _, _) => true; if (kind == "060" && b.DamageHook == null) b.DamageHook = (_, from, byPlayer) => from == null && !byPlayer;   // (its own fires don't hurt it; only burning does)
            v.T += dt; v.Cd -= dt; v.Snd -= dt; v.Say -= dt; v.Act -= dt; v.Rest -= dt; v.Hurt = b.Health < v.Hp - 1; v.Hp = b.Health;
            if (Players.Nearest(b.GlobalPosition) is not { } p) continue; using var f = Players.FocusOn(p); Mind(v, b, p, Flat(p.GlobalPosition, b.GlobalPosition) + Mathf.Max(0, Mathf.Abs(p.GlobalPosition.Y - b.GlobalPosition.Y) - 1.2f) * 5, dt);
        }
    }

    /// <summary>Who a hunter goes for: the player, or somebody nearer.</summary>
    (PlayerController? p, NpcHuman? n, Vector3 at, float d) Prey(NpcHuman b, PlayerController p, float pd, float range)
    {
        var o = AnnexWorld.Nearest(A, b.GlobalPosition, Mathf.Min(range, 16), q => q.Npc is { } h && h != b && h.KnockedOut <= Empty && !_walk.Any(w => w.body == h.Name.ToString()) && ScpAttack.NumberOf(h) == null && AnnexWorld.Clear(A, b.GlobalPosition + Vector3.Up * 0.5f, h.GlobalPosition + Vector3.Up * 0.5f));
        bool ok = p.Huntable && pd < range; if (o is { Npc: { } n } && (!ok || Flat(n.GlobalPosition, b.GlobalPosition) < pd - 1.5f)) return (null, n, Foot(n), Flat(n.GlobalPosition, b.GlobalPosition)); return ok ? (p, null, Feet(p), pd) : (null, null, default, 999);
    }
    /// <summary>Nothing to do: back and forth near where it woke.</summary>
    void Idle(Vessel v, NpcHuman b, float speed = 0.011f) { if (v.Rest > 0) return; if (Flat(b.GlobalPosition, v.From) < 1 || v.T % 20 < 0.02f) { v.From = b.GlobalPosition + new Vector3(Rnd(-6, 6), 0, Rnd(-6, 6)); v.Rest = Rnd(2, 5); return; } Go(b, v.From, speed); }
    /// <summary>Away from somebody, the way that's open; cornered, it faces the wall.</summary>
    void Flee(Vessel v, NpcHuman b, PlayerController p, float speed)
    {
        if (v.Act <= 0)
        {
            v.Act = 0.7f; var off = (b.GlobalPosition - p.GlobalPosition) with { Y = 0 }; off = off.Length() < 0.1f ? b.Forward3() : off.Normalized(); var from = Foot(b) + Vector3.Up * 0.45f; float best = 0.9f; v.Dash = b.GlobalPosition;
            foreach (float a in new[] { 0f, 0.6f, -0.6f, 1.2f, -1.2f, 1.8f, -1.8f }) { var dir = off.Rotated(Vector3.Up, a); float far = 0; for (float m = 1; m <= 6; m += 1) { if (!AnnexWorld.Clear(A, from, from + dir * (m + 0.4f))) break; far = m; } far *= 1.3f - 0.25f * Mathf.Abs(a); if (far > best) { best = far; v.Dash = b.GlobalPosition + dir * Mathf.Min(far, 5); } }
        }
        if (Flat(v.Dash, b.GlobalPosition) > 0.5f) Go(b, v.Dash, speed);
    }
    /// <summary>Keeps somebody company, at a distance.</summary>
    void Along(NpcHuman b, PlayerController p, float d, float gap) { if (d > 22) return; if (d > gap) Go(b, Feet(p), d > gap + 4 ? 0.03f : 0.016f); else Face(b, p.GlobalPosition); }

    void Mind(Vessel v, NpcHuman b, PlayerController p, float d, float dt)
    {
        switch (v.Kind)
        {
            // ------------------------------------------------ what the game itself had
            case "049":   // his touch does nothing now; so he does it with the hands
            {
                var body = NpcHuman.All.FirstOrDefault(h => Live.Here(h) && h.IsDead && !h.Vanished && Flat(h.GlobalPosition, b.GlobalPosition) < 7); if (v.Phase == 9) { v.Rest -= 0; if (v.Rest > 0) { Squat(b); Hands(b, b.GlobalPosition + b.Forward3() * 0.4f + Vector3.Down * 0.45f); return; } b.AnimByMotion = true; v.Phase = 0; v.N = 1; Hands(b, null); Tell(v, "He sits back on his heels. \"It will not rise. The method is sound. It is these hands.\""); return; }
                if (v.N == 0 && body != null && d > 4) { if (Flat(body.GlobalPosition, b.GlobalPosition) > 1) Go(b, body.GlobalPosition, 0.014f); else { v.Phase = 9; v.Rest = 9; Tell(v, "He kneels by the body and begins, very carefully, with nothing but his fingers."); } return; }
                var q = Prey(b, p, d, 20); if (q.d > 100) { Voice(v, 9, 1, Clips(Sc + "049\\Searching", 7)); Hands(b, null); Idle(v, b); return; }
                Voice(v, 8, 1, Clips(Sc + "049\\Spotted", 7)); Face(b, q.at); if (q.d > 1.15f) { Go(b, q.at, 0.0145f); b.ReachL = null; b.ReachR = q.d < 3 ? q.at + Vector3.Up * 1.25f : null; v.Look = 0; return; }
                Hands(b, q.at + Vector3.Up * 1.35f); v.Look += dt;
                if (v.Phase == 0) { if (v.Look > 1.1f) { v.Phase = 1; v.Cd = 2; Tell(v, "He lays a bare hand on your face and waits. Nothing happens. He turns the hand over and looks at it. \"Ah,\" he says. \"Then we shall have to be old-fashioned.\"", 7); } return; }
                if (v.Cd > 0) return; v.Cd = 0.55f; Sfx.Play3D(b, $"SFX\\Character\\D9341\\breath{Rng.Next(5)}.ogg", 9, 0.7f); if (q.n != null) q.n.Hurt(7, false); else { p.Injuries += 0.11f; p.Stamina = Mathf.Max(0, p.Stamina - 14); p.CameraShake = Mathf.Max(p.CameraShake, 3); if (p.Injuries >= 5) p.Kill("Subject D-9341 was strangled by a person who, by every account, moved and spoke as SCP-049 does. The person is recorded as cured of nothing."); } return;
            }
            case "096":   // nobody dies of seeing this face; it takes it a while to believe that
                if (v.Hurt && v.Phase != 1) { v.Phase = 1; v.Rest = 9; Sfx.Play3D(b, Sc + "096\\Scream.ogg", 26, 0.8f); Tell(v, "It screams with somebody else's throat, and runs. Away from you."); }
                if (v.Phase == 1) { if (v.Rest <= 0) { v.Phase = v.N > 0 ? 2 : 0; return; } b.AnimByMotion = true; Hands(b, b.GlobalPosition + b.Forward3() * 0.16f + Vector3.Up * 0.95f); Flee(v, b, p, 0.05f); return; }
                if (v.Phase == 2) { Hands(b, null); b.AnimByMotion = true; Along(b, p, d, 2.4f); Chat(v, 18, "It looks straight at you, and waits, and you go on being alive. It makes a small sound.", "It keeps finding something to see itself in. It touches its cheek each time.", "It has taken to walking a little behind you, with its face up, where anyone could see it."); return; }
                Squat(b); bool down = b.Type != NpcHuman.Kind.Guard; Hands(b, b.GlobalPosition + b.Forward3() * 0.2f + Vector3.Up * (down ? 0.36f : 0.95f)); if (d < 4.5f && Watched(b, p)) { v.Look += dt; if (v.Look > 6 && v.N == 0) { v.N = 1; v.Phase = 1; v.Rest = 7; Hands(b, null); Sfx.Play3D(b, Sc + "096\\Triggered.ogg", 22, 0.7f); Tell(v, "It sees you looking. It screams, and gets up, and then there's nothing it has to do. So it runs."); } } return;
            case "106":   // no more walking through walls. What he touches still rots
            {
                Voice(v, 14, 0.9f, Sc + "106\\Laugh.ogg", Sc + "106\\Breathing.ogg"); if (v.Act <= 0 && Flat(v.From, b.GlobalPosition) > 1.6f) { v.Act = 2; v.From = b.GlobalPosition; Decals.SpawnOnFloor(b, 0, b.GlobalPosition, 0.14f); }
                var q = Prey(b, p, d, 24); if (q.d > 100) { Hands(b, null); return; } Face(b, q.at); if (!AnnexWorld.Clear(A, Foot(b) + Vector3.Up, q.at + Vector3.Up) && q.d < 4) Chat(v, 20, "He walks into the wall and stops. He puts his palm on it, and leans. It stays a wall.", "He tries the wall again, lower down, as if it might have changed its mind.");
                if (q.d > 1.1f) { Go(b, q.at, 0.0105f); Hands(b, q.d < 3 ? q.at + Vector3.Up * 1.2f : null); return; } Hands(b, q.at + Vector3.Up * 1.2f); if (v.Cd > 0) return; v.Cd = 1.7f;
                Strike(v, q.p, q.n, 0.5f, "Subject D-9341's remains were found in an ordinary corridor, corroded through. SCP-106 was at that time standing motionless elsewhere.", Sc + $"106\\Corrosion{1 + Rng.Next(3)}.ogg"); if (q.p != null) { AnnexEffects.Slow(0.55f, 70 * 2.5f); if (v.N++ == 0) Tell(v, "His hand closes on you, and your sleeve goes to rags, and what's under it burns. He looks at the hand, delighted. That still works."); } return;
            }
            case "173":   // still can't move while it's seen. Now it has muscles, and they tire
            {
                bool seen = Players.All.Any(o => GodotObject.IsInstanceValid(o) && Watched(b, o)); if (seen) { b.AnimByMotion = false; v.Look += dt; if (v.Look > 14 && v.N == 0) { v.N = 1; Tell(v, "It's shaking. There's a person's knees under it, and it's been standing on one foot."); } if (v.Look > 24) { v.Look = 0; v.N = 0; b.KnockOut(); b.KnockedOut = 70 * 12; Tell(v, "Its legs give. It goes down in exactly the shape it was standing in."); } return; }
                v.Look = Mathf.Max(0, v.Look - dt * 2); b.AnimByMotion = true; var q = Prey(b, p, d, 26); if (q.d > 100) return; Face(b, q.at); if (q.d > 1.15f) { Voice(v, 0.6f, 0.5f, Clips(Sc + "173\\Rattle", 3)); Go(b, q.at, 0.12f); return; }
                Hands(b, q.at + Vector3.Up * 1.45f); if (v.Cd > 0) return; v.Cd = 2.2f; Strike(v, q.p, q.n, q.n != null ? 3 : 1.6f, "Subject D-9341 was found with a broken neck. The marks are of ordinary hands, and it took them more than one try.", Sc + $"173\\NeckSnap{1 + Rng.Next(3)}.ogg"); if (q.p != null) Tell(v, "It has your head in both hands, and it wrenches. It isn't strong enough. Not in one go."); return;
            }
            case "939":   // it borrowed voices; now it's borrowed eyes as well, and crouching in the dark won't hide you
            {
                Crawl(b, true); int who = 0; var q = Prey(b, p, d, 24); bool sees = q.d < 100 && AnnexWorld.Clear(A, Foot(b) + Vector3.Up * 0.6f, q.at + Vector3.Up * 0.8f); if (sees) { v.Rest = 6; v.From = q.at; if (v.N == 0) { v.N = 1; Sfx.Play3D(b, Sc + $"939\\{who}Alert{1 + Rng.Next(3)}.ogg", 22); Tell(v, "It stops, and lifts its face, and its eyes find you. It has never had eyes before. It likes them."); } }
                if (!sees && v.Rest <= 0) { v.N = 0; Voice(v, 7, 1, Clips(Sc + $"939\\{who}Lure", 10)); Idle(v, b, 0.013f); return; } if (Flat(v.From, b.GlobalPosition) > 1.12f || !sees) { Go(b, v.From, 0.03f); return; }
                Face(b, q.at); if (v.Cd > 0) return; v.Cd = 1.1f; Strike(v, q.p, q.n, 0.42f, "Subject D-9341 was bitten to death by someone calling for help in another person's voice.", Sc + $"939\\{who}Attack{1 + Rng.Next(3)}.ogg"); return;
            }
            case "966":   // anyone can see it now. It still keeps you awake, and it's still in no hurry
            {
                Voice(v, 7, 0.9f, Sc + "966\\Echo1.ogg", Sc + "966\\Echo2.ogg", Sc + "966\\Echo3.ogg", Sc + "966\\Idle1.ogg", Sc + "966\\Idle2.ogg"); if (d > 26 || !p.Huntable) { Idle(v, b); return; } Face(b, p.GlobalPosition); if (d < 9) { p.Stamina = Mathf.Max(0, p.Stamina - dt * 24); p.BlinkTimer -= dt * 40; }
                if (v.N == 0 && d < 7 && Watched(b, p)) { v.N = 1; Tell(v, "It stands where it always stands, not quite behind you. It hasn't noticed that you can see it."); } else if (v.N == 1 && v.T > 30 && Watched(b, p) && d < 6) { v.N = 2; Tell(v, "It looks down at its hands. It moves them. It looks at you, looking at them."); }
                bool ripe = p.Stamina < 14 || v.Phase == 1; if (!ripe) { if (d > 5.5f) Go(b, Feet(p), 0.017f); return; } v.Phase = p.Stamina > 60 ? 0 : 1; if (d > 1.1f) { Go(b, Feet(p), 0.026f); return; } if (v.Cd <= 0) { v.Cd = 1.3f; Strike(v, p, null, 0.45f, "Subject D-9341 had not slept in what the autopsy put at eleven days. It had been less than an hour."); } return;
            }
            case "066":   // "Eric?"
                Along(b, p, d, 2.2f); if (v.Hurt) { v.N++; v.Snd = 6; Sfx.Play3D(b, Sc + "066\\Beethoven.ogg", 30, 1); Tell(v, "It opens its mouth, and an orchestra comes out."); } if (v.Snd is > 0 and < 60 && v.N > 0 && v.Hurt) p.CameraShake = 8; if (d < 12) Voice(v, 11, 1, Rng.Next(3) == 0 ? Clips(Sc + "066\\Eric", 3) : Clips(Sc + "066\\Notes", 6));
                if (v.Act <= 0 && d < 3) { v.Act = 40; b.StartPunch(p.GlobalPosition, false); Tell(v, v.Phase++ == 0 ? "\"Eric?\" It has fingers now. It ties a piece of thread round one of yours, and is very pleased with the knot." : "\"Eric.\" It pats you down for wool."); p.Sanity += 4; } return;
            case "035":   // no mask, so nothing rots, and nothing gives it away: just a face, and that tongue
            {
                Voice(v, 12, 1, Clips(Sc + "035\\Idle", 7)); if (v.Act <= 0 && NpcHuman.All.Where(h => Live.Here(h) && !h.Down && h.Autonomous && h.Role == HumanRole.ClassD && !_walk.Any(w => w.body == h.Name.ToString()) && Flat(h.GlobalPosition, b.GlobalPosition) < 8).FirstOrDefault() is { } friend) { v.Act = 30; friend.AttackPlayer(); Tell(v, $"\"{friend.DisplayName}, isn't it? That one there has the only keycard. I thought you ought to know.\" It has a face you'd trust. {friend.DisplayName} does."); }
                if (d > 22 || !p.Huntable) { Idle(v, b); return; } if (v.Phase == 0) { Along(b, p, d, 2.0f); Chat(v, 9, "\"Look at this. Fingernails. Do you know how long it's been since I had any that stayed on?\"", "\"I owe you for this. I do pay what I owe. Shall we say, last?\"", "\"You could have left me in the jar. I'd have told you anything you liked, in there.\"", "\"No more dripping. No more smell. They'll let me walk straight up to them.\""); if (v.Hurt || v.Line >= 4 && v.Say < 4) { v.Phase = 1; Tell(v, "\"Well. I'm sorry about this. It's a lovely body, but I'd like a spare.\""); } return; }
                Face(b, p.GlobalPosition); if (d > 1.1f) { Go(b, Feet(p), 0.024f); return; } if (v.Cd > 0) return; v.Cd = v.N++ % 2 == 0 ? 0.32f : 0.95f; Strike(v, p, null, 0.16f, "Subject D-9341 was beaten to death by a well-spoken stranger, who then asked the way to Gate B."); return;
            }
            case "076":   // as fast as ever, in a body that has to breathe
            {
                if (v.Rest > 0) { v.Phase = 1; Hands(b, null); if (v.Cd <= 0) { v.Cd = 1.2f; Sfx.Play3D(b, $"SFX\\Character\\D9341\\breath{Rng.Next(5)}.ogg", 14, 1); } return; } if (v.Phase == 1) { v.Phase = 0; v.Look = 0; Tell(v, "He straightens up. He is not angry with you. He is angry with the lungs."); }
                var q = Prey(b, p, d, 28); if (q.d > 100) { Idle(v, b, 0.02f); return; } v.Look += dt; if (v.Look > 17) { v.Rest = 6; Tell(v, v.N++ == 0 ? "He stops. He puts a hand on the wall. He has never been out of breath before, and he looks down at his chest as if somebody had hit it." : "He's winded again. Now would be the time."); return; }
                Face(b, q.at); if (q.d > 1.2f) { Go(b, q.at, 0.05f); return; } if (v.Cd > 0) return; v.Cd = 0.38f; Strike(v, q.p, q.n, 0.24f, "Subject D-9341 was killed in under four seconds, bare-handed, by a body whose owner had never been in a fight.", Ax($"swing076_{Rng.Next(3)}.wav")); return;
            }
            case "105":   // Iris: no picture will open for her now
                Along(b, p, d, 2.4f); if (v.Act <= 0) { var t = NpcHuman.AnnexThreats.FirstOrDefault(x => x.Hostile && x.IsActive && Flat(x.Node.GlobalPosition, p.GlobalPosition) < 12); Node3D? cb = EventSystem.Current is { } ev ? new Node3D?[] { ev.Scp049, ev.Scp106, ev.Scp173, ev.Scp096 }.FirstOrDefault(x => x is { Visible: true } && GodotObject.IsInstanceValid(x) && x.ProcessMode != Node.ProcessModeEnum.Disabled && x.GlobalPosition.DistanceTo(p.GlobalPosition) < 12) : null; if (t != null || cb != null) { v.Act = 25; Tell(v, $"Iris: \"Behind the {(AnnexWorld.Clear(A, p.GlobalPosition, (t?.Node ?? cb!).GlobalPosition + Vector3.Up * 0.8f) ? "- no, there, it can see us" : "wall. Something's close")}. Go. I'm with you.\""); return; } }
                if (d < 8) Chat(v, 28, "Iris: \"I tried a photograph. I put my hand on it, and it was a photograph.\"", "Iris: \"It's quiet. I used to be able to feel every picture in a room.\"", "Iris: \"Whoever this was bit their nails. I keep catching myself at it.\"", "Iris: \"When you put me back, do it quickly. I'd rather not see me standing there.\""); return;
            case "165":   // it had ten thousand mouths. Now it has one, and an ear
            {
                Crawl(b, true); float noise = d < 26 ? p.PlayerSoundVolume : 0; if (noise > 1.2f && noise * 5 > d * 0.6f) { v.From = Feet(p); v.Rest = 4; if (v.N == 0) { v.N = 1; Tell(v, "Its head comes round with its cheek on the floor. It heard your foot."); } }
                if (v.Rest <= 0) { v.N = 0; if (v.Say <= 0) Tell(v, "It lies with its ear to the floor. It's listening for somebody to take a step.", 5, 22); return; } if (Flat(v.From, b.GlobalPosition) > 0.9f) { Go(b, v.From, 0.034f); return; } if (d > 1.4f) return; Face(b, p.GlobalPosition); if (v.Cd > 0) return; v.Cd = 0.8f; Strike(v, p, null, 0.3f, "Subject D-9341 was bitten several hundred times by one set of teeth.", Ax($"bite165_{Rng.Next(4)}.wav")); return;
            }
            // ------------------------------------------------ what the annex keeps
            case "017":   // it wants to close round you; arms only go so far
                if (v.Rest > 0) { Hands(b, null); Flee(v, b, p, 0.03f); return; } if (d > 22 || !p.Huntable) { Idle(v, b); return; } Face(b, p.GlobalPosition); if (d > 0.95f) { Go(b, Feet(p), 0.02f); Hands(b, d < 2.4f ? p.GlobalPosition : null); return; }
                Hands(b, p.GlobalPosition + p.GlobalBasis.Z * 0.12f); v.Look += dt; p.BlinkTimer = -10; p.Stamina = Mathf.Max(0, p.Stamina - dt * 45); AnnexEffects.Slow(0.3f, 20); if (v.Look > 2.6f) { v.Look = 0; v.Rest = 9; p.Sanity -= 12; p.Injuries += 0.12f; Tell(v, v.N++ == 0 ? "It wraps itself round you, and everything goes dark, and you wait to be gone. You're only being held. Then it sees its own shadow on the floor, and lets go of you, and runs." : "It holds on until it can't bear it. There's a shadow behind it wherever it goes."); } return;
            case "023":   // the eyes aren't covered by anything now, and they go where they like
            {
                if (d > 18 || !p.Huntable) { Idle(v, b, 0.013f); return; } Face(b, p.GlobalPosition); if (d > 6) Go(b, Feet(p), 0.013f); var eye = Foot(b) + Vector3.Up * 1.6f; bool met = d < 11 && Watched(b, p) && (-p.Camera.GlobalBasis.Z).Dot((eye - p.Camera.GlobalPosition).Normalized()) > 0.93f; v.Look = met ? v.Look + dt : Mathf.Max(0, v.Look - dt);
                if (v.Look > 0.5f && v.N == 0) { v.N = 1; Tell(v, "It has somebody's brown eyes, and there's a light a long way back in them. You can smell burning. Look away."); } if (v.Look < 1.5f || v.Cd > 0) return; v.Cd = 5; v.Look = 0; Sfx.Play3D(p, Ax("sear023_in.wav"), 14, 1); AnnexFires.Start(A, Feet(p), 0.45f, 6, "023"); p.Injuries += 0.3f; if (p.Injuries >= 5) p.Kill("Subject D-9341 burned to death from the inside of the clothes outward. Witnesses say someone had looked at them."); return;
            }
            case "053":   // nobody ever wants to hurt her now, and she's got long legs
                Along(b, p, d, 2.0f); if (d < 5) p.Sanity += dt * 0.6f; if (d < 7) Chat(v, 20, "\"I'm TALL,\" they say, and jump, to see how high the lamp is.", "\"You're not cross. You're not even a bit cross. Everybody gets cross.\"", "They take your sleeve, and hold on to it, and hum.", "\"Can we play the one where you hide? You go first. Not with the big ones, though.\""); if (v.Hurt) Tell(v, "They hold the place where you hit them, and wait for something to happen to you. Nothing does. Then they start to cry."); return;
            case "054":   // she's in something that's only two thirds water, and it's going
            {
                bool wet = AnnexWater.Near(b.GlobalPosition, 0.6f); if (wet) { b.Health = Mathf.Min(b.MaxHealth, b.Health + dt * 6); v.Hp = b.Health; } else { b.Health -= dt * 0.45f; v.Hp = b.Health; if (b.Health <= 1) { b.Die(); return; } }
                if (b.Health > 70 && v.N == 0 || !p.Huntable || d > 20) { if (!wet && AnnexWater.Spots.Where(s => Mathf.Abs(s.at.Y - b.GlobalPosition.Y) < 2).OrderBy(s => Flat(s.at, b.GlobalPosition)).Select(s => ((Vector3 at, float r)?)s).FirstOrDefault() is { } spot && Flat(spot.at, b.GlobalPosition) < 40) Go(b, spot.at, 0.016f); Hands(b, null); if (d < 8) Chat(v, 16, "\"Dry,\" she says, in a voice with no water in it. \"It's all so dry in here.\"", "She holds her wrist to her ear, and listens to what's running in it."); return; }
                v.N = 1; Face(b, p.GlobalPosition); if (d > 1.05f) { Go(b, Feet(p), 0.021f); return; } Hands(b, p.GlobalPosition + Vector3.Up * 0.5f); if (v.Cd > 0) return; v.Cd = 0.9f; Sfx.Play3D(p, $"SFX\\Character\\D9341\\Cough{1 + Rng.Next(3)}.ogg", 10, 0.9f); p.Injuries += 0.16f; p.Stamina = Mathf.Max(0, p.Stamina - 22); b.Health = v.Hp = Mathf.Min(b.MaxHealth, b.Health + 9); if (v.Phase++ == 0) Tell(v, "She puts her hand over your mouth, and your throat goes to paper. A bit of colour comes into her."); if (b.Health > 95) v.N = 0; if (p.Injuries >= 5) p.Kill("Subject D-9341 died of thirst in under a minute, two metres from a drinking fountain."); return;
            }
            case "058":   // it always was a heart. This one can't keep up with it
            {
                Crawl(b, true); float left = Mathf.Clamp(1 - v.T / 170, 0, 1); if (v.Snd <= 0) { v.Snd = Mathf.Lerp(0.3f, 0.9f, left); Sfx.Play3D(b, "SFX\\Character\\D9341\\Heartbeat.ogg", 16, 1); } b.Health = Mathf.Min(b.Health, 2 + b.MaxHealth * left); v.Hp = b.Health; if (left <= 0) { Tell(v, "It stops halfway through a word. You can hear that the other sound has stopped too."); b.Die(); return; }
                Chat(v, 7, "\"...hear it. HEAR it. It is so small, and it goes so fast, and it is all there is in here...\"", "\"...I had the sea in me and now I have a cup, and the cup is cracking, little one...\"", "\"...every heart beats toward one end. I can count this one's. I am counting...\"", "\"...what are these for. What are FINGERS for...\""); var q = Prey(b, p, d, 26); if (q.d > 100) { Idle(v, b, 0.02f); return; } Face(b, q.at); if (q.d > 1.1f) { Go(b, q.at, 0.038f); return; } if (v.Cd > 0) return; v.Cd = 0.7f; Strike(v, q.p, q.n, 0.33f, "Subject D-9341 was killed by a person on all fours who did not stop talking. That person's heart had burst some time before."); return;
            }
            case "060":   // it burns; it always burned; bone didn't mind it
            {
                b.Health -= dt * 0.8f; v.Hp = b.Health; if (b.Health <= 1) { Tell(v, "It burns down where it stands, reaching."); b.Die(); return; } if (v.Act <= 0) { v.Act = 3.5f; AnnexFires.Start(A, Foot(b), 0.28f, 5, "158"); } var q = Prey(b, p, d, 26); if (q.d > 100) return; Face(b, q.at); if (q.d > 1.05f) { Go(b, q.at, 0.034f); Hands(b, q.d < 3 ? q.at + Vector3.Up * 1.4f : null); return; }
                Hands(b, q.at + Vector3.Up * 1.4f); if (v.Cd > 0) return; v.Cd = 0.6f; if (q.n != null) q.n.Hurt(9, false); else { p.Injuries += 0.22f; p.CameraShake = Mathf.Max(p.CameraShake, 4); Sfx.Play3D(p, Ax("sear023.wav"), 10, 0.5f); if (v.N++ == 0) Tell(v, "Its hands close on your throat, and they're as hot as a stove. It's hurting itself more than you."); if (p.Injuries >= 5) p.Kill("Subject D-9341 was strangled. The prints on the neck are burns."); } return;
            }
            case "088":   // a king has no need of a tail
                if (d > 18 || !p.Huntable) { Idle(v, b, 0.009f); return; } Face(b, p.GlobalPosition); if (d > 4.5f) Go(b, Feet(p), 0.0095f); if (d < 9 && Watched(b, p)) { AnnexEffects.Slow(0.45f, 12); v.Look += dt; if (v.N == 0 && v.Look > 0.7f) { v.N = 1; Tell(v, "He lifts his chin, in a borrowed jumpsuit, and your legs start to fold. You have to work at not kneeling."); } }
                if (v.Act <= 0 && NpcHuman.All.FirstOrDefault(h => Live.Here(h) && !h.Down && h.Autonomous && h.Role != HumanRole.None && ScpAttack.NumberOf(h) == null && !_walk.Any(w => w.body == h.Name.ToString()) && Flat(h.GlobalPosition, b.GlobalPosition) < 7) is { } low) { v.Act = 12; low.StandDown(); low.KnockOut(); low.KnockedOut = 70 * 8; Tell(v, $"{low.DisplayName} gets down on the floor in front of him, face to the tiles, and stays there."); }
                if (d < 5.5f && v.Cd <= 0) { v.Cd = 6; Sfx.Play3D(b, Ax("spit088.wav"), 14, 0.9f); p.EyeIrritation += 5; if (v.Phase++ == 0) Tell(v, "He spits at you. It's only spit. He waits for it to eat through your face, and is offended."); } return;
            case "114":   // whatever it was about her stayed behind; what's left does the opposite
                Along(b, p, d, 3.2f); if (v.Act <= 0) { v.Act = 1; int n = 0; foreach (var h in NpcHuman.All) if (Live.Here(h) && !h.Down && h != b && h.Autonomous && ScpAttack.NumberOf(h) == null && !_walk.Any(w => w.body == h.Name.ToString()) && Flat(h.GlobalPosition, b.GlobalPosition) < 11 && h.StandDown()) n++; if (n > 0) Tell(v, "Somebody lowers their hands. Then somebody else does. She's standing in the middle of it, and she can't believe it either."); }
                if (d < 7) Chat(v, 25, "\"I can hear people talking,\" she says out loud, and puts her hand over her mouth, and takes it away again.", "\"They were laughing in there. I walked past, and they went on laughing.\"", "\"You could leave me in this one. I wouldn't mind it.\""); return;
            case "121":   // it was built to charge
                if (v.Phase == 1) { v.Look += dt; Go(b, v.From, 0.052f); if (d < 1.2f && v.Cd <= 0) { v.Cd = 2; v.Phase = 0; Strike(v, p, null, 0.35f, "Subject D-9341 was run down, head first, by somebody making a noise like a wardrobe.", "SFX\\General\\BodyFall.ogg", true); AnnexEffects.Slow(0.3f, 70); p.Stamina = Mathf.Max(0, p.Stamina - 30); v.Rest = 3; } else if (v.Look > 1.6f || Flat(v.From, b.GlobalPosition) < 0.7f) { v.Phase = 0; v.Rest = 4; b.Health -= 8; v.Hp = b.Health; Sfx.Play3D(b, "SFX\\General\\BodyFall.ogg", 14, 1); Tell(v, "It misses, and hits the wall with its own head, the way it used to when that was a table."); if (b.Health <= 0) b.Die(); } return; }
                if (v.Rest > 0 || d > 20 || !p.Huntable) { if (v.Rest <= 0) Idle(v, b); return; } Face(b, p.GlobalPosition); if (d > 7) { Go(b, Feet(p), 0.014f); return; } if (AnnexWorld.Clear(A, Foot(b) + Vector3.Up * 0.8f, Feet(p) + Vector3.Up * 0.8f) && d > 1.5f) { v.Phase = 1; v.Look = 0; v.From = Feet(p) + (Feet(p) - b.GlobalPosition).Normalized() * 1.5f; Sfx.Play3D(b, Ax("creak121.wav"), 14, 1); if (v.N++ == 0) Tell(v, "It puts its head down. It scrapes one shoe along the floor."); } else if (v.Cd <= 0) { v.Cd = 1.6f; Strike(v, p, null, 0.15f, "Subject D-9341 was trampled by one person.", null, true); } return;
            case "126":   // somebody can see her
                Along(b, p, d, 1.8f); if (d < 6) Voice(v, 26, 0.8f, Enumerable.Range(0, 4).Select(i => Ax($"voice126_{i}.wav")).ToArray()); if (v.N == 0 && d < 5 && Watched(b, p)) { v.N = 1; Tell(v, "\"You're looking at me,\" she says. \"No, you're - your eyes moved. You're LOOKING at me.\"", 7); return; }
                if (d < 6) Chat(v, 18, "\"Which one's my good side? Have I got one?\"", "\"I bumped into the door. I actually bumped into it. It HURT.\"", "\"Hold still.\" She pokes you in the arm, and laughs until she has to sit down.", "\"Don't stop looking, all right? Not yet.\""); return;
            case "056":   // it was always better than whoever was looking. Now it's stuck with this
                if (d > 18) { Idle(v, b); return; } if (d > 2.6f) Go(b, Feet(p), 0.017f); else Face(b, p.GlobalPosition); b.AnimByMotion = !p.Crouch || d > 2.6f; if (!b.AnimByMotion) Squat(b);
                if (d < 7) Chat(v, 14, "It looks you up and down, and tries to be taller than you. Nothing happens. It tries again.", "\"This,\" it says, holding out the arms, \"is not me. I want that understood.\"", "It stands how you're standing, but better. It has to do it the hard way now.", "\"You've something on your face. Oh. No, that's all of it.\""); if (v.Act <= 0 && d < 1.7f && !Watched(b, p)) { v.Act = 25; b.StartPunch(p.GlobalPosition, true); p.Stamina = Mathf.Max(0, p.Stamina - 20); p.CameraShake = 5; Tell(v, "It shoves you. \"Look at me when I'm being ignored.\""); } return;
            case "069":   // this time nobody had to die for it
                Along(b, p, d, 2.2f); if (d < 2.6f && p.Injuries > 0.8f && v.Act <= 0) { v.Act = 90; p.Injuries = Mathf.Max(0, p.Injuries - 1.2f); p.Bloodloss = Mathf.Max(0, p.Bloodloss - 30); b.StartPunch(p.GlobalPosition, false); Tell(v, "\"Hold still. One of me was a medic.\" The bandage is a good one."); return; }
                if (d < 7) Chat(v, 26, "\"I keep waiting to remember their children's names. There's nobody's in here but mine.\"", "\"I don't think I'd come back from this one. It's all right. That's how it is for everybody.\"", "\"Would you post something for me, after? I know who to write to now.\""); return;
            case "073":   // the mark went with him, not with the skin
                if (b.DamageHook == null) b.DamageHook = (dmg, from, byPlayer) => { if (from != null) from.Hurt(dmg); else if (byPlayer && Players.Nearest(b.GlobalPosition) is { } who) { who.Injuries += dmg * 0.02f; who.CameraShake = 5; using var g = Players.FocusOn(who); Say("The blow lands on them, and you're the one who feels it. \"It was never the body,\" he says. \"I am sorry.\"", 6); if (who.Injuries >= 5) who.Kill("Subject D-9341 died of every blow Subject D-9341 had struck."); } return true; };
                Along(b, p, d, 4); if (d < 8) Chat(v, 26, "\"Bread,\" he says. \"I could eat bread, with these. It would stay bread.\"", "He's got a leaf from somewhere. He's holding it in his palm, and it's still green.", "\"I remember everyone this body met. No. I beg your pardon. I remember everyone.\""); return;
            case "082":   // the appetite of a king and the stomach of a clerk
            {
                if (v.Rest > 0) { Hands(b, null); return; } Voice(v, 6, 0.8f, Enumerable.Range(0, 4).Select(i => Ax($"hum082_{i}.wav")).ToArray()); var q = Prey(b, p, d, 18); if (q.d > 100) { Idle(v, b); return; } Face(b, q.at); if (q.d > 1.1f) { Go(b, q.at, 0.0165f); if (q.d < 6) Chat(v, 12, "\"Mon ami! You have grown! Or - ah. No. It is I who have been reduced.\"", "\"They have given me a stomach the size of a purse. We shall fill it all the same.\""); return; }
                if (v.Cd > 0) return; v.Cd = 2; Strike(v, q.p, q.n, 0.4f, "Subject D-9341 was eaten, over some time, by a person of ordinary size, who apologised throughout.", Ax("chomp082.wav")); v.Rest = 7; Tell(v, v.N++ == 0 ? "He bites, and chews, and stops. \"Pardon. I am full. FULL! From one mouthful! It is a tragedy.\"" : "\"A moment, mon ami. It is very small in here.\""); return;
            }
        }
    }

    // ---------------------------------------------------------------- ordinary people in somebody else

    /// <summary>What a body looks like to other people, whoever's in it.</summary>
    static HumanRole Looks(NpcHuman b) => b.Type switch { NpcHuman.Kind.Guard => HumanRole.Guard, NpcHuman.Kind.Clerk => HumanRole.Scientist, _ => HumanRole.ClassD };
    readonly Dictionary<string, (float t, int n)> _folk = new();
    /// <summary>People go on as themselves; now and then they notice what they're in.</summary>
    void Folk(float dt)
    {
        foreach (var (name, was) in _folk.ToList())
        {
            if (Body(name) is not { } b || b.IsDead || b.KnockedOut > 0) { if (Body(name) is not { IsDead: false }) _folk.Remove(name); continue; } float t = was.t - dt; if (t > 0 || Players.Nearest(b.GlobalPosition) is not { } p || p.GlobalPosition.DistanceTo(b.GlobalPosition) > 6) { _folk[name] = (Mathf.Max(0, t), was.n); continue; } using var f = Players.FocusOn(p); var look = Looks(b);
            string[] say = (b.Role, look == b.Role) switch
            {
                (HumanRole.ClassD, false) => new[] { "\"They called me 'doctor'. I nearly turned round to see who was behind me.\"", "\"In these clothes they hold the door for me. You stick with me, yeah?\"", "\"There's a wedding ring on this. I don't know what to do about that.\"" },
                (HumanRole.ClassD, _) => new[] { "\"New hands, same number on the back. Figures.\"", "\"This one's got better knees than I had.\"" },
                (HumanRole.Scientist, false) => new[] { "\"They won't listen to me. I wrote half their procedures, and they told me to face the wall.\"", "\"I ought to be taking notes. I'd need a pen. I'd need to be allowed a pen.\"", "\"I signed for these. Forty of them, in March. I signed for this one.\"" },
                (HumanRole.Scientist, _) => new[] { "\"Heart rate's not mine. Fascinating. I'd like very much to stop being fascinated.\"", "\"I keep patting the wrong pocket for my glasses. I don't think I need glasses.\"" },
                (_, false) => new[] { "\"Stop right th- ... Right. No rifle. Carry on, then.\"", "\"Post's still my post. Doesn't matter whose boots I'm in.\"", "\"If one of my lot shoots me, tell them I said it was a good grouping.\"" },
                _ => new[] { "\"Uniform fits. Don't ask me whose it was.\"" },
            };
            SayNear(b, $"{b.DisplayName}: {say[was.n % say.Length]}", 6); _folk[name] = (Rnd(45, 80), was.n + 1);
        }
    }
}
