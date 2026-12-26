using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="ConfigDatabase"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class ConfigDatabaseTests : CoreTestBase
    {
        ConfigDatabase _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = TestConfig.LoadFresh();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut, Is.Not.Null);
            Assert.That(_sut.Individuals, Is.Not.Null);
        }

        // Ideas for targeted tests:
        //   - missing tile entry → default + problem
        //   - unknown enum name → problem
        //   - foods sorted by nutrition
        //   - TryParseEnum rejects numbers
    }
}
