using System;

/// <summary>
/// Integer tile coordinate. Core's replacement for UnityEngine.Vector2Int.
/// Field names (x, y) match Vector2Int so code reads the same; the Unity
/// layer converts with ToVector2Int() / ToGridPos().
/// </summary>
[Serializable]
public struct GridPos : IEquatable<GridPos>
{
    public int x;
    public int y;

    public GridPos(int x, int y) { this.x = x; this.y = y; }

    public static readonly GridPos Zero  = new GridPos(0, 0);
    public static readonly GridPos Up    = new GridPos(0, 1);
    public static readonly GridPos Down  = new GridPos(0, -1);
    public static readonly GridPos Left  = new GridPos(-1, 0);
    public static readonly GridPos Right = new GridPos(1, 0);

    /// The four tiles beside p (east, west, north, south), as people walk.
    public static System.Collections.Generic.IEnumerable<GridPos> Neighbours4(GridPos p)
    {
        yield return new GridPos(p.x + 1, p.y);
        yield return new GridPos(p.x - 1, p.y);
        yield return new GridPos(p.x, p.y + 1);
        yield return new GridPos(p.x, p.y - 1);
    }

    /// Tile containing a world-space point (1 tile = 1 unit, origin at tile corner).
    public static GridPos FromWorld(float worldX, float worldY)
    {
        return new GridPos((int)Math.Floor(worldX), (int)Math.Floor(worldY));
    }

    public static float Distance(GridPos a, GridPos b)
    {
        int dx = a.x - b.x, dy = a.y - b.y;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    public static int Manhattan(GridPos a, GridPos b) { return Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y); }
    public static int Chebyshev(GridPos a, GridPos b) { return Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y)); }

    public static GridPos operator +(GridPos a, GridPos b) { return new GridPos(a.x + b.x, a.y + b.y); }
    public static GridPos operator -(GridPos a, GridPos b) { return new GridPos(a.x - b.x, a.y - b.y); }
    public static bool operator ==(GridPos a, GridPos b) { return a.x == b.x && a.y == b.y; }
    public static bool operator !=(GridPos a, GridPos b) { return !(a == b); }

    public bool Equals(GridPos other) { return x == other.x && y == other.y; }
    public override bool Equals(object obj) { return obj is GridPos && Equals((GridPos)obj); }
    public override int GetHashCode() { unchecked { return (x * 73856093) ^ (y * 19349663); } }
    public override string ToString() { return "(" + x + ", " + y + ")"; }
}
