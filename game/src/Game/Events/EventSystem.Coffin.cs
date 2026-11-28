using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// SCP-895's chamber (UpdateEvents Case "coffin", "coffin106", plus the CoffinCam part of
/// UpdateSecurityCams). The lever switches the camera feed of the coffin onto the monitor upstairs;
/// watching it, or looking at the coffin through night vision, drains sanity: gore pictures,
/// vomiting, and finally cardiac arrest. A guard who looked too long hangs in the shaft and falls
/// when you walk away. In coffin106, SCP-106 rises out of the floor by the coffin.
/// </summary>
public partial class EventSystem
{
    SecurityCam? _coffinCam;
    NpcHuman? _coffinGuard;
    AudioStreamPlayer3D? _guardVoice, _guardRadio;
    float _coffinGuardState2;
    int _coffinGuardPhase; // CB's NPC[0]\PrevState: 0 hanging, 1 falling, 2 lying at the bottom
    int _coffinScreenState; // sc\PlayerState: which horror sound has played
    public static float CoffinDistance = 100;

    static string GorePic() => $"GFX\\895pics\\pic{Rand(1, 6)}.jpg";

    void BuildCoffin(RoomInstance r)
    {
        if (!r.Objects.TryGetValue(4, out var cp) || !r.Objects.TryGetValue(5, out var sp)) return;
        // CoffinCam: points down the shaft at the coffin; its feed goes to the monitor by the lever
        _coffinCam = SecurityCam.Create(new Vector3(cp.X, cp.Y, cp.Z), r.Angle + 45 + 180, 75, 45);
        _coffinCam.Player = Player;
        _coffinCam.Close = () => PlayerRoom == r;
        AddChild(_coffinCam);
        float scale = RS * 4.5f * 0.4f;
        var probe = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\monitor.b3d"));
        var mb = probe != null ? MeshBox(probe) : Vector3.One;
        probe?.QueueFree();
        _coffinCam.AddScreen(this, new Vector3(sp.X, sp.Y, sp.Z), r.Angle + 180, new Vector2(mb.X, mb.Y) * scale * 0.95f * K, scale);
        _coffinCam.ScreenOn = false;
    }

