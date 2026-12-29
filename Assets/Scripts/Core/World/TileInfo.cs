using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// What the HUD shows for a clicked tile: terrain, temperature, what grows or
/// lies there and any building. Plain text lines, no Unity.
/// </summary>
public static class TileInfo
{
    public static List<string> Describe(SimulationContext ctx, GridPos pos)
    {
        var lines = new List<string>();
        var tile = ctx.Grid.GetTile(pos);
        if (tile == null) return lines;

        lines.Add(tile.type + " (" + pos.x + ", " + pos.y + ")");
        lines.Add(tile.IsPassable ? "Walking cost " + F1(tile.MovementCost) : "Impassable");
        lines.Add("Air " + F1(ctx.Senses.Temperature.AirTemperatureC(pos)) + "°C   fertility " + Pct(tile.fertility));
        if (tile.road) lines.Add("Road: " + Pct(ctx.Config.Pathfinding.RoadSpeed - 1f) + " faster, nothing grows");
        foreach (var z in ctx.Zones.All)
            if (z.Contains(pos.x, pos.y)) lines.Add("Zone: " + z.Subject);

        if (tile.resources.Count == 0) lines.Add("Nothing to gather");
        foreach (var r in tile.resources) lines.Add(ResourceLine(r));

        var ground = ctx.Ground.PileAt(pos);
        if (ground != null) lines.Add("On the ground: " + Heap(ground));

        var grave = ctx.Burials.GraveAt(pos);
        if (grave != null)
            lines.Add(grave.state == GraveState.Marked ? "Gravestone: " + grave.Inscription
                                                       : "Grave of " + grave.name + " (no gravestone yet)");
        else if (tile.isReserved) lines.Add("A grave, waiting for its dead");
        var body = ctx.Burials.BodyAt(pos);
        if (body != null) lines.Add("The body of " + body.name + ", waiting to be buried");

        var b = ctx.Grid.GetBuildingAt(pos);
        if (b != null) AddBuilding(ctx, b, lines);
        return lines;
    }

    /// e.g. "Old tree, 72 years: 180 of 200 wood", "Stump, felled 1 year ago",
    /// "Young berry bush, 2 years: 12 of 30 berries, regrows 0.4 a day",
    /// "Herd of game: 12 animals".
    public static string ResourceLine(ResourceNode r)
    {
        switch (r.stage)
        {
            case PlantStage.Sapling:  return "Sapling, " + Years(r.ageDays);
            case PlantStage.Stump:    return "Stump, felled " + Years(r.ageDays) + " ago" + (r.quantity > 0f ? " (being dug out: " + F1(r.quantity) + " h)" : "");
            case PlantStage.DeadTree: return "Dead tree, dead " + Years(r.ageDays) + ": " + F0(r.quantity) + " wood (dry)";
            case PlantStage.DeadBush: return "Withered berry bush, dead " + Years(r.ageDays);
            case PlantStage.YoungTree:
            case PlantStage.Tree:
            case PlantStage.OldTree:
                return PlantRules.StageName(r.stage) + ", " + Years(r.ageDays) + ": " + F0(r.quantity) + " of " + F0(r.maxQuantity) + " wood";
            case PlantStage.YoungBush:
            case PlantStage.OldBush:
                return PlantRules.StageName(r.stage) + ", " + Years(r.ageDays) + ": " + F0(r.quantity) + " of " + F0(r.maxQuantity)
                     + " berries, regrows " + F1(r.regenRate) + " a day";
        }
        if (r.resourceType == ResourceType.WildGame) return "Herd of game: " + F0(r.quantity) + " animals";
        if (r.resourceType == ResourceType.Seed)     return "Wild grain: " + F0(r.quantity) + " seeds";
        if (r.resourceType == ResourceType.Wheat)    return "Ripe wheat: " + F0(r.quantity);

        string line = NameOf(r.resourceType) + ": " + F0(r.quantity) + " of " + F0(r.maxQuantity) + " " + UnitOf(r.resourceType);
        line += r.regenRate > 0f ? ", regrows " + F1(r.regenRate) + " a day" : ", doesn't regrow";
        return line;
    }

