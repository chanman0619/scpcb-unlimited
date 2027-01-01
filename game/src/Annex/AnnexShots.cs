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
    public static int ShotsTaken; int _shotIdx, _shotWait; readonly Dictionary<string, float> _shotFov = new();   // (below 0: a loading-screen picture)
    Camera3D? _shotCam;

    /// <summary>--shotcost: a list of shots measures instead of taking pictures: the drawing time at the player's own view distance.</summary>
    static readonly bool ShotCost = Args.Contains("--shotcost"); readonly System.Collections.Generic.List<(double cpu, double gpu)> _cost = new();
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
                // "out.png NNN held Temp Item name": through the player's eyes with that item in hand
                if (p.Length > 4 && p[2] == "held") { _shots.Add(("held:" + p[3] + ":" + string.Join(' ', p[4..]), Vector3.Zero, Vector3.Zero)); _shots.Add(("wait:45", Vector3.Zero, Vector3.Zero)); _shots.Add((p[0], Vector3.Inf, Vector3.Zero)); continue; }
                // "out.png NNN player": through the player's own eyes, HUD and screen effects shown (lying down, fades)
                // "out.png model NAME [yaw pitch zoom]": one annex model by itself under plain light, framed to fit (yaw 0: its front)
                if (p.Length >= 3 && p[1] == "model") { _shots.Add(("model:" + string.Join(':', p[2..]) + ":|" + p[0], Vector3.Zero, Vector3.Zero)); continue; }
                // "out.png NNN cup FORM FILL [SIP]": SCP-198 in the hand, that full, that far (seconds) into a drink
                if (p.Length > 4 && p[2] == "cup") { _shots.Add(("cup:" + string.Join(':', p[3..]), Vector3.Zero, Vector3.Zero)); _shots.Add(("wait:20", Vector3.Zero, Vector3.Zero)); _shots.Add((p[0], Vector3.Inf, Vector3.Zero)); continue; }
                if (p.Length == 3 && p[2] == "player") { _shots.Add((p[0], Vector3.Inf, Vector3.Zero)); continue; }
                // "out.png NNN photo": the module's own Photo framing (the eye is at the feet: +1.6 m)
                // "out.png NNN load [metres [x y z]]": a raw loading-screen picture, one spotlight, from that far off, aimed that much aside
                if (p.Length >= 3 && p[2] == "load" && Modules.Find(x => x.Number == p[1]) is { } lm)
                {
                    float N(int i, float d) => p.Length > i ? float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture) : d;
                    var (eye, at) = lm.Photo; at += new Vector3(N(4, 0), N(5, 0), N(6, 0)); var flat = (eye - at) with { Y = 0 }; float y = eye.Y; eye = at + flat.Normalized() * N(3, flat.Length()); eye.Y = y;
                    _shotFov[p[0]] = -LoadArg("--loadfov=", 74); _shots.Add((p[0], lm.W(eye + Vector3.Up * 1.6f), lm.W(at))); continue;
                }
                if (p.Length == 3 && p[2] == "photo" && Modules.Find(x => x.Number == p[1]) is { } pm)
                {
                    var (eye, at) = pm.Photo;
                    if (pm.PhotoFov is { } pf) _shotFov[p[0]] = pf; _shots.Add((p[0], pm.W(eye + Vector3.Up * 1.6f), pm.W(at)));
                    continue;
                }
                float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
                var m = Rooms.FirstOrDefault(x => x.Number == p[1]);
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
        if (s.file.StartsWith("held:"))
        {
            var h = s.file.Split(':'); var inv = Inventory; if (inv.SelectedItem is { } old) { inv.DropItem(old); old.Position += Vector3.Down * 30; } var b = AnnexModule.ToBlitz(Player.GlobalPosition);
            var it = Facility.SpawnItem(h[2], h[1], b.X, b.Y, b.Z); inv.PickItem(it); inv.SelectedItem = it; _shotIdx++; return;
        }
        if (s.file.StartsWith("spec:")) { AnnexHeldView.TestWant = s.file[5..]; _shotIdx++; return; }
        if (s.file.StartsWith("cup:")) { var c = s.file.Split(':'); float N(int i) => c.Length > i ? float.Parse(c[i], System.Globalization.CultureInfo.InvariantCulture) : -1; AnnexHeldView.Contents = Mathf.Max(0, (int)N(4)); AnnexHeldView.TestCup("cup198" + c[1], N(2), N(3)); _shotIdx++; return; }
        if (s.file.StartsWith("wait:"))
        {
            if (_shotWait < 0) _shotWait = int.Parse(s.file[5..]);
            if (--_shotWait <= 0) { _shotIdx++; _shotWait = -1; }
            return;
        }
        if (s.file.StartsWith("model:")) { StudioTick(s.file); return; }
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
            float fv = _shotFov.GetValueOrDefault(s.file, 74); _shotCam.Fov = Mathf.Abs(fv); if (fv < 0) LoadShotLighting(s.look, s.pos);
            if (ShotCost) _shotCam.Far = Player.Camera.Far;
            _shotCam.MakeCurrent();
            if (!Args.Contains("--shotstay")) Player.Teleport(s.pos with { Y = s.pos.Y - 1.4f }, 0);
            _shotWait = 12;
            return;
        }
        if (ShotCost && _shotWait <= 9)
        {
            var vp = GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(vp, true);
            _cost.Add((RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp) + RenderingServer.GetFrameSetupTimeCpu(), RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp)));
        }
        if (--_shotWait > 0) return;
        if (ShotCost)   // what drawing this room costs, and no picture
        {
            _cost.Sort((a, b) => a.cpu.CompareTo(b.cpu)); var mid = _cost.Count > 0 ? _cost[_cost.Count / 2] : default; float worst = _cost.Count > 0 ? (float)_cost[^1].cpu : 0;
            GD.Print($"[cost] {System.IO.Path.GetFileNameWithoutExtension(s.file)} cpu {mid.cpu:0.00} gpu {mid.gpu:0.00} worst {worst:0.0} draws {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} prims {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} vram {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB"); _cost.Clear();
        }
        else
        GetViewport().GetTexture().GetImage().SavePng(s.file);
        GD.Print($"shot {s.file}"); ShotsTaken++;
        if (own) foreach (var c in GetTree().Root.FindChildren("*", "CanvasLayer", true, false)) ((CanvasLayer)c).Visible = false;
        _shotIdx++;
        _shotWait = -1;
    }

    Node3D? _studio;
    void StudioTick(string spec)
    {
        var at = new Vector3(0, -600, 0); if (_shotWait < 0)
        {
            var q = spec[..spec.IndexOf('|')].Split(':'); float F(int i, float d) => q.Length > i && q[i] != "" ? float.Parse(q[i], System.Globalization.CultureInfo.InvariantCulture) : d;
            _studio?.QueueFree(); _studio = new Node3D { Position = at }; AddChild(_studio); if (AnnexModels.Make(q[1]) is not { } m) { GD.PrintErr($"shots: no model {q[1]}"); _shotIdx++; return; } _studio.AddChild(m);
            Aabb b = default; bool any = false; int tris = 0, parts = 0; foreach (var n in m.FindChildren("*", "GeometryInstance3D", true, false)) if (n is GeometryInstance3D g && g.IsVisibleInTree()) { var t = g.GlobalTransform * g.GetAabb(); b = any ? b.Merge(t) : t; any = true; parts++; if (g is MeshInstance3D { Mesh: { } me }) tris += me.GetFaces().Length / 3; }
            float yaw = Mathf.DegToRad(F(2, 25)), pit = Mathf.DegToRad(F(3, 15)), r = Mathf.Max(b.Size.Length() / 2, 0.01f), d = r / Mathf.Sin(Mathf.DegToRad(20)) / F(4, 1); var o = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pit), Mathf.Sin(pit), -Mathf.Cos(yaw) * Mathf.Cos(pit)); var c = b.GetCenter() + Vector3.Up * F(5, 0) * b.Size.Y;
            _shotCam!.GlobalPosition = c + o * d; _shotCam.LookAt(c, Vector3.Up); _shotCam.Fov = 40; _shotCam.Near = Mathf.Min(0.02f, d * 0.05f); _shotCam.MakeCurrent(); var right = _shotCam.GlobalBasis.X;
            foreach (var (p, e) in new[] { (o + right * 0.8f + Vector3.Up * 0.9f, 2.2f), (o - right * 1.2f + Vector3.Up * 0.2f, 0.9f), (-o + Vector3.Up * 1.2f, 1.1f) }) { var l = new OmniLight3D { OmniRange = d * 6, OmniAttenuation = 0.4f, LightEnergy = e, ShadowEnabled = e > 2 }; _studio.AddChild(l); l.GlobalPosition = c + p * d; }
            GD.Print($"model {q[1]}: {parts} parts, {tris} triangles, {b.Size.X:0.###} x {b.Size.Y:0.###} x {b.Size.Z:0.###}"); _shotWait = 10; return;
        }
        if (--_shotWait > 0) return; string f = spec[(spec.IndexOf('|') + 1)..]; GetViewport().GetTexture().GetImage().SavePng(f); GD.Print($"shot {f}"); ShotsTaken++; _shotCam!.Near = 0.02f; _shotIdx++; _shotWait = -1; if (_shotIdx >= _shots!.Count || !_shots[_shotIdx].file.StartsWith("model:")) { _studio?.QueueFree(); _studio = null; }
    }
}
