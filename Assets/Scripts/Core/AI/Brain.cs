using System;
using System.Collections.Generic;

/// <summary>
/// Decision-making for one character. Everything it does is a GameTask with a
/// priority and a timing — work, recreation (free time) or day-round
/// (individuals.json "tasks"). When it decides — once per game hour,
/// or sooner when asked — the candidates whose timing allows it now are tried
/// highest priority first and the first that can start wins:
///
///   its needs and routine: alarm (only after an alarming wake-up), eat,
///   sleep, work, unload, chat, wander, idle — each a behaviour that starts a step;
///   the best task on the tribe's TaskBoard it may do (orders, carrying a
///   child), at its score (BoardBehaviour, TaskBoard.Score);
///   the task it last put aside (Agenda), resumed where it was left.
///
/// A step (BrainTask) is a walk and an action. Each tick the brain checks
/// whether the walk has ended at its target and, if so, completes the step.
/// An action takes the rest of the hour.
///
/// Every hour, someone hungry with packed meals eats them on the way, without
/// stopping what they are doing (FoodBehaviour.SnackOnTheWay); an urgent need (hunger below tasks.urgentHunger, rest below
/// tasks.urgentRest) whose priority beats the active task's by
/// tasks.preemptMargin interrupts it: the walk stops, the task is paused in
/// the Agenda and resumed later.
///
/// Everything the brain knows is plain data (see Capture/Restore), so a
/// character can be saved and loaded at any moment.
/// </summary>
public class Brain
{
    /// Something the brain can decide to do: a behaviour or the board.
    sealed class TaskSource
    {
        public GameTaskKind Kind;
        public TaskOrigin   Origin;
        public Func<TaskTiming> Timing;   // when it may be done (board tasks check their own)
        public Func<float>  Priority;     // when deciding
        public Func<float>  Urgency;      // when interrupting (NegativeInfinity = never)
        public Func<bool>   Applies;      // may be tried at all now
        public Func<bool>   TryStart;
        public Func<GameTask> Started;    // the task to make active (board tasks), or null for a new one
    }

    private readonly BrainAgent      _agent;
    private readonly AlarmBehaviour  _alarm;
    private readonly FoodBehaviour   _food;
    private readonly WaterBehaviour  _water;
    private readonly SleepBehaviour  _sleep;
    private readonly HomeBehaviour   _home;
    private readonly WorkBehaviour   _work;
    private readonly WanderBehaviour _wander;
    private readonly BoardBehaviour  _board;
    private readonly IdleBehaviour   _idle;
    private readonly Agenda          _agenda = new Agenda();
    private readonly List<TaskSource> _sources;
    private readonly TaskSource       _boardSource;

