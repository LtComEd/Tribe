using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SaveCodec"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SaveCodecTests : CoreTestBase
    {

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            var bytes = SaveCodec.Encode("{}", new SaveCodecOptions());
            Assert.That(SaveCodec.Decode(bytes), Is.EqualTo("{}"));
        }

        // Ideas for targeted tests:
        //   - see SaveLoadTests for round-trip and tamper checks
    }
}
