// Data classes for tiles.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;

[Serializable] public class TilesFile { public TileTypeConfig[] tiles; public PathfindingConfig pathfinding; public PlantsConfig plants; }

[Serializable]
public class TileTypeConfig
{
    public string type;
    public bool   passable, buildable;
    public float  movementCost;
    public bool   standOn;      // people may stop here (wander, idle, sleep, wait); water: false
}

[Serializable] public class PathfindingConfig
{
    public int maxIterations; public float diagonalCostMultiplier;
    public float roadSpeedFactor;   // walking on a road is this much faster, and costs that much less to path (0 = 1.3)
    public float RoadSpeed { get { return roadSpeedFactor > 0f ? roadSpeedFactor : 1.3f; } }
}

/// <summary>Trees, berry bushes and herds of game (tiles.json "plants").</summary>
[Serializable]
public class PlantsConfig
{
    public TreeConfig  trees;
    public BushConfig  bushes;
    public HerdConfig  herds;
}

/// <summary>
/// A tree's life: Sapling until youngAtYears, YoungTree until matureAtYears,
/// Tree until oldAtYears, then OldTree until it dies (oldDeathChancePerYear).
/// Its wood grows from the previous stage's amount to the stage's own over
/// the stage; cut wood regrows woodRegrowPerYear. Cut below felledBelowWood,
/// it is felled and leaves a Stump. A dead tree keeps deadWoodShare of its
/// wood (dry) and stands deadRotYears; a stump rots stumpRotYears. When either
/// is gone, a sapling takes its place with sproutChance. Trees and old trees
/// seed a sapling within offspringRadius with offspringChancePerYear.
/// </summary>
[Serializable]
public class TreeConfig
{
    public string[] growsOn;
    public float youngAtYears, matureAtYears, oldAtYears, oldDeathChancePerYear;
    public float saplingWood, youngWood, treeWood, oldWood;
    public float woodRegrowPerYear, felledBelowWood, deadWoodShare;
    public float deadRotYears, stumpRotYears, sproutChance;
    public float offspringChancePerYear;
    public int   offspringRadius;

    [NonSerialized] public bool[] parsedGrowsOn;   // index = (int)TileType
}

/// <summary>
/// A berry bush is young until oldAtYears; young and old bushes hold and
/// regrow different amounts. Both spread to a tile within spreadRadius with
/// spreadChancePerYear.
/// </summary>
[Serializable]
public class BushConfig
{
    public string[] growsOn;
    public float oldAtYears;
    public float youngBerries, youngRegrowPerDay, oldBerries, oldRegrowPerDay;
    public float spreadChancePerYear;
    public int   spreadRadius;
    public float deadRotYears;            // a withered bush stands so long; nothing new grows there meanwhile

    [NonSerialized] public bool[] parsedGrowsOn;
}

/// <summary>Herds of game (WildGame nodes) wander: each hour a herd moves to a neighbouring tile it may roam with moveChancePerHour.</summary>
[Serializable]
public class HerdConfig
{
    public string[] roamsOn;
    public float moveChancePerHour;

    [NonSerialized] public bool[] parsedRoamsOn;
}