    public Brain(CharacterSheet sheet, ICharacterBody body, SimulationContext sim)
    {
        _agent  = new BrainAgent(sheet, body, sim);
        _alarm  = new AlarmBehaviour(_agent);
        _food   = new FoodBehaviour(_agent);
        _water  = new WaterBehaviour(_agent);
        _sleep  = new SleepBehaviour(_agent);
        _home   = new HomeBehaviour(_agent);
        _work   = new WorkBehaviour(_agent);
        _board  = new BoardBehaviour(_agent, _work, _home, _water);
        _idle   = new IdleBehaviour(_agent);
        _wander = new WanderBehaviour(_agent, _idle);

        Func<TasksConfig> cfg = () => _agent.Config.tasks;
        Func<TaskTimingConfig> tm = () => _agent.Config.tasks.timing;
        Func<float> never = () => float.NegativeInfinity;
        Func<bool> always = () => true;
        Func<bool> notCarryAge = () => !sim.Carrying.IsCarryAge(sheet);   // little ones only eat and sleep
        Func<bool> worksAge = () => sheet.IsAdult || sheet.age >= sim.Config.Individuals.labour.childWorkAge;   // little children don't work
        _boardSource = new TaskSource { Kind = GameTaskKind.None, Timing = () => TaskTiming.DayRound, Origin = TaskOrigin.System,   // board tasks bring their own
                                        Priority = _board.Priority, Urgency = never,
                                        Applies = always, TryStart = _board.TryStart, Started = () => _board.Started };
        _sources = new List<TaskSource>
        {
            new TaskSource { Kind = GameTaskKind.Alarm, Timing = () => tm().alarmTiming, Origin = TaskOrigin.Need,
                             Priority = () => cfg().priorities.alarm, Urgency = never,
                             Applies = () => _alarm.IsActive, TryStart = _alarm.TryStart },
            new TaskSource { Kind = GameTaskKind.Eat, Timing = () => tm().eatTiming, Origin = TaskOrigin.Need,
                             Priority = () => cfg().priorities.eat,
                             Urgency = () => _agent.Sheet.Hunger < cfg().urgentHunger ? cfg().priorities.eat : float.NegativeInfinity,
                             Applies = always, TryStart = _food.TryStart },
            new TaskSource { Kind = GameTaskKind.Drink, Timing = () => tm().eatTiming, Origin = TaskOrigin.Need,
                             Priority = () => cfg().priorities.eat,
                             Urgency = () => _water.IsUrgent ? cfg().priorities.eat : float.NegativeInfinity,
                             Applies = () => _water.Wants, TryStart = _water.TryStart },
            new TaskSource { Kind = GameTaskKind.Sleep, Timing = () => tm().sleepTiming, Origin = TaskOrigin.Need,
                             Priority = () => cfg().priorities.sleep,
                             Urgency = () => _agent.Sheet.Rest < cfg().urgentRest ? cfg().priorities.sleep : float.NegativeInfinity,
                             Applies = always, TryStart = _sleep.TryStart },
            _boardSource,
            new TaskSource { Kind = GameTaskKind.Work, Timing = () => tm().workTiming, Origin = TaskOrigin.Routine,
                             Priority = () => cfg().priorities.work, Urgency = never,
                             Applies = worksAge, TryStart = _work.TryStart },
            new TaskSource { Kind = GameTaskKind.Unload, Timing = () => tm().unloadTiming, Origin = TaskOrigin.Routine,
                             Priority = () => cfg().priorities.work, Urgency = never,
                             Applies = () => _work.NeedsUnloading, TryStart = _work.TryHaul },
            new TaskSource { Kind = GameTaskKind.Chat, Timing = () => tm().chatTiming, Origin = TaskOrigin.Routine,
                             Priority = () => cfg().priorities.chat, Urgency = never,
                             Applies = () => notCarryAge() && _idle.WantsToChat, TryStart = _idle.TryChat },
            new TaskSource { Kind = GameTaskKind.Wander, Timing = () => tm().wanderTiming, Origin = TaskOrigin.Routine,
                             Priority = () => cfg().priorities.wander, Urgency = never,
                             Applies = notCarryAge, TryStart = _wander.TryStart },
            new TaskSource { Kind = GameTaskKind.Idle, Timing = () => tm().idleTiming, Origin = TaskOrigin.Routine,
                             Priority = () => cfg().priorities.idle, Urgency = never,
                             Applies = notCarryAge, TryStart = _idle.TryLoiter },
        };
    }

    public BrainState State         { get { return _agent.State; } }
    public BrainTask  CurrentTask   { get { return _agent.CurrentTask; } }
    public GameTask   ActiveTask    { get { return _agenda.Active; } }
    public IList<GameTask> PausedTasks { get { return _agenda.Paused; } }
    public bool       IsSleeping    { get { return _sleep.IsSleeping; } }
    public Cargo      Cargo         { get { return _agent.Cargo; } }
    public Cargo      Meals         { get { return _agent.Meals; } }
    public float      JobHoursToday { get { return _agent.JobHoursToday; } }

    // Carrying, for the HUD
    public float LoadKg      { get { return _agent.LoadKg; } }
    public float LoadLitres  { get { return _agent.LoadLitres; } }
    public float LimitKg     { get { return _agent.LimitKg; } }
    public float LimitLitres { get { return _agent.LimitLitres; } }

    /// What last woke this character (Description is null if never woken).
    public Stimulus LastWakeCause { get; private set; }

    // ── Ticks ─────────────────────────────────────────────────────────────────

    public void OnHour()
    {
        if (!_agent.Sheet.isAlive) { _sleep.Stop(); return; }
        if (InFight) return;

        if (_sleep.IsSleeping)
        {
            _sleep.SleepOneHour();
            return;
        }
        ReleaseAll(_agenda.DropStale(_agent.Now, Math.Max(1, _agent.Config.tasks.pausedHours)));
        if (CollapseIfExhausted()) return;
        _food.SnackOnTheWay();
        InterruptIfUrgent();
        _agent.RequestDecision();
    }

