using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="TaskBoard"/>: player orders, who takes them,
    /// priorities against needs, expiry and saving.
    /// </summary>
    [TestFixture]
    public class TaskBoardTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(24, 24).AtHour(9).Build();
        }

        Character Adult(int x, int y) { return _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(x, y)); }

        void RunUntil(System.Func<bool> done, int maxMinutes = 24 * 60)
        {
            for (int i = 0; i < maxMinutes && !done(); i++) _sim.Tick();
        }

        [Test]
        public void OrderAt_PicksTheOrderFromTheTile()
        {
            var site = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(4, 4), skipResourceCheck: true);
            GridBuilder.AddResource(_sim.Grid, 8, 8, ResourceType.Wood, 30f, 0f);

            Assert.That(_sim.Tasks.OrderAt(site.position).kind, Is.EqualTo(GameTaskKind.Build));
            Assert.That(_sim.Tasks.OrderAt(new GridPos(8, 8)).kind, Is.EqualTo(GameTaskKind.Gather));
            Assert.That(_sim.Tasks.OrderAt(new GridPos(12, 12)).kind, Is.EqualTo(GameTaskKind.GoTo));
        }

        [Test]
        public void APreassignedOrder_IsDoneByThatCreature_Only()
        {
            var a = Adult(2, 2);
            var b = Adult(3, 2);
            var order = _sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(15, 15), b.Id);

            RunUntil(() => order.IsFinished);
            Assert.That(order.status, Is.EqualTo(GameTaskStatus.Done));
            Assert.That(b.Body.TilePosition, Is.EqualTo(new GridPos(15, 15)));
            Assert.That(a.Body.TilePosition, Is.Not.EqualTo(new GridPos(15, 15)));
        }

        [Test]
        public void AnOpenOrder_GoesToTheBestSuited_AndIsClaimed()
        {
            var far  = Adult(1, 1);
            var near = Adult(18, 18);
            GridBuilder.AddResource(_sim.Grid, 20, 20, ResourceType.Wood, 500f, 0f);
            var order = _sim.Tasks.Order(GameTaskKind.Gather, new GridPos(20, 20));

            _sim.Tick();
            Assert.That(order.assigneeId, Is.EqualTo(near.Id));
            Assert.That(_sim.Tasks.CanDo(order, far.Sheet), Is.False, "claimed");
            Assert.That(far.Brain.ActiveTask == null || far.Brain.ActiveTask.id != order.id, Is.True);
        }

        [Test]
        public void AGatherOrder_GoesOnUntilTheAmountIsGathered()
        {
            var c = Adult(5, 5);
            GridBuilder.AddResource(_sim.Grid, 7, 7, ResourceType.Berries, 12f, 0f);
            var order = _sim.Tasks.Order(GameTaskKind.Gather, new GridPos(7, 7), c.Id);

            RunUntil(() => order.IsFinished, 3 * 24 * 60);
            Assert.That(order.status, Is.EqualTo(GameTaskStatus.Done));
            Assert.That(order.progress, Is.EqualTo(12f).Within(0.01f));
        }

        [Test]
        public void Orders_BeatWork_ButNotHunger()
        {
            var c = Adult(5, 5);
            var order = _sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(20, 5), c.Id);
            var p = Config.Individuals.tasks.priorities;
            Assert.That(p.order, Is.GreaterThan(p.work));
            Assert.That(p.order, Is.LessThan(p.eat));

            _sim.Dump.Add(ResourceType.Berries, 50f);
            c.Sheet.Hunger = 10f;
            _sim.Tick();
            Assert.That(c.Sheet.Hunger, Is.GreaterThan(10f), "ate first");
            RunUntil(() => order.IsFinished);
            Assert.That(order.status, Is.EqualTo(GameTaskStatus.Done));
        }

        [Test]
        public void UnfinishedOrders_Expire()
        {
            var order = _sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(20, 20));   // nobody to do it
            _sim.AdvanceHours(Config.Individuals.tasks.orderExpiryHours + 1);
            Assert.That(order.status, Is.EqualTo(GameTaskStatus.Failed));
            Assert.That(_sim.Tasks.All.Count, Is.EqualTo(0));
        }

        [Test]
        public void TheBoard_IsSaved()
        {
            var c = Adult(2, 2);
            _sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(20, 20), c.Id);
            _sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(10, 20));

            var json = new TestJsonSerializer();
            var loaded = SaveGameMapper.Restore(json.FromJson<SaveGame>(json.ToJson(SaveGameMapper.Capture(_sim, "t", System.DateTime.UtcNow))),
                                                _sim.Config, NullLog.Instance);
            Assert.That(loaded.Tasks.All.Count, Is.EqualTo(2));
            Assert.That(loaded.Tasks.All[0].assigneeId, Is.EqualTo(c.Id));
            Assert.That(loaded.Tasks.Order(GameTaskKind.GoTo, new GridPos(1, 1)).id, Is.EqualTo(3), "ids go on");
        }
    }
}
