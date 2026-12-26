using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Placeholder ground art for the isometric map: 16 variants of each terrain,
/// drawn in code as 64×32 pixel diamonds (one 4×4 atlas per terrain).
///
/// The art is drawn 1 / <see cref="GroundLookSettings.averageTint"/> lighter
/// than its final colour, because a per-tile tint (<see cref="GroundLook.Tint"/>)
/// can only darken: an average tint brings it back, a weaker one lightens it. Real art replaces <see cref="Build"/>: anything
/// that fills <see cref="Get"/> with 16 tiles per terrain works, as long as the
/// tiles' flags allow a per-cell colour (TileFlags.None).
/// </summary>
public class GroundTiles
{
    public const int Width  = 64;   // pixels; 1 world unit across
    public const int Height = 32;

    const int AtlasColumns = 4;

    readonly Tile[][]    _byType;   // [TileType][variant]
    readonly Color32[][] _pixels;   // [TileType] the atlas' pixels, kept for TransitionTiles

    /// A plain white diamond, coloured per use (building footprints).
    public Tile Blank { get; private set; }

    GroundTiles(Tile[][] byType, Color32[][] pixels, Tile blank) { _byType = byType; _pixels = pixels; Blank = blank; }

    /// A pixel of a variant's art (x 0..63, y 0..31 from the bottom left;
    /// clear outside the diamond). Transition sprites cut their edges from it.
    public Color32 Pixel(TileType type, int variant, int x, int y)
    {
        int t = (int)type;
        if (t < 0 || t >= _pixels.Length || _pixels[t] == null) t = (int)TileType.Grass;
        variant &= GroundLook.Variants - 1;
        int ox = (variant % AtlasColumns) * Width, oy = (variant / AtlasColumns) * Height;
        return _pixels[t][(oy + y) * Width * AtlasColumns + ox + x];
    }

    /// One of the 16 variants of this terrain.
    public Tile Get(TileType type, int variant)
    {
        int t = (int)type;
        if (t < 0 || t >= _byType.Length || _byType[t] == null) t = (int)TileType.Grass;
        return _byType[t][variant & (GroundLook.Variants - 1)];
    }

    /// Draw every terrain's variants, lighter by 1 / `averageTint`.
    public static GroundTiles Build(float averageTint)
    {
        var types  = (TileType[])System.Enum.GetValues(typeof(TileType));
        int count  = 0;
        foreach (var t in types) count = Mathf.Max(count, (int)t + 1);
        var byType = new Tile[count][];
        var pixels = new Color32[count][];
        foreach (var t in types) byType[(int)t] = BuildTerrain(t, 1f / Mathf.Max(0.01f, averageTint), out pixels[(int)t]);

        var white = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        var px = new Color32[Width * Height];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            px[y * Width + x] = InDiamond(x, y) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        white.SetPixels32(px);
        white.Apply();
        return new GroundTiles(byType, pixels, MakeTile(white, new Rect(0, 0, Width, Height)));
    }

    // ── Drawing ─────────────────────────────────────────────────────────────

    /// Is this pixel inside the diamond? Rows are 4, 8, … 64, 64, … 8, 4 pixels
    /// wide, so neighbouring diamonds fit together with no gaps or overlaps.
    public static bool InDiamond(int px, int py)
    {
        int r    = py < Height / 2 ? Height / 2 - 1 - py : py - Height / 2;   // rows from the middle
        int half = Width / 2 - 2 * r;
        return px >= Width / 2 - half && px < Width / 2 + half;
    }

