using System;
using System.Collections.Generic;

/// <summary>
/// Once a day: perishable goods (items.json shelfLifeDays > 0) spoil batch by
/// batch, wherever they are — the settlers' goods, stockpiles, homes and other
/// buildings, the ground, and
/// what people carry. Batches stored since yesterday get their spoiling day
/// (today + shelf life); batches whose day has come spoil. Spoiled food stays
/// where it was (BuildingData.spoiled) and takes up room until someone without
/// a job clears it away (a Clean task); what spoils of the settlers' goods
/// lies by the camp fire. Food on the ground or carried that spoils is gone.
/// One log line says what spoiled. Holds no state of its own.
/// </summary>
public class SpoilageSystem
{
    private readonly SimulationContext _ctx;
    private readonly Dictionary<ResourceType, float> _spoiled = new Dictionary<ResourceType, float>();

    public SpoilageSystem(SimulationContext ctx) { _ctx = ctx; }

    public int Today { get { return (int)(_ctx.Calendar.TotalHours / GameCalendar.HoursPerDay); } }

    public void OnDay()
    {
        int today = Today;
        _spoiled.Clear();
        foreach (var item in _ctx.Config.Items)
        {
            if (item.shelfLifeDays <= 0) continue;
            var type = item.parsedType;
            int spoilsOn = today + GameCalendar.CalendarDaysToWholePlayed(item.shelfLifeDays);   // calendar days → played

            _ctx.Dump.Lots.Date(type, spoilsOn);
            float atDump = _ctx.Dump.Spoil(type, today);
            Count(type, atDump);
            var site = _ctx.Goods.DumpSite;
            if (site != null) site.spoiled += atDump;   // lies by the camp fire until cleared
            Count(type, _ctx.Ground.Spoil(type, spoilsOn, today));   // rots away on the ground
            foreach (var b in _ctx.Grid.Buildings)
            {
                b.lots.Date(type, spoilsOn);
                float here = b.Spoil(type, today);
                Count(type, here);
                b.spoiled += here;
            }
            foreach (var c in _ctx.Tribe.Members)
            {
                if (c.Brain == null) continue;
                c.Brain.Cargo.Lots.Date(type, spoilsOn);
                Count(type, c.Brain.Cargo.Spoil(type, today));
                c.Brain.Meals.Lots.Date(type, spoilsOn);
                Count(type, c.Brain.Meals.Spoil(type, today));
            }
        }
        if (_spoiled.Count == 0) return;
        var parts = new List<string>();
        var types = new List<ResourceType>(_spoiled.Keys);
        types.Sort();
        foreach (var t in types) parts.Add(_spoiled[t].ToString("F0") + " " + t);
        _ctx.EventLog.Note(LogCategory.Food, "food.spoiled", About.Nothing, "Spoiled: " + string.Join(", ", parts.ToArray()) + ".");
    }

    /// Someone clears the spoiled food out of this building (a Clean task).
    /// Returns how much was cleared.
    public float Clear(BuildingData b)
    {
        if (b == null || b.spoiled <= 0f) return 0f;
        float cleared = b.spoiled;
        b.spoiled = 0f;
        return cleared;
    }

    void Count(ResourceType type, float amount)
    {
        if (amount < 0.5f) return;
        float have;
        _spoiled.TryGetValue(type, out have);
        _spoiled[type] = have + amount;
    }
}
