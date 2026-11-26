// Parses every .rmesh in the original game and every room template in rooms.ini,
// checking that each file is consumed exactly and its textures/props exist.
// Meshes referenced by rooms.ini (or under dimension1499) must be clean; leftover
// dev files in GFX\map are only reported.
// Usage: dotnet run --project tools/RMeshCheck -- "<game data dir>"
using ScpcbD.Formats;

string root = args.Length > 0 ? args[0]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../SCP - Containment Breach v1.3.11"));
Console.WriteLine($"Game data: {root}");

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

int noMesh = rooms.Count(r => r.MeshPath.Length > 0 && !File.Exists(Path.Combine(root, r.MeshPath)));
Console.WriteLine($"room templates: {rooms.Count}, ambience tracks: {amb.Count}, templates with missing mesh: {noMesh}");
return usedFail == 0 && noMesh == 0 && missingTex == 0 ? 0 : 1;
