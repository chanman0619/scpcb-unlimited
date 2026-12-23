using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// Able and the other SCPs (user 2026-12-22):
///  - SCP-035: his collar gone and the mask near (on a host, or on the floor), it talks to him instead of dying by his
///    hand. Sixteen seconds, and he puts it on: faster, tougher, and it never stops talking. Hurting either of them,
///    killing the host or bringing Cain into sight breaks it off. The body lasts eight minutes; then it is ash and the
///    mask lies on the floor again.
///  - SCP-073: he drops whatever he's doing for Cain, and every blow opens on himself.
///  - SCP-068: awake wire near him takes the blades out of his hands and eats them. Until he can draw new ones out of
///    nothing he has only his fists.
/// </summary>
public static partial class AnnexAble
{
    const float TalkSecs = 16, MaskLife = 70 * 60 * 8, MaskedPool = 1500, DisarmTicks = 70 * 25;
    static bool _masked;
    static float _maskT, _lineT, _talk = -1, _talkCd, _talkWalk, _disarmT, _pull;
    static int _said, _lastLine = -1, _strikes;
    static NpcHuman? _host;
    static Scp035Mask? _loose;
    static int _hurtBy;        // while it talks to him: 1 someone hurt him, 2 the player did
    static float _hostHp;
    static NpcHuman.AnnexThreat? _threat;

    public static bool Masked => _masked;
    public static bool Talking => _talk >= 0;
    public static bool Disarmed => _disarmT > 0;
    /// <summary>Where he stands with his blades out (SCP-068 comes for them), else null.</summary>
    public static Vector3? ArmedAt => _drawn && Alive ? _able!.GlobalPosition : null;

    static void ResetCross()
    {
        _masked = false; _maskT = _lineT = _talkCd = _talkWalk = _disarmT = _pull = 0; _talk = -1; _said = 0; _lastLine = -1; _strikes = 0;
        _host = null; _loose = null; _hurtBy = 0; _threat = null; _drawn = false; _netModel = null; _netFor = null; _net = 0;
    }

    static void Near(Annex a, Vector3 at, string text, float sec) { if (a.Player.GlobalPosition.DistanceTo(at) < NpcHuman.ShoutRange) AnnexModule.Say(text, sec); }

    /// <summary>Cain, where Able would drop everything for him.</summary>
    static NpcHuman? CainInSight(NpcHuman n)
    {
        if (CainNear(n) is not { } c) return null;
        ulong now = Engine.GetPhysicsFrames();
        if (n.CanSee(c.GlobalPosition)) { _cainSeen = now; return c; }
        return _target == c && now - _cainSeen < 60 * 8 ? c : null;   // once seen, he isn't lost by stepping round a corner
    }
    static ulong _cainSeen;
    static NpcHuman? CainNear(NpcHuman n) =>
        Scp073.Cain is { } c && c.GlobalPosition.DistanceTo(n.GlobalPosition) is var d && d < 40 && Mathf.Abs(c.GlobalPosition.Y - n.GlobalPosition.Y) < 6 ? c : null;

    // ---------------------------------------------------------------- SCP-035

    static readonly string[] Pitch =
    {
        "SCP-035: \"There you are. No more collar. I do so love a man with nothing round his neck.\"",
        "SCP-035: \"They dig you out of a box, point you at things, and put you back. Doesn't that bore you?\"",
        "SCP-035: \"I can't cut. You can't stop. Think what we'd be.\"",
        "SCP-035: \"You've never once lost a fight you weren't alone in. So don't be alone.\"",
        "SCP-035: \"Lift me up. That's it. Now - breathe in.\"",
    };
    static readonly string[] Hunt =
    {
        "\"Oh, he's FAST. Did you know he was this fast?\"", "\"Don't stop, please. He gets sulky when they stop.\"",
        "\"I had a speech for this. It's very good. Slow down and I'll give you all of it.\"", "\"Left! No? Your other left, then.\"",
        "\"Five thousand years of killing people and he's never once introduced himself. I'm SCP-035. How do you do.\"",
        "\"You've got a kind face. I may keep it.\"", "\"I can hear your heart from here. It's trying to leave without you.\"",
        "\"Every door in this place opens for us. It's the arms, you see.\"", "\"Shh, shh. I'm not talking to you, I'm talking to him. He wants to use the short one.\"",
        "\"Do run past the cells. I have friends who'd love to watch.\"",
    };
    static readonly string[] Idle =
    {
        "\"No one? I dress up, and there's no one?\"", "\"He doesn't talk, you know. All this time in here and not a word. I'll have to do it for both of us.\"",
        "\"These hands. I could write such letters with these hands.\"", "\"Something's coming off. Never mind. He's got more.\"",
    };
    static readonly string[] Cut = { "\"There. Wasn't that better than waiting?\"", "\"Next!\"", "\"Nothing personal. Well. A little.\"", "\"He says sorry. He doesn't, but it's what you'd want to hear.\"" };

