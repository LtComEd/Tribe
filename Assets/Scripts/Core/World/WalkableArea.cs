using System.Collections.Generic;

/// <summary>
/// The land people can walk to from a tile: a flood fill over passable tiles
/// adults may enter, 4 neighbours (as people walk), inside a rectangle of
/// the map. The start tile always counts. Used for the planner's reach (the
/// whole map, from the camp) and for start sites (one square).
/// </summary>
public static class WalkableArea
{
    /// Reached tiles of the rectangle (x0, y0, w, h), indexed (x − x0) + (y − y0) × w.
    public static bool[] Fill(WorldGrid grid, GridPos start, int x0, int y0, int w, int h, out int reached)
    {
        var seen = new bool[w * h];
        reached = 0;
        if (!Inside(start, x0, y0, w, h) || grid.GetTile(start) == null) return seen;
        var queue = new Queue<GridPos>();
        seen[(start.x - x0) + (start.y - y0) * w] = true;
        reached = 1;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var n in GridPos.Neighbours4(p))
            {
                if (!Inside(n, x0, y0, w, h)) continue;
                int i = (n.x - x0) + (n.y - y0) * w;
                if (seen[i]) continue;
                var t = grid.GetTile(n);
                if (t == null || !Walkable(t)) continue;
                seen[i] = true;
                reached++;
                queue.Enqueue(n);
            }
        }
        return seen;
    }

    /// The whole map, indexed x + y × width.
    public static bool[] Fill(WorldGrid grid, GridPos start)
    {
        int reached;
        return Fill(grid, start, 0, 0, grid.Width, grid.Height, out reached);
    }

    /// A tile an adult may walk on.
    public static bool Walkable(TileData t) { return t.IsPassable && t.MayEnter(false); }

    static bool Inside(GridPos p, int x0, int y0, int w, int h)
    {
        return p.x >= x0 && p.y >= y0 && p.x < x0 + w && p.y < y0 + h;
    }
}
