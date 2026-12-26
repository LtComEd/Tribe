using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// Everyone turns a year older on their own birthday, not on 1 January.
    [TestFixture]
    public class BirthdayTests : CoreTestBase
    {
        [Test]
        public void TheyAge_OnTheirOwnBirthday_NotOnNewYear()
        {
            var sim = Sim().Size(20, 20).Calendar(new GameCalendar(12, 30, 12, 900)).Build();   // 30 December
            var may = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 5), withBrain: false);
            may.Sheet.birthDayOfYear = 4 * GameCalendar.DaysPerMonth + 13;                     // 14 May
            var jan = sim.Tribe.Spawn(Sheet().Age(20).Build(), new GridPos(7, 5), withBrain: false);
            jan.Sheet.birthDayOfYear = 1;                                                      // 2 January

            Days(sim, 1, may, jan);                                                              // 1 January
            Assert.That(may.Sheet.age, Is.EqualTo(30f), "new year is nobody's birthday");
            Assert.That(jan.Sheet.age, Is.EqualTo(20f));
            Days(sim, 1, may, jan);                                                              // 2 January
            Assert.That(jan.Sheet.age, Is.EqualTo(21f), "her birthday");
            Assert.That(may.Sheet.age, Is.EqualTo(30f));
        }

        // A day with both kept fed and rested (no brain to look after them).
        static void Days(SimulationContext sim, int days, params Character[] people)
        {
            for (int h = 0; h < days * 24; h++)
            {
                foreach (var p in people) { p.Sheet.Hunger = 100f; p.Sheet.Rest = 100f; }
                sim.AdvanceHours(1);
            }
        }

        [Test]
        public void Settlers_HaveBirthdaysSpreadOverTheYear()
        {
            var sim = Sim().Size(60, 60).Build();
            sim.Tribe.Settle(new GridPos(30, 30), 12);
            var days = new System.Collections.Generic.HashSet<int>();
            foreach (var m in sim.Tribe.Members) days.Add(m.Sheet.birthDayOfYear);
            Assert.That(days.Count, Is.GreaterThan(6), "birthdays spread over the year");
        }
    }
}
