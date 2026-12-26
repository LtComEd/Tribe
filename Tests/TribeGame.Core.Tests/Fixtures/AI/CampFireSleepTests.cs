using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// There are no tents: people without a home sleep by the camp fire.
    [TestFixture]
    public class CampFireSleepTests : CoreTestBase
    {
        [Test]
        public void TheHomeless_SleepByTheCampFire()
        {
            var sim  = Sim().Size(40, 40).AtHour(22).Build();
            var fire = sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(20, 20), skipResourceCheck: true);
            sim.Construction.Complete(fire);
            var c = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(14, 20));
            c.Sheet.Rest = 30f; c.Sheet.Hunger = 100f;

            sim.AdvanceHours(2);
            int radius = sim.Construction.Catalog.Get(BuildingType.CampFire).warmthRadius;
            Assert.That(fire.DistanceTo(c.Body.TilePosition), Is.LessThanOrEqualTo(radius), "by the fire");
            Assert.That(c.Brain.State, Is.EqualTo(BrainState.Sleeping));
        }
    }
}
