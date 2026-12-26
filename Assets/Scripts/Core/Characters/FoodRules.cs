using System;

/// <summary>
/// Eating: one unit of the most nutritious food a source can provide
/// (items.json nutrition, best first). A source gives what it has, up to one
/// unit; a part unit (leftovers) feeds in proportion. Used for the tribe
/// store, the home's stock, what someone carries, and nursing.
/// </summary>
public static class FoodRules
{
    /// `take(type, max)` returns how much of `type` it handed over (0 … max).
    /// False if no source had any food.
    public static bool EatBest(CharacterSheet eater, ConfigDatabase cfg, Func<ResourceType, float, float> take)
    {
        foreach (var food in cfg.FoodsByNutrition)
        {
            float got = take(food.parsedType, 1f);
            if (got < Cargo.Epsilon) continue;
            NeedsRules.Eat(eater, food.nutrition * Math.Min(1f, got));
            return true;
        }
        return false;
    }
}
