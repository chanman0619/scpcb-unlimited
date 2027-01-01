using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>SCP-173's chamber and SCP-106's, for the guards who put them back and for SCP-079, who lets them out (Annex/Recontain.cs).</summary>
public partial class EventSystem
{
    /// <summary>Where the box is set down: in the chamber off the start room (as the NTF do, NpcMtf.Wander).</summary>
    public Vector3? Cell173 => Facility.FindRoom("start") is { } s ? Units.FromBlitz(s.X + 4736 * RS, 0.1f, s.Z + 1692 * RS) : null;
    DoorNode? Cell173Door => Facility.FindRoom("start") is { } s && s.RoomDoors.Length > 1 && s.RoomDoors[1] is { } d ? Facility.DoorFor(d) : null;
    public void ShutCell173() { if (Cell173Door is { Open: true } d) d.Use(null, false); }
    public void OpenCell173() { if (Cell173Door is { } d) { d.Locked = false; if (!d.Open) d.NpcOpen(); } if (Scp173 is { } s) Sfx.Play3D(s, "SFX\\Door\\DoorOpen173.ogg", 30); }

    /// <summary>SCP-106 out again: the room is ready for another go (somebody else is in the chair).</summary>
    public void Free106()
    {
        WorldState.Contained106 = false; if (Scp106 is not { } s) return;
        if (Find("room106") is { } e) { e.State = 0; e.State3 = 0; _soundTransmission = false; if (Facility.LeverByObj.GetValueOrDefault((e.Room, 3)) is { } tr) { tr.Pitch = -80; tr.Refresh(); } }
        s.Idle = false; s.State = 70 * 30;
    }

    /// <summary>The femur breaker worked by a guard: sound on, the button, the magnets off and on again. Not while a player is in there (it's theirs to do).</summary>
    public NpcHuman.StationJob? Femur(NpcHuman h)
    {
        if (WorldState.Contained106 || Scp106 is null || Find("room106") is not { State: 0 } e || Players.All.Any(p => Facility.RoomAt(p.GlobalPosition) == e.Room)) return null;
        var mag = Facility.LeverByObj.GetValueOrDefault((e.Room, 1)); var tr = Facility.LeverByObj.GetValueOrDefault((e.Room, 3)); if (mag == null || tr == null) return null;
        Vector3 At(LeverNode l) => Population.NearestNav(l.GlobalPosition, p => Mathf.Abs(p.Y - l.GlobalPosition.Y) < 2.5f) ?? l.GlobalPosition with { Y = l.GlobalPosition.Y - 1 };
        var j = new NpcHuman.StationJob { Name = "contain 106", Contain = true };
        void Pull(LeverNode l, bool on) { l.Pitch = on ? 80 : -80; l.Refresh(); Sfx.Play3D(l, "SFX\\Interact\\LeverFlip.ogg", 10); }
        j.Step(At(tr), 60, _ => { Pull(tr, true); Sfx.Play3D(tr, "SFX\\Room\\106Chamber\\FemurBreaker.ogg", 40); return true; }, tr.GlobalPosition);
        j.Step(At(mag), 60, _ => { Pull(mag, false); return true; }, mag.GlobalPosition);
        j.Step(null, 70 * 36, _ =>
        {
            if (WorldState.Contained106) return true; if (e.State != 0 || Scp106 is not { } s) return true;   // (a player came in and did it)
            Pull(mag, true); e.State = 1; e.State2 = 1; e.State3 = 4000; s.Idle = true; s.State = -11; s.Visible = false; var o = Obj(e, 5); s.B = new Vector3(o.X, (700 + 108 * 2.5f) * RS, o.Z);
            WorldState.Contained106 = true; return true;
        }, mag.GlobalPosition, 70 * 60);
        return j;
    }
}
