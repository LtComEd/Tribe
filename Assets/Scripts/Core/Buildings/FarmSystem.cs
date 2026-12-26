using System;
using System.Collections.Generic;

/// <summary>
/// Wheat fields (FarmPlot buildings; individuals.json "farming"):
///   • A field is laid out by the planner as a site; a farmer sowing it
///     finishes it (no carpenter needed). Sowing takes seedPerField seed
///     (seed first, then wheat), picked up at the dump or a grain store, or
///     gathered as wild grain, brought in as many trips as it takes (60
///     wheat is more than one load): what is brought waits on the field
///     (BuildingData.seedSown) until it is enough.
///   • Each day a sown field grows by the calendar days passed, except in winter; after growDays it
///     is ripe: wheatPerHarvest wheat lies on its tiles, for anyone to harvest.
///   • Harvested bare, it waits to be sown again.
/// Holds no state: fields keep theirs (BuildingData.cropState, cropDays).
/// </summary>
public class FarmSystem
{
    private readonly SimulationContext _ctx;

    public FarmSystem(SimulationContext ctx) { _ctx = ctx; }

    FarmingConfig Cfg { get { return _ctx.Config.Individuals.farming; } }

    public static bool IsField(BuildingType type) { return type == BuildingType.FarmPlot; }

    /// The tribe's adults (for "above average").
    public List<CharacterSheet> Adults()
    {
        var list = new List<CharacterSheet>();
        foreach (var c in _ctx.Tribe.Members)
            if (c.IsAlive && c.Sheet.AgeGroup != AgeGroup.Child) list.Add(c.Sheet);
        return list;
    }

    public bool IsFarmer(CharacterSheet s) { return FarmingRules.IsFarmer(s, Adults()); }

    public bool AnyFarmer
    {
        get
        {
            var adults = Adults();
            foreach (var s in adults) if (FarmingRules.IsFarmer(s, adults)) return true;
            return false;
        }
    }

    /// Seed for sowing lying in the dump and the stockpiles: seed and wheat.
    public float SeedInStore
    {
        get { return _ctx.Goods.Amount(ResourceType.Seed) + _ctx.Goods.Amount(ResourceType.Wheat); }
    }

    /// What a farmer carries for sowing: seed and wheat.
    public static float SeedCarried(Cargo cargo) { return cargo.Get(ResourceType.Seed) + cargo.Get(ResourceType.Wheat); }

    public bool CanSowNow { get { return FarmingRules.CanSow(_ctx.Calendar.Month, Cfg); } }

    /// Does this field wait to be sown?
    public bool NeedsSowing(BuildingData b)
    {
        return b != null && IsField(b.buildingType) && b.cropState == CropState.None && !b.awaitingMaterials;
    }

    /// Seed still to bring for this field's sowing.
    public float SeedNeeded(BuildingData field)
    {
        return field == null ? 0f : Math.Max(0f, Cfg.seedPerField - field.seedSown);
    }

    /// Put the seed the farmer brought on the field (seed first, then wheat);
    /// once it is enough, the field is sown. True when sown. Nothing happens
    /// outside sowing time.
    public bool Sow(BuildingData field, CharacterSheet farmer, Cargo seed)
    {
        if (!NeedsSowing(field) || !CanSowNow) return false;
        float need = SeedNeeded(field);
        float put = seed.Take(ResourceType.Seed, need);
        if (put < need) put += seed.Take(ResourceType.Wheat, need - put);
        field.seedSown += put;
        if (SeedNeeded(field) > Cargo.Epsilon) return false;   // another trip
        field.seedSown = 0f;
        field.isConstructed = true;
        field.constructionProgress = 1f;
        field.cropState = CropState.Growing;
        field.cropDays = 0f;
        field.frostBitten = false;
        _ctx.EventLog.Note(LogCategory.Farming, "farm.sown", About.Building(field.id).AndCreature(farmer.id).At(field.position), farmer.FullName + " sowed the wheat field at " + field.position + ".");
        return true;
    }

    /// True on the first played day of frostMonth (stateless, so it holds after a load).
    public bool FrostToday
    {
        get { return Cfg.frostMonth >= 1 && _ctx.Calendar.Month == Cfg.frostMonth && _ctx.Calendar.DayIndex == 0; }
    }

