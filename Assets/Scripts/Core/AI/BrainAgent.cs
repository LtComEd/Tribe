using System.Collections.Generic;
using System;

/// <summary>
/// What every brain behaviour can see and do: the character's sheet and body,
/// the simulation, its config, and shared helpers. Holds the brain's state,
/// its current task, and the "decide again" flag.
/// </summary>
public class BrainAgent
{
    public CharacterSheet    Sheet       { get; private set; }
    public ICharacterBody    Body        { get; private set; }
    public SimulationContext Sim         { get; private set; }
    public IndividualsConfig Config      { get; private set; }
    public UnreachableMemory Unreachable { get; private set; }

    public BrainState State           { get; private set; }
    public bool       DecisionPending { get; private set; }

    /// The task being walked to, or null.
    public BrainTask  CurrentTask     { get; private set; }

    /// What the character is carrying (harvest on its way to a stockpile, supplies on their way home).
    public Cargo Cargo { get; private set; }
    /// Food packed for the day (meals.carryDays of hunger, for this one and a
    /// carried child); kept apart from the cargo, so it isn't handed in.
    public Cargo Meals { get; private set; }
    public float BucketL { get; set; }   // water carried home in the bucket (CarryWater)

    public BrainAgent(CharacterSheet sheet, ICharacterBody body, SimulationContext sim)
    {
        Sheet       = sheet;
        Body        = body;
        Sim         = sim;
        Config      = sim.Config.Individuals;
        Unreachable = new UnreachableMemory();
        Cargo       = new Cargo();
        Meals       = new Cargo();
        DecisionPending = true;
    }

    // ── The working day ──────────────────────────────────────────────────────

    private int  _workMinutes;
    private long _workDay = -1;

    /// A number for today's calendar date (changes at midnight).
    long Today { get { var c = Sim.Calendar; return ((long)c.Year * 13 + c.Month) * 32 + c.Day; } }

    /// Hours spent on the job today.
    public float JobHoursToday { get { return _workDay == Today ? _workMinutes / (float)GameCalendar.MinutesPerHour : 0f; } }

    /// Has a job and has done its hours for today (labour.jobHoursPerDay)?
    public bool DoneWithJobForToday
    {
        get { return Sheet.currentJob != JobType.Idle && JobHoursToday >= Sim.Config.Individuals.labour.jobHoursPerDay; }
    }

    /// Called every tick: a minute spent working (or hauling) counts towards the job.
    public void CountWorkMinute()
    {
        if (State != BrainState.Working && State != BrainState.Building && State != BrainState.Hauling) return;
        ClassRules.Worked(Sheet, Sheet.currentJob, 1);
        if (Sheet.currentJob == JobType.Idle) return;
        if (_workDay != Today) { _workDay = Today; _workMinutes = 0; }
        _workMinutes++;
    }

    /// Hours left for work today: until the work window closes, and for people
    /// with a job also no more than their remaining job hours.
    public float JobHoursLeft
    {
        get
        {
            float left = HoursUntilWorkEnds;
            if (Sheet.currentJob == JobType.Idle) return left;
            return Math.Min(left, Math.Max(0f, Sim.Config.Individuals.labour.jobHoursPerDay - JobHoursToday));
        }
    }

    /// In free time: outside work hours, once the day's job hours are done, or
    /// always for people without a job.
    public bool IsFreeTime
    {
        get { return Sheet.currentJob == JobType.Idle || !Config.schedule.IsWorkTime(Hour) || DoneWithJobForToday; }
    }

    /// May a task with this timing be done now?
    public bool TimingAllows(TaskTiming timing)
    {
        switch (timing)
        {
            case TaskTiming.Work:       return Config.schedule.IsWorkTime(Hour) && !DoneWithJobForToday;
            case TaskTiming.Recreation: return IsFreeTime;
            default:                    return true;
        }
    }

    /// Hours until schedule.workEndHour (0 outside the work window).
    public float HoursUntilWorkEnds
    {
        get
        {
            var s = Config.schedule;
            if (!s.IsWorkTime(Hour)) return 0f;
            int hours = (s.workEndHour - Hour + GameCalendar.HoursPerDay) % GameCalendar.HoursPerDay;
            return hours - Sim.Calendar.Minute / (float)GameCalendar.MinutesPerHour;
        }
    }

    /// Rough hours to walk from a to b in a straight line on open ground.
    public float WalkHours(GridPos a, GridPos b)
    {
        float pace = Sheet.TilesPerHour * Body.SpeedFactor;
        return pace > 0f ? GridPos.Distance(a, b) / pace : float.MaxValue;
    }

    // ── Carrying (CarryRules) ────────────────────────────────────────────────

    public float LimitKg     { get { return CarryRules.LimitKg(Sheet); } }
    public float LimitLitres { get { return CarryRules.LimitLitres(Sheet, Sim.Config); } }

