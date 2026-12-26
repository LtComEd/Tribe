using System;
using System.Collections.Generic;

/// <summary>
/// A place goods can be taken from: a building (a finished stockpile, the
/// camp fire with the settlers' goods) or a pile on the ground.
/// </summary>
public struct GoodsPlace
{
    public BuildingData building;   // null: a pile on the ground at `tile`
    public GridPos      tile;

    public bool    OnGround { get { return building == null; } }
    public GridPos Position { get { return building != null ? building.position : tile; } }

    public static GoodsPlace Of(BuildingData b) { return new GoodsPlace { building = b, tile = b.position }; }
    public static GoodsPlace Ground(GridPos at) { return new GoodsPlace { tile = at }; }

    /// A step to this place: `buildingId` for a building, -1 and `place` for the ground.
    public BrainTask Mark(BrainTask task)
    {
        task.buildingId = building != null ? building.id : -1;
        task.place = tile;
        return task;
    }
}

/// <summary>
/// Where the tribe's goods lie, and taking them from there. There is no
/// shared store: goods are in a place, and people walk there.
///
///   • The settlers' goods, put down by the camp fire when they arrive
///     (SimulationContext.Dump). Nothing is added to them; they are only
///     taken away — used, or carried to the stockpiles by people without a job.
///   • The stockpiles (StockpileRegistry), each with its own stock. Harvest
///     is carried to the nearest one that takes it and has room.
///   • Piles on the ground (GroundGoods): harvest dropped where it was
///     gathered while no finished stockpile takes it, and loads nobody could
///     store. Carried to a stockpile once one has room.
///
/// People eat at these places, and fetch home supplies, building materials
/// and seed from them. Homes and building sites hold goods too, but those are
/// spoken for and don't count.
///
/// Before there is a camp fire (a tribe that hasn't settled — small test
/// setups), the settlers' goods have no place: they are at hand for everyone.
/// Holds no state: the goods are in the dump, the buildings and on the ground.
/// </summary>
public class Goods
{
    private readonly SimulationContext _ctx;

    public Goods(SimulationContext ctx) { _ctx = ctx; }

    ResourceInventory Dump   { get { return _ctx.Dump; } }
    GroundGoods       Ground { get { return _ctx.Ground; } }

    /// The camp fire the settlers' goods lie by, or null before there is one.
    public BuildingData DumpSite
    {
        get
        {
            var type = _ctx.Config.Construction.parsedCampBuilding;
            BuildingData best = null;
            foreach (var b in _ctx.Grid.Buildings)
                if (b.buildingType == type && (best == null || b.id < best.id)) best = b;
            return best;
        }
    }

    /// No camp fire: the settlers' goods are at hand everywhere.
    public bool AtHand { get { return DumpSite == null; } }

    public bool IsDump(BuildingData b)
    {
        if (b == null) return false;
        var site = DumpSite;
        return site != null && site.id == b.id;
    }

    /// Anything left of the settlers' goods?
    public bool DumpHolds
    {
        get
        {
            foreach (var kv in Dump.All) if (kv.Value >= 0.5f) return true;
            return false;
        }
    }

    /// A building goods can be taken from: the camp fire or a finished stockpile.
    public bool IsContainer(BuildingData b) { return IsDump(b) || _ctx.Stockpiles.IsPile(b); }

    /// The place a step was headed for (its building, or the ground at `place`).
    public GoodsPlace PlaceOf(BrainTask task)
    {
        if (task.buildingId >= 0)
        {
            var b = _ctx.Grid.GetBuilding(task.buildingId);
            if (b != null) return GoodsPlace.Of(b);
        }
        return GoodsPlace.Ground(task.place);
    }

    public float AmountAt(GoodsPlace p, ResourceType type)
    {
        if (p.OnGround) return Ground.AmountAt(p.tile, type);
        if (IsDump(p.building)) return Dump.GetAmount(type);
        return p.building.GetStored(type);
    }

    /// Take up to `max` from this place, batches and all.
    public List<Lot> TakeFrom(GoodsPlace p, ResourceType type, float max)
    {
        if (max <= 0f) return new List<Lot>();
        if (p.OnGround) return Ground.Take(p.tile, type, max);
        if (IsDump(p.building)) return Dump.TakeLots(type, max);
        return p.building.TakeStoredLots(type, max);
    }

    /// As TakeFrom, the amount only (for eating).
    public float TakeAmount(GoodsPlace p, ResourceType type, float max) { return Lots.Sum(TakeFrom(p, type, max)); }

    /// Everything the tribe has of this: the settlers' goods, the stockpiles, the ground.
    public float Amount(ResourceType type)
    {
        float sum = Dump.GetAmount(type) + Ground.Amount(type);
        foreach (var b in _ctx.Grid.Buildings)
            if (_ctx.Stockpiles.IsPile(b)) sum += b.GetStored(type);
        return sum;
    }

    /// What still waits to be carried into a stockpile: the settlers' goods
    /// (once they lie by the camp fire) and what lies on the ground.
    public float Waiting(ResourceType type)
    {
        return (AtHand ? 0f : Dump.GetAmount(type)) + Ground.Amount(type);
    }

    /// What the sites waiting for materials still need of this.
    public float Promised(ResourceType type)
    {
        float sum = 0f;
        foreach (var b in _ctx.Grid.Buildings)
        {
            float lack;
            if (b.awaitingMaterials && _ctx.Construction.Lacking(b).TryGetValue(type, out lack)) sum += lack;
        }
        return sum;
    }

    /// What is free for a new building: all of it less what sites still need.
    public float Available(ResourceType type) { return Math.Max(0f, Amount(type) - Promised(type)); }

    /// Nearest place holding at least `min` of any of these, or null.
    public GoodsPlace? NearestWith(IEnumerable<ResourceType> types, GridPos from, float min = Cargo.Epsilon)
    {
        var list = new List<ResourceType>(types);
        var b = _ctx.Grid.NearestBuilding(from, x =>
        {
            if (!IsContainer(x)) return false;
            var p = GoodsPlace.Of(x);
            foreach (var t in list) if (AmountAt(p, t) >= min) return true;
            return false;
        });
        var g = Ground.NearestWith(list, from, min);
        if (b == null && g == null) return null;
        if (b == null) return GoodsPlace.Ground(g.Value);
        if (g == null) return GoodsPlace.Of(b);
        return GridPos.Distance(from, g.Value) < GridPos.Distance(from, b.NearestTileTo(from))
             ? GoodsPlace.Ground(g.Value) : GoodsPlace.Of(b);
    }

    public GoodsPlace? NearestWith(ResourceType type, GridPos from, float min = Cargo.Epsilon)
    {
        return NearestWith(new[] { type }, from, min);
    }

    /// The place on or next to this tile that holds any of these, or null.
    public GoodsPlace? PlaceAt(GridPos at, IEnumerable<ResourceType> types)
    {
        var p = NearestWith(types, at);
        if (p == null) return null;
        var near = p.Value.OnGround ? p.Value.tile : p.Value.building.NearestTileTo(at);
        return GridPos.Chebyshev(near, at) <= 1 ? p : null;
    }

    /// Edible food, best first (items.json nutrition).
    public IEnumerable<ResourceType> Foods()
    {
        foreach (var f in _ctx.Config.FoodsByNutrition) yield return f.parsedType;
    }
}
