using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class FertilityTests : CoreTestBase
    {
        ReproductionConfig Rep { get { return Config.GetSpecies("human").reproduction; } }

        [Test]
        public void ACoupleWhoPairAtTwenty_ExpectAboutTwoAndAHalfChildren()
        {
            Assert.That(FamilyRules.ExpectedChildren(Rep, 20f), Is.EqualTo(2.5f).Within(0.3f));
            Assert.That(FamilyRules.ExpectedChildren(Rep, 30f), Is.LessThan(FamilyRules.ExpectedChildren(Rep, 20f)));
        }

        [Test]
        public void WomenAreMostFertile_From19To35()
        {
            Assert.That(FamilyRules.AgeFactor(25f, Rep), Is.EqualTo(1f));
            Assert.That(FamilyRules.AgeFactor(19f, Rep), Is.EqualTo(1f));
            Assert.That(FamilyRules.AgeFactor(35f, Rep), Is.EqualTo(1f));
            Assert.That(FamilyRules.AgeFactor(17f, Rep), Is.EqualTo(Rep.offPeakFactor));
            Assert.That(FamilyRules.AgeFactor(40f, Rep), Is.EqualTo(Rep.offPeakFactor));
            Assert.That(Rep.offPeakFactor, Is.LessThan(1f));
        }
    }
}
