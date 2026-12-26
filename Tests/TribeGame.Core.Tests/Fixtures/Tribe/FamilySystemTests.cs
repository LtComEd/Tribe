using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="FamilySystem"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class FamilySystemTests : CoreTestBase
    {
        SimulationContext _sim;
        FamilySystem _sut;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(10, 10).Build();
            _sim.Tribe.Spawn(Sheet().Male().Build(),   new GridPos(4, 4), withBrain: false);
            _sim.Tribe.Spawn(Sheet().Female().Build(), new GridPos(5, 4), withBrain: false);
            _sut = _sim.Tribe.Family;
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.OnHour(_sim.Tribe.Members), Throws.Nothing);
            Assert.That(() => _sut.OnDay(_sim.Tribe.Members),  Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - affection grows only within socialRadius
        //   - mutual fondness forms a partnership once (PartnershipFormed raised)
        //   - siblings never pair however fond
        //   - couple too far apart does not conceive; scripted roll below chance does
        //   - widowed partner mourns, then can pair again; Grieving removed when mourning ends
    }
}
