using ScpcbD.Player;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game.Events;

/// <summary>
/// room012: SCP-012, "A Bad Composition". Coming near the lower door opens it and the iron box
/// the composition hangs in jolts open and comes down on its chains; anyone who can see the
/// composition (without a heavy gas mask or hazmat suit) is pulled to it and, over 86 seconds,
/// writes on it in their own blood until they die. Looking away lets the player get back to the door.
/// Agreed changes (docs/scp-registry.md, 2026-11-27): light is the trigger (no pull while the room
/// is dark: its light switch, or a flicker), night vision is infrared viewing and so immune, the
/// iron box on its chains is CB's own (room012_2.b3d, the scroll of room012_3.b3d lying on its cushion), and
/// NPCs who see it lit are pulled in too and die writing.
/// </summary>
public partial class EventSystem
{
    Node3D? _012Platform;
    Node3D? _012Sheet;
    MeshInstance3D? _012Light;
    AudioStreamPlayer3D? _012Music, _012Music2;
    AudioStreamPlayer? _012Voice;
    float _012Base;
    Node3D? _012Door, _012Switch, _012Lever;
    MeshInstance3D? _012SwitchLamp;
    readonly System.Collections.Generic.List<MeshInstance3D> _012RoomMeshes = new();
    float _012Flicker, _012FlickerIn = 70 * 30, _012Mul = 1;
    RoomInstance? _012Room;
    /// <summary>The room's lights (e.Str "dark" = switched off).</summary>
    bool _012SwitchedOff;
    /// <summary>From the middle of the box to its open front (m).</summary>
    const float Front012 = 0.6f;
    /// <summary>How far the chains let it down (CB units): CB's own, down to the stand.</summary>
    const float Drop012 = 448;

    /// <summary>How near the middle of the box (Blitz units) the writing starts: CB's 0.6 and a little for the stand's corners.</summary>
    const float Reach012 = 0.7f;

