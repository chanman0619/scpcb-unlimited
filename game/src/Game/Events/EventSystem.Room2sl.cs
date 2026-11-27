using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// room2sl, the surveillance room: a wall of monitors (static feeds; the live camera screen is a
/// still until security cameras are ported), SCP-079's lever that locks the light containment
/// checkpoint (up at the start), and SCP-049's walk-in: a few seconds after the player looks at
/// the camera screen, 049 enters by the far door and patrols the room, with 079 working the doors.
/// </summary>
public partial class EventSystem
{
    sealed class SlScreens { public StandardMaterial3D Checkpoint = null!, Status008 = null!; }
    readonly Dictionary<RoomInstance, SlScreens> _slScreens = new();
    AudioStreamPlayer3D? _slVoice;

    /// <summary>LoadAnimTexture frame: the strip texture with the material's UVs narrowed to one frame.</summary>
    static void SetFrame(StandardMaterial3D m, bool checkpointStrip, int frame)
    {
        int frames = checkpointStrip ? 4 : 8;
        m.AlbedoTexture = TextureCache.Load(GamePaths.Resolve(checkpointStrip ? @"GFX\SL_monitors_checkpoint.jpg" : @"GFX\Sl_monitors.jpg"));
        m.Uv1Scale = new Vector3(1f / frames, 1, 1);
        m.Uv1Offset = new Vector3((float)frame / frames, 0, 0);
    }
    static void SlTex0(StandardMaterial3D m, int f) => SetFrame(m, true, f);
    static void SlTex1(StandardMaterial3D m, int f) => SetFrame(m, false, f);