    /// Weight carried: the cargo, packed meals and any child being carried.
    public float LoadKg { get { return CarryRules.CargoKg(Cargo, Sim.Config) + CarryRules.CargoKg(Meals, Sim.Config) + Sim.Carrying.CarriedKg(Sheet.id); } }
    public float LoadLitres { get { return CarryRules.CargoLitres(Cargo, Sim.Config) + CarryRules.CargoLitres(Meals, Sim.Config); } }

    /// Share of the comfortable limit carried (1 = at the limit).
    public float Load { get { return CarryRules.Load(LoadKg, LoadLitres, LimitKg, LimitLitres); } }

    /// At or over the comfortable limit — time to hand the load in.
    public bool IsLoaded { get { return Load >= 1f; } }

    /// Units of this item that still fit: up to the most that can be carried
    /// (overloadMax), or with comfortable = true only up to the limit.
    public float RoomFor(ResourceType type, bool comfortable = false)
    {
        float max = comfortable ? 1f : Sheet.Species.body.overloadMax;
        return CarryRules.UnitsThatFit(LoadKg, LoadLitres, LimitKg, LimitLitres, Sim.Config.GetItem(type), max);
    }

    /// Set the body's walking speed for the current load. Called every tick.
    public void UpdateLoadSpeed()
    {
        Body.SpeedFactor = CarryRules.SpeedFactor(Load, Sheet.Species.body);
    }

    public long Now  { get { return Sim.Calendar.TotalHours; } }
    public int  Hour { get { return Sim.Calendar.Hour; } }

    public void SetState(BrainState state) { State = state; }

    /// Ask the brain to decide again as soon as the body is free.
    public void RequestDecision() { DecisionPending = true; }

    /// Clear the flag; returns whether it was set.
    public bool ConsumeDecision()
    {
        bool was = DecisionPending;
        DecisionPending = false;
        return was;
    }

    // ── Tasks ────────────────────────────────────────────────────────────────

    /// Start walking to the task's target. If there is no path, the target is
    /// remembered as unreachable (unless told not to) and false is returned.
    public bool StartTask(BrainTask task, bool rememberIfUnreachable = true)
    {
        if (!FindStandingSpot(task)) return false;
        if (Body.MoveTo(task.target))
        {
            CurrentTask = task;
            return true;
        }
        if (rememberIfUnreachable)
            Unreachable.Remember(task.target, Now + Config.gathering.unreachableMemoryHours);
        return false;
    }

    /// Nobody else may be standing on, or heading for, the tile this step ends
    /// on (StandingSpots). A step at a building goes to a free tile of it (or
    /// right next to it); a step to pick up a child goes to the child; harvest
    /// and wild food must be had on their own tile, so a taken one isn't started;
    /// anything else goes to the nearest free tile. False: don't start it.
    bool FindStandingSpot(BrainTask task)
    {
        var spots = Sim.Standing;
        switch (task.kind)
        {
            case TaskKind.PickUp:
                return true;
            case TaskKind.Gather:
            case TaskKind.Forage:
                return !spots.IsTaken(task.target, Sheet.id);
        }
        var b = task.buildingId >= 0 ? Sim.Grid.GetBuilding(task.buildingId) : Sim.Grid.GetBuildingAt(task.target);
        task.target = b != null ? spots.SpotAt(b, Body.TilePosition, Sheet.id)
                                : spots.SpotNear(task.target, Body.TilePosition, Sheet.id);
        return true;
    }

    /// The current task if the body has stopped walking, removing it; else null.
    /// Callers check the body really is at the target before acting on it.
    public BrainTask TakeFinishedTask()
    {
        if (CurrentTask == null || Body.IsMoving) return null;
        var task = CurrentTask;
        CurrentTask = null;
        return task;
    }

    public void ClearTask() { CurrentTask = null; }

