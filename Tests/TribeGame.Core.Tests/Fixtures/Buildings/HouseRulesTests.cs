using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Test wrapper for <see cref="HouseRules"/> (pure formulas).</summary>
    [TestFixture]
    public class HouseRulesTests : CoreTestBase
    {
        static BuildingDefinition Hut()
        {
            return new BuildingDefinition
            {
                dwelling = true, foodCapacity = 60f, woodCapacity = 80f,
                insulationC = 6f, heatingTargetC = 18f, woodPerDegreeHour = 0.05f
            };
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => HouseRules.WoodPerHour(Hut(), 0f), Throws.Nothing);
        }

        [Test]
        public void ColderOutside_BurnsMoreWood()
        {
            // −12 outside → −6 inside unheated, 24 degrees short of 18 → 1.2 wood/h.
            Assert.That(HouseRules.WoodPerHour(Hut(), -12f), Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(HouseRules.WoodPerHour(Hut(), 2f),   Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(HouseRules.WoodPerHour(Hut(), 15f),  Is.EqualTo(0f), "warm enough unheated");
        }

        [Test]
        public void EnoughWood_ReachesTarget_TooLittle_HeatsPartly()
        {
            var hut = Hut();
            Assert.That(HouseRules.IndoorC(hut, -12f, HouseRules.HeatFromWood(hut, -12f, 5f)), Is.EqualTo(18f).Within(1e-4f));
            Assert.That(HouseRules.HeatFromWood(hut, -12f, 0.6f), Is.EqualTo(12f).Within(1e-4f));
            Assert.That(HouseRules.HeatFromWood(hut, -12f, 0f),   Is.EqualTo(0f));
        }

        [Test]
        public void NoFireplace_NeverBurnsWood()
        {
            var tent = new BuildingDefinition { dwelling = true, insulationC = 4f, foodCapacity = 15f };
            Assert.That(HouseRules.WoodPerHour(tent, -20f), Is.EqualTo(0f));
            Assert.That(HouseRules.IndoorC(tent, -20f, 0f), Is.EqualTo(-16f));
        }

        [Test]
        public void Targets_ScaleAndAreCapped()
        {
            var hut = Hut();
            Assert.That(HouseRules.FoodTarget(hut, 2, 15f),  Is.EqualTo(30f));
            Assert.That(HouseRules.FoodTarget(hut, 6, 15f),  Is.EqualTo(60f), "pantry full");
            Assert.That(HouseRules.WoodTarget(hut, -12f, 36f), Is.EqualTo(43.2f).Within(1e-3f));
            Assert.That(HouseRules.WoodTarget(hut, -40f, 36f), Is.EqualTo(80f), "woodpile full");
            Assert.That(HouseRules.NeedsRestock(10f, 30f, 0.5f), Is.True);
            Assert.That(HouseRules.NeedsRestock(20f, 30f, 0.5f), Is.False);
            Assert.That(HouseRules.NeedsRestock(0f, 0f, 0.5f),   Is.False, "nothing wanted");
        }
    }
}
