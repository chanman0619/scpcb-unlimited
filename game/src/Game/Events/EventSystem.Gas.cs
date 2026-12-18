using ScpcbD.Player;
using Godot;
using System.Collections.Generic;
using ScpcbD.Sim.Map;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game.Events;

/// <summary>
/// CB's ceiling gas vents (CreateEmitter type 0 + UpdateEmitters): the lockroom's two decontamination
/// vents hiss smoke whenever the player is in or near the room. Standing under one (within 0.8 across)
/// without a gas mask or hazmat suit is CB's InSmoke: the eyes sting (EyeIrritation +4 a tick, which the
/// blink code turns into fast blinking), past 6 s the view blurs, the player coughs, and at 24 s they
/// suffocate. Never ported before (user report 2026-12-09: "there is no gas in the chamber").
/// </summary>
public partial class EventSystem
{
    sealed class GasVent { public RoomInstance Room = null!; public Vector3 B; public CpuParticles3D? Fx; public AudioStreamPlayer3D? Hiss; public Node3D? At; }
    readonly List<GasVent> _vents = new();
    bool _ventsBuilt;
    AudioStreamPlayer? _cough;
    ulong _gasTestAt;

    void UpdateGasVents()
    {
        if (!_ventsBuilt)
        {
            _ventsBuilt = true;
            foreach (var r in Facility.Layout.Rooms)
                if (r.Template.Name == "lockroom")
                    foreach (int i in new[] { 10, 11 })
                        if (r.Objects.TryGetValue(i, out var o)) _vents.Add(new GasVent { Room = r, B = new Vector3(o.X, o.Y, o.Z) });
        }
        if (_vents.Count == 0 || Player == null) return;
        // --gastest: stand under the first vent and log what the gas does
        if (System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--gastest") && !ScpcbD.Game.GameRoot.GasReloaded)
        {
            ulong f = Engine.GetPhysicsFrames();
            if (_gasTestAt == 0) { _gasTestAt = f; var v0 = _vents[0]; Player.Teleport(Units.FromBlitz(v0.B.X + 0.2f, 0.3f, v0.B.Z), 0); if (System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--gasfar")) Player.Teleport(Units.FromBlitz(v0.B.X - 1.6f, 0.3f, v0.B.Z), -Mathf.Pi / 2); }
            if ((f - _gasTestAt) % 140 == 0) GD.Print($"gastest t={(f - _gasTestAt) / 70}s irritation {Player.EyeIrritation:0} blur {ScpcbD.Game.BlurFx.BlurVolume:0.00} dead {Player.KillTimer < 0} msg {Player.DeathMsg}");
        }
        bool inSmoke = false;
        var cam = Player.GetViewport()?.GetCamera3D();
        var cb = cam != null ? cam.GlobalPosition / K : PB;
        if (cam != null) cb = new Vector3(cb.X, cb.Y, -cb.Z);
        foreach (var v in _vents)
        {
            bool active = PlayerRoom == v.Room || Dist(v.Room) < 8;
            if (active && v.Fx == null)
            {
                // speed 0.05, SizeChange 0.007, RandAngle 20, straight down (TurnEntity 90 pitch)
                v.Fx = Smoke.Emit(this, v.B, new Vector3(0, -1, 0), 0.05f, 0.007f, 20);
                v.At = new Node3D { Position = Units.FromBlitz(v.B.X, v.B.Y, v.B.Z) };
                AddChild(v.At);
            }
            if (v.Fx != null) v.Fx.Emitting = active;
            LoopAt(ref v.Hiss, v.At, "SFX\\General\\Hiss.ogg", 6, active ? 1 : 0);
            if (!active || inSmoke || Player.WearingGasMask != 0 || Player.WearingHazmat != 0) continue;
            if (new Vector2(cb.X - v.B.X, cb.Z - v.B.Z).Length() < 0.8f && Mathf.Abs(cb.Y - v.B.Y) < 5) inSmoke = true;
        }
        if (!inSmoke || Player.KillTimer < 0) return;
        const float fps = 1; // events run once per 70 Hz tick
        if (Player.EyeIrritation > 70 * 6) ScpcbD.Game.BlurFx.BlurVolume = Mathf.Max(ScpcbD.Game.BlurFx.BlurVolume, (Player.EyeIrritation - 70 * 6) / (70f * 24));
        if (Player.EyeIrritation > 70 * 24)
        {
            Player.KillAs(DeathKind.Choke, null, "Subject D-9341 found dead in [DATA REDACTED]. Cause of death: Suffocation due to decontamination gas.");
            return;
        }
        if (Rand(150) == 1 && (_cough == null || !_cough.Playing))
            _cough = Sfx.Play2D(this, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg");
        Player.EyeIrritation += fps * 4;
    }
}
