using System.Collections.Generic;

/// <summary>Static data for one building type (cost, build time, capacity), read from buildings.json by BuildingCatalog.</summary>
public class BuildingDefinition
{
    public BuildingType type;
    public string displayName;
    public int occupantLimit;
    public int adultLimit;              // dwellings: adults among the occupants (0 = no limit)
    public Dictionary<ResourceType, int> buildCost;
    public float buildHours;        // game-hours to construct (1 builder)
    public int minBuilders;
    public string description;
    public BuildingCategory category;   // for zones (buildings.json `category`)
    public int width = 1, height = 1;   // footprint in tiles, from `position` (its bottom-left tile)
    public float capacity;              // a plain stockpile: units it holds (0 = no limit)

    // Fires (the camp fire): firewood burned an hour, how much it holds, and
    // the warmth it keeps nearby while it burns.
    public float fuelPerHour, fuelCapacity, warmthAtLeastC;
    public int   warmthRadius;
    public bool  NeedsFuel { get { return fuelPerHour > 0f && fuelCapacity > 0f; } }

    // Homes
    public bool  indoors;               // people go inside: they may share its tiles
    public bool  dwelling;
    public float foodCapacity, woodCapacity;
    public float insulationC, heatingTargetC, woodPerDegreeHour;
    public float waterCapacityL;        // litres of water a home holds (WaterSystem)
    public bool  waterSource;           // a well: flasks and buckets are filled here

    public bool HasFireplace { get { return dwelling && woodPerDegreeHour > 0f && woodCapacity > 0f; } }

    // Stockpiles: what gatherers bring here
    public ResourceType[] stores = new ResourceType[0];
    public float storageWorkDays;           // > 0: keeps its own stock (StockpileRegistry.Capacity)

    public bool Stores(ResourceType type)
    {
        foreach (var r in stores) if (r == type) return true;
        return false;
    }
}
