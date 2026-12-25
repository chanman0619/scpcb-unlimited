using System.Collections.Generic;
using Godot;
using ScpcbD.Player;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// Patches of fire loose in the facility (SCP-058's stinger fluid, SCP-060-Alpha's trail, the burning log): each burns a
/// while, hurts whoever stands in it, and can be put out (a fire extinguisher, SCP-060's CO2 jets, water). SCP-060 asks
/// whether any reaches its wood. Global positions.
/// </summary>
public static class AnnexFires
{
    public sealed class Fire
    {
        public Vector3 At;
        public float R, Life;
        public CpuParticles3D Flames = null!, Soot = null!;
        public OmniLight3D Light = null!;
        public string Source = "";
        public bool Out;
    }

    public static readonly List<Fire> All = new();
    static float _hurtT;

    public static void Clear() => All.Clear();

    /// <summary>A fire of radius r for 'seconds', added under 'parent' (anything in the scene), at a global point.</summary>
    public static Fire Start(Node3D parent, Vector3 at, float r, float seconds, string source = "")
    {
        // one fire per spot: a new one on top of an old one just feeds it
        foreach (var f in All)
            if (!f.Out && f.At.DistanceTo(at) < Mathf.Max(f.R, r) * 0.8f) { f.Life = Mathf.Max(f.Life, 70 * seconds); f.R = Mathf.Max(f.R, r); return f; }
        var (fl, so) = AnnexFx.Fire(parent, Vector3.Zero, new Vector3(r * 0.7f, 0.05f, r * 0.7f), (int)(60 + r * 90), 0.8f + r);
        fl.GlobalPosition = at; so.GlobalPosition = at + Vector3.Up * (0.8f + r) * 0.6f;
        fl.Emitting = so.Emitting = true;
        var light = new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.2f), LightEnergy = 1.2f, OmniRange = 3 + r * 2 };
        parent.AddChild(light);
        light.GlobalPosition = at + Vector3.Up * 0.6f;
        var fire = new Fire { At = at, R = r, Life = 70 * seconds, Flames = fl, Soot = so, Light = light, Source = source };
        All.Add(fire);
        return fire;
    }

    /// <summary>Puts out every fire touching the sphere at 'at' (radius r). How many went out.</summary>
    public static int Douse(Vector3 at, float r)
    {
        int n = 0;
        foreach (var f in All) if (!f.Out && f.At.DistanceTo(at) < r + f.R) { Kill(f); n++; }
        return n;
    }

    public static Fire? Near(Vector3 at, float r)
    {
        foreach (var f in All) if (!f.Out && new Vector2(f.At.X - at.X, f.At.Z - at.Z).Length() < r + f.R && Mathf.Abs(f.At.Y - at.Y) < 2.5f) return f;
        return null;
    }

    static void Kill(Fire f)
    {
        f.Out = true;
        if (GodotObject.IsInstanceValid(f.Flames)) f.Flames.Emitting = false;
        if (GodotObject.IsInstanceValid(f.Soot)) f.Soot.Emitting = false;
        if (GodotObject.IsInstanceValid(f.Light)) f.Light.QueueFree();
        var tree = f.Flames.IsInsideTree() ? f.Flames.GetTree() : null;
        if (tree != null)
            tree.CreateTimer(4).Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(f.Flames)) f.Flames.QueueFree();
                if (GodotObject.IsInstanceValid(f.Soot)) f.Soot.QueueFree();
            };
    }

    public static void Tick(Annex a, float ft)
    {
        if (All.Count == 0) return;
        bool hurtTick = (_hurtT -= ft) <= 0;
        if (hurtTick) _hurtT = 35;
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var f = All[i];
            if (f.Out) { All.RemoveAt(i); continue; }
            if ((f.Life -= ft) <= 0) { Kill(f); All.RemoveAt(i); continue; }
            if (GodotObject.IsInstanceValid(f.Light)) f.Light.LightEnergy = 0.9f + Mathf.Sin(Time.GetTicksMsec() * 0.02f + i) * 0.25f;
            if (!hurtTick) continue;
            // a player standing in it: burns, and dies if they stay (each of them: a joined player could stand in fire; 2026-12-24)
            foreach (var p in ScpcbD.Player.Players.All.ToArray())
            {
            if (!ScpcbD.Player.Players.Usable(p, true)) continue;
            using var __f = ScpcbD.Player.Players.FocusOn(p);
            var pp = p.GlobalPosition;
            if ( new Vector2(pp.X - f.At.X, pp.Z - f.At.Z).Length() < f.R + 0.2f && Mathf.Abs(pp.Y - f.At.Y) < 2f)
            {
                p.Injuries += 0.35f;
                p.HurtBy(DeathKind.Burn, f.At);
                AnnexModule.Say("You're standing in fire!", 1.5f);
                if (p.Injuries > 4.5f) p.Kill("You burned to death.", DeathKind.Burn, f.At);
            }
            }
            foreach (var h in NpcHuman.All)
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(f.At) < f.R + 0.4f) h.Hurt(14);
        }
    }
}

/// <summary>Standing water the annex's SCPs can use or fear: SCP-054's puddles and fountain register here; SCP-060-Alpha
/// is put out by it. Cleared with the annex.</summary>
public static class AnnexWater
{
    public static readonly System.Collections.Generic.List<(Godot.Vector3 at, float r)> Spots = new();
    public static void Clear() => Spots.Clear();
    public static bool Near(Godot.Vector3 p, float extra = 0) =>
        Spots.Exists(s => new Godot.Vector2(s.at.X - p.X, s.at.Z - p.Z).Length() < s.r + extra && Godot.Mathf.Abs(s.at.Y - p.Y) < 1.5f);
}
