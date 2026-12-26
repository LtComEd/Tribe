using System;

/// <summary>
/// Pure formulas for recipes (items.json "recipes"): how much input an hour
/// of work uses, given what is there, and what comes out.
/// </summary>
public static class ProductionRules
{
    /// Input one hour uses: inputPerHour × efficiency, limited by the input
    /// at hand and by the firewood its woodPerInput needs.
    public static float InputForHour(RecipeConfig r, float efficiency, float inputAvailable, float woodAvailable)
    {
        float amount = Math.Min(r.inputPerHour * Math.Max(0f, efficiency), Math.Max(0f, inputAvailable));
        if (r.woodPerInput > 0f) amount = Math.Min(amount, Math.Max(0f, woodAvailable) / r.woodPerInput);
        return Math.Max(0f, amount);
    }

    public static float OutputFor(RecipeConfig r, float input) { return input * r.outputPerInput; }

    public static float WoodFor(RecipeConfig r, float input)   { return input * r.woodPerInput; }

    /// Work speed from skill and tool: (1 + skill / divisor) × tool efficiency on the input.
    public static float Efficiency(RecipeConfig r, CharacterSheet worker, ConfigDatabase cfg)
    {
        if (worker == null) return 1f;
        float e = r.hasSkill ? GatheringRules.SkillEfficiency(worker, r.parsedSkill, cfg.Individuals.gathering) : 1f;
        return e * GatheringRules.ToolEfficiency(worker, r.parsedInput, cfg);
    }
}
