using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Core;

/// <summary>--memprof: what the game's memory is, at each stage of a load and 10 s into the game: the process, the engine's own heap,
/// .NET's, the graphics card's textures and meshes; then the textures, meshes, shapes and nodes counted.</summary>
public static class MemProf
{
    public static readonly bool On = Array.IndexOf(CmdArgs.All, "--memprof") >= 0;
    static (double priv, double eng, double net, double tex, double buf) _last;
    /// <summary>--memfree: once loaded, frees one part of the world after another and prints what each gave back (then the game is of no use).</summary>
    public static async void Free(Node root)
    {
        if (Array.IndexOf(CmdArgs.All, "--memfree") < 0) return;
        root.GetTree().Paused = true; var last = Now(); var tree = root.GetTree();
        async System.Threading.Tasks.Task Step(string n, IEnumerable<Node> what)
        {
            foreach (var x in what.ToList()) if (GodotObject.IsInstanceValid(x)) x.Free();
            for (int i = 0; i < 4; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); for (int i = 0; i < 3; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            var t = Now(); GD.Print($"memfree {n}: {S((last.priv - t.priv, last.eng - t.eng, last.net - t.net, last.tex - t.tex, last.buf - t.buf))}"); last = t;
        }
        var g = root.FindChild("GameRoot", true, false) ?? root.GetChild(root.GetChildCount() - 1); Node? F(string n) => root.FindChild(n, true, false);
        IEnumerable<Node> K(string t) => root.FindChildren("*", t, true, false);
        await Step("nothing", Array.Empty<Node>());
        await Step("labels' viewports", root.GetChildren().Where(c => c is SubViewport));
        await Step("other viewports", K("SubViewport"));
        await Step("lights", K("Light3D"));
        await Step("shapes", K("CollisionShape3D"));
        if (F("Annex") is { } a) { await Step("annex drawn", a.FindChildren("*", "MeshInstance3D", true, false).Where(m => m.GetChildCount() == 0)); await Step("annex rest", new[] { a }); }
        if (F("Items") is { } it) await Step("items", it.GetChildren());
        if (F("Doors") is { } d) await Step("doors", d.GetChildren());
        await Step("people", K("Skeleton3D"));
        if (F("Rooms") is { } r) await Step("rooms", r.GetChildren());
        await Step("sounds", K("AudioStreamPlayer3D"));
        ScpcbD.World.TextureCache.Clear(); await Step("texture cache", Array.Empty<Node>());
        tree.Quit();
    }
    static readonly List<(string n, double priv, double eng, double net, double tex, double buf)> _rows = new();
    static (double priv, double eng, double net, double tex, double buf) Now()
    {
        using var p = System.Diagnostics.Process.GetCurrentProcess(); p.Refresh(); const double M = 1048576;
        return (p.PrivateMemorySize64 / M, OS.GetStaticMemoryUsage() / M, GC.GetTotalMemory(false) / M, Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / M, Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed) / M);
    }
    public static void Mark(string n)
    {
        if (!On) return;
        var t = Now(); if (n.StartsWith('~')) n = "scp rooms+hud"; var d = (t.priv - _last.priv, t.eng - _last.eng, t.net - _last.net, t.tex - _last.tex, t.buf - _last.buf); _last = t;
        int i = _rows.FindIndex(r => r.n == n); if (i < 0) { _rows.Add((n, 0, 0, 0, 0, 0)); i = _rows.Count - 1; }
        var q = _rows[i]; _rows[i] = (n, q.priv + d.Item1, q.eng + d.Item2, q.net + d.Item3, q.tex + d.Item4, q.buf + d.Item5);
    }
    static string S((double priv, double eng, double net, double tex, double buf) t) => $"process {t.priv:0} | engine {t.eng:0} | .NET {t.net:0} | card textures {t.tex:0} | card meshes {t.buf:0}";
    public static void Report(string when, Node root)
    {
        if (!On) return;
        GD.Print($"mem {when}: {S(Now())} MB");
        foreach (var r in _rows.Where(r => Math.Abs(r.priv) + Math.Abs(r.eng) + Math.Abs(r.tex) > 8)) GD.Print($"mem   +{r.n}: {S((r.priv, r.eng, r.net, r.tex, r.buf))}");
        _rows.Clear();
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); GD.Print($"mem {when}, .NET cleaned: {S(Now())} MB (.NET committed {GC.GetGCMemoryInfo().TotalCommittedBytes / 1048576})");
        var nodes = new Dictionary<string, int>(); var meshes = new HashSet<ulong>(); var shapes = new Dictionary<string, HashSet<ulong>>(); var tex = new Dictionary<ulong, (string n, long b, string k)>(); long tris = 0, faces = 0; var mats = new HashSet<ulong>();
        void Tex(Texture2D? t)
        {
            if (t == null || tex.ContainsKey(t.GetInstanceId())) return; long w = t.GetWidth(), h = t.GetHeight(); Image.Format f = t is ImageTexture it ? it.GetFormat() : Image.Format.Rgba8; if (t is ViewportTexture) return;
            double bpp = f switch { Image.Format.Rgb8 or Image.Format.Rgba8 => 4, Image.Format.L8 or Image.Format.R8 => 1, Image.Format.La8 => 2, Image.Format.Dxt1 => 0.5, Image.Format.Dxt5 or Image.Format.BptcRgba or Image.Format.RgtcRg => 1, _ => 4 };
            tex[t.GetInstanceId()] = (t.ResourceName != "" ? t.ResourceName : t.ResourcePath, (long)(w * h * bpp * 1.333), $"{w}x{h} {f}");
        }
        void Mat(Material? m) { if (m == null || !mats.Add(m.GetInstanceId())) return; if (m is BaseMaterial3D b) for (int i = 0; i < (int)BaseMaterial3D.TextureParam.Max; i++) Tex(b.GetTexture((BaseMaterial3D.TextureParam)i)); }
        void Walk(Node n)
        {
            var k = n.GetClass(); nodes[k] = nodes.GetValueOrDefault(k) + 1;
            Mesh? me = n is MeshInstance3D mi ? mi.Mesh : n is MultiMeshInstance3D mm ? mm.Multimesh?.Mesh : null;
            if (n is GeometryInstance3D g) Mat(g.MaterialOverride);
            if (me != null) { if (n is MeshInstance3D m2) for (int s = 0; s < m2.GetSurfaceOverrideMaterialCount(); s++) Mat(m2.GetSurfaceOverrideMaterial(s)); if (meshes.Add(me.GetInstanceId())) for (int s = 0; s < me.GetSurfaceCount(); s++) { Mat(me.SurfaceGetMaterial(s)); if (me is ArrayMesh am) tris += (am.SurfaceGetArrayIndexLen(s) is var il and > 0 ? il : am.SurfaceGetArrayLen(s)) / 3; } }
            if (n is Sprite3D sp) Tex(sp.Texture); if (n is TextureRect tr) Tex(tr.Texture);
            if (n is CollisionShape3D { Shape: { } sh }) { var sk = sh.GetClass(); if (!shapes.TryGetValue(sk, out var hs)) shapes[sk] = hs = new(); if (hs.Add(sh.GetInstanceId()) && sh is ConcavePolygonShape3D cc) faces += cc.GetFaces().Length / 3; }
            foreach (var c in n.GetChildren(true)) Walk(c);
        }
        Walk(root);
        GD.Print($"mem nodes {nodes.Values.Sum()}: " + string.Join(", ", nodes.OrderByDescending(k => k.Value).Take(14).Select(k => $"{k.Key} {k.Value}")));
        GD.Print($"mem meshes {meshes.Count} own, {tris} triangles; materials {mats.Count}; shapes: " + string.Join(", ", shapes.Select(k => $"{k.Key} {k.Value.Count}")) + $"; trimesh faces {faces}");
        GD.Print($"mem textures in the scene: {tex.Count}, {tex.Values.Sum(t => t.b) / 1048576} MB; biggest: " + string.Join("; ", tex.Values.OrderByDescending(t => t.b).Take(25).Select(t => $"{System.IO.Path.GetFileName(t.n)} {t.k} {t.b / 1048576.0:0.0}")));
        GD.Print("mem texture cache: " + ScpcbD.World.TextureCache.Census());
        GD.Print("mem textures by size: " + string.Join("; ", tex.Values.GroupBy(t => t.k).OrderByDescending(g => g.Sum(t => t.b)).Take(12).Select(g => $"{g.Key} x{g.Count()} = {g.Sum(t => t.b) / 1048576}")));
        // whose they are: by the script class (or name) of the nodes three levels down the tree, and SCP rooms' own
        var own = new Dictionary<string, (int nodes, int mi, int meshes, long tris, int body, int light, long vp)>(); var seen = new HashSet<ulong>();
        string Key(Node n) => n.GetType().Namespace?.StartsWith("ScpcbD") == true ? n.GetType().Name : System.Text.RegularExpressions.Regex.Replace(n.Name.ToString(), "[0-9@_]+", "#");
        void Own(Node n, string key, int depth)
        {
            if (depth <= 4 || n.GetType().Namespace?.StartsWith("ScpcbD") == true) { var k2 = Key(n); if (depth <= 4 || k2 is "ItemNode" or "NpcHuman" or "AnnexFigure") key = depth > 3 && key.StartsWith("Annex/SCP") && k2 is not ("ItemNode" or "NpcHuman" or "AnnexFigure") ? key : depth > 4 ? k2 : key + "/" + k2; if (key.Length > 90) key = key[^90..]; }
            var o = own.GetValueOrDefault(key); o.nodes++;
            Mesh? me = n is MeshInstance3D mi ? mi.Mesh : null; if (n is MeshInstance3D) o.mi++;
            if (me != null && seen.Add(me.GetInstanceId())) { o.meshes++; if (me is ArrayMesh am) for (int s = 0; s < am.GetSurfaceCount(); s++) o.tris += (am.SurfaceGetArrayIndexLen(s) is var il and > 0 ? il : am.SurfaceGetArrayLen(s)) / 3; else o.tris += me is BoxMesh ? 12 : 400; }
            if (n is CollisionShape3D) o.body++; if (n is Light3D) o.light++; if (n is SubViewport v) o.vp += (long)v.Size.X * v.Size.Y;
            own[key] = o; foreach (var c in n.GetChildren(true)) Own(c, key, depth + 1);
        }
        Own(root, "", 0);
        foreach (var (k, o) in own.OrderByDescending(o => o.Value.nodes).Take(34)) GD.Print($"mem own {k}: {o.nodes} nodes, {o.mi} drawn, {o.meshes} meshes, {o.tris} tris, {o.body} shapes, {o.light} lights, viewports {o.vp / 1048576.0:0.0} Mpx");
        var prim = new Dictionary<string, int>(); var sizes = new Dictionary<string, HashSet<string>>(); var vps = new Dictionary<string, int>();
        void Prim(Node n)
        {
            if (n is SubViewport v) { var k = $"{v.Size.X}x{v.Size.Y} {v.RenderTargetUpdateMode} 3d{(v.Disable3D ? 0 : 1)} in {Key(v.GetParent())}"; vps[k] = vps.GetValueOrDefault(k) + 1; }
            if (n is MeshInstance3D { Mesh: { } m } && !sizes.GetValueOrDefault("ids", new()).Contains(m.GetInstanceId().ToString()))
            {
                if (!sizes.TryGetValue("ids", out var ids)) sizes["ids"] = ids = new(); ids.Add(m.GetInstanceId().ToString());
                var c = m.GetClass(); prim[c] = prim.GetValueOrDefault(c) + 1;
                string q = m switch { BoxMesh b => $"{b.Size}", CylinderMesh c2 => $"{c2.TopRadius},{c2.BottomRadius},{c2.Height},{c2.RadialSegments},{c2.Rings}", SphereMesh s2 => $"{s2.Radius},{s2.Height},{s2.RadialSegments}", TorusMesh t2 => $"{t2.InnerRadius},{t2.OuterRadius}", ArrayMesh a => $"{a.GetSurfaceCount()},{(a.GetSurfaceCount() > 0 ? a.SurfaceGetArrayLen(0) : 0)},{a.GetAabb()}", _ => m.GetInstanceId().ToString() };
                if (!sizes.TryGetValue(c, out var hs)) sizes[c] = hs = new(); hs.Add(q);
            }
            foreach (var c in n.GetChildren(true)) Prim(c);
        }
        Prim(root);
        GD.Print("mem mesh kinds: " + string.Join(", ", prim.Select(k => $"{k.Key} {k.Value} (distinct {sizes[k.Key].Count})")));
        GD.Print("mem viewports: " + string.Join("; ", vps.OrderByDescending(k => k.Value).Take(20).Select(k => $"{k.Value} x {k.Key}")));
        GD.Print($"mem detail: {ScpcbD.Annex.AnnexDetail.State()}"); GD.Print($"mem objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)}, resources {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)}, nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}");
    }
}
