/// <summary>Terrain types. Movement cost, passable and buildable are in tiles.json.</summary>
public enum TileType
{
    DeepWater, ShallowWater, Sand, Grass, Forest,
    Mountain, Snow, Swamp, Desert, Farmland
}

/// <summary>Everything that can be gathered, stored or eaten. Per-item data is in items.json.</summary>
public enum ResourceType
{
    Wood, Stone, Flint, Clay, Sand,
    WildGame, Fish, Berries, Mushrooms, Herbs,
    IronOre, CopperOre, Coal, Limestone,
    Plank, CutStone, Charcoal,
    RawMeat, CookedMeat, Bread, Ale,
    Wheat, Seed,           // Seed: wheat seed, from wild grain or kept from the harvest
    Axe, Hoe, Spear, Basket, Knife   // tools, as goods (kept in the tool stockpile)
}

/// <summary>What the player can see of a tile (rendering only; not used by the simulation yet).</summary>
public enum FogState { Unexplored, Remembered, Visible }

/// <summary>
/// Life stage of a plant resource node (trees: Wood, bushes: Berries).
/// None = not a plant (stone, clay, game, or a plain test node). Append only.
/// </summary>
public enum PlantStage { None, Sapling, YoungTree, Tree, OldTree, DeadTree, Stump, YoungBush, OldBush, DeadBush }
