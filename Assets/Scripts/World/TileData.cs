using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class TileData
{
    public int x, y;
    public Vector2Int Position { get { return new Vector2Int(x, y); } }

    public TileType type;
    public float elevation;
    public float moisture;
    public float temperature;
    public float fertility;

    public bool IsPassable
    {
        get { return type != TileType.DeepWater && type != TileType.Mountain; }
    }

    public bool IsBuildable
    {
        get
        {
            return IsPassable
                && type != TileType.ShallowWater
                && type != TileType.Swamp
                && buildingId < 0;
        }
    }

    public float MovementCost
    {
        get
        {
            switch (type)
            {
                case TileType.Grass:        return 1.0f;
                case TileType.Sand:         return 1.5f;
                case TileType.Forest:       return 1.8f;
                case TileType.Swamp:        return 2.5f;
                case TileType.ShallowWater: return 4.0f;
                case TileType.Mountain:     return 3.5f;
                case TileType.Snow:         return 2.0f;
                case TileType.Farmland:     return 1.0f;
                case TileType.Desert:       return 2.0f;
                default:                    return 1.0f;
            }
        }
    }

    /// <summary>
    /// 0 = safe, 1 = extremely dangerous. Used to penalise paths for cautious entities.
    /// </summary>
    public float DangerLevel
    {
        get
        {
            switch (type)
            {
                case TileType.Grass:        return 0.0f;
                case TileType.Farmland:     return 0.0f;
                case TileType.Sand:         return 0.1f;
                case TileType.Forest:       return 0.3f;
                case TileType.Snow:         return 0.4f;
                case TileType.Desert:       return 0.5f;
                case TileType.ShallowWater: return 0.5f;
                case TileType.Swamp:        return 0.6f;
                case TileType.Mountain:     return 0.8f;
                case TileType.DeepWater:    return 1.0f;
                default:                    return 0.0f;
            }
        }
    }

    /// <summary>
    /// Passability check that respects entity skills (climbing opens mountains, swimming opens water).
    /// </summary>
    public bool IsPassableFor(PathfindingContext ctx)
    {
        if (ctx.IgnoreImpassable) return true;
        if (type == TileType.DeepWater)  return ctx.SwimmingSkill >= 70f;
        if (type == TileType.Mountain)   return ctx.ClimbingSkill >= 50f;
        return true;
    }

    /// <summary>
    /// Movement cost adjusted for entity skills and bravery.
    /// Skilled swimmers/climbers pay less on relevant tiles; cautious entities avoid danger.
    /// </summary>
    public float GetMovementCostFor(PathfindingContext ctx)
    {
        float cost = MovementCost;

        // Skill-based cost reductions
        if (type == TileType.ShallowWater || type == TileType.DeepWater)
        {
            // Expert swimmers approach normal walking cost
            float swimFactor = ctx.SwimmingSkill / 100f;
            cost = Mathf.Lerp(cost, 1.5f, swimFactor);
        }
        else if (type == TileType.Mountain)
        {
            // Only skilled climbers (>50) get a meaningful reduction
            float climbFactor = Mathf.Clamp01((ctx.ClimbingSkill - 50f) / 50f);
            cost = Mathf.Lerp(cost, 2.0f, climbFactor);
        }

        // Danger penalty: the effective danger is the greater of the tile's intrinsic danger
        // and the character's personally perceived danger (first- or second-hand memory).
        // Bravery 1.0 = no extra penalty; Bravery 0.0 = up to +5 cost per danger unit.
        float perceivedDanger = ctx.Danger?.GetDanger(Position) ?? 0f;
        float effectiveDanger = Mathf.Max(DangerLevel, perceivedDanger);
        cost += effectiveDanger * (1f - ctx.Bravery) * 5f;

        return cost;
    }

    public List<ResourceNode> resources = new List<ResourceNode>();
    public int buildingId = -1;
    public bool isReserved = false;
    public FogState fogState = FogState.Unexplored;
}

[System.Serializable]
public class ResourceNode
{
    public ResourceType resourceType;
    public float quantity;
    public float maxQuantity;
    public float regenRate;
    public bool isDepleted { get { return quantity <= 0; } }

    public ResourceNode(ResourceType type, float max, float regen)
    {
        resourceType = type;
        maxQuantity  = max;
        quantity     = max;
        regenRate    = regen;
    }

    public float Harvest(float amount)
    {
        float harvested = Mathf.Min(amount, quantity);
        quantity -= harvested;
        return harvested;
    }

    public void Regenerate(float deltaTime)
    {
        quantity = Mathf.Min(maxQuantity, quantity + regenRate * deltaTime);
    }
}

public enum TileType
{
    DeepWater, ShallowWater, Sand, Grass, Forest,
    Mountain, Snow, Swamp, Desert, Farmland
}

public enum ResourceType
{
    Wood, Stone, Flint, Clay, Sand,
    WildGame, Fish, Berries, Mushrooms, Herbs,
    IronOre, CopperOre, Coal, Limestone,
    Plank, CutStone, Charcoal,
    RawMeat, CookedMeat, Bread, Ale
}

public enum FogState { Unexplored, Remembered, Visible }
