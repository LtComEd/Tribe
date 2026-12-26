namespace TribeGame.Core.Tests
{
    /// <summary>IGameClock with settable time.</summary>
    public class FakeClock : IGameClock
    {
        public int  Hour       { get; set; }
        public long TotalHours { get; set; }
        public int  DaysAdvancedToday { get; set; } = 1;

        public FakeClock(int hour = 12, long totalHours = 0)
        {
            Hour = hour;
            TotalHours = totalHours;
        }

        public void AdvanceHours(int hours)
        {
            TotalHours += hours;
            Hour = (int)((Hour + hours) % GameCalendar.HoursPerDay);
        }
    }
}