    /// <summary>FillRoom's monitor wall: monitor.b3d at RoomScale*4.5*0.4 with a fullbright screen sprite each.</summary>
    void BuildRoom2slMonitors(RoomInstance r)
    {
        float scale = RS * 4.5f * 0.4f;
        var data = ModelBuilder.GetData(GamePaths.Resolve("GFX\\map\\monitor.b3d"));
        var screens = new SlScreens();
        for (int i = 0; i <= 14; i++)
        {
            if (i == 7 || !r.Objects.TryGetValue(i, out var o)) continue;
            float yaw = r.Angle + (i <= 2 ? 105 : i >= 12 ? 75 : 90);
            var mon = MakeProp("GFX\\map\\monitor.b3d", new Vector3(o.X, o.Y, o.Z), scale, 0, yaw);
            if (mon == null) continue;
            var box = MeshBox(mon.Model);
            var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            switch (i)
            {
                case 0: SlTex1(mat, 0); break;
                case 2: SlTex1(mat, 2); break;
                case 3: SlTex1(mat, 1); break;
                case 8: SlTex1(mat, 4); break;
                case 9: SlTex1(mat, 5); break;
                case 10: SlTex1(mat, 3); break;
                case 11: SlTex1(mat, 7); break;
                case 4: SlTex0(mat, 2); break;
                case 13: SlTex1(mat, 6); break;
                default: SlTex0(mat, 3); break;
            }
            if (i == 4) screens.Checkpoint = mat;
            if (i == 13) screens.Status008 = mat;
            var quad = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(box.X, box.Y) * scale * 0.95f * K }, MaterialOverride = mat };
            quad.Basis = ModelBuilder.BlitzEuler(0, yaw, 0);
            mon.Holder.AddChild(quad);
        }
        _slScreens[r] = screens;

        // the security camera in the hallway below, feeding the centre screen
        if (r.Objects.TryGetValue(23, out var cp) && r.Objects.TryGetValue(22, out var sp))
        {
            var sc = SecurityCam.Create(new Vector3(cp.X, cp.Y, cp.Z), r.Angle + 315, 20, 0);
            sc.Player = Player;
            sc.Close = () => PlayerRoom == r || Dist(r) < 6;
            AddChild(sc);
            var probe = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\monitor.b3d"));
            var mb = probe != null ? MeshBox(probe) : Vector3.One;
            probe?.QueueFree();
            sc.AddScreen(this, new Vector3(sp.X, sp.Y, sp.Z), r.Angle + 90, new Vector2(mb.X, mb.Y) * scale * 0.95f * K, scale);
        }
    }

    static Vector3 MeshBox(Node3D model)
    {
        Aabb box = default; bool any = false;
        void Visit(Node n, Transform3D t)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in n.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(model, Transform3D.Identity);
        return any ? box.Size : Vector3.One; // the prop scale lives on the model node itself, not its children
    }

    /// <summary>The pocket dimension exits reset 079's lever (EventState3 = 0, lever pitch 0).</summary>
    void ResetRoom2slLever()
    {
        if (Find("room2sl") is not { } esl) return;
        esl.State3 = 0;
        if (Facility.LeverByObj.TryGetValue((esl.Room, 19), out var l)) l.Pitch = 0;
        TurnCheckpointMonitorsOff(0);
    }

    bool Room2sl(EventInstance e)
    {
        var r = e.Room;
        var d0 = Facility.DoorFor(r.RoomDoors[0]);
        var d1 = Facility.DoorFor(r.RoomDoors[1]);

        // QuickLoadEvents: SCP-049 waits out of sight, the countdown arms when the player arrives
        if (PlayerRoom == r && e.State == 0)
        {
            if (Scp049 == null || !IsInstanceValid(Scp049))
            {
                var n = Spawn049(Obj(e, 7) + new Vector3(0, 5, 0));
                n.Yaw = r.Angle + 180;
                n.State = 0;
                n.PrevState = 2;
            }
            e.State = 1;
            if (e.State2 == 0) e.State2 = -(70 * 5);
        }

        var npc = Scp049 != null && IsInstanceValid(Scp049) ? Scp049 : null;
        if (e.State == 1 && npc != null)
        {
            if (e.State2 < 0)
            {
                if (e.State2 == -(70 * 5))
                {
                    // starts once the player looks at the camera screen (the screen pivot sits 0.28
                    // units inside the wall here, so the sight line starts just in front of it)
                    var scr = Obj(e, 22);
                    var cam = Player.Camera.GlobalPosition / K * new Vector3(1, 1, -1);
                    if (scr.DistanceTo(cam) < 5.0f && Visible(scr + (cam - scr).Normalized() * 0.5f, cam)) e.State2 = Mathf.Min(e.State2 + 1, 0);
                }
                else e.State2 = Mathf.Min(e.State2 + 1, 0);
            }
            else if (e.State2 == 0)
            {
                // enter by the adjacent door farther from the spawn pivot
                var o7 = Obj(e, 7);
                DoorInstance? far = null; float fd = -1;
                int seen = 0; DoorInstance? first = null; float firstD = 0;
                foreach (var ad in r.AdjDoor)
                {
                    if (ad == null) continue;
                    float d = new Vector3(ad.X, ad.Y, ad.Z).DistanceTo(o7);
                    if (seen++ == 0) { first = ad; firstD = d; } else { far = ad; fd = d; }
                }
                var pick = first != null && (far == null || firstD > fd) ? first : far;
                if (pick != null)
                {
                    var at = new Vector3(pick.X, o7.Y, pick.Z);
                    npc.PlaceAt(at);
                    npc.Yaw = YawTo(at, new Vector3(r.X, 0, r.Z));
                    float a = Mathf.DegToRad(npc.Yaw + 90);
                    npc.PlaceAt(at - new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                    var nb = npc.B;
                    npc.PathX = nb.X; npc.PathZ = nb.Z;
                    npc.State = 5;
                    npc.Idle = 0;
                    e.State2 = 1;
                }
            }
            else if (e.State2 == 1)
            {
                if (npc.PathStatus != 1) npc.PathStatus = npc.FindPathTo(Obj(e, 15));
                else e.State2 = 2;
            }
            else if (e.State2 == 2)
            {
                if (npc.PathStatus != 1) { npc.State3 = 1; e.State2 = 3; npc.PathTimer = 0; }
                else if (d0 != null && d1 != null && npc.GlobalPosition.DistanceTo(d0.GlobalPosition) / K < 5.0f)
                {
                    // SCP-079 opens the way for it
                    d0.Locked = true; d1.Locked = true;
                    if (npc.Reload == 0) { Sfx.Play2D(this, "SFX\\Door\\DoorOpen079.ogg"); npc.Reload = 1; }
                    if (!d0.Open) { d0.Open = true; Sfx.Play3D(d0, $"SFX\\Door\\DoorOpen{Rand(1, 3)}.ogg"); }
                    if (!d1.Open) { d1.Open = true; Sfx.Play3D(d1, $"SFX\\Door\\DoorOpen{Rand(1, 3)}.ogg"); }
                }
                if (npc.State != 5) e.State2 = 7;
            }
            else if (e.State2 == 3)
            {
                if (npc.State != 5) e.State2 = 7;
                if (npc.SeesPlayerPublic(true) == 2) e.State2 = 4;
                if (npc.PathStatus != 1)
                {
                    if (npc.PathTimer == 0)
                    {
                        // a line between legs of the patrol
                        string? line = npc.PrevState == 1 ? "SFX\\SCP\\049\\Room2SL1.ogg" : npc.PrevState == 2 && npc.State3 == 3 ? "SFX\\SCP\\049\\Room2SL2.ogg" : null;
                        if (line != null)
                        {
                            if (_slVoice == null || !IsInstanceValid(_slVoice)) _slVoice = Sfx.Play3D(npc, line, 10);
                            else if (!_slVoice.Playing) { npc.PathTimer = 1; _slVoice = null; }
                        }
                        else if (npc.PrevState == 2 && npc.Frame >= 1118) npc.PathTimer = 1;
                    }
                    else
                    {
                        switch ((int)npc.State3)
                        {
                            case 1: npc.PathStatus = npc.FindPathTo(Obj(e, 16)); npc.PrevState = 1; break;
                            case 2: npc.PathStatus = npc.FindPathTo(Obj(e, 15)); npc.PrevState = 2; break;
                            case 3: npc.PathStatus = npc.FindPathTo(Obj(e, 17)); npc.PrevState = 2; break;
                            case 4: npc.PathStatus = npc.FindPathTo(new Vector3(npc.PathX, 0.1f, npc.PathZ)); npc.PrevState = 2; break;
                            case 5: e.State2 = 5; break;
                        }
                        npc.PathTimer = 0;
                        npc.State3 += 1;
                    }
                }
            }
            else if (e.State2 == 4)
            {
                if (npc.State != 5) { e.State2 = 7; npc.State3 = 6; }
            }
            else if (e.State2 == 5)
            {
                // done: it leaves for a room 15-30 units away
                npc.State = 2;
                var nb = npc.B;
                foreach (var r2 in Facility.Layout.Rooms)
                {
                    if (r2 == PlayerRoom) continue;
                    float d = new Vector3(r2.X, r2.Y, r2.Z).DistanceTo(nb);
                    if (d < CbAtmosphere.HideDistance * 2 && d > CbAtmosphere.HideDistance)
                    {
                        npc.PathStatus = npc.FindPathTo(new Vector3(r2.X, r2.Y, r2.Z));
                        npc.PathTimer = 0;
                        if (npc.PathStatus == 1) e.State2 = 6;
                        break;
                    }
                }
            }
            else if (e.State2 == 6)
            {
                if (npc.SeesPlayerPublic(true) > 0 || npc.State2 > 0) e.State2 = 7;
                else
                {
                    if (PlayerRoom == r && Audio != null) Audio.EventMusic = 20;
                    if (npc.PathStatus != 1)
                    {
                        npc.Idle = 70 * 60;
                        npc.PlaceAt(new Vector3(0, 500, 0));
                        e.State2 = 7;
                    }
                }
            }

            if (d0 != null)
            {
                if (e.State2 < 7)
                {
                    if (e.State2 > 2)
                    {
                        float doorY = d0.GlobalPosition.Y / K;
                        if (Mathf.Abs(doorY - npc.B.Y) > 1.0f)
                        {
                            if (Mathf.Abs(doorY - PB.Y - 0.3f) < 1.0f && d0.Open)
                            {
                                // 079 shuts the hallway door on the player while 049 is upstairs
                                d0.Open = false; d0.FastOpen = 1;
                                Sfx.Play2D(this, "SFX\\Door\\DoorClose079.ogg");
                            }
                        }
                        else if (!d0.Open) OpenBy079(d0);
                    }
                }
                else if (!d0.Open) OpenBy079(d0);
            }
        }

        if (PlayerRoom == r)
        {
            // 079's lever: up locks the light containment checkpoint
            var lever = Facility.LeverByObj.GetValueOrDefault((r, 19));
            e.State3 = lever != null && lever.On ? 1 : 0;
            if (_slScreens.TryGetValue(r, out var scr))
            {
                if (e.State3 == 1) { UpdateCheckpointMonitors(0); SlTex0(scr.Checkpoint, _monitorTimer[0] < 50 ? 1 : 2); }
                else { TurnCheckpointMonitorsOff(0); SlTex0(scr.Checkpoint, 0); }
            }
        }
        if (_slScreens.TryGetValue(r, out var s2) && Find("008") is { } e008)
        {
            if (e008.State == 2) SlTex0(s2.Status008, 3); else SlTex1(s2.Status008, 6);
        }
        else if (_slScreens.TryGetValue(r, out var s3) && Find("008") == null) SlTex0(s3.Status008, 3);
        return false;
    }

    void OpenBy079(DoorNode d)
    {
        d.FastOpen = 0;
        d.Open = true;
        Sfx.Play3D(d, $"SFX\\Door\\DoorOpen{Rand(1, 3)}.ogg");
        Sfx.Play2D(this, "SFX\\Door\\DoorOpen079.ogg");
    }

    bool Visible(Vector3 a, Vector3 b) =>
        GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer,
            new Godot.Collections.Array<Rid> { Player.GetRid() })).Count == 0;
}
