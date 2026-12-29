using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// The annex's models ready made (load time, 2026-12-28). They're written as code, and running it took a third of a load; the same model
/// comes out every time, so it's run once, when a release is built (--bake-models), and shipped: assets/annexmodels.bin. A model gets in
/// only if building it twice gives the very same thing, leaves nothing behind in the code's own variables, and reads back exactly; the
/// others are built by their code as ever. In the editor a file older than the code is ignored. --no-modelstore: all by code.
/// </summary>
public static class ModelStore
{
    static readonly bool Off = Array.IndexOf(CmdArgs.All, "--no-modelstore") >= 0 || Array.IndexOf(CmdArgs.All, "--bake-models") >= 0;
    public static readonly bool Baking = Array.IndexOf(CmdArgs.All, "--bake-models") >= 0;
    const int Format = 1;
    static string FilePath => GamePaths.Res("res://assets/annexmodels.bin");

    // ---------------------------------------------------------------- materials the helpers share, by what they were asked for

    public readonly record struct MatKey(byte Kind, string File, float A, float B, float C, Color? Tint, bool Flag);
    static readonly Dictionary<ulong, MatKey> Keys = new();
    internal static StandardMaterial3D Known(StandardMaterial3D m, MatKey k) { Keys[m.GetInstanceId()] = k; return m; }
    static StandardMaterial3D FromKey(MatKey k) => k.Kind switch
    {
        0 => AnnexMesh.Tex(k.File, k.A, k.B, k.C, k.Tint, k.Flag), 1 => AnnexMesh.Solid(k.Tint!.Value, k.A, k.B, k.C),
        2 => AnnexKit.Mat(k.File, k.Tint), 3 => AnnexKit.Flat(k.Tint!.Value, k.Flag, k.A), 4 => AnnexMesh.Glass, _ => AnnexKit.GlassMat,
    };

    // ---------------------------------------------------------------- what's kept of a model

    sealed class Mat { public MatKey? Key; public List<(string p, Variant v)> Set = new(); public List<(string p, string tag)> Tex = new(); }
    sealed class Msh { public string? Prim; public List<(string p, Variant v)> Set = new(); public MeshPack? Pack; public MeshPack.Opened? Open; public Mesh? Made; }
    sealed class Nod { public byte Type; public int Parent; public string Name = ""; public Transform3D T; public int Mesh = -1, Over = -1; public List<(string p, Variant v)> Set = new(); }
    sealed class Rec { public List<Mat> Mats = new(); public List<Msh> Meshes = new(); public List<Nod> Nodes = new(); }

    static Dictionary<string, (long at, int len)>? _index; static readonly Dictionary<string, Task<Rec>> _open = new();
    static readonly object _lock = new();

    /// <summary>Before a map's chambers are built: every model read and unpacked, on the other cores.</summary>
    public static void Preload()
    {
        if (Off) return;
        var ix = Index(); if (ix.Count == 0) return;
        lock (_lock)
        {
            if (_open.Count > 0) return; string path = FilePath;
            var bytes = Task.Run(() => File.ReadAllBytes(path));
            foreach (var (n, (at, len)) in ix) _open[n] = bytes.ContinueWith(b => Read(b.Result.AsSpan((int)at, len).ToArray(), true));
        }
    }
    /// <summary>After it: only the list stays, and a model wanted later is read then.</summary>
    internal static void LoadDone() { lock (_lock) _open.Clear(); }

    static Dictionary<string, (long, int)> Index()
    {
        if (_index != null) return _index;
        var d = new Dictionary<string, (long, int)>(StringComparer.Ordinal);
        try
        {
            if (File.Exists(FilePath))
            {
                using var r = new BinaryReader(File.OpenRead(FilePath));
                if (r.ReadInt32() == Format)
                {
                    string stamp = r.ReadString(); int n = r.ReadInt32();
                    if (OS.HasFeature("editor") && Stamp() is { } s && s != stamp) GD.Print("modelstore: older than the code, not used (tools: --bake-models)");
                    else for (int i = 0; i < n; i++) { var k = r.ReadString(); d[k] = (r.ReadInt64(), r.ReadInt32()); }
                }
            }
        }
        catch (Exception e) { GD.PushWarning($"modelstore: {e.Message}"); d.Clear(); }
        return _index = d;
    }

