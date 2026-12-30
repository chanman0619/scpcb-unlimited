using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Gear every NPC picks up when it comes across it (user 2026-12-20: "npcs should always loot something they believe
/// to be useful like night vision, snav, 1 battery, a radio, 1 medkit"): one of each kind, off bodies and off the
/// floor. Carried night vision lets them see SCP-966 - and, armed, shoot it (Shoot966).
/// </summary>
public partial class NpcHuman
{
    enum Kit { None, NightVision, Nav, Radio, Battery, Medkit }

    static Kit KitOf(string t) => t switch
    {
        "nvgoggles" or "supernv" or "finenvgoggles" => Kit.NightVision,
        "nav" or "navigator" => Kit.Nav,
        "radio" or "fineradio" or "veryfineradio" or "18vradio" => Kit.Radio,
        "bat" or "battery" or "18vbat" => Kit.Battery,
        "firstaid" or "finefirstaid" or "firstaid2" => Kit.Medkit,
        _ => Kit.None,
    };

    bool Carries(Kit k)
    {
        foreach (var it in Pack) if (GodotObject.IsInstanceValid(it) && KitOf(it.Data.TempName) == k) return true;
        return false;
    }

    /// <summary>A piece of gear of a kind it doesn't carry yet.</summary>
    bool WantsKit(ItemNode it) { var k = KitOf(it.Data.TempName); return k != Kit.None && !Carries(k); }

    bool HasAllKit => Carries(Kit.NightVision) && Carries(Kit.Nav) && Carries(Kit.Radio) && Carries(Kit.Battery) && Carries(Kit.Medkit);

    /// <summary>Night vision in the pack (worn when it matters): it sees SCP-966.</summary>
    public bool HasNightVision => Carries(Kit.NightVision);

    float _kitScanCd;

    /// <summary>Gear it wants lying in sight nearby, or null. Throttled: a scan of the map's items at most every
    /// few thinks.</summary>
    ItemNode? FindKit(float range)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.FindKit");
        if ((_kitScanCd -= 1) > 0 || HasAllKit) return null;
        _kitScanCd = 4;
        ItemNode? best = null; float bd = range;
        var P = this.P;   // one engine call, not one per item
        foreach (var it in UsefulNear())
        {
            if (!IsInstanceValid(it) || it.Data.Picked || !WantsKit(it)) continue;
            var ip = it.At; float d = ip.DistanceTo(P);
            if (d < bd && it.Visible && Mathf.Abs(ip.Y - P.Y) < 3 && !FetchClaimed(it) && !FetchGaveUp(it) && LineOfSight(P + Vector3.Up * 1.5f, it.GlobalPosition + Vector3.Up * 0.2f)) { bd = d; best = it; }
        }
        return best;
    }

    /// <summary>A guard's gear run (DecideGuard): a body with gear it lacks, or gear on the floor. True while busy.</summary>
    bool GearUp()
    {
        if (OnStationJob) return false;   // at SCP-914 / SCP-030: the job first (DecideStation keeps it)
        if (_goal == Goal.Loot && _goalTimer > 0 && _lootBody != null) return true;
        if (_goal == Goal.Fetch && _fetch != null && IsInstanceValid(_fetch) && KitOf(_fetch.Data.TempName) != Kit.None) return true;
        if (HasAllKit) return false;
        if (FindLoot(10) is { } body)
        {
            _lootBody = body; SetGoal(Goal.Loot, 70 * 15);
            var bp = body.Body.GlobalPosition;
            if (!PlanTo(bp)) { _route.Clear(); _route.Add(bp); }
            if (PopLog) GD.Print($"[KIT] {Name} goes to search {body.Body.Name} for gear");
            return true;
        }
        if (FindKit(10) is { } kit)
        {
            SetGoal(Goal.Fetch); _fetch = kit; _routeGoal = kit.GlobalPosition;
            if (!PlanTo(kit.GlobalPosition)) { _route.Clear(); _route.Add(kit.GlobalPosition); }
            if (PopLog) GD.Print($"[KIT] {Name} goes for the {kit.Data.Name}");
            return true;
        }
        return false;
    }

    float _966Cd;

    /// <summary>An armed NPC carrying night vision fires at an SCP-966 it can see within 14 m (from Perceive, every
    /// 10 ticks). True if it fired.</summary>
    bool Shoot966(Vector3 eye)
    {
        if (Npc966.All.Count == 0 || Down || !HasGun) return false;
        if ((_966Cd -= 10) > 0) return false;
        var gun = Gun;
        if (gun == null || gun.Data.State <= 0 || !HasNightVision) return false;
        Npc966? best = null; float bd = 14;
        foreach (var s in Npc966.All)
        {
            if (!IsInstanceValid(s) || s.Dead) continue;
            float d = P.DistanceTo(s.GlobalPosition);
            if (d < bd && LineOfSight(eye, s.GlobalPosition + Vector3.Up * 0.3f)) { bd = d; best = s; }
        }
        if (best == null) return false;
        TurnTo(best.GlobalPosition, 2);
        _966Cd = 25;
        gun.Data.State--;
        Sfx.Play3D(this, System.Random.Shared.Next(2) == 0 ? "SFX\\General\\Gunshot.ogg" : "SFX\\General\\Gunshot2.ogg", 35);
        Noise(P, 30);
        if (System.Random.Shared.NextDouble() < Mathf.Clamp(0.85f - bd / 20f, 0.25f, 0.8f)) best.Shot(ScpcbD.World.Guns.RoundDamage());
        if (PopLog) GD.Print($"[SHOOT966] {Name} fires at SCP-966 {bd:0.0} m (hp {best.Hp:0})");
        return true;
    }
}