    static Tile[] BuildTerrain(TileType type, float lighten, out Color32[] atlasPixels)
    {
        const int cols = AtlasColumns;
        var tex = new Texture2D(Width * cols, Height * cols, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        var pixels = new Color32[tex.width * tex.height];
        var tiles  = new Tile[GroundLook.Variants];
        Color baseColour = BaseColour(type) * lighten;
        baseColour.a = 1f;

        for (int v = 0; v < GroundLook.Variants; v++)
        {
            int ox = (v % cols) * Width, oy = (v / cols) * Height;
            var rng = new System.Random((int)type * 7919 + v * 104729 + 17);
            var cell = new Color[Width * Height];
            for (int i = 0; i < cell.Length; i++) cell[i] = baseColour;
            Paint(type, cell, rng, baseColour);

            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                Color c = InDiamond(x, y) ? cell[y * Width + x] : Color.clear;
                pixels[(oy + y) * tex.width + ox + x] = c;
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        atlasPixels = pixels;

        for (int v = 0; v < GroundLook.Variants; v++)
        {
            int ox = (v % cols) * Width, oy = (v / cols) * Height;
            tiles[v] = MakeTile(tex, new Rect(ox, oy, Width, Height));
        }
        return tiles;
    }

    internal static Tile MakeTile(Texture2D tex, Rect rect)
    {
        var tile = ScriptableObject.CreateInstance<Tile>();
        // FullRect: a plain quad. The default (Tight) mesh follows the diamond's
        // outline and shaves its stair-stepped edges, which leaves hairline gaps
        // between tiles that show as stripes across the map.
        tile.sprite       = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), Width, 0, SpriteMeshType.FullRect);   // 64 px = 1 unit
        tile.colliderType = Tile.ColliderType.None;
        tile.flags        = TileFlags.None;   // allow a colour per cell
        return tile;
    }

    static Color BaseColour(TileType type)
    {
        switch (type)
        {
            case TileType.DeepWater:    return new Color(0.12f, 0.22f, 0.48f);
            case TileType.ShallowWater: return new Color(0.28f, 0.48f, 0.76f);
            case TileType.Sand:         return new Color(0.86f, 0.80f, 0.58f);
            case TileType.Grass:        return new Color(0.40f, 0.64f, 0.28f);
            case TileType.Forest:       return new Color(0.24f, 0.42f, 0.18f);   // forest floor
            case TileType.Mountain:     return new Color(0.54f, 0.51f, 0.47f);
            case TileType.Snow:         return new Color(0.92f, 0.94f, 0.98f);
            case TileType.Swamp:        return new Color(0.32f, 0.40f, 0.24f);
            case TileType.Desert:       return new Color(0.90f, 0.75f, 0.45f);
            case TileType.Farmland:     return new Color(0.52f, 0.37f, 0.20f);
            default:                    return Color.magenta;
        }
    }

    // Texture each terrain differently; `rng` differs per variant.
    static void Paint(TileType type, Color[] cell, System.Random rng, Color b)
    {
        switch (type)
        {
            case TileType.DeepWater:
            case TileType.ShallowWater:
                Strokes(cell, rng, Shade(b, 1.18f), 8 + rng.Next(6), 4, 8);   // short wave crests
                Speckle(cell, rng, b, 0.04f, 0.25f);
                break;
            case TileType.Sand:
            case TileType.Desert:
                Speckle(cell, rng, b, 0.08f, 0.35f);
                if (type == TileType.Desert) Strokes(cell, rng, Shade(b, 0.9f), 5 + rng.Next(4), 8, 14);   // ripples
                break;
            case TileType.Grass:
                Speckle(cell, rng, b, 0.10f, 0.30f);
                Tufts(cell, rng, Shade(b, 0.78f), Shade(b, 1.15f), 22 + rng.Next(18));
                break;
            case TileType.Forest:
                Speckle(cell, rng, b, 0.14f, 0.45f);
                Tufts(cell, rng, Shade(b, 0.7f), Shade(b, 0.9f), 26 + rng.Next(14));   // needles and leaves
                break;
            case TileType.Mountain:
                Blotches(cell, rng, b, 6 + rng.Next(5));
                Strokes(cell, rng, Shade(b, 0.7f), 2 + rng.Next(3), 6, 12);   // cracks
                Speckle(cell, rng, b, 0.06f, 0.30f);
                break;
            case TileType.Snow:
                Speckle(cell, rng, new Color(b.r * 0.97f, b.g * 0.98f, b.b), 0.04f, 0.25f);
                break;
            case TileType.Swamp:
                Speckle(cell, rng, b, 0.10f, 0.35f);
                Puddles(cell, rng, Shade(new Color(0.26f, 0.34f, 0.38f), 0.85f), 2 + rng.Next(3));
                Tufts(cell, rng, Shade(b, 0.75f), Shade(b, 1.2f), 12 + rng.Next(10));   // reeds
                break;
            case TileType.Farmland:
                Furrows(cell, rng, Shade(b, 0.78f));
                Speckle(cell, rng, b, 0.06f, 0.25f);
                break;
        }
    }

