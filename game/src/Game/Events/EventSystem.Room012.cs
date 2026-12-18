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
/// iron-shielded box hung from the ceiling replaces CB's platform (the article's procedures), and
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
    readonly System.Collections.Generic.List<MeshInstance3D> _012ChainL = new(), _012RoomMeshes = new();
    float _012ChainTop, _012Flicker, _012FlickerIn = 70 * 30, _012Mul = 1;
    RoomInstance? _012Room;
    /// <summary>The room's lights (e.Str "dark" = switched off).</summary>
    bool _012SwitchedOff;
    /// <summary>Box size (m): the composition hangs inside, on its back wall.</summary>
    const float Box012W = 0.95f, Box012H = 1.05f, Box012D = 0.5f;
    /// <summary>How far the chains let it down (CB units of RoomScale below its start; CB's platform went 448).</summary>
    const float Drop012 = 312; // the box bottom about 1.3 m up, just clear of the stand: low enough to reach in over its edge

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
            _012Platform.Rotation = new Vector3(0, Mathf.Atan2(to.X, to.Z), 0);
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

    /// <summary>
    /// The iron-shielded box (the article: "encased in an iron-shielded box, suspended from the
    /// ceiling"): five riveted plates and a front door hinged at the bottom, hung on two chains. The
    /// breach jolts it: the door drops open and the winch lets it down; the composition is pinned
    /// to its back wall.
    /// </summary>
    StandardMaterial3D? _012Iron, _012Dark;
    static readonly bool Log012Fit = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--log012") >= 0;
    static Transform3D RelTo(Node3D root, Node3D n) { var t = Transform3D.Identity; for (Node? c = n; c != null && c != root; c = c.GetParent()) if (c is Node3D c3) t = c3.Transform * t; return t; }
    static readonly Color IronCol = new(0.58f, 0.56f, 0.54f), DarkCol = new(0.1f, 0.09f, 0.085f);

    void BuildBox012(Node3D box)
    {
        // fullbright like CB's props in a lightmapped room; dimmed with the room's lights
        var iron = _012Iron = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\map\\dirtymetal.jpg")), AlbedoColor = IronCol, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Uv1Scale = new Vector3(1.5f, 1.5f, 1) };
        var dark = _012Dark = new StandardMaterial3D { AlbedoColor = DarkCol, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        void Plate(Vector3 c, Vector3 size, Node3D? parent = null) => (parent ?? box).AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = c, MaterialOverride = iron });
        const float t = 0.025f, w = Box012W, h = Box012H, d = Box012D;
        // the box hangs below its node: top at y = -0.15 (the shackles above it)
        float top = -0.15f, mid = top - h / 2;
        Plate(new Vector3(0, top - t / 2, 0), new Vector3(w, t, d));
        Plate(new Vector3(0, top - h + t / 2, 0), new Vector3(w, t, d));
        Plate(new Vector3(-w / 2 + t / 2, mid, 0), new Vector3(t, h - 2 * t, d));
        Plate(new Vector3(w / 2 - t / 2, mid, 0), new Vector3(t, h - 2 * t, d));
        Plate(new Vector3(0, mid, -d / 2 + t / 2), new Vector3(w - 2 * t, h - 2 * t, t));
        // edge bands and rivets
        foreach (float y in new[] { top - 0.02f, top - h + 0.02f })
            foreach (float z in new[] { -d / 2, d / 2 })
                box.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w + 0.012f, 0.04f, 0.012f) }, Position = new Vector3(0, y, z), MaterialOverride = dark });
        // the door: a flap hinged along the top front edge (it swings up and out, clear of anyone
        // reaching in underneath; user report 2026-12-09: a bottom-hinged door was in the way of the arm)
        _012Door = new Node3D { Position = new Vector3(0, top, d / 2) };
        box.AddChild(_012Door);
        Plate(new Vector3(0, -h / 2, -t / 2), new Vector3(w, h, t), _012Door);
        _012Door.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.18f, 0.05f, 0.03f) }, Position = new Vector3(0, -h + 0.12f, 0.01f), MaterialOverride = dark }); // latch
        for (int i = 0; i < 3; i++)
            _012Door.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w * 0.9f, 0.03f, 0.008f) }, Position = new Vector3(0, -0.2f - i * 0.33f, 0.004f), MaterialOverride = dark });
        // the composition on the back wall, facing out
        // CB's own composition model (its texture is an atlas mapped onto the model's pages), stood
        // up on the back wall and scaled to fit
        var sheet = new Node3D { Name = "Sheet", Position = new Vector3(0, mid, -d / 2 + t + 0.01f) };
        box.AddChild(sheet);
        if (ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\room012_3.b3d")) is { } cb)
        {
            var bb = new Aabb(); bool first = true;
            foreach (var n in cb.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                var tb = RelTo(cb, mi) * mi.GetAabb();
                bb = first ? tb : bb.Merge(tb); first = false;
            }
            var holder = new Node3D();
            sheet.AddChild(holder);
            holder.AddChild(cb);
            // the thinnest axis is its face normal: lying flat (Y) it is turned up to face out (+Z)
            var sz = bb.Size;
            if (sz.Y <= sz.X && sz.Y <= sz.Z) holder.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
            else if (sz.X <= sz.Y && sz.X <= sz.Z) holder.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
            var faceSize = holder.Basis * sz; faceSize = faceSize.Abs();
            float k = Mathf.Min(0.82f / Mathf.Max(faceSize.Y, 0.001f), 0.86f / Mathf.Max(faceSize.X, 0.001f));
            holder.Scale = Vector3.One * k;
            cb.Position = -bb.GetCenter();
            if (Log012Fit) GD.Print($"012 sheet model aabb {bb} -> rot {holder.RotationDegrees} scale {k:0.000}");
        }
        _012Sheet = sheet;
        // shackles and two chains up into the ceiling
        _012ChainTop = 1.6f;
        foreach (float x in new[] { -w / 2 + 0.12f, w / 2 - 0.12f })
        {
            box.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.03f, OuterRadius = 0.045f }, Position = new Vector3(x, top + 0.04f, 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0), MaterialOverride = dark });
            var chain = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 1 }, MaterialOverride = dark };
            box.AddChild(chain);
            chain.SetMeta("x", x);
            _012ChainL.Add(chain);
        }
        Chains012(0);
    }

    /// <summary>The chains run from the shackles up to the ceiling (they pay out as the box comes down).</summary>
    void Chains012(float dropped)
    {
        foreach (var c in _012ChainL)
        {
            float len = _012ChainTop + dropped;
            c.Scale = new Vector3(1, len, 1);
            c.Position = new Vector3((float)c.GetMeta("x"), -0.11f + len / 2, 0);
        }
    }

    /// <summary>The room's lights: lit, switched off, or mid-flicker (CB lightmaps dimmed in the shader).</summary>
    void Lights012(float mul)
    {
        if (Mathf.IsEqualApprox(mul, _012Mul)) return;
        _012Mul = mul;
        foreach (var mi in _012RoomMeshes) if (IsInstanceValid(mi)) mi.SetInstanceShaderParameter("light_mul", mul);
        float km = Mathf.Max(mul, 0.04f);
        if (_012Iron != null) _012Iron.AlbedoColor = new Color(IronCol.R * km, IronCol.G * km, IronCol.B * km);
        if (_012Dark != null) _012Dark.AlbedoColor = new Color(DarkCol.R * km, DarkCol.G * km, DarkCol.B * km);
        if (_012Sheet != null) foreach (var n in _012Sheet.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)n).Transparency = 0;
        if (_012Sheet is MeshInstance3D sm && sm.MaterialOverride is StandardMaterial3D pm) { float k = Mathf.Max(mul, 0.04f); pm.AlbedoColor = new Color(0.8f * k, 0.78f * k, 0.74f * k); }
    }

    /// <summary>EntityTexture(Objects[4], scp-012_N.jpg, 0, 1): the composition, more of it in blood each time.</summary>
    void Paint012(int n)
    {
        if (_012Sheet == null) return;
        var tex = TextureCache.Load(GamePaths.Resolve($"GFX\\map\\scp-012_{n}.jpg"));
        if (_012Sheet is MeshInstance3D own && own.MaterialOverride is StandardMaterial3D om) { om.AlbedoTexture = tex; return; }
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
        // in the dark it can't be read; through night vision (infrared) it's harmless
        bool sees = Lit012 && Player.WearingNightVision == 0 && Visible(target + (cam - target).Normalized() * 0.3f, cam);
        if (!sees && e.State3 > 0 && Player.ForceMove == 0 && new Vector2(pl.X - target.X, pl.Z - target.Z).Length() < 0.6f && !Lit012 && _012Flicker <= 0 && e.State3 < 86 * 70 && ((int)e.State3 % 700) == 0)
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
        Chains012(drop * RS * K);
        // the door: jolted open at once, swinging a little as it settles
        if (_012Door != null)
        {
            float t = Mathf.Min(e.State / 25f, 1);
            float swing = 115 * t + Mathf.Sin(e.State * 0.5f) * 10 * (1 - Mathf.Min(e.State / 90f, 1));
            _012Door.RotationDegrees = new Vector3(-swing, 0, 0);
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
                swingTo = to.Normalized() * Mathf.Clamp(to.Length() - 0.62f - Box012D / 2, 0, 0.55f);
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
            var page = sheet + right * (-0.18f + u * 0.36f) + Vector3.Up * (0.26f - line * 0.1f + Mathf.Sin(k * 0.6f) * 0.015f);
            h.ReachR = page + (h.GlobalPosition - sheet with { Y = h.GlobalPosition.Y }).Normalized() * 0.04f;
        }
        // blood off the wrist
        if ((int)k % (tearing ? 25 : 60) == 0 && t > 5 && h.Wrist(false) is { } w)
{ Decals.SpawnOnFloor(this, Rand(2, 3), w, tearing ? 0.1f : 0.07f); if (Rand(1, 3) == 1) Sfx.Play3D(h, $"SFX\\Character\\D9341\\BloodDrip{Rand(0, 3)}.ogg", 5, 0.6f); }
        if ((int)k == (int)(70 * 5.5f)) Sfx.Play3D(h, "SFX\\Character\\D9341\\Damage4.ogg", 8);
    }

    static readonly bool PopLog012 = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--log012") >= 0;
}
