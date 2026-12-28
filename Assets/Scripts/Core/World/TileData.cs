using System.Collections.Generic;

/// <summary>
/// One map tile: terrain, climate values, resources and what is built on it.
///
/// Terrain rules (passable, buildable, movement cost) come from tiles.json via
/// the TileTypeConfig the WorldGrid attaches. Change terrain through
/// WorldGrid.SetTileType so the rules stay in sync.
/// </summary>
public class TileData
{
    public readonly int x, y;
    public GridPos Position { get { return new GridPos(x, y); } }

    public TileType type { get; private set; }
    public TileTypeConfig Rules { get; private set; }

    public float elevation;
    public float moisture;
    public float temperature;
    public float fertility;

    public List<ResourceNode> resources = new List<ResourceNode>();
    public int buildingId = -1;
    public bool isReserved = false;   // a grave: nothing can be built here (BurialSystem)
    public bool road;                 // a finished road: faster to walk, nothing grows or is built here (RoadSystem)
    [System.NonSerialized] public byte noEntry;   // from the zones (ZoneMap): 1 nobody may enter, 2 no children; not saved
    /// May someone walk onto this tile (zones permitting)?
    public bool MayEnter(bool child) { return noEntry == 0 || (noEntry == 2 && !child); }
    public FogState fogState = FogState.Unexplored;

    public TileData(int x, int y, TileType type, TileTypeConfig rules)
    {
        this.x = x;
        this.y = y;
        SetType(type, rules);
    }

    /// Change terrain. Prefer WorldGrid.SetTileType, which looks up the rules for you.
    public void SetType(TileType newType, TileTypeConfig rules)
    {
        type  = newType;
        Rules = rules;
    }

    public bool IsPassable { get { return Rules != null && Rules.passable; } }

    /// River, lake or sea.
    public bool IsWater { get { return IsWaterType(type); } }
    public static bool IsWaterType(TileType t) { return t == TileType.ShallowWater || t == TileType.DeepWater; }

    /// Passable and a place to stop: not water (which is only waded through).
    public bool IsStandable { get { return IsPassable && Rules.standOn; } }

    /// Passable, buildable terrain, and nothing built here yet.
    public bool IsBuildable { get { return IsBuildableLand && !HasStandingTree; } }

    /// Buildable once its trees are felled and stumps dug out (the planner
    /// may lay a site out here; it is cleared before building).
    public bool IsBuildableLand { get { return Rules != null && Rules.passable && Rules.buildable && buildingId < 0 && !isReserved && !road; } }

    /// A grown, old or dead tree, or a stump, stands here: nothing can be built
    /// on it. (Saplings, young trees and bushes are cleared away for a building.)
    public bool HasStandingTree
    {
        get
        {
            foreach (var r in resources)
                if (r.stage == PlantStage.Tree || r.stage == PlantStage.OldTree
                    || r.stage == PlantStage.DeadTree || r.stage == PlantStage.Stump) return true;
            return false;
        }
    }

    /// Remove saplings, young trees and bushes (a building goes up here).
    /// Returns how many were cleared.
    public int ClearSmallPlants()
    {
        return resources.RemoveAll(r => r.stage == PlantStage.Sapling || r.stage == PlantStage.YoungTree || r.IsBush || r.stage == PlantStage.DeadBush);
    }

    /// Pathfinding weight for stepping onto this tile (1 = open grass).
    public float MovementCost { get { return Rules != null ? Rules.movementCost : 1f; } }
}
