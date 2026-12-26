using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Pictures of a finished road tile: grey cobbles laid in courses with dark
/// joints, 16 variants (stone colours, wear, a few missing stones) chosen by
/// the tile's position, so a long road doesn't repeat. Drawn as a ground
/// diamond like GroundTiles, onto WorldRenderer's road layer.
/// </summary>
public static class RoadTiles
{
    public const int Variants = 16;
    const int W = GroundTiles.Width, H = GroundTiles.Height;

    public static Tile[] Build()
    {
        const int cols = 4;
        var tex = new Texture2D(W * cols, H * cols, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        var pixels = new Color32[tex.width * tex.height];
        for (int v = 0; v < Variants; v++)
        {
            int ox = (v % cols) * W, oy = (v / cols) * H;
            var cell = Paint(v);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                pixels[(oy + y) * tex.width + ox + x] = cell[y * W + x];
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        var tiles = new Tile[Variants];
        for (int v = 0; v < Variants; v++)
            tiles[v] = GroundTiles.MakeTile(tex, new Rect((v % cols) * W, (v / cols) * H, W, H));
        return tiles;
    }

    /// The pixels of one variant (also used by the previews outside Unity).
    public static Color32[] Paint(int variant)
    {
        var rng    = new System.Random(7177 + variant * 92821);
        var px     = new Color32[W * H];
        var joint  = new Color(0.34f, 0.32f, 0.29f);
        var stone  = new Color(0.66f, 0.63f, 0.58f);
        int shift  = rng.Next(8);

        // Stones in courses 4 px high and 8 px long, every other course offset
        // by half a stone; each stone gets its own shade.
        var shade = new float[(W / 8 + 2) * (H / 4 + 1)];
        for (int i = 0; i < shade.Length; i++)
        {
            shade[i] = 0.86f + (float)rng.NextDouble() * 0.26f;
            if (rng.NextDouble() < 0.04) shade[i] = 0f;   // a missing stone: bare earth
        }
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            if (!GroundTiles.InDiamond(x, y)) { px[y * W + x] = new Color32(0, 0, 0, 0); continue; }
            int row = y / 4;
            int sx  = x + shift + (row % 2 == 1 ? 4 : 0);
            bool isJoint = y % 4 == 0 || sx % 8 == 0;
            Color c;
            if (isJoint) c = joint;
            else
            {
                float s = shade[row * (W / 8 + 2) + sx / 8];
                c = s <= 0f ? new Color(0.45f, 0.36f, 0.25f) : stone * s;
                if (y % 4 == 3) c *= 0.92f;                          // the lower edge of a stone in shade
                if (rng.NextDouble() < 0.05) c *= 0.88f;             // wear
            }
            if (!GroundTiles.InDiamond(x - 2, y) || !GroundTiles.InDiamond(x + 2, y)) c *= 0.85f;   // kerb
            c.a = 1f;
            px[y * W + x] = c;
        }
        return px;
    }
}
