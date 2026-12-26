using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="Brain"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class BrainTests : CoreTestBase
    {
        Brain _sut;
        FakeCharacterBody _body;
        SimulationContext _sim;
        CharacterSheet _sheet;

        [SetUp]
        public void SetUp()
        {
            _sim   = Sim().Size(10, 10).AtHour(12).Build();
            _sheet = Sheet().Build();
            _body  = new FakeCharacterBody(new GridPos(5, 5));
            _sut   = new Brain(_sheet, _body, _sim);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.Update(), Throws.Nothing);
        }

        /// A woodcutter walking to a tree with a wood pile in place.
        void StartAWorkWalk()
        {
            var pile = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(1, 1), skipResourceCheck: true);
            _sim.Construction.Complete(pile);
            GridBuilder.AddResource(_sim.Grid, 9, 9, ResourceType.Wood, 100f, 0f);
            _sheet.currentJob = JobType.Woodcutter;
            _sheet.Hunger = 60f;
            _sut.Update();                                    // decide: work
            Assert.That(_sut.ActiveTask.kind, Is.EqualTo(GameTaskKind.Work));
            Assert.That(_sut.CurrentTask.kind, Is.EqualTo(TaskKind.Gather));
            Assert.That(_body.IsMoving, Is.True);
        }

        [Test]
        public void EveryDecision_IsAnActiveTask_WithItsPriority()
        {
            StartAWorkWalk();
            Assert.That(_sut.ActiveTask.priority, Is.EqualTo(Config.Individuals.tasks.priorities.work));
            Assert.That(_sut.ActiveTask.origin, Is.EqualTo(TaskOrigin.Routine));
        }

        [Test]
        public void UrgentHunger_PausesTheWork_ThenTheWorkIsResumed()
        {
            StartAWorkWalk();
            _sim.Dump.Add(ResourceType.Berries, 50f);
            _sheet.Hunger = Config.Individuals.tasks.urgentHunger - 1f;

            _sut.OnHour();                                    // too hungry to go on
            Assert.That(_body.IsMoving, Is.False);
            Assert.That(_sut.PausedTasks.Count, Is.EqualTo(1));
            Assert.That(_sut.PausedTasks[0].Step.kind, Is.EqualTo(TaskKind.Gather));

            _sut.Update();                                    // eats from the store (instantly, again and again)
            for (int i = 0; i < 10 && _sut.PausedTasks.Count > 0; i++) _sut.Update();
            Assert.That(_sheet.Hunger, Is.GreaterThan(Config.Individuals.thresholds.seekFood));
            Assert.That(_sut.PausedTasks.Count, Is.EqualTo(0), "the work was taken up again");
            Assert.That(_sut.ActiveTask.kind, Is.EqualTo(GameTaskKind.Work));
            Assert.That(_sut.CurrentTask.target, Is.EqualTo(new GridPos(9, 9)));
            Assert.That(_body.IsMoving, Is.True);
        }

        [Test]
        public void MildHunger_DoesNotInterrupt()
        {
            StartAWorkWalk();
            _sheet.Hunger = Config.Individuals.thresholds.seekFood - 1f;   // hungry, not urgent
            _sut.OnHour();
            Assert.That(_body.IsMoving, Is.True);
            Assert.That(_sut.PausedTasks.Count, Is.EqualTo(0));
        }

        [Test]
        public void TheAgenda_IsSaved()
        {
            StartAWorkWalk();
            _sheet.Hunger = 1f;
            _sut.OnHour();
            var copy = new Brain(_sheet, _body, _sim);
            copy.Restore(_sut.Capture());
            Assert.That(copy.PausedTasks.Count, Is.EqualTo(1));
            Assert.That(copy.PausedTasks[0].Step.target, Is.EqualTo(new GridPos(9, 9)));
        }

        [Test]
        public void WithNothingToDo_AJobHolderIsIdle_AndNoJobHoursAreCounted()
        {
            _sheet.currentJob = JobType.Woodcutter;   // no trees anywhere
            _sheet.Hunger = 90f; _sheet.Rest = 90f;
            _sut.Update();
            Assert.That(_sut.State, Is.EqualTo(BrainState.Idle));
            for (int i = 0; i < 120; i++) _sut.Update();
            Assert.That(_sut.JobHoursToday, Is.EqualTo(0f));
        }

        [Test]
        public void AtTheEndOfTheJobDay_ABoardTaskIsLetGo()
        {
            var site = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(6, 1), skipResourceCheck: true);
            _sim.BuildingTasks.Refresh();
            var build = _sim.Tasks.Find(t => t.kind == GameTaskKind.Build && t.targetBuildingId == site.id);
            _sheet.currentJob = JobType.Carpenter;
            _sheet.Hunger = 90f; _sheet.Rest = 90f;
            _sut.Update();
            Assert.That(_sut.ActiveTask.id, Is.EqualTo(build.id));
            Assert.That(build.assigneeId, Is.EqualTo(_sheet.id));

            var agentField = typeof(Brain).GetField("_agent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var agent = (BrainAgent)agentField.GetValue(_sut);
            for (int m = 0; m < 9 * 60; m++) agent.CountWorkMinute();   // the day's hours are done
            _sut.Update();

            Assert.That(_body.IsMoving, Is.False);
            Assert.That(build.assigneeId, Is.Not.EqualTo(_sheet.id), "free for another carpenter");
        }

        // Ideas for targeted tests:
        //   - hungry → eats from store first
        //   - forages when store empty
        //   - sleeps at night, wakes when starving
        //   - unreachable tiles skipped
        //   - job → gather task mapping
        //   - no decision while busy
    }
}
