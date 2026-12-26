using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Edge pieces for the soft transitions between terrains (see
/// <see cref="GroundTransitions"/>): for every terrain that can lie over
/// another, its art cut to each of the 14 partial masks, in 4 variants.
///
/// The shape comes from <see cref="GroundTransitions.Edge"/>, the style from
/// the terrain (soft, wave, straight, jagged, reedy). Land over water also
/// gets a second set with a wet rim and a line of foam on the water side.
/// Baked once at start from <see cref="GroundTiles"/>; real art can replace
/// the terrain art and keep these masks.
/// </summary>
public class TransitionTiles
{
    const int Masks   = 16;
    const int Columns = 8;   // atlas: 14 masks × 4 variants = 56 pieces in 8 × 7

    // [TileType][foam 0/1] → [mask * EdgeVariants + variant] (masks 1..14 filled)
    readonly Tile[][][] _tiles;

    TransitionTiles(Tile[][][] tiles) { _tiles = tiles; }

    /// The edge piece for this terrain, mask (1..14) and variant; `foam` for
    /// land drawn over water. Null where there is none (mask 0 or 15, or the
    /// lowest terrain).
    public Tile Get(TileType type, int mask, int variant, bool foam)
    {
        int t = (int)type;
        if (mask <= 0 || mask >= 15 || t < 0 || t >= _tiles.Length || _tiles[t] == null) return null;
        var set = _tiles[t][foam && _tiles[t][1] != null ? 1 : 0];
        return set == null ? null : set[mask * GroundTransitions.EdgeVariants + variant % GroundTransitions.EdgeVariants];
    }

    public static TransitionTiles Build(GroundTiles ground)
    {
        var types = (TileType[])System.Enum.GetValues(typeof(TileType));
        int count = 0;
        foreach (var t in types) count = Mathf.Max(count, (int)t + 1);
        var tiles = new Tile[count][][];
        foreach (var t in types)
        {
            var style = GroundTransitions.StyleOf(t);
            if (style == TransitionStyle.None) continue;
            tiles[(int)t] = new Tile[2][];
            tiles[(int)t][0] = BuildSet(ground, t, style, false);
            if (!GroundTransitions.IsWater(t)) tiles[(int)t][1] = BuildSet(ground, t, style, true);
        }
        return new TransitionTiles(tiles);
    }

    // ── Baking ──────────────────────────────────────────────────────────────

    const int W = GroundTiles.Width, H = GroundTiles.Height;

    static Tile[] BuildSet(GroundTiles ground, TileType type, TransitionStyle style, bool foam)
    {
        int pieces = 14 * GroundTransitions.EdgeVariants;
        int rows   = (pieces + Columns - 1) / Columns;
        var tex = new Texture2D(W * Columns, H * rows, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        var pixels = new Color32[tex.width * tex.height];
        var places = new Rect[Masks * GroundTransitions.EdgeVariants];

        int slot = 0;
        for (int mask = 1; mask < 15; mask++)
        for (int v = 0; v < GroundTransitions.EdgeVariants; v++, slot++)
        {
            int ox = (slot % Columns) * W, oy = (slot / Columns) * H;
            int artVariant = (mask * 3 + v * 5) % GroundLook.Variants;
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                pixels[(oy + y) * tex.width + ox + x] = EdgePixel(ground, type, style, foam, mask, v, artVariant, x, y);
            places[mask * GroundTransitions.EdgeVariants + v] = new Rect(ox, oy, W, H);
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        var set = new Tile[Masks * GroundTransitions.EdgeVariants];
        for (int mask = 1; mask < 15; mask++)
        for (int v = 0; v < GroundTransitions.EdgeVariants; v++)
        {
            int k = mask * GroundTransitions.EdgeVariants + v;
            set[k] = GroundTiles.MakeTile(tex, places[k]);
        }
        return set;
    }

    // One pixel of an edge piece: the terrain's art where it covers, a rim
    // just inside the edge for some styles, foam just outside it over water.
    static Color32 EdgePixel(GroundTiles ground, TileType type, TransitionStyle style, bool foam,
                             int mask, int variant, int artVariant, int x, int y)
    {
        if (!GroundTiles.InDiamond(x, y)) return new Color32(0, 0, 0, 0);

        float s, t;
        PixelToCell(x, y, out s, out t);
        float e = GroundTransitions.Edge(style, mask, variant, s, t);

        if (e > 0f)
        {
            var c = ground.Pixel(type, artVariant, x, y);
            if (foam && e < 0.05f)                                    return Shade(c, 0.82f);   // wet edge
            if (style == TransitionStyle.Jagged && e < 0.06f)         return Shade(c, 0.70f);   // rock rim
            if (style == TransitionStyle.Wave   && e < 0.04f)         return Shade(c, 1.15f);   // lighter crest
            return c;
        }
        if (foam && e > -0.10f)
        {
            // Dense foam right at the edge, broken further out.
            bool dense = e > -0.05f;
            if (dense || ((x + 2 * y) % 3 == 0))
                return new Color32(240, 246, 255, (byte)(dense ? 220 : 160));
        }
        return new Color32(0, 0, 0, 0);
    }

    /// Where a pixel of a 64×32 diamond lies in its drawn cell: s and t from
    /// 0 to 1 along tile x (up-right) and tile y (up-left).
    public static void PixelToCell(int x, int y, out float s, out float t)
    {
        // Pixel centre in world units from the diamond's centre (64 px = 1 unit).
        float sx = (x + 0.5f - W * 0.5f) / W;
        float sy = (y + 0.5f - H * 0.5f) / W;
        float u, v;
        IsoMath.ScreenToTile(sx, sy, out u, out v);   // -0.5 .. 0.5 inside the diamond
        s = Mathf.Clamp01(u + 0.5f);
        t = Mathf.Clamp01(v + 0.5f);
    }

    static Color32 Shade(Color32 c, float f)
    {
        return new Color32(Clamp(c.r * f), Clamp(c.g * f), Clamp(c.b * f), c.a);
    }

    static byte Clamp(float v) { return (byte)(v < 0f ? 0 : v > 255f ? 255 : v); }
}
