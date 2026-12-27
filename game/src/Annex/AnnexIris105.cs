using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-105's photographs (user design 2026-12-16). Walking with Omega-7, Iris photographs the key places the pack
/// comes across (junctions, checkpoints, offices, the gates...) with SCP-105-B. She holds at most ten Polaroids. While
/// she lives she watches through all of them: anyone she can grab who is in a photograph's frame - inside its angle of
/// view, in its line of sight - draws her hand. It comes out of the air where the photograph was taken: a woman's
/// hand, many times life size, reaching for them. Get out of the frame before it closes and it withdraws; get caught
/// and it pulls you back through the photograph to her, where Omega-7 (the agents, Able) kill you.
/// She grabs the player, Class-D (who run from the hand) and SCPs that can be killed - never the ones that can't
/// (173, 049, 106, 096...). A photograph that hasn't caught anyone in a while she throws away: it lies where she
/// dropped it, and picked up it shows the place she has stopped watching.
/// While Able is off his collar she's running for her life and watches nothing.
/// </summary>
public static partial class AnnexIris105
{
    public const int MaxPhotos = 10;
    /// <summary>The angle of view (degrees, full) and reach (metres) of a photograph's frame.</summary>
    const float Fov = 54, Range = 24;
    static readonly float DiscardAfter = 70 * (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--105discard=")) is { } d ? float.Parse(d[13..], System.Globalization.CultureInfo.InvariantCulture) : 180);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    public sealed class Photo
    {
        public Vector3 Eye, Dir;
        public Sim.Map.RoomInstance? Room;
        public string Place = "";
        public float Idle;          // ticks since it last caught anyone
        public ImageTexture? Pic;
        public SubViewport? Shooting;
        /// <summary>SCP-096's face is in the frame: looking at the picture sets it off (user 2026-12-17).</summary>
        public bool Has096;
        public int ShootFrames;
        public bool Watches(Vector3 p, Annex a)
        {
            var v = p - Eye;
            float d = v.Length();
            if (d > Range || d < 3.5f) return false;   // too close: the hand has no room (and she's right there)
            if (Mathf.RadToDeg(v.AngleTo(Dir)) > Fov / 2) return false;
            var q = Ray.Q(Eye, p, 1u | DoorNode.DoorLayer);
            return a.GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
        }
    }

    public static readonly List<Photo> Photos = new();
    static readonly List<Hand> _hands = new();
    /// <summary>Rooms photographed and thrown away lately: not photographed again for a while (the point of finding the
    /// Polaroid is that she isn't watching there).</summary>
    static readonly Dictionary<Sim.Map.RoomInstance, float> _dropped = new();
    static float _cool, _shootT = -1, _flash;
    static OmniLight3D? _flashLight;
    static Node3D? _camProp;
    static int _seq;

    public static void Reset()
    {
        foreach (var h in _hands) if (GodotObject.IsInstanceValid(h)) h.QueueFree();
        _hands.Clear();
        foreach (var p in Photos) if (p.Shooting != null && GodotObject.IsInstanceValid(p.Shooting)) p.Shooting.QueueFree();
        Photos.Clear(); _dropped.Clear(); _executions.Clear(); ShotQueue.Clear(); _grace.Clear(); _lastShotAt = null;
        if (_camProp != null && GodotObject.IsInstanceValid(_camProp)) _camProp.QueueFree();
        if (_print != null && GodotObject.IsInstanceValid(_print)) _print.QueueFree();
        _ranks.Clear(); _listed = false;
        _cool = 0; _shootT = -1; _flash = 0; _flashLight = null; _camProp = null; _print = null;
    }

    /// <summary>She's stopped to take a photograph (the pack walks on; she catches up).</summary>
    public static bool Busy => _shootT >= 0;

    static NpcHuman? Iris => AnnexOmega7.IrisUp ? AnnexOmega7.Iris : null;
    static Vector3 Feet(NpcHuman n) => n.GlobalPosition + Vector3.Down * 0.64f;
    static Vector3 EyeOf(NpcHuman n) => Feet(n) + Vector3.Up * 1.42f;
    static Vector3 Fwd(float yawDeg) { float y = Mathf.DegToRad(yawDeg); return new Vector3(-Mathf.Sin(y), 0, -Mathf.Cos(y)); }

    // ---------------------------------------------------------------- the key places

    static readonly string[] Landmarks = { "checkpoint", "gatea", "gateb", "exit1", "cafeteria", "ccont", "room2sl", "lifts", "servers", "tram", "scps2", "medibay", "room1123" };   // points of interest

    /// <summary>Places worth finding again, but a big map has dozens of each: with the three-way junctions, or her film goes on them.</summary>
    static readonly string[] Common = { "offices", "toilets", "lockroom", "archive" };

    /// <summary>How much she wants a photograph of a place (user 2026-12-26: "always prioritize pictures of 4-way branch
    /// points, gates, checkpoint entrances, points of interest, and tram zones over other places"): 2 for those, 1 for a
    /// three-way junction, 0 for the rest. Entrance zones, and the checkpoints that lead into them (a checkpoint counts
    /// with the zone below).</summary>
    public static int Rank(Sim.Map.RoomInstance r)
    {
        if (_ranks.TryGetValue(r, out int k)) return k;
        string n = r.Template.Name;
        bool cp = n.StartsWith("checkpoint");
        if (r.Zone != 3 && !(cp && r.Adjacent.Any(x => x?.Zone == 3))) k = 0;
        else if (cp || r.Template.Shape == Formats.RoomShape.Room4 || Hub(r) || r.Extra.ContainsKey("gate") || Landmarks.Any(l => n.Contains(l))) k = 2;
        else k = r.Template.Shape == Formats.RoomShape.Room3 || Common.Any(l => n.Contains(l)) ? 1 : 0;
        return _ranks[r] = k;
    }
    static readonly Dictionary<Sim.Map.RoomInstance, int> _ranks = new();
    static bool Hub(Sim.Map.RoomInstance r) => Sim.Map.TramHubSpecs.Is(r.Template.Name);
    /// <summary>The same place to her: the same room, or another quarter of the same tram hall.</summary>
    static bool Same(Sim.Map.RoomInstance? p, Sim.Map.RoomInstance r) => p == r || (p != null && Hub(p) && Hub(r) && Mathf.Abs(p.X - r.X) < 12 && Mathf.Abs(p.Z - r.Z) < 12);

    /// <summary>A key place she'd photograph now: not in a photograph she holds, nor one she threw away lately.</summary>
    public static bool Wanted(Sim.Map.RoomInstance r) => Rank(r) > 0 && !_dropped.Keys.Any(k => Same(k, r)) && !Photos.Any(p => Same(p.Room, r));

    /// <summary>Whether she takes one here now: a priority place always (giving up a junction's photograph if she has no
    /// film left); a junction only when nothing better is left in its zone.</summary>
    static bool Takes(Annex a, NpcHuman iris, Sim.Map.RoomInstance r)
    {
        if (!Wanted(r)) return false;
        if (Rank(r) == 1) return Photos.Count < MaxPhotos && !a.Facility.Layout.Rooms.Any(o => o.Region == r.Region && Rank(o) == 2 && Wanted(o));
        if (Photos.Count < MaxPhotos) return true;
        if (Photos.Find(p => p.Room != null && Rank(p.Room) == 1 && !_hands.Any(h => h.From == p)) is not { } spare) return false;
        Discard(a, iris, spare);
        return true;
    }

    /// <summary>Test (--105places): every place she'd photograph, by priority.</summary>
    static void ListPlaces(Annex a)
    {
        foreach (var g in a.Facility.Layout.Rooms.Where(r => Rank(r) > 0).GroupBy(r => (Rank(r), PlaceName(r))).OrderByDescending(g => g.Key.Item1).ThenBy(g => g.Key.Item2))
            GD.Print($"[105] rank {g.Key.Item1}: {g.Count()} x {g.Key.Item2} ({string.Join(", ", g.Select(r => r.Template.Name).Distinct().Take(6))})");
        var at = a.Facility.Layout.Rooms.First(r => Rank(r) == 1);
        var list = AnnexOmega7.PatrolList(new Vector3(at.X, 0, at.Z));
        GD.Print("[105] patrol order: " + string.Join(" ", list.Select(p => a.Facility.Layout.Rooms.Where(r => r.X == p.X && r.Z == p.Z).Select(Rank).DefaultIfEmpty(-1).Max())));
    }

    public static string PlaceName(Sim.Map.RoomInstance? r)
    {
        if (r == null) return "the annex corridor";
        string n = r.Template.Name;
        if (n.Contains("checkpoint")) return "the checkpoint";
        if (n.Contains("gatea")) return "the Gate A entrance";
        if (n.Contains("exit1")) return "the Gate B exit";
        if (n.Contains("cafeteria")) return "the cafeteria";
        if (n.Contains("offices")) return "the offices";
        if (n.Contains("ccont")) return "the control room";
        if (n.Contains("room2sl")) return "the surveillance room";
        if (n.Contains("lifts")) return "the lifts";
        if (n.Contains("toilets")) return "the toilets";
        if (n.Contains("lockroom")) return "the lock room";
        if (n.Contains("archive")) return "the archive";
        if (n.Contains("servers")) return "the server room";
        if (n.Contains("tram")) return "the tram hub";
        return r.Template.Shape == Formats.RoomShape.Room4 ? "a four-way junction" : "a junction";
    }

    // ---------------------------------------------------------------- the tick

    public static void Tick(Annex a, float ft)
    {
        // hands live on even if she dies mid-reach: they let go
        for (int i = _hands.Count - 1; i >= 0; i--) if (!GodotObject.IsInstanceValid(_hands[i])) _hands.RemoveAt(i);
        foreach (var k in _dropped.Keys.ToList()) if ((_dropped[k] -= ft) <= 0) _dropped.Remove(k);
        foreach (var k in _grace.Keys.ToList()) if (!GodotObject.IsInstanceValid(k) || (_grace[k] -= ft) <= 0) _grace.Remove(k);
        TickFlash(ft);
        TickExecutions(a, ft);
        foreach (var p in Photos) FinishShot(p);
        var iris = Iris;
        if (!_listed && iris != null && Log && System.Array.IndexOf(CmdArgs.All, "--105places") >= 0) { _listed = true; ListPlaces(a); }
        if (Log && Engine.GetPhysicsFrames() % 140 == 0 && iris != null) GD.Print($"[105] iris at {iris.GlobalPosition:0.0} yaw {iris.Yaw:0} photos {Photos.Count} hands {_hands.Count} player {a.Player.GlobalPosition:0.0} yaw {a.Player.YawDeg:0}");
        if (iris == null || AnnexAble.Rampage)
        {
            foreach (var h in _hands) h.LetGo();
            if (_shootT >= 0) { _shootT = -1; EndShot(iris); }
            return;
        }
        bool own = !AnnexOmega7.IrisPuppeted;   // on SCP-010-1's remote she photographs only when told to
        if (own && _shootT < 0 && ShotQueue.Count > 0 && Photos.Count < MaxPhotos) ShootNow(a, ShotQueue.Dequeue());
        // the test wing has no rooms: every so far along the corridor she turns and photographs the way she came
        if (own && AnnexOmega7.InWing(a, iris.GlobalPosition))
        {
            if (_lastShotAt is not { } ls) _lastShotAt = iris.GlobalPosition;
            else if (_shootT < 0 && (_cool -= 0) <= 0 && Photos.Count < MaxPhotos && iris.GlobalPosition.DistanceTo(ls) > 14)
            {
                var back = ls - iris.GlobalPosition; back.Y = 0;
                _lastShotAt = iris.GlobalPosition;
                ShootNow(a, iris.GlobalPosition + back.Normalized() * 12 + Vector3.Up * 0.4f);
            }
        }
        TickShooting(a, iris, ft);
        // the photographs: watched, and thrown away when nothing's turned up in them
        for (int i = Photos.Count - 1; i >= 0; i--)
        {
            var p = Photos[i];
            p.Idle += ft;
            if (p.Idle > DiscardAfter && !_hands.Any(h => h.From == p)) { Discard(a, iris, p); continue; }
        }
        if (Engine.GetPhysicsFrames() % 6 == 0) Watch(a);
        // a key place, not yet photographed: she stops and takes it
        if ((_cool -= ft) <= 0 && own && _shootT < 0 && Engine.GetPhysicsFrames() % 20 == 0
            && a.Facility.RoomAt(iris.GlobalPosition) is { } room && Takes(a, iris, room))
            StartShot(iris, room.Template.Name);
    }

    /// <summary>Test / the test wing (no rooms there): she photographs now, looking along 'dir' (or at the room).</summary>
    public static void ShootNow(Annex a, Vector3? lookAt = null)
    {
        if (Iris is not { } iris || Photos.Count >= MaxPhotos) return;
        if (lookAt is { } at) { var d = at - iris.GlobalPosition; iris.Yaw = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); }
        _lookAt = lookAt;
        StartShot(iris, "test");
    }
    static bool _listed;
    static Vector3? _lookAt, _lastShotAt;
    /// <summary>Photographs to take, one after another (the test wing: both ways along the corridor).</summary>
    public static readonly Queue<Vector3> ShotQueue = new();

