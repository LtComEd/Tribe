using System.Collections;
using UnityEngine;

/// <summary>
/// Unity driver for world generation. Holds the Inspector settings and runs
/// the Core WorldGenerationAlgorithm over several frames, then renders.
/// </summary>
[DefaultExecutionOrder(-70)]
public class WorldGenerator : MonoBehaviour
{
    [Header("References — auto-found if null")]
    public WorldMap      worldMap;
    public WorldRenderer worldRenderer;

    [Header("Seed")]
    public int  seed       = 42;
    public bool randomSeed = true;

    [Header("Noise — Elevation")]
    public float elevationScale      = 80f;
    public int   elevationOctaves    = 5;
    public float elevationPersist    = 0.5f;
    public float elevationLacunarity = 2f;

    [Header("Noise — Moisture")]
    public float moistureScale   = 120f;
    public int   moistureOctaves = 4;

    [Header("Noise — Temperature")]
    public float tempScale = 150f;

    [Header("Thresholds")]
    [Range(0,1)] public float deepWaterLevel    = 0.25f;
    [Range(0,1)] public float shallowWaterLevel = 0.35f;
    [Range(0,1)] public float sandLevel         = 0.40f;
    [Range(0,1)] public float mountainLevel     = 0.72f;
    [Range(0,1)] public float snowLevel         = 0.85f;

    [Header("Resources")]
    public float forestDensity = 0.25f;
    [Tooltip("Land wetter than this is forest ground (higher = smaller forests).")]
    [Range(0,1)] public float forestMoisture = 0.55f;
    [Tooltip("Higher = fewer, smaller clearings in the forests.")]
    [Range(0,1)] public float clearingThreshold = 0.62f;
    [Tooltip("Share of grassland tiles with a berry bush (0.05 = 1 in 20).")]
    [Range(0,1)] public float berryChance = 0.05f;
    [Tooltip("Size of the clay patches along the coast (noise scale, tiles).")]
    public float clayClusterScale = 10f;
    [Tooltip("Higher = fewer, smaller clay patches.")]
    [Range(0,1)] public float clayClusterThreshold = 0.65f;
    public float stoneDensity  = 0.15f;
    public float oreDensity    = 0.05f;

    [Header("Starting Area")]
    public int startSearchRadius = 80;

    public System.Action<Vector2Int> OnWorldReady;

    public void Generate()
    {
        if (worldMap      == null) worldMap      = WorldMap.Instance;
        if (worldRenderer == null) worldRenderer = FindFirstObjectByType<WorldRenderer>();

        if (worldRenderer == null)
        {
            Debug.LogError("[WorldGen] WorldRenderer is null — cannot generate.");
            return;
        }

        if (randomSeed) seed = Random.Range(0, 999999);
        Debug.Log("[WorldGen] Seed: " + seed);

        StartCoroutine(GenerateCoroutine());
    }

    IEnumerator GenerateCoroutine()
    {
        var ctx  = GameRoot.Context;
        ctx.SeedFromWorld(seed);   // one seed for the world and the run
        var algo = new WorldGenerationAlgorithm(BuildSettings(), new UnityPerlinNoise(), seed, ctx.Log);

        foreach (var step in algo.Generate(ctx.Grid))
        {
            Debug.Log("[WorldGen] " + step);
            yield return null;   // spread work across frames
        }

        // A save was loaded while we were generating: that game wins.
        if (GameRoot.Context != ctx)
        {
            Debug.Log("[WorldGen] A saved game was loaded during generation — discarding the new world.");
            yield break;
        }

        // Before the game: the best start site in the inner half of the map
        // (StartSiteFinder); its build zone is marked out now and the settlers
        // arrive in its middle.
        var start = ctx.Planner.ChooseStart();

        worldRenderer.RenderAll();
        worldRenderer.JumpToTile(start.ToVector2Int());
        yield return null;

        Debug.Log("[WorldGen] Done. Start=" + start + " (world generator's own pick " + algo.StartPosition + ")");
        if (OnWorldReady != null) OnWorldReady(start.ToVector2Int());
    }

    WorldGenSettings BuildSettings()
    {
        return new WorldGenSettings
        {
            elevationScale      = elevationScale,
            elevationOctaves    = elevationOctaves,
            elevationPersist    = elevationPersist,
            elevationLacunarity = elevationLacunarity,
            moistureScale       = moistureScale,
            moistureOctaves     = moistureOctaves,
            tempScale           = tempScale,
            deepWaterLevel      = deepWaterLevel,
            shallowWaterLevel   = shallowWaterLevel,
            sandLevel           = sandLevel,
            mountainLevel       = mountainLevel,
            snowLevel           = snowLevel,
            forestDensity       = forestDensity,
            stoneDensity        = stoneDensity,
            oreDensity          = oreDensity,
            berryChance         = berryChance,
            forestMoisture      = forestMoisture,
            clearingThreshold   = clearingThreshold,
            clayClusterScale    = clayClusterScale,
            clayClusterThreshold = clayClusterThreshold,
            startSearchRadius   = startSearchRadius,
        };
    }
}
