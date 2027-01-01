using ScpcbD.Player;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game.Events;

/// <summary>
/// SCP-914 (event "914" and Use914, Main.bb). Turn the knob to a setting (rough, coarse, 1:1,
/// fine, very fine), wind the key with something in the intake booth: the doors shut, the machine
/// runs for 12 s, and everything in the intake comes out of the output booth refined. A player in
/// the intake is refined too: killed on rough, cut up on coarse, mirrored on 1:1.
/// </summary>
public partial class EventSystem
{
    Prop? _914Key, _914Knob;
    float _914KeyRoll, _914KnobRoll;
    /// <summary>Test hooks: the knob and key, and the setting the knob reads.</summary>
    public Node3D? Knob914 => _914Knob?.Holder;
    public Node3D? Key914 => _914Key?.Holder;
    public string Setting914 => KnobSetting(Mathf.Wrap(_914KnobRoll, 0, 360));
    public int Grab914 => _914Grab;
    int _914Grab = -1; // 0 key, 1 knob
    AudioStreamPlayer3D? _914Machine;

    void Build914(RoomInstance r)
    {
        if (r.Objects.TryGetValue(0, out var k)) _914Key = MakeProp("GFX\\map\\914key.x", new Vector3(k.X, k.Y, k.Z), RS, 0, r.Angle);
        if (r.Objects.TryGetValue(1, out var n)) _914Knob = MakeProp("GFX\\map\\914knob.x", new Vector3(n.X, n.Y, n.Z), RS, 0, r.Angle);
        Register914Npc();   // NPCs use it too (EventSystem.Scp914Npc.cs)
    }

    /// <summary>EntityPick(Camera, 1.0) on the key or the knob.</summary>
    int Picked914()
    {
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        int best = -1; float bestDot = 0.97f;
        foreach (var (i, p) in new[] { (0, _914Key), (1, _914Knob) })
        {
            if (p == null) continue;
            var to = p.Holder.GlobalPosition - cam.GlobalPosition;
            if (to.Length() / K > 1.0f) continue;
            float d = to.Normalized().Dot(fwd);
            if (d > bestDot) { bestDot = d; best = i; }
        }
        return best;
    }

    static string KnobSetting(float roll) =>
        roll < 22.5f ? "1:1" : roll < 67.5f ? "coarse" : roll < 180 ? "rough" : roll > 337.5f ? "1:1" : roll > 292.5f ? "fine" : "very fine";

    bool Scp914(EventInstance e)
    {
        var r = e.Room;
        // the player's hands on the key and the knob only in the room; the machine itself runs a cycle to the end with
        // the player anywhere (user 2026-12-20: it stopped whenever they left - and NPCs use it now)
        bool here = PlayerRoom == r;
        if (!here) _914Grab = -1;
        if (here && Facility.DoorFor(r.RoomDoors[2]) is { Open: true }) { e.State2 = 1; ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A914); }
        if (here && e.State2 == 1 && Audio != null) Audio.EventMusic = 22;

        bool down = here && Player.UseDown;
        bool hit = here && Player.UseHit;
        _mouseWasDown914 = down;
        int picked = here ? Picked914() : -1;
        if (picked >= 0 && Interaction != null) Interaction.EventHand = picked == 0 ? _914Key!.Holder : _914Knob!.Holder;
        if (hit && picked >= 0) _914Grab = picked;
        if (!down) _914Grab = -1;
        float dx = Interaction?.LastMouseDx ?? 0;
        var o2 = Obj(e, 2); var o3 = Obj(e, 3);

