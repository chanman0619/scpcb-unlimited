using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>Events that bring in the simpler NPCs (SCP-372, SCP-066, ...).</summary>
public partial class EventSystem
{
    public T SpawnNpc<T>(Vector3 b, string name) where T : NpcBasic, new()
    {
        var n = new T { Name = name, Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable };
        GetParent().AddChild(n);
        n.PlaceAt(b);
        return n;
    }

    /// <summary>pj: SCP-372 is let out the first time the player steps into its old room.</summary>
    bool Pj(EventInstance e)
    {
        if (PlayerRoom != e.Room || PB.DistanceTo(RoomB(e)) >= 2.5f) return false;
        Sfx.Play2D(this, $"SFX\\SCP\\372\\Rustle{Rand(0, 2)}.ogg");
        SpawnNpc<Npc372>(Vector3.Zero, "SCP-372");
        return true;
    }

    /// <summary>room2cafeteria: SCP-066 starts out in the cafeteria; SCP-294 is the vending machine there.</summary>
    bool Room2Cafeteria(EventInstance e)
    {
        if (e.State == 0)
        {
            SpawnNpc<Npc066>(new Vector3(e.Room.X, 0.5f, e.Room.Z), "SCP-066");
            e.State = 1;
        }
        if (PlayerRoom == e.Room) Update294Machine(e);
        return false;
    }