    bool Coffin(EventInstance e)
    {
        var r = e.Room;
        Facility.LeverByObj.TryGetValue((r, 3), out var lever);
        bool feedOn = lever != null && lever.On;
        if (_coffinCam != null) _coffinCam.ScreenOn = feedOn;
        if (PlayerRoom != r) { CoffinDistance = Dist(r); return false; }

        var o1 = Obj(e, 1);
        CoffinDistance = PC.DistanceTo(o1);
        if (CoffinDistance < 1.5f)
        {
            ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A895);
            if (!WorldState.Contained106 && e.Name == "coffin106" && e.State2 == 0 && Scp106 is { } s && s.State > 0)
            {
                // SCP-106 comes up beside the coffin
                Decals.Spawn(this, 0, new Vector3(o1.X, -1531 * RS, o1.Z), 90, Rand(360), 0, 0.05f, 0.8f)?.Grow(0.001f);
                s.B = new Vector3(o1.X, -10240 * RS, o1.Z);
                s.State = -0.1f;
                s.Visible = true;
                e.State2 = 1;
            }
        }
        else if (CoffinDistance < 3.0f)
        {
            if (_coffinGuard == null)
            {
                _coffinGuard = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X, r.Y, r.Z));
                _coffinGuard.Yaw = r.Angle + 90;
                _coffinGuard.State = 8;
                _coffinGuard.SetFrame(270);
                _coffinGuard.Gravity = false;
                _coffinGuard.IsDead = true;
                _guardVoice = Sfx.Play3D(_coffinGuard, $"SFX\\Room\\895Chamber\\GuardIdle{Rand(1, 3)}.ogg");
            }
        }
        else if (CoffinDistance > 5.0f && _coffinGuard != null && _coffinGuardPhase == 0)
        {
            if (_guardVoice != null && IsInstanceValid(_guardVoice)) _guardVoice.Stop();
            _guardVoice = Sfx.Play3D(_coffinGuard, $"SFX\\Room\\895Chamber\\GuardScream{Rand(1, 3)}.ogg", 100);
            _coffinGuardPhase = 1;
            _coffinGuardState2 = 0;
        }
        if (_coffinGuard != null) UpdateCoffinGuard(e);

        if (Player.WearingNightVision > 0) Nv895(e, o1);
        ScreenWatch895();
        return false;
    }

    void UpdateCoffinGuard(EventInstance e)
    {
        var g = _coffinGuard!;
        if (_coffinGuardPhase == 0) g.Gravity = false;
        else if (_coffinGuardPhase == 1)
        {
            if (_coffinGuardState2 < 70) { _coffinGuardState2 += 1; g.Gravity = false; }
            else g.Gravity = true;
            if (g.B.Y > -1531 * RS + 0.35f)
            {
                float dist = g.B.DistanceTo(PC);
                if (dist < 0.8f)
                {
                    // get the player out of the way
                    var away = Player.GlobalPosition - g.GlobalPosition; away.Y = 0;
                    Player.GlobalPosition += away.Normalized() * (dist - 0.8f) * (dist - 0.8f) * K;
                }
            }
            else
            {
                g.Animate(270, 286, 0.4f, false);
                if (e.Str != "fell")
                {
                    Sfx.Play2D(this, @"SFX\General\BodyFall.ogg");
                    Decals.Spawn(this, 3, new Vector3(e.Room.X, -1531 * RS, e.Room.Z), 90, Rand(360), 0, 0.4f);
                    e.Str = "fell";
                }
                if (g.Frame >= 286) _coffinGuardPhase = 2;
            }
        }
        if (_coffinGuardPhase >= 1) LoopAt(ref _guardRadio, g, @"SFX\Room\895Chamber\GuardRadio.ogg", 5, 1);
    }

    /// <summary>Looking at the coffin through powered night vision goggles.</summary>
    void Nv895(EventInstance e, Vector3 o1)
    {
        bool battery = false;
        if (Inventory != null)
            foreach (var it in Inventory.Slots)
            {
                if (it == null) continue;
                string t = it.Data.Template.TempName;
                if ((Player.WearingNightVision == 1 && t == "nvgoggles") || (Player.WearingNightVision == 2 && t == "supernv") || (Player.WearingNightVision == 3 && t == "finenvgoggles"))
                {
                    if (it.Data.State > 0 || Player.WearingNightVision == 3) { battery = true; break; }
                }
            }
        if (CoffinDistance < 4.0f && battery && Player.Wearing714 == 0)
        {
            // the coffin pulls your gaze in
            var pc = PC;
            float toward = YawTo(pc, o1);
            float turn = Mathf.Wrap(toward + Mathf.Sin(Mathf.DegToRad(Mathf.Wrap(e.State3 / 10, 0, 360))) - Player.YawDeg, -180, 180);
            Player.YawDeg += turn / 4;
            // and down at it the closer you get
            float flat = new Vector2(pc.X - o1.X, pc.Z - o1.Z).Length();
            Player.PitchDeg = Player.PitchDeg * 0.8f + 60 * Mathf.Clamp((2 - flat) / 2, 0, 1) * 0.2f;
            Player.Sanity -= 1.1f / Player.WearingNightVision;
            Player.RestoreSanity = false;
            Drinks.BlurTimer = Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 10f)) * Mathf.Abs(Player.Sanity);
            if (Drinks.VomitTimer < 0) { Player.RestoreSanity = false; Player.Sanity = -1010; }
            if (Player.Sanity < -1000)
            {
                Player.DeathMsg = Player.WearingNightVision > 1
                    ? "\"Class D viewed SCP-895 through a pair of digital night vision goggles, presumably enhanced by SCP-914. It might be possible that the subject was able to resist the memetic effects partially through these goggles. The goggles have been stored for further study.\""
                    : "\"Class D viewed SCP-895 through a pair of digital night vision goggles, killing him.\"";
                GameHud.NvTexture = null;
                if (Drinks.VomitTimer < -10) Player.Kill(Player.DeathMsg);
            }
            else if (Player.Sanity < -800)
            {
                if (Rand(3) == 1) GameHud.NvTexture = null;
                if (Rand(6) < 5)
                {
                    GameHud.NvTexture = GorePic();
                    if (_coffinScreenState == 1) Sfx.Play2D(this, @"SFX\Horror\Horror1.ogg");
                    _coffinScreenState = 2;
                }
                Drinks.BlurTimer = 1000;
                if (Drinks.VomitTimer == 0) Drinks.VomitTimer = 1;
            }
            else if (Player.Sanity < -500)
            {
                if (Rand(7) == 1) GameHud.NvTexture = null;
                if (Rand(50) == 1)
                {
                    GameHud.NvTexture = GorePic();
                    if (_coffinScreenState == 0) Sfx.Play2D(this, @"SFX\Horror\Horror0.ogg");
                    _coffinScreenState = Mathf.Max(_coffinScreenState, 1);
                }
            }
            else { GameHud.NvTexture = null; _coffinScreenState = 0; }
        }
        if (e.State3 > 0) e.State3 = Mathf.Max(e.State3 - 1, 0);
        if (e.State3 == 0) { e.State3 = -1; GameHud.NvTexture = null; }
    }

    /// <summary>The CoffinCam screen: watching the coffin on the monitor (CoffinEffect 1).</summary>
    void ScreenWatch895()
    {
        if (_coffinCam is not { ScreenOn: true } || _coffinCam.ScreenGlobal is not { } sg) return;
        bool inSight = Player.BlinkTimer > -5 && Player.Camera.IsPositionInFrustum(sg) && SeeFromCamera(sg);
        if (!inSight) return;
        if (Player.Wearing714 != 0 || Player.WearingHazmat >= 3 || Player.WearingGasMask >= 3) { _coffinCam.SetOverlay(null); return; }
        Player.Sanity -= 1;
        Player.RestoreSanity = false;
        if (Player.Sanity < -1000)
        {
            Player.DeathMsg = "\"What we know is that he died of cardiac arrest. My guess is that it was caused by SCP-895, although it has never been observed affecting video equipment from this far before. Further testing is needed to determine whether SCP-895's \"Red Zone\" is increasing.\"";
            if (Drinks.VomitTimer < -10) Player.Kill(Player.DeathMsg);
        }
        if (Drinks.VomitTimer < 0 && Player.Sanity < -800) Player.Sanity = -1010;
        // the screen holds your gaze
        var cam = B(Player.Camera.GlobalPosition); var at = B(sg);
        float smooth = Mathf.Clamp(15000f / Mathf.Max(-Player.Sanity, 1), 20, 200);
        Player.YawDeg = CurveAngle(YawTo(cam, at), Player.YawDeg, smooth);
        if (Player.Sanity < -800)
        {
            if (Rand(3) == 1) _coffinCam.SetOverlay(null);
            if (Rand(6) < 5)
            {
                _coffinCam.SetOverlay(GorePic());
                if (_coffinScreenState == 1) Sfx.Play2D(this, @"SFX\Horror\Horror1.ogg");
                _coffinScreenState = 2;
            }
            Drinks.BlurTimer = 1000;
            if (Drinks.VomitTimer == 0) Drinks.VomitTimer = 1;
        }
        else if (Player.Sanity < -500)
        {
            if (Rand(7) == 1) _coffinCam.SetOverlay(null);
            if (Rand(50) == 1)
            {
                _coffinCam.SetOverlay(GorePic());
                if (_coffinScreenState == 0) Sfx.Play2D(this, @"SFX\Horror\Horror0.ogg");
                _coffinScreenState = Mathf.Max(_coffinScreenState, 1);
            }
        }
        else _coffinCam.SetOverlay(null);
    }

    bool SeeFromCamera(Vector3 target)
    {
        var q = PhysicsRayQueryParameters3D.Create(Player.Camera.GlobalPosition, target, 1 | DoorNode.DoorLayer, new Godot.Collections.Array<Rid> { Player.GetRid() });
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        return hit.Count == 0 || ((Vector3)hit["position"]).DistanceTo(target) < 0.1f * K;
    }
}
