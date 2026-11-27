using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// room049: two elevators down to SCP-049's chamber. Below: blackout, two SCP-049-2 instances,
/// SCP-049 parked until the power feed is cut and the generator started (then it rides up
/// behind the player). Being caught down there turns the player into SCP-049-2.
/// </summary>
public partial class EventSystem
{
    public Npc049? Scp049;
    public ScpcbD.Player.Inventory? Inventory;
    readonly List<NpcZombie> _zombies = new();
    AudioStreamPlayer3D? _fuelPump;
    float _zombieTimer;

    Npc049 Spawn049(Vector3 b)
    {
        if (Scp049 == null || !IsInstanceValid(Scp049))
        {
            Scp049 = new Npc049 { Name = "SCP-049", Player = Player, Facility = Facility, Inv = Inventory, ProcessMode = ProcessModeEnum.Pausable };
            Scp049.OnCaughtIn049 = () => { if (Find("room049") is { } ev) ev.State = -1; };
            GetParent().AddChild(Scp049);
        }
        Scp049.PlaceAt(b);
        return Scp049;
    }

    public Npc049 Spawn049Public(Vector3 b) => Spawn049(b);

    public NpcZombie SpawnZombiePublic(Vector3 b) => SpawnZombie(b);

    NpcZombie SpawnZombie(Vector3 b)
    {
        var z = new NpcZombie { Name = "SCP-049-2", Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable };
        GetParent().AddChild(z);
        z.PlaceAt(b);
        _zombies.Add(z);
        return z;
    }

    bool Room049(EventInstance e)
    {
        var r = e.Room;
        LeverNode? Lever(int obj) => Facility.LeverByObj.TryGetValue((r, obj), out var l) ? l : null;
        DoorNode? D(int i) => Facility.DoorFor(r.RoomDoors[i]);
        if (PlayerRoom == r)
        {
            if (PB.Y + 0.3f > -2848 * RS)
            {
                e.State2 = Elevator(e, e.State2, 0, 1, 0, 1);
                e.State3 = Elevator(e, e.State3, 2, 3, 2, 3);
            }
            else
            {
                if (Audio != null) Audio.EventMusic = 25;
                if (e.State == 0)
                {
                    // QuickLoadEvents: two 049-2 lying in the tunnels, SCP-049 waiting out of sight
                    var o4 = Obj(e, 4); var o5 = Obj(e, 5); var rc = new Vector3(r.X, 0, r.Z);
                    var z1 = SpawnZombie(o4); z1.Yaw = YawTo(o4, rc) + 190;
                    var z2 = SpawnZombie(o5); z2.Yaw = YawTo(o5, rc) + 20;
                    var n = Spawn049(o4 + new Vector3(0, 3, 0));
                    n.Yaw = YawTo(o4, rc);
                    n.State = 2; n.Idle = 1;
                    Sfx.Play2D(this, "SFX\\Room\\Blackout.ogg");
                    var o11 = Obj(e, 11); var o12 = Obj(e, 12);
                    var doc = PB.DistanceTo(o11) < PB.DistanceTo(o12) ? o11 : o12;
                    Facility.SpawnItem("Research Sector-02 Scheme", "paper", doc.X, doc.Y, doc.Z);
                    e.State = 1;
                }
                else if (e.State > 0)
                {
                    var feed = Lever(7); var gen = Lever(9);
                    bool prevGen = gen?.On ?? false;
                    bool temp = !(feed?.On ?? true); // power feed cut
                    bool x = gen?.On ?? false;       // generator running
                    var d1 = D(1); var d3 = D(3);
                    if (d1 != null) { d1.Locked = true; d1.IsElevatorDoor = 0; }
                    if (d3 != null) { d3.Locked = true; d3.IsElevatorDoor = 0; }
                    if (prevGen != x) Sfx.Play2D(this, x ? "SFX\\General\\TeslaPowerUp.ogg" : "SFX\\General\\LightSwitch.ogg");
                    if (e.State >= 70)
                    {
                        if (x)
                        {
                            if (Audio != null) Audio.EventMusic = 8;
                            e.State = Mathf.Max(e.State, 70 * 180);
                            if (r.Objects.ContainsKey(10)) LoopAt(ref _fuelPump, Anchor(e, 10), "SFX\\Ambient\\Room ambience\\fuelpump.ogg", 6, 1);
                            for (int i = 4; i <= 6; i++) if (D(i) is { } d) d.Locked = false;
                        }
                        else
                        {
                            _fuelPump?.Stop();
                            for (int i = 4; i <= 6; i++) if (D(i) is { } d) d.Locked = true;
                        }
                    }
                    else e.State = Mathf.Min(e.State + 1, 70);

                    if (temp && x)
                    {
                        if (d1 != null) d1.Locked = false;
                        if (d3 != null) d3.Locked = false;
                        e.State2 = Elevator(e, e.State2, 0, 1, 0, 1);
                        e.State3 = Elevator(e, e.State3, 2, 3, 2, 3);
                        var n = Scp049;
                        if (n != null && IsInstanceValid(n) && n.Idle > 0)
                        {
                            // SCP-049 rides down the elevator the player is standing by
                            int i = 0;
                            if (d1 != null && d1.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 3.0f) i = 1;
                            else if (d3 != null && d3.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 3.0f) i = 3;
                            if (i > 0 && D(i) is { } di && D(i - 1) is { } dprev)
                            {
                                n.PlaceAt(Obj(e, i));
                                Sfx.Play3D(di, "SFX\\General\\Elevator\\Beep.ogg", 4);
                                di.Locked = false;
                                di.Use(null, false, true);
                                dprev.Open = false;
                                di.Open = true;
                                n.Say("SFX\\SCP\\049\\DetectedInChamber.ogg");
                                n.Idle = 0;
                                n.PrevState = 2;
                                n.State = 2;
                            }
                        }
                    }

                    if (e.State < 70 * 190)
                    {
                        if (e.State >= 70 * 180)
                        {
                            if (d1 != null) d1.Open = false;
                            if (d3 != null) d3.Open = false;
                            if (D(0) is { } d0) d0.Open = true;
                            if (D(2) is { } d2) d2.Open = true;
                            e.State = 70 * 190;
                        }
                    }
                    else if (e.State < 70 * 240)
                    {
                        foreach (var z in _zombies) if (IsInstanceValid(z) && z.State == 0) { z.State = 1; z.SetFrame(155); }
                        e.State = 70 * 241;
                    }
                }
            }
        }
        else
        {
            e.State2 = Elevator(e, e.State2, 0, 1, 0, 1);
            e.State3 = Elevator(e, e.State3, 2, 3, 2, 3);
        }

        if (e.State < 0) return CaughtIn049(e);
        return false;
    }

