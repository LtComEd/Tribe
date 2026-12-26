using System;
using System.Collections.Generic;

/// <summary>
/// When hungry, people prefer to eat at home or by the camp fire, if it is
/// near: at most meals.homeOrFireWithinHours' walk (homeOrFireWithinHoursWorking
/// in work time). In this order: at home, from its stock; by the camp fire,
/// their packed meals or food lying there; walk home (EatAtHome) if near and
/// it has food to eat; walk to the camp fire (EatAt) if near and they have
/// meals or food lies there; eat their packed meals where they are; food
/// being carried; at a food pile or food on the ground when standing there;
/// walk to the nearest such place (EatAt); home or the camp fire
/// however far; walk to wild food (Forage). At home or at a pile people eat
/// until they are full (thresholds.eatUntil), and pack food for the day
/// (meals.carryDays of hunger, for them and a carried child) — also when they
/// merely stand at such a place and their meals run short. Before there is a
/// camp fire the settlers' food is at hand (Goods.AtHand).
/// </summary>
public class FoodBehaviour : IBrainBehaviour
{
    private readonly BrainAgent _a;

    public FoodBehaviour(BrainAgent agent) { _a = agent; }

    public bool TryStart()
    {
        var cfg = _a.Config;
        // A carrier whose little one is hungry and who has nothing packed to
        // feed it goes for food as if hungry themselves.
        if (_a.Sheet.Hunger >= cfg.thresholds.seekFood && !ChildNeedsFood())
        {
            PackHereIfShort();   // standing at home or a pile anyway: take the day's food along
            return false;
        }

        _a.SetState(BrainState.SeekingFood);

        var home = _a.Home;
        if (_a.IsAt(home) && TryEatAtHome(home)) return true;
        var fire = _a.Sim.Goods.DumpSite;
        if (IsByTheFire(fire, _a.Body.TilePosition) && TryEatByTheFire()) return true;
        float reach = _a.TimingAllows(TaskTiming.Work) ? cfg.meals.homeOrFireWithinHoursWorking : cfg.meals.homeOrFireWithinHours;
        if (TryGoHomeToEat(home, reach)) return true;
        if (TryGoToTheFireToEat(fire, reach)) return true;
        if (TryEatMeals()) return true;
        if (TryEatFromCargo()) return true;
        if (TryEatHere()) return true;
        if (TryWalkToFood()) return true;
        // Nothing nearer: home or the camp fire after all, however far.
        if (TryGoHomeToEat(home, float.MaxValue)) return true;
        if (TryGoToTheFireToEat(fire, float.MaxValue)) return true;

        // Forage: try each food type in config order, skipping unreachable tiles.
        foreach (var target in cfg.foraging.targets)
            if (_a.TryWalkToResource(target.parsed, target.searchRadius, BrainTask.Forage))
                return true;

        if (_a.Sheet.Hunger < cfg.thresholds.starvingAlarm)
            _a.Note(LogCategory.Food, "food.starving", _a.Sheet.FullName + " is starving and cannot find food!");

        return false;
    }

    /// Standing at the dump or a food pile (or the dump is at hand): eat
    /// there until full. Instant.
    bool TryEatHere()
    {
        var source = SourceHere();
        return source != null && EatUntilFull(source);
    }

    /// Where food can be taken right here: the settlers' goods at hand, or the
    /// place (pile, ground, camp fire) on or next to this tile; null if none.
    System.Func<ResourceType, float, List<Lot>> SourceHere()
    {
        var goods = _a.Sim.Goods;
        if (goods.AtHand) return _a.Sim.Dump.TakeLots;
        var at = goods.PlaceAt(_a.Body.TilePosition, goods.Foods());
        if (at == null) return null;
        var place = at.Value;
        return (t, max) => goods.TakeFrom(place, t, max);
    }

    bool ChildNeedsFood()
    {
        if (_a.Meals.Total > Cargo.Epsilon) return false;
        foreach (var child in _a.Sim.Carrying.CarriedBy(_a.Sheet.id))
            if (child.Sheet.Hunger < _a.Config.thresholds.seekFood) return true;
        return false;
    }

