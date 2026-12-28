using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-076-2 "Able" (SCP-076, "Able"). No chamber here (user 2026-12-14): five minutes after the Mobile Task Force
/// arrives, Omega-7 "Pandora's Box" is sent in - Able, collared, hunting what the Foundation lost: Class-D and loose
/// SCPs. He's very fast, tears doors open, and bullets only slow him. His collar's control fails near SCP-079's room or
/// anything scrambling electronics, and then he kills everyone. He goes for SCP-073 on sight - and every blow comes back
/// to him. Killed, he crumbles to ash and doesn't come back this game.
/// </summary>
public static partial class AnnexAble
{
    const float Speed = 0.05f, Pool = 1000, Reach = 1.25f;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static float _wait = -1, _hp, _swing, _think, _rampT;
    static NpcHuman? _able;
    static Node3D? _target;
    static bool _gone, _rampage, _announced;
    public static bool Forced;

    static AbleModel? _model;
    static float _run, _runSm, _strikeClock = 999;
    static bool _cry;
    /// <summary>Test: Able held still in one pose (run 0..1, strike loops, blades out) for screenshots.</summary>
    public static (float run, bool strike, bool hunt)? HoldPose;

    public static void Reset() { ResetCross(); _load = null; _puppeted = false; AnnexOmega7.Reset(); AbleModel.Preload(); _model = null; HoldPose = null; _wait = -1; _able = null; _target = null; _gone = false; _rampage = false; _announced = false; Forced = false; Scp073.Able = null; _at = null; }

    // ---------------------------------------------------------------- the test wing's stand-in chamber (Scp076Test)

    static Vector3? _at;
    public static bool Alive => _able != null && GodotObject.IsInstanceValid(_able) && !_able.IsDead;
    public static bool Rampage => _rampage;
    public static NpcHuman? Body => Alive ? _able : null;
    /// <summary>Someone SCP-105 pulled through a photograph: he goes for them now, leash or no leash.</summary>
    public static void ForceTarget(Node3D t) { if (!Alive || _puppeted) return; _target = t; _think = 70 * 6; }

    // ---------------------------------------------------------------- SCP-010-1's remote (user 2026-12-20)

    static bool _puppeted;
    /// <summary>SCP-010-1 has his collar (Scp010, the player within range with the remote): his own hunt stops and the
    /// remote's orders drive the body. The collar check still runs: near SCP-079 or a jammer it fails as ever, and the
    /// remote loses him.</summary>
    public static bool Puppeted
    {
        get => _puppeted;
        set { if (_puppeted == value) return; _puppeted = value; _target = null; _think = 0; _run = 0; }
    }
    /// <summary>The remote's walk this tick (Blitz units a tick): his own body's run pose follows it.</summary>
    public static void PuppetStep(float speed) => _run = speed / Speed;
    /// <summary>The remote's "attack": he runs the victim down and cuts them, as on his own hunt.</summary>
    public static void PuppetAttack(Annex a, Node3D victim)
    {
        if (!Alive || !_puppeted) return;
        _target = victim;
        Pursue(a, _able!, victim);
    }
    /// <summary>The whole of Omega-7 comes in with him (the map's arrival, --076now, the test chamber's DEPLOY); a bare
    /// release from SCP-076-1 is Able alone.</summary>
    public static bool WithSquad = true;
    /// <summary>Test: the squad now, at 'g' (global), Able with them.</summary>
    public static void Deploy(Annex a, Vector3 g)
    {
        if (Alive) return;
        _gone = false; _rampage = false; _rampT = 0; _target = null; _wait = 70 * 300;
        _at = g; WithSquad = true; _announced = false;
        Spawn(a);
        _at = null;
    }
    public static float Hp => _hp;
    /// <summary>Able steps out at 'g' (global) now, collared: the test chamber's release button. Ash or not, he comes
    /// back for the test.</summary>
    public static void Release(Annex a, Vector3 g, float yawDeg)
    {
        if (Alive) return;
        _gone = false; _rampage = false; _rampT = 0; _target = null; _wait = 70 * 300;
        _at = g; WithSquad = false;
        Spawn(a);
        _at = null; WithSquad = true;
        if (_able != null) _able.Yaw = yawDeg;
    }
    /// <summary>The collar's control fails now (as it would near SCP-079 or a jammer).</summary>
    public static void BreakCollar()
    {
        if (!Alive || _rampage) return;
        _rampage = true;
        AnnexOmega7.CollarLost();
        AnnexModule.Say("[Radio, very loud] \"- collar telemetry's gone! Omega-7 is off the leash, repeat, Able is OFF THE LEASH -\"", 7);
    }
    /// <summary>The handlers' recall: Able is taken out of play (no ash), ready to be released again.</summary>
    public static void Recall()
    {
        if (_able != null && GodotObject.IsInstanceValid(_able)) { _able.Vanish(); _able.QueueFree(); }
        foreach (var m in new Node3D?[] { AnnexOmega7.Adrian, AnnexOmega7.Beatrix, AnnexOmega7.Iris })
            if (m != null && GodotObject.IsInstanceValid(m)) m.QueueFree();
        AnnexOmega7.Reset();
        _able = null; _target = null; _rampage = false; _cry = false; _gone = true; Scp073.Able = null;
        ResetCross();
    }

