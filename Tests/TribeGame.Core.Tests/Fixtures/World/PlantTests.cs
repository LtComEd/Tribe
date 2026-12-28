using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class PlantRulesTests : CoreTestBase
    {
        TreeConfig T { get { return Config.Plants.trees; } }
        BushConfig B { get { return Config.Plants.bushes; } }

        static void Days(ResourceNode n, TreeConfig c, int days, IRandom rng)
        {
            for (int i = 0; i < days; i++) PlantRules.TreeDay(n, c, rng);
        }

        [Test]
        public void ATree_GoesThroughItsStagesAsItAges()
        {
            Assert.That(PlantRules.TreeStageAt(0f, T),                     Is.EqualTo(PlantStage.Sapling));
            Assert.That(PlantRules.TreeStageAt(T.youngAtYears, T),         Is.EqualTo(PlantStage.YoungTree));
            Assert.That(PlantRules.TreeStageAt(T.matureAtYears, T),        Is.EqualTo(PlantStage.Tree));
            Assert.That(PlantRules.TreeStageAt(T.oldAtYears, T),           Is.EqualTo(PlantStage.OldTree));
        }

        [Test]
        public void ASapling_GrowsIntoAYoungTree_WithMoreWood()
        {
            var n = PlantRules.NewTree(T.youngAtYears - 0.01f, T);
            Assert.That(n.stage, Is.EqualTo(PlantStage.Sapling));
            Assert.That(n.isDepleted, Is.True, "saplings can't be cut");
            Days(n, T, 30, new FakeRandom());
            Assert.That(n.stage, Is.EqualTo(PlantStage.YoungTree));
            Assert.That(n.quantity, Is.GreaterThan(T.saplingWood));
            Assert.That(n.isDepleted, Is.False);
        }

        [Test]
        public void CutDownToAlmostNothing_ATreeIsFelled_AndLeavesAStump()
        {
            var n = PlantRules.NewTree(30f, T);
            n.Harvest(n.quantity - T.felledBelowWood + 1f);
            Assert.That(PlantRules.AfterHarvest(n, T), Is.EqualTo(PlantRules.Felling.LeavesStump));
            Assert.That(n.stage, Is.EqualTo(PlantStage.Stump));
            Assert.That(n.isDepleted, Is.True);
        }

        [Test]
        public void AWoodcutterTakingTheLastWood_FellsTheTree()
        {
            var sim  = Sim().Size(5, 5).Build();
            var tile = sim.Grid.GetTile(2, 2);
            var tree = PlantRules.NewTree(30f, T);
            tree.quantity = T.felledBelowWood + 1f;
            tile.resources.Add(tree);
            GatheringRules.Harvest(tile, Sheet().Build(), ResourceType.Wood, 1f, Config);
            Assert.That(tree.stage, Is.EqualTo(PlantStage.Stump));
        }

        [Test]
        public void AYoungTreeFelled_LeavesNoStump()
        {
            var sim  = Sim().Size(5, 5).Build();
            var tile = sim.Grid.GetTile(2, 2);
            var tree = PlantRules.NewTree(T.youngAtYears + 1f, T);
            Assert.That(tree.stage, Is.EqualTo(PlantStage.YoungTree));
            tree.quantity = T.felledBelowWood + 1f;
            tile.resources.Add(tree);
            float got = GatheringRules.Harvest(tile, Sheet().Build(), ResourceType.Wood, 1f, Config);
            Assert.That(got, Is.GreaterThan(0f));
            Assert.That(tile.resources, Is.Empty);
        }

        [Test]
        public void PartlyCut_ATreeStands_AndItsWoodRegrows()
        {
            var n = PlantRules.NewTree(30f, T);
            n.Harvest(50f);
            Assert.That(PlantRules.AfterHarvest(n, T), Is.EqualTo(PlantRules.Felling.NotFelled));
            float left = n.quantity;
            Days(n, T, 10, new FakeRandom());
            Assert.That(n.stage, Is.EqualTo(PlantStage.Tree));
            Assert.That(n.quantity, Is.GreaterThan(left));
        }

        [Test]
        public void AnOldTree_Dies_AndKeepsSomeOfItsWoodDry()
        {
            var n = PlantRules.NewTree(T.oldAtYears + 5f, T);
            float wood = n.quantity;
            PlantRules.TreeDay(n, T, new FakeRandom().Enqueue(0.0));   // the death roll comes up
            Assert.That(n.stage, Is.EqualTo(PlantStage.DeadTree));
            Assert.That(n.quantity, Is.EqualTo(wood * T.deadWoodShare).Within(0.01f));
            Assert.That(n.isDepleted, Is.False, "dead wood can still be cut");
        }

        [Test]
        public void AStump_RotsAway_ThenASaplingMayTakeItsPlace()
        {
            var n = PlantRules.NewTree(30f, T);
            n.Harvest(n.quantity);
            PlantRules.AfterHarvest(n, T);
            n.ageDays = T.stumpRotYears * PlantRules.DaysPerYear;
            Assert.That(PlantRules.TreeDay(n, T, new FakeRandom().Enqueue(0.0)), Is.EqualTo(PlantRules.DayOutcome.BecomesSapling));

            var m = PlantRules.NewDeadTree(T, T.deadRotYears);
            Assert.That(PlantRules.TreeDay(m, T, new FakeRandom().Enqueue(0.999)), Is.EqualTo(PlantRules.DayOutcome.Gone));
        }

        [Test]
        public void OnlyGrownTrees_Seed()
        {
            var rng = new FakeRandom();
            Assert.That(PlantRules.SeedsToday(PlantRules.NewTree(1f, T), T, rng.Enqueue(0.0)), Is.False);
            Assert.That(PlantRules.SeedsToday(PlantRules.NewTree(30f, T), T, rng.Enqueue(0.0)), Is.True);
            Assert.That(PlantRules.SeedsToday(PlantRules.NewTree(70f, T), T, rng.Enqueue(0.0)), Is.True);
        }

        [Test]
        public void ABush_GrowsOld_AndThenHoldsMoreBerries()
        {
            var n = PlantRules.NewBush(B.oldAtYears - 0.01f, B);
            Assert.That(n.stage, Is.EqualTo(PlantStage.YoungBush));
            Assert.That(n.maxQuantity, Is.EqualTo(B.youngBerries));
            for (int i = 0; i < 10; i++) PlantRules.BushDay(n, B);
            Assert.That(n.stage, Is.EqualTo(PlantStage.OldBush));
            Assert.That(n.maxQuantity, Is.EqualTo(B.oldBerries));
            Assert.That(n.regenRate, Is.EqualTo(B.oldRegrowPerDay));
        }
    }

    [TestFixture]
    public class PlantSystemTests : CoreTestBase
    {
        // A copy of the plant config where every grown tree and bush seeds every day.
        static PlantsConfig Fertile(ConfigDatabase cfg)
        {
            var t = cfg.Plants.trees; var b = cfg.Plants.bushes;
            return new PlantsConfig
            {
                trees = new TreeConfig
                {
                    youngAtYears = t.youngAtYears, matureAtYears = t.matureAtYears, oldAtYears = t.oldAtYears, oldDeathChancePerYear = 0f,
                    saplingWood = t.saplingWood, youngWood = t.youngWood, treeWood = t.treeWood, oldWood = t.oldWood,
                    woodRegrowPerYear = t.woodRegrowPerYear, felledBelowWood = t.felledBelowWood, deadWoodShare = t.deadWoodShare,
                    deadRotYears = t.deadRotYears, stumpRotYears = t.stumpRotYears, sproutChance = t.sproutChance,
                    offspringChancePerYear = PlantRules.DaysPerYear, offspringRadius = t.offspringRadius,
                    parsedGrowsOn = t.parsedGrowsOn
                },
                bushes = new BushConfig
                {
                    oldAtYears = b.oldAtYears, youngBerries = b.youngBerries, youngRegrowPerDay = b.youngRegrowPerDay,
                    oldBerries = b.oldBerries, oldRegrowPerDay = b.oldRegrowPerDay,
                    spreadChancePerYear = PlantRules.DaysPerYear, spreadRadius = b.spreadRadius,
                    parsedGrowsOn = b.parsedGrowsOn
                },
                herds = cfg.Plants.herds
            };
        }

        [Test]
        public void ATree_SeedsSaplings_WithinItsRadius_OnFreeGround()
        {
            var sim = Sim().Size(21, 21).Build();
            var cfg = Fertile(Config);
            sim.Grid.GetTile(10, 10).resources.Add(PlantRules.NewTree(30f, cfg.trees));
            var plants = new PlantSystem(sim.Grid, new SeededRandom(5), cfg);
            for (int d = 0; d < 20; d++) plants.OnDay();

            int saplings = 0;
            for (int x = 0; x < 21; x++)
                for (int y = 0; y < 21; y++)
                    foreach (var r in sim.Grid.GetTile(x, y).resources)
                        if (r.stage == PlantStage.Sapling)
                        {
                            saplings++;
                            Assert.That(GridPos.Chebyshev(new GridPos(x, y), new GridPos(10, 10)), Is.LessThanOrEqualTo(cfg.trees.offspringRadius));
                            Assert.That(sim.Grid.GetTile(x, y).resources.FindAll(n => n.resourceType == ResourceType.Wood).Count, Is.EqualTo(1));
                        }
            Assert.That(saplings, Is.GreaterThan(5));
        }

        [Test]
        public void Saplings_DontTakeRootOnWater()
        {
            var sim = Sim().Map("~~~~~", "~~.~~", "~~~~~").Build();
            var cfg = Fertile(Config);
            sim.Grid.GetTile(2, 1).resources.Add(PlantRules.NewTree(30f, cfg.trees));
            var plants = new PlantSystem(sim.Grid, new SeededRandom(5), cfg);
            for (int d = 0; d < 20; d++) plants.OnDay();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 3; y++)
                    if (x != 2 || y != 1) Assert.That(sim.Grid.GetTile(x, y).resources, Is.Empty);
        }

        [Test]
        public void ABush_SpreadsToANeighbouringTile()
        {
            var sim = Sim().Size(9, 9).Build();
            var cfg = Fertile(Config);
            sim.Grid.GetTile(4, 4).resources.Add(PlantRules.NewBush(5f, cfg.bushes));
            new PlantSystem(sim.Grid, new SeededRandom(5), cfg).OnDay();
            int bushes = 0;
            for (int x = 3; x <= 5; x++)
                for (int y = 3; y <= 5; y++)
                    bushes += sim.Grid.GetTile(x, y).resources.FindAll(n => n.IsBush).Count;
            Assert.That(bushes, Is.EqualTo(2));
        }

        [Test]
        public void ResourcesThatAreNotPlants_StillRegrow()
        {
            var sim = Sim().Size(5, 5).Build();
            var stone = GridBuilder.AddResource(sim.Grid, 2, 2, ResourceType.Stone, 50f, 2f);
            stone.Harvest(10f);
            sim.Plants.OnDay();
            Assert.That(stone.quantity, Is.EqualTo(42f));
        }
    }

    [TestFixture]
    public class HerdSystemTests : CoreTestBase
    {
        [Test]
        public void AHerd_Wanders_OneTileAtATime()
        {
            var sim = Sim().Size(20, 20).Build();
            GridBuilder.AddResource(sim.Grid, 10, 10, ResourceType.WildGame, 12f);
            var herds = new HerdSystem(sim.Grid, new SeededRandom(3), Config.Plants.herds);
            var at = new GridPos(10, 10);
            bool moved = false;
            for (int h = 0; h < 48; h++)
            {
                herds.OnHour();
                var now = herds.Positions[0];
                Assert.That(GridPos.Chebyshev(now, at), Is.LessThanOrEqualTo(1));
                if (now != at) moved = true;
                at = now;
                Assert.That(sim.Grid.GetTile(at).resources.Exists(r => r.resourceType == ResourceType.WildGame), Is.True);
            }
            Assert.That(moved, Is.True);
        }

        [Test]
        public void AHerdHuntedOut_IsGone()
        {
            var sim = Sim().Size(10, 10).Build();
            var herd = GridBuilder.AddResource(sim.Grid, 5, 5, ResourceType.WildGame, 12f);
            var herds = new HerdSystem(sim.Grid, new SeededRandom(3), Config.Plants.herds);
            herd.Harvest(11.5f);
            herds.OnHour();
            Assert.That(herds.Positions, Is.Empty);
            Assert.That(sim.Grid.GetTile(5, 5).resources, Is.Empty);
        }

        [Test]
        public void Herds_DontWalkOntoBuildingsOrWater()
        {
            var sim = Sim().Map("~~~~~", "~...~", "~~~~~").Build();
            sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(3, 1), skipResourceCheck: true);
            GridBuilder.AddResource(sim.Grid, 1, 1, ResourceType.WildGame, 12f);
            var herds = new HerdSystem(sim.Grid, new SeededRandom(3), Config.Plants.herds);
            for (int h = 0; h < 100; h++)
            {
                herds.OnHour();
                var p = herds.Positions[0];
                Assert.That(p.y, Is.EqualTo(1));
                Assert.That(p.x, Is.InRange(1, 2));
            }
        }

        [Test]
        public void AWitheredBush_HoldsNothing_AndCrumblesAway()
        {
            var cfg = TestConfig.Default.Plants;
            var bush = PlantRules.NewBush(5f, cfg.bushes);
            Assert.That(PlantRules.Die(bush, cfg.trees), Is.True);
            Assert.That(bush.stage, Is.EqualTo(PlantStage.DeadBush));
            Assert.That(bush.isDepleted, Is.True);
            Assert.That(bush.IsBush || bush.IsTree, Is.False);
            int days = 1;
            while (!PlantRules.DeadBushDay(bush, cfg.bushes)) days++;
            Assert.That(days, Is.EqualTo((int)(cfg.bushes.deadRotYears * PlantRules.DaysPerYear)));
            Assert.That(PlantRules.Die(PlantRules.NewTree(0f, cfg.trees), cfg.trees), Is.False, "nothing is left of a sapling");
        }
    }
}
