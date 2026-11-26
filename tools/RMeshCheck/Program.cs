// Parses every .rmesh in the original game and every room template in rooms.ini,
// checking that each file is consumed exactly and its textures/props exist.
// Meshes referenced by rooms.ini (or under dimension1499) must be clean; leftover
// dev files in GFX\map are only reported.
// Usage: dotnet run --project tools/RMeshCheck -- "<game data dir>"
using ScpcbD.Formats;

string root = args.Length > 0 ? args[0]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../SCP - Containment Breach v1.3.11"));
Console.WriteLine($"Game data: {root}");

if (args.Length > 2 && args[1] == "--map")
{
    var mini = IniFile.Load(Path.Combine(root, "Data", "rooms.ini"));
    var templates = RoomTemplate.LoadAll(mini, out _);
    var extCache = new Dictionary<string, (System.Numerics.Vector3, System.Numerics.Vector3)?>();
    (System.Numerics.Vector3, System.Numerics.Vector3)? Ext(RoomTemplate rt)
    {
        if (rt.MeshPath == "" || !rt.MeshPath.EndsWith(".rmesh", StringComparison.OrdinalIgnoreCase)) return null;
        if (extCache.TryGetValue(rt.Name, out var c)) return c;
        var rm = RMesh.Load(Path.Combine(root, rt.MeshPath));
        var mn = new System.Numerics.Vector3(float.PositiveInfinity); var mx = new System.Numerics.Vector3(float.NegativeInfinity);
        foreach (var s in rm.Surfaces) foreach (var p in s.Positions) { mn = System.Numerics.Vector3.Min(mn, p); mx = System.Numerics.Vector3.Max(mx, p); }
        return extCache[rt.Name] = (mn, mx);
    }
    var gen = new ScpcbD.Sim.Map.MapGenerator(templates, Ext) { IntroEnabled = args.Contains("--intro") };
    var rmCache = new Dictionary<string, RMesh>();
    var filler = new ScpcbD.Sim.Map.RoomFiller(gen, args[2])
    {
        LoadHeightmap = p =>
        {
            #pragma warning disable CA1416 // Windows-only tool
            var bmp = new System.Drawing.Bitmap(Path.Combine(root, p.Replace('\\', Path.DirectorySeparatorChar)));
            int w = bmp.Width, h = bmp.Height;
            var red = new int[w * h];
            for (int yy = 0; yy < h; yy++) for (int xx = 0; xx < w; xx++) red[yy * w + xx] = bmp.GetPixel(xx, yy).R;
            #pragma warning restore CA1416
            return (w, h, (xx, yy) => xx >= 0 && yy >= 0 && xx < w && yy < h ? red[yy * w + xx] : 0);
        },
    };
    gen.FillRoom = filler.Fill;
    gen.TemplateLightCount = rt =>
    {
        if (!rt.MeshPath.EndsWith(".rmesh", StringComparison.OrdinalIgnoreCase)) return 0;
        if (!rmCache.TryGetValue(rt.Name, out var m)) rmCache[rt.Name] = m = RMesh.Load(Path.Combine(root, rt.MeshPath));
        return m.TemplateLightCount();
    };
    var layout = gen.Generate(args[2]);
    var init = ScpcbD.Sim.Map.GameInit.Run(gen, layout, gen.IntroEnabled);
    Console.WriteLine($"events ({init.Events.Count}): " + string.Join(", ", init.Events.Select(e => e.ToString())));
    Console.WriteLine($"start turn {init.StartTurn}, 106 timer {init.Curr106State}");
    Console.WriteLine($"items: {gen.Items.Items.Count}, access code {filler.AccessCode}, keycard doors {layout.Doors.Count(d => d.KeyCard > 0)}, code doors {layout.Doors.Count(d => d.Code != "")}");
    Console.WriteLine($"seed '{args[2]}' -> {layout.Rooms.Count} rooms, {layout.Doors.Count} doors, rng state {gen.Rng.State}");
    var byCell = layout.Rooms.Where(r => r.Y == 0).GroupBy(r => (r.GridX, r.GridY)).ToDictionary(g => g.Key, g => g.First());
    for (int gy = 0; gy <= layout.Height; gy++)
    {
        var sb = new System.Text.StringBuilder();
        for (int gx = 0; gx <= layout.Width; gx++)
            sb.Append(byCell.TryGetValue((gx, gy), out var rr) ? $"{rr.Template.Name,-14}".Substring(0, 14) + " " : "      .        ");
        Console.WriteLine(sb.ToString().TrimEnd());
    }
    return 0;
}

