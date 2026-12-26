using System;

/// <summary>
/// Game time: hours, days, 30-day months, 12-month years, seasons.
///
/// **Calendar days and played days.** Dates run over 30 days a month and 360
/// a year, but only <see cref="PlayedDaysPerYear"/> of them are played (config
/// calendar.playedDaysPerYear; 150 makes a year an hour of play at 1 s per
/// game hour). Each month plays its share, spread evenly and starting on the
/// 1st, and the days in between are skipped: 1, 3, 5, 8, 10 … March. A played
/// day has its full 24 hours, so the daily rhythm (work, meals, sleep) is the
/// same at any year length.
///
/// Rules about the day use played days (hours, TotalHours). Rules about the
/// year count calendar days, so they take the same share of a year whatever
/// its length: a pregnancy of 270 days is 9 months, a crop of 90 days a
/// season. Convert with <see cref="CalendarDaysToPlayed"/> and
/// <see cref="CalendarDaysToHours"/>; <see cref="DaysAdvancedToday"/> is how
/// many calendar days the last new day moved on.
///
/// Advance it one minute at a time; systems subscribe to the tick they need.
/// </summary>
public class GameCalendar : IGameClock
{
    public const int MinutesPerHour = 60;
    public const int HoursPerDay   = 24;
    public const int DaysPerMonth  = 30;    // calendar days (dates)
    public const int MonthsPerYear = 12;
    public const int DaysPerYear   = DaysPerMonth * MonthsPerYear;   // calendar days: 360

    static int _playedDaysPerYear = DaysPerYear;

    /// Days actually played in a year, 12 (one a month) to 360 (every day).
    /// One world runs at a time, so this is set once from the config
    /// (SimulationContext); a calendar reads it as it goes.
    public static int PlayedDaysPerYear
    {
        get { return _playedDaysPerYear; }
        set { _playedDaysPerYear = Math.Max(MonthsPerYear, Math.Min(DaysPerYear, value)); }
    }

    /// Played days in a month (1–12): its share of the year, so they add up to PlayedDaysPerYear.
    public static int PlayedDaysIn(int month)
    {
        return month * PlayedDaysPerYear / MonthsPerYear - (month - 1) * PlayedDaysPerYear / MonthsPerYear;
    }

    /// The date (1–30) of a month's played day number `index` (0-based).
    public static int CalendarDayOf(int month, int index)
    {
        return 1 + index * DaysPerMonth / PlayedDaysIn(month);
    }

    /// The played day of a month on or after a date (dates in between are skipped).
    public static int PlayedIndexOf(int month, int day)
    {
        int n = PlayedDaysIn(month);
        int index = ((day - 1) * n + DaysPerMonth - 1) / DaysPerMonth;   // ceiling
        return Math.Max(0, Math.Min(n - 1, index));
    }

    /// Played days in a span of calendar days (a year-scale rule in days).
    public static float CalendarDaysToPlayed(float calendarDays)
    {
        return calendarDays * PlayedDaysPerYear / DaysPerYear;
    }

    /// Played game hours in a span of calendar days.
    public static long CalendarDaysToHours(float calendarDays)
    {
        return (long)Math.Round(CalendarDaysToPlayed(calendarDays) * HoursPerDay);
    }

    /// Played days in a span of calendar days, whole, at least 1 (for spans counted in days).
    public static int CalendarDaysToWholePlayed(float calendarDays)
    {
        if (calendarDays <= 0f) return 0;
        return Math.Max(1, (int)Math.Round(CalendarDaysToPlayed(calendarDays)));
    }

    public int  Minute     { get; private set; }
    public int  Hour       { get; private set; }
    public int  Month      { get; private set; }
    public int  Year       { get; private set; }
    public long TotalHours { get; private set; }

    /// Which of this month's played days it is (0-based).
    public int DayIndex { get; private set; }

    /// The date: 1–30, skipping the days that aren't played.
    public int Day { get { return CalendarDayOf(Month, DayIndex); } }

    /// Mar–May Spring, Jun–Aug Summer, Sep–Nov Autumn, Dec–Feb Winter.
    public Season CurrentSeason { get { return SeasonOf(Month); } }

    /// True if hour lies in [startHour, endHour). Windows may wrap past
    /// midnight, e.g. 21 → 6 covers 21:00–05:59.
    public static bool IsHourInWindow(int hour, int startHour, int endHour)
    {
        if (startHour > endHour) return hour >= startHour || hour < endHour;
        return hour >= startHour && hour < endHour;
    }

    public static Season SeasonOf(int month) { return (Season)(((month + 9) % 12) / 3); }

