using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="FoodBehaviour"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class FoodBehaviourTests : CoreTestBase
    {
        FoodBehaviour _sut;
        BrainAgent _agent;
        FakeCharacterBody _body;
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim   = Sim().Size(10, 10).AtHour(12).Build();
            _body  = new FakeCharacterBody(new GridPos(5, 5));
            _agent = new BrainAgent(Sheet().Build(), _body, _sim);
            _sut   = new FoodBehaviour(_agent);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.TryStart(), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - not hungry → does nothing
        //   - eats the most nutritious stored food first
        //   - forages when the store is empty; eats on arrival
    }
}
