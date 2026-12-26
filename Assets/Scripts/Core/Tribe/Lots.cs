using System;
using System.Collections.Generic;

/// <summary>One batch of a resource: how much, and the day it spoils (-1 = not
/// dated yet: new today, or a kind that keeps).</summary>
[Serializable]
public class Lot
{
    public float amount;
    public int   spoilsOnDay = -1;

    public Lot() { }
    public Lot(float amount, int spoilsOnDay) { this.amount = amount; this.spoilsOnDay = spoilsOnDay; }
}

/// <summary>Saved form of a lot.</summary>
[Serializable]
public class LotSnapshot
{
    public int   resource;
    public float amount;
    public int   spoilsOnDay;
}

/// <summary>
/// The batches behind a container's amounts (the dump, a building, a
/// carrier's load), so food spoils batch by batch: what goes in is undated,
/// the daily spoilage pass dates it (SpoilageSystem), what comes out is the
/// oldest first. Moving goods between containers moves their batches, so a
/// carried basket of berries keeps the day it was picked. The container's own
/// amounts stay the truth; these follow them.
/// </summary>
public class Lots
{
    private readonly Dictionary<ResourceType, List<Lot>> _lots = new Dictionary<ResourceType, List<Lot>>();

    const float Epsilon = 0.0001f;

    /// Total amount of these batches.
    public static float Sum(List<Lot> lots)
    {
        float sum = 0f;
        if (lots != null) foreach (var l in lots) sum += l.amount;
        return sum;
    }

    public void Add(ResourceType type, float amount, int spoilsOnDay = -1)
    {
        if (amount <= Epsilon) return;
        var list = ListOf(type);
        // Same day as the newest batch: one batch.
        if (list.Count > 0 && list[list.Count - 1].spoilsOnDay == spoilsOnDay) list[list.Count - 1].amount += amount;
        else Insert(list, new Lot(amount, spoilsOnDay));
    }

    public void Add(ResourceType type, List<Lot> lots)
    {
        if (lots == null) return;
        foreach (var l in lots) Add(type, l.amount, l.spoilsOnDay);
    }

    /// Take up to `amount`, oldest first; returns the batches taken.
    public List<Lot> Take(ResourceType type, float amount)
    {
        var taken = new List<Lot>();
        List<Lot> list;
        if (amount <= 0f || !_lots.TryGetValue(type, out list)) return taken;
        while (amount > Epsilon && list.Count > 0)
        {
            var first = list[0];
            float part = Math.Min(first.amount, amount);
            taken.Add(new Lot(part, first.spoilsOnDay));
            first.amount -= part;
            amount -= part;
            if (first.amount <= Epsilon) list.RemoveAt(0);
        }
        if (list.Count == 0) _lots.Remove(type);
        return taken;
    }

    /// Date this type's undated batches.
    public void Date(ResourceType type, int spoilsOnDay)
    {
        List<Lot> list;
        if (!_lots.TryGetValue(type, out list)) return;
        float undated = 0f;
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i].spoilsOnDay < 0) { undated += list[i].amount; list.RemoveAt(i); }
        if (undated > Epsilon) Insert(list, new Lot(undated, spoilsOnDay));
    }

    /// Remove the batches that spoil on or before this day; returns how much.
    public float RemoveSpoiled(ResourceType type, int today)
    {
        List<Lot> list;
        if (!_lots.TryGetValue(type, out list)) return 0f;
        float spoiled = 0f;
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i].spoilsOnDay >= 0 && list[i].spoilsOnDay <= today) { spoiled += list[i].amount; list.RemoveAt(i); }
        if (list.Count == 0) _lots.Remove(type);
        return spoiled;
    }

    /// The batches of a type, oldest first (a copy).
    public List<Lot> Of(ResourceType type)
    {
        List<Lot> list;
        var copy = new List<Lot>();
        if (_lots.TryGetValue(type, out list)) foreach (var l in list) copy.Add(new Lot(l.amount, l.spoilsOnDay));
        return copy;
    }

    public void Clear() { _lots.Clear(); }

    public LotSnapshot[] Capture()
    {
        var types = new List<ResourceType>(_lots.Keys);
        types.Sort();
        var snaps = new List<LotSnapshot>();
        foreach (var t in types)
            foreach (var l in _lots[t])
                snaps.Add(new LotSnapshot { resource = (int)t, amount = l.amount, spoilsOnDay = l.spoilsOnDay });
        return snaps.ToArray();
    }

    /// Replace the batches with saved ones. A save without batches (null)
    /// keeps what the amounts created: undated batches.
    public void Restore(LotSnapshot[] snaps)
    {
        _lots.Clear();
        if (snaps == null) return;
        foreach (var s in snaps) Add((ResourceType)s.resource, s.amount, s.spoilsOnDay);
    }

    List<Lot> ListOf(ResourceType type)
    {
        List<Lot> list;
        if (!_lots.TryGetValue(type, out list)) { list = new List<Lot>(); _lots[type] = list; }
        return list;
    }

    // Keep batches ordered: dated by day, undated (new) last.
    static void Insert(List<Lot> list, Lot lot)
    {
        int i = list.Count;
        if (lot.spoilsOnDay >= 0)
            while (i > 0 && (list[i - 1].spoilsOnDay < 0 || list[i - 1].spoilsOnDay > lot.spoilsOnDay)) i--;
        if (i > 0 && list[i - 1].spoilsOnDay == lot.spoilsOnDay) { list[i - 1].amount += lot.amount; return; }
        list.Insert(i, lot);
    }
}
