using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="WorldGrid"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class WorldGridTests : CoreTestBase
    {
        WorldGrid _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = Grid(
                ".....",
                ".f^w.",
                ".....");
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.Width, Is.EqualTo(5));
            Assert.That(_sut.GetTile(0, 0), Is.Not.Null);
        }

        // Ideas for targeted tests:
        //   - GetNeighbours at edges
        //   - FindNearestResource skips filtered/impassable
        //   - PlaceBuilding / RemoveBuilding
        //   - RegenerateResources
    }
}
