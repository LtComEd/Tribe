using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="UnreachableMemory"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class UnreachableMemoryTests : CoreTestBase
    {
        UnreachableMemory _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new UnreachableMemory();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            _sut.Remember(new GridPos(1, 1), untilHour: 5);
            Assert.That(() => _sut.IsBlocked(new GridPos(1, 1), nowHour: 0), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - blocked before the expiry hour, free after
        //   - expired entries are removed on lookup
    }
}
