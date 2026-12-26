using System;
using System.Collections.Generic;

/// <summary>
/// Fills a WorldGrid with terrain, resources and picks a start position.
/// Deterministic for a given seed, noise source and settings.
///
/// Generate() yields after each chunk so Unity can spread the work across
/// frames; tests just iterate it to the end (or call GenerateAll).
/// </summary>
public class WorldGenerationAlgorithm
{
    public GridPos StartPosition { get; private set; }

    private readonly WorldGenSettings _s;
    private readonly INoise2D _noise;
    private readonly IRandom _rng;
    private readonly int _seed;
    private readonly ILog _log;

    const int ColumnsPerChunk = 20;

    private float[,]     _clearings;   // high = clearing in the forest
    private PlantsConfig _plants;

    public WorldGenerationAlgorithm(WorldGenSettings settings, INoise2D noise, int seed, ILog log = null)
    {
        _s     = settings;
        _noise = noise;
        _seed  = seed;
        _rng   = new SeededRandom(seed);
        _log   = log ?? NullLog.Instance;
    }

    public void GenerateAll(WorldGrid grid)
    {
        foreach (var step in Generate(grid)) { }
    }

    /// Each yielded string is a progress message.
    public IEnumerable<string> Generate(WorldGrid grid)
    {
        int w = grid.Width, h = grid.Height;

        var elev  = BuildNoiseMap(w, h, _seed,        _s.elevationScale, _s.elevationOctaves, _s.elevationPersist, _s.elevationLacunarity);
        var moist = BuildNoiseMap(w, h, _seed + 1000, _s.moistureScale,  _s.moistureOctaves,  0.5f, 2f);
        var temp  = BuildNoiseMap(w, h, _seed + 2000, _s.tempScale,      3,                   0.5f, 2f);
        _clearings = BuildNoiseMap(w, h, _seed + 4000, _s.clearingScale, 2, 0.5f, 2f);
        _plants    = grid.Config.Plants;
        yield return "Noise maps built";

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                // Blend noise with latitude so the top of the map tends cold.
                float latitudeTemp = 1f - (float)y / h;
                float finalTemp    = MathUtil.Clamp01(temp[x, y] * 0.6f + latitudeTemp * 0.4f);

                var type = ClassifyTile(elev[x, y], moist[x, y], finalTemp);
                var tile = grid.CreateTile(x, y, type);
                tile.elevation   = elev[x, y];
                tile.moisture    = moist[x, y];
                tile.temperature = finalTemp;
                tile.fertility   = ComputeFertility(type, tile.moisture);
                SeedResources(tile, _clearings[x, y]);
            }
            if (x % ColumnsPerChunk == ColumnsPerChunk - 1) yield return "Tiles: column " + (x + 1) + "/" + w;
        }

        SeedClayOnCoasts(grid, w, h);
        yield return "Clay placed";

        StartPosition = FindStartLocation(grid);
        _log.Info("[WorldGen] Start position " + StartPosition);
        yield return "Start position chosen";
    }

    // ── Classification ───────────────────────────────────────────────────────

    /// Elevation extremes first, then moisture and temperature split the middle.
    public TileType ClassifyTile(float e, float m, float tp)
    {
        if (e < _s.deepWaterLevel)    return TileType.DeepWater;
        if (e < _s.shallowWaterLevel) return TileType.ShallowWater;
        if (e > _s.snowLevel)         return TileType.Snow;
        if (e > _s.mountainLevel)     return TileType.Mountain;
        if (e < _s.sandLevel)
            return (tp > 0.7f && m < 0.3f) ? TileType.Desert : TileType.Sand;
        if (m > 0.65f && tp < 0.45f) return TileType.Swamp;
        if (m > _s.forestMoisture)   return TileType.Forest;
        if (m < 0.25f && tp > 0.55f) return TileType.Desert;
        return TileType.Grass;
    }

    public static float ComputeFertility(TileType type, float moisture)
    {
        switch (type)
        {
            case TileType.Grass:    return MathUtil.Clamp01(moisture * 0.7f + 0.3f);
            case TileType.Farmland: return 1f;
            case TileType.Forest:   return 0.5f;
            case TileType.Swamp:    return 0.4f;
            default:                return 0f;
        }
    }

    // ── Resources ────────────────────────────────────────────────────────────

    /// `clearing` is the clearing noise at this tile (0-1, high = open forest).
    public void SeedResources(TileData tile, float clearing = 0f)
    {
        switch (tile.type)
        {
            case TileType.Forest:
                if (clearing < _s.clearingThreshold && _rng.Value < _s.treeChanceInForest) AddStartTree(tile);
                if (_rng.Value < _s.herdChanceForest) AddHerd(tile);
                break;
            case TileType.Grass:
                if (_rng.Value < _s.berryChance)
                    tile.resources.Add(PlantRules.NewBush(_rng.Range(0f, _s.maxStartBushYears), _plants.bushes));
                if (_rng.Value < _s.stoneDensity)
                    tile.resources.Add(new ResourceNode(ResourceType.Flint, _rng.Range(10f, 40f), 0.01f));
                if (_rng.Value < _s.forestDensity * 0.3f) AddStartTree(tile);
                if (_rng.Value < _s.herdChanceGrass) AddHerd(tile);
                if (_rng.Value < _s.wildGrainChance)
                    tile.resources.Add(new ResourceNode(ResourceType.Seed, _rng.Range(_s.wildGrainMin, _s.wildGrainMax), _s.wildGrainRegrowPerDay));
                break;
            case TileType.Mountain:
                tile.resources.Add(new ResourceNode(ResourceType.Stone,   _rng.Range(200f, 500f), 0.02f));
                if (_rng.Value < _s.oreDensity * 2f)
                    tile.resources.Add(new ResourceNode(ResourceType.IronOre, _rng.Range(30f, 100f), 0f));
                break;
            case TileType.Sand:
                tile.resources.Add(new ResourceNode(ResourceType.Sand, _rng.Range(50f, 150f), 0.5f));
                break;
            case TileType.ShallowWater:
                tile.resources.Add(new ResourceNode(ResourceType.Fish, _rng.Range(20f, 60f), 0.3f));
                break;
            case TileType.Swamp:
                tile.resources.Add(new ResourceNode(ResourceType.Herbs, _rng.Range(10f, 40f),  0.2f));
                break;
        }
        AddLooseStone(tile);
    }

    // A few stones lying about, on any land but mountains (and fields).
    void AddLooseStone(TileData tile)
    {
        float share;
        switch (tile.type)
        {
            case TileType.Desert: share = 2f;   break;
            case TileType.Snow:   share = 1.5f; break;
            case TileType.Swamp:  share = 0.5f; break;
            case TileType.Grass: case TileType.Forest: case TileType.Sand: share = 1f; break;
            default: return;   // water, mountains (solid stone), farmland
        }
        if (_rng.Value >= _s.looseStoneChance * share) return;
        tile.resources.Add(new ResourceNode(ResourceType.Stone, _rng.Range(_s.looseStoneMin, _s.looseStoneMax), 0f));
    }

    void AddStartTree(TileData tile)
    {
        if (_rng.Value < _s.deadTreeChance)
            tile.resources.Add(PlantRules.NewDeadTree(_plants.trees, _rng.Range(0f, _plants.trees.deadRotYears)));
        else
            tile.resources.Add(PlantRules.NewTree(_rng.Range(0f, _s.maxStartTreeYears), _plants.trees));
    }

    void AddHerd(TileData tile)
    {
        tile.resources.Add(new ResourceNode(ResourceType.WildGame, _rng.Range(_s.herdSizeMin, _s.herdSizeMax), _s.herdGrowthPerDay));
    }

    /// Clay lies in clusters along the coast: land tiles next to water where a
    /// low-frequency noise is high.
    public void SeedClayOnCoasts(WorldGrid grid, int w, int h)
    {
        var cluster = BuildNoiseMap(w, h, _seed + 3000, _s.clayClusterScale, 2, 0.5f, 2f);
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (cluster[x, y] < _s.clayClusterThreshold) continue;
                var tile = grid.GetTile(x, y);
                if (tile == null || IsWater(tile.type) || !IsCoast(grid, x, y)) continue;
                tile.resources.Add(new ResourceNode(ResourceType.Clay,
                    _rng.Range(_s.clayAmountMin, _s.clayAmountMax), _s.clayRegrowPerDay));
            }
    }

    static bool IsWater(TileType t) { return TileData.IsWaterType(t); }

    static bool IsCoast(WorldGrid grid, int x, int y)
    {
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                var n = grid.GetTile(x + dx, y + dy);
                if (n != null && IsWater(n.type)) return true;
            }
        return false;
    }

    // ── Start location ───────────────────────────────────────────────────────

    /// Sample random spots near the centre and keep the best-scoring one.
    public GridPos FindStartLocation(WorldGrid grid)
    {
        var   best      = new GridPos(grid.Width / 2, grid.Height / 2);
        float bestScore = float.MinValue;
        int   r         = _s.startSearchRadius;

        for (int i = 0; i < _s.startCandidates; i++)
        {
            int x = grid.Width  / 2 + _rng.Range(-r, r);
            int y = grid.Height / 2 + _rng.Range(-r, r);
            float score = ScoreStartLocation(grid, x, y);
            if (score > bestScore) { bestScore = score; best = new GridPos(x, y); }
        }
        return best;
    }

    /// Grass and forest are good, water nearby is a bonus, a blocked centre is bad.
    public float ScoreStartLocation(WorldGrid grid, int cx, int cy)
    {
        float score    = 0f;
        bool  hasWater = false;
        int   scan     = _s.startScanRadius;

        for (int dx = -scan; dx <= scan; dx++)
            for (int dy = -scan; dy <= scan; dy++)
            {
                var t = grid.GetTile(cx + dx, cy + dy);
                if (t == null) return -9999f;
                switch (t.type)
                {
                    case TileType.Grass:        score += 3f; break;
                    case TileType.Forest:       score += 2f; break;
                    case TileType.ShallowWater: score += 1f; hasWater = true; break;
                    case TileType.DeepWater:    score -= 5f; break;
                    case TileType.Mountain:     score -= 2f; break;
                    case TileType.Swamp:        score -= 1f; break;
                }
                score += t.fertility * 0.5f;
            }
        if (hasWater) score += 10f;

        var center = grid.GetTile(cx, cy);
        if (center == null || !center.IsPassable) score -= 50f;
        return score;
    }

    // ── Noise ────────────────────────────────────────────────────────────────

    /// Fractal (octave) noise, normalised to [0, 1].
    public float[,] BuildNoiseMap(int width, int height, int seed, float scale, int octaves,
                                  float persistence, float lacunarity)
    {
        var map     = new float[width, height];
        var rng     = new Random(seed);
        var offsetX = new float[octaves];
        var offsetY = new float[octaves];
        for (int i = 0; i < octaves; i++)
        {
            offsetX[i] = rng.Next(-10000, 10000);
            offsetY[i] = rng.Next(-10000, 10000);
        }

        float maxV = float.MinValue, minV = float.MaxValue;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                float amp = 1f, freq = 1f, val = 0f;
                for (int o = 0; o < octaves; o++)
                {
                    float sx = (x + offsetX[o]) / scale * freq;
                    float sy = (y + offsetY[o]) / scale * freq;
                    val  += _noise.Sample(sx, sy) * amp;
                    amp  *= persistence;
                    freq *= lacunarity;
                }
                map[x, y] = val;
                if (val > maxV) maxV = val;
                if (val < minV) minV = val;
            }

        float range = maxV - minV;
        if (range <= 0f) range = 1f;   // flat noise (tiny maps) — avoid divide by zero
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                map[x, y] = (map[x, y] - minV) / range;

        return map;
    }
}
