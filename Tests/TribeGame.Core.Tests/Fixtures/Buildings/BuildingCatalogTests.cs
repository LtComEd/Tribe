using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="BuildingCatalog"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class BuildingCatalogTests : CoreTestBase
    {
        BuildingCatalog _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new BuildingCatalog(Config);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.Get(BuildingType.Hut), Is.Not.Null);
        }

        // Ideas for targeted tests:
        //   - costs parsed from JSON
        //   - unlisted types use fallback
    }
}