    /// "less than a year", "1 year", "12 years"
    static string Years(float days)
    {
        int years = (int)(days / PlantRules.DaysPerYear);
        if (years < 1) return "less than a year";
        return years == 1 ? "1 year" : years + " years";
    }

    static void AddBuilding(SimulationContext ctx, BuildingData b, List<string> lines)
    {
        if (FarmSystem.IsField(b.buildingType)) { AddField(ctx, b, lines); return; }
        if (b.spoiled >= 0.5f) lines.Add("Spoiled food: " + F0(b.spoiled) + " (to be cleared away)");
        if (b.buildingType == BuildingType.Road) { lines.Add("Road site, waiting for stone and wood or a carpenter"); return; }
        lines.Add(b.isConstructed ? b.name : b.name + " site, " + Pct(b.constructionProgress) + " built");
        if (b.demolish) lines.Add("Being torn down: " + Pct(b.demolishProgress) + " done");
        else if (b.replacedById >= 0) lines.Add("To be torn down once its replacement stands");
        if (b.replacesId >= 0) lines.Add("Replaces the old " + b.name + " in a forbidden zone");
        if (b.awaitingMaterials)
        {
            var lack = new List<string>();
            foreach (var kv in ctx.Construction.Lacking(b)) lack.Add(F0(kv.Value) + " " + kv.Key);
            lines.Add("Waiting for materials: " + string.Join(", ", lack.ToArray()));
        }
        if (ctx.Goods.IsDump(b)) AddDump(ctx, lines);
        if (FarmSystem.IsField(b.buildingType) && b.seedSown > 0f)
            lines.Add("Seed brought for sowing: " + F0(b.seedSown) + " of " + F0(ctx.Config.Individuals.farming.seedPerField));
        float waterCap = ctx.Water.Capacity(b);
        if (b.isConstructed && waterCap > 0f) lines.Add("Water " + F0(b.waterL) + " / " + F0(waterCap) + " l");
        if (ctx.Water.IsWell(b)) lines.Add("Fills flasks and buckets; never runs dry");
        if (b.occupantLimit > 0)
        {
            var names = new List<string>();
            foreach (int id in b.occupantIds)
            {
                var s = ctx.Tribe.FindAnyone(id);
                if (s != null) names.Add(s.firstName);
            }
            var def0 = ctx.Construction.Catalog.Get(b.buildingType);
            string adults = def0.dwelling && def0.adultLimit > 0
                ? " (" + ctx.Housing.AdultsIn(b) + "/" + def0.adultLimit + " adults)" : "";
            lines.Add("Tenants " + b.occupantIds.Count + "/" + b.occupantLimit + adults
                      + (names.Count > 0 ? ": " + string.Join(", ", names.ToArray()) : ""));
        }
        var def = ctx.Construction.Catalog.Get(b.buildingType);
        if (b.isConstructed && def.NeedsFuel)
        {
            float wood = b.GetStored(ResourceType.Wood);
            lines.Add("Firewood " + F0(wood) + " of " + F0(def.fuelCapacity) + (wood > Cargo.Epsilon
                      ? ", burning: at least " + F0(def.warmthAtLeastC) + "°C within " + def.warmthRadius + " tiles"
                      : ", gone out"));
            return;
        }
        if (b.isConstructed && def.stores.Length > 0) { AddStockpile(ctx, b, def, lines); return; }

        var stock = new List<string>();
        foreach (var kv in b.storage)
            if (kv.Value >= 0.5f) stock.Add(kv.Key + " " + F0(kv.Value));
        if (stock.Count > 0) lines.Add((b.awaitingMaterials ? "Delivered: " : "Stock: ") + string.Join(", ", stock.ToArray()));
    }

