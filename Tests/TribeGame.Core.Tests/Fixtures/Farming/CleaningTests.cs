using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class CleaningTests : CoreTestBase
    {
        SimulationContext _sim;
        BuildingData _pile;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(20, 20).AtHour(0).Build();
            _pile = _sim.Construction.PlaceBuilding(BuildingType.FoodStockpile, new GridPos(8, 8), skipResourceCheck: true);
            _pile.isConstructed = true;
        }

        [Test]
        public void SpoiledFood_StaysAtThePile_AndTakesUpRoom()
        {
            float cap = _sim.Stockpiles.Capacity(_pile);
            _pile.AddStored(ResourceType.RawMeat, 100f);
            _sim.AdvanceHours(24 * (Config.GetItem(ResourceType.RawMeat).shelfLifeDays + 1));
            Assert.That(_pile.GetStored(ResourceType.RawMeat), Is.EqualTo(0f));
            Assert.That(_pile.spoiled, Is.EqualTo(100f).Within(0.01f));
            Assert.That(_sim.Stockpiles.Room(_pile), Is.EqualTo(cap - 100f).Within(0.01f));
        }

        [Test]
        public void SpoiledFood_IsClearedBySomeoneWithoutAJob()
        {
            _sim.AdvanceHours(8);   // work hours
            _pile.spoiled = 50f;
            _sim.BuildingTasks.OnHour();
            var task = _sim.Tasks.Find(t => t.kind == GameTaskKind.Clean && t.targetBuildingId == _pile.id);
            Assert.That(task, Is.Not.Null);
            Assert.That(task.requiredJob, Is.EqualTo(JobType.Idle));

            var idle = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 2));
            for (int m = 0; m < 6 * 60 && _pile.spoiled > 0f; m++) _sim.Tick();
            Assert.That(_pile.spoiled, Is.EqualTo(0f));
        }

        [Test]
        public void AWoodcutter_DoesntClean()
        {
            _pile.spoiled = 50f;
            _sim.BuildingTasks.OnHour();
            var task = _sim.Tasks.Find(t => t.kind == GameTaskKind.Clean);
            Assert.That(_sim.Tasks.CanDo(task, Sheet().Age(30).Job(JobType.Woodcutter).Build()), Is.False);
            Assert.That(_sim.Tasks.CanDo(task, Sheet().Age(30).Build()), Is.True);
        }

        [Test]
        public void AFullPile_IsntGatheredFor()
        {
            var me = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 2), withBrain: false);
            var work = new WorkBehaviour(new BrainAgent(me.Sheet, me.Body, _sim));
            Assert.That(work.Wanted(ResourceType.Berries), Is.True);
            _pile.AddStored(ResourceType.Berries, _sim.Stockpiles.Capacity(_pile));
            Assert.That(work.Wanted(ResourceType.Berries), Is.False);
            _pile.TakeStored(ResourceType.Berries, 100f);
            _pile.spoiled = 100f;
            Assert.That(work.Wanted(ResourceType.Berries), Is.False, "spoiled food fills it too, until cleared");
        }

        [Test]
        public void WhatWaitsAtTheDump_CountsAgainstThePilesRoom()
        {
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(14, 14), skipResourceCheck: true);
            var me = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 2), withBrain: false);
            var work = new WorkBehaviour(new BrainAgent(me.Sheet, me.Body, _sim));
            // Mushrooms: no food limit of their own, so only the pile's room counts.
            _sim.Dump.Add(ResourceType.Mushrooms, _sim.Stockpiles.Capacity(_pile) - 5f);
            Assert.That(work.Wanted(ResourceType.Mushrooms), Is.True, "5 still fit");
            _sim.Dump.Add(ResourceType.Mushrooms, 5f);
            Assert.That(work.Wanted(ResourceType.Mushrooms), Is.False, "the dump's mushrooms will fill the pile");
            Assert.That(fire, Is.Not.Null);
        }

        [Test]
        public void OnlyTheButcher_CarriesMeatFromTheButchery()
        {
            var shop = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(2, 14), skipResourceCheck: true);
            shop.isConstructed = true;
            shop.AddStored(ResourceType.RawMeat, 40f);
            _sim.BuildingTasks.OnHour();
            var haul = _sim.Tasks.Find(t => t.kind == GameTaskKind.Haul && t.sourceBuildingId == shop.id);
            Assert.That(haul, Is.Not.Null);
            Assert.That(_sim.Tasks.CanDo(haul, Sheet().Age(30).Build()), Is.False);
            Assert.That(_sim.Tasks.CanDo(haul, Sheet().Age(30).Job(JobType.Butcher).Build()), Is.True);
        }
    }
}