        if (_914Grab == 0 && e.State == 0)
        {
            // winding the key clockwise; a half turn with something in the intake starts it
            _914KeyRoll -= dx * 2.5f;
            float angle = Mathf.Wrap(_914KeyRoll, 0, 360);
            if (angle < 90) _914KeyRoll = 361;
            else if (angle < 180) _914KeyRoll = 180;
            angle = Mathf.Wrap(_914KeyRoll, 0, 360);
            if (angle < 181 && angle > 90)
            {
                foreach (var it in Facility.Items)
                {
                    if (!IsInstanceValid(it) || it.Data.Picked) continue;
                    var ib = B(it.GlobalPosition);
                    if (Mathf.Abs(ib.X - (r.X - 712 * RS)) < 200 && Mathf.Abs(ib.Y - (r.Y + 648 * RS)) < 104)
                    {
                        e.State = 1;
                        _914Machine = Sfx.Play3D(_914Knob!.Holder, "SFX\\SCP\\914\\Refining.ogg", 10);
                        if (Facility.DoorFor(r.RoomDoors[1]) is { } d1) Sfx.Play3D(d1, "SFX\\SCP\\914\\DoorClose.ogg");
                        break;
                    }
                }
            }
        }
        else if (_914Grab == 1 && e.State == 0)
        {
            _914KnobRoll -= dx * 2.5f;
            float angle = Mathf.Wrap(_914KnobRoll, 0, 360);
            if (angle > 90 && angle < 180) _914KnobRoll = 90;
            else if (angle >= 180 && angle < 270) _914KnobRoll = 270;
        }

        string setting = KnobSetting(Mathf.Wrap(_914KnobRoll, 0, 360));
        if (_914Grab != 1)
        {
            float a = Mathf.Wrap(_914KnobRoll, 0, 360);
            float target = a < 22.5f ? 0 : a < 67.5f ? 40 : a < 180 ? 90 : a > 337.5f ? -1 : a > 292.5f ? -40 : -90;
            _914KnobRoll = Units.CurveValue(target, Mathf.Wrap(_914KnobRoll + 180, 0, 360) - 180, 20);
        }

