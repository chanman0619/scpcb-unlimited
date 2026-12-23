using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>SCP-075 on SCP-054's trail (user 2026-12-22: "a water trail from the nymph draws the snail out of its dry
/// chamber"). Her water at its door wets the air in there: unpowered, it wakes within the minute; with the dehumidifiers
/// running it only creeps up. Out, it crawls from puddle to puddle after her, drinking them, through whatever doors are in
/// the way, and turns aside only for someone close. A packet of desiccant shaken over the puddle at its door dries it.</summary>
public sealed partial class Scp075
{
    Scp054? _s054;
    readonly HashSet<Vector3> _dryWells = new();   // water it couldn't get to
    Vector3? _water;
    float _drinkT, _waterStuck, _waterBest = float.MaxValue, _waterScan;
    bool _damp;

    public bool Asleep => _st == St.Boxed;
    /// <summary>Outside its front door, a little to the side.</summary>
    public Vector3 DoorStep => W(new Vector3(0.5f, 0, -1.5f));

    void TickDamp(float ft)
    {
        if (_st != St.Boxed) { _damp = false; return; }
        _s054 ??= A.Modules.OfType<Scp054>().FirstOrDefault();
        if (Engine.GetPhysicsFrames() % 40 == 0)
        {
            bool now = _s054?.WaterNear(DoorStep, 2.5f) == true;
            if (now && !_damp)
            {
                SayNear(DoorStep, "Water runs in under SCP-075's door. Somewhere inside, a hygrometer ticks upward.", 5);
                if (Log) GD.Print($"[075] SCP-054's water at the door (power {_power}, humidity {_humidity:0.00})");
            }
            _damp = now;
        }
        if (_damp) _humidity += ft * Creep * (_power ? 4 : 9);   // (against the units' -3: a slow net rise)
    }

    /// <summary>Where the trail leads next, or null. Something alive close by comes first.</summary>
    Vector3? Trail(float ft, bool preyClose)
    {
        _s054 ??= A.Modules.OfType<Scp054>().FirstOrDefault();
        if (_s054 == null || preyClose) { _water = null; return null; }
        if ((_waterScan -= ft) <= 0)
        {
            _waterScan = 20;
            var was = _water;
            _water = _s054.NextWater(_g, 160, _dryWells);
            if (_water != null && (was == null || was.Value.DistanceTo(_water.Value) > 0.5f))
            {
                _waterBest = float.MaxValue; _waterStuck = 0;
                if (was == null) SayNear(_g, "The snail's stalks swing round. It has found water, and it's following it.", 5);
                if (Log) GD.Print($"[075] on the trail: water {_water.Value.DistanceTo(_g):0.0} m off");
            }
        }
        if (_water is not { } w) return null;
        float d = new Vector2(w.X - _g.X, w.Z - _g.Z).Length();
        if (d < _waterBest - 0.3f) { _waterBest = d; _waterStuck = 0; }
        else if ((_waterStuck += ft) > 70 * 12) { _dryWells.Add(w); _water = null; _waterScan = 0; if (Log) GD.Print("[075] can't get to that water"); return null; }
        if (d > 0.7f || Mathf.Abs(w.Y - _g.Y) > 1.5f) { _drinkT = 0; return w; }
        // at it: it drinks (her at once: she comes apart at its touch)
        _waterStuck = 0;
        bool her = _s054.HerAt is { } h && h.DistanceTo(_g) < 1.4f;
        if (!her && (_drinkT += ft) < 70 * 3) return _g;
        _drinkT = 0;
        Sound("SFX\\General\\Hiss.ogg", L(_g), 6, 0.4f);
        if (_s054.Drunk(w)) { _dryHits = 0; _cool = 70 * 4; }   // full of her: as wet as it has ever been
        _water = null; _waterScan = 0;
        if (Log) GD.Print($"[075] drinks a puddle{(her ? " with SCP-054 in it" : "")}");
        return _g;
    }

    /// <summary>Desiccant over the water at its door.</summary>
    bool DryTheStep()
    {
        if (_s054 == null) return false;
        var p = Player.GlobalPosition;
        var near = _s054.NextWater(p, 2.2f, _dryWells);
        if (near is not { } w || w.DistanceTo(DoorStep) > 3 || w.DistanceTo(p) > 2.2f || _s054.HerAt is { } h && h.DistanceTo(w) < 1) return false;
        _s054.Drunk(w);
        return true;
    }

    bool TestTrail(string arg)
    {
        void Every(int secs, int n) { for (int i = 1; i <= n; i++) Root.GetTree().CreateTimer(secs * i).Timeout += () => { if (GodotObject.IsInstanceValid(Root)) GD.Print($"[cross] {Describe()} | 054 {_s054?.Describe()}"); }; }
        if (arg is not ("trail" or "damp" or "dampdry")) return false;
        _s054 ??= A.Modules.OfType<Scp054>().FirstOrDefault();
        if (_s054 == null) { GD.Print("[cross] no SCP-054 here"); return true; }
        _s054.Test("breach"); _s054.Tick(1);
        SetPower(arg != "trail", false);
        _s054.Test("door075");
        Player.Teleport(W(new Vector3(2.5f, 0.3f, -2.0f)));
        if (arg == "trail") { _humidity = 0.95f; Player.Teleport(W(new Vector3(0, 0.3f, -2.0f)) + new Vector3(0, 40, 0)); ScpcbD.Player.PlayerController.GodMode = true; }
        if (arg == "dampdry") Root.GetTree().CreateTimer(4).Timeout += () =>
        {
            _s054.Test("leave075"); Player.Teleport(DoorStep + new Vector3(0.6f, 0.3f, 0));
            var p = Item("Desiccant Pack", "desiccant075", PlayerLocal + Vector3.Up); Inv.PickItem(p);
            GD.Print($"[cross] desiccant on the step: {ThrowPack(p)} water left there {_s054.WaterNear(DoorStep, 2.5f)}");
        };
        Every(5, 16);
        return true;
    }
}
