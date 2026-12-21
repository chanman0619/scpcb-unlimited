using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;
namespace ScpcbD.Player;

/// <summary>
/// Co-op: a dead player's body keeps what they carried, as a dead NPC's does (user 2026-12-20: "dead players keep
/// their inventory like dead npcs do"), and the living can search it (Inventory.LootBody). What the searcher can't
/// carry stays in the pockets; a revived player has whatever is left.
/// </summary>
public sealed class PlayerBody : ScpcbD.World.Npcs.ILootable
{
    public readonly PlayerController P;
    public PlayerBody(PlayerController p) { P = p; }

    public List<ItemNode> LootPack => P.Inv?.Slots.Where(s => s != null && GodotObject.IsInstanceValid(s)).Select(s => s!).ToList() ?? new();
    public bool CanLoot => GodotObject.IsInstanceValid(P) && P.KillTimer < 0;
    public Node3D Body => P;
    public void SpillItems(IEnumerable<ItemNode> items) { }   // the rest stays in the pockets
    public void RestorePack(IEnumerable<ItemNode> items) { }

    /// <summary>After a search: the pockets keep only <paramref name="left"/>.</summary>
    public void Taken(List<ItemNode> left)
    {
        if (P.Inv is not { } inv) return;
        for (int i = 0; i < inv.Slots.Length; i++)
            if (inv.Slots[i] is { } it && !left.Contains(it)) inv.Slots[i] = null;
        if (inv.SelectedItem != null && !left.Contains(inv.SelectedItem)) inv.SelectedItem = null;
    }
}
