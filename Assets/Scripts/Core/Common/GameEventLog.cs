using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

/// <summary>
/// The in-game chronicle shown in the HUD ("Bran gathered 5 Wood"), as
/// structured entries (LogEntry: time, category, code, who, where, text).
/// One instance per simulation; Core classes receive it explicitly.
/// Keeps at most MaxHistory entries (oldest are dropped). Saved with the game.
///
/// Things the player should not see go to the DiagnosticsLog instead.
/// </summary>
public class GameEventLog
{
    public const int DefaultMaxHistory = 2000;

    /// Every new entry, formatted as the HUD shows it.
    public event Action<string> EntryAdded;

    /// Every new entry, as data.
    public event Action<LogEntry> Added;

    /// Time stamps (date, hour, minute) for new entries. Optional.
    public GameCalendar Calendar;

    /// Overrides the date text of new entries (tests). Optional.
    public Func<string> TimestampProvider;

    /// Every entry is also sent here as Info. Optional.
    public ILog Mirror;

    /// Oldest entries are dropped beyond this many.
    public int MaxHistory = DefaultMaxHistory;

    private readonly List<LogEntry> _entries = new List<LogEntry>();

    public ReadOnlyCollection<LogEntry> Entries { get { return _entries.AsReadOnly(); } }
    public int Count { get { return _entries.Count; } }

    /// The entries as the HUD shows them, oldest first (built on each call).
    public ReadOnlyCollection<string> History
    {
        get { return _entries.ConvertAll(e => e.ToString()).AsReadOnly(); }
    }

    /// An entry that isn't categorised (UI messages).
    public LogEntry Write(string message) { return Write(LogCategory.General, message, About.Nothing, null); }

    public LogEntry Write(LogCategory category, string message, string code = null)
    {
        return Write(category, message, About.Nothing, code);
    }

    public LogEntry Write(LogCategory category, string message, About about, string code = null)
    {
        return Note(category, code, about, message);
    }

    /// An entry with its kind and subject first and the text last (the usual form in Core).
    public LogEntry Note(LogCategory category, string code, About about, string message, LogLevel level = LogLevel.Info)
    {
        var e = Stamp(new LogEntry { category = category, level = level, code = code ?? "", text = message ?? "" });
        about.Into(e);
        Append(e);
        if (Added != null) Added(e);
        string line = e.ToString();
        if (EntryAdded != null) EntryAdded(line);
        if (Mirror != null) Mirror.Info("[EventLog] " + line);
        return e;
    }

    /// Entries matching a filter, oldest first.
    public List<LogEntry> Where(Func<LogEntry, bool> match)
    {
        var found = new List<LogEntry>();
        foreach (var e in _entries) if (match(e)) found.Add(e);
        return found;
    }

    /// True if an entry with this code (and creature/building when given) was written at or after `sinceHour`.
    public bool Has(string code, long sinceHour, int creatureId = -1, int buildingId = -1)
    {
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            var e = _entries[i];
            if (e.hour < sinceHour) return false;
            if (e.code == code && (creatureId < 0 || e.creatureId == creatureId) && (buildingId < 0 || e.buildingId == buildingId))
                return true;
        }
        return false;
    }

    public void Clear() { _entries.Clear(); }

    /// Replace the history (loading a save). Raises no events.
    public void Restore(IEnumerable<LogEntry> entries)
    {
        _entries.Clear();
        if (entries == null) return;
        foreach (var e in entries) if (e != null) Append(e);
    }

    /// A copy of the entries, for saving.
    public LogEntry[] Capture() { return _entries.ToArray(); }

    LogEntry Stamp(LogEntry e)
    {
        if (Calendar != null)
        {
            e.hour   = Calendar.TotalHours;
            e.minute = Calendar.Minute;
            e.date   = Calendar.GetDateString();
        }
        if (TimestampProvider != null) e.date = TimestampProvider();
        return e;
    }

    void Append(LogEntry e)
    {
        _entries.Add(e);
        int excess = _entries.Count - Math.Max(1, MaxHistory);
        if (excess > 0) _entries.RemoveRange(0, excess);
    }
}
