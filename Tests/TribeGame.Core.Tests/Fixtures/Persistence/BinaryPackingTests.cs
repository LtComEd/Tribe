using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="BinaryPacking"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class BinaryPackingTests : CoreTestBase
    {

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(BinaryPacking.UnpackFloats(BinaryPacking.PackFloats(new[] { 1.5f }), 1)[0], Is.EqualTo(1.5f));
        }

        // Ideas for targeted tests:
        //   - wrong length throws SaveFormatException
        //   - empty arrays round-trip
    }
}
