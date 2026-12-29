using System;

/// <summary>
/// During work hours: do the character's job — a Gather task for its
/// resource; jobs without one (carpenter, butcher, farmer) help with the idle
/// tasks (foraging, wood). What buildings need — sites to build, materials,
/// workshop hours, stock to fill — comes from the TaskBoard (BuildingTasks,
/// BoardBehaviour), which uses the step helpers here (TryGatherFor,
/// TryProcessAt, TryHaul, Complete*). Work is noisy — see gatherNoise / workNoise.
///
/// People with a job work labour.jobHoursPerDay hours a day (counted by
/// BrainAgent while working, building or hauling), then have the rest of the
/// day off. People without a job help out whenever it is work time.
///
/// Harvest goes into the character's cargo when a finished stockpile takes
/// it; once the load is full (or the day's hours are done) it is carried to
/// the nearest such stockpile with room (a Haul task). Harvest no finished
/// stockpile takes is dropped on the ground where it was gathered, for later
/// (GroundGoods). A resource whose stockpiles are full — counting what still
/// waits on the ground — isn't gathered: hunters stop hunting game while the
/// butchery is full. Berries and meat are also only
/// gathered up to their share of the food, and meat only while it would be
/// eaten before it spoils (FoodSupply).
/// </summary>
public class WorkBehaviour : IBrainBehaviour
{
    private readonly BrainAgent _a;

    public WorkBehaviour(BrainAgent agent) { _a = agent; }

    public bool TryStart()
    {
        var cfg = _a.Config;
        if (!cfg.schedule.IsWorkTime(_a.Hour)) return false;   // (after work, Unload hands in the load)

        // A full load — or a finished day — goes to the stockpile first.
        if (!_a.Cargo.IsEmpty && (_a.IsLoaded || _a.DoneWithJobForToday) && TryHaul()) return true;
        if (_a.DoneWithJobForToday) return false;

        _a.SetState(BrainState.Working);

        switch (_a.Sheet.currentJob)
        {
            case JobType.Carpenter:
                break;   // sites and materials come from the task board; otherwise help gather

            default:
                var task = FindJobTask(_a.Sheet.currentJob);
                if (task != null && TryGather(task)) return true;
                break;
        }

        foreach (var idle in cfg.idleTasks)
            if (TryGather(idle)) return true;

        // Nothing to gather: hand in what we carry rather than stand around.
        return !_a.Cargo.IsEmpty && TryHaul();
    }

    JobTaskConfig FindJobTask(JobType job)
    {
        foreach (var t in _a.Config.jobs)
            if (t.parsedJob == job) return t;
        return null;
    }

    bool TryGather(JobTaskConfig job)
    {
        var resource = job.parsedResource;
        var skill    = job.parsedSkill;
        if (!Wanted(resource)) return false;
        return _a.TryWalkToResource(resource, _a.Config.gathering.searchRadius,
                                    at => BrainTask.Gather(at, resource, skill),
                                    tile => FitsInDay(tile.Position, resource),
                                    (tile, walk) => FitsInDay(walk, tile.Position, resource));
    }

    /// Worth gathering now? Not if the tribe has its share of this food
    /// already, or more meat than it eats before it spoils (FoodSupply); not
    /// if the stockpiles that take it are full, counting what still waits to
    /// be carried in (the settlers' goods, goods on the ground) and what this
    /// one carries — a hunter stops hunting game while the butchery's stock is
    /// full. What no finished stockpile takes is always wanted (it is dropped
    /// on the ground).
    public bool Wanted(ResourceType resource)
    {
        if (!_a.Sim.Food.Wanted(resource)) return false;
        var piles = _a.Sim.Stockpiles;
        if (!piles.AnyTakes(resource)) return true;
        if (_a.RoomFor(resource) <= 0f) return false;   // can't carry any more
        float room = piles.TotalRoom(resource);
        if (room >= float.MaxValue) return true;
        return room - _a.Sim.Goods.Waiting(resource) - _a.Cargo.Get(resource) > Cargo.Epsilon;
    }