    void Build012(RoomInstance r)
    {
        if (!r.Objects.TryGetValue(2, out var o2)) return;
        _012Base = o2.Y;
        _012Room = r;
        _012Platform = new Node3D { Name = "Box012", Position = Units.FromBlitz(o2.X, o2.Y, o2.Z) };
        AddChild(_012Platform);
        // the front faces the lower door (where whoever comes in looks up from)
        var dd = r.RoomDoors[0];
        if (dd != null)
        {
            var to = Units.FromBlitz(dd.X, o2.Y, dd.Z) - _012Platform.Position;
            // square to the room, as in CB
            float ra = Mathf.DegToRad(r.Angle), q = Mathf.Pi / 2;
            _012Platform.Rotation = new Vector3(0, ra + Mathf.Round((Mathf.Atan2(to.X, to.Z) - ra) / q) * q, 0);
        }
        BuildBox012(_012Platform);
        // the light switch, beside the chamber door on the corridor side: lights off before going in
        var sw = MapGenerator.RotY(new System.Numerics.Vector3(-512 * RS + 0.62f, -768 * RS + 0.7f, -336 * RS - 0.135f), r.Angle);
        _012Switch = new Node3D { Name = "Switch012", Position = Units.FromBlitz(r.X + sw.X, r.Y + sw.Y, r.Z + sw.Z), Rotation = new Vector3(0, Mathf.DegToRad(r.Angle), 0) };
        AddChild(_012Switch);
        var plate = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.77f, 0.72f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _012Switch.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 0.18f, 0.02f) }, MaterialOverride = plate });
        _012Lever = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.025f, 0.06f, 0.03f) }, Position = new Vector3(0, 0, 0.02f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.24f, 0.22f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } };
        _012Switch.AddChild(_012Lever);
        _012SwitchLamp = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.008f, Height = 0.016f }, Position = new Vector3(0, 0.065f, 0.012f) };
        _012Switch.AddChild(_012SwitchLamp);
        var label = new Label3D { Text = "SCP-012\nCHAMBER LIGHTS", FontSize = 22, PixelSize = 0.0011f, Modulate = new Color(0.1f, 0.1f, 0.1f), Position = new Vector3(0, 0.13f, 0.002f), OutlineSize = 0, Shaded = false };
        _012Switch.AddChild(label);
        // the room's own meshes, to dim when the lights go off
        if (Facility.RoomNodes.TryGetValue(r, out var rn))
            foreach (var n in rn.FindChildren("*", "MeshInstance3D", true, false))
                if (n is MeshInstance3D mi && mi.Mesh != null && mi.Mesh.GetSurfaceCount() > 0 && (mi.MaterialOverride ?? mi.Mesh.SurfaceGetMaterial(0)) is ShaderMaterial sm && sm.Shader?.ResourcePath.Contains("rmesh_lightmapped") == true)
                    _012RoomMeshes.Add(mi);
        if (_012Sheet != null) Paint012(0);
        if (r.Objects.TryGetValue(3, out var o3))
        {
            _012Light = MakeSprite("GFX\\light2.jpg", new Vector3(o3.X, o3.Y, o3.Z), 0.015f, 0.015f, null, true, false);
            _012Light.Visible = false;
        }
    }

    /// <summary>The plain (not lightmapped) materials of the box, each with its own colour, to dim with the lights.</summary>
    readonly System.Collections.Generic.List<(StandardMaterial3D m, Color c)> _012Plain = new();
    StandardMaterial3D? _012Paper;
    const float PaperGlow = 0.3f;
    static readonly bool Log012Fit = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--log012") >= 0;
    static Transform3D RelTo(Node3D root, Node3D n) { var t = Transform3D.Identity; for (Node? c = n; c != null && c != root; c = c.GetParent()) if (c is Node3D c3) t = c3.Transform * t; return t; }

    /// <summary>
    /// CB's own models (user 2026-12-24: "make scp-012 look how it should"): the iron box open at the front on its four
    /// chains (which is also the article's: "encased in an iron-shielded box, suspended from the ceiling"), and the
    /// scroll lying on the cushion in it. Its front flap is hung on a hinge of its own, so the breach can jolt it open.
    /// </summary>
    void BuildBox012(Node3D box)
    {
        const float scale = RS * K;
        _012Plain.Clear();
        if (ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\room012_2.b3d")) is { } cb)
        {
            cb.Scale = Vector3.One * scale;
            box.AddChild(cb);
            MeshInstance3D? flap = null;
            foreach (var n in cb.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                var bb = RelTo(cb, mi) * mi.GetAabb();
                if (bb.End.Z > 120 && bb.End.Y is > 100 and < 200) flap = mi;
                bool lit = false;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                    if (mi.Mesh.SurfaceGetMaterial(i) is ShaderMaterial) lit = true;
                    else if (mi.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D sm)
                    {
                        var own = (StandardMaterial3D)sm.Duplicate();
                        mi.SetSurfaceOverrideMaterial(i, own);
                        _012Plain.Add((own, own.AlbedoColor));
                    }
                if (lit) _012RoomMeshes.Add(mi);
            }
            if (flap != null)
            {
                var at = RelTo(cb, flap);
                _012Door = new Node3D { Name = "Flap012", Position = new Vector3(0, 57, 52) };
                cb.AddChild(_012Door);
                flap.GetParent().RemoveChild(flap);
                flap.Owner = null;
                _012Door.AddChild(flap);
                flap.Transform = new Transform3D(Basis.Identity, -_012Door.Position) * at;
            }
            if (Log012Fit) GD.Print($"012 box: flap {(flap != null ? "hinged" : "MISSING")}, {_012Plain.Count} plain materials");
        }
        if (ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\room012_3.b3d")) is not { } page) return;
        _012Paper = new StandardMaterial3D { SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled, EmissionEnabled = true, EmissionEnergyMultiplier = PaperGlow, EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply, Emission = Colors.White, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
        var all = new Aabb(); bool first = true;
        foreach (var n in page.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            var bb = RelTo(page, mi) * mi.GetAabb();
            all = first ? bb : all.Merge(bb); first = false;
            mi.MaterialOverride = _012Paper;
        }
        // the sheet's node is at the scroll's middle: what the eyes and hands go to
        _012Sheet = new Node3D { Name = "Sheet", Position = all.GetCenter() * scale };
        box.AddChild(_012Sheet);
        page.Scale = Vector3.One * scale;
        page.Position = -_012Sheet.Position;
        _012Sheet.AddChild(page);
    }

    /// <summary>The room's lights: lit, switched off, or mid-flicker (CB lightmaps dimmed in the shader).</summary>
    void Lights012(float mul)
    {
        if (Mathf.IsEqualApprox(mul, _012Mul)) return;
        _012Mul = mul;
        foreach (var mi in _012RoomMeshes) if (IsInstanceValid(mi)) mi.SetInstanceShaderParameter("light_mul", mul);
        float km = Mathf.Max(mul, 0.04f);
        foreach (var (m, c) in _012Plain) m.AlbedoColor = new Color(c.R * km, c.G * km, c.B * km, c.A);
        if (_012Paper != null) { float pk = mul * mul; _012Paper.AlbedoColor = new Color(pk, pk, pk); _012Paper.EmissionEnergyMultiplier = PaperGlow * pk; }
    }

    /// <summary>EntityTexture(Objects[4], scp-012_N.jpg, 0, 1): the composition, more of it in blood each time.</summary>
    void Paint012(int n)
    {
        if (_012Paper == null) return;
        _012Paper.AlbedoTexture = _012Paper.EmissionTexture = TextureCache.Load(GamePaths.Resolve($"GFX\\map\\scp-012_{n}.jpg"));
    }

    /// <summary>Is the composition lit right now (switch on, no flicker)?</summary>
    bool Lit012 => !_012SwitchedOff && _012Flicker <= 0;

    bool Room012(EventInstance e)
    {
        var r = e.Room;
        _012SwitchedOff = e.Str == "dark";
        // NPCs drawn in (even with the player elsewhere): they walk under it and write until they die
        if (e.State > 0) Npcs012(e);
        if (PlayerRoom != r) return false;
        // the light switch
        if (_012Switch != null)
        {
            if (ButtonPressed(_012Switch))
            {
                e.Str = _012SwitchedOff ? "" : "dark";
                _012SwitchedOff = !_012SwitchedOff;
                Sfx.Play3D(_012Switch, "SFX\\Interact\\LeverFlip.ogg");
                Messages.Show(_012SwitchedOff ? "You switch off the chamber lights." : "You switch on the chamber lights.", 70 * 3);
            }
            if (_012Lever != null) _012Lever.RotationDegrees = new Vector3(_012SwitchedOff ? 30 : -30, 0, 0);
            if (_012SwitchLamp != null) _012SwitchLamp.MaterialOverride = new StandardMaterial3D { AlbedoColor = _012SwitchedOff ? new Color(0.9f, 0.15f, 0.1f) : new Color(0.2f, 1f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        }
        // a flicker now and then (the breach's power trouble): a moment of dark
        if (!_012SwitchedOff)
        {
            if (_012Flicker > 0) _012Flicker--;
            else if (--_012FlickerIn <= 0) { _012Flicker = Rand(10, 55); _012FlickerIn = 70 * Rand(18, 40); }
        }
        else _012Flicker = 0;
        Lights012(_012SwitchedOff ? 0.06f : _012Flicker > 0 ? (_012Flicker % 8 < 4 ? 0.12f : 0.5f) : 1f);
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

        LoopAt(ref _012Music, _012Light, "SFX\\Music\\012Golgotha.ogg", 5, 1);
        Pose012(e);
        // the light blinks
        e.State2 += 1;
        if (_012Light != null) _012Light.Visible = e.State2 < 250 && Lit012;
        if (e.State2 > 300) e.State2 = 200;

        if (Player.Wearing714 != 0 || Player.WearingGasMask >= 3 || Player.WearingHazmat >= 3) return false;
        var target = Target012(e);
        var cam = B(Player.Camera.GlobalPosition);
        var pl = PB;
        // how near they've come is measured to the middle of the box, over the stand, as CB does: the page hangs on the back
        // wall, and from the front the stand stopped the player a hair outside 0.6 of it (drawn in, but never writing)
        var mid = Obj(e, 2);
        float dist = new Vector2(pl.X - mid.X, pl.Z - mid.Z).Length();
        // in the dark it can't be read; through night vision (infrared) it's harmless
        bool sees = Lit012 && Player.WearingNightVision == 0 && Visible(target + (cam - target).Normalized() * 0.3f, cam);
        if (Log012Fit && Engine.GetPhysicsFrames() % 140 == 0)
        {
            var to = target + (cam - target).Normalized() * 0.3f;
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(new Vector3(to.X, to.Y, -to.Z) * K, Player.Camera.GlobalPosition, 1 | DoorNode.DoorLayer, new Godot.Collections.Array<Rid> { Player.GetRid() }));
            GD.Print($"[012] sees {sees} lit {Lit012} target {target} cam {cam} blocked by {(hit.Count > 0 ? ((Node)hit["collider"]).GetPath() + " at " + hit["position"] : "nothing")} force {Player.ForceMove:0.00} dist {dist:0.00} s3 {e.State3:0} yaw {Player.YawDeg:0}");
        }
        if (!sees && e.State3 > 0 && Player.ForceMove == 0 && dist < Reach012 && !Lit012 && _012Flicker <= 0 && e.State3 < 86 * 70 && ((int)e.State3 % 700) == 0)
            Messages.Show("In the dark the notes are gone. Your hands are shaking.", 70 * 4);
        if (sees)
        {
            // drawn to it
            // the second track swells as the player writes
            LoopAt(ref _012Music2, _012Light, @"SFX\Music\012.ogg", 10, e.State3 / (86f * 70f));
            float smooth = 80 - e.State3 / 200f;
            Player.YawDeg = CurveAngle(YawTo(pl, target), Player.YawDeg, smooth);
            float pitch = -Mathf.RadToDeg(Mathf.Atan2(target.Y - cam.Y, new Vector2(target.X - cam.X, target.Z - cam.Z).Length()));
            Player.PitchDeg = CurveAngle(pitch, Player.PitchDeg, smooth);
            if (dist < Reach012)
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
                    Player.KillAs(DeathKind.Bleed, null, "Subject D-9341 found in a pool of blood next to SCP-012. Subject seems to have ripped open his wrists and written three extra lines to the composition before dying of blood loss.");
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

    /// <summary>The box comes down on its chains and its door drops open (e.State 0..90).</summary>
    void Pose012(EventInstance e)
    {
        if (e.State < 90) e.State = Units.CurveValue(90, e.State, 500);
        if (_012Platform == null) return;
        float drop = Drop012 * Mathf.Sin(Mathf.DegToRad(e.State));
        var pb = B(_012Platform.GlobalPosition);
        _012Platform.GlobalPosition = Units.FromBlitz(pb.X, (_012Base / RS - drop) * RS, pb.Z);
        // the door: jolted open at once, swinging a little as it settles
        if (_012Door != null)
        {
            float t = Mathf.Min(e.State / 25f, 1);
            // the model has it standing open; shut is 125 degrees down from there
            float swing = 125 * t + Mathf.Sin(e.State * 0.5f) * 10 * (1 - Mathf.Min(e.State / 90f, 1));
            _012Door.RotationDegrees = new Vector3(125 - swing, 0, 0);
        }
    }

    /// <summary>The middle of the composition (Blitz units): what the eyes are pulled to.</summary>
    Vector3 Target012(EventInstance e) => _012Sheet != null ? B(_012Sheet.GlobalPosition) : Obj(e, 2);

    /// <summary>NPCs who can see it lit are drawn in, write, and die; darkness lets them go.</summary>
    readonly System.Collections.Generic.HashSet<ScpcbD.World.Npcs.NpcHuman> _012Drawn = new();
    Vector3 _012Swing;

    void Npcs012(EventInstance e)
    {
        if (_012Sheet == null || _012Room == null) return;
        var sheet = _012Sheet.GlobalPosition;
        // they walk at the box itself (the stand stops them at its edge, from whichever side they came)
        var home = Units.FromBlitz(_012Room.Objects[2].X, 0, _012Room.Objects[2].Z);
        var under = home;
        // the box turns on its chains to face the one writing and swings out to them, its opening
        // within reach (the stand keeps them back)
        var swingTo = Vector3.Zero;
        foreach (var w in _012Drawn)
            if (IsInstanceValid(w) && w.CompelHeld > 0)
            {
                var to = w.GlobalPosition - home; to.Y = 0;
                float want = Mathf.Atan2(to.X, to.Z);
                float cur = _012Platform!.Rotation.Y;
                _012Platform.Rotation = new Vector3(0, cur + Mathf.Wrap(want - cur, -Mathf.Pi, Mathf.Pi) / 60f, 0);
                swingTo = to.Normalized() * Mathf.Clamp(to.Length() - 0.42f - Front012, 0, 0.55f);
                break;
            }
        _012Swing = _012Swing.Lerp(swingTo, 0.012f);
        var pp = _012Platform!.GlobalPosition;
        _012Platform.GlobalPosition = new Vector3(home.X + _012Swing.X, pp.Y, home.Z + _012Swing.Z);
        foreach (var h in ScpcbD.World.Npcs.NpcHuman.All)
        {
            if (!IsInstanceValid(h)) continue;
            bool mine = _012Drawn.Contains(h);
            if (h.IsDead || h.KnockedOut > 0) { if (mine) { h.Release(); h.ReachR = h.ReachL = null; _012Drawn.Remove(h); } continue; }
            if (mine)
            {
                if (!Lit012 && _012Flicker <= 0) { h.Release(); h.ReachR = h.ReachL = null; _012Drawn.Remove(h); if (PopLog012) GD.Print($"[012] {h.Name} is free in the dark"); continue; } // the dark breaks it (not a moment's flicker)
                if (h.CompelHeld > 70 * 28)
                {
                    h.Release(); h.ReachR = h.ReachL = null; _012Drawn.Remove(h);
                    h.Die();
                    Decals.SpawnOnFloor(this, 17, h.GlobalPosition, 0.45f);
                    Paint012(Mathf.Min(3, 1 + (int)(e.State3 / (30 * 70))));
                    if (PopLog012) GD.Print($"[012] {h.Name} died writing");
                }
                else { h.CompelLook = sheet; Write012(h, sheet); }
                continue;
            }
            if (h.CompelAt != null || !Lit012) continue;
            var eye = h.GlobalPosition + Vector3.Up * 1.0f;
            if (eye.DistanceTo(sheet) > 9 || Mathf.Abs(h.GlobalPosition.Y - (sheet.Y - 1.5f)) > 2.5f) continue;
            var fwd = new Vector3(-Mathf.Sin(Mathf.DegToRad(h.Yaw)), 0, -Mathf.Cos(Mathf.DegToRad(h.Yaw)));
            if ((sheet - eye).Normalized().Dot(fwd) < 0.2f) continue;
            if (GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(eye, sheet, 1)).Count > 0) continue;
            h.Compel(under with { Y = h.GlobalPosition.Y }, sheet); _012Drawn.Add(h);
            if (PopLog012) GD.Print($"[012] {h.Name} is drawn to SCP-012");
        }
    }
    /// <summary>
    /// The writing, as CB's text tells it for the player: a few seconds staring up at it; then they
    /// dig their nails into the left wrist and tear it open (the right hand clawing at it, blood
    /// dripping); then they reach up and write on the composition in their own blood, going back to
    /// the wound now and then for more, until they drop.
    /// </summary>
    void Write012(ScpcbD.World.Npcs.NpcHuman h, Vector3 sheet)
    {
        float t = h.CompelHeld / 70f;
        var fwd = new Vector3(-Mathf.Sin(Mathf.DegToRad(h.Yaw)), 0, -Mathf.Cos(Mathf.DegToRad(h.Yaw)));
        var right = fwd.Cross(Vector3.Up);
        var chest = h.GlobalPosition + Vector3.Up * 0.62f + fwd * 0.3f; // origin 0.64 m above the floor: chest height
        if (t < 3.5f) { h.ReachR = h.ReachL = null; return; }
        // the held-out left wrist, a little to the left of the chest
        var wrist = chest - right * 0.06f + Vector3.Up * 0.04f;
        bool tearing = t < 11 || (t % 5f) < 1.2f;
        float k = h.CompelHeld;
        if (tearing)
        {
            h.ReachL = wrist;
            // clawing: short sharp jerks along the forearm
            float jerk = Mathf.Abs(Mathf.Sin(k * 0.45f)) * 0.07f;
            h.ReachR = wrist + right * 0.03f + fwd * 0.02f - (wrist - (h.GlobalPosition + Vector3.Up * 0.5f)).Normalized() * jerk + Vector3.Up * Mathf.Sin(k * 0.9f) * 0.015f;
        }
        else
        {
            // writing: the right hand on the page in small strokes, the torn left wrist held against the chest
            h.ReachL = chest - right * 0.02f - Vector3.Up * 0.12f;
            float line = Mathf.Floor(k / 90f) % 4;
            float u = (k % 90f) / 90f;
            // the scroll lies on the cushion: the lines run across it, each nearer than the last, on the half toward them
            var near = (h.GlobalPosition - sheet with { Y = h.GlobalPosition.Y }).Normalized();
            h.ReachR = sheet + right * (-0.15f + u * 0.3f) + near * (0.12f + line * 0.06f) + Vector3.Up * (0.02f + Mathf.Sin(k * 0.6f) * 0.015f);
        }
        // blood off the wrist
        if ((int)k % (tearing ? 25 : 60) == 0 && t > 5 && h.Wrist(false) is { } w)
{ Decals.SpawnOnFloor(this, Rand(2, 3), w, tearing ? 0.1f : 0.07f); if (Rand(1, 3) == 1) Sfx.Play3D(h, $"SFX\\Character\\D9341\\BloodDrip{Rand(0, 3)}.ogg", 5, 0.6f); }
        if ((int)k == (int)(70 * 5.5f)) Sfx.Play3D(h, "SFX\\Character\\D9341\\Damage4.ogg", 8);
    }

    static readonly bool PopLog012 = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--log012") >= 0;
}
