using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="GridPos"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class GridPosTests : CoreTestBase
    {

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            var p = new GridPos(2, 3) + GridPos.Up;
            Assert.That(p, Is.EqualTo(new GridPos(2, 4)));
        }

        // Ideas for targeted tests:
        //   - equality and hashing
        //   - FromWorld flooring of negatives
        //   - Distance / Manhattan / Chebyshev
    }
}
