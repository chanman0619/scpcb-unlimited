using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Player;

/// <summary>
/// The player's unarmed combat (user design, 2026-11-29): with empty hands and nothing to use under
/// the crosshair, a click throws a punch (damage, costs stamina) and holding the button for a
/// moment then releasing shoves (knockback, more stamina). Hits the human in front within reach.
/// Guards see the player hitting anyone as hostile.
/// </summary>
public partial class Melee : Node
{
    public PlayerController Player = null!;
    public Interaction Interaction = null!;
    public Inventory Inventory = null!;

    const float Reach = 1.6f;      // metres from the camera
    const int ShoveHold = 25;      // ticks held to shove
    static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;
    bool _held, _armed;
    int _holdTicks, _cooldown;

    bool CanSwing => Player.KillTimer >= 0 && !Inventory.InvOpen && Inventory.SelectedItem == null && Interaction.ClosestDoor == null
                 && Interaction.ClosestLever == null && Interaction.Grabbed == null && Inventory.ClosestItem == null && Inventory.ClosestBody == null
                 && Interaction.EventHand == null && Interaction.ScreenHand == null && (!Player.IsLocal || Input.MouseMode == Input.MouseModeEnum.Captured);

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Melee");
        using var __focus = Players.FocusOn(Player.IsLocal ? null : Player);
        if (Player.IsLocal && ScpcbD.Game.GameRoot.NetPuppet) return;   // co-op client: the host swings for us
        if (_cooldown > 0) _cooldown--;
        // (the guards' hostility, detention and orders run down in each player's own tick now: PlayerController.GuardTimers)
        if (Log && Engine.GetPhysicsFrames() % 140 == 0)
            foreach (var h in NpcHuman.All)
                if (h.Autonomous && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 60)
                    GD.Print($"pop {h.Name}: {h.BrainState} d{h.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} player hostile {NpcHuman.PlayerHostile:0} detained {NpcHuman.PlayerDetainedTimer:0}");
        bool down = Player.IsLocal ? Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured : Player.Cmd.UseHeld;
        // a swing only ever goes at a person: the press must start with nothing else under the hand
        // (a button, lever, clickable object, item) and a person in reach in front, and still have
        // one there on release. Clicking anything else never throws a punch.
        if (down && !_held) { _held = true; _holdTicks = 0; _armed = CanSwing && (Target() != null || Creature() != null); }
        else if (down) { _holdTicks++; if (!CanSwing) _armed = false; }
        else if (_held)
        {
            _held = false;
            if (_armed && _cooldown <= 0 && CanSwing && Target() is { } who) Swing(who, _holdTicks >= ShoveHold);
            else if (_armed && _cooldown <= 0 && CanSwing && Creature() is { } c) SwingAt(c, _holdTicks >= ShoveHold);
            else if (!_armed && _cooldown <= 0 && CanSwing && ImmuneAhead() is { } num) ScpcbD.World.ScpAttack.Attempt(num);
            _armed = false;
        }
    }

    void Swing(NpcHuman best, bool shove)
    {
        float cost = shove ? 20 : 10;
        if (Player.Stamina < cost * 0.5f) { Messages.Show("You're too exhausted to fight.", 70 * 2); return; }
        Player.Stamina = Mathf.Max(0, Player.Stamina - cost * Player.StaminaUse);
        _cooldown = shove ? 60 : 35;
        Player.CameraShake = Mathf.Max(Player.CameraShake, shove ? 2.5f : 1.5f);
        Sfx.Play2D(Player, "SFX\\General\\Slash" + (1 + System.Random.Shared.Next(2)) + ".ogg", 0.35f);
        NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec();
        NpcHuman.Noise(best.GlobalPosition, 10);
        best.TakeHit(null, shove, Player.GlobalPosition); if (Player.Might > 0 && GodotObject.IsInstanceValid(best) && !best.IsDead) best.Hurt(Player.Might, false);
    }

    /// <summary>A punch or shove at an attackable creature (IMeleeable): same cost and feel as at a person.</summary>
    void SwingAt(ScpcbD.World.IMeleeable c, bool shove)
    {
        float cost = shove ? 20 : 10;
        if (Player.Stamina < cost * 0.5f) { Messages.Show("You're too exhausted to fight.", 70 * 2); return; }
        Player.Stamina = Mathf.Max(0, Player.Stamina - cost * Player.StaminaUse);
        _cooldown = shove ? 60 : 35;
        Player.CameraShake = Mathf.Max(Player.CameraShake, shove ? 2.5f : 1.5f);
        Sfx.Play2D(Player, "SFX\\General\\Slash" + (1 + System.Random.Shared.Next(2)) + ".ogg", 0.35f);
        NpcHuman.Noise(c.Body.GlobalPosition, 10);
        c.Punched(shove, Player.GlobalPosition);
    }

    /// <summary>The attackable creature in reach in front of the camera, or null (only when no person is).</summary>
    ScpcbD.World.IMeleeable? Creature()
    {
        if (Target() != null) return null;
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        ScpcbD.World.IMeleeable? best = null; float bestScore = 0;
        foreach (var c in ScpcbD.World.IMeleeable.All)
        {
            if (!c.Alive || !IsInstanceValid(c.Body) || !ScpcbD.World.ScpAttack.Allows(c.ScpNumber)) continue;
            var chest = c.Body.GlobalPosition + Vector3.Up * c.ChestHeight;
            var to = chest - cam.GlobalPosition;
            float d = to.Length();
            if (d > Reach + 0.6f) continue;   // a little further: they're down by your knees
            float dot = to.Normalized().Dot(fwd);
            if (dot < 0.75f) continue;
            var hit = cam.GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(cam.GlobalPosition, chest, 1 | DoorNode.DoorLayer));
            if (hit.Count > 0) continue;
            float score = dot - d * 0.2f;
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    /// <summary>An SCP the player may not hurt, square in front within reach (a swing at it does nothing, but SCP-053 and
    /// SCP-056 notice the attempt): its number, or null.</summary>
    string? ImmuneAhead()
    {
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        foreach (var h in NpcHuman.All)
        {
            if (!IsInstanceValid(h) || h.IsDead || !ScpcbD.World.ScpAttack.Immune(h)) continue;
            var to = h.GlobalPosition + Vector3.Up * 0.6f - cam.GlobalPosition;
            if (to.Length() < Reach + 0.3f && to.Normalized().Dot(fwd) > 0.8f) return ScpcbD.World.ScpAttack.NumberOf(h);
        }
        foreach (var c in ScpcbD.World.IMeleeable.All)
        {
            if (!c.Alive || !IsInstanceValid(c.Body) || ScpcbD.World.ScpAttack.Allows(c.ScpNumber)) continue;
            var to = c.Body.GlobalPosition + Vector3.Up * c.ChestHeight - cam.GlobalPosition;
            if (to.Length() < Reach + 0.5f && to.Normalized().Dot(fwd) > 0.8f) return c.ScpNumber;
        }
        return null;
    }

    /// <summary>The person in reach in front of the camera (nothing in between), or null.</summary>
    NpcHuman? Target()
    {
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        NpcHuman? best = null; float bestScore = 0;
        foreach (var h in NpcHuman.All)
        {
            if (!IsInstanceValid(h) || h.IsDead || ScpcbD.World.ScpAttack.Immune(h)) continue; // SCPs can't be attacked (user rule)
            // someone knocked out on the floor can still be hit (at 0 health they die: NpcHuman.KnockoutAt)
            var chest = h.GlobalPosition + Vector3.Up * (h.KnockedOut > 0 ? 0.05f : 0.6f);
            var to = chest - cam.GlobalPosition;
            float d = to.Length();
            if (d > Reach + 0.4f) continue;
            float dot = to.Normalized().Dot(fwd);
            if (dot < (h.KnockedOut > 0 ? 0.8f : 0.7f)) continue;
            var hit = cam.GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(cam.GlobalPosition, chest, 1 | DoorNode.DoorLayer));
            if (hit.Count > 0) continue;
            float score = dot - d * 0.2f;
            if (score > bestScore) { bestScore = score; best = h; }
        }
        return best;
    }
}
