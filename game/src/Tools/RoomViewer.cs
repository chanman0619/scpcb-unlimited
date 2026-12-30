using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Tools;

/// <summary>
/// Development room viewer: loads one rooms.ini template at a time and drops the player in.
/// PageUp/PageDown cycle rooms, N toggles noclip, F12 saves a screenshot to user://screens.
///
/// Command-line (after "--"): --room=&lt;name&gt;  --screenshot=&lt;file.png&gt; (save after a few frames,
/// then quit)  --pos=x,y,z --yaw=deg (camera override for screenshots)  --data=&lt;CB install&gt;
/// </summary>
public partial class RoomViewer : Node3D
{
    List<RoomTemplate> _rooms = new();
    int _index;
    Node3D? _current;
    PlayerController _player = null!;
    CbAtmosphere _atmo = null!;
    string _baseHud = "";
    string? _modelPath;
    Label _hud = null!;
    string? _screenshotPath;
    int _frames;
    Vector3? _posOverride;
    float _yawOverride;

    public override void _Ready()
    {
        var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        _rooms = RoomTemplate.LoadAll(ini, out _).Where(r => r.MeshPath.Length > 0).ToList();

        _player = new PlayerController { Name = "Player" };
        AddChild(_player);
        _atmo = new CbAtmosphere { Name = "Atmosphere", Camera = _player.Camera };
        AddChild(_atmo);

        var layer = new CanvasLayer();
        _hud = new Label { Position = new Vector2(8, 8) };
        _hud.AddThemeColorOverride("font_color", Colors.White);
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(_hud);
        AddChild(layer);

        string start = "start";
        foreach (var arg in ScpcbD.Core.CmdArgs.All)
        {
            if (arg.StartsWith("--room=")) start = arg[7..].ToLowerInvariant();
            else if (arg.StartsWith("--screenshot=")) _screenshotPath = arg[13..];
            else if (arg.StartsWith("--pos="))
            {
                var p = arg[6..].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                _posOverride = new Vector3(p[0], p[1], p[2]);
            }
            else if (arg.StartsWith("--yaw=")) _yawOverride = float.Parse(arg[6..], System.Globalization.CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--view=")) _atmo.SetDebugView(int.Parse(arg[7..]));
            else if (arg.StartsWith("--model=")) _modelPath = arg[8..];
            else if (arg.StartsWith("--frame=")) _frame = float.Parse(arg[8..], System.Globalization.CultureInfo.InvariantCulture);
            else if (arg == "--animate") _animate = true;
        }
        _index = System.Math.Max(0, _rooms.FindIndex(r => r.Name == start));
        if (_modelPath != null) { ShowModel(_modelPath); return; }
        LoadRoom(_index);
    }

    /// <summary>--model=GFX\...: shows one model under a lamp, 1.5 m in front of the camera, for
    /// checking orientation and materials.</summary>
    float _frame = -1;
    bool _animate;
    ModelAnimator? _anim;

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.RoomViewer");
        if (_anim != null && _animate) _anim.SetFrame((_anim.Frame + 0.5f) % Mathf.Max(1, _anim.FrameCount));
    }

    void ShowModel(string cbPath)
    {
        var model = ModelBuilder.Instantiate(GamePaths.Resolve(cbPath));
        if (model != null && ModelBuilder.GetData(GamePaths.Resolve(cbPath)) is { } md)
        {
            _anim = ModelAnimator.For(model, md);
            if (_anim != null && _frame >= 0) _anim.SetFrame(_frame);
        }
        if (model == null) { _baseHud = $"Failed to load {cbPath}"; return; }
        var aabb = ComputeAabb(model, Transform3D.Identity);
        float size = Mathf.Max(aabb.Size.X, Mathf.Max(aabb.Size.Y, aabb.Size.Z));
        float scale = size > 0 ? 1.2f / size : 1f;
        var holder = new Node3D { Name = "ModelHolder", Scale = Vector3.One * scale, Position = -aabb.GetCenter() * scale };
        holder.AddChild(model);
        AddChild(holder);
        AddChild(new OmniLight3D { Position = new Vector3(1, 2, 2), OmniRange = 10, LightEnergy = 1.5f });
        _player.Noclip = true;
        _player.Teleport(new Vector3(0, -1.8f, 2.2f));
        _baseHud = $"{cbPath}  size {aabb.Size}  (scaled x{scale:0.###} to fit)";
    }

