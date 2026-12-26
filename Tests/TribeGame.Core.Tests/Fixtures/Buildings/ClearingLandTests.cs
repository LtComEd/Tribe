using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for laying out and clearing building sites: sites go where
    /// the fewest trees stand; only a site's own trees are felled and its
    /// stumps dug out (ClearStump: half a working day, no wood), and it is
    /// built once clear. Also where the starting zone goes.
    /// </summary>
    [TestFixture]
    public class ClearingLandTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp() { _sim = Sim().Size(40, 40).AtHour(8).Build(); }

        ResourceNode Tree(int x, int y)
        {
            var t = PlantRules.NewTree(30f, Config.Plants.trees);
            _sim.Grid.GetTile(x, y).resources.Add(t);
            return t;
        }

        ResourceNode Stump(int x, int y)
        {
            var t = Tree(x, y);
            t.quantity = 0f;
            PlantRules.AfterHarvest(t, Config.Plants.trees);
            Assert.That(t.stage, Is.EqualTo(PlantStage.Stump));
            return t;
        }

        BrainAgent AgentOf(Character c)
        {
            var f = typeof(Brain).GetField("_agent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (BrainAgent)f.GetValue(c.Brain);
        }

        BuildingData Site(BuildingType type, int x, int y)
        {
            var b = _sim.Construction.PlaceBuilding(type, new GridPos(x, y), skipResourceCheck: true, allowTrees: true);
            Assert.That(b, Is.Not.Null);
            return b;
        }

        // ── Where sites go ───────────────────────────────────────────────────

        [Test]
        public void ASite_GoesWhereTheFewestTreesStand_ThenTheNearest()
        {
            // Every place on the map has a tree but one, further off.
            for (int x = 0; x < 40; x++) for (int y = 0; y < 40; y++) if ((x + y) % 2 == 0) Tree(x, y);
            for (int x = 24; x < 27; x++) for (int y = 24; y < 27; y++)
                _sim.Grid.GetTile(x, y).resources.Clear();   // one clear 3x3 spot
            var at = _sim.Planner.FindSite(new GridPos(15, 15), BuildingType.Woodpile);
            Assert.That(at, Is.EqualTo(new GridPos(24, 24)));
        }

        [Test]
        public void ASite_IsNeverLaidOutWhereNobodyCanWalk()
        {
            // The one clear spot lies on an island: a ring of deep water round it.
            for (int x = 0; x < 40; x++) for (int y = 0; y < 40; y++) if ((x + y) % 2 == 0) Tree(x, y);
            for (int x = 22; x < 29; x++) for (int y = 22; y < 29; y++)
            {
                var t = _sim.Grid.GetTile(x, y);
                t.resources.Clear();
                if (x == 22 || x == 28 || y == 22 || y == 28) t.SetType(TileType.DeepWater, _sim.Config.GetTile(TileType.DeepWater));
            }
            var at = _sim.Planner.FindSite(new GridPos(15, 15), BuildingType.Woodpile);
            Assert.That(at, Is.Not.Null);
            Assert.That(at.Value.x >= 22 && at.Value.x < 29 && at.Value.y >= 22 && at.Value.y < 29, Is.False, "not on the island: " + at);
        }

        [Test]
        public void ASite_MayStandOnTrees_WhenThereIsNoClearPlace()
        {
            for (int x = 0; x < 40; x++) for (int y = 0; y < 40; y++) Tree(x, y);
            var at = _sim.Planner.FindSite(new GridPos(20, 20), BuildingType.Woodpile);
            Assert.That(at, Is.Not.Null, "laid out on trees, to be cleared");
            Assert.That(_sim.Grid.TreesOn(at.Value, 3, 3), Is.EqualTo(9));
        }

        // ── Clearing a site ──────────────────────────────────────────────────

        [Test]
        public void TreesOnASite_AreFelled_ByPeopleWithoutAJob()
        {
            var site = Site(BuildingType.Woodpile, 10, 10);
            Tree(11, 11);
            Tree(20, 20);                     // not on a site: left alone
            _sim.BuildingTasks.Refresh();
            var fell = _sim.Tasks.All.Where(t => t.kind == GameTaskKind.Gather && t.resource == ResourceType.Wood).ToList();
            Assert.That(fell.Count, Is.EqualTo(1));
            Assert.That(fell[0].targetTile, Is.EqualTo(new GridPos(11, 11)));
            Assert.That(fell[0].hasRequiredJob && fell[0].requiredJob == JobType.Idle, Is.True);
            Assert.That(_sim.Construction.NeedsClearing(site), Is.True);
        }

        [Test]
        public void WoodIsCut_OnBuildingSitesFirst()
        {
            Tree(7, 5);                       // nearer, not on a site
            Site(BuildingType.Woodpile, 14, 4);
            Tree(15, 5);                      // further, on the site
            var agent = AgentOf(_sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(5, 5)));
            Assert.That(agent.TryWalkToResource(ResourceType.Wood, 30, p => BrainTask.Gather(p, ResourceType.Wood, SkillType.Woodcutting)), Is.True);
            Assert.That(agent.CurrentTask.target, Is.EqualTo(new GridPos(15, 5)));
        }

        [Test]
        public void TreesInABuildingZone_ButNotOnASite_AreLeftStanding()
        {
            Tree(15, 5);                      // nearer, in a building zone but no site there
            Tree(25, 5);                      // further, outside
            _sim.Zones.Add(13, 3, 6, 6, false, ZoneScope.Any);
            var agent = AgentOf(_sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(5, 5)));
            Assert.That(agent.TryWalkToResource(ResourceType.Wood, 30, p => BrainTask.Gather(p, ResourceType.Wood, SkillType.Woodcutting)), Is.True);
            Assert.That(agent.CurrentTask.target, Is.EqualTo(new GridPos(25, 5)), "the zone's tree is kept");
        }

        [Test]
        public void AStumpOnASite_IsDugOut_ButNotOneElsewhere()
        {
            Site(BuildingType.Woodpile, 10, 10);
            Stump(11, 11);
            Stump(25, 25);
            _sim.Zones.Add(20, 20, 10, 10, false, ZoneScope.Any);   // in a zone, but no site
            _sim.BuildingTasks.Refresh();
            var dig = _sim.Tasks.All.Where(t => t.kind == GameTaskKind.ClearStump).ToList();
            Assert.That(dig.Count, Is.EqualTo(1));
            Assert.That(dig[0].targetTile, Is.EqualTo(new GridPos(11, 11)));
            Assert.That(dig[0].hasRequiredJob && dig[0].requiredJob == JobType.Idle, Is.True);
        }

        [Test]
        public void ASiteIsNotBuilt_UntilItIsClear()
        {
            var site = Site(BuildingType.Woodpile, 10, 10);
            Stump(11, 11);
            _sim.BuildingTasks.Refresh();
            Assert.That(_sim.Tasks.All.Any(t => t.kind == GameTaskKind.Build && t.targetBuildingId == site.id), Is.False);
            var carpenter = Sheet().Age(30).Build();
            _sim.Construction.ProgressConstruction(site, carpenter, 100f);
            Assert.That(site.isConstructed, Is.False, "no building on a stump");

            _sim.BuildingTasks.DigStump(new GridPos(11, 11), 100f, carpenter);
            _sim.BuildingTasks.Refresh();
            Assert.That(_sim.Tasks.All.Any(t => t.kind == GameTaskKind.Build && t.targetBuildingId == site.id), Is.True);
        }

        [Test]
        public void DiggingOutAStump_TakesHalfAWorkingDay_AndGivesNoWood()
        {
            Site(BuildingType.Woodpile, 3, 3);
            Stump(4, 4);
            var worker = Sheet().Age(30).Build();
            float half = Config.Individuals.labour.jobHoursPerDay * 0.5f;
            Assert.That(_sim.BuildingTasks.StumpHours, Is.EqualTo(half).Within(0.001f));
            float wood = _sim.Goods.Amount(ResourceType.Wood);
            Assert.That(_sim.BuildingTasks.DigStump(new GridPos(4, 4), half - 1f, worker), Is.False, "not yet out");
            Assert.That(_sim.BuildingTasks.DigStump(new GridPos(4, 4), 1f, worker), Is.True);
            Assert.That(BuildingTasks.StumpOn(_sim.Grid.GetTile(4, 4)), Is.Null);
            Assert.That(_sim.Goods.Amount(ResourceType.Wood), Is.EqualTo(wood), "no wood");
        }

        [Test]
        public void SomeoneWithoutAJob_DigsTheStumpOut_InAFewVisits()
        {
            Site(BuildingType.Woodpile, 5, 5);
            Stump(6, 6);
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 9));
            c.Sheet.Hunger = 100f; c.Sheet.Rest = 100f; c.Sheet.FlaskL = 4f;
            _sim.BuildingTasks.Refresh();
            for (int h = 0; h < 12 && BuildingTasks.StumpOn(_sim.Grid.GetTile(6, 6)) != null; h++) _sim.AdvanceMinutes(60);
            Assert.That(BuildingTasks.StumpOn(_sim.Grid.GetTile(6, 6)), Is.Null, "dug out within the working day");
        }

        [Test]
        public void DigProgress_SurvivesASave()
        {
            Site(BuildingType.Woodpile, 3, 3);
            Stump(4, 4);
            _sim.BuildingTasks.DigStump(new GridPos(4, 4), 2f, Sheet().Age(30).Build());
            var json = new TestJsonSerializer();
            var save = json.FromJson<SaveGame>(json.ToJson(SaveGameMapper.Capture(_sim, "s", new System.DateTime(2026, 12, 20))));
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            Assert.That(BuildingTasks.StumpOn(loaded.Grid.GetTile(4, 4)).quantity, Is.EqualTo(2f).Within(0.001f));
        }

        // ── Strolls ──────────────────────────────────────────────────────────

        [Test]
        public void Strolls_StayNearHome()
        {
            var sim = Sim().Size(80, 80).AtHour(19).Build();
            var c = sim.Tribe.Spawn(Sheet().Age(6).Build(), new GridPos(40, 40));
            var hut = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(40, 40), skipResourceCheck: true);
            sim.Construction.Complete(hut);
            hut.occupantIds.Add(c.Id);
            float leash = sim.Config.Individuals.wander.radius * 2f;
            float furthest = 0f;
            for (int h = 0; h < 72; h++)
            {
                c.Sheet.Hunger = 100f; c.Sheet.Rest = 100f; c.Sheet.FlaskL = 4f; c.Sheet.Thirst = 0f;
                sim.AdvanceMinutes(60);
                furthest = System.Math.Max(furthest, GridPos.Distance(c.Body.TilePosition, hut.position));
            }
            Assert.That(furthest, Is.LessThanOrEqualTo(leash + 3f));
        }

        // ── The starting zone ────────────────────────────────────────────────

        [Test]
        public void TheStartingZone_IsAtLeastHalfPlains_AndAtMostAFifthWater()
        {
            // The arrival point lies on the edge of a lake (left) and a forest
            // (top); open grassland to the bottom right.
            var sim = Sim().Size(80, 80).AtHour(8).Build();
            for (int x = 0; x < 80; x++)
                for (int y = 0; y < 80; y++)
                {
                    TileType t = x < 30 ? TileType.ShallowWater : y > 40 ? TileType.Forest : TileType.Grass;
                    sim.Grid.GetTile(x, y).SetType(t, sim.Config.GetTile(t));
                }
            var corner = sim.Planner.StartZoneCorner(new GridPos(32, 42), 25);
            int grass = 0, water = 0;
            for (int x = corner.x; x < corner.x + 25; x++)
                for (int y = corner.y; y < corner.y + 25; y++)
                {
                    var t = sim.Grid.GetTile(x, y).type;
                    if (t == TileType.Grass) grass++;
                    if (t == TileType.ShallowWater) water++;
                }
            Assert.That(grass / 625f, Is.GreaterThanOrEqualTo(0.5f), "corner " + corner);
            Assert.That(water / 625f, Is.LessThanOrEqualTo(0.2f), "corner " + corner);
        }

        [Test]
        public void TheStartingZone_Is25Square()
        {
            _sim.Planner.OnSettled(new GridPos(20, 20));
            var z = _sim.Zones.All[0];
            Assert.That(z.width == 25 && z.height == 25, Is.True);
            Assert.That(Config.Construction.startZoneSize, Is.EqualTo(25));
        }
    }
}
