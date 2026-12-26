using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="TemperatureModel"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class TemperatureModelTests : CoreTestBase
    {
        SimulationContext _sim;
        TemperatureModel _sut;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(10, 10).AtHour(23).Build();
            _sut = _sim.Senses.Temperature;
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.AirTemperatureC(new GridPos(5, 5)), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - climate 0/1 maps to coldestC/hottestC
        //   - season offsets and night drop
        //   - finished camp fire warms within its radius, unfinished does not
        //   - warmth sources do not stack
        //   - FindComfortableSpot returns the nearest comfortable passable tile, or null
    }
}
