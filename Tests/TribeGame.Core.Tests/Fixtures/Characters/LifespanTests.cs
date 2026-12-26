using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// Natural death: a lifespan drawn once, 62-92 years, most likely 72.
    [TestFixture]
    public class LifespanTests : CoreTestBase
    {
        AgingConfig Aging { get { return Config.GetSpecies("human").aging; } }

        [Test]
        public void Lifespans_Spread_From62To92_MostLikely72()
        {
            Assert.That(LifecycleRules.Lifespan(Aging, 0f), Is.EqualTo(62f).Within(0.01f));
            Assert.That(LifecycleRules.Lifespan(Aging, 1f), Is.EqualTo(92f).Within(0.01f));
            Assert.That(LifecycleRules.Lifespan(Aging, 1f / 3f), Is.EqualTo(72f).Within(0.01f), "a third die before 72");

            var rng = new SeededRandom(3);
            int n = 20000, nearMode = 0, nearTop = 0; double sum = 0;
            for (int i = 0; i < n; i++)
            {
                float y = LifecycleRules.Lifespan(Aging, rng.Value);
                Assert.That(y, Is.InRange(62f, 92f));
                sum += y;
                if (y >= 70f && y < 74f) nearMode++;
                if (y >= 88f) nearTop++;
            }
            Assert.That(sum / n, Is.EqualTo(75.33).Within(0.3), "triangular mean (62 + 72 + 92) / 3");
            Assert.That(nearMode, Is.GreaterThan(3 * nearTop), "72 is the most likely");
        }

        [Test]
        public void SomeoneAlreadyOld_LivesLongerThanTheirAge()
        {
            var rng = new SeededRandom(5);
            for (int i = 0; i < 200; i++) Assert.That(LifecycleRules.LifespanBeyond(Aging, 80f, rng), Is.InRange(80f, 92f));
            Assert.That(LifecycleRules.LifespanBeyond(Aging, 95f, rng), Is.InRange(95f, 96f));
        }

        [Test]
        public void TheyDie_OnTheDayTheirLifespanRunsOut()
        {
            var sim = Sim().Size(20, 20).Calendar(new GameCalendar(12, 1, 3, 900)).Build();   // 1 March
            var old = sim.Tribe.Spawn(Sheet().Age(70).Build(), new GridPos(5, 5), withBrain: false);
            old.Sheet.birthDayOfYear = 59;                                    // 30 February: turned 70 yesterday
            old.Sheet.lifespanYears  = 70f + 10f / GameCalendar.DaysPerYear;  // to 10 March
            const int tenthOfMarch = 69;                                      // day of the year
            // Days in between may be skipped: alive on every played day before
            // 10 March, dead on the first one on or after it.
            while (sim.Calendar.DayOfYear < tenthOfMarch)
            {
                Assert.That(old.IsAlive, Is.True, sim.Calendar.GetDateString());
                Days(sim, 1, old);
            }
            Assert.That(old.IsAlive, Is.False, "10 March, 10 days after the birthday: " + sim.Calendar.GetDateString());
        }

        [Test]
        public void ALifespan_IsDrawnOnTheFirstDay()
        {
            var sim = Sim().Size(20, 20).Build();
            var c = sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(5, 5), withBrain: false);
            Assert.That(c.Sheet.lifespanYears, Is.EqualTo(0f));
            Days(sim, 1, c);
            Assert.That(c.Sheet.lifespanYears, Is.InRange(62f, 92f));
        }

        static void Days(SimulationContext sim, int days, Character c)
        {
            for (int h = 0; h < days * 24; h++) { c.Sheet.Hunger = 100f; c.Sheet.Rest = 100f; sim.AdvanceHours(1); }
        }
    }
}
