/// <summary>
/// Inputs for world generation. The Unity WorldGenerator fills this from its
/// Inspector fields; tests build one directly.
/// </summary>
public class WorldGenSettings
{
    // Elevation noise
    public float elevationScale      = 80f;
    public int   elevationOctaves    = 5;
    public float elevationPersist    = 0.5f;
    public float elevationLacunarity = 2f;

    // Moisture / temperature noise
    public float moistureScale   = 120f;
    public int   moistureOctaves = 4;
    public float tempScale       = 150f;

    // Elevation thresholds (0-1)
    public float deepWaterLevel    = 0.25f;
    public float shallowWaterLevel = 0.35f;
    public float sandLevel         = 0.40f;
    public float mountainLevel     = 0.72f;
    public float snowLevel         = 0.85f;

    // Resource densities (0-1)
    public float forestDensity = 0.25f;
    public float stoneDensity  = 0.15f;
    public float oreDensity    = 0.05f;

    // Forest: wet enough land (moisture above forestMoisture) is forest ground.
    // Trees stand on treeChanceInForest of it, except in clearings, where a
    // low-frequency noise (clearingScale) is above clearingThreshold.
    // Their ages are spread from 0 to maxStartTreeYears; deadTreeChance stand dead.
    public float forestMoisture     = 0.55f;
    public float treeChanceInForest = 0.85f;
    public float clearingScale      = 6f;
    public float clearingThreshold  = 0.62f;
    public float maxStartTreeYears  = 80f;
    public float deadTreeChance     = 0.03f;

    // Loose stone on every kind of land but mountains (which are solid stone):
    // a few stones lying about on looseStoneChance of the tiles (more in
    // deserts and on snow, fewer in swamps), looseStoneMin to looseStoneMax
    // each, never regrowing. Enough for the first buildings near any camp.
    public float looseStoneChance = 0.04f;
    public float looseStoneMin    = 3f;
    public float looseStoneMax    = 10f;

    // Berry bushes: on grassland (plains) only, on about berryChance of its tiles,
    // aged 0 to maxStartBushYears (young and old bushes, tiles.json plants.bushes)
    public float berryChance       = 0.05f;   // 1 in 20
    public float maxStartBushYears = 8f;

    // Wild grain on grassland: seed for the first wheat fields
    public float wildGrainChance   = 0.1f;
    public float wildGrainMin      = 10f;
    public float wildGrainMax      = 30f;
    public float wildGrainRegrowPerDay = 0.1f;

    // Herds of game: on herdChanceForest of forest and herdChanceGrass of grass tiles
    public float herdChanceForest = 0.05f;
    public float herdChanceGrass  = 0.005f;
    public float herdSizeMin      = 5f;
    public float herdSizeMax      = 20f;
    public float herdGrowthPerDay = 0.05f;

    // Clay: in clusters on the coast (land next to water). A coastal tile gets
    // clay where a low-frequency noise is above clayClusterThreshold.
    public float clayClusterScale     = 10f;
    public float clayClusterThreshold = 0.65f;
    public float clayAmountMin        = 40f;
    public float clayAmountMax        = 120f;
    public float clayRegrowPerDay     = 0.1f;

    // Starting area search
    public int startSearchRadius = 80;
    public int startCandidates   = 200;
    public int startScanRadius   = 8;
}
