using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>UpdateMTF (Main.bb): Nine-Tailed Fox arrive once the player is within 30 units (in z)
/// of Gate A's entrance (on the multi-zone map: once a player is in an Entrance Zone), then the intercom escalates every one to two minutes.</summary>
public partial class EventSystem
{
    /// <summary>PlayerInReachableRoom.</summary>
    public bool PlayerInReachableRoom(bool canSpawnIn049Chamber = false)
    {
        string rn = PlayerRoom?.Template.Name ?? "";
        if (rn is "pocketdimension" or "gatea" or "dimension1499" or "173") return false;
        if (rn == "exit1" && PB.Y + 0.3f > 1040 * RS) return false;
        if (rn == "room860" && Find("room860")?.State == 1) return false;
        if (!canSpawnIn049Chamber && ScpcbD.Core.Difficulty.Aggressive == 0 && rn == "room049" && PB.Y + 0.3f <= -2848 * RS) return false;
        return true;
    }

    IEnumerable<Node3D> OtherNpcs()
    {
        if (Scp049 != null && IsInstanceValid(Scp049)) yield return Scp049;
        foreach (var z in _zombies) if (IsInstanceValid(z)) yield return z;
    }

    /// <summary>The middle of the room the gate opens onto (Blitz). CB's gate always faces +z; the multi-zone map's face any way.</summary>
    static Vector3 OutsideGate(ScpcbD.Sim.Map.RoomInstance gate)
    {
        var o = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(0, 0, -8), gate.Angle);
        return new Vector3(gate.X + o.X, 1.0f, gate.Z + o.Z);
    }
    /// <summary>Test: where a gate's squad comes in.</summary>
    public static Vector3 TestOutsideGate(ScpcbD.Sim.Map.RoomInstance gate) => OutsideGate(gate);

    /// <summary>A loaded unit reacts to SCP-049 and the infected again.</summary>
    public void Relink(NpcMtf m) => m.Others = OtherNpcs;

    public NpcMtf SpawnMtf(Vector3 b)
    {
        var n = new NpcMtf
        {
            Name = "MTF", Player = Player, Facility = Facility, Scp173 = Scp173, Scp106 = Scp106, Scp096 = Scp096,
            Others = OtherNpcs, ProcessMode = ProcessModeEnum.Pausable,
        };
        GetParent().AddChild(n);
        n.PlaceAt(b);
        return n;
    }

    bool _forceMtf;
    /// <summary>Test hook: spawn the squad on the next tick wherever the player is.</summary>
    public void ForceMtfSpawn() => _forceMtf = true;

    /// <summary>CB's rule is the distance to Gate A along z alone, which on its map means the entrance zone. The multi-zone
    /// map's zones lie side by side, and heavy containment lined up with a gate brought the squad early (user 2026-12-22:
    /// "ntf spawned in when i entered hcz instead of when the player enters ez"): there it's the room's own zone, the
    /// living quarters and the checkpoint not counted.</summary>
    bool NearGate(ScpcbD.Sim.Map.RoomInstance entrance)
    {
        var l = Facility.Layout;
        if (!l.MultiZone) return Mathf.Abs(entrance.Z - PB.Z) < 30.0f;
        return PlayerRoom is { Region: >= 0 } r && r.Region < l.Regions.Count && !r.Template.Name.StartsWith("checkpoint")
            && l.Regions[r.Region] is { Type: 2, Kind: ScpcbD.Sim.Map.MapGenerator.KindNormal };
    }

    void UpdateMtf()
    {
        foreach (var m in NpcMtf.All) m.Scp096 = Scp096;
        // co-op: any player can bring them (by the gate) and each hears the intercom (user 2026-12-21, cover the gaps:
        // this only ever looked at the host)
        var everyone = Players.All.Count > 0 ? Players.All.ToList() : new List<ScpcbD.Player.PlayerController> { Player };
        foreach (var pl in everyone)
            using (Players.FocusOn(pl)) if (Players.Usable(pl, true) && PlayerRoom?.Template.Name == "gateaentrance") return;
        ref float t = ref WorldState.MtfTimer;
        if (t == 0)
        {
            if (Rand(30) == 1 || _forceMtf)
                foreach (var pl in everyone)
                {
                    if (!IsInstanceValid(pl) || !Players.Usable(pl, true) && pl != Player) continue;
                    using var __f = Players.FocusOn(pl);
                    if (PlayerRoom?.Template.Name == "dimension1499" && !_forceMtf) continue;
                    // the Gate A-type entrance nearest the player (the multi-zone map has one per gate but B)
                    var entrance = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Where(Facility.Layout.Rooms, r => r.Template.Name == "gateaentrance"), r => new Vector2(r.X - PB.X, r.Z - PB.Z).LengthSquared()));
                    if (entrance == null || !(NearGate(entrance) || _forceMtf)) continue;
                    MtfAnnounce(everyone, "SFX\\Character\\MTF\\Announc.ogg");
                    t = 1;
                    NpcMtf? leader = null;
                    var at = _forceMtf ? PB + new Vector3(0, 0.7f, 6) : OutsideGate(entrance);
                    for (int i = 0; i <= 2; i++)
                    {
                        var n = SpawnMtf(new Vector3(at.X + 0.3f * (i - 1), at.Y, at.Z));
                        if (!_forceMtf) n.Unwedge(true, arriving: true);   // the room by the gate may be solid in the middle (a lockroom)
                        if (i == 0) leader = n; else n.Leader = leader;
                    }
                    if (Players.Multi) GD.Print($"[mtf] the squad comes for player {pl.Slot}");
                    break;
                }
            _forceMtf = false;
            return;
        }
        if (t <= 70 * 120) t += 1;
        else if (t < 10000) { MtfAnnounce(everyone, "SFX\\Character\\MTF\\AnnouncAfter1.ogg"); t = 10000; }
        else if (t <= 10000 + 70 * 120) t += 1;
        else if (t < 20000) { MtfAnnounce(everyone, "SFX\\Character\\MTF\\AnnouncAfter2.ogg"); t = 20000; }
        else if (t <= 20000 + 70 * 60) t += 1;
        else if (t < 25000)
        {
            int pick = Rand(1, 3);
            foreach (var pl in everyone)
            {
                using var __f = Players.FocusOn(pl);
                if (!IsInstanceValid(pl) || !PlayerInReachableRoom()) continue;
                bool scp = Inventory != null && Inventory.Slots.Any(s => s != null && s.Data.Template.Name.StartsWith("SCP-")
                    && !s.Data.Template.Name.StartsWith("SCP-035") && !s.Data.Template.Name.StartsWith("SCP-093"));
                Announcements.PlayFor(pl, scp ? "SFX\\Character\\MTF\\ThreatAnnouncPossession.ogg" : $"SFX\\Character\\MTF\\ThreatAnnounc{pick}.ogg");
            }
            t = 25000;
        }
        else if (t <= 25000 + 70 * 60) t += 1;
        else if (t < 30000) { MtfAnnounce(everyone, "SFX\\Character\\MTF\\ThreatAnnouncFinal.ogg"); t = 30000; }
    }

    /// <summary>The MTF intercom, to each player in a room it reaches.</summary>
    void MtfAnnounce(List<ScpcbD.Player.PlayerController> everyone, string path)
    {
        foreach (var pl in everyone)
        {
            if (!IsInstanceValid(pl)) continue;
            using var __f = Players.FocusOn(pl);
            if (PlayerInReachableRoom()) Announcements.PlayFor(pl, path);
        }
    }
}
