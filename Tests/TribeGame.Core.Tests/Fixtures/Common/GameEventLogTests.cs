using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// The chronicle keeps structured entries (time, category, code, who,
    /// where, text) and still shows them as the familiar "[date] text" lines.
    /// </summary>
    [TestFixture]
    public class GameEventLogTests : CoreTestBase
    {
        [Test]
        public void AnEntry_KeepsItsKind_WhoAndWhere_AndReadsAsBefore()
        {
            var cal = new GameCalendar(8, 3, 4, 900);
            var log = new GameEventLog { Calendar = cal };
            var e = log.Note(LogCategory.Farming, "farm.sown", About.Building(7).AndCreature(3).At(new GridPos(10, 12)), "Bran sowed the field.");

            Assert.That(e.category, Is.EqualTo(LogCategory.Farming));
            Assert.That(e.code, Is.EqualTo("farm.sown"));
            Assert.That(e.buildingId, Is.EqualTo(7));
            Assert.That(e.creatureId, Is.EqualTo(3));
            Assert.That(e.hasTile, Is.True);
            Assert.That(e.tile, Is.EqualTo(new GridPos(10, 12)));
            Assert.That(e.hour, Is.EqualTo(cal.TotalHours));
            Assert.That(e.date, Is.EqualTo(cal.GetDateString()));
            Assert.That(log.History[0], Is.EqualTo("[" + cal.GetDateString() + "] Bran sowed the field."));
        }

        [Test]
        public void APlainMessage_IsGeneral_AndAboutNothing()
        {
            var log = new GameEventLog();
            var e = log.Write("hello");
            Assert.That(e.category, Is.EqualTo(LogCategory.General));
            Assert.That(e.creatureId, Is.EqualTo(-1));
            Assert.That(e.hasTile, Is.False);
            Assert.That(log.History[0], Is.EqualTo("hello"));
        }

        [Test]
        public void ListenersGetTheLine_AndTheEntry()
        {
            var log = new GameEventLog();
            var lines = new List<string>();
            var entries = new List<LogEntry>();
            log.EntryAdded += lines.Add;
            log.Added += entries.Add;
            log.Note(LogCategory.Life, "life.birth", About.Creature(4), "A child is born.");
            Assert.That(lines, Is.EqualTo(new[] { "A child is born." }));
            Assert.That(entries[0].code, Is.EqualTo("life.birth"));
        }

        [Test]
        public void Has_FindsACodeSinceAnHour()
        {
            var cal = new GameCalendar(8);
            var log = new GameEventLog { Calendar = cal };
            log.Note(LogCategory.Planning, "plan.no-room", About.Nothing, "No room.");
            cal.AdvanceHours(2);
            Assert.That(log.Has("plan.no-room", cal.TotalHours - 2), Is.True);
            Assert.That(log.Has("plan.no-room", cal.TotalHours - 1), Is.False, "too long ago");
            Assert.That(log.Has("life.birth", 0), Is.False);
        }

        [Test]
        public void OldEntriesAreDropped_AndRestoreRaisesNothing()
        {
            var log = new GameEventLog { MaxHistory = 3 };
            for (int i = 0; i < 5; i++) log.Write("entry " + i);
            Assert.That(log.History, Is.EqualTo(new[] { "entry 2", "entry 3", "entry 4" }));

            int raised = 0;
            log.EntryAdded += _ => raised++;
            log.Restore(new[] { new LogEntry { text = "a" }, new LogEntry { text = "b", date = "Day 1" } });
            Assert.That(raised, Is.EqualTo(0));
            Assert.That(log.History, Is.EqualTo(new[] { "a", "[Day 1] b" }));
        }

        [Test]
        public void AFileLine_HasTheTime_TheKind_TheIds_AndTheText()
        {
            var e = new LogEntry { hour = 51, minute = 5, level = LogLevel.Warning, category = LogCategory.Diagnostic,
                                   code = "task.churn", taskId = 23, creatureId = 3, text = "Looping." };
            Assert.That(e.ToFileLine(), Is.EqualTo("h51:05 WARNING Diagnostic task.churn creature=3 task=23 | Looping."));
        }
    }
}
