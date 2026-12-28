using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// Mobile Task Force Omega-7, "Pandora's Box" (user 2026-12-16): the team AnnexAble's Able comes in with. Announced
/// over the facility PA the way CB announces Nine-Tailed Fox (omega7_announc.ogg, tools/annex_assets/omega7_pa.py),
/// and moving as one pack the way NTF's squads do: Agent Adrian leads (an NTF unit in Omega-7's black kit, CB's
/// leader logic: hunting Class-D, searching, patrolling), Agent Beatrix follows him as NTF followers follow their
/// leader, and the two SCPs they're there to control - SCP-105 "Iris" and SCP-076-2 "Able" - keep to the pack behind
/// Adrian. Able leaves it only for prey near the handlers (AnnexAble's leash), and comes back.
/// The agents are named by the user; the SCP Wiki's Omega-7 documents leave its human members unnamed.
/// If Able's collar fails, the PA says so (omega7_lost.ogg) and the pack is his prey like everyone else.
/// SCP-105's own gameplay (her photographs) is under review: for now she walks with the pack and can be talked to.
/// </summary>
public static class AnnexOmega7
{
    public static NpcMtf? Adrian, Beatrix;
    public static NpcHuman? Iris;
    static bool _announced, _lostSaid;
    static float _irisRun;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Color Kit = new(0.32f, 0.32f, 0.34f);   // the NTF uniform darkened to near-black

    public static void Reset() { AnnexIris105.Reset(); IrisPuppeted = false; PackLog = false; _leadStart = null; Adrian = Beatrix = null; Iris = null; _announced = _lostSaid = false; _irisRun = 0; _soloGoal = null; _stuckFrom = null; _detour = null; }

    static bool Up(NpcMtf? m) => m != null && GodotObject.IsInstanceValid(m) && !m.IsDead;
    public static bool IrisUp => Iris != null && GodotObject.IsInstanceValid(Iris) && !Iris.IsDead && !Iris.Vanished;
    /// <summary>Who the pack follows: Adrian, or Beatrix once he's down; null with both down.</summary>
    public static NpcMtf? Lead => Up(Adrian) ? Adrian : Up(Beatrix) ? Beatrix : null;
    public static bool Deployed => Lead != null || IrisUp;
    public static bool IsMember(Node3D n) => n == Adrian || n == Beatrix || n == Iris;
    /// <summary>SCP-010-1's remote has SCP-105 (Scp010, user 2026-12-20): she stops walking with the pack and
    /// photographing on her own; the remote's orders move her.</summary>
    public static bool IrisPuppeted;

    /// <summary>The team arrives at 'blitz' (Blitz units, on the floor + 0.7 as the MTF spawns are): Adrian, Beatrix,
    /// SCP-105. AnnexAble places Able beside them.</summary>
    public static void Deploy(Annex a, Vector3 blitz)
    {
        var ev = ScpcbD.Game.Events.EventSystem.Current;
        Relink();
        // a loaded game: the agents came back wherever they were saved, but SCP-105 and Able (annex NPCs, not saved)
        // come in again at the entrance. The agents regroup there with them if they're far off and out of sight,
        // rather than SCP-105 crossing the facility alone to find them (2026-12-17 playtest: stuck on a door frame)
        foreach (var m in new[] { Adrian, Beatrix })
            if (Up(m) && Flat(m!.GlobalPosition, Units.FromBlitz(blitz.X, blitz.Y, blitz.Z)) > 30 && !SeenByPlayer(a, m))
                m.PlaceAt(blitz + (m == Adrian ? new Vector3(0, 0, 0.5f) : new Vector3(0.5f, 0, 0.1f)));
        if (ev != null && !Up(Adrian))
        {
            Adrian = ev.SpawnMtf(blitz + new Vector3(0, 0, 0.5f));
            Adrian.Name = "Omega7_Adrian"; Adrian.Unit = "Omega-7"; Adrian.Callsign = "Agent Adrian"; Adrian.Tint(Kit);
            Beatrix = ev.SpawnMtf(blitz + new Vector3(0.5f, 0, 0.1f));
            Beatrix.Name = "Omega7_Beatrix"; Beatrix.Unit = "Omega-7"; Beatrix.Callsign = "Agent Beatrix"; Beatrix.Tint(Kit);
            Beatrix.Leader = Adrian;
            Adrian.PatrolRooms = Beatrix.PatrolRooms = PatrolList;   // the entrance zones (Beatrix's if Adrian falls)
        }
        if (!IrisUp) Iris = MakeIris(a, blitz + new Vector3(-0.5f, 0, 0.1f));
        Announce();
        if (Log) GD.Print($"[omega7] deployed at {blitz}: Adrian {Up(Adrian)} Beatrix {Up(Beatrix)} Iris {IrisUp}");
    }