    static Color Shade(Color c, float f) { return new Color(c.r * f, c.g * f, c.b * f, 1f); }

    // Random pixels a little lighter or darker than the base.
    static void Speckle(Color[] cell, System.Random rng, Color b, float amount, float share)
    {
        for (int i = 0; i < cell.Length; i++)
        {
            if (rng.NextDouble() >= share) continue;
            float f = 1f + ((float)rng.NextDouble() * 2f - 1f) * amount;
            cell[i] = new Color(cell[i].r * f, cell[i].g * f, cell[i].b * f, 1f);
        }
    }

    // Short lines along the tile's x axis (2 across, 1 up on screen).
    static void Strokes(Color[] cell, System.Random rng, Color c, int count, int minLen, int maxLen)
    {
        for (int n = 0; n < count; n++)
        {
            int x = rng.Next(6, Width - 6), y = rng.Next(4, Height - 4), len = rng.Next(minLen, maxLen + 1);
            for (int i = 0; i < len; i++) Put(cell, x + i, y, c);
        }
    }

    // Two-pixel blades: dark below, light tip.
    static void Tufts(Color[] cell, System.Random rng, Color dark, Color light, int count)
    {
        for (int n = 0; n < count; n++)
        {
            int x = rng.Next(2, Width - 2), y = rng.Next(1, Height - 2);
            Put(cell, x, y, dark);
            Put(cell, x, y + 1, light);
        }
    }

    // Soft lighter and darker rock patches.
    static void Blotches(Color[] cell, System.Random rng, Color b, int count)
    {
        for (int n = 0; n < count; n++)
        {
            int cx = rng.Next(8, Width - 8), cy = rng.Next(5, Height - 5), r = rng.Next(3, 8);
            float f = rng.NextDouble() < 0.5 ? 0.88f : 1.1f;
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - 2 * r; x <= cx + 2 * r; x++)
            {
                float dx = (x - cx) / (2f * r), dy = (y - cy) / (float)r;
                if (dx * dx + dy * dy <= 1f) Put(cell, x, y, Shade(b, f));
            }
        }
    }

    // Small flat ellipses of dark water.
    static void Puddles(Color[] cell, System.Random rng, Color c, int count)
    {
        for (int n = 0; n < count; n++)
        {
            int cx = rng.Next(16, Width - 16), cy = rng.Next(8, Height - 8), r = rng.Next(2, 5);
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - 2 * r - 1; x <= cx + 2 * r + 1; x++)
            {
                float dx = (x - cx) / (2f * r + 1f), dy = (y - cy) / (float)r;
                if (dx * dx + dy * dy <= 1f) Put(cell, x, y, c);
            }
        }
    }

    // Furrows along the tile's x axis, 8 pixels apart; the same phase on every
    // variant so neighbouring fields line up (a neighbour is 32 px across).
    static void Furrows(Color[] cell, System.Random rng, Color c)
    {
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            if (((x / 2 - y) % 8 + 8) % 8 == 0 && rng.NextDouble() < 0.9) Put(cell, x, y, c);
    }

    static void Put(Color[] cell, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        cell[y * Width + x] = c;
    }
}
