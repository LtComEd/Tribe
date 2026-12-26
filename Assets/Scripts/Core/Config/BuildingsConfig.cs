// Data classes for buildings.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;

[Serializable]
public class BuildingsFile
{
    public BuildingConfig fallback;
    public ConstructionConfig construction;
    public BuildingConfig[] buildings;
}

[Serializable]
public class BuildingConfig
{
    public string type, displayName, description;
    public string category;                 // Housing, Storage, Workshop, Field, Road or Other (zones)
    public int    occupantLimit, minBuilders;
    public int    adultLimit;               // dwellings: at most this many adults among the occupants (0 = no limit)
    public float  buildHours;
    public int    width, height;            // footprint in tiles (0 = 1)
    public float  capacity;                 // plain stockpile: units it holds (0 = no limit)
    public ResourceAmount[] buildCost;
    public float  warmthC;                  // degrees added nearby once built (not for dwellings)
    public int    warmthRadius;             // tiles (0 = own tile only)
    public float  fuelPerHour;              // firewood burned an hour (0 = needs none); without it, no warmth
    public float  fuelCapacity;             // firewood it holds
    public float  warmthAtLeastC;           // while lit, tiles in warmthRadius are at least this warm (0 = none)

    // Homes (see HouseRules / HousingSystem)
    public bool   indoors;                  // people go inside: they may share its tiles
    public bool   dwelling;                 // people can live here
    public float  foodCapacity;             // food units the home can hold
    public float  woodCapacity;             // firewood units the home can hold
    public float  insulationC;              // indoor is this much warmer than outside, unheated
    public float  heatingTargetC;           // the fire is fed to keep the inside at this
    public float  woodPerDegreeHour;        // wood burned per degree of heating per hour (0 = no fireplace)
    public float  waterCapacityL;           // litres of water the home holds (WaterSystem; 0 = none)
    public bool   waterSource;              // people fill flasks and buckets here (a well); never runs dry

    // Stockpiles
    public string[] stores;                 // resources gatherers bring here (empty = not a stockpile)
    public float    storageWorkDays;        // > 0: keeps its own stock, enough for this many days of the work done here
}

[Serializable] public class ResourceAmount { public string resource; public int amount; }

[Serializable]
public class ConstructionConfig
{
    public float farmMinFertility, carpentrySpeedDivisor, carpentrySkillGainPerHour;
    public float workNoise;                 // loudness of an hour of building work
    public string   campBuilding;           // the heart of the camp, built first where the settlers arrive
    public float    startingFuelHours;      // firewood the settlers bring for it, in hours of burning
    public string[] settlementSites;        // then these, near it
    public string   housingBuilding;        // and enough of these for everyone
    public int      maxOpenHousingSites;    // housing sites under construction at once
    public int      siteSearchRadius;       // tiles from the camp centre to look for room
    public int      startZoneSize;
    public float    startZoneMinPlains;     // the starting zone: at least this share of plains (grass)
    public float    startZoneMaxWater;      // ... and at most this share of water
    public int      startZoneSearchRadius;  // ... its centre within this many tiles of the arrival point
    public float    stumpDigDayShare;       // digging out a stump takes this share of a working day (labour.jobHoursPerDay)
    public int      maxStumpTasks;          // stumps in building zones asked to be dug out at a time          // a "build anything" zone this many tiles square round the arrival point (0: none)
    public int      siteSpacing;            // free tiles kept around every building
    public float    demolishHoursShare;     // tearing down takes this share of the build hours
    public float    demolishRecovery;       // share of the build materials left on the ground after tearing down
    [NonSerialized] public BuildingType   parsedCampBuilding, parsedHousingBuilding;
    [NonSerialized] public BuildingType[] parsedSettlementSites;
}
