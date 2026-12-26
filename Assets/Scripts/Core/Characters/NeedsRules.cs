/// <summary>
/// Pure rules for how needs change over time. No Unity objects, no globals —
/// everything comes in as parameters, so these can be unit-tested directly.
/// </summary>
public static class NeedsRules
{
    /// Apply one game-hour of need decay, stamina change, deprivation damage
    /// and hunger status effects. Does not kill — the caller checks CurrentHP.
    /// A sleeper loses no Rest and takes no exhaustion damage (SleepHour restores Rest).
    public static void ApplyHour(CharacterSheet s, bool isMoving, bool isAsleep, SpeciesConfig species, NeedThresholds thresholds)
    {
        var decay = species.needsDecay;

        float hungerDecay = s.AgeGroup == AgeGroup.Child ? decay.hungerChild : decay.hunger;
        if (s.isPregnant && species.reproduction.pregnancyHungerMultiplier > 0f)
            hungerDecay *= species.reproduction.pregnancyHungerMultiplier;
        float restDecay   = isAsleep ? 0f : isMoving ? decay.restMoving : decay.restIdle;

        s.Hunger = System.Math.Max(0f, s.Hunger - hungerDecay);
        s.Rest   = System.Math.Max(0f, s.Rest   - restDecay);
        s.Social = System.Math.Max(0f, s.Social - decay.social);
        s.Safety = System.Math.Min(100f, s.Safety + decay.safetyRecover);   // fear fades

        if (isMoving) s.Stamina = System.Math.Max(0f, s.Stamina - decay.staminaDrainMoving);
        else          s.Stamina = System.Math.Min(s.MaxStamina, s.Stamina + decay.staminaRecoverIdle);

        if (s.Hunger <= 0f) s.CurrentHP -= species.damage.starvationPerHour;
        if (s.Rest   <= 0f && !isAsleep) s.CurrentHP -= species.damage.exhaustionPerHour;

        UpdateHungerStatus(s, thresholds);
    }

    public static void UpdateHungerStatus(CharacterSheet s, NeedThresholds thresholds)
    {
        s.RemoveStatus(StatusEffect.Hungry);
        s.RemoveStatus(StatusEffect.Starving);
        if (s.Hunger < thresholds.hungryStatus)   s.AddStatus(StatusEffect.Hungry);
        if (s.Hunger < thresholds.starvingStatus) s.AddStatus(StatusEffect.Starving);
    }

    /// Restore hunger by eating, capped at 100.
    public static void Eat(CharacterSheet s, float nutrition)
    {
        s.Hunger = System.Math.Min(100f, s.Hunger + nutrition);
    }

    /// One hour of sleep: restores rest and stamina.
    public static void SleepHour(CharacterSheet s, SleepConfig sleep)
    {
        s.Rest    = System.Math.Min(100f, s.Rest + sleep.restPerHour);
        s.Stamina = System.Math.Min(s.MaxStamina, s.Stamina + sleep.staminaPerHour);
    }
}
