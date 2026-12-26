using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="BrainAgent"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class BrainAgentTests : CoreTestBase
    {
        BrainAgent _agent;
        FakeCharacterBody _body;
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim   = Sim().Size(10, 10).AtHour(12).Build();
            _body  = new FakeCharacterBody(new GridPos(5, 5));
            _agent = new BrainAgent(Sheet().Build(), _body, _sim);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _agent.StartTask(BrainTask.Wander(new GridPos(1, 1))), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - failed StartTask is remembered as unreachable (unless told not to)
        //   - TakeFinishedTask only returns the task once the body has stopped
        //   - TryWalkToResource skips remembered tiles
        //   - ConsumeDecision clears the flag once
    }
}
