using System.Collections.Generic;

/// <summary>Pure rules for wheat (individuals.json "farming").</summary>
public static class FarmingRules
{
    /// A farmer farms; so does a gatherer whose foraging skill and
    /// intelligence are both above the average of the tribe's adults.
    public static bool IsFarmer(CharacterSheet s, IEnumerable<CharacterSheet> adults)
    {
        if (s != null && s.currentJob == JobType.Farmer) return true;
        if (s == null || s.currentJob != JobType.Gatherer) return false;
        float skill = 0f, intel = 0f;
        int n = 0;
        foreach (var a in adults)
        {
            skill += a.GetSkill(SkillType.Foraging);
            intel += a.Intelligence;
            n++;
        }
        if (n == 0) return false;
        return s.GetSkill(SkillType.Foraging) > skill / n && s.Intelligence > intel / n;
    }

    /// Sowing time: one of the sowingMonths, never in winter.
    public static bool CanSow(int month, FarmingConfig c)
    {
        if (!GrowsIn(month) || c.sowingMonths == null) return false;
        foreach (int m in c.sowingMonths) if (m == month) return true;
        return false;
    }

    /// Wheat grows in every season but winter.
    public static bool GrowsIn(int month) { return GameCalendar.SeasonOf(month) != Season.Winter; }

    /// Fields to lay out for this many people.
    public static int FieldsFor(int population, FarmingConfig c)
    {
        return (population + c.peoplePerField - 1) / c.peoplePerField;
    }

    /// Wheat a person needs a day: hunger lost in a day over the nutrition of
    /// what one unit of wheat bakes into.
    public static float WheatPerPersonDay(float hungerPerDay, float breadNutrition, float breadPerWheat)
    {
        float perWheat = breadNutrition * breadPerWheat;
        return perWheat > 0f ? hungerPerDay / perWheat : 0f;
    }
}
