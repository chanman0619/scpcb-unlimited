using ScpcbD.Player;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// SCP-008 changes agreed in the SCP review (docs/scp-registry.md, 2026-11-27), on top of CB's port:
///  1. dementia past 60% infection: garbled inventory names, half-second SCP-008-1 phantoms at the
///     edge of vision, brief drifts in movement;
///  2. gunfire can't kill SCP-008-1 (nothing in CB shoots it; its HP is never lowered);
///  3. Protocol G2: standing unsuited at the open canister starts a countdown, the PA explains,
///     and the room's vents fire unless the lid is shut or you leave;
///  4. SCP-006 cures it (the annex's cure-all clears Infect);
///  5. an SCP-008-1 that reaches a guard, Class-D or MTF soldier infects them; they turn into a
///     new SCP-008-1 a little later, so the outbreak spreads.
/// </summary>
public partial class EventSystem
{
    // ---------------------------------------------------------------- 1. dementia

    float _driftTimer;
    Vector3 _driftDir;
    Node3D? _phantom;
    float _phantomTimer;
    static readonly System.Random Garble = new();

    void Dementia008()
    {
        var p = Player;
        bool on = p.Infect > 60 && p.Infect < 100 && p.KillTimer >= 0;
        ScpcbD.Player.Inventory.NameFilter = on ? GarbleName : null;
        if (!on) { if (_phantom != null) _phantom.Visible = false; return; }
        float sev = Mathf.Clamp((p.Infect - 60) / 35f, 0, 1);
        // movement drift
        if (_driftTimer > 0)
        {
            _driftTimer -= 1;
            p.GlobalPosition += _driftDir * 0.006f * K * (0.5f + sev);
        }
        else if (Rand(1, (int)Mathf.Lerp(900, 300, sev)) == 1)
        {
            _driftTimer = Rand(40, 90);
            float a = Mathf.DegToRad(p.YawDeg + (Rand(0, 1) == 0 ? 90 : -90));
            _driftDir = new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a));
        }
        // phantoms at the edge of vision
        if (_phantomTimer > 0)
        {
            _phantomTimer -= 1;
            if (_phantomTimer <= 0 && _phantom != null) _phantom.Visible = false;
        }
        else if (Rand(1, (int)Mathf.Lerp(1400, 500, sev)) == 1)
        {
            if (_phantom == null)
            {
                _phantom = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\npcs\\zombiesurgeon.b3d")) ?? new Node3D();
                _phantom.Scale = Vector3.One * 0.0105f * K;
                AddChild(_phantom);
            }
            float side = Rand(0, 1) == 0 ? 1 : -1;
            float a = Mathf.DegToRad(p.YawDeg + side * Rnd(48, 62));
            var dir = new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a));
            _phantom.GlobalPosition = p.GlobalPosition + dir * Rnd(3.5f, 6f) * K * 0.5f + Vector3.Down * 0.3f * K;
            _phantom.LookAt(p.GlobalPosition with { Y = _phantom.GlobalPosition.Y }, Vector3.Up);
            _phantom.RotateY(Mathf.Pi);
            _phantom.Visible = true;
            _phantomTimer = 35;
            if (Rand(1, 3) == 1) Sfx.Play2D(this, $"SFX\\SCP\\008\\Voices{Rand(0, 6)}.ogg", 0.35f);
        }
    }

    static string GarbleName(string name)
    {
        // stable per name for a few seconds, then a different corruption
        int seed = name.GetHashCode() ^ (int)(Time.GetTicksMsec() / 4000);
        var r = new System.Random(seed);
        var c = name.ToCharArray();
        for (int i = 0; i < c.Length; i++)
            if (char.IsLetter(c[i]) && r.Next(100) < 35) c[i] = "aeiouxkrthm#?"[r.Next(13)];
        return new string(c);
    }

    // ---------------------------------------------------------------- 3. Protocol G2

    OmniLight3D? _g2Fire;
    float _g2Countdown = -1;
    int _g2LastSay = -1;
    AudioStreamPlayer3D? _g2Roar;

    /// <summary>Runs from Scp008 while its state is 1 (the canister open, the alarm going).</summary>
    void ProtocolG2(EventInstance e, bool nearCanister, bool lidShut)
    {
        if (lidShut || PlayerRoom != e.Room)
        {
            if (_g2Countdown > 0 && lidShut) Messages.Show("PA: \"Protocol G2 aborted. Containment of SCP-008 restored.\"", 70 * 6);
            if (lidShut || PlayerRoom != e.Room) { _g2Countdown = _g2Countdown > 0 && !lidShut ? _g2Countdown : -1; }
            if (_g2Fire != null) _g2Fire.Visible = false;
            _g2Roar?.Stop();
            return;
        }
        if (_g2Countdown < 0 && nearCanister && Player.WearingHazmat == 0)
        {
            _g2Countdown = 70 * 30;
            _g2LastSay = -1;
            Messages.Show("PA: \"Unprotected personnel detected at SCP-008. Initiating Protocol G2: chamber incineration in thirty seconds. Evacuate or seal the canister.\"", 70 * 8);
            Sfx.Play2D(this, "SFX\\Alarm\\Alarm3.ogg", 0.8f);
        }
        if (_g2Countdown < 0) return;
        _g2Countdown -= 1;
        int secs = Mathf.CeilToInt(_g2Countdown / 70f);
        if (secs != _g2LastSay && secs > 0 && (secs <= 5 || secs % 10 == 0))
        {
            _g2LastSay = secs;
            Messages.Show($"PA: \"Incineration in {secs}.\"", 70 * 2);
            Sfx.Play2D(this, "SFX\\Character\\MTF\\Beep.ogg", 0.6f);
        }
        if (_g2Countdown <= 0)
        {
            if (_g2Fire == null)
            {
                _g2Fire = new OmniLight3D { LightColor = new Color(1f, 0.45f, 0.1f), OmniRange = 9 * K, LightEnergy = 6 };
                AddChild(_g2Fire);
            }
            _g2Fire.GlobalPosition = Units.FromBlitz(e.Room.X, e.Room.Y + 1.2f, e.Room.Z);
            _g2Fire.Visible = true;
            _g2Fire.LightEnergy = 4 + Rnd(0, 4);
            if (!IsInstanceValid(_g2Roar) || !_g2Roar!.Playing) _g2Roar = Sfx.Play3D(_container008 ?? (Node3D)this, "SFX\\Room\\TunnelBurst.ogg", 20);
            Player.CameraShake = 2;
            if (_g2Countdown < -70 && Player.KillTimer >= 0)
                Player.KillAs(DeathKind.Burn, null, "Subject D-9341 was found in SCP-008's containment chamber following a Protocol G2 incineration. Remains were identified by dental records. The canister was resealed by remote.");
        }
    }

    // ---------------------------------------------------------------- 5. the outbreak spreads

    readonly Dictionary<Node3D, float> _turning = new();
    int _outbreakScan;
    List<Npc008> _scp008s = new();
    List<Node3D> _outbreakVictims = new();

    void Outbreak008()
    {
        if (Npc008.All.Count == 0 && _turning.Count == 0) return;
        if (++_outbreakScan % 30 == 1)
        {
            _scp008s = Npc008.All.Where(n => IsInstanceValid(n) && !n.IsDead).ToList();
            _outbreakVictims = NpcHuman.All.Where(n => IsInstanceValid(n) && !n.IsDead).Cast<Node3D>()
                .Concat(NpcMtf.All.Where(n => IsInstanceValid(n) && !n.IsDead)).ToList();
        }
        foreach (var z in _scp008s)
        {
            if (!IsInstanceValid(z) || z.IsDead || z.State != 2) { if (IsInstanceValid(z)) z.NpcTarget = null; continue; }
            // the nearest uninfected person it can reach
            Node3D? best = null; float bd = 8f;
            foreach (var v in _outbreakVictims)
            {
                if (!IsInstanceValid(v) || _turning.ContainsKey(v)) continue;
                float d = B(v.GlobalPosition).DistanceTo(z.B);
                if (d < bd) { bd = d; best = v; }
            }
            z.NpcTarget = best;
            if (best != null && bd < 0.9f)
            {
                _turning[best] = 70 * Rnd(18, 30);
                Sfx.Play3D(best, $"SFX\\Character\\D9341\\Damage{Rand(6, 9)}.ogg", 10);
                if (best is NpcMtf) Sfx.Play3D(best, $"SFX\\Character\\MTF\\Random{Rand(1, 7)}.ogg", 12);
                z.NpcTarget = null;
            }
        }
        // the infected turn
        foreach (var (v, t) in _turning.ToList())
        {
            if (!IsInstanceValid(v)) { _turning.Remove(v); continue; }
            float left = t - 1;
            _turning[v] = left;
            if (left > 0) continue;
            _turning.Remove(v);
            var at = B(v.GlobalPosition);
            if (v is NpcHuman h) { h.IsDead = true; h.Visible = false; h.CollisionLayer = 0; h.ProcessMode = ProcessModeEnum.Disabled; }
            else if (v is NpcMtf m) { m.IsDead = true; m.Visible = false; m.CollisionLayer = 0; m.ProcessMode = ProcessModeEnum.Disabled; }
            var n = SpawnNpc<Npc008>(at + new Vector3(0, 0.3f, 0), "SCP-008-1");
            n.State = 1;
            Sfx.Play3D(n, $"SFX\\SCP\\008\\Voices{Rand(0, 6)}.ogg", 12);
            _outbreakScan = 0;
        }
    }
}
