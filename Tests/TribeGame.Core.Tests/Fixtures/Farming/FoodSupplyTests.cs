using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class FoodSupplyRulesTests
    {
        [Test]
        public void Share_StaysAtBase_UntilFoodRunsShort_ThenRisesToAll()
        {
            Assert.That(FoodSupplyRules.Share(0.1f, 40f, 30f), Is.EqualTo(0.1f));
            Assert.That(FoodSupplyRules.Share(0.1f, 30f, 30f), Is.EqualTo(0.1f));
            Assert.That(FoodSupplyRules.Share(0.1f, 15f, 30f), Is.EqualTo(0.55f).Within(1e-5f));
            Assert.That(FoodSupplyRules.Share(0.1f, 0f, 30f), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void UnderShare_WithoutOtherFood_IsAlwaysTrue()
        {
            Assert.That(FoodSupplyRules.UnderShare(10000f, 0f, 0.1f), Is.True);
            Assert.That(FoodSupplyRules.UnderShare(10f, 100f, 0.1f), Is.True, "10 of 110 is under 10 %");
            Assert.That(FoodSupplyRules.UnderShare(12f, 100f, 0.1f), Is.False, "12 of 112 is over");
            Assert.That(FoodSupplyRules.UnderShare(500f, 100f, 1f), Is.True);
        }

        [Test]
        public void EatenBeforeSpoiling_ComparesWithWhatIsEatenInTheShelfLife()
        {
            // 1,500 hunger a day, half of it meat, 7 days: 5,250.
            Assert.That(FoodSupplyRules.EatenBeforeSpoiling(5000f, 1500f, 0.5f, 7), Is.True);
            Assert.That(FoodSupplyRules.EatenBeforeSpoiling(5300f, 1500f, 0.5f, 7), Is.False);
            Assert.That(FoodSupplyRules.EatenBeforeSpoiling(1e6f, 1500f, 0.5f, 0), Is.True, "keeps");
        }
    }

    [TestFixture]
    public class FoodSupplyTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(20, 20).AtHour(0).Build();
            foreach (var kv in _sim.Dump.GetAll()) _sim.Dump.Take(kv.Key, kv.Value);
            for (int i = 0; i < 10; i++)
                _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(i, 1), withBrain: false);
        }

        [Test]
        public void RawGoods_CountAsWhatTheyCookInto()
        {
            Assert.That(_sim.Food.ValuePerUnit(ResourceType.Berries), Is.EqualTo(10f));
            Assert.That(_sim.Food.ValuePerUnit(ResourceType.CookedMeat), Is.EqualTo(20f));
            Assert.That(_sim.Food.ValuePerUnit(ResourceType.RawMeat), Is.GreaterThan(0f));
            Assert.That(_sim.Food.ValuePerUnit(ResourceType.WildGame), Is.GreaterThan(0f));
            Assert.That(_sim.Food.ValuePerUnit(ResourceType.Wheat), Is.EqualTo(20f));
            Assert.That(_sim.Food.ValuePerUnit(ResourceType.Wood), Is.EqualTo(0f));
        }

        [Test]
        public void Berries_OnlyFood_AreGathered_UpToWhatIsEatenBeforeTheySpoil()
        {
            _sim.Dump.Add(ResourceType.Berries, 100f);
            Assert.That(_sim.Food.Wanted(ResourceType.Berries), Is.True, "the only food, and little of it");
            _sim.Dump.Add(ResourceType.Berries, 10000f);
            Assert.That(_sim.Food.Wanted(ResourceType.Berries), Is.False, "more than 10 adults eat before it spoils (spoilLimit)");
        }

        [Test]
        public void Berries_StopAtTenPercent_WhileThereIsPlentyOfOtherFood()
        {
            // 10 adults eat 600 a day; 40 days of wheat (bread) = 1,200 wheat.
            _sim.Dump.Add(ResourceType.Wheat, 1200f);
            Assert.That(_sim.Food.Days, Is.EqualTo(40f).Within(0.01f));
            _sim.Dump.Add(ResourceType.Berries, 200f);         // 2,000 of 26,000
            Assert.That(_sim.Food.Wanted(ResourceType.Berries), Is.True);
            _sim.Dump.Add(ResourceType.Berries, 100f);         // 3,000 of 27,000
            Assert.That(_sim.Food.Wanted(ResourceType.Berries), Is.False);
        }

        [Test]
        public void TheBerryQuota_Rises_WhenFoodRunsShort()
        {
            _sim.Dump.Add(ResourceType.Wheat, 300f);            // 10 days of bread
            _sim.Dump.Add(ResourceType.Berries, 300f);          // 3,000 = 33 % of 9,000 — 5 more days
            var berries = _sim.Config.Individuals.foodSupply.limits[0];
            Assert.That(_sim.Food.ShareNow(berries), Is.GreaterThan(0.5f));
            Assert.That(_sim.Food.Wanted(ResourceType.Berries), Is.True, "15 days of food: share 0.55");
        }

        [Test]
        public void Hunting_Stops_WhenMoreMeatWouldSpoil()
        {
            // Lots of other food, so only the spoil limit can stop it: 600 a day × 0.5 ×
            // the shelf life in played days (14 calendar days: 6 at 150 played days a year).
            var meat = _sim.Config.Individuals.foodSupply.limits[1];
            meat.share = 1f;
            float limit = 600f * 0.5f * GameCalendar.CalendarDaysToWholePlayed(14f);   // 1,800 hunger: 90 cooked meat
            try
            {
                _sim.Dump.Add(ResourceType.Wheat, 10000f);
                _sim.Dump.Add(ResourceType.CookedMeat, (limit - 100f) / 20f);   // just under
                Assert.That(_sim.Food.Wanted(ResourceType.WildGame), Is.True);
                _sim.Dump.Add(ResourceType.CookedMeat, 10f);                    // 100 over
                Assert.That(_sim.Food.Wanted(ResourceType.WildGame), Is.False);
            }
            finally { meat.share = 0.1f; }
        }

        [Test]
        public void FoodInHomesAndLoads_Counts()
        {
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(8, 8), skipResourceCheck: true);
            hut.AddStored(ResourceType.Bread, 30f);
            Assert.That(_sim.Food.Total, Is.EqualTo(600f).Within(0.01f));
            _sim.AdvanceMinutes(1);
            var carrier = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 5));
            carrier.Brain.Cargo.Add(ResourceType.Berries, 10f);
            Assert.That(_sim.Food.Total, Is.EqualTo(700f).Within(0.01f));
        }
    }
}
