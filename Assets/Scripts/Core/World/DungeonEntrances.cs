using System;
using System.Collections.Generic;

/// <summary>Kinds of way down into the dungeon. Append only (saved as a number).</summary>
public enum EntranceType
{
    GiantTree, OldGraveyard, TempleRuins, AncientGate,
    CaveMouth, StoneCircle, DryWell, SunkenCrypt
}

/// <summary>One way down: what it looks like and the tile it stands on.</summary>
public class DungeonEntrance
{
    public int          index;     // order of placing; 0 stands within firstWithin of the camp (another may be nearer by chance)
    public EntranceType type;
    public GridPos      position;
    public EntranceConfig config;

    // What its foe is up to (DungeonSystem, saved)
    public bool active;               // something comes out of it
    public int  signs;                // given so far
    public long nextSignHour = -1;    // -1: not planned yet
    public int  nextKind = -1, lastKind = -1;   // SignKind, -1 none
    public long nextRaidHour = -1;    // FightSystem: -1 not planned yet
}

/// <summary>dungeon.json: the kinds of entrance and how they are spread over a map.</summary>
[Serializable]
public class DungeonConfig
{
    public float shareOfTypes = 0.5f;     // of the kinds below, this share is on each map, one of each
    public int   edgeMargin = 12;         // tiles kept free along the map's edge
    public int   minFromCamp = 35;        // no entrance nearer the camp than this
    public int   firstWithin = 90;        // the first one is no further from the camp than this, if it can be
    public float minApartShare = 0.2f;    // of the map's shorter side: least distance between two entrances
    public int   rumourFirstDay = 15;     // played days until the first entrance is whispered about
    public int   rumourEveryDays = 40;    // played days until the next one is
    public float rumourWrongShare = 0.3f; // share of rumours that give a wrong direction
    public FoesConfig foes = new FoesConfig();
    public FightsConfig fights = new FightsConfig();
    public EntranceConfig[] entrances = new EntranceConfig[0];
}

[Serializable]
public class EntranceConfig
{
    public string   type = "";
    public string   displayName = "";
    public string   rumour = "";          // "a hollow tree as big as a hill": fits after "there is"
    public string[] ground = new string[0]; // terrain it stands on (TileType names)
    public bool     nearMountain;         // only within 3 tiles of a mountain
    public string   foe = "";             // who lives below; never shown to the player
    public SignConfig[] signs = new SignConfig[0];   // what the foe does before it dares more
    public AttackConfig attack = new AttackConfig(); // and how it attacks later
    [NonSerialized] public EntranceType parsedType;
}

/// <summary>
/// Chooses which kinds of dungeon entrance a map has (shareOfTypes of them,
/// one of each) and where they stand: on their own terrain, on land people
/// can walk to from the camp, not near it, and far from each other.
///
/// Depends only on the seed, the terrain and the camp's place, never on
/// IRandom, buildings, plants or zones, so an older save without entrances
/// (before format 9) gets the same ones it had. DungeonSystem calls it once.
/// </summary>
public static class DungeonPlacer
{
    const int Salt = 0x44554E47;
    const int Step = 2;          // every second tile is looked at

    public static List<DungeonEntrance> Place(WorldGrid grid, GridPos camp, int seed, DungeonConfig cfg)
    {
        var placed = new List<DungeonEntrance>();
        var kinds  = Kinds(cfg);
        int wanted = Wanted(kinds.Count, cfg.shareOfTypes);
        if (wanted == 0) return placed;

        // The kinds in an order of this map's own.
        kinds.Sort((a, b) =>
        {
            int c = GroundLook.Hash((int)a.Key, 7, seed ^ Salt).CompareTo(GroundLook.Hash((int)b.Key, 7, seed ^ Salt));
            return c != 0 ? c : a.Key.CompareTo(b.Key);
        });

        var reach = Reachable(grid, camp);
        float apart = Math.Min(grid.Width, grid.Height) * cfg.minApartShare;

        // The first one near the camp, of the first kind whose ground is there.
        foreach (var kind in kinds)
        {
            var at = Best(grid, camp, seed, cfg, kind.Key, kind.Value, reach, placed, 0f, anyGround: false, nearOnly: true);
            if (at == null) continue;
            placed.Add(new DungeonEntrance { index = 0, type = kind.Key, position = at.Value, config = kind.Value });
            break;
        }

        // The others: first on their own ground and well apart; then, if the map is too
        // small or lacks the ground, with the rules eased step by step.
        for (int ease = 0; ease < 3 && placed.Count < wanted; ease++)
        {
            float least = ease == 0 ? apart : apart * 0.5f;
            foreach (var kind in kinds)
            {
                if (placed.Count >= wanted) break;
                if (placed.Exists(e => e.type == kind.Key)) continue;
                var at = Best(grid, camp, seed, cfg, kind.Key, kind.Value, reach, placed, least, anyGround: ease == 2);
                if (at == null) continue;
                placed.Add(new DungeonEntrance { index = placed.Count, type = kind.Key, position = at.Value, config = kind.Value });
            }
        }
        return placed;
    }

    /// How many kinds a map gets: the share, rounded, at least one.
    public static int Wanted(int kinds, float share)
    {
        if (kinds == 0 || share <= 0f) return 0;
        return Math.Max(1, Math.Min(kinds, (int)Math.Round(kinds * share, MidpointRounding.AwayFromZero)));
    }

    static List<KeyValuePair<EntranceType, EntranceConfig>> Kinds(DungeonConfig cfg)
    {
        var list = new List<KeyValuePair<EntranceType, EntranceConfig>>();
        foreach (var e in cfg.entrances ?? new EntranceConfig[0])
        {
            EntranceType t;
            if (Enum.TryParse(e.type, true, out t) && !list.Exists(k => k.Key == t))
                list.Add(new KeyValuePair<EntranceType, EntranceConfig>(t, e));
        }
        return list;
    }

