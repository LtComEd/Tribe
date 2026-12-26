using System;
using System.Collections.Generic;

/// <summary>
/// Roads, laid by the player a tile at a time. Each tile starts as a Road
/// site (buildings.json: 4 stone and 1 wood, 2 hours): a carpenter brings
/// the materials and lays it like any other site. Once finished the site is
/// gone and the tile is road (TileData.road): walking on it is
/// pathfinding.roadSpeedFactor (1.3) faster and costs that much less to path,
/// small plants are cleared, nothing seeds or grows there, and nothing is
/// built on it.
/// </summary>
public class RoadSystem
{
    private readonly SimulationContext _ctx;

    /// A tile became road or stopped being one (the view redraws it).
    public event Action<GridPos> RoadChanged;

    public RoadSystem(SimulationContext ctx)
    {
        _ctx = ctx;
        _ctx.Construction.BuildingCompleted += OnCompleted;
    }

    /// Lay out road sites on every tile of this rectangle that can take one
    /// (buildable, not already road or planned). Returns how many.
    public int Plan(int x, int y, int width, int height)
    {
        int placed = 0;
        for (int dx = 0; dx < Math.Max(1, width); dx++)
            for (int dy = 0; dy < Math.Max(1, height); dy++)
            {
                var p = new GridPos(x + dx, y + dy);
                var t = _ctx.Grid.GetTile(p);
                if (t == null || t.road || !t.IsBuildable) continue;
                if (_ctx.Construction.PlaceBuilding(BuildingType.Road, p, quiet: true) != null) placed++;
            }
        if (placed > 0)
        {
            _ctx.EventLog.Note(LogCategory.Building, "road.planned", About.Tile(new GridPos(x, y)), placed + " tiles of road planned at " + new GridPos(x, y) + ".");
            _ctx.Labour.OnSitesChanged();
            _ctx.BuildingTasks.Refresh();
        }
        return placed;
    }

    /// Take roads and planned road out of this rectangle (the stone isn't
    /// recovered; a planned tile's delivered materials are left on the ground).
    /// Returns how many tiles changed.
    public int Remove(int x, int y, int width, int height)
    {
        int removed = 0;
        for (int dx = 0; dx < Math.Max(1, width); dx++)
            for (int dy = 0; dy < Math.Max(1, height); dy++)
            {
                var p = new GridPos(x + dx, y + dy);
                var t = _ctx.Grid.GetTile(p);
                if (t == null) continue;
                var b = _ctx.Grid.GetBuildingAt(p);
                if (b != null && b.buildingType == BuildingType.Road && !b.isConstructed)
                {
                    foreach (var type in new List<ResourceType>(b.storage.Keys))
                        _ctx.Ground.Drop(p, type, b.TakeStoredLots(type, b.GetStored(type)));
                    _ctx.Construction.RemoveBuilding(b);
                    removed++;
                }
                if (t.road) { SetRoad(t, false); removed++; }
            }
        return removed;
    }

    // A road site is finished: the tile becomes road and the site goes.
    void OnCompleted(BuildingData b)
    {
        if (b.buildingType != BuildingType.Road) return;
        var t = _ctx.Grid.GetTile(b.position);
        _ctx.Construction.RemoveBuilding(b);
        if (t != null) SetRoad(t, true);
    }

    /// Make a tile road (or not) directly: loading, tests, the player's eraser.
    public void SetRoad(TileData t, bool road)
    {
        if (t == null || t.road == road) return;
        t.road = road;
        _ctx.Grid.RoadCount += road ? 1 : -1;
        if (road) t.ClearSmallPlants();
        if (RoadChanged != null) RoadChanged(t.Position);
    }

    /// Planned road tiles still to build.
    public int Planned
    {
        get
        {
            int n = 0;
            foreach (var b in _ctx.Grid.Buildings) if (b.buildingType == BuildingType.Road) n++;
            return n;
        }
    }
}
