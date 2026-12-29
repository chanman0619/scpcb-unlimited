using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Items;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// A ballistic vest's pockets (user 2026-12-23): four more slots in a column left of the inventory while one is worn. They are
/// the last four of Slots, open only with a vest on. Taken off or dropped, the vest keeps what was in them (its own SecondInv,
/// as a wallet keeps its cards), and whoever puts it on next has it.
/// </summary>
public partial class Inventory
{
    public const int VestSlots = 4;
    public static bool IsVest(string temp) => temp is "vest" or "finevest" or "veryfinevest" or "armour143";   // (the bladewood armour is worn as one: user 2026-12-25)

    /// <summary>How many of Slots can be used now.</summary>
    public int OpenSlots => MaxItemAmount + (Player.WearingVest > 0 ? VestSlots : 0);

    /// <summary>The first free slot that can be used now, or -1. (Never look for a null in Slots: the vest's may be shut.)</summary>
    public int FreeSlot()
    {
        for (int i = 0; i < OpenSlots; i++) if (Slots[i] == null) return i;
        return -1;
    }

    /// <summary>The vest being worn, dropped on one of its own four slots (user 2026-12-25).</summary>
    public bool IntoItself(ItemNode item, int slot) => slot >= MaxItemAmount && IsVest(item.Data.TempName) && IsWorn(item);
    /// <summary>Why this can't go in that slot, or null: the vest itself, or a medical bag (user 2026-12-28), in one of the vest's.</summary>
    public string? NotInVest(ItemNode item, int slot) => slot < MaxItemAmount ? null
        : item.Data.TempName == "medbag" ? "The medical bag is too big for the vest's pockets."
        : IntoItself(item, slot) ? "You can't put the vest into its own pockets." : null;

    /// <summary>The vest comes off: what's in its slots stays in it.</summary>
    void StowVest(ItemNode vest)
    {
        if (vest.Data.InvSlots < VestSlots) { vest.Data.InvSlots = VestSlots; vest.Data.EnsureSlots(); }   // (one from an older save)
        for (int i = 0; i < VestSlots; i++)
        {
            if (Slots[MaxItemAmount + i] is not { } it) continue;
            if (it == vest) { Slots[MaxItemAmount + i] = null; continue; }
            int k = vest.Data.SecondInv[i] == null ? i : System.Array.IndexOf(vest.Data.SecondInv, null, 0, vest.Data.InvSlots);
            if (k < 0) continue;   // (VestCheck finds it another place)
            vest.Data.SecondInv[k] = it.Data; _stored[it.Data] = it;
            Slots[MaxItemAmount + i] = null;
            if (SelectedItem == it) SelectedItem = null;
        }
    }

    /// <summary>The vest goes on: what it held is in its slots.</summary>
    void UnstowVest(ItemNode vest)
    {
        for (int i = 0; i < vest.Data.InvSlots && i < VestSlots; i++)
        {
            if (vest.Data.SecondInv[i] is not { } d || NodeFor(d) is not { } n) continue;
            int k = Slots[MaxItemAmount + i] == null ? MaxItemAmount + i : FreeSlot();
            if (k < 0) continue;
            vest.Data.SecondInv[i] = null; _stored.Remove(d);
            PutInSlot(n, k);
        }
    }

    /// <summary>A vest that is gone for good (eaten, planted, burned) leaves what was in it on the floor here.</summary>
    void SpillVest(ItemNode vest)
    {
        if (System.Array.IndexOf(Slots, vest) >= 0 && IsWorn(vest)) { StowVest(vest); Player.WearingVest = 0; }
        var had = Contents(vest.Data).ToList(); if (had.Count == 0) return;
        System.Array.Clear(vest.Data.SecondInv);
        var at = Player.GlobalPosition / Units.BlitzToMeters;
        foreach (var d in had) _stored.Remove(d);
        MergeContents(new ItemInstance(), had, WorldItems, new Vector3(at.X, at.Y, -at.Z));
    }

    /// <summary>Nothing may stay in the vest's slots without a vest on, however it went (a load, a death, an SCP).</summary>
    void VestCheck()
    {
        if (ScpcbD.Game.GameRoot.NetPuppet) return;
        if (Player.WearingVest > 0)
        {
            // a worn vest in its own slots, or a medical bag (a save from before that was refused, one put on out of its slots, or
            // something else that gave it): back to the pockets, changing places with what's there if they're full
            for (int i = MaxItemAmount; i < Slots.Length; i++)
            {
                if (Slots[i] is not { } v || NotInVest(v, i) == null) continue;
                int to = System.Array.IndexOf(Slots, null, 0, MaxItemAmount); for (int k = MaxItemAmount - 1; to < 0 && k >= 0; k--) if (NotInVest(Slots[k]!, i) == null) to = k;
                if (to < 0) continue;
                (Slots[to], Slots[i]) = (v, Slots[to]);
            }
            return;
        }
        for (int i = MaxItemAmount; i < Slots.Length; i++)
        {
            if (Slots[i] is not { } it) continue;
            int free = FreeSlot();
            if (free >= 0) { Slots[i] = null; Slots[free] = it; } else DropItem(it);
        }
    }
}