    /// Not hungry, but at home or a place with food and short of meals: pack.
    void PackHereIfShort()
    {
        if (MealsShort() <= Cargo.Epsilon) return;
        var home = _a.Home;
        if (_a.IsAt(home)) Pack(home.TakeStoredLots);
        if (MealsShort() <= Cargo.Epsilon) return;
        var source = SourceHere();
        if (source != null) Pack(source);
    }

    /// Hunger the packed meals still lack for meals.carryDays: own daily
    /// hunger plus that of the children carried, less what is packed.
    public float MealsShort()
    {
        float days = _a.Config.meals.carryDays;
        if (days <= 0f) return 0f;
        float need = FoodSupplyRules.DailyHunger(_a.Sheet, _a.Sheet.Species);
        foreach (var child in _a.Sim.Carrying.CarriedBy(_a.Sheet.id))
            need += FoodSupplyRules.DailyHunger(child.Sheet, child.Sheet.Species);
        float have = 0f;
        foreach (var f in _a.Sim.Config.FoodsByNutrition) have += _a.Meals.Get(f.parsedType) * f.nutrition;
        return Math.Max(0f, need * days - have);
    }

    /// Pack food from this source until the day is covered: best food first.
    void Pack(System.Func<ResourceType, float, List<Lot>> take)
    {
        foreach (var f in _a.Sim.Config.FoodsByNutrition)
        {
            float short_ = MealsShort();
            if (short_ <= Cargo.Epsilon || f.nutrition <= 0f) break;
            _a.Meals.Add(f.parsedType, take(f.parsedType, short_ / f.nutrition));
        }
    }

    /// Eat the packed food until full (or it's gone). Instant.
    /// Hourly, whatever they are doing: hungry (below thresholds.seekFood)
    /// with packed meals, eat them until full without stopping. Keeps a
    /// hauler or builder on a long walk from going hungry with food in the bag.
    public void SnackOnTheWay()
    {
        if (_a.Sheet.Hunger >= _a.Config.thresholds.seekFood || _a.Meals.Total <= Cargo.Epsilon) return;
        if (_a.Sim.Carrying.IsCarryAge(_a.Sheet)) return;
        int guard = 0;
        while (_a.Sheet.Hunger < _a.Config.thresholds.eatUntil && guard++ < 50)
            if (!FoodRules.EatBest(_a.Sheet, _a.Sim.Config, _a.Meals.Take)) break;
    }

    bool TryEatMeals()
    {
        bool ate = false;
        int guard = 0;
        while (_a.Sheet.Hunger < _a.Config.thresholds.eatUntil && guard++ < 50)
        {
            if (!FoodRules.EatBest(_a.Sheet, _a.Sim.Config, _a.Meals.Take)) break;
            ate = true;
        }
        if (ate) _a.RequestDecision();
        return ate;
    }

    /// Walk to the nearest dump or stockpile with food to eat there.
    bool TryWalkToFood()
    {
        var goods = _a.Sim.Goods;
        if (goods.AtHand) return false;
        var c = goods.NearestWith(goods.Foods(), _a.Body.TilePosition);
        return c != null && _a.StartTask(c.Value.Mark(BrainTask.EatAt(c.Value.Position, -1)));
    }

    /// EatAt task finished: eat here until full, if there is still food.
    public void CompleteEatAt(BrainTask task)
    {
        var goods = _a.Sim.Goods;
        var c = goods.PlaceOf(task);
        if (!c.OnGround && goods.IsDump(c.building))
        {
            if (TryEatByTheFire())
                _a.Note(LogCategory.Food, "food.ate", _a.Sheet.FullName + " ate by the camp fire. (Hunger: " + _a.Sheet.Hunger.ToString("F0") + ")");
            return;
        }
        if (!c.OnGround && !goods.IsContainer(c.building)) return;
        if (EatUntilFull((t, max) => goods.TakeFrom(c, t, max)))
            _a.Note(LogCategory.Food, "food.ate", _a.Sheet.FullName + " ate " + (c.OnGround ? "food lying on the ground"
                                                             : "at the " + _a.Sim.Construction.Catalog.Get(c.building.buildingType).displayName)
                   + ". (Hunger: " + _a.Sheet.Hunger.ToString("F0") + ")");
    }

