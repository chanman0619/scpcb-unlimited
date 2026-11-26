using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;

namespace ScpcbD.Formats;

/// <summary>
/// DirectX .x loader, text format ("xof 0302txt"/"xof 0303txt"). The file is parsed into a
/// generic tree of data objects (type, optional name, flat value list, children, references),
/// then interpreted as Frame / FrameTransformMatrix / Mesh / MeshTextureCoords /
/// MeshMaterialList / Material / TextureFilename / MeshVertexColors. Templates,
/// normals (recomputed later) and animation sets are skipped for now.
/// Binary and compressed .x files are not supported (none are used by CB's own assets).
/// </summary>
public static class XFile
{
    sealed class XObject
    {
        public string Type = "", Name = "";
        public List<string> Values = new();   // numbers and strings, in order
        public List<XObject> Children = new();
        public List<string> References = new();
        /// <summary>Order of nested objects ('o') and references ('r'), needed by MeshMaterialList.</summary>
        public List<char> Order = new();
    }

    public static ModelData Load(string path)
    {
        var text = File.ReadAllText(path, Encoding.Latin1);
        var m = Parse(text);
        m.SourcePath = path;
        return m;
    }

    public static ModelData Parse(string text)
    {
        if (!text.StartsWith("xof ")) throw new InvalidDataException("Not a .x file");
        string fmt = text.Substring(8, 4);
        if (fmt != "txt ") throw new NotSupportedException($".x format '{fmt.Trim()}' not supported (text only)");

        var tok = new Tokenizer(text, 16);
        var top = new List<XObject>();
        while (tok.Peek() != null) { var o = ParseObject(tok); if (o != null) top.Add(o); }

        var model = new ModelData();
        var namedMaterials = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var o in top)
            if (o.Type == "Material") namedMaterials[o.Name] = AddMaterial(model, o);

