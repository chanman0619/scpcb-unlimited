using System.IO;
using System.Text;

namespace ScpcbD.Formats;

/// <summary>
/// Reads Blitz3D binary primitives: little-endian int32/float32, single bytes,
/// and Blitz strings (int32 length followed by that many Latin-1 bytes).
/// Pure C# with no Godot dependency, so format parsers can be tested outside the engine.
/// </summary>
public sealed class BlitzBinaryReader
{
    static readonly Encoding Latin1 = Encoding.Latin1;
    readonly BinaryReader _r;

    public BlitzBinaryReader(Stream s) => _r = new BinaryReader(s, Latin1, leaveOpen: true);

    public long Position => _r.BaseStream.Position;
    public long Length => _r.BaseStream.Length;
    public bool Eof => _r.BaseStream.Position >= _r.BaseStream.Length;

    public int ReadInt() => _r.ReadInt32();
    public float ReadFloat() => _r.ReadSingle();
    public byte ReadByte() => _r.ReadByte();

    public string ReadString()
    {
        int len = _r.ReadInt32();
        if (len < 0 || len > 1 << 20)
            throw new InvalidDataException($"Implausible Blitz string length {len} at 0x{Position - 4:X}");
        return Latin1.GetString(_r.ReadBytes(len));
    }
}