    /// <summary>After a load the agents are restored as plain NTF bodies (named, Unit "Omega-7", but with no pack
    /// links): find them again and give back the black kit, Beatrix's lead and the entrance-zone patrol. The team
    /// was announced when it first came in, so the PA doesn't play again.</summary>
    internal static void Relink()
    {
        if (Up(Adrian) || Up(Beatrix)) return;
        foreach (var m in NpcMtf.All)
        {
            if (!GodotObject.IsInstanceValid(m) || m.IsDead || m.Unit != "Omega-7") continue;
            if (m.Callsign == "Agent Adrian") Adrian = m;
            else if (m.Callsign == "Agent Beatrix") Beatrix = m;
        }
        if (!Up(Adrian) && !Up(Beatrix)) return;
        foreach (var m in new[] { Adrian, Beatrix }) if (Up(m)) { m!.Tint(Kit); m.PatrolRooms = PatrolList; }
        if (Up(Beatrix)) Beatrix!.Leader = Up(Adrian) ? Adrian : null;
        _announced = true;
        if (Log) GD.Print($"[omega7] relinked after load: Adrian {Up(Adrian)} Beatrix {Up(Beatrix)}");
    }
    static ulong _relinkAt;

    static bool SeenByPlayer(Annex a, Node3D n)
    {
        var cam = a.Player.Camera;
        var c = n.GlobalPosition + Vector3.Up * 0.9f;
        return cam.GlobalPosition.DistanceTo(c) < 25 && cam.IsPositionInFrustum(c);
    }

    /// <summary>A load: SCP-105 where she stood (body position). The team has been announced already.</summary>
    internal static void RestoreIris(Annex a, Vector3 body, float yaw, float health)
    {
        if (IrisUp) return;
        Iris = MakeIris(a, AnnexModule.ToBlitz(body));
        Iris.Yaw = yaw; Iris.Health = health;
        _announced = true;
    }

    /// <summary>Test: SCP-105 alone, nobody to kill for her (the test chamber's "105 ONLY"): her photographs and her
    /// hand without the pack.</summary>
    public static void DeployIrisOnly(Annex a, Vector3 blitz)
    {
        if (!IrisUp) Iris = MakeIris(a, blitz);
    }

