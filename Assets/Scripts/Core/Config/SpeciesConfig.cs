// Data classes for species.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;

[Serializable] public class SpeciesFile { public SpeciesConfig[] species; }

[Serializable]
public class SpeciesConfig
{
    public string id;
    public string displayName;
    public AgeGroupConfig[] ageGroups;     // ordered youngest → oldest
    public float adultAge;
    public IntRange startingAge;
    public BodyConfig body;
    public InheritanceConfig inheritance;
    public NeedsDecayConfig needsDecay;
    public DamageConfig damage;
    public DailyHealingConfig dailyHealing;
    public ReproductionConfig reproduction;
    public AgingConfig aging;
    public NameLists names;
    public SpeciesSensesConfig senses;
}

[Serializable]
public class NameLists
{
    public string[] male;
    public string[] female;
    public string[] family;
}

/// How well a species perceives the world, and what temperature it sleeps well in.
[Serializable]
public class SpeciesSensesConfig
{
    public float hearingRange;          // tiles; a noise fades to nothing at this distance
    public float smellSensitivity;      // multiplier on scent strength
    public float perceptionPerWisMod;   // +/- per Wisdom modifier, for hearing and smell
    public float comfortMinC, comfortMaxC;
}

[Serializable]
public class AgeGroupConfig
{
    public string group;          // AgeGroup enum name
    public float  maxAge;         // exclusive upper bound
    public int    hpModifier;
    public float  moveModifier;
    [NonSerialized] public AgeGroup parsed;
}

[Serializable]
public class BodyConfig
{
    public int   baseHP, hpPerConMod, minHP;
    public float baseMoveSpeed, movePerDexMod, minMoveSpeed;
    public float tilesPerHourPerSpeed;   // walking: tiles per game hour per MovementSpeed point
    // Carrying (CarryRules): comfortable limits for an adult; children scale with body weight.
    public float carryKg, carryKgPerStrMod, minCarryKg;
    public float carryLitres;
    public float overloadMax;            // can carry up to this × the limits...
    public float overloadSlowdown;       // ...losing this much speed per 1.0 over the limit...
    public float minLoadSpeed;           // ...but never slower than this share of normal speed
    // Body weight: grows from birthWeightKg to adultWeightKg until adultAge.
    public float birthWeightKg, adultWeightKg;
    public float carriedUntilAge;        // younger children are carried by a parent
    public float baseStamina, staminaPerConMod;
    public int   statMin, statMax;
}

[Serializable] public class InheritanceConfig { public int statVariance; public float traitVariance; }

[Serializable]
public class NeedsDecayConfig
{
    public float hunger, hungerChild, restIdle, restMoving, social;
    public float safetyRecover;            // Safety regained an hour (alarms take it away)
    public float staminaRecoverIdle, staminaDrainMoving;
}



[Serializable] public class DamageConfig       { public int starvationPerHour; public int exhaustionPerHour; }
[Serializable] public class DailyHealingConfig { public float sharePerWeek; public float minHunger; public float minRest; }

[Serializable]
public class ReproductionConfig
{
    public float pregnancyDays;
    public float childbirthDeathRisk;
    public float childbirthRiskPerConMod;
    public float newbornHunger;
    public float birthCryLoudness;

    public FloatRange femaleFertileAge, maleFertileAge;
    public FloatRange femalePeakAge;           // a woman's main fertile years; outside them offPeakFactor of the chance
    public float      offPeakFactor;
    public float conceptionChancePerDay;
    public float conceptionChancePerConMod;   // added per CON modifier of each parent
    public float postpartumDays;              // no new pregnancy this soon after a birth
    public float pregnancyHungerMultiplier;   // hunger drains faster while pregnant
}

[Serializable]
public class AgingConfig
{
    public int   statChangePerStep;
    public int   elderStepEveryYears;
    public float      lifeExpectancy;       // years: the most likely lifespan
    public FloatRange lifespanSpread;       // years around it: { -10, +20 }
}
