using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// What SCP-079 does by how he stands to the players (user 2026-12-31). Euclid, as he starts: nothing of his own accord. Keter, once remote door control has
/// been switched off: doors shut in the face of whoever is running from a hostile SCP, and every ten minutes he tries to let one out - the fewer achievements,
/// the likelier he manages. Hostile (on his battery): the doors too. Safe: he never shuts one on anybody, and may open a store room they walk past.
/// "Try and reuse his audio": Refuse for what he won't have, the long broadcasts over the intercom for his tries, the scraps at the doors he moves.
/// </summary>
public static partial class AnnexScp079
{
    const float TryEvery = 70 * 60 * 10;
    static float _try = TryEvery, _slamCd; static int _n079; static bool? _control;
    static readonly Dictionary<ulong, Vector3> _was = new(); static readonly HashSet<ulong> _offered = new();
    /// <summary>Who has shut a door on a player lately, or won't: Safe never does.</summary>
    public static bool ShutsDoors => Alive && Standing != Safe;
    /// <summary>The share of the achievements the player hasn't got: his chance at a try.</summary>
    public static float Chance => 1 - (float)Achievements.Count / Achievements.Max;

    static void Voice(string file, Node3D? at = null)
    {
        string f = $"SFX\\SCP\\079\\{file}.ogg"; if (at != null) Sfx.Play3D(at, f, 12, 1); else Announcements.Play(f);
    }
    static string Long => "Broadcast" + System.Random.Shared.Next(4, 8);
    static string Scrap => "Broadcast" + System.Random.Shared.Next(1, 4);

    /// <summary>The remote door control lever (EventSystem.Gates): a player switching it off makes him Keter.</summary>
    public static void Control(bool on, Vector3 lever)
    {
        if (_control == on) return; bool first = _control == null; _control = on;
        if (first || on || !Alive || Standing <= Keter || !Players.All.Any(p => p.GlobalPosition.DistanceTo(lever) < 4)) return;
        Stand(Keter); _try = TryEvery; Voice(Long);
    }

    static void DoorsTick(Annex a, float ft)
    {
        if (!Alive) return;
        if (Standing == Keter && (_try -= ft * _fast) <= 0)
        {
            _try = TryEvery; bool can = System.Random.Shared.NextDouble() < Chance; var n = can ? Recontainment.LetOneOut() : null; Voice(Long);
            if (Log) GD.Print($"[079] tries a cell (chance {Chance:0.00}): {(can ? "lets out SCP-" + (n ?? "nobody") : "no luck")}");
        }
        if (_slamCd > 0) _slamCd -= ft; if (++_n079 % 10 != 0) return;
        foreach (var p in Players.All)
        {
            if (!Players.Usable(p, true)) continue; var at = p.GlobalPosition; ulong id = p.GetInstanceId();
            var v = _was.TryGetValue(id, out var o) ? at - o : Vector3.Zero; _was[id] = at; v.Y = 0;
            if (Standing == Safe) { OpenStore(a, p, at); continue; }
            if (Standing > Keter || _slamCd > 0 || v.Length() is < 0.22f or > 3) continue;
            v = v.Normalized(); if (!NpcHuman.Hostiles().Any(n => Chases(n, at, v))) continue;
            DoorNode? best = null; float bd = 6.5f;
            foreach (var d in a.Facility.Doors)
            {
                if (!d.Open || d.Locked || d.Gone || d.IsElevatorDoor != 0 || d.Data.Kind == 3) continue; var to = d.GlobalPosition - at; if (Mathf.Abs(to.Y) > 2.5f) continue; to.Y = 0;
                float l = to.Length(); if (l > 1.4f && l < bd && to.Dot(v) > l * 0.75f) { bd = l; best = d; }
            }
            if (best == null) continue;
            best.Open = false; _slamCd = 70 * 15; Sfx.Play3D(best, $"SFX\\Door\\DoorClose{System.Random.Shared.Next(1, 4)}.ogg", 15); Voice(Scrap, best);
            if (Log) GD.Print($"[079] shuts a door {bd:0.0} m ahead of a player on the run");
        }
    }

