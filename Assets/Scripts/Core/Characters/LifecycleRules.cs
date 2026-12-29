/// <summary>
/// Pure rules for healing, pregnancy, aging and natural death.
/// Random rolls are passed in (0..1) so tests can force outcomes.
/// </summary>
public static class LifecycleRules
{
    /// Heal a little each day if well fed and rested: sharePerWeek of full health
    /// in 7 played days. Health is in whole points, so parts add up in s.Healing.
    public static void ApplyDailyHealing(CharacterSheet s, SpeciesConfig species)
    {
        var heal = species.dailyHealing;
        if (s.Hunger > heal.minHunger && s.Rest > heal.minRest && s.Thirst < 50f)   // parched people don't heal
            s.Healing += s.MaxHP * heal.sharePerWeek / 7f;
        int points = (int)(s.Healing + 0.0001f);
        s.CurrentHP = System.Math.Min(s.MaxHP, s.CurrentHP + points);
        s.Healing  -= points;
        if (s.CurrentHP < s.MaxHP) return;
        s.Healing = 0f;
        s.RemoveStatus(StatusEffect.Wounded);   // healed (e.g. after childbirth)
    }

    /// Advance pregnancy by `calendarDays` (pregnancyDays are calendar days,
    /// so 270 is 9 months at any year length). Returns true when the baby is due.
    public static bool AdvancePregnancy(CharacterSheet s, SpeciesConfig species, int calendarDays = 1)
    {
        if (!s.isPregnant) return false;
        float days = System.Math.Max(1f, species.reproduction.pregnancyDays);
        s.pregnancyProgress += calendarDays / days;
        return s.pregnancyProgress >= 1f;
    }

    /// Chance (0..1) that the mother dies giving birth. Higher CON lowers it.
    public static float ChildbirthDeathRisk(CharacterSheet mother, SpeciesConfig species)
    {
        var r = species.reproduction;
        return r.childbirthDeathRisk - mother.ConMod * r.childbirthRiskPerConMod;
    }

    /// One birthday: age +1 and apply stat changes.
    public static void ApplyBirthday(CharacterSheet s)
    {
        s.age += 1f;
        s.ApplyAgingEffects();
    }

    /// A lifespan in years from uniform rolls (0..1): triangular between
    /// lifeExpectancy + spread.min and + spread.max, most likely lifeExpectancy.
    public static float Lifespan(AgingConfig a, float roll)
    {
        float lo = a.lifeExpectancy + a.lifespanSpread.min, mode = a.lifeExpectancy, hi = a.lifeExpectancy + a.lifespanSpread.max;
        if (hi <= lo) return mode;
        float cut = (mode - lo) / (hi - lo);
        return roll < cut ? lo + (float)System.Math.Sqrt(roll * (hi - lo) * (mode - lo))
                          : hi - (float)System.Math.Sqrt((1f - roll) * (hi - lo) * (hi - mode));
    }

    /// A lifespan longer than `age` (someone who is already that old): drawn
    /// again until it is, so the spread above `age` keeps its shape. Past the
    /// longest lifespan, within the coming year.
    public static float LifespanBeyond(AgingConfig a, float age, IRandom rng)
    {
        for (int i = 0; i < 100; i++)
        {
            float span = Lifespan(a, rng.Value);
            if (span > age) return span;
        }
        return age + rng.Value;
    }

    /// Years lived, counting the days since the last birthday (dayOfYear: today).
    public static float YearsLived(CharacterSheet s, int dayOfYear)
    {
        int since = ((dayOfYear - s.birthDayOfYear) % GameCalendar.DaysPerYear + GameCalendar.DaysPerYear) % GameCalendar.DaysPerYear;
        return s.age + since / (float)GameCalendar.DaysPerYear;
    }

    /// True on the day their lifespan runs out.
    public static bool LifespanReached(CharacterSheet s, int dayOfYear)
    {
        return s.lifespanYears > 0f && YearsLived(s, dayOfYear) >= s.lifespanYears;
    }
}
