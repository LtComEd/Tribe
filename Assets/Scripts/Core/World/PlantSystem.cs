using System.Collections.Generic;

/// <summary>
/// Once a day: trees and bushes age, grow, die and rot (PlantRules); trees and
/// bushes seed new plants nearby; everything else on the map regrows.
/// Owned by SimulationContext. Holds no state of its own.
/// </summary>
public class PlantSystem
{
    private readonly WorldGrid _grid;
    private readonly IRandom   _rng;
    private readonly PlantsConfig _cfg;

    // Reused each day: new plants are placed after the pass, so they don't grow the day they appear.
    private readonly List<GridPos> _treeSeeds = new List<GridPos>();
    private readonly List<GridPos> _bushSeeds = new List<GridPos>();

    public PlantSystem(WorldGrid grid, IRandom rng, PlantsConfig cfg)
    {
        _grid = grid;
        _rng  = rng;
        _cfg  = cfg;
    }

    public void OnDay()
    {
        _treeSeeds.Clear();
        _bushSeeds.Clear();
        for (int x = 0; x < _grid.Width; x++)
            for (int y = 0; y < _grid.Height; y++)
            {
                var tile = _grid.GetTile(x, y);
                if (tile == null || tile.resources.Count == 0) continue;
                var list = tile.resources;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var n = list[i];
                    if (n.IsTree)
                    {
                        if (PlantRules.SeedsToday(n, _cfg.trees, _rng)) _treeSeeds.Add(new GridPos(x, y));
                        var outcome = PlantRules.TreeDay(n, _cfg.trees, _rng);
                        if (outcome == PlantRules.DayOutcome.Gone) list.RemoveAt(i);
                        else if (outcome == PlantRules.DayOutcome.BecomesSapling) list[i] = PlantRules.NewTree(0f, _cfg.trees);
                    }
                    else if (n.IsBush)
                    {
                        if (PlantRules.SpreadsToday(n, _cfg.bushes, _rng)) _bushSeeds.Add(new GridPos(x, y));
                        PlantRules.BushDay(n, _cfg.bushes);
                    }
                    else if (n.stage == PlantStage.DeadBush)
                    {
                        if (PlantRules.DeadBushDay(n, _cfg.bushes)) list.RemoveAt(i);
                    }
                    else n.Regenerate(1f);
                }
            }

        foreach (var from in _treeSeeds)
        {
            var at = RandomSpotNear(from, _cfg.trees.offspringRadius);
            if (CanGrow(at, ResourceType.Wood, _cfg.trees.parsedGrowsOn))
                _grid.GetTile(at).resources.Add(PlantRules.NewTree(0f, _cfg.trees));
        }
        foreach (var from in _bushSeeds)
        {
            var at = RandomSpotNear(from, _cfg.bushes.spreadRadius);
            if (CanGrow(at, ResourceType.Berries, _cfg.bushes.parsedGrowsOn))
                _grid.GetTile(at).resources.Add(PlantRules.NewBush(0f, _cfg.bushes));
        }
    }

    GridPos RandomSpotNear(GridPos from, int radius)
    {
        int dx = 0, dy = 0;
        while (dx == 0 && dy == 0 && radius > 0)
        {
            dx = _rng.Range(-radius, radius + 1);
            dy = _rng.Range(-radius, radius + 1);
        }
        return new GridPos(from.x + dx, from.y + dy);
    }

    /// A free spot of the right ground: on the map, no building or road, and no plant of the same kind (or stump) there.
    bool CanGrow(GridPos at, ResourceType kind, bool[] growsOn)
    {
        var tile = _grid.GetTile(at);
        if (tile == null || tile.buildingId >= 0 || tile.road || !growsOn[(int)tile.type]) return false;   // nothing grows on roads
        foreach (var r in tile.resources) if (r.resourceType == kind) return false;
        return true;
    }
}
