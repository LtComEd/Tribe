using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class TileInfoTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp() { _sim = Sim().Size(12, 12).Build(); }

        [Test]
        public void ShowsTerrainAndPosition()
        {
            var lines = TileInfo.Describe(_sim, new GridPos(3, 4));
            Assert.That(lines[0], Is.EqualTo("Grass (3, 4)"));
            Assert.That(lines, Has.Some.Contains("Nothing to gather"));
        }

        [Test]
        public void ShowsHowManyBerriesAreLeft()
        {
            var bush = GridBuilder.AddResource(_sim.Grid, 3, 4, ResourceType.Berries, 80f, 1f);
            bush.Harvest(30f);
            Assert.That(TileInfo.Describe(_sim, new GridPos(3, 4)),
                        Has.Some.EqualTo("Berry bush: 50 of 80 berries, regrows 1.0 a day"));
        }

        [Test]
        public void ShowsABuildingSiteAndItsProgress()
        {
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(5, 5), skipResourceCheck: true);
            hut.isConstructed = false;
            hut.constructionProgress = 0.4f;
            Assert.That(TileInfo.Describe(_sim, new GridPos(5, 5)), Has.Some.EqualTo("Hut site, 40% built"));
        }

        [Test]
        public void ShowsATreesStageAgeAndWood_AndAStump()
        {
            var t = Config.Plants.trees;
            var tree = PlantRules.NewTree(72f, t);
            Assert.That(TileInfo.ResourceLine(tree), Is.EqualTo("Old tree, 72 years: " + (int)t.oldWood + " of " + (int)t.oldWood + " wood"));
            tree.Harvest(tree.quantity);
            PlantRules.AfterHarvest(tree, t);
            Assert.That(TileInfo.ResourceLine(tree), Is.EqualTo("Stump, felled less than a year ago"));
        }

        [Test]
        public void ShowsAHerd()
        {
            var herd = GridBuilder.AddResource(_sim.Grid, 2, 2, ResourceType.WildGame, 12f);
            Assert.That(TileInfo.ResourceLine(herd), Is.EqualTo("Herd of game: 12 animals"));
        }

        [Test]
        public void AFoodPile_ShowsItsOwnStock()
        {
            var pile = _sim.Construction.PlaceBuilding(BuildingType.FoodStockpile, new GridPos(6, 6), skipResourceCheck: true);
            pile.isConstructed = true;
            pile.AddStored(ResourceType.Berries, 320f);
            _sim.Dump.Add(ResourceType.Wood, 50f);   // lies at the dump, not here
            var lines = TileInfo.Describe(_sim, new GridPos(6, 6));
            Assert.That(lines, Has.Some.StartsWith("Stock 320 of "));
            Assert.That(lines, Has.Some.EqualTo("  Berries 320"));
            Assert.That(lines, Has.None.Contains("Wood"));
        }

        [Test]
        public void TheCampFire_ShowsWhatIsLeftOfTheSettlersGoods()
        {
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(3, 3), skipResourceCheck: true);
            _sim.Dump.Add(ResourceType.Wood, 50f);
            _sim.Dump.Add(ResourceType.Berries, 12f);
            var lines = TileInfo.Describe(_sim, fire.position);
            Assert.That(lines, Has.Some.EqualTo("Settlers' goods: Wood 50, Berries 12"));
        }

        [Test]
        public void ATile_ShowsWhatLiesOnTheGround()
        {
            _sim.Ground.Drop(new GridPos(8, 2), ResourceType.Berries, 15f);
            var lines = TileInfo.Describe(_sim, new GridPos(8, 2));
            Assert.That(lines, Has.Some.EqualTo("On the ground: Berries 15"));
        }

        [Test]
        public void ASite_ShowsTheMaterialsItWaitsFor()
        {
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(10, 2));
            var lines = TileInfo.Describe(_sim, hut.position);
            Assert.That(lines, Has.Some.StartsWith("Waiting for materials: "));
            Assert.That(lines, Has.Some.Contains("30 Wood"));
        }

        [Test]
        public void TheButchery_ShowsItsStockAndTheMeatWaiting()
        {
            var shop = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(7, 7), skipResourceCheck: true);
            shop.isConstructed = true;
            shop.AddStored(ResourceType.WildGame, 40f);
            shop.AddStored(ResourceType.RawMeat, 12f);
            var lines = TileInfo.Describe(_sim, new GridPos(7, 7));
            Assert.That(lines, Has.Some.StartsWith("Stock 40 of "));
            Assert.That(lines, Has.Some.EqualTo("  WildGame 40"));
            Assert.That(lines, Has.Some.EqualTo("Waiting to be carried away:"));
            Assert.That(lines, Has.Some.EqualTo("  RawMeat 12"));
        }

        [Test]
        public void OutsideTheMap_NothingToShow()
        {
            Assert.That(TileInfo.Describe(_sim, new GridPos(-1, 0)), Is.Empty);
        }
    }
}
