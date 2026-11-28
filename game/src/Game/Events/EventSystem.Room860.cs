using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// SCP-860 (UpdateEvents Case "room860" and the QuickLoad part in Main.bb): the blue key opens the
/// wooden door into SCP-860-1's forest, 30 units up. Inside: forest steps, the fog, the monster's
/// spawns (more likely the longer you stay), falling off the map kills, and only the door you came
/// in by leads back out.
/// </summary>
public partial class EventSystem
{
    public static bool Force860;
    ForestBuilder? _forest;
    Npc860? _860;

    void BuildRoom860(RoomInstance r)
    {
        Node3D? Piece(string path, int obj, Vector3 scale, float yaw, bool solid)
        {
            if (!r.Objects.TryGetValue(obj, out var p)) return null;
            var m = ModelBuilder.Instantiate(GamePaths.Resolve(path));
            if (m == null) return null;
            m.Scale = scale * K;
            Node3D holder = solid ? new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 } : new Node3D();
            holder.Position = Units.FromBlitz(p.X, p.Y, p.Z);
            holder.Rotation = new Vector3(0, Mathf.DegToRad(yaw + r.Angle), 0);
            holder.AddChild(m);
            if (solid)
            {
                var faces = new System.Collections.Generic.List<Vector3>();
                ModelBuilder.AppendCollisionFaces(m, m.Transform, faces);
                if (faces.Count > 0)
                {
                    var cs = new ConcavePolygonShape3D { BackfaceCollision = true };
                    cs.SetFaces(faces.ToArray());
                    holder.AddChild(new CollisionShape3D { Shape = cs });
                }
            }
            AddChild(holder);
            return holder;
        }
        Piece(@"GFX\map\forest\door_frame.b3d", 2, new Vector3(45, 45, 80) * RS, 0, false);
        Piece(@"GFX\map\forest\door.b3d", 3, new Vector3(46, 45, 46) * RS, 0, true);
        Piece(@"GFX\map\forest\door.b3d", 4, new Vector3(46, 45, 46) * RS, 180, true);
        if (r.Extra.TryGetValue("forest", out var f) && f is Forest fr)
        {
            _forest = ForestBuilder.Build(this, fr, new Vector3(r.X, r.Y + 30, r.Z), Facility);
            _forest.Pivot.Visible = false;
        }
    }

    bool Room860(EventInstance e)
    {
        var r = e.Room;
        var fb = _forest;
        if (fb == null || !r.Extra.TryGetValue("forest", out var f) || f is not Forest fr) return true;
        if (_860 == null)
        {
            // QuickLoad: the monster is created once the room is loaded
            _860 = SpawnNpc<Npc860>(new Vector3(0, -110, 0), "SCP-860-2");
            _860.Forest = fb; _860.Grid = fr;
        }
        if (PlayerRoom != r) { fb.Pivot.Visible = false; return false; }

        if (e.State == 1)
        {
            // in the forest
            Player.CurrStepSFX = 2;
            if (Scp106 != null) Scp106.Idle = true;
            fb.Update(PC);
            if (Audio != null) Audio.EventMusic = (_860.State2 == 1 && _860.State > 1) || _860.State > 2 ? 12 : 9;
            if (!Player.Noclip)
            {
                if (PC.Y <= 28.5f) { Player.Kill(""); Player.BlinkTimer = -2; }
                else if (PC.Y > fb.PivotB.Y + 0.5f)
                {
                    var g = Player.GlobalPosition;
                    Player.GlobalPosition = new Vector3(g.X, g.Y + ((fb.PivotB.Y + 0.5f) - PC.Y) * K, g.Z);
                }
            }
            if (_860.State == 0 || _860.B.DistanceTo(PC) > 20)
            {
                float before = e.State3;
                e.State3 += 1 + Player.CurrSpeed;
                if (e.State3 % 500 < 10 && before % 500 > 490)
                {
                    if (e.State3 > 3000 - 500 * ScpcbD.Core.Difficulty.Aggressive && Rnd(0, 10000 + 500 * ScpcbD.Core.Difficulty.Aggressive) < e.State3)
                    {
                        _860.State = 2;
                        _860.PlaceAt(new Vector3(0, -110, 0));
                        e.State3 -= Rnd(1000, 2000 - 500 * ScpcbD.Core.Difficulty.Aggressive);
                    }
                    else
                    {
                        _860.State = 1;
                        _860.PlaceAt(new Vector3(0, -110, 0));
                    }
                }
            }
            for (int i = 0; i <= 1; i++)
            {
                if (fb.Door[i] is not { } door || B(door.GlobalPosition).DistanceTo(PC) >= 0.5f + 0.3f || !InView(door.GlobalPosition)) continue;
                if (Interaction != null) Interaction.EventHand = door;
                if (!ClickedThisTick()) continue;
                if (i == (int)e.State2)
                {
                    // back out into the facility
                    Player.BlinkTimer = -10;
                    Sfx.Play2D(this, @"SFX\Door\WoodenDoorOpen.ogg");
                    var o2 = Obj(e, 2);
                    float yaw = r.Angle + e.State2 * 180;
                    PutPlayer(o2.X - Mathf.Sin(Mathf.DegToRad(yaw)) * 1.5f, 0.5f, o2.Z + Mathf.Cos(Mathf.DegToRad(yaw)) * 1.5f);
                    Player.YawDeg = yaw;
                    e.State = 0; e.State3 = 0;
                    Player.CurrStepSFX = 0;
                    if (Atmosphere != null) Atmosphere.Outdoor = null;
                    if (Audio != null) Audio.EventMusic = -1;
                    fb.Pivot.Visible = false;
                }
                else
                {
                    Sfx.Play2D(this, @"SFX\Door\WoodenDoorBudge.ogg");
                    Messages.Show("The door will not budge.", 70 * 5);
                }
            }
            if (e.State == 1 && Atmosphere != null)
            {
                float x = Mathf.Max(1 - _860.State3 / 300f, 0.1f);
                var c = new Color(Mathf.Min(98 * x / 255f, 1), Mathf.Min(133 * x / 255f, 1), Mathf.Min(162 * x / 255f, 1));
                Atmosphere.Outdoor = (0.5f, 8.0f, c, Colors.White, 8.5f);
            }
            return false;
        }

        if (!WorldState.Contained106 && Scp106 != null) Scp106.Idle = false;
        fb.Pivot.Visible = false;
        var o3 = Obj(e, 3);
        if (new Vector2(o3.X - PC.X, o3.Z - PC.Z).Length() < 1.0f || Force860)
        {
            if (Interaction != null) Interaction.EventHand = RoomAnchor(e);
            if (!ClickedThisTick() && !Force860) return false;
            var sel = Inventory?.SelectedItem;
            if (Force860 && Inventory != null) { sel = Inventory.Slots.FirstOrDefault(x => x?.Data.Template.TempName == "scp860"); Inventory.SelectedItem = sel; }
            Force860 = false;
            if (sel == null)
            {
                Sfx.Play2D(this, @"SFX\Door\WoodenDoorBudge.ogg");
                Messages.Show("The door will not budge.", 5 * 70);
            }
            else if (sel.Data.Template.TempName == "scp860")
            {
                // through the door with the key: into the forest
                Sfx.Play2D(this, @"SFX\Door\WoodenDoorOpen.ogg");
                fb.Pivot.Visible = true;
                Inventory!.SelectedItem = null;
                Player.BlinkTimer = -10;
                e.State = 1; e.State3 = 0;
                _860.State = 0;
                float ang = Mathf.Wrap(YawTo(B(Player.Camera.GlobalPosition), new Vector3(r.X, 0, r.Z)) - r.Angle, 0, 360);
                int i = ang > 90 && ang < 270 ? 0 : 1;
                e.State2 = i == 0 ? 1 : 0;
                if (fb.Door[i] is { } door)
                {
                    var db = B(door.GlobalPosition);
                    float yaw = Mathf.RadToDeg(door.GlobalRotation.Y) - 180;
                    float ya = Mathf.DegToRad(yaw);
                    // MoveEntity -0.5, 0, 0.5 along the new facing
                    var off = new Vector3(Mathf.Cos(ya), 0, Mathf.Sin(ya)) * -0.5f + new Vector3(-Mathf.Sin(ya), 0, Mathf.Cos(ya)) * 0.5f;
                    PutPlayer(db.X + off.X, db.Y + 0.3f + 0.5f, db.Z + off.Z);
                    Player.YawDeg = yaw;
                }
            }
        }
        else ClickedThisTick();
        return false;
    }
}