    /// <summary>SCP-105: CB's clerk body in her own skin (blonde, Omega-7's dark field shirt; tools/annex_assets/iris105.py),
    /// 1.54 m tall.</summary>
    public static NpcHuman MakeIris(Annex a, Vector3 blitz)
    {
        var n = new NpcHuman { Type = NpcHuman.Kind.Clerk, Name = "SCP-105", Player = a.Player, Facility = a.Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
        a.AddChild(n);
        a.Humans.Add(n);   // the annex's (saves leave it out)
        n.PlaceAt(blitz);
        n.Reskin("iris105.jpg");
        n.ModelScale = 0.9f;
        n.DisplayName = "SCP-105";
        n.ScpTag = "105";
        n.NoGroup = true;
        n.State = 99;
        n.CustomTalk = () => IrisTalk(a, n);
        return n;
    }

    static int _line;
    static readonly string[] Lines =
    {
        "\"Don't run. Don't run where he can see you. Walk, and keep walking.\"",
        "\"I'm not here to hurt anyone. I find things. That's all they let me do today.\"",
        "\"They told us the collar holds. It held last time.\"",
        "\"You're Class-D. I'm sorry. I really am. Get out of the orange if you can.\"",
        "\"Adrian doesn't like me talking to people. Beatrix doesn't mind.\"",
        "\"I took pictures of this place once. It looked different then.\"",
    };

    static void IrisTalk(Annex a, NpcHuman n)
    {
        if (AnnexAble.Rampage) { AnnexModule.Say("SCP-105: \"He's off the collar - go, GO!\"", 3); return; }
        AnnexModule.Say("SCP-105: " + Lines[_line++ % Lines.Length], 5);
    }

    public static void Announce()
    {
        if (_announced) return;
        _announced = true;
        Announcements.Play(AnnexMesh.AssetPath("omega7_announc.ogg"), _ => AnnexModule.SayAll("[Intercom] \"Mobile Task Force Unit Omega-7, designated Pandora's Box, has entered the facility.\"", 6));
    }

    /// <summary>Able's collar is gone: the PA orders everyone out.</summary>
    public static void CollarLost()
    {
        if (_lostSaid) return;
        _lostSaid = true;
        Announcements.Play(AnnexMesh.AssetPath("omega7_lost.ogg"));
    }

    /// <summary>Omega-7 patrols the entrance zones (user 2026-12-16): the lead's next destinations, in order - the key
    /// places SCP-105 hasn't photographed yet (AnnexIris105.Rank: the best kind first), nearest first, then any other entrance-zone room, shuffled. Rooms in
    /// every entrance zone count; the farthest come up once the near ones are done.</summary>
    public static System.Collections.Generic.List<Vector3> PatrolList(Vector3 meBlitz)
    {
        var a = Annex.Current;
        var fresh = new System.Collections.Generic.List<(int rank, float d, Vector3 at)>();
        var rest = new System.Collections.Generic.List<Vector3>();
        if (a == null) return rest;
        foreach (var r in a.Facility.Layout.Rooms)
        {
            int rank = AnnexIris105.Rank(r);
            if (r.Zone != 3 && rank == 0) continue;
            float d = new Vector2(r.X - meBlitz.X, r.Z - meBlitz.Z).Length();
            if (d < 6) continue;
            var at = new Vector3(r.X, 0.1f, r.Z);
            if (AnnexIris105.Wanted(r)) fresh.Add((rank, d, at));
            else if (d < 60) rest.Add(at);
        }
        for (int i = rest.Count - 1; i > 0; i--) { int j = System.Random.Shared.Next(i + 1); (rest[i], rest[j]) = (rest[j], rest[i]); }
        return fresh.OrderByDescending(f => f.rank).ThenBy(f => f.d).Select(f => f.at).Concat(rest).ToList();
    }

    /// <summary>Where a pack member who isn't the lead should walk: close behind the lead, on its own side (as NTF
    /// followers keep within a metre or two of theirs). Null with no lead.</summary>
    public static Vector3? Slot(int side)
    {
        if (Lead is not { } l) return null;
        float ya = Mathf.DegToRad(l.Yaw);
        var fwd = new Vector3(-Mathf.Sin(ya), 0, -Mathf.Cos(ya));     // NpcMtf yaw 0 faces -z (Blitz +z)
        var right = new Vector3(-fwd.Z, 0, fwd.X);
        return l.GlobalPosition - fwd * 1.3f + right * 0.8f * side;
    }

    /// <summary>Test (105:pack): each second, how far each member is from the lead and how far the lead has gone.</summary>
    public static bool PackLog;
    static Vector3? _leadStart;

    public static void Tick(Annex a, float ft)
    {
        AnnexIris105.Tick(a, ft);
        if (Adrian == null && Beatrix == null && Engine.GetPhysicsFrames() >= _relinkAt) { _relinkAt = Engine.GetPhysicsFrames() + 140; Relink(); }
        if (PackLog && Lead is { } pl && Engine.GetPhysicsFrames() % 70 == 0)
        {
            _leadStart ??= pl.GlobalPosition;
            string D(Node3D? n) => n != null && GodotObject.IsInstanceValid(n) ? n.GlobalPosition.DistanceTo(pl.GlobalPosition).ToString("0.0") : "-";
            GD.Print($"[pack] lead {pl.Callsign} moved {pl.GlobalPosition.DistanceTo(_leadStart.Value):0.0} m state {pl.State} | beatrix {D(Beatrix)} iris {D(Iris)} able {D(AnnexAble.Body)} m from lead");
        }
        WingPatrol(a);
        if (!IrisUp || IrisPuppeted || Scp158.Holds("105")) return;
        var n = Iris!;
        if (AnnexIris105.Busy && !AnnexAble.Rampage) return;   // stopped for a photograph
        // the collar gone, she runs from Able
        if (AnnexAble.Rampage && AnnexAble.Body is { } able && able.GlobalPosition.DistanceTo(n.GlobalPosition) < 20)
        {
            var away = n.GlobalPosition - able.GlobalPosition; away.Y = 0;
            Walk(n, n.GlobalPosition + away.Normalized() * 6, 0.03f);
            return;
        }
        if (Slot(-1) is not { } goal) { SoloPatrol(a, n); return; }
        float d = new Vector2(goal.X - n.GlobalPosition.X, goal.Z - n.GlobalPosition.Z).Length();
        // walk with the pack, run to catch up, stand when in place, facing where the lead faces
        _irisRun = d > 5 ? 1 : d < 2.5f ? 0 : _irisRun;
        if (d > 0.9f)
        {
            if (_detour is { } dt)
            {
                Walk(n, dt, 0.03f);
                if (Flat(n.GlobalPosition, dt) < 0.5f || (_detourT -= 1) <= 0) _detour = null;
                return;
            }
            Walk(n, goal, _irisRun > 0 ? 0.03f : 0.017f);
            // caught on a door frame or a body while catching up (2026-12-17 playtest: she stood pressed into the
            // frame of SCP-096's old room): after two seconds without getting anywhere, a step to one side and on;
            // still stuck and the pack well away and out of sight, she rejoins it
            if (_stuckFrom is not { } sf || n.GlobalPosition.DistanceTo(sf) > 0.5f) { _stuckFrom = n.GlobalPosition; _stuckT = 0; }
            else if ((_stuckT += 1) > 140)
            {
                _stuckT = 0; _stuckFrom = null;
                if (++_stuckCount % 3 != 0 || d < 12 || SeenByPlayer(a, n))
                {
                    var to = goal - n.GlobalPosition; to.Y = 0; to = to.Normalized();
                    var sideV = to.Cross(Vector3.Up) * (System.Random.Shared.Next(2) == 0 ? 1 : -1);
                    _detour = n.GlobalPosition + sideV * 1.2f - to * 0.6f;
                    _detourT = 140;
                }
                else
                {
                    n.PlaceAt(goal / Units.BlitzToMeters * new Vector3(1, 1, -1) + new Vector3(0, 0.05f, 0));   // the slot is at body height already
                    if (Log) GD.Print("[omega7] SCP-105 stuck far behind the pack: rejoined it");
                }
            }
        }
        else { n.Animate(210, 235, 0.1f); n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.DegToRad(Lead!.Yaw), 0.1f)); }
    }

    /// <summary>In the annex test wing (no waypoints: NTF's own patrol can't plan there) the lead walks the corridor
    /// end to end, the pack behind.</summary>
    static void WingPatrol(Annex a)
    {
        if (Lead is not { } l || AnnexAble.Rampage) return;
        if (!InWing(a, l.GlobalPosition)) { l.Override = null; return; }
        if (l.Override is not { } at) _leadFar = Flat(l.GlobalPosition, WingEnd(a, true)) > Flat(l.GlobalPosition, WingEnd(a, false));
        else if (Flat(l.GlobalPosition, at) < 1.2f) _leadFar = !_leadFar;
        l.Override = WingEnd(a, _leadFar);
    }

    /// <summary>SCP-105 with nobody to follow: on her own she walks the entrance zone's key places (the corridor
    /// end to end in the annex wing).</summary>
    static void SoloPatrol(Annex a, NpcHuman n)
    {
        _soloT -= 1;
        bool wing = InWing(a, n.GlobalPosition);
        if (_soloGoal is not { } g || Flat(n.GlobalPosition, g) < 1.2f || _soloT <= 0)
        {
            _soloT = 70 * 45;
            if (wing) _soloGoal = _soloGoal is { } was && Flat(was, WingEnd(a, true)) < 1 ? WingEnd(a, false) : WingEnd(a, true);
            else
            {
                var b = n.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                var list = PatrolList(b);
                int pick = _reroute && list.Count > 1 ? System.Random.Shared.Next(1, Mathf.Min(5, list.Count)) : 0; _reroute = false;
                _soloGoal = list.Count > 0 ? Units.FromBlitz(list[pick].X, b.Y, list[pick].Z) : null;
            }
            if (_soloGoal == null) { n.Animate(210, 235, 0.1f); return; }
        }
        if (_detour is { } dt)
        {
            Walk(n, dt, 0.017f);
            if (Flat(n.GlobalPosition, dt) < 0.5f || (_detourT -= 1) <= 0) _detour = null;
            return;
        }
        Walk(n, _soloGoal!.Value, 0.017f);
        // blocked (someone in the way - the one she's just pulled through, say): after two seconds without getting
        // anywhere she goes the other way / somewhere else
        if (_stuckFrom is not { } sf || n.GlobalPosition.DistanceTo(sf) > 0.5f) { _stuckFrom = n.GlobalPosition; _stuckT = 0; }
        else if ((_stuckT += 1) > 140)
        {
            _stuckT = 0; _stuckFrom = null;
            // first step round whoever's in the way (a metre and a half to the side, then on); stuck again: elsewhere
            if (++_stuckCount % 2 == 1)
            {
                var to = _soloGoal!.Value - n.GlobalPosition; to.Y = 0; to = to.Normalized();
                var sideV = to.Cross(Vector3.Up);
                if (wing) { float lz = a.ToLocal(n.GlobalPosition).Z; if ((a.ToGlobal(new Vector3(0, 0, 0)) + sideV - a.ToGlobal(Vector3.Zero)).Dot(a.GlobalBasis.Z) * lz > 0) sideV = -sideV; }
                else if (System.Random.Shared.Next(2) == 0) sideV = -sideV;
                _detour = n.GlobalPosition + sideV * 1.5f + to * 1.8f;
                _detourT = 140;
            }
            else if (wing) _soloGoal = Flat(_soloGoal!.Value, WingEnd(a, true)) < 1 ? WingEnd(a, false) : WingEnd(a, true);
            else { _soloT = 0; _reroute = true; }
        }
    }
    static Vector3? _stuckFrom;
    static bool _reroute;
    static Vector3? _detour;
    static float _detourT;
    static int _stuckCount;
    static float _stuckT;
    static Vector3? _soloGoal;
    static bool _leadFar;
    static float _soloT;

    static float Flat(Vector3 p, Vector3 q) => new Vector2(p.X - q.X, p.Z - q.Z).Length();
    public static bool InWing(Annex a, Vector3 p)
    {
        if (a.Facility.RoomAt(p) != null) return false;
        var l = a.ToLocal(p);
        return l.X > -8 && l.X < a.CorridorLength + 2 && Mathf.Abs(l.Z) < Annex.CorrW / 2 + 0.5f;
    }
    static Vector3 WingEnd(Annex a, bool far) => a.ToGlobal(new Vector3(far ? a.CorridorLength - 5 : 2, 0.64f, far ? 0.8f : -0.8f));

    /// <summary>A driven (State 99) body walking toward a point over the waypoints, at 'speed' (Blitz units a tick).</summary>
    public static void Walk(NpcHuman n, Vector3 goal, float speed)
    {
        if (!n.PuppetWalk(goal)) { n.Animate(210, 235, 0.1f); return; }
        n.ExtraMove = speed;
        if (n.Type == NpcHuman.Kind.Guard) n.Animate(speed > 0.02f ? 39 : 1, speed > 0.02f ? 76 : 38, speed * 18);
        else n.Animate(speed > 0.02f ? 301 : 236, speed > 0.02f ? 319 : 260, speed * 18);
    }

    public static string Describe() => !Deployed ? "omega7 -" :
        $"omega7 lead {(Lead?.Callsign ?? "-")} adrian {(Up(Adrian) ? "up" : "down")} beatrix {(Up(Beatrix) ? "up" : "down")} iris {(IrisUp ? "up" : "down")}";
}
