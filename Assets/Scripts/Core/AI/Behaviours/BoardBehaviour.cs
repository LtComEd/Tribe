using System;
using System.Collections.Generic;

/// <summary>
/// Doing tasks from the tribe's TaskBoard: player orders (go there, gather
/// there, build that), carrying a child that has nobody holding it, and what
/// buildings ask for (BuildingTasks): build a site, bring material or game,
/// work a workshop, carry its goods to a stockpile, restock a home, clear
/// away spoiled food, sow a field, harvest it; and for the dead (BurialSystem):
/// carry a body to its grave and bury it, carve a gravestone, gather for a funeral.
/// A task is only taken when its timing allows (work, free time, any time);
/// work tasks also only when the trip fits in the hours left.
///
/// When the brain decides, Priority() finds the best board task this
/// creature may do (TaskBoard.BestFor) and offers it at its score; if it wins,
/// TryStart claims it and starts its next step. A task can take many steps
/// (gather until the amount is reached or the tile is empty, haul the load in
/// between, build until the site is finished); the claimant keeps coming back
/// to it (claimedBonus) until it is done.
///
/// The agenda holds only a handle (the board id and the step); the board's
/// copy holds the progress.
/// </summary>
public class BoardBehaviour
{
    private readonly BrainAgent    _a;
    private readonly WorkBehaviour _work;
    private readonly HomeBehaviour _home;
    private GameTask _candidate;

    private readonly WaterBehaviour _water;

    public BoardBehaviour(BrainAgent agent, WorkBehaviour work, HomeBehaviour home, WaterBehaviour water)
    {
        _a     = agent;
        _work  = work;
        _home  = home;
        _water = water;
    }

    private readonly HashSet<int> _skipped = new HashSet<int>();

    TaskBoard Board { get { return _a.Sim.Tasks; } }

    /// The best board task's score now, or NegativeInfinity if there is none.
    /// Starts a new decision: tasks skipped in the last one count again.
    public float Priority()
    {
        _skipped.Clear();
        return NextBest();
    }

    /// The candidate could not be started: set it aside for this decision and
    /// return the next best task's score (NegativeInfinity if there is none).
    public float SkipCandidate()
    {
        if (_candidate != null) _skipped.Add(_candidate.id);
        return NextBest();
    }

    float NextBest()
    {
        float score;
        _candidate = Board.BestFor(_a.Sheet, _a.Body.TilePosition, out score, MayTakeNow);
        return _candidate != null ? score : float.NegativeInfinity;
    }

    /// Its timing allows it now; for work, the trip also has to fit.
    bool MayTakeNow(GameTask t)
    {
        if (_skipped.Contains(t.id)) return false;
        if (!_a.TimingAllows(t.timing)) return false;
        // A harvest nobody can store (the grain store is full) waits on the field.
        if (t.kind == GameTaskKind.Gather && t.origin != TaskOrigin.Player && !_work.Wanted(t.resource)) return false;
        // Goods on the ground are fetched only from nearby, not half a day's walk.
        if (t.kind == GameTaskKind.Haul && t.hasTargetTile && t.origin != TaskOrigin.Player
            && _a.WalkHours(_a.Body.TilePosition, t.targetTile) > _a.Config.tasks.haulMaxWalkHours) return false;
        if (t.timing != TaskTiming.Work) return true;
        bool placed = t.targetBuildingId >= 0 || t.sourceBuildingId >= 0 || t.hasTargetTile;
        return !placed || _work.FitsInDay(Board.TargetOf(t));
    }

    /// The handle of the task just started (for the agenda).
    public GameTask Started { get; private set; }

    public bool TryStart()
    {
        Started = null;
        var t = _candidate;
        if (t == null) return false;
        if (!StartStep(t)) return false;
        if (!t.IsFinished) Board.Claim(t, _a.Sheet.id);
        if (_a.CurrentTask != null) _a.SetState(BrainTask.StateFor(_a.CurrentTask.kind, t.origin));
        Started = new GameTask
        {
            id = t.id, kind = t.kind, origin = t.origin, priority = t.priority, timing = t.timing,
            label = t.label, createdHour = _a.Now, Step = _a.CurrentTask
        };
        return true;
    }

