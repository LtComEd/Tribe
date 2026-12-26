using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SimulationRunner"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SimulationRunnerTests : CoreTestBase
    {
        SimulationRunner _sut;
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(6, 6).Build();
            _sut = new SimulationRunner(_sim);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.Advance(0.5f), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - paused runs nothing
        //   - MaxTicksPerFrame caps catch-up and drops the backlog
        //   - Reset clears the partial tick
    }
}
