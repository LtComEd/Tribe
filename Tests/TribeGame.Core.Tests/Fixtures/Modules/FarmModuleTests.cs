using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>FarmSystem alone (FarmEnv): only the fields' days run.</summary>
    [TestFixture]
    public class FarmModuleTests : CoreTestBase
    {
        [Test]
        public void AFieldInSeason_RipensAfterItsGrowingDays_WithAFullHarvest()
        {
            var env = new FarmEnv(Config, month: 5);
            var f = env.Sown(env.Cfg.growDays - 1f);
            env.Days(2);
            Assert.That(f.cropState, Is.EqualTo(CropState.Ripe));
            Assert.That(env.Wheat(f), Is.EqualTo(env.Cfg.wheatPerHarvest).Within(0.5f));
            Assert.That(env.Logged("farm.ripe").Count, Is.EqualTo(1));
        }

        [Test]
        public void NothingGrowsInWinter()
        {
            var env = new FarmEnv(Config, month: 1);
            var f = env.Sown(10f);
            env.Days(5);
            Assert.That(f.cropDays, Is.EqualTo(10f));
            Assert.That(f.cropState, Is.EqualTo(CropState.Growing));
        }

        [Test]
        public void TheFrost_MarksAFieldStillGrowing_AndItRipensWithLess()
        {
            var env = new FarmEnv(Config, month: 11);
            var f = env.Sown(10f);
            while (env.Sim.Calendar.Month != 12) env.Days(1);
            Assert.That(f.frostBitten, Is.True);
            Assert.That(env.Logged("farm.frost").Count, Is.EqualTo(1));

            f.cropDays = env.Cfg.growDays;   // ready to ripen once things grow again
            while (f.cropState == CropState.Growing) env.Days(1);
            Assert.That(env.Wheat(f), Is.EqualTo(env.Cfg.wheatPerHarvest * (1f - env.Cfg.frostLoss)).Within(0.5f));
        }

        [Test]
        public void AHarvestedField_WaitsToBeSownAgain()
        {
            var env = new FarmEnv(Config, month: 5);
            var f = env.Sown(env.Cfg.growDays - 1f);
            env.Days(2);
            foreach (var p in f.Footprint) env.Sim.Grid.GetTile(p).resources.Clear();   // carried off
            env.Days(1);
            Assert.That(f.cropState, Is.Not.EqualTo(CropState.Ripe));
            Assert.That(env.Logged("farm.harvested").Count, Is.EqualTo(1));
        }

        [TestCase(3, true)]  [TestCase(4, true)]  [TestCase(8, true)]  [TestCase(9, true)]
        [TestCase(6, false)] [TestCase(10, false)] [TestCase(1, false)]
        public void SowingTime_IsMarchAprilAugustAndSeptember(int month, bool sow)
        {
            var env = new FarmEnv(Config, month: month);
            Assert.That(env.Sim.Farms.CanSowNow, Is.EqualTo(sow));
        }

        [Test]
        public void ALaidOutField_NeedsSowing_AndAGrowingOneDoesnt()
        {
            var env = new FarmEnv(Config, month: 3);
            Assert.That(env.Sim.Farms.NeedsSowing(env.Field(2, 2)), Is.True);
            Assert.That(env.Sim.Farms.NeedsSowing(env.Sown(5f, 10, 10)), Is.False);
        }
    }

    /// <summary>SpoilageSystem alone (SpoilageEnv): only the daily spoiling runs.</summary>
    [TestFixture]
    public class SpoilageModuleTests : CoreTestBase
    {
        int PlayedShelfLife(SpoilageEnv env, ResourceType type)
        {
            return GameCalendar.CalendarDaysToWholePlayed(env.ShelfLife(type));
        }

        [Test]
        public void FoodByTheCampFire_SpoilsAfterItsShelfLife()
        {
            var env = new SpoilageEnv(Config);
            env.Store(ResourceType.Berries, 20f);
            int days = PlayedShelfLife(env, ResourceType.Berries);
            env.Days(days - 1);
            Assert.That(env.AtCamp(ResourceType.Berries), Is.EqualTo(20f), "still fresh");
            env.Days(2);
            Assert.That(env.AtCamp(ResourceType.Berries), Is.EqualTo(0f));
            Assert.That(env.Logged("food.spoiled").Count, Is.EqualTo(1));
        }

        [Test]
        public void WoodNeverSpoils()
        {
            var env = new SpoilageEnv(Config);
            env.Store(ResourceType.Wood, 50f);
            env.Days(100);
            Assert.That(env.AtCamp(ResourceType.Wood), Is.EqualTo(50f));
        }

        [Test]
        public void TheOldestBatchSpoilsFirst()
        {
            var env = new SpoilageEnv(Config);
            int days = PlayedShelfLife(env, ResourceType.Fish);
            env.Store(ResourceType.Fish, 10f);
            env.Days(1);
            env.Store(ResourceType.Fish, 5f);                 // a day younger
            env.Days(days);
            Assert.That(env.AtCamp(ResourceType.Fish), Is.EqualTo(5f), "only the first catch is gone");
            env.Days(2);
            Assert.That(env.AtCamp(ResourceType.Fish), Is.EqualTo(0f));
        }

        [Test]
        public void FoodInABuilding_Spoils_AndLiesThereUntilCleared()
        {
            var env = new SpoilageEnv(Config);
            var hut = env.Built(BuildingType.Hut, new GridPos(5, 5));
            hut.AddStored(ResourceType.RawMeat, 8f);
            env.Days(PlayedShelfLife(env, ResourceType.RawMeat) + 1);
            Assert.That(hut.GetStored(ResourceType.RawMeat), Is.EqualTo(0f));
            Assert.That(hut.spoiled, Is.EqualTo(8f));
            Assert.That(env.Sim.Spoilage.Clear(hut), Is.EqualTo(8f));
            Assert.That(hut.spoiled, Is.EqualTo(0f));
        }

        [Test]
        public void FoodOnTheGround_RotsAway()
        {
            var env = new SpoilageEnv(Config);
            env.Sim.Ground.Drop(new GridPos(3, 3), ResourceType.Mushrooms, 6f);
            env.Days(PlayedShelfLife(env, ResourceType.Mushrooms) + 1);
            Assert.That(env.Sim.Ground.AmountAt(new GridPos(3, 3), ResourceType.Mushrooms), Is.EqualTo(0f));
        }
    }

    /// <summary>FireSystem alone (FireEnv): only the fires burn.</summary>
    [TestFixture]
    public class FireModuleTests : CoreTestBase
    {
        [Test]
        public void ACampFire_BurnsItsWoodHourByHour()
        {
            var env = new FireEnv(Config);
            var fire = env.CampFire(30f);
            float perHour = env.Def(BuildingType.CampFire).fuelPerHour;
            env.Hours(10);
            Assert.That(fire.GetStored(ResourceType.Wood), Is.EqualTo(30f - 10 * perHour).Within(0.01f));
        }

        [Test]
        public void AFireWithoutWood_GoesOut()
        {
            var env = new FireEnv(Config);
            var fire = env.CampFire(2f);
            Assert.That(FireSystem.IsLit(fire, env.Def(BuildingType.CampFire)), Is.True);
            env.Hours(5);
            Assert.That(fire.GetStored(ResourceType.Wood), Is.EqualTo(0f));
            Assert.That(FireSystem.IsLit(fire, env.Def(BuildingType.CampFire)), Is.False);
        }

        [Test]
        public void AFireAsksForWood_BelowHalfItsCapacity()
        {
            var env = new FireEnv(Config);
            float cap = env.Def(BuildingType.CampFire).fuelCapacity;
            Assert.That(env.Sim.Fires.NeedsWood(env.CampFire(cap * 0.6f)), Is.False);
            var env2 = new FireEnv(Config);
            Assert.That(env2.Sim.Fires.NeedsWood(env2.CampFire(cap * 0.4f)), Is.True);
        }

        [Test]
        public void ASiteDoesntBurn()
        {
            var env = new FireEnv(Config);
            var site = env.Site(BuildingType.CampFire, new GridPos(4, 4));
            site.AddStored(ResourceType.Wood, 10f);
            env.Hours(5);
            Assert.That(site.GetStored(ResourceType.Wood), Is.EqualTo(10f));
        }

        [Test]
        public void Feeding_FillsUpToCapacity_AndKeepsTheRest()
        {
            var env = new FireEnv(Config);
            float cap = env.Def(BuildingType.CampFire).fuelCapacity;
            var fire = env.CampFire(cap - 10f);
            var load = new Cargo();
            load.Add(ResourceType.Wood, 25f);
            Assert.That(env.Sim.Fires.Feed(fire, load), Is.EqualTo(10f).Within(0.01f));
            Assert.That(load.Get(ResourceType.Wood), Is.EqualTo(15f).Within(0.01f));
        }
    }

    /// <summary>WaterSystem alone (WaterEnv): only drinking runs.</summary>
    [TestFixture]
    public class WaterModuleTests : CoreTestBase
    {
        [Test]
        public void OutsideWithAFullFlask_SomeoneSipsAndStaysWell()
        {
            var env = new WaterEnv(Config);
            var c = env.Drinker(new GridPos(10, 10), env.Cfg.flaskLitres, thirst: 0f);
            env.Hours(12);
            Assert.That(c.Sheet.Thirst, Is.EqualTo(0f));
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(env.Cfg.flaskLitres - env.Cfg.outsideLitresPerDay / 2f).Within(0.01f));
        }

        [Test]
        public void WithoutWater_ThirstRises_ThenHurts_AndIsToldOnce()
        {
            var env = new WaterEnv(Config);
            var c = env.Drinker(new GridPos(10, 10), 0f, thirst: 90f);
            int hp = c.Sheet.CurrentHP;
            env.Hours(2);
            Assert.That(c.Sheet.Thirst, Is.EqualTo(90f + 2 * env.Cfg.thirstPerHourDry).Within(0.01f));
            env.Hours(10);
            Assert.That(c.Sheet.Thirst, Is.EqualTo(100f));
            Assert.That(c.Sheet.CurrentHP, Is.LessThan(hp));
            Assert.That(env.Logged("water.parched").Count, Is.EqualTo(1));
        }

        [Test]
        public void ByARiver_SomeoneDrinksAndFillsTheFlask()
        {
            var env = new WaterEnv(Config, new[] { "....w", "....w", "....w" });
            var c = env.Drinker(new GridPos(3, 1), 0f, thirst: 60f);
            env.Hours(1);
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(env.Cfg.flaskLitres));
            Assert.That(c.Sheet.Thirst, Is.EqualTo(60f - env.Cfg.thirstRecoverPerHour).Within(0.01f));
        }

        [Test]
        public void AWell_IsASource()
        {
            var env = new WaterEnv(Config);
            env.Built(BuildingType.Well, new GridPos(10, 10));
            Assert.That(env.Sim.Water.IsSource(new GridPos(11, 10)), Is.True);
            Assert.That(env.Sim.Water.IsSource(new GridPos(16, 16)), Is.False);
        }

        [Test]
        public void TheLittleOnes_DontDrink()
        {
            var env = new WaterEnv(Config);
            var baby = env.Drinker(new GridPos(5, 5), 0f, thirst: 10f, age: 1f);
            env.Hours(10);
            Assert.That(baby.Sheet.Thirst, Is.EqualTo(10f));
        }

        [Test]
        public void AtHome_PeopleDrinkTheHomesWater_NotTheFlask()
        {
            var env = new WaterEnv(Config);
            var hut = env.Built(BuildingType.Hut, new GridPos(5, 5));
            hut.waterL = 100f;
            var c = env.Drinker(new GridPos(5, 5), env.Cfg.flaskLitres);
            env.Sim.Housing.AssignHomes();
            Assert.That(env.Sim.Housing.HomeOf(c.Id), Is.SameAs(hut));
            env.Hours(6);
            Assert.That(hut.waterL, Is.EqualTo(100f - 6 * env.Cfg.homeLitresPerDay / 24f).Within(0.01f));
            Assert.That(c.Sheet.FlaskL, Is.EqualTo(env.Cfg.flaskLitres));
        }
    }

    /// <summary>HousingSystem alone (HousingEnv): homes, heating and home cooking.</summary>
    [TestFixture]
    public class HousingModuleTests : CoreTestBase
    {
        [Test]
        public void TheHomeless_MoveIntoAHut_AtTheNextDay()
        {
            var env = new HousingEnv(Config);
            var a = env.Person(new GridPos(2, 2));
            env.Hut(8, 8);
            env.Days(1);
            Assert.That(env.HomeOf(a), Is.Not.Null);
            Assert.That(env.Logged("home.moved-in").Count, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Partners_LiveTogether()
        {
            var env = new HousingEnv(Config);
            var a = env.Person(new GridPos(2, 2), setup: s => s.Male());
            var b = env.Person(new GridPos(3, 2), setup: s => s.Female());
            a.Sheet.spouseId = b.Id; b.Sheet.spouseId = a.Id;
            env.Hut(8, 8);
            env.Hut(14, 8);
            env.Days(2);
            Assert.That(env.HomeOf(a), Is.Not.Null);
            Assert.That(env.HomeOf(b), Is.SameAs(env.HomeOf(a)));
        }

        [Test]
        public void Children_LiveWithTheirParents()
        {
            var env = new HousingEnv(Config);
            var mum = env.Person(new GridPos(2, 2), setup: s => s.Female());
            env.Hut(8, 8);
            env.Hut(14, 8);
            env.Days(1);
            var child = env.Person(new GridPos(15, 15), 6f);
            child.Sheet.motherId = mum.Id;
            env.Days(1);
            Assert.That(env.HomeOf(child), Is.SameAs(env.HomeOf(mum)));
        }

        [Test]
        public void Families_AreHousedTogether_AndThoseWhoDontFitWaitTogether()
        {
            // 10 couples with a child, 4 huts (4 adults each): handed out in
            // joining order, children used to land in other huts than their
            // parents and stay there.
            var env = new HousingEnv(Config);
            var kids = new System.Collections.Generic.List<Character>();
            for (int i = 0; i < 10; i++)
            {
                var m = env.Person(new GridPos(i, 2), setup: s => s.Male());
                var f = env.Person(new GridPos(i, 3), setup: s => s.Female());
                m.Sheet.spouseId = f.Id; f.Sheet.spouseId = m.Id;
                var c = env.Person(new GridPos(i, 4), 5f);
                c.Sheet.motherId = f.Id; c.Sheet.fatherId = m.Id;
                kids.Add(c);
            }
            for (int i = 0; i < 4; i++) env.Hut(2 + i * 4, 15);
            env.Days(1);
            foreach (var c in kids)
                Assert.That(env.HomeOf(c), Is.SameAs(env.HomeOf(env.Sim.Tribe.FindMember(c.Sheet.motherId))), c.Sheet.FullName);
            Assert.That(env.Sim.Housing.HomesWanted(), Is.EqualTo(2));
        }

        [Test]
        public void AnEmptyHome_BurnsNoWood()
        {
            var env = new HousingEnv(Config);
            var hut = env.Hut(8, 8);
            hut.AddStored(ResourceType.Wood, 20f);
            env.Hours(10);
            Assert.That(hut.GetStored(ResourceType.Wood), Is.EqualTo(20f));
            Assert.That(hut.heatingC, Is.EqualTo(0f));
        }

        [Test]
        public void SomeoneHome_CooksTheRawMeat()
        {
            var env = new HousingEnv(Config);
            var hut = env.Hut(8, 8);
            var cook = env.Person(new GridPos(8, 8));
            hut.occupantIds.Add(cook.Id);
            hut.AddStored(ResourceType.RawMeat, 5f);
            hut.AddStored(ResourceType.Wood, 30f);
            env.Hours(3);
            Assert.That(hut.GetStored(ResourceType.RawMeat), Is.LessThan(5f));
            Assert.That(hut.GetStored(ResourceType.CookedMeat), Is.GreaterThan(0f));
        }
    }

    /// <summary>LabourSystem alone (LabourEnv): jobs handed out once a day.</summary>
    [TestFixture]
    public class LabourModuleTests : CoreTestBase
    {
        [TestCase(0.1f, 25, 3)] [TestCase(0.1f, 9, 1)] [TestCase(0.5f, 4, 2)] [TestCase(0f, 10, 0)] [TestCase(1f, 3, 3)]
        public void Slots_AreTheShareOfAdults_RoundedUp(float share, int adults, int slots)
        {
            Assert.That(LabourSystem.Slots(share, adults), Is.EqualTo(slots));
        }

        [Test]
        public void EveryQuota_IsFilled_OnTheNextDay()
        {
            var env = new LabourEnv(Config);
            env.Adults(20);
            env.Days(1);
            foreach (var q in Config.Individuals.labour.quotas)
            {
                int holding = 0;
                foreach (var c in env.Sim.Tribe.Members)
                    foreach (var r in q.roles)
                        if (c.Sheet.currentJob == r.parsedJob) { holding++; break; }
                Assert.That(holding, Is.EqualTo(LabourSystem.Slots(q.share, 20)), q.roles[0].job);
            }
        }

        [Test]
        public void TheBestSkilled_GetsTheJob()
        {
            var env = new LabourEnv(Config);
            var adults = env.Adults(10);
            var axe = adults[7];
            axe.Sheet.Skills[SkillType.Woodcutting] = 90f;
            env.Days(1);
            Assert.That(axe.Sheet.currentJob, Is.EqualTo(JobType.Woodcutter));
        }

        [Test]
        public void ChildrenGetNoJob()
        {
            var env = new LabourEnv(Config);
            env.Adults(5);
            var child = env.Person(new GridPos(15, 15), 10f);
            env.Days(1);
            Assert.That(child.Sheet.currentJob, Is.EqualTo(JobType.Idle));
        }

        [Test]
        public void TheSettlers_GetAHunterAndAFarmer()
        {
            var env = new LabourEnv(Config);
            env.Adults(6);
            env.Sim.Labour.AssignSettlerJobs();
            Assert.That(env.Holding(JobType.Hunter), Is.EqualTo(1));
            Assert.That(env.Holding(JobType.Farmer), Is.EqualTo(1));
        }
    }

    /// <summary>TaskBoard alone (TaskBoardEnv): the hourly tidy-up and matching.</summary>
    [TestFixture]
    public class TaskBoardModuleTests : CoreTestBase
    {
        [Test]
        public void AnOrder_ExpiresAfterItsHours()
        {
            var env = new TaskBoardEnv(Config);
            var t = env.GoTo(5, 5);
            GameTask finished = null;
            env.Board.TaskFinished += x => finished = x;
            env.Hours(Config.Individuals.tasks.orderExpiryHours + 1);
            Assert.That(env.Board.Find(t.id), Is.Null);
            Assert.That(finished, Is.SameAs(t));
            Assert.That(t.status, Is.EqualTo(GameTaskStatus.Failed));
        }

        [Test]
        public void ATaskOfSomeoneWhoDied_GoesBackOnTheBoard()
        {
            var env = new TaskBoardEnv(Config);
            var c = env.Person(new GridPos(2, 2));
            var t = env.GoTo(5, 5);
            env.Board.Claim(t, c.Id);
            c.Die("test");
            env.Hours(1);
            Assert.That(t.status, Is.EqualTo(GameTaskStatus.Open));
            Assert.That(t.assigneeId, Is.EqualTo(-1));
        }

        [Test]
        public void AnOrderForSomeoneWhoDied_Fails()
        {
            var env = new TaskBoardEnv(Config);
            var c = env.Person(new GridPos(2, 2));
            var t = env.GoTo(5, 5, c.Id);
            c.Die("test");
            env.Hours(1);
            Assert.That(t.status, Is.EqualTo(GameTaskStatus.Failed));
        }

        [Test]
        public void AGatherTask_IsDoneWhenItsResourceIsGone()
        {
            var env = new TaskBoardEnv(Config);
            var node = GridBuilder.AddResource(env.Sim.Grid, 6, 6, ResourceType.Stone, 10f);
            var t = env.Board.Post(new GameTask { kind = GameTaskKind.Gather, origin = TaskOrigin.System, targetTile = new GridPos(6, 6), resource = ResourceType.Stone, label = "Stone" });
            env.Hours(1);
            Assert.That(env.Board.Find(t.id), Is.Not.Null);
            env.Tile(6, 6).resources.Remove(node);
            env.Hours(1);
            Assert.That(t.status, Is.EqualTo(GameTaskStatus.Done));
        }

        [Test]
        public void AnOpenTask_IsReservedForSomeoneFree_AndNotForASleeper()
        {
            var env = new TaskBoardEnv(Config);
            var sleeper = env.Person(new GridPos(4, 4), brain: true, setup: s => s.Rest(Config.Individuals.sleep.collapseAtRest));
            sleeper.OnHour();
            Assert.That(sleeper.Brain.IsSleeping, Is.True);
            var t = env.GoTo(5, 5);
            env.Hours(1);
            Assert.That(t.status, Is.EqualTo(GameTaskStatus.Open), "nobody free");
            var awake = env.Person(new GridPos(10, 10), brain: true);
            env.Hours(1);
            Assert.That(t.status, Is.EqualTo(GameTaskStatus.Claimed));
            Assert.That(t.assigneeId, Is.EqualTo(awake.Id));
        }

        [Test]
        public void Cancelling_TakesATaskOff_AndTellsListeners()
        {
            var env = new TaskBoardEnv(Config);
            var t = env.GoTo(5, 5);
            int told = 0;
            env.Board.TaskFinished += _ => told++;
            env.Board.Cancel(t);
            Assert.That(env.Board.Find(t.id), Is.Null);
            Assert.That(told, Is.EqualTo(1));
        }
    }
}
