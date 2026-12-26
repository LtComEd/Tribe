using System;
using System.Collections.Generic;

/// <summary>
/// Watches the simulation for strange behaviour and reports it to the
/// DiagnosticsLog, behind the scenes (individuals.json "monitor"):
///
///   task.stale-claim     a board task marked as being worked on, but not in its holder's agenda
///   task.ghost           someone works on a board task the board has finished or dropped
///   task.stale-open      a board task nobody took for staleOpenHours (says when nobody can do it)
///   task.missing-target  a board task about a building that no longer exists
///   task.churn           a task given up within a minute of being taken, claimChurnPerDay times in a day (a loop)
///   task.backlog         more than taskBacklog tasks on the board
///   task.repeated-failure  someone gave up on tasks failedTasksPerDay times in a day
///   person.stuck         walking all the time, but on the same tile for stuckHours
///   person.thrashing     a brain changing its step stepChangesPerHour times in an hour
///   person.starving-with-food  awake and starving for starvingHours while the tribe has starvingWithFood food or more
///   person.parched       parched (thirst 100) for parchedHours
///   site.stalled         a site with its materials (and cleared) but no progress for stalledSiteDays
///   site.waiting         a site waiting for its materials for waitingSiteDays
///   field.unsown         a field ready to sow in sowing time, not sown for stalledSiteDays
///   value.invalid        NaN, infinite or negative needs, health, positions, stocks or resources
///   storage.overfull     a stockpile holding more than its capacity
///
/// An issue is reported when it starts, again every remindEveryHours while
/// it lasts, and once when it has been gone for resolveAfterHours (Info,
/// "resolved"), so one that comes and goes isn't reported over and over.
///
/// The monitor only reads. It keeps its own bookkeeping, which is not saved:
/// a loaded game starts watching afresh, and the simulation runs exactly the
/// same with or without it.
/// </summary>
public class SimulationMonitor
{
    readonly SimulationContext _ctx;
    MonitorConfig Cfg { get { return _ctx.Config.Individuals.monitor; } }
    DiagnosticsLog Log { get { return _ctx.Diagnostics; } }

    class Issue
    {
        public string code, text;
        public LogLevel level;
        public About about;
        public long since, lastReported, lastSeen;
    }

    readonly Dictionary<string, Issue> _issues = new Dictionary<string, Issue>();

    // Bookkeeping (not saved)
    readonly Dictionary<int, long>    _notHeldSince  = new Dictionary<int, long>();   // board task id → first hour seen active but not held
    readonly Dictionary<int, long>    _ghostSince    = new Dictionary<int, long>();   // creature id → first hour seen working on a finished task
    readonly Dictionary<int, int>     _claimsToday   = new Dictionary<int, int>();    // board task id → given up within a minute of being taken, today
    readonly Dictionary<int, long>    _claimedAt     = new Dictionary<int, long>();   // board task id → minute it was last taken
    readonly Dictionary<int, long>    _starvingSince = new Dictionary<int, long>();
    readonly Dictionary<int, int>     _failsToday    = new Dictionary<int, int>();    // creature id → tasks given up today
    readonly Dictionary<int, GridPos> _lastTile      = new Dictionary<int, GridPos>();
    readonly Dictionary<int, long>    _sameTileSince = new Dictionary<int, long>();
    readonly Dictionary<int, object>  _lastStep      = new Dictionary<int, object>();
    readonly Dictionary<int, int>     _stepChanges   = new Dictionary<int, int>();    // this hour
    readonly Dictionary<int, long>    _parchedSince  = new Dictionary<int, long>();
    readonly Dictionary<int, float>   _siteProgress  = new Dictionary<int, float>();
    readonly Dictionary<int, long>    _siteSince     = new Dictionary<int, long>();   // last progress (or first seen)
    readonly Dictionary<int, long>    _waitingSince  = new Dictionary<int, long>();
    readonly Dictionary<int, long>    _unsownSince   = new Dictionary<int, long>();
    long _day = -1;

