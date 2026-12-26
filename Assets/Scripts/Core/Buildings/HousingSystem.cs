using System;
using System.Collections.Generic;

/// <summary>
/// Homes and the people living in them.
///
///   • Households (daily, and when a home is finished): a hut takes 4 adults
///     and 8 people in all (adultLimit, occupantLimit) — usually grandparents,
///     their child with a partner, and their children. Grandparents move to a
///     home of their own when the children need their room; a grown child
///     with a partner moves out to their own home; parents past elderAge whose
///     children are all grown may move in with one of them. The homeless move
///     in with their partner, their parents, into an empty home, or wherever
///     there is room. Moving out waits for an empty home (HomesWanted tells the
///     planner how many to build).
///   • Heating (hourly): a home with a fireplace burns wood from its own stock
///     while at least one tenant is inside, as much as the outdoor
///     temperature calls for (HouseRules). What it can pay for is stored in
///     BuildingData.heatingC and read by TemperatureModel.
///   • Supplies: a home aims for food per tenant and firewood for a cold night
///     (HouseRules targets); tenants eat from it when home and restock it —
///     picked up at the dump or a stockpile, carried home, put away
///     (HomeBehaviour: PickUp, Deliver).
///   • Cooking (hourly): a tenant at home cooks the home's recipes (raw meat
///     → cooked meat in a Hut) from its stock, burning its firewood.
///   • The dead are removed.
///
/// Who lives where is BuildingData.occupantIds — saved with the building —
/// so this class holds no state of its own. Moving in and out and the
/// households are in HousingSystem.Households.cs.
/// </summary>
public partial class HousingSystem
{
    private readonly SimulationContext _ctx;
    private readonly HousingConfig     _cfg;

    public HousingSystem(SimulationContext ctx)
    {
        _ctx = ctx;
        _cfg = ctx.Config.Individuals.housing;
        ctx.Construction.BuildingCompleted += OnBuildingCompleted;
        ctx.Tribe.MemberDied += OnMemberDied;
    }

    BuildingDefinition Def(BuildingData b) { return _ctx.Construction.Catalog.Get(b.buildingType); }

    public bool IsHome(BuildingData b) { return b != null && b.isConstructed && Def(b).dwelling; }

    /// Finished dwellings, by id (a stable order keeps runs reproducible).
    public List<BuildingData> Homes()
    {
        var list = new List<BuildingData>();
        foreach (var b in _ctx.Grid.Buildings) if (IsHome(b)) list.Add(b);
        list.Sort((x, y) => x.id.CompareTo(y.id));
        return list;
    }

    /// The home this character lives in, or null.
    public BuildingData HomeOf(int characterId)
    {
        foreach (var b in _ctx.Grid.Buildings)
            if (b.occupantIds.Contains(characterId) && IsHome(b)) return b;
        return null;
    }

    /// Anyone living here standing inside right now?
    public bool AnyoneHome(BuildingData home)
    {
        foreach (int id in home.occupantIds)
        {
            var c = _ctx.Tribe.FindMember(id);
            if (c != null && home.Contains(c.Body.TilePosition)) return true;
        }
        return false;
    }

    // ── Hourly: heating ──────────────────────────────────────────────────────

    public void OnHour()
    {
        var temperature = _ctx.Senses.Temperature;
        foreach (var home in Homes())
        {
            var def = Def(home);
            if (!def.HasFireplace || !AnyoneHome(home)) { home.heatingC = 0f; continue; }

            float outdoor = temperature.OutdoorC(home.position);
            float burned  = home.TakeStored(ResourceType.Wood, HouseRules.WoodPerHour(def, outdoor));
            home.heatingC = HouseRules.HeatFromWood(def, outdoor, burned);
        }
        foreach (var home in Homes()) Cook(home);
    }

    // ── Hourly: cooking ──────────────────────────────────────────────────────

