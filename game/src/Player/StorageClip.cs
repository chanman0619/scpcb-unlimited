using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Sim.Items;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// The Storage Clipboard (user 2026-12-19): SCP-914 on Fine with a clipboard, or Ariel given two clipboards, makes one.
/// It files one copy of every document, badge, ticket, keycard and playing card (by name, up to 400) instead of a clipboard's ten slots; used in the inventory it
/// opens as a binder (AnnexUi.ShowBinder): the mouse wheel moves between documents, the page corners turn their pages.
/// </summary>
public static class StorageClip
{
    public const string Temp = "storageclip", Name = "Storage Clipboard";

    /// <summary>Paper documents: CB's papers (and their blood-stained copies) and the annex rooms' documents.</summary>
    public static bool IsDoc(ItemInstance d) => d.TempName is "paper" or "oldpaper" or "adoc";

    /// <summary>An SCP's own document ("Document SCP-079", "Document SCP-002"): what the every-document achievement counts.</summary>
    public static bool IsScpDoc(ItemInstance d) => IsDoc(d) && d.Name.StartsWith("Document SCP-");

    /// <summary>What it files (user 2026-12-19: everything a clipboard takes, one of each): every document, badges,
    /// tickets, keycards and playing cards.</summary>
    public static bool Accepts(ItemInstance d) => IsDoc(d) || d.TempName is "badge" or "ticket"
        || (d.TempName.Length == 4 && d.TempName.StartsWith("key") && char.IsDigit(d.TempName[3]))
        || d.Template.Name is "Playing Card" or "Mastercard";

    public static bool Holds(ItemInstance box, string name) => StorageClipDocs(box).Any(d => d.Name == name);

    public static int FreeSlot(ItemInstance box)
    {
        box.EnsureSlots();
        for (int c = 0; c < box.InvSlots; c++) if (box.SecondInv[c] == null) return c;
        return -1;
    }

    public static int Count(ItemInstance box) => StorageClipDocs(box).Count();

    static IEnumerable<ItemInstance> StorageClipDocs(ItemInstance box)
    {
        for (int c = 0; c < box.InvSlots && c < box.SecondInv.Length; c++) if (box.SecondInv[c] is { } d) yield return d;
    }

    /// <summary>The filed documents in reading order: SCP documents by number, then the rest by name.</summary>
    public static List<ItemInstance> Sorted(ItemInstance box) => StorageClipDocs(box)
        .OrderBy(d => ScpNumber(d.Name) ?? int.MaxValue).ThenBy(d => d.Name, System.StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>The SCP number a document's name is about ("Document SCP-079" -> 79), if any.</summary>
    public static int? ScpNumber(string name)
    {
        var m = System.Text.RegularExpressions.Regex.Match(name, @"SCP-(\d+)");
        return m.Success && int.TryParse(m.Groups[1].Value, out int n) ? n : null;
    }

    /// <summary>What the clipboard(s) a Storage Clipboard was made from held: documents it hasn't got are filed, the rest
    /// (duplicates, keycards, badges) set down at spillAt (blitz units).</summary>
    public static void Absorb(ItemInstance into, IEnumerable<ItemInstance> from, List<ItemNode> world, Vector3 spillAt)
    {
        foreach (var inst in from.ToList())
        {
            int c = Accepts(inst) && !Holds(into, inst.Name) ? FreeSlot(into) : -1;
            if (c >= 0) { into.SecondInv[c] = inst; into.State = 1; continue; }
            var n = world.FirstOrDefault(w => w.Data == inst);
            if (n == null) continue;
            n.Data.Picked = false; n.Visible = true;
            n.Data.X = spillAt.X; n.Data.Y = spillAt.Y; n.Data.Z = spillAt.Z;
            n.SyncFromData(); n.Wake();
        }
    }
}