    public SimulationMonitor(SimulationContext ctx)
    {
        _ctx = ctx;
        ctx.Tasks.TaskClaimed  += t => _claimedAt[t.id] = Minutes;
        ctx.Tasks.TaskReleased += t =>
        {
            long at;
            if (_claimedAt.TryGetValue(t.id, out at) && Minutes - at <= 1) Count(_claimsToday, t.id);
            _claimedAt.Remove(t.id);
        };
        ctx.EventLog.Added += e => { if (e.code == "task.cant-do" && e.creatureId >= 0) Count(_failsToday, e.creatureId); };
    }

    bool On { get { return Cfg != null && Cfg.enabled; } }

    long Minutes { get { return _ctx.Calendar.TotalHours * GameCalendar.MinutesPerHour + _ctx.Calendar.Minute; } }

    /// Issues going on now, for the debug panel: code, text, since which hour.
    public List<LogEntry> OpenIssues()
    {
        var list = new List<LogEntry>();
        foreach (var i in _issues.Values)
        {
            var e = new LogEntry { category = LogCategory.Diagnostic, level = i.level, code = i.code, text = i.text, hour = i.since };
            i.about.Into(e);
            list.Add(e);
        }
        list.Sort((a, b) => a.hour.CompareTo(b.hour));
        return list;
    }

    public bool HasIssue(string code)
    {
        foreach (var i in _issues.Values) if (i.code == code) return true;
        return false;
    }

    // ── Every tick: count step changes (thrashing), time walking on one tile ─

    public void Tick()
    {
        if (!On) return;
        long now = _ctx.Calendar.TotalHours;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.IsAlive || c.Brain == null) continue;
            object step = c.Brain.CurrentTask;
            object last;
            if (_lastStep.TryGetValue(c.Id, out last) && !ReferenceEquals(last, step)) Count(_stepChanges, c.Id);
            _lastStep[c.Id] = step;

