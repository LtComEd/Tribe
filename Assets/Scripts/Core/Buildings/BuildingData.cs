using System;
using System.Collections.Generic;

/// <summary>A building placed in the world: where, how far built, who lives or works there.</summary>
public class BuildingData
{
    public int id;
    public BuildingType buildingType;
    public GridPos position;
    public string name { get { return buildingType.ToString(); } }

    // Construction state
    public bool  isConstructed        = false;
    public float constructionProgress = 0f;   // 0-1

    // Operational
    public float condition = 100f;            // degrades over time
    public int occupantLimit;
    public List<int> occupantIds = new List<int>();

    // Storage: a home's food and firewood (later also warehouses, granaries)
    public Dictionary<ResourceType, float> storage = new Dictionary<ResourceType, float>();

    // Home heating: degrees the fire added this hour (set by HousingSystem each hour)
    public float heatingC;

    // Spoiled food lying here until someone clears it away (SpoilageSystem);
    // it takes up room like the food did
    public float spoiled;
    /// A site still waiting for its building materials (carried here into `storage`).
    public bool awaitingMaterials;

    // A field: what grows on it, and for how many growing days (FarmSystem)
    public CropState cropState;
    public float     cropDays;

    // Moving out of a forbidden zone (SettlementPlanner, DemolitionSystem):
    // the building put up to replace this one, the one this replaces, and
    // whether it is being torn down (once its replacement stands).
    public float waterL;              // litres of water in a home (WaterSystem)
    public bool  frostBitten;         // a field: its growing wheat was hit by the frost (FarmSystem: the harvest loses frostLoss)
    public float seedSown;            // a field: seed brought so far for its sowing (FarmSystem.Sow)
    public int   replacedById = -1;
    public int   replacesId   = -1;
    public bool  demolish;
    public float demolishProgress;   // 0-1

    public float GetStored(ResourceType type)
    {
        float v;
        storage.TryGetValue(type, out v);
        return v;
    }

    /// The batches behind `storage` (for spoiling).
    public readonly Lots lots = new Lots();

    public void AddStored(ResourceType type, float amount)
    {
        storage[type] = GetStored(type) + amount;
        if (amount > 0f) lots.Add(type, amount);
    }

    /// Add batches moved from elsewhere (they keep their spoiling day).
    public void AddStored(ResourceType type, List<Lot> moved)
    {
        float sum = 0f;
        foreach (var l in moved) sum += l.amount;
        storage[type] = GetStored(type) + sum;
        lots.Add(type, moved);
    }

    /// Take up to `amount`; returns how much was taken.
    public float TakeStored(ResourceType type, float amount)
    {
        float have  = GetStored(type);
        float taken = Math.Min(have, Math.Max(0f, amount));
        if (taken > 0f) { storage[type] = have - taken; lots.Take(type, taken); }
        return taken;
    }

    /// Take up to `amount`, oldest first, with its batches.
    public List<Lot> TakeStoredLots(ResourceType type, float amount)
    {
        float have  = GetStored(type);
        float taken = Math.Min(have, Math.Max(0f, amount));
        if (taken <= 0f) return new List<Lot>();
        storage[type] = have - taken;
        return lots.Take(type, taken);
    }

    /// Drop what has spoiled by `today`; returns how much.
    public float Spoil(ResourceType type, int today)
    {
        float spoiled = Math.Min(GetStored(type), lots.RemoveSpoiled(type, today));
        if (spoiled > 0f) storage[type] = GetStored(type) - spoiled;
        return spoiled;
    }

    public bool HasRoom { get { return occupantIds.Count < occupantLimit; } }

    /// Footprint in tiles; `position` is its bottom-left tile.
    public int width = 1, height = 1;

    public BuildingData(BuildingDefinition def, GridPos pos)
    {
        buildingType  = def.type;
        position      = pos;
        occupantLimit = def.occupantLimit;
        width         = Math.Max(1, def.width);
        height        = Math.Max(1, def.height);
    }

    public bool Contains(GridPos p)
    {
        return p.x >= position.x && p.x < position.x + width && p.y >= position.y && p.y < position.y + height;
    }

    /// Every tile it stands on, row by row from the bottom-left.
    public IEnumerable<GridPos> Footprint
    {
        get
        {
            for (int dy = 0; dy < height; dy++)
                for (int dx = 0; dx < width; dx++)
                    yield return new GridPos(position.x + dx, position.y + dy);
        }
    }

    /// Its tile nearest to p (p itself if inside).
    public GridPos NearestTileTo(GridPos p)
    {
        int x = Math.Min(Math.Max(p.x, position.x), position.x + width - 1);
        int y = Math.Min(Math.Max(p.y, position.y), position.y + height - 1);
        return new GridPos(x, y);
    }

    /// Tiles (Chebyshev) from p to its nearest tile: 0 inside, 1 right next to it.
    public int DistanceTo(GridPos p) { return GridPos.Chebyshev(p, NearestTileTo(p)); }
}

/// <summary>A field's crop (append only: saved as a number).</summary>
public enum CropState { None, Growing, Ripe }