if (args.Length > 2 && args[1] == "--dump")
{
    var dm = RMesh.Load(Path.Combine(root, args[2]));
    foreach (var s in dm.Surfaces)
    {
        float u1min = s.Uv1.Min(v => v.X), u1max = s.Uv1.Max(v => v.X), v1min = s.Uv1.Min(v => v.Y), v1max = s.Uv1.Max(v => v.Y);
        Console.WriteLine($"[{s.TextureFlags[0]}] {s.Textures[0],-28} [{s.TextureFlags[1]}] {s.Textures[1],-24} verts={s.Positions.Length,5} " +
            $"uv1=({u1min:0.00}..{u1max:0.00}, {v1min:0.00}..{v1max:0.00}) col0={s.Colors[0]},{s.Colors[1]},{s.Colors[2]}");
    }
    return 0;
}

if (args.Length > 2 && args[1] == "--model")
{
    var mf = Path.Combine(root, args[2]);
    var md = mf.EndsWith(".b3d", StringComparison.OrdinalIgnoreCase) ? B3D.Load(mf) : XFile.Load(mf);
    for (int t = 0; t < md.Textures.Count; t++) Console.WriteLine($"tex {t}: {md.Textures[t].File} flags={md.Textures[t].Flags} blend={md.Textures[t].Blend} -> {md.ResolveTexture(md.Textures[t].File) ?? "MISSING"}");
    for (int m = 0; m < md.Materials.Count; m++) { var mm = md.Materials[m]; Console.WriteLine($"mat {m}: '{mm.Name}' color={mm.Color} shin={mm.Shininess} blend={mm.Blend} fx={mm.Fx} tex=[{string.Join(",", mm.TextureIds)}]"); }
    Console.WriteLine($"anim frames {md.AnimFrames} fps {md.AnimFps}; nodes {md.AllNodes().Count()}, bones {md.AllNodes().Count(n => n.BoneWeights != null)}, keyed {md.AllNodes().Count(n => n.Keys != null)}");
    void Tree(ScpcbD.Formats.ModelNode n, int depth)
    {
        if (depth >= 3) return;
        Console.WriteLine(new string(' ', depth * 2) + $"{n.Name} mesh={(n.Mesh != null)} bone={(n.BoneWeights?.Count ?? -1)} keys={(n.Keys?.Count ?? 0)} children={n.Children.Count}");
        foreach (var c in n.Children) Tree(c, depth + 1);
    }
    Tree(md.Root, 0);
    foreach (var n in md.AllNodes())
        if (n.Mesh != null)
            Console.WriteLine($"node '{n.Name}': verts={n.Mesh.Positions.Count} normals={(n.Mesh.Normals != null)} colors={(n.Mesh.Colors != null)} uvsets={n.Mesh.TexCoords.Count} " +
                $"surfaces=[{string.Join(", ", n.Mesh.Surfaces.Select(s => $"mat{s.MaterialId}:{s.Indices.Count / 3}t"))}]");
    return 0;
}

var ini = IniFile.Load(Path.Combine(root, "Data", "rooms.ini"));
var rooms = RoomTemplate.LoadAll(ini, out var amb);
var used = new HashSet<string>(rooms.Where(r => r.MeshPath.Length > 0)
    .Select(r => Path.GetFullPath(Path.Combine(root, r.MeshPath))), StringComparer.OrdinalIgnoreCase);