    /// Eat the best food this source has until full (thresholds.eatUntil) or
    /// it runs out, then pack the day's meals from it. False if there was
    /// nothing to eat.
    bool EatUntilFull(System.Func<ResourceType, float, List<Lot>> take)
    {
        bool ate = false;
        int guard = 0;
        System.Func<ResourceType, float, float> eat = (t, max) => Lots.Sum(take(t, max));
        while (_a.Sheet.Hunger < _a.Config.thresholds.eatUntil && guard++ < 50)
        {
            if (!FoodRules.EatBest(_a.Sheet, _a.Sim.Config, eat)) break;
            ate = true;
        }
        float before = _a.Meals.Total;
        Pack(take);                                   // also for a carried child when not hungry
        bool packed = _a.Meals.Total > before + Cargo.Epsilon;
        if (ate || packed) _a.RequestDecision();      // eating takes no time — decide again next tick
        return ate || packed;
    }

    /// Eat one unit of the best food being carried. Instant.
    bool TryEatFromCargo()
    {
        if (!FoodRules.EatBest(_a.Sheet, _a.Sim.Config, _a.Cargo.Take)) return false;
        _a.RequestDecision();
        return true;
    }

    bool TryEatAtHome(BuildingData home)
    {
        return EatUntilFull(home.TakeStoredLots);
    }

    bool TryGoHomeToEat(BuildingData home, float reachHours)
    {
        // Only for food that can be eaten now: raw meat or wheat waiting to be
        // cooked doesn't feed anyone (and standing at home, there's no walk).
        if (home == null || _a.IsAt(home) || _a.Sim.Housing.EdibleStored(home) <= 0f) return false;
        if (_a.WalkHours(_a.Body.TilePosition, home.NearestTileTo(_a.Body.TilePosition)) > reachHours) return false;
        return _a.StartTask(BrainTask.EatAtHome(home.position, home.id));
    }

    /// By the camp fire: within 3 tiles of it.
    static bool IsByTheFire(BuildingData fire, GridPos at)
    {
        return fire != null && fire.DistanceTo(at) <= 3;
    }

    /// Food to be had by the camp fire: packed meals, or food lying there.
    bool FoodByTheFire(BuildingData fire)
    {
        if (_a.Meals.Total > Cargo.Epsilon) return true;
        var goods = _a.Sim.Goods;
        foreach (var f in goods.Foods()) if (goods.AmountAt(GoodsPlace.Of(fire), f) > Cargo.Epsilon) return true;
        return false;
    }

    bool TryGoToTheFireToEat(BuildingData fire, float reachHours)
    {
        if (fire == null || !FoodByTheFire(fire)) return false;
        if (_a.WalkHours(_a.Body.TilePosition, fire.position) > reachHours) return false;
        return _a.StartTask(BrainTask.EatAt(fire.position, fire.id));
    }

    /// By the camp fire: the packed meals first, then food lying there (the
    /// settlers' goods), until full.
    bool TryEatByTheFire()
    {
        bool ate = TryEatMeals();
        if (_a.Sheet.Hunger < _a.Config.thresholds.eatUntil)
        {
            var goods = _a.Sim.Goods;
            var at = GoodsPlace.Of(goods.DumpSite);
            ate |= EatUntilFull((t, max) => goods.TakeFrom(at, t, max));
        }
        return ate;
    }

    /// EatAtHome task finished: eat, if this is still home and there is food.
    public void CompleteEatAtHome(BrainTask task)
    {
        var home = _a.Home;
        if (home == null || home.id != task.buildingId) return;
        if (TryEatAtHome(home))
            _a.Note(LogCategory.Food, "food.ate", _a.Sheet.FullName + " ate at home. (Hunger: " + _a.Sheet.Hunger.ToString("F0") + ")");
    }

    /// Forage task finished: eat whatever food is on this tile.
    public void CompleteForage()
    {
        float gathered = 0f;
        foreach (var target in _a.Config.foraging.targets)
            gathered += _a.Gather(target.parsed, 1f);

        if (gathered <= 0f) return;
        NeedsRules.Eat(_a.Sheet, gathered * _a.Config.foraging.rawNutritionPerUnit);
        _a.Note(LogCategory.Food, "food.foraged", _a.Sheet.FullName + " foraged and ate. (Hunger: " + _a.Sheet.Hunger.ToString("F0") + ")");
    }
}
