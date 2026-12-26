/// <summary>Read-only view of game time, for classes that only need "now".</summary>
public interface IGameClock
{
    int  Hour       { get; }
    long TotalHours { get; }
    /// Calendar days the last new day moved on (more than 1 when days are skipped: GameCalendar).
    int  DaysAdvancedToday { get; }
}
