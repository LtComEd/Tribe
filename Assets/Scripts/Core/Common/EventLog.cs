using System;
using System.Collections.ObjectModel;

/// <summary>
/// Static shortcut to the active GameEventLog, for Unity-side code and the HUD.
/// Core classes should take a GameEventLog instead of using this.
///
/// Subscribers to OnNewEntry stay subscribed when Current is replaced (e.g.
/// after loading a game); CurrentChanged tells them to reload History.
/// </summary>
public static class EventLog
{
    private static GameEventLog _current;

    /// Raised for every new entry of whichever log is Current.
    public static event Action<string> OnNewEntry;

    /// The same, as data (category, who, where).
    public static event Action<LogEntry> OnNewLogEntry;

    /// Raised after Current is replaced.
    public static event Action CurrentChanged;

    static EventLog() { Attach(new GameEventLog()); }

    public static GameEventLog Current
    {
        get { return _current; }
        set
        {
            Attach(value ?? new GameEventLog());
            if (CurrentChanged != null) CurrentChanged();
        }
    }

    public static void Log(string message) { _current.Write(message); }

    /// Drop all subscribers and start a fresh log (new play session).
    public static void ResetForNewSession()
    {
        OnNewEntry     = null;
        OnNewLogEntry  = null;
        CurrentChanged = null;
        Attach(new GameEventLog());
    }

    public static ReadOnlyCollection<string> History { get { return _current.History; } }
    public static ReadOnlyCollection<LogEntry> Entries { get { return _current.Entries; } }

    static void Attach(GameEventLog log)
    {
        if (_current != null) { _current.EntryAdded -= Forward; _current.Added -= ForwardEntry; }
        _current = log;
        _current.EntryAdded += Forward;
        _current.Added += ForwardEntry;
    }

    static void Forward(string entry)
    {
        if (OnNewEntry != null) OnNewEntry(entry);
    }

    static void ForwardEntry(LogEntry entry)
    {
        if (OnNewLogEntry != null) OnNewLogEntry(entry);
    }
}
