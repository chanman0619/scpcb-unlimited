using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game.Events;

/// <summary>
/// The pocket dimension's throne and trench (UpdateEvents.bb "pocketdimension", EventState2 = 1).
/// Throne: SCP-106's eyes glare from the dark; near them the player is hurt and drawn in, and
/// kneeling (crouching) drops them into the trench. Trench: a huge shape sweeps overhead; outside
/// the three safe nooks it wounds and pulls the view; climbing back below 8.5 reaches the exit room.
/// </summary>
public partial class EventSystem
{
    MeshInstance3D? _pdEyes, _pdPlane;
    StandardMaterial3D? _pdPlaneMat;
    AudioStreamPlayer? _pdVoices, _pdPlaneSound;
    AudioStreamPlayer3D? _pdPlaneLoop;
    Node3D? _pdVoiceAnchor;
    Vector3 _planeB;

    void EnsurePdVisuals()
    {
        if (_pdEyes != null) return;
        // Objects[17]: 106's eyes, 0.03 sprite (additive glow)
        var eyeMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\oldmaneyes.jpg")),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true,
        };
        _pdEyes = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.06f, 0.06f) * K }, MaterialOverride = eyeMat, Visible = false };
        AddChild(_pdEyes);
        // Objects[20]: the trench "plane", 16 x 16 units, multiply-blended
        _pdPlaneMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\pdplane.png")),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Mul,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true,
        };
        _pdPlane = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(16, 16) * K }, MaterialOverride = _pdPlaneMat, Visible = false };
        AddChild(_pdPlane);
    }

    /// <summary>Out of the pocket dimension, whichever way (its exits, a death, SCP-120, a tram...): nothing of it is heard or
    /// seen any more. The rumble only stopped by climbing out through the trench's floor, and the footsteps stayed on whoever
    /// left while the event was about another player.</summary>
    void PdLeft()
    {
        foreach (var p in Players.All) if (p.CurrStepSFX == 1 && p.Room?.Template.Name != "pocketdimension") p.CurrStepSFX = 0;
        bool inPd = Players.Local?.Room?.Template.Name == "pocketdimension";
        if (inPd && Players.Local!.GlobalPosition.Y / Units.BlitzToMeters > 6) return;   // still up in the trench
        if (!inPd) Sfx.HushPd();
        if (_pdPlaneLoop is { } l && IsInstanceValid(l) && l.Playing) l.Stop();
        if (_pdFog) { _pdFog = false; if (Atmosphere != null) Atmosphere.Outdoor = null; }
        if (inPd) return;
        if (Players.All.Any(p => p.Room?.Template.Name == "pocketdimension")) return;
        if (_pdPlane is { Visible: true }) { _pdPlane.Visible = false; _planeB.X = -99999; }   // (it starts over, with its sound, next time)
        if (_pdEyes != null) _pdEyes.Visible = false;
    }

    /// <summary>Turn the player's view toward a point (the CurveAngle pull CB uses).</summary>
    void PullView(Vector3 target, float smooth)
    {
        var cam = B(Player.Camera.GlobalPosition);
        Player.YawDeg = CurveAngle(YawTo(cam, target), Player.YawDeg, smooth);
        float pitch = -Mathf.RadToDeg(Mathf.Atan2(target.Y - cam.Y, new Vector2(target.X - cam.X, target.Z - cam.Z).Length()));
        Player.PitchDeg = CurveAngle(pitch, Player.PitchDeg, smooth);
    }

    /// <summary>The throne room (inside PD area 8, at ground level). Returns true if the player was moved.</summary>
    bool PdThrone(EventInstance e, Vector3 p, System.Numerics.Vector3 o8)
    {
        EnsurePdVisuals();
        // prison voices by the cells
        var voices = new Vector3(o8.X - 1536 * RS, 500 * RS, o8.Z + 608 * RS);
        if (p.DistanceTo(voices) < 5.0f)
        {
            _pdVoiceAnchor ??= AddAnchor();
            _pdVoiceAnchor.Position = Units.FromBlitz(voices.X, voices.Y, voices.Z);
            if (!VoicePlaying(_pdVoices)) _pdVoices = Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\PrisonVoices.ogg", Mathf.Max(1 - p.DistanceTo(voices) / 3f, 0.05f));
        }
        // SCP-106's eyes above the throne
        var eyes = new Vector3(o8.X, 1376 * RS, o8.Z - 2848 * RS);
        _pdEyes!.Visible = true;
        _pdEyes.Position = Units.FromBlitz(eyes.X, eyes.Y, eyes.Z);
        _pdEyes.Basis = ModelBuilder.BlitzEuler(0, YawTo(eyes, p) + 180, 0);
        float temp = p.DistanceTo(eyes);
        if (temp >= 2000 * RS) return false;

        Player.Injuries += 1f / 4000f;
        float str = float.TryParse(e.Str, out var f) ? f : 0;
        str += 1f / 1000f;
        if (str > 1.0f && str < 1000.0f)
        {
            Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\Kneel.ogg");
            Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\Screech.ogg");
            str = 1000;
        }
        e.Str = str.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Player.Sanity = Mathf.Max(Player.Sanity - 1f / Mathf.Max(temp, 0.01f) / 8f, -1000);
        Player.CameraZoom = Mathf.Max(Player.CameraZoom, (Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 20f)) + 1) * 15 * Mathf.Max((6 - temp) / 6, 0));
        PullView(eyes, 60);

        if (Player.Crouch)
        {
            // kneel before the throne: into the trenches
            Player.BlinkTimer = -10;
            PutPlayer(o8.X - 1344 * RS, 2944 * RS, o8.Z - 1184 * RS);
            Player.Crouch = false;
            Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\Explosion.ogg");
            _planeB = new Vector3(o8.X - 1000, 0, 0);
            e.Str = "0";
            _pdEyes.Visible = false;
            return true;
        }
        return false;
    }

    Node3D AddAnchor() { var a = new Node3D(); AddChild(a); return a; }

    bool _pdFog;   // the trench has set the fog
    /// <summary>The trench (y above 6). Returns true if the player left for the exit room.</summary>
    bool PdTrench(EventInstance e, Vector3 p, System.Numerics.Vector3 o8)
    {
        EnsurePdVisuals();
        _pdEyes!.Visible = false;
        if (Audio != null) Audio.EventMusic = 15;
        if (Player.IsLocal) _pdFog = true;
        if (Atmosphere != null && Player.IsLocal) Atmosphere.Outdoor = (Atmosphere.FogNear, Atmosphere.FogFar, Color.Color8(38, 55, 47), Color.Color8(50, 50, 50), 28);

        if (_planeB.X < o8.X - 4000 * RS)
        {
            _pdPlaneSound = Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\TrenchPlane.ogg");
            _planeB = new Vector3(p.X + 4000 * RS, 12.0f, p.Z);
        }
        if (p.Y > 12) PutPlayer(p.X, 12, p.Z); // MoveEntity Collider, 0, Min(12 - y, 0), 0

        // it sweeps toward and over the player, dipping lowest right above them
        _planeB.X -= RS * 4.0f;
        _planeB.Y = 17.0f - Mathf.Abs(p.X - _planeB.X) * 0.5f;
        _planeB.Z = p.Z;
        _pdPlane!.Visible = true;
        _pdPlane.Position = Units.FromBlitz(_planeB.X, _planeB.Y, _planeB.Z);
        _pdPlane.Basis = ModelBuilder.BlitzEuler(-90 - (p.X - _planeB.X) * 1.5f, -90, 0);

        // the three nooks it can't see into
        bool safe = false;
        foreach (var (sx, sz) in new[] { (-1452f, -37f), (-121f, 188f), (1223f, -196f) })
            if (new Vector2(p.X - (o8.X + sx * RS), p.Z - (o8.Z + sz * RS)).Length() < 200 * RS) { safe = true; break; }
        float dist = p.DistanceTo(_planeB);
        if (_pdPlaneSound != null && IsInstanceValid(_pdPlaneSound)) _pdPlaneSound.VolumeDb = Mathf.LinearToDb(0.3f + (safe ? 0 : 0.6f));
        if ((safe || dist >= 8) && _pdPlaneLoop is { Playing: true } rl) rl.Stop();   // (it hung on at its last volume)
        if (safe) _pdPlaneMat!.AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\pdplane.png"));
        else if (dist < 8.0f)
        {
            if (Player.IsLocal) LoopAt(ref _pdPlaneLoop, _pdPlane, "SFX\\Room\\PocketDimension\\Rumble.ogg", 8, 1);
            _pdPlaneMat!.AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\pdplaneeye.png"));
            Player.Injuries += (8.0f - dist) * 0.0003f;
            if (dist < 7.0f) PullView(_planeB, 10);
        }
        Player.CameraShake = Mathf.Max(4.0f + (safe ? 0 : 4.0f) - dist, 0);

        // back down below 8.5: the sinkhole into the exit room
        if (p.Y < 8.5f)
        {
            e.State2 = 1;
            Player.BlinkTimer = -10;
            PutPlayer(o8.X - 400 * RS, -304 * RS, o8.Z);
            _pdPlane.Visible = false;
            if (Player.IsLocal) { _pdPlaneLoop?.Stop(); Sfx.HushPd(); }
            if (Player.IsLocal) { _pdFog = false; if (Atmosphere != null) Atmosphere.Outdoor = null; }
            return true;
        }
        return false;
    }
}
