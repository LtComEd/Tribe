using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// The SimulationMonitor reports strange behaviour to the diagnostics log
    /// (behind the scenes), once when it starts, as reminders while it lasts,
    /// and once when it is resolved; it never changes the game.
    /// </summary>
    [TestFixture]
    public class SimulationMonitorTests : CoreTestBase
    {
        MonitorConfig M { get { return Config.Individuals.monitor; } }

        [Test]
        public void AClaimHeldBySomeoneWhoIsntDoingIt_IsReported_AndResolvedWhenReleased()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var me = sim.Tribe.Spawn(Sheet().Age(30).Rest(Config.Individuals.sleep.collapseAtRest).Build(), new GridPos(4, 4));
            me.OnHour();                                     // collapses: asleep for hours, no decisions
            Assert.That(me.Brain.IsSleeping, Is.True);
            var t = sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(15, 15));
            sim.Tasks.Claim(t, me.Id);                       // marked as hers, but she sleeps

            sim.AdvanceHours((int)M.staleClaimHours + 1);
            Assert.That(me.Brain.IsSleeping, Is.True, "still asleep");
            var found = sim.Diagnostics.WithCode("task.stale-claim");
            Assert.That(found.Count, Is.EqualTo(1), "reported once");
            Assert.That(found[0].level, Is.EqualTo(LogLevel.Warning));
            Assert.That(found[0].taskId, Is.EqualTo(t.id));
            Assert.That(found[0].creatureId, Is.EqualTo(me.Id));
            Assert.That(sim.Monitor.HasIssue("task.stale-claim"), Is.True);
            Assert.That(sim.EventLog.Entries.Any(e => e.category == LogCategory.Diagnostic), Is.False, "never in the chronicle");

            sim.Tasks.Release(t);
            sim.AdvanceHours(M.resolveAfterHours + 1);
            Assert.That(sim.Diagnostics.WithCode("task.stale-claim.resolved").Count, Is.EqualTo(1));
            Assert.That(sim.Monitor.HasIssue("task.stale-claim"), Is.False);
        }

        [Test]
        public void AfterSleeping_ABoardTaskStillClaimedButNotTakenUp_GoesBackOnTheBoard()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var me = sim.Tribe.Spawn(Sheet().Age(30).Rest(Config.Individuals.sleep.collapseAtRest).Build(), new GridPos(4, 4));
            me.OnHour();
            var t = sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(15, 15));
            sim.Tasks.Claim(t, me.Id);
            for (int h = 0; h < 30 && me.Brain.IsSleeping; h++) sim.AdvanceHours(1);
            Assert.That(me.Brain.IsSleeping, Is.False, "woke up");
            sim.AdvanceHours(1);

            bool doingIt = me.Brain.ActiveTask != null && me.Brain.ActiveTask.id == t.id;
            Assert.That(doingIt || t.status != GameTaskStatus.Active || t.assigneeId != me.Id, Is.True,
                        "either she took it up or it went back on the board");
        }

        [Test]
        public void ATaskTakenAndDroppedAtOnce_OverAndOver_IsReportedAsALoop()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var t = sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(5, 5));
            for (int i = 0; i < M.claimChurnPerDay; i++) { sim.Tasks.Claim(t, 99); sim.Tasks.Release(t); }
            sim.AdvanceHours(1);
            var found = sim.Diagnostics.WithCode("task.churn");
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0].taskId, Is.EqualTo(t.id));
        }

        [Test]
        public void ATaskHeldForAWhile_IsNoLoop()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var t = sim.Tasks.Order(GameTaskKind.GoTo, new GridPos(5, 5));
            for (int i = 0; i < M.claimChurnPerDay; i++) { sim.Tasks.Claim(t, 99); sim.AdvanceMinutes(2); sim.Tasks.Release(t); }
            sim.AdvanceHours(1);
            Assert.That(sim.Diagnostics.WithCode("task.churn"), Is.Empty);
        }

        [Test]
        public void AnOldTaskNobodyCanDo_IsAWarning()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var site = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(5, 5), skipResourceCheck: true);
            var t = sim.Tasks.Post(new GameTask
            {
                kind = GameTaskKind.Build, origin = TaskOrigin.System, targetBuildingId = site.id, label = "Build it",
                hasRequiredJob = true, requiredJob = JobType.Carpenter
            });
            t.createdHour -= (long)M.staleOpenHours + 1;   // posted days ago
            sim.AdvanceHours(1);
            var found = sim.Diagnostics.WithCode("task.stale-open").Where(e => e.taskId == t.id).ToList();
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0].level, Is.EqualTo(LogLevel.Warning));
            StringAssert.Contains("nobody can do it", found[0].text);
        }

        [Test]
        public void ImpossibleStock_IsAnError_AndAnOverfullPileAWarning()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(5, 5), skipResourceCheck: true);
            pile.isConstructed = true;
            pile.constructionProgress = 1f;
            pile.storage[ResourceType.Wood] = sim.Stockpiles.Capacity(pile) + 100f;
            pile.storage[ResourceType.Stone] = -5f;
            sim.AdvanceHours(1);
            Assert.That(sim.Diagnostics.WithCode("value.invalid").Count, Is.EqualTo(1));
            Assert.That(sim.Diagnostics.WithCode("value.invalid")[0].level, Is.EqualTo(LogLevel.Error));
            Assert.That(sim.Diagnostics.WithCode("storage.overfull").Count, Is.EqualTo(1));
            Assert.That(sim.Diagnostics.Errors, Is.EqualTo(1));
        }

        [Test]
        public void AnIssueThatLasts_IsRemindedOf_NotRepeatedEveryHour()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(5, 5), skipResourceCheck: true);
            pile.storage[ResourceType.Stone] = -5f;
            sim.AdvanceHours(M.remindEveryHours * 2 + 1);
            var found = sim.Diagnostics.WithCode("value.invalid");
            Assert.That(found.Count, Is.EqualTo(3), "once, then a reminder per remindEveryHours");
            StringAssert.StartsWith("Still: ", found[1].text);
        }

        [Test]
        public void WhenDisabled_NothingIsReported()
        {
            var sim = Sim().Size(20, 20).AtHour(12).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(5, 5), skipResourceCheck: true);
            pile.storage[ResourceType.Stone] = -5f;
            M.enabled = false;
            try { sim.AdvanceHours(3); }
            finally { M.enabled = true; }
            Assert.That(sim.Diagnostics.Entries, Is.Empty);
        }

        [Test]
        public void WarningsGoToTheLog_TheChronicleStaysClean()
        {
            var log = new RecordingLog();
            var sim = Sim().Size(20, 20).AtHour(12).Log(log).Build();
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(5, 5), skipResourceCheck: true);
            pile.storage[ResourceType.Stone] = -5f;
            sim.AdvanceHours(1);
            Assert.That(log.Errors.Count(m => m.StartsWith("[Diag]") && m.Contains("value.invalid")), Is.EqualTo(1));
        }
    }
}
