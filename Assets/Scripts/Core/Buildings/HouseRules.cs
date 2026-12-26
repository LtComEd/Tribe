using System;

/// <summary>
/// Pure formulas for homes: how warm it is inside, how much firewood the fire
/// burns, and how much food and wood a home aims to hold. No state — the
/// HousingSystem applies them every hour.
///
///   unheated indoor = outdoor + insulationC
///   heating needed  = max(0, heatingTargetC − unheated)     (0 without a fireplace)
///   wood per hour   = heating needed × woodPerDegreeHour
///   indoor          = unheated + heating actually paid for with wood
/// </summary>
public static class HouseRules
{
    public static float UnheatedIndoorC(BuildingDefinition def, float outdoorC)
    {
        return outdoorC + def.insulationC;
    }

    public static float IndoorC(BuildingDefinition def, float outdoorC, float heatingC)
    {
        return UnheatedIndoorC(def, outdoorC) + heatingC;
    }

    /// Degrees the fire must add to reach the target. 0 without a fireplace or when warm enough.
    public static float HeatingNeededC(BuildingDefinition def, float outdoorC)
    {
        if (!def.HasFireplace) return 0f;
        return Math.Max(0f, def.heatingTargetC - UnheatedIndoorC(def, outdoorC));
    }

    /// Wood one hour of full heating burns at this outdoor temperature.
    public static float WoodPerHour(BuildingDefinition def, float outdoorC)
    {
        return HeatingNeededC(def, outdoorC) * def.woodPerDegreeHour;
    }

    /// Degrees of heating `wood` buys for one hour (never more than needed).
    public static float HeatFromWood(BuildingDefinition def, float outdoorC, float wood)
    {
        if (!def.HasFireplace || wood <= 0f) return 0f;
        return Math.Min(HeatingNeededC(def, outdoorC), wood / def.woodPerDegreeHour);
    }

    /// Firewood to keep in stock: enough for `hours` of heating at a cold
    /// (night) outdoor temperature, capped by the woodpile.
    public static float WoodTarget(BuildingDefinition def, float coldOutdoorC, float hours)
    {
        return Math.Min(def.woodCapacity, WoodPerHour(def, coldOutdoorC) * Math.Max(0f, hours));
    }

    /// Food to keep in stock: a share per tenant, capped by the pantry.
    public static float FoodTarget(BuildingDefinition def, int tenants, float perTenant)
    {
        return Math.Min(def.foodCapacity, Math.Max(0, tenants) * Math.Max(0f, perTenant));
    }

    /// Below `restockBelow` (0-1) of a positive target?
    public static bool NeedsRestock(float have, float target, float restockBelow)
    {
        return target > 0f && have < target * restockBelow;
    }

    /// have / target, or 1 when nothing is wanted (for "which is emptier").
    public static float FillRatio(float have, float target)
    {
        return target > 0f ? have / target : 1f;
    }
}
