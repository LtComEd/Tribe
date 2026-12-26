using System;

/// <summary>
/// Fires that need firewood (buildings.json fuelPerHour — the camp fire).
/// Each hour a finished fire burns fuelPerHour from the wood it holds
/// (BuildingData.storage); while it has wood it is lit and keeps the tiles
/// within warmthRadius at warmthAtLeastC or warmer (TemperatureModel). People
/// without a job keep it fed (BuildingTasks: Supply wood when it is below
/// half). Holds no state: the wood is in the building.
/// </summary>
public class FireSystem
{
    private readonly SimulationContext _ctx;

    public FireSystem(SimulationContext ctx) { _ctx = ctx; }

    BuildingDefinition Def(BuildingData b) { return _ctx.Construction.Catalog.Get(b.buildingType); }

    public void OnHour()
    {
        foreach (var b in _ctx.Grid.Buildings)
        {
            if (!b.isConstructed || !Def(b).NeedsFuel) continue;
            b.TakeStored(ResourceType.Wood, Math.Min(Def(b).fuelPerHour, b.GetStored(ResourceType.Wood)));
        }
    }

    /// Wood a fire still has room for (0 for anything that isn't a fire).
    public float FuelLack(BuildingData b)
    {
        if (b == null || !b.isConstructed || !Def(b).NeedsFuel) return 0f;
        return Math.Max(0f, Def(b).fuelCapacity - b.GetStored(ResourceType.Wood));
    }

    /// Low enough to ask for more: below half its capacity.
    public bool NeedsWood(BuildingData b)
    {
        return b != null && b.isConstructed && Def(b).NeedsFuel && b.GetStored(ResourceType.Wood) < Def(b).fuelCapacity * 0.5f;
    }

    /// Put carried wood into the fire, up to its capacity. Returns the units put in.
    public float Feed(BuildingData b, Cargo cargo)
    {
        var lots = cargo.TakeLots(ResourceType.Wood, Math.Min(FuelLack(b), cargo.Get(ResourceType.Wood)));
        b.AddStored(ResourceType.Wood, lots);
        return Lots.Sum(lots);
    }

    /// Burning (or needing no fuel at all)?
    public static bool IsLit(BuildingData b, BuildingDefinition def)
    {
        return !def.NeedsFuel || b.GetStored(ResourceType.Wood) > Cargo.Epsilon;
    }
}
