/// <summary>
/// Developer diagnostics (not the in-game event log). The Unity layer routes
/// this to Debug.Log; tests capture it or discard it.
/// </summary>
public interface ILog
{
    void Info(string message);
    void Warning(string message);
    void Error(string message);
}
