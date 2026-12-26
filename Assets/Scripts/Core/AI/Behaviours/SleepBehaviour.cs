using System;

/// <summary>
/// Sleeping: when to lie down, where, the hour-by-hour sleep itself, and waking up.
/// Where: at home if it is (or its firewood can make it) comfortable and near;
/// without a home, by the camp fire if it is near (there are no tents: the
/// camp fire or a hut); else the nearest comfortable spot that is not someone else's home (a
/// SleepAt task); else right here.
///
/// While asleep the body holds an activity lock, so the brain makes no other
/// decisions. Sleep counts game hours, so it respects pause and time scale.
/// </summary>
public class SleepBehaviour : IBrainBehaviour
{
    private readonly BrainAgent _a;

    private int  _hoursLeft;
    private long _restlessUntil = -1;   // won't lie down again before this game hour

    public bool IsSleeping { get; private set; }

    public SleepBehaviour(BrainAgent agent) { _a = agent; }

    // ── Deciding to sleep ────────────────────────────────────────────────────

    public bool TryStart()
    {
        var cfg = _a.Config;
        bool nightTime = cfg.schedule.IsSleepTime(_a.Hour);

        if (!_a.Sheet.IsExhausted && !nightTime) return false;
        if (_a.Sheet.Rest >= cfg.thresholds.wellRested) return false;

        // A good home comes first.
        var home = _a.Home;
        if (home != null && IsGoodForSleep(home))
        {
            if (_a.IsAt(home))
            {
                if (_a.Now < _restlessUntil) return false;
                return LieDownHereOrNearby();
            }
            if (_a.IsNearHome(home) && _a.StartTask(BrainTask.SleepAt(home.position), rememberIfUnreachable: false))
            {
                _a.SetState(BrainState.Sleeping);
                return true;
            }
        }

        // No home: the camp fire, within its warmth.
        var fire = _a.Sim.Goods.DumpSite;
        if (home == null && fire != null && fire.isConstructed && _a.IsNearHome(fire))
        {
            var def = _a.Sim.Construction.Catalog.Get(fire.buildingType);
            if (fire.DistanceTo(_a.Body.TilePosition) <= Math.Max(1, def.warmthRadius))
            {
                if (_a.Now < _restlessUntil) return false;
                return LieDownHereOrNearby();
            }
            if (_a.StartTask(BrainTask.SleepAt(fire.position), rememberIfUnreachable: false))
            {
                _a.SetState(BrainState.Sleeping);
                return true;
            }
        }

        // Too cold or hot here? Walk to the nearest comfortable spot and sleep there.
        var here = _a.Body.TilePosition;
        var temperature = _a.Sim.Senses.Temperature;
        int homeId = home != null ? home.id : -1;
        var spot = temperature.FindComfortableSpot(_a.Sheet, here, cfg.waking.comfortSearchRadius,
            pos => { var h = temperature.HomeAt(pos); return h == null || h.id == homeId; });
        if (spot.HasValue && _a.StartTask(BrainTask.SleepAt(spot.Value)))
        {
            _a.SetState(BrainState.Sleeping);
            return true;
        }

        // Just woken: don't lie down again in the same place straight away.
        if (_a.Now < _restlessUntil) return false;

        return LieDownHereOrNearby();
    }

    /// Lie down on this tile, or, if someone else is lying or standing here or
    /// it is water, on the nearest free dry one (in a home: a free tile of it).
    public bool LieDownHereOrNearby()
    {
        var here = _a.Body.TilePosition;
        var tile = _a.Sim.Grid.GetTile(here);
        bool moveOn = _a.Sim.Standing.IsTaken(here, _a.Sheet.id) || (tile != null && !tile.IsStandable);
        if (moveOn
            && _a.StartTask(BrainTask.SleepAt(here), rememberIfUnreachable: false))
        {
            _a.SetState(BrainState.Sleeping);
            return true;
        }
        LieDown();
        return true;
    }

    /// Warm (or cool) enough at home tonight, counting what the firewood can add?
    bool IsGoodForSleep(BuildingData home)
    {
        var def     = _a.Sim.Construction.Catalog.Get(home.buildingType);
        float outC  = _a.Sim.Senses.Temperature.OutdoorC(home.position);
        float heatC = Math.Max(home.heatingC, HouseRules.HeatFromWood(def, outC, home.GetStored(ResourceType.Wood)));
        return WakeRules.IsComfortable(_a.Sheet, HouseRules.IndoorC(def, outC, heatC));
    }

    /// Fall asleep where the character stands (also completes a SleepAt task).
    public void LieDown()
    {
        _a.SetState(BrainState.Sleeping);
        if (IsSleeping) return;
        IsSleeping = true;
        _hoursLeft = _a.Sheet.IsExhausted ? _a.Config.sleep.maxHoursWhenExhausted : _a.Config.sleep.maxHours;
        _a.Body.StopMoving();
        _a.Body.BeginActivity();
    }

    // ── Sleeping ─────────────────────────────────────────────────────────────

    /// One hour of sleep. Wakes naturally when rested, out of hours or starving.
    public void SleepOneHour()
    {
        var cfg = _a.Config;
        NeedsRules.SleepHour(_a.Sheet, cfg.sleep);
        _hoursLeft--;

        // At night, sleep on until morning (or maxHours); a daytime nap ends once rested.
        bool rested   = _a.Sheet.Rest >= cfg.sleep.wakeAtRest && !cfg.schedule.IsSleepTime(_a.Hour);
        bool starving = _a.Sheet.Hunger < cfg.thresholds.starvingAlarm;   // hunger wakes you up

        if (_hoursLeft <= 0 || rested || starving)
        {
            Stop();
            _a.RequestDecision();
        }
    }

    // ── Waking ───────────────────────────────────────────────────────────────

    /// Woken by something: stop sleeping and stay restless for a while.
    public void WakeUp()
    {
        Stop();
        _restlessUntil = _a.Now + _a.Config.waking.restlessHoursAfterWaking;
    }

    /// End sleep without side effects (also used on death).
    public void Stop()
    {
        if (!IsSleeping) return;
        IsSleeping = false;
        _a.Body.EndActivity();
    }

    // ── Persistence ──────────────────────────────────────────────────────────
    // The body's activity lock is saved with the body, so restoring here only
    // sets fields (it must not call BeginActivity again).

    public void CaptureInto(BrainSnapshot s)
    {
        s.isSleeping     = IsSleeping;
        s.sleepHoursLeft = _hoursLeft;
        s.restlessUntil  = _restlessUntil;
    }

    public void RestoreFrom(BrainSnapshot s)
    {
        IsSleeping     = s.isSleeping;
        _hoursLeft     = s.sleepHoursLeft;
        _restlessUntil = s.restlessUntil;
    }
}
