using System;

/// <summary>
/// The physical side of a character as the Brain sees it: where it is, whether
/// it is busy, and how to send it somewhere. Fake this in Brain tests.
///
/// Movement is fire-and-forget: MoveTo starts walking, and the caller notices
/// arrival when IsMoving turns false at the destination (see BrainTask). No
/// callbacks, so a body's state can be saved at any moment.
/// </summary>
public interface ICharacterBody
{
    GridPos TilePosition { get; }
    float   WorldX { get; }
    float   WorldY { get; }
    /// Position before the last tick, for smoothing between ticks.
    float   PrevWorldX { get; }
    float   PrevWorldY { get; }

    bool IsMoving { get; }
    /// Moving, or doing a non-moving activity such as sleeping.
    bool IsBusy   { get; }

    /// Tiles of the current walk still ahead (0 when standing).
    int PathTilesLeft { get; }

    /// Walking speed multiplier (1 = normal; less when carrying too much).
    float SpeedFactor { get; set; }

    /// Be carried: stand at this world position (no walking).
    void PlaceAt(float worldX, float worldY);

    event Action<bool> FacingChanged;
    bool FacingLeft { get; }

    /// Start walking to a tile (already there counts as arrived at once).
    /// Returns false if there is no path.
    bool MoveTo(GridPos destination);
    void StopMoving();

    /// Mark the start/end of a non-moving activity. Calls must be paired.
    void BeginActivity();
    void EndActivity();

    /// Advance movement by a slice of game time, in game hours.
    void Tick(float deltaGameHours);

    BodySnapshot Capture();
    void Restore(BodySnapshot snapshot);
}