    // ---------------------------------------------------------------- saves (user 2026-12-22: SCP-105 was gone after a load)
    // The annex's own people are left out of saves, and only the two agents (plain NTF) came back: SCP-105 and Able waited
    // another five minutes and came in again at the entrance. Now both return where they stood, and the dead stay dead.

    static Dictionary<string, string>? _load;
    const string KAble = "Annex.o7.able", KIris = "Annex.o7.iris";

    public static void SaveState(Dictionary<string, string> into)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture;
        string At(NpcHuman n) => string.Create(c, $"{n.GlobalPosition.X}|{n.GlobalPosition.Y}|{n.GlobalPosition.Z}|{n.Yaw}");
        // what's become of him: still to come (and how long he's waited), here, or ash
        into[KAble] = Alive ? string.Create(c, $"up|{At(_able!)}|{_hp}|{(_rampage ? 1 : 0)}|{(_masked ? _maskT : 0)}|{Mathf.Max(0, _disarmT)}") : _gone || _able != null ? "gone" : string.Create(c, $"wait|{_wait}");
        if (AnnexOmega7.IrisUp) into[KIris] = string.Create(c, $"up|{At(AnnexOmega7.Iris!)}|{AnnexOmega7.Iris!.Health}");
        else if (AnnexOmega7.Iris != null) into[KIris] = "gone";
    }

    /// <summary>A load: put back on the first tick, once the map's NPCs are in.</summary>
    public static void LoadState(Dictionary<string, string> from) => _load = from;

    static void Restore(Annex a)
    {
        var from = _load!; _load = null;
        var c = System.Globalization.CultureInfo.InvariantCulture;
        float F(string s) => float.Parse(s, c);
        AnnexOmega7.Relink();
        if (!from.TryGetValue(KAble, out var sa))
        {
            // a save from before this: with the agents on the map the team had come in, so the other two are beside them
            if (AnnexOmega7.Lead is not { } lead || Alive) return;
            _announced = true;
            var g = lead.GlobalPosition;
            Place(a, AnnexOmega7.Slot(1) ?? g, lead.Yaw);
            AnnexOmega7.RestoreIris(a, AnnexOmega7.Slot(-1) ?? g, lead.Yaw, 100);
            if (Log) GD.Print($"[omega7] older save: SCP-105 and Able put beside {lead.Callsign}");
            return;
        }
        var p = sa.Split('|');
        if (p[0] == "wait") _wait = F(p[1]);
        else if (p[0] == "gone") { _gone = true; _announced = true; }
        else
        {
            _announced = true;
            Place(a, new Vector3(F(p[1]), F(p[2]), F(p[3])), F(p[4]));
            _hp = F(p[5]); _rampage = p[6] == "1";
            if (p.Length > 8) { if (F(p[7]) > 0) WearMask(F(p[7])); _disarmT = F(p[8]); }   // SCP-035 on his face, his blades taken
        }
        if (from.TryGetValue(KIris, out var si) && si.Split('|') is { Length: > 5 } q)
            AnnexOmega7.RestoreIris(a, new Vector3(F(q[1]), F(q[2]), F(q[3])), F(q[4]), F(q[5]));
        if (Log) GD.Print($"[omega7] restored: able {sa}; iris {si ?? "-"}");
    }

    /// <summary>Able alone at a body position (his origin, not the floor).</summary>
    static void Place(Annex a, Vector3 body, float yaw)
    {
        _wait = 70 * 300;
        _at = body; WithSquad = false;
        Spawn(a);
        _at = null; WithSquad = true;
        _able!.PlaceAt(AnnexModule.ToBlitz(body));
        _able.Yaw = yaw;
    }

    static float Rnd(float a, float b) => a + (float)System.Random.Shared.NextDouble() * (b - a);

    public static string Describe() => _able == null ? (_gone ? "ash" : _wait < 0 ? "waiting for MTF" : $"in {(70 * 300 - _wait) / 70:0}s")
        : $"hp {_hp:0} {(_masked ? $"MASKED {_maskT / 70:0}s" : _talk >= 0 ? $"035 TALKING {_talk:0.0}s" : _rampage ? "RAMPAGE" : "collared")}{(_disarmT > 0 ? $" unarmed {_disarmT / 70:0}s" : "")} target {(_target is NpcHuman h ? h.DisplayName : _target != null ? _target.Name.ToString() : "-")}";

    public static void Tick(Annex a, float ft)
    {
        if (_load != null) Restore(a);
        if (Annex.PhotoMode) return;
        long tq = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        AnnexOmega7.Tick(a, ft);
        if (tq != 0) ScpcbD.Core.Prof.Add("(able omega7)", tq);
        if (_gone) return;
        if (_wait < 0 && !Forced && System.Array.IndexOf(CmdArgs.All, "--076now") >= 0) Forced = true;   // test: Able in a second, in front of you
        // test: Omega-7 arrives at the gate entrance as it would after the MTF, in a second, and logs the pack's spread
        if (_wait < 0 && _able == null && !_gone && System.Array.IndexOf(CmdArgs.All, "--omega7now") >= 0) { _wait = 70 * 300 - 70; AnnexOmega7.PackLog = true; }
        if (Log && Engine.GetPhysicsFrames() % 140 == 0) GD.Print($"[076] {Describe()} | {AnnexOmega7.Describe()}");
        if (_able == null)
        {
            if (_wait < 0) { if (WorldState.MtfTimer > 0 || Forced) _wait = Forced ? 70 * 300 - 70 : 0; return; }
            if ((_wait += ft) < 70 * 300) return;
            Spawn(a);
            return;
        }
        if (!GodotObject.IsInstanceValid(_able)) { _able = null; _gone = true; return; }
        if (_able.IsDead) { Ash(a); return; }
        if (Scp158.Holds("076")) return;   // (somebody else, or nobody, is in him)
        if (HoldPose is { } hp)
        {
            _strikeClock = (_strikeClock + ft) % 60;
            _model?.Pose(ft, hp.run, hp.strike ? Mathf.Min(1, _strikeClock / 30) : -1, hp.hunt, false);
            if (hp.run > 0) _able.Animate(39, 76, 0.5f);
            return;
        }
        long td = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        if (_puppeted) { if (_swing > 0) _swing -= ft; if (_target is NpcHuman th && (th.IsDead || !GodotObject.IsInstanceValid(th))) _target = null; CheckCollar(a, ft); }   // SCP-010's module walks the body
        else if (!TickMask(a, ft)) Drive(a, ft);
        if (_able.IsDead) { Ash(a); return; }   // the mask has used the body up
        if (_puppeted && _talk >= 0) EndTalk("the remote has him");
        if (td != 0) ScpcbD.Core.Prof.Add("(able drive)", td);
        if (_model != null && GodotObject.IsInstanceValid(_model))
        {
            float was = _strikeClock;
            _strikeClock += ft;
            if (_cry && was < 9 && _strikeClock >= 9) { _cry = false; Sfx.Play3D(_able, "SFX\\Character\\D9341\\Damage" + System.Random.Shared.Next(1, 5) + ".ogg", 12); }
            _runSm = Mathf.Lerp(_runSm, _run, Mathf.Min(1, 0.2f * ft));
            _run = 0;
            bool hunting = _target != null && GodotObject.IsInstanceValid(_target) && _target.GlobalPosition.DistanceTo(_able.GlobalPosition) < 14;
            bool drawn = (hunting || _rampage) && _talk < 0;
            TickBlades(a, ft, drawn);
            _drawn = drawn && _disarmT <= 0;
            _model.Unarmed = _disarmT > 0;
            _model.Pose(ft, _runSm, _strikeClock < 30 ? _strikeClock / 30 : -1, _drawn, _rampage);
        }
    }

    public static void TestSpawn(Annex a) { if (_able != null) return; Forced = true; Spawn(a); }
    static void Spawn(Annex a)
    {
        var pl = a.Player.GlobalPosition;
        var entrance = a.Facility.Layout.Rooms.Where(r => r.Template.Name is "gateaentrance" or "exit1")
            .OrderBy(r => { var b = AnnexModule.ToBlitz(pl); return new Vector2(r.X - b.X, r.Z - b.Z).LengthSquared(); }).FirstOrDefault();
        Vector3 blitz = entrance != null ? new Vector3(entrance.X, 1.0f, entrance.Z + 8) : AnnexModule.ToBlitz(pl + new Vector3(0, 0.7f, -12));
        if (Forced) blitz = AnnexModule.ToBlitz(pl + a.Player.Camera.GlobalBasis.Z * -8 + Vector3.Up * 0.7f);
        if (_at is { } at) blitz = AnnexModule.ToBlitz(at + Vector3.Up * 0.7f);
        var n = new NpcHuman { Type = NpcHuman.Kind.Guard, Name = "SCP-076-2", Player = a.Player, Facility = a.Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
        a.AddChild(n);
        a.Humans.Add(n);   // the annex's (saves leave it out)
        n.PlaceAt(blitz);
        n.DisplayName = "SCP-076-2";
        n.ScpTag = "076";
        n.NoGroup = true;
        n.State = 99;
        // his own body (AnnexAbleModel: the article's Able), not the guard's
        n.BodyHidden = true;
        _model = AbleModel.Make();
        n.AddChild(_model);
        // feet on the floor: a guard-type body's origin is its 0.2-unit sphere's centre, 0.4 m up (it was -0.64, a
        // Class-D's 0.32-unit sphere: his boots sank 0.24 m into the floor - user 2026-12-20)
        _model.Position = new Vector3(0, -0.2f * Units.BlitzToMeters, 0);
        _model.Scale = Vector3.One * 1.03f;   // about two metres
        _hp = Pool;
        n.DamageHook = (dmg, from, byPlayer) =>
        {
            _hp -= dmg * (byPlayer ? 1 : 1.6f);
            if (_talk >= 0) _hurtBy = byPlayer ? 2 : Mathf.Max(_hurtBy, 1);   // SCP-035 has lost his attention
            _swing = Mathf.Max(_swing, 18);   // a bullet staggers him for a moment, no more
            if (_hp <= 0 && !n.IsDead) { n.IsDead = true; n.SetFrame(0); }
            return true;
        };
        var t = NpcHuman.AddThreat(n, true, null, () => !n.IsDead);
        t.Label = _masked ? "035" : "076";
        _threat = t;
        _able = n;
        Scp073.Able = n;
        // Omega-7 comes in with him (AnnexOmega7: the PA, the agents, SCP-105), beside him at the entrance
        if (WithSquad && !_announced) { _announced = true; AnnexOmega7.Deploy(a, blitz + new Vector3(0, 0, -1.2f)); }
        if (Log) GD.Print($"[076] Able enters at {n.GlobalPosition:0}");
    }

    static bool Prey(NpcHuman h)
    {
        if (!GodotObject.IsInstanceValid(h) || h == _able || h.IsDead || h.Vanished) return false;
        if (_rampage) return true;
        if (AnnexOmega7.IsMember(h)) return false;
        return h.Role == HumanRole.ClassD || h.Type == NpcHuman.Kind.ClassD || h.ScpTag != "";
    }

    /// <summary>The collar: SCP-079's room, or anything jamming electronics nearby, and it fails.</summary>
    static void CheckCollar(Annex a, float ft)
    {
        var me = _able!.GlobalPosition;
        if (!_rampage)
        {
            // every 10 ticks, over the doors within 8 m (it scanned all ~2000 doors every tick: stress test 2026-12-18)
            if ((_collarCheck -= ft) <= 0)
            {
                _collarCheck = 10;
                _collarFail = a.Facility.RoomAt(me)?.Template.Name == "room079" || AnnexScp079.InStandIn(me) || NearDoors(a, me, 8).Any(d => d.GlobalPosition.DistanceSquaredTo(me) < 64 && Electronics.Jammed(d));
            }
            bool fail = _collarFail;
            if (fail && (_rampT += ft) > 70 * 2)
            {
                _rampage = true;
                AnnexOmega7.CollarLost();
                AnnexModule.Say("[Radio, very loud] \"- collar telemetry's gone! Omega-7 is off the leash, repeat, Able is OFF THE LEASH -\"", 7);
                if (Log) GD.Print("[076] collar failed: rampage");
            }
        }
    }

    static void Drive(Annex a, float ft)
    {
        var n = _able!;
        var me = n.GlobalPosition;
        CheckCollar(a, ft);
        // Cain: everything else is dropped the moment he's there (user 2026-12-22)
        if (Engine.GetPhysicsFrames() % 8 == 0 && _target != Scp073.Cain && CainInSight(n) is { } brother)
        {
            _target = brother; _think = 70 * 3;
            Near(a, me, _masked ? "SCP-035: \"Not him. NOT him - we've TALKED about this -\" The legs aren't listening." : "Able's head snaps round. Whatever he was doing, he has forgotten it. He has seen Cain.", 5);
            if (Log) GD.Print("[076] sees Cain: drops everything");
        }
        // choose: SCP-073 on sight first, then the nearest prey (the player too - you're Class-D)
        if ((_think -= ft) <= 0 || _target == null || !GodotObject.IsInstanceValid(_target) || (_target is NpcHuman th && (th.IsDead || th.Vanished)))
        {
            _think = 35;
            _target = null;
            if (CainInSight(n) is { } cain) _target = cain;
            else
            {
                Node3D? best = null; float bd = 45;
                // collared, he hunts only near his handlers (the leash): prey within 16 m of the pack's lead
                var lead = _rampage ? null : AnnexOmega7.Lead;
                bool Leashed(Vector3 p) => lead != null && p.DistanceTo(lead.GlobalPosition) > 16;
                foreach (var h in NpcHuman.All) { if (!Prey(h) || Leashed(h.GlobalPosition)) continue; float d = h.GlobalPosition.DistanceTo(me); if (d < bd) { bd = d; best = h; } }
                // off the collar, the agents who held it are prey too
                if (_rampage) foreach (var m in NpcMtf.All) { if (m.IsDead || !GodotObject.IsInstanceValid(m) || m.Unit != "Omega-7") continue; float d = m.GlobalPosition.DistanceTo(me); if (d < bd) { bd = d; best = m; } }
                foreach (var t in NpcHuman.AnnexThreats)
                {
                    if (!t.IsActive || t.Target == null || t.Node == n || t.Label == "073") continue;
                    float d = t.Node.GlobalPosition.DistanceTo(me); if (d < bd) { bd = d; best = t.Node; }
                }
                var pd = a.Player.GlobalPosition.DistanceTo(me);
                if (a.Player.KillTimer >= 0 && a.Player.Playable && pd < (_masked ? Mathf.Min(bd + 12, 45) : Mathf.Min(bd, 20)) && !Leashed(a.Player.GlobalPosition)) best = a.Player;
                _target = best;
            }
        }
        if (_swing > 0) _swing -= ft;
        if (_target is not { } tg0)
        {
            // nothing near: back to the pack (on the lead's other side from SCP-105), as NTF followers keep to theirs
            if (!_rampage && AnnexOmega7.Slot(1) is { } slot)
            {
                float sd = new Vector2(slot.X - me.X, slot.Z - me.Z).Length();
                if (sd > 1.0f) Walk(a, n, slot, sd > 5 ? 0.03f : 0.017f);
                else { Stand(n); n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.DegToRad(AnnexOmega7.Lead!.Yaw), 0.1f)); }
                return;
            }
            // no pack: walk on toward the player's part of the facility (the hunt's going that way)
            var p = a.Player.GlobalPosition;
            if (p.DistanceTo(me) > 25) Walk(a, n, p, 0.03f); else Stand(n);
            return;
        }
        Pursue(a, n, tg0);
    }

    /// <summary>Run the target down; in reach, strike.</summary>
    static void Pursue(Annex a, NpcHuman n, Node3D tg)
    {
        var me = n.GlobalPosition;
        var tp = tg.GlobalPosition;
        float dist = new Vector2(tp.X - me.X, tp.Z - me.Z).Length();
        if (dist > Reach) { Walk(a, n, tp, _masked ? Speed * 1.35f : Speed); return; }
        // in reach: strike
        n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.Atan2(-(tp.X - me.X), -(tp.Z - me.Z)), 0.35f));
        n.Animate(245, 248, 0.35f);
        if (_swing > 0) return;
        _swing = _masked ? 21 : 28;
        _strikeClock = 0; _strikes++;
        float hand = _disarmT > 0 ? 0.35f : 1;   // his fists, while SCP-068 has his blades
        if (_masked && System.Random.Shared.Next(2) == 0) Speak(a, Cut, 3);
        _cry = true;   // the victim's cry, when the blow lands in the animation (AbleModel's slash, 30% through)
        if (tg is PlayerController pl)
        {
            using var __f = Players.FocusOn(pl);   // (what it says is theirs)
            if (Scp143.Duel(pl, n)) return;   // the bladewood sword: blades meet
            pl.Injuries += 1.1f * hand; pl.Bloodloss += 18 * hand * hand; pl.CameraShake = 3;
            if (pl.Injuries >= 3.5f) pl.KillAs(DeathKind.Default, n.GlobalPosition, "Subject D-9341 found in pieces. The cuts match the blade carried by SCP-076-2 during the Omega-7 deployment. Omega-7's after-action report lists the subject only as \"cleared\".");
            else if (hand < 1) AnnexModule.Say("His empty fist takes you under the ribs like a hammer.", 3);
            else if (!_masked) AnnexModule.Say("A blade you didn't see swing opens your side. He is already turning for the next blow.", 3);
        }
        else if (tg is NpcHuman h)
        {
            if (h == Scp073.Cain)
            {
                // every blow comes back to him
                // (about eight from his full strength: four in a second and a half was over before anyone could see it)
                h.DamageHook?.Invoke(80 * hand, n, false);
                _swing = 55;
                Decals.SpawnOnFloor(n, System.Random.Shared.Next(15, 17), n.GlobalPosition + new Vector3(Rnd(-0.4f, 0.4f), 0, Rnd(-0.4f, 0.4f)), 0.12f + Rnd(0, 0.1f));
                Near(a, h.GlobalPosition, _hp > 0 ? "Able strikes Cain - and staggers, bleeding from the same wound, screaming in fury." : "Able's last blow goes home. It opens him from shoulder to hip.", 4);
                if (Log) GD.Print($"[076] strikes Cain: his own hp {_hp:0}");
            }
            else { h.Hurt(70 * hand); if (h.IsDead && Log) GD.Print($"[076] killed {h.DisplayName}"); }
        }
        else if (tg is NpcMtf agent) agent.TakeBullet(60 * hand);
        else foreach (var t in NpcHuman.AnnexThreats) if (t.Node == tg && t.Target != null) { t.Target.Shot(300 * hand); break; }
    }

    static void Walk(Annex a, NpcHuman n, Vector3 goal, float speed)
    {
        // tears doors open in his way
        foreach (var d in NearDoors(a, n.GlobalPosition, 1.7f))
            if (!d.Open && d.GlobalPosition.DistanceSquaredTo(n.GlobalPosition) < 2.6f) { d.Locked = false; d.Open = true; Sfx.Play3D(d, "SFX\\Door\\DoorOpenFast.ogg", 10); }
        foreach (var m in a.Modules) if (m.Entrance is { } e && !e.Open && e.GlobalPosition.DistanceSquaredTo(n.GlobalPosition) < 2.6f) { e.Locked = false; e.Open = true; }
        if (!n.PuppetWalk(goal)) { Stand(n); return; }
        float s = _swing > 0 ? speed * 0.35f : speed;
        n.ExtraMove = s;
        _run = s / Speed;
        n.Animate(39, 76, s * 18);
    }

    /// <summary>Somebody else in his body (SCP-158): his run, for this speed.</summary>
    public static void RidePose(float ft, float speed) { if (_able == null || _model == null || !GodotObject.IsInstanceValid(_model)) return; _runSm = Mathf.Lerp(_runSm, Mathf.Clamp(speed / Speed, 0, 1), 0.2f); if (speed > 0.002f) _able.Animate(39, 76, speed * 40); _model.Pose(ft, _runSm, -1, false, false); }
    static void Stand(NpcHuman n) => n.Animate(77, 201, 0.2f);

    static float _collarCheck; static bool _collarFail;
    /// <summary>The doors within r of a point, from the population's door grid (all of them before it's built).</summary>
    internal static System.Collections.Generic.IEnumerable<DoorNode> NearDoors(Annex a, Vector3 at, float r)
    {
        if (!ScpcbD.World.Npcs.Population.HasDoorGrid) { foreach (var d in a.Facility.Doors) if (GodotObject.IsInstanceValid(d)) yield return d; yield break; }
        foreach (int i in ScpcbD.World.Npcs.Population.DoorsNear(at, at, r).ToArray())   // the list is reused: copied
            if (i < a.Facility.Doors.Count && GodotObject.IsInstanceValid(a.Facility.Doors[i])) yield return a.Facility.Doors[i];
    }

    static void SayNear(Annex a, Vector3 at, string text, float sec) { if (a.Player.GlobalPosition.DistanceTo(at) < 12) AnnexModule.Say(text, sec); }

    static void Ash(Annex a)
    {
        var n = _able!;
        var at = n.GlobalPosition;
        var mat = AnnexMesh.Solid(new Color(0.42f, 0.4f, 0.38f), 1f);
        var pile = new Node3D { Name = "Ash076" };
        a.AddChild(pile);
        pile.GlobalPosition = at + Vector3.Down * 0.62f;
        AnnexMesh.Ball(pile, Vector3.Zero, 0.4f, mat, new Vector3(1.4f, 0.18f, 1f));
        AnnexMesh.Ball(pile, new Vector3(0.3f, 0, 0.2f), 0.25f, mat, new Vector3(1.2f, 0.2f, 1f));
        AnnexRoomSync.Spawned.Add(pile);
        n.Vanish();
        n.QueueFree();
        if (_talk >= 0) EndTalk("he's dead");
        if (_masked)
        {
            // nothing left to wear: the mask drops through the ash
            Scp035Mask.Drop(a, new Vector3(at.X, AnnexWorld.Floor(a, at), at.Z), a.Player);
            Near(a, at, "SCP-035: \"Well, THAT was -\" The body goes grey round it, and then it is ash, and the mask is lying in it.", 6);
        }
        else SayNear(a, at, "Able falls - and before he hits the floor he is grey, and then he is ash.", 6);
        _able = null; _gone = true; Scp073.Able = null; _masked = false; _disarmT = 0; _drawn = false;
        if (Log) GD.Print("[076] Able is ash");
    }
}
