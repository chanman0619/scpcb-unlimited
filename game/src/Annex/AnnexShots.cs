using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Visual test hook: --annex-shots=file.txt takes a batch of screenshots in one launch from a free
/// camera. Each line: "out.png module x y z yaw pitch" (module-local metres; yaw 0 = facing local
/// +z, degrees; pitch degrees, + up), or "out.png module photo" for the module's Photo framing. "wait N" holds N frames. Lines starting with # are skipped. Quits when done.
/// </summary>
public partial class Annex
{
    List<(string file, Vector3 pos, Vector3 look)>? _shots;
    int _shotIdx, _shotWait;
    Camera3D? _shotCam;

    void ShotsTick()
    {
        if (_shots == null)
        {
            var arg = Args.FirstOrDefault(a => a.StartsWith("--annex-shots="));
            if (arg == null || _frame < 40) return;
            _shots = new();
            foreach (var raw in System.IO.File.ReadAllLines(arg[14..]))
            {
                var l = raw.Trim();
                if (l == "" || l.StartsWith('#')) continue;
                var p = l.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
                // "wait N": hold N frames before the next shot (time a shot after an --annex-test)
                if (p[0] == "wait") { _shots.Add(("wait:" + p[1], Vector3.Zero, Vector3.Zero)); continue; }
                // "out.png NNN player": through the player's own eyes, HUD and screen effects shown (lying down, fades)
                if (p.Length == 3 && p[2] == "player") { _shots.Add((p[0], Vector3.Inf, Vector3.Zero)); continue; }
                // "out.png NNN photo": the module's own Photo framing (the eye is at the feet: +1.6 m)
                if (p.Length == 3 && p[2] == "photo" && Modules.Find(x => x.Number == p[1]) is { } pm)
                {
                    var (eye, at) = pm.Photo;
                    _shots.Add((p[0], pm.W(eye + Vector3.Up * 1.6f), pm.W(at)));
                    continue;
                }
                float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
                var m = Modules.Find(x => x.Number == p[1]);
                if (m == null) { GD.PrintErr($"shots: no module {p[1]}"); continue; }
                var local = new Vector3(F(2), F(3), F(4));
                float yaw = Mathf.DegToRad(F(5)), pitch = Mathf.DegToRad(F(6));
                var dir = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                _shots.Add((p[0], m.W(local), m.W(local + dir)));
            }
            _shotCam = new Camera3D { Fov = 74, Near = 0.02f, Far = 120, CullMask = 0xFFFFF & ~AnnexMirror.ReflectionLayer };
            AddChild(_shotCam);
            foreach (var c in GetTree().Root.FindChildren("*", "CanvasLayer", true, false)) ((CanvasLayer)c).Visible = false;
            _shotWait = -1;
        }
        if (_shotIdx >= _shots.Count) { GetTree().Quit(); return; }
        var s = _shots[_shotIdx];
        if (s.file.StartsWith("wait:"))
        {
            if (_shotWait < 0) _shotWait = int.Parse(s.file[5..]);
            if (--_shotWait <= 0) { _shotIdx++; _shotWait = -1; }
            return;
        }
        bool own = s.pos == Vector3.Inf;
        if (_shotWait < 0 && own)
        {
            Player.Camera.MakeCurrent();
            foreach (var c in GetTree().Root.FindChildren("*", "CanvasLayer", true, false)) ((CanvasLayer)c).Visible = true;
            _shotWait = 12;
            return;
        }
        if (_shotWait < 0)
        {
            _shotCam!.GlobalPosition = s.pos;
            _shotCam.LookAt(s.look, Vector3.Up);
            _shotCam.MakeCurrent();
            Player.Teleport(s.pos with { Y = s.pos.Y - 1.4f }, 0);
            _shotWait = 12;
            return;
        }
        if (--_shotWait > 0) return;
        GetViewport().GetTexture().GetImage().SavePng(s.file);
        GD.Print($"shot {s.file}");
        if (own) foreach (var c in GetTree().Root.FindChildren("*", "CanvasLayer", true, false)) ((CanvasLayer)c).Visible = false;
        _shotIdx++;
        _shotWait = -1;
    }
}
