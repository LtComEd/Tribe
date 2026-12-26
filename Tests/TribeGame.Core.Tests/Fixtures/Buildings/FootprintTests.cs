using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class FootprintTests : CoreTestBase
    {
        [TestCase(BuildingType.Hut,           2, 3)]
        [TestCase(BuildingType.FoodStockpile, 3, 3)]
        [TestCase(BuildingType.Woodpile,      3, 3)]
        [TestCase(BuildingType.Butchery,      2, 2)]
        [TestCase(BuildingType.CampFire,      1, 1)]
        public void Buildings_HaveTheirSize(BuildingType type, int w, int h)
        {
            var sim = Sim().Size(12, 12).Build();
            var b = sim.Construction.PlaceBuilding(type, new GridPos(4, 4), skipResourceCheck: true);
            Assert.That(b.width, Is.EqualTo(w));
            Assert.That(b.height, Is.EqualTo(h));
            int tiles = 0;
            for (int x = 0; x < 12; x++)
                for (int y = 0; y < 12; y++)
                    if (sim.Grid.GetBuildingAt(new GridPos(x, y)) == b) tiles++;
            Assert.That(tiles, Is.EqualTo(w * h));
            Assert.That(sim.Grid.GetBuildingAt(new GridPos(4 + w - 1, 4 + h - 1)), Is.SameAs(b));
        }

        [Test]
        public void ABuilding_DoesntFitOverAnother_OrOffTheMap()
        {
            var sim = Sim().Size(12, 12).Build();
            sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true);
            Assert.That(sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(3, 3), skipResourceCheck: true), Is.Null);
            Assert.That(sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(10, 10), skipResourceCheck: true), Is.Null);
        }

        [Test]
        public void NothingIsBuiltOnATreeOrStump()
        {
            var sim = Sim().Size(12, 12).Build();
            var t = Config.Plants.trees;
            sim.Grid.GetTile(5, 6).resources.Add(PlantRules.NewTree(30f, t));
            Assert.That(sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true), Is.Null);

            var stump = PlantRules.NewTree(30f, t);
            stump.Harvest(stump.quantity);
            PlantRules.AfterHarvest(stump, t);
            sim.Grid.GetTile(9, 9).resources.Add(stump);
            Assert.That(sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(9, 9), skipResourceCheck: true), Is.Null);
        }

        [Test]
        public void SaplingsYoungTreesAndBushes_AreClearedForABuilding()
        {
            var sim = Sim().Size(12, 12).Build();
            sim.Grid.GetTile(4, 4).resources.Add(PlantRules.NewTree(1f, Config.Plants.trees));
            sim.Grid.GetTile(5, 5).resources.Add(PlantRules.NewTree(Config.Plants.trees.youngAtYears + 1f, Config.Plants.trees));
            sim.Grid.GetTile(5, 6).resources.Add(PlantRules.NewBush(6f, Config.Plants.bushes));
            var flint = GridBuilder.AddResource(sim.Grid, 4, 6, ResourceType.Flint, 20f);

            Assert.That(sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true), Is.Not.Null);
            Assert.That(sim.Grid.GetTile(4, 4).resources, Is.Empty);
            Assert.That(sim.Grid.GetTile(5, 5).resources, Is.Empty);
            Assert.That(sim.Grid.GetTile(5, 6).resources, Is.Empty);
            Assert.That(sim.Grid.GetTile(4, 6).resources, Has.Member(flint), "only plants are cleared");
        }

        [Test]
        public void ThePlanner_BuildsWhereTheFewestTreesStand_AndClearsThemFirst()
        {
            var sim = Sim().Size(40, 40).Build();
            for (int x = 0; x < 40; x++)
                for (int y = 0; y < 40; y++)
                    if ((x + y) % 3 == 0) sim.Grid.GetTile(x, y).resources.Add(PlantRules.NewTree(30f, Config.Plants.trees));
            sim.Dump.Add(ResourceType.Wood, 1000f);
            sim.Dump.Add(ResourceType.Clay, 1000f);
            sim.Tribe.Settle(new GridPos(20, 20), 4);
            foreach (var b in sim.Grid.Buildings)
            {
                // Every third diagonal has a tree: a 1×1 site finds a clear
                // tile, wider ones can't miss them all and stand on as few as can be.
                int trees = sim.Grid.TreesOn(b.position, b.width, b.height);
                int fewest = System.Math.Min(b.width, b.height) == 1 && System.Math.Max(b.width, b.height) <= 2 ? 0 : (b.width * b.height + 2) / 3;
                Assert.That(trees, Is.LessThanOrEqualTo(fewest), b.buildingType + " at " + b.position);
                if (trees > 0) Assert.That(sim.Construction.NeedsClearing(b), Is.True, "cleared before it is built");
            }
        }

        [Test]
        public void Removing_FreesEveryTile()
        {
            var sim = Sim().Size(12, 12).Build();
            var b = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(4, 4), skipResourceCheck: true);
            sim.Grid.RemoveBuilding(b.id);
            foreach (var p in new[] { new GridPos(4, 4), new GridPos(6, 6) })
                Assert.That(sim.Grid.GetTile(p).IsBuildable, Is.True);
        }

        [Test]
        public void ThePlanner_LaysOutSitesThatDontOverlap()
        {
            var sim = Sim().Size(40, 40).Build();
            sim.Dump.Add(ResourceType.Wood, 1000f);
            sim.Dump.Add(ResourceType.Clay, 1000f);
            sim.Dump.Add(ResourceType.Stone, 1000f);
            sim.Tribe.Settle(new GridPos(20, 20), 12);
            var seen = new Dictionary<GridPos, int>();
            foreach (var b in sim.Grid.Buildings)
                foreach (var p in b.Footprint)
                {
                    Assert.That(seen.ContainsKey(p), Is.False, "two buildings on " + p);
                    seen[p] = b.id;
                }
            Assert.That(sim.Grid.Buildings, Has.Some.Matches<BuildingData>(b => b.buildingType == BuildingType.Hut));
        }

        [Test]
        public void AHome_CountsAnyOfItsTilesAsHome()
        {
            var sim = Sim().Size(12, 12).Build();
            var hut = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true);
            Assert.That(hut.Contains(new GridPos(5, 6)), Is.True);
            Assert.That(hut.Contains(new GridPos(6, 6)), Is.False);
            Assert.That(hut.DistanceTo(new GridPos(6, 6)), Is.EqualTo(1));
        }
    }

    [TestFixture]
    public class StandingSpotsTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp() { _sim = Sim().Size(20, 20).AtHour(12).Build(); }

        [Test]
        public void ATileSomeoneStandsOn_IsTakenForOthers_NotForThemselves()
        {
            var a = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 5));
            Assert.That(_sim.Standing.IsTaken(new GridPos(5, 5), a.Id), Is.False);
            Assert.That(_sim.Standing.IsTaken(new GridPos(5, 5), a.Id + 1000), Is.True);
        }

        [Test]
        public void AChildBeingCarried_TakesNoTile()
        {
            var mum   = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 5));
            var child = _sim.Tribe.Spawn(Sheet().Age(1).Build(), new GridPos(5, 5));
            _sim.Carrying.PickUpBy(child, mum);
            Assert.That(_sim.Standing.IsTaken(new GridPos(5, 5), mum.Id), Is.False);
        }

        [Test]
        public void SentToATileSomeoneStandsOn_YouStandNextToThem()
        {
            _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10), withBrain: false);
            var me = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 8), withBrain: false);
            var agent = new BrainAgent(me.Sheet, me.Body, _sim);
            Assert.That(agent.StartTask(BrainTask.Wander(new GridPos(10, 10))), Is.True);
            Assert.That(agent.CurrentTask.target, Is.Not.EqualTo(new GridPos(10, 10)));
            Assert.That(GridPos.Chebyshev(agent.CurrentTask.target, new GridPos(10, 10)), Is.EqualTo(1));
        }

        [Test]
        public void HaulersAtAStockpile_EachGetTheirOwnTile()
        {
            var pile = _sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(8, 8), skipResourceCheck: true);
            pile.isConstructed = true;
            var spots = new HashSet<GridPos>();
            for (int i = 0; i < 12; i++)
            {
                var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(1 + i, 1), withBrain: false);
                var spot = _sim.Standing.SpotAt(pile, c.Body.TilePosition, c.Id);
                Assert.That(spots.Add(spot), Is.True, "two haulers sent to " + spot);
                c.Body.MoveTo(spot);
                for (int m = 0; m < 600 && c.Body.IsMoving; m++) _sim.Tick();
            }
            int inside = 0;
            foreach (var p in spots) if (pile.Contains(p)) inside++;
            Assert.That(inside, Is.EqualTo(9), "the pile's 9 tiles first, then next to it");
        }

        [Test]
        public void SomeoneAlreadyGathering_KeepsOthersOffTheirTile()
        {
            GridBuilder.AddResource(_sim.Grid, 6, 6, ResourceType.Berries, 50f);
            _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(6, 6), withBrain: false);
            var me = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 2), withBrain: false);
            var agent = new BrainAgent(me.Sheet, me.Body, _sim);
            Assert.That(agent.StartTask(BrainTask.Gather(new GridPos(6, 6), ResourceType.Berries, SkillType.Foraging)), Is.False);
        }

        [Test]
        public void SettlersArrive_EachOnATileOfTheirOwn()
        {
            _sim.Tribe.Settle(new GridPos(10, 10), 20);
            var tiles = new HashSet<GridPos>();
            foreach (var c in _sim.Tribe.Members)
                if (!c.Sheet.IsCarried)   // a little one is in its mother's arms
                    Assert.That(tiles.Add(c.Body.TilePosition), Is.True);
        }
    }
}
