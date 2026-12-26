using System;
using System.Collections.Generic;

/// <summary>
/// Where a new game starts, before the settlers arrive: of every
/// startZoneSize square whose centre lies in the inner half of the map (the
/// middle half of its width and of its height), the best one that has at
/// least startZoneMinPlains plains (grass), at most startZoneMaxWater water,
/// and whose land can be walked as one piece (no river or rock cutting off
/// part of it). The best has the most plains, the most fertile soil for
/// fields, and trees, berries, game and fresh water within SurroundTiles of
/// it; nearer the map's centre breaks a tie. If no square meets the rules,
/// the one with the most plains for its water.
///
/// Every square is scored in O(1) from summed tables; only the best few are
/// checked for walking.
/// </summary>
public static class StartSiteFinder
{
    /// How far round the zone to count wood, food and fresh water.
    public const int SurroundTiles = 10;

    /// Share of a square's passable tiles that must be reachable from its middle.
    public const float MinReachableShare = 0.9f;

    /// How many of the best squares are checked for walking at most (each
    /// check visits one square's tiles; neighbouring squares often share a
    /// river, so many may fail in a row).
    const int ShortList = 2000;

    public struct Site
    {
        public GridPos corner;      // bottom-left tile of the zone
        public int     size;
        public GridPos centre;      // its middle
        public bool    meetsRules;  // plains, water and walking all as asked
        public float   plains, water, score;
        public override string ToString()
        {
            return "zone at " + corner + " (" + size + "×" + size + "), plains " + (plains * 100f).ToString("F0")
                   + " %, water " + (water * 100f).ToString("F0") + " %" + (meetsRules ? "" : ", rules not met");
        }
    }

    struct Candidate { public int x0, y0; public bool ok; public float score, dist, plains, water; }

    public static Site Find(WorldGrid g, ConstructionConfig cfg, GridPos? near = null)
    {
        int W = g.Width, H = g.Height;
        int size = Math.Max(1, Math.Min(cfg.startZoneSize > 0 ? cfg.startZoneSize : 25, Math.Min(W, H)));
        var mid = near ?? new GridPos(W / 2, H / 2);

        // Summed tables: any rectangle's count in O(1).
        var plains = new SummedTable(g, t => IsPlains(t) ? 1 : 0);
        var water  = new SummedTable(g, t => t.IsWater ? 1 : 0);
        var fresh  = new SummedTable(g, t => t.type == TileType.ShallowWater ? 1 : 0);
        var trees  = new SummedTable(g, t => t.HasStandingTree ? 1 : 0);
        var food   = new SummedTable(g, t => HasFood(t) ? 1 : 0);
        var fert   = new SummedTable(g, t => IsPlains(t) ? t.fertility : 0.0);

        // Squares whose centre lies in the inner half of the map.
        int cxMin = W / 4, cxMax = W - W / 4 - 1, cyMin = H / 4, cyMax = H - H / 4 - 1;
        float area = size * size;
        float far = Math.Max(1f, Math.Max(W, H) / 2f);
        var list = new List<Candidate>();
        for (int x0 = 0; x0 + size <= W; x0++)
        {
            int cx = x0 + size / 2;
            if (cx < cxMin || cx > cxMax) continue;
            for (int y0 = 0; y0 + size <= H; y0++)
            {
                int cy = y0 + size / 2;
                if (cy < cyMin || cy > cyMax) continue;
                float p = (float)plains.Sum(x0, y0, size, size) / area;
                float q = (float)water.Sum(x0, y0, size, size) / area;
                bool ok = p >= cfg.startZoneMinPlains && q <= cfg.startZoneMaxWater;

                // The surroundings: wood, food and fresh water within SurroundTiles.
                int sx0 = Math.Max(0, x0 - SurroundTiles), sy0 = Math.Max(0, y0 - SurroundTiles);
                int sx1 = Math.Min(W, x0 + size + SurroundTiles), sy1 = Math.Min(H, y0 + size + SurroundTiles);
                int sw = sx1 - sx0, sh = sy1 - sy0;
                float ring = Math.Max(1f, sw * sh);
                float wood  = Math.Min(1f, (float)trees.Sum(sx0, sy0, sw, sh) / (0.08f * ring));   // about one tile in twelve wooded is plenty
                float eat   = Math.Min(1f, (float)food.Sum(sx0, sy0, sw, sh) / 20f);
                float drink = fresh.Sum(sx0, sy0, sw, sh) > 0 ? 1f : 0f;
                int plainsCount = (int)plains.Sum(x0, y0, size, size);
                float soil  = plainsCount > 0 ? (float)(fert.Sum(x0, y0, size, size) / plainsCount) : 0f;
                float dist  = GridPos.Distance(mid, new GridPos(cx, cy));

                float score = ok ? p + 0.5f * soil + 0.5f * wood + 0.4f * eat + 0.3f * drink - 0.2f * dist / far
                                 : p - 2f * q;   // nothing meets the rules: the most plains for its water
                list.Add(new Candidate { x0 = x0, y0 = y0, ok = ok, score = score, dist = dist, plains = p, water = q });
            }
        }

        if (list.Count == 0)   // map smaller than a zone round its inner half: the whole map's middle
        {
            var c = new GridPos(Math.Max(0, (W - size) / 2), Math.Max(0, (H - size) / 2));
            return new Site { corner = c, size = size, centre = new GridPos(c.x + size / 2, c.y + size / 2) };
        }

        list.Sort((a, b) =>
        {
            if (a.ok != b.ok) return a.ok ? -1 : 1;
            int s = b.score.CompareTo(a.score);
            if (s != 0) return s;
            int d = a.dist.CompareTo(b.dist);
            if (d != 0) return d;
            return a.y0 != b.y0 ? a.y0.CompareTo(b.y0) : a.x0.CompareTo(b.x0);
        });

        // The best few: is their land one piece?
        for (int i = 0; i < list.Count && i < ShortList; i++)
        {
            var c = list[i];
            if (!c.ok) break;
            if (Walkable(g, c.x0, c.y0, size)) return SiteOf(c, size, true);
        }
        var best = list[0];
        return SiteOf(best, size, false);
    }