    public event Action OnHourTick;    // AI decisions, needs decay
    public event Action OnDayTick;     // healing, pregnancy, resource regrowth
    public event Action OnMonthTick;   // building decay
    public event Action OnYearTick;    // new year (birthdays are daily: CharacterSheet.birthDayOfYear)
    public event Action OnSeasonChange;

    private Season _lastSeason;

    /// Calendar day of the year, 0 (1 January) to 359 (30 December).
    public int DayOfYear { get { return (Month - 1) * DaysPerMonth + Day - 1; } }

    /// Calendar day of the year of the played day before this one.
    public int PreviousDayOfYear
    {
        get
        {
            int month = Month, index = DayIndex - 1;
            if (index < 0) { month = Month == 1 ? MonthsPerYear : Month - 1; index = PlayedDaysIn(month) - 1; }
            return (month - 1) * DaysPerMonth + CalendarDayOf(month, index) - 1;
        }
    }

    /// Calendar days the last new day moved on: 1 when every day is played,
    /// 2 or 3 at 150 played days a year.
    public int DaysAdvancedToday
    {
        get { return ((DayOfYear - PreviousDayOfYear) % DaysPerYear + DaysPerYear) % DaysPerYear; }
    }

    /// Was this calendar day of the year reached with today's new day (it is
    /// today, or one of the days skipped on the way)? For yearly dates such as
    /// birthdays, which may fall on a day that isn't played.
    public bool ReachedToday(int dayOfYear)
    {
        int d = ((dayOfYear - PreviousDayOfYear) % DaysPerYear + DaysPerYear) % DaysPerYear;
        return d >= 1 && d <= DaysAdvancedToday;
    }

    /// "14 May" for a DayOfYear value (birthdays in the HUD).
    public static string DayOfYearName(int dayOfYear)
    {
        int d = ((dayOfYear % DaysPerYear) + DaysPerYear) % DaysPerYear;
        return (d % DaysPerMonth + 1) + " " + (MonthName)(d / DaysPerMonth + 1);
    }

    /// Default start: dawn, 1 March 900 AD — every new game starts in spring.
    /// A date that isn't played starts on the next played day.
    public GameCalendar(int hour = 6, int day = 1, int month = 3, int year = 900)
    {
        Hour     = hour;
        Month    = month;
        DayIndex = PlayedIndexOf(month, day);
        Year     = year;
        _lastSeason = CurrentSeason;
    }

    /// Advance one game minute (the simulation tick). Rolls into AdvanceHour.
    public void AdvanceMinute()
    {
        Minute++;
        if (Minute < MinutesPerHour) return;
        Minute = 0;
        AdvanceHour();
    }

    /// Advance one hour. The date is fully rolled over first (midnight reads
    /// 00:00 of the next day, not 24:00), then the ticks fire in order:
    /// hour, day, month, season, year.
    public void AdvanceHour()
    {
        TotalHours++;
        Hour++;

        bool newDay = false, newMonth = false, newYear = false;
        if (Hour >= HoursPerDay)
        {
            Hour = 0; DayIndex++; newDay = true;
            if (DayIndex >= PlayedDaysIn(Month))
            {
                DayIndex = 0; Month++; newMonth = true;
                if (Month > MonthsPerYear) { Month = 1; Year++; newYear = true; }
            }
        }

        Raise(OnHourTick);
        if (newDay)   Raise(OnDayTick);
        if (newMonth) Raise(OnMonthTick);
        if (newMonth && CurrentSeason != _lastSeason)
        {
            _lastSeason = CurrentSeason;
            Raise(OnSeasonChange);
        }
        if (newYear)  Raise(OnYearTick);
    }

    /// Advance several hours at once (fast-forward, tests).
    public void AdvanceHours(int hours)
    {
        for (int i = 0; i < hours; i++) AdvanceHour();
    }

    public string GetDateString()
    {
        return "Day " + Day + ", " + (MonthName)Month + " " + Year + " AD  |  "
             + Hour.ToString("D2") + ":" + Minute.ToString("D2") + "  [" + CurrentSeason + "]";
    }

    static void Raise(Action a) { if (a != null) a(); }

    // ── Persistence ──────────────────────────────────────────────────────────

    /// Saves the date itself; loading finds the played day on or after it, so
    /// a save still loads after the year's length in config changed.
    public CalendarSnapshot Capture()
    {
        return new CalendarSnapshot { minute = Minute, hour = Hour, day = Day, month = Month, year = Year, totalHours = TotalHours };
    }

    public void Restore(CalendarSnapshot s)
    {
        Minute = s.minute; Hour = s.hour; Month = s.month; Year = s.year;
        DayIndex    = PlayedIndexOf(s.month, s.day);
        TotalHours  = s.totalHours;
        _lastSeason = CurrentSeason;
    }

    public enum MonthName
    {
        January = 1, February, March, April, May, June,
        July, August, September, October, November, December
    }
}
