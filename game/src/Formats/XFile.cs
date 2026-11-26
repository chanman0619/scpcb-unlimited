using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;

namespace ScpcbD.Formats;

/// <summary>
/// DirectX .x loader for text ("txt "), binary ("bin ") and MSZIP-compressed ("tzip"/"bzip")
/// files. Binary tokens are translated to the text token stream, so one parser serves all. The file is parsed into a
/// generic tree of data objects (type, optional name, flat value list, children, references),
/// then interpreted as Frame / FrameTransformMatrix / Mesh / MeshTextureCoords /
/// MeshMaterialList / Material / TextureFilename / MeshVertexColors. Templates,
/// normals (recomputed later) and animation sets are skipped for now.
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
        var bytes = File.ReadAllBytes(path);
        var m = Parse(bytes);
        m.SourcePath = path;
        return m;
    }

    public static ModelData Parse(byte[] bytes)
    {
        if (bytes.Length < 16 || Encoding.ASCII.GetString(bytes, 0, 4) != "xof ") throw new InvalidDataException("Not a .x file");
        string fmt = Encoding.ASCII.GetString(bytes, 8, 4);
        bool f64 = Encoding.ASCII.GetString(bytes, 12, 4) == "0064";
        if (fmt == "txt ") return Parse(Encoding.Latin1.GetString(bytes));
        if (fmt == "tzip") return Parse(Encoding.Latin1.GetString(bytes, 0, 8) + "txt " + Encoding.Latin1.GetString(bytes, 12, 4) + Encoding.Latin1.GetString(Unzip(bytes)));
        if (fmt == "bin ") return ParseTokens(new BinaryTokenizer(bytes, 16, f64));
        if (fmt == "bzip") return ParseTokens(new BinaryTokenizer(Unzip(bytes), 0, f64));
        throw new NotSupportedException($".x format '{fmt.Trim()}' not supported");
    }

    /// <summary>MSZIP: uint32 total size (incl. 16-byte header), then blocks of
    /// [uint16 uncompressed, uint16 compressed, "CK", raw deflate]. Each block may use the
    /// previous block's output as its dictionary, so blocks are inflated with a shared window.</summary>
    static byte[] Unzip(byte[] b)
    {
        int total = BitConverter.ToInt32(b, 16) - 16;
        var outBuf = new byte[Math.Max(total, 0)];
        int o = 20, w = 0;
        while (o + 4 <= b.Length && w < outBuf.Length)
        {
            int us = BitConverter.ToUInt16(b, o), cs = BitConverter.ToUInt16(b, o + 2);
            if (b[o + 4] != (byte)'C' || b[o + 5] != (byte)'K') throw new InvalidDataException("Bad MSZIP block");
            // Prime the inflater with the previous 32 KB by prepending a stored block of it.
            int dictLen = Math.Min(w, 32768);
            var ms = new MemoryStream();
            if (dictLen > 0)
            {
                ms.WriteByte(0); // BFINAL=0, BTYPE=00 (stored), aligned
                ms.Write(BitConverter.GetBytes((ushort)dictLen));
                ms.Write(BitConverter.GetBytes((ushort)~dictLen));
                ms.Write(outBuf, w - dictLen, dictLen);
            }
            ms.Write(b, o + 6, cs - 2);
            ms.Position = 0;
            using var inflate = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionMode.Decompress);
            var block = new byte[dictLen + us];
            int got = 0, r;
            while (got < block.Length && (r = inflate.Read(block, got, block.Length - got)) > 0) got += r;
            Array.Copy(block, dictLen, outBuf, w, Math.Min(us, outBuf.Length - w));
            w += us;
            o += 4 + cs;
        }
        return outBuf;
    }

    public static ModelData Parse(string text)
    {
        if (!text.StartsWith("xof ")) throw new InvalidDataException("Not a .x file");
        string fmt = text.Substring(8, 4);
        if (fmt != "txt ") throw new NotSupportedException($".x format '{fmt.Trim()}' not supported (text only)");

        return ParseTokens(new Tokenizer(text, 16));
    }

    static ModelData ParseTokens(TokenSource tok)
    {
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

    static XObject? ParseObject(TokenSource t)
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

    static void ParseBody(TokenSource t, XObject o)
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

    static void SkipBlock(TokenSource t)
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

    static void Expect(TokenSource t, string s)
    {
        var got = t.Next();
        if (got != s) throw new InvalidDataException($"Expected '{s}' but got '{got}' in .x file");
    }

    /// <summary>Splits into identifiers, numbers, quoted strings (unquoted on return), braces and
    /// GUIDs. Separators ';' and ',' and comments ('//' and '#') are dropped.</summary>
    abstract class TokenSource
    {
        public abstract string? Peek();
        public abstract string? Next();
        public abstract bool IsValue(string tok);
    }

    /// <summary>Binary .x tokens (uint16 ids) expanded into the text tokenizer's vocabulary.</summary>
    sealed class BinaryTokenizer : TokenSource
    {
        readonly List<(string tok, bool isValue)> _toks = new();
        int _i;

        public BinaryTokenizer(byte[] b, int start, bool f64)
        {
            int p = start;
            int U32() { int v = BitConverter.ToInt32(b, p); p += 4; return v; }
            string Str(int n) { var s = Encoding.Latin1.GetString(b, p, n); p += n; return s; }
            while (p + 2 <= b.Length)
            {
                int id = BitConverter.ToUInt16(b, p); p += 2;
                switch (id)
                {
                    case 1: _toks.Add((Str(U32()), false)); break;                               // NAME
                    case 2: { var s = Str(U32()); p += 2; _toks.Add((s, true)); break; }         // STRING + terminator token
                    case 3: _toks.Add((U32().ToString(CultureInfo.InvariantCulture), true)); break; // INTEGER
                    case 5: { var g = new Guid(new ReadOnlySpan<byte>(b, p, 16)); p += 16; _toks.Add(("<" + g + ">", false)); break; }
                    case 6: { int n = U32(); for (int k = 0; k < n; k++) _toks.Add((((uint)U32()).ToString(CultureInfo.InvariantCulture), true)); break; }
                    case 7:
                        {
                            int n = U32();
                            for (int k = 0; k < n; k++)
                            {
                                double v = f64 ? BitConverter.ToDouble(b, p) : BitConverter.ToSingle(b, p);
                                p += f64 ? 8 : 4;
                                _toks.Add((v.ToString("R", CultureInfo.InvariantCulture), true));
                            }
                            break;
                        }
                    case 10: _toks.Add(("{", false)); break;
                    case 11: _toks.Add(("}", false)); break;
                    case 12: _toks.Add(("(", false)); break;
                    case 13: _toks.Add((")", false)); break;
                    case 14: _toks.Add(("[", false)); break;
                    case 15: _toks.Add(("]", false)); break;
                    case 19: case 20: break; // comma, semicolon
                    case 31: _toks.Add(("template", false)); break;
                    case 0: p = b.Length; break; // padding at end
                    default: _toks.Add(("#kw" + id, false)); break; // template member types (skipped with the template)
                }
            }
        }

        public override string? Peek() => _i < _toks.Count ? _toks[_i].tok : null;
        public override string? Next() => _i < _toks.Count ? _toks[_i++].tok : null;
        public override bool IsValue(string tok) => _i < _toks.Count && _toks[_i].isValue;
    }

    sealed class Tokenizer : TokenSource
    {
        readonly string _s;
        int _i;
        string? _peek;
        bool _peekIsString;
        bool _lastWasString;

        public Tokenizer(string s, int start) { _s = s; _i = start; }

        public override string? Peek() { if (_peek == null) { _peek = Read(out _peekIsString); } return _peek; }

        public override string? Next()
        {
            var p = Peek();
            _lastWasString = _peekIsString;
            _peek = null;
            return p;
        }

        public override bool IsValue(string tok)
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
