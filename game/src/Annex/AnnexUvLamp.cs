using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>The UV Lamp, as a torch (user 2026-12-27): held out it throws a violet beam, a click switches it off and on (the item's
/// State, 1 = off). Its beam shows SCP-153 for what it is; switched on and only carried, it's still light enough for SCP-030 and SCP-017.
/// Every machine draws the beams it knows of.</summary>
public static class AnnexUvLamp
{
    public const string Temp = "uvlamp030"; public const float Range = 9; const float Half = 25;
    static readonly Dictionary<ulong, SpotLight3D> _beams = new(); static readonly List<(Vector3 at, Vector3 dir)> _lit = new();

    /// <summary>Carried by them and switched on, wherever it is.</summary>
    public static bool Carried(PlayerController p) => p.Inv is { } inv && inv.Slots.Any(s => s?.Data.TempName == Temp && s.Data.State == 0);
    static bool InHand(PlayerController p) => Players.Usable(p, true) && p.Inv is { InvOpen: false, SelectedItem: { } s } && s.Data.TempName == Temp && s.Data.State == 0;

    public static void Tick(Annex a)
    {
        _lit.Clear(); AnnexWorld.UvAt = null; var seen = new HashSet<ulong>();
        foreach (var p in Players.All)
        {
            if (!Players.Usable(p, true)) continue; if (AnnexWorld.UvAt == null && Carried(p)) AnnexWorld.UvAt = p.GlobalPosition + Vector3.Up; if (!InHand(p)) continue;
            ulong id = p.GetInstanceId(); seen.Add(id); if (!_beams.TryGetValue(id, out var b) || !GodotObject.IsInstanceValid(b)) { b = new SpotLight3D { SpotRange = Range, SpotAngle = Half + 4, SpotAngleAttenuation = 0.7f, SpotAttenuation = 0.8f, LightEnergy = 4.5f, LightColor = new Color(0.48f, 0.24f, 1f) }; a.AddChild(b); _beams[id] = b; }
            b.Visible = true; b.GlobalTransform = p.Camera.GlobalTransform.TranslatedLocal(new Vector3(0.13f, -0.14f, -0.5f)); _lit.Add((p.Camera.GlobalPosition, -p.Camera.GlobalBasis.Z));
        }
        foreach (var (id, b) in _beams.ToList()) if (!GodotObject.IsInstanceValid(b)) _beams.Remove(id); else if (!seen.Contains(id)) b.Visible = false;
    }
    /// <summary>How much of a beam falls on a spot (0..1; walls aren't looked at).</summary>
    public static float On(Vector3 at) { float k = 0; foreach (var (c, d) in _lit) { var v = at - c; float l = v.Length(); if (l < Range && v.Dot(d) > l * Mathf.Cos(Mathf.DegToRad(Half))) k = Mathf.Max(k, 1 - l / Range); } return k; }
    public static void Click(ItemNode it, Node3D who) { it.Data.State = it.Data.State == 0 ? 1 : 0; Sfx.Play3D(who, AnnexMesh.AssetPath("tick155.wav"), 4, 0.9f); }
}
