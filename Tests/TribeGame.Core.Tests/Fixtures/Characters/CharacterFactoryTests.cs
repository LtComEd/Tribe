using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="CharacterFactory"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class CharacterFactoryTests : CoreTestBase
    {
        CharacterFactory _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new CharacterFactory(Config, Random);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            var sheet = _sut.CreateSettler();
            Assert.That(sheet, Is.Not.Null);
        }

        // Ideas for targeted tests:
        //   - ids increase
        //   - starting age within config range
        //   - newborn inherits from parents
        //   - names come from species list
    }
}
