using System;
using System.Collections.Generic;

/// <summary>
/// How much food the tribe has, and which kinds are worth gathering now
/// (individuals.json "foodSupply"). Food is counted in hunger restored: what
/// is eaten as it is by its nutrition, raw goods by what their recipes make
/// of them (game → raw meat → cooked meat, wheat → bread). Counted are the
/// settlers' goods, the ground, every building's stock (homes, the butchery, …) and what
/// people carry.
///
/// A limited group (berries, meat) is gathered while there is other food only
/// up to its share of all food; the share rises as the food runs short
/// (FoodSupplyRules.Share). Meat also isn't hunted while the tribe has more
/// than it eats before it spoils. Nothing here is state: it is worked out
/// from the stocks each time it is asked.
/// </summary>
public class FoodSupply
{
    readonly SimulationContext _ctx;
    readonly Dictionary<ResourceType, float> _valuePerUnit = new Dictionary<ResourceType, float>();
    readonly Dictionary<ResourceType, float> _stock = new Dictionary<ResourceType, float>();
    float _total, _dailyNeed;

    public FoodSupply(SimulationContext ctx) { _ctx = ctx; }

    FoodSupplyConfig Cfg { get { return _ctx.Config.Individuals.foodSupply; } }

    /// Hunger restored by one unit, eaten or once cooked (0 = not food).
    public float ValuePerUnit(ResourceType type)
    {
        float v;
        if (_valuePerUnit.TryGetValue(type, out v)) return v;
        _valuePerUnit[type] = 0f;   // guards against recipe loops
        v = _ctx.Config.GetItem(type).nutrition;
        foreach (var r in _ctx.Config.Recipes)
            if (r.parsedInput == type)
                v = Math.Max(v, r.outputPerInput * ValuePerUnit(r.parsedOutput));
        _valuePerUnit[type] = v;
        return v;
    }

    /// All food the tribe has, in hunger restored.
    public float Total { get { Count(); return _total; } }   // (each counts afresh)

    /// Hunger everyone loses in a day.
    public float DailyNeed { get { Count(); return _dailyNeed; } }

    /// Days the food lasts everyone (infinite with nobody to feed).
    public float Days { get { Count(); return FoodSupplyRules.Days(_total, _dailyNeed); } }

    /// Food in this group, in hunger restored.
    public float ValueOf(FoodLimitConfig limit)
    {
        Count();
        return GroupValue(limit);
    }

    float GroupValue(FoodLimitConfig limit)
    {
        float v = 0f, amount;
        foreach (var t in limit.parsedItems)
            if (_stock.TryGetValue(t, out amount)) v += amount * ValuePerUnit(t);
        return v;
    }

    /// The share of all food this group may make up now.
    public float ShareNow(FoodLimitConfig limit)
    {
        Count();
        return FoodSupplyRules.Share(limit.share, FoodSupplyRules.Days(_total, _dailyNeed), Cfg.shortageDays);
    }

    /// Worth gathering this now? False if a limited group it belongs to is
    /// at its share of the food, or (meat) would spoil before it is eaten.
    public bool Wanted(ResourceType type)
    {
        bool counted = false;
        foreach (var limit in Cfg.limits)
        {
            if (Array.IndexOf(limit.parsedItems, type) < 0) continue;
            if (!counted) { Count(); counted = true; }
            float group = GroupValue(limit);
            float share = FoodSupplyRules.Share(limit.share, FoodSupplyRules.Days(_total, _dailyNeed), Cfg.shortageDays);
            if (!FoodSupplyRules.UnderShare(group, _total - group, share)) return false;
            if (limit.spoilLimit
                && !FoodSupplyRules.EatenBeforeSpoiling(group, _dailyNeed, limit.mealShare, ShelfLife(limit)))
                return false;
        }
        return true;
    }

    /// The shortest shelf life in the group, in played days (0 = keeps):
    /// people eat by the played day, shelf lives are set in calendar days.
    public int ShelfLife(FoodLimitConfig limit)
    {
        int days = 0;
        foreach (var t in limit.parsedItems)
        {
            int d = GameCalendar.CalendarDaysToWholePlayed(_ctx.Config.GetItem(t).shelfLifeDays);
            if (d > 0 && (days == 0 || d < days)) days = d;
        }
        return days;
    }

    void Count()
    {
        _stock.Clear();
        _total = 0f;
        _dailyNeed = 0f;

        foreach (var kv in _ctx.Dump.All) Add(kv.Key, kv.Value);
        foreach (var at in _ctx.Ground.Tiles)
            foreach (var kv in _ctx.Ground.PileAt(at).All) Add(kv.Key, kv.Value);
        foreach (var b in _ctx.Grid.Buildings)
            foreach (var kv in b.storage) Add(kv.Key, kv.Value);
        foreach (var m in _ctx.Tribe.Members)
        {
            if (m.Brain != null)
            {
                foreach (var kv in m.Brain.Cargo.All) Add(kv.Key, kv.Value);
                foreach (var kv in m.Brain.Meals.All) Add(kv.Key, kv.Value);
            }
            _dailyNeed += FoodSupplyRules.DailyHunger(m.Sheet, m.Sheet.Species);
        }
    }

    void Add(ResourceType type, float amount)
    {
        float per = ValuePerUnit(type);
        if (per <= 0f || amount <= 0f) return;
        float had;
        _stock.TryGetValue(type, out had);
        _stock[type] = had + amount;
        _total += amount * per;
    }
}

/// <summary>Pure formulas for FoodSupply.</summary>
public static class FoodSupplyRules
{
    public static float Days(float food, float dailyNeed)
    {
        return dailyNeed <= 0f ? float.PositiveInfinity : food / dailyNeed;
    }

    /// The base share while there are shortageDays of food or more, rising
    /// in step with the shortage to all of it when the food is gone.
    public static float Share(float baseShare, float days, float shortageDays)
    {
        if (shortageDays <= 0f || days >= shortageDays) return baseShare;
        float shortage = 1f - Math.Max(0f, days) / shortageDays;
        return baseShare + (1f - baseShare) * shortage;
    }

    /// May the group grow? Always if there is no other food (or the share is
    /// all of it); otherwise while group < share × (group + other).
    public static bool UnderShare(float group, float other, float share)
    {
        if (other <= Cargo.Epsilon || share >= 1f) return true;
        return group < share / (1f - share) * other;
    }

    /// Would more of it still be eaten before it spoils? The tribe eats
    /// mealShare of its daily hunger from the group, for shelfLifeDays.
    /// With nobody in the tribe there is no estimate, and no limit.
    public static bool EatenBeforeSpoiling(float group, float dailyNeed, float mealShare, int shelfLifeDays)
    {
        if (shelfLifeDays <= 0 || dailyNeed <= 0f) return true;   // keeps, or nobody counted yet
        return group < dailyNeed * mealShare * shelfLifeDays;
    }

    /// Hunger a creature loses in a day.
    public static float DailyHunger(CharacterSheet s, SpeciesConfig species)
    {
        var decay = species.needsDecay;
        float perHour = s.AgeGroup == AgeGroup.Child ? decay.hungerChild : decay.hunger;
        if (s.isPregnant && species.reproduction.pregnancyHungerMultiplier > 0f)
            perHour *= species.reproduction.pregnancyHungerMultiplier;
        return perHour * 24f;
    }
}