    /// Where a load of this is carried: the nearest stockpile with room.
    /// Null: it's dropped where it was gathered.
    BuildingData DropPoint(ResourceType resource, GridPos from)
    {
        return _a.Sim.Stockpiles.NearestFor(resource, from);
    }

    /// As FitsInDay, with the real walking hours of the path just planned.
    bool FitsInDay(float walkHours, GridPos site, ResourceType resource)
    {
        float hours = walkHours + 1f;
        var drop = DropPoint(resource, site);
        if (drop != null) hours += _a.WalkHours(site, drop.position);
        return hours <= _a.JobHoursLeft;
    }

    /// Walk there, one hour's work, and (if the harvest is carried) the walk
    /// on to the stockpile — all within the work hours left today (for people
    /// with a job: their job hours)?
    public bool FitsInDay(GridPos site, ResourceType resource)
    {
        float left = _a.JobHoursLeft;
        float hours = _a.WalkHours(_a.Body.TilePosition, site) + 1f;
        var drop = DropPoint(resource, site);
        if (drop != null) hours += _a.WalkHours(site, drop.position);
        return hours <= left;
    }

    public bool FitsInDay(GridPos site)
    {
        return _a.WalkHours(_a.Body.TilePosition, site) + 1f <= _a.JobHoursLeft;
    }

    /// Gather task finished: harvest into the cargo, for a finished stockpile
    /// that takes it — or, with none, dropped on the ground right here (before
    /// there is a camp fire: into the settlers' goods at hand). Returns the
    /// amount gathered.
    public float CompleteGather(BrainTask task)
    {
        var sim  = _a.Sim;
        bool carry = sim.Stockpiles.AnyTakes(task.resource);

        float efficiency = GatheringRules.SkillEfficiency(_a.Sheet, task.skill, _a.Config.gathering)
                         * GatheringRules.ToolEfficiency(_a.Sheet, task.resource, sim.Config);
        float gathered = _a.Gather(task.resource, efficiency, carry ? _a.RoomFor(task.resource) : float.MaxValue);
        if (gathered <= 0f) return 0f;

        if (carry)                _a.Cargo.Add(task.resource, gathered);
        else if (sim.Goods.AtHand) sim.Dump.Add(task.resource, gathered);
        else                      sim.Ground.Drop(_a.Body.TilePosition, task.resource, gathered);

        _a.Note(LogCategory.Work, "work.gathered", _a.Sheet.FullName + " gathered " + gathered.ToString("F1") + "x " + task.resource + ".");
        _a.MakeNoise(sim.Config.GetItem(task.resource).gatherNoise,
                     "the sound of " + _a.Sheet.firstName + " gathering " + task.resource);
        return gathered;
    }

    /// The next planned building lacks something: go and get it (largest lack first).
    /// Walk to the nearest tile with this resource that fits in the hours left
    /// (a Supply task: material for the next building, game for the butchery).
    /// `far`: building material may lie further off. Getting there and an hour's
    /// work must still fit the job hours, but the way home may take the evening,
    /// until gathering.farTripHomeBy (clay 50 tiles away was never fetched, so
    /// a village had one hut for good).
    public bool TryGatherFor(ResourceType type, bool far = false)
    {
        if (!Wanted(type)) return false;
        var item  = _a.Sim.Config.GetItem(type);
        var skill = item.hasGatherSkill ? item.parsedGatherSkill : SkillType.Foraging;
        _a.SetState(BrainState.Working);
        return _a.TryWalkToResource(type, _a.Config.gathering.searchRadius,
                                    at => BrainTask.Gather(at, type, skill), tile => FitsInDay(tile.Position, type) || (far && FitsUntilEvening(_a.WalkHours(_a.Body.TilePosition, tile.Position), tile.Position, type)),
                                    (tile, walk) => FitsInDay(walk, tile.Position, type) || (far && FitsUntilEvening(walk, tile.Position, type)));
    }

