using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="LabourSystem"/>: settlement sites and their
    /// builder, job quotas and the tools that come with the jobs.
    /// </summary>
    [TestFixture]
    public class LabourSystemTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(30, 30).AtHour(8).Build();
        }

        void SettleAdults(int n)
        {
            _sim.Dump.Add(ResourceType.Wood, 100f);
            _sim.Dump.Add(ResourceType.Stone, 20f);   // the well comes first
            for (int i = 0; i < n; i++) _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(10 + i % 5, 10 + i / 5));
            _sim.Labour.AssignSettlerJobs();
            _sim.Planner.OnSettled(new GridPos(15, 15));
            _sim.Labour.OnSettled();
        }

        int Count(JobType job)
        {
            int n = 0;
            foreach (var c in _sim.Tribe.Members) if (c.Sheet.currentJob == job) n++;
            return n;
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sim.Labour.OnDay(), Throws.Nothing);
        }

        [Test]
        public void Slots_AreTenPercentRoundedUp()
        {
            Assert.That(LabourSystem.Slots(0.1f, 0),  Is.EqualTo(0));
            Assert.That(LabourSystem.Slots(0.1f, 8),  Is.EqualTo(1));
            Assert.That(LabourSystem.Slots(0.1f, 10), Is.EqualTo(1));
            Assert.That(LabourSystem.Slots(0.1f, 20), Is.EqualTo(2));
            Assert.That(LabourSystem.Slots(0.1f, 21), Is.EqualTo(3));
            Assert.That(LabourSystem.Slots(0f, 50),   Is.EqualTo(0));
        }

        [Test]
        public void Settling_LaysOutTheCamp_WithOneCarpenterForAllSites()
        {
            SettleAdults(8);

            var sites = new List<BuildingData>(_sim.Grid.Buildings);
            foreach (var type in new[] { BuildingType.CampFire, BuildingType.FoodStockpile,
                                         BuildingType.Woodpile, BuildingType.Butchery })
                Assert.That(sites.Exists(b => b.buildingType == type), Is.True, type.ToString());
            Assert.That(sites.TrueForAll(b => !b.isConstructed), Is.True, "the carpenter builds everything");
            Assert.That(Count(JobType.Carpenter), Is.EqualTo(1));
            foreach (var b in sites)
            {
                // The camp fire came with the settlers; the others first want their wood carried over.
                var kind = b.awaitingMaterials ? GameTaskKind.Supply : GameTaskKind.Build;
                var task = new List<GameTask>(_sim.Tasks.All).Find(t => t.kind == kind && t.targetBuildingId == b.id);
                Assert.That(task, Is.Not.Null, "a " + kind + " task for " + b.buildingType);
                Assert.That(task.hasRequiredJob && task.requiredJob == JobType.Carpenter, Is.True);
            }
            Assert.That(sites.Find(b => b.buildingType == BuildingType.CampFire).awaitingMaterials, Is.False);
        }

        [Test]
        public void TwentyAdults_GetTwoWoodcuttersWithAxes_AndAHunterAndAFarmerWithTools()
        {
            SettleAdults(20);

            Assert.That(Count(JobType.Woodcutter), Is.EqualTo(2));
            Assert.That(Count(JobType.Hunter), Is.EqualTo(1), "the settlers' hunter");
            Assert.That(Count(JobType.Farmer), Is.EqualTo(1), "the settlers' farmer");
            Assert.That(Count(JobType.Gatherer), Is.EqualTo(0), "the two food slots are filled by them");

            foreach (var c in _sim.Tribe.Members)
            {
                var expected = _sim.Config.ToolForJob(c.Sheet.currentJob);
                Assert.That(c.Sheet.tool, Is.EqualTo(expected), c.Sheet.currentJob.ToString());
            }
            Assert.That(_sim.Config.ToolForJob(JobType.Woodcutter), Is.EqualTo(ToolType.Axe));
        }

        [Test]
        public void TwelveSettlers_StartWithAHunterAndAFarmer_TheBestAtTheirSkills()
        {
            _sim.Dump.Add(ResourceType.Wood, 100f);
            _sim.Dump.Add(ResourceType.Stone, 20f);
            for (int i = 0; i < 11; i++) _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(10 + i % 5, 10 + i / 5));
            var hunter = _sim.Tribe.Spawn(Sheet().Age(25).Skill(SkillType.Hunting, 60f).Build(), new GridPos(16, 12));
            var farmer = _sim.Tribe.Spawn(Sheet().Age(25).Skill(SkillType.Farming, 60f).Build(), new GridPos(17, 12));
            _sim.Labour.AssignSettlerJobs();   // as Tribe.Settle does, before planning
            _sim.Planner.OnSettled(new GridPos(15, 15));
            _sim.Labour.OnSettled();
            Assert.That(hunter.Sheet.currentJob, Is.EqualTo(JobType.Hunter));
            Assert.That(farmer.Sheet.currentJob, Is.EqualTo(JobType.Farmer));
            Assert.That(farmer.Sheet.tool, Is.EqualTo(_sim.Config.ToolForJob(JobType.Farmer)));
            Assert.That(_sim.Farms.IsFarmer(farmer.Sheet), Is.True, "the farmer sows");
        }

        [Test]
        public void ThirtyAdults_AddAGatherer_ToTheSettlersHunterAndFarmer()
        {
            SettleAdults(30);
            Assert.That(Count(JobType.Hunter) + Count(JobType.Farmer) + Count(JobType.Gatherer), Is.EqualTo(3));
            Assert.That(Count(JobType.Gatherer), Is.EqualTo(1));
        }

        [Test]
        public void AButcher_IsNominated_ForTheButchery()
        {
            SettleAdults(8);
            Assert.That(Count(JobType.Butcher), Is.EqualTo(1));
            foreach (var c in _sim.Tribe.Members)
                if (c.Sheet.currentJob == JobType.Butcher) Assert.That(c.Sheet.tool, Is.EqualTo(ToolType.Knife));
        }

        [Test]
        public void Children_AreNotGivenJobs()
        {
            for (int i = 0; i < 5; i++) _sim.Tribe.Spawn(Sheet().Age(6).Build(), new GridPos(3, 3 + i));
            _sim.Labour.AssignJobs();
            Assert.That(Count(JobType.Idle), Is.EqualTo(5));
        }

        [Test]
        public void TheBestSkilled_GetsTheJob()
        {
            _sim.Tribe.Spawn(Sheet().Age(30).Skill(SkillType.Woodcutting, 5f).Build(),  new GridPos(3, 3));
            var best = _sim.Tribe.Spawn(Sheet().Age(30).Skill(SkillType.Woodcutting, 40f).Build(), new GridPos(4, 3));
            _sim.Labour.AssignJobs();
            Assert.That(best.Sheet.currentJob, Is.EqualTo(JobType.Woodcutter));
        }

        [Test]
        public void ADeadCarpenter_IsReplaced_WhileThereAreSites()
        {
            SettleAdults(8);
            foreach (var c in new List<Character>(_sim.Tribe.Members))
                if (c.Sheet.currentJob == JobType.Carpenter) c.Die("test");
            Assert.That(Count(JobType.Carpenter), Is.EqualTo(0));

            _sim.Labour.OnDay();
            Assert.That(Count(JobType.Carpenter), Is.EqualTo(1));
        }
    }
}
