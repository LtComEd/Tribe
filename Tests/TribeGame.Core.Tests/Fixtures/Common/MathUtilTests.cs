using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="MathUtil"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class MathUtilTests : CoreTestBase
    {

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => MathUtil.Clamp01(2f), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - Clamp / Clamp01 bounds
        //   - MoveTowards overshoot
        //   - FloorToInt on negatives
    }
}
