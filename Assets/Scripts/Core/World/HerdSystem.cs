using System.Collections.Generic;

/// <summary>
/// Herds of game (WildGame resource nodes) wander: each hour each herd may move
/// to a random neighbouring tile it can roam (tiles.json plants.herds), not
/// onto a building or another herd. A herd hunted to nothing is gone.
/// Owned by SimulationContext; the herds themselves live on the tiles, so
/// saving needs nothing extra.
/// </summary>
public class HerdSystem
{
    private readonly WorldGrid  _grid;
    private readonly IRandom    _rng;
    private readonly HerdConfig _cfg;
    private readonly List<GridPos> _herds = new List<GridPos>();
    private bool _found;

    public HerdSystem(WorldGrid grid, IRandom rng, HerdConfig cfg)
    {
        _grid = grid;
        _rng  = rng;
        _cfg  = cfg;
    }

    /// Where the herds are (after the last hour's moves).
    public IList<GridPos> Positions { get { FindHerds(); return _herds.AsReadOnly(); } }

    public void OnHour()
    {
        FindHerds();
        // Same order as a fresh scan of the map, so a loaded game moves its herds exactly like the original.
        _herds.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        for (int i = _herds.Count - 1; i >= 0; i--)
        {
            var from = _herds[i];
            var tile = _grid.GetTile(from);
            var herd = HerdOn(tile);
            if (herd == null) { _herds.RemoveAt(i); continue; }           // hunted out or moved by hand
            if (herd.quantity < 1f) { tile.resources.Remove(herd); _herds.RemoveAt(i); continue; }
            if (_rng.Value >= _cfg.moveChancePerHour) continue;

            var to = new GridPos(from.x + _rng.Range(-1, 2), from.y + _rng.Range(-1, 2));
            var dest = _grid.GetTile(to);
            if (to == from || dest == null || dest.buildingId >= 0 || !_cfg.parsedRoamsOn[(int)dest.type] || HerdOn(dest) != null) continue;
            tile.resources.Remove(herd);
            dest.resources.Add(herd);
            _herds[i] = to;
        }
    }

    /// Herds within `radius` of this place run up to `tiles` tiles away from
    /// it. Returns how many ran. Uses no random numbers.
    public int Scare(GridPos from, int radius, int tiles)
    {
        FindHerds();
        _herds.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        int ran = 0;
        for (int i = 0; i < _herds.Count; i++)
        {
            if (GridPos.Distance(_herds[i], from) > radius) continue;
            var herd = HerdOn(_grid.GetTile(_herds[i]));
            if (herd == null) continue;
            var at = _herds[i];
            for (int step = 0; step < tiles; step++)
            {
                var next = at;
                float far = GridPos.Distance(at, from);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var p = new GridPos(at.x + dx, at.y + dy);
                        var t = _grid.GetTile(p);
                        if (t == null || t.buildingId >= 0 || !_cfg.parsedRoamsOn[(int)t.type] || HerdOn(t) != null) continue;
                        float d = GridPos.Distance(p, from);
                        if (d > far) { far = d; next = p; }
                    }
                if (next == at) break;
                at = next;
            }
            if (at == _herds[i]) continue;
            _grid.GetTile(_herds[i]).resources.Remove(herd);
            _grid.GetTile(at).resources.Add(herd);
            _herds[i] = at;
            ran++;
        }
        return ran;
    }

    static ResourceNode HerdOn(TileData tile)
    {
        if (tile == null) return null;
        foreach (var r in tile.resources) if (r.resourceType == ResourceType.WildGame) return r;
        return null;
    }

    // The herd list is built from the map the first time it's needed (new or loaded world).
    void FindHerds()
    {
        if (_found) return;
        _found = true;
        for (int x = 0; x < _grid.Width; x++)
            for (int y = 0; y < _grid.Height; y++)
                if (HerdOn(_grid.GetTile(x, y)) != null) _herds.Add(new GridPos(x, y));
    }
}
