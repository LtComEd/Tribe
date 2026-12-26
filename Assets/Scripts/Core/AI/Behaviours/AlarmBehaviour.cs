/// <summary>
/// After being woken by something alarming: shout once, then walk to the
/// nearest sleeper within raiseAlarmRadius (a Shake task) and shake them
/// awake. Repeats until nobody nearby is asleep. Woken people pass it on.
/// </summary>
public class AlarmBehaviour : IBrainBehaviour
{
    private readonly BrainAgent _a;
    private bool _hasShouted;

    public bool IsActive { get; private set; }

    public AlarmBehaviour(BrainAgent agent) { _a = agent; }

    /// Start raising the alarm. Costs some Safety.
    public void Trigger()
    {
        var w = _a.Config.waking;
        _a.Sheet.Safety = System.Math.Max(0f, _a.Sheet.Safety - w.safetyLossOnAlarm);
        IsActive    = true;
        _hasShouted = false;
    }

    public void Cancel() { IsActive = false; }

    public bool TryStart()
    {
        if (!IsActive) return false;

        var w    = _a.Config.waking;
        var here = _a.Body.TilePosition;

        if (!_hasShouted)
        {
            _hasShouted = true;
            _a.Note(LogCategory.Life, "person.alarm", _a.Sheet.FullName + " shouts a warning!");
            _a.Sim.Senses.EmitNoise(here, w.shoutLoudness, _a.Sheet.firstName + " shouting a warning", _a.Sheet.id, alarming: true);
        }

        var sleeper = NearestSleeper(here, w.raiseAlarmRadius);
        if (sleeper == null)
        {
            IsActive = false;
            return false;
        }

        _a.SetState(BrainState.RaisingAlarm);
        return _a.StartTask(BrainTask.Shake(sleeper.Body.TilePosition, sleeper.Id));
    }

    /// Shake task finished: shake the sleeper (if still there and asleep).
    public void CompleteShake(BrainTask task)
    {
        var sleeper = _a.Sim.Tribe.FindMember(task.characterId);
        if (sleeper != null) _a.Sim.Senses.Shake(_a.Sheet, _a.Body.TilePosition, sleeper, alarming: true);
        _a.RequestDecision();   // keep going until everyone nearby is up
    }

    Character NearestSleeper(GridPos here, float radius)
    {
        Character best = null;
        float bestDist = float.MaxValue;
        foreach (var c in _a.Sim.Tribe.Members)
        {
            if (c.Id == _a.Sheet.id || !SensoryWorld.IsAsleep(c)) continue;
            float d = GridPos.Distance(here, c.Body.TilePosition);
            if (d <= radius && d < bestDist) { bestDist = d; best = c; }
        }
        return best;
    }

    public void CaptureInto(BrainSnapshot s)
    {
        s.alarmActive     = IsActive;
        s.alarmHasShouted = _hasShouted;
    }

    public void RestoreFrom(BrainSnapshot s)
    {
        IsActive    = s.alarmActive;
        _hasShouted = s.alarmHasShouted;
    }
}
