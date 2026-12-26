using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class LotsTests
    {
        [Test]
        public void Taking_UsesTheOldestBatchFirst()
        {
            var lots = new Lots();
            lots.Add(ResourceType.Berries, 10f, 30);
            lots.Add(ResourceType.Berries, 5f, 20);
            lots.Add(ResourceType.Berries, 7f);            // new, not dated yet
            var taken = lots.Take(ResourceType.Berries, 8f);
            Assert.That(taken[0].spoilsOnDay, Is.EqualTo(20));
            Assert.That(taken[0].amount, Is.EqualTo(5f));
            Assert.That(taken[1].spoilsOnDay, Is.EqualTo(30));
            Assert.That(taken[1].amount, Is.EqualTo(3f));
        }

        [Test]
        public void Dating_ThenSpoiling_RemovesOnlyWhatIsDue()
        {
            var lots = new Lots();
            lots.Add(ResourceType.RawMeat, 4f, 10);
            lots.Add(ResourceType.RawMeat, 6f);
            lots.Date(ResourceType.RawMeat, 17);
            Assert.That(lots.RemoveSpoiled(ResourceType.RawMeat, 10), Is.EqualTo(4f));
            Assert.That(lots.RemoveSpoiled(ResourceType.RawMeat, 16), Is.EqualTo(0f));
            Assert.That(lots.RemoveSpoiled(ResourceType.RawMeat, 17), Is.EqualTo(6f));
        }
    }

    [TestFixture]
    public class SpoilageTests : CoreTestBase
    {
        [Test]
        public void BerriesSpoil_AfterSixWeeks_RawMeatAfterTwo_WoodKeeps()
        {
            var sim = Sim().Size(6, 6).AtHour(0).Build();
            sim.Dump.Add(ResourceType.Berries, 50f);
            sim.Dump.Add(ResourceType.RawMeat, 20f);
            sim.Dump.Add(ResourceType.Wood, 30f);
            Assert.That(Config.GetItem(ResourceType.Berries).shelfLifeDays, Is.EqualTo(42), "calendar days");
            Assert.That(Config.GetItem(ResourceType.RawMeat).shelfLifeDays, Is.EqualTo(14), "calendar days");
            // Counted in played days: at 150 played days a year, 42 → 18 and 14 → 6.
            int berries = GameCalendar.CalendarDaysToWholePlayed(42f);
            int meat    = GameCalendar.CalendarDaysToWholePlayed(14f);
            Assert.That(meat, Is.EqualTo(System.Math.Max(1, (int)System.Math.Round(14f * GameCalendar.PlayedDaysPerYear / 360f))));

            sim.AdvanceHours(24 * meat);
            Assert.That(sim.Dump.GetAmount(ResourceType.RawMeat), Is.EqualTo(20f), "its time isn't up on the day it was dated");
            sim.AdvanceHours(24);
            Assert.That(sim.Dump.GetAmount(ResourceType.RawMeat), Is.EqualTo(0f));
            Assert.That(sim.Dump.GetAmount(ResourceType.Berries), Is.EqualTo(50f));
            sim.AdvanceHours(24 * (berries - meat));
            Assert.That(sim.Dump.GetAmount(ResourceType.Berries), Is.EqualTo(0f));
            Assert.That(sim.Dump.GetAmount(ResourceType.Wood), Is.EqualTo(30f));
        }

        [Test]
        public void FoodTakenHome_KeepsItsSpoilingDay()
        {
            var sim = Sim().Size(12, 12).AtHour(0).Build();
            var hut = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true);
            hut.isConstructed = true;
            sim.Dump.Add(ResourceType.Berries, 40f);
            sim.AdvanceHours(24 * 10);                       // ten days old
            var cargo = new Cargo();
            cargo.Add(ResourceType.Berries, sim.Dump.TakeLots(ResourceType.Berries, 40f));
            hut.AddStored(ResourceType.Berries, cargo.TakeLots(ResourceType.Berries, 40f));
            Assert.That(hut.GetStored(ResourceType.Berries), Is.EqualTo(40f));
            sim.AdvanceHours(24 * 12);                       // day 22: the batch's day has come
            Assert.That(hut.GetStored(ResourceType.Berries), Is.EqualTo(0f));
        }

        [Test]
        public void WhatSpoiled_IsLogged()
        {
            var sim = Sim().Size(6, 6).AtHour(0).Build();
            var log = new List<string>();
            sim.EventLog.EntryAdded += e => log.Add(e);
            sim.Dump.Add(ResourceType.RawMeat, 9f);
            sim.AdvanceHours(24 * 9);
            Assert.That(log.Exists(e => e.Contains("Spoiled: 9 RawMeat")), Is.True);
        }
    }

    [TestFixture]
    public class StockpileCapacityTests : CoreTestBase
    {
        [Test]
        public void PilesHold_ThreeMonthsFor25Settlers()
        {
            var cat = new BuildingCatalog(Config);
            Assert.That(cat.Get(BuildingType.FoodStockpile).capacity, Is.EqualTo(25 * 6 * 90));
            Assert.That(cat.Get(BuildingType.Woodpile).capacity, Is.EqualTo(25 * 4 * 90));
            Assert.That(cat.Get(BuildingType.GrainStore).capacity, Is.EqualTo(25 * 3 * 90));
            Assert.That(cat.Get(BuildingType.MaterialStockpile).capacity, Is.GreaterThan(0f));
        }

        [Test]
        public void ThePlan_BuildsStockpilesForFood_Grain_Wood_BuildingMaterial_AndTools()
        {
            var sites = new System.Collections.Generic.List<BuildingType>(Config.Construction.parsedSettlementSites);
            foreach (var t in new[] { BuildingType.FoodStockpile, BuildingType.GrainStore, BuildingType.Woodpile,
                                      BuildingType.MaterialStockpile, BuildingType.ToolStockpile })
                Assert.That(sites, Has.Member(t));
            var cat = new BuildingCatalog(Config);
            Assert.That(cat.Get(BuildingType.MaterialStockpile).Stores(ResourceType.Stone), Is.True);
            Assert.That(cat.Get(BuildingType.MaterialStockpile).Stores(ResourceType.Clay), Is.True);
            Assert.That(cat.Get(BuildingType.ToolStockpile).Stores(ResourceType.Axe), Is.True);
            Assert.That(cat.Get(BuildingType.GrainStore).Stores(ResourceType.Wheat), Is.True);
        }

        [Test]
        public void ALoadNoPileHasRoomFor_IsPutDownOnTheGround()
        {
            var sim = Sim().Size(20, 20).AtHour(10).Build();
            var fire = sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(17, 17), skipResourceCheck: true);
            sim.Construction.Complete(fire);
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(2, 2), skipResourceCheck: true);
            pile.isConstructed = true;
            pile.AddStored(ResourceType.Wood, sim.Stockpiles.Capacity(pile));
            var me = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(12, 12), withBrain: false);
            var agent = new BrainAgent(me.Sheet, me.Body, sim);
            agent.Cargo.Add(ResourceType.Wood, 13f);   // e.g. left over after a home was stocked by someone else

            var work = new WorkBehaviour(agent);
            Assert.That(work.TryHaul(), Is.True, "dealt with");
            Assert.That(agent.Cargo.IsEmpty, Is.True);
            Assert.That(sim.Ground.AmountAt(new GridPos(12, 12), ResourceType.Wood), Is.EqualTo(13f), "put down where they stood");
            Assert.That(sim.Goods.Waiting(ResourceType.Wood), Is.EqualTo(13f));
        }

        [Test]
        public void AFullPile_TakesNoMore_AndASecondPileAddsRoom()
        {
            var sim = Sim().Size(20, 20).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(2, 2), skipResourceCheck: true);
            pile.isConstructed = true;
            float cap = sim.Stockpiles.Capacity(pile);
            pile.AddStored(ResourceType.Wood, cap - 10f);
            Assert.That(sim.Stockpiles.HandIn(pile, ResourceType.Wood, 50f), Is.EqualTo(10f));
            Assert.That(sim.Stockpiles.Room(pile), Is.EqualTo(0f));
            Assert.That(sim.Stockpiles.NearestFor(ResourceType.Wood, new GridPos(0, 0)), Is.Null, "nobody brings wood to a full pile");
            Assert.That(sim.Stockpiles.TotalRoom(ResourceType.Wood), Is.EqualTo(0f));

            var second = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(10, 10), skipResourceCheck: true);
            second.isConstructed = true;
            Assert.That(sim.Stockpiles.Room(pile), Is.EqualTo(0f), "each pile has its own room");
            Assert.That(sim.Stockpiles.TotalRoom(ResourceType.Wood), Is.EqualTo(cap));
        }
    }
}
