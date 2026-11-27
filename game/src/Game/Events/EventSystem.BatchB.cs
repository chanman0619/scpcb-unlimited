using Godot;
using ScpcbD.Core;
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
        if (ui == null || ui.Open) return;
        var o0 = Obj(e, 0);
        if (PB.DistanceTo(o0) >= 1.5f || !InView(Units.FromBlitz(o0.X, o0.Y, o0.Z))) { ClickedThisTick(); return; }
        if (Interaction != null) Interaction.EventHand = RoomAnchor(e);
        if (!ClickedThisTick()) return;
        var tray = Obj(e, 1);
        // nothing still sitting in the tray
        bool free = true;
        foreach (var it in Facility.Items)
            if (!it.Data.Picked && Mathf.Abs(it.Data.X - tray.X) < 0.001f && Mathf.Abs(it.Data.Z - tray.Z) < 0.001f) { free = false; break; }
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
            if (!free) return;
            ui.Tray = tray;
            ui.OnDispensed = () => e.State2 = 0;
            ui.Show294();
        }
        else if (e.State2 == 1 && !inserted) Messages.Show("You need to insert another Quarter in order to use this machine.", 70 * 5);
        else if (!inserted) Messages.Show("You need to insert two Quarters in order to use this machine.", 70 * 5);
    }
}
