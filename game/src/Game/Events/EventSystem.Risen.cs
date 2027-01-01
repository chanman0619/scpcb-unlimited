using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// Everyone who is raised from the dead gets up out of their own corpse (user 2026-12-30): SCP-049's cure, SCP-088's touch, SCP-008's infection. Whoever is
/// still alive when it takes them falls first, as anyone who dies does, and lies there a while. What gets up is them (RisenBody).
/// </summary>
public partial class EventSystem
{
    sealed class Fallen { public Node3D Body = null!; public bool Lay; public float Left, Was = -1; public Action<Node3D> Then = null!; }
    readonly List<Fallen> _fallen = new();
    /// <summary>Lying dead and about to get up: not a body for anyone else to use.</summary>
    public bool Rising(Node3D n) => _fallen.Any(f => f.Body == n);

    /// <summary>They drop dead where they stand; and after <paramref name="secs"/> on the floor, that happens to the body.</summary>
    public bool FallThen(Node3D who, float secs, Action<Node3D> then)
    {
        if (Rising(who)) return false; bool lay = who is NpcHuman { IsDead: true } or NpcMtf { IsDead: true };   // (a body that lies some other way gets up from that)
        if (who is NpcHuman h) { if (h.Vanished) return false; h.Undying = false; if (!h.IsDead) h.Die(true); if (!h.IsDead) return false; if (!h.Autonomous) { h.State = 99; h.SetFrame(h.Type == NpcHuman.Kind.Guard ? 249 : 1); } }
        else if (who is NpcMtf { IsDead: false } m) m.Killed();
        _fallen.Add(new Fallen { Body = who, Lay = lay, Left = 70 * secs, Then = then }); return true;
    }
    /// <summary>--risetest[=008]: two seconds in, a Class-D, a scientist, a guard and an MTF soldier in a row in front of the player drop dead and get up again.</summary>
    static readonly string? RiseTest = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--risetest")); int _riseT;
    void RiseTestTick()
    {
        if (RiseTest == null || ++_riseT > 1200 || _riseT < 140 && _riseT != 120) return; bool sick = RiseTest.EndsWith("008");
        if (_riseT == 120)
        {
            var f = -Player.GlobalBasis.Z; f = (Player.Camera.GlobalBasis * Vector3.Forward) with { Y = 0 }; f = f.Normalized(); var s = f.Cross(Vector3.Up).Normalized(); var kinds = new[] { NpcHuman.Kind.ClassD, NpcHuman.Kind.Clerk, NpcHuman.Kind.Guard };
            for (int i = 0; i < 4; i++)
            {
                var at = Player.GlobalPosition + f * 3.4f + s * (i - 1.5f) * 1.25f + Vector3.Up * 0.1f; Node3D n = i < 3 ? new NpcHuman { Type = kinds[i], Name = "Rise" + i, Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable } : new NpcMtf { Name = "RiseMtf", Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable };
                GetParent().AddChild(n); n.GlobalPosition = at; if (n is NpcHuman h) h.Yaw = i * 40; FallThen(n, 3.0f, b => { if (sick) RaiseInfected(b); else RaiseZombie(b, "dead").Passive = true; });
            }
        }
        if (_riseT % 70 == 0) GD.Print($"[rise] {_riseT / 70}s: " + string.Join(" | ", GetParent().GetChildren().Where(c => c is NpcZombie or Npc008).Select(c => c is NpcZombie z ? $"{z.Name} st {z.State} f {z.Frame:0} {z.Risen?.Gap()}" : c is Npc008 q ? $"{q.Name} st {q.State} f {q.Frame:0} {q.Risen?.Gap()}" : "")));
    }
    void FallenTick()
    {
        RiseTestTick();
        for (int i = _fallen.Count - 1; i >= 0; i--)
        {
            var f = _fallen[i]; if (!IsInstanceValid(f.Body) || f.Body is NpcHuman { Vanished: true } || !f.Body.Visible) { _fallen.RemoveAt(i); continue; }
            // (someone an event was leading, or far off and asleep, doesn't play their own fall: it's played for them)
            bool down = true; if (!f.Lay && f.Body is NpcHuman h) { float end = h.Type == NpcHuman.Kind.Guard ? 288 : 19; down = h.Frame >= end - 0.6f && h.Frame <= end + 0.1f; if (h.Frame > end + 0.1f) h.SetFrame(end - 18); if (!down && h.Frame == f.Was) h.SetFrame(Mathf.Min(end, h.Frame + (end > 100 ? 0.3f : 0.25f))); f.Was = h.Frame; }
            if ((f.Left -= 1) > 0 || !down && f.Left > -280) continue; _fallen.RemoveAt(i); f.Then(f.Body);
        }
    }

    static float FloorOf(Node3D body) => (body as NpcHuman)?.BodyNode?.GlobalPosition.Y ?? (body as NpcMtf)?.BodyNode?.GlobalPosition.Y ?? body.GlobalPosition.Y;
    /// <summary>The corpse itself is no more: it's walking about.</summary>
    static void Spent(Node3D body)
    {
        if (body is NpcHuman h) h.Turned();
        else { if (body is NpcMtf m) { m.IsDead = true; m.SpillItems(m.Pack.ToList()); m.CollisionLayer = 0; } body.Visible = false; body.ProcessMode = ProcessModeEnum.Disabled; }
    }

    /// <summary>That corpse gets up as one of SCP-049's (skin "dead"), SCP-088's ("scales").</summary>
    public NpcZombie RaiseZombie(Node3D body, string skin)
    {
        string look = RisenBody.LookOf(body, skin), lie = RisenBody.LieOf(body); float y = FloorOf(body); var at = body.GlobalPosition; Spent(body); return RaiseZombie(look, lie, at, y);
    }
    public NpcZombie RaiseZombie(string look, string lie, Vector3 at, float floorY)
    {
        var z = new NpcZombie { Name = "SCP-049-2", Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable, Body = look, BodyLie = lie, State = 1 };
        GetParent().AddChild(z); z.GlobalPosition = at with { Y = floorY + 0.21f * Units.BlitzToMeters }; z.LieOver(floorY); _zombies.Add(z);
        if (CmdArgs.All.Contains("--annexlog") || CmdArgs.All.Contains("--risenlog")) GD.Print($"[risen] {z.Name} gets up: {z.Risen?.Gap()}");
        return z;
    }
    /// <summary>That corpse gets up as an SCP-008-1.</summary>
    public Npc008 RaiseInfected(Node3D body)
    {
        string look = RisenBody.LookOf(body, "sick"), lie = RisenBody.LieOf(body); float y = FloorOf(body); var at = body.GlobalPosition; Spent(body);
        var n = new Npc008 { Name = "SCP-008-1", Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable, Body = look, BodyLie = lie, State = 1 };
        GetParent().AddChild(n); n.GlobalPosition = at with { Y = y + 0.21f * Units.BlitzToMeters }; n.LieOver(y);
        if (CmdArgs.All.Contains("--annexlog") || CmdArgs.All.Contains("--risenlog")) GD.Print($"[risen] {n.Name} gets up: {n.Risen?.Gap()}");
        return n;
    }
}
