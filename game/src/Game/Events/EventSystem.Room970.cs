using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Items;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// SCP-970, "The Recursive Room" (UpdateEvents Case "room2storage"): the corridor loops. Walking
/// past either end puts you back 1024 units the other way, doors and nearby items moved with you,
/// and each loop counts toward the next strange thing: a lost item, a cut, a blood stain, a note
/// rewritten, a corpse that later floats, a guard who watches, Franklin on the radio, and
/// eventually SCP-173 wearing another face. Dropped items are copied into the neighbouring loops.
/// </summary>
public partial class EventSystem
{
    NpcHuman? _970corpse, _970guard;
    AudioStreamPlayer3D? _970corpseSnd;

    System.Numerics.Vector3 ToLocal(RoomInstance r, Vector3 b) =>
        MapGenerator.RotY(new System.Numerics.Vector3(b.X - r.X, b.Y, b.Z - r.Z), -r.Angle) / RS;
    Vector3 ToWorld(RoomInstance r, float lx, float ly, float lz)
    {
        var w = MapGenerator.RotY(new System.Numerics.Vector3(lx, ly, lz) * RS, r.Angle);
        return new Vector3(r.X + w.X, w.Y, r.Z + w.Z);
    }

    static readonly bool Log970 = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--970walk") >= 0;
    int _970test;
    static readonly float Test970Start = System.Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--970start=")) is { } s970 ? float.Parse(s970[11..], System.Globalization.CultureInfo.InvariantCulture) : 0.3f;
    static readonly bool Test970Back = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--970back") >= 0;

