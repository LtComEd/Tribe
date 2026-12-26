using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="LifecycleRules"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class LifecycleRulesTests : CoreTestBase
    {
        CharacterSheet _sheet;

        [SetUp]
        public void SetUp()
        {
            _sheet = Sheet().Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => LifecycleRules.ApplyDailyHealing(_sheet, _sheet.Species), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - pregnancy length
        //   - childbirth risk vs CON
        //   - old-age chance threshold
        //   - birthday aging
    }
}
