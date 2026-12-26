using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="ZoneMap"/>, <see cref="DemolitionSystem"/> and
    /// <see cref="RoadSystem"/>: where the player lets the tribe build, moving
    /// out of forbidden zones, and roads.
    /// </summary>
    [TestFixture]
    public class ZoneAndRoadTests : CoreTestBase
    {
        SimulationContext _sim;
        static readonly GridPos Arrival = new GridPos(20, 20);
        static readonly GridPos Far     = new GridPos(32, 32);   // a camp well away from (5,5)

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(40, 40).AtHour(8).Build();
        }

        void People(int n)
        {
            for (int i = 0; i < n; i++) _sim.Tribe.Spawn(Sheet().Age(25).Build(), new GridPos(2 + i % 10, 2 + i / 10));
        }

        void Rich()
        {
            foreach (var r in new[] { ResourceType.Wood, ResourceType.Clay, ResourceType.Stone })
                _sim.Dump.Add(r, 5000f);
        }

        List<BuildingData> Of(BuildingType type)
        {
            var list = new List<BuildingData>();
            foreach (var b in _sim.Grid.Buildings) if (b.buildingType == type) list.Add(b);
            return list;
        }

        static bool Inside(BuildingData b, int x, int y, int w, int h, BuildingDefinition def)
        {
            return b.position.x >= x && b.position.y >= y
                && b.position.x + def.width <= x + w && b.position.y + def.height <= y + h;
        }

        BuildingDefinition Def(BuildingType t) { return _sim.Construction.Catalog.Get(t); }

        // ── Zone rules ───────────────────────────────────────────────────────

        [Test]
        public void WithoutZones_EverythingIsAllowed()
        {
            Assert.That(_sim.Zones.HasAllowFor(BuildingType.Hut), Is.False);
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 3, 3, 2, 3), Is.True);
        }

        [Test]
        public void AForbidZone_WinsOverAnAllowZone()
        {
            _sim.Zones.Add(0, 0, 10, 10, false, ZoneScope.Any);
            _sim.Zones.Add(4, 4, 2, 2, true, ZoneScope.Any);
            Assert.That(_sim.Zones.Allows(BuildingType.Butchery, 0, 0, 2, 2), Is.True);
            Assert.That(_sim.Zones.Allows(BuildingType.Butchery, 3, 3, 2, 2), Is.False, "one tile reaches into the forbidden zone");
        }

        [Test]
        public void HousingZones_HoldHuts_ButLeaveOtherTypesFree()
        {
            _sim.Zones.Add(0, 0, 6, 6, false, ZoneScope.Category, BuildingCategory.Housing);
            Assert.That(_sim.Zones.HasAllowFor(BuildingType.Hut), Is.True);
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 1, 1, 2, 3), Is.True);
            Assert.That(_sim.Zones.Allows(BuildingType.Hut, 20, 20, 2, 3), Is.False, "huts must now go into a housing zone");
            Assert.That(_sim.Zones.HasAllowFor(BuildingType.Butchery), Is.False);
            Assert.That(_sim.Zones.Allows(BuildingType.Butchery, 20, 20, 2, 2), Is.True);
        }

        [Test]
        public void ASpecificZone_MatchesOnlyItsType()
        {
            _sim.Zones.Add(0, 0, 6, 6, false, ZoneScope.Type, BuildingCategory.Other, BuildingType.Butchery);
            Assert.That(_sim.Zones.HasAllowFor(BuildingType.Butchery), Is.True);
            Assert.That(_sim.Zones.HasAllowFor(BuildingType.Forge), Is.False);
        }

        [Test]
        public void Erasing_RemovesEveryZoneItTouches()
        {
            _sim.Zones.Add(0, 0, 4, 4, false, ZoneScope.Any);
            _sim.Zones.Add(10, 10, 4, 4, true, ZoneScope.Any);
            Assert.That(_sim.Zones.EraseOverlapping(3, 3, 1, 1), Is.EqualTo(1));
            Assert.That(_sim.Zones.All.Count, Is.EqualTo(1));
        }

        [Test]
        public void ThePlanner_BuildsHutsInsideTheHousingZone()
        {
            People(10); Rich();
            _sim.Zones.Add(2, 2, 10, 8, false, ZoneScope.Category, BuildingCategory.Housing);
            _sim.Planner.OnSettled(Arrival);
            var huts = Of(BuildingType.Hut);
            Assert.That(huts.Count, Is.GreaterThan(0));
            foreach (var h in huts) Assert.That(Inside(h, 2, 2, 10, 8, Def(BuildingType.Hut)), Is.True, "hut at " + h.position);
        }

        [Test]
        public void ThePlanner_BuildsNothingInAForbiddenZone()
        {
            People(10); Rich();
            _sim.Zones.Add(10, 10, 21, 21, true, ZoneScope.Any);   // round the arrival point
            _sim.Planner.OnSettled(Arrival);
            Assert.That(_sim.Grid.Buildings.Count, Is.GreaterThan(0));
            foreach (var b in _sim.Grid.Buildings)
                Assert.That(_sim.Zones.Forbids(b), Is.False, b.buildingType + " at " + b.position);
        }

        // ── Moving out of a forbidden zone ───────────────────────────────────

        [Test]
        public void AForbiddenSite_IsGivenUp_AndItsMaterialsDropped()
        {
            var site = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(5, 5), skipResourceCheck: true);
            site.AddStored(ResourceType.Wood, 6f);
            _sim.Zones.Add(4, 4, 4, 4, true, ZoneScope.Any);
            _sim.Planner.OnSettled(Far);
            Assert.That(_sim.Grid.GetBuilding(site.id), Is.Null);
            Assert.That(_sim.Ground.Amount(ResourceType.Wood), Is.EqualTo(6f).Within(0.01f));
        }

        [Test]
        public void AForbiddenBuilding_GetsAReplacementFirst_ThenIsTornDown_With70PercentBack()
        {
            Rich();
            var old = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(5, 5), skipResourceCheck: true);
            _sim.Construction.Complete(old);
            _sim.Zones.Add(4, 4, 4, 4, true, ZoneScope.Any);
            _sim.Planner.OnSettled(Far);

            Assert.That(old.replacedById, Is.GreaterThanOrEqualTo(0), "a replacement is planned");
            var replacement = _sim.Grid.GetBuilding(old.replacedById);
            Assert.That(replacement.buildingType, Is.EqualTo(BuildingType.Butchery));
            Assert.That(replacement.replacesId, Is.EqualTo(old.id));
            Assert.That(_sim.Zones.Forbids(replacement), Is.False);
            Assert.That(old.demolish, Is.False, "the old one works until the new one stands");

            _sim.Construction.Complete(replacement);
            Assert.That(old.demolish, Is.True);
            Assert.That(_sim.Demolition.AnyPending, Is.True);

            var worker = Sheet().Age(30).Build();
            _sim.Demolition.Progress(old, worker, 1000f);
            Assert.That(_sim.Grid.GetBuilding(old.id), Is.Null, "torn down");
            foreach (var cost in Def(BuildingType.Butchery).buildCost)
            {
                float expected = (float)System.Math.Floor(cost.Value * 0.7f);
                Assert.That(_sim.Ground.Amount(cost.Key), Is.EqualTo(expected).Within(0.01f), cost.Key.ToString());
            }
        }

        [Test]
        public void TearingDown_IsPostedForTheCarpenter()
        {
            Rich();
            var old = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(5, 5), skipResourceCheck: true);
            _sim.Construction.Complete(old);
            _sim.Zones.Add(4, 4, 4, 4, true, ZoneScope.Any);
            _sim.Planner.OnSettled(Far);
            _sim.Construction.Complete(_sim.Grid.GetBuilding(old.replacedById));
            _sim.BuildingTasks.Refresh();
            bool posted = false;
            foreach (var t in _sim.Tasks.All)
                if (t.kind == GameTaskKind.Demolish && t.targetBuildingId == old.id) posted = t.hasRequiredJob && t.requiredJob == JobType.Carpenter;
            Assert.That(posted, Is.True);
        }

        [Test]
        public void ErasingTheZone_BeforeTheReplacementStands_KeepsTheOldBuilding()
        {
            Rich();
            var old = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(5, 5), skipResourceCheck: true);
            _sim.Construction.Complete(old);
            _sim.Zones.Add(4, 4, 4, 4, true, ZoneScope.Any);
            _sim.Planner.OnSettled(Far);
            var replacement = _sim.Grid.GetBuilding(old.replacedById);
            _sim.Zones.Clear();
            _sim.Construction.Complete(replacement);
            Assert.That(old.demolish, Is.False, "no longer forbidden: it stays");
        }

        // ── Roads ────────────────────────────────────────────────────────────

        [Test]
        public void ARoad_CostsStoneAndABitOfWood()
        {
            var def = Def(BuildingType.Road);
            float stone = 0f, wood = 0f;
            foreach (var c in def.buildCost)
            {
                if (c.Key == ResourceType.Stone) stone += c.Value;
                if (c.Key == ResourceType.Wood)  wood  += c.Value;
            }
            Assert.That(stone, Is.GreaterThan(wood));
            Assert.That(wood, Is.GreaterThan(0f));
        }

        [Test]
        public void PlannedRoad_IsBuiltLikeASite_ThenBecomesRoad()
        {
            Assert.That(_sim.Roads.Plan(3, 3, 3, 1), Is.EqualTo(3));
            Assert.That(_sim.Roads.Planned, Is.EqualTo(3));
            var site = _sim.Grid.GetBuildingAt(new GridPos(4, 3));
            Assert.That(site.buildingType, Is.EqualTo(BuildingType.Road));
            _sim.Construction.Complete(site);
            Assert.That(_sim.Grid.GetBuildingAt(new GridPos(4, 3)), Is.Null, "the site is gone");
            Assert.That(_sim.Grid.GetTile(new GridPos(4, 3)).road, Is.True);
            Assert.That(_sim.Roads.Planned, Is.EqualTo(2));
        }

        [Test]
        public void NothingIsBuiltOnARoad_AndRemovingItFreesTheTile()
        {
            _sim.Roads.SetRoad(_sim.Grid.GetTile(new GridPos(6, 6)), true);
            Assert.That(_sim.Grid.CanPlace(new GridPos(6, 6), 1, 1), Is.False);
            Assert.That(_sim.Roads.Remove(6, 6, 1, 1), Is.EqualTo(1));
            Assert.That(_sim.Grid.CanPlace(new GridPos(6, 6), 1, 1), Is.True);
        }

        [Test]
        public void Roads_Are30PercentFaster()
        {
            var at = new GridPos(8, 8);
            Assert.That(_sim.Pathfinder.SpeedFactorAt(at), Is.EqualTo(1f));
            _sim.Roads.SetRoad(_sim.Grid.GetTile(at), true);
            Assert.That(_sim.Pathfinder.SpeedFactorAt(at), Is.EqualTo(1.3f).Within(0.001f));
        }

        [Test]
        public void ThePathfinder_PrefersARoad_ForALittleDetour()
        {
            // A road one row above the straight line from (2,10) to (30,10).
            for (int x = 2; x <= 30; x++) _sim.Roads.SetRoad(_sim.Grid.GetTile(new GridPos(x, 11)), true);
            var path = _sim.Pathfinder.FindPath(new GridPos(2, 10), new GridPos(30, 10));
            int onRoad = 0;
            foreach (var p in path) if (_sim.Grid.GetTile(p).road) onRoad++;
            Assert.That(onRoad, Is.GreaterThan(path.Count / 2));
        }

        [Test]
        public void ZonesAndRoads_SurviveASave()
        {
            _sim.Zones.Add(1, 2, 3, 4, true, ZoneScope.Category, BuildingCategory.Storage);
            _sim.Roads.SetRoad(_sim.Grid.GetTile(new GridPos(5, 5)), true);
            var old = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(10, 10), skipResourceCheck: true);
            _sim.Construction.Complete(old);
            old.demolish = true; old.demolishProgress = 0.25f; old.replacedById = 7;

            var json   = new TestJsonSerializer();
            var save   = json.FromJson<SaveGame>(json.ToJson(SaveGameMapper.Capture(_sim, "zones", new System.DateTime(2026, 12, 20))));
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            Assert.That(loaded.Zones.All.Count, Is.EqualTo(1));
            var z = loaded.Zones.All[0];
            Assert.That(z.forbid, Is.True);
            Assert.That((BuildingCategory)z.category, Is.EqualTo(BuildingCategory.Storage));
            Assert.That(loaded.Grid.GetTile(new GridPos(5, 5)).road, Is.True);
            Assert.That(loaded.Grid.GetTile(new GridPos(6, 5)).road, Is.False);
            var b = loaded.Grid.GetBuilding(old.id);
            Assert.That(b.demolish, Is.True);
            Assert.That(b.demolishProgress, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(b.replacedById, Is.EqualTo(7));
            Assert.That(b.replacesId, Is.EqualTo(-1));
        }
    }
}