    bool Room2Storage(EventInstance e)
    {
        var r = e.Room;
        if (Log970)
        {
            // --970walk: stand in the corridor facing +x with the loop doors open and walk; logs each loop
            if (_970test == 60)
            {
                var d0 = Facility.DoorFor(r.RoomDoors[0])!.GlobalPosition; var d5 = Facility.DoorFor(r.RoomDoors[5])!.GlobalPosition;
                var dir = (d5 - d0) with { Y = 0 };
                var st = d0.Lerp(d5, Test970Start);
                Player.Teleport(st with { Y = Player.GlobalPosition.Y - 0.65f }, Mathf.Atan2(-dir.X, -dir.Z) + (Test970Back ? Mathf.Pi : 0));
                for (int i = 1; i <= 4; i++) if (Facility.DoorFor(r.RoomDoors[i]) is { } od) od.Open = true;
            }
            _970test++;
            Player.ForceMove = _970test > 90 ? 1 : 0;
            if (_970test == 61) GD.Print($"970 test: placed at local x {ToLocal(r, PB).X:0}");
            if (_970test % 35 == 0) GD.Print($"970 t={_970test}: local x {ToLocal(r, PB).X:0} y {Player.GlobalPosition.Y:0.000} doors {string.Join(",", Enumerable.Range(0, 6).Select(i => Facility.DoorFor(r.RoomDoors[i]) is { } dd ? $"{(dd.Open ? "O" : "c")}{dd.OpenState:0}" : "-"))}");
        }
        if (PlayerRoom == r)
        {
            var d = new DoorNode?[6];
            for (int i = 0; i < 6; i++) d[i] = Facility.DoorFor(r.RoomDoors[i]);
            if (e.State2 <= 0)
            {
                // the side doors lock while SCP-173 or SCP-106 is close
                if (d[1] != null) d[1]!.Locked = false;
                if (d[4] != null) d[4]!.Locked = false;
                bool near = (Scp173 != null && Scp173.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 8) || (Scp106 != null && Scp106.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 8);
                if (near) { if (d[1] != null) d[1]!.Locked = true; if (d[4] != null) d[4]!.Locked = true; }
                e.State2 = 70 * 5;
            }
            else e.State2 -= 1;
            CbAtmosphere.EventScale = 0.5f;

            var local = ToLocal(r, PB);
            bool looped = false;
            if (local.X > 730 || local.X < -730)
            {
                ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A970);
                bool forward = local.X > 730;
                for (int i = 1; i <= 2; i++)
                {
                    var (to, from) = forward ? (d[i], d[i + 2]) : (d[i + 2], d[i]);
                    if (to == null || from == null || d[0] == null) continue;
                    to.CopyPanelsFrom(from);
                    // CB parked these halves on door 0 (hidden inside it); here that left two sets of
                    // panels on the end door and an empty doorway. Shut them where they are instead:
                    // what was ahead before the wrap is the closed end door, so the view doesn't change
                    from.SnapClosed();
                }
                // seamless (user report 2026-12-09): shift the player by exactly one loop length along
                // the corridor and change nothing else (CB's PositionEntity kept the height; our
                // Teleport takes feet and reset velocity and pitch, so each loop lifted you 0.65 m)
                var here = ToWorld(r, local.X, local.Y, local.Z);
                var np = ToWorld(r, local.X + (forward ? -1024 : 1024), local.Y, local.Z);
                Player.GlobalPosition += new Vector3((np.X - here.X) * K, 0, -(np.Z - here.Z) * K);
                if (Log970) GD.Print($"970 loop {(forward ? "fwd" : "back")} #{e.State + 1}: local x {local.X:0} -> {local.X + (forward ? -1024 : 1024):0}, player y {Player.GlobalPosition.Y:0.000}, vel {Player.Velocity.Length():0.00}");
                looped = true;
            }
            if (looped)
            {
                e.State += 1;
                foreach (var it in Facility.Items)
                {
                    if (it.Data.Picked) continue;
                    var ib = new Vector3(it.Data.X, it.Data.Y, it.Data.Z);
                    if (ib.DistanceTo(PB) >= 5) continue;
                    var il = ToLocal(r, ib);
                    if (il.X > 264 || il.X < -264)
                    {
                        var nb = ToWorld(r, il.X + (il.X > 264 ? -1024 : 1024), il.Y, il.Z);
                        it.Data.X = nb.X; it.Data.Z = nb.Z; it.Data.Y = ib.Y;
                        it.GlobalPosition = Units.FromBlitz(nb.X, ib.Y, nb.Z);
                    }
                }
                LoopEffect(e);
                if (Rand(10) == 1)
                {
                    int zone = Rand(0, 2);
                    int count = zone == 2 ? 12 : 11;
                    Sfx.Play2D(this, $"SFX\\Ambient\\Zone{zone + 1}\\Ambient{Rand(1, count)}.ogg");
                }
            }
            else
            {
                if (_970corpse != null && _970corpse.B.DistanceTo(PC) < 3 && InView(_970corpse.GlobalPosition))
                    Player.CameraZoom = (Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 20f)) + 1) * 15;
                if (_970guard != null) _970guard.Yaw = CurveAngle(YawTo(_970guard.B, PB), _970guard.Yaw, 35);
                // items dropped here appear in the loops either side; picked ones vanish from them
                foreach (var it in Facility.Items)
                {
                    if (it.Data.Dropped == 0) continue;
                    var il = ToLocal(r, new Vector3(it.Data.X, it.Data.Y, it.Data.Z));
                    if (it.Data.Dropped == 1 && Mathf.Abs(il.X) < 264)
                    {
                        for (int i = -1; i <= 1; i += 2)
                        {
                            var nb = ToWorld(r, il.X + 1024 * i, il.Y, il.Z);
                            var copy = Facility.SpawnItem(it.Data.Template.Name, it.Data.Template.TempName, nb.X, it.Data.Y, nb.Z);
                            copy.Data.Name = it.Data.Name;
                        }
                    }
                    else if (it.Data.Dropped == -1)
                    {
                        foreach (var it2 in Facility.Items.ToArray())
                        {
                            if (it2 == it || it2.Data.Picked) continue;
                            var l2 = ToLocal(r, new Vector3(it2.Data.X, it2.Data.Y, it2.Data.Z));
                            if (new Vector3(it2.Data.X, 0, it2.Data.Z).DistanceTo(new Vector3(PB.X, 0, PB.Z)) < 15 && Mathf.Abs(l2.Z - il.Z) < 0.01f && it2.Data.Template == it.Data.Template)
                                Facility.RemoveItem(it2);
                        }
                    }
                    break;
                }
            }
        }
        foreach (var it in Facility.Items) it.Data.Dropped = 0;

        if (e.State > 26 && Mathf.Abs(PB.X - r.X) < 8 && Mathf.Abs(PB.Z - r.Z) < 8 && _970corpse != null)
        {
            LoopAt(ref _970corpseSnd, _970corpse, @"SFX\SCP\970\Corpse.ogg", 10, 1);
            if (e.State < 30) CbAtmosphere.EventScale = 0.4f;
            else if (e.State > 60)
            {
                // the corpse floats up and turns
                _970corpse.Animate(80, 61, -0.02f, false);
                _970corpse.Gravity = false;
                var cb = _970corpse.B;
                float y = Units.CurveValue(1.5f + Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 20f)) * 0.1f, cb.Y, 50);
                _970corpse.PlaceAt(new Vector3(cb.X, y, cb.Z));
                _970corpse.Yaw += 0.1f;
            }
        }
        return false;
    }

    void LoopEffect(EventInstance e)
    {
        var r = e.Room;
        var corpseAt = new Vector3(r.X + Mathf.Cos(Mathf.DegToRad(r.Angle - 90)) * 760 * RS, 0, r.Z + Mathf.Sin(Mathf.DegToRad(r.Angle - 90)) * 760 * RS);
        var inv = Inventory;
        switch ((int)e.State)
        {
            case 2:
            {
                int i = Rand(1, ScpcbD.Player.Inventory.MaxItemAmount) % ScpcbD.Player.Inventory.MaxItemAmount;
                if (inv?.Slots[i] is { } it) inv.RemoveItem(it);
                break;
            }
            case 5: Player.Injuries += 0.3f; break;
            case 10: Decals.Spawn(this, 3, new Vector3(corpseAt.X, 0.0005f, corpseAt.Z), 90, Rand(360), 0); break;
            case 14:
                if (inv == null) break;
                for (int i = 0; i < inv.Slots.Length; i++)
                {
                    if (inv.Slots[i] is not { } paper || paper.Data.Template.TempName != "paper") continue;
                    inv.RemoveItem(paper);
                    foreach (var itt in ItemTemplates.All)
                    {
                        if (itt.TempName != "paper" || Rand(6) != 1) continue;
                        var n = Facility.SpawnItem(itt.Name, itt.TempName, 1, 1, 1);
                        inv.PutInSlot(n, i);
                        break;
                    }
                    break;
                }
                break;
            case 18:
            {
                var at = ToWorld(r, -344, 176, 272);
                Facility.SpawnItem("Strange Note", "paper", at.X, at.Y, at.Z);
                break;
            }
            case 25:
                _970corpse = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(corpseAt.X, 0.35f, corpseAt.Z));
                _970corpse.Yaw = r.Angle - 200;
                _970corpse.ChangeTexture(1);
                _970corpse.SetFrame(80);
                _970corpse.State = 10;
                break;
            case 30:
            {
                if (inv == null) break;
                int i = Rand(0, inv.Slots.Length - 1);
                if (inv.Slots[i] is { } old) inv.RemoveItem(old);
                var note = Facility.SpawnItem("Strange Note", "paper", 1, 1, 1);
                inv.PutInSlot(note, i);
                break;
            }
            case 35:
                for (int i = 0; i <= 3; i++)
                    Decals.Spawn(this, 17, new Vector3(r.X + Rnd(-2, 2), 700 * RS, r.Z + Rnd(-2, 2)), 270, Rand(360), 0, 0.05f, 0.8f)?.Grow(0.0005f);
                break;
            case 40: Sfx.Play2D(this, @"SFX\radio\franklin4.ogg"); break;
            case 50:
                _970guard = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X + Mathf.Cos(Mathf.DegToRad(r.Angle + 90)) * 600 * RS, 0.35f, r.Z + Mathf.Sin(Mathf.DegToRad(r.Angle + 90)) * 600 * RS));
                _970guard.State = 7;
                break;
            case 52:
                _970guard?.QueueFree(); _970guard = null;
                break;
            case 60:
                Scp173?.SetTexture(@"GFX\npcs\173h.pt");
                break;
        }
    }
}