    /// What is left of the settlers' goods by the camp fire.
    static void AddDump(SimulationContext ctx, List<string> lines)
    {
        lines.Add("Settlers' goods: " + Heap(ctx.Dump));
    }

    // "Wood 50, Berries 12", by kind; "nothing" if empty.
    static string Heap(ResourceInventory heap)
    {
        var items = new List<string>();
        var all = heap.GetAll();
        var keys = new List<ResourceType>(all.Keys);
        keys.Sort();
        foreach (var k in keys)
            if (all[k] >= 0.5f) items.Add(k + " " + F0(all[k]));
        return items.Count > 0 ? string.Join(", ", items.ToArray()) : "nothing";
    }

    static void AddField(SimulationContext ctx, BuildingData b, List<string> lines)
    {
        var cfg = ctx.Config.Individuals.farming;
        lines.Add("Wheat field");
        switch (b.cropState)
        {
            case CropState.Growing:
                lines.Add("Growing: day " + F0(b.cropDays) + " of " + cfg.growDays
                          + (FarmingRules.GrowsIn(ctx.Calendar.Month) ? "" : " (resting in winter)"));
                if (b.frostBitten) lines.Add("Hit by frost: half the harvest is lost");
                break;
            case CropState.Ripe:
                lines.Add("Ripe: " + F0(ctx.Farms.WheatLeft(b)) + " wheat to harvest");
                break;
            default:
                lines.Add(ctx.Farms.CanSowNow ? "Waiting to be sown (" + F0(cfg.seedPerField) + " seed)"
                                              : "Fallow until sowing time (months " + string.Join(", ", System.Array.ConvertAll(cfg.sowingMonths ?? new int[0], m => m.ToString())) + ")");
                break;
        }
    }

    /// A stockpile's own stock and room, plus (a workshop's store) finished
    /// goods waiting to be carried away.
    static void AddStockpile(SimulationContext ctx, BuildingData b, BuildingDefinition def, List<string> lines)
    {
        var piles = ctx.Stockpiles;
        float cap = piles.Capacity(b);
        // What people think is there: a theft shows once someone has noticed it.
        float stored = piles.Stored(b);
        foreach (var r in def.stores) stored += ctx.Dungeon.Unnoticed(b.id, r);
        lines.Add(cap > 0f ? "Stock " + F0(stored) + " of " + F0(cap) + ":" : "Stock " + F0(stored) + ":");
        foreach (var r in def.stores) lines.Add("  " + r + " " + F0(b.GetStored(r) + ctx.Dungeon.Unnoticed(b.id, r)));
        bool header = false;
        foreach (var kv in b.storage)
        {
            if (def.Stores(kv.Key) || kv.Value < 0.5f) continue;
            if (!header) { lines.Add("Waiting to be carried away:"); header = true; }
            lines.Add("  " + kv.Key + " " + F0(kv.Value));
        }
    }

    static string NameOf(ResourceType t)
    {
        switch (t)
        {
            case ResourceType.Wood:     return "Trees";
            case ResourceType.Berries:  return "Berry bush";
            case ResourceType.WildGame: return "Wild game";
            case ResourceType.IronOre:  return "Iron ore";
            default:                    return t.ToString();
        }
    }

    static string UnitOf(ResourceType t)
    {
        switch (t)
        {
            case ResourceType.Wood:     return "wood";
            case ResourceType.Berries:  return "berries";
            case ResourceType.WildGame: return "animals";
            case ResourceType.Fish:     return "fish";
            default:                    return "units";
        }
    }

    static string F0(float v)  { return ((int)(v + 0.5f)).ToString(CultureInfo.InvariantCulture); }
    static string F1(float v)  { return v.ToString("F1", CultureInfo.InvariantCulture); }
    static string Pct(float v) { return ((int)(v * 100f + 0.5f)).ToString(CultureInfo.InvariantCulture) + "%"; }
}
