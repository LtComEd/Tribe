using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class StockHistoryTests : CoreTestBase
    {
        [Test]
        public void ReadingsAreTaken_EverySoManyHours()
        {
            var sim = Sim().Size(10, 10).AtHour(0).Build();
            int every = Config.Individuals.statistics.sampleEveryHours;
            sim.AdvanceHours(every * 3);
            Assert.That(sim.Stocks.Samples.Count, Is.EqualTo(3));
        }

        [Test]
        public void Food_CountsStoreHomesAndRawMeat_WoodAndClayToo()
        {
            var sim = Sim().Size(12, 12).Build();
            sim.Dump.Add(ResourceType.Berries, 30f);
            sim.Dump.Add(ResourceType.RawMeat, 5f);
            sim.Dump.Add(ResourceType.Wood, 40f);
            sim.Dump.Add(ResourceType.Clay, 7f);
            sim.Dump.Add(ResourceType.Stone, 100f);   // not shown
            var hut = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true);
            hut.AddStored(ResourceType.CookedMeat, 3f);
            hut.AddStored(ResourceType.Wood, 10f);

            var s = sim.Stocks.Measure();
            Assert.That(s.food, Is.EqualTo(38f));
            Assert.That(s.wood, Is.EqualTo(50f));
            Assert.That(s.clay, Is.EqualTo(7f));
        }

        [Test]
        public void OnlyTheLastReadingsAreKept()
        {
            var sim = Sim().Size(10, 10).Build();
            for (int i = 0; i < Config.Individuals.statistics.samplesKept + 10; i++) sim.Stocks.Record();
            Assert.That(sim.Stocks.Samples.Count, Is.EqualTo(Config.Individuals.statistics.samplesKept));
        }

        [Test]
        public void TheClayAndFlintPile_TakesClayAndFlint()
        {
            var sim = Sim().Size(12, 12).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.MaterialStockpile, new GridPos(4, 4), skipResourceCheck: true);
            pile.isConstructed = true;
            Assert.That(pile.width * pile.height, Is.EqualTo(9));
            Assert.That(sim.Stockpiles.Takes(pile, ResourceType.Clay), Is.True);
            Assert.That(sim.Stockpiles.Takes(pile, ResourceType.Flint), Is.True);
            Assert.That(sim.Stockpiles.Takes(pile, ResourceType.Wood), Is.False);
            Assert.That(sim.Stockpiles.HandIn(pile, ResourceType.Clay, 12f), Is.EqualTo(12f));
            Assert.That(pile.GetStored(ResourceType.Clay), Is.EqualTo(12f), "kept in the pile itself");
        }

        [Test]
        public void ThePlan_IncludesTheClayAndFlintPile()
        {
            Assert.That(Config.Construction.parsedSettlementSites, Has.Member(BuildingType.MaterialStockpile));
        }
    }
}
