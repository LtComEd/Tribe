/// <summary>Discards everything. Safe default.</summary>
public class NullLog : ILog
{
    public static readonly NullLog Instance = new NullLog();
    public void Info(string message)    { }
    public void Warning(string message) { }
    public void Error(string message)   { }
}
