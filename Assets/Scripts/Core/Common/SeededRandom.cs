using System;

/// <summary>
/// Deterministic, saveable IRandom (PCG32, O'Neill 2014). Unlike System.Random
/// its whole state is two numbers, so a save game can store it and a loaded
/// game continues with exactly the same random sequence.
/// </summary>
public class SeededRandom : IPersistentRandom
{
    private ulong _state;
    private ulong _increment;

    public int Seed { get; private set; }

    public SeededRandom(int seed, ulong stream = 54u) { Reseed(seed, stream); }

    /// Start over with another seed, as if newly made with it.
    public void Reseed(int seed, ulong stream = 54u)
    {
        Seed       = seed;
        _state     = 0UL;
        _increment = (stream << 1) | 1UL;
        NextUInt();
        _state += (ulong)(uint)seed;
        NextUInt();
    }

    public uint NextUInt()
    {
        ulong old = _state;
        _state = unchecked(old * 6364136223846793005UL + _increment);
        uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
        int  rot        = (int)(old >> 59);
        return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
    }

    /// Double in [0, 1).
    public double NextDouble() { return NextUInt() * (1.0 / 4294967296.0); }

    public float Value { get { return (float)NextDouble(); } }

    public int Range(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) return minInclusive;
        long span = (long)maxExclusive - minInclusive;
        return (int)(minInclusive + (long)(NextDouble() * span));
    }

    public float Range(float min, float max) { return min + (float)NextDouble() * (max - min); }

    // ── Persistence ──────────────────────────────────────────────────────────

    public string SaveState()
    {
        return _state.ToString("x16") + _increment.ToString("x16") + ((uint)Seed).ToString("x8");
    }

    public void LoadState(string state)
    {
        if (state == null || state.Length != 40) throw new FormatException("Bad random state: '" + state + "'.");
        _state     = Convert.ToUInt64(state.Substring(0, 16), 16);
        _increment = Convert.ToUInt64(state.Substring(16, 16), 16);
        Seed       = (int)Convert.ToUInt32(state.Substring(32, 8), 16);
    }
}
