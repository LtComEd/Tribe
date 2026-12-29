using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="WorkBehaviour"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class WorkBehaviourTests : CoreTestBase
    {
        WorkBehaviour _sut;
        BrainAgent _agent;
        FakeCharacterBody _body;
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim   = Sim().Size(10, 10).AtHour(12).Build();
            _body  = new FakeCharacterBody(new GridPos(5, 5));
            _agent = new BrainAgent(Sheet().Build(), _body, _sim);
            _sut   = new WorkBehaviour(_agent);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.TryStart(), Throws.Nothing);
        }

        [Test]
        public void WithAStockpile_HarvestIsCarried_ThenHandedIn()
        {
            var pile = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(1, 1), skipResourceCheck: true);
            _sim.Construction.Complete(pile);
            GridBuilder.AddResource(_sim.Grid, 5, 5, ResourceType.Wood, 100f, 0f);

            _sut.CompleteGather(BrainTask.Gather(new GridPos(5, 5), ResourceType.Wood, SkillType.Woodcutting));
            float carried = _agent.Cargo.Get(ResourceType.Wood);
            Assert.That(carried, Is.GreaterThan(0f));
            Assert.That(pile.GetStored(ResourceType.Wood), Is.EqualTo(0f), "not in the pile yet");

            _body.TilePosition = pile.position;
            _sut.CompleteHaul(BrainTask.Haul(pile.position, pile.id));
            Assert.That(_agent.Cargo.IsEmpty, Is.True);
            Assert.That(pile.GetStored(ResourceType.Wood), Is.EqualTo(carried));
        }

        [Test]
        public void BeforeAnyPileIsFinished_HarvestIsDroppedWhereItWasGathered()
        {
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(9, 9), skipResourceCheck: true);
            _sim.Construction.Complete(fire);
            var site = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(1, 1));   // not finished
            GridBuilder.AddResource(_sim.Grid, 5, 5, ResourceType.Wood, 100f, 0f);

            float got = _sut.CompleteGather(BrainTask.Gather(new GridPos(5, 5), ResourceType.Wood, SkillType.Woodcutting));
            Assert.That(got, Is.GreaterThan(0f));
            Assert.That(_agent.Cargo.IsEmpty, Is.True, "not carried");
            Assert.That(_sim.Ground.AmountAt(new GridPos(5, 5), ResourceType.Wood), Is.EqualTo(got), "on the ground there");
            Assert.That(_sim.Dump.GetAmount(ResourceType.Wood), Is.EqualTo(0f), "nothing is added to the settlers' goods");

            _sim.Construction.Complete(site);
            _sim.BuildingTasks.Refresh();
            var haul = _sim.Tasks.Find(t => t.kind == GameTaskKind.Haul && t.hasTargetTile && t.targetTile == new GridPos(5, 5));
            Assert.That(haul, Is.Not.Null, "once the pile stands, the wood is carried there");
            Assert.That(haul.requiredJob, Is.EqualTo(JobType.Idle));
        }

        [Test]
        public void TheSettlersGoods_AreOnlyCarriedAway()
        {
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(9, 9), skipResourceCheck: true);
            _sim.Construction.Complete(fire);
            var pile = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(1, 1), skipResourceCheck: true);
            _sim.Construction.Complete(pile);
            _sim.Dump.Add(ResourceType.Wood, 40f);
            _agent.Cargo.Add(ResourceType.Wood, 12f);

            Assert.That(_sut.TryHaul(), Is.True);
            Assert.That(_agent.CurrentTask.buildingId, Is.EqualTo(pile.id), "harvest goes to the pile, not the camp fire");
            _sut.CompleteHaul(_agent.CurrentTask);
            Assert.That(pile.GetStored(ResourceType.Wood), Is.EqualTo(12f));
            Assert.That(_sim.Dump.GetAmount(ResourceType.Wood), Is.EqualTo(40f));

            _sim.BuildingTasks.Refresh();
            var sort = _sim.Tasks.Find(t => t.kind == GameTaskKind.Haul && t.sourceBuildingId == fire.id);
            Assert.That(sort, Is.Not.Null, "the settlers' wood is carried to the pile");
            Assert.That(sort.requiredJob, Is.EqualTo(JobType.Idle));
        }

        [Test]
        public void TheLastHarvest_MayOverload_ThenItIsHauled()
        {
            var pile = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(1, 1), skipResourceCheck: true);
            _sim.Construction.Complete(pile);
            GridBuilder.AddResource(_sim.Grid, 5, 5, ResourceType.Wood, 1000f, 0f);
            var gather = BrainTask.Gather(new GridPos(5, 5), ResourceType.Wood, SkillType.Woodcutting);

            int actions = 0;
            while (!_agent.IsLoaded && actions++ < 50) _sut.CompleteGather(gather);
            Assert.That(_agent.Load, Is.GreaterThanOrEqualTo(1f));
            Assert.That(_agent.Load, Is.LessThanOrEqualTo(_agent.Sheet.Species.body.overloadMax + 1e-3f));

            Assert.That(_sut.TryStart(), Is.True);
            Assert.That(_agent.CurrentTask.kind, Is.EqualTo(TaskKind.Haul), "loaded: off to the stockpile");
        }

        [Test]
        public void WithoutAStockpile_HarvestGoesStraightToTheStore()
        {
            GridBuilder.AddResource(_sim.Grid, 5, 5, ResourceType.Wood, 100f, 0f);
            _sut.CompleteGather(BrainTask.Gather(new GridPos(5, 5), ResourceType.Wood, SkillType.Woodcutting));
            Assert.That(_agent.Cargo.IsEmpty, Is.True);
            Assert.That(_sim.Dump.GetAmount(ResourceType.Wood), Is.GreaterThan(0f));
        }

        [Test]
        public void AnAxe_CutsMoreWood()
        {
            GridBuilder.AddResource(_sim.Grid, 5, 5, ResourceType.Wood, 100f, 0f);
            _sut.CompleteGather(BrainTask.Gather(new GridPos(5, 5), ResourceType.Wood, SkillType.Woodcutting));
            float bare = _sim.Dump.GetAmount(ResourceType.Wood);

            _agent.Sheet.tool = ToolType.Axe;
            _sut.CompleteGather(BrainTask.Gather(new GridPos(5, 5), ResourceType.Wood, SkillType.Woodcutting));
            float withAxe = _sim.Dump.GetAmount(ResourceType.Wood) - bare;
            Assert.That(withAxe, Is.GreaterThan(bare * 1.4f));
        }

        [TestCase(30, false, true)] [TestCase(50, false, false)] [TestCase(50, true, true)] [TestCase(110, true, false)]
        public void BuildingMaterial_IsFetchedFromFurther_ThanFitsTheJobHours(int tiles, bool far, bool goes)
        {
            var sim = Sim().Size(130, 5).AtHour(6).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.MaterialStockpile, new GridPos(1, 1), skipResourceCheck: true);
            sim.Construction.Complete(pile);
            sim.Config.Individuals.gathering.searchRadius = 120;
            GridBuilder.AddResource(sim.Grid, 1 + tiles, 2, ResourceType.Clay, 100f, 0f);
            var sheet = Sheet().Age(30).Build();
            sheet.Dexterity = 10; sheet.currentJob = JobType.Carpenter;
            var work = new WorkBehaviour(new BrainAgent(sheet, new CharacterBody(sheet, sim.Pathfinder, new GridPos(1, 1)), sim));
            Assert.That(work.TryGatherFor(ResourceType.Clay, far), Is.EqualTo(goes));
        }

        [Test]
        public void AJob_IsWorkedForNineHoursADay()
        {
            GridBuilder.AddResource(_sim.Grid, 6, 5, ResourceType.Wood, 1000f, 0f);
            _agent.Sheet.currentJob = JobType.Woodcutter;

            Assert.That(_sut.TryStart(), Is.True);
            for (int m = 0; m < 9 * 60; m++) _agent.CountWorkMinute();

            Assert.That(_agent.JobHoursToday, Is.EqualTo(9f).Within(0.01f));
            Assert.That(_agent.DoneWithJobForToday, Is.True);
            Assert.That(_sut.TryStart(), Is.False, "the rest of the day is free");
        }

        [Test]
        public void WithoutAJob_HoursAreNotLimited()
        {
            GridBuilder.AddResource(_sim.Grid, 6, 5, ResourceType.Wood, 1000f, 0f);
            Assert.That(_sut.TryStart(), Is.True);
            for (int m = 0; m < 12 * 60; m++) _agent.CountWorkMinute();
            Assert.That(_agent.DoneWithJobForToday, Is.False);
            Assert.That(_sut.TryStart(), Is.True);
        }

        // Ideas for targeted tests:
        //   - only during work hours
        //   - job → resource mapping from config
        //   - carpenter builds, else idle tasks
        //   - gathering adds to the store and makes noise
    }
}
