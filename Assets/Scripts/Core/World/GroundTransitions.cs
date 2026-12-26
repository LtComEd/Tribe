using System;

/// <summary>How the edge of a terrain looks where it lies over a lower one.</summary>
public enum TransitionStyle
{
    None,       // never drawn over anything (the lowest terrain)
    Soft,       // gently wobbling edge (sand, grass, forest floor, snow)
    Wave,       // long, even waves (water over water)
    Straight,   // nearly straight edge (farmland)
    Jagged,     // blocky edge with a dark rim (rock)
    Reedy       // fine, frayed edge (swamp)
}

/// <summary>One layer of a drawn cell: a terrain and which of the cell's 4 corners it covers.</summary>
public struct GroundLayer
{
    public TileType type;
    /// Bit 0: corner tile (i-1, j-1), drawn at the bottom; bit 1: (i, j-1), right;
    /// bit 2: (i-1, j), left; bit 3: (i, j), top. 15 = the whole cell.
    public int mask;
    public GroundLayer(TileType type, int mask) { this.type = type; this.mask = mask; }
}

/// <summary>
/// Soft transitions between terrains, drawn on a dual grid.
///
/// The drawn ground is offset by half a tile from the game's tiles: drawn
/// cell (i, j) is centred on the corner where tiles (i-1, j-1), (i, j-1),
/// (i-1, j) and (i, j) meet, and covers a quarter of each. Its lowest-priority
/// terrain fills it; every higher terrain among its corners is drawn on top,
/// over the corners that are that terrain or higher. The 4 corners give 16
/// masks per terrain instead of a hand-made set for each pair of terrains.
///
/// The edge's shape is a field over the cell, s and t from 0 to 1 along tile
/// x and y: the corners' values blended (bilinear), less a wobbly threshold.
/// The wobble is zero on the cell's border, so neighbouring cells always meet
/// at the same point whatever variant each shows. View code only; it lives in
/// Core so it can be tested.
/// </summary>
public static class GroundTransitions
{
    public const int MaxLayers = 4;
    /// Variants of each edge shape (on top of the 16 masks).
    public const int EdgeVariants = 4;
    public const int SaltEdge = 0x3A8F05C5;

    /// Which terrain lies on top where two meet: higher draws over lower.
    public static int Priority(TileType type)
    {
        switch (type)
        {
            case TileType.DeepWater:    return 0;
            case TileType.ShallowWater: return 1;
            case TileType.Sand:         return 2;
            case TileType.Desert:       return 3;
            case TileType.Swamp:        return 4;
            case TileType.Grass:        return 5;
            case TileType.Farmland:     return 6;
            case TileType.Forest:       return 7;
            case TileType.Mountain:     return 8;
            case TileType.Snow:         return 9;
            default:                    return 5;
        }
    }

    public static TransitionStyle StyleOf(TileType type)
    {
        switch (type)
        {
            case TileType.DeepWater:    return TransitionStyle.None;
            case TileType.ShallowWater: return TransitionStyle.Wave;
            case TileType.Farmland:     return TransitionStyle.Straight;
            case TileType.Mountain:     return TransitionStyle.Jagged;
            case TileType.Swamp:        return TransitionStyle.Reedy;
            default:                    return TransitionStyle.Soft;
        }
    }

    public static bool IsWater(TileType type) { return TileData.IsWaterType(type); }

    /// The tile at corner `bit` (0..3) of drawn cell (i, j), kept on a map of
    /// width × height: outside the map, the nearest tile inside.
    public static GridPos Corner(int i, int j, int bit, int width, int height)
    {
        int x = i - 1 + (bit & 1);
        int y = j - 1 + ((bit >> 1) & 1);
        if (x < 0) x = 0; else if (x >= width)  x = width - 1;
        if (y < 0) y = 0; else if (y >= height) y = height - 1;
        return new GridPos(x, y);
    }

