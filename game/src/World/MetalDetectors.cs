using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// The walk-through metal detectors of the living quarters' checkpoints (user 2026-12-22: "metal detectors that detect if
/// the player has any metal items on them (this is purely cosmetic only)"): a player stepping through an arch turns its
/// lamps green with a beep, or red with a buzz when they carry metal. Nothing else comes of it. In co-op the host, who has
/// everyone's inventory, decides; its sound reaches the others as any sound does and lights the same arch there.
/// </summary>
public partial class MetalDetectors : Node
{
    public Facility Facility = null!;
    public PlayerController Player = null!;
    const string Clear = @"SFX\Interact\ScannerUse1.ogg", Alarm = @"SFX\Interact\ScannerUse2.ogg";
    const float LampSecs = 2.5f;

    sealed class Arch { public Node3D At = null!; public StandardMaterial3D Lamp = null!; public OmniLight3D Glow = null!; public float Left; public readonly Dictionary<PlayerController, float> Z = new(); }
    readonly List<Arch> _arches = new();
    static MetalDetectors? _me;
    /// <summary>Test: how often an arch passed someone, and how often it found metal.</summary>
    public static int Passes, Alarms;

    /// <summary>Items with a good piece of metal in them, by template (single "misc" items by name).</summary>
    static readonly HashSet<string> Metal = new()
    {
        "vest", "finevest", "veryfinevest", "firstaid", "finefirstaid", "scp148", "scp148ingot", "nav", "radio", "fineradio", "veryfineradio", "18vradio",
        "bat", "18vbat", "killbat", "scp513", "clipboard", ScpcbD.Player.StorageClip.Temp, "supernv", "nvgoggles", "finenvgoggles", "syringe", "finesyringe", "veryfinesyringe",
        "scp860", "key", "coin", "25ct", "scp427", Guns.P90, Guns.Mag, Guns.Bandolier,
        "scp004key", "scp005", "scp010remote", "scp010collar", "lamp017", "sealant015", "tranq027", "dart027", "uvlamp030", "wire030", "flame031", "scp034", "kit042",
        "medbag", "smartwallet", "spray059", "drive062", "drive062data", "drive062site", "drive079", "pen067", "scp068", "key068", "foam070", "tray070", "extinguisher",
        "key087", "lamp087", "clicker098", "spray097", "key095", "player092", "revolver093", ScpcbD.Annex.FlameGun.Gun, ScpcbD.Annex.FlameGun.Fuel,
    };
    static readonly HashSet<string> MetalNames = new() { "Electronical components", "Combination Padlock", "Magnesium Ribbon" };

    static bool IsMetal(ScpcbD.Sim.Items.ItemInstance? it)
    {
        if (it == null) return false;
        if (Metal.Contains(it.TempName) || MetalNames.Contains(it.Template.Name)) return true;
        for (int i = 0; i < it.InvSlots && i < it.SecondInv.Length; i++) if (IsMetal(it.SecondInv[i])) return true;   // coins in a wallet
        return false;
    }
    public static bool HasMetal(PlayerController p)
    {
        if (p.Inv == null) return false;
        foreach (var s in p.Inv.Slots) if (s != null && IsMetal(s.Data)) return true;
        return false;
    }

    public override void _Ready()
    {
        _me = this; Passes = Alarms = 0;
        foreach (var (r, node) in Facility.RoomNodes)
        {
            if (r.Template.Name != Checkpoints.Lqz) continue;
            foreach (int s in new[] { -1, 1 })
            {
                var a = new Arch { At = new Node3D { Name = "DetectorArch", Position = new Vector3(s * Checkpoints.ArchX, 0, 0) } };
                a.Lamp = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                node.AddChild(a.At);
                foreach (int e in new[] { -1, 1 })
                    a.At.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.7f, 0.07f, 0.02f) }, Position = new Vector3(0, 2.3f, e * 0.318f), MaterialOverride = a.Lamp, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                a.Glow = new OmniLight3D { Position = new Vector3(0, 1.9f, 0), OmniRange = 3f, LightEnergy = 0.9f, Visible = false };
                a.At.AddChild(a.Glow);
                Lamp(a, null);
                _arches.Add(a);
            }
        }
    }
    public override void _ExitTree() { if (_me == this) _me = null; }

    static void Lamp(Arch a, bool? metal)
    {
        var c = metal == null ? new Color(0.13f, 0.15f, 0.14f) : metal.Value ? new Color(1f, 0.12f, 0.08f) : new Color(0.2f, 1f, 0.3f);
        a.Lamp.AlbedoColor = c; a.Glow.LightColor = c; a.Glow.Visible = metal != null; a.Left = metal == null ? 0 : LampSecs;
    }

    /// <summary>A joiner heard the host's detector: the lamp that goes with it.</summary>
    public static void Heard(Vector3 pos, string path)
    {
        if (_me == null || path != Clear && path != Alarm) return;
        foreach (var a in _me._arches)
            if (a.At.IsInsideTree() && a.At.GlobalPosition.DistanceSquaredTo(pos) < 0.1f) { Passes++; if (path == Alarm) Alarms++; Lamp(a, path == Alarm); }
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (var a in _arches)
        {
            if (a.Left > 0 && (a.Left -= (float)delta) <= 0) Lamp(a, null);
            if (ScpcbD.Net.CoopNet.IsClient || !a.At.IsInsideTree()) continue;
            foreach (var p in Players.All)
            {
                if (!IsInstanceValid(p) || !p.IsInsideTree()) continue;
                var l = a.At.ToLocal(p.GlobalPosition);
                if (Mathf.Abs(l.Z) > 1.5f || Mathf.Abs(l.X) > Checkpoints.ArchW / 2 + 0.1f || Mathf.Abs(l.Y) > 2.5f) { a.Z.Remove(p); continue; }
                bool through = a.Z.TryGetValue(p, out float was) && was * l.Z <= 0 && was != 0;
                a.Z[p] = l.Z;
                if (!through) continue;
                bool metal = HasMetal(p);
                Passes++; if (metal) Alarms++;
                Lamp(a, metal);
                Sfx.Play3D(a.At, metal ? Alarm : Clear, 8f, 0.8f);
            }
        }
    }
}
