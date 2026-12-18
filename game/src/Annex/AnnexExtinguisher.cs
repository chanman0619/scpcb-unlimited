using System;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// The fire extinguisher (user 2026-12-13: "have a fps viewmodel and deal damage to scp-060"): held in first person
/// (AnnexHeldView), each click (or a use from the inventory) fires a burst of white powder from the horn. It puts out
/// fires in a cone ahead (AnnexFires) and tells anything listening (SCP-060-Alpha) where it went. Twelve bursts a bottle.
/// </summary>
public static class AnnexExtinguisher
{
    /// <summary>(origin, direction) of each burst, world space; cleared each game (Annex.ResetHooks).</summary>
    public static Action<Vector3, Vector3>? Sprayed;
    public const int Bursts = 12;
    const float Reach = 4.5f;

    public static void Spray(Annex a, Inventory inv, ItemNode item)
    {
        var cam = a.Player.Camera;
        var from = cam.GlobalPosition; var dir = -cam.GlobalBasis.Z;
        AnnexHeldView.Spray();
        var at = new Node3D();
        a.AddChild(at);
        at.GlobalPosition = from + dir;
        ScpcbD.World.Sfx.Play3D(at, "SFX\\General\\Hiss.ogg", 8, 0.9f);
        at.GetTree().CreateTimer(4).Timeout += at.QueueFree;
        int doused = 0;
        for (float d = 0.8f; d <= Reach; d += 0.9f) doused += AnnexFires.Douse(from + dir * d + Vector3.Down * 0.8f, 0.5f + d * 0.25f);
        Sprayed?.Invoke(from, dir);
        item.Data.State += 1;
        if (doused > 0) AnnexModule.Say("A burst of white. The fire goes out.", 2);
        if (item.Data.State >= Bursts) { inv.RemoveItem(item); AnnexModule.Say("The extinguisher coughs and runs dry.", 3); }
    }

    /// <summary>Is a world point inside the burst's cone?</summary>
    public static bool Hits(Vector3 from, Vector3 dir, Vector3 at, float reach = Reach)
    {
        var to = at - from;
        float d = to.Length();
        if (d < 1.3f) return true;   // close enough to be in the cloud whatever the angle (it has you by the throat)
        return d <= reach && to.Normalized().Dot(dir) > 0.9f;
    }
}