        foreach (var o in top)
        {
            if (o.Type == "Frame") model.Root.Children.Add(BuildFrame(o, model, namedMaterials));
            else if (o.Type == "Mesh") model.Root.Children.Add(new ModelNode { Name = o.Name, Mesh = BuildMesh(o, model, namedMaterials) });
            else if (o.Type == "AnimTicksPerSecond" && o.Values.Count > 0) model.AnimFps = F(o.Values[0]);
        }
        return model;
    }

    // ---------------- interpretation ----------------

    static ModelNode BuildFrame(XObject o, ModelData model, Dictionary<string, int> mats)
    {
        var n = new ModelNode { Name = o.Name };
        foreach (var c in o.Children)
        {
            switch (c.Type)
            {
                case "FrameTransformMatrix":
                    if (c.Values.Count >= 16)
                    {
                        var v = c.Values;
                        n.Local = new Matrix4x4(
                            F(v[0]), F(v[1]), F(v[2]), F(v[3]),
                            F(v[4]), F(v[5]), F(v[6]), F(v[7]),
                            F(v[8]), F(v[9]), F(v[10]), F(v[11]),
                            F(v[12]), F(v[13]), F(v[14]), F(v[15]));
                    }
                    break;
                case "Frame": n.Children.Add(BuildFrame(c, model, mats)); break;
                case "Mesh":
                    if (n.Mesh == null) n.Mesh = BuildMesh(c, model, mats);
                    else n.Children.Add(new ModelNode { Name = c.Name, Mesh = BuildMesh(c, model, mats) });
                    break;
            }
        }
        return n;
    }

    static ModelMesh BuildMesh(XObject o, ModelData model, Dictionary<string, int> mats)
    {
        var mesh = new ModelMesh();
        var v = o.Values;
        int p = 0;
        int nVerts = I(v[p++]);
        for (int i = 0; i < nVerts; i++) mesh.Positions.Add(new Vector3(F(v[p++]), F(v[p++]), F(v[p++])));

        // Faces are polygons; triangulate as fans.
        int nFaces = I(v[p++]);
        var faces = new List<int[]>(nFaces);
        for (int i = 0; i < nFaces; i++)
        {
            int k = I(v[p++]);
            var f = new int[k];
            for (int j = 0; j < k; j++) f[j] = I(v[p++]);
            faces.Add(f);
        }

        var faceMaterial = new int[nFaces];
        var materialIds = new List<int>();
        foreach (var c in o.Children)
        {
            switch (c.Type)
            {
                case "MeshTextureCoords":
                    {
                        int n = I(c.Values[0]);
                        var uv = new List<Vector2>(n);
                        for (int i = 0; i < n; i++) uv.Add(new Vector2(F(c.Values[1 + i * 2]), F(c.Values[2 + i * 2])));
                        mesh.TexCoords.Add(uv);
                        break;
                    }
                case "MeshVertexColors":
                    {
                        mesh.Colors = new List<Vector4>(new Vector4[nVerts]);
                        for (int i = 0; i < nVerts; i++) mesh.Colors[i] = Vector4.One;
                        int n = I(c.Values[0]);
                        for (int i = 0; i < n; i++)
                        {
                            int b = 1 + i * 5;
                            mesh.Colors[I(c.Values[b])] = new Vector4(F(c.Values[b + 1]), F(c.Values[b + 2]), F(c.Values[b + 3]), F(c.Values[b + 4]));
                        }
                        break;
                    }
                case "MeshMaterialList":
                    {
                        int nMat = I(c.Values[0]);
                        int nIdx = I(c.Values[1]);
                        for (int i = 0; i < nIdx && i < nFaces; i++) faceMaterial[i] = I(c.Values[2 + i]);
                        // A single index applies to every face.
                        if (nIdx == 1) Array.Fill(faceMaterial, faceMaterial[0]);
                        // Materials appear as inline objects and/or references, in order.
                        var order = new List<int>();
                        int inl = 0, refs = 0;
                        foreach (var entry in c.Order)
                        {
                            if (entry == 'o')
                            {
                                var child = c.Children[inl++];
                                if (child.Type == "Material") order.Add(AddMaterial(model, child));
                            }
                            else order.Add(mats.TryGetValue(c.References[refs++], out var id) ? id : -1);
                        }
                        while (order.Count < nMat) order.Add(-1);
                        materialIds = order;
                        break;
                    }
            }
        }

        var surfaces = new Dictionary<int, ModelSurface>();
        for (int i = 0; i < nFaces; i++)
        {
            int local = faceMaterial[i];
            int mat = local >= 0 && local < materialIds.Count ? materialIds[local] : -1;
            if (!surfaces.TryGetValue(mat, out var s)) { s = new ModelSurface { MaterialId = mat }; surfaces[mat] = s; mesh.Surfaces.Add(s); }
            var f = faces[i];
            for (int j = 1; j + 1 < f.Length; j++) { s.Indices.Add(f[0]); s.Indices.Add(f[j]); s.Indices.Add(f[j + 1]); }
        }
        return mesh;
    }

    static int AddMaterial(ModelData model, XObject o)
    {
        var v = o.Values;
        var mat = new ModelMaterial { Name = o.Name };
        if (v.Count >= 4) mat.Color = new Vector4(F(v[0]), F(v[1]), F(v[2]), F(v[3]));
        if (v.Count >= 5) mat.Shininess = F(v[4]);
        foreach (var c in o.Children)
            if (c.Type == "TextureFilename" && c.Values.Count > 0)
            {
                model.Textures.Add(new ModelTexture { File = c.Values[0], Flags = 1 | 8 });
                mat.TextureIds.Add(model.Textures.Count - 1);
            }
        model.Materials.Add(mat);
        return model.Materials.Count - 1;
    }

    static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    static int I(string s) => (int)float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

    // ---------------- generic parsing ----------------

    static XObject? ParseObject(Tokenizer t)
    {
        string? type = t.Next();
        if (type == null) return null;
        // Some CB exporters emit one '}' too many; DirectX's parser tolerates it, so do we.
        if (type == "}") return null;
        if (type == "template")
        {
            t.Next(); // name
            SkipBlock(t);
            return null;
        }
        var o = new XObject { Type = type };
        if (t.Peek() != "{") o.Name = t.Next()!;
        Expect(t, "{");
        ParseBody(t, o);
        return o;
    }

    static void ParseBody(Tokenizer t, XObject o)
    {
        while (true)
        {
            string? tok = t.Peek();
            if (tok == null) throw new InvalidDataException($"Unterminated .x object {o.Type}");
            if (tok == "}") { t.Next(); return; }
            if (tok == "{")
            {
                t.Next();
                string r = t.Next()!;
                if (r.StartsWith('<')) { Expect(t, "}"); continue; } // GUID in braces form
                o.References.Add(r);
                o.Order.Add('r');
                Expect(t, "}");
                continue;
            }
            if (tok.StartsWith('<')) { t.Next(); continue; } // GUID
            if (t.IsValue(tok)) { o.Values.Add(t.Next()!); continue; }
            // Nested object: identifier [name] {
            var child = ParseObject(t);
            if (child != null) { o.Children.Add(child); o.Order.Add('o'); }
        }
    }

    static void SkipBlock(Tokenizer t)
    {
        Expect(t, "{");
        int depth = 1;
        while (depth > 0)
        {
            var s = t.Next() ?? throw new InvalidDataException("Unterminated template");
            if (s == "{") depth++;
            else if (s == "}") depth--;
        }
    }

    static void Expect(Tokenizer t, string s)
    {
        var got = t.Next();
        if (got != s) throw new InvalidDataException($"Expected '{s}' but got '{got}' in .x file");
    }

    /// <summary>Splits into identifiers, numbers, quoted strings (unquoted on return), braces and
    /// GUIDs. Separators ';' and ',' and comments ('//' and '#') are dropped.</summary>
    sealed class Tokenizer
    {
        readonly string _s;
        int _i;
        string? _peek;
        bool _peekIsString;
        bool _lastWasString;

        public Tokenizer(string s, int start) { _s = s; _i = start; }

        public string? Peek() { if (_peek == null) { _peek = Read(out _peekIsString); } return _peek; }

        public string? Next()
        {
            var p = Peek();
            _lastWasString = _peekIsString;
            _peek = null;
            return p;
        }

        public bool IsValue(string tok)
        {
            Peek();
            if (_peekIsString) return true;
            char c = tok[0];
            return char.IsDigit(c) || c == '-' || c == '+' || c == '.';
        }

        string? Read(out bool isString)
        {
            isString = false;
            while (_i < _s.Length)
            {
                char c = _s[_i];
                if (char.IsWhiteSpace(c) || c == ';' || c == ',') { _i++; continue; }
                if (c == '#' || (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '/'))
                {
                    while (_i < _s.Length && _s[_i] != '\n') _i++;
                    continue;
                }
                break;
            }
            if (_i >= _s.Length) return null;
            char ch = _s[_i];
            if (ch == '{' || ch == '}') { _i++; return ch.ToString(); }
            if (ch == '"')
            {
                int end = _s.IndexOf('"', _i + 1);
                var str = _s.Substring(_i + 1, end - _i - 1);
                _i = end + 1;
                isString = true;
                return str;
            }
            if (ch == '<')
            {
                int end = _s.IndexOf('>', _i);
                var g = _s.Substring(_i, end - _i + 1);
                _i = end + 1;
                return g;
            }
            int st = _i;
            while (_i < _s.Length && !char.IsWhiteSpace(_s[_i]) && _s[_i] is not (';' or ',' or '{' or '}' or '"')) _i++;
            return _s.Substring(st, _i - st);
        }
    }
}
