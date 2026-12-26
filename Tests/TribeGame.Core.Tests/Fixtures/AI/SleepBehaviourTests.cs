using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SleepBehaviour"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SleepBehaviourTests : CoreTestBase
    {
        SleepBehaviour _sut;
        BrainAgent _agent;
        FakeCharacterBody _body;
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim   = Sim().Size(10, 10).AtHour(12).Build();
            _body  = new FakeCharacterBody(new GridPos(5, 5));
            _agent = new BrainAgent(Sheet().Build(), _body, _sim);
            _sut   = new SleepBehaviour(_agent);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.TryStart(), Throws.Nothing);
        }

        [Test]
        public void ANap_EndsOnceRested()
        {
            var agent = new BrainAgent(Sheet().Rest(90).Build(), new FakeCharacterBody(new GridPos(5, 5)), _sim);
            var sleep = new SleepBehaviour(agent);
            sleep.LieDown();
            sleep.SleepOneHour();
            Assert.That(sleep.IsSleeping, Is.False, "midday: up once rested");
        }

        [Test]
        public void AtNight_ASleeperSleepsOnUntilMorning_EvenWhenRested()
        {
            var night = Sim().Size(10, 10).AtHour(23).Build();
            var agent = new BrainAgent(Sheet().Rest(90).Build(), new FakeCharacterBody(new GridPos(5, 5)), night);
            var sleep = new SleepBehaviour(agent);
            sleep.LieDown();
            sleep.SleepOneHour();
            Assert.That(agent.Sheet.Rest, Is.EqualTo(100f));
            Assert.That(sleep.IsSleeping, Is.True);
        }

        // Ideas for targeted tests:
        //   - sleeps at night or when exhausted, not when well rested
        //   - walks to a comfortable spot when cold
        //   - restless after waking
        //   - wakes when rested, out of hours, or starving
        //   - holds an activity lock while asleep
    }
}
