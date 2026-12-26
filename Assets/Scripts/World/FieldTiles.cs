using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Pictures of a wheat field tile, by stage (BuildingLook.FieldStage), each
/// in Variants versions chosen by the tile's position: tilled soil in
/// furrows, seeds on the ridges, sprouts, tall green wheat and ripe golden
/// wheat. Drawn as ground diamonds (the stalks rise up to the top of the
/// picture) on the building layer by WorldRenderer.
/// </summary>
public static class FieldTiles
{
    public const int Stages   = 5;   // FieldStage: Bare, Seeded, Sprouts, Growing, Ripe
    public const int Variants = 4;
    const int W = GroundTiles.Width, H = GroundTiles.Height;
    const int Furrows = 4;          // ridges across a tile

    static readonly Color Trough = new Color(0.31f, 0.21f, 0.13f);
    static readonly Color Ridge  = new Color(0.50f, 0.35f, 0.21f);

    /// All pictures, index stage × Variants + variant.
    public static Tile[] Build()
    {
        int cols = Variants, rows = Stages;
        var tex = new Texture2D(W * cols, H * rows, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        var pixels = new Color32[tex.width * tex.height];
        for (int s = 0; s < Stages; s++)
            for (int v = 0; v < Variants; v++)
            {
                var cell = Paint((FieldStage)s, v);
                int ox = v * W, oy = s * H;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        pixels[(oy + y) * tex.width + ox + x] = cell[y * W + x];
            }
        tex.SetPixels32(pixels);
        tex.Apply();

        var tiles = new Tile[Stages * Variants];
        for (int s = 0; s < Stages; s++)
            for (int v = 0; v < Variants; v++)
                tiles[s * Variants + v] = GroundTiles.MakeTile(tex, new Rect(v * W, s * H, W, H));
        return tiles;
    }

    public static int Index(FieldStage stage, int variant) { return (int)stage * Variants + (variant & (Variants - 1)); }

    /// The pixels of one picture (row 0 at the bottom), also for previews outside Unity.
    public static Color32[] Paint(FieldStage stage, int variant)
    {
        var rng = new System.Random(3301 + variant * 7919 + (int)stage * 104729);
        var px  = new Color32[W * H];

        // Tilled soil: furrows running along the tile's x axis.
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (!GroundTiles.InDiamond(x, y)) { px[y * W + x] = new Color32(0, 0, 0, 0); continue; }
                float gx, gy;
                ToTile(x, y, out gx, out gy);
                float f = Frac(gy * Furrows);
                float ridge = Mathf.Clamp01(1f - Mathf.Abs(f - 0.4f) * 3f);   // 1 on the ridge, 0 in the trough
                var c = Color.Lerp(Trough, Ridge, ridge);
                c *= 0.94f + (float)rng.NextDouble() * 0.12f;
                if (stage != FieldStage.Bare && stage != FieldStage.Seeded) c *= 0.9f;   // shaded by the crop
                c.a = 1f;
                px[y * W + x] = c;
            }

        switch (stage)
        {
            case FieldStage.Seeded:
                foreach (var p in AlongRidges(rng, 0.045f, 0.4f))
                    Put(px, p.x, p.y, new Color(0.86f, 0.78f, 0.52f) * Shade(rng));
                break;
            case FieldStage.Sprouts:
                foreach (var p in AlongRidges(rng, 0.07f, 0.55f))
                    Stalk(px, p.x, p.y, 1 + rng.Next(2), new Color(0.42f, 0.70f, 0.24f), new Color(0.55f, 0.82f, 0.32f), rng, false);
                break;
            case FieldStage.Growing:
                foreach (var p in AlongRidges(rng, 0.034f, 0.95f))
                    Stalk(px, p.x, p.y, 4 + rng.Next(3), new Color(0.30f, 0.55f, 0.18f), new Color(0.46f, 0.72f, 0.26f), rng, false);
                break;
            case FieldStage.Ripe:
                foreach (var p in AlongRidges(rng, 0.03f, 0.97f))
                    Stalk(px, p.x, p.y, 6 + rng.Next(3), new Color(0.74f, 0.58f, 0.22f), new Color(0.90f, 0.76f, 0.34f), rng, true);
                break;
        }
        return px;
    }

    // Pixel (row 0 at the bottom) → position in the tile, 0..1 along its x and y axes.
    static void ToTile(int x, int y, out float gx, out float gy)
    {
        float sx = (x + 0.5f - W * 0.5f) / (W * 0.5f);   // -1..1
        float sy = (y + 0.5f - H * 0.5f) / (H * 0.5f);
        gx = (sx + sy) * 0.5f + 0.5f;
        gy = (sy - sx) * 0.5f + 0.5f;
    }

    static void FromTile(float gx, float gy, out int x, out int y)
    {
        float sx = gx - gy, sy = gx + gy - 1f;
        x = Mathf.RoundToInt(sx * W * 0.5f + W * 0.5f - 0.5f);
        y = Mathf.RoundToInt(sy * H * 0.5f + H * 0.5f - 0.5f);
    }

    // Plant spots along each ridge, every `step` of the tile, back rows first
    // (so the front ones are drawn over them); `chance` of each spot used.
    static System.Collections.Generic.IEnumerable<Vector2Int> AlongRidges(System.Random rng, float step, float chance)
    {
        var spots = new System.Collections.Generic.List<Vector2Int>();
        for (int r = 0; r < Furrows; r++)
        {
            float gy = (r + 0.4f) / Furrows;
            for (float gx = step * 0.5f; gx < 1f; gx += step)
            {
                if (rng.NextDouble() > chance) continue;
                float jx = gx + (float)(rng.NextDouble() - 0.5) * step * 0.6f;
                float jy = gy + (float)(rng.NextDouble() - 0.5) * 0.04f;
                int x, y;
                FromTile(jx, jy, out x, out y);
                if (GroundTiles.InDiamond(x, y)) spots.Add(new Vector2Int(x, y));
            }
        }
        spots.Sort((a, b) => b.y.CompareTo(a.y));   // back (higher on screen) first
        return spots;
    }

    // A stalk `height` pixels up from (x, y), darker at the foot; ripe wheat
    // gets a heavier, darker ear on top.
    static void Stalk(Color32[] px, int x, int y, int height, Color foot, Color tip, System.Random rng, bool ear)
    {
        float lean = (float)(rng.NextDouble() - 0.5) * 0.6f;
        for (int i = 0; i <= height; i++)
        {
            int sx = x + Mathf.RoundToInt(lean * i);
            var c = Color.Lerp(foot, tip, height > 0 ? (float)i / height : 1f);
            Put(px, sx, y + i, c);
        }
        if (ear)
        {
            int ex = x + Mathf.RoundToInt(lean * height);
            var e = new Color(0.68f, 0.50f, 0.18f);
            Put(px, ex, y + height + 1, e);
            Put(px, ex + (lean >= 0 ? 1 : -1), y + height, e * 1.1f);
        }
    }

    static void Put(Color32[] px, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        c.a = 1f;
        px[y * W + x] = c;
    }

    static float Shade(System.Random rng) { return 0.9f + (float)rng.NextDouble() * 0.2f; }

    static float Frac(float v) { return v - Mathf.Floor(v); }
}
