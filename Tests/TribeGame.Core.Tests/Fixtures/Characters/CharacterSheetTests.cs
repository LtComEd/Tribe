using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="CharacterSheet"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class CharacterSheetTests : CoreTestBase
    {
        CharacterSheet _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = Sheet().Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.MaxHP, Is.GreaterThan(0));
        }

        // Ideas for targeted tests:
        //   - ability modifiers
        //   - age groups from config
        //   - skill bonus weights
        //   - ImproveSkill diminishing returns
        //   - InheritStats clamping
    }
}
