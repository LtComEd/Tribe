using System;

/// <summary>
/// The isometric projection of the map: the camera looks down at 30°, so a
/// tile is drawn as a diamond twice as wide as it is high (2:1).
///
/// Tile space is the simulation's own: 1 unit = 1 tile, tile (x, y) covers
/// x..x+1 and y..y+1, so its centre is (x + 0.5, y + 0.5). Screen space is
/// Unity world space on the 2D plane. On screen, +x goes up-right and +y goes
/// up-left, so (0, 0) is the bottom corner of the map and (W, H) its top
/// corner.
///
/// It matches a Unity Grid with cell layout Isometric and cell size
/// (1, 0.5, 1): Grid.CellToWorld(cell) is TileToScreen(cell.x, cell.y).
/// View code only; the simulation never needs it.
/// </summary>
public static class IsoMath
{
    /// Half a tile's drawn width and height in screen units.
    public const float HalfWidth  = 0.5f;
    public const float HalfHeight = 0.25f;

    /// Screen position of a point in tile space.
    public static void TileToScreen(float tx, float ty, out float sx, out float sy)
    {
        sx = (tx - ty) * HalfWidth;
        sy = (tx + ty) * HalfHeight;
    }

    /// Tile-space point under a screen position (the inverse of TileToScreen).
    public static void ScreenToTile(float sx, float sy, out float tx, out float ty)
    {
        float a = sx / HalfWidth;    // tx - ty
        float b = sy / HalfHeight;   // tx + ty
        tx = (a + b) * 0.5f;
        ty = (b - a) * 0.5f;
    }

    /// Screen position of a tile's centre.
    public static void TileCentre(int x, int y, out float sx, out float sy)
    {
        TileToScreen(x + 0.5f, y + 0.5f, out sx, out sy);
    }

    /// The tile under a screen position.
    public static GridPos TileAt(float sx, float sy)
    {
        float tx, ty;
        ScreenToTile(sx, sy, out tx, out ty);
        return GridPos.FromWorld(tx, ty);
    }

    /// The tiles a screen rectangle can show, as an inclusive range of tile
    /// coordinates (not clamped to the map). A screen rectangle is a diamond
    /// in tile space, so this is that diamond's bounding box.
    public static void TileBoundsOfScreenRect(float sxMin, float syMin, float sxMax, float syMax,
                                              out int x0, out int y0, out int x1, out int y1)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            float sx = (i & 1) == 0 ? sxMin : sxMax;
            float sy = (i & 2) == 0 ? syMin : syMax;
            float tx, ty;
            ScreenToTile(sx, sy, out tx, out ty);
            minX = Math.Min(minX, tx); maxX = Math.Max(maxX, tx);
            minY = Math.Min(minY, ty); maxY = Math.Max(maxY, ty);
        }
        x0 = (int)Math.Floor(minX); y0 = (int)Math.Floor(minY);
        x1 = (int)Math.Floor(maxX); y1 = (int)Math.Floor(maxY);
    }

    /// Keep a screen point over the map: move it to the nearest point whose
    /// tile-space position lies within 0..width, 0..height.
    public static void ClampToMap(float sx, float sy, int width, int height, out float cx, out float cy)
    {
        float tx, ty;
        ScreenToTile(sx, sy, out tx, out ty);
        tx = Math.Max(0f, Math.Min(width,  tx));
        ty = Math.Max(0f, Math.Min(height, ty));
        TileToScreen(tx, ty, out cx, out cy);
    }
}
