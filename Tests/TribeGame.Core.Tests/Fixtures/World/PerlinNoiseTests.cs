using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="PerlinNoise"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class PerlinNoiseTests : CoreTestBase
    {
        PerlinNoise _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new PerlinNoise(1);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.Sample(0.5f, 0.5f), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - output stays in [0,1]
        //   - same seed → same values
        //   - continuity between nearby samples
    }
}
