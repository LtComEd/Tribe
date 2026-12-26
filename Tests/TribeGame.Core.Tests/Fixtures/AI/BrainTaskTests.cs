using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="BrainTask"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class BrainTaskTests : CoreTestBase
    {
        BrainTask _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = BrainTask.Gather(new GridPos(2, 3), ResourceType.Wood, SkillType.Woodcutting);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.ToString(), Is.Not.Empty);
        }

        // Ideas for targeted tests:
        //   - factories set kind, target and payload
        //   - unused ids default to -1
    }
}
