using System.IO;
using Godot;

namespace ScpcbD.Core;

/// <summary>
/// The screenshot key (user 2026-12-19: "add a screenshot button that takes a screenshot of what the player is looking at
/// and puts it into a screenshots folder where the game is located"): the "screenshot" action (F12 by default, rebindable
/// in OPTIONS > CONTROLS; the controller's Share button, OPTIONS > GAMEPAD > REBIND) saves the frame as it was drawn to
/// screenshots\SCPCB_yyyy-MM-dd_HH-mm-ss.png beside the game's exe (in a dev run, the repo's screenshots\player folder).
/// The "saved" message shows after the capture, so it isn't in the picture. Added to the tree root once (GameRoot._Ready).
/// </summary>
public partial class Screenshots : Node
{
    static Screenshots? _instance;
    bool _pending;

    public static void Ensure(Node any)
    {
        if (_instance != null && IsInstanceValid(_instance)) return;
        _instance = new Screenshots { Name = "Screenshots", ProcessMode = ProcessModeEnum.Always };
        any.GetTree().Root.CallDeferred(Node.MethodName.AddChild, _instance);
    }

    /// <summary>The folder: next to the exe (the install folder), or the repo's screenshots\player in a dev run.</summary>
    public static string Folder => OS.HasFeature("editor") || !OS.HasFeature("template")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "screenshots", "player"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "screenshots");

    public override void _Input(InputEvent e)
    {
        if (_pending || !e.IsActionPressed(Sn.Of("screenshot")) || e.IsEcho()) return;
        Take();
    }

    public void Take()
    {
        if (_pending) return;
        _pending = true;
        // the frame being drawn now, once it's finished
        RenderingServer.FramePostDraw += Capture;
    }

    void Capture()
    {
        RenderingServer.FramePostDraw -= Capture;
        _pending = false;
        var img = GetViewport().GetTexture().GetImage();
        string name = $"SCPCB_{System.DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";
        string dir = Folder, path = Path.Combine(dir, name);
        try
        {
            Directory.CreateDirectory(dir);
            for (int n = 2; File.Exists(path); n++) path = Path.Combine(dir, name.Replace(".png", $"_{n}.png"));   // two in one second
            var err = img.SavePng(path);
            if (err != Error.Ok) throw new IOException(err.ToString());
        }
        catch (System.Exception ex)
        {
            // an install folder that can't be written: the user folder instead
            dir = ProjectSettings.GlobalizePath("user://screenshots");
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, name);
            img.SavePng(path);
            GD.Print($"[screenshot] couldn't write beside the game ({ex.Message}); saved to {path}");
        }
        GD.Print($"[screenshot] {path}");
        Messages.Show($"Screenshot saved: screenshots\\{Path.GetFileName(path)}", 70 * 3);
    }
}