    static Site SiteOf(Candidate c, int size, bool ok)
    {
        return new Site
        {
            corner = new GridPos(c.x0, c.y0), size = size, centre = new GridPos(c.x0 + size / 2, c.y0 + size / 2),
            meetsRules = ok, plains = c.plains, water = c.water, score = c.score
        };
    }

    /// Nearly all passable tiles of the square can be reached from its middle,
    /// walking inside it (4 neighbours, adults).
    public static bool Walkable(WorldGrid g, int x0, int y0, int size)
    {
        int passable = 0;
        GridPos? start = null;
        float bestD = float.MaxValue;
        var mid = new GridPos(x0 + size / 2, y0 + size / 2);
        for (int x = x0; x < x0 + size; x++)
            for (int y = y0; y < y0 + size; y++)
            {
                var t = g.GetTile(x, y);
                if (!WalkableArea.Walkable(t)) continue;
                passable++;
                float d = GridPos.Distance(mid, t.Position);
                if (d < bestD) { bestD = d; start = t.Position; }
            }
        if (start == null) return false;
        int reached;
        WalkableArea.Fill(g, start.Value, x0, y0, size, size, out reached);
        return reached >= MinReachableShare * passable;
    }

    /// Settlers put down at a given spot (tests, PrepareStart): of the
    /// squares centred within startZoneSearchRadius of it, the nearest with
    /// enough plains and little enough water; else the most plains for its water.
    public static GridPos NearestTo(WorldGrid g, ConstructionConfig cfg, GridPos arrival, int size)
    {
        int w = g.Width, h = g.Height;
        size = Math.Min(size, Math.Min(w, h));
        var plains = new SummedTable(g, t => IsPlains(t) ? 1 : 0);
        var water  = new SummedTable(g, t => t.IsWater ? 1 : 0);

        float area = size * size;
        int radius = Math.Max(0, cfg.startZoneSearchRadius);
        GridPos best = new GridPos(Math.Max(0, Math.Min(arrival.x - size / 2, w - size)), Math.Max(0, Math.Min(arrival.y - size / 2, h - size)));
        bool bestOk = false; float bestScore = float.MinValue, bestDist = float.MaxValue;
        for (int x0 = Math.Max(0, arrival.x - radius - size / 2); x0 <= Math.Min(w - size, arrival.x + radius - size / 2); x0++)
            for (int y0 = Math.Max(0, arrival.y - radius - size / 2); y0 <= Math.Min(h - size, arrival.y + radius - size / 2); y0++)
            {
                float d = GridPos.Distance(arrival, new GridPos(x0 + size / 2, y0 + size / 2));
                if (d > radius) continue;
                float p = (float)plains.Sum(x0, y0, size, size) / area, q = (float)water.Sum(x0, y0, size, size) / area;
                bool ok = p >= cfg.startZoneMinPlains && q <= cfg.startZoneMaxWater;
                float score = p - 2f * q;
                bool better = ok ? (!bestOk || d < bestDist) : (!bestOk && (score > bestScore || (score == bestScore && d < bestDist)));
                if (!better) continue;
                best = new GridPos(x0, y0); bestOk = ok; bestScore = score; bestDist = d;
            }
        return best;
    }

    static bool IsPlains(TileData t) { return t.type == TileType.Grass || t.type == TileType.Farmland; }

    static bool HasFood(TileData t)
    {
        foreach (var r in t.resources)
            if ((r.resourceType == ResourceType.Berries || r.resourceType == ResourceType.WildGame) && r.quantity > 0f) return true;
        return false;
    }
}
