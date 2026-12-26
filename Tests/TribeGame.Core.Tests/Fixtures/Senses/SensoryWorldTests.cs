using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SensoryWorld"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SensoryWorldTests : CoreTestBase
    {
        SimulationContext _sim;
        SensoryWorld _sut;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(12, 12).AtHour(23).Build();
            _sut = _sim.Senses;
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.EmitNoise(new GridPos(1, 1), 0.5f, "a test noise"), Throws.Nothing);
            Assert.That(() => _sut.OnHour(), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - noise wakes a light sleeper nearby, not a deep sleeper or one out of range
        //   - the noise source does not wake itself
        //   - scents fade and disappear; strongest scent wins
        //   - Shake needs an awake waker on the same or a neighbouring tile
        //   - cold wakes sleepers away from the fire
        //   - SleeperWoken raised once per wake
    }
}
