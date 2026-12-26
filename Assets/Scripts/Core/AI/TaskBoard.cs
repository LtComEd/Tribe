using System;
using System.Collections.Generic;

/// <summary>
/// The tribe's shared tasks: player orders and tasks the simulation posts
/// (a child needs carrying). In SimulationContext.Tasks.
///
/// A task is either pre-assigned (only that creature does it) or open to
/// anyone meeting its requirements (adult, job, skill). Open tasks are
/// matched to the most suitable free creature — the best score, priority −
/// distancePenalty per tile + skillBonus per skill point, among adults who are
/// awake, not carried and not already on a board task — when posted and every
/// hour; the task is reserved for it. When a creature decides, it weighs the
/// board tasks it may do (+ claimedBonus for one it has) against its own needs
/// and routine (see Brain); starting one claims it. Nobody else takes a
/// reserved or claimed task while its holder lives.
/// Finished, expired and orphaned tasks are tidied every hour.
///
/// Plain data; saved with the game.
/// </summary>
public class TaskBoard
{
    private readonly SimulationContext _ctx;
    private readonly List<GameTask> _tasks = new List<GameTask>();
    private int _nextId = 1;

    public TaskBoard(SimulationContext ctx) { _ctx = ctx; }

    TasksConfig Cfg { get { return _ctx.Config.Individuals.tasks; } }

    /// Tasks not yet finished, oldest first.
    public IList<GameTask> All { get { return _tasks.AsReadOnly(); } }

    public event Action<GameTask> TaskFinished;

    /// Someone took a task / put it back (SimulationMonitor counts these to spot loops).
    public event Action<GameTask> TaskClaimed;
    public event Action<GameTask> TaskReleased;

    public GameTask Find(int id)
    {
        return Find(t => t.id == id);
    }

    /// The oldest unfinished task matching `match`, or null.
    public GameTask Find(Func<GameTask, bool> match)
    {
        foreach (var t in _tasks) if (match(t)) return t;
        return null;
    }

    // ── Posting ──────────────────────────────────────────────────────────────

    /// Put a task on the board. A pre-assigned task starts claimed by its assignee.
    public GameTask Post(GameTask task)
    {
        task.id          = _nextId++;
        task.createdHour = _ctx.Calendar.TotalHours;
        task.status      = task.preassigned ? GameTaskStatus.Claimed : GameTaskStatus.Open;
        if (!task.preassigned) task.assigneeId = -1;
        _tasks.Add(task);
        if (!task.preassigned) Match(task);
        return task;
    }

    // ── Matching open tasks to creatures ─────────────────────────────────────

    /// Reserve every open (or merely reserved) task for the most suitable free creature.
    public void MatchAll()
    {
        foreach (var t in _tasks)
            if (!t.preassigned && t.status != GameTaskStatus.Active) Match(t);
    }

