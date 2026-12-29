using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SimulationContext"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SimulationContextTests : CoreTestBase
    {
        SimulationContext _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = Sim().Size(6, 6).Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            _sut.Tick();
            _sut.AdvanceHours(1);
            Assert.That(_sut.Tribe, Is.Not.Null);
        }

        [Test]
        public void TheClock_DrivesEverySystemWithAHook_InTheGamesOrder()
        {
            var hourly = new System.Collections.Generic.List<object>();
            foreach (var h in _sut.Hooks) if (h.step == ClockStep.Hour) hourly.Add(h.system);
            Assert.That(hourly[0], Is.SameAs(_sut.Water), "drinking first");
            Assert.That(hourly[hourly.Count - 1], Is.SameAs(_sut.Monitor), "the monitor last");
            Assert.That(_sut.Hooks.Count, Is.EqualTo(23));
        }

        [Test]
        public void DriveOnly_LeavesTheOtherSystemsIdle()
        {
            var sim = Sim().Size(20, 20).Build();
            sim.DriveOnly(sim.Stocks);
            Assert.That(sim.Hooks.Count, Is.EqualTo(1));
            var c = sim.Tribe.Spawn(Sheet().Age(30).Hunger(80f).Build(), new GridPos(5, 5));
            sim.AdvanceHours(12);
            Assert.That(c.Sheet.Hunger, Is.EqualTo(80f), "the tribe isn't driven: no needs, no brains");
            Assert.That(sim.Stocks.Samples.Count, Is.GreaterThan(0), "the stock graph is");
        }

        [Test]
        public void DriveOnly_TheTribe_KeepsItsMinuteSteps()
        {
            var sim = Sim().Size(20, 20).Build();
            sim.DriveOnly(sim.Tribe);
            var c = sim.Tribe.Spawn(Sheet().Age(30).Hunger(80f).Build(), new GridPos(5, 5));
            sim.AdvanceHours(6);
            Assert.That(c.Sheet.Hunger, Is.LessThan(80f));
        }
    }
}
