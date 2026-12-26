using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

/// <summary>
/// The log behind the scenes: strange behaviour found by the SimulationMonitor
/// and by checks in the code (a task held by nobody, someone walking on the
/// spot, a negative stock). The player never sees it in the chronicle; the
/// Unity side writes it to a file and shows it in the debug panel (F12).
///
/// Entries are LogEntry (category Diagnostic, a code such as
/// "task.stale-claim", who and where). Warnings and errors are also sent to
/// the ILog (the Unity console). Not saved: a loaded game starts a fresh log,
/// and nothing here may change what the simulation does.
/// </summary>
public class DiagnosticsLog
{
    public const int DefaultMaxEntries = 5000;

    public event Action<LogEntry> Added;

    /// Time stamps for new entries. Optional.
    public GameCalendar Calendar;

    /// Warnings and errors are also sent here. Optional.
    public ILog Mirror;

    public int MaxEntries = DefaultMaxEntries;

    readonly List<LogEntry> _entries = new List<LogEntry>();

    public ReadOnlyCollection<LogEntry> Entries { get { return _entries.AsReadOnly(); } }

    /// Reports since the simulation started (kept when old entries are dropped).
    public int Warnings { get; private set; }
    public int Errors   { get; private set; }

    public LogEntry Report(LogLevel level, string code, About about, string text)
    {
        var e = new LogEntry { category = LogCategory.Diagnostic, level = level, code = code ?? "", text = text ?? "" };
        about.Into(e);
        if (Calendar != null)
        {
            e.hour   = Calendar.TotalHours;
            e.minute = Calendar.Minute;
            e.date   = Calendar.GetDateString();
        }
        _entries.Add(e);
        int excess = _entries.Count - Math.Max(1, MaxEntries);
        if (excess > 0) _entries.RemoveRange(0, excess);
        if (level == LogLevel.Warning) Warnings++;
        if (level == LogLevel.Error)   Errors++;

        if (Mirror != null)
        {
            if (level == LogLevel.Error)        Mirror.Error("[Diag] " + e.ToFileLine());
            else if (level == LogLevel.Warning) Mirror.Warning("[Diag] " + e.ToFileLine());
        }
        if (Added != null) Added(e);
        return e;
    }

    public LogEntry Info(string code, About about, string text)    { return Report(LogLevel.Info, code, about, text); }
    public LogEntry Warning(string code, About about, string text) { return Report(LogLevel.Warning, code, about, text); }
    public LogEntry Error(string code, About about, string text)   { return Report(LogLevel.Error, code, about, text); }

    /// Entries with this code, oldest first.
    public List<LogEntry> WithCode(string code)
    {
        var found = new List<LogEntry>();
        foreach (var e in _entries) if (e.code == code) found.Add(e);
        return found;
    }

    public void Clear() { _entries.Clear(); Warnings = 0; Errors = 0; }
}
