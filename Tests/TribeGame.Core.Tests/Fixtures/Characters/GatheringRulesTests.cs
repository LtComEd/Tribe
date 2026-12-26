using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="GatheringRules"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class GatheringRulesTests : CoreTestBase
    {
        CharacterSheet _sheet;
        WorldGrid _grid;

        [SetUp]
        public void SetUp()
        {
            _sheet = Sheet().Build();
            _grid  = Grid(3, 3);
            GridBuilder.AddResource(_grid, 1, 1, ResourceType.Berries, 20f);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => GatheringRules.Harvest(_grid.GetTile(1, 1), _sheet, ResourceType.Berries, 1f, Config), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - amount = base × efficiency, capped by stock
        //   - skill trained per item config
        //   - empty tile → 0
    }
}
