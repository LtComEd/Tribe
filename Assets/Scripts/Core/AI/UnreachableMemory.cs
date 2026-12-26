using System.Collections.Generic;

/// <summary>
/// Tiles a character recently failed to find a path to, so it does not
/// re-run a hopeless pathfinding search every hour. Entries expire.
/// </summary>
public class UnreachableMemory
{
    private readonly Dictionary<GridPos, long> _blockedUntil = new Dictionary<GridPos, long>();

    public int Count { get { return _blockedUntil.Count; } }

    /// Skip this tile until the given game hour.
    public void Remember(GridPos pos, long untilHour) { _blockedUntil[pos] = untilHour; }

    /// True while the memory is fresh. Expired entries are dropped on lookup.
    public bool IsBlocked(GridPos pos, long nowHour)
    {
        long until;
        if (!_blockedUntil.TryGetValue(pos, out until)) return false;
        if (nowHour < until) return true;
        _blockedUntil.Remove(pos);
        return false;
    }

    public void Clear() { _blockedUntil.Clear(); }

    public UnreachableSnapshot[] Capture()
    {
        var list = new List<UnreachableSnapshot>(_blockedUntil.Count);
        foreach (var kv in _blockedUntil)
            list.Add(new UnreachableSnapshot { x = kv.Key.x, y = kv.Key.y, untilHour = kv.Value });
        // Dictionary order depends on its history of removals, which a loaded
        // game doesn't share: save in tile order so equal memories save equally.
        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return list.ToArray();
    }

    public void Restore(UnreachableSnapshot[] entries)
    {
        _blockedUntil.Clear();
        if (entries == null) return;
        foreach (var e in entries) _blockedUntil[new GridPos(e.x, e.y)] = e.untilHour;
    }
}
