using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// People take food for the day along wherever they eat their fill.
    [TestFixture]
    public class MealsTests : CoreTestBase
    {
        SimulationContext _sim;
        BuildingData _pile;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(30, 30).AtHour(10).Build();
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(24, 24), skipResourceCheck: true);
            _sim.Construction.Complete(fire);
            _pile = _sim.Construction.PlaceBuilding(BuildingType.FoodStockpile, new GridPos(3, 3), skipResourceCheck: true);
            _sim.Construction.Complete(_pile);
            _pile.AddStored(ResourceType.Berries, 200f);
        }

        float Packed(Character c)
        {
            float v = 0f;
            foreach (var f in _sim.Config.FoodsByNutrition) v += c.Brain.Meals.Get(f.parsedType) * f.nutrition;
            return v;
        }

        [Test]
        public void AfterEatingAtAPile_ADaysFoodIsPacked()
        {
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(8, 8));
            c.Sheet.Hunger = 20f;
            for (int i = 0; i < 3 * 60 && c.Sheet.Hunger < 50f; i++) _sim.Tick();
            float day = FoodSupplyRules.DailyHunger(c.Sheet, c.Sheet.Species) * Config.Individuals.meals.carryDays;
            Assert.That(Packed(c), Is.EqualTo(day).Within(10f), "a day's hunger in berries");
            Assert.That(c.Brain.Cargo.IsEmpty, Is.True, "meals aren't cargo: nobody hands them in");
        }

        [Test]
        public void TheHungry_EatTheirPackedMealsFirst_WithoutWalking()
        {
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(20, 10));
            c.Brain.Meals.Add(ResourceType.Bread, 3f);
            c.Sheet.Hunger = 20f;
            var at = c.Body.TilePosition;
            _sim.AdvanceMinutes(5);
            Assert.That(c.Sheet.Hunger, Is.GreaterThan(30f));
            Assert.That(c.Brain.Meals.Get(ResourceType.Bread), Is.LessThan(3f));
            Assert.That(GridPos.Chebyshev(c.Body.TilePosition, at), Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void ACarrier_PacksForTheBabyToo_AndNursesFromTheMeals()
        {
            var mother = _sim.Tribe.Spawn(Sheet().Age(30).Female().Build(), new GridPos(4, 7));
            var baby = _sim.Tribe.Spawn(Sheet().Age(0).Build(), new GridPos(4, 7));
            _sim.Carrying.PickUpBy(baby, mother);
            var food = new FoodBehaviour(new BrainAgent(mother.Sheet, mother.Body, _sim));
            float alone = FoodSupplyRules.DailyHunger(mother.Sheet, mother.Sheet.Species);
            Assert.That(food.MealsShort(), Is.GreaterThan(alone), "the baby's day counts too");

            mother.Brain.Meals.Add(ResourceType.Bread, 10f);
            baby.Sheet.Hunger = 10f;
            _sim.AdvanceHours(1);
            Assert.That(baby.Sheet.Hunger, Is.GreaterThan(10f));
            Assert.That(mother.Brain.Meals.Get(ResourceType.Bread), Is.LessThan(10f));
        }
    }
}
