namespace ScpcbD.Sim;

/// <summary>
/// Bit-exact port of Blitz3D's random number generator (bbruntime/bbmath.cpp): Park-Miller
/// minimal standard (A=48271) via Schrage's method, returning 16 bits of state as a float.
/// Seeds must give the same sequence as the original game so maps generate identically.
///
/// Note Blitz semantics: Rand(n) means Rand(n, 1), so the range is 1..n (and Rand(0) is 0..1);
/// Rnd(a) means Rnd(a, 0). Blitz's And/Or don't short-circuit, so ported code must still call
/// Rand on the right-hand side of a condition even when the left side already decides it.
/// </summary>
public sealed class BlitzRandom
{
    const int A = 48271, M = 2147483647, Q = 44488, R = 3399;
    int _state = 1;

    public BlitzRandom(int seed = 1) => Seed(seed);

    public int State => _state;

    /// <summary>SeedRnd.</summary>
    public void Seed(int seed)
    {
        seed &= 0x7fffffff;
        _state = seed != 0 ? seed : 1;
    }

    float Next()
    {
        _state = A * (_state % Q) - R * (_state / Q);
        if (_state < 0) _state += M;
        return (_state & 65535) / 65536.0f + (.5f / 65536.0f);
    }

    /// <summary>Rand(from, to). Single-argument Rand(n) is Rand(n, 1).</summary>
    public int Rand(int from, int to = 1)
    {
        if (to < from) (from, to) = (to, from);
        return (int)(Next() * (to - from + 1)) + from;
    }

    /// <summary>Rnd(from, to). Single-argument Rnd(a) is Rnd(a, 0).</summary>
    public float Rnd(float from, float to = 0f) => Next() * (to - from) + from;

    /// <summary>CB's GenerateSeedNumber: XOR of characters shifted by position mod 24.</summary>
    public static int SeedFromString(string seed)
    {
        int temp = 0, shift = 0;
        foreach (char c in seed)
        {
            temp ^= (c & 0xFF) << shift;
            shift = (shift + 1) % 24;
        }
        return temp;
    }
}
