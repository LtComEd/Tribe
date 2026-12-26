using System;
using System.Collections.Generic;

/// <summary>
/// What buildings ask of people — posted on the TaskBoard, kept up to date
/// every hour (and when sites are laid out), and finished when no longer
/// needed:
///
///   site, materials due  Bring each one it lacks       carpenters (jobTask)
///                        (from the dump or a pile)
///   site, materials in   Build it                      carpenters (jobTask)
///   camp fire, low       Bring firewood                anyone without a job (haul)
///   next planned site    Gather the missing material   carpenters (jobTask)
///   workshop             Process its recipes           its worker's job (jobTask)
///   stockpile with stock Supply what it stores         the job that gathers it,
///                        (while it has room)           e.g. hunters (jobTask)
///   workshop output      Haul it to a stockpile        its worker (haul)
///   settlers' goods,     Carry each kind into a        anyone without a job (haul)
///   goods on the ground  stockpile with room
///   spoiled food         Clear it away                  anyone without a job (clean)
///   replaced building    Tear it down                   carpenters (jobTask)
///   home                 Restock food and firewood     its tenants (housekeeping)
///
/// Each kind has its timing (tasks.timing): job tasks and hauling are work,
/// restocking a home is done in free time.
/// Holds no state: the tasks are on the board.
/// </summary>
public class BuildingTasks
{
    private readonly SimulationContext _ctx;

    public BuildingTasks(SimulationContext ctx) { _ctx = ctx; }

    TaskPrioritiesConfig Prio { get { return _ctx.Config.Individuals.tasks.priorities; } }
    TaskTimingConfig     T    { get { return _ctx.Config.Individuals.tasks.timing; } }
    BuildingDefinition Def(BuildingData b) { return _ctx.Construction.Catalog.Get(b.buildingType); }

    public void OnHour() { Refresh(); }

    /// Post the tasks the buildings need now (once each).
    public void Refresh()
    {
        var buildings = new List<BuildingData>(_ctx.Grid.Buildings);
        buildings.Sort((x, y) => x.id.CompareTo(y.id));

        foreach (var b in buildings)
        {
            var name = Def(b).displayName;
            if (b.demolish)   // its replacement stands: nothing more is done here but taking it down
            {
                Ensure(GameTaskKind.Demolish, b.id, -1, default(ResourceType), Prio.jobTask, "Tear down the old " + name + " at " + b.position,
                       ForJob(JobType.Carpenter, T.jobTaskTiming));
                continue;
            }
            if (_ctx.Goods.IsDump(b)) { SortingTasks(b); CleanTask(b, name); }
            if (FarmSystem.IsField(b.buildingType))
            {
                if (!b.isConstructed) SiteTasks(b, name);
                FieldTasks(b, name);
                continue;
            }
            if (!b.isConstructed)
            {
                SiteTasks(b, name);
                continue;
            }

            foreach (var r in _ctx.Config.RecipesAt(b.buildingType))
            {
                if (!r.hasWorker || !NeedsProcessing(b)) continue;
                var worker = r.parsedWorker;
                Ensure(GameTaskKind.Process, b.id, -1, r.parsedInput, Prio.jobTask, "Work the " + name,
                       ForJob(worker, T.jobTaskTiming));
            }

            if (_ctx.Stockpiles.IsWorkshopStore(b))
            {
                foreach (var res in Def(b).stores)
                {
                    if (!NeedsSupply(b)) continue;
                    Ensure(GameTaskKind.Supply, b.id, -1, res, Prio.jobTask, "Bring " + res + " to the " + name,
                           ForJob(GathererOf(res), T.jobTaskTiming));
                }
                // Only the shop's own worker carries its goods (nobody else supplies a shop).
                foreach (var res in OutputsOf(b))
                    Ensure(GameTaskKind.Haul, -1, b.id, res, Prio.haul, "Carry " + res + " from the " + name,
                           ForJob(WorkerOf(b), T.haulTiming));
            }

            if (!_ctx.Goods.IsDump(b)) CleanTask(b, name);

            if (_ctx.Fires.NeedsWood(b))
                Ensure(GameTaskKind.Supply, b.id, -1, ResourceType.Wood, Prio.haul, "Keep the " + name + " burning",
                       ForJob(JobType.Idle, T.haulTiming));

            if (_ctx.Water.HomeNeedsWater(b))
            {
                int homeId = b.id;
                Ensure(GameTaskKind.CarryWater, b.id, -1, default(ResourceType), Prio.housekeeping, "Carry water to the " + name + " at " + b.position,
                       t => { t.requiredHomeId = homeId; t.timing = T.housekeepingTiming; });
            }

            if (_ctx.Housing.IsHome(b) && b.occupantIds.Count > 0 && _ctx.Housing.NeedsSupplies(b))
            {
                int homeId = b.id;
                Ensure(GameTaskKind.Restock, b.id, -1, default(ResourceType), Prio.housekeeping, "Restock the " + name + " at " + b.position,
                       t => { t.requiredHomeId = homeId; t.timing = T.housekeepingTiming; });
            }
        }

        GroundTasks();
        StumpTasks();

        var missing = _ctx.Planner.MissingMaterials;
        if (missing != null)
            foreach (var kv in missing)
            {
                float lack = kv.Value;
                var task = Ensure(GameTaskKind.Supply, -1, -1, kv.Key, Prio.jobTask, "Bring " + kv.Key + " for the next building",
                                  ForJob(JobType.Carpenter, T.jobTaskTiming));
                task.amount = task.progress + lack;
            }
    }

