using System.Collections.Generic;

namespace TribeGame.Core.Tests
{
    /// <summary>ILog that keeps every message for assertions.</summary>
    public class RecordingLog : ILog
    {
        public readonly List<string> Infos    = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Errors   = new List<string>();

        public void Info(string message)    { Infos.Add(message); }
        public void Warning(string message) { Warnings.Add(message); }
        public void Error(string message)   { Errors.Add(message); }

        public void Clear() { Infos.Clear(); Warnings.Clear(); Errors.Clear(); }
    }
}
