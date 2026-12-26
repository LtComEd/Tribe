using System;

/// <summary>
/// The handful of float helpers Core needs, so it does not depend on UnityEngine.Mathf.
/// Behaviour matches Mathf for the same inputs.
/// </summary>
public static class MathUtil
{
    public static float Clamp(float v, float min, float max) { return v < min ? min : (v > max ? max : v); }
    public static int   Clamp(int v, int min, int max)       { return v < min ? min : (v > max ? max : v); }
    public static float Clamp01(float v)                     { return Clamp(v, 0f, 1f); }

    public static float Lerp(float a, float b, float t)      { return a + (b - a) * Clamp01(t); }
    public static int   FloorToInt(float v)                  { return (int)Math.Floor(v); }

    /// Move current toward target by at most maxDelta; returns the new value.
    public static float MoveTowards(float current, float target, float maxDelta)
    {
        if (Math.Abs(target - current) <= maxDelta) return target;
        return current + Math.Sign(target - current) * maxDelta;
    }
}
