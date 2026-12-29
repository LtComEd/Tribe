using System;
using System.Collections.Generic;

/// <summary>
/// Standard body: A* pathfinding plus a PathFollower. Walking speed is in game
/// time: species.body.tilesPerHourPerSpeed × MovementSpeed tiles per game hour,
/// so it is the same at every simulation speed.
/// </summary>
public class CharacterBody : ICharacterBody
{
    public PathFollower Follower { get; private set; }

    private readonly CharacterSheet _sheet;
    private readonly Pathfinder _pathfinder;
    private int _activityLocks;

    public CharacterBody(CharacterSheet sheet, Pathfinder pathfinder, GridPos startTile)
    {
        SpeedFactor = 1f;
        _sheet      = sheet;
        _pathfinder = pathfinder;
        Follower    = new PathFollower(startTile);
    }

    public GridPos TilePosition { get { return Follower.Tile; } }
    public float   WorldX       { get { return Follower.X; } }
    public float   WorldY       { get { return Follower.Y; } }
    public float   PrevWorldX   { get { return Follower.PrevX; } }
    public float   PrevWorldY   { get { return Follower.PrevY; } }
    public bool    IsMoving     { get { return Follower.IsMoving; } }
    public bool    IsBusy       { get { return IsMoving || _activityLocks > 0; } }
    public int     ActivityLocks { get { return _activityLocks; } }

    /// Tiles walked per game hour at the character's current speed.
    public float TilesPerHour { get { return _sheet.TilesPerHour; } }

    public int PathTilesLeft { get { return Follower.StepsLeft; } }

    public float SpeedFactor { get; set; }

    public void PlaceAt(float worldX, float worldY) { Follower.SetPosition(worldX, worldY); }

    public bool FacingLeft { get { return Follower.FacingLeft; } }

    public event Action<bool> FacingChanged
    {
        add    { Follower.FacingChanged += value; }
        remove { Follower.FacingChanged -= value; }
    }

    public bool MoveTo(GridPos destination)
    {
        if (destination == TilePosition)
        {
            Follower.Stop();
            return true;
        }

        List<GridPos> path = _pathfinder.FindPath(TilePosition, destination, child: _sheet.AgeGroup == AgeGroup.Child);
        if (path == null || path.Count == 0) return false;

        Follower.SetPath(path);
        return true;
    }

    public void StopMoving()    { Follower.Stop(); }
    public void BeginActivity() { _activityLocks++; }
    public void EndActivity()   { _activityLocks = Math.Max(0, _activityLocks - 1); }

    public void Tick(float deltaGameHours)
    {
        if (!_sheet.isAlive) return;
        float road = _pathfinder != null ? _pathfinder.SpeedFactorAt(Follower.Tile) : 1f;   // faster on roads
        Follower.Advance(TilesPerHour * SpeedFactor * road * deltaGameHours);
    }

    public BodySnapshot Capture()
    {
        return new BodySnapshot { follower = Follower.Capture(), activityLocks = _activityLocks, speedFactor = SpeedFactor };
    }

    public void Restore(BodySnapshot s)
    {
        Follower.Restore(s.follower);
        _activityLocks = s.activityLocks;
        SpeedFactor    = s.speedFactor;
    }
}
