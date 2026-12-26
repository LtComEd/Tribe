using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>GameCalendar alone (CalendarEnv): the ticks it raises.</summary>
    [TestFixture]
    public class CalendarModuleTests : CoreTestBase
    {
        [Test]
        public void ADay_HasTwentyFourHourTicks_AndOneDayTick()
        {
            var env = new CalendarEnv();
            env.Hours(24);
            Assert.That(env.HourTicks, Is.EqualTo(24));
            Assert.That(env.DayTicks, Is.EqualTo(1));
        }

        [Test]
        public void AMonth_EndsAfterItsPlayedDays()
        {
            var env = new CalendarEnv(0, 1, 3);
            int days = GameCalendar.PlayedDaysIn(3);
            env.Hours(24 * days - 1);
            Assert.That(env.Calendar.Month, Is.EqualTo(3));
            Assert.That(env.MonthTicks, Is.EqualTo(0));
            env.Hours(1);
            Assert.That(env.Calendar.Month, Is.EqualTo(4));
            Assert.That(env.MonthTicks, Is.EqualTo(1));
        }

        [Test]
        public void AYear_HasThePlayedDaysOfAYear()
        {
            var env = new CalendarEnv(0, 1, 1, 900);
            env.Hours(24 * GameCalendar.PlayedDaysPerYear);
            Assert.That(env.Calendar.Year, Is.EqualTo(901));
            Assert.That(env.YearTicks, Is.EqualTo(1));
            Assert.That(env.MonthTicks, Is.EqualTo(12));
        }

        [TestCase(1, Season.Winter)] [TestCase(3, Season.Spring)] [TestCase(7, Season.Summer)]
        [TestCase(10, Season.Autumn)] [TestCase(12, Season.Winter)]
        public void TheSeason_FollowsTheMonth(int month, Season season)
        {
            Assert.That(GameCalendar.SeasonOf(month), Is.EqualTo(season));
        }
    }

    /// <summary>Lots, ResourceInventory, GroundGoods and Cargo alone (StoreEnv).</summary>
    [TestFixture]
    public class StoreModuleTests : CoreTestBase
    {
        [Test]
        public void TakingGoods_TakesTheOldestBatchFirst()
        {
            var env = new StoreEnv();
            env.Store.Lots.Add(ResourceType.Berries, 5f, spoilsOnDay: 10);
            env.Store.Lots.Add(ResourceType.Berries, 5f, spoilsOnDay: 20);
            var taken = env.Store.Lots.Take(ResourceType.Berries, 6f);
            Assert.That(Lots.Sum(taken), Is.EqualTo(6f));
            Assert.That(taken[0].spoilsOnDay, Is.EqualTo(10));
            var left = env.Store.Lots.Of(ResourceType.Berries);
            Assert.That(left.Count, Is.EqualTo(1));
            Assert.That(left[0].spoilsOnDay, Is.EqualTo(20));
        }

        [Test]
        public void Spoiling_RemovesOnlyTheBatchesDue()
        {
            var env = new StoreEnv();
            env.Store.Add(ResourceType.Fish, new System.Collections.Generic.List<Lot> { new Lot(3f, 5), new Lot(4f, 9) });
            Assert.That(env.Store.Spoil(ResourceType.Fish, 5), Is.EqualTo(3f));
            Assert.That(env.Store.GetAmount(ResourceType.Fish), Is.EqualTo(4f));
            Assert.That(env.Store.Spoil(ResourceType.Fish, 6), Is.EqualTo(0f));
        }

        [Test]
        public void AStore_NeverGivesMoreThanItHas()
        {
            var env = new StoreEnv();
            env.Store.Add(ResourceType.Wood, 7f);
            Assert.That(env.Store.Take(ResourceType.Wood, 10f), Is.EqualTo(7f));
            Assert.That(env.Store.Remove(ResourceType.Wood, 1f), Is.False);
            Assert.That(env.Store.GetAmount(ResourceType.Wood), Is.EqualTo(0f));
        }

        [Test]
        public void GroundPiles_AreFound_AndVanishWhenEmpty()
        {
            var env = new StoreEnv();
            env.Ground.Drop(new GridPos(10, 10), ResourceType.Stone, 4f);
            env.Ground.Drop(new GridPos(2, 2), ResourceType.Stone, 4f);
            Assert.That(env.Ground.NearestWith(new[] { ResourceType.Stone }, new GridPos(3, 3), 1f), Is.EqualTo(new GridPos(2, 2)));
            env.Ground.Take(new GridPos(2, 2), ResourceType.Stone, 10f);
            Assert.That(env.Ground.Count, Is.EqualTo(1));
            Assert.That(env.Ground.Amount(ResourceType.Stone), Is.EqualTo(4f));
        }

        [Test]
        public void ALoad_KeepsItsBatches()
        {
            var env = new StoreEnv();
            env.Load.Add(ResourceType.RawMeat, new System.Collections.Generic.List<Lot> { new Lot(2f, 7) });
            var lots = env.Load.TakeLots(ResourceType.RawMeat, 2f);
            Assert.That(lots[0].spoilsOnDay, Is.EqualTo(7));
            Assert.That(env.Load.Get(ResourceType.RawMeat), Is.EqualTo(0f));
        }
    }

    /// <summary>Pathfinder alone (PathEnv) on hand-drawn maps.</summary>
    [TestFixture]
    public class PathModuleTests : CoreTestBase
    {
        [Test]
        public void AStraightWay_IsTaken_WhenNothingIsInTheWay()
        {
            var env = new PathEnv(Config, ".......", ".......", ".......");
            var path = env.Path(0, 1, 6, 1);
            Assert.That(path, Is.Not.Null);
            Assert.That(path.Last(), Is.EqualTo(new GridPos(6, 1)));
            Assert.That(path.Count, Is.LessThanOrEqualTo(7));
        }

        [Test]
        public void AMountain_IsWalkedRound()
        {
            var env = new PathEnv(Config, ".......", "...^...", "...^...", "...^...", ".......");
            var path = env.Path(0, 2, 6, 2);
            Assert.That(path, Is.Not.Null);
            Assert.That(env.Passes(path, TileType.Mountain), Is.False);
        }

        [Test]
        public void DeepWater_CantBeCrossed()
        {
            var env = new PathEnv(Config, "...~...", "...~...", "...~...");
            Assert.That(env.Path(0, 1, 6, 1), Is.Null);
        }

        [Test]
        public void AGoalOnImpassableGround_HasNoPath()
        {
            var env = new PathEnv(Config, ".....", "..^..", ".....");
            Assert.That(env.Path(0, 0, 2, 1), Is.Null);
        }
    }

    /// <summary>PlantSystem alone (PlantEnv): trees and bushes over the years.</summary>
    [TestFixture]
    public class PlantModuleTests : CoreTestBase
    {
        [Test]
        public void ASapling_GrowsIntoAYoungTree_InItsYears()
        {
            var env = new PlantEnv(Config);
            var t = env.Tree(7, 7, 0f);
            Assert.That(PlantRules.TreeStageAt(0f, env.Cfg.trees), Is.EqualTo(PlantStage.Sapling));
            env.Years(env.Cfg.trees.youngAtYears + 0.1f);
            Assert.That(t.quantity, Is.GreaterThan(env.Cfg.trees.saplingWood));
        }

        [Test]
        public void GrownTrees_SeedSaplingsAroundThem()
        {
            var env = new PlantEnv(Config, size: 21);
            for (int i = 0; i < 5; i++) env.Tree(8 + i, 10, env.Cfg.trees.matureAtYears + 1f);
            env.Years(10f);
            Assert.That(env.Count(r => r.IsTree), Is.GreaterThan(5));
        }

        [Test]
        public void TreesDontSeedOntoWaterOrSand()
        {
            var env = new PlantEnv(Config, size: 15, fill: TileType.Sand);
            env.Tree(7, 7, env.Cfg.trees.matureAtYears + 1f);
            env.Years(10f);
            Assert.That(env.Count(r => r.IsTree), Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void BushesSpreadOnGrass()
        {
            // 5 % a year each: 20 bushes over 10 years spread about 10 times.
            var env = new PlantEnv(Config, size: 31);
            for (int i = 0; i < 20; i++) env.Bush(3 + (i % 10) * 3, 10 + (i / 10) * 8, 2f);
            env.Years(10f);
            Assert.That(env.Count(r => r.IsBush), Is.GreaterThan(20));
        }
    }

    /// <summary>HerdSystem alone (HerdEnv): game wanders on its own ground.</summary>
    [TestFixture]
    public class HerdModuleTests : CoreTestBase
    {
        [Test]
        public void Herds_Wander_ButStayOnGrassAndForest_AndOnTheMap()
        {
            var env = new HerdEnv(Config, "~~~~~~~~", "~......~", "~..ff..~", "~......~", "~~~~~~~~");
            env.Herd(3, 2); env.Herd(5, 2);
            var start = env.Herds.Positions.ToList();
            env.Hours(200);
            var now = env.Herds.Positions;
            Assert.That(now.Count, Is.EqualTo(2));
            Assert.That(now.SequenceEqual(start), Is.False, "they moved");
            foreach (var p in now)
            {
                var t = env.Grid.GetTile(p);
                Assert.That(t.type == TileType.Grass || t.type == TileType.Forest, Is.True, "on " + t.type + " at " + p);
            }
        }

        [Test]
        public void TwoHerds_NeverShareATile()
        {
            var env = new HerdEnv(Config, "....", "....", "....");
            env.Herd(0, 0); env.Herd(1, 0); env.Herd(2, 0); env.Herd(3, 0);
            for (int h = 0; h < 100; h++)
            {
                env.Hours(1);
                Assert.That(env.Herds.Positions.Distinct().Count(), Is.EqualTo(env.Herds.Positions.Count));
            }
        }

        [Test]
        public void AHerdHuntedOut_IsGone()
        {
            var env = new HerdEnv(Config, "....", "....");
            var h = env.Herd(1, 1, 0.5f);
            env.Hours(1);
            Assert.That(env.Herds.Positions, Is.Empty);
            Assert.That(env.Grid.GetTile(1, 1).resources.Contains(h), Is.False);
        }
    }

    /// <summary>ConstructionService, ZoneMap and StockpileRegistry alone (SiteEnv).</summary>
    [TestFixture]
    public class SiteModuleTests : CoreTestBase
    {
        [Test]
        public void ABuilding_TakesItsTiles_AndAnotherCantGoThere()
        {
            var env = new SiteEnv(Config);
            var hut = env.Place(BuildingType.Hut, 5, 5);
            Assert.That(hut, Is.Not.Null);
            foreach (var p in hut.Footprint) Assert.That(env.Grid.GetTile(p).buildingId, Is.EqualTo(hut.id));
            Assert.That(env.Place(BuildingType.Hut, 6, 6), Is.Null);
            Assert.That(env.Raised, Is.EqualTo(new[] { "placed Hut" }));
        }

        [Test]
        public void ASite_ListsWhatItLacks_UntilDelivered()
        {
            var env = new SiteEnv(Config);
            var site = env.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(5, 5));
            Assert.That(site, Is.Not.Null);
            site.awaitingMaterials = true;
            var lacking = env.Construction.Lacking(site);
            Assert.That(lacking.Count, Is.GreaterThan(0));
            var first = lacking.First();
            var load = new Cargo();
            load.Add(first.Key, first.Value);
            env.Construction.Deliver(site, load);
            Assert.That(env.Construction.Lacking(site).ContainsKey(first.Key), Is.False);
        }

        [Test]
        public void Completing_RaisesTheEvent_Once()
        {
            var env = new SiteEnv(Config);
            var b = env.Finished(BuildingType.Woodpile, 3, 3);
            env.Construction.Complete(b);
            Assert.That(b.isConstructed, Is.True);
            Assert.That(env.Raised.Count(r => r == "completed Woodpile"), Is.EqualTo(1));
        }

        [Test]
        public void Zones_OnDifferentLayers_Overlap_OnTheSameLayer_TheyDont()
        {
            var env = new SiteEnv(Config);
            env.Zones.Add(2, 2, 10, 10, false, ZoneScope.Any);
            var gather = env.Zones.AddKind(ZoneKind.Gather, 4, 4, 4, 4);
            Assert.That(gather, Is.Not.Null);
            Assert.That(env.Zones.ZoneAt(5, 5, ZoneLayer.Building), Is.Not.Null);
            Assert.That(env.Zones.ZoneAt(5, 5, ZoneLayer.Gathering), Is.Not.Null);
        }

        [Test]
        public void Reducing_CutsAHoleIntoAZone()
        {
            var env = new SiteEnv(Config);
            env.Zones.Add(0, 0, 10, 10, false, ZoneScope.Any);
            env.Zones.Reduce(4, 4, 2, 2);
            Assert.That(env.Zones.IsBuildingLand(new GridPos(4, 4)), Is.False);
            Assert.That(env.Zones.IsBuildingLand(new GridPos(1, 1)), Is.True);
            Assert.That(env.Zones.IsBuildingLand(new GridPos(8, 8)), Is.True);
        }

        [Test]
        public void AddingToAZone_MustStartOnIt()
        {
            var env = new SiteEnv(Config);
            var z = env.Zones.Add(0, 0, 5, 5, false, ZoneScope.Any);
            Assert.That(env.Zones.AddTo(20, 20, 20, 20, 4, 4), Is.Null, "started outside any zone");
            Assert.That(env.Zones.AddTo(2, 2, 4, 0, 4, 4), Is.SameAs(z));
            Assert.That(z.Contains(7, 2), Is.True);
        }

        [Test]
        public void AFinishedWoodpile_TakesWood_NotFood()
        {
            var env = new SiteEnv(Config);
            var pile = env.Finished(BuildingType.Woodpile, 5, 5);
            Assert.That(env.Piles.Takes(pile, ResourceType.Wood), Is.True);
            Assert.That(env.Piles.Takes(pile, ResourceType.Berries), Is.False);
            Assert.That(env.Piles.NearestFor(ResourceType.Wood, new GridPos(0, 0)), Is.SameAs(pile));
        }
    }
}
