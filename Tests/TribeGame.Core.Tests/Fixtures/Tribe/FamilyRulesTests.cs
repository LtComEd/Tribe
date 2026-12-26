using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="FamilyRules"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class FamilyRulesTests : CoreTestBase
    {
        CharacterSheet _man, _woman;

        [SetUp]
        public void SetUp()
        {
            _man   = Sheet().Male().Age(25).Build();
            _woman = Sheet().Female().Age(24).Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => FamilyRules.CanPartner(_man, _woman, Config.Individuals.relationships, 0), Throws.Nothing);
            Assert.That(() => FamilyRules.ConceptionChance(_woman, _man, _woman.Species.reproduction, 0), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - parents, children and (half-)siblings are close kin; cousins are not
        //   - partnering needs both free, adult, within the age gap, not mourning
        //   - affection gain scales with the other's CHA/COM; clamped to min/max
        //   - fertile age ranges per gender
        //   - no conception while pregnant, starving, or within postpartumDays
        //   - CON modifiers raise the chance; result clamped to 0..1
    }
}