    bool FitsUntilEvening(float walkHours, GridPos site, ResourceType resource)
    {
        if (walkHours + 1f > _a.JobHoursLeft) return false;
        float now  = _a.Hour + _a.Sim.Calendar.Minute / (float)GameCalendar.MinutesPerHour;
        var   drop = DropPoint(resource, site);
        // The way back is about as long as the way there, if they come from the camp; never shorter than straight.
        float back = drop != null ? _a.WalkHours(site, drop.position) : 0f;
        return now + walkHours + 1f + back * 1.2f <= _a.Config.gathering.farTripHomeBy;
    }

    // ── Workshops ────────────────────────────────────────────────────────────

    /// An hour at this workshop (a Process task), if one of its recipes for
    /// this job has input.
    public bool TryProcessAt(BuildingData shop)
    {
        var sim = _a.Sim;
        if (shop == null || !shop.isConstructed) return false;
        foreach (var r in sim.Config.RecipesAt(shop.buildingType))
        {
            if (!r.hasWorker || r.parsedWorker != _a.Sheet.currentJob) continue;
            if (r.woodPerInput > 0f && shop.GetStored(ResourceType.Wood) <= 0f) continue;
            if (InputAt(shop, r.parsedInput) <= 0f) continue;
            if (!_a.StartTask(BrainTask.Process(shop.position, shop.id, 1f), rememberIfUnreachable: false)) continue;
            _a.SetState(BrainState.Working);
            return true;
        }
        return false;
    }

    float InputAt(BuildingData shop, ResourceType input) { return _a.Sim.BuildingTasks.InputAt(shop, input); }

    /// Process task finished: an hour's work on this workshop's recipes for
    /// this job — input (and firewood) from the workshop's own stock; output
    /// kept there for its worker to carry to a stockpile (the butcher's meat
    /// to the food pile), else carried by the worker, else put on the ground.
    public void CompleteProcess(BrainTask task)
    {
        var sim  = _a.Sim;
        var shop = sim.Grid.GetBuilding(task.buildingId);
        if (shop == null || !shop.isConstructed) return;

        foreach (var r in sim.Config.RecipesAt(shop.buildingType))
        {
            if (!r.hasWorker || r.parsedWorker != _a.Sheet.currentJob) continue;
            float eff   = ProductionRules.Efficiency(r, _a.Sheet, sim.Config) * task.hours;
            float input = ProductionRules.InputForHour(r, eff, InputAt(shop, r.parsedInput),
                                                       shop.GetStored(ResourceType.Wood));
            bool keep   = sim.Stockpiles.IsWorkshopStore(shop);      // output waits at the workshop for its worker
            bool carry  = !keep && sim.Stockpiles.AnyTakes(r.parsedOutput);
            if (carry) input = Math.Min(input, _a.RoomFor(r.parsedOutput) / r.outputPerInput);
            if (input <= Cargo.Epsilon) continue;

            shop.TakeStored(r.parsedInput, input);
            if (r.woodPerInput > 0f)
                shop.TakeStored(ResourceType.Wood, Math.Min(ProductionRules.WoodFor(r, input), shop.GetStored(ResourceType.Wood)));
            float output = ProductionRules.OutputFor(r, input);
            if (keep)       shop.AddStored(r.parsedOutput, output);
            else if (carry) _a.Cargo.Add(r.parsedOutput, output);
            else if (sim.Goods.AtHand) sim.Dump.Add(r.parsedOutput, output);
            else            sim.Ground.Drop(_a.Body.TilePosition, r.parsedOutput, output);
            if (r.hasSkill) _a.Sheet.ImproveSkill(r.parsedSkill, r.skillGainPerHour * task.hours);

            _a.Note(LogCategory.Work, "work.processed", _a.Sheet.FullName + " turned " + input.ToString("F1") + " " + r.parsedInput + " into "
                   + output.ToString("F1") + " " + r.parsedOutput + ".");
            return;
        }
    }