    void CleanTask(BuildingData b, string name)
    {
        if (b.spoiled >= _ctx.Config.Individuals.tasks.cleanAtSpoiled)
            Ensure(GameTaskKind.Clean, b.id, -1, default(ResourceType), Prio.clean, "Clear the spoiled food out of the " + name,
                   ForJob(JobType.Idle, T.cleanTiming));
    }

    /// A site: bring what it lacks of its materials, then build it.
    void SiteTasks(BuildingData site, string name)
    {
        float prio = Prio.jobTask - SiteOrderPenalty(site);   // the planner's order, not the nearest first
        FellingTasks(site);
        var lacking = _ctx.Construction.Lacking(site);
        if (lacking.Count == 0)
        {
            if (!FarmSystem.IsField(site.buildingType) && !_ctx.Construction.NeedsClearing(site))   // fields are finished by sowing; trees first
                Ensure(GameTaskKind.Build, site.id, -1, default(ResourceType), prio, "Build the " + name,
                       ForJob(JobType.Carpenter, T.jobTaskTiming)).priority = prio;
            return;
        }
        var types = new List<ResourceType>(lacking.Keys);
        types.Sort();
        foreach (var res in types)
            Ensure(GameTaskKind.Supply, site.id, -1, res, prio, "Bring " + res + " to the " + name + " site",
                   ForJob(JobType.Carpenter, T.jobTaskTiming)).priority = prio;   // kept current: earlier sites finish
    }

    // Open sites planned before this one (lower ids), at most MaxSitesAhead,
    // times siteOrderPenalty. Kept small so building always beats routine work.
    const int MaxSitesAhead = 4;

    float SiteOrderPenalty(BuildingData site)
    {
        int earlier = 0;
        foreach (var b in _ctx.Grid.Buildings)
            if (!b.isConstructed && b.id < site.id && !FarmSystem.IsField(b.buildingType) && b.buildingType != BuildingType.Road) earlier++;
        return Math.Min(earlier, MaxSitesAhead) * _ctx.Config.Individuals.tasks.siteOrderPenalty;
    }

    /// The dump: carry each kind of goods that a stockpile has room for over
    /// to it (people without a job).
    void SortingTasks(BuildingData dump)
    {
        foreach (var res in TypesToStore(_ctx.Dump))
            Ensure(GameTaskKind.Haul, -1, dump.id, res, Prio.haul, "Carry the settlers' " + res + " to a stockpile",
                   ForJob(JobType.Idle, T.haulTiming));
    }

    /// Goods on the ground: carry each kind a stockpile has room for over to it
    /// (people without a job), a task per pile and kind.
    void GroundTasks()
    {
        foreach (var at in _ctx.Ground.Tiles)
            foreach (var res in TypesToStore(_ctx.Ground.PileAt(at)))
            {
                var tile = at;
                var kind = res;
                if (_ctx.Tasks.Find(t => t.kind == GameTaskKind.Haul && t.sourceBuildingId < 0 && t.hasTargetTile
                                         && t.targetTile == tile && t.resource == kind) != null) continue;
                var task = new GameTask
                {
                    kind = GameTaskKind.Haul, origin = TaskOrigin.System, priority = Prio.haul,
                    label = "Carry the " + res + " lying at " + tile + " to a stockpile",
                    targetBuildingId = -1, sourceBuildingId = -1, hasTargetTile = true, targetTile = tile,
                    resource = res, adultsOnly = true
                };
                ForJob(JobType.Idle, T.haulTiming)(task);
                _ctx.Tasks.Post(task);
            }
    }

