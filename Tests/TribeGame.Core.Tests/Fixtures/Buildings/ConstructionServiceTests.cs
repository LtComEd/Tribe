using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="ConstructionService"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class ConstructionServiceTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(8, 8).Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(3, 3), skipResourceCheck: true), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - cost checked and deducted
        //   - unbuildable tile rejected
        //   - farm needs fertility
        //   - progress scales with Carpentry
        //   - BuildingPlaced / Completed events
    }
}