        if (e.State > 0)
        {
            e.State += 1;
            if (Facility.DoorFor(r.RoomDoors[1]) is { } d1) d1.Open = false;
            if (e.State > 70 * 2 && Facility.DoorFor(r.RoomDoors[0]) is { } d0)
            {
                if (d0.Open) Sfx.Play3D(d0, "SFX\\SCP\\914\\DoorClose.ogg");
                d0.Open = false;
            }
            var pl = PB;
            // someone in the intake: the same crunch (rough, coarse) for an NPC
            if ((setting is "rough" or "coarse") && e.State > 70 * 2.6f && e.State - 1 < 70 * 2.6f)
                foreach (var h in ScpcbD.World.Npcs.NpcHuman.All)
                    if (IsInstanceValid(h) && !h.IsDead && new Vector2(B(h.GlobalPosition).X - o2.X, B(h.GlobalPosition).Z - o2.Z).Length() < 160 * RS) { Sfx.Play3D(h, "SFX\\SCP\\914\\PlayerDeath.ogg", 12); break; }
            float inBooth = new Vector2(pl.X - o2.X, pl.Z - o2.Z).Length();
            if (inBooth < 170 * RS)
            {
                if ((setting is "rough" or "coarse") && e.State > 70 * 2.6f && e.State - 1 < 70 * 2.6f) Sfx.Play2D(this, "SFX\\SCP\\914\\PlayerDeath.ogg");
                if (e.State > 70 * 3)
                {
                    Player.BlinkTimer = -10;
                    if (setting == "rough")
                    {
                        _914Machine?.Stop();
                        Player.KillAs(DeathKind.Crush, null, "\"A heavily mutilated corpse found inside the output booth of SCP-914. DNA testing identified the corpse as Class D Subject D-9341. "
                            + "The subject had obviously been \"refined\" by SCP-914 on the \"Rough\" setting, but we are still confused as to how he "
                            + "ended up inside the intake booth and who or what wound the key.\"");
                    }
                    else if (e.State - 1 < 70 * 3) Sfx.Play2D(this, "SFX\\SCP\\914\\PlayerUse.ogg");
                }
            }
            _914KeyRoll = e.State > 6 * 70 ? CurveAngle(0, _914KeyRoll, 10) : 180;

            if (e.State > 12 * 70)
            {
                foreach (var it in Facility.Items.ToList())
                {
                    if (!IsInstanceValid(it) || it.Data.Picked) continue;
                    var ib = B(it.GlobalPosition);
                    if (new Vector2(ib.X - o2.X, ib.Z - o2.Z).Length() < 180 * RS) Use914(it, setting, o3);
                }
                foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.ToList())
                    if (IsInstanceValid(h) && !h.IsDead && new Vector2(B(h.GlobalPosition).X - o2.X, B(h.GlobalPosition).Z - o2.Z).Length() < 160 * RS) Refine914Npc(h, setting, o3);
                if (new Vector2(pl.X - o2.X, pl.Z - o2.Z).Length() < 160 * RS)
                {
                    switch (setting)
                    {
                        case "coarse":
                            Player.Injuries = 4.0f;
                            Messages.Show("You notice countless small incisions all around your body. They are bleeding heavily.", 70 * 8);
                            break;
                        case "1:1": Player.InvertMouse = !Player.InvertMouse; break;
                        case "fine": case "very fine": Player.SuperMan = true; break;
                    }
                    ScpcbD.Annex.Scp198.Remade(Player);
                    Player.Teleport(Units.FromBlitz(o3.X, o3.Y + 1.0f - 0.3f, o3.Z), Player.Rotation.Y);
                    Player.DropSpeed = 0;
                }
                foreach (int i in new[] { 0, 1 })
                    if (Facility.DoorFor(r.RoomDoors[i]) is { } d) { d.Open = true; Sfx.Play3D(d, "SFX\\SCP\\914\\DoorOpen.ogg"); }
                _914KeyRoll = 0;
                e.State = 0;
            }
        }
        _914Key?.Pose(0, r.Angle, _914KeyRoll);
        _914Knob?.Pose(0, r.Angle, _914KnobRoll);
        return false;
    }
    bool _mouseWasDown914;

    /// <summary>Test hook --914test=setting: items in the intake, knob set, machine started; then lists the output booth.</summary>
    public string Test914(string setting, int frame)
    {
        if (Find("914") is not { } e) return "no 914";
        var o2 = Obj(e, 2); var o3 = Obj(e, 3);
        if (frame == 20)
        {
            string[][] items = { new[] { "Level 1 Key Card", "key1" }, new[] { "Gas Mask", "gasmask" }, new[] { "S-NAV 300 Navigator", "nav" },
                                 new[] { "9V Battery", "bat" }, new[] { "Radio Transceiver", "radio" }, new[] { "First Aid Kit", "firstaid" } };
            // --914items=Name:temp,Name:temp (two wallets, the first holding a keycard)
            if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--914items=")) is { } il)
                items = il[11..].Split(',').Select(x => x.Split(':')).ToArray();
            var made = new System.Collections.Generic.List<ItemNode>();
            for (int i = 0; i < items.Length; i++) made.Add(Facility.SpawnItem(items[i][0], items[i][1], o2.X + (i % 3 - 1) * 0.15f, o2.Y, o2.Z + (i / 3 - 0.5f) * 0.15f));
            bool cards = ScpcbD.Core.CmdArgs.All.Contains("--914cards");   // a Level 1 and a Level 3 card in the first wallet
            if ((made.Count >= 2 || cards) && made[0].Data.InvSlots > 0)
            {
                var card = Facility.SpawnItem("Level 3 Key Card", "key3", o2.X, o2.Y, o2.Z);
                card.Data.Picked = true; card.Visible = false; made[0].Data.SecondInv[cards ? 1 : 0] = card.Data;
                if (cards)
                {
                    var low = Facility.SpawnItem("Level 1 Key Card", "key1", o2.X, o2.Y, o2.Z);
                    low.Data.Picked = true; low.Visible = false; made[0].Data.SecondInv[0] = low.Data;
                }
            }
            _914KnobRoll = setting switch { "rough" => 90, "coarse" => 40, "fine" => -40, "very fine" => -90, _ => 0 };
            e.State = 1;
            return $"started on {setting}";
        }
        var outB = Facility.Items.Where(it => IsInstanceValid(it) && !it.Data.Picked && new Vector2(B(it.GlobalPosition).X - o3.X, B(it.GlobalPosition).Z - o3.Z).Length() < 1.2f);
        var inB = Facility.Items.Where(it => IsInstanceValid(it) && !it.Data.Picked && new Vector2(B(it.GlobalPosition).X - o2.X, B(it.GlobalPosition).Z - o2.Z).Length() < 1.2f);
        return $"914 state {e.State:0} setting {KnobSetting(Mathf.Wrap(_914KnobRoll, 0, 360))} | intake: {string.Join(", ", inB.Select(i => i.Data.Name))} | output: {string.Join(", ", outB.Select(i => $"{i.Data.Name} ({i.Data.TempName}{(i.Data.InvSlots > 0 ? $", {i.Data.InvSlots} pockets holding [{string.Join("; ", ScpcbD.Player.Inventory.Contents(i.Data).Select(c => c.Name))}]" : "")})"))}";
    }

    // ---------------------------------------------------------------- Use914

    void Destroy914(ItemNode item, Vector3 at, int decal, float size, float alpha = 1)
    {
        VestInto(item, null, at);
        Decals.Spawn(this, decal, new Vector3(at.X, 8 * RS + 0.005f, at.Z), 90, Rand(360), 0, size, alpha);
        RemoveWorldItem(item);
    }

    void RemoveWorldItem(ItemNode item)
    {
        Facility.Items.Remove(item);
        item.QueueFree();
    }

    ItemNode Make914(string name, string temp, Vector3 at) => Facility.SpawnItem(name, temp, at.X, at.Y, at.Z);

    void MoveItem(ItemNode item, Vector3 at)
    {
        item.Data.X = at.X; item.Data.Y = at.Y; item.Data.Z = at.Z;
        item.SyncFromData();
        item.Wake();
    }

    /// <summary>What was in a vest's pockets goes into the vest it became, or comes out beside it (one too heavy to lift, no vest at all).</summary>
    void VestInto(ItemNode was, ItemNode? now, Vector3 at)
    {
        if (!ScpcbD.Player.Inventory.IsVest(was.Data.TempName)) return;
        var had = ScpcbD.Player.Inventory.Contents(was.Data).ToList(); if (had.Count == 0) return;
        System.Array.Clear(was.Data.SecondInv);
        ScpcbD.Player.Inventory.MergeContents(now != null && now.Data.TempName is "vest" or "finevest" or "armour143" ? now!.Data : new ScpcbD.Sim.Items.ItemInstance(), had, Facility.Items, at);
    }

    /// <summary>Replace the item with a new one in the output booth.</summary>
    void Swap914(ItemNode item, string name, string temp, Vector3 at, float? state = null)
    {
        var n = Make914(name, temp, at);
        VestInto(item, n, at);
        if (state is { } s) n.Data.State = s;
        RemoveWorldItem(item);
    }

    /// <summary>An annex item's own 914 result (SCP-085's pad comes out blank): return true when handled. Cleared per
    /// game by Annex.ResetHooks.</summary>
    public static System.Func<ItemNode, string, bool>? Annex914;

    void Use914(ItemNode item, string setting, Vector3 at)
    {
        if (Annex914?.Invoke(item, setting) == true) { MoveItem(item, at); return; }
        var d = item.Data;
        bool destroy = setting is "rough" or "coarse";
        switch (d.Template.Name)
        {
            case "Gas Mask": case "Heavy Gas Mask":
                if (destroy) Destroy914(item, at, 0, 0.12f);
                else if (setting == "1:1") MoveItem(item, at);
                else Swap914(item, "Gas Mask", "supergasmask", at);
                break;
            case "SCP-1499":
                if (destroy) Destroy914(item, at, 0, 0.12f);
                else if (setting == "1:1") Swap914(item, "Gas Mask", "gasmask", at);
                else if (setting == "fine") Swap914(item, "SCP-1499", "super1499", at);
                else RemoveWorldItem(item); // very fine: an SCP-1499-1 instance (NPCtype1499 not ported)
                break;
            case "Ballistic Vest":
                if (destroy) Destroy914(item, at, 0, 0.12f);
                else if (setting == "1:1") MoveItem(item, at);
                else if (setting == "fine") Swap914(item, "Heavy Ballistic Vest", "finevest", at);
                else Swap914(item, "Bulky Ballistic Vest", "veryfinevest", at);
                break;
            case "Wallet": case "Trifold Wallet":
                // fine or very fine with a keycard inside: a Smart Wallet that reads the best card; the rest is set down
                if (setting is "fine" or "very fine" && ScpcbD.Player.Inventory.Contents(d).Where(ScpcbD.Player.Inventory.IsCard)
                        .OrderByDescending(ScpcbD.Player.Inventory.CardLevel).FirstOrDefault() is { } best)
                {
                    var sw = Make914("Smart Wallet", "smartwallet", at);
                    sw.Data.SecondInv[0] = best;
                    ScpcbD.Player.Inventory.MergeContents(sw.Data, ScpcbD.Player.Inventory.Contents(d).Where(c => c != best).ToList(), Facility.Items, at);
                    RemoveWorldItem(item);
                }
                // fine or very fine: a Trifold Wallet, a third row of pockets, with what was in it (user 2026-12-14)
                else if (setting is "fine" or "very fine" && d.Template.Name == "Wallet")
                {
                    var tri = Make914("Trifold Wallet", "wallet", at);
                    ScpcbD.Player.Inventory.MergeContents(tri.Data, ScpcbD.Player.Inventory.Contents(d).ToList(), Facility.Items, at);
                    RemoveWorldItem(item);
                }
                else MoveItem(item, at);
                break;
            case "Clipboard":
                if (destroy) Destroy914(item, at, 7, 0.12f);
                else
                {
                    // fine: a Storage Clipboard (user 2026-12-19) that files what was on the clipboard, one of each
                    if (setting == "fine")
                    {
                        var sc = Make914(ScpcbD.Player.StorageClip.Name, ScpcbD.Player.StorageClip.Temp, at);
                        ScpcbD.Player.StorageClip.Absorb(sc.Data, ScpcbD.Player.Inventory.Contents(d).ToList(), Facility.Items, at);
                        RemoveWorldItem(item);
                        break;
                    }
                    if (setting == "very fine") d.InvSlots = (int)Mathf.Max(d.State2, 20);
                    MoveItem(item, at);
                }
                break;
            case ScpcbD.Player.StorageClip.Name:
                if (destroy) Destroy914(item, at, 7, 0.12f); else MoveItem(item, at);
                break;
            case "Cowbell":
                if (destroy) Destroy914(item, at, 0, 0.2f, 0.8f); else MoveItem(item, at);
                break;
            case "Night Vision Goggles":
                if (destroy) Destroy914(item, at, 0, 0.12f);
                else if (setting == "1:1") MoveItem(item, at);
                else if (setting == "fine") Swap914(item, "Night Vision Goggles", "finenvgoggles", at);
                else Swap914(item, "Night Vision Goggles", "supernv", at, 1000);
                break;
            case "Metal Panel": case "SCP-148 Ingot":
                if (destroy) { Swap914(item, "SCP-148 Ingot", "scp148ingot", at); break; }
                {
                    // combined with whatever else sits in the booth
                    var ib = B(item.GlobalPosition);
                    var other = Facility.Items.FirstOrDefault(o => o != item && IsInstanceValid(o) && !o.Data.Picked
                        && (new Vector2(B(o.GlobalPosition).X - ib.X, B(o.GlobalPosition).Z - ib.Z).Length() < 180 * RS
                            || new Vector2(B(o.GlobalPosition).X - at.X, B(o.GlobalPosition).Z - at.Z).Length() < 180 * RS));
                    string? result = other?.Data.TempName switch
                    {
                        "gasmask" or "supergasmask" => "Heavy Gas Mask|gasmask3",
                        "vest" => "Heavy Ballistic Vest|finevest",
                        "hazmatsuit" or "hazmatsuit2" => "Heavy Hazmat Suit|hazmatsuit3",
                        _ => null,
                    };
                    if (result != null)
                    {
                        var p = result.Split('|'); VestInto(other!, Make914(p[0], p[1], at), at);
                        RemoveWorldItem(other!); RemoveWorldItem(item);
                    }
                    else if (d.Template.Name == "SCP-148 Ingot") Swap914(item, "Metal Panel", "scp148", at);
                    else MoveItem(item, at);
                }
                break;
            case "Severed Hand": case "Black Severed Hand":
                if (destroy) Destroy914(item, at, 3, 0.12f);
                else Swap914(item, d.Template.Name == "Severed Hand" ? "Black Severed Hand" : "Severed Hand", d.Template.Name == "Severed Hand" ? "hand2" : "hand", at);
                break;
            case "First Aid Kit": case "Blue First Aid Kit":
                if (destroy) Destroy914(item, at, 0, 0.12f);
                else if (setting == "1:1") { if (Rand(2) == 1) Swap914(item, "Blue First Aid Kit", "firstaid2", at); else Swap914(item, "First Aid Kit", "firstaid", at); }
                else if (setting == "fine") Swap914(item, "Small First Aid Kit", "finefirstaid", at);
                else Swap914(item, "Strange Bottle", "veryfinefirstaid", at);
                break;
            case "Level 0 Key Card": case "Level 1 Key Card": case "Level 2 Key Card": case "Level 3 Key Card": case "Level 4 Key Card": case "Level 5 Key Card": case "Key Card":
                if (destroy) { Destroy914(item, at, 0, 0.07f); break; }
                if (setting == "1:1") { Swap914(item, "Playing Card", "misc", at); break; }
                if (setting == "very fine") { bool omni = OmniRoll(); Swap914(item, omni ? "Key Card Omni" : "Mastercard", omni ? "key6" : "misc", at); break; }
                // fine: the odds by otherFactors (EASY always upgrades 1, 2 and 4)
                int of = ScpcbD.Core.Difficulty.Other;
                switch (d.Template.Name)
                {
                    case "Level 0 Key Card": Swap914(item, "Level 1 Key Card", "key1", at); break;
                    case "Level 1 Key Card": if (of != 0 && Rand(of == 1 ? 5 : 4) == 1) Swap914(item, "Mastercard", "misc", at); else Swap914(item, "Level 2 Key Card", "key2", at); break;
                    case "Level 2 Key Card": if (of != 0 && Rand(of == 1 ? 4 : 3) == 1) Swap914(item, "Mastercard", "misc", at); else Swap914(item, "Level 3 Key Card", "key3", at); break;
                    case "Level 3 Key Card": if (Level4Roll(of)) Swap914(item, "Level 4 Key Card", "key4", at); else Swap914(item, "Playing Card", "misc", at); break;
                    case "Level 4 Key Card": if (Level5Fails(of)) Swap914(item, "Mastercard", "misc", at); else Swap914(item, "Level 5 Key Card", "key5", at); break;
                    case "Level 5 Key Card": { bool omni = OmniRoll(); Swap914(item, omni ? "Key Card Omni" : "Mastercard", omni ? "key6" : "misc", at); break; }
                    default: RemoveWorldItem(item); break;
                }
                break;
            case "Key Card Omni":
                if (destroy) Destroy914(item, at, 0, 0.07f);
                else if (setting == "1:1") { if (Rand(2) == 1) Swap914(item, "Mastercard", "misc", at); else Swap914(item, "Playing Card", "misc", at); }
                else Swap914(item, "Key Card Omni", "key6", at);
                break;
            case "Playing Card": case "Coin": case "Quarter":
                if (destroy) Destroy914(item, at, 0, 0.07f);
                else if (setting == "1:1") Swap914(item, "Level 1 Key Card", "key1", at);
                else Swap914(item, "Level 2 Key Card", "key2", at);
                break;
            case "Mastercard":
                if (setting == "rough") Destroy914(item, at, 0, 0.07f);
                else if (setting == "coarse") { for (int i = 0; i < 4; i++) Make914("Quarter", "25ct", at); RemoveWorldItem(item); }
                else if (setting == "1:1") Swap914(item, "Level 1 Key Card", "key1", at);
                else Swap914(item, "Level 2 Key Card", "key2", at);
                break;
            case "S-NAV 300 Navigator": case "S-NAV 310 Navigator": case "S-NAV Navigator": case "S-NAV Navigator Ultimate":
                if (destroy) Swap914(item, "Electronical components", "misc", at);
                else if (setting == "1:1") Swap914(item, "S-NAV Navigator", "nav", at, 100);
                else if (setting == "fine") Swap914(item, "S-NAV 310 Navigator", "nav", at, 100);
                else Swap914(item, "S-NAV Navigator Ultimate", "nav", at, 101);
                break;
            case "Radio Transceiver":
                if (destroy) Swap914(item, "Electronical components", "misc", at);
                else if (setting == "1:1") Swap914(item, "Radio Transceiver", "18vradio", at, 100);
                // a plain radio refined: the O5 Radio (user 2026-12-20); the other radios keep CB's results
                else if (item.Data.TempName == "radio") Swap914(item, "O5 Radio", "fineradio", at, 101);
                else if (setting == "fine") Swap914(item, "Radio Transceiver", "fineradio", at, 101);
                else Swap914(item, "Radio Transceiver", "veryfineradio", at, 101);
                break;
            case "O5 Radio":
                if (destroy) Swap914(item, "Electronical components", "misc", at);
                else if (setting == "1:1") Swap914(item, "Radio Transceiver", "radio", at, 100);
                else Swap914(item, "O5 Radio", "fineradio", at, 101);
                break;
            case "SCP-513":
                if (destroy) { Sfx.Play2D(this, "SFX\\SCP\\513\\914Refine.ogg"); Destroy914(item, at, 0, 0.2f, 0.8f); }
                else Swap914(item, "SCP-513", "scp513", at);
                break;
            case "Some SCP-420-J": case "Cigarette":
            {
                var off = at + new Vector3(1.5f, 0.5f, 1.0f);
                if (destroy) Destroy914(item, at, 0, 0.2f, 0.8f);
                else if (setting == "1:1") Swap914(item, "Cigarette", "cigarette", off);
                else if (setting == "fine") Swap914(item, "Joint", "420s", off);
                else Swap914(item, "Smelly Joint", "420s", off);
                break;
            }
            case "9V Battery": case "18V Battery": case "Strange Battery":
                if (destroy) Destroy914(item, at, 0, 0.2f, 0.8f);
                else if (setting == "1:1") Swap914(item, "18V Battery", "18vbat", at);
                else Swap914(item, "Strange Battery", "killbat", at);
                break;
            case "ReVision Eyedrops": case "RedVision Eyedrops": case "Eyedrops":
                if (destroy) Destroy914(item, at, 0, 0.2f, 0.8f);
                else if (setting == "1:1") Swap914(item, "RedVision Eyedrops", "eyedrops", at);
                else if (setting == "fine") Swap914(item, "Eyedrops", "fineeyedrops", at);
                else Swap914(item, "Eyedrops", "supereyedrops", at);
                break;
            case "Hazmat Suit":
                if (destroy) Destroy914(item, at, 0, 0.2f, 0.8f);
                else if (setting == "1:1") Swap914(item, "Hazmat Suit", "hazmatsuit", at);
                else Swap914(item, "Hazmat Suit", "hazmatsuit2", at);
                break;
            case "Syringe":
                switch (d.TempName)
                {
                    case "syringe":
                        if (destroy) Destroy914(item, at, 0, 0.07f);
                        else if (setting == "1:1") Swap914(item, "Small First Aid Kit", "finefirstaid", at);
                        else if (setting == "fine") Swap914(item, "Syringe", "finesyringe", at);
                        else Swap914(item, "Syringe", "veryfinesyringe", at);
                        break;
                    case "finesyringe":
                        if (setting == "rough") Destroy914(item, at, 0, 0.07f);
                        else if (setting == "coarse") Swap914(item, "First Aid Kit", "firstaid", at);
                        else if (setting == "1:1") Swap914(item, "Blue First Aid Kit", "firstaid2", at);
                        else Swap914(item, "Syringe", "veryfinesyringe", at);
                        break;
                    default: // veryfinesyringe; very fine makes an SCP-008 instance (NPCtype008 not ported)
                        if (setting != "very fine") Swap914(item, "Electronical components", "misc", at);
                        else RemoveWorldItem(item);
                        break;
                }
                break;
            case "SCP-500-01": case "Upgraded pill": case "Pill":
                if (destroy) Destroy914(item, at, 0, 0.2f, 0.8f);
                else if (setting == "1:1") Swap914(item, "Pill", "pill", at);
                else if (setting == "fine")
                {
                    bool has427 = Facility.Items.Any(o => IsInstanceValid(o) && o.Data.TempName == "scp427");
                    if (!has427) Swap914(item, "SCP-427", "scp427", at); else Swap914(item, "Upgraded pill", "scp500death", at);
                }
                else Swap914(item, "Upgraded pill", "scp500death", at);
                break;
            default:
                switch (d.TempName)
                {
                    case "cup":
                        if (destroy) { Destroy914(item, at, 0, 0.2f, 0.8f); break; }
                        {
                            var n = Make914("cup", "cup", at);
                            n.Data.Name = d.Name;
                            if (setting == "1:1") { n.Data.R = 255 - d.R; n.Data.G = 255 - d.G; n.Data.B = 255 - d.B; }
                            else if (setting == "fine")
                            {
                                n.Data.State = 1;
                                n.Data.R = (int)Mathf.Min(d.R * Rnd(0.9f, 1.1f), 255); n.Data.G = (int)Mathf.Min(d.G * Rnd(0.9f, 1.1f), 255); n.Data.B = (int)Mathf.Min(d.B * Rnd(0.9f, 1.1f), 255);
                            }
                            else
                            {
                                n.Data.State = Mathf.Max(n.Data.State * 2, 2);
                                n.Data.R = (int)Mathf.Min(d.R * Rnd(0.5f, 1.5f), 255); n.Data.G = (int)Mathf.Min(d.G * Rnd(0.5f, 1.5f), 255); n.Data.B = (int)Mathf.Min(d.B * Rnd(0.5f, 1.5f), 255);
                                if (Rand(5) == 1) WorldState.ExplosionTimer = 135;
                            }
                            RemoveWorldItem(item);
                        }
                        break;
                    // SCP-115's diesel (user 2026-12-23): fine or very fine makes the premium that fills its whole tank
                    case "fuel115":
                        if (destroy) Destroy914(item, at, 0, 0.2f, 0.8f);
                        else if (setting == "1:1") MoveItem(item, at);
                        else Swap914(item, "Premium Diesel", "premium115", at);
                        break;
                    case "premium115":
                        if (setting == "rough") Destroy914(item, at, 0, 0.2f, 0.8f);
                        else if (setting == "coarse") Swap914(item, "Diesel Can", "fuel115", at);
                        else MoveItem(item, at);
                        break;
                    case "paper":
                        if (destroy) Destroy914(item, at, 7, 0.12f);
                        else if (setting == "1:1")
                            Swap914(item, "Document SCP-" + Rand(1, 6) switch { 1 => "106", 2 => "079", 3 => "173", 4 => "895", 5 => "682", _ => "860" }, "paper", at);
                        else Swap914(item, "Origami", "misc", at);
                        break;
                    default:
                        MoveItem(item, at);
                        break;
                }
                break;
        }
    }

    /// <summary>The Key Card Omni roll: Rand(0, (MAXACHIEVEMENTS-1)*(3|4|5) - (achieved-1)*3) = 0.</summary>
    /// <summary>How far through the achievements the player is, 0..1 (the keycard odds below scale with it, as the Omni
    /// roll does: user 2026-12-14).</summary>
    static float AchievementShare => ScpcbD.Core.Achievements.Max > 0 ? Mathf.Clamp((float)ScpcbD.Core.Achievements.Count / ScpcbD.Core.Achievements.Max, 0, 1) : 0;

    /// <summary>Level 3 on "fine" -> Level 4: CB's 1 in 10 / 15 / 20 (by difficulty) with no achievements, improving
    /// to 1 in 2 / 3 / 4 with all of them (otherwise a playing card).</summary>
    bool Level4Roll(int of)
    {
        int den = of switch { 0 => 10, 1 => 15, _ => 20 };
        den = Mathf.Max(2, Mathf.RoundToInt(den * (1 - 0.8f * AchievementShare)));
        return Rand(den) == 1;
    }

    /// <summary>Level 4 on "fine" -> Level 5, or a Mastercard: a 1 in 4 / 4 / 3 failure (by difficulty) with no
    /// achievements, falling to none with all of them.</summary>
    bool Level5Fails(int of)
    {
        float p = (of >= 2 ? 1f / 3 : 0.25f) * (1 - AchievementShare);
        return Rand(1000) <= Mathf.RoundToInt(p * 1000);
    }

    bool OmniRoll() => Rand(0, (37 - 1) * (3 + ScpcbD.Core.Difficulty.Other) - (ScpcbD.Core.Achievements.Count - 1) * 3) == 0;
}
