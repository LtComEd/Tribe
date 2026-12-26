using System;
using System.Collections.Generic;

/// <summary>
/// Moves a point along a tile path in world units (1 tile = 1 unit, tile
/// centres at +0.5). Pure maths — the Unity layer copies X/Y to a Transform.
///
/// PrevX/PrevY hold the position before the last Advance, so a renderer can
/// smooth movement between simulation ticks.
/// </summary>
public class PathFollower
{
    // Within this distance of a tile centre counts as "arrived".
    public const float ArriveEpsilon = 0.02f;

    public float X { get; private set; }
    public float Y { get; private set; }
    public float PrevX { get; private set; }
    public float PrevY { get; private set; }
    public bool  IsMoving   { get; private set; }
    public bool  FacingLeft { get; private set; }

    /// Raised when the direction of travel flips. true = facing left.
    public event Action<bool> FacingChanged;

    private List<GridPos> _path = new List<GridPos>();
    private int   _index;
    private float _targetX, _targetY;

    public PathFollower(GridPos startTile)
    {
        X = PrevX = CenterOf(startTile.x);
        Y = PrevY = CenterOf(startTile.y);
    }

    public GridPos Tile { get { return GridPos.FromWorld(X, Y); } }

    /// Put the walker at a world position (carried along by someone); the
    /// previous position stays, so views interpolate smoothly.
    public void SetPosition(float x, float y)
    {
        _path.Clear();
        IsMoving = false;
        UpdateFacing(x - X);
        X = x;
        Y = y;
    }

    /// Steps of the path still ahead (0 when not moving).
    public int StepsLeft { get { return IsMoving ? Math.Max(0, _path.Count - _index) : 0; } }

    public static float CenterOf(int tileCoord) { return tileCoord + 0.5f; }

    public void SetPath(List<GridPos> path)
    {
        _path    = path ?? new List<GridPos>();
        _index   = 0;
        IsMoving = _path.Count > 0;
        if (IsMoving) SetTarget(_path[0]);
    }

    public void Stop()
    {
        _path.Clear();
        IsMoving = false;
    }

    /// Move up to `distance` world units toward the current waypoint.
    /// IsMoving turns false when the last waypoint is reached.
    public void Advance(float distance)
    {
        PrevX = X;
        PrevY = Y;
        if (!IsMoving) return;

        float dx = _targetX - X, dy = _targetY - Y;
        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
        if (dist <= distance) { X = _targetX; Y = _targetY; }
        else if (dist > 0f)   { X += dx / dist * distance; Y += dy / dist * distance; }

        UpdateFacing(_targetX - X);

        float rx = _targetX - X, ry = _targetY - Y;
        if (Math.Sqrt(rx * rx + ry * ry) >= ArriveEpsilon) return;

        X = _targetX;
        Y = _targetY;
        _index++;

        if (_index < _path.Count) SetTarget(_path[_index]);
        else                      IsMoving = false;
    }

    void SetTarget(GridPos tile)
    {
        _targetX = CenterOf(tile.x);
        _targetY = CenterOf(tile.y);
        UpdateFacing(_targetX - X);
    }

    void UpdateFacing(float dx)
    {
        if (Math.Abs(dx) <= 0.01f) return;
        bool left = dx < 0;
        if (left == FacingLeft) return;
        FacingLeft = left;
        if (FacingChanged != null) FacingChanged(left);
    }

    // ── Persistence ──────────────────────────────────────────────────────────

    public PathFollowerSnapshot Capture()
    {
        return new PathFollowerSnapshot
        {
            x = X, y = Y, prevX = PrevX, prevY = PrevY,
            isMoving = IsMoving, facingLeft = FacingLeft,
            path = _path.ToArray(), index = _index,
            targetX = _targetX, targetY = _targetY
        };
    }

    public void Restore(PathFollowerSnapshot s)
    {
        X = s.x; Y = s.y; PrevX = s.prevX; PrevY = s.prevY;
        IsMoving   = s.isMoving;
        FacingLeft = s.facingLeft;
        _path      = new List<GridPos>(s.path ?? new GridPos[0]);
        _index     = s.index;
        _targetX   = s.targetX;
        _targetY   = s.targetY;
    }
}
