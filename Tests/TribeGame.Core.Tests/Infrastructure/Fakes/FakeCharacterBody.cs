using System;
using System.Collections.Generic;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// ICharacterBody that records what it is asked to do instead of pathfinding.
    /// Use it to test a Brain or a behaviour in isolation.
    ///
    ///   body.MoveSucceeds = false;        // every MoveTo fails (no path)
    ///   body.ArriveImmediately = true;    // MoveTo teleports to the target
    ///   body.CompletePendingMove();       // or arrive later, on demand
    /// </summary>
    public class FakeCharacterBody : ICharacterBody
    {
        public GridPos TilePosition { get; set; }
        public float   WorldX { get { return TilePosition.x + 0.5f; } }
        public float   WorldY { get { return TilePosition.y + 0.5f; } }
        public float   PrevWorldX { get { return WorldX; } }
        public float   PrevWorldY { get { return WorldY; } }

        public bool IsMoving { get; set; }
        public bool IsBusy   { get { return IsMoving || ActivityLocks > 0; } }

        public float SpeedFactor { get; set; } = 1f;

        public int PlaceCalls { get; private set; }

        /// Being carried: jump to the tile under that world position.
        public void PlaceAt(float worldX, float worldY)
        {
            PlaceCalls++;
            IsMoving = false;
            TilePosition = new GridPos((int)System.Math.Floor(worldX), (int)System.Math.Floor(worldY));
        }

        /// Straight-line tiles to the last requested destination while moving.
        public int PathTilesLeft
        {
            get
            {
                if (!IsMoving || MoveRequests.Count == 0) return 0;
                return (int)System.Math.Ceiling(GridPos.Distance(TilePosition, MoveRequests[MoveRequests.Count - 1]));
            }
        }
        public int  ActivityLocks { get; private set; }

        public bool MoveSucceeds      = true;
        public bool ArriveImmediately = false;

        public readonly List<GridPos> MoveRequests = new List<GridPos>();
        public int   StopCalls  { get; private set; }
        public float TickedHours { get; private set; }

        private GridPos _pendingDestination;

        public event Action<bool> FacingChanged;
        public bool FacingLeft { get; set; }

        public FakeCharacterBody(GridPos start = default(GridPos)) { TilePosition = start; }

        public bool MoveTo(GridPos destination)
        {
            MoveRequests.Add(destination);
            if (!MoveSucceeds) return false;

            if (ArriveImmediately || destination == TilePosition)
            {
                TilePosition = destination;
                IsMoving = false;
                return true;
            }

            IsMoving = true;
            _pendingDestination = destination;
            return true;
        }

        /// Finish the current move: teleport to its destination and stop.
        /// The brain completes its task on its next Update.
        public void CompletePendingMove()
        {
            if (!IsMoving) return;
            IsMoving = false;
            TilePosition = _pendingDestination;
        }

        public void StopMoving()    { StopCalls++; IsMoving = false; }
        public void BeginActivity() { ActivityLocks++; }
        public void EndActivity()   { ActivityLocks = Math.Max(0, ActivityLocks - 1); }
        public void Tick(float deltaGameHours) { TickedHours += deltaGameHours; }

        public void RaiseFacingChanged(bool left) { if (FacingChanged != null) FacingChanged(left); }

        public BodySnapshot Capture()
        {
            var f = new PathFollowerSnapshot
            {
                x = WorldX, y = WorldY, prevX = WorldX, prevY = WorldY, isMoving = IsMoving,
                path = new GridPos[0], targetX = _pendingDestination.x + 0.5f, targetY = _pendingDestination.y + 0.5f
            };
            return new BodySnapshot { follower = f, activityLocks = ActivityLocks };
        }

        public void Restore(BodySnapshot s)
        {
            TilePosition  = GridPos.FromWorld(s.follower.x, s.follower.y);
            IsMoving      = s.follower.isMoving;
            ActivityLocks = s.activityLocks;
        }
    }
}