    // ── Clearing building sites ──────────────────────────────────────────────

    // Each tree standing on a site: fell it (people without a job, at haul
    // priority; wood gatherers take these trees first anyway). Its stump is
    // dug out next (StumpTasks).
    void FellingTasks(BuildingData site)
    {
        foreach (var p in site.Footprint)
        {
            var tile = _ctx.Grid.GetTile(p);
            if (tile == null) continue;
            var tree = tile.resources.Find(r => r.resourceType == ResourceType.Wood && r.IsTree && !r.isDepleted && r.quantity > 0f);
            if (tree == null) continue;
            var at = p;
            if (_ctx.Tasks.Find(t => t.kind == GameTaskKind.Gather && t.hasTargetTile && t.targetTile == at && t.resource == ResourceType.Wood) != null) continue;
            var task = new GameTask
            {
                kind = GameTaskKind.Gather, origin = TaskOrigin.System, priority = Prio.haul,
                label = "Fell the tree at " + at + " for the " + _ctx.Construction.Catalog.Get(site.buildingType).displayName,
                hasTargetTile = true, targetTile = at, resource = ResourceType.Wood, adultsOnly = true
            };
            ForJob(JobType.Idle, T.haulTiming)(task);
            _ctx.Tasks.Post(task);
        }
    }

    // ── Stumps on building sites ─────────────────────────────────────────────

    /// Hours of digging a stump takes: stumpDigDayShare of a working day.
    public float StumpHours
    {
        get
        {
            float share = _ctx.Config.Construction.stumpDigDayShare;
            return Math.Max(0.5f, (share > 0f ? share : 0.5f) * _ctx.Config.Individuals.labour.jobHoursPerDay);
        }
    }

    public static ResourceNode StumpOn(TileData tile)
    {
        if (tile == null) return null;
        foreach (var r in tile.resources) if (r.stage == PlantStage.Stump) return r;
        return null;
    }

