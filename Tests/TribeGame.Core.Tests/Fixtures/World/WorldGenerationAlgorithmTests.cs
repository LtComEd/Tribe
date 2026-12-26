using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="WorldGenerationAlgorithm"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class WorldGenerationAlgorithmTests : CoreTestBase
    {
        WorldGenerationAlgorithm _sut;
        WorldGrid _grid;

        [SetUp]
        public void SetUp()
        {
            _grid = new WorldGrid(24, 24, Config);
            _sut  = new WorldGenerationAlgorithm(new WorldGenSettings { startSearchRadius = 4, startScanRadius = 2 },
                                                 new PerlinNoise(1), seed: 1, log: Log);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            _sut.GenerateAll(_grid);
            Assert.That(_grid.GetTile(0, 0), Is.Not.Null);
        }

        [Test]
        public void BerryBushes_GrowOnlyOnGrassland_OnAboutOneTileIn20()
        {
            var grid = new WorldGrid(160, 160, Config);
            new WorldGenerationAlgorithm(new WorldGenSettings { startSearchRadius = 10, startScanRadius = 2 },
                                         new PerlinNoise(3), seed: 3, log: Log).GenerateAll(grid);
            int grass = 0, bushes = 0;
            for (int x = 0; x < 160; x++)
                for (int y = 0; y < 160; y++)
                {
                    var t = grid.GetTile(x, y);
                    if (t.type == TileType.Grass) grass++;
                    foreach (var r in t.resources)
                        if (r.resourceType == ResourceType.Berries)
                        {
                            bushes++;
                            Assert.That(t.type, Is.EqualTo(TileType.Grass));
                        }
                }
            Assert.That(grass, Is.GreaterThan(1000), "the test map needs grassland");
            Assert.That((float)bushes / grass, Is.EqualTo(new WorldGenSettings().berryChance).Within(0.015f));
        }

        [Test]
        public void Clay_LiesOnlyOnLandNextToWater()
        {
            var grid = new WorldGrid(160, 160, Config);
            new WorldGenerationAlgorithm(new WorldGenSettings { startSearchRadius = 10, startScanRadius = 2 },
                                         new PerlinNoise(3), seed: 3, log: Log).GenerateAll(grid);
            int clay = 0;
            for (int x = 0; x < 160; x++)
                for (int y = 0; y < 160; y++)
                {
                    var t = grid.GetTile(x, y);
                    if (!t.resources.Exists(r => r.resourceType == ResourceType.Clay)) continue;
                    clay++;
                    Assert.That(t.type, Is.Not.EqualTo(TileType.ShallowWater).And.Not.EqualTo(TileType.DeepWater));
                    bool waterNext = false;
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            var n = grid.GetTile(x + dx, y + dy);
                            if (n != null && (n.type == TileType.ShallowWater || n.type == TileType.DeepWater)) waterNext = true;
                        }
                    Assert.That(waterNext, Is.True, "clay at " + x + "," + y + " is not on the coast");
                }
            Assert.That(clay, Is.GreaterThan(0), "the test map needs a coast with clay");
        }

        [Test]
        public void Forests_HaveTreesOfAllAges_AndClearings()
        {
            var grid = new WorldGrid(160, 160, Config);
            new WorldGenerationAlgorithm(new WorldGenSettings { startSearchRadius = 10, startScanRadius = 2 },
                                         new PerlinNoise(3), seed: 3, log: Log).GenerateAll(grid);
            var stages = new System.Collections.Generic.HashSet<PlantStage>();
            int forest = 0, open = 0;
            for (int x = 0; x < 160; x++)
                for (int y = 0; y < 160; y++)
                {
                    var t = grid.GetTile(x, y);
                    bool tree = false;
                    foreach (var r in t.resources) if (r.IsTree) { stages.Add(r.stage); tree = true; }
                    if (t.type != TileType.Forest) continue;
                    forest++;
                    if (!tree) open++;
                }
            foreach (var st in new[] { PlantStage.Sapling, PlantStage.YoungTree, PlantStage.Tree, PlantStage.OldTree, PlantStage.DeadTree })
                Assert.That(stages.Contains(st), Is.True, "no " + st + " on the map");
            Assert.That(forest, Is.GreaterThan(100), "the test map needs forest");
            Assert.That(open, Is.GreaterThan(forest / 20), "forests have clearings");
        }

        // Ideas for targeted tests:
        //   - ClassifyTile thresholds
        //   - same seed → same world
        //   - start position is passable
        //   - SeedResources per terrain
    }
}
