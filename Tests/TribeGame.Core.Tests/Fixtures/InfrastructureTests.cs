using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Checks that the test harness itself works: config loading, builders,
    /// fakes, and a full headless simulation. If these fail, fix the harness
    /// before trusting any other test.
    /// </summary>
    [TestFixture]
    public class InfrastructureTests : CoreTestBase
    {
        [Test]
        public void RealConfig_LoadsWithoutProblems()
        {
            Assert.That(Config.Problems, Is.Empty, string.Join("\n", Config.Problems));
        }

        [Test]
        public void TestConfig_LoadWith_AppliesEdits()
        {
            var broken = TestConfig.LoadWith(src => src.tiles = "");
            Assert.That(broken.Problems, Is.Not.Empty);
        }

        [Test]
        public void FakeRandom_ReturnsScriptedValuesThenFallsBack()
        {
            var rng = new FakeRandom().Enqueue(0.0, 0.999);
            Assert.That(rng.Range(1, 7), Is.EqualTo(1));
            Assert.That(rng.Range(1, 7), Is.EqualTo(6));
            Assert.That(rng.Remaining, Is.EqualTo(0));
            Assert.That(() => rng.Value, Throws.Nothing);
        }

        [Test]
        public void GridBuilder_TopRowIsHighestY()
        {
            var grid = Grid(
                "^.",
                "..");
            Assert.That(grid.GetTile(0, 1).type, Is.EqualTo(TileType.Mountain));
            Assert.That(grid.GetTile(0, 0).type, Is.EqualTo(TileType.Grass));
        }

        [Test]
        public void FakeCharacterBody_RecordsMovesAndArrivesOnDemand()
        {
            var body = new FakeCharacterBody();
            body.MoveTo(new GridPos(3, 0));
            Assert.That(body.IsBusy, Is.True);
            body.CompletePendingMove();
            Assert.That(body.IsMoving, Is.False);
            Assert.That(body.TilePosition, Is.EqualTo(new GridPos(3, 0)));
            Assert.That(body.MoveRequests.Count, Is.EqualTo(1));
        }

        [Test]
        public void SimBuilder_BuildsAWiredContext()
        {
            var sim = Sim().Map(
                "....",
                ".f..",
                "....").Build();
            Assert.That(sim.Grid.GetTile(1, 1).type, Is.EqualTo(TileType.Forest));
            Assert.That(() => sim.Calendar.AdvanceHours(GameCalendar.HoursPerDay), Throws.Nothing);
        }

        [Test, Category("Smoke")]
        public void HeadlessSimulation_RunsForAWeek()
        {
            var sim = Sim().Size(40, 40).AtHour(6).Build();
            new WorldGenerationAlgorithm(new WorldGenSettings { startSearchRadius = 8, startScanRadius = 3 },
                                         new PerlinNoise(3), seed: 3, log: Log).GenerateAll(sim.Grid);
            for (int x = 15; x < 25; x++)
                GridBuilder.AddResource(sim.Grid, x, 20, ResourceType.Berries, 100f, 1f);

            sim.Tribe.Settle(new GridPos(20, 20), 5);

            sim.AdvanceHours(7 * GameCalendar.HoursPerDay);

            Assert.That(sim.EventLog.History.Count, Is.GreaterThan(0));
            Assert.That(Log.Errors, Is.Empty);
        }
    }
}