    /// <summary>The room2cafeteria part of UpdateEvents: two quarters, then the keypad.</summary>
    void Update294Machine(EventInstance e)
    {
        var ui = Scp294Ui.Instance;
        if (ui == null || ui.Open && Player.IsLocal) return;
        var o0 = Obj(e, 0);
        if (PB.DistanceTo(o0) < 1.5f) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A294);
        if (PB.DistanceTo(o0) >= 1.5f || !InView(Units.FromBlitz(o0.X, o0.Y, o0.Z))) { ClickedThisTick(); return; }
        if (Interaction != null) Interaction.EventHand = RoomAnchor(e);
        if (!ClickedThisTick()) return;
        var tray = Obj(e, 1);
        // nothing still sitting in the tray
        bool Free()
        {
            foreach (var it in Facility.Items)
                if (!it.Data.Picked && Mathf.Abs(it.Data.X - tray.X) < 0.001f && Mathf.Abs(it.Data.Z - tray.Z) < 0.001f) return false;
            return true;
        }
        bool inserted = false;
        if (e.State2 < 2 && Inventory?.SelectedItem is { } sel && sel.Data.Template.TempName is "25ct" or "coin")
        {
            Inventory.RemoveItem(sel);
            Inventory.SelectedItem = null;
            e.State2 += 1;
            Sfx.Play2D(this, @"SFX\SCP\294\coin_drop.ogg");
            inserted = true;
        }
        if (e.State2 >= 2)
        {
            if (!Free()) return;
            ui.Tray = tray;
            ui.OnDispensed = () => e.State2 = 0;
            ui.ShowFor(() => e.State2 >= 2 && Free());
        }
        else if (e.State2 == 1 && !inserted) Messages.Show("You need to insert another Quarter in order to use this machine.", 70 * 5);
        else if (!inserted) Messages.Show("You need to insert two Quarters in order to use this machine.", 70 * 5);
    }

    /// <summary>1048a: an SCP-1048-A ear bear appears while you blink; get close and it shrieks, and ears grow over you.</summary>
    /// <summary>SCP-1048-A's shriek: how much reached uncovered ears, and how much there was (per event, while it plays).</summary>
    readonly System.Collections.Generic.Dictionary<EventInstance, (float heard, float total)> _shriek1048 = new();

    bool Event1048a(EventInstance e)
    {
        _eventProps.TryGetValue(e, out var p);
        // --1048now: the ear bear appears beside the player and starts its shriek (test)
        if (p == null && e.State == 0 && ScpcbD.Core.CmdArgs.All.Contains("--1048now") && PlayerRoom == e.Room)
        {
            p = MakeProp(@"GFX\npcs\scp-1048a.b3d", new Vector3(PB.X + 1, 0, PB.Z), 0.05f, -90, 0);
            if (p != null) { p.SetFrame(390); _eventProps[e] = p; e.State = 2; GD.Print($"1048now: shriek starts at physics frame {Engine.GetPhysicsFrames()}"); }
        }
        if (p == null)
        {
            if (e.State != 0) return true;
            if (PlayerRoom != e.Room && Player.BlinkTimer < -10 && new Vector2(PB.X - e.Room.X, PB.Z - e.Room.Z).Length() < 16)
            {
                p = MakeProp(@"GFX\npcs\scp-1048a.b3d", new Vector3(e.Room.X, 0, e.Room.Z), 0.05f, -90, Rnd(0, 360));
                if (p == null) return true;
                p.SetFrame(2);
                _eventProps[e] = p;
                e.State = 1;
            }
            return false;
        }
        e.State3 = 1;
        var b = B(p.Holder.GlobalPosition);
        switch ((int)e.State)
        {
            case 1:
                p.Animate2(2, 395, 1);
                if (PB.DistanceTo(b) < 2.5f) e.State = 2;
                break;
            case 2:
            {
                float prev = p.Frame;
                p.Animate2(2, 647, 1, false);
                if (prev <= 400 && p.Frame > 400) Sfx.Play2D(this, @"SFX\SCP\1048A\Shriek.ogg");
                float volume = Mathf.Max(1 - Mathf.Abs(prev - 600) / 100f, 0);
                // how much of the shriek got in: covering the ears counts through the whole shriek, not only on its last
                // frame (user 2026-12-19: holding H didn't protect from it - letting go a moment before frame 646 lost it all)
                if (prev > 400 && PlayerRoom == e.Room)
                {
                    var (heard, total) = _shriek1048.GetValueOrDefault(e);
                    float loud = Mathf.Max(volume, 0.05f);
                    _shriek1048[e] = (heard + (Player.EarsCovered ? 0 : loud), total + loud);
                }
                if (Player.EarsCovered) volume *= 0.15f;
                Drinks.BlurTimer = volume * 1000;
                Player.CameraShake = volume * 10;
                p.Pose(-90, YawTo(b, PB));
                if (prev > 646)
                {
                    var (heard, total) = _shriek1048.GetValueOrDefault(e);
                    _shriek1048.Remove(e);
                    // kept out: ears covered for at least three quarters of the shriek (weighted by how loud it was)
                    bool keptOut = Player.EarsCovered || (total > 0 && heard <= total * 0.25f);
                    if (ScpcbD.Core.CmdArgs.All.Contains("--1048now")) GD.Print($"1048now: shriek ends at physics frame {Engine.GetPhysicsFrames()}: heard {heard:0.0} of {total:0.0}, ears covered now {Player.EarsCovered} -> {(keptOut ? "kept out" : "grows")}");
                    // state 5, spent: the bear stays where it is, silent. It used to stay on 2 with the animation parked on its
                    // last frame, so this check ran again every tick: letting go of the ears afterwards (or walking back in
                    // after being outside for the shriek) started the growth (user 2026-12-19)
                    if (PlayerRoom == e.Room && keptOut) { e.State = 5; e.State3 = 70 * 30; Messages.Show("The shriek dies away. You kept it out.", 70 * 3); }
                    else if (PlayerRoom == e.Room)
                    {
                        e.State = 3;
                        Sfx.Play2D(this, @"SFX\SCP\1048A\Growth.ogg");
                        Messages.Show("Something is growing all around your body.", 70 * 3);
                    }
                    else { e.State = 5; e.State3 = 70 * 30; }
                }
                break;
            }
            case 3:
                e.State2 += 1;
                Drinks.BlurTimer = e.State2 * 2;
                if (e.State2 > 250 && e.State2 - 1 <= 250)
                    Messages.Show(Rand(1, 3) switch
                    {
                        1 => "Ears are growing all over your body.",
                        2 => "Ear-like organs are growing all over your body.",
                        _ => "Ears are growing all over your body. They are crawling on your skin.",
                    }, 70 * 3);
                else if (e.State2 > 600 && e.State2 - 1 <= 600)
                    Messages.Show(Rand(1, 4) switch
                    {
                        1 => "It is becoming difficult to breathe.",
                        2 => "You have excellent hearing now. Also, you are dying.",
                        3 => "The ears are growing inside your body.",
                        _ => "\"Can't... Breathe...\"",
                    }, 70 * 5);
                if (e.State2 > 70 * 15)
                {
                    Player.KillAs(DeathKind.Choke, null, "A dead body covered in ears was found in [REDACTED]. Subject was presumably attacked by an instance of SCP-1048-A and suffocated to death by the ears. Body was sent for autopsy.");
                    e.State = 4;
                    return true;
                }
                break;
        }
        if (PlayerRoom != e.Room && e.State3 > 0)
        {
            e.State3 += 1;
            if (e.State3 > 70 * 25) { p.Free(); _eventProps[e] = null; return true; }
        }
        return false;
    }

    readonly System.Collections.Generic.Dictionary<EventInstance, Npc008> _surgeons = new();

    /// <summary>medibay: the infected surgeon slumped by the beds gets up four seconds after the lights flicker.</summary>
    bool Medibay(EventInstance e)
    {
        _surgeons.TryGetValue(e, out var n);
        if (PlayerRoom == e.Room)
        {
            if (e.State == 0)
            {
                var o3 = Obj(e, 3);
                n = SpawnNpc<Npc008>(new Vector3(o3.X, 0.5f, o3.Z), "SCP-008-1");
                n.Yaw = e.Room.Angle - 90;
                _surgeons[e] = n;
                e.State = 1;
            }
            if (n != null && n.B.DistanceTo(PB) < 1.2f && e.State2 == 0)
            {
                Player.LightBlink = 12;
                Sfx.Play2D(this, @"SFX\General\LightSwitch.ogg");
                e.State2 = 1;
            }
        }
        if (e.State2 > 0 && e.State2 < 70 * 4) e.State2 += 1;
        else if (e.State2 >= 70 * 4 && n != null && n.State == 0) n.State = 2;
        return false;
    }

    /// <summary>room966 (with Main.bb's QuickLoad part): two SCP-966 instances are created half a second after you enter.</summary>
    bool Room966(EventInstance e)
    {
        if (e.State == 0) { if (PlayerRoom == e.Room) e.State = 1; return false; }
        if (e.State == 1)
        {
            e.State2 += 1;
            if (e.State2 > 30)
            {
                SpawnNpc<Npc966>(Obj(e, 0), "SCP-966");
                SpawnNpc<Npc966>(Obj(e, 2), "SCP-966");
                e.State = 2;
            }
            return false;
        }
        return true;
    }
}
