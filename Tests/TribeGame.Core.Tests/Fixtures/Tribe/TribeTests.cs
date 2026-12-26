using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="Tribe"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class TribeTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(12, 12).Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            var member = _sim.Tribe.Spawn(Sheet().Build(), new GridPos(2, 2));
            Assert.That(_sim.Tribe.Population, Is.EqualTo(1));
            Assert.That(member, Is.Not.Null);
        }

        // Ideas for targeted tests:
        //   - Settle stocks store and places camp fire
        //   - birth adds a member
        //   - death removes member and grieves spouse
        //   - ticks reach every member
    }
}
