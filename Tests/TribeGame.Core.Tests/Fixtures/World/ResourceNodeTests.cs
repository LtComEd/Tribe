using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="ResourceNode"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class ResourceNodeTests : CoreTestBase
    {
        ResourceNode _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new ResourceNode(ResourceType.Wood, 10f, 1f);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.Harvest(1f), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - Harvest never exceeds quantity
        //   - Regenerate caps at max
        //   - isDepleted at zero
    }
}
