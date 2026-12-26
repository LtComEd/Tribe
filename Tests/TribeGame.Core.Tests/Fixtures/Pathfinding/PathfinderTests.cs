using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="Pathfinder"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class PathfinderTests : CoreTestBase
    {
        Pathfinder _sut;
        WorldGrid _grid;

        [SetUp]
        public void SetUp()
        {
            _grid = Grid(
                ".....",
                ".^^^.",
                ".....");
            _sut = new Pathfinder(_grid, Config.Pathfinding);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.FindPath(new GridPos(0, 0), new GridPos(4, 2)), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - shortest weighted path vs brute force
        //   - start == goal → empty
        //   - unreachable → null
        //   - diagonal mode
        //   - maxIterations cut-off
    }
}