    static bool Chases(Node3D n, Vector3 at, Vector3 v)
    {
        if (!GodotObject.IsInstanceValid(n) || n is Npc173 { Idle: >= 2 } || n is Npc106 && (WorldState.Contained106 || ((Npc106)n).State > 0)) return false;
        var to = n.GlobalPosition - at; if (Mathf.Abs(to.Y) > 2.5f) return false; to.Y = 0; float d = to.Length(); return d < 15 && d > 0.3f && to.Dot(v) < -0.2f * d;
    }

    static bool IsStore(string t) => t is "room2closets" or "room1archive" || t.StartsWith("room2store_");

    /// <summary>A shut store room close by, once each: as often as not he opens it.</summary>
    static void OpenStore(Annex a, PlayerController p, Vector3 at)
    {
        foreach (var d in a.Facility.Doors)
        {
            if (d.Open || d.Locked || d.Gone || d.IsElevatorDoor != 0 || d.GlobalPosition.DistanceSquaredTo(at) > 20 || _offered.Contains(d.GetInstanceId()) || !IsStore((d.Data.Room ?? a.Facility.RoomAt(d.GlobalPosition))?.Template.Name ?? "")) continue;
            _offered.Add(d.GetInstanceId()); if (System.Random.Shared.Next(100) >= 60) continue;
            d.NpcOpen(); Voice(Scrap, d); using var __f = Players.FocusOn(p); AnnexModule.Say("The store room's door opens by itself. A speaker above it crackles, and is quiet.", 4);
            if (Log) GD.Print("[079] opens a store room");
        }
    }

    // ---- --079test=chase|chasesafe|store|lever
    static int _testRun; static DoorNode? _testDoor; static Vector3 _testDir; static int _testN;
    static readonly List<DoorNode> _testDoors = new();
    static void TestDoors(Annex a, string arg)
    {
        PlayerController.GodMode = true;
        if (arg == "lever") { var at = a.Player.GlobalPosition; _control = null; Control(true, at); Control(false, at + Vector3.Right * 30); GD.Print($"[079] lever off with nobody near: {StandingName}"); Control(true, at); Control(false, at); GD.Print($"[079] lever off by the player: {StandingName}"); return; }
        Standing = arg == "chase" ? Keter : Safe;
        foreach (var d in a.Facility.Doors)
        {
            if (d.Locked || d.Gone || d.IsElevatorDoor != 0 || d.Data.Kind == 3 || Mathf.Abs(d.GlobalPosition.Y) > 1) continue; string t = (d.Data.Room ?? a.Facility.RoomAt(d.GlobalPosition))?.Template.Name ?? "";
            if (arg == "store" ? IsStore(t) && !d.Open : t.StartsWith("room2") && !t.StartsWith("room2store")) _testDoors.Add(d);
        }
        GD.Print($"[079] test {arg}: {_testDoors.Count} doors"); _testRun = 1;
    }
    /// <summary>A player running at an open door with SCP-106 behind them, or walking past a store room: one door a second.</summary>
    static void TestRun(Annex a)
    {
        int k = _testRun++ % 90; if (k == 1) { if (_testDoor != null) GD.Print($"[079] door {_testN}: {(_testDoor.Open ? "open" : "shut")}"); if (_testN >= _testDoors.Count || _testN >= 14) { GD.Print("[079] test over"); _testRun = 0; return; } _testDoor = _testDoors[_testN++]; _slamCd = 0; _testDir = _testDoor.GlobalBasis.Z; _testDir.Y = 0; _testDir = _testDir.Normalized(); if (Standing == Keter || !IsStore(_testDoor.Data.Room?.Template.Name ?? "")) _testDoor.Open = true; }
        if (_testDoor == null) return; var at = _testDoor.GlobalPosition - _testDir * (5.5f - k * 0.045f) + Vector3.Up * 0.3f; a.Player.Teleport(at, Mathf.Atan2(-_testDir.X, -_testDir.Z));
        if (Game.Events.EventSystem.Current?.Scp173 is { } s && !IsStore(_testDoor.Data.Room?.Template.Name ?? "")) { if (Game.Events.EventSystem.Current.Find("alarm") is { } al) { al.State = Mathf.Max(al.State, 2000); al.State2 = 1; } s.Idle = 0; s.ModelVisible = true; s.GlobalPosition = at - _testDir * 5; }
    }

    static void ResetDoors() { _try = TryEvery; _slamCd = 0; _control = null; _was.Clear(); _offered.Clear(); }
}
