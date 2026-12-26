using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>SettlementPlanner alone (PlannerEnv): only the hourly planning runs.</summary>
    [TestFixture]
    public class PlannerModuleTests : CoreTestBase
    {
        [Test]
        public void TheCamp_IsLaidOutWhereTheSettlersArrive_InTheirZone()
        {
            var env = new PlannerEnv(Config);
            var camp = env.Camp(20, 20);
            Assert.That(env.Sim.Planner.CampCentre, Is.EqualTo(camp));
            Assert.That(env.Sim.Zones.All.Count, Is.EqualTo(1));
            Assert.That(env.Sim.Zones.All[0].Contains(camp.x, camp.y), Is.True);
        }

        [Test]
        public void WithGoods_TheNextSitesAreLaidOut_InTheZone()
        {
            var env = new PlannerEnv(Config);
            env.Camp(20, 20);
            env.Store(ResourceType.Wood, 500f);
            env.Store(ResourceType.Stone, 200f);
            env.Store(ResourceType.Clay, 200f);
            int before = env.Sites().Count;
            env.Hours(2);
            var sites = env.Sites();
            Assert.That(sites.Count, Is.GreaterThan(before));
            foreach (var s in sites)
                Assert.That(env.Sim.Zones.IsBuildingLand(s.position), Is.True, s.buildingType + " at " + s.position);
        }

        [Test]
        public void WithoutGoods_SitesWaitForMaterials()
        {
            var env = new PlannerEnv(Config);
            env.Camp(20, 20);
            env.Hours(2);
            var free = Config.Construction.parsedCampBuilding;   // the camp's fire is laid out free
            foreach (var s in env.Sites().Where(b => b.buildingType != free && b.buildingType != BuildingType.FarmPlot && b.buildingType != BuildingType.Road))
                Assert.That(s.awaitingMaterials, Is.True, s.buildingType + " should wait for its materials");
        }

        [Test]
        public void NoSite_GoesOnLandTheTribeCantWalkTo()
        {
            // Deep water round the camp's west half: the land beyond can't be reached.
            var rows = new string[40];
            for (int y = 0; y < 40; y++) rows[y] = new string('.', 14) + "~" + new string('.', 25);
            var env = new PlannerEnv(Config, map: rows);
            env.Camp(25, 20);
            env.Store(ResourceType.Wood, 800f);
            env.Store(ResourceType.Stone, 300f);
            env.Store(ResourceType.Clay, 300f);
            env.Hours(3);
            foreach (var b in env.Sim.Grid.Buildings)
                Assert.That(b.position.x, Is.GreaterThan(14), b.buildingType + " across the water at " + b.position);
        }
    }

    /// <summary>BurialSystem alone (BurialEnv): graves, burial tasks and gravestones.</summary>
    [TestFixture]
    public class BurialModuleTests : CoreTestBase
    {
        [Test]
        public void ADeath_LeavesABodyAwaitingBurial_WhereTheyDied()
        {
            var env = new BurialEnv(Config);
            var dead = env.Dies(new GridPos(6, 7));
            var g = env.Sim.Burials.GraveOf(dead.Id);
            Assert.That(g, Is.Not.Null);
            Assert.That(g.state, Is.EqualTo(GraveState.AwaitingBurial));
            Assert.That(g.bodyTile, Is.EqualTo(new GridPos(6, 7)));
        }

        [Test]
        public void ABurialTask_IsPosted_ForTheBody()
        {
            var env = new BurialEnv(Config);
            var dead = env.Dies(new GridPos(6, 7));
            env.Hours(1);
            var t = env.Task(GameTaskKind.Bury);
            Assert.That(t, Is.Not.Null);
            Assert.That(t.targetCreatureId == dead.Id || t.targetTile == new GridPos(6, 7), Is.True);
        }

        [Test]
        public void OnceBuried_AGravestoneIsAskedFor()
        {
            var env = new BurialEnv(Config);
            var dead = env.Dies(new GridPos(6, 7));
            env.Hours(1);
            var g = env.Sim.Burials.GraveOf(dead.Id);
            g.state = GraveState.Buried;
            env.Hours(1);
            Assert.That(env.Task(GameTaskKind.Gravestone), Is.Not.Null);
        }

        [Test]
        public void TheGraveyard_IsNeverChosenAcrossARiver()
        {
            // A deep river east of the camp; the random direction points across it.
            var rows = new string[50];
            for (int y = 0; y < 50; y++) rows[y] = new string('.', 30) + "~" + new string('.', 19);
            var env = new BurialEnv(Config, 50, rows);
            env.Built(BuildingType.CampFire, new GridPos(25, 25));
            env.Random.Enqueue(1.0 / 7.0);              // about 51°: (37, 41), beyond the river
            var dead = env.Dies(new GridPos(26, 26));
            env.Hours(1);
            var g = env.Sim.Burials.GraveOf(dead.Id);
            Assert.That(env.Sim.Burials.Graveyard, Is.Not.Null);
            Assert.That(env.Sim.Burials.Graveyard.Value.x, Is.LessThan(30), "across the river: " + env.Sim.Burials.Graveyard);
            Assert.That(env.Sim.Pathfinder.FindPath(new GridPos(25, 25), g.tile), Is.Not.Null);
        }

        [Test]
        public void OnlyOneBurialTask_PerBody()
        {
            var env = new BurialEnv(Config);
            env.Dies(new GridPos(6, 7));
            env.Hours(5);
            Assert.That(env.Sim.Tasks.All.Count(t => t.kind == GameTaskKind.Bury), Is.EqualTo(1));
        }
    }

    /// <summary>Tribe alone (TribeEnv): people with brains and needs, nothing else running.</summary>
    [TestFixture]
    public class TribeModuleTests : CoreTestBase
    {
        [Test]
        public void HungerGrows_WithNothingToEat()
        {
            var env = new TribeEnv(Config);
            var c = env.Person(new GridPos(10, 10), brain: true, setup: s => s.Hunger(80f));
            env.Hours(12);
            Assert.That(c.Sheet.Hunger, Is.LessThan(80f));
        }

        [Test]
        public void SomeoneStarving_Dies_AndIsListedAsDeparted()
        {
            var env = new TribeEnv(Config);
            var c = env.Person(new GridPos(10, 10), brain: true, setup: s => s.Hunger(0f).HP(1));
            string cause = null;
            env.Sim.Tribe.MemberDied += (who, why) => cause = why;
            env.Days(3);
            Assert.That(c.Sheet.isAlive, Is.False);
            Assert.That(cause, Is.Not.Null);
            Assert.That(env.Sim.Tribe.Departed.Any(s => s.id == c.Id), Is.True);
            Assert.That(env.Logged("life.death").Count, Is.EqualTo(1));
        }

        [Test]
        public void APregnancyAtItsEnd_BringsABaby()
        {
            var env = new TribeEnv(Config);
            var dad = env.Person(new GridPos(9, 10), brain: true, setup: s => s.Male().Hunger(90f));
            env.Person(new GridPos(10, 10), brain: true, setup: s => s.Female().Hunger(90f).Pregnant(0.999f, dad.Id));
            env.Days(1);   // births come with the day; nothing feeds them here, so don't wait longer
            Assert.That(env.Sim.Tribe.Population, Is.EqualTo(3));
            Assert.That(env.Logged("life.birth").Count, Is.EqualTo(1));
        }

        [Test]
        public void NoOtherSystemRuns_InATribeEnvironment()
        {
            var env = new TribeEnv(Config);
            env.Person(new GridPos(10, 10), brain: true);
            env.Store(ResourceType.Wood, 500f);
            env.Days(2);
            Assert.That(env.Sim.Grid.Buildings, Is.Empty, "no planner");
            Assert.That(env.Sim.Stocks.Samples, Is.Empty, "no stock readings");
        }
    }

    /// <summary>StockHistory alone (StockEnv): readings for the stock graph.</summary>
    [TestFixture]
    public class StockModuleTests : CoreTestBase
    {
        [Test]
        public void AReadingIsTaken_EverySoManyHours()
        {
            var env = new StockEnv(Config);
            env.Hours(env.Cfg.sampleEveryHours * 4);
            Assert.That(env.Sim.Stocks.Samples.Count, Is.EqualTo(4));
            for (int i = 1; i < 4; i++)
                Assert.That(env.Sim.Stocks.Samples[i].hour - env.Sim.Stocks.Samples[i - 1].hour, Is.EqualTo(env.Cfg.sampleEveryHours));
        }

        [Test]
        public void AReading_CountsWoodAndFood()
        {
            var env = new StockEnv(Config);
            env.Store(ResourceType.Wood, 40f);
            env.Store(ResourceType.Berries, 12f);
            var s = env.Sim.Stocks.Measure();
            Assert.That(s.wood, Is.EqualTo(40f));
            Assert.That(s.food, Is.EqualTo(12f));
        }

        [Test]
        public void OnlyTheLatestReadingsAreKept()
        {
            var env = new StockEnv(Config);
            for (int i = 0; i < env.Cfg.samplesKept + 10; i++) env.Sim.Stocks.Record();
            Assert.That(env.Sim.Stocks.Samples.Count, Is.EqualTo(env.Cfg.samplesKept));
        }
    }

    /// <summary>SimulationMonitor alone (MonitorEnv): reports while the rest stands still.</summary>
    [TestFixture]
    public class MonitorModuleTests : CoreTestBase
    {
        [Test]
        public void ASiteWithItsMaterialsButNoBuilder_IsReportedStalled()
        {
            var env = new MonitorEnv(Config);
            var site = env.Site(BuildingType.Woodpile, new GridPos(5, 5));
            site.awaitingMaterials = false;
            env.Days((int)env.Cfg.stalledSiteDays + 1);
            Assert.That(env.Diagnosed("site.stalled").Count, Is.EqualTo(1));
            Assert.That(env.Diagnosed("site.stalled")[0].buildingId, Is.EqualTo(site.id));
        }

        [Test]
        public void ASiteWaitingForMaterials_IsOnlyInformation()
        {
            var env = new MonitorEnv(Config);
            var site = env.Site(BuildingType.Woodpile, new GridPos(5, 5));
            site.awaitingMaterials = true;
            env.Days((int)env.Cfg.waitingSiteDays + 1);
            var found = env.Diagnosed("site.waiting");
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0].level, Is.EqualTo(LogLevel.Info));
        }

        [Test]
        public void TooManyTasks_AreReportedAsABacklog()
        {
            var env = new MonitorEnv(Config);
            for (int i = 0; i <= env.Cfg.taskBacklog; i++)
                env.Sim.Tasks.Post(new GameTask { kind = GameTaskKind.GoTo, origin = TaskOrigin.System, targetTile = new GridPos(1, 1), label = "go" });
            env.Hours(1);
            Assert.That(env.Diagnosed("task.backlog").Count, Is.EqualTo(1));
        }

        [Test]
        public void SomeoneAwakeAndStarving_WithFoodInStore_IsReported()
        {
            var env = new MonitorEnv(Config);
            env.Store(ResourceType.Berries, env.Cfg.starvingWithFood + 10f);
            var c = env.Person(new GridPos(4, 4), brain: true, setup: s => s.Hunger(1f));
            env.Hours((int)env.Cfg.starvingHours + 2);
            var found = env.Diagnosed("person.starving-with-food");
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0].creatureId, Is.EqualTo(c.Id));
        }

        [Test]
        public void ImpossibleValues_AreErrors_AndResolveWhenFixed()
        {
            var env = new MonitorEnv(Config);
            var c = env.Person(new GridPos(4, 4));
            c.Sheet.Thirst = float.NaN;
            env.Hours(1);
            Assert.That(env.Diagnosed("value.invalid").Count, Is.EqualTo(1));
            Assert.That(env.Diagnosed("value.invalid")[0].level, Is.EqualTo(LogLevel.Error));
            c.Sheet.Thirst = 0f;
            env.Hours(env.Cfg.resolveAfterHours + 1);
            Assert.That(env.Diagnosed("value.invalid.resolved").Count, Is.EqualTo(1));
        }
    }
}