    /// The home's recipes (cooking raw meat over the fire) for one hour, by the
    /// tenant at home best at the recipe's skill, from and into the home's
    /// stock, burning its firewood. Nothing happens with nobody home.
    public void Cook(BuildingData home)
    {
        foreach (var r in _ctx.Config.RecipesAt(home.buildingType))
        {
            if (r.hasWorker) continue;
            var cook = BestCookAtHome(home, r);
            if (cook == null) return;

            float input = ProductionRules.InputForHour(r, ProductionRules.Efficiency(r, cook.Sheet, _ctx.Config),
                                                       home.GetStored(r.parsedInput), home.GetStored(ResourceType.Wood));
            if (input <= 0f) continue;
            home.TakeStored(r.parsedInput, input);
            home.TakeStored(ResourceType.Wood, ProductionRules.WoodFor(r, input));
            home.AddStored(r.parsedOutput, ProductionRules.OutputFor(r, input));
            if (r.hasSkill) cook.Sheet.ImproveSkill(r.parsedSkill, r.skillGainPerHour);
            _ctx.EventLog.Note(LogCategory.Food, "food.cooked", About.Creature(cook.Id).AndBuilding(home.id).At(home.position), cook.Sheet.FullName + " cooked " + input.ToString("F1") + " " + r.parsedInput
                                + " at home (" + home.GetStored(r.parsedOutput).ToString("F0") + " " + r.parsedOutput + " in store).");
        }
    }

    Character BestCookAtHome(BuildingData home, RecipeConfig r)
    {
        Character best = null;
        foreach (int id in home.occupantIds)
        {
            var c = _ctx.Tribe.FindMember(id);
            if (c == null || !c.Sheet.isAlive || !home.Contains(c.Body.TilePosition)) continue;
            if (best == null || (r.hasSkill && c.Sheet.GetSkill(r.parsedSkill) > best.Sheet.GetSkill(r.parsedSkill)))
                best = c;
        }
        return best;
    }

    // ── Supplies ─────────────────────────────────────────────────────────────

    /// What a home keeps as food, in the order it is fetched: inputs of the
    /// home's own recipes first (raw meat to cook), then edible food, best first.
    public IList<ResourceType> HomeFoods(BuildingData home)
    {
        List<ResourceType> list;
        if (_homeFoods.TryGetValue(home.buildingType, out list)) return list.AsReadOnly();
        list = new List<ResourceType>();
        foreach (var r in _ctx.Config.RecipesAt(home.buildingType))
            if (!r.hasWorker && !list.Contains(r.parsedInput)) list.Add(r.parsedInput);
        foreach (var food in _ctx.Config.FoodsByNutrition)
            if (!list.Contains(food.parsedType)) list.Add(food.parsedType);
        _homeFoods[home.buildingType] = list;
        return list.AsReadOnly();
    }

    // HomeFoods per building type (from config, so it never changes).
    private readonly Dictionary<BuildingType, List<ResourceType>> _homeFoods = new Dictionary<BuildingType, List<ResourceType>>();

    bool Cooks(BuildingData home)
    {
        foreach (var r in _ctx.Config.RecipesAt(home.buildingType)) if (!r.hasWorker) return true;
        return false;
    }

    /// All food in the home (including raw food to cook), in units.
    public float FoodStored(BuildingData home)
    {
        float sum = 0f;
        foreach (var food in HomeFoods(home)) sum += home.GetStored(food);
        return sum;
    }

    /// Food in the home that can be eaten as it is (not raw meat or wheat).
    public float EdibleStored(BuildingData home)
    {
        float sum = 0f;
        foreach (var food in _ctx.Config.FoodsByNutrition) sum += home.GetStored(food.parsedType);
        return sum;
    }

    public float FoodTarget(BuildingData home)
    {
        return HouseRules.FoodTarget(Def(home), home.occupantIds.Count, _cfg.foodPerTenant);
    }

    /// Firewood for a cold night's heating — and, in a home that cooks, at
    /// least housing.cookingWood — capped by the woodpile.
    public float WoodTarget(BuildingData home)
    {
        var def = Def(home);
        float coldNight = _ctx.Senses.Temperature.NightOutdoorC(home.position);
        float target = HouseRules.WoodTarget(def, coldNight, _cfg.woodTargetHours);
        if (Cooks(home)) target = Math.Max(target, Math.Min(def.woodCapacity, _cfg.cookingWood));
        return target;
    }

    /// Eat one unit of the best food in the home. False if there is none.
    public bool TryEatAtHome(BuildingData home, CharacterSheet eater)
    {
        return FoodRules.EatBest(eater, _ctx.Config, home.TakeStored);
    }

    /// Food or wood low, and enough of it in the dump and the stockpiles to be worth a trip?
    public bool NeedsSupplies(BuildingData home)
    {
        return FoodWanted(home) >= MinTrip() || WoodWanted(home) >= MinTrip();
    }

    /// Firewood is the emptier stock (and worth a trip), so fetch that first?
    public bool WoodFirst(BuildingData home)
    {
        bool wood = WoodWanted(home) >= MinTrip(), food = FoodWanted(home) >= MinTrip();
        if (wood != food) return wood;
        return HouseRules.FillRatio(home.GetStored(ResourceType.Wood), WoodTarget(home))
             < HouseRules.FillRatio(FoodStored(home), FoodTarget(home));
    }

