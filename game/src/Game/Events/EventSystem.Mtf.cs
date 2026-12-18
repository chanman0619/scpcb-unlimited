using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>UpdateMTF (Main.bb): Nine-Tailed Fox arrive once the player is within 30 units (in z)
/// of Gate A's entrance, then the intercom escalates every one to two minutes.</summary>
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

    void UpdateMtf()
    {
        foreach (var m in NpcMtf.All) m.Scp096 = Scp096;
        if (PlayerRoom?.Template.Name == "gateaentrance") return;
        ref float t = ref WorldState.MtfTimer;
        if (t == 0)
        {
            if ((Rand(30) == 1 && PlayerRoom?.Template.Name != "dimension1499") || _forceMtf)
            {
                // the Gate A-type entrance nearest the player (the multi-zone map has one per gate but B)
                var entrance = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Where(Facility.Layout.Rooms, r => r.Template.Name == "gateaentrance"), r => new Vector2(r.X - PB.X, r.Z - PB.Z).LengthSquared()));
                if (entrance != null && (Mathf.Abs(entrance.Z - PB.Z) < 30.0f || _forceMtf))
                {
                    if (PlayerInReachableRoom()) Announcements.Play("SFX\\Character\\MTF\\Announc.ogg");
                    t = 1;
                    NpcMtf? leader = null;
                    var at = _forceMtf ? PB + new Vector3(0, 0.7f, 6) : new Vector3(entrance.X, 1.0f, entrance.Z + 8.0f);
                    for (int i = 0; i <= 2; i++)
                    {
                        var n = SpawnMtf(new Vector3(at.X + 0.3f * (i - 1), at.Y, at.Z));
                        if (i == 0) leader = n; else n.Leader = leader;
                    }
                }
                _forceMtf = false;
            }
            return;
        }
        if (t <= 70 * 120) t += 1;
        else if (t < 10000) { if (PlayerInReachableRoom()) Announcements.Play("SFX\\Character\\MTF\\AnnouncAfter1.ogg"); t = 10000; }
        else if (t <= 10000 + 70 * 120) t += 1;
        else if (t < 20000) { if (PlayerInReachableRoom()) Announcements.Play("SFX\\Character\\MTF\\AnnouncAfter2.ogg"); t = 20000; }
        else if (t <= 20000 + 70 * 60) t += 1;
        else if (t < 25000)
        {
            if (PlayerInReachableRoom())
            {
                bool scp = Inventory != null && Inventory.Slots.Any(s => s != null && s.Data.Template.Name.StartsWith("SCP-")
                    && !s.Data.Template.Name.StartsWith("SCP-035") && !s.Data.Template.Name.StartsWith("SCP-093"));
                Announcements.Play(scp ? "SFX\\Character\\MTF\\ThreatAnnouncPossession.ogg" : $"SFX\\Character\\MTF\\ThreatAnnounc{Rand(1, 3)}.ogg");
            }
            t = 25000;
        }
        else if (t <= 25000 + 70 * 60) t += 1;
        else if (t < 30000) { if (PlayerInReachableRoom()) Announcements.Play("SFX\\Character\\MTF\\ThreatAnnouncFinal.ogg"); t = 30000; }
    }
}
