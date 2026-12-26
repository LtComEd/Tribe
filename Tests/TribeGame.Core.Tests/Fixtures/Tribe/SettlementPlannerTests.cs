using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SettlementPlanner"/>: the camp fire, the
    /// settlement sites and enough huts for everyone.
    /// </summary>
    [TestFixture]
    public class SettlementPlannerTests : CoreTestBase
    {
        SimulationContext _sim;
        static readonly GridPos Arrival = new GridPos(15, 15);

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(30, 30).AtHour(8).Build();
        }

        void People(int n)
        {
            for (int i = 0; i < n; i++) _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(2 + i % 10, 2 + i / 10));
        }

        int CountOf(BuildingType type)
        {
            int n = 0;
            foreach (var b in _sim.Grid.Buildings) if (b.buildingType == type) n++;
            return n;
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sim.Planner.OnHour(), Throws.Nothing);
        }

        [Test]
        public void TheCampFire_IsLaidOutWhereTheyArrive_ForFree_AndLeftToTheCarpenter()
        {
            _sim.Planner.OnSettled(Arrival);
            var fire = _sim.Grid.GetBuildingAt(Arrival);
            Assert.That(fire.buildingType, Is.EqualTo(BuildingType.CampFire));
            Assert.That(fire.isConstructed, Is.False);
            Assert.That(_sim.Planner.CampCentre, Is.EqualTo(Arrival));
        }

        [Test]
        public void SettlementSites_ThenHuts_OneAtATime_UntilEveryoneHasAPlace()
        {
            People(10);
            _sim.Dump.Add(ResourceType.Wood, 1000f);
            _sim.Dump.Add(ResourceType.Clay, 1000f);
            _sim.Dump.Add(ResourceType.Stone, 1000f);
            _sim.Planner.OnSettled(Arrival);

            Assert.That(CountOf(BuildingType.Well), Is.EqualTo(1), "the well comes right after the camp fire");
            Assert.That(CountOf(BuildingType.FoodStockpile), Is.EqualTo(1));
            Assert.That(CountOf(BuildingType.Woodpile), Is.EqualTo(1));
            Assert.That(CountOf(BuildingType.Butchery), Is.EqualTo(1));
            Assert.That(CountOf(BuildingType.Hut), Is.EqualTo(1), "one open hut site at a time");

            // Finish each hut as it is laid out: 10 people need 3 huts of 4.
            for (int i = 0; i < 5; i++)
            {
                foreach (var b in new List<BuildingData>(_sim.Grid.Buildings))
                    if (b.buildingType == BuildingType.Hut && !b.isConstructed) _sim.Construction.Complete(b);
                _sim.Planner.Plan();
            }
            Assert.That(CountOf(BuildingType.Hut), Is.EqualTo(3));
            Assert.That(_sim.Planner.HousingShortfall(), Is.EqualTo(0));
        }

        [Test]
        public void WhatCannotBePaid_IsReportedAsMissing()
        {
            People(4);
            _sim.Dump.Add(ResourceType.Wood, 1000f);   // no clay
            _sim.Planner.OnSettled(Arrival);

            Assert.That(CountOf(BuildingType.Hut), Is.EqualTo(0));
            Assert.That(_sim.Planner.MissingMaterials.ContainsKey(ResourceType.Clay), Is.True);
        }

        [Test]
        public void Sites_KeepAFreeTileBetweenThem()
        {
            People(20);
            _sim.Dump.Add(ResourceType.Wood, 1000f);
            _sim.Dump.Add(ResourceType.Clay, 1000f);
            _sim.Planner.OnSettled(Arrival);

            var all = new List<BuildingData>(_sim.Grid.Buildings);
            foreach (var a in all)
                foreach (var b in all)
                    if (a != b) Assert.That(GridPos.Chebyshev(a.position, b.position), Is.GreaterThan(1));
        }

        [Test]
        public void TheCarpenter_GathersWhatTheNextBuildingLacks()
        {
            People(3);
            var carpenter = _sim.Tribe.Spawn(Sheet().Age(25).Job(JobType.Carpenter).Build(), new GridPos(4, 4));
            _sim.Dump.Add(ResourceType.Wood, 1000f);
            _sim.Planner.OnSettled(Arrival);
            foreach (var b in new List<BuildingData>(_sim.Grid.Buildings)) _sim.Construction.Complete(b);
            GridBuilder.AddResource(_sim.Grid, 5, 5, ResourceType.Clay, 50f, 0f);
            _sim.Planner.Plan();
            _sim.BuildingTasks.Refresh();

            var supply = new List<GameTask>(_sim.Tasks.All).Find(t => t.kind == GameTaskKind.Supply && t.resource == ResourceType.Clay);
            Assert.That(supply, Is.Not.Null, "the missing clay is a task");
            Assert.That(supply.requiredJob, Is.EqualTo(JobType.Carpenter));

            for (int i = 0; i < 6 * 60 && _sim.Goods.Amount(ResourceType.Clay) <= 0f; i++) _sim.Tick();
            Assert.That(_sim.Goods.Amount(ResourceType.Clay), Is.GreaterThan(0f), "the carpenter fetched clay");
            Assert.That(carpenter.Sheet.isAlive, Is.True);
        }

        [Test]
        public void TheCarpenter_BuildsTheSites_FromTheBoard()
        {
            People(3);
            _sim.Tribe.Spawn(Sheet().Age(25).Job(JobType.Carpenter).Skill(SkillType.Carpentry, 30f).Build(), new GridPos(14, 14));
            _sim.Dump.Add(ResourceType.Wood, 1000f);
            _sim.Planner.OnSettled(Arrival);

            for (int i = 0; i < 3 * 24 * 60 && !_sim.Grid.GetBuildingAt(Arrival).isConstructed; i++) _sim.Tick();
            Assert.That(_sim.Grid.GetBuildingAt(Arrival).isConstructed, Is.True, "the camp fire was built");
        }
    }
}
