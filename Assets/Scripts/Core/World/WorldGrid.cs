using System;
using System.Collections.Generic;

/// <summary>
/// The world's tile and building data, plus spatial queries. Pure data —
/// rendering and the Unity-facing WorldMap sit on top of this.
/// </summary>
public class WorldGrid
{
    public int Width  { get; private set; }
    public int Height { get; private set; }
    /// Finished road tiles (RoadSystem, save loading). The pathfinder only
    /// needs its careful estimate while there are roads.
    public int RoadCount { get; set; }

    private readonly TileData[,] _tiles;
    private readonly ConfigDatabase _config;
    private readonly Dictionary<int, BuildingData> _buildings = new Dictionary<int, BuildingData>();
    private int _nextBuildingId;

    public WorldGrid(int width, int height, ConfigDatabase config)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("Grid size must be positive.");
        Width   = width;
        Height  = height;
        _config = config;
        _tiles  = new TileData[width, height];
    }

    public ConfigDatabase Config { get { return _config; } }

    // ── Tile access ──────────────────────────────────────────────────────────

    public bool InBounds(int x, int y) { return x >= 0 && x < Width && y >= 0 && y < Height; }
    public bool InBounds(GridPos p)    { return InBounds(p.x, p.y); }

    public TileData GetTile(int x, int y) { return InBounds(x, y) ? _tiles[x, y] : null; }
    public TileData GetTile(GridPos p)    { return GetTile(p.x, p.y); }

    public void SetTile(int x, int y, TileData tile)
    {
        if (InBounds(x, y)) _tiles[x, y] = tile;
    }

    /// Create a tile with the right rules for its type and place it.
    public TileData CreateTile(int x, int y, TileType type)
    {
        var tile = new TileData(x, y, type, _config.GetTile(type));
        SetTile(x, y, tile);
        return tile;
    }

    /// Change terrain and refresh its rules (e.g. grass → farmland).
    public void SetTileType(GridPos p, TileType type)
    {
        var tile = GetTile(p);
        if (tile != null) tile.SetType(type, _config.GetTile(type));
    }

    /// Fill every empty cell with the given terrain. Handy for tests and tools.
    public void FillEmpty(TileType type)
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (_tiles[x, y] == null) CreateTile(x, y, type);
    }

    // ── Neighbours ───────────────────────────────────────────────────────────

    private static readonly GridPos[] CardinalDirs =
    {
        GridPos.Up, GridPos.Down, GridPos.Left, GridPos.Right
    };
    private static readonly GridPos[] AllDirs =
    {
        GridPos.Up, GridPos.Down, GridPos.Left, GridPos.Right,
        new GridPos(1, 1), new GridPos(-1, 1), new GridPos(1, -1), new GridPos(-1, -1)
    };

    public List<TileData> GetNeighbours(int x, int y, bool diagonal = false)
    {
        var dirs   = diagonal ? AllDirs : CardinalDirs;
        var result = new List<TileData>(dirs.Length);
        foreach (var d in dirs)
        {
            var t = GetTile(x + d.x, y + d.y);
            if (t != null) result.Add(t);
        }
        return result;
    }

    // ── Area queries ─────────────────────────────────────────────────────────

    /// Tiles within Chebyshev distance (a square).
    public List<TileData> GetTilesInRadius(GridPos center, int radius)
    {
        var result = new List<TileData>();
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                var t = GetTile(center.x + dx, center.y + dy);
                if (t != null) result.Add(t);
            }
        return result;
    }

    /// Nearest passable tile holding an undepleted resource of this type.
    /// Optional filter skips tiles (e.g. known unreachable ones).
    public TileData FindNearestResource(GridPos origin, ResourceType type, int searchRadius,
                                        Func<TileData, bool> filter = null)
    {
        TileData best = null;
        float bestDist = float.MaxValue;

        foreach (var tile in GetTilesInRadius(origin, searchRadius))
        {
            if (!tile.IsPassable) continue;
            if (filter != null && !filter(tile)) continue;
            foreach (var res in tile.resources)
            {
                if (res.resourceType != type || res.isDepleted) continue;
                float d = GridPos.Distance(origin, tile.Position);
                if (d < bestDist) { bestDist = d; best = tile; }
            }
        }
        return best;
    }

    /// Nearest buildable tile, searching outward ring by ring.
    public TileData FindBuildableTile(GridPos origin, int searchRadius)
    {
        for (int r = 0; r <= searchRadius; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue; // ring only
                    var t = GetTile(origin.x + dx, origin.y + dy);
                    if (t != null && t.IsBuildable) return t;
                }
        return null;
    }

    // ── Buildings ────────────────────────────────────────────────────────────

    public IEnumerable<BuildingData> Buildings { get { return _buildings.Values; } }

    /// Can a width × height building stand with its bottom-left tile at pos?
    public bool CanPlace(GridPos pos, int width, int height, bool allowTrees = false)
    {
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                var t = GetTile(pos.x + dx, pos.y + dy);
                if (t == null || !(allowTrees ? t.IsBuildableLand : t.IsBuildable)) return false;
            }
        return true;
    }

    /// Part of a building site not yet built (its trees are felled first).
    public bool IsSiteLand(GridPos p)
    {
        var t = GetTile(p.x, p.y);
        if (t == null || t.buildingId < 0) return false;
        var b = GetBuilding(t.buildingId);
        return b != null && !b.isConstructed;
    }

    /// Tiles of this footprint with a grown tree, dead tree or stump on them.
    public int TreesOn(GridPos pos, int width, int height)
    {
        int n = 0;
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                var t = GetTile(pos.x + dx, pos.y + dy);
                if (t != null && t.HasStandingTree) n++;
            }
        return n;
    }

    /// Register a building with its bottom-left tile at pos. Returns its id,
    /// or -1 if any tile of its footprint is not buildable.
    public int PlaceBuilding(BuildingData building, GridPos pos, bool allowTrees = false)
    {
        if (!CanPlace(pos, building.width, building.height, allowTrees)) return -1;

        building.id       = _nextBuildingId++;
        building.position = pos;
        _buildings[building.id] = building;
        foreach (var p in building.Footprint)
        {
            var tile = GetTile(p);
            tile.buildingId = building.id;
            tile.ClearSmallPlants();   // saplings, young trees and bushes make way
        }
        return building.id;
    }

    /// Id the next placed building will get.
    public int NextBuildingId { get { return _nextBuildingId; } set { _nextBuildingId = value; } }

    /// Put back a saved building with its id (loading a save).
    public void RestoreBuilding(BuildingData building)
    {
        _buildings[building.id] = building;
        foreach (var p in building.Footprint)
        {
            var tile = GetTile(p);
            if (tile != null) tile.buildingId = building.id;
        }
        if (building.id >= _nextBuildingId) _nextBuildingId = building.id + 1;
    }

    public BuildingData GetBuilding(int id)
    {
        BuildingData b;
        return _buildings.TryGetValue(id, out b) ? b : null;
    }

    public BuildingData GetBuildingAt(GridPos pos)
    {
        var tile = GetTile(pos);
        if (tile == null || tile.buildingId < 0) return null;
        return GetBuilding(tile.buildingId);
    }

    public void RemoveBuilding(int id)
    {
        BuildingData b;
        if (!_buildings.TryGetValue(id, out b)) return;
        foreach (var p in b.Footprint)
        {
            var tile = GetTile(p);
            if (tile != null && tile.buildingId == id) tile.buildingId = -1;
        }
        _buildings.Remove(id);
    }

    // ── Time ─────────────────────────────────────────────────────────────────

    public void RegenerateResources(float days)
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                var tile = _tiles[x, y];
                if (tile == null) continue;
                foreach (var res in tile.resources) res.Regenerate(days);
            }
    }

    /// Nearest building matching `match` within `maxDistance` (straight line);
    /// ties go to the lower id, so the choice doesn't depend on dictionary order.
    public BuildingData NearestBuilding(GridPos from, Func<BuildingData, bool> match, float maxDistance = float.MaxValue)
    {
        BuildingData best = null;
        float bestDist = float.MaxValue;
        foreach (var b in Buildings)
        {
            if (!match(b)) continue;
            float d = GridPos.Distance(from, b.NearestTileTo(from));
            if (d > maxDistance) continue;
            if (d < bestDist || (d == bestDist && best != null && b.id < best.id)) { best = b; bestDist = d; }
        }
        return best;
    }
}