    // Stumps on building sites not yet built, nearest the camp first, a few
    // at a time, for people without a job (cleaning's priority and timing).
    // No wood. Stumps elsewhere stay until they rot.
    void StumpTasks()
    {
        int max = _ctx.Config.Construction.maxStumpTasks;
        if (max <= 0) return;
        int open = 0;
        var tasked = new HashSet<GridPos>();
        foreach (var t in _ctx.Tasks.All)
            if (t.kind == GameTaskKind.ClearStump && !t.IsFinished) { open++; tasked.Add(t.targetTile); }
        if (open >= max) return;

        var centre = _ctx.Planner.CampCentre ?? new GridPos(_ctx.Grid.Width / 2, _ctx.Grid.Height / 2);
        var stumps = new List<GridPos>();
        foreach (var b in _ctx.Grid.Buildings)
        {
            if (b.isConstructed) continue;
            foreach (var p in b.Footprint)
                if (!tasked.Contains(p) && StumpOn(_ctx.Grid.GetTile(p)) != null) stumps.Add(p);
        }
        stumps.Sort((a, b) =>
        {
            int c = GridPos.Distance(centre, a).CompareTo(GridPos.Distance(centre, b));
            return c != 0 ? c : (a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        });
        for (int i = 0; i < stumps.Count && open < max; i++, open++)
        {
            var task = new GameTask
            {
                kind = GameTaskKind.ClearStump, origin = TaskOrigin.System, priority = Prio.clean,
                label = "Dig out the stump at " + stumps[i] + " for a building",
                targetBuildingId = -1, sourceBuildingId = -1, hasTargetTile = true, targetTile = stumps[i],
                adultsOnly = true
            };
            ForJob(JobType.Idle, T.cleanTiming)(task);
            _ctx.Tasks.Post(task);
        }
    }

    /// Dig at the stump on this tile; true when it is out (and gone).
    public bool DigStump(GridPos at, float hours, CharacterSheet worker)
    {
        var tile  = _ctx.Grid.GetTile(at);
        var stump = StumpOn(tile);
        if (stump == null) return true;
        if (!PlantRules.DigStump(stump, hours, StumpHours)) return false;
        tile.resources.Remove(stump);
        _ctx.EventLog.Note(LogCategory.Building, "build.stump-dug", About.Creature(worker.id).At(at), worker.FullName + " dug out the stump at " + at + ".");
        return true;
    }

    // The kinds in this heap worth a trip that some stockpile has room for.
    List<ResourceType> TypesToStore(ResourceInventory heap)
    {
        var list = new List<ResourceType>();
        if (heap == null) return list;
        foreach (var kv in heap.GetAll())
            if (kv.Value >= MinLoad() && _ctx.Stockpiles.TotalRoom(kv.Key) >= MinLoad()) list.Add(kv.Key);
        list.Sort();
        return list;
    }

    /// Where a Haul task picks its goods up: a building (the settlers' goods
    /// by the camp fire, a workshop's store) or a pile on the ground.
    public GoodsPlace? SourceOf(GameTask t)
    {
        if (t.sourceBuildingId >= 0)
        {
            var b = _ctx.Grid.GetBuilding(t.sourceBuildingId);
            return b != null ? GoodsPlace.Of(b) : (GoodsPlace?)null;
        }
        return t.hasTargetTile ? GoodsPlace.Ground(t.targetTile) : (GoodsPlace?)null;
    }

    /// A field: sow it in sowing time (farmers), harvest it when ripe (anyone,
    /// a tile at a time).
    void FieldTasks(BuildingData field, string name)
    {
        var farms = _ctx.Farms;
        if (farms.NeedsSowing(field) && farms.CanSowNow && !_ctx.Construction.NeedsClearing(field))   // trees cleared first
            Ensure(GameTaskKind.Sow, field.id, -1, ResourceType.Seed, Prio.jobTask, "Sow the " + name + " at " + field.position,
                   t => { t.timing = T.jobTaskTiming; t.farmersOnly = true; });   // farmers: the Farmer job, or a gatherer able to farm
        if (field.cropState != CropState.Ripe) return;
        foreach (var p in field.Footprint)
        {
            var tile = p;
            var wheat = _ctx.Grid.GetTile(tile).resources.Find(r => r.resourceType == ResourceType.Wheat);
            if (wheat == null || wheat.quantity < MinLoad()) continue;
            if (_ctx.Tasks.Find(t => t.kind == GameTaskKind.Gather && t.hasTargetTile && t.targetTile == tile) != null) continue;
            _ctx.Tasks.Post(new GameTask
            {
                kind = GameTaskKind.Gather, origin = TaskOrigin.System, priority = Prio.jobTask, timing = T.jobTaskTiming,
                label = "Harvest wheat at " + tile, hasTargetTile = true, targetTile = tile,
                resource = ResourceType.Wheat, amount = wheat.quantity, adultsOnly = true
            });
        }
    }

    /// Setup for a task done by this job (none: anyone), at this timing.
    static Action<GameTask> ForJob(JobType? job, TaskTiming timing)
    {
        return t =>
        {
            t.hasRequiredJob = job.HasValue;
            if (job.HasValue) t.requiredJob = job.Value;
            t.timing = timing;
        };
    }

    GameTask Ensure(GameTaskKind kind, int targetId, int sourceId, ResourceType res, float priority, string label,
                    Action<GameTask> setup)
    {
        var existing = _ctx.Tasks.Find(t => t.kind == kind && t.targetBuildingId == targetId
                                            && t.sourceBuildingId == sourceId && t.resource == res);
        if (existing != null) return existing;
        var task = new GameTask
        {
            kind = kind, origin = TaskOrigin.System, priority = priority, label = label,
            targetBuildingId = targetId, sourceBuildingId = sourceId, resource = res, adultsOnly = true
        };
        setup(task);
        return _ctx.Tasks.Post(task);
    }

    // ── Is it still needed? (TaskBoard asks, to finish tasks) ───────────────

    public bool StillNeeded(GameTask t)
    {
        var b = _ctx.Grid.GetBuilding(t.targetBuildingId);
        switch (t.kind)
        {
            case GameTaskKind.Build:
                return b != null && !b.isConstructed && !b.awaitingMaterials;
            case GameTaskKind.Process:
                return b != null && b.isConstructed && NeedsProcessing(b);
            case GameTaskKind.Supply:
                if (t.targetBuildingId < 0)
                {
                    var missing = _ctx.Planner.MissingMaterials;
                    return missing != null && missing.ContainsKey(t.resource);
                }
                if (b != null && !b.isConstructed) return _ctx.Construction.Lacking(b).ContainsKey(t.resource);
                if (_ctx.Fires.FuelLack(b) > 0f) return _ctx.Fires.FuelLack(b) >= MinLoad();
                return b != null && b.isConstructed && NeedsSupply(b);
            case GameTaskKind.Haul:
                var src = SourceOf(t);
                if (src == null || _ctx.Goods.AmountAt(src.Value, t.resource) < MinLoad()) return false;
                bool workshop = !src.Value.OnGround && !_ctx.Goods.IsDump(src.Value.building);
                return workshop ? _ctx.Stockpiles.AnyTakes(t.resource)
                                : _ctx.Stockpiles.TotalRoom(t.resource) >= MinLoad();
            case GameTaskKind.Restock:
                return b != null && _ctx.Housing.IsHome(b) && b.occupantIds.Count > 0 && _ctx.Housing.NeedsSupplies(b);
            case GameTaskKind.Sow:
                return _ctx.Farms.NeedsSowing(b) && _ctx.Farms.CanSowNow;
            case GameTaskKind.Clean:
                return b != null && b.spoiled > 0f;
            case GameTaskKind.Demolish:
                return b != null && b.demolish;
            case GameTaskKind.CarryWater:
                return b != null && _ctx.Water.HomeWantsMore(b);
            case GameTaskKind.ClearStump:
                return t.hasTargetTile && StumpOn(_ctx.Grid.GetTile(t.targetTile)) != null;
            default:
                return true;
        }
    }

    // ── Rules ────────────────────────────────────────────────────────────────

    /// What a building that takes deliveries still lacks of this: a site its
    /// materials, a fire its firewood (0 otherwise).
    public float DeliveryLack(BuildingData b, ResourceType res)
    {
        if (b == null) return 0f;
        if (!b.isConstructed)
        {
            float lack;
            return _ctx.Construction.Lacking(b).TryGetValue(res, out lack) ? lack : 0f;
        }
        return res == ResourceType.Wood ? _ctx.Fires.FuelLack(b) : 0f;
    }

    /// A site waiting for materials or a fire wanting wood?
    public bool TakesDeliveries(BuildingData b)
    {
        return b != null && (!b.isConstructed || _ctx.Construction.Catalog.Get(b.buildingType).NeedsFuel);
    }

    /// Input for a workshop recipe: what its own stock holds.
    public float InputAt(BuildingData shop, ResourceType input) { return shop.GetStored(input); }

    bool NeedsProcessing(BuildingData shop)
    {
        foreach (var r in _ctx.Config.RecipesAt(shop.buildingType))
            if (r.hasWorker && InputAt(shop, r.parsedInput) > Cargo.Epsilon) return true;
        return false;
    }

    bool NeedsSupply(BuildingData pile)
    {
        return _ctx.Stockpiles.Room(pile) >= MinLoad();
    }

    /// What a stock-keeping building made and holds for others to carry away.
    List<ResourceType> OutputsOf(BuildingData b)
    {
        var list = new List<ResourceType>();
        var def = Def(b);
        var keys = new List<ResourceType>(b.storage.Keys);
        keys.Sort();
        foreach (var r in keys)
            if (!def.Stores(r) && b.GetStored(r) >= MinLoad() && _ctx.Stockpiles.AnyTakes(r)) list.Add(r);
        return list;
    }

    /// The job that works this workshop (its recipes' worker), or none.
    JobType? WorkerOf(BuildingData b)
    {
        foreach (var r in _ctx.Config.RecipesAt(b.buildingType))
            if (r.hasWorker) return r.parsedWorker;
        return null;
    }

    /// The job whose work gathers this resource (individuals.json jobs), or none.
    JobType? GathererOf(ResourceType res)
    {
        foreach (var j in _ctx.Config.Individuals.jobs)
            if (j.parsedResource == res) return j.parsedJob;
        return null;
    }

    float MinLoad() { return Math.Max(Cargo.Epsilon, _ctx.Config.Individuals.housing.minCarry); }
}
