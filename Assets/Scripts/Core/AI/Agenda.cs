using System.Collections.Generic;

/// <summary>
/// A creature's own to-do list: the task it is doing now, and the tasks a more
/// urgent one pushed back (newest on top). When the urgent task is done, the
/// top paused task competes again at its own priority and, if it wins, is
/// resumed where it was left (its step is walked again from where the creature
/// now stands).
///
/// Paused tasks are dropped after tasks.pausedHours, and at most
/// tasks.maxPaused are kept. Saved with the brain.
/// </summary>
public class Agenda
{
    private readonly List<GameTask> _paused = new List<GameTask>();   // last = top

    /// The task being done now, or null.
    public GameTask Active { get; private set; }

    public IList<GameTask> Paused { get { return _paused.AsReadOnly(); } }

    public GameTask TopPaused { get { return _paused.Count > 0 ? _paused[_paused.Count - 1] : null; } }

    public void SetActive(GameTask task)
    {
        Active = task;
        if (task != null) task.status = GameTaskStatus.Active;
    }

    /// The active task is over (done, replaced or given up).
    public GameTask EndActive(GameTaskStatus status)
    {
        var t = Active;
        if (t != null && !t.IsFinished) t.status = status;
        Active = null;
        return t;
    }

    /// Push the active task back; returns what was dropped to keep the limit (or null).
    public GameTask PauseActive(long nowHour, int maxPaused)
    {
        var t = Active;
        Active = null;
        if (t == null) return null;
        t.status     = GameTaskStatus.Paused;
        t.pausedHour = nowHour;
        _paused.Add(t);
        if (_paused.Count <= System.Math.Max(1, maxPaused)) return null;
        var dropped = _paused[0];
        _paused.RemoveAt(0);
        dropped.status = GameTaskStatus.Failed;
        return dropped;
    }

    /// Take the top paused task off the stack (to resume or drop it).
    public GameTask PopPaused()
    {
        var t = TopPaused;
        if (t != null) _paused.RemoveAt(_paused.Count - 1);
        return t;
    }

    /// Put a popped task back on top (its time hasn't come).
    public void PushBack(GameTask task)
    {
        if (task == null) return;
        task.status = GameTaskStatus.Paused;
        _paused.Add(task);
    }

    /// Drop paused tasks older than `hours`; returns them.
    public List<GameTask> DropStale(long nowHour, long hours)
    {
        var dropped = new List<GameTask>();
        for (int i = _paused.Count - 1; i >= 0; i--)
        {
            if (nowHour - _paused[i].pausedHour < hours) continue;
            _paused[i].status = GameTaskStatus.Failed;
            dropped.Add(_paused[i]);
            _paused.RemoveAt(i);
        }
        return dropped;
    }

    /// Forget everything (death, being picked up). Returns all tasks dropped.
    public List<GameTask> Clear()
    {
        var all = new List<GameTask>(_paused);
        if (Active != null) all.Add(Active);
        foreach (var t in all) if (!t.IsFinished) t.status = GameTaskStatus.Cancelled;
        _paused.Clear();
        Active = null;
        return all;
    }

    // ── Persistence ──────────────────────────────────────────────────────────

    public void CaptureInto(BrainSnapshot s)
    {
        s.hasActiveTask = Active != null;
        s.activeTask    = Active;
        s.pausedTasks   = _paused.ToArray();
    }

    public void RestoreFrom(BrainSnapshot s)
    {
        Active = s.hasActiveTask ? s.activeTask : null;
        _paused.Clear();
        if (s.pausedTasks != null) _paused.AddRange(s.pausedTasks);
    }
}