    // ── Hauling ──────────────────────────────────────────────────────────────

    /// Walk the cargo to the nearest stockpile that takes the first thing carried.
    /// After work (outside work hours or once the job hours are done): hand in
    /// whatever is still carried. Its own task ("unload"), so loads don't stay
    /// in hand overnight.
    public bool NeedsUnloading
    {
        get { return !_a.Cargo.IsEmpty && (!_a.Config.schedule.IsWorkTime(_a.Hour) || _a.DoneWithJobForToday); }
    }

    /// Carry the load to the nearest stockpile with room for it. If no pile
    /// has room for anything carried, put it all down on the ground here
    /// (before there is a camp fire: into the settlers' goods at hand).
    public bool TryHaul()
    {
        foreach (var type in _a.Cargo.Types)
        {
            var pile = _a.Sim.Stockpiles.NearestFor(type, _a.Body.TilePosition);
            if (pile != null && StartHaul(pile)) return true;
        }
        return DropLoad();
    }

    bool StartHaul(BuildingData to)
    {
        if (!_a.StartTask(BrainTask.Haul(to.position, to.id), rememberIfUnreachable: false)) return false;
        _a.SetState(BrainState.Hauling);
        return true;
    }

    bool DropLoad()
    {
        if (_a.Cargo.IsEmpty) return false;
        var sim = _a.Sim;
        if (sim.Goods.AtHand)
        {
            foreach (var type in _a.Cargo.Types) sim.Dump.Add(type, _a.Cargo.TakeLots(type, _a.Cargo.Get(type)));
            _a.RequestDecision();
            return true;
        }
        float dropped = sim.Ground.DropAll(_a.Body.TilePosition, _a.Cargo);
        _a.Note(LogCategory.Work, "work.dropped", _a.Sheet.FullName + " put " + dropped.ToString("F0") + " units down on the ground at " + _a.Body.TilePosition + ".");
        _a.RequestDecision();
        return true;
    }

    /// Haul task finished: put the load down — what a site still lacks at a
    /// site, what a stockpile takes up to its room. The rest stays in hand
    /// for another place (or the ground).
    public void CompleteHaul(BrainTask task)
    {
        var sim = _a.Sim;
        var to  = sim.Grid.GetBuilding(task.buildingId);
        if (to == null) return;

        float handedIn = 0f;
        if (!to.isConstructed)
            handedIn = sim.Construction.Deliver(to, _a.Cargo);
        else if (sim.Fires.FuelLack(to) > 0f)
            handedIn = sim.Fires.Feed(to, _a.Cargo);
        else
            foreach (var type in _a.Cargo.Types)
                handedIn += sim.Stockpiles.HandIn(to, type, _a.Cargo);

        if (handedIn > 0f)
            _a.Note(LogCategory.Work, "work.handed-in", _a.Sheet.FullName + " brought " + handedIn.ToString("F0") + " units to the "
                   + sim.Construction.Catalog.Get(to.buildingType).displayName + ".");
        _a.RequestDecision();   // more cargo for another place, or back to work
    }

    // ── Building ─────────────────────────────────────────────────────────────


    /// Build task finished: work on the building (if it still exists) — or,
    /// if it is being torn down, take it apart.
    public void CompleteBuild(BrainTask task)
    {
        var building = _a.Sim.Grid.GetBuilding(task.buildingId);
        if (building == null) return;
        if (building.demolish) _a.Sim.Demolition.Progress(building, _a.Sheet, task.hours);
        else                   _a.Sim.Construction.ProgressConstruction(building, _a.Sheet, task.hours);
        _a.MakeNoise(_a.Sim.Config.Construction.workNoise, "building work");
    }
}
