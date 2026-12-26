using System;
using System.Collections.Generic;

/// <summary>
/// Finds stockpiles: finished buildings whose definition lists resources in
/// "stores" (buildings.json). Every stockpile keeps what is brought in its own
/// stock (BuildingData.storage, in batches), up to its Capacity. Harvest is
/// carried to the nearest one with room; what no finished pile takes lies on
/// the ground until one does (Goods, GroundGoods).
///
///   • Plain stockpiles (food pile, wood pile, clay & flint pile, grain store)
///     hold `capacity` units each (0 = no limit).
///   • Workshop stores (storageWorkDays > 0 — the butchery) hold enough for
///     that many days of the work done there: the butcher works from it, and
///     the job that gathers its input (hunters) is asked to fill it.
///
/// Spoiled food lying in a pile takes up its room until it's cleared away.
/// </summary>
public class StockpileRegistry
{
    private readonly WorldGrid       _grid;
    private readonly BuildingCatalog _catalog;
    private readonly ConfigDatabase  _config;

    public StockpileRegistry(WorldGrid grid, BuildingCatalog catalog, ConfigDatabase config)
    {
        _grid    = grid;
        _catalog = catalog;
        _config  = config;
    }

    /// A finished stockpile that keeps this resource?
    public bool Takes(BuildingData b, ResourceType type)
    {
        return b != null && b.isConstructed && _catalog.Get(b.buildingType).Stores(type);
    }

    /// A finished stockpile of any kind?
    public bool IsPile(BuildingData b)
    {
        return b != null && b.isConstructed && _catalog.Get(b.buildingType).stores.Length > 0;
    }

    /// A workshop's store (storageWorkDays > 0 — the butchery), filled for the
    /// work done there, rather than a plain pile?
    public bool IsWorkshopStore(BuildingData b)
    {
        return b != null && _catalog.Get(b.buildingType).storageWorkDays > 0f;
    }

    /// Units it holds. Workshop store: storageWorkDays × the hourly input of
    /// the recipes worked there × labour.jobHoursPerDay. Plain: its `capacity`
    /// (0 = no limit).
    public float Capacity(BuildingData b)
    {
        if (!IsWorkshopStore(b)) return _catalog.Get(b.buildingType).capacity;
        float perHour = 0f;
        foreach (var r in _config.RecipesAt(b.buildingType))
            if (r.hasWorker) perHour += r.inputPerHour;
        return _catalog.Get(b.buildingType).storageWorkDays * perHour * _config.Individuals.labour.jobHoursPerDay;
    }

    /// Units of what it keeps that it holds.
    public float Stored(BuildingData b)
    {
        float sum = 0f;
        foreach (var r in _catalog.Get(b.buildingType).stores) sum += b.GetStored(r);
        return sum;
    }

    /// Room left for more, spoiled food counting as taken.
    public float Room(BuildingData b)
    {
        float cap = Capacity(b);
        if (cap <= 0f) return float.MaxValue;
        return Math.Max(0f, cap - Stored(b) - b.spoiled);
    }

    /// Room all finished piles that keep this resource have together
    /// (float.MaxValue if one of them has no limit, 0 if there are none).
    public float TotalRoom(ResourceType type)
    {
        float sum = 0f;
        foreach (var b in _grid.Buildings)
        {
            if (!Takes(b, type)) continue;
            float room = Room(b);
            if (room >= float.MaxValue) return float.MaxValue;
            sum += room;
        }
        return sum;
    }

    /// Hand `amount` (new, undated goods) in here, up to its room. Returns how much was taken.
    public float HandIn(BuildingData b, ResourceType type, float amount)
    {
        if (!Takes(b, type) || amount <= 0f) return 0f;
        float fits = Math.Min(amount, Room(b));
        if (fits <= 0f) return 0f;
        b.AddStored(type, fits);
        return fits;
    }

    /// Hand in what the carrier has of `type` here, batches and all, up to its
    /// room. Returns how much was taken; the rest stays in the cargo.
    public float HandIn(BuildingData b, ResourceType type, Cargo cargo)
    {
        if (!Takes(b, type)) return 0f;
        float amount = Math.Min(cargo.Get(type), Room(b));
        if (amount <= 0f) return 0f;
        var lots = cargo.TakeLots(type, amount);
        b.AddStored(type, lots);
        return Lots.Sum(lots);
    }

    /// Any finished stockpile takes this resource at all?
    public bool AnyTakes(ResourceType type)
    {
        foreach (var b in _grid.Buildings) if (Takes(b, type)) return true;
        return false;
    }

    /// Nearest finished stockpile that takes this resource and has room for
    /// more than `minRoom`, or null.
    public BuildingData NearestFor(ResourceType type, GridPos from, float minRoom = 0f)
    {
        return Nearest(from, b => _catalog.Get(b.buildingType).Stores(type) && Room(b) > minRoom);
    }

    /// Nearest finished stockpile that takes this resource, full or not, or null.
    public BuildingData NearestTaking(ResourceType type, GridPos from)
    {
        return Nearest(from, b => _catalog.Get(b.buildingType).Stores(type));
    }

    /// Nearest finished stockpile that takes any of these, full or not, or null.
    public BuildingData NearestForAny(IEnumerable<ResourceType> types, GridPos from)
    {
        return Nearest(from, b =>
        {
            var def = _catalog.Get(b.buildingType);
            foreach (var t in types) if (def.Stores(t)) return true;
            return false;
        });
    }

    BuildingData Nearest(GridPos from, Func<BuildingData, bool> match)
    {
        return _grid.NearestBuilding(from, b => b.isConstructed && match(b));
    }
}