int ok = 0, usedFail = 0, unusedFail = 0, missingTex = 0, missingProps = 0, verts = 0, tris = 0;
var entityKinds = new SortedDictionary<string, int>();
foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "GFX"), "*.rmesh", SearchOption.AllDirectories))
{
    bool isUsed = used.Contains(file) || file.Contains("dimension1499", StringComparison.OrdinalIgnoreCase);
    try
    {
        using var fs = File.OpenRead(file);
        var m = RMesh.Read(fs);
        if (fs.Position != fs.Length) throw new InvalidDataException($"{fs.Length - fs.Position} trailing bytes");
        if (!isUsed) { ok++; continue; }
        string dir = Path.GetDirectoryName(file)!;
        foreach (var s in m.Surfaces)
        {
            verts += s.Positions.Length; tris += s.Indices.Length / 3;
            foreach (var t in s.Textures)
                if (!string.IsNullOrEmpty(t) && !File.Exists(Path.Combine(dir, t)))
                { missingTex++; Console.WriteLine($"  missing texture {t} ({Path.GetFileName(file)})"); }
        }
        foreach (var e in m.Entities)
        {
            entityKinds[e.Kind] = entityKinds.GetValueOrDefault(e.Kind) + 1;
            if (e.Kind == "model" && !string.IsNullOrEmpty(e.Path) && !File.Exists(Path.Combine(root, "GFX", "Map", "Props", e.Path)))
            { missingProps++; Console.WriteLine($"  missing prop {e.Path} ({Path.GetFileName(file)})"); }
        }
        ok++;
    }
    catch (Exception ex)
    {
        if (isUsed) usedFail++; else unusedFail++;
        Console.WriteLine($"{(isUsed ? "FAIL" : "warn (unused file)")} {Path.GetRelativePath(root, file)}: {ex.Message}");
    }
}
Console.WriteLine($"rmesh parsed: {ok} ok, {usedFail} used failed, {unusedFail} unused failed");
Console.WriteLine($"used meshes: {verts} verts, {tris} tris; missing textures: {missingTex}; missing props: {missingProps}");
Console.WriteLine("entity kinds: " + string.Join(", ", entityKinds.Select(k => $"{k.Key}={k.Value}")));

// ---- Models (.b3d / .x) ----
int mOk = 0, mFail = 0, mMissingTex = 0;
foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "GFX"), "*.*", SearchOption.AllDirectories)
             .Where(f => f.EndsWith(".b3d", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".x", StringComparison.OrdinalIgnoreCase)))
{
    try
    {
        var md = file.EndsWith(".b3d", StringComparison.OrdinalIgnoreCase) ? B3D.Load(file) : XFile.Load(file);
        int v = md.AllNodes().Sum(n => n.Mesh?.Positions.Count ?? 0);
        int bones = md.AllNodes().Count(n => n.BoneWeights != null);
        foreach (var t in md.Textures)
            if (md.ResolveTexture(t.File) == null)
            { mMissingTex++; Console.WriteLine($"  model texture missing: {t.File} ({Path.GetRelativePath(root, file)})"); }
        if (args.Contains("--models")) Console.WriteLine($"  {Path.GetRelativePath(root, file),-50} verts={v,6} mats={md.Materials.Count,2} tex={md.Textures.Count,2} bones={bones,3} frames={md.AnimFrames}");
        mOk++;
    }
    catch (Exception ex)
    {
        mFail++;
        Console.WriteLine($"MODEL FAIL {Path.GetRelativePath(root, file)}: {ex.GetType().Name}: {ex.Message}");
    }
}
Console.WriteLine($"models parsed: {mOk} ok, {mFail} failed; missing model textures: {mMissingTex}");

int noMesh = rooms.Count(r => r.MeshPath.Length > 0 && !File.Exists(Path.Combine(root, r.MeshPath)));
Console.WriteLine($"room templates: {rooms.Count}, ambience tracks: {amb.Count}, templates with missing mesh: {noMesh}");
return usedFail == 0 && noMesh == 0 && missingTex == 0 ? 0 : 1;
