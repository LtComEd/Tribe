using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class FarmingTests : CoreTestBase
    {
        FarmingConfig F { get { return Config.Individuals.farming; } }

        SimulationContext InMonth(int month, int size = 30)
        {
            var sim = Sim().Size(size, size).Calendar(new GameCalendar(0, 1, month, 900)).Build();
            for (int x = 0; x < size; x++) for (int y = 0; y < size; y++) sim.Grid.GetTile(x, y).fertility = 0.9f;
            return sim;
        }

        [Test]
        public void OnlyGatherersAboveAverageInSkillAndWits_Farm()
        {
            var adults = new List<CharacterSheet>
            {
                Sheet().Age(30).Job(JobType.Gatherer).Skill(SkillType.Foraging, 40).Stats(intel: 15).Build(),
                Sheet().Age(30).Job(JobType.Gatherer).Skill(SkillType.Foraging, 40).Stats(intel: 8).Build(),
                Sheet().Age(30).Job(JobType.Gatherer).Skill(SkillType.Foraging, 5).Stats(intel: 15).Build(),
                Sheet().Age(30).Job(JobType.Woodcutter).Skill(SkillType.Foraging, 40).Stats(intel: 15).Build(),
                Sheet().Age(30).Skill(SkillType.Foraging, 5).Stats(intel: 8).Build(),
            };
            Assert.That(FarmingRules.IsFarmer(adults[0], adults), Is.True);
            Assert.That(FarmingRules.IsFarmer(adults[1], adults), Is.False, "not clever enough");
            Assert.That(FarmingRules.IsFarmer(adults[2], adults), Is.False, "not skilled enough");
            Assert.That(FarmingRules.IsFarmer(adults[3], adults), Is.False, "not a gatherer");
        }

        [Test]
        public void Sowing_InMarchAprilAugustAndSeptember_NeverInWinter()
        {
            Assert.That(FarmingRules.CanSow(3, F), Is.True,  "spring: harvest in June");
            Assert.That(FarmingRules.CanSow(4, F), Is.True,  "spring: harvest in July");
            Assert.That(FarmingRules.CanSow(8, F), Is.True,  "late summer: harvest in November");
            Assert.That(FarmingRules.CanSow(9, F), Is.True,  "late, at the frost's risk");
            Assert.That(FarmingRules.CanSow(6, F), Is.False, "not straight after the June harvest");
            Assert.That(FarmingRules.CanSow(10, F), Is.False);
            Assert.That(FarmingRules.CanSow(1, F), Is.False);
            Assert.That(FarmingRules.GrowsIn(12), Is.False);
            Assert.That(FarmingRules.GrowsIn(6), Is.True);
        }

        [Test]
        public void AFieldFeeds5_TwoHarvestsAYear()
        {
            var sim = InMonth(3);
            sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(1, 1));
            float perDay = sim.Farms.WheatPerPersonDay();
            // Eaten by the played day: two harvests feed the field's people for a year of played days.
            Assert.That(F.wheatPerHarvest * 2, Is.EqualTo(F.peoplePerField * perDay * GameCalendar.PlayedDaysPerYear).Within(1f));
            Assert.That(FarmingRules.FieldsFor(25, F), Is.EqualTo(5));
            Assert.That(FarmingRules.FieldsFor(26, F), Is.EqualTo(6));
        }

        [Test]
        public void ASownField_GrowsThreeMonths_ThenRipensWithWheat()
        {
            var sim = InMonth(3);
            var farmer = sim.Tribe.Spawn(Sheet().Age(30).Job(JobType.Gatherer).Build(), new GridPos(1, 1), withBrain: false);
            var field = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(5, 5), skipResourceCheck: true);
            Assert.That(field.width * field.height, Is.EqualTo(9));
            var bag = new Cargo();
            bag.Add(ResourceType.Seed, F.seedPerField);
            Assert.That(sim.Farms.Sow(field, farmer.Sheet, bag), Is.True);
            Assert.That(field.isConstructed, Is.True);
            Assert.That(bag.Get(ResourceType.Seed), Is.EqualTo(0f));

            // growDays are calendar days: it grows by the days the date moves on,
            // and ripens on the first played day 90 calendar days after sowing (1 March → 30 May).
            int playedDays = 0;
            while (field.cropState == CropState.Growing && playedDays < 400) { sim.AdvanceHours(24); playedDays++; }
            Assert.That(field.cropState, Is.EqualTo(CropState.Ripe));
            Assert.That(field.cropDays, Is.InRange((float)F.growDays, F.growDays + 3f));
            Assert.That(sim.Calendar.DayOfYear, Is.InRange(59 + F.growDays, 59 + F.growDays + 3), sim.Calendar.GetDateString());
            Assert.That(playedDays, Is.EqualTo((int)System.Math.Ceiling(GameCalendar.CalendarDaysToPlayed(F.growDays))).Within(1));
            Assert.That(sim.Farms.WheatLeft(field), Is.EqualTo(F.wheatPerHarvest).Within(0.5f));
        }

        [Test]
        public void Frost_HalvesTheHarvestOfAFieldStillGrowing()
        {
            var sim = InMonth(11);
            var field = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(5, 5), skipResourceCheck: true);
            field.isConstructed = true;
            field.cropState = CropState.Growing;
            field.cropDays = F.growDays - 45f;           // November adds 30 calendar days: ripens only after the winter
            sim.AdvanceHours(24 * 12);                   // all of November's played days: into 1 December
            Assert.That(field.frostBitten, Is.True, "the frost came");
            Assert.That(field.cropState, Is.EqualTo(CropState.Growing));
            while (field.cropState == CropState.Growing) sim.AdvanceHours(24);   // rests in winter, ripens in March
            Assert.That(sim.Calendar.Month, Is.EqualTo(3));
            Assert.That(sim.Farms.WheatLeft(field), Is.EqualTo(F.wheatPerHarvest * (1f - F.frostLoss)).Within(0.5f));
            Assert.That(field.frostBitten, Is.False, "cleared once ripe");
        }

        [Test]
        public void Frost_HalvesRipeWheatLeftOnTheField_AndSparesFieldsHarvestedBefore()
        {
            var sim = InMonth(11);
            var ripe = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(2, 2), skipResourceCheck: true);
            ripe.isConstructed = true;
            ripe.cropState = CropState.Growing;
            ripe.cropDays = F.growDays - 1f;             // ripens in November, before the frost
            var early = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(10, 10), skipResourceCheck: true);
            early.isConstructed = true;                  // fallow at the frost: nothing to lose
            sim.AdvanceHours(24 * 2);
            Assert.That(sim.Farms.WheatLeft(ripe), Is.EqualTo(F.wheatPerHarvest).Within(0.5f), "ripe in November");
            sim.AdvanceHours(24 * 10);                   // into 1 December
            Assert.That(sim.Calendar.Month, Is.EqualTo(12));
            Assert.That(sim.Farms.WheatLeft(ripe), Is.EqualTo(F.wheatPerHarvest * (1f - F.frostLoss)).Within(0.5f));
            Assert.That(early.frostBitten, Is.False);
            sim.AdvanceHours(24 * 5);
            Assert.That(sim.Farms.WheatLeft(ripe), Is.EqualTo(F.wheatPerHarvest * (1f - F.frostLoss)).Within(0.5f), "only once");
        }

        [Test]
        public void WheatDoesntGrowInWinter()
        {
            var sim = InMonth(12);
            var field = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(5, 5), skipResourceCheck: true);
            field.isConstructed = true;
            field.cropState = CropState.Growing;
            field.cropDays = 10f;
            sim.AdvanceHours(24 * 20);
            Assert.That(field.cropDays, Is.EqualTo(10f));
        }

        [Test]
        public void Sowing_UsesTheCarriedSeedFirst_ThenWheat_AndNotWithoutEnough()
        {
            var sim = InMonth(3);
            var who = Sheet().Age(30).Build();
            var a = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(2, 2), skipResourceCheck: true);
            var b = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(10, 10), skipResourceCheck: true);
            var bag = new Cargo();
            bag.Add(ResourceType.Seed, 20f);
            bag.Add(ResourceType.Wheat, F.seedPerField);
            Assert.That(sim.Farms.Sow(a, who, bag), Is.True);
            Assert.That(bag.Get(ResourceType.Seed), Is.EqualTo(0f));
            Assert.That(bag.Get(ResourceType.Wheat), Is.EqualTo(20f));
            Assert.That(sim.Farms.Sow(b, who, bag), Is.False, "20 isn't enough");
            Assert.That(b.seedSown, Is.EqualTo(20f), "but it waits on the field");
            Assert.That(bag.Get(ResourceType.Wheat), Is.EqualTo(0f));
        }

        [Test]
        public void AField_IsSownOverSeveralTrips_WhenTheSeedIsMoreThanOneLoad()
        {
            // 60 wheat weighs 30 kg (and fills 48 l): more than anyone carries comfortably.
            var sim = InMonth(8);
            var who = Sheet().Age(30).Build();
            var field = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(2, 2), skipResourceCheck: true);
            var bag = new Cargo();
            bag.Add(ResourceType.Wheat, 25f);
            Assert.That(sim.Farms.Sow(field, who, bag), Is.False);
            Assert.That(sim.Farms.SeedNeeded(field), Is.EqualTo(F.seedPerField - 25f).Within(0.01f));
            bag.Add(ResourceType.Wheat, 25f);
            Assert.That(sim.Farms.Sow(field, who, bag), Is.False);
            bag.Add(ResourceType.Wheat, 25f);
            Assert.That(sim.Farms.Sow(field, who, bag), Is.True);
            Assert.That(field.cropState, Is.EqualTo(CropState.Growing));
            Assert.That(bag.Get(ResourceType.Wheat), Is.EqualTo(75f - F.seedPerField).Within(0.01f), "only what was needed");
            Assert.That(field.seedSown, Is.EqualTo(0f));
        }

        [Test]
        public void AFieldTile_ShowsBare_Seeds_ThenThreeStagesOfGrowth()
        {
            var sim = InMonth(3);
            var field = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(2, 2), skipResourceCheck: true);
            var tile = sim.Grid.GetTile(3, 3);
            float g = F.growDays;
            Assert.That(BuildingLook.FieldStageAt(field, tile, g), Is.EqualTo(FieldStage.Bare), "laid out, not sown");
            field.cropState = CropState.Growing;
            field.cropDays = 0f;      Assert.That(BuildingLook.FieldStageAt(field, tile, g), Is.EqualTo(FieldStage.Seeded));
            field.cropDays = g * 0.3f; Assert.That(BuildingLook.FieldStageAt(field, tile, g), Is.EqualTo(FieldStage.Sprouts));
            field.cropDays = g * 0.8f; Assert.That(BuildingLook.FieldStageAt(field, tile, g), Is.EqualTo(FieldStage.Growing));
            field.cropState = CropState.Ripe;
            tile.resources.Add(new ResourceNode(ResourceType.Wheat, 100f, 0f));
            Assert.That(BuildingLook.FieldStageAt(field, tile, g), Is.EqualTo(FieldStage.Ripe));
            Assert.That(BuildingLook.FieldStageAt(field, sim.Grid.GetTile(2, 2), g), Is.EqualTo(FieldStage.Bare), "a tile already harvested");
        }

        [Test]
        public void TheSettlersFarmer_MayTakeTheSowingTask()
        {
            var sim = InMonth(3);
            var farmer = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 5));
            farmer.Sheet.currentJob = JobType.Farmer;
            var field = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(10, 10), skipResourceCheck: true);
            field.awaitingMaterials = false;
            sim.BuildingTasks.Refresh();
            GameTask sow = null;
            foreach (var t in sim.Tasks.All) if (t.kind == GameTaskKind.Sow) sow = t;
            Assert.That(sow, Is.Not.Null);
            Assert.That(sim.Tasks.CanDo(sow, farmer.Sheet), Is.True, "the Farmer job sows (it used to need the Gatherer job)");
        }

        [Test]
        public void HarvestedBare_AFieldWaitsToBeSownAgain()
        {
            var sim = InMonth(6);
            var field = sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(5, 5), skipResourceCheck: true);
            field.isConstructed = true;
            field.cropState = CropState.Growing;
            field.cropDays = F.growDays - 1;
            sim.AdvanceHours(24);
            foreach (var p in field.Footprint)
                foreach (var r in sim.Grid.GetTile(p).resources) r.Harvest(r.quantity);
            sim.AdvanceHours(24);
            Assert.That(field.cropState, Is.EqualTo(CropState.None));
            Assert.That(sim.Farms.NeedsSowing(field), Is.True);
        }

        [Test]
        public void FieldsOnlyOnFertileGrass()
        {
            var sim = InMonth(4);
            sim.Grid.GetTile(6, 6).fertility = 0f;
            Assert.That(sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(5, 5), skipResourceCheck: true), Is.Null);
            Assert.That(sim.Construction.PlaceBuilding(BuildingType.FarmPlot, new GridPos(10, 10), skipResourceCheck: true), Is.Not.Null);
        }

        [Test]
        public void ThePlanner_LaysOutFieldsAndAGrainStore_OnceSomeoneCanFarm()
        {
            var sim = InMonth(4, 70);
            sim.Dump.Add(ResourceType.Wood, 2000f);
            sim.Dump.Add(ResourceType.Clay, 500f);
            sim.Dump.Add(ResourceType.Stone, 500f);
            sim.Tribe.Settle(new GridPos(35, 35), 10);
            var farmer = sim.Tribe.Members[0];
            farmer.Sheet.currentJob = JobType.Gatherer;
            farmer.Sheet.Skills[SkillType.Foraging] = 99f;
            farmer.Sheet.Intelligence = 18;
            sim.Planner.Plan();
            int fields = 0, stores = 0;
            foreach (var b in sim.Grid.Buildings)
            {
                if (b.buildingType == BuildingType.FarmPlot) fields++;
                if (b.buildingType == BuildingType.GrainStore) stores++;
            }
            Assert.That(fields, Is.EqualTo(2), "10 settlers, 5 per field");
            Assert.That(stores, Is.EqualTo(1));
        }

        [Test]
        public void WheatIsBakedIntoBread_AtHome()
        {
            var sim = InMonth(4);
            var hut = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true);
            hut.isConstructed = true;
            var cook = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(4, 4), withBrain: false);
            hut.occupantIds.Add(cook.Id);
            hut.AddStored(ResourceType.Wheat, 10f);
            hut.AddStored(ResourceType.Wood, 10f);
            sim.Housing.Cook(hut);
            Assert.That(hut.GetStored(ResourceType.Bread), Is.GreaterThan(0f));
            Assert.That(hut.GetStored(ResourceType.Wheat), Is.LessThan(10f));
        }
    }
}