    /// Rest at sleep.collapseAtRest or below: pass out on the spot — any walk
    /// stops (the task is put aside), no search for a warm place, no restlessness.
    bool CollapseIfExhausted()
    {
        if (_agent.Sheet.IsCarried || _agent.Sheet.Rest > _agent.Config.sleep.collapseAtRest) return false;
        DropEverything();
        _sleep.LieDownHereOrNearby();   // on someone else's tile: staggers to the next free one
        _agenda.SetActive(new GameTask { kind = GameTaskKind.Sleep, origin = TaskOrigin.Need,
                                         priority = _agent.Config.tasks.priorities.sleep,
                                         timing = _agent.Config.tasks.timing.sleepTiming, createdHour = _agent.Now });
        _agent.Note(LogCategory.Life, "person.collapse", _agent.Sheet.FullName + " collapses from exhaustion.");
        return true;
    }

    /// Stop walking and working on the spot; what is worth coming back to is put aside.
    void DropEverything()
    {
        var active = _agenda.Active;
        var step   = _agent.CurrentTask;
        _agent.Body.StopMoving();
        _agent.ClearTask();
        if (active != null && step != null && IsResumable(step))
        {
            active.Step = step;
            ReleaseAll(new[] { _agenda.PauseActive(_agent.Now, _agent.Config.tasks.maxPaused) });
        }
        else ReleaseAll(new[] { _agenda.EndActive(GameTaskStatus.Cancelled) });
    }

    // ── Fights ───────────────────────────────────────────────────────────────

    /// FightSystem has taken over: it moves them, and the brain decides nothing.
    public bool InFight
    {
        get { var s = _agent.State; return s == BrainState.Fighting || s == BrainState.Fleeing || s == BrainState.Unconscious; }
    }

    public void JoinFight(BrainState state)
    {
        _sleep.Stop();
        _alarm.Cancel();
        DropEverything();
        _agent.SetState(state);
    }

    public void SetFightState(BrainState state) { _agent.SetState(state); }

    /// It is over: decide for yourself again.
    public void LeaveFight()
    {
        _agent.SetState(BrainState.Idle);
        _agent.RequestDecision();
    }

    /// An urgent need beats the active task by the margin: pause it.
    void InterruptIfUrgent()
    {
        var active = _agenda.Active;
        if (active == null || _agent.CurrentTask == null) return;   // nothing in progress

        float urgent = float.NegativeInfinity;
        foreach (var src in _sources) urgent = Math.Max(urgent, src.Urgency());
        if (urgent <= active.priority + _agent.Config.tasks.preemptMargin) return;

        var step = _agent.CurrentTask;
        _agent.Body.StopMoving();
        _agent.ClearTask();
        _agent.SetState(BrainState.Idle);
        if (IsResumable(step))
        {
            active.Step = step;
            ReleaseAll(new[] { _agenda.PauseActive(_agent.Now, _agent.Config.tasks.maxPaused) });
            _agent.Note(LogCategory.Work, "task.put-aside", _agent.Sheet.FullName + " puts aside: " + Describe(active) + ".");
        }
        else ReleaseAll(new[] { _agenda.EndActive(GameTaskStatus.Cancelled) });
    }

    /// Steps worth coming back to (carrying, building, working a recipe).
    static bool IsResumable(BrainTask step)
    {
        switch (step.kind)
        {
            case TaskKind.Gather: case TaskKind.Build: case TaskKind.Haul:
            case TaskKind.Process: case TaskKind.FetchSupplies: case TaskKind.StockHome:
            case TaskKind.Sow: case TaskKind.Clean: case TaskKind.FetchWater: case TaskKind.PourWater: case TaskKind.DigStump:
            case TaskKind.TakeBody: case TaskKind.Bury: case TaskKind.Carve:
                return true;
            default:
                return false;
        }
    }

    static string Describe(GameTask t)
    {
        return t.Step != null ? t.Step.ToString() : t.ToString();
    }

    /// Called every tick: finish an arrived task, then decide if due and free.
    public void Update()
    {
        if (!_agent.Sheet.isAlive) return;
        _agent.UpdateLoadSpeed();
        if (InFight) { _agent.Body.SpeedFactor *= _agent.Sim.Config.Dungeon.fights.haste; return; }   // FightSystem moves them
        _agent.CountWorkMinute();
        StopJobWalkAtEndOfDay();

        var finished = _agent.TakeFinishedTask();
        if (finished != null && _agent.Body.TilePosition == finished.target) Complete(finished);

        if (!_agent.DecisionPending) return;
        if (_agent.Body.IsBusy) return;   // let the current walk or activity finish

        _agent.ConsumeDecision();
        Decide();
    }