    /// The frost: growing wheat will ripen with frostLoss less, ripe wheat
    /// still on the field loses that share now.
    void Frost()
    {
        float keep = 1f - Math.Max(0f, Math.Min(1f, Cfg.frostLoss));
        foreach (var b in _ctx.Grid.Buildings)
        {
            if (!IsField(b.buildingType)) continue;
            if (b.cropState == CropState.Growing && !b.frostBitten)
            {
                b.frostBitten = true;
                _ctx.EventLog.Note(LogCategory.Farming, "farm.frost", About.Building(b.id).At(b.position), "Frost hit the growing wheat at " + b.position + ": half the harvest is lost.");
            }
            else if (b.cropState == CropState.Ripe && WheatLeft(b) >= 1f)
            {
                foreach (var p in b.Footprint)
                    foreach (var r in _ctx.Grid.GetTile(p).resources)
                        if (r.resourceType == ResourceType.Wheat) r.quantity *= keep;
                _ctx.EventLog.Note(LogCategory.Farming, "farm.frost", About.Building(b.id).At(b.position), "Frost hit the ripe wheat still on the field at " + b.position + ": half of it is lost.");
            }
        }
    }

    public void OnDay()
    {
        if (FrostToday) Frost();
        bool grows = FarmingRules.GrowsIn(_ctx.Calendar.Month);
        foreach (var b in _ctx.Grid.Buildings)
        {
            if (!IsField(b.buildingType)) continue;
            if (b.cropState == CropState.Growing && grows)
            {
                b.cropDays += _ctx.Calendar.DaysAdvancedToday;   // growDays are calendar days: a season at any year length
                if (b.cropDays >= Cfg.growDays) Ripen(b);
            }
            else if (b.cropState == CropState.Ripe && WheatLeft(b) < 1f)
            {
                foreach (var p in b.Footprint) _ctx.Grid.GetTile(p).resources.RemoveAll(r => r.resourceType == ResourceType.Wheat);
                b.cropState = CropState.None;
                b.cropDays = 0f;
                _ctx.EventLog.Note(LogCategory.Farming, "farm.harvested", About.Building(b.id).At(b.position), "The wheat field at " + b.position + " has been harvested.");
            }
        }
    }

    void Ripen(BuildingData b)
    {
        int tiles = b.width * b.height;
        float harvest = Cfg.wheatPerHarvest * (b.frostBitten ? 1f - Math.Max(0f, Math.Min(1f, Cfg.frostLoss)) : 1f);
        b.frostBitten = false;
        foreach (var p in b.Footprint)
            _ctx.Grid.GetTile(p).resources.Add(new ResourceNode(ResourceType.Wheat, harvest / tiles, 0f));
        b.cropState = CropState.Ripe;
        _ctx.EventLog.Note(LogCategory.Farming, "farm.ripe", About.Building(b.id).At(b.position), "The wheat field at " + b.position + " is ripe.");
    }

    public float WheatLeft(BuildingData b)
    {
        float sum = 0f;
        foreach (var p in b.Footprint)
            foreach (var r in _ctx.Grid.GetTile(p).resources)
                if (r.resourceType == ResourceType.Wheat) sum += r.quantity;
        return sum;
    }

    /// Wheat one person eats in a day, as bread baked at home.
    public float WheatPerPersonDay()
    {
        // The tribe's own species (all members share it); hunger lost in a day.
        float hungerPerDay = 0f;
        foreach (var c in _ctx.Tribe.Members) { hungerPerDay = c.Sheet.Species.needsDecay.hunger * GameCalendar.HoursPerDay; break; }
        float breadPerWheat = 0f;
        foreach (var r in _ctx.Config.Recipes)
            if (r.parsedInput == ResourceType.Wheat) { breadPerWheat = r.outputPerInput; break; }
        return FarmingRules.WheatPerPersonDay(hungerPerDay, _ctx.Config.GetItem(ResourceType.Bread).nutrition, breadPerWheat);
    }

    /// Fields wanted for the tribe now.
    public int FieldsWanted() { return FarmingRules.FieldsFor(_ctx.Tribe.Population, Cfg); }

    /// Grain stores wanted: room for grainStorageDays (calendar days, till the
    /// next harvest) of wheat for everyone, eaten by the played day.
    public int GrainStoresWanted(float storeCapacity)
    {
        if (storeCapacity <= 0f) return 0;
        float wheat = _ctx.Tribe.Population * WheatPerPersonDay() * GameCalendar.CalendarDaysToPlayed(Cfg.grainStorageDays);
        return (int)Math.Ceiling(wheat / storeCapacity);
    }
}
