using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Test wrapper for <see cref="CarrySystem"/>: carrying the little ones.</summary>
    [TestFixture]
    public class CarrySystemTests : CoreTestBase
    {
        SimulationContext _sim;
        Character _mother, _father, _baby;

        [SetUp]
        public void SetUp()
        {
            _sim    = Sim().Size(20, 20).AtHour(10).Build();
            _mother = _sim.Tribe.Spawn(Sheet().Age(25).Female().Build(), new GridPos(3, 3));
            _father = _sim.Tribe.Spawn(Sheet().Age(27).Male().Build(), new GridPos(12, 12));
            var b = Sheet().Age(0.2f).Build();
            b.motherId = _mother.Id;
            b.fatherId = _father.Id;
            _baby = _sim.Tribe.Spawn(b, new GridPos(3, 3));   // born where its mother is
        }

        [Test]
        public void ABaby_IsPickedUpByItsMother_AtOnce()
        {
            Assert.That(_baby.Sheet.carriedById, Is.EqualTo(_mother.Id));
            Assert.That(_baby.Body.TilePosition, Is.EqualTo(_mother.Body.TilePosition));
        }

        [Test]
        public void TheBaby_GoesWhereTheMotherGoes()
        {
            _mother.Body.MoveTo(new GridPos(15, 4));
            _sim.AdvanceMinutes(120);
            Assert.That(_baby.Body.TilePosition, Is.EqualTo(_mother.Body.TilePosition));
            Assert.That(_baby.Brain.CurrentTask, Is.Null, "a carried baby makes no plans");
        }

        [Test]
        public void TheBabysWeight_CountsInTheMothersLoad()
        {
            Assert.That(_sim.Carrying.CarriedKg(_mother.Id), Is.EqualTo(CarryRules.BodyWeightKg(_baby.Sheet)).Within(1e-3f));
            Assert.That(_sim.Carrying.CarriedKg(_father.Id), Is.EqualTo(0f));
        }

        [Test]
        public void AHungryBaby_IsNursed_FromTheStore()
        {
            _sim.Dump.Add(ResourceType.Berries, 20f);
            _baby.Sheet.Hunger = 5f;
            _sim.Carrying.OnHour();
            Assert.That(_baby.Sheet.Hunger, Is.GreaterThanOrEqualTo(Config.Individuals.thresholds.seekFood));
            Assert.That(_sim.Dump.GetAmount(ResourceType.Berries), Is.LessThan(20f));
        }

        [Test]
        public void IfTheMotherDies_TheFatherIsSent_AndPicksItUp()
        {
            _mother.Die("test");
            _sim.Carrying.OnHour();
            Assert.That(_baby.Sheet.IsCarried, Is.False, "the father is far away");
            GameTask task = null;
            foreach (var t in _sim.Tasks.All) if (t.kind == GameTaskKind.CareForChild) task = t;
            Assert.That(task, Is.Not.Null);
            Assert.That(task.preassigned && task.assigneeId == _father.Id, Is.True);

            for (int i = 0; i < 24 * 60 && !_baby.Sheet.IsCarried; i++) _sim.Tick();
            Assert.That(_baby.Sheet.carriedById, Is.EqualTo(_father.Id));
            int open = 0;
            foreach (var t in _sim.Tasks.All) if (t.kind == GameTaskKind.CareForChild) open++;
            Assert.That(open, Is.EqualTo(0), "the task is done (the mother's burial may still wait)");
        }

        [Test]
        public void AnOrphan_IsFetchedByTheNearestAdult()
        {
            _mother.Die("test");
            _father.Die("test");
            var near = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(6, 6));
            var far  = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(18, 18));
            _sim.Carrying.OnHour();
            foreach (var t in _sim.Tasks.All) Assert.That(t.preassigned, Is.False, "open to any adult");

            for (int i = 0; i < 24 * 60 && !_baby.Sheet.IsCarried; i++) _sim.Tick();
            Assert.That(_baby.Sheet.carriedById, Is.EqualTo(near.Id));
            Assert.That(far.Sheet.isAlive, Is.True);
        }

        [Test]
        public void AtTwo_ChildrenWalkThemselves()
        {
            _baby.Sheet.age = Config.GetSpecies(_baby.Sheet.speciesId).body.carriedUntilAge;
            _sim.Carrying.OnHour();
            Assert.That(_baby.Sheet.IsCarried, Is.False);
            Assert.That(_sim.Carrying.CarriedKg(_mother.Id), Is.EqualTo(0f));
        }

        [Test]
        public void AHeavyLoad_SlowsTheCarrierDown()
        {
            var agent = new BrainAgent(_mother.Sheet, _mother.Body, _sim);
            agent.UpdateLoadSpeed();
            Assert.That(_mother.Body.SpeedFactor, Is.EqualTo(1f), "a baby alone is no burden");

            agent.Cargo.Add(ResourceType.Stone, 15f);   // 45 kg on top of the baby
            agent.UpdateLoadSpeed();
            Assert.That(agent.IsLoaded, Is.True);
            Assert.That(_mother.Body.SpeedFactor, Is.LessThan(1f));
        }
    }
}