    /// The day's job hours are up: abandon a walk to gather or build (a haul
    /// still finishes) and decide again.
    void StopJobWalkAtEndOfDay()
    {
        var task = _agent.CurrentTask;
        if (task == null || !_agent.DoneWithJobForToday) return;
        if (_agenda.Active != null && _agenda.Active.origin == TaskOrigin.Player) return;   // orders aren't job hours
        if (task.kind != TaskKind.Gather && task.kind != TaskKind.Build) return;
        _agent.Body.StopMoving();
        _agent.ClearTask();
        _agent.SetState(BrainState.Idle);
        ReleaseAll(new[] { _agenda.EndActive(GameTaskStatus.Done) });   // others may take the board task now
        _agent.RequestDecision();
    }

    /// Try the candidates, highest priority first; the first that starts wins.
    /// On equal priority the paused task comes first, then the sources in list order.
    void Decide()
    {
        var previous = _agenda.EndActive(GameTaskStatus.Done);

        var paused = _agenda.TopPaused;
        bool pausedTried = paused == null;
        var order = new List<TaskSource>();
        foreach (var src in _sources) if (_agent.TimingAllows(src.Timing()) && src.Applies()) order.Add(src);
        var prio = new Dictionary<TaskSource, float>();
        foreach (var src in order) prio[src] = src.Priority();
        StableSortDescending(order, prio);

        for (int i = 0; i < order.Count; i++)
        {
            var src = order[i];
            if (!pausedTried && paused.priority >= prio[src])
            {
                pausedTried = true;
                if (TryResume()) { LetGo(previous, _agenda.Active); return; }
            }
            if (!src.TryStart())
            {
                if (src == _boardSource) RequeueBoard(order, prio, i);   // the next board task gets its turn
                continue;
            }
            var started = src.Started != null ? src.Started() : null;
            _agenda.SetActive(started ?? new GameTask
            {
                kind = src.Kind, origin = src.Origin, priority = prio[src], timing = src.Timing(),
                createdHour = _agent.Now, Step = _agent.CurrentTask
            });
            LetGo(previous, _agenda.Active);
            return;
        }
        if (!pausedTried && TryResume()) { LetGo(previous, _agenda.Active); return; }
        _agent.SetState(BrainState.Idle);   // nothing started: not working (doesn't count as job hours)
        LetGo(previous, null);
    }

    /// The best board task could not be started (e.g. nothing to gather in
    /// reach): put the board back in line at the next best task's score, so
    /// one stuck task doesn't hide the others.
    void RequeueBoard(List<TaskSource> order, Dictionary<TaskSource, float> prio, int at)
    {
        float next = _board.SkipCandidate();
        if (float.IsNegativeInfinity(next)) return;
        prio[_boardSource] = next;
        int pos = at + 1;
        while (pos < order.Count && prio[order[pos]] >= next) pos++;
        order.Insert(pos, _boardSource);
    }

    /// The board task done last is not taken up again: keep the claim only
    /// while a short need (eating, drinking, an alarm) comes first; otherwise
    /// let others have it — also over a night's sleep, which is no short
    /// break. Once something else is under way, every board task still
    /// claimed but neither active nor put aside goes back on the board, also
    /// one kept over a meal and not taken up again (SimulationMonitor
    /// reported those as task.stale-claim).
    void LetGo(GameTask previous, GameTask now)
    {
        if (now != null && now.origin == TaskOrigin.Need && now.kind != GameTaskKind.Sleep) return;
        int me = _agent.Sheet.id;
        foreach (var t in new List<GameTask>(_agent.Sim.Tasks.All))
        {
            if (t.assigneeId != me || t.status != GameTaskStatus.Active) continue;
            if (now != null && now.id == t.id) continue;
            if (IsPaused(t.id)) continue;
            _agent.Sim.Tasks.Release(t);
        }
    }

    bool IsPaused(int taskId)
    {
        foreach (var p in _agenda.Paused) if (p.id == taskId) return true;
        return false;
    }

    /// Paused or dropped board tasks go back on the board for others.
    void ReleaseAll(IEnumerable<GameTask> dropped)
    {
        foreach (var d in dropped)
        {
            if (d == null || d.id < 0) continue;
            var t = _agent.Sim.Tasks.Find(d.id);
            if (t != null) _agent.Sim.Tasks.Release(t);
        }
    }

    static void StableSortDescending(List<TaskSource> list, Dictionary<TaskSource, float> prio)
    {
        for (int i = 1; i < list.Count; i++)
            for (int j = i; j > 0 && prio[list[j]] > prio[list[j - 1]]; j--)
            {
                var t = list[j]; list[j] = list[j - 1]; list[j - 1] = t;
            }
    }

