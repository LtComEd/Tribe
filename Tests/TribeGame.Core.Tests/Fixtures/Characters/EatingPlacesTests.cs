using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// Hungry people eat at home or by the camp fire when it's near:
    /// an hour's walk, a quarter of an hour in work time.
    [TestFixture]
    public class EatingPlacesTests : CoreTestBase
    {
        SimulationContext _sim;
        BuildingData _hut;

        void Setup(int hour)
        {
            _sim = Sim().Size(60, 20).AtHour(hour).Build();
            _hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(2, 8), skipResourceCheck: true);
            _sim.Construction.Complete(_hut);
            _hut.AddStored(ResourceType.CookedMeat, 20f);
        }

        Character HungryTenantAt(int x)
        {
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(x, 9));
            _hut.occupantIds.Add(c.Id);
            c.Brain.Meals.Add(ResourceType.Bread, 3f);
            c.Sheet.Hunger = 30f;
            return c;
        }

        float TilesIn(Character c, float hours) { return c.Sheet.TilesPerHour * hours; }

        [Test]
        public void InFreeTime_TheyWalkHome_FromUpToAnHourAway()
        {
            Setup(20);
            var probe = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(40, 2), withBrain: false);
            int x = 3 + (int)(TilesIn(probe, 0.8f));
            var c = HungryTenantAt(x);
            _sim.AdvanceMinutes(1);
            Assert.That(c.Brain.CurrentTask, Is.Not.Null);
            Assert.That(c.Brain.CurrentTask.kind, Is.EqualTo(TaskKind.EatAtHome), "40-odd minutes away: home");
            Assert.That(c.Brain.Meals.Get(ResourceType.Bread), Is.EqualTo(3f), "saves the packed meal");
        }

        [Test]
        public void InWorkTime_TheyEatTheirPackedMeal_WhenHomeIsMoreThanAQuarterHourAway()
        {
            Setup(10);
            var probe = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(40, 2), withBrain: false);
            int x = 3 + (int)(TilesIn(probe, 0.6f));
            var c = HungryTenantAt(x);
            _sim.AdvanceMinutes(1);
            Assert.That(c.Brain.Meals.Get(ResourceType.Bread), Is.LessThan(3f), "ate on the spot");
            Assert.That(c.Sheet.Hunger, Is.GreaterThan(30f));
        }

        [Test]
        public void TheyEatByTheCampFire_WhenItIsNear()
        {
            Setup(20);
            _hut.TakeStored(ResourceType.CookedMeat, 20f);   // nothing at home
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(30, 9), skipResourceCheck: true);
            _sim.Construction.Complete(fire);
            var c = HungryTenantAt(36);
            for (int i = 0; i < 90 && c.Sheet.Hunger < 50f; i++) _sim.Tick();
            Assert.That(c.Sheet.Hunger, Is.GreaterThan(50f));
            Assert.That(fire.DistanceTo(c.Body.TilePosition), Is.LessThanOrEqualTo(3), "walked to the fire to eat");
        }
    
        [Test]
        public void InWorkTime_WithNothingElseToEat_TheyStillGoHome()
        {
            Setup(10);
            var probe = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(40, 2), withBrain: false);
            int x = 3 + (int)(TilesIn(probe, 0.6f));
            var c = HungryTenantAt(x);
            c.Brain.Meals.Take(ResourceType.Bread, 3f);
            _sim.AdvanceMinutes(1);
            Assert.That(c.Brain.CurrentTask, Is.Not.Null);
            Assert.That(c.Brain.CurrentTask.kind, Is.EqualTo(TaskKind.EatAtHome), "home is far, but it's the only food");
        }

        [Test]
        public void InsideAHut_PeopleShareATile_OutsideTheyDont()
        {
            Setup(20);
            var a = _sim.Tribe.Spawn(Sheet().Age(30).Build(), _hut.position, withBrain: false);
            var b = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(20, 9), withBrain: false);
            Assert.That(_sim.Standing.IsTaken(_hut.position, -1), Is.False, "a hut tile is shared");
            Assert.That(_sim.Standing.IsTaken(new GridPos(20, 9), -1), Is.True, "an open tile is not");
            Assert.That(_sim.Standing.SpotAt(_hut, new GridPos(2, 7), -1), Is.EqualTo(_hut.position), "the nearest hut tile, though someone stands there");
            Assert.That(a.IsAlive && b.IsAlive);
        }

        [Test]
        public void SingleAdults_PassTheirFreeTimeByTheCampFire()
        {
            Setup(18);
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(30, 9), skipResourceCheck: true);
            _sim.Construction.Complete(fire);
            var single = _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(12, 9));
            var wife = _sim.Tribe.Spawn(Sheet().Age(30).Female().Build(), new GridPos(12, 12));
            var husband = _sim.Tribe.Spawn(Sheet().Age(30).Male().Build(), new GridPos(12, 15));
            wife.Sheet.spouseId = husband.Id; husband.Sheet.spouseId = wife.Id;
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(9, 12), skipResourceCheck: true);   // the couple's home: they stroll round it
            _sim.Construction.Complete(hut);
            hut.occupantIds.Add(wife.Id); hut.occupantIds.Add(husband.Id);
            foreach (var c in new[] { single, wife, husband }) { c.Sheet.Hunger = 100f; c.Sheet.Social = 100f; c.Sheet.Rest = 100f; }
            for (int i = 0; i < 180; i++) _sim.Tick();
            Assert.That(fire.DistanceTo(single.Body.TilePosition), Is.LessThanOrEqualTo(_sim.Config.Individuals.idle.singlesByTheFireRadius), "the single went to the fire");
            Assert.That(fire.DistanceTo(wife.Body.TilePosition), Is.GreaterThan(5), "a married woman stays about");
        }
}
}
