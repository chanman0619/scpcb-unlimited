using System.Collections.Generic;

namespace ScpcbD.Sim.Items;

/// <summary>An item in the world or in an inventory (CB Items). Engine-independent state.</summary>
public sealed class ItemInstance
{
    public int Id;
    public ItemTemplate Template = null!;
    public string Name = "";
    /// <summary>Blitz world position of the collider pivot, and its yaw.</summary>
    public float X, Y, Z, Yaw;
    public float DropSpeed, XSpeed, ZSpeed;
    public float State, State2;
    public bool Picked;
    /// <summary>Cup liquid colour/alpha (CreateItem r,g,b,a).</summary>
    public int R, G, B;
    public float A = 1f;
    /// <summary>it\Dropped: 1 the tick the player dropped it, -1 the tick they picked it up.</summary>
    public int Dropped;
    /// <summary>Slots for container items (clipboard, wallet) and their contents.</summary>
    public int InvSlots;
    public ItemInstance?[] SecondInv = new ItemInstance?[20];
    /// <summary>Grows SecondInv to hold InvSlots (the Storage Clipboard files hundreds of documents).</summary>
    public void EnsureSlots() { if (SecondInv.Length < InvSlots) System.Array.Resize(ref SecondInv, InvSlots); }
    /// <summary>Use the template's second inventory image (clipboard with papers removed).</summary>
    public bool UseInvImg2;
    /// <summary>Room it was placed in by FillRoom (parented: follows the room's final turn).</summary>
    public ScpcbD.Sim.Map.RoomInstance? Room;
    internal bool LocalToRoom;
    /// <summary>An unparented FillRoom item (CB placed it in world space, unturned): it still moves with its room when
    /// the generator shifts the room after filling (the intro leaflet was left in the void on seed ggggg, 2026-12-18).</summary>
    internal ScpcbD.Sim.Map.RoomInstance? FollowRoom;
    /// <summary>HideEntity'd at creation (e.g. the SCP-1048-A report meant for the clipboard).</summary>
    public bool Hidden;

    public string TempName => Template.TempName;
}

/// <summary>CreateItem (Items.bb). Consumes Rand(360) for the yaw, which matters for map RNG
/// parity because FillRoom creates items while generating the facility.</summary>
public sealed class ItemFactory
{
    public readonly List<ItemInstance> Items = new();
    /// <summary>SCP-101's names: it holds five rows of five, whatever it looks like.</summary>
    public static readonly HashSet<string> Hungry = new();
    int _lastId;

    /// <summary>A loaded save's items keep their ids: new ones are numbered after the highest of them.</summary>
    public void Reserve(int id) { if (id > _lastId) _lastId = id; }

    public ItemInstance Create(string name, string tempName, float x, float y, float z, BlitzRandom rng,
                               int r = 0, int g = 0, int b = 0, float a = 1f, int invSlots = 0)
    {
        var t = ItemTemplates.Find(name, tempName)
                ?? throw new System.InvalidOperationException($"Item template not found ({name.ToLowerInvariant()}, {tempName.ToLowerInvariant()})");
        var i = new ItemInstance { Template = t, Name = t.Name, X = x, Y = y, Z = z };
        i.Yaw = rng.Rand(360);
        if (tempName.Equals("cup", System.StringComparison.OrdinalIgnoreCase)) { i.R = r; i.G = g; i.B = b; i.A = a; }
        if (Hungry.Contains(t.Name) && invSlots == 0) { invSlots = 25; i.UseInvImg2 = t.TempName == "clipboard"; }
        else if (t.TempName == "clipboard" && invSlots == 0) { invSlots = 10; i.UseInvImg2 = true; }
        else if (t.TempName == "wallet" && invSlots == 0) invSlots = t.Name == "Trifold Wallet" ? 15 : 10;   // a third row of five
        else if (t.TempName == "medbag" && invSlots == 0) invSlots = 3;   // three first aid kits
        else if (t.TempName is "vest" or "finevest" or "veryfinevest" or "armour143" && invSlots == 0) invSlots = 4;   // Inventory.VestSlots
        else if (t.TempName == "bandolier" && invSlots == 0) invSlots = 6;   // two rows of three ammunition pouches (user 2026-12-17)
        else if (t.TempName == "smartwallet" && invSlots == 0) invSlots = 1;   // the one card it reads (kept shut)
        else if (t.TempName == "storageclip" && invSlots == 0) invSlots = 400;   // one of every document (user 2026-12-19)
        // the battery-free radios run forever (State over 100 never drains): made by Ariel they came out flat, and took no battery
        if (t.TempName is "fineradio" or "veryfineradio") i.State = 101;
        i.InvSlots = invSlots;
        i.EnsureSlots();
        i.Id = ++_lastId;
        Items.Add(i);
        return i;
    }
}