    /// Take the top paused task off the agenda and walk its step again.
    bool TryResume()
    {
        var task = _agenda.PopPaused();
        if (task == null || task.Step == null) return false;
        if (!_agent.TimingAllows(task.timing)) { _agenda.PushBack(task); return false; }   // not now: keep it
        if (task.id >= 0)
        {
            var onBoard = _agent.Sim.Tasks.Find(task.id);
            if (onBoard == null || !_agent.Sim.Tasks.CanDo(onBoard, _agent.Sheet)) return false;   // done or taken meanwhile
            _agent.Sim.Tasks.Claim(onBoard, _agent.Sheet.id);
        }
        if (!_agent.StartTask(task.Step, rememberIfUnreachable: false))
        {
            task.status = GameTaskStatus.Failed;
            ReleaseAll(new[] { task });
            return false;
        }
        _agent.SetState(BrainTask.StateFor(task.Step.kind, task.origin));
        _agenda.SetActive(task);
        _agent.Note(LogCategory.Work, "task.resumed", _agent.Sheet.FullName + " goes back to: " + Describe(task) + ".");
        return true;
    }


    void Complete(BrainTask task)
    {
        var active = _agenda.Active;
        if (active != null && active.id >= 0) { _board.Complete(active, task); return; }

        switch (task.kind)
        {
            case TaskKind.Forage:  _food.CompleteForage();     break;
            case TaskKind.Gather:  _work.CompleteGather(task); break;
            case TaskKind.Build:   _work.CompleteBuild(task);  break;
            case TaskKind.SleepAt: _sleep.LieDownHereOrNearby(); break;
            case TaskKind.Shake:   _alarm.CompleteShake(task); break;
            case TaskKind.EatAtHome: _food.CompleteEatAtHome(task); break;
            case TaskKind.EatAt:     _food.CompleteEatAt(task);     break;
            case TaskKind.StockHome: _home.CompleteStockHome(task); break;
            case TaskKind.Haul:      _work.CompleteHaul(task);      break;
            case TaskKind.FetchSupplies: _home.CompleteFetch(task); break;
            case TaskKind.Process:   _work.CompleteProcess(task);   break;
            case TaskKind.Chat:      _idle.CompleteChat(task);      break;
            case TaskKind.DrawWater: _water.CompleteDraw(task);     break;
            // Wander / None: arriving is the whole point.
        }
    }

    /// Picked up to be carried: stop sleeping, walking and any task.
    public void OnPickedUp()
    {
        ReleaseAll(_agenda.Clear());
        _sleep.Stop();
        _alarm.Cancel();
        _agent.ClearTask();
        _agent.Body.StopMoving();
        _agent.SetState(BrainState.Idle);
    }

    /// Put down: decide for yourself again.
    public void OnPutDown() { _agent.RequestDecision(); }

    public void OnDeath()
    {
        ReleaseAll(_agenda.Clear());
        _sleep.Stop();
        _alarm.Cancel();
        _agent.ClearTask();
    }

    // ── Being woken ───────────────────────────────────────────────────────────

    /// Called by SensoryWorld once a stimulus is strong enough. False if not asleep.
    public bool WakeUp(Stimulus cause)
    {
        if (!_sleep.IsSleeping || !_agent.Sheet.isAlive) return false;

        _sleep.WakeUp();
        LastWakeCause = cause;
        _agent.RequestDecision();
        _agent.SetState(BrainState.Idle);
        if (cause.Alarming) _alarm.Trigger();

        _agent.Note(LogCategory.Life, "person.woken", _agent.Sheet.FullName + " was woken by " + cause.Description + ".");
        return true;
    }

    // ── Persistence ──────────────────────────────────────────────────────────

    public BrainSnapshot Capture()
    {
        var s = new BrainSnapshot();
        _agent.CaptureInto(s);
        _sleep.CaptureInto(s);
        _alarm.CaptureInto(s);
        _agenda.CaptureInto(s);
        s.hasLastWakeCause = LastWakeCause.Description != null;
        s.lastWakeCause    = LastWakeCause;
        return s;
    }

    public void Restore(BrainSnapshot s)
    {
        _agent.RestoreFrom(s);
        _sleep.RestoreFrom(s);
        _alarm.RestoreFrom(s);
        _agenda.RestoreFrom(s);
        LastWakeCause = s.hasLastWakeCause ? s.lastWakeCause : default(Stimulus);
    }
}
