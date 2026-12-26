using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="ResourceInventory"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class ResourceInventoryTests : CoreTestBase
    {
        ResourceInventory _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new ResourceInventory();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            _sut.Add(ResourceType.Wood, 5f);
            Assert.That(_sut.Has(ResourceType.Wood, 5f), Is.True);
        }

        // Ideas for targeted tests:
        //   - Remove fails when short
        //   - GetAll returns a copy
    }
}
