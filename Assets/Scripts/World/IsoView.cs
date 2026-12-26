using UnityEngine;

/// <summary>
/// Unity side of the isometric projection (<see cref="IsoMath"/>): turns
/// tile positions into world positions and back, and sets up the Grid.
/// Everything that draws something at a tile, or reads a click, goes
/// through here.
/// </summary>
public static class IsoView
{
    /// Cell size of the isometric Grid: 1 wide, half as high (camera at 30°).
    public static readonly Vector3 CellSize = new Vector3(1f, 0.5f, 1f);

    /// Make this Grid isometric. Safe to call more than once.
    public static void Configure(Grid grid)
    {
        if (grid == null) return;
        grid.cellLayout  = GridLayout.CellLayout.Isometric;
        grid.cellSize    = CellSize;
        grid.cellSwizzle = GridLayout.CellSwizzle.XYZ;
    }

    /// World position of a point in tile space (tile centres are at x + 0.5).
    public static Vector3 TileToWorld(float tx, float ty, float z = 0f)
    {
        float sx, sy;
        IsoMath.TileToScreen(tx, ty, out sx, out sy);
        return new Vector3(sx, sy, z);
    }

    /// World position of a tile's centre.
    public static Vector3 TileCentre(int x, int y, float z = 0f)
    {
        return TileToWorld(x + 0.5f, y + 0.5f, z);
    }

    /// Tile-space point under a world position.
    public static Vector2 WorldToTile(Vector3 world)
    {
        float tx, ty;
        IsoMath.ScreenToTile(world.x, world.y, out tx, out ty);
        return new Vector2(tx, ty);
    }

    /// The tile under a screen pixel (mouse position), seen through this camera.
    public static GridPos TileUnderScreen(Camera cam, Vector2 screen)
    {
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        return IsoMath.TileAt(world.x, world.y);
    }

    /// The tiles an orthographic camera can see, plus a margin, as a cell
    /// rectangle (not clamped to the map).
    public static RectInt TilesInView(Camera cam, int margin)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        Vector3 c = cam.transform.position;
        int x0, y0, x1, y1;
        IsoMath.TileBoundsOfScreenRect(c.x - halfW, c.y - halfH, c.x + halfW, c.y + halfH,
                                       out x0, out y0, out x1, out y1);
        x0 -= margin; y0 -= margin; x1 += margin; y1 += margin;
        return new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }
}