    /// <summary>The code the models come from (editor only).</summary>
    static string? Stamp()
    {
        var dir = ProjectSettings.GlobalizePath("res://src"); if (!Directory.Exists(dir)) return null;
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var f in Directory.GetFiles(Path.Combine(dir, "Annex"), "*.cs").Concat(new[] { Path.Combine(dir, "Core", "MeshPack.cs"), Path.Combine(dir, "World", "Guns.cs") }).Where(f => !f.EndsWith("AnnexUi.cs")).OrderBy(f => f, StringComparer.Ordinal)) h.AppendData(File.ReadAllBytes(f));
        return Convert.ToHexString(h.GetHashAndReset())[..24];
    }

    /// <summary>A model as it was baked; null: build it.</summary>
    public static Node3D? Take(string name)
    {
        if (Baking) { Asked.Add(name); return null; }
        if (Off || AnnexMesh.Scratch || !Index().TryGetValue(name, out (long at, int len) at)) return null;
        Rec rec;
        try
        {
            Task<Rec>? t; lock (_lock) _open.TryGetValue(name, out t);
            if (t != null) rec = t.Result;
            else { using var f = File.OpenRead(FilePath); f.Position = at.at; var b = new byte[at.len]; f.ReadExactly(b); rec = Read(b, false); }
        }
        catch (Exception e) { GD.PushWarning($"modelstore {name}: {e.Message}"); return null; }
        using var __lp = LoadProf.T("Models.Stored");
        return Build(rec);
    }

    static readonly StringName[] Types = { "Node3D", "MeshInstance3D", "OmniLight3D", "SpotLight3D", "Label3D", "Marker3D", "StaticBody3D", "CollisionShape3D" };

    static Node3D Build(Rec rec)
    {
        var mats = new Material[rec.Mats.Count];
        for (int i = 0; i < mats.Length; i++)
        {
            var q = rec.Mats[i]; if (q.Key is { } k) { mats[i] = FromKey(k); continue; }
            var m = new StandardMaterial3D(); foreach (var (p, tag) in q.Tex) m.Set(p, ScpcbD.World.NetAssets.Find(FullTag(tag)) as Texture2D); foreach (var (p, v) in q.Set) m.Set(p, v); mats[i] = m;
        }
        var made = new Node3D[rec.Nodes.Count];
        for (int i = 0; i < made.Length; i++)
        {
            var q = rec.Nodes[i]; Node3D n;
            if (q.Type == 1)
            {
                var mi = new MeshInstance3D(); if (q.Mesh >= 0) mi.Mesh = MeshOf(rec.Meshes[q.Mesh]); if (q.Over >= 0) mi.MaterialOverride = mats[q.Over]; n = mi;
            }
            else n = q.Type switch { 0 => new Node3D(), 2 => new OmniLight3D(), 3 => new SpotLight3D(), 4 => new Label3D(), _ => new Marker3D() };
            if (q.T != Transform3D.Identity) n.Transform = q.T; if (q.Name != "") n.Name = q.Name;
            foreach (var (p, v) in q.Set) n.Set(p, v);
            if (q.Parent >= 0) made[q.Parent].AddChild(n); made[i] = n;
        }
        return made[0];
    }

    static Mesh MeshOf(Msh q)
    {
        if (q.Made != null && GodotObject.IsInstanceValid(q.Made)) return q.Made;
        if (q.Prim != null) { var m = (PrimitiveMesh)ClassDB.Instantiate(q.Prim).AsGodotObject(); foreach (var (p, v) in q.Set) m.Set(p, v); return q.Made = AnnexMesh.Shared(m); }
        return q.Made = AnnexMesh.Stored(q.Pack!, q.Open);
    }

    // textures' tags hold this computer's folders: kept as {cb} and {res}
    static string FullTag(string t) => t.Replace("{cb}", GamePaths.DataRoot).Replace("{res}", GamePaths.Res("res://assets"));
    static string ShortTag(string t) => t.Replace(GamePaths.Res("res://assets"), "{res}").Replace(GamePaths.DataRoot, "{cb}");

    // ---------------------------------------------------------------- to and from bytes

    static void PutSet(BinaryWriter w, List<(string p, Variant v)> s) { w.Write((short)s.Count); foreach (var (p, v) in s) { w.Write(p); var b = GD.VarToBytes(v); w.Write((short)b.Length); w.Write(b); } }
    static List<(string, Variant)> GetSet(BinaryReader r) { int n = r.ReadInt16(); var l = new List<(string, Variant)>(n); for (int i = 0; i < n; i++) { var p = r.ReadString(); l.Add((p, GD.BytesToVar(r.ReadBytes(r.ReadInt16())))); } return l; }

    static byte[] Write(Rec c)
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(c.Mats.Count);
        foreach (var m in c.Mats)
        {
            w.Write(m.Key != null);
            if (m.Key is { } k) { w.Write(k.Kind); w.Write(k.File); w.Write(k.A); w.Write(k.B); w.Write(k.C); w.Write(k.Tint != null); if (k.Tint is { } t) { w.Write(t.R); w.Write(t.G); w.Write(t.B); w.Write(t.A); } w.Write(k.Flag); }
            else { PutSet(w, m.Set); w.Write((byte)m.Tex.Count); foreach (var (p, tag) in m.Tex) { w.Write(p); w.Write(tag); } }
        }
        w.Write(c.Meshes.Count);
        foreach (var m in c.Meshes) { w.Write(m.Prim ?? ""); if (m.Prim != null) PutSet(w, m.Set); else m.Pack!.Write(w); }
        w.Write(c.Nodes.Count);
        foreach (var n in c.Nodes)
        {
            w.Write(n.Type); w.Write(n.Parent); w.Write(n.Name); for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) w.Write(n.T[i][j]);
            w.Write(n.Mesh); w.Write(n.Over); PutSet(w, n.Set);
        }
        w.Flush(); return ms.ToArray();
    }

    static Rec Read(byte[] b, bool open)
    {
        var r = new BinaryReader(new MemoryStream(b)); var c = new Rec();
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var m = new Mat();
            if (r.ReadBoolean()) { byte k = r.ReadByte(); var f = r.ReadString(); float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); Color? t = r.ReadBoolean() ? new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) : null; m.Key = new MatKey(k, f, x, y, z, t, r.ReadBoolean()); }
            else { m.Set = GetSet(r); for (int t = r.ReadByte(); t > 0; t--) { var p = r.ReadString(); m.Tex.Add((p, r.ReadString())); } }
            c.Mats.Add(m);
        }
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var m = new Msh(); var p = r.ReadString(); if (p != "") { m.Prim = p; m.Set = GetSet(r); } else { m.Pack = MeshPack.Read(r); if (open) m.Open = m.Pack.Unpack(); }
            c.Meshes.Add(m);
        }
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var q = new Nod { Type = r.ReadByte(), Parent = r.ReadInt32(), Name = r.ReadString() }; var t = new Transform3D();
            for (int i = 0; i < 4; i++) { var v = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); if (i == 0) t.Basis.Column0 = v; else if (i == 1) t.Basis.Column1 = v; else if (i == 2) t.Basis.Column2 = v; else t.Origin = v; }
            q.T = t; q.Mesh = r.ReadInt32(); q.Over = r.ReadInt32(); q.Set = GetSet(r); c.Nodes.Add(q);
        }
        return c;
    }

    // ---------------------------------------------------------------- baking (--bake-models, headless, over a loaded map)

    static readonly SortedSet<string> Asked = new(StringComparer.Ordinal);
    sealed class No : Exception { public No(string why) : base(why) { } }

    static readonly Dictionary<Type, GodotObject> Plain = new();
    /// <summary>The stored properties of an object that aren't as they are on a new one.</summary>
    static List<(string p, Variant v)> Changed(GodotObject o, Func<string, Variant, bool> skip)
    {
        if (!Plain.TryGetValue(o.GetType(), out var plain)) Plain[o.GetType()] = plain = ClassDB.Instantiate(o.GetClass()).AsGodotObject();
        var l = new List<(string, Variant)>();
        foreach (var d in o.GetPropertyList())
        {
            if (((PropertyUsageFlags)d["usage"].AsInt64() & PropertyUsageFlags.Storage) == 0) continue;
            var p = d["name"].AsString(); var v = o.Get(p); if (GD.VarToBytes(v).AsSpan().SequenceEqual(GD.VarToBytes(plain.Get(p))) && v.VariantType != Variant.Type.Object || skip(p, v)) continue;
            if (v.VariantType is Variant.Type.Object or Variant.Type.Array or Variant.Type.Dictionary or Variant.Type.Rid or Variant.Type.Callable) { if (v.VariantType == Variant.Type.Object && v.AsGodotObject() == null) continue; throw new No($"{o.GetClass()}.{p} is {v.VariantType}"); }
            l.Add((p, v));
        }
        return l;
    }

    /// <summary>Set while a shared material is made afresh, to see whether the shared one is still as it was made.</summary>
    internal static bool Anew;
    static bool AsNew(StandardMaterial3D m, MatKey k)
    {
        if (k.Kind > 3) return true; StandardMaterial3D f; Anew = true; try { f = FromKey(k); } finally { Anew = false; }
        string Look(StandardMaterial3D x) { var tex = ""; var l = Changed(x, (p, v) => { if (v.VariantType == Variant.Type.Object && v.AsGodotObject() is Texture2D t) { tex += p + t.GetInstanceId(); return true; } return false; }); return tex + string.Join("|", l.Select(q => q.p + Convert.ToHexString(GD.VarToBytes(q.v)))); }
        try { return Look(m) == Look(f); } catch (No) { return false; }
    }

    static Rec Take(Node3D root, HashSet<ulong> before)
    {
        var c = new Rec(); var mats = new Dictionary<ulong, int>(); var meshes = new Dictionary<ulong, int>();
        int MatOf(Material? m)
        {
            if (m == null) return -1; if (mats.TryGetValue(m.GetInstanceId(), out int i)) return i;
            if (m is not StandardMaterial3D s) throw new No("a shader"); var q = new Mat();
            MatKey? key = Keys.TryGetValue(m.GetInstanceId(), out var k) ? k : m == AnnexMesh.Glass ? new MatKey(4, "", 0, 0, 0, null, false) : m == AnnexKit.GlassMat ? new MatKey(5, "", 0, 0, 0, null, false) : null;
            if (key is { } kk) { q.Key = kk; if (FromKey(kk) != m) throw new No("a shared material that isn't the shared one"); if (!AsNew(s, kk)) throw new No("a shared material that's been changed"); }
            else if (before.Contains(m.GetInstanceId())) throw new No("a material the code keeps");
            else
            {
                q.Set = Changed(s, (p, v) =>
                {
                    if (v.VariantType != Variant.Type.Object || v.AsGodotObject() is not Texture2D t) return false;
                    if (ScpcbD.World.NetAssets.TagOf(t) is not { } tag || !tag.StartsWith("t:")) throw new No("a texture it makes"); q.Tex.Add((p, ShortTag(tag))); return true;
                });
            }
            mats[m.GetInstanceId()] = i = c.Mats.Count; c.Mats.Add(q); return i;
        }
        int MeshIx(Mesh? m)
        {
            if (m == null) return -1; if (meshes.TryGetValue(m.GetInstanceId(), out int i)) return i;
            if (ScpcbD.World.NetAssets.TagOf(m) != null) throw new No("a game file's mesh"); var q = new Msh();
            if (m is PrimitiveMesh p) { if (p.Material != null || m is TextMesh) throw new No("a shape with its own material"); q.Prim = m.GetClass(); q.Set = Changed(p, (_, _) => false); }
            else if (m is ArrayMesh am && am.GetSurfaceCount() == 1 && am.SurfaceGetMaterial(0) == null && AnnexMesh.Kept(am) is { } arr && MeshPack.Read(arr) is { } raw) q.Pack = MeshPack.Make(raw, true);
            else throw new No("a mesh of several materials");
            meshes[m.GetInstanceId()] = i = c.Meshes.Count; c.Meshes.Add(q); return i;
        }
        void Walk(Node n, int parent)
        {
            if (n.GetType().Namespace != "Godot") throw new No($"a {n.GetType().Name}"); int type = Array.IndexOf(Types, (StringName)n.GetClass()); if (type is < 0 or > 5) throw new No($"a {n.GetClass()}");
            if (n.GetMetaList().Count > 0 || n.GetGroups().Count > 0) throw new No("meta or groups"); var n3 = (Node3D)n; var q = new Nod { Type = (byte)type, Parent = parent, T = n3.Transform };
            if (!n.Name.ToString().StartsWith('@')) q.Name = n.Name;
            if (n is MeshInstance3D mi) { q.Mesh = MeshIx(mi.Mesh); q.Over = MatOf(mi.MaterialOverride); }
            q.Set = Changed(n, (p, v) => p is "transform" or "name" or "rotation" or "position" or "scale" or "quaternion" or "basis" or "mesh" or "material_override" or "script" || p.StartsWith("surface_material_override") && v.AsGodotObject() == null);
            int at = c.Nodes.Count; c.Nodes.Add(q); foreach (var ch in n.GetChildren()) Walk(ch, at);
        }
        Walk(root, -1); return c;
    }

    static readonly FieldInfo[] Statics = typeof(ModelStore).Assembly.GetTypes().Where(t => !t.ContainsGenericParameters && t != typeof(ModelStore) && t.Namespace?.StartsWith("ScpcbD") == true && !t.Name.Contains("LoadProf") && !t.Name.Contains("MeshCensus"))
        .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)).Where(f => !f.IsLiteral).ToArray();
    /// <summary>The code's own variables: what each refers to, or its value, or how many things are in it.</summary>
    static object?[] State() => Array.ConvertAll(Statics, f =>
    {
        try { var v = f.GetValue(null); return v == null ? null : v is System.Collections.ICollection c ? (object)(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(v), c.Count) : v.GetType().IsValueType || v is string ? v : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(v); }
        catch (Exception) { return null; }
    });

    public static void Bake()
    {
        if (!Baking) return;
        var sw = System.Diagnostics.Stopwatch.StartNew(); var outp = new List<(string n, byte[] b)>(); var why = new SortedDictionary<string, List<string>>(); AnnexMesh.Loading = true; AnnexDetail.Defer = false;
        foreach (var name in Asked.ToArray())
        {
            Node3D? a = null, b = null, c = null; string? no = null;
            try
            {
                a = AnnexModels.ByCode(name); if (a == null) continue;
                var before = new HashSet<ulong>(); void Ids(Node n) { if (n is GeometryInstance3D g && g.MaterialOverride != null) before.Add(g.MaterialOverride.GetInstanceId()); foreach (var x in n.GetChildren()) Ids(x); } Ids(a);
                var s0 = State(); b = AnnexModels.ByCode(name)!; var s1 = State();
                for (int i = 0; i < s0.Length; i++) if (!Equals(s0[i], s1[i])) throw new No($"it changes {Statics[i].DeclaringType!.Name}.{Statics[i].Name}");
                var rb = Take(b, before); var bb = Write(rb); before.Clear(); Ids(b); var none = new HashSet<ulong>();
                if (!Write(Take(a, none)).AsSpan().SequenceEqual(bb)) throw new No("it comes out different each time");
                c = Build(Read(bb, true)); if (!Write(Take(c, none)).AsSpan().SequenceEqual(bb)) throw new No("it doesn't read back the same");
                outp.Add((name, bb));
            }
            catch (No e) { no = e.Message; }
            catch (Exception e) { no = "error: " + e.Message; }
            finally { a?.Free(); b?.Free(); c?.Free(); }
            if (no != null) { if (!why.TryGetValue(no, out var l)) why[no] = l = new(); l.Add(name); }
        }
        var head = new MemoryStream();
        long Head(long from) { head.SetLength(0); var w = new BinaryWriter(head); w.Write(Format); w.Write(Stamp() ?? ""); w.Write(outp.Count); long at = from; foreach (var (n, b) in outp) { w.Write(n); w.Write(at); w.Write(b.Length); at += b.Length; } w.Flush(); return head.Length; }
        Head(Head(0)); using (var f = File.Create(FilePath)) { head.WriteTo(f); foreach (var (_, b) in outp) f.Write(b); }
        GD.Print($"bake-models: {outp.Count} of {Asked.Count} models, {outp.Sum(o => (long)o.b.Length) / 1048576.0:0.0} MB, {sw.ElapsedMilliseconds} ms");
        foreach (var (k, l) in why.OrderByDescending(k => k.Value.Count)) GD.Print($"bake-models: by code still ({k}): {l.Count}: {string.Join(" ", l.Take(12))}");
    }
}
