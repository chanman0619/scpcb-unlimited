using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game.Events;

/// <summary>SCP-1162 (the hole in the wall) and the gateway airlocks (room_gw).</summary>
public partial class EventSystem
{
    // ---------------------------------------------------------------- room1162

    static bool IsItemGoodFor1162(ItemTemplate itt)
    {
        switch (itt.TempName)
        {
            case "key0": case "key1": case "key2": case "key3":
            case "misc": case "420": case "cigarette":
            case "vest": case "finevest": case "gasmask":
            case "radio": case "18vradio":
            case "clipboard": case "eyedrops": case "nvgoggles":
                return true;
            case "drawing":
                itt.ImgPath = $"GFX\\items\\1048\\1048_{Rand(1, 20)}.jpg";
                return true;
            default:
                if (itt.TempName != "paper") return false;
                if (itt.Name.Contains("Leaflet")) return false;
                return !itt.Name.Contains("Note") && !itt.Name.Contains("Log");
        }
    }

    public static bool Force1162Grab;

    bool Room1162(EventInstance e)
    {
        if (PlayerRoom != e.Room || Inventory == null) return false;
        var r = e.Room;
        e.State = 0;
        var local = MapGenerator.RotY(new System.Numerics.Vector3(976, 128, -640) * RS, r.Angle);
        var pp = new Vector3(r.X + local.X, r.Y + local.Y, r.Z + local.Z);
        var o0 = Obj(e, 0);
        bool canPick = !Facility.Items.Any(it => !it.Data.Picked && new Vector3(it.Data.X, it.Data.Y, it.Data.Z).DistanceTo(o0) < 0.75f);
        bool grabbed = false;
        if (PB.DistanceTo(o0) < 0.75f && canPick)
        {
            if (Interaction != null) Interaction.EventHand = RoomAnchor(e);
            grabbed = ClickedThisTick();
        }
        else ClickedThisTick();
        if (Force1162Grab) { grabbed = true; Force1162Grab = false; }
        var inv = Inventory.Slots;
        int max = Inventory.Slots.Length;
        if (grabbed)
        {
            e.State2 = Rand(0, max - 1);
            if (inv[(int)e.State2] != null) e.State3 = 1;
            else
            {
                for (int i = 0; i < max; i++)
                {
                    bool empty = inv[(i + (int)e.State2) % max] == null;
                    if (!empty) e.State2 = (i + (int)e.State2) % max;
                    if (Rand(1, 8) == 1)
                    {
                        e.State3 = empty ? 3.1f : 3.0f;
                        e.State = Rand(1, 5);
                        string itemName = e.State switch
                        {
                            1 => "Lost Key", 2 => "Disciplinary Hearing DH-S-4137-17092", 3 => "Coin", 4 => "Movie Ticket", _ => "Old Badge",
                        };
                        bool exists = Facility.Items.Any(it => it.Data.Name == itemName);
                        if (exists) { e.State3 = 1; e.State = 0; }
                        if (!exists && !empty) break;
                    }
                    else
                    {
                        if (empty) e.State3 = 2;
                        else { e.State3 = 1; break; }
                    }
                }
            }
        }
        if (e.State3 == 1)
        {
            // trade the item for something comparable
            var held = inv[(int)e.State2];
            if (held == null) { e.State3 = 0; return false; }
            foreach (var itt in ItemTemplates.All)
            {
                if (!IsItemGoodFor1162(itt)) continue;
                string t = itt.TempName;
                bool create = held.Data.Template.TempName switch
                {
                    "key" => t == "key1" || (t == "key2" && Rand(1, 2) == 1),
                    "paper" or "oldpaper" => t == "paper" && Rand(1, 12) == 1,
                    "gasmask" or "gasmask3" or "supergasmask" or "hazmatsuit" or "hazmatsuit2" or "hazmatsuit3" =>
                        t is "gasmask" or "gasmask3" or "supergasmask" or "hazmatsuit" or "hazmatsuit2" || (t == "hazmatsuit3" && Rand(1, 2) == 1),
                    "key1" or "key2" or "key3" => t is "key1" or "key2" or "key3" || (t == "misc" && Rand(1, 6) == 1),
                    "vest" or "finevest" => t == "vest" || (t == "finevest" && Rand(1, 1) == 1),
                    _ => t == "misc" && Rand(1, 6) == 1,
                };
                if (!create) continue;
                Inventory.RemoveItem(held);
                Facility.SpawnItem(itt.Name, itt.TempName, pp.X, pp.Y, pp.Z);
                Sfx.Play2D(this, $"SFX\\SCP\\1162\\Exchange{Rand(0, 4)}.ogg");
                e.State3 = 0;
                ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A1162);
                break;
            }
        }
        else if (e.State3 == 2)
        {
            // nothing to trade: it takes something from you instead
            Player.Injuries += 5;
            BloodPool();
            foreach (var itt in ItemTemplates.All)
            {
                if (!IsItemGoodFor1162(itt) || Rand(1, 6) != 1) continue;
                Facility.SpawnItem(itt.Name, itt.TempName, pp.X, pp.Y, pp.Z);
                e.State3 = 0;
                ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A1162);
                BodyHorror("You feel a sudden overwhelming pain in your chest.");
                break;
            }
        }
        else if (e.State3 >= 3)
        {
            if (e.State3 < 3.1f)
            {
                Sfx.Play2D(this, $"SFX\\SCP\\1162\\Exchange{Rand(0, 4)}.ogg");
                if (inv[(int)e.State2] is { } held) Inventory.RemoveItem(held);
            }
            else
            {
                Player.Injuries += 5;
                BloodPool();
                BodyHorror("You notice something moving in your pockets and a sudden pain in your chest.");
                e.State2 = 0;
            }
            switch ((int)e.State)
            {
                case 1: Facility.SpawnItem("Lost Key", "key", pp.X, pp.Y, pp.Z); break;
                case 2: Facility.SpawnItem("Disciplinary Hearing DH-S-4137-17092", "oldpaper", pp.X, pp.Y, pp.Z); break;
                case 3: Facility.SpawnItem("Coin", "coin", pp.X, pp.Y, pp.Z); break;
                case 4: Facility.SpawnItem("Movie Ticket", "ticket", pp.X, pp.Y, pp.Z); break;
                case 5: Facility.SpawnItem("Old Badge", "badge", pp.X, pp.Y, pp.Z); break;
            }
            e.State3 = 0;
            ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A1162);
        }
        return false;
    }

    void BloodPool()
    {
        var p = B(Player.GlobalPosition);
        Decals.Spawn(this, 3, new Vector3(p.X, p.Y + 0.005f, p.Z), 90, Rand(360), 0, 0.75f);
    }

    void BodyHorror(string msg)
    {
        Sfx.Play2D(this, $"SFX\\SCP\\1162\\BodyHorrorExchange{Rand(1, 4)}.ogg");
        WorldState.LightFlash = 5;
        if (Player.Injuries > 15)
            Player.Kill("A dead Class D subject was discovered within the containment chamber of SCP-1162. An autopsy revealed that his right lung was missing, which suggests interaction with SCP-1162.");
        else Messages.Show(msg, 70 * 5);
    }

    // ---------------------------------------------------------------- room_gw (room2gw, room3gw)

    readonly System.Collections.Generic.Dictionary<EventInstance, Node3D?> _gwBrokenDoor = new();
    AudioStreamPlayer3D? _airlockSnd;

    bool RoomGw(EventInstance e)
    {
        var r = e.Room;
        var d0 = Facility.DoorFor(r.RoomDoors[0]); var d1 = Facility.DoorFor(r.RoomDoors[1]);
        if (d0 == null || d1 == null) return false;
        d0.Locked = true; d1.Locked = true;
        _gwBrokenDoor.TryGetValue(e, out var broken);
        if (PlayerRoom != r) { e.State3 = 0; return false; }
        var o0 = Obj(e, 0);
        if (e.State == 0)
        {
            float d = PB.DistanceTo(o0);
            if (d < 1.4f && e.State3 == 0)
            {
                // decontamination: both doors shut, the gas, the doors open again
                e.State = 1;
                if (broken != null) Sfx.Play3D(broken, @"SFX\Door\DoorSparks.ogg", 5);
                if (_airlockSnd != null && IsInstanceValid(_airlockSnd)) _airlockSnd.Stop();
                _airlockSnd = null;
                d0.Locked = false; d1.Locked = false;
                d0.Use(null, false); d1.Use(null, false);
                Sfx.Play2D(this, @"SFX\Alarm\Alarm5.ogg");
            }
            else if (d > 2.4f) e.State3 = 0;
            return false;
        }
        if (e.State2 < 70 * 7)
        {
            e.State2 += 1;
            d0.Open = false; d1.Open = false;
            if (e.State2 < 70 * 1)
            {
                if (broken != null && e.State2 % 6 < 1)
                {
                    var bb = B(broken.GlobalPosition);
                    float yaw = r.Angle + 90;
                    var at = bb + new Vector3(-Mathf.Sin(Mathf.DegToRad(yaw)) * 0.2f, Rnd(0, 0.05f), Mathf.Cos(Mathf.DegToRad(yaw)) * 0.2f);
                    Smoke.Emit(this, at, new Vector3(-Mathf.Sin(Mathf.DegToRad(yaw)), 0.4f, Mathf.Cos(Mathf.DegToRad(yaw))), 0.03f, 0, 10, 0.1f, @"GFX\spark.jpg");
                }
            }
            else if (e.State2 > 70 * 3 && e.State < 70 * 5.5f)
            {
                if (e.Str != "gas")
                {
                    for (int i = 0; i <= 1; i++)
                    {
                        System.Numerics.Vector3 lp = r.Template.Name == "room3gw"
                            ? (i == 0 ? new(-288, 416, 320) : new(192, 416, 320))
                            : (i == 0 ? new(312, 416, -128) : new(312, 416, 224));
                        var w = MapGenerator.RotY(lp * RS, r.Angle);
                        Smoke.Emit(this, new Vector3(r.X + w.X, r.Y + w.Y, r.Z + w.Z), new Vector3(0, -1, 0), 0.025f, 0, 10, 2.5f, Smoke.SmokeWhite); // CB: particle image 6
                    }
                    e.Str = "gas";
                }
                if (_airlockSnd == null) _airlockSnd = Sfx.Play3D(Anchor(e, 0), @"SFX\Door\Airlock.ogg", 5);
            }
        }
        else
        {
            e.State = 0; e.State2 = 0; e.State3 = 1; e.Str = "";
            _airlockSnd = null;
            // the cycle's over: both doors open (set, not toggled: a toggle turned a door someone had
            // forced open back shut and left the airlock out of step for good)
            d0.Locked = false; d1.Locked = false;
            if (!d0.Open) d0.Use(null, false);
            if (!d1.Open) d1.Use(null, false);
        }
        return false;
    }

    /// <summary>The gateway rooms' pipe meshes and room2gw's broken door (door01.x jammed half open).</summary>
    void BuildGateway(RoomInstance r)
    {
        var rb = new Vector3(r.X, r.Y, r.Z);
        string pipes = r.Template.Name == "room3gw" ? @"GFX\map\room3gw_pipes.b3d" : @"GFX\map\room2gw_pipes.b3d";
        MakeProp(pipes, rb, RS, 0, r.Angle);
        if (!r.Extra.ContainsKey("brokenDoor")) return;
        var door = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\door01.x"));
        if (door == null) return;
        var size = ModelSize(door);
        // solid to the player only: the gap beside it is 0.75 m, too narrow for an NPC's collision
        // sphere though their bodies fit (user report 2026-12-10: NPCs stuck in room2gw)
        var holder = new StaticBody3D { CollisionLayer = ScpcbD.World.DoorNode.PlayerOnlyLayer, CollisionMask = 0 };
        var local = MapGenerator.RotY(new System.Numerics.Vector3(336 + 120, 0, 462 + 5) * RS, r.Angle);
        holder.Position = Units.FromBlitz(r.X + local.X, 0, r.Z + local.Z);
        holder.Rotation = new Vector3(0, Mathf.DegToRad(r.Angle), 0);
        door.Scale = new Vector3(204 * RS / size.X, 312 * RS / size.Y, 16 * RS / size.Z) * K;
        holder.AddChild(door);
        var faces = new System.Collections.Generic.List<Vector3>();
        ModelBuilder.AppendCollisionFaces(door, door.Transform, faces);
        if (faces.Count > 0)
        {
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
            shape.SetFaces(faces.ToArray());
            holder.AddChild(new CollisionShape3D { Shape = shape });
        }
        AddChild(holder);
        foreach (var ev in _events.Where(x => x.Room == r && x.Name == "room_gw")) _gwBrokenDoor[ev] = holder;
    }

    static Vector3 ModelSize(Node3D model)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(model, Transform3D.Identity);
        return any ? new Vector3(Mathf.Max(box.Size.X, 1e-4f), Mathf.Max(box.Size.Y, 1e-4f), Mathf.Max(box.Size.Z, 1e-4f)) : Vector3.One;
    }
}