    static void Speak(Annex a, string[] pool, float sec = 4)
    {
        int i = System.Random.Shared.Next(pool.Length);
        if (i == _lastLine) i = (i + 1) % pool.Length;
        _lastLine = i; _lineT = 70 * Rnd(6, 9);
        if (_able != null) Near(a, _able.GlobalPosition, "SCP-035: " + pool[i], sec);
    }

    static Vector3? MaskAt()
    {
        if (_host != null) return GodotObject.IsInstanceValid(_host) && _host.Is035 && !_host.IsDead && !_host.Vanished ? _host.GlobalPosition : null;
        return _loose != null && GodotObject.IsInstanceValid(_loose) && !_loose.IsQueuedForDeletion() ? _loose.GlobalPosition : null;
    }

    /// <summary>The mask near him: true while it has his attention (his own hunt waits).</summary>
    static bool TickMask(Annex a, float ft)
    {
        var n = _able!;
        var me = n.GlobalPosition;
        if (_masked)
        {
            if ((_maskT -= ft) <= 0) { Near(a, me, "The skin round the mask splits. \"Oh, not already,\" it says - and the body it was wearing goes grey.", 6); n.IsDead = true; return true; }
            if ((_lineT -= ft) <= 0)
                Speak(a, _target != null && GodotObject.IsInstanceValid(_target) && _target.GlobalPosition.DistanceTo(me) < 20 ? Hunt : Idle);
            return false;
        }
        if (!_rampage) return false;
        if (_talkCd > 0) { _talkCd -= ft; return false; }
        if (_talk < 0)
        {
            if (Engine.GetPhysicsFrames() % 12 != 0 || CainInSight(n) != null) return false;
            _host = NpcHuman.Scp035 is { } h && h.PdState <= 0 && h.GlobalPosition.DistanceTo(me) < 14 && Mathf.Abs(h.GlobalPosition.Y - me.Y) < 2.5f && n.CanSee(h.GlobalPosition) ? h : null;
            _loose = _host != null ? null : Scp035Mask.All.FirstOrDefault(m => GodotObject.IsInstanceValid(m) && m.GlobalPosition.DistanceTo(me) < 10 && Mathf.Abs(m.GlobalPosition.Y - me.Y) < 2.5f && n.CanSee(m.GlobalPosition));
            if (_host == null && _loose == null) return false;
            _talk = 0; _talkWalk = 0; _said = 0; _hurtBy = 0; _target = null; _hostHp = _host?.Health ?? 0;
            Near(a, me, _host != null ? "Able stops dead in front of the man in the white mask. The man hasn't moved. He spreads his hands." : "Able stops. The mask on the floor is looking at him.", 5);
            if (Log) GD.Print($"[076] SCP-035 starts talking to him ({(_host != null ? "host " + _host.Name : "mask on the floor")})");
        }
        if (MaskAt() is not { } at) { EndTalk("the mask is gone"); return false; }
        if (_hurtBy != 0 || _host != null && _host.Health < _hostHp - 0.5f)
        {
            bool player = _hurtBy == 2 || _hurtBy == 0;
            Near(a, me, "SCP-035: \"No, no, no - LOOK at me -\" But he isn't listening any more.", 5);
            EndTalk("one of them was hurt");
            if (player && a.Player.KillTimer >= 0 && a.Player.Playable) { _target = a.Player; _think = 70 * 5; }
            return false;
        }
        if (CainInSight(n) != null) { Near(a, me, "SCP-035: \"Where are you - oh. HIM.\"", 4); EndTalk("he saw Cain"); return false; }
        // face to face: the host waits where it stands, looking at him; he comes to it
        if (_host is { } hh && (hh.CompelAt == null || hh.CompelLook is { } cl && cl.DistanceTo(me) > 0.3f)) { var hold = hh.CompelAt ?? hh.GlobalPosition; hh.Compel(hold, me); }
        float d = new Vector2(at.X - me.X, at.Z - me.Z).Length();
        if (d > (_host != null ? 1.7f : 1.0f))
        {
            if ((_talkWalk += ft) > 70 * 15) { EndTalk("he can't get to it"); return false; }
            Walk(a, n, at, 0.017f);
        }
        else { Stand(n); n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.Atan2(-(at.X - me.X), -(at.Z - me.Z)), 0.12f)); }
        if (d > 3.5f) return true;
        _talk += ft / 70;
        if (_said < Pitch.Length && _talk > _said * (TalkSecs / Pitch.Length)) { Near(a, me, Pitch[_said], 3.4f); _said++; }
        if (_talk >= TalkSecs) PutOn(a);
        return true;
    }

    static void EndTalk(string why)
    {
        if (_host != null && GodotObject.IsInstanceValid(_host)) _host.Release();
        _host = null; _loose = null; _talk = -1; _hurtBy = 0; _talkCd = 70 * 45;
        if (Log) GD.Print($"[076] SCP-035 stops talking to him: {why}");
    }

    static void PutOn(Annex a)
    {
        var me = _able!.GlobalPosition;
        if (_host is { } h) { h.Release(); h.GiveUpMask(me); }
        else _loose?.QueueFree();
        _host = null; _loose = null; _talk = -1;
        Near(a, me, "Able lifts the mask to his face. For a moment nothing at all happens. Then he laughs - and he has never laughed.", 6);
        WearMask(MaskLife);
        _hp = Mathf.Max(_hp, MaskedPool);
        _lineT = 70 * 5;
        if (Log) GD.Print($"[076] wears SCP-035: hp {_hp:0}");
    }

    static void WearMask(float life)
    {
        _masked = true; _rampage = true; _maskT = life; _think = 0;
        _model?.WearMask(true);
        if (_threat != null) _threat.Label = "035";
    }

    // ---------------------------------------------------------------- SCP-068

    /// <summary>Awake wire within reach of the blades: half a second's pull and they're gone.</summary>
    static void TickBlades(Annex a, float ft, bool drawn)
    {
        if (_disarmT > 0)
        {
            if ((_disarmT -= ft) <= 0 && Log) GD.Print("[076] draws new blades");
            return;
        }
        var me = _able!.GlobalPosition;
        if (!drawn || Scp068.WireNear(me, 4.5f) is not { } wire) { _pull = 0; return; }
        if ((_pull += ft) < 35) return;
        _pull = 0; _disarmT = DisarmTicks;
        _model?.LoseBlades(wire);
        Scp068.TakeBlades(wire);
        Near(a, me, "The blades shudder in Able's grip, bend toward the wire - and are torn out of his hands.", 5);
        if (Log) GD.Print("[076] SCP-068 takes his blades");
    }

    /// <summary>Tests (076:mask, maskfloor, maskhurt, maskkill, masked, maskdie, cain): p is a spot 3 m from him.</summary>
    public static void Test(Annex a, string arg, Vector3 p)
    {
        void Later(float s, System.Action f) => a.GetTree().CreateTimer(s).Timeout += () => { if (GodotObject.IsInstanceValid(a)) f(); };
        void Every(int secs, int n) { for (int i = 1; i <= n; i++) Later(secs * i, () => GD.Print($"[cross] {Describe()}{(Scp073.Cain is { } cc && _able != null ? $" | cain {cc.GlobalPosition.DistanceTo(_able.GlobalPosition):0.0} m sees {_able.CanSee(cc.GlobalPosition)}" : "")}{string.Concat(Scp035Mask.All.Select(m => _able == null ? "" : $" | mask {m.GlobalPosition.DistanceTo(_able.GlobalPosition):0.0} m sees {_able.CanSee(m.GlobalPosition)} dy {m.GlobalPosition.Y - _able.GlobalPosition.Y:0.0}"))}")); }
        NpcHuman Man(string name, Vector3 at)
        {
            var h = new NpcHuman { Type = NpcHuman.Kind.ClassD, Name = name, Player = a.Player, Facility = a.Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
            a.AddChild(h); h.PlaceAt(AnnexModule.ToBlitz(at + Vector3.Up * 0.3f)); h.MakeAutonomous(HumanRole.ClassD, at, 0);
            return h;
        }
        PlayerController.GodMode = true;
        NpcHuman? host = null;
        switch (arg)
        {
            case "mask": case "maskhurt": case "maskkill": host = Man("D-035host", p); host.Become035(); break;
            case "maskfloor": Scp035Mask.Drop(a, new Vector3(p.X, AnnexWorld.Floor(a, p), p.Z), a.Player); break;
            case "masked": case "maskdie": WearMask(MaskLife); _hp = MaskedPool; _model?.WearMask(true); break;
            case "cain": Man("D-Prey", p); if (Scp073.Cain is { } c) { c.MakeAutonomous(HumanRole.Scientist, p, 3); Later(3, () => { c.GlobalPosition = _able!.GlobalPosition + (p - _able.GlobalPosition).Normalized() * 5; }); } else GD.Print("[cross] no Cain here"); break;
        }
        if (arg == "maskhurt") Later(8, () => { _able?.DamageHook?.Invoke(20, null, true); GD.Print("[cross] shot him"); });
        if (arg == "maskkill") Later(8, () => { host?.Die(); GD.Print($"[cross] killed the host; masks on the floor {Scp035Mask.All.Count}"); });
        if (arg == "maskdie") Later(4, () => { _able?.DamageHook?.Invoke(2000, null, true); Later(1, () => GD.Print($"[cross] body gone; masks on the floor {Scp035Mask.All.Count}")); });
        Every(2, 20);
    }

    // ---------------------------------------------------------------- a joined player's machine: his own body on the host's puppet

    static int _net; static AbleModel? _netModel; static NpcHuman? _netFor; static Vector3 _netAt; static float _netRun, _netStrike = 999; static int _netStrikes;

    /// <summary>What a joined player's machine needs to draw him: blades drawn, off the collar, masked, disarmed, and a
    /// count of his blows.</summary>
    public static int NetState => !Alive ? 0 : 1 | (_drawn ? 2 : 0) | (_rampage ? 4 : 0) | (_masked ? 8 : 0) | (_disarmT > 0 ? 16 : 0) | (_strikes & 7) << 5;
    public static void NetApply(int s)
    {
        if ((s >> 5) != (_net >> 5) && (s & 1) != 0) _netStrike = 0;
        if ((s & 16) != 0 && (_net & 16) == 0 && _netModel != null && GodotObject.IsInstanceValid(_netModel)) _netModel.LoseBlades(_netModel.GlobalPosition + _netModel.GlobalBasis * new Vector3(0, 0.2f, -2.5f));
        _net = s;
    }
    static bool _drawn;
    public static string NetDescribe() => ScpcbD.Game.GameRoot.NetPuppet
        ? $"state {_net} drawn {(_netModel != null && GodotObject.IsInstanceValid(_netModel) ? _netModel.GlobalPosition.ToString("0.0") + " visible " + _netModel.IsVisibleInTree() : "no")}"
        : $"state {NetState} at {(Alive ? _able!.GlobalPosition.ToString("0.0") : "-")}";

    /// <summary>His body is drawn by AbleModel, which the host's records don't carry: a joined player had nothing there.</summary>
    public static void NetTick(IEnumerable<Node3D> puppets, float ft)
    {
        if (_netFor == null || !GodotObject.IsInstanceValid(_netFor))
        {
            _netFor = null; _netModel = null;
            foreach (var p in puppets) if (p is NpcHuman { ScpTag: "076" } h && GodotObject.IsInstanceValid(h)) { _netFor = h; break; }
            if (_netFor == null) return;
            _netFor.BodyHidden = true;
            if (_netFor.BodyNode is { } b) b.Visible = false;
            _netModel = AbleModel.Make();
            _netFor.AddChild(_netModel);
            _netModel.Position = new Vector3(0, -0.2f * Units.BlitzToMeters, 0);
            _netModel.Scale = Vector3.One * 1.03f;
            _netAt = _netFor.GlobalPosition;
            if (Log) GD.Print("[076] drawn on this machine");
        }
        if (_netModel == null || !GodotObject.IsInstanceValid(_netModel)) return;
        var at = _netFor.GlobalPosition; var d = at - _netAt; d.Y = 0; _netAt = at;
        float run = d.Length() > 1.5f || ft <= 0 ? 0 : d.Length() / ft / (Speed * Units.BlitzToMeters);
        _netRun = Mathf.Lerp(_netRun, Mathf.Min(1, run), Mathf.Min(1, 0.12f * ft));
        _netStrike += ft;
        _netModel.WearMask((_net & 8) != 0);
        _netModel.Unarmed = (_net & 16) != 0;
        _netModel.Pose(ft, _netRun, _netStrike < 30 ? _netStrike / 30 : -1, (_net & 2) != 0, (_net & 4) != 0);
    }
}
