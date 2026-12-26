using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// Goods lie where they are: the settlers' goods by the camp fire, stockpiles,
    /// the ground, homes and sites. People walk to them.
    [TestFixture]
    public class DumpTests : CoreTestBase
    {
        SimulationContext _sim;
        BuildingData _fire;

        void Setup(int hour)
        {
            _sim = Sim().Size(30, 30).AtHour(hour).Build();
            _fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(24, 24), skipResourceCheck: true);
            _sim.Construction.Complete(_fire);
        }

        BuildingData Finished(BuildingType type, int x, int y)
        {
            var b = _sim.Construction.PlaceBuilding(type, new GridPos(x, y), skipResourceCheck: true);
            _sim.Construction.Complete(b);
            return b;
        }

        [Test]
        public void TheDump_LiesAtTheCampFire()
        {
            Setup(10);
            Assert.That(_sim.Goods.AtHand, Is.False);
            Assert.That(_sim.Goods.IsDump(_fire), Is.True);
            _sim.Dump.Add(ResourceType.Wood, 20f);
            var pile = Finished(BuildingType.Woodpile, 3, 3);
            pile.AddStored(ResourceType.Wood, 5f);
            Assert.That(_sim.Goods.Amount(ResourceType.Wood), Is.EqualTo(25f));
            Assert.That(_sim.Goods.NearestWith(ResourceType.Wood, new GridPos(2, 2)).Value.building.id, Is.EqualTo(pile.id));
        }

        [Test]
        public void TheHungry_WalkToAFoodPile_AndEatThereUntilFull()
        {
            Setup(10);
            var pile = Finished(BuildingType.FoodStockpile, 3, 3);
            pile.AddStored(ResourceType.Berries, 100f);
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(14, 14));
            c.Sheet.Hunger = 20f;

            for (int i = 0; i < 4 * 60 && c.Sheet.Hunger < 50f; i++) _sim.Tick();
            Assert.That(c.Sheet.Hunger, Is.GreaterThanOrEqualTo(Config.Individuals.thresholds.eatUntil - 10f), "ate until full");
            Assert.That(pile.GetStored(ResourceType.Berries), Is.LessThan(100f));
            Assert.That(GridPos.Chebyshev(pile.NearestTileTo(c.Body.TilePosition), c.Body.TilePosition), Is.LessThanOrEqualTo(1), "walked there");
        }

        [Test]
        public void TheHungry_EatFoodLyingOnTheGround()
        {
            Setup(10);
            _sim.Ground.Drop(new GridPos(4, 4), ResourceType.Berries, 30f);
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(12, 12));
            c.Sheet.Hunger = 20f;
            for (int i = 0; i < 4 * 60 && c.Sheet.Hunger < 50f; i++) _sim.Tick();
            Assert.That(c.Sheet.Hunger, Is.GreaterThan(50f));
            Assert.That(_sim.Ground.AmountAt(new GridPos(4, 4), ResourceType.Berries), Is.LessThan(30f));
        }

        [Test]
        public void ASite_IsSuppliedFromWoodOnTheGround()
        {
            Setup(8);
            _sim.Ground.Drop(new GridPos(4, 4), ResourceType.Wood, 15f);
            var site = _sim.Construction.PlaceBuilding(BuildingType.FoodStockpile, new GridPos(12, 3));
            _sim.Tribe.Spawn(Sheet().Age(30).Job(JobType.Carpenter).Build(), new GridPos(6, 8));
            _sim.BuildingTasks.Refresh();
            for (int i = 0; i < 6 * 60 && site.awaitingMaterials; i++) _sim.Tick();
            Assert.That(site.awaitingMaterials, Is.False);
            Assert.That(_sim.Ground.AmountAt(new GridPos(4, 4), ResourceType.Wood), Is.EqualTo(5f).Within(0.01f));
        }

        [Test]
        public void AtAHomeWithOnlyWheat_TheHungryWalkToThePile()
        {
            Setup(10);
            var pile = Finished(BuildingType.FoodStockpile, 3, 3);
            pile.AddStored(ResourceType.Berries, 100f);
            var hut = Finished(BuildingType.Hut, 14, 4);
            hut.AddStored(ResourceType.Wheat, 20f);   // to bake, not to eat
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(14, 5));
            _sim.Housing.AssignHomes();
            c.Sheet.Hunger = 20f;

            for (int i = 0; i < 4 * 60 && c.Sheet.Hunger < 50f; i++) _sim.Tick();
            Assert.That(c.Sheet.Hunger, Is.GreaterThan(50f), "didn't stay home starving next to raw wheat");
        }

        [Test]
        public void ASite_WaitsForItsMaterials_WhichTheCarpenterCarriesOver()
        {
            Setup(8);
            var woodpile = Finished(BuildingType.Woodpile, 3, 3);
            woodpile.AddStored(ResourceType.Wood, 40f);
            var site = _sim.Construction.PlaceBuilding(BuildingType.FoodStockpile, new GridPos(12, 3));
            Assert.That(site.awaitingMaterials, Is.True);
            Assert.That(_sim.Construction.Lacking(site)[ResourceType.Wood], Is.EqualTo(10f));
            Assert.That(_sim.Goods.Available(ResourceType.Wood), Is.EqualTo(30f), "10 are promised to the site");

            var carpenter = Sheet().Age(30).Job(JobType.Carpenter).Build();
            _sim.Construction.ProgressConstruction(site, carpenter, 10f);
            Assert.That(site.constructionProgress, Is.EqualTo(0f), "no building without materials");

            _sim.Tribe.Spawn(carpenter, new GridPos(6, 8));
            _sim.BuildingTasks.Refresh();
            Assert.That(_sim.Tasks.Find(t => t.kind == GameTaskKind.Supply && t.targetBuildingId == site.id), Is.Not.Null);
            Assert.That(_sim.Tasks.Find(t => t.kind == GameTaskKind.Build && t.targetBuildingId == site.id), Is.Null);

            for (int i = 0; i < 6 * 60 && site.awaitingMaterials; i++) _sim.Tick();
            Assert.That(site.awaitingMaterials, Is.False, "the wood was carried over");
            Assert.That(woodpile.GetStored(ResourceType.Wood), Is.EqualTo(30f).Within(0.01f));
            Assert.That(site.GetStored(ResourceType.Wood), Is.EqualTo(0f), "used up");

            for (int i = 0; i < 12 * 60 && !site.isConstructed; i++) _sim.Tick();
            Assert.That(site.isConstructed, Is.True);
        }

        [Test]
        public void Tenants_FetchSuppliesFromTheDump()
        {
            Setup(14);
            _sim.Dump.Add(ResourceType.Wood, 4f);      // too little for the planner to lay out a site
            _sim.Dump.Add(ResourceType.Berries, 60f);
            var hut = Finished(BuildingType.Hut, 4, 4);
            _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 5));
            _sim.Housing.AssignHomes();

            for (int i = 0; i < 10 * 60 && hut.GetStored(ResourceType.Wood) + _sim.Housing.FoodStored(hut) <= 0f; i++) _sim.Tick();
            Assert.That(hut.GetStored(ResourceType.Wood) + _sim.Housing.FoodStored(hut), Is.GreaterThan(0f));
            Assert.That(_sim.Dump.GetAmount(ResourceType.Wood) + _sim.Dump.GetAmount(ResourceType.Berries), Is.LessThan(64f));
        }

        [Test]
        public void FoodSpoilingAtTheDump_LiesByTheCampFire_UntilCleared()
        {
            Setup(0);
            _sim.Dump.Add(ResourceType.RawMeat, 50f);
            _sim.AdvanceHours(24 * (Config.GetItem(ResourceType.RawMeat).shelfLifeDays + 1));
            Assert.That(_sim.Dump.GetAmount(ResourceType.RawMeat), Is.EqualTo(0f));
            Assert.That(_fire.spoiled, Is.EqualTo(50f).Within(0.01f));
            _sim.BuildingTasks.Refresh();
            Assert.That(_sim.Tasks.Find(t => t.kind == GameTaskKind.Clean && t.targetBuildingId == _fire.id), Is.Not.Null);
        }
    }
}
