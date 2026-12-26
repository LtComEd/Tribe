using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="CharacterBody"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class CharacterBodyTests : CoreTestBase
    {
        CharacterBody _sut;
        WorldGrid _grid;

        [SetUp]
        public void SetUp()
        {
            _grid = Grid(5, 5);
            _sut  = new CharacterBody(Sheet().Build(), new Pathfinder(_grid, Config.Pathfinding), new GridPos(0, 0));
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.TilePosition, Is.EqualTo(new GridPos(0, 0)));
        }

        // Ideas for targeted tests:
        //   - MoveTo same tile calls back immediately
        //   - MoveTo unreachable → false
        //   - activity locks make IsBusy
        //   - Tick speed uses MovementSpeed
    }
}
