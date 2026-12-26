using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Test wrapper for <see cref="CarryRules"/>: limits, load, overload slowdown.</summary>
    [TestFixture]
    public class CarryRulesTests : CoreTestBase
    {
        BodyConfig Body { get { return Sheet().Build().Species.body; } }

        [Test]
        public void AnAdult_HasTheSpeciesLimits_ChildrenLessByBodyWeight()
        {
            var adult = Sheet().Age(30).Stats(str: 10).Build();   // STR mod 0
            Assert.That(CarryRules.LimitKg(adult), Is.EqualTo(Body.carryKg));
            Assert.That(CarryRules.LimitLitres(adult, Config), Is.EqualTo(Body.carryLitres));
            Assert.That(CarryRules.BodyWeightKg(adult), Is.EqualTo(Body.adultWeightKg));

            var baby = Sheet().Age(0).Build();
            Assert.That(CarryRules.BodyWeightKg(baby), Is.EqualTo(Body.birthWeightKg));
            var child = Sheet().Age(9).Stats(str: 10).Build();
            Assert.That(CarryRules.LimitKg(child), Is.LessThan(CarryRules.LimitKg(adult)));
        }

        [Test]
        public void ABasket_AddsRoom()
        {
            var s = Sheet().Age(30).Build();
            float bare = CarryRules.LimitLitres(s, Config);
            s.tool = ToolType.Basket;
            Assert.That(CarryRules.LimitLitres(s, Config), Is.EqualTo(bare + Config.GetTool(ToolType.Basket).carryLitres));
        }

        [Test]
        public void Overload_SlowsDown_ButNeverBelowTheMinimum()
        {
            Assert.That(CarryRules.SpeedFactor(0.5f, Body), Is.EqualTo(1f));
            Assert.That(CarryRules.SpeedFactor(1f, Body),   Is.EqualTo(1f));
            Assert.That(CarryRules.SpeedFactor(1.5f, Body), Is.EqualTo(1f - 0.5f * Body.overloadSlowdown).Within(1e-4f));
            Assert.That(CarryRules.SpeedFactor(10f, Body),  Is.EqualTo(Body.minLoadSpeed));
        }

        [Test]
        public void Load_IsTheTighterOfWeightAndSize()
        {
            Assert.That(CarryRules.Load(10f, 30f, 20f, 40f), Is.EqualTo(0.75f).Within(1e-4f), "size");
            Assert.That(CarryRules.Load(30f, 10f, 20f, 40f), Is.EqualTo(1.5f).Within(1e-4f), "weight");
        }

        [Test]
        public void AParent_CanCarryABabyOfTwo_AndAHunter_HisCatch_Overloaded()
        {
            var parent = Sheet().Age(25).Stats(str: 8).Build();          // a weaker adult
            var twoYearOld = Sheet().Age(2).Build();
            Assert.That(CarryRules.BodyWeightKg(twoYearOld), Is.LessThan(CarryRules.LimitKg(parent)),
                        "a baby alone fits comfortably");

            var hunter = Sheet().Age(25).Stats(str: 10).Skill(SkillType.Hunting, 50f).Build();
            hunter.tool = ToolType.Spear;
            var game = Config.GetItem(ResourceType.WildGame);
            float catchUnits = Config.Individuals.gathering.baseAmountPerAction * 1.5f * 1.5f;   // skill 50, spear
            float kg = CarryRules.LimitKg(hunter), litres = CarryRules.LimitLitres(hunter, Config);

            Assert.That(CarryRules.UnitsThatFit(0f, 0f, kg, litres, game, 1f), Is.LessThan(catchUnits),
                        "a good catch is more than is comfortable...");
            Assert.That(CarryRules.UnitsThatFit(0f, 0f, kg, litres, game, Body.overloadMax), Is.GreaterThanOrEqualTo(catchUnits),
                        "...but can be carried, slowly");
            float load = CarryRules.Load(catchUnits * game.weightKg, catchUnits * game.volumeL, kg, litres);
            Assert.That(CarryRules.SpeedFactor(load, Body), Is.LessThan(1f));
        }
    }
}