    /// The layers of a drawn cell, lowest first, from its 4 corner terrains
    /// (in bit order). The first layer always covers the whole cell (mask 15).
    /// Returns how many layers there are (1 to 4).
    public static int Layers(TileType c0, TileType c1, TileType c2, TileType c3, GroundLayer[] layers)
    {
        // The distinct terrains, sorted by rising priority into `layers`
        // (no allocation: this runs for every drawn cell of the map).
        int n = 0;
        AddDistinct(layers, ref n, c0); AddDistinct(layers, ref n, c1);
        AddDistinct(layers, ref n, c2); AddDistinct(layers, ref n, c3);
        for (int a = 1; a < n; a++)
            for (int b = a; b > 0 && Priority(layers[b].type) < Priority(layers[b - 1].type); b--)
            { var tmp = layers[b]; layers[b] = layers[b - 1]; layers[b - 1] = tmp; }

        int p0 = Priority(c0), p1 = Priority(c1), p2 = Priority(c2), p3 = Priority(c3);
        layers[0].mask = 15;
        for (int k = 1; k < n; k++)
        {
            int p = Priority(layers[k].type);
            layers[k].mask = (p0 >= p ? 1 : 0) | (p1 >= p ? 2 : 0) | (p2 >= p ? 4 : 0) | (p3 >= p ? 8 : 0);
        }
        return n;
    }

    static void AddDistinct(GroundLayer[] layers, ref int n, TileType type)
    {
        for (int k = 0; k < n; k++) if (layers[k].type == type) return;
        layers[n++] = new GroundLayer(type, 0);
    }

    /// The corners' coverage blended over the cell (0..1): 1 at a covered
    /// corner, 0 at an uncovered one.
    public static float Field(int mask, float s, float t)
    {
        float c0 = mask & 1, c1 = (mask >> 1) & 1, c2 = (mask >> 2) & 1, c3 = (mask >> 3) & 1;
        return c0 * (1f - s) * (1f - t) + c1 * s * (1f - t) + c2 * (1f - s) * t + c3 * s * t;
    }

    /// Where the edge runs: covered where Field > Threshold. 0.5 on the
    /// cell's border; inside, it wobbles by style and variant.
    public static float Threshold(TransitionStyle style, int variant, float s, float t)
    {
        float window = 16f * s * (1f - s) * t * (1f - t);   // 0 on the border, 1 in the middle
        if (window <= 0f) return 0.5f;
        int salt = SaltEdge + (int)style * 977 + variant * 131;
        float wobble;
        switch (style)
        {
            case TransitionStyle.Soft:
                wobble = (GroundLook.Patch(s * 3f, t * 3f, salt) * 2f - 1f) * 0.16f
                       + (GroundLook.Patch(s * 9f, t * 9f, salt + 1) * 2f - 1f) * 0.05f;
                break;
            case TransitionStyle.Reedy:
                wobble = (GroundLook.Patch(s * 4f, t * 4f, salt) * 2f - 1f) * 0.12f
                       + (GroundLook.Patch(s * 16f, t * 16f, salt + 1) * 2f - 1f) * 0.12f;
                break;
            case TransitionStyle.Jagged:
            {
                float n = GroundLook.Patch(s * 5f, t * 5f, salt) * 2f - 1f;
                wobble = (float)Math.Round(n * 3f) / 3f * 0.2f;   // in steps: blocky
                break;
            }
            case TransitionStyle.Wave:
                wobble = (float)Math.Sin((s + t) * Math.PI * 4.0 + variant * 1.7) * 0.08f
                       + (GroundLook.Patch(s * 3f, t * 3f, salt) * 2f - 1f) * 0.05f;
                break;
            case TransitionStyle.Straight:
                wobble = (GroundLook.Patch(s * 2f, t * 2f, salt) * 2f - 1f) * 0.03f;
                break;
            default:
                wobble = 0f;
                break;
        }
        return 0.5f + wobble * window;
    }

    /// How far inside (> 0) or outside (< 0) the covered part this point is.
    public static float Edge(TransitionStyle style, int mask, int variant, float s, float t)
    {
        if (mask == 15) return 1f;
        if (mask == 0)  return -1f;
        return Field(mask, s, t) - Threshold(style, variant, s, t);
    }

    /// Which edge variant a drawn cell shows for this terrain.
    public static int EdgeVariant(int i, int j, TileType type)
    {
        return GroundLook.Variant(i, j, SaltEdge + (int)type) % EdgeVariants;
    }
}
