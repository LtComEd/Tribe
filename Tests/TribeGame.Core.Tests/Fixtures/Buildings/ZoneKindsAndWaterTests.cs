using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for zone shapes (adding to and reducing zones), the zone
    /// kinds (gathering, hunting, fishing, graveyard, no entry), the starting
    /// zone, and water (<see cref="WaterSystem"/>, <see cref="WaterBehaviour"/>).
    /// </summary>
    [TestFixture]
    public class ZoneKindsAndWaterTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(40, 40).AtHour(8).Build();
        }

        WaterConfig W { get { return _sim.Config.Individuals.water; } }

        // ── Adding to and reducing zones ─────────────────────────────────────

        [Test]
        public void AddingToAZone_MustStartOnIt_AndGrowsIt()
        {
            var z = _sim.Zones.Add(0, 0, 4, 4, false, ZoneScope.Any);
            Assert.That(_sim.Zones.AddTo(10, 10, 10, 10, 3, 3), Is.Null, "nothing to add to there");
            Assert.That(_sim.Zones.AddTo(2, 2, 2, 2, 6, 2), Is.SameAs(z));
            Assert.That(z.Contains(7, 3), Is.True);
            Assert.That(z.Contains(7, 5), Is.False);
            Assert.That(z.Area, Is.EqualTo(16 + 8), "only the new tiles are added");
            Assert.That(_sim.Zones.All.Count, Is.EqualTo(1));
        }

        [Test]
        public void Reducing_CutsEveryZoneItTouches_AndRemovesEmptyOnes()
        {
            var big   = _sim.Zones.Add(0, 0, 10, 10, false, ZoneScope.Any);
            var small = _sim.Zones.AddKind(ZoneKind.Gather, 4, 4, 2, 2);
            Assert.That(_sim.Zones.Reduce(3, 3, 4, 4), Is.EqualTo(2));
            Assert.That(_sim.Zones.All.Contains(small), Is.False, "wholly cut away");
            Assert.That(big.Contains(4, 4), Is.False);
            Assert.That(big.Contains(2, 4), Is.True);
            Assert.That(big.Contains(8, 8), Is.True);
            Assert.That(big.Area, Is.EqualTo(100 - 16));
        }

        [Test]
        public void ZonesOfDifferentLayers_ShareTiles_AndAreEditedApart()
        {
            var build  = _sim.Zones.Add(0, 0, 10, 10, false, ZoneScope.Any);
            var gather = _sim.Zones.AddKind(ZoneKind.Gather, 2, 2, 4, 4, ZoneScope.Type, ResourceType.Wood);
            var access = _sim.Zones.AddKind(ZoneKind.NoChildren, 3, 3, 2, 2);
            Assert.That(build.Layer, Is.EqualTo(ZoneLayer.Building));
            Assert.That(gather.Layer, Is.EqualTo(ZoneLayer.Gathering));
            Assert.That(access.Layer, Is.EqualTo(ZoneLayer.Access));

            // Both rules hold on the shared tile.
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 2, 2, 2, 3), Is.True);
            Assert.That(_sim.Zones.AllowsGather(ResourceType.Wood, new GridPos(3, 3)), Is.True);
            Assert.That(_sim.Zones.AllowsGather(ResourceType.Wood, new GridPos(8, 8)), Is.False);

            // Adding on the building layer grows the building zone, though the gathering zone lies on top.
            Assert.That(_sim.Zones.AddTo(3, 3, 9, 0, 4, 2, ZoneLayer.Building), Is.SameAs(build));
            Assert.That(gather.Area, Is.EqualTo(16));
            // Reducing and erasing touch their layer only.
            Assert.That(_sim.Zones.Reduce(2, 2, 2, 2, ZoneLayer.Gathering), Is.EqualTo(1));
            Assert.That(build.Contains(2, 2), Is.True);
            Assert.That(gather.Contains(2, 2), Is.False);
            Assert.That(_sim.Zones.EraseOverlapping(3, 3, 1, 1, ZoneLayer.Access), Is.EqualTo(1));
            Assert.That(_sim.Zones.All.Count, Is.EqualTo(2));
        }

        [Test]
        public void ACutZone_StillRulesBuilding()
        {
            _sim.Zones.Add(0, 0, 10, 10, false, ZoneScope.Category, BuildingCategory.Housing);
            _sim.Zones.Reduce(0, 0, 5, 10);
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 1, 1, 2, 3), Is.False, "cut away: huts must go into what is left");
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 6, 1, 2, 3), Is.True);
        }

        [Test]
        public void ZoneShapes_SurviveASave()
        {
            var z = _sim.Zones.Add(0, 0, 4, 4, false, ZoneScope.Any);
            _sim.Zones.AddTo(1, 1, 3, 3, 4, 4);
            _sim.Zones.AddKind(ZoneKind.Gather, 20, 20, 3, 3, ZoneScope.Type, ResourceType.Clay);
            var json = new TestJsonSerializer();
            var save = json.FromJson<SaveGame>(json.ToJson(SaveGameMapper.Capture(_sim, "z", new System.DateTime(2026, 12, 20))));
            var loaded = SaveGameMapper.Restore(save, Config, Log);

            Assert.That(loaded.Zones.All.Count, Is.EqualTo(2));
            var grown = loaded.Zones.ZoneAt(6, 6);
            Assert.That(grown.Area, Is.EqualTo(z.Area));
            var gather = loaded.Zones.ZoneAt(21, 21);
            Assert.That(gather.Kind, Is.EqualTo(ZoneKind.Gather));
            Assert.That((ResourceType)gather.resource, Is.EqualTo(ResourceType.Clay));
        }

        // ── The starting zone ────────────────────────────────────────────────

        [Test]
        public void Settling_MarksOutABuildAnythingZone_OfStartZoneSize()
        {
            _sim.Planner.OnSettled(new GridPos(20, 20));
            Assert.That(_sim.Zones.All.Count, Is.EqualTo(1));
            var z = _sim.Zones.All[0];
            Assert.That(z.Kind, Is.EqualTo(ZoneKind.Build));
            Assert.That(z.Scope, Is.EqualTo(ZoneScope.Any));
            int size = _sim.Config.Construction.startZoneSize;
            Assert.That(size, Is.EqualTo(25));
            Assert.That(z.width == size && z.height == size, Is.True);
            Assert.That(z.Contains(20, 20), Is.True);
        }

        [Test]
        public void AFullBuildingZone_IsReported_OnceADay()
        {
            _sim.Zones.Add(0, 0, 3, 3, false, ZoneScope.Any);   // too small for a hut
            _sim.Dump.Add(ResourceType.Wood, 1000f); _sim.Dump.Add(ResourceType.Clay, 1000f); _sim.Dump.Add(ResourceType.Stone, 1000f);
            for (int i = 0; i < 4; i++) _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(1 + i, 1));
            _sim.Planner.OnSettled(new GridPos(1, 1));   // 08:00: no warning yet
            for (int h = 0; h < 30; h++) { _sim.AdvanceMinutes(60); _sim.Planner.Plan(); }   // through the next 06:00
            int n = _sim.EventLog.History.Count(e => e.Contains("no room left in the building zones for a Hut"));
            Assert.That(n, Is.EqualTo(1), "once, at 06:00");
        }

        [Test]
        public void TheStartingZone_StaysOnTheMap_NearAnEdge()
        {
            _sim.Planner.OnSettled(new GridPos(2, 38));
            var z = _sim.Zones.All[0];
            Assert.That(z.x >= 0 && z.y >= 0 && z.x + z.width <= 40 && z.y + z.height <= 40, Is.True);
        }

        // ── Gathering, hunting, fishing ──────────────────────────────────────

        [Test]
        public void GatheringZones_LimitWhereEachResourceIsGathered()
        {
            _sim.Zones.AddKind(ZoneKind.Gather, 0, 0, 5, 5, ZoneScope.Type, ResourceType.Wood);
            Assert.That(_sim.Zones.AllowsGather(ResourceType.Wood, new GridPos(2, 2)), Is.True);
            Assert.That(_sim.Zones.AllowsGather(ResourceType.Wood, new GridPos(9, 9)), Is.False);
            Assert.That(_sim.Zones.AllowsGather(ResourceType.Stone, new GridPos(9, 9)), Is.True, "no zone for stone: anywhere");
        }

        [Test]
        public void HuntingAndFishingZones_AreOnlyAboutGameAndFish()
        {
            _sim.Zones.AddKind(ZoneKind.Gather, 0, 0, 5, 5);    // gather anything here
            _sim.Zones.AddKind(ZoneKind.Hunt, 20, 20, 5, 5);
            Assert.That(_sim.Zones.AllowsGather(ResourceType.Berries, new GridPos(22, 22)), Is.False, "berries: in the gathering zone");
            Assert.That(_sim.Zones.AllowsGather(ResourceType.WildGame, new GridPos(22, 22)), Is.True);
            Assert.That(_sim.Zones.AllowsGather(ResourceType.WildGame, new GridPos(2, 2)), Is.False, "game: in the hunting zone");
            Assert.That(_sim.Zones.AllowsGather(ResourceType.Fish, new GridPos(2, 2)), Is.True, "no fishing zone: anywhere");
        }

        [Test]
        public void Gatherers_WalkToResourcesInsideTheirZoneOnly()
        {
            GridBuilder.AddResource(_sim.Grid, 6, 5, ResourceType.Berries, 50f, 0f);    // nearer, outside
            GridBuilder.AddResource(_sim.Grid, 15, 5, ResourceType.Berries, 50f, 0f);   // inside
            _sim.Zones.AddKind(ZoneKind.Gather, 13, 3, 5, 5);
            var c = _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(5, 5));
            var agent = AgentOf(c);
            Assert.That(agent.TryWalkToResource(ResourceType.Berries, 30, p => BrainTask.Gather(p, ResourceType.Berries, SkillType.Foraging)), Is.True);
            Assert.That(agent.CurrentTask.target, Is.EqualTo(new GridPos(15, 5)));
        }

        // ── No entry ─────────────────────────────────────────────────────────

        [Test]
        public void NoEntryZones_AreWalkedAround()
        {
            _sim.Zones.AddKind(ZoneKind.NoEntry, 10, 0, 3, 39);   // a wall with a gap at the top row
            var path = _sim.Pathfinder.FindPath(new GridPos(5, 5), new GridPos(20, 5));
            Assert.That(path, Is.Not.Null);
            Assert.That(path.Any(p => p.x >= 10 && p.x <= 12 && p.y < 39), Is.False);
            Assert.That(_sim.Pathfinder.FindPath(new GridPos(5, 5), new GridPos(11, 5)), Is.Null, "nobody walks in");
        }

        [Test]
        public void NoChildrenZones_KeepOnlyChildrenOut()
        {
            _sim.Zones.AddKind(ZoneKind.NoChildren, 10, 0, 3, 40);
            Assert.That(_sim.Pathfinder.FindPath(new GridPos(5, 5), new GridPos(20, 5)), Is.Not.Null);
            Assert.That(_sim.Pathfinder.FindPath(new GridPos(5, 5), new GridPos(20, 5), child: true), Is.Null);
        }

        [Test]
        public void SomeoneInsideANoEntryZone_CanWalkOut()
        {
            _sim.Zones.AddKind(ZoneKind.NoEntry, 10, 10, 5, 5);
            Assert.That(_sim.Pathfinder.FindPath(new GridPos(12, 12), new GridPos(20, 20)), Is.Not.Null);
        }

        [Test]
        public void NothingIsBuilt_InNoEntryOrGraveyardZones()
        {
            _sim.Zones.AddKind(ZoneKind.NoEntry, 0, 0, 5, 5);
            _sim.Zones.AddKind(ZoneKind.Graveyard, 10, 10, 5, 5);
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 1, 1, 2, 3), Is.False);
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 11, 11, 2, 3), Is.False);
            Assert.That(_sim.Zones.Allows(BuildingType.Road, 11, 11, 1, 1), Is.False);
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 20, 20, 2, 3), Is.True);
        }

        // ── Graveyard ────────────────────────────────────────────────────────

        [Test]
        public void TheDead_AreBuriedInTheGraveyardZone()
        {
            _sim.Planner.OnSettled(new GridPos(20, 20));
            _sim.Zones.AddKind(ZoneKind.Graveyard, 30, 30, 4, 4);
            var c = _sim.Tribe.Spawn(Sheet().Age(70).Build(), new GridPos(20, 22));
            c.Sheet.CurrentHP = 0;
            _sim.Tribe.OnHour();
            var g = _sim.Burials.GraveOf(c.Id);
            Assert.That(g, Is.Not.Null);
            Assert.That(g.tile.x >= 30 && g.tile.x < 34 && g.tile.y >= 30 && g.tile.y < 34, Is.True, "grave at " + g.tile);
        }

        // ── Water ────────────────────────────────────────────────────────────

        BuildingData Hut(GridPos at, params Character[] tenants)
        {
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, at, skipResourceCheck: true);
            _sim.Construction.Complete(hut);
            foreach (var t in tenants) hut.occupantIds.Add(t.Id);
            return hut;
        }

        [Test]
        public void AtHome_PeopleUse10LitresADay_FromTheHomesWater()
        {
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10));
            var hut = Hut(new GridPos(10, 10), c);
            hut.waterL = 200f;
            c.Sheet.FlaskL = 4f;
            for (int h = 0; h < 24; h++) _sim.Water.OnHour();
            Assert.That(hut.waterL, Is.EqualTo(190f).Within(0.01f));
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(4f).Within(0.01f), "the flask isn't touched at home");
            Assert.That(c.Sheet.Thirst, Is.EqualTo(0f));
        }

        [Test]
        public void Outside_PeopleDrink2LitresADay_FromTheirFlask()
        {
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(20, 20));
            c.Sheet.FlaskL = 4f;
            for (int h = 0; h < 24; h++) _sim.Water.OnHour();
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(2f).Within(0.01f));
            Assert.That(c.Sheet.Thirst, Is.EqualTo(0f));
        }

        [Test]
        public void HutsHold200Litres_AndFlasks4()
        {
            Assert.That(_sim.Construction.Catalog.Get(BuildingType.Hut).waterCapacityL, Is.EqualTo(200f));
            Assert.That(W.flaskLitres, Is.EqualTo(4f));
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10));
            var hut = Hut(new GridPos(10, 10), c);
            Assert.That(_sim.Water.Pour(hut, 500f), Is.EqualTo(200f), "the rest is spilled");
        }

        [Test]
        public void Babies_NeedNoWater()
        {
            var baby = _sim.Tribe.Spawn(Sheet().Age(0.3f).Build(), new GridPos(20, 20));
            baby.Sheet.FlaskL = 0f;
            for (int h = 0; h < 72; h++) _sim.Water.OnHour();
            Assert.That(baby.Sheet.Thirst, Is.EqualTo(0f));
            Assert.That(_sim.Water.Drinks(baby.Sheet), Is.False);
        }

        [Test]
        public void WithoutWater_ThirstRises_ThenHurts_FasterThanHunger()
        {
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(20, 20));
            c.Sheet.FlaskL = 0f;
            int hp = c.Sheet.CurrentHP;
            int hours = 0;
            while (c.Sheet.Thirst < 100f && hours < 200) { _sim.Water.OnHour(); hours++; }
            Assert.That(hours, Is.EqualTo((int)System.Math.Ceiling(100f / W.thirstPerHourDry)).Within(1));
            Assert.That(c.Sheet.CurrentHP, Is.EqualTo(hp - W.dehydrationPerHour), "the hour it reached 100");
            Assert.That(W.dehydrationPerHour, Is.GreaterThan(c.Sheet.Species.damage.starvationPerHour));
        }

        [Test]
        public void StandingAtTheRiver_PeopleDrinkAndFillUp()
        {
            for (int x = 0; x < 3; x++) _sim.Grid.GetTile(x, 0).SetType(TileType.ShallowWater, _sim.Config.GetTile(TileType.ShallowWater));   // a stream
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(1, 1));
            c.Sheet.FlaskL = 0f; c.Sheet.Thirst = 50f;
            _sim.Water.OnHour();
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(4f));
            Assert.That(c.Sheet.Thirst, Is.LessThan(50f));
        }

        [Test]
        public void ThirstyPeople_WalkToTheNearestWell()
        {
            var well = _sim.Construction.PlaceBuilding(BuildingType.Well, new GridPos(15, 10), skipResourceCheck: true);
            _sim.Construction.Complete(well);
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 10));
            c.Sheet.FlaskL = 0.2f;
            var water = new WaterBehaviour(AgentOf(c));
            Assert.That(water.TryStart(), Is.True);
            Assert.That(AgentOf(c).CurrentTask.kind, Is.EqualTo(TaskKind.DrawWater));
            Assert.That(AgentOf(c).CurrentTask.target, Is.EqualTo(new GridPos(15, 10)));
            c.Body.PlaceAt(15.5f, 10.5f);
            water.CompleteDraw(AgentOf(c).CurrentTask);
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(4f));
        }

        [Test]
        public void ADrawWaterWalk_ThatEndsWithoutWater_IsNotRepeatedThere()
        {
            // The standing spot can lie off the bank (someone else stands on
            // the shore): too far to reach, the place is avoided, not retried
            // hour after hour.
            for (int x = 0; x < 3; x++) _sim.Grid.GetTile(x, 0).SetType(TileType.ShallowWater, _sim.Config.GetTile(TileType.ShallowWater));
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10));
            c.Sheet.FlaskL = 0f; c.Sheet.Thirst = 40f;
            var agent = AgentOf(c);
            var water = new WaterBehaviour(agent);
            Assert.That(water.TryStart(), Is.True);
            var task = agent.CurrentTask;
            var shore = task.target;
            Assert.That(_sim.Water.IsSource(shore), Is.True);
            task.target = new GridPos(10, 10);      // as if the spot had been moved far off
            agent.ClearTask();
            water.CompleteDraw(task);
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(0f), "no water there");
            Assert.That(agent.IsReachable(_sim.Grid.GetTile(shore)), Is.False, "the shore tile is avoided for a while");
        }

        [Test]
        public void WaterCanBeDrawn_UpToTwoTilesFromTheBank()
        {
            _sim.Grid.GetTile(5, 5).SetType(TileType.ShallowWater, _sim.Config.GetTile(TileType.ShallowWater));
            Assert.That(_sim.Water.IsSource(new GridPos(7, 7)), Is.True);
            Assert.That(_sim.Water.IsSource(new GridPos(8, 5)), Is.False);
        }

        [Test]
        public void WhenThereIsNoWaterNear_ThirstyPeopleLookFurther()
        {
            var big = Sim().Size(120, 20).AtHour(8).Build();
            big.Grid.GetTile(110, 10).SetType(TileType.ShallowWater, big.Config.GetTile(TileType.ShallowWater));
            var c = big.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 10));
            c.Sheet.FlaskL = 0f; c.Sheet.Thirst = 50f;
            var agent = AgentOf(c);
            Assert.That(new WaterBehaviour(agent).TryStart(), Is.True, "100 tiles away, beyond searchRadius");
            Assert.That(agent.CurrentTask.kind, Is.EqualTo(TaskKind.DrawWater));
        }

        [Test]
        public void ADryHome_AsksItsTenantsToCarryWater()
        {
            var well = _sim.Construction.PlaceBuilding(BuildingType.Well, new GridPos(25, 10), skipResourceCheck: true);
            _sim.Construction.Complete(well);
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10));
            var hut = Hut(new GridPos(10, 10), c);
            _sim.BuildingTasks.Refresh();
            var task = _sim.Tasks.All.FirstOrDefault(t => t.kind == GameTaskKind.CarryWater && t.targetBuildingId == hut.id);
            Assert.That(task, Is.Not.Null);
            Assert.That(task.requiredHomeId, Is.EqualTo(hut.id));
            hut.waterL = 197f;
            Assert.That(_sim.BuildingTasks.StillNeeded(task), Is.False, "nearly full");
        }

        [Test]
        public void TheWell_IsPlannedRightAfterTheCampFire()
        {
            for (int i = 0; i < 6; i++) _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(18 + i, 18));
            _sim.Dump.Add(ResourceType.Stone, 20f);
            _sim.Dump.Add(ResourceType.Wood, 20f);
            _sim.Planner.OnSettled(new GridPos(20, 20));
            Assert.That(_sim.Grid.Buildings.Any(b => b.buildingType == BuildingType.Well), Is.True);
            var cfg = _sim.Config.Construction;
            Assert.That(cfg.parsedSettlementSites[0], Is.EqualTo(BuildingType.Well));
        }

        [Test]
        public void WaterSurvivesASave()
        {
            var c = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10));
            var hut = Hut(new GridPos(10, 10), c);
            hut.waterL = 123f; c.Sheet.FlaskL = 1.5f; c.Sheet.Thirst = 42f;
            AgentOf(c).BucketL = 20f;
            var json = new TestJsonSerializer();
            var save = json.FromJson<SaveGame>(json.ToJson(SaveGameMapper.Capture(_sim, "w", new System.DateTime(2026, 12, 20))));
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            var lc = loaded.Tribe.FindMember(c.Id);
            Assert.That(loaded.Grid.GetBuilding(hut.id).waterL, Is.EqualTo(123f).Within(0.01f));
            Assert.That(lc.Sheet.FlaskL, Is.EqualTo(1.5f).Within(0.01f));
            Assert.That(lc.Sheet.Thirst, Is.EqualTo(42f).Within(0.01f));
            Assert.That(AgentOf(lc).BucketL, Is.EqualTo(20f).Within(0.01f));
        }

        BrainAgent AgentOf(Character c)
        {
            var f = typeof(Brain).GetField("_agent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (BrainAgent)f.GetValue(c.Brain);
        }
    }
}
