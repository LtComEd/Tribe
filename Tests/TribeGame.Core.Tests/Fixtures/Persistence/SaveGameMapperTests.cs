using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="SaveGameMapper"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class SaveGameMapperTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(8, 8).Build();
            _sim.Tribe.Spawn(Sheet().Build(), new GridPos(3, 3));
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            var save = SaveGameMapper.Capture(_sim, "test", System.DateTime.UtcNow);
            Assert.That(() => SaveGameMapper.Restore(save, Config, Log), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - every sheet field round-trips
        //   - dead members kept in departed
        //   - buildings keep ids; next id continues
        //   - non-persistent IRandom refuses to save
        //   - newer formatVersion is rejected
    }
}
