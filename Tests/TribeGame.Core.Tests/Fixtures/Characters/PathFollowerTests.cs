using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="PathFollower"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class PathFollowerTests : CoreTestBase
    {
        PathFollower _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new PathFollower(new GridPos(0, 0));
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            _sut.SetPath(new System.Collections.Generic.List<GridPos> { new GridPos(1, 0) });
            Assert.That(() => _sut.Advance(0.5f), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - arrives (IsMoving false) exactly at the last waypoint
        //   - PrevX/PrevY hold the position before the last Advance
        //   - Capture/Restore round-trips mid-path
        //   - FacingChanged on direction flip
        //   - Stop clears callback
    }
}
