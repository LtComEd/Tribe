using System;

/// <summary>
/// Pure C# implementation of Ken Perlin's improved noise (2D), scaled to [0, 1].
/// Not bit-identical to Mathf.PerlinNoise, but the same character.
/// </summary>
public class PerlinNoise : INoise2D
{
    private readonly int[] _perm = new int[512];

    public PerlinNoise(int seed = 0)
    {
        var p   = new int[256];
        for (int i = 0; i < 256; i++) p[i] = i;
        var rng = new Random(seed);
        for (int i = 255; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            int tmp = p[i]; p[i] = p[j]; p[j] = tmp;
        }
        for (int i = 0; i < 512; i++) _perm[i] = p[i & 255];
    }

    public float Sample(float x, float y)
    {
        int xi = (int)Math.Floor(x) & 255;
        int yi = (int)Math.Floor(y) & 255;
        float xf = x - (float)Math.Floor(x);
        float yf = y - (float)Math.Floor(y);
        float u = Fade(xf), v = Fade(yf);

        int aa = _perm[_perm[xi] + yi],     ab = _perm[_perm[xi] + yi + 1];
        int ba = _perm[_perm[xi + 1] + yi], bb = _perm[_perm[xi + 1] + yi + 1];

        float x1 = Lerp(Grad(aa, xf, yf),     Grad(ba, xf - 1, yf),     u);
        float x2 = Lerp(Grad(ab, xf, yf - 1), Grad(bb, xf - 1, yf - 1), u);
        float n  = Lerp(x1, x2, v);              // about [-1, 1]
        return MathUtil.Clamp01((n + 1f) * 0.5f);
    }

    static float Fade(float t) { return t * t * t * (t * (t * 6 - 15) + 10); }
    static float Lerp(float a, float b, float t) { return a + t * (b - a); }

    static float Grad(int hash, float x, float y)
    {
        switch (hash & 3)
        {
            case 0:  return  x + y;
            case 1:  return -x + y;
            case 2:  return  x - y;
            default: return -x - y;
        }
    }
}
