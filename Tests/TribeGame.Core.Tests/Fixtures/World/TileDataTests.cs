using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="TileData"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class TileDataTests : CoreTestBase
    {
        TileData _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new TileData(1, 2, TileType.Grass, Config.GetTile(TileType.Grass));
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.Position, Is.EqualTo(new GridPos(1, 2)));
        }

        // Ideas for targeted tests:
        //   - passable / buildable per type
        //   - building blocks IsBuildable
        //   - SetType refreshes rules
    }
}