    /// Take what the home is missing from `from` (the settlers' goods, a
    /// stockpile, a pile on the ground; null: the settlers' goods) into `cargo`: wood
    /// and/or food, the emptier first. `room(type)` says how many more units of
    /// it the carrier can take now (by weight and size). Returns the units taken.
    public float PickUp(BuildingData home, Cargo cargo, Func<ResourceType, float> room, bool wood, bool food,
                        GoodsPlace? from = null)
    {
        bool woodFirst = WoodFirst(home);
        float taken = 0f;
        if (wood && woodFirst)  taken += PickUpWood(home, cargo, room, from);
        if (food)               taken += PickUpFood(home, cargo, room, from);
        if (wood && !woodFirst) taken += PickUpWood(home, cargo, room, from);
        return taken;
    }

    /// Put carried food and firewood away, up to the home's capacities.
    /// Anything that doesn't fit stays in the cargo. Returns the units stored.
    public float Deliver(BuildingData home, Cargo cargo)
    {
        var def = Def(home);
        float stored = 0f;
        float woodRoom = Math.Max(0f, def.woodCapacity - home.GetStored(ResourceType.Wood));
        stored += Move(cargo, home, ResourceType.Wood, woodRoom);

        foreach (var food in HomeFoods(home))
            stored += Move(cargo, home, food, Math.Max(0f, def.foodCapacity - FoodStored(home) - home.spoiled));
        return stored;
    }

    // Carried goods into the home, keeping their batches (spoiling days).
    static float Move(Cargo cargo, BuildingData home, ResourceType type, float max)
    {
        var lots = cargo.TakeLots(type, max);
        home.AddStored(type, lots);
        return Lots.Sum(lots);
    }

    /// Pick up from the dump and put away in one go (no walking): up to `carry` units.
    public float Restock(BuildingData home, float carry)
    {
        var cargo = new Cargo();
        PickUp(home, cargo, t => Math.Max(0f, carry - cargo.Total), true, true);
        return Deliver(home, cargo);
    }

    float MinTrip() { return Math.Max(_cfg.minCarry, 0.001f); }

    /// Food worth fetching now: the gap to the target once below the restock
    /// line, limited by what the dump and the stockpiles hold and the pantry.
    float FoodWanted(BuildingData home)
    {
        // Spoiled food takes up the larder until it's cleared away.
        float have = FoodStored(home) + home.spoiled, target = FoodTarget(home);
        if (!HouseRules.NeedsRestock(have, target, _cfg.restockBelow)) return 0f;
        float available = 0f;
        foreach (var food in HomeFoods(home)) available += _ctx.Goods.Amount(food);
        return Math.Min(target - have, available);
    }

    float WoodWanted(BuildingData home)
    {
        float have = home.GetStored(ResourceType.Wood), target = WoodTarget(home);
        if (!HouseRules.NeedsRestock(have, target, _cfg.restockBelow)) return 0f;
        return Math.Min(target - have, _ctx.Goods.Amount(ResourceType.Wood));
    }

    float PickUpWood(BuildingData home, Cargo cargo, Func<ResourceType, float> room, GoodsPlace? from)
    {
        float gap = Math.Max(0f, WoodTarget(home) - home.GetStored(ResourceType.Wood) - cargo.Get(ResourceType.Wood));
        return Transfer(ResourceType.Wood, Math.Min(room(ResourceType.Wood), gap), cargo, from);
    }

    float PickUpFood(BuildingData home, Cargo cargo, Func<ResourceType, float> room, GoodsPlace? from)
    {
        float carried = 0f;
        foreach (var food in HomeFoods(home)) carried += cargo.Get(food);
        float gap   = Math.Max(0f, FoodTarget(home) - FoodStored(home) - carried);
        float taken = 0f;
        foreach (var food in HomeFoods(home))
        {
            float want = Math.Min(room(food), gap - taken);
            if (gap - taken <= 0f) break;
            if (want <= 0f) continue;
            taken += Transfer(food, want, cargo, from);
        }
        return taken;
    }

    // From this container (null: the dump), batches and all.
    float Transfer(ResourceType type, float want, Cargo cargo, GoodsPlace? from)
    {
        if (want <= 0f) return 0f;
        var lots = from != null ? _ctx.Goods.TakeFrom(from.Value, type, want) : _ctx.Dump.TakeLots(type, want);
        cargo.Add(type, lots);
        return Lots.Sum(lots);
    }
}
