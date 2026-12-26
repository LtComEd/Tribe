/// <summary>
/// Pure rules for harvesting resources from a tile.
/// </summary>
public static class GatheringRules
{
    /// Work-speed multiplier from skill: 1 + skill / divisor.
    public static float SkillEfficiency(CharacterSheet s, SkillType skill, GatheringConfig g)
    {
        float divisor = g.skillToEfficiencyDivisor > 0f ? g.skillToEfficiencyDivisor : 100f;
        return 1f + s.GetSkill(skill) / divisor;
    }

    /// Harvest multiplier from the character's tool for this resource (1 = no help).
    public static float ToolEfficiency(CharacterSheet s, ResourceType type, ConfigDatabase cfg)
    {
        var tool = cfg.GetTool(s.tool);
        return tool.Helps(type) ? tool.efficiency : 1f;
    }

    /// Harvest one action's worth (at most maxAmount) of a resource from the
    /// tile and train the related skill. Returns the amount harvested (0 if none there).
    public static float Harvest(TileData tile, CharacterSheet s, ResourceType type, float efficiency, ConfigDatabase cfg,
                                float maxAmount = float.MaxValue)
    {
        if (maxAmount <= 0f) return 0f;
        if (tile == null) return 0f;
        var gathering = cfg.Individuals.gathering;

        foreach (var res in tile.resources)
        {
            if (res.resourceType != type || res.isDepleted) continue;

            var item        = cfg.GetItem(type);
            float perAction = item.gatherPerAction > 0f ? item.gatherPerAction : gathering.baseAmountPerAction;
            float want      = System.Math.Min(perAction * efficiency, maxAmount);
            float harvested = res.Harvest(System.Math.Min(want, res.quantity));
            // A tree cut down to almost nothing is felled; a young one leaves no stump.
            if (PlantRules.AfterHarvest(res, cfg.Plants.trees) == PlantRules.Felling.Gone) tile.resources.Remove(res);
            if (item.hasGatherSkill) s.ImproveSkill(item.parsedGatherSkill, gathering.skillGainPerAction);
            return harvested;
        }
        return 0f;
    }
}