    /// Start the next step of the task. False if there is nothing to do now.
    bool StartStep(GameTask t)
    {
        switch (t.kind)
        {
            case GameTaskKind.GoTo:
                if (_a.Body.TilePosition == t.targetTile) { Done(t); return false; }
                return _a.StartTask(BrainTask.Wander(t.targetTile), rememberIfUnreachable: false) || Fail(t);

            case GameTaskKind.Gather:
                // A full load goes to the stockpile first — part of the order.
                if (!_a.Cargo.IsEmpty && _a.IsLoaded && _work.TryHaul()) return true;
                if (Board.FirstResourceOf(t) == null) { Done(t); return false; }
                var item  = _a.Sim.Config.GetItem(t.resource);
                var skill = item.hasGatherSkill ? item.parsedGatherSkill : SkillType.Foraging;
                return _a.StartTask(BrainTask.Gather(t.targetTile, t.resource, skill), rememberIfUnreachable: false) || Fail(t);

            case GameTaskKind.Build:
                var site = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (site == null || site.isConstructed) { Done(t); return false; }
                return _a.StartTask(BrainTask.Build(site.position, site.id, _a.Config.building.hoursPerVisit),
                                    rememberIfUnreachable: false) || Fail(t);

            case GameTaskKind.ClearStump:
            {
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return false; }
                if (!_a.Cargo.IsEmpty) return _work.TryHaul();             // empty hands first
                float left = _a.Sim.BuildingTasks.StumpHours - BuildingTasks.StumpOn(_a.Sim.Grid.GetTile(t.targetTile)).quantity;
                float hours = Math.Max(0.25f, Math.Min(_a.Config.building.hoursPerVisit, left));
                return _a.StartTask(BrainTask.DigStump(t.targetTile, hours), rememberIfUnreachable: false) || Fail(t);
            }

            case GameTaskKind.CarryWater:
            {
                var home = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return false; }
                if (!_a.Cargo.IsEmpty && _a.BucketL <= 0f) return _work.TryHaul();   // empty hands first
                return _water.TryCarryFor(home) || Fail(t);
            }

            case GameTaskKind.Demolish:
            {
                // Tearing down is building work in reverse: walk there, work an
                // hour; WorkBehaviour.CompleteBuild sends it to DemolitionSystem.
                var old = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (old == null || !old.demolish) { Done(t); return false; }
                return _a.StartTask(BrainTask.Build(old.position, old.id, _a.Config.building.hoursPerVisit),
                                    rememberIfUnreachable: false) || Fail(t);
            }

