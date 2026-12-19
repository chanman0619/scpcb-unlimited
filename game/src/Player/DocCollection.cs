using System.Collections.Generic;
using System.Linq;
using ScpcbD.Core;
using ScpcbD.Sim.Items;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// The "Paper Trail" achievement (user 2026-12-19): every SCP document in this seed's facility collected in one run.
/// An SCP document ("Document SCP-...") counts once it has been in the player's hands: in a slot, or in anything carried
/// (a clipboard, the storage clipboard, a wallet). The facility's own SCP documents are the target, read fresh each check:
/// one an event hides until it happens isn't asked for until then, and one destroyed (914 Rough) stops being asked for.
/// Kept in the save (statics "DocsFound"); a new game starts empty.
/// </summary>
public static class DocCollection
{
    public static readonly HashSet<string> Found = new();
    /// <summary>The last count of SCP documents in the facility (for the storage clipboard's header).</summary>
    public static int Total { get; private set; }

    public static void Reset() { Found.Clear(); Total = 0; }

    public static string Save() => string.Join("\n", Found.OrderBy(n => n));
    public static void Load(string s) { Found.Clear(); foreach (var n in s.Split('\n')) if (n != "") Found.Add(n); }

    /// <summary>Notes what the player is carrying, and gives the achievement once every document in the facility is in.</summary>
    public static void Update(Inventory inv, List<ItemNode> world)
    {
        foreach (var s in inv.Slots) if (s != null) Note(s.Data, 0);
        var all = world.Where(n => StorageClip.IsScpDoc(n.Data) && !(n.Data.Hidden && !n.Data.Picked)).Select(n => n.Data.Name).ToHashSet();
        Total = all.Count;
        if (all.Count > 0 && all.IsSubsetOf(Found)) Achievements.Give(Achievements.PaperTrail);
    }

    static void Note(ItemInstance d, int depth)
    {
        if (StorageClip.IsScpDoc(d)) Found.Add(d.Name);
        if (depth > 2) return;
        for (int c = 0; c < d.InvSlots && c < d.SecondInv.Length; c++) if (d.SecondInv[c] is { } inner) Note(inner, depth + 1);
    }

    public static int FoundInFacility(List<ItemNode> world) => world.Where(n => StorageClip.IsScpDoc(n.Data)).Select(n => n.Data.Name).Distinct().Count(Found.Contains);
}
