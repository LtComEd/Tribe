using System;
using System.Collections.Generic;

/// <summary>
/// Goods lying loose on the ground, a pile per tile: harvest dropped where it
/// was gathered while no finished stockpile takes it, and loads nobody could
/// store. They can be used from there (eaten, fetched home, carried to a
/// site) and are carried to a stockpile once one has room (BuildingTasks).
/// A pile keeps its batches, so its food spoils like any other; spoiled food
/// on the ground rots away. Saved with the game.
/// </summary>
public class GroundGoods
{
    private readonly Dictionary<GridPos, ResourceInventory> _piles = new Dictionary<GridPos, ResourceInventory>();

    /// The tiles with a pile, in a fixed order (by row, then column), so
    /// choices between piles don't depend on how they were stored.
    public List<GridPos> Tiles
    {
        get
        {
            var list = new List<GridPos>(_piles.Keys);
            list.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            return list;
        }
    }

    public int Count { get { return _piles.Count; } }

    public ResourceInventory PileAt(GridPos at)
    {
        ResourceInventory pile;
        return _piles.TryGetValue(at, out pile) ? pile : null;
    }

    public float AmountAt(GridPos at, ResourceType type)
    {
        var pile = PileAt(at);
        return pile != null ? pile.GetAmount(type) : 0f;
    }

    /// Everything on the ground of this kind.
    public float Amount(ResourceType type)
    {
        float sum = 0f;
        foreach (var pile in _piles.Values) sum += pile.GetAmount(type);
        return sum;
    }

    /// Put goods down on this tile, batches and all.
    public void Drop(GridPos at, ResourceType type, List<Lot> lots)
    {
        if (Lots.Sum(lots) <= 0f) return;
        ResourceInventory pile;
        if (!_piles.TryGetValue(at, out pile)) { pile = new ResourceInventory(); _piles[at] = pile; }
        pile.Add(type, lots);
    }

    public void Drop(GridPos at, ResourceType type, float amount)
    {
        Drop(at, type, new List<Lot> { new Lot(amount, -1) });
    }

    /// Put down all a carrier holds. Returns the units dropped.
    public float DropAll(GridPos at, Cargo cargo)
    {
        float dropped = 0f;
        foreach (var type in cargo.Types)
        {
            var lots = cargo.TakeLots(type, cargo.Get(type));
            dropped += Lots.Sum(lots);
            Drop(at, type, lots);
        }
        return dropped;
    }

    /// Take up to `max` from the pile on this tile; an emptied pile is gone.
    public List<Lot> Take(GridPos at, ResourceType type, float max)
    {
        var pile = PileAt(at);
        if (pile == null) return new List<Lot>();
        var lots = pile.TakeLots(type, max);
        if (IsEmpty(pile)) _piles.Remove(at);
        return lots;
    }

    /// The nearest pile holding at least `min` of any of these, or null.
    public GridPos? NearestWith(IEnumerable<ResourceType> types, GridPos from, float min)
    {
        GridPos? best = null;
        float bestDist = float.MaxValue;
        foreach (var at in Tiles)
        {
            var pile = _piles[at];
            bool has = false;
            foreach (var t in types) if (pile.GetAmount(t) >= min) { has = true; break; }
            if (!has) continue;
            float d = GridPos.Distance(from, at);
            if (d < bestDist) { best = at; bestDist = d; }
        }
        return best;
    }

    /// Daily: date new batches, spoil old ones (gone — it rots away on the
    /// ground). Returns how much of `type` spoiled.
    public float Spoil(ResourceType type, int spoilsOn, int today)
    {
        float spoiled = 0f;
        foreach (var at in Tiles)
        {
            var pile = _piles[at];
            pile.Lots.Date(type, spoilsOn);
            spoiled += pile.Spoil(type, today);
            if (IsEmpty(pile)) _piles.Remove(at);
        }
        return spoiled;
    }

    static bool IsEmpty(ResourceInventory pile)
    {
        foreach (var kv in pile.All) if (kv.Value > Cargo.Epsilon) return false;
        return true;
    }

    // ── Saving ───────────────────────────────────────────────────────────────

    public GroundPileSnapshot[] Capture()
    {
        var list = new List<GroundPileSnapshot>();
        foreach (var at in Tiles)
        {
            var pile = _piles[at];
            var amounts = new List<ResourceAmountSnapshot>();
            var all = pile.GetAll();
            var keys = new List<ResourceType>(all.Keys);
            keys.Sort();
            foreach (var k in keys) amounts.Add(new ResourceAmountSnapshot { resource = (int)k, amount = all[k] });
            list.Add(new GroundPileSnapshot { x = at.x, y = at.y, amounts = amounts.ToArray(), lots = pile.Lots.Capture() });
        }
        return list.ToArray();
    }

    public void Restore(GroundPileSnapshot[] piles)
    {
        _piles.Clear();
        if (piles == null) return;
        foreach (var s in piles)
        {
            var pile = new ResourceInventory();
            foreach (var a in s.amounts ?? new ResourceAmountSnapshot[0]) pile.Add((ResourceType)a.resource, a.amount);
            pile.Lots.Restore(s.lots);
            _piles[new GridPos(s.x, s.y)] = pile;
        }
    }
}

/// <summary>Saved form of a pile of goods on the ground.</summary>
[Serializable]
public class GroundPileSnapshot
{
    public int x, y;
    public ResourceAmountSnapshot[] amounts;
    public LotSnapshot[] lots;
}
