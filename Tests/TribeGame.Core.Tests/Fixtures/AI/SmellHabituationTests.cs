using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class SmellHabituationTests : CoreTestBase
    {
        [Test]
        public void ALingeringSmell_WakesASleeperOnce_NotEveryHour()
        {
            var sim = Sim().Size(20, 20).AtHour(21).Build();
            var c = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10));
            c.Sheet.Rest = 20f;    // tired: falls asleep again soon after being woken
            int woken = 0;
            sim.EventLog.EntryAdded += e => { if (e.Contains(c.Sheet.FullName + " was woken by the smell of blood")) woken++; };
            sim.AdvanceHours(3);   // asleep by now
            sim.Senses.AddScent(new GridPos(10, 11), ScentType.Blood, 5f, "the smell of blood");
            sim.AdvanceHours(8);
            Assert.That(woken, Is.EqualTo(1), "woken once, then slept on");
        }
    }
}
