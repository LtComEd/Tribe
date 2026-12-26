using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// Little children eat, sleep, play and chat; from labour.childWorkAge they only help carry.
    [TestFixture]
    public class ChildrenDontWorkTests : CoreTestBase
    {
        [Test]
        public void AChild_TakesNoBoardTask_AnAdultDoes()
        {
            var sim = Sim().Size(20, 20).AtHour(10).Build();
            sim.Tasks.Post(new GameTask { kind = GameTaskKind.Clean, origin = TaskOrigin.System, priority = 40,
                                          timing = TaskTiming.DayRound, targetBuildingId = -1, sourceBuildingId = -1,
                                          hasTargetTile = true, targetTile = new GridPos(5, 5) });
            var child = sim.Tribe.Spawn(Sheet().Age(6).Build(), new GridPos(4, 4), withBrain: false);
            var adult = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(4, 4), withBrain: false);
            float score;
            Assert.That(sim.Tasks.BestFor(child.Sheet, child.Body.TilePosition, out score, t => true), Is.Null);
            Assert.That(sim.Tasks.BestFor(adult.Sheet, adult.Body.TilePosition, out score, t => true), Is.Not.Null);
        }
    }
}