    static Aabb ComputeAabb(Node3D n, Transform3D xf)
    {
        var box = new Aabb();
        bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null)
            {
                var b = t * mi.Mesh.GetAabb();
                box = any ? box.Merge(b) : b; any = true;
            }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, xf);
        return box;
    }

    void LoadRoom(int i)
    {
        _index = (i % _rooms.Count + _rooms.Count) % _rooms.Count;
        var rt = _rooms[_index];
        _current?.QueueFree();

        var sw = System.Diagnostics.Stopwatch.StartNew();
        string path = GamePaths.Resolve(rt.MeshPath);
        var mesh = RMesh.Load(path);
        _current = RMeshBuilder.Build(mesh, path, rt.Name);
        AddChild(_current);
        sw.Stop();

        // Spawn: the rmesh playerstart if present, else the room origin raised to floor level.
        var spawnMarker = _current.GetNode("Entities").GetChildren().OfType<Marker3D>()
            .FirstOrDefault(m => (string)m.GetMeta(Sn.Of("kind")) == "playerstart");
        var spawn = spawnMarker?.Position ?? new Vector3(0, 0.05f, 0);
        if (_posOverride is { } po) { _player.Noclip = true; _player.Teleport(po, Mathf.DegToRad(_yawOverride)); }
        else _player.Teleport(spawn);

        int tris = 0;
        var am = (ArrayMesh)_current.GetNode<MeshInstance3D>("Visual").Mesh;
        for (int s = 0; s < am.GetSurfaceCount(); s++) tris += am.SurfaceGetArrayIndexLen(s) / 3;
        _baseHud = $"[{_index + 1}/{_rooms.Count}] {rt.Name}  shape={rt.Shape}  {rt.MeshPath}\n" +
                    $"{mesh.Surfaces.Count} surfaces -> {am.GetSurfaceCount()} materials, {tris} tris, {mesh.Entities.Count} entities, " +
                    $"{mesh.TriggerBoxes.Count} triggers, built in {sw.ElapsedMilliseconds} ms\n{rt.Description}\n" +
                    "PgUp/PgDn room  WASD move  Shift sprint  Ctrl crouch  N noclip  F2 debug view  F3 fog  F12 screenshot";
        GD.Print($"Loaded {rt.Name} in {sw.ElapsedMilliseconds} ms");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed(Sn.Of("next_room"))) LoadRoom(_index + 1);
        else if (e.IsActionPressed(Sn.Of("prev_room"))) LoadRoom(_index - 1);
        else if (e is InputEventKey { Pressed: true, Keycode: Key.F12 }) SaveScreenshot($"user://screens/{_rooms[_index].Name}.png");
    }

    public override void _Process(double delta)
    {
        _hud.Text = _baseHud + "\n" + _atmo.Describe();
        if (_screenshotPath == null) return;
        if (++_frames == 10)
        {
            try { SaveScreenshot(_screenshotPath); }
            catch (System.Exception ex) { GD.PrintErr($"Screenshot failed: {ex}"); }
            finally { GetTree().Quit(); }
        }
    }

    void SaveScreenshot(string path)
    {
        var img = GetViewport().GetTexture().GetImage();
        var abs = ProjectSettings.GlobalizePath(path);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(abs)!);
        img.SavePng(abs);
        GD.Print($"Screenshot saved: {abs}");
    }
}
