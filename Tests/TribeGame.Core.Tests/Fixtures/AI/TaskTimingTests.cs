using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Task timing: work, recreation (free time) and day-round, for every kind of task.
    /// </summary>
    [TestFixture]
    public class TaskTimingTests : CoreTestBase
    {
        BrainAgent Agent(SimulationContext sim, JobType job)
        {
            return new BrainAgent(Sheet().Age(30).Job(job).Build(), new FakeCharacterBody(new GridPos(3, 3)), sim);
        }

        [Test]
        public void AJobHolder_Works_InWorkHours_ThenHasFreeTime()
        {
            var sim = Sim().Size(10, 10).AtHour(10).Build();
            var a = Agent(sim, JobType.Woodcutter);
            a.SetState(BrainState.Working);

            Assert.That(a.TimingAllows(TaskTiming.Work), Is.True);
            Assert.That(a.TimingAllows(TaskTiming.Recreation), Is.False);
            Assert.That(a.TimingAllows(TaskTiming.DayRound), Is.True);

            for (int m = 0; m < 9 * 60; m++) a.CountWorkMinute();    // the day's job hours are done
            Assert.That(a.TimingAllows(TaskTiming.Work), Is.False);
            Assert.That(a.TimingAllows(TaskTiming.Recreation), Is.True);
        }

        [Test]
        public void OutsideWorkHours_ThereIsOnlyFreeTime()
        {
            var sim = Sim().Size(10, 10).AtHour(22).Build();
            var a = Agent(sim, JobType.Woodcutter);
            Assert.That(a.TimingAllows(TaskTiming.Work), Is.False);
            Assert.That(a.TimingAllows(TaskTiming.Recreation), Is.True);
        }

        [Test]
        public void WithoutAJob_EveryHourIsFree()
        {
            var sim = Sim().Size(10, 10).AtHour(10).Build();
            var a = Agent(sim, JobType.Idle);
            Assert.That(a.TimingAllows(TaskTiming.Recreation), Is.True);
            Assert.That(a.TimingAllows(TaskTiming.Work), Is.True, "and they may help with work");
        }

        [Test]
        public void EveryKindOfTask_HasTheConfiguredTiming()
        {
            var tm = Config.Individuals.tasks.timing;
            Assert.That(tm.eatTiming,          Is.EqualTo(TaskTiming.DayRound));
            Assert.That(tm.sleepTiming,        Is.EqualTo(TaskTiming.DayRound));
            Assert.That(tm.alarmTiming,        Is.EqualTo(TaskTiming.DayRound));
            Assert.That(tm.careForChildTiming, Is.EqualTo(TaskTiming.DayRound));
            Assert.That(tm.orderTiming,        Is.EqualTo(TaskTiming.DayRound));
            Assert.That(tm.unloadTiming,       Is.EqualTo(TaskTiming.DayRound));
            Assert.That(tm.workTiming,         Is.EqualTo(TaskTiming.Work));
            Assert.That(tm.jobTaskTiming,      Is.EqualTo(TaskTiming.Work));
            Assert.That(tm.haulTiming,         Is.EqualTo(TaskTiming.Work));
            Assert.That(tm.housekeepingTiming, Is.EqualTo(TaskTiming.Recreation));
            Assert.That(tm.wanderTiming,       Is.EqualTo(TaskTiming.Recreation));
        }

        [Test]
        public void BoardTasks_CarryTheirTiming()
        {
            var sim = Sim().Size(20, 20).AtHour(10).Build();
            var tenant = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 2));
            var hut  = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(8, 8), skipResourceCheck: true);
            sim.Construction.Complete(hut);
            sim.Housing.AssignHomes();
            var site = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(12, 12), skipResourceCheck: true);
            sim.Dump.Add(ResourceType.Berries, 50f);
            sim.BuildingTasks.Refresh();
            var order = sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(15, 3));

            var all = new List<GameTask>(sim.Tasks.All);
            Assert.That(all.Find(t => t.kind == GameTaskKind.Build && t.targetBuildingId == site.id).timing, Is.EqualTo(TaskTiming.Work));
            Assert.That(all.Find(t => t.kind == GameTaskKind.Restock).timing, Is.EqualTo(TaskTiming.Recreation));
            Assert.That(order.timing, Is.EqualTo(TaskTiming.DayRound));
            Assert.That(tenant.Sheet.isAlive, Is.True);
        }

        [Test]
        public void AJobHolder_RestocksTheHome_OnlyInFreeTime()
        {
            var sim = Sim().Size(20, 20).AtHour(10).Build();
            var c = sim.Tribe.Spawn(Sheet().Age(30).Job(JobType.Woodcutter).Build(), new GridPos(2, 2));
            GridBuilder.AddResource(sim.Grid, 3, 3, ResourceType.Wood, 1000f, 0f);   // a day's work next door
            var hut = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(8, 8), skipResourceCheck: true);
            sim.Construction.Complete(hut);
            sim.Housing.AssignHomes();
            sim.Dump.Add(ResourceType.Berries, 50f);
            sim.BuildingTasks.Refresh();
            var restock = new List<GameTask>(sim.Tasks.All).Find(t => t.kind == GameTaskKind.Restock);

            sim.Tick();
            Assert.That(c.Brain.ActiveTask == null || c.Brain.ActiveTask.id != restock.id, Is.True, "at work");

            sim.AdvanceHours(11);   // 21:00 — free time
            Assert.That(sim.Housing.FoodStored(hut), Is.GreaterThan(0f), "restocked after work");
        }

        [Test]
        public void WhatIsStillCarried_IsHandedIn_AfterWork()
        {
            var sim = Sim().Size(20, 20).AtHour(19).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(10, 10), skipResourceCheck: true);
            sim.Construction.Complete(pile);
            var c = sim.Tribe.Spawn(Sheet().Age(30).Job(JobType.Woodcutter).Build(), new GridPos(4, 4));
            var brainCargo = c.Brain.Cargo;
            brainCargo.Add(ResourceType.Wood, 4f);

            sim.AdvanceHours(3);    // past the end of work
            Assert.That(brainCargo.IsEmpty, Is.True);
            Assert.That(pile.GetStored(ResourceType.Wood), Is.GreaterThanOrEqualTo(4f), "no camp fire yet: into the pile");
        }
    }
}