    static GridPos? Best(WorldGrid grid, GridPos camp, int seed, DungeonConfig cfg, EntranceType type, EntranceConfig kind,
                         bool[] reach, List<DungeonEntrance> placed, float least, bool anyGround, bool nearOnly = false)
    {
        var ground = new HashSet<TileType>();
        foreach (var name in kind.ground ?? new string[0])
        {
            TileType t;
            if (Enum.TryParse(name, true, out t)) ground.Add(t);
        }

        GridPos? best = null, bestFar = null;
        float bestScore = float.MinValue, bestFarScore = float.MinValue;
        int m = Math.Max(1, cfg.edgeMargin);
        for (int x = m; x < grid.Width - m; x += Step)
            for (int y = m; y < grid.Height - m; y += Step)
            {
                var tile = grid.GetTile(x, y);
                if (tile == null || !reach[x + y * grid.Width] || !tile.IsStandable) continue;
                if (!anyGround && !ground.Contains(tile.type)) continue;
                var p = new GridPos(x, y);
                float toCamp = GridPos.Distance(p, camp);
                if (toCamp < cfg.minFromCamp) continue;

                float nearest = float.MaxValue;
                foreach (var e in placed) nearest = Math.Min(nearest, GridPos.Distance(p, e.position));
                if (nearest < least) continue;
                if (!DryAround(grid, x, y)) continue;
                if (kind.nearMountain && !anyGround && !MountainNear(grid, x, y)) continue;

                float luck = GroundLook.Hash01(x, y, (seed ^ Salt) + (int)type * 101);
                if (placed.Count == 0)
                {
                    // The first: anywhere within firstWithin, else as near as can be.
                    if (toCamp <= cfg.firstWithin) { if (luck > bestScore) { bestScore = luck; best = p; } }
                    else if (-toCamp > bestFarScore) { bestFarScore = -toCamp; bestFar = p; }
                }
                else
                {
                    // The others: far from every other one, with some luck. Beyond
                    // twice the least distance only luck counts, or all would end
                    // up in the map's corners.
                    float score = Math.Min(nearest, least * 2f) * (0.7f + 0.3f * luck);
                    if (score > bestScore) { bestScore = score; best = p; }
                }
            }
        return best ?? (nearOnly ? null : bestFar);
    }

    static bool DryAround(WorldGrid grid, int x, int y)
    {
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                var t = grid.GetTile(x + dx, y + dy);
                if (t == null || t.IsWater) return false;
            }
        return true;
    }

    static bool MountainNear(WorldGrid grid, int x, int y)
    {
        for (int dx = -3; dx <= 3; dx++)
            for (int dy = -3; dy <= 3; dy++)
            {
                var t = grid.GetTile(x + dx, y + dy);
                if (t != null && t.type == TileType.Mountain) return true;
            }
        return false;
    }

    // As WalkableArea, but blind to the player's no-entry zones: those may
    // change during a game, the entrances may not.
    static bool[] Reachable(WorldGrid grid, GridPos start)
    {
        int w = grid.Width;
        var seen = new bool[w * grid.Height];
        if (!grid.InBounds(start)) return seen;
        var queue = new Queue<GridPos>();
        seen[start.x + start.y * w] = true;
        queue.Enqueue(start);
        while (queue.Count > 0)
            foreach (var n in GridPos.Neighbours4(queue.Dequeue()))
            {
                var t = grid.GetTile(n);
                if (t == null || !t.IsPassable || seen[n.x + n.y * w]) continue;
                seen[n.x + n.y * w] = true;
                queue.Enqueue(n);
            }
        return seen;
    }
}

/// <summary>What people whisper about an entrance: where it is said to be, and whether that is so.</summary>
public class Rumour
{
    public DungeonEntrance entrance;
    public string place;        // "a hollow tree as big as a hill"
    public string direction;    // as told: "to the north"
    public bool   wrong;        // the direction told is not the real one
}

/// <summary>
/// The rumours going round at a given hour: a new entrance every
/// rumourEveryDays from rumourFirstDay on, in the order they were placed. Some
/// give a wrong direction. Worked out from the seed and the hour: no state.
/// </summary>
public static class RumourMill
{
    const int Salt = 0x52554D52;
    static readonly string[] Winds = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };

    public static List<Rumour> At(long hoursSinceStart, IList<DungeonEntrance> entrances, GridPos camp, int seed, DungeonConfig cfg)
    {
        var list = new List<Rumour>();
        long day = hoursSinceStart / 24;
        for (int i = 0; i < entrances.Count; i++)
        {
            if (day < cfg.rumourFirstDay + (long)i * cfg.rumourEveryDays) break;
            var e = entrances[i];
            int real = Wind(camp, e.position);
            bool wrong = GroundLook.Hash01(i, 1, seed ^ Salt) < cfg.rumourWrongShare;
            int told = wrong ? (real + 2 + (int)(GroundLook.Hash01(i, 2, seed ^ Salt) * 5f)) % 8 : real;   // 2 to 6 points off
            list.Add(new Rumour { entrance = e, place = e.config.rumour, direction = "to the " + Winds[told], wrong = wrong });
        }
        return list;
    }

    /// 0 east, counter-clockwise in steps of 45° (north is +y, the cold side of the map).
    static int Wind(GridPos from, GridPos to)
    {
        double a = Math.Atan2(to.y - from.y, to.x - from.x);
        return ((int)Math.Round(a / (Math.PI / 4.0)) + 8) % 8;
    }

    public static string DirectionName(GridPos from, GridPos to) { return "to the " + Winds[Wind(from, to)]; }
}
