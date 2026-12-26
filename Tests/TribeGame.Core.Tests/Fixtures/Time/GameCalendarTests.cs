using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="GameCalendar"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class GameCalendarTests : CoreTestBase
    {
        GameCalendar _sut;
        int _savedPlayed;   // the played days per year a test changes are put back after it

        [SetUp]
        public void SetUp()
        {
            _savedPlayed = GameCalendar.PlayedDaysPerYear;
            _sut = new GameCalendar();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            _sut.AdvanceHour();
            Assert.That(_sut.TotalHours, Is.EqualTo(1));
        }

        [Test]
        public void ANewGame_StartsOnTheFirstOfMarch()
        {
            Assert.That(_sut.Day, Is.EqualTo(1));
            Assert.That(_sut.Month, Is.EqualTo(3));
            Assert.That(_sut.DayOfYear, Is.EqualTo(60));
            Assert.That(GameCalendar.DayOfYearName(_sut.DayOfYear), Is.EqualTo("1 March"));
        }

        // ── Played days: a shorter year, the days in between skipped ────────

        [TearDown] public void RestorePlayedDays() { GameCalendar.PlayedDaysPerYear = _savedPlayed; }

        [Test]
        public void TheMonthsShareThePlayedDays_AndAddUpToTheYear()
        {
            foreach (int played in new[] { 12, 100, 150, 151, 360 })
            {
                GameCalendar.PlayedDaysPerYear = played;
                int sum = 0;
                for (int m = 1; m <= 12; m++)
                {
                    int n = GameCalendar.PlayedDaysIn(m);
                    Assert.That(n, Is.InRange(played / 12, played / 12 + 1));
                    sum += n;
                }
                Assert.That(sum, Is.EqualTo(played));
            }
        }

        [Test]
        public void AYear_IsPlayedDaysLong_AndEveryMonthStartsOnTheFirst()
        {
            GameCalendar.PlayedDaysPerYear = 150;
            var cal = new GameCalendar(0, 1, 1, 900);
            int days = 0, firsts = 0, years = 0;
            cal.OnYearTick += () => years++;
            cal.OnDayTick  += () => { days++; if (cal.Day == 1) firsts++; };
            while (years == 0) cal.AdvanceHour();
            Assert.That(days, Is.EqualTo(150));
            Assert.That(firsts, Is.EqualTo(12));
            Assert.That(cal.TotalHours, Is.EqualTo(150 * 24), "an hour of play at 1 s per game hour");
        }

        [Test]
        public void DaysInBetweenAreSkipped_AndDaysAdvancedTodayCountsThem()
        {
            GameCalendar.PlayedDaysPerYear = 150;          // March has 12 played days (months alternate 12 and 13)
            var cal = new GameCalendar(0, 1, 3, 900);
            var dates = new System.Collections.Generic.List<int>();
            int calendarDays = 0;
            for (int i = 0; i < GameCalendar.PlayedDaysIn(3); i++)
            {
                dates.Add(cal.Day);
                cal.AdvanceHours(24);
                calendarDays += cal.DaysAdvancedToday;
            }
            Assert.That(dates, Is.EqualTo(new[] { 1, 3, 6, 8, 11, 13, 16, 18, 21, 23, 26, 28 }));
            Assert.That(cal.Day, Is.EqualTo(1)); Assert.That(cal.Month, Is.EqualTo(4));
            Assert.That(calendarDays, Is.EqualTo(30), "the month's calendar days, all counted");
        }

        [Test]
        public void EveryDayPlayed_IsTheOldCalendar()
        {
            GameCalendar.PlayedDaysPerYear = 360;
            var cal = new GameCalendar(0, 29, 2, 900);
            cal.AdvanceHours(24); Assert.That(cal.Day, Is.EqualTo(30)); Assert.That(cal.DaysAdvancedToday, Is.EqualTo(1));
            cal.AdvanceHours(24); Assert.That(cal.Day, Is.EqualTo(1));  Assert.That(cal.Month, Is.EqualTo(3));
        }

        [Test]
        public void ReachedToday_CatchesADateThatWasSkipped()
        {
            GameCalendar.PlayedDaysPerYear = 150;
            var cal = new GameCalendar(0, 1, 3, 900);      // 1 March, then 3 March
            cal.AdvanceHours(24);
            Assert.That(cal.Day, Is.EqualTo(3));
            Assert.That(cal.ReachedToday(60), Is.False, "1 March was yesterday");
            Assert.That(cal.ReachedToday(61), Is.True,  "2 March was skipped: it counts today");
            Assert.That(cal.ReachedToday(62), Is.True,  "3 March is today");
            Assert.That(cal.ReachedToday(63), Is.False, "4 March is still to come");
        }

        [Test]
        public void ReachedToday_AcrossTheNewYear()
        {
            GameCalendar.PlayedDaysPerYear = 150;
            var cal = new GameCalendar(0, 28, 12, 900);    // the last played day of the year
            Assert.That(cal.Day, Is.EqualTo(28));
            cal.AdvanceHours(24);
            Assert.That(cal.Month, Is.EqualTo(1)); Assert.That(cal.Day, Is.EqualTo(1)); Assert.That(cal.Year, Is.EqualTo(901));
            Assert.That(cal.ReachedToday(359), Is.True, "30 December");
            Assert.That(cal.ReachedToday(0),   Is.True, "1 January");
            Assert.That(cal.ReachedToday(1),   Is.False);
        }

        [Test]
        public void ADateThatIsntPlayed_StartsOnTheNextPlayedDay()
        {
            GameCalendar.PlayedDaysPerYear = 150;
            Assert.That(new GameCalendar(0, 2, 3, 900).Day, Is.EqualTo(3));
            Assert.That(new GameCalendar(0, 30, 3, 900).Day, Is.EqualTo(28), "past the last played day: the last one");
        }

        [Test]
        public void CaptureAndRestore_KeepTheDate_AtAnyYearLength()
        {
            GameCalendar.PlayedDaysPerYear = 150;
            var cal = new GameCalendar(7, 1, 6, 901);
            cal.AdvanceHours(24 * 5 + 3);
            var snap = cal.Capture();
            var back = new GameCalendar();
            back.Restore(snap);
            Assert.That(back.Day, Is.EqualTo(cal.Day)); Assert.That(back.Month, Is.EqualTo(cal.Month));
            Assert.That(back.Hour, Is.EqualTo(cal.Hour)); Assert.That(back.TotalHours, Is.EqualTo(cal.TotalHours));
            // A date that isn't played at this year length (saved with another one): the next played day.
            var old = new CalendarSnapshot { day = 2, month = 3, year = 900, hour = 6 };
            back.Restore(old);
            Assert.That(back.Day, Is.EqualTo(3));
        }

        [Test]
        public void CalendarDays_ConvertToPlayedDaysAndHours()
        {
            GameCalendar.PlayedDaysPerYear = 150;
            Assert.That(GameCalendar.CalendarDaysToPlayed(360f), Is.EqualTo(150f).Within(1e-4f));
            Assert.That(GameCalendar.CalendarDaysToWholePlayed(14f), Is.EqualTo(6));
            Assert.That(GameCalendar.CalendarDaysToWholePlayed(0f), Is.EqualTo(0));
            Assert.That(GameCalendar.CalendarDaysToWholePlayed(1f), Is.EqualTo(1), "at least a day");
            Assert.That(GameCalendar.CalendarDaysToHours(60f), Is.EqualTo(600), "60 calendar days: 25 played days");
        }
    }
}
