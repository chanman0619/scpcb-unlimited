using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// Main game scene: generates a facility from a seed and drops the player into the start room
/// (CB's post-intro spawn). Command line after "--": --seed=&lt;text&gt; (random if omitted),
/// --spawn=&lt;room name&gt;, --screenshot=&lt;file&gt; (render, save, quit), --data=&lt;CB install&gt;.
/// </summary>
public partial class GameRoot : Node3D
{
    Facility _facility = null!;
    PlayerController _player = null!;
    CbAtmosphere _atmo = null!;
    Label _hud = null!;
    string? _screenshot;
    int _frames;

    public override void _Ready()
    {
        string seed = "", spawn = "start";
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--seed=")) seed = a[7..];
            else if (a.StartsWith("--spawn=")) spawn = a[8..].ToLowerInvariant();
            else if (a.StartsWith("--screenshot=")) _screenshot = a[13..];
            else if (a == "--topdown") _topdown = true;
            else if (a.StartsWith("--shotframe=")) _shotFrame = int.Parse(a[12..]);
            else if (a == "--usedoor") _useDoorTest = true;
        }
        if (seed == "") seed = RandomSeed();

        _facility = Facility.Generate(seed);
        AddChild(_facility);

        _player = new PlayerController { Name = "Player" };
        AddChild(_player);
        _atmo = new CbAtmosphere { Name = "Atmosphere", Camera = _player.Camera };
        AddChild(_atmo);
        DoorNode.Players.Clear();
        DoorNode.Players.Add(_player);
        _interaction = new Interaction { Name = "Interaction", Player = _player, Facility = _facility };
        AddChild(_interaction);
        AddChild(new GameHud { Name = "Hud", Interaction = _interaction, Camera = _player.Camera });

        var room = _facility.FindRoom(spawn) ?? _facility.FindRoom("start") ?? _facility.Layout.Rooms[0];
        var node = _facility.RoomNodes[room];
        var marker = node.GetNode("Entities").GetChildren().OfType<Marker3D>()
            .FirstOrDefault(m => (string)m.GetMeta("kind") == "playerstart");
        var spawnPos = marker != null ? node.ToGlobal(marker.Position) : node.GlobalPosition + new Vector3(0, 0.05f, 0);
        _player.Teleport(spawnPos, node.Rotation.Y);

        var layer = new CanvasLayer();
        _hud = new Label { Position = new Vector2(8, 8) };
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(_hud);
        AddChild(layer);
        _hudBase = $"seed: {seed}   {_facility.Layout.Rooms.Count} rooms, {_facility.Layout.Doors.Count} doors   spawn: {room.Template.Name}\n" +
                   "WASD move  Shift sprint  Ctrl crouch  Click buttons  N noclip  F2 debug view  F3 fog";
        if (_topdown) CallDeferred(nameof(SetupTopdown));
    }

    string _hudBase = "";
    Interaction _interaction = null!;
    bool _useDoorTest;
    bool _topdown;
    int _shotFrame = 20;

    /// <summary>--topdown: orthographic overview of the whole facility (ceilings cull away from
    /// above), fog off. For checking room rotation and alignment.</summary>
    void SetupTopdown()
    {
        _atmo.Camera = null;
        _atmo.Environment.FogEnabled = false;
        float size = (_facility.Layout.Width + 1) * 8f * Units.BlitzToMeters;
        var cam = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = size,
            Near = 1, Far = 400,
            Position = new Vector3(size / 2f - 8f, 150, -size / 2f + 8f),
            RotationDegrees = new Vector3(-90, 0, 0),
            Current = true,
        };
        AddChild(cam);
    }

    /// <summary>--usedoor: stand in front of the nearest door (frame 5), report whether its
    /// button is targeted (frame 10), then press it like a click would. Test hook for screenshots.</summary>
    DoorNode? _testDoor;
    void UseDoorTest()
    {
        if (_frames == 5)
        {
            float bd = float.MaxValue;
            foreach (var d in _facility.Doors)
            {
                float dist = d.GlobalPosition.DistanceTo(_player.GlobalPosition);
                if (dist < bd && d.Data.Kind == 0) { bd = dist; _testDoor = d; }
            }
            if (_testDoor == null) return;
            // Blitz door-local (0.35, 0, -0.55), facing the door (+z).
            _player.Teleport(_testDoor.ToGlobal(Units.FromBlitz(0.35f, 0f, -0.55f)), _testDoor.Rotation.Y);
        }
        else if (_frames == 10 && _testDoor != null)
        {
            var target = _interaction.ClosestDoor;
            GD.Print($"usedoor: Door{_testDoor.Data.Index} open={_testDoor.Open} keycard={_testDoor.Data.KeyCard}; targeted button: " +
                     (target != null ? $"Door{target.Data.Index} #{_interaction.ClosestButtonIndex}" : "none"));
            _testDoor.Use();
            GD.Print($"usedoor: now open={_testDoor.Open}  msg=\"{Messages.Text}\"");
        }
    }
    /// <summary>CB's menu seed: random letters/digits, 5..15 chars long, per Menu.bb's generator.</summary>
    static string RandomSeed()
    {
        var rng = new System.Random();
        int len = rng.Next(5, 9);
        var chars = new char[len];
        for (int i = 0; i < len; i++) chars[i] = rng.Next(2) == 0 ? (char)('0' + rng.Next(10)) : (char)('a' + rng.Next(26));
        return new string(chars);
    }

    public override void _Process(double delta)
    {
        var p = _player.GlobalPosition / Units.BlitzToMeters;
        int gx = Mathf.RoundToInt(p.X / 8f), gy = Mathf.RoundToInt(-p.Z / 8f);
        var here = _facility.Layout.Rooms.Find(r => r.Y == 0 && r.GridX == gx && r.GridY == gy);
        _hud.Text = _hudBase + $"\nroom: {here?.Template.Name ?? "-"} ({gx},{gy})   button: {(_interaction.ClosestDoor != null ? "Door" + _interaction.ClosestDoor.Data.Index : "-")}   {_atmo.Describe()}   {Engine.GetFramesPerSecond()} fps";

        _frames++;
        if (_useDoorTest) UseDoorTest();
        if (_screenshot != null && _frames == _shotFrame)
        {
            GD.Print($"fps at frame {_frames}: {Engine.GetFramesPerSecond()}  draw calls: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}  " +
                     $"objects: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)}");
            try
            {
                var img = GetViewport().GetTexture().GetImage();
                var abs = ProjectSettings.GlobalizePath(_screenshot);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(abs)!);
                img.SavePng(abs);
                GD.Print($"Screenshot saved: {abs}");
            }
            catch (System.Exception ex) { GD.PrintErr(ex.ToString()); }
            finally { GetTree().Quit(); }
        }
    }
}
