using System;
using System.Collections.Generic;

/// <summary>The tribe's shared store: amounts per resource type. Amounts never go negative.</summary>
public class ResourceInventory
{
    private readonly Dictionary<ResourceType, float> _stock = new Dictionary<ResourceType, float>();

    /// The batches behind the amounts (for spoiling).
    public readonly Lots Lots = new Lots();

    public void Add(ResourceType type, float amount)
    {
        if (!_stock.ContainsKey(type)) _stock[type] = 0f;
        _stock[type] += amount;
        if (amount > 0f) Lots.Add(type, amount);
    }

    /// Add batches moved from elsewhere (they keep their spoiling day).
    public void Add(ResourceType type, List<Lot> lots)
    {
        float sum = 0f;
        foreach (var l in lots) sum += l.amount;
        if (!_stock.ContainsKey(type)) _stock[type] = 0f;
        _stock[type] += sum;
        Lots.Add(type, lots);
    }

    /// Take an amount if there is enough; returns false (and takes nothing) otherwise.
    public bool Remove(ResourceType type, float amount)
    {
        if (GetAmount(type) < amount) return false;
        _stock[type] -= amount;
        Lots.Take(type, amount);
        return true;
    }

    /// Take up to `max` (whatever is there, leftovers included); returns the amount taken.
    public float Take(ResourceType type, float max)
    {
        float amount = Math.Min(GetAmount(type), Math.Max(0f, max));
        if (amount <= 0f) return 0f;
        _stock[type] -= amount;
        Lots.Take(type, amount);
        return amount;
    }

    /// Take up to `max`, oldest first, with its batches (to move them elsewhere).
    public List<Lot> TakeLots(ResourceType type, float max)
    {
        float amount = Math.Min(GetAmount(type), Math.Max(0f, max));
        if (amount <= 0f) return new List<Lot>();
        _stock[type] -= amount;
        return Lots.Take(type, amount);
    }

    /// Drop what has spoiled by `today`; returns how much.
    public float Spoil(ResourceType type, int today)
    {
        float spoiled = Math.Min(GetAmount(type), Lots.RemoveSpoiled(type, today));
        if (spoiled > 0f) _stock[type] -= spoiled;
        return spoiled;
    }

    public float GetAmount(ResourceType type)
    {
        float val;
        _stock.TryGetValue(type, out val);
        return val;
    }

    public bool Has(ResourceType type, float amount) { return GetAmount(type) >= amount; }

    /// A copy of all stock, safe to modify.
    /// Read-only view of the stock (no copy).
    public IEnumerable<KeyValuePair<ResourceType, float>> All { get { return _stock; } }

    public Dictionary<ResourceType, float> GetAll() { return new Dictionary<ResourceType, float>(_stock); }
}