            var at = c.Body.TilePosition;
            GridPos was;
            if (!c.Body.IsMoving || !_lastTile.TryGetValue(c.Id, out was) || was != at) _sameTileSince[c.Id] = now;
            _lastTile[c.Id] = at;
        }
    }

    // ── Every hour: the checks ───────────────────────────────────────────────

    public void OnHour()
    {
        if (!On) return;
        long now = _ctx.Calendar.TotalHours;
        long day = now / GameCalendar.HoursPerDay;
        bool newDay = day != _day;

        CheckBoardTasks(now);
        CheckPeople(now);
        CheckBuildings(now);
        if (newDay) CheckTiles();

        _stepChanges.Clear();
        if (newDay) { _day = day; _claimsToday.Clear(); _failsToday.Clear(); }

        Settle(now);
    }

    void CheckBoardTasks(long now)
    {
        var board = _ctx.Tasks.All;
        var onBoard = new HashSet<int>();
        foreach (var t in board) onBoard.Add(t.id);

        foreach (var t in board)
        {
            // Marked as being worked on, but its holder doesn't have it.
            if (t.status == GameTaskStatus.Active && t.assigneeId >= 0)
            {
                var holder = _ctx.Tribe.FindMember(t.assigneeId);
                if (holder != null && holder.IsAlive && !Holds(holder, t.id))
                {
                    long since = SinceOf(_notHeldSince, t.id, now);
                    if (now - since >= Cfg.staleClaimHours)
                        Seen("task.stale-claim:" + t.id, "task.stale-claim", LogLevel.Warning, About.Task(t.id).AndCreature(t.assigneeId),
                             "Task " + Describe(t) + " is marked as being done by " + holder.Sheet.FullName + ", who isn't doing it (since " + (now - since) + " h)", now);
                }
                else _notHeldSince.Remove(t.id);
            }
            else _notHeldSince.Remove(t.id);

            // Nobody took it.
            long age = now - t.createdHour;
            bool waiting = t.status == GameTaskStatus.Open || (t.status == GameTaskStatus.Claimed && t.preassigned);
            if (waiting && age >= Cfg.staleOpenHours && t.kind != GameTaskKind.Idle && t.kind != GameTaskKind.Chat)
            {
                bool someone = AnyoneCanDo(t);
                string why = someone ? "nobody took it" : "nobody can do it";
                if (t.status == GameTaskStatus.Claimed) why = "waiting for " + Name(t.assigneeId);
                // Waiting in line is normal; a task nobody can do (or its one assignee never comes to) is not.
                var level = someone && t.status == GameTaskStatus.Open ? LogLevel.Info : LogLevel.Warning;
                Seen("task.stale-open:" + t.id, "task.stale-open", level, About.Task(t.id).At(_ctx.Tasks.TargetOf(t)),
                     "Task " + Describe(t) + " has waited " + age + " h: " + why, now);
            }

            // About a building that is gone.
            if ((t.targetBuildingId >= 0 && _ctx.Grid.GetBuilding(t.targetBuildingId) == null)
                || (t.sourceBuildingId >= 0 && _ctx.Grid.GetBuilding(t.sourceBuildingId) == null))
                Seen("task.missing-target:" + t.id, "task.missing-target", LogLevel.Warning, About.Task(t.id),
                     "Task " + Describe(t) + " is about a building that no longer exists", now);
        }

        foreach (var kv in _claimsToday)
            if (kv.Value >= Cfg.claimChurnPerDay)
            {
                var t = _ctx.Tasks.Find(kv.Key);
                Seen("task.churn:" + kv.Key, "task.churn", LogLevel.Warning, About.Task(kv.Key).AndCreature(t != null ? t.assigneeId : -1),
                     "Task " + (t != null ? Describe(t) : "#" + kv.Key) + " was taken and given up " + kv.Value + " times today", now);
            }

        foreach (var kv in _failsToday)
            if (kv.Value >= Cfg.failedTasksPerDay)
                Seen("task.repeated-failure:" + kv.Key, "task.repeated-failure", LogLevel.Warning, About.Creature(kv.Key),
                     Name(kv.Key) + " gave up on tasks " + kv.Value + " times today", now);

        if (board.Count > Cfg.taskBacklog)
            Seen("task.backlog", "task.backlog", LogLevel.Warning, About.Nothing,
                 board.Count + " tasks on the board (" + TopKinds(board) + ")", now);

        // Someone works on a board task the board no longer has.
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.IsAlive || c.Brain == null) continue;
            var a = c.Brain.ActiveTask;
            if (a != null && a.id >= 0 && !onBoard.Contains(a.id))
            {
                long since = SinceOf(_ghostSince, c.Id, now);
                if (now - since >= Cfg.staleClaimHours)
                    Seen("task.ghost:" + c.Id, "task.ghost", LogLevel.Warning, About.Creature(c.Id).AndTask(a.id).At(c.Body.TilePosition),
                         c.Sheet.FullName + " still works on " + Describe(a) + ", which is no longer on the board (since " + (now - since) + " h)", now);
            }
            else _ghostSince.Remove(c.Id);
        }
    }

    void CheckPeople(long now)
    {
        float food = -1f;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.IsAlive) continue;
            var s = c.Sheet;
            var at = c.Body.TilePosition;

            // Values that should never be.
            string bad = BadValues(c);
            if (bad != null)
                Seen("value.invalid:creature:" + c.Id, "value.invalid", LogLevel.Error, About.Creature(c.Id).At(at),
                     s.FullName + " has invalid values: " + bad, now);

            // Walking all the time, but not getting anywhere (Tick keeps the count).
            long walkingSince;
            long same = _sameTileSince.TryGetValue(c.Id, out walkingSince) ? now - walkingSince : 0;
            if (c.Body.IsMoving && !s.IsCarried && same >= Cfg.stuckHours)
                Seen("person.stuck:" + c.Id, "person.stuck", LogLevel.Warning, About.Creature(c.Id).At(at),
                     s.FullName + " is walking but has been on " + at + " for " + same + " h (" + StepOf(c) + ")", now);

            // Changing its mind every few minutes.
            int changes;
            if (_stepChanges.TryGetValue(c.Id, out changes) && changes >= Cfg.stepChangesPerHour)
                Seen("person.thrashing:" + c.Id, "person.thrashing", LogLevel.Warning, About.Creature(c.Id).At(at),
                     s.FullName + " changed what they do " + changes + " times in an hour (now " + StepOf(c) + ")", now);

            // Awake and starving for hours, with food in store.
            bool starving = s.IsStarving && !s.IsCarried && c.Brain != null && !c.Brain.IsSleeping;
            if (!starving) _starvingSince.Remove(c.Id);
            else if (now - SinceOf(_starvingSince, c.Id, now) >= Cfg.starvingHours)
            {
                if (food < 0f) food = FoodInStore();
                if (food >= Cfg.starvingWithFood)
                    Seen("person.starving-with-food:" + c.Id, "person.starving-with-food", LogLevel.Warning, About.Creature(c.Id).At(at),
                         s.FullName + " is starving (hunger " + s.Hunger.ToString("F0") + ") while the tribe has " + food.ToString("F0") + " food", now);
            }

            // Parched for long.
            if (s.Thirst >= 100f)
            {
                long since = SinceOf(_parchedSince, c.Id, now);
                if (now - since >= Cfg.parchedHours)
                    Seen("person.parched:" + c.Id, "person.parched", LogLevel.Warning, About.Creature(c.Id).At(at),
                         s.FullName + " has been parched for " + (now - since) + " h (" + StepOf(c) + ")", now);
            }
            else _parchedSince.Remove(c.Id);
        }
    }

    void CheckBuildings(long now)
    {
        foreach (var b in _ctx.Grid.Buildings)
        {
            string bad = BadStock(b);
            if (bad != null)
                Seen("value.invalid:building:" + b.id, "value.invalid", LogLevel.Error, About.Building(b.id).At(b.position),
                     "The " + b.name + " at " + b.position + " has invalid values: " + bad, now);

            if (_ctx.Stockpiles.IsPile(b))
            {
                float cap = _ctx.Stockpiles.Capacity(b), held = _ctx.Stockpiles.Stored(b);
                if (cap > 0f && held > cap + 1f)
                    Seen("storage.overfull:" + b.id, "storage.overfull", LogLevel.Warning, About.Building(b.id).At(b.position),
                         "The " + b.name + " at " + b.position + " holds " + held.ToString("F0") + " of " + cap.ToString("F0"), now);
            }

            if (FarmSystem.IsField(b.buildingType))
            {
                bool ready = _ctx.Farms.NeedsSowing(b) && _ctx.Farms.CanSowNow && !_ctx.Construction.NeedsClearing(b);
                if (ready)
                {
                    long since = SinceOf(_unsownSince, b.id, now);
                    if (now - since >= Cfg.stalledSiteDays * GameCalendar.HoursPerDay)
                        Seen("field.unsown:" + b.id, "field.unsown", LogLevel.Warning, About.Building(b.id).At(b.position),
                             "The field at " + b.position + " has been ready to sow for " + (now - since) / GameCalendar.HoursPerDay + " days", now);
                }
                else _unsownSince.Remove(b.id);
                continue;   // fields are "built" by sowing
            }

            if (b.isConstructed || b.demolish) { _siteProgress.Remove(b.id); _siteSince.Remove(b.id); _waitingSince.Remove(b.id); continue; }

            if (b.awaitingMaterials)
            {
                long since = SinceOf(_waitingSince, b.id, now);
                if (now - since >= Cfg.waitingSiteDays * GameCalendar.HoursPerDay)
                    Seen("site.waiting:" + b.id, "site.waiting", LogLevel.Info, About.Building(b.id).At(b.position),
                         "The " + b.name + " site at " + b.position + " has waited " + (now - since) / GameCalendar.HoursPerDay
                         + " days for materials (" + Lacking(b) + ")", now);
                _siteSince.Remove(b.id);
                continue;
            }
            _waitingSince.Remove(b.id);

            float progress;
            if (!_siteProgress.TryGetValue(b.id, out progress) || b.constructionProgress > progress + 1e-6f)
            {
                _siteProgress[b.id] = b.constructionProgress;
                _siteSince[b.id] = now;
            }
            else if (now - _siteSince[b.id] >= Cfg.stalledSiteDays * GameCalendar.HoursPerDay)
            {
                string why = _ctx.Construction.NeedsClearing(b) ? "trees or stumps still on it" : "materials there, nobody builds";
                Seen("site.stalled:" + b.id, "site.stalled", LogLevel.Warning, About.Building(b.id).At(b.position),
                     "The " + b.name + " site at " + b.position + " has not progressed for "
                     + (now - _siteSince[b.id]) / GameCalendar.HoursPerDay + " days (" + (b.constructionProgress * 100f).ToString("F0") + " %, " + why + ")", now);
            }
        }
    }

    // Once a day: every tile's resources.
    void CheckTiles()
    {
        int bad = 0; GridPos first = GridPos.Zero;
        for (int x = 0; x < _ctx.Grid.Width; x++)
            for (int y = 0; y < _ctx.Grid.Height; y++)
                foreach (var r in _ctx.Grid.GetTile(x, y).resources)
                    if (Invalid(r.quantity) || r.quantity < -0.01f)
                    {
                        if (bad == 0) first = new GridPos(x, y);
                        bad++;
                    }
        if (bad > 0)
            Seen("value.invalid:tiles", "value.invalid", LogLevel.Error, About.Tile(first),
                 bad + " resources on the map have an invalid amount (first at " + first + ")", _ctx.Calendar.TotalHours);
    }

    // ── Issue bookkeeping ────────────────────────────────────────────────────

    void Seen(string key, string code, LogLevel level, About about, string text, long now)
    {
        Issue i;
        if (!_issues.TryGetValue(key, out i))
        {
            i = new Issue { code = code, level = level, about = about, text = text, since = now, lastReported = now };
            _issues[key] = i;
            Log.Report(level, code, about, text);
        }
        else
        {
            i.text = text; i.about = about; i.level = level;
            if (now - i.lastReported >= Cfg.remindEveryHours)
            {
                i.lastReported = now;
                Log.Report(level, code, about, "Still: " + text + " (for " + (now - i.since) + " h)");
            }
        }
        i.lastSeen = now;
    }

    void Settle(long now)
    {
        List<string> gone = null;
        foreach (var kv in _issues)
            if (now - kv.Value.lastSeen >= Math.Max(1, Cfg.resolveAfterHours)) { if (gone == null) gone = new List<string>(); gone.Add(kv.Key); }
        if (gone == null) return;
        foreach (var key in gone)
        {
            var i = _issues[key];
            _issues.Remove(key);
            Log.Report(LogLevel.Info, i.code + ".resolved", i.about, "Resolved after " + (i.lastSeen - i.since) + " h: " + i.text);
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    static void Count(Dictionary<int, int> d, int key)
    {
        int n; d.TryGetValue(key, out n); d[key] = n + 1;
    }

    static long SinceOf(Dictionary<int, long> d, int key, long now)
    {
        long since;
        if (!d.TryGetValue(key, out since)) { since = now; d[key] = now; }
        return since;
    }

    static bool Holds(Character c, int taskId)
    {
        if (c.Brain == null) return false;
        var a = c.Brain.ActiveTask;
        if (a != null && a.id == taskId) return true;
        foreach (var p in c.Brain.PausedTasks) if (p.id == taskId) return true;
        return false;
    }

    bool AnyoneCanDo(GameTask t)
    {
        foreach (var c in _ctx.Tribe.Members)
            if (c.IsAlive && _ctx.Tasks.CanDo(t, c.Sheet)) return true;
        return false;
    }

    string Name(int creatureId)
    {
        var s = _ctx.Tribe.FindAnyone(creatureId);
        return s != null ? s.FullName : "#" + creatureId;
    }

    static string Describe(GameTask t)
    {
        string label = string.IsNullOrEmpty(t.label) ? t.kind.ToString() : t.label;
        return (t.id >= 0 ? "#" + t.id + " " : "") + "\"" + label + "\" (" + t.kind + ", " + t.status + ")";
    }

    static string StepOf(Character c)
    {
        var step = c.Brain != null ? c.Brain.CurrentTask : null;
        return step != null ? "step " + step.kind + " at " + step.target : "no step";
    }

    float FoodInStore()
    {
        float sum = 0f;
        foreach (var item in _ctx.Config.FoodsByNutrition) sum += _ctx.Goods.Amount(item.parsedType);
        return sum;
    }

    static string TopKinds(IList<GameTask> board)
    {
        var counts = new Dictionary<GameTaskKind, int>();
        foreach (var t in board) { int n; counts.TryGetValue(t.kind, out n); counts[t.kind] = n + 1; }
        var list = new List<KeyValuePair<GameTaskKind, int>>(counts);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        var parts = new List<string>();
        for (int i = 0; i < list.Count && i < 3; i++) parts.Add(list[i].Value + " " + list[i].Key);
        return string.Join(", ", parts.ToArray());
    }

    string Lacking(BuildingData b)
    {
        var parts = new List<string>();
        foreach (var kv in _ctx.Construction.Lacking(b)) parts.Add(kv.Value.ToString("F0") + " " + kv.Key);
        return parts.Count > 0 ? "lacking " + string.Join(", ", parts.ToArray()) : "nothing lacking";
    }

    static bool Invalid(float v) { return float.IsNaN(v) || float.IsInfinity(v); }

    string BadValues(Character c)
    {
        var s = c.Sheet;
        var bad = new List<string>();
        if (Invalid(s.Hunger) || s.Hunger < -0.01f) bad.Add("hunger " + s.Hunger);
        if (Invalid(s.Thirst) || s.Thirst < -0.01f) bad.Add("thirst " + s.Thirst);
        if (s.CurrentHP > s.MaxHP) bad.Add("health " + s.CurrentHP + " of " + s.MaxHP);
        if (Invalid(c.Body.WorldX) || Invalid(c.Body.WorldY)) bad.Add("position " + c.Body.WorldX + ", " + c.Body.WorldY);
        else if (_ctx.Grid.GetTile(c.Body.TilePosition) == null) bad.Add("off the map at " + c.Body.TilePosition);
        if (c.Brain != null)
            foreach (var kv in c.Brain.Cargo.All)
                if (Invalid(kv.Value) || kv.Value < -0.01f) bad.Add("carrying " + kv.Value + " " + kv.Key);
        return bad.Count > 0 ? string.Join(", ", bad.ToArray()) : null;
    }

    static string BadStock(BuildingData b)
    {
        var bad = new List<string>();
        foreach (var kv in b.storage)
            if (Invalid(kv.Value) || kv.Value < -0.01f) bad.Add(kv.Key + " " + kv.Value);
        if (Invalid(b.constructionProgress)) bad.Add("progress " + b.constructionProgress);
        if (Invalid(b.spoiled) || b.spoiled < -0.01f) bad.Add("spoiled " + b.spoiled);
        return bad.Count > 0 ? string.Join(", ", bad.ToArray()) : null;
    }
}
