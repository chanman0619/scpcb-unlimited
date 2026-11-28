using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game.Events;

/// <summary>
/// room012: SCP-012, "A Bad Composition". Coming near the lower door opens it and lowers the
/// platform; anyone who can see the composition (without a heavy gas mask or hazmat suit) is pulled
/// to it and, over 86 seconds, writes on it in their own blood until they die. Looking away lets
/// the player get back to the door.
/// </summary>
public partial class EventSystem
{
    Node3D? _012Platform;
    Node3D? _012Sheet;
    MeshInstance3D? _012Light;
    AudioStreamPlayer3D? _012Music, _012Music2;
    AudioStreamPlayer? _012Voice;
    float _012Base;

    void Build012(RoomInstance r)
    {
        if (!r.Objects.TryGetValue(2, out var o2)) return;
        _012Base = o2.Y;
        _012Platform = SolidProp("GFX\\map\\room012_2.b3d", new Vector3(o2.X, o2.Y, o2.Z), RS, r.Angle, true);
        if (_012Platform != null && ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\room012_3.b3d")) is { } sheet)
        {
            sheet.Scale = Vector3.One * RS * K;
            _012Platform.AddChild(sheet);
            _012Sheet = sheet;
            Paint012(0);
        }
        if (r.Objects.TryGetValue(3, out var o3))
        {
            _012Light = MakeSprite("GFX\\light2.jpg", new Vector3(o3.X, o3.Y, o3.Z), 0.015f, 0.015f, null, true, false);
            _012Light.Visible = false;
        }
    }

    /// <summary>EntityTexture(Objects[4], scp-012_N.jpg, 0, 1): the composition, more of it in blood each time.</summary>
    void Paint012(int n)
    {
        if (_012Sheet == null) return;
        var tex = TextureCache.Load(GamePaths.Resolve($"GFX\\map\\scp-012_{n}.jpg"));
        void Visit(Node node)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    var m = mi.Mesh.SurfaceGetMaterial(s);
                    if (m is ShaderMaterial sm) { var c = (ShaderMaterial)sm.Duplicate(); c.SetShaderParameter("diffuse_tex", tex); mi.SetSurfaceOverrideMaterial(s, c); }
                    else if (m is StandardMaterial3D st) { var c = (StandardMaterial3D)st.Duplicate(); c.AlbedoTexture = tex; mi.SetSurfaceOverrideMaterial(s, c); }
                }
            foreach (var c in node.GetChildren()) Visit(c);
        }
        Visit(_012Sheet);
    }

    bool Room012(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom != r) return false;
        var d0 = Facility.DoorFor(r.RoomDoors[0]);
        if (e.State == 0)
        {
            if (d0 != null && d0.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 2.5f && DoorNode.RemoteDoorOn)
            {
                ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A012);
                Sfx.Play2D(this, "SFX\\Horror\\Horror7.ogg");
                Sfx.Play3D(d0, "SFX\\Interact\\LeverFlip.ogg");
                e.State = 1;
                d0.Locked = false; d0.Use(null, false); d0.Locked = true;
            }
            return false;
        }

        var o3 = Obj(e, 3);
        LoopAt(ref _012Music, _012Light, "SFX\\Music\\012Golgotha.ogg", 5, 1);
        // the platform comes down
        if (e.State < 90) e.State = Units.CurveValue(90, e.State, 500);
        if (_012Platform != null)
        {
            var pb = B(_012Platform.GlobalPosition);
            _012Platform.GlobalPosition = Units.FromBlitz(pb.X, (-130 - 448 * Mathf.Sin(Mathf.DegToRad(e.State))) * RS, pb.Z);
        }
        // the light blinks
        e.State2 += 1;
        if (_012Light != null) _012Light.Visible = e.State2 < 250;
        if (e.State2 > 300) e.State2 = 200;

        if (Player.Wearing714 != 0 || Player.WearingGasMask >= 3 || Player.WearingHazmat >= 3) return false;
        var target = _012Platform != null ? B(_012Platform.GlobalPosition) : Obj(e, 2);
        var cam = B(Player.Camera.GlobalPosition);
        var pl = PB;
        if (Visible(target + (cam - target).Normalized() * 0.3f, cam))
        {
            // drawn to it
            // the second track swells as the player writes
            LoopAt(ref _012Music2, _012Light, @"SFX\Music\012.ogg", 10, e.State3 / (86f * 70f));
            float smooth = 80 - e.State3 / 200f;
            Player.YawDeg = CurveAngle(YawTo(pl, target), Player.YawDeg, smooth);
            float pitch = -Mathf.RadToDeg(Mathf.Atan2(target.Y - 0.05f - cam.Y, new Vector2(target.X - cam.X, target.Z - cam.Z).Length())) + 25;
            Player.PitchDeg = CurveAngle(pitch, Player.PitchDeg, smooth);
            float dist = new Vector2(pl.X - target.X, pl.Z - target.Z).Length();
            if (dist < 0.6f)
            {
                Player.ForceMove = 0;
                float before = e.State3;
                e.State3 = Mathf.Min(e.State3 + 1, 86 * 70);
                bool At(float s) => e.State3 > s * 70 && before <= s * 70;
                if (At(1)) _012Voice = Sfx.Play2D(this, "SFX\\SCP\\012\\Speech1.ogg");
                else if (At(13)) { Messages.Show("You start pushing your nails into your wrist, drawing blood.", 7 * 70); Player.Injuries += 0.5f; Sfx.Play2D(this, "SFX\\SCP\\012\\Speech2.ogg"); }
                else if (At(31)) { Paint012(1); Messages.Show("You tear open your left wrist and start writing on the composition with your blood.", 7 * 70); Player.Injuries = Mathf.Max(Player.Injuries, 1.5f); Sfx.Play2D(this, $"SFX\\SCP\\012\\Speech{Rand(3, 4)}.ogg"); }
                else if (At(49)) { Messages.Show("You push your fingers deeper into the wound.", 8 * 70); Player.Injuries += 0.3f; Sfx.Play2D(this, "SFX\\SCP\\012\\Speech5.ogg"); }
                else if (At(63)) { Paint012(2); Player.Injuries += 0.5f; Sfx.Play2D(this, "SFX\\SCP\\012\\Speech6.ogg"); }
                else if (At(74))
                {
                    Paint012(3);
                    Messages.Show("You rip the wound wide open. Grabbing scoops of blood pouring out.", 7 * 70);
                    Player.Injuries += 0.8f;
                    Sfx.Play2D(this, "SFX\\SCP\\012\\Speech7.ogg");
                    Player.Crouch = true;
                    Decals.Spawn(this, 17, new Vector3(pl.X, -768 * RS + 0.01f, pl.Z), 90, Rnd(0, 360), 0, 0.45f);
                }
                else if (At(85))
                    Player.Kill("Subject D-9341 found in a pool of blood next to SCP-012. Subject seems to have ripped open his wrists and written three extra lines to the composition before dying of blood loss.");
                Player.YawDeg = CurveAngle(Player.YawDeg + Mathf.Sin(Mathf.DegToRad(e.State3 * (e.State3 / 2000f))) * (e.State3 / 300f), Player.YawDeg, 80);
            }
            else
            {
                // the legs follow the eyes
                float angle = Mathf.Wrap(YawTo(pl, target) - Player.YawDeg, 0, 360);
                if (angle < 40) Player.ForceMove = (40 - angle) * 0.02f;
                else if (angle > 310) Player.ForceMove = (40 - Mathf.Abs(360 - angle)) * 0.02f;
                else Player.ForceMove = 0;
            }
        }
        else
        {
            Player.ForceMove = 0;
            // out of sight: back toward the door
            if (d0 != null)
            {
                var db = B(d0.GlobalPosition);
                if (new Vector2(pl.X - db.X, pl.Z - db.Z).Length() < 4.5f && pl.Y + 0.3f < -2.5f)
                {
                    Player.PitchDeg = CurveAngle(0, Player.PitchDeg, 100);
                    Player.YawDeg = CurveAngle(YawTo(pl, db), Player.YawDeg, 150);
                    float angle = Mathf.Wrap(YawTo(pl, db) - Player.YawDeg, 0, 360);
                    if (angle < 40) Player.ForceMove = (40 - angle) * 0.008f;
                    else if (angle > 310) Player.ForceMove = (40 - Mathf.Abs(360 - angle)) * 0.008f;
                }
            }
        }
        return false;
    }
}