    void Match(GameTask t)
    {
        Character best = null;
        float bestScore = float.NegativeInfinity;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!IsFree(c) || !MeetsRequirements(t, c.Sheet)) continue;
            float s = Score(t, c.Sheet, c.Body.TilePosition);
            if (s > bestScore) { best = c; bestScore = s; }
        }
        t.assigneeId = best != null ? best.Id : -1;
        t.status     = best != null ? GameTaskStatus.Claimed : GameTaskStatus.Open;
    }

    /// Awake, not carried, and not holding another board task (active or put aside).
    bool IsFree(Character c)
    {
        if (!c.Sheet.isAlive || c.Sheet.IsCarried || c.Brain == null || c.Brain.IsSleeping) return false;
        var active = c.Brain.ActiveTask;
        if (active != null && active.id >= 0) return false;
        foreach (var p in c.Brain.PausedTasks) if (p.id >= 0) return false;
        return true;
    }

    bool MeetsRequirements(GameTask t, CharacterSheet s)
    {
        if (t.adultsOnly && !s.IsAdult) return false;
        // Children old enough help like the jobless: they carry the settlers' goods and piles' stock.
        if (!s.IsAdult && (s.age < _ctx.Config.Individuals.labour.childWorkAge || t.kind != GameTaskKind.Haul)) return false;
        if (t.hasRequiredJob && s.currentJob != t.requiredJob) return false;
        if (t.hasRequiredSkill && s.GetSkill(t.requiredSkill) < t.minSkill) return false;
        if (t.requiredHomeId >= 0)
        {
            var home = _ctx.Housing.HomeOf(s.id);
            if (home == null || home.id != t.requiredHomeId) return false;
        }
        if (t.farmersOnly && !_ctx.Farms.IsFarmer(s)) return false;
        return true;
    }

    /// A player order: given to `assigneeId`, or open to anyone suitable (-1).
    public GameTask Order(GameTaskKind kind, GridPos tile, int assigneeId = -1)
    {
        var t = new GameTask
        {
            kind = kind, origin = TaskOrigin.Player, priority = Cfg.priorities.order, timing = Cfg.timing.orderTiming,
            hasTargetTile = true, targetTile = tile,
            preassigned = assigneeId >= 0, assigneeId = assigneeId, adultsOnly = true
        };
        if (Cfg.orderExpiryHours > 0) t.expiresHour = _ctx.Calendar.TotalHours + Cfg.orderExpiryHours;

        switch (kind)
        {
            case GameTaskKind.Gather:
            {
                var res = FirstResourceAt(tile);
                if (res == null) return null;
                t.resource = res.resourceType;
                t.amount   = res.quantity;
                t.label    = "Gather " + res.resourceType + " at " + tile;
                break;
            }
            case GameTaskKind.Build:
            {
                var b = _ctx.Grid.GetBuildingAt(tile);
                if (b == null || b.isConstructed) return null;
                t.targetBuildingId = b.id;
                t.label = "Build the " + _ctx.Construction.Catalog.Get(b.buildingType).displayName + " at " + tile;
                break;
            }
            case GameTaskKind.GoTo:
                t.label = "Go to " + tile;
                break;
            default:
                return null;
        }
        Post(t);
        string who = t.preassigned ? Name(assigneeId) : "anyone";
        _ctx.EventLog.Note(LogCategory.Player, "order.given", About.Task(t.id).AndCreature(t.preassigned ? assigneeId : -1).At(tile), "Order for " + who + ": " + t.label + ".");
        return t;
    }

    /// A player order for whatever is on the tile: build a site, gather a
    /// resource, or else go there.
    public GameTask OrderAt(GridPos tile, int assigneeId = -1)
    {
        var b = _ctx.Grid.GetBuildingAt(tile);
        if (b != null && !b.isConstructed) return Order(GameTaskKind.Build, tile, assigneeId);
        if (FirstResourceAt(tile) != null)  return Order(GameTaskKind.Gather, tile, assigneeId);
        return Order(GameTaskKind.GoTo, tile, assigneeId);
    }

    ResourceNode FirstResourceAt(GridPos tile)
    {
        var t = _ctx.Grid.GetTile(tile);
        if (t == null) return null;
        foreach (var r in t.resources) if (!r.isDepleted && r.quantity > 0f) return r;
        return null;
    }

    public void Cancel(GameTask task) { Finish(task, GameTaskStatus.Cancelled); }

    // ── Choosing ─────────────────────────────────────────────────────────────

    /// May this creature do the task now?
    public bool CanDo(GameTask t, CharacterSheet s)
    {
        if (t.IsFinished || s == null || !s.isAlive || s.IsCarried) return false;
        if (t.preassigned) return t.assigneeId == s.id;
        if (t.assigneeId >= 0 && t.assigneeId != s.id && IsAlive(t.assigneeId)) return false;
        return MeetsRequirements(t, s);
    }

    /// How attractive the task is to this creature (its priority when deciding).
    public float Score(GameTask t, CharacterSheet s, GridPos at)
    {
        var cfg = Cfg;
        float score = t.priority - cfg.distancePenalty * GridPos.Distance(at, TargetOf(t));
        if (t.hasRequiredSkill) score += cfg.skillBonus * s.GetSkill(t.requiredSkill);
        else if (t.kind == GameTaskKind.Gather)
        {
            var item = _ctx.Config.GetItem(t.resource);
            if (item.hasGatherSkill) score += cfg.skillBonus * s.GetSkill(item.parsedGatherSkill);
        }
        if (t.assigneeId == s.id) score += cfg.claimedBonus;
        return score;
    }

    /// The best task on the board for this creature standing at `at`, or null.
    public GameTask BestFor(CharacterSheet s, GridPos at, out float score, Func<GameTask, bool> filter = null)
    {
        GameTask best = null;
        score = float.NegativeInfinity;
        foreach (var t in _tasks)
        {
            if (!CanDo(t, s) || (filter != null && !filter(t))) continue;
            float sc = Score(t, s, at);
            if (sc > score) { best = t; score = sc; }   // ties: the older task
        }
        return best;
    }

    /// Where the task takes place now (a creature's current tile for creature targets).
    public GridPos TargetOf(GameTask t)
    {
        if (t.targetCreatureId >= 0)
        {
            var c = _ctx.Tribe.FindMember(t.targetCreatureId);
            if (c != null) return c.Body.TilePosition;
        }
        int buildingId = t.kind == GameTaskKind.Haul ? t.sourceBuildingId : t.targetBuildingId;
        if (buildingId >= 0)
        {
            var b = _ctx.Grid.GetBuilding(buildingId);
            if (b != null) return b.position;
        }
        return t.hasTargetTile ? t.targetTile : CampOrOrigin();
    }

    public void Claim(GameTask t, int creatureId)
    {
        t.assigneeId = creatureId;
        t.status     = GameTaskStatus.Active;
        if (TaskClaimed != null) TaskClaimed(t);
    }

    /// The claimant put it aside or gave up: let others take it (unless it was theirs only).
    public void Release(GameTask t)
    {
        if (t.IsFinished) return;
        t.status = t.preassigned ? GameTaskStatus.Claimed : GameTaskStatus.Open;
        if (!t.preassigned) t.assigneeId = -1;
        if (TaskReleased != null) TaskReleased(t);
    }

    public void Complete(GameTask t) { Finish(t, GameTaskStatus.Done); }
    public void Fail(GameTask t)     { Finish(t, GameTaskStatus.Failed); }

    void Finish(GameTask t, GameTaskStatus status)
    {
        if (t == null || t.IsFinished) return;
        t.status = status;
        _tasks.Remove(t);
        if (TaskFinished != null) TaskFinished(t);
    }

    // ── Every hour: tidy up ──────────────────────────────────────────────────

    public void OnHour()
    {
        long now = _ctx.Calendar.TotalHours;
        foreach (var t in new List<GameTask>(_tasks))
        {
            if (t.expiresHour >= 0 && now >= t.expiresHour) { Fail(t); continue; }
            if (TargetGone(t)) { Complete(t); continue; }
            if (t.assigneeId >= 0 && !IsAlive(t.assigneeId))
            {
                if (t.preassigned) Fail(t);
                else Release(t);
            }
        }
        MatchAll();
    }

    /// Nothing left to do: the site is built, the tile emptied, the child gone.
    bool TargetGone(GameTask t)
    {
        switch (t.kind)
        {
            case GameTaskKind.Build:
                var b = _ctx.Grid.GetBuilding(t.targetBuildingId);
                return b == null || b.isConstructed;   // player and planner build tasks alike
            case GameTaskKind.Gather:
                return FirstResourceOf(t) == null || (t.amount > 0f && t.progress >= t.amount);
            case GameTaskKind.CareForChild:
                var child = _ctx.Tribe.FindMember(t.targetCreatureId);
                return child == null || !child.Sheet.isAlive || child.Sheet.IsCarried;
            case GameTaskKind.Supply: case GameTaskKind.Process:
            case GameTaskKind.Restock: case GameTaskKind.Haul: case GameTaskKind.Sow: case GameTaskKind.Clean:
            case GameTaskKind.Demolish: case GameTaskKind.CarryWater: case GameTaskKind.ClearStump:
                return !_ctx.BuildingTasks.StillNeeded(t);
            case GameTaskKind.Bury: case GameTaskKind.Funeral: case GameTaskKind.Gravestone:
                return !_ctx.Burials.StillNeeded(t);
            default:
                return false;
        }
    }

    /// Where a task without a place happens: the camp (for scoring distance).
    GridPos CampOrOrigin()
    {
        var c = _ctx.Planner.CampCentre;
        return c.HasValue ? c.Value : GridPos.Zero;
    }

    public ResourceNode FirstResourceOf(GameTask t)
    {
        var tile = _ctx.Grid.GetTile(t.targetTile);
        if (tile == null) return null;
        foreach (var r in tile.resources)
            if (r.resourceType == t.resource && !r.isDepleted && r.quantity > 0f) return r;
        return null;
    }

    /// Cancel open tasks of this kind about this creature (e.g. it was picked up).
    public void CancelAbout(GameTaskKind kind, int creatureId)
    {
        foreach (var t in new List<GameTask>(_tasks))
            if (t.kind == kind && t.targetCreatureId == creatureId) Cancel(t);
    }

    bool IsAlive(int id)
    {
        var c = _ctx.Tribe.FindMember(id);
        return c != null && c.Sheet.isAlive;
    }

    string Name(int id)
    {
        var s = _ctx.Tribe.FindSheet(id);
        return s != null ? s.FullName : "#" + id;
    }

    // ── Persistence ──────────────────────────────────────────────────────────

    public GameTask[] Capture(out int nextId)
    {
        nextId = _nextId;
        return _tasks.ToArray();
    }

    public void Restore(GameTask[] tasks, int nextId)
    {
        _tasks.Clear();
        if (tasks != null) _tasks.AddRange(tasks);
        _nextId = Math.Max(1, nextId);
    }
}