            case GameTaskKind.Process:
            {
                var shop = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return false; }
                return _work.TryProcessAt(shop);
            }

            case GameTaskKind.Supply:
            {
                var dest = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (_a.Sim.BuildingTasks.TakesDeliveries(dest)) return SupplySite(t, dest);
                bool carrying = _a.Cargo.Get(t.resource) > 0f;
                if (carrying && (_a.IsLoaded || !_a.Sim.BuildingTasks.StillNeeded(t)) && HaulTo(dest)) return true;
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return carrying && HaulTo(dest); }
                if (_work.TryGatherFor(t.resource, far: dest == null)) return true;   // for the next building
                return carrying && HaulTo(dest);   // nothing more in reach: bring what we have
            }

            case GameTaskKind.Sow:
            {
                var field = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return false; }
                // Carry seed to the field, as many loads as it takes: from the
                // dump or a store, else gather wild grain. Go when the field's
                // need is covered or no more fits.
                float carried = FarmSystem.SeedCarried(_a.Cargo);
                float need = _a.Sim.Farms.SeedNeeded(field) - carried;
                bool full = carried > 0f && _a.RoomFor(ResourceType.Wheat, comfortable: true) < 1f && _a.RoomFor(ResourceType.Seed, comfortable: true) < 1f;
                if (need <= Cargo.Epsilon || full)
                    return _a.StartTask(BrainTask.Sow(field.position, field.id), rememberIfUnreachable: false) || Fail(t);
                if (CollectFrom(_a.Sim.Goods.NearestWith(ResourceType.Seed, _a.Body.TilePosition), ResourceType.Seed)) return true;
                if (CollectFrom(_a.Sim.Goods.NearestWith(ResourceType.Wheat, _a.Body.TilePosition), ResourceType.Wheat)) return true;
                return _work.TryGatherFor(ResourceType.Seed);
            }

            case GameTaskKind.Clean:
            {
                var dirty = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return false; }
                return _a.StartTask(BrainTask.Clean(dirty.position, dirty.id), rememberIfUnreachable: false) || Fail(t);
            }

            case GameTaskKind.Haul:
            {
                if (_a.Cargo.Get(t.resource) > 0f) return _work.TryHaul();
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return false; }
                if (!_a.Cargo.IsEmpty && _work.TryHaul()) return true;   // empty hands first
                return CollectFrom(_a.Sim.BuildingTasks.SourceOf(t), t.resource);
            }

            case GameTaskKind.Restock:
            {
                var home = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
                if (!_a.Sim.BuildingTasks.StillNeeded(t)) { Done(t); return false; }
                if (!_a.Cargo.IsEmpty) return _work.TryHaul();             // empty hands first
                return _home.TryStartFor(home);
            }

            case GameTaskKind.Bury:
            {
                var g = _a.Sim.Burials.GraveOf(t.targetCreatureId);
                if (g == null || !_a.Sim.Burials.StillNeeded(t)) { Done(t); return false; }
                if (g.carrierId == _a.Sheet.id)
                    return _a.StartTask(BrainTask.Bury(g.tile, g.deceasedId, 1f), rememberIfUnreachable: false) || Fail(t);
                if (g.carrierId >= 0) return false;                        // someone else has the body
                if (!_a.Cargo.IsEmpty && _work.TryHaul()) return true;     // empty hands first
                return _a.StartTask(BrainTask.TakeBody(g.bodyTile, g.deceasedId), rememberIfUnreachable: false) || Fail(t);
            }

            case GameTaskKind.Gravestone:
            {
                var g = _a.Sim.Burials.GraveOf(t.targetCreatureId);
                if (g == null || !_a.Sim.Burials.StillNeeded(t)) { Done(t); return false; }
                float need = _a.Sim.Burials.StoneNeeded(g);
                if (_a.Cargo.Get(ResourceType.Stone) >= need - Cargo.Epsilon)
                    return _a.StartTask(BrainTask.Carve(g.tile, g.deceasedId, 1f), rememberIfUnreachable: false) || Fail(t);
                if (CollectFrom(_a.Sim.Goods.NearestWith(ResourceType.Stone, _a.Body.TilePosition), ResourceType.Stone)) return true;
                return _work.TryGatherFor(ResourceType.Stone, far: true);
            }

            case GameTaskKind.Funeral:
            {
                var g = _a.Sim.Burials.GraveOf(t.targetCreatureId);
                if (g == null || !_a.Sim.Burials.StillNeeded(t)) { Done(t); return false; }
                return _a.StartTask(BrainTask.Mourn(g.tile, g.deceasedId), rememberIfUnreachable: false) || Fail(t);
            }

            case GameTaskKind.CareForChild:
                var child = _a.Sim.Tribe.FindMember(t.targetCreatureId);
                if (child == null || child.Sheet.IsCarried) { Done(t); return false; }
                if (GridPos.Chebyshev(_a.Body.TilePosition, child.Body.TilePosition) <= 1)
                {
                    _a.Sim.Carrying.PickUpBy(child, _a.Sim.Tribe.FindMember(_a.Sheet.id));
                    Done(t);
                    _a.RequestDecision();
                    return true;   // done on the spot
                }
                return _a.StartTask(BrainTask.PickUp(child.Body.TilePosition, child.Id), rememberIfUnreachable: false);

            default:
                return false;
        }
    }

    /// Bring a site the material it lacks, or a fire its wood: carry it there, picked
    /// up at the dump or a stockpile — or gathered, if there is none.
    bool SupplySite(GameTask t, BuildingData site)
    {
        float carried = _a.Cargo.Get(t.resource);
        if (!_a.Sim.BuildingTasks.StillNeeded(t))
        {
            Done(t);
            return carried > 0f && _work.TryHaul();   // not needed any more: to a stockpile
        }
        float lack = _a.Sim.BuildingTasks.DeliveryLack(site, t.resource);
        if (carried > 0f && (carried >= lack - Cargo.Epsilon || _a.IsLoaded)) return HaulTo(site);
        if (_a.RoomFor(t.resource, comfortable: true) < MinPickUp)
        {
            // Other goods fill the load (left from another task): bring what we
            // have of this, else take the rest to a stockpile first. Collecting
            // without room took nothing, over and over (SimulationMonitor:
            // person.thrashing).
            if (carried > 0f) return HaulTo(site);
            return _work.TryHaul();
        }
        if (CollectFrom(_a.Sim.Goods.NearestWith(t.resource, _a.Body.TilePosition), t.resource)) return true;
        if (_work.TryGatherFor(t.resource, far: !site.isConstructed)) return true;
        return carried > 0f && HaulTo(site);
    }

    /// Walk to a place (the settlers' goods, a stockpile, a workshop's store,
    /// a pile on the ground) to pick some of this up. False if there is none.
    bool CollectFrom(GoodsPlace? src, ResourceType type)
    {
        if (src == null) return false;
        if (_a.RoomFor(type, comfortable: true) < MinPickUp) return false;   // nothing would fit: no empty trip
        var step = src.Value.Mark(BrainTask.Collect(src.Value.Position, -1, type));
        if (!_a.StartTask(step, rememberIfUnreachable: false)) return false;
        _a.SetState(BrainState.Hauling);
        return true;
    }

    /// Less than this fits: don't go and pick up (units).
    const float MinPickUp = 0.5f;

    /// How much to pick up for this task: what the site lacks or the field
    /// needs (less what is carried), else as much as fits comfortably.
    float CollectLimit(GameTask t, ResourceType type)
    {
        float room = _a.RoomFor(type, comfortable: true);
        if (t == null) return room;
        if (t.kind == GameTaskKind.Sow)
            return Math.Min(room, _a.Sim.Farms.SeedNeeded(_a.Sim.Grid.GetBuilding(t.targetBuildingId)) - FarmSystem.SeedCarried(_a.Cargo));
        if (t.kind == GameTaskKind.Gravestone)
        {
            var g = _a.Sim.Burials.GraveOf(t.targetCreatureId);
            return g == null ? 0f : Math.Min(room, _a.Sim.Burials.StoneNeeded(g) - _a.Cargo.Get(type));
        }
        if (t.kind == GameTaskKind.Supply)
        {
            var dest = _a.Sim.Grid.GetBuilding(t.targetBuildingId);
            if (_a.Sim.BuildingTasks.TakesDeliveries(dest))
                return Math.Min(room, _a.Sim.BuildingTasks.DeliveryLack(dest, type) - _a.Cargo.Get(type));
        }
        return room;
    }

    /// Carry the load to `dest` if it is a site or a workshop's store (the
    /// butchery), else to a stockpile (or drop it).
    bool HaulTo(BuildingData dest)
    {
        if (dest != null && (_a.Sim.BuildingTasks.TakesDeliveries(dest) || _a.Sim.Stockpiles.IsWorkshopStore(dest)))
        {
            if (!_a.StartTask(BrainTask.Haul(dest.position, dest.id), rememberIfUnreachable: false)) return false;
            _a.SetState(BrainState.Hauling);
            return true;
        }
        return _work.TryHaul();
    }

    /// A step of a board task finished (the brain routes it here).
    public void Complete(GameTask handle, BrainTask step)
    {
        var t = Board.Find(handle.id);
        switch (step.kind)
        {
            case TaskKind.Haul:
                _work.CompleteHaul(step);
                FinishIfDone(t);
                return;
            case TaskKind.Clean:
            {
                var dirty   = _a.Sim.Grid.GetBuilding(step.buildingId);
                float cleared = _a.Sim.Spoilage.Clear(dirty);
                if (cleared > 0f)
                    _a.Note(LogCategory.Food, "food.cleaned", _a.Sheet.FullName + " cleared away " + cleared.ToString("F0") + " spoiled food at the "
                           + _a.Sim.Construction.Catalog.Get(dirty.buildingType).displayName + ".");
                FinishIfDone(t);
                _a.RequestDecision();
                return;
            }
            case TaskKind.Sow:
                _a.Sim.Farms.Sow(_a.Sim.Grid.GetBuilding(step.buildingId), _a.Sheet, _a.Cargo);
                FinishIfDone(t);
                _a.RequestDecision();
                return;
            case TaskKind.Process:
                _work.CompleteProcess(step);
                FinishIfDone(t);
                return;
            case TaskKind.Collect:
            {
                var src = _a.Sim.Goods.PlaceOf(step);
                float max = Math.Max(0f, CollectLimit(t, step.resource));
                var lots = _a.Sim.Goods.TakeFrom(src, step.resource, max);
                _a.Cargo.Add(step.resource, lots);
                if (t != null && t.kind == GameTaskKind.Haul) t.progress += Lots.Sum(lots);
                _a.RequestDecision();   // now carry it off
                return;
            }
            case TaskKind.FetchSupplies:
                _home.CompleteFetch(step);   // walks on home with the load
                return;
            case TaskKind.StockHome:
                _home.CompleteStockHome(step);
                FinishIfDone(t);
                return;
            case TaskKind.FetchWater:
                _water.CompleteFetch(step);  // now carry it home
                return;
            case TaskKind.PourWater:
                _water.CompletePour(step);
                FinishIfDone(t);
                return;
            case TaskKind.DrawWater:
                _water.CompleteDraw(step);
                return;
            case TaskKind.DigStump:
                _a.MakeNoise(_a.Sim.Config.Construction.workNoise, "digging");
                if (_a.Sim.BuildingTasks.DigStump(step.place, step.hours, _a.Sheet) && t != null) Done(t);
                _a.RequestDecision();
                return;
            case TaskKind.Gather:
                float got = _work.CompleteGather(step);
                if (t == null) return;
                t.progress += got;
                if (t.kind != GameTaskKind.Gather) { FinishIfDone(t); return; }
                // Hands full? The next step hauls the load in, then the order goes on.
                if (Board.FirstResourceOf(t) == null || (t.amount > 0f && t.progress >= t.amount)) Done(t);
                return;
            case TaskKind.Build:
                _work.CompleteBuild(step);
                var site = _a.Sim.Grid.GetBuilding(step.buildingId);
                if (t != null && (site == null || site.isConstructed)) Done(t);
                return;
            case TaskKind.Wander:
                if (t != null && t.kind == GameTaskKind.GoTo) Done(t);
                _a.RequestDecision();
                return;
            case TaskKind.PickUp:
                _a.RequestDecision();   // close enough now? the next decision picks it up or follows
                return;
            case TaskKind.TakeBody:
            {
                var g = _a.Sim.Burials.GraveOf(step.characterId);
                if (g != null && t != null) _a.Sim.Burials.PickUpBody(g, _a.Sheet, t);
                _a.RequestDecision();   // now to the grave
                return;
            }
            case TaskKind.Bury:
            {
                var g = _a.Sim.Burials.GraveOf(step.characterId);
                _a.MakeNoise(_a.Sim.Config.Construction.workNoise, "digging");
                if (g != null && _a.Sim.Burials.Dig(g, _a.Sheet, step.hours) && t != null) { Done(t); _a.RequestDecision(); }
                return;
            }
            case TaskKind.Carve:
            {
                var g = _a.Sim.Burials.GraveOf(step.characterId);
                _a.MakeNoise(_a.Sim.Config.Construction.workNoise, "carving stone");
                if (g != null && _a.Sim.Burials.Carve(g, _a.Sheet, _a.Cargo, step.hours) && t != null) { Done(t); _a.RequestDecision(); }
                return;
            }
            case TaskKind.Mourn:
            {
                var g = _a.Sim.Burials.GraveOf(step.characterId);
                if ((g == null || _a.Sim.Burials.Attend(g, _a.Sheet)) && t != null) { Done(t); _a.RequestDecision(); }
                return;
            }
        }
    }

    /// Building tasks end when the building no longer needs them.
    void FinishIfDone(GameTask t)
    {
        if (t == null || t.IsFinished || t.origin == TaskOrigin.Player) return;
        if (t.kind == GameTaskKind.CareForChild || t.kind == GameTaskKind.Build) return;
        if (t.kind == GameTaskKind.Bury || t.kind == GameTaskKind.Funeral || t.kind == GameTaskKind.Gravestone)
        {
            if (!_a.Sim.Burials.StillNeeded(t)) Done(t);
            return;
        }
        if (!_a.Sim.BuildingTasks.StillNeeded(t)) Done(t);
    }

    void Done(GameTask t)
    {
        if (t.IsFinished) return;
        Board.Complete(t);
        if (t.origin == TaskOrigin.Player) _a.Note(LogCategory.Player, "order.done", _a.Sheet.FullName + " has done: " + t.label + ".");
    }

    bool Fail(GameTask t)
    {
        Board.Fail(t);
        _a.Note(LogCategory.Work, "task.cant-do", _a.Sheet.FullName + " can't do: " + t.label + ".");
        return false;
    }
}
