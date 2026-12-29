using System;
using System.Collections.Generic;

/// <summary>One reading of the tribe's stores (see StockHistory).</summary>
[Serializable]
public class StockSample
{
    public long  hour;    // game hour of the reading
    public float wood, food, clay;
}

/// <summary>
/// Wood, food and clay in store over time, for the HUD graph: every
/// statistics.sampleEveryHours game hours a reading is taken; the last
/// statistics.samplesKept are kept and saved with the game.
///
/// Counted: the settlers' goods, goods on the ground and what stockpiles,
/// homes and other buildings hold.
/// Food is everything eaten as it is or cooked into food (game, raw meat,
/// wheat too), in units.
/// </summary>
public class StockHistory
{
    private readonly SimulationContext _ctx;
    private readonly List<StockSample> _samples = new List<StockSample>();
    private HashSet<ResourceType> _foods;

    public StockHistory(SimulationContext ctx) { _ctx = ctx; }

    public IList<StockSample> Samples { get { return _samples.AsReadOnly(); } }

    StatisticsConfig Cfg { get { return _ctx.Config.Individuals.statistics; } }

    public void OnHour()
    {
        if (_ctx.Calendar.TotalHours % Cfg.sampleEveryHours != 0) return;
        Record();
    }

    /// Take a reading now (also at the start, so the graph has a first point).
    public void Record()
    {
        var s = Measure();
        s.hour = _ctx.Calendar.TotalHours;
        _samples.Add(s);
        while (_samples.Count > Cfg.samplesKept) _samples.RemoveAt(0);
    }

    /// What the tribe believes it has right now: the settlers' goods, the ground and every
    /// building's stock, with food that was stolen and not missed yet (DungeonSystem).
    public StockSample Measure()
    {
        var s = new StockSample();
        var dump = _ctx.Dump;
        s.wood = dump.GetAmount(ResourceType.Wood);
        s.clay = dump.GetAmount(ResourceType.Clay);
        foreach (var f in Foods()) s.food += dump.GetAmount(f);
        foreach (var at in _ctx.Ground.Tiles)
            foreach (var kv in _ctx.Ground.PileAt(at).All)
            {
                if (kv.Key == ResourceType.Wood) s.wood += kv.Value;
                else if (kv.Key == ResourceType.Clay) s.clay += kv.Value;
                else if (Foods().Contains(kv.Key)) s.food += kv.Value;
            }
        foreach (var b in _ctx.Grid.Buildings)
            foreach (var kv in b.storage)
            {
                if (kv.Key == ResourceType.Wood) s.wood += kv.Value;
                else if (kv.Key == ResourceType.Clay) s.clay += kv.Value;
                else if (Foods().Contains(kv.Key)) s.food += kv.Value;
            }
        // Stolen food counts until someone notices it is gone.
        foreach (var t in _ctx.Dungeon.Stolen)
            if (!t.noticed && Foods().Contains((ResourceType)t.resource)) s.food += t.amount;
        return s;
    }

    // Food: whatever is eaten as it is or cooks into food, by any number of
    // steps (game → raw meat → cooked meat, wheat → bread) — as FoodSupply counts it.
    HashSet<ResourceType> Foods()
    {
        if (_foods != null) return _foods;
        _foods = new HashSet<ResourceType>();
        foreach (var item in _ctx.Config.Items)
            if (_ctx.Food.ValuePerUnit(item.parsedType) > 0f) _foods.Add(item.parsedType);
        return _foods;
    }

    public StockSample[] Capture() { return _samples.ToArray(); }

    public void Restore(StockSample[] samples)
    {
        _samples.Clear();
        if (samples != null) _samples.AddRange(samples);
    }
}
