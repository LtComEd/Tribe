using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SeededRandom"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SeededRandomTests : CoreTestBase
    {
        SeededRandom _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new SeededRandom(7);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.Seed, Is.EqualTo(7));
            Assert.That(() => _sut.Range(0, 10), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - same seed → same sequence
        //   - Range bounds (min inclusive, max exclusive)
    }
}
