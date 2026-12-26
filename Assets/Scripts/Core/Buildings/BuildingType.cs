/// <summary>Every kind of building. Stats per type live in buildings.json; unlisted types use its fallback.</summary>
public enum BuildingType
{
    // Shelter (Tent is no longer used: people live by the camp fire or in huts; kept so the numbers stay)
    Tent, Hut, Longhouse, Cottage,
    // Food
    CampFire, Hearth, GrainStore, Smokehouse, Well,
    // Production
    Woodpile, StoneYard, Forge, PotteryKiln, LoomShed,
    // Agriculture
    FarmPlot, Pen,
    // Defence
    WatchTower, Palisade, Gate,
    // Community
    MeetingHall, Shrine, SchoolHut,
    // Storage (Woodpile above is the wood stockpile)
    FoodStockpile,
    // Workshops
    Butchery,
    // Storage
    MaterialStockpile,  // building material: clay, flint, stone, sand, …
    ToolStockpile,      // tools
    // Infrastructure
    Road                // a road tile while it is being built; finished, it is the tile's `road` flag
    // Append only — saves store this as a number.
}

/// <summary>
/// What kind of building a type is, for zones (ZoneMap): a zone may allow or
/// forbid a whole category. From buildings.json `category`.
/// </summary>
public enum BuildingCategory
{
    Other,      // the camp fire, towers, anything unlisted
    Housing,    // homes
    Storage,    // stockpiles and stores
    Workshop,   // shops: butchery, forge, …
    Field,      // farm plots
    Road        // roads: never zoned
    // Append only — zones in saves store this as a number.
}
