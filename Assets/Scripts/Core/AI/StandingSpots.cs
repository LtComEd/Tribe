using System.Collections.Generic;

/// <summary>
/// People may walk through each other, but no two stand still on the same
/// tile (someone carried shares their carrier's tile), except inside a
/// finished indoors building (buildings.json "indoors": homes, the butchery,
/// the grain store...), where any number may share a tile. A tile is taken for a
/// creature if another living, uncarried member stands on it, or is walking
/// there to do something (the target of its current step).
///
/// BrainAgent.StartTask asks here before every walk and moves the target to a
/// free tile: for a building, the free tile of its footprint nearest the
/// walker (or right next to it when all are taken); otherwise the nearest
/// free tile around the target. Holds no state: it reads the tribe.
/// </summary>
public class StandingSpots
{
    private readonly SimulationContext _ctx;

    public StandingSpots(SimulationContext ctx) { _ctx = ctx; }

    /// Is this tile taken for `who` (by anyone else)?
    public bool IsTaken(GridPos p, int who)
    {
        if (IsIndoors(p)) return false;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!Counts(c, who)) continue;
            if (!c.Body.IsMoving && c.Body.TilePosition == p) return true;
            var step = c.Brain != null ? c.Brain.CurrentTask : null;
            if (step != null && step.target == p) return true;
        }
        return false;
    }

    /// All tiles taken for `who`: for searches that test many tiles.
    public HashSet<GridPos> Taken(int who)
    {
        var set = new HashSet<GridPos>();
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!Counts(c, who)) continue;
            if (!c.Body.IsMoving) set.Add(c.Body.TilePosition);
            var step = c.Brain != null ? c.Brain.CurrentTask : null;
            if (step != null) set.Add(step.target);
        }
        set.RemoveWhere(IsIndoors);
        return set;
    }

    /// Inside a finished building people go into: tiles there are shared.
    public bool IsIndoors(GridPos p)
    {
        var b = _ctx.Grid.GetBuildingAt(p);
        return b != null && b.isConstructed && _ctx.Construction.Catalog.Get(b.buildingType).indoors;
    }

    static bool Counts(Character c, int who)
    {
        return c.Sheet.id != who && c.IsAlive && !c.Sheet.IsCarried;
    }

    /// The free tile of the building nearest `from` (inside its footprint), else
    /// the nearest free tile right around it, else its own bottom-left tile.
    public GridPos SpotAt(BuildingData b, GridPos from, int who)
    {
        var taken = Taken(who);
        GridPos best = b.position;
        float bestD = float.MaxValue;
        foreach (var p in b.Footprint)
        {
            if (taken.Contains(p) || !Passable(p)) continue;
            float d = GridPos.Distance(from, p);
            if (d < bestD) { best = p; bestD = d; }
        }
        if (bestD < float.MaxValue) return best;

        for (int ring = 1; ring <= _ctx.Config.Individuals.tasks.standingSearchRadius; ring++)
        {
            for (int x = b.position.x - ring; x < b.position.x + b.width + ring; x++)
                for (int y = b.position.y - ring; y < b.position.y + b.height + ring; y++)
                {
                    var p = new GridPos(x, y);
                    if (b.DistanceTo(p) != ring || taken.Contains(p) || !Passable(p)) continue;
                    float d = GridPos.Distance(from, p);
                    if (d < bestD) { best = p; bestD = d; }
                }
            if (bestD < float.MaxValue) return best;
        }
        return b.position;
    }

    /// `target` if it is free for `who` and a place to stop (not water), else
    /// the nearest such tile around it (ties: nearest `from`), else `target`.
    public GridPos SpotNear(GridPos target, GridPos from, int who)
    {
        var taken = Taken(who);
        if (!taken.Contains(target) && Passable(target)) return target;
        for (int ring = 1; ring <= _ctx.Config.Individuals.tasks.standingSearchRadius; ring++)
        {
            GridPos best = target;
            float bestD = float.MaxValue;
            for (int dx = -ring; dx <= ring; dx++)
                for (int dy = -ring; dy <= ring; dy++)
                {
                    if (System.Math.Abs(dx) != ring && System.Math.Abs(dy) != ring) continue;
                    var p = new GridPos(target.x + dx, target.y + dy);
                    if (taken.Contains(p) || !Passable(p)) continue;
                    float d = GridPos.Distance(from, p);
                    if (d < bestD) { best = p; bestD = d; }
                }
            if (bestD < float.MaxValue) return best;
        }
        return target;
    }

    bool Passable(GridPos p)
    {
        var t = _ctx.Grid.GetTile(p);
        return t != null && t.IsStandable;
    }
}
