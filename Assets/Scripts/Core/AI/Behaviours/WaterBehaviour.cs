/// <summary>
/// Getting water (WaterSystem; individuals.json water). When the flask runs
/// low (refillFlaskBelowL) or thirst reaches seekWaterAtThirst, in this order:
/// at home with water, fill the flask there; standing at a well or shore, fill
/// up there; else walk to home if it has water and is no further than the
/// nearest well or shore, otherwise to that well or shore (DrawWater), and
/// fill up on arrival. Little ones being carried don't need any.
///
/// Carrying water home is a board task (CarryWater, BuildingTasks): fill the
/// bucket at the nearest well or shore (FetchWater), carry it home (PourWater).
/// </summary>
public class WaterBehaviour
{
    private readonly BrainAgent _a;

    public WaterBehaviour(BrainAgent agent) { _a = agent; }

    // The well or shore tile the last DrawWater or FetchWater walk was chosen
    // for (its standing spot may lie a little off it). Not saved: after a load
    // a failed spot is merely tried once more.
    private GridPos? _source;

    // The nearest well or shore this person may reach: within searchRadius,
    // or, when thirsty enough to seek water and there is none, anywhere.
    GridPos? FindSource(out int wellId)
    {
        var water = _a.Sim.Water;
        var here  = _a.Body.TilePosition;
        bool child = _a.Sheet.AgeGroup == AgeGroup.Child;
        System.Func<TileData, bool> fits = t => t != null && _a.IsReachable(t) && t.MayEnter(child);
        var src = water.NearestSource(here, fits, out wellId);
        if (src == null && _a.Sheet.Thirst >= Cfg.seekWaterAtThirst)
            src = water.NearestSource(here, fits, out wellId, int.MaxValue);
        _source = src;
        return src;
    }

    // That place gave no water: avoid it (and the spot tried) for a while.
    void Avoid(BrainTask task)
    {
        long until = _a.Now + _a.Config.gathering.unreachableMemoryHours;
        _a.Unreachable.Remember(task.target, until);
        if (_source != null) _a.Unreachable.Remember(_source.Value, until);
    }

    WaterConfig Cfg { get { return _a.Config.water; } }

    public bool Wants
    {
        get
        {
            var s = _a.Sheet;
            return _a.Sim.Water.Drinks(s) && !s.IsCarried
                && (s.FlaskL < Cfg.refillFlaskBelowL || s.Thirst >= Cfg.seekWaterAtThirst);
        }
    }

    public bool IsUrgent { get { return _a.Sim.Water.Drinks(_a.Sheet) && _a.Sheet.Thirst >= Cfg.urgentThirst; } }

    public bool TryStart()
    {
        if (!Wants) return false;
        var water = _a.Sim.Water;
        var home  = _a.Home;
        var here  = _a.Body.TilePosition;

        if (_a.IsAt(home) && water.FillFromHome(_a.Sheet, home)) { Filled(); return true; }
        if (water.IsSource(here)) { water.FillAtSource(_a.Sheet); Filled(); return true; }

        int wellId;
        var src = FindSource(out wellId);
        bool homeHasWater = home != null && home.isConstructed && home.waterL >= 1f;
        if (homeHasWater && (src == null || GridPos.Distance(here, home.position) <= GridPos.Distance(here, src.Value)))
        {
            _source = null;
            if (_a.StartTask(BrainTask.DrawWater(home.position, home.id), rememberIfUnreachable: false))
            { _a.SetState(BrainState.SeekingFood); return true; }
            _source = src;
        }
        if (src != null && _a.StartTask(BrainTask.DrawWater(src.Value, wellId)))
        {
            _a.SetState(BrainState.SeekingFood);
            return true;
        }
        if (_a.Sheet.Thirst >= Cfg.urgentThirst)
            _a.Note(LogCategory.Water, "water.none-found", _a.Sheet.FullName + " is thirsty and can find no water!");
        return false;
    }

    /// DrawWater task finished: fill up from the home, or the well or shore here.
    /// No water after all (the home ran dry, the spot was too far from the
    /// bank): that place is avoided for a while, so the next try goes elsewhere
    /// instead of round and round.
    public void CompleteDraw(BrainTask task)
    {
        var water = _a.Sim.Water;
        var b = task.buildingId >= 0 ? _a.Sim.Grid.GetBuilding(task.buildingId) : null;
        bool filled = false;
        if (b != null && water.Capacity(b) > 0f && !water.IsWell(b)) filled = water.FillFromHome(_a.Sheet, b);
        else if (water.IsSource(_a.Body.TilePosition)) { water.FillAtSource(_a.Sheet); filled = true; }
        if (!filled) Avoid(task);
        _a.RequestDecision();
    }

    void Filled()
    {
        _a.SetState(BrainState.SeekingFood);
        _a.RequestDecision();
    }

    // ── Carrying water home (the CarryWater board task) ─────────────────────

    /// Walk to the nearest well or shore with an empty bucket, or home with a full one.
    public bool TryCarryFor(BuildingData home)
    {
        if (home == null || !_a.Sim.Water.HomeWantsMore(home)) return false;
        if (_a.BucketL > 0f)
            return _a.StartTask(BrainTask.PourWater(home.position, home.id), rememberIfUnreachable: false);
        var water = _a.Sim.Water;
        var here  = _a.Body.TilePosition;
        if (water.IsSource(here)) { _a.BucketL = Cfg.bucketLitres; return TryCarryFor(home); }
        int wellId;
        var src = FindSource(out wellId);
        return src != null && _a.StartTask(BrainTask.FetchWater(src.Value, wellId));
    }

    /// FetchWater finished: fill the bucket here (or avoid this spot for a while).
    public void CompleteFetch(BrainTask task)
    {
        if (_a.Sim.Water.IsSource(_a.Body.TilePosition)) _a.BucketL = Cfg.bucketLitres;
        else Avoid(task);
        _a.RequestDecision();
    }

    /// PourWater finished: pour the bucket into the home (what doesn't fit is spilled).
    public void CompletePour(BrainTask task)
    {
        var home = _a.Sim.Grid.GetBuilding(task.buildingId);
        if (home != null && _a.BucketL > 0f)
        {
            float put = _a.Sim.Water.Pour(home, _a.BucketL);
            if (put > 0f)
                _a.Note(LogCategory.Water, "water.carried-home", _a.Sheet.FullName + " carried " + put.ToString("F0") + " l of water home (now "
                       + home.waterL.ToString("F0") + " l).");
        }
        _a.BucketL = 0f;
        _a.RequestDecision();
    }
}
