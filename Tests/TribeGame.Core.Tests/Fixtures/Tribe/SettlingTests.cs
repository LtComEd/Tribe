using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// The settlers arrive as families, with a day's food and firewood.
    [TestFixture]
    public class SettlingTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(40, 40).AtHour(8).Build();
            _sim.Tribe.Settle(new GridPos(20, 20), 25);
        }

        [Test]
        public void TheSettlers_AreHouseholds_OfGrandparentsParentsAndChildren()
        {
            var ms = _sim.Tribe.Members.Select(m => m.Sheet).ToList();
            Assert.That(ms.Count, Is.EqualTo(25));
            int couples = ms.Count(s => s.spouseId >= 0) / 2;
            Assert.That(couples, Is.GreaterThanOrEqualTo(6), "grandparents and parents come in pairs");
            var kids = ms.Where(s => !s.IsAdult).ToList();
            Assert.That(kids, Is.Not.Empty);
            foreach (var kid in kids)
            {
                var mother = ms.First(s => s.id == kid.motherId);
                float atBirth = mother.age - kid.age;
                Assert.That(atBirth, Is.InRange(19f, 35f), "born in the mother's main fertile years");
                Assert.That(mother.spouseId, Is.EqualTo(kid.fatherId));
            }
            Assert.That(ms.Any(s => s.age >= 50 && ms.Any(c => c.motherId == s.id && c.IsAdult)), Is.True, "grandparents");
        }

        [Test]
        public void LittleOnes_ArriveCarried()
        {
            foreach (var m in _sim.Tribe.Members.Where(m => _sim.Carrying.IsCarryAge(m.Sheet)))
                Assert.That(m.Sheet.IsCarried, Is.True);
        }

        [Test]
        public void EveryoneBringsADaysFood_AndTheFireADaysWood()
        {
            float nutrition = Config.GetItem(Config.Individuals.meals.parsedStartingFood).nutrition;
            foreach (var m in _sim.Tribe.Members.Where(m => !m.Sheet.IsCarried))
                Assert.That(m.Brain.Meals.Get(Config.Individuals.meals.parsedStartingFood) * nutrition,
                            Is.GreaterThanOrEqualTo(FoodSupplyRules.DailyHunger(m.Sheet, m.Sheet.Species) - 0.01f));
            var fire = _sim.Goods.DumpSite;
            var def = _sim.Construction.Catalog.Get(fire.buildingType);
            Assert.That(fire.GetStored(ResourceType.Wood), Is.EqualTo(def.fuelPerHour * 24f).Within(0.01f));
        }
    }
}