    readonly Dictionary<(EventInstance, int), Node3D> _objAnchors = new();
    Node3D Anchor(EventInstance e, int obj)
    {
        if (!_objAnchors.TryGetValue((e, obj), out var a))
        {
            var o = Obj(e, obj);
            a = new Node3D { Position = Units.FromBlitz(o.X, o.Y, o.Z) };
            AddChild(a);
            _objAnchors[(e, obj)] = a;
        }
        return a;
    }

    /// <summary>Caught by SCP-049 in its chamber (EventState &lt; 0): collapse, wake up as SCP-049-2
    /// in the tunnel and walk at the Nine-Tailed Fox squad. MTF isn't ported yet, so their volley
    /// is a timed gunshot where CB's MTF (state 6, Reload 6*70) would fire.</summary>
    bool CaughtIn049(EventInstance e)
    {
        var r = e.Room;
        if (e.State > -70 * 4)
        {
            Player.Infect = 0;
            if (Player.FallTimer >= 0) Player.Fall();
            else if (Player.FallTimer < -230)
            {
                Player.FallTimer = -231;
                Player.BlinkTimer = 0;
                e.State -= 1;
                if (e.State <= -70 * 4)
                {
                    var o5 = Obj(e, 5);
                    Player.EndFall(Units.FromBlitz(r.X, o5.Y + 0.2f - 0.3f, r.Z));
                    Player.Injuries -= 0.5f; // EndFall's 106 injury isn't part of this scene
                    if (Scp049 != null) Scp049.PlaceAt(Obj(e, 0));
                    foreach (var z in _zombies) if (IsInstanceValid(z)) { z.PlaceAt(Obj(e, 4)); z.State = 4; }
                    Sfx.Play2D(this, "SFX\\Character\\MTF\\049\\Player0492_1.ogg");
                    Player.IsZombie = true;
                    _zombieTimer = 0;
                }
            }
            return false;
        }
        Player.ForceMove = 0.5f;
        Player.Injuries = Mathf.Max(2.0f, Player.Injuries);
        Player.Bloodloss = 0;
        Player.Infect = 0;
        Player.YawDeg = YawTo(PB, Obj(e, 5));
        if (Player.KillTimer < 0)
        {
            Sfx.Play2D(this, "SFX\\Character\\MTF\\049\\Player0492_2.ogg");
            Player.ForceMove = 0;
            return true;
        }
        _zombieTimer += 1;
        if (_zombieTimer >= 6 * 70)
        {
            Sfx.Play2D(this, "SFX\\General\\Gunshot.ogg");
            Player.Kill(Player.DeathMsg);
        }
        return false;
    }
}
