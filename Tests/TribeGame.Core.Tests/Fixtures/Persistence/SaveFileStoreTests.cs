using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SaveFileStore"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SaveFileStoreTests : CoreTestBase
    {
        SaveFileStore _sut;
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tribe-store-" + System.Guid.NewGuid().ToString("N"));
            _sut = new SaveFileStore(_dir, new TestJsonSerializer());
        }

        [TearDown]
        public void TearDown()
        {
            if (System.IO.Directory.Exists(_dir)) System.IO.Directory.Delete(_dir, true);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.List(), Is.Empty);
        }

        // Ideas for targeted tests:
        //   - see SaveLoadTests for save/list/load/delete
    }
}