    /// Walk to the nearest reachable tile with this resource and start the
    /// task makeTask builds for it. A tile with at least gathering.minTileAmount
    /// left is preferred over nearer scraps, but only if it is at most
    /// gathering.scrapDetourTiles further away. `fits` can rule tiles out
    /// before walking (e.g. too far for the hours left, as the crow flies);
    /// `fitsWalk` gets the real walking hours once the path is known. Tries up
    /// to pathAttemptsPerDecision tiles.
    public bool TryWalkToResource(ResourceType type, int radius, Func<GridPos, BrainTask> makeTask,
                                  Func<TileData, bool> fits = null, Func<TileData, float, bool> fitsWalk = null)
    {
        var g = Config.gathering;
        int attempts = Math.Max(1, g.pathAttemptsPerDecision);
        HashSet<GridPos> taken = null;
        bool child = Sheet.AgeGroup == AgeGroup.Child;
        Func<TileData, bool> ok = t => IsReachable(t) && !taken.Contains(t.Position)
                                       && t.MayEnter(child) && Sim.Zones.AllowsGather(type, t.Position)   // the player's zones
                                       && (fits == null || fits(t));
        for (int i = 0; i < attempts; i++)
        {
            taken = Sim.Standing.Taken(Sheet.id);   // someone else works that tile
            var from = Body.TilePosition;
            // Wood: trees on building sites first, to clear them for building;
            // other trees in building zones are left standing (no stumps on
            // land meant for buildings).
            TileData tile = null;
            if (type == ResourceType.Wood)
            {
                tile = Sim.Grid.FindNearestResource(from, type, radius, t => ok(t) && Sim.Grid.IsSiteLand(t.Position));
                if (tile == null) tile = Sim.Grid.FindNearestResource(from, type, radius, t => ok(t) && !Sim.Zones.IsBuildingLand(t.Position));
            }
            else tile = Sim.Grid.FindNearestResource(from, type, radius, ok);
            if (tile == null) return false;

            if (!IsWorthGathering(tile, type))
            {
                int detour = Math.Min(radius, (int)Math.Ceiling(GridPos.Distance(from, tile.Position)) + g.scrapDetourTiles);
                var better = Sim.Grid.FindNearestResource(from, type, detour, t => ok(t) && IsWorthGathering(t, type));
                if (better != null) tile = better;
            }
            if (!StartTask(makeTask(tile.Position))) continue;
            if (fitsWalk == null || fitsWalk(tile, PathWalkHours)) return true;

            // The real path is too long (a detour the straight line didn't show):
            // give the tile up for a while and try another.
            Body.StopMoving();
            ClearTask();
            Unreachable.Remember(tile.Position, Now + g.unreachableMemoryHours);
        }
        return false;
    }

    /// Hours the walk just started will take, by its actual path.
    public float PathWalkHours
    {
        get { float pace = Sheet.TilesPerHour * Body.SpeedFactor; return pace > 0f ? Body.PathTilesLeft / pace : float.MaxValue; }
    }

    /// Enough of this resource left here to be worth the walk (gathering.minTileAmount)?
    public bool IsWorthGathering(TileData tile, ResourceType type)
    {
        foreach (var r in tile.resources)
            if (r.resourceType == type && r.quantity >= Config.gathering.minTileAmount && !r.isDepleted) return true;
        return false;
    }

    /// False if this tile is in the unreachable memory.
    public bool IsReachable(TileData tile) { return !Unreachable.IsBlocked(tile.Position, Now); }

    // ── Home ─────────────────────────────────────────────────────────────────

    /// The home this character lives in, or null.
    public BuildingData Home { get { return Sim.Housing.HomeOf(Sheet.id); } }

    public bool IsAt(BuildingData b) { return b != null && b.Contains(Body.TilePosition); }

    /// Close enough to walk home for a meal or the night?
    public bool IsNearHome(BuildingData home)
    {
        return home != null && GridPos.Distance(Body.TilePosition, home.NearestTileTo(Body.TilePosition)) <= Config.housing.homeRadius;
    }

    // ── Actions on the current tile ──────────────────────────────────────────

    /// Harvest one action's worth of a resource from the tile we stand on.
    public float Gather(ResourceType type, float efficiency, float maxAmount = float.MaxValue)
    {
        return GatheringRules.Harvest(Sim.Grid.GetTile(Body.TilePosition), Sheet, type, efficiency, Sim.Config, maxAmount);
    }

    public void MakeNoise(float loudness, string description)
    {
        Sim.Senses.EmitNoise(Body.TilePosition, loudness, description, Sheet.id);
    }

    public void Log(string message) { Note(LogCategory.General, null, message); }

    /// A chronicle entry about this creature, where it stands.
    public void Note(LogCategory category, string code, string message)
    {
        Sim.EventLog.Note(category, code, About.Creature(Sheet.id).At(Body.TilePosition), message);
    }

    // ── Persistence (the Brain adds its behaviours' state) ───────────────────

    public void CaptureInto(BrainSnapshot s)
    {
        s.state           = (int)State;
        s.decisionPending = DecisionPending;
        s.hasTask         = CurrentTask != null;
        s.task            = CurrentTask ?? new BrainTask();
        s.unreachable     = Unreachable.Capture();
        s.cargo           = Cargo.Capture();
        s.cargoLots       = Cargo.Lots.Capture();
        s.meals           = Meals.Capture();
        s.mealLots        = Meals.Lots.Capture();
        s.workMinutesToday = _workMinutes;
        s.workDay         = _workDay;
        s.bucketL         = BucketL;
    }

    public void RestoreFrom(BrainSnapshot s)
    {
        State           = (BrainState)s.state;
        DecisionPending = s.decisionPending;
        CurrentTask     = s.hasTask ? s.task : null;
        Unreachable.Restore(s.unreachable);
        Cargo.Restore(s.cargo);
        Cargo.Lots.Restore(s.cargoLots);
        Meals.Restore(s.meals);
        Meals.Lots.Restore(s.mealLots);
        _workMinutes    = s.workMinutesToday;
        BucketL         = s.bucketL;
        _workDay        = s.workDay;
    }
}
