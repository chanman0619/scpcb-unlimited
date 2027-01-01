using System.Collections.Generic;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>A body whose carried items the player can search (Inventory.LootBody): a human or an MTF unit.</summary>
public interface ILootable
{
    /// <summary>Everyone with a pack who's in the world now (kept by _EnterTree/_ExitTree: a save looked through all 300,000 nodes for them, half a second, 2026-12-31).</summary>
    static readonly HashSet<ILootable> InWorld = new();
    List<ItemNode> LootPack { get; }
    /// <summary>Down (dead or knocked out), so it can be searched.</summary>
    bool CanLoot { get; }
    Node3D Body { get; }
    /// <summary>Drops items on the floor around the body.</summary>
    void SpillItems(IEnumerable<ItemNode> items);
    /// <summary>Loading a save: the pack becomes the saved items, and the starting loadout is marked as given
    /// (without that a rebuilt guard or MTF unit made a new P90 and magazine on every load, user 2026-12-17).</summary>
    void RestorePack(IEnumerable<ItemNode> items);
}
