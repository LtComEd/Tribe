using System;

/// <summary>
/// A summed-area table over the map: the total of a per-tile value over any
/// rectangle in O(1) (StartSiteFinder scores every square of the map with it).
/// </summary>
public class SummedTable
{
    readonly double[,] _sum;

    public SummedTable(WorldGrid grid, Func<TileData, double> value)
    {
        int w = grid.Width, h = grid.Height;
        _sum = new double[w + 1, h + 1];
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                var t = grid.GetTile(x, y);
                double v = t != null ? value(t) : 0.0;
                _sum[x + 1, y + 1] = v + _sum[x, y + 1] + _sum[x + 1, y] - _sum[x, y];
            }
    }

    /// The total over the rectangle (x0, y0, w, h), which must lie on the map.
    public double Sum(int x0, int y0, int w, int h)
    {
        return _sum[x0 + w, y0 + h] - _sum[x0, y0 + h] - _sum[x0 + w, y0] + _sum[x0, y0];
    }
}
