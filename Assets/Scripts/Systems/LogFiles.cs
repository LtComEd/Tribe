using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Writes the logs to files in Application.persistentDataPath/Logs, one line
/// per entry (LogEntry.ToFileLine: time, level, category, code, ids, text):
///
///   diagnostics.log   the simulation monitor's findings (behind the scenes)
///   chronicle.log     every chronicle entry, beyond the 2,000 the game keeps
///
/// Each play session starts new files; the last session's are kept as
/// *-previous.log. Loading a game writes a marker and carries on in the same
/// files. GameRoot attaches the current simulation.
/// </summary>
public static class LogFiles
{
    static StreamWriter _diagnostics, _chronicle;
    static SimulationContext _attached;

    /// The folder the files are in.
    public static string Folder { get { return Path.Combine(Application.persistentDataPath, "Logs"); } }

    public static string DiagnosticsPath { get { return Path.Combine(Folder, "diagnostics.log"); } }
    public static string ChroniclePath   { get { return Path.Combine(Folder, "chronicle.log"); } }

    /// Write this simulation's logs from now on (a new game or a loaded one).
    public static void Attach(SimulationContext ctx, string reason)
    {
        if (ctx == null || ReferenceEquals(ctx, _attached)) return;
        Detach();
        try
        {
            if (_diagnostics == null) _diagnostics = Open(DiagnosticsPath);
            if (_chronicle == null)   _chronicle   = Open(ChroniclePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[LogFiles] Can't write the log files in " + Folder + ": " + e.Message);
            return;
        }
        _attached = ctx;
        string marker = "---- " + reason + " (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ", " + ctx.Calendar.GetDateString() + ") ----";
        Write(_diagnostics, marker);
        Write(_chronicle, marker);
        ctx.Diagnostics.Added += OnDiagnostic;
        ctx.EventLog.Added    += OnChronicle;
    }

    /// Stop writing and close the files (end of the play session).
    public static void Close()
    {
        Detach();
        if (_diagnostics != null) { _diagnostics.Dispose(); _diagnostics = null; }
        if (_chronicle != null)   { _chronicle.Dispose();   _chronicle = null; }
    }

    static void Detach()
    {
        if (_attached == null) return;
        _attached.Diagnostics.Added -= OnDiagnostic;
        _attached.EventLog.Added    -= OnChronicle;
        _attached = null;
    }

    static void OnDiagnostic(LogEntry e) { Write(_diagnostics, e.ToFileLine()); }
    static void OnChronicle(LogEntry e)  { Write(_chronicle, e.ToFileLine()); }

    static StreamWriter Open(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if (File.Exists(path))
        {
            string previous = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "-previous.log");
            if (File.Exists(previous)) File.Delete(previous);
            File.Move(path, previous);
        }
        return new StreamWriter(path, false) { AutoFlush = true };
    }

    static void Write(StreamWriter w, string line)
    {
        if (w == null) return;
        try { w.WriteLine(line); }
        catch (Exception) { /* a full disk must not stop the game */ }
    }
}
