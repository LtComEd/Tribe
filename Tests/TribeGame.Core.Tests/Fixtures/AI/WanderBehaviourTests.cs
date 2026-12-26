using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="WanderBehaviour"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class WanderBehaviourTests : CoreTestBase
    {
        WanderBehaviour _sut;
        BrainAgent _agent;
        FakeCharacterBody _body;
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim   = Sim().Size(10, 10).AtHour(12).Build();
            _body  = new FakeCharacterBody(new GridPos(5, 5));
            _agent = new BrainAgent(Sheet().Build(), _body, _sim);
            _sut   = new WanderBehaviour(_agent, new IdleBehaviour(_agent));
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut.TryStart(), Is.True);
        }

        // Ideas for targeted tests:
        //   - sets Idle
        //   - moves only when the roll is below wander.chance
        //   - target within wander.radius and passable
    }
}
