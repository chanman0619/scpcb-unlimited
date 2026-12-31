using System.Linq;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>SCP-966 in the hands of its event room (Annex/EventRooms/Ev966.cs): that says where it stands and what it does; seen by the
/// room's night vision camera, by anybody in goggles, and by everybody while there's powder on it.</summary>
public partial class Npc966
{
    internal bool Held;   // (internal: NpcSaves keeps every public field, and a loaded one stood where it was for good)
    /// <summary>How fast it's going (m/s), what it does (0 stands, 1 its long call, 2 slashes), and how much powder is on it.</summary>
    internal float HeldSpeed, HeldDust; internal int HeldAct; uint _layers = 1; StandardMaterial3D? _powder; bool _dusty;
    void HeldTick()
    {
        CurrSpeed = 0; DropSpeed = 0; Obj.Visible = true; Show(); float was = Frame;
        if (HeldAct == 2) { if (Frame is < 458 or > 517) SetFrame(458); Animate(458, 517, 0.42f); } else if (HeldSpeed > 0.05f) { Animate(580, 628, HeldSpeed * 0.42f); if (was < 604 && Frame >= 604 || was > Frame + 5) Sfx.Play3D(this, $"SFX\\Step\\SCP\\StepSCP{Rand(1, 4)}.ogg", 8, Rnd(0.6f, 0.8f)); } else if (HeldAct == 1) Animate(214, 257, 0.25f, false); else Animate(2, 214, 0.3f);
    }
    /// <summary>Its own voice, as in CB: the long echoing call, or the clicking one.</summary>
    internal void Call(bool loud, float range) => Sfx.Play3D(this, $"SFX\\SCP\\966\\{(loud ? "Echo" : "Idle")}{Rand(1, 3)}.ogg", range);
    public uint HeldLayers => _layers;
    public void HeldFace(Vector3 at, float smooth) => Yaw = CurveAngle(YawTo(B, new Vector3(at.X / K, at.Y / K, -at.Z / K)), Yaw, smooth);
    /// <summary>A joined player's machine: whether the room has this one, and the powder on it.</summary>
    public void HeldSeen(bool held, float dust) { if (held) { Held = true; HeldDust = dust; Obj.Visible = true; Show(); } else if (Held) { Held = false; HeldDust = 0; ShowPlain(); Obj.Visible = Player.WearingNightVision > 0; } }
    /// <summary>Which cameras it's there for: all of them, or only those that see in the dark (every machine for itself).</summary>
    public void Show()
    {
        uint on = HeldDust > 0.02f || Player.WearingNightVision > 0 ? 1u : ScpcbD.Annex.AnnexMirror.ReflectionLayer; bool dusty = HeldDust > 0.02f; if (on == _layers && dusty == _dusty && !dusty) return; _layers = on; _dusty = dusty; Player.Camera.CullMask &= ~ScpcbD.Annex.AnnexMirror.ReflectionLayer;
        _powder ??= new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.86f, 0.82f, 0), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1 }; _powder.AlbedoColor = _powder.AlbedoColor with { A = 0.85f * Mathf.Min(1, HeldDust) };
        foreach (var g in Obj.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>().Concat(Obj is GeometryInstance3D o ? new[] { o } : System.Array.Empty<GeometryInstance3D>())) { g.Layers = on; g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; g.MaterialOverlay = dusty ? _powder : on == 1 ? null : _heat ??= new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.85f, 0.8f, 0.24f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }; }   // (bright to the camera)
    }
    static StandardMaterial3D? _heat;
    public void LetGo(Vector3 to) { Held = false; HeldDust = 0; HeldAct = 0; HeldSpeed = 0; _layers = 0; ShowPlain(); GlobalPosition = to; State = 0; State3 = 0; SetFrame(15); }
    void ShowPlain() { foreach (var g in Obj.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>()) { g.Layers = 1; g.MaterialOverlay = null; } _layers = 1; _dusty = false; }
}
