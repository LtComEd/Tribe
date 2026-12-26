using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Before a new game the start site is chosen over the inner half of the
    /// map (StartSiteFinder); the build zone goes there and the settlers
    /// arrive in its middle (SettlementPlanner.ChooseStart).
    /// </summary>
    [TestFixture]
    public class StartSiteTests : CoreTestBase
    {
        ConstructionConfig C { get { return Config.Construction; } }

        static void Fill(SimulationContext sim, int x0, int y0, int x1, int y1, TileType type)
        {
            for (int x = x0; x < x1; x++)
                for (int y = y0; y < y1; y++)
                    sim.Grid.GetTile(x, y).SetType(type, sim.Config.GetTile(type));
        }

        static bool Inside(StartSiteFinder.Site s, int x, int y)
        {
            return x >= s.corner.x && x < s.corner.x + s.size && y >= s.corner.y && y < s.corner.y + s.size;
        }

        [Test]
        public void TheSite_LiesInTheInnerHalfOfTheMap()
        {
            var sim = Sim().Size(120, 120).Build();
            var s = StartSiteFinder.Find(sim.Grid, C);
            Assert.That(s.centre.x, Is.InRange(30, 89));
            Assert.That(s.centre.y, Is.InRange(30, 89));
            Assert.That(s.size, Is.EqualTo(C.startZoneSize));
            Assert.That(s.meetsRules, Is.True);
        }

        [Test]
        public void TheBestLandIsChosen_NotTheMiddle()
        {
            // Forest everywhere but a grass meadow off the centre, still in the inner half.
            var sim = Sim().Size(120, 120, TileType.Forest).Build();
            Fill(sim, 70, 30, 100, 60, TileType.Grass);
            var s = StartSiteFinder.Find(sim.Grid, C);
            Assert.That(s.meetsRules, Is.True);
            Assert.That(s.plains, Is.GreaterThanOrEqualTo(C.startZoneMinPlains));
            Assert.That(Inside(s, 80, 45), Is.True, "on the meadow: " + s);
        }

        [Test]
        public void AMeadowOutsideTheInnerHalf_IsNotTaken()
        {
            var sim = Sim().Size(120, 120, TileType.Forest).Build();
            Fill(sim, 0, 0, 25, 25, TileType.Grass);           // a corner of the map
            var s = StartSiteFinder.Find(sim.Grid, C);
            Assert.That(s.meetsRules, Is.False, "nothing in the inner half has the plains");
            Assert.That(s.centre.x, Is.InRange(30, 89));
            Assert.That(s.centre.y, Is.InRange(30, 89));
        }

        [Test]
        public void AZoneARiverCutsInTwo_IsNotTaken()
        {
            // A deep river down the middle: little water, but the land on its far side can't be walked to.
            var sim = Sim().Size(80, 80).Build();
            Fill(sim, 40, 0, 41, 80, TileType.DeepWater);
            var s = StartSiteFinder.Find(sim.Grid, C, new GridPos(40, 40));
            Assert.That(s.meetsRules, Is.True);
            // At most a sliver (under 10 %) of the zone may lie beyond the river.
            int left = 40 - s.corner.x, right = s.corner.x + s.size - 41;
            int beyond = left <= 0 || right <= 0 ? 0 : System.Math.Min(left, right);
            Assert.That(beyond, Is.LessThan(s.size / 10f), "the river cuts through " + s);
            Assert.That(StartSiteFinder.Walkable(sim.Grid, 28, 28, 25), Is.False, "a square across the river");
        }

        [Test]
        public void ChooseStart_MarksTheZone_AndTheSettlersArriveInIt()
        {
            var sim = Sim().Size(100, 100, TileType.Forest).Build();
            Fill(sim, 55, 30, 85, 60, TileType.Grass);
            var start = sim.Planner.ChooseStart();
            Assert.That(sim.Zones.All.Count, Is.EqualTo(1), "the start zone");
            sim.Tribe.Settle(start, 12, Config.Individuals.generation.parsedStartingStock);

            var zone = sim.Zones.All[0];
            Assert.That(zone.Contains(start.x, start.y), Is.True, "the camp in the zone");
            foreach (var c in sim.Tribe.Members)
                Assert.That(GridPos.Chebyshev(c.Body.TilePosition, start), Is.LessThanOrEqualTo(6), c.Sheet.FullName + " arrived far from the camp");
            Assert.That(sim.Planner.CampCentre, Is.EqualTo(start));
            Assert.That(sim.Diagnostics.WithCode("start.site").Count, Is.EqualTo(1));
        }
    }
}
