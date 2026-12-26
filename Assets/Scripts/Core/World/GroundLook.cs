using System;

/// <summary>A colour multiplier for one drawn tile (1, 1, 1 = as drawn).</summary>
public struct TileTint
{
    public float r, g, b;
    public TileTint(float r, float g, float b) { this.r = r; this.g = g; this.b = b; }
}

/// <summary>
/// How much the ground's colour varies (WorldRenderer Inspector). A tile's
/// colour can only darken its art (Unity clamps it at 1), so the art is drawn
/// a little lighter than its final colour and an average tint darkens it back.
/// </summary>
[Serializable]
public class GroundLookSettings
{
    /// Random brightness per tile, ± this share.
    public float brightnessJitter = 0.04f;
    /// Random warmth per tile: red up and blue down (or the reverse), ± this share.
    public float warmthJitter = 0.04f;
    /// Size of the light and dark patches: cycles per tile (0.08 = about 12 tiles).
    public float patchScale = 0.08f;
    /// Brightness of the patches, ± this share.
    public float patchAmount = 0.10f;
    /// How far dry or wet ground moves plants towards yellow or deep green (0..1).
    public float climateAmount = 0.6f;
    /// How much poor soil browns plants (0..1).
    public float fertilityAmount = 0.35f;
    /// The average tint: the art is drawn 1 / this brighter, so tints from
    /// this much below to 1 / this above the average are possible.
    public float averageTint = 0.85f;
}

/// <summary>
/// Picks the look of each tile: one of 16 drawn variants, and a colour tint
/// from the climate plus a little random and patchy variation.
///
/// Everything comes from a hash of the tile's position, never from the
/// simulation's IRandom: the map looks the same after saving and loading,
/// nothing extra is saved, and drawing can't change what happens in the game.
/// View code only; it lives in Core so it can be tested outside Unity.
/// </summary>
public static class GroundLook
{
    public const int Variants = 16;

    /// Hash salts, one per kind of thing drawn, so a tile's ground variant
    /// and its tree variant don't always match.
    public const int SaltGround = 0x1F3D5B79;
    public const int SaltJitter = 0x2C1B3C6D;
    public const int SaltWarmth = 0x297A2D39;
    public const int SaltPatch  = 0x5BD1E995;

    /// A well-mixed 32-bit hash of a tile position and a salt.
    public static uint Hash(int x, int y, int salt)
    {
        unchecked
        {
            uint h = (uint)salt;
            h ^= (uint)x * 0x27D4EB2Du;
            h  = (h ^ (h >> 15)) * 0x85EBCA6Bu;
            h ^= (uint)y * 0x165667B1u;
            h  = (h ^ (h >> 13)) * 0xC2B2AE35u;
            h ^= h >> 16;
            return h;
        }
    }

    /// 0 (inclusive) to 1 (exclusive), from the hash.
    public static float Hash01(int x, int y, int salt)
    {
        return (Hash(x, y, salt) >> 8) * (1f / 16777216f);
    }

    /// Which of the 16 drawn variants this tile shows.
    public static int Variant(int x, int y, int salt)
    {
        return (int)(Hash(x, y, salt) >> 28);   // the top 4 bits
    }

    /// Smooth value noise, 0..1, for patches several tiles across.
    public static float Patch(float x, float y, int salt)
    {
        int   ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
        float fx = x - ix,             fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Hash01(ix, iy, salt),     b = Hash01(ix + 1, iy, salt);
        float c = Hash01(ix, iy + 1, salt), d = Hash01(ix + 1, iy + 1, salt);
        float top = a + (b - a) * fx, bottom = c + (d - c) * fx;
        return top + (bottom - top) * fy;
    }

    /// Does this ground grow plants whose colour follows the climate?
    public static bool IsVegetated(TileType type)
    {
        return type == TileType.Grass || type == TileType.Forest || type == TileType.Swamp || type == TileType.Farmland;
    }

    /// The colour multiplier for a tile.
    public static TileTint Tint(TileData tile, GroundLookSettings s)
    {
        if (tile == null || s == null) return new TileTint(1f, 1f, 1f);
        int x = tile.x, y = tile.y;

        float r = 1f, g = 1f, b = 1f;

        // Plants: dry and hot ground yellows them, wet ground deepens the green;
        // poor soil makes them browner. (The tint multiplies the art, so these
        // are shifts between channels: a grey multiplier would change nothing.)
        if (IsVegetated(tile.type))
        {
            float wet = MathUtil.Clamp(tile.moisture * 2f - 1f, -1f, 1f);          // -1 dry .. +1 wet
            float hot = MathUtil.Clamp(tile.temperature * 2f - 1f, -1f, 1f);
            float dry = MathUtil.Clamp01(-wet * 0.7f + hot * 0.3f) * s.climateAmount;
            float lush = MathUtil.Clamp01(wet) * s.climateAmount;
            r *= 1f + 0.18f * dry - 0.08f * lush;
            g *= 1f - 0.02f * dry + 0.05f * lush;
            b *= 1f - 0.25f * dry - 0.05f * lush;

            float poor = (1f - MathUtil.Clamp01(tile.fertility)) * s.fertilityAmount;
            r *= 1f + 0.05f * poor;
            g *= 1f - 0.12f * poor;
        }

        // Random warmth and brightness per tile, and light and dark patches.
        float warm = (Hash01(x, y, SaltWarmth) * 2f - 1f) * s.warmthJitter;
        r *= 1f + warm;
        b *= 1f - warm;

        float jitter = (Hash01(x, y, SaltJitter) * 2f - 1f) * s.brightnessJitter;
        float patch  = (Patch(x * s.patchScale, y * s.patchScale, SaltPatch) * 2f - 1f) * s.patchAmount;
        float light  = (1f + jitter + patch) * s.averageTint;

        return new TileTint(MathUtil.Clamp01(r * light), MathUtil.Clamp01(g * light), MathUtil.Clamp01(b * light));
    }
}
