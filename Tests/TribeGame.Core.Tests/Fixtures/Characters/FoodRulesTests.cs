using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Test wrapper for <see cref="FoodRules"/>.</summary>
    [TestFixture]
    public class FoodRulesTests : CoreTestBase
    {
        [Test]
        public void TheBestFood_IsEatenFirst()
        {
            var s = Sheet().Build();
            s.Hunger = 10f;
            var store = new ResourceInventory();
            store.Add(ResourceType.Berries, 5f);
            store.Add(ResourceType.CookedMeat, 5f);
            Assert.That(FoodRules.EatBest(s, Config, store.Take), Is.True);
            Assert.That(store.GetAmount(ResourceType.CookedMeat), Is.EqualTo(4f));
            Assert.That(store.GetAmount(ResourceType.Berries), Is.EqualTo(5f));
        }

        [Test]
        public void Leftovers_AreEaten_AndFeedInProportion()
        {
            var berries = Config.GetItem(ResourceType.Berries).nutrition;
            var s = Sheet().Build();
            s.Hunger = 10f;
            var store = new ResourceInventory();
            store.Add(ResourceType.Berries, 0.25f);

            Assert.That(FoodRules.EatBest(s, Config, store.Take), Is.True, "a scrap is still food");
            Assert.That(s.Hunger, Is.EqualTo(10f + 0.25f * berries).Within(1e-3f), "but only a quarter meal");
            Assert.That(store.GetAmount(ResourceType.Berries), Is.EqualTo(0f));
            Assert.That(FoodRules.EatBest(s, Config, store.Take), Is.False);
        }
    }
}
