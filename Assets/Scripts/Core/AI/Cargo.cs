using System;
using System.Collections.Generic;

/// <summary>
/// What a character is carrying: amounts per resource. Gatherers fill it and
/// empty it at a stockpile; tenants carry home supplies in it. Saved with the
/// brain; lost if the carrier dies.
/// </summary>
public class Cargo
{
    /// Amounts below this are rounding leftovers and are dropped.
    public const float Epsilon = 0.001f;

    private readonly Dictionary<ResourceType, float> _items = new Dictionary<ResourceType, float>();

    /// The batches behind the amounts: carried food keeps the day it spoils.
    public readonly Lots Lots = new Lots();

    public float Get(ResourceType type)
    {
        float v;
        _items.TryGetValue(type, out v);
        return v;
    }

    public void Add(ResourceType type, float amount)
    {
        if (amount < Epsilon) return;
        _items[type] = Get(type) + amount;
        Lots.Add(type, amount);
    }

    /// Add batches moved from elsewhere (they keep their spoiling day).
    public void Add(ResourceType type, List<Lot> lots)
    {
        float sum = 0f;
        foreach (var l in lots) sum += l.amount;
        if (sum < Epsilon) return;
        _items[type] = Get(type) + sum;
        Lots.Add(type, lots);
    }

    /// Take up to `amount`; returns how much was taken.
    public float Take(ResourceType type, float amount)
    {
        float have  = Get(type);
        float taken = Math.Min(have, Math.Max(0f, amount));
        if (taken <= 0f) return 0f;
        Lots.Take(type, taken);
        if (have - taken < Epsilon) { _items.Remove(type); Lots.Take(type, float.MaxValue); return have; }
        else _items[type] = have - taken;
        return taken;
    }

    /// Take up to `amount`, oldest first, with its batches.
    public List<Lot> TakeLots(ResourceType type, float amount)
    {
        float have  = Get(type);
        float taken = Math.Min(have, Math.Max(0f, amount));
        if (taken <= 0f) return new List<Lot>();
        var lots = Lots.Take(type, taken);
        if (have - taken < Epsilon) { _items.Remove(type); Lots.Take(type, float.MaxValue); }
        else _items[type] = have - taken;
        return lots;
    }

    /// Drop what has spoiled by `today`; returns how much.
    public float Spoil(ResourceType type, int today)
    {
        float spoiled = Math.Min(Get(type), Lots.RemoveSpoiled(type, today));
        if (spoiled <= 0f) return 0f;
        if (Get(type) - spoiled < Epsilon) _items.Remove(type);
        else _items[type] = Get(type) - spoiled;
        return spoiled;
    }

    public float Total
    {
        get { float t = 0f; foreach (var v in _items.Values) t += v; return t; }
    }

    /// Read-only view of what is carried.
    public IEnumerable<KeyValuePair<ResourceType, float>> All { get { return _items; } }

    public bool IsEmpty { get { return _items.Count == 0; } }

    /// Resource types carried, in enum order (a stable order for saves and loops).
    public List<ResourceType> Types
    {
        get
        {
            var list = new List<ResourceType>(_items.Keys);
            list.Sort();
            return list;
        }
    }

    public void Clear() { _items.Clear(); Lots.Clear(); }

    public override string ToString()
    {
        if (IsEmpty) return "nothing";
        var parts = new List<string>();
        foreach (var t in Types) parts.Add(Get(t).ToString("F0") + " " + t);
        return string.Join(", ", parts.ToArray());
    }

    public ResourceAmountSnapshot[] Capture()
    {
        var list = new List<ResourceAmountSnapshot>();
        foreach (var t in Types) list.Add(new ResourceAmountSnapshot { resource = (int)t, amount = Get(t) });
        return list.ToArray();
    }

    public void Restore(ResourceAmountSnapshot[] items)
    {
        _items.Clear();
        Lots.Clear();
        foreach (var a in items ?? new ResourceAmountSnapshot[0]) Add((ResourceType)a.resource, a.amount);
    }
}
