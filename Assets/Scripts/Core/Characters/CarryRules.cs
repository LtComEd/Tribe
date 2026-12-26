using System;

/// <summary>
/// Pure rules for carrying (species.json body, items.json weightKg/volumeL):
///
///   comfortable limit   kg = max(minCarryKg, carryKg + STR mod × carryKgPerStrMod)
///                       litres = carryLitres + the tool's carryLitres
///                       both × body weight / adult weight for children
///   load                the larger of kg / kg limit and litres / litre limit
///                       (1 = at the comfortable limit)
///   overloaded          up to overloadMax × the limits can be carried, at
///                       1 − (load − 1) × overloadSlowdown of normal speed,
///                       never below minLoadSpeed
///
/// So a parent can carry a baby and a hunter a heavy catch — just slower.
/// </summary>
public static class CarryRules
{
    /// Body weight: grows evenly from birth weight to adult weight until adultAge.
    public static float BodyWeightKg(CharacterSheet s)
    {
        var sp   = s.Species;
        var body = sp.body;
        if (sp.adultAge <= 0f || s.age >= sp.adultAge) return body.adultWeightKg;
        return MathUtil.Lerp(body.birthWeightKg, body.adultWeightKg, Math.Max(0f, s.age) / sp.adultAge);
    }

    /// Share of adult strength and size (1 for adults).
    public static float GrowthShare(CharacterSheet s)
    {
        float adult = s.Species.body.adultWeightKg;
        return adult > 0f ? Math.Min(1f, BodyWeightKg(s) / adult) : 1f;
    }

    public static float LimitKg(CharacterSheet s)
    {
        var body = s.Species.body;
        return Math.Max(body.minCarryKg, body.carryKg + s.StrMod * body.carryKgPerStrMod) * GrowthShare(s);
    }

    public static float LimitLitres(CharacterSheet s, ConfigDatabase cfg)
    {
        return (s.Species.body.carryLitres + cfg.GetTool(s.tool).carryLitres) * GrowthShare(s);
    }

    public static float CargoKg(Cargo cargo, ConfigDatabase cfg)
    {
        float kg = 0f;
        foreach (var t in cargo.Types) kg += cargo.Get(t) * cfg.GetItem(t).weightKg;
        return kg;
    }

    public static float CargoLitres(Cargo cargo, ConfigDatabase cfg)
    {
        float l = 0f;
        foreach (var t in cargo.Types) l += cargo.Get(t) * cfg.GetItem(t).volumeL;
        return l;
    }

    /// Load as a share of the comfortable limit (1 = at the limit).
    public static float Load(float kg, float litres, float limitKg, float limitLitres)
    {
        float byWeight = limitKg > 0f ? kg / limitKg : (kg > 0f ? float.MaxValue : 0f);
        float bySize   = limitLitres > 0f ? litres / limitLitres : (litres > 0f ? float.MaxValue : 0f);
        return Math.Max(byWeight, bySize);
    }

    /// Walking speed multiplier for a load.
    public static float SpeedFactor(float load, BodyConfig body)
    {
        if (load <= 1f) return 1f;
        return Math.Max(body.minLoadSpeed, 1f - (load - 1f) * body.overloadSlowdown);
    }

    /// Units of an item that still fit before the load reaches `maxLoad`
    /// (1 = the comfortable limit, overloadMax = the most that can be carried).
    public static float UnitsThatFit(float kg, float litres, float limitKg, float limitLitres,
                                     ItemConfig item, float maxLoad)
    {
        float byWeight = item.weightKg > 0f ? (maxLoad * limitKg - kg) / item.weightKg : float.MaxValue;
        float bySize   = item.volumeL  > 0f ? (maxLoad * limitLitres - litres) / item.volumeL : float.MaxValue;
        return Math.Max(0f, Math.Min(byWeight, bySize));
    }
}