    // ---------------------------------------------------------------- taking a photograph

    static void StartShot(NpcHuman iris, string why)
    {
        _shootT = 0;
        _cool = 70 * 5;
        if (Log) GD.Print($"[105] photographing ({why}) at {iris.GlobalPosition:0.0}");
    }

    /// <summary>The 1.4 s of taking it: she stands, lifts the camera to her eye, the flash and the shutter, the print
    /// whirring out.</summary>
    static void TickShooting(Annex a, NpcHuman iris, float ft)
    {
        if (_shootT < 0) return;
        float was = _shootT;
        _shootT += ft;
        var room = a.Facility.RoomAt(iris.GlobalPosition);
        // facing the room's middle (or what the test asked), held still
        Vector3 look = _lookAt ?? (room != null ? Units.FromBlitz(room.X, iris.GlobalPosition.Y / Units.BlitzToMeters, room.Z) : iris.GlobalPosition + Fwd(iris.Yaw) * 4);
        var dl = look - iris.GlobalPosition; dl.Y = 0;
        if (dl.Length() > 1.5f) iris.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(iris.Yaw), Mathf.Atan2(-dl.X, -dl.Z), 0.2f));
        else if (AnnexOmega7.Lead is { } l) iris.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(iris.Yaw), Mathf.DegToRad(l.Yaw), 0.2f));
        iris.Animate(210, 235, 0.1f);
        CameraProp(a, iris);
        if (was < 30 && _shootT >= 30)
        {
            Sfx.Play3D(iris, AnnexMesh.AssetPath("polaroid105.wav"), 10);
        }
        if (was < 57 && _shootT >= 57)
        {
            // the flash, and the picture
            _flash = 1;
            var eye = EyeOf(iris);
            var dir = Fwd(iris.Yaw);
            if (_lookAt is { } la) { dir = (la - eye); dir.Y = Mathf.Clamp(dir.Y, -0.3f * dir.Length(), 0.3f * dir.Length()); dir = dir.Normalized(); }
            else dir = (dir + Vector3.Down * 0.08f).Normalized();
            var p = new Photo { Eye = eye, Dir = dir, Room = room, Place = PlaceName(room) };
            Photos.Add(p);
            p.Shooting = Shoot(a, eye, dir);
            if (Log) GD.Print($"[105] photo {Photos.Count}/{MaxPhotos}: {p.Place}");
            if (_flashLight == null || !GodotObject.IsInstanceValid(_flashLight))
            {
                _flashLight = new OmniLight3D { LightColor = new Color(0.95f, 0.97f, 1f), OmniRange = 9, ShadowEnabled = false };
                a.AddChild(_flashLight);
            }
            _flashLight.GlobalPosition = eye + dir * 0.3f;
        }
        if (_shootT > 98) { _shootT = -1; _lookAt = null; EndShot(iris); }
    }

    static void TickFlash(float ft)
    {
        if (_flashLight == null || !GodotObject.IsInstanceValid(_flashLight)) return;
        _flash = Mathf.Max(0, _flash - 0.12f * ft);
        _flashLight.LightEnergy = 7 * _flash;
        _flashLight.Visible = _flash > 0;
    }

    static Node3D? _print;

    /// <summary>Taking the picture (user 2026-12-16): SCP-105-B in both hands, raised from her chest to her eye
    /// (her arms on it by IK), held while she frames it, a jolt at the flash; the print slides out of its front, her
    /// right hand pulls it free and flaps it at her side while the left lowers the camera; then both arms down.</summary>
    static void CameraProp(Annex a, NpcHuman iris)
    {
        if (_camProp == null || !GodotObject.IsInstanceValid(_camProp))
        {
            _camProp = new Node3D { Name = "Camera105B" };
            a.AddChild(_camProp);
            var black = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.065f), 0.6f);
            // the One Step: a wedge-ish box, the lens on the front, the viewfinder on top, the rainbow stripe
            AnnexMesh.Box(_camProp, Vector3.Zero, new Vector3(0.12f, 0.1f, 0.14f), black);
            AnnexMesh.Box(_camProp, new Vector3(0, 0.062f, 0.03f), new Vector3(0.05f, 0.025f, 0.05f), black);
            AnnexMesh.Cyl(_camProp, new Vector3(0, 0.012f, -0.078f), 0.026f, 0.016f, AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.3f), new Vector3(90, 0, 0), 16);
            AnnexMesh.Cyl(_camProp, new Vector3(0, 0.012f, -0.0865f), 0.017f, 0.002f, AnnexMesh.Solid(new Color(0.25f, 0.3f, 0.38f), 0.1f), new Vector3(90, 0, 0), 16);
            Color[] stripe = { new(0.85f, 0.15f, 0.1f), new(0.95f, 0.55f, 0.1f), new(0.95f, 0.85f, 0.15f), new(0.2f, 0.6f, 0.25f), new(0.15f, 0.35f, 0.75f) };
            for (int i = 0; i < stripe.Length; i++) AnnexMesh.Box(_camProp, new Vector3(0.033f + i * 0.0062f, -0.005f, -0.0712f), new Vector3(0.0058f, 0.085f, 0.002f), AnnexMesh.Solid(stripe[i], 0.6f));
            _print = new Node3D { Name = "Print" };
            a.AddChild(_print);
            AnnexMesh.Box(_print, Vector3.Zero, new Vector3(0.088f, 0.0015f, 0.107f), AnnexMesh.Solid(new Color(0.93f, 0.92f, 0.87f), 0.8f));
            AnnexMesh.Box(_print, new Vector3(0, 0.0012f, -0.008f), new Vector3(0.079f, 0.001f, 0.079f), AnnexMesh.Solid(new Color(0.16f, 0.15f, 0.14f), 0.4f));
        }
        float t = _shootT;
        var fwd = Fwd(iris.Yaw); var right = fwd.Cross(Vector3.Up); var up = Vector3.Up;
        var feet = Feet(iris);
        var chest = feet + up * 1.2f + fwd * 0.3f;
        var face = feet + up * 1.585f + fwd * 0.14f;
        float raise = Mathf.SmoothStep(0, 1, Mathf.Clamp(t / 20, 0, 1));
        float lower = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 72) / 14, 0, 1));
        var cam = chest.Lerp(face, raise * (1 - lower));
        // the jolt of the flash, and a breath of sway while she frames it
        if (t > 57 && t < 66) cam += up * 0.012f * Mathf.Sin((t - 57) / 9 * Mathf.Pi);
        if (t > 20 && t < 57) cam += right * 0.004f * Mathf.Sin(t * 0.12f);
        float away = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 86) / 12, 0, 1));    // arms dropping at the end
        _camProp.Visible = away < 0.95f;
        _camProp.GlobalPosition = cam;
        _camProp.LookAt(cam + fwd + Vector3.Down * 0.05f * (1 - raise * (1 - lower)), Vector3.Up);
        // the print: out of the slot under the lens, pulled free by the right hand, flapped dry at her side
        float eject = Mathf.Clamp((t - 58) / 12, 0, 1);
        bool held = t >= 72;
        var rightHold = chest + right * 0.17f + up * (0.0f + 0.03f * Mathf.Sin(t * 0.9f)) - fwd * 0.08f;
        _print!.Visible = t > 58 && away < 0.95f;
        if (!held)
        {
            _print.GlobalPosition = _camProp.ToGlobal(new Vector3(0, -0.035f, -0.04f - 0.07f * eject));
            _print.GlobalBasis = _camProp.GlobalBasis;
        }
        else
        {
            var at = (_camProp.ToGlobal(new Vector3(0, -0.035f, -0.11f))).Lerp(rightHold, Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 72) / 8, 0, 1)));
            _print.GlobalPosition = at;
            _print.GlobalBasis = new Basis(right, 1.2f + 0.25f * Mathf.Sin(t * 0.9f)) * new Basis(Vector3.Up, Mathf.DegToRad(iris.Yaw));
        }
        // her hands on it
        var rHand = held ? (cam + right * 0.065f - up * 0.02f).Lerp(rightHold + up * 0.03f, Mathf.Clamp((t - 72) / 8, 0, 1)) : cam + right * 0.066f - up * 0.02f;
        var lHand = cam - right * 0.066f - up * 0.025f;
        var rest = feet + up * 0.98f + fwd * 0.22f;
        var r = rHand.Lerp(rest + right * 0.17f, away);
        var l = lHand.Lerp(rest - right * 0.17f, away);
        if (iris.ArmsMirrored) (r, l) = (l, r);
        if (Log && (int)t == 30) GD.Print($"[105] arms mirrored {iris.ArmsMirrored}");
        iris.ReachR = r; iris.ReachL = l;
        if (away > 0.97f) iris.ReachR = iris.ReachL = null;
    }

    static void EndShot(NpcHuman? iris)
    {
        if (iris != null && GodotObject.IsInstanceValid(iris)) { iris.ReachR = iris.ReachL = null; }
        if (_camProp != null && GodotObject.IsInstanceValid(_camProp)) _camProp.Visible = false;
        if (_print != null && GodotObject.IsInstanceValid(_print)) _print.Visible = false;
    }

    /// <summary>The picture itself: a camera where she stood, looking where she looked, rendered once into a texture.</summary>
    static SubViewport Shoot(Annex a, Vector3 eye, Vector3 dir)
    {
        var vp = new SubViewport { Size = new Vector2I(320, 320), RenderTargetUpdateMode = SubViewport.UpdateMode.Once, OwnWorld3D = false };
        var cam = new Camera3D { Fov = Fov, Near = 0.45f, Far = 60, Current = true };   // past her own camera and hair
        vp.AddChild(cam);
        a.AddChild(vp);
        cam.GlobalPosition = eye;
        cam.LookAt(eye + dir, Mathf.Abs(dir.Y) > 0.98f ? Vector3.Forward : Vector3.Up);
        return vp;
    }

    static void FinishShot(Photo p)
    {
        if (p.Shooting == null || !GodotObject.IsInstanceValid(p.Shooting)) return;
        if (++p.ShootFrames < 3) return;
        if (p.Shooting.GetTexture().GetImage() is not { } img) { p.Shooting.QueueFree(); p.Shooting = null; return; }   // (no renderer: a headless test)
        // a Polaroid's look: warm, faded blacks, a little soft
        img.Convert(Image.Format.Rgb8);
        var px = img.GetData();
        for (int i = 0; i + 2 < px.Length; i += 3)
        {
            px[i] = (byte)Mathf.Min(255, 20 + px[i] * 0.97f);
            px[i + 1] = (byte)Mathf.Min(255, 18 + px[i + 1] * 0.9f);
            px[i + 2] = (byte)Mathf.Min(255, 15 + px[i + 2] * 0.8f);
        }
        p.Pic = ImageTexture.CreateFromImage(Image.CreateFromData(img.GetWidth(), img.GetHeight(), false, Image.Format.Rgb8, px));
        p.Shooting.QueueFree();
        p.Shooting = null;
        p.Has096 = ScpcbD.World.Npcs.Npc096.All.Any(n => GodotObject.IsInstanceValid(n) && n.GlobalPosition.DistanceTo(p.Eye) < Range
            && Mathf.RadToDeg((n.GlobalPosition + Vector3.Up * 1.6f - p.Eye).AngleTo(p.Dir)) < Fov / 2 && n.FaceToward(p.Eye));
    }

    // ---------------------------------------------------------------- watching

    static readonly string[] Unkillable = { "076", "073", "105", "017", "106", "096", "049", "173", "682", "035" };

    static void Watch(Annex a)
    {
        if (_hands.Count >= 3) return;
        foreach (var p in Photos)
        {
            // the player
            if (a.Player.KillTimer >= 0 && a.Player.Playable && !_hands.Any(h => h.Target == a.Player) && p.Watches(a.Player.Camera.GlobalPosition + Vector3.Down * 0.4f, a))
            { Reach(a, p, a.Player); return; }
            // Class-D
            foreach (var h in NpcHuman.All)
            {
                if (h.IsDead || h.Vanished || !GodotObject.IsInstanceValid(h) || AnnexOmega7.IsMember(h) || h.ScpTag != "") continue;
                if (!(h.Role == HumanRole.ClassD || h.Type == NpcHuman.Kind.ClassD)) continue;
                if (h.GlobalPosition.DistanceTo(p.Eye) > Range || _hands.Any(x => x.Target == h)) continue;
                if (p.Watches(h.GlobalPosition + Vector3.Up * 0.3f, a)) { Reach(a, p, h); return; }
            }
            // SCPs that can die (guards can shoot them); never the ones that can't
            foreach (var t in NpcHuman.AnnexThreats)
            {
                if (!t.IsActive || !t.Hostile || t.Target == null || t.Label == "105 hand" || Unkillable.Any(u => t.Label.StartsWith(u))) continue;
                if (t.Node.GlobalPosition.DistanceTo(p.Eye) > Range || _hands.Any(x => x.Target == t.Node)) continue;
                if (p.Watches(t.Node.GlobalPosition + Vector3.Up * 0.2f, a)) { Reach(a, p, t.Node, t); return; }
            }
        }
    }

    /// <summary>Someone just set down at her feet isn't reached for again at once (the test with nobody to kill them).</summary>
    static readonly Dictionary<Node3D, float> _grace = new();

    /// <summary>Test (105:handshow): a hand out of the air at 'eye', reaching along 'dir' for a marker 'dist' away.</summary>
    public static void ShowHand(Annex a, Vector3 eye, Vector3 dir, float dist)
    {
        var p = new Photo { Eye = eye, Dir = dir.Normalized(), Place = "test" };
        var mark = new Node3D { Name = "HandMark" };
        a.AddChild(mark);
        mark.GlobalPosition = eye + dir.Normalized() * dist;
        Reach(a, p, mark);
        _hands[^1].Test = true;
    }

    static void Reach(Annex a, Photo p, Node3D target, NpcHuman.AnnexThreat? threat = null)
    {
        if (_grace.ContainsKey(target)) return;
        var h = new Hand { Name = "Hand105", A = a, From = p, Target = target, Threat = threat };
        a.AddChild(h);
        h.GlobalPosition = p.Eye;
        _hands.Add(h);
        p.Idle = 0;
        if (Log) GD.Print($"[105] reaching from {p.Place} for {(target is PlayerController ? "the player" : target.Name.ToString())}");
    }

    // ---------------------------------------------------------------- throwing one away

    static void Discard(Annex a, NpcHuman iris, Photo p, bool keep = false)
    {
        Photos.Remove(p);
        if (p.Room != null) _dropped[p.Room] = 70 * 360;
        // one in three is gone as it leaves her hand (user 2026-12-22)
        if (!keep && System.Random.Shared.Next(3) == 0) { if (Log) GD.Print($"[105] discarded the photo of {p.Place}: it disappeared ({Photos.Count} left)"); return; }
        string name = $"Polaroid ({++_seq}: {p.Place})";
        PolaroidPics[name] = (p.Pic, p.Place);
        if (p.Has096) Pics096.Add(name); else Pics096.Remove(name);
        ItemTemplates.Register(name, "polaroid105", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", "", 0.0018f).Snd(0);
        var b = Feet(iris) + Fwd(iris.Yaw + 40) * 0.4f + Vector3.Up * 0.05f;
        a.Facility.SpawnItem(name, "polaroid105", b.X / Units.BlitzToMeters, b.Y / Units.BlitzToMeters + 0.05f, -b.Z / Units.BlitzToMeters);
        if (Log) GD.Print($"[105] discarded the photo of {p.Place} ({Photos.Count} left)");
    }

    public static readonly Dictionary<string, (ImageTexture? pic, string place)> PolaroidPics = new();
    /// <summary>Polaroids with SCP-096's face in them.</summary>
    public static readonly HashSet<string> Pics096 = new();

    /// <summary>A loaded game: a saved Polaroid's template (its name carries the place) made again. The photograph
    /// itself isn't saved, so it reads as faded.</summary>
    public static void RestoreTemplate(string name, string tempName)
    {
        if (tempName != "polaroid105") return;
        ItemTemplates.Register(name, "polaroid105", @"GFX\items\paper.x", @"GFX\items\INVpaper.jpg", "", 0.0018f).Snd(0);
    }

    /// <summary>Test: throw away her oldest photograph now and hold it up, as if picked up.</summary>
    public static void TestView(Annex a)
    {
        if (Iris is not { } iris || Photos.Count == 0) return;
        var p = Photos[0];
        Discard(a, iris, p, true);
        a.Ui.ShowPicture(Framed(p.Pic), p.Place);
    }

    /// <summary>Looking at a Polaroid she threw away: the photograph, and on its white strip, in marker, the place.</summary>
    public static bool UseItem(Annex a, ItemNode item)
    {
        if (item.Data.TempName != "polaroid105") return false;
        if (!PolaroidPics.TryGetValue(item.Data.Name, out var pp)) { AnnexModule.Say("A Polaroid, too faded to make out.", 3); return true; }
        a.Ui.ShowPicture(Framed(pp.pic), $"\"{pp.place}\" - and a line struck through it.");
        AnnexModule.Say($"A Polaroid of {pp.place}. Written under it in marker, and crossed out: she's stopped watching there.", 5);
        if (Pics096.Contains(item.Data.Name)) foreach (var n in ScpcbD.World.Npcs.Npc096.All) if (GodotObject.IsInstanceValid(n)) n.SeenInPicture();
        return true;
    }

    /// <summary>The print in its white Polaroid frame, the thick strip at the bottom.</summary>
    static ImageTexture Framed(ImageTexture? pic)
    {
        var img = Image.CreateEmpty(380, 460, false, Image.Format.Rgb8);
        img.Fill(new Color(0.93f, 0.92f, 0.87f));
        if (pic?.GetImage() is { } src)
        {
            src.Resize(320, 320, Image.Interpolation.Bilinear);
            img.BlitRect(src, new Rect2I(0, 0, 320, 320), new Vector2I(30, 30));
        }
        else img.FillRect(new Rect2I(30, 30, 320, 320), new Color(0.15f, 0.14f, 0.13f));
        // the line struck through the strip where the place is written
        img.FillRect(new Rect2I(70, 400, 240, 4), new Color(0.12f, 0.12f, 0.2f));
        return ImageTexture.CreateFromImage(img);
    }

    // ---------------------------------------------------------------- the pull

    static readonly List<(Node3D who, float t)> _executions = new();

    /// <summary>Someone pulled through to her: set down in front of her, and Omega-7 does the rest.</summary>
    public static void Deliver(Annex a, Node3D who)
    {
        if (Iris is not { } iris) return;
        var feet = Feet(iris) + Fwd(iris.Yaw) * 1.5f;
        var face = Mathf.Atan2(-(iris.GlobalPosition.X - feet.X), -(iris.GlobalPosition.Z - feet.Z));
        bool killers = AnnexAble.Alive || AnnexOmega7.Lead != null;
        _grace[who] = 70 * 12;
        if (who is PlayerController pl)
        {
            pl.Teleport(feet, face);
            pl.SetNoclip(false);
            if (killers) AnnexEffects.Slow(0.15f, 70 * 4);
            AnnexModule.Say(killers ? "You're on the floor at the blonde woman's feet. She won't look at you. Behind her, Omega-7 turns." : "You're on the floor at the blonde woman's feet. There is nobody left to finish it. She looks away.", 5);
        }
        else if (who is NpcHuman h) h.PlaceAt(new Vector3(feet.X, feet.Y + 0.7f, feet.Z) / Units.BlitzToMeters * new Vector3(1, 1, -1));
        if (killers)
        {
            AnnexAble.ForceTarget(who);
            _executions.Add((who, 0));
        }
    }

    /// <summary>The kill, if Able and the agents' guns haven't done it in a few seconds.</summary>
    public static void TickExecutions(Annex a, float ft)
    {
        for (int i = _executions.Count - 1; i >= 0; i--)
        {
            var (who, t) = _executions[i];
            t += ft;
            if (!GodotObject.IsInstanceValid(who)) { _executions.RemoveAt(i); continue; }
            if (t < 70 * 4) { _executions[i] = (who, t); continue; }
            _executions.RemoveAt(i);
            if (who is PlayerController pl && pl.KillTimer >= 0)
                pl.KillAs(DeathKind.Default, pl.GlobalPosition, "Subject D-9341 was found in Entrance Zone with injuries from SCP-076-2's blade and several gunshot wounds. Agents of Omega-7 report that the subject was \"recovered\" by SCP-105 from a photograph taken some time earlier.");
            else if (who is NpcHuman h && !h.IsDead) h.Hurt(999);
        }
    }

    // ---------------------------------------------------------------- the hand

    /// <summary>Her hand, many times life size: out of the air where the photograph was taken, after whoever's in its
    /// frame; withdrawn if they get out of it, pulling them back through it if it closes on them.</summary>
    public sealed partial class Hand : Node3D
    {
        public Annex A = null!;
        public Photo From = null!;
        public Node3D Target = null!;
        public NpcHuman.AnnexThreat? Threat;
        NpcHuman.AnnexThreat _scare = null!;
        enum S { Emerge, Reach, Grab, Pull, Withdraw }
        S _s;
        float _t, _speed, _lost, _curl;
        Node3D _model = null!, _frame = null!;
        Vector3 _grabOffset;
        bool _letGo;
        AudioStreamPlayer3D? _hum;
        const float Size = 5.5f;   // times life size

        public override void _Ready()
        {
            _frame = BuildFrame();
            AddChild(_frame);
            _model = new Node3D { Name = "Hand" };
            AddChild(_model);
            BuildHand(_model);
            _model.Scale = Vector3.One * 0.01f;
            _scare = NpcHuman.AddThreat(_model, true, null, () => _s is S.Reach or S.Grab or S.Pull);
            _scare.Label = "105 hand";
            _hum = Sfx.Play3D(_model, AnnexMesh.AssetPath("reach105.wav"), 14);
        }

        public override void _ExitTree() => NpcHuman.AnnexThreats.Remove(_scare);

        public bool Test;
        public void LetGo() { if (Test) return; if (_s is S.Emerge or S.Reach or S.Grab) _letGo = true; }

        Vector3 Aim => Target is PlayerController pl ? pl.Camera.GlobalPosition + Vector3.Down * 0.25f : Target.GlobalPosition + Vector3.Up * 0.3f;
        bool InFrame => GodotObject.IsInstanceValid(Target) && From.Watches(Aim, A);

        public override void _PhysicsProcess(double delta)
        {
            if (Annex.PhotoMode || ScpcbD.Core.Menus.Paused(GetTree())) return;
            float ft = (float)delta * 70;
            _t += ft;
            if (!GodotObject.IsInstanceValid(Target) || Target is NpcHuman { IsDead: true } || Target is PlayerController { KillTimer: < 0 }) { if (_s != S.Withdraw) { _s = S.Withdraw; _t = 0; } }
            if (_letGo && _s != S.Withdraw && _s != S.Pull) { _s = S.Withdraw; _t = 0; }
            var hand = _model.GlobalPosition;
            switch (_s)
            {
                case S.Emerge:
                {
                    // the frame opens in the air, and the hand grows out of it
                    float k = Mathf.Clamp(_t / 50, 0, 1);
                    _frame.Scale = Vector3.One * Mathf.Max(0.01f, Mathf.SmoothStep(0, 1, Mathf.Clamp(_t / 25, 0, 1)));
                    _model.Scale = Vector3.One * Size * Mathf.Max(0.02f, Mathf.SmoothStep(0, 1, k));
                    Face(Aim);
                    _model.GlobalPosition = From.Eye + (Aim - From.Eye).Normalized() * 0.4f * k;
                    Curl(0.2f, ft);
                    if (_t >= 50) { _s = S.Reach; _t = 0; _speed = 0.022f; }
                    break;
                }
                case S.Reach:
                {
                    // faster the longer it reaches: walking won't outrun it; sprinting out of the frame will
                    _speed = Mathf.Min(0.068f, _speed + 0.0007f * ft);
                    var to = Aim - hand;
                    float d = to.Length();
                    Face(Aim);
                    _model.GlobalPosition = hand + to / Mathf.Max(d, 1e-3f) * Mathf.Min(d, _speed * ft);
                    Curl(0.15f + 0.1f * Mathf.Sin(_t * 0.15f), ft);
                    // out of the photograph's frame for a moment: it gives up
                    if (InFrame) _lost = 0; else if ((_lost += ft) > 50) { _s = S.Withdraw; _t = 0; break; }
                    if (d < (Target is PlayerController ? 0.85f : 0.7f)) { _s = S.Grab; _t = 0; Sfx.Play3D(_model, AnnexMesh.AssetPath("grab105.wav"), 16); OnGrab(); }
                    break;
                }
                case S.Grab:
                    Curl(1.05f, ft * 3);
                    Hold();
                    if (_t > 18) { _s = S.Pull; _t = 0; }
                    break;
                case S.Pull:
                {
                    // back to the frame, and through it
                    var to = From.Eye - hand;
                    float d = to.Length();
                    _model.GlobalPosition = hand + to / Mathf.Max(d, 1e-3f) * Mathf.Min(d, 0.09f * ft);
                    Hold();
                    if (Target is PlayerController) A.Ui.Fade = Mathf.Clamp(_t / 40, 0, 1);
                    if (d < 0.3f || _t > 120)
                    {
                        if (Target is PlayerController pl2) { A.Ui.Fade = 0; pl2.SetNoclip(false); }
                        if (Threat?.Target is { } tg) { tg.Shot(999); }
                        else if (GodotObject.IsInstanceValid(Target) && !Test) Deliver(A, Target);
                        QueueFree();
                    }
                    break;
                }
                case S.Withdraw:
                {
                    var to = From.Eye - hand;
                    float d = to.Length();
                    _model.GlobalPosition = hand + to / Mathf.Max(d, 1e-3f) * Mathf.Min(d, 0.06f * ft);
                    Curl(0.5f, ft);
                    if (d < 0.5f) { _model.Scale = _model.Scale.Lerp(Vector3.One * 0.01f, 0.15f); _frame.Scale = _frame.Scale.Lerp(Vector3.One * 0.01f, 0.12f); }
                    if (_model.Scale.X < 0.2f) { if (Target is PlayerController pl3) pl3.SetNoclip(false); QueueFree(); }
                    break;
                }
            }
            // the frame turns to face whoever it's after
            if (GodotObject.IsInstanceValid(Target)) { var f = Aim; f.Y = From.Eye.Y; if (f.DistanceTo(From.Eye) > 0.1f) _frame.LookAt(f, Vector3.Up); }
            _frame.GlobalPosition = From.Eye;
            if (Test && Engine.GetPhysicsFrames() % 20 == 0 && A.Modules.FirstOrDefault(m => m.Number == "105") is { } mod)
                GD.Print($"[105] hand {_s} t {_t:0} at local {mod.Root.ToLocal(_model.GlobalPosition):0.00} eye {mod.Root.ToLocal(From.Eye):0.00}");
            if (_hum != null && GodotObject.IsInstanceValid(_hum)) _hum.GlobalPosition = _model.GlobalPosition;
        }

        void OnGrab()
        {
            _grabOffset = Target.GlobalPosition - _model.GlobalPosition;
            if (Target is PlayerController pl)
            {
                pl.SetNoclip(true);
                pl.CameraShake = 3;
                AnnexModule.Say("The fingers close round you - warm, enormous, a woman's hand - and pull.", 4);
            }
            else if (A.Player.GlobalPosition.DistanceTo(Target.GlobalPosition) < 12)
                AnnexModule.Say("The hand closes on them and drags them back into the air it came out of.", 4);
        }

        void Hold()
        {
            if (!GodotObject.IsInstanceValid(Target)) return;
            if (Target is PlayerController pl) { pl.GlobalPosition = _model.GlobalPosition + _grabOffset; pl.Velocity = Vector3.Zero; }
            else if (Target is NpcHuman h) h.PlaceAt((_model.GlobalPosition + _grabOffset) / Units.BlitzToMeters * new Vector3(1, 1, -1));
            else Target.GlobalPosition = _model.GlobalPosition + _grabOffset;
        }

        void Face(Vector3 at)
        {
            var from = _model.GlobalPosition;
            if (from.DistanceTo(at) < 0.05f) return;
            _model.LookAt(at, Mathf.Abs((at - from).Normalized().Y) > 0.97f ? Vector3.Forward : Vector3.Up);
            // reaching to take hold: the fingers up, the palm turned toward them
            _model.RotateObjectLocal(Vector3.Right, 1.05f);
        }

        void Curl(float want, float ft)
        {
            _curl = Mathf.MoveToward(_curl, want, 0.02f * ft);
            if (Mathf.Abs(_curl - _meshCurl) > 0.008f) Rebuild();
        }

        // ------------------------------------------------ the hand's mesh: smooth lofted surfaces, not balls
        // A woman's right hand at life size (metres), fingers along -z, the back +y, the thumb on -x. The palm is one
        // lofted surface from the wrist (fading out to nothing) to the knuckles; each finger one tapering tube through
        // its three joints, so a curl bends the whole finger; short oval nails, their free edges paler.

        static readonly Color SkinC = new(0.93f, 0.79f, 0.70f), PinkC = new(0.93f, 0.70f, 0.64f), PalmC = new(0.95f, 0.76f, 0.70f),
            NailC = new(0.96f, 0.80f, 0.78f), EdgeC = new(0.98f, 0.95f, 0.90f);
        // x, y at the knuckle, length, radius, spread (deg)
        static readonly (float x, float y, float len, float r, float yaw)[] Fingers =
            { (-0.027f, 0.0f, 0.076f, 0.0086f, 5), (-0.009f, 0.001f, 0.084f, 0.0083f, 1), (0.009f, 0.0f, 0.079f, 0.0079f, -3), (0.026f, -0.002f, 0.063f, 0.0069f, -8) };
        readonly List<(MeshInstance3D skin, MeshInstance3D nail)> _digits = new();
        float _meshCurl = -1;

        void BuildHand(Node3D root)
        {
            _mat = new ShaderMaterial { Shader = SkinShader };
            root.AddChild(new MeshInstance3D { Name = "Palm", Mesh = Palm(), MaterialOverride = _mat });
            for (int i = 0; i < 5; i++)
            {
                var sk = new MeshInstance3D { Name = $"Digit{i}", MaterialOverride = _mat };
                var nl = new MeshInstance3D { Name = $"Nail{i}", MaterialOverride = _mat };
                root.AddChild(sk); root.AddChild(nl);
                _digits.Add((sk, nl));
            }
            Rebuild();
        }
        ShaderMaterial _mat = null!;

        void Rebuild()
        {
            _meshCurl = _curl;
            for (int i = 0; i < 4; i++)
            {
                var f = Fingers[i];
                float y = Mathf.DegToRad(f.yaw);
                var d = new Vector3(-Mathf.Sin(y), 0, -Mathf.Cos(y));
                var (skin, nail) = Digit(new Vector3(f.x, f.y, -0.036f), d, Vector3.Up, f.len + 0.012f, f.r, new[] { 0.42f, 0.32f, 0.26f },
                    new[] { _curl * 0.85f, _curl * 1.25f, _curl * 0.8f }, 0.14f);
                _digits[i].skin.Mesh = skin; _digits[i].nail.Mesh = nail;
            }
            // the thumb: out of the palm's side, forward and across; it bends less, and toward the palm's middle
            var td = new Vector3(-0.5f, -0.22f, -0.84f).Normalized();
            var tu = new Vector3(-0.55f, 0.83f, 0.05f); tu = (tu - td * tu.Dot(td)).Normalized();
            var (ts, tn) = Digit(new Vector3(-0.024f, -0.006f, 0.028f), td, tu, 0.084f, 0.0118f, new[] { 0.42f, 0.31f, 0.27f },
                new[] { _curl * 0.35f, _curl * 0.55f, _curl * 0.6f }, 0.0f);
            _digits[4].skin.Mesh = ts; _digits[4].nail.Mesh = tn;
        }

        /// <summary>One digit: a superelliptic tube along a chain bent at three joints (about its own side axis),
        /// tapering, swelling a little at the knuckles, its tip rounded closed; and its nail, a thin shell over the
        /// last segment's back. 'buried': the fraction of its length inside the palm (no swelling there).</summary>
        static (ArrayMesh skin, ArrayMesh nail) Digit(Vector3 at, Vector3 d, Vector3 up, float len, float r0, float[] seg, float[] bend, float buried)
        {
            var side = d.Cross(up).Normalized();
            const int PerSeg = 9;
            var c = new List<Vector3>(); var ups = new List<Vector3>(); var dirs = new List<Vector3>(); var ts = new List<float>();
            var p = at; float t = 0;
            for (int j = 0; j < 3; j++)
            {
                float l = seg[j] * len;
                for (int k = 0; k < PerSeg; k++)
                {
                    // the joint's bend spread over the segment's first samples: a rounded knuckle, not a kink
                    if (k < 3) { var rot = new Basis(side, -bend[j] / 3); d = (rot * d).Normalized(); up = (rot * up).Normalized(); }
                    c.Add(p); ups.Add(up); dirs.Add(d); ts.Add(t);
                    p += d * (l / PerSeg); t += seg[j] / PerSeg;
                }
            }
            // the tip
            c.Add(p); ups.Add(up); dirs.Add(d); ts.Add(1);
            int n = c.Count;
            var w = new float[n]; var h = new float[n]; var col = new Color[n];
            for (int i = 0; i < n; i++)
            {
                float u = ts[i];
                float knuckle = Bump(u, seg[0], 0.05f) * 0.07f + Bump(u, seg[0] + seg[1], 0.045f) * 0.06f;
                float r = r0 * (1 - 0.24f * u) * (1 + (u > buried ? knuckle : 0));
                // round the tip off over its last 11 %
                float tip = u > 0.89f ? Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((u - 0.89f) / 0.11f, 2))) : 1;
                w[i] = r * Mathf.Max(tip, 0.02f); h[i] = r * 0.84f * Mathf.Max(tip, 0.02f);
                col[i] = u > 0.8f ? SkinC.Lerp(PinkC, Mathf.Clamp((u - 0.8f) / 0.2f, 0, 1) * 0.6f) : SkinC;
            }
            var skin = Loft(c, ups, dirs, w, h, i => col[i], (i, a) => Mathf.Sin(a) > 0.3f && (Bump(ts[i], seg[0], 0.04f) + Bump(ts[i], seg[0] + seg[1], 0.035f)) > 0.2f ? PinkC : (Mathf.Sin(a) < -0.4f ? col[i].Lerp(PalmC, 0.6f) : col[i]), 18, 2.4f, closeEnd: true);
            // the nail: over the back of the last 20 %, a little proud of the skin
            var nc = new List<Vector3>(); var nu = new List<Vector3>(); var nd = new List<Vector3>(); var nw = new List<float>(); var nh = new List<float>(); var nt = new List<float>();
            for (int i = 0; i < n; i++)
                if (ts[i] >= 0.79f && ts[i] <= 0.985f) { nc.Add(c[i]); nu.Add(ups[i]); nd.Add(dirs[i]); nw.Add(w[i] * 1.03f + 0.0002f); nh.Add(h[i] * 1.06f + 0.0003f); nt.Add(ts[i]); }
            // past the fingertip a short free edge
            var nailM = Patch(nc, nu, nd, nw, nh, i => nt[i] > 0.95f ? EdgeC : NailC, 2.4f, 0.55f, 2.6f);
            return (skin, nailM);
        }

        static float Bump(float u, float at, float width) => Mathf.Exp(-Mathf.Pow((u - at) / width, 2));

        /// <summary>The palm and back of the hand: wrist to knuckles, a flattened superellipse swelling and
        /// narrowing along it, closed off just past the knuckles (the fingers come out of it).</summary>
        static ArrayMesh Palm()
        {
            (float z, float w, float h, float y)[] prof =
            {
                (0.125f, 0.0235f, 0.0165f, 0), (0.095f, 0.0245f, 0.0165f, 0), (0.065f, 0.0275f, 0.016f, 0.0f), (0.04f, 0.034f, 0.0158f, -0.0005f),
                (0.015f, 0.041f, 0.0155f, -0.001f), (-0.01f, 0.045f, 0.0148f, -0.001f), (-0.03f, 0.0465f, 0.0138f, -0.0005f), (-0.042f, 0.0455f, 0.0128f, 0),
                (-0.05f, 0.041f, 0.0112f, 0), (-0.055f, 0.032f, 0.0088f, 0), (-0.058f, 0.018f, 0.0055f, 0), (-0.0595f, 0.004f, 0.0015f, 0),
            };
            // smooth the profile with extra rings between the keys
            var c = new List<Vector3>(); var ups = new List<Vector3>(); var dirs = new List<Vector3>(); var w = new List<float>(); var h = new List<float>(); var zs = new List<float>();
            for (int i = 0; i < prof.Length - 1; i++)
                for (int k = 0; k < 3; k++)
                {
                    float f = k / 3f, s = Mathf.SmoothStep(0, 1, f);
                    var a = prof[i]; var b = prof[i + 1];
                    float z = Mathf.Lerp(a.z, b.z, f);
                    c.Add(new Vector3(0.001f, Mathf.Lerp(a.y, b.y, s), z)); ups.Add(Vector3.Up); dirs.Add(Vector3.Forward);
                    w.Add(Mathf.Lerp(a.w, b.w, s)); h.Add(Mathf.Lerp(a.h, b.h, s)); zs.Add(z);
                }
            var l = prof[^1];
            c.Add(new Vector3(0.001f, l.y, l.z)); ups.Add(Vector3.Up); dirs.Add(Vector3.Forward); w.Add(l.w); h.Add(l.h); zs.Add(l.z);
            return Loft(c, ups, dirs, w.ToArray(), h.ToArray(), i => SkinC,
                (i, a) =>
                {
                    float sn = Mathf.Sin(a), cs = Mathf.Cos(a);
                    if (sn < -0.3f) return SkinC.Lerp(PalmC, 0.8f);                                        // the palm side
                    if (sn > 0.6f && zs[i] < -0.035f) return SkinC.Lerp(PinkC, 0.45f);                       // over the knuckles
                    return SkinC;
                }, 28, 2.7f, closeEnd: true,
                // the palm side flatter, the thumb's mound (-x, toward the wrist) fuller
                shape: (i, a) =>
                {
                    float sn = Mathf.Sin(a), cs = Mathf.Cos(a);
                    float hy = sn < 0 ? 0.82f : 1f;
                    float mound = (cs < -0.2f && sn < 0.2f) ? Bump(zs[i], 0.02f, 0.03f) * 0.18f * -cs : 0;
                    return new Vector2(1 + mound * 0.4f, hy + mound);
                });
        }

        /// <summary>A closed tube of superelliptic rings ('exp': 2 round, higher squarer) through the centres, each ring
        /// in the plane of (side, up); the end closed with a point. Vertex colours by ring and angle.</summary>
        static ArrayMesh Loft(List<Vector3> c, List<Vector3> ups, List<Vector3> dirs, float[] w, float[] h, System.Func<int, Color> ring,
            System.Func<int, float, Color> colAt, int sides, float exp, bool closeEnd, System.Func<int, float, Vector2>? shape = null)
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            int n = c.Count;
            for (int i = 0; i < n; i++)
            {
                var side = dirs[i].Cross(ups[i]).Normalized();
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.Tau * k / sides;
                    float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    float x = Mathf.Sign(cs) * Mathf.Pow(Mathf.Abs(cs), 2 / exp), y = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2 / exp);
                    var sh = shape?.Invoke(i, a) ?? Vector2.One;
                    st.SetColor(colAt(i, a));
                    st.AddVertex(c[i] + side * x * w[i] * sh.X + ups[i] * y * h[i] * sh.Y);
                }
            }
            // the end point
            st.SetColor(colAt(n - 1, Mathf.Pi / 2));
            st.AddVertex(c[n - 1] + dirs[n - 1] * h[n - 1] * 0.4f);
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = i * sides + k, a1 = i * sides + (k + 1) % sides, b0 = a0 + sides, b1 = a1 + sides;
                    st.AddIndex(a0); st.AddIndex(b0); st.AddIndex(a1);
                    st.AddIndex(a1); st.AddIndex(b0); st.AddIndex(b1);
                }
            if (closeEnd)
            {
                int tip = n * sides, last = (n - 1) * sides;
                for (int k = 0; k < sides; k++) { st.AddIndex(last + k); st.AddIndex(tip); st.AddIndex(last + (k + 1) % sides); }
            }
            st.GenerateNormals();
            return st.Commit();
        }

        /// <summary>An open strip of the rings' upper arc (angles about 'top' half-width 'half', radians): a nail.</summary>
        static ArrayMesh Patch(List<Vector3> c, List<Vector3> ups, List<Vector3> dirs, List<float> w, List<float> h, System.Func<int, Color> col, float exp, float half, float edgeOut)
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            const int Cols = 9;
            int n = c.Count;
            for (int i = 0; i < n; i++)
            {
                var side = dirs[i].Cross(ups[i]).Normalized();
                // the nail is oval: narrower at its base and at its free edge
                float f = n > 1 ? i / (float)(n - 1) : 0;
                float nar = 0.75f + 0.25f * Mathf.Sin(Mathf.Pi * Mathf.Clamp(f * 1.2f, 0, 1));
                for (int k = 0; k < Cols; k++)
                {
                    float a = Mathf.Pi / 2 + (k / (float)(Cols - 1) * 2 - 1) * half * Mathf.Pi * 0.5f * nar;
                    float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    float x = Mathf.Sign(cs) * Mathf.Pow(Mathf.Abs(cs), 2 / exp), y = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2 / exp);
                    st.SetColor(col(i));
                    // the free edge stands just off the fingertip
                    var off = i == n - 1 ? dirs[i] * w[i] * 0.12f * edgeOut / 2.6f : Vector3.Zero;
                    st.AddVertex(c[i] + side * x * w[i] + ups[i] * y * h[i] + off);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < Cols - 1; k++)
                {
                    int a0 = i * Cols + k, a1 = a0 + 1, b0 = a0 + Cols, b1 = b0 + 1;
                    st.AddIndex(a0); st.AddIndex(b0); st.AddIndex(a1);
                    st.AddIndex(a1); st.AddIndex(b0); st.AddIndex(b1);
                }
            st.GenerateNormals();
            return st.Commit();
        }

        static Shader? _skinShader;
        static Shader SkinShader => _skinShader ??= new Shader
        {
            Code = @"shader_type spatial;
render_mode depth_prepass_alpha, cull_back;
varying float z;
void vertex() { z = VERTEX.z; }
void fragment() {
    vec3 c = pow(COLOR.rgb, vec3(2.2));
    ALBEDO = c;
    // the nails (paler, pinker) a little glossy; skin soft
    float nail = step(0.955, COLOR.r) * step(0.79, COLOR.g);
    ROUGHNESS = mix(0.6, 0.3, nail);
    // no SSS_STRENGTH: it was the game's only use of it, and the first hand drawn made Godot compile its advanced
    // version of every loaded shader on the spot (user 2026-12-26: a hard freeze of a few seconds)
    RIM = 0.15;
    RIM_TINT = 0.6;
    // the wrist fades out to nothing: the hand is all there is
    ALPHA = 1.0 - smoothstep(0.055, 0.12, z);
}"
        };

        /// <summary>Where it comes through: a Polaroid in the air, the size of a door, white-bordered, the picture a dark
        /// rippling hole.</summary>
        Node3D BuildFrame()
        {
            var n = new Node3D { Name = "Frame105", Scale = Vector3.One * 0.01f };
            var white = AnnexMesh.Solid(new Color(0.93f, 0.92f, 0.87f), 0.8f);
            const float W = 1.25f, Hh = 1.5f, B = 0.08f;
            AnnexMesh.Box(n, new Vector3(0, Hh / 2 - B / 2, 0), new Vector3(W, B, 0.01f), white);
            AnnexMesh.Box(n, new Vector3(0, -Hh / 2 + 0.12f, 0), new Vector3(W, 0.24f, 0.01f), white);
            AnnexMesh.Box(n, new Vector3(-W / 2 + B / 2, 0.06f, 0), new Vector3(B, Hh - 0.32f, 0.01f), white);
            AnnexMesh.Box(n, new Vector3(W / 2 - B / 2, 0.06f, 0), new Vector3(B, Hh - 0.32f, 0.01f), white);
            var hole = new ShaderMaterial { Shader = HoleShader };
            if (From.Pic != null) hole.SetShaderParameter("pic", From.Pic);
            var q = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(W - 2 * B, Hh - 0.32f) }, MaterialOverride = hole, Position = new Vector3(0, 0.06f, 0), RotationDegrees = new Vector3(0, 180, 0) };
            n.AddChild(q);
            return n;
        }

        static Shader? _hole;
        static Shader HoleShader => _hole ??= new Shader
        {
            Code = @"shader_type spatial;
render_mode unshaded, cull_disabled;
uniform sampler2D pic : source_color, filter_linear;
void fragment() {
    vec2 uv = UV;
    float r = length(uv - 0.5);
    uv += 0.015 * vec2(sin(uv.y * 30.0 + TIME * 4.0), cos(uv.x * 26.0 - TIME * 3.0)) * (1.0 - r);
    vec3 c = texture(pic, uv).rgb * 0.55;
    // dark toward the middle, where the hand comes through
    c *= smoothstep(0.0, 0.45, r) * 0.8 + 0.2;
    ALBEDO = c;
}"
        };
    }
}
