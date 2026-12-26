using System;
using System.Collections.Generic;

/// <summary>
/// All building definitions, built once from buildings.json.
/// Types missing from the file get the fallback entry.
/// </summary>
public class BuildingCatalog
{
    private readonly Dictionary<BuildingType, BuildingDefinition> _defs = new Dictionary<BuildingType, BuildingDefinition>();

    public BuildingCatalog(ConfigDatabase config)
    {
        foreach (BuildingType t in Enum.GetValues(typeof(BuildingType)))
            _defs[t] = FromConfig(t, config.GetBuilding(t));
    }

    public BuildingDefinition Get(BuildingType type) { return _defs[type]; }

    public IEnumerable<BuildingDefinition> All { get { return _defs.Values; } }

    static BuildingCategory ParseCategory(string name)
    {
        BuildingCategory c;
        if (!string.IsNullOrEmpty(name) && Enum.TryParse(name, true, out c)) return c;
        return BuildingCategory.Other;
    }

    static BuildingDefinition FromConfig(BuildingType type, BuildingConfig cfg)
    {
        var def = new BuildingDefinition
        {
            type          = type,
            displayName   = string.IsNullOrEmpty(cfg.displayName) ? type.ToString() : cfg.displayName,
            occupantLimit = cfg.occupantLimit,
            adultLimit    = cfg.adultLimit,
            buildHours    = cfg.buildHours,
            minBuilders   = cfg.minBuilders,
            description   = cfg.description,
            category      = ParseCategory(cfg.category),
            width         = Math.Max(1, cfg.width),
            height        = Math.Max(1, cfg.height),
            capacity      = Math.Max(0f, cfg.capacity),
            indoors           = cfg.indoors,
            dwelling          = cfg.dwelling,
            foodCapacity      = cfg.foodCapacity,
            woodCapacity      = cfg.woodCapacity,
            insulationC       = cfg.insulationC,
            heatingTargetC    = cfg.heatingTargetC,
            woodPerDegreeHour = cfg.woodPerDegreeHour,
            waterCapacityL    = cfg.waterCapacityL,
            waterSource       = cfg.waterSource,
            fuelPerHour       = Math.Max(0f, cfg.fuelPerHour),
            fuelCapacity      = Math.Max(0f, cfg.fuelCapacity),
            warmthAtLeastC    = cfg.warmthAtLeastC,
            warmthRadius      = cfg.warmthRadius,
            buildCost     = new Dictionary<ResourceType, int>()
        };
        var stores = new List<ResourceType>();
        foreach (var name in cfg.stores ?? new string[0])
        {
            ResourceType r;
            if (ConfigDatabase.TryParseEnum(name, out r)) stores.Add(r);
        }
        def.stores = stores.ToArray();
        def.storageWorkDays = Math.Max(0f, cfg.storageWorkDays);

        foreach (var cost in cfg.buildCost)
        {
            ResourceType r;
            if (ConfigDatabase.TryParseEnum(cost.resource, out r)) def.buildCost[r] = cost.amount;
        }
        return def;
    }
}
