using System;
using System.Collections.Generic;

/// <summary>What is held up. Saved as a number — append only.</summary>
public enum TroubleKind
{
    Material,  // a building, or a workshop, waits for something nobody brings
    Building,  // a site has its materials, but nobody builds
    Harvest,   // ripe wheat stays on the field
    Work,      // a task nobody in the village can do
    Order      // an order of the player nobody carried out
    // Append only
}

/// <summary>Why. Saved as a number — append only.</summary>
public enum TroubleWhy
{
    None,        // there is none of it on this land
    Far,         // too far for a day
    Unreachable, // no way there
    NoWorker,    // nobody has the job
    Full,        // no room to store it
    Clearing,    // trees or stumps in the way
    Slow         // it could be done; nobody got round to it
    // Append only
}

/// <summary>Something the village can't get done. Saved as it is.</summary>
[Serializable]
public class Trouble
{
    public string  key = "";
    public int     kind, why;
    public bool    hasResource;
    public int     resource;             // ResourceType
    public int     building = -1;        // BuildingType it is for, -1 none
    public string  work = "";            // Work, Order: what should be done, as a verb ("sow the field")
    public string  job = "";             // whose work it is ("carpenter"), "" anyone's
    public int     personId = -1;        // who tells the elder
    public long    since;                // hour it got stuck
    public long    told = -1;            // hour it was told last, -1 not yet
    public float   lack;                 // what is still missing: less than yesterday means it moves
    public bool    hasTile;
    public GridPos tile;                 // where the nearest of it lies, or the site
    public string  direction = "";       // "to the north"

    public TroubleKind Kind { get { return (TroubleKind)kind; } }
    public TroubleWhy  Why  { get { return (TroubleWhy)why; } }
    public ResourceType Resource { get { return (ResourceType)resource; } }
}

/// <summary>individuals.json "troubles": when a hold-up is worth telling.</summary>
[Serializable]
public class TroublesConfig
{
    public int hour = 9;                 // once a day at this hour
    public int waitDays = 3;             // no progress for so long, and there is a real obstacle
    public int slowDays = 10;            // no progress for so long, though somebody could
    public int remindDays = 20;          // told again while it lasts
    public int orderDays = 3;            // a failed order stays on the elder's list so long
}

/// <summary>
/// Notices what the village can't get done, from the elder's point of view:
/// building material nobody can fetch, sites nobody builds, ripe wheat nobody
/// brings in, work nobody knows how to do, orders that failed. Looks once a
/// day; what has not moved for some days is written in the chronicle
/// ("trouble.*") with its reason and whoever is concerned, who then says so
/// aloud (SpeechSystem) — that is how it reaches the elder's screen, which
/// also lists what is stuck now (Known).
///
/// It changes nothing else and draws no random numbers. Saved, so that a
/// loaded game doesn't tell everything again. (SimulationMonitor looks for
/// faults of the program; this is about the village.)
/// </summary>
public class TroubleWatch
{
    readonly SimulationContext _ctx;
    readonly List<Trouble> _troubles = new List<Trouble>();

    public TroubleWatch(SimulationContext ctx)
    {
        _ctx = ctx;
        ctx.Tasks.TaskFinished += OnTaskFinished;
    }

    TroublesConfig Cfg { get { return _ctx.Config.Individuals.troubles; } }
    long Now { get { return _ctx.Calendar.TotalHours; } }
    const int Day = GameCalendar.HoursPerDay;

    /// What is stuck now and has been told, the latest first.
    public List<Trouble> Known
    {
        get
        {
            var list = _troubles.FindAll(t => t.told >= 0);
            list.Sort((a, b) => a.told != b.told ? b.told.CompareTo(a.told) : string.CompareOrdinal(a.key, b.key));
            return list;
        }
    }

    public Trouble Find(string key) { return _troubles.Find(t => t.key == key); }

    // ── Once a day ───────────────────────────────────────────────────────────

    public void OnHour() { if (_ctx.Calendar.Hour == Cfg.hour) Look(); }

    /// Compare what is held up with yesterday (the clock does; public for tests).
    public void Look()
    {
        var camp = _ctx.Planner.CampCentre;
        if (!camp.HasValue || _ctx.Tribe.Population == 0) return;
        var now = new List<Trouble>();
        FindMaterials(now);
        FindSites(now);
        FindHarvest(now);
        FindWork(now);

        // Gone, or it moves again.
        for (int i = _troubles.Count - 1; i >= 0; i--)
        {
            var old = _troubles[i];
            if (old.Kind == TroubleKind.Order)
            {
                if (Now - old.since >= (long)Cfg.orderDays * Day) _troubles.RemoveAt(i);
                continue;
            }
            var still = now.Find(t => t.key == old.key);
            if (still != null && still.lack >= old.lack - 0.01f) continue;
            _troubles.RemoveAt(i);
            if (old.told >= 0) _ctx.EventLog.Note(LogCategory.Planning, "trouble.over", About.Nothing, OverText(old));
        }
        foreach (var t in now)
        {
            var known = Find(t.key);
            if (known == null) { t.since = Now; _troubles.Add(t); continue; }
            known.lack = t.lack; known.building = t.building; known.tile = t.tile; known.hasTile = t.hasTile;
            long stuck = Now - known.since;
            if (stuck < (long)Cfg.waitDays * Day) continue;
            Explain(known, camp.Value);
            // A workshop is often empty between two deliveries: only a real obstacle counts.
            if (known.Why == TroubleWhy.Slow && known.key.StartsWith("goods:", StringComparison.Ordinal)) continue;
            if (known.Why == TroubleWhy.Slow && stuck < (long)Cfg.slowDays * Day) continue;
            if (known.told < 0 || Now - known.told >= (long)Cfg.remindDays * Day) Tell(known);
        }
    }

    void Tell(Trouble t)
    {
        t.told = Now;
        var about = About.Creature(t.personId);
        if (t.hasTile) about = about.At(t.tile);
        _ctx.EventLog.Note(LogCategory.Planning, "trouble." + t.Kind.ToString().ToLowerInvariant(), about, Describe(t));
    }

    // ── What is held up ──────────────────────────────────────────────────────

    void FindMaterials(List<Trouble> found)
    {
        var lacks = new SortedDictionary<int, Trouble>();
        Action<ResourceType, float, BuildingType, string> add = (res, lack, forWhat, job) =>
        {
            Trouble t;
            if (!lacks.TryGetValue((int)res, out t))
                lacks[(int)res] = t = new Trouble { key = "material:" + res, kind = (int)TroubleKind.Material, hasResource = true, resource = (int)res, building = (int)forWhat, job = job };
            t.lack += lack;
            if (forWhat == _ctx.Config.Construction.parsedHousingBuilding) t.building = (int)forWhat;   // a roof matters most
        };
        foreach (var b in Sites())
            foreach (var kv in _ctx.Construction.Lacking(b)) add(kv.Key, kv.Value, b.buildingType, "carpenter");
        if (_ctx.Planner.MissingMaterials != null)
            foreach (var kv in _ctx.Planner.MissingMaterials)
            {
                BuildingType type;
                if (!_ctx.Planner.MissingFor.TryGetValue(kv.Key, out type)) type = _ctx.Config.Construction.parsedHousingBuilding;
                add(kv.Key, kv.Value, type, "carpenter");
            }
        found.AddRange(lacks.Values);

        // A workshop without its goods: the butchery without game.
        foreach (var t in _ctx.Tasks.All)
        {
            if (t.kind != GameTaskKind.Supply || t.targetBuildingId < 0 || !_ctx.Food.Wanted(t.resource)) continue;
            var shop = _ctx.Grid.GetBuilding(t.targetBuildingId);
            if (shop == null || !_ctx.Stockpiles.IsWorkshopStore(shop) || shop.GetStored(t.resource) > 0f) continue;
            string key = "goods:" + t.resource;
            if (found.Exists(x => x.key == key)) continue;
            found.Add(new Trouble { key = key, kind = (int)TroubleKind.Material, hasResource = true, resource = (int)t.resource,
                                    building = (int)shop.buildingType, job = t.hasRequiredJob ? JobName(t.requiredJob) : "", lack = 1f });
        }
    }

    void FindSites(List<Trouble> found)
    {
        foreach (var b in Sites())
        {
            if (_ctx.Construction.Lacking(b).Count > 0) continue;
            found.Add(new Trouble { key = "building:" + b.id, kind = (int)TroubleKind.Building, building = (int)b.buildingType, job = "carpenter",
                                    lack = 1f - b.constructionProgress, hasTile = true, tile = b.position });
        }
    }

    List<BuildingData> Sites()
    {
        var list = new List<BuildingData>();
        foreach (var b in _ctx.Grid.Buildings)
            if (!b.isConstructed && !b.demolish && b.buildingType != BuildingType.Road && !FarmSystem.IsField(b.buildingType)) list.Add(b);
        list.Sort((x, y) => x.id.CompareTo(y.id));
        return list;
    }

    void FindHarvest(List<Trouble> found)
    {
        Trouble t = null;
        foreach (var task in _ctx.Tasks.All)
        {
            if (task.kind != GameTaskKind.Gather || task.origin != TaskOrigin.System || task.resource != ResourceType.Wheat) continue;
            var ripe = _ctx.Tasks.FirstResourceOf(task);
            if (ripe == null) continue;
            if (t == null)
                found.Add(t = new Trouble { key = "harvest", kind = (int)TroubleKind.Harvest, hasResource = true, resource = (int)ResourceType.Wheat,
                                            building = (int)BuildingType.GrainStore, hasTile = true, tile = task.targetTile });
            t.lack += ripe.quantity;
        }
    }

    /// Tasks nobody in the village has the job or the age for.
    void FindWork(List<Trouble> found)
    {
        foreach (var t in _ctx.Tasks.All)
        {
            string work = WorkName(t);
            if (work == null || found.Exists(x => x.key == "work:" + work)) continue;
            bool someone = false;
            foreach (var c in _ctx.Tribe.Members) if (c.IsAlive && _ctx.Tasks.CanDo(t, c.Sheet)) { someone = true; break; }
            if (someone) continue;
            found.Add(new Trouble { key = "work:" + work, kind = (int)TroubleKind.Work, why = (int)TroubleWhy.NoWorker, work = work, lack = 1f,
                                    job = t.farmersOnly ? "farmer" : t.hasRequiredJob ? JobName(t.requiredJob) : "" });
        }
    }

    string WorkName(GameTask t)
    {
        switch (t.kind)
        {
            case GameTaskKind.Process:
                var shop = _ctx.Grid.GetBuilding(t.targetBuildingId);
                return shop == null ? null : "do the work at the " + BuildingName((int)shop.buildingType);
            case GameTaskKind.Sow:          return "sow the fields";
            case GameTaskKind.Bury:         return "bury the dead";
            case GameTaskKind.Gravestone:   return "carve the gravestones";
            case GameTaskKind.CareForChild: return "carry the little ones";
            default:                        return null;
        }
    }

    // ── Orders ───────────────────────────────────────────────────────────────

    void OnTaskFinished(GameTask t)
    {
        if (t.origin != TaskOrigin.Player || t.status != GameTaskStatus.Failed) return;
        var one = new Trouble { key = "order:" + t.id, kind = (int)TroubleKind.Order, since = Now, hasTile = t.hasTargetTile, tile = t.targetTile, personId = t.assigneeId };
        switch (t.kind)
        {
            case GameTaskKind.Gather:
                one.hasResource = true; one.resource = (int)t.resource;
                one.work = "fetch the " + ResourceName(t.resource);
                break;
            case GameTaskKind.Build:
                var b = _ctx.Grid.GetBuilding(t.targetBuildingId);
                one.building = b != null ? (int)b.buildingType : -1;
                one.work = b != null ? "build the " + BuildingName(one.building) : "build there";
                break;
            case GameTaskKind.GoTo: one.work = "go there"; break;
            default: return;
        }
        // Whoever tried failed: there is no way. Nobody tried: it ran out of time.
        bool expired = t.expiresHour >= 0 && Now >= t.expiresHour;
        one.why = (int)(expired ? TroubleWhy.Slow : TroubleWhy.Unreachable);
        var camp = _ctx.Planner.CampCentre;
        if (camp.HasValue && t.hasTargetTile) one.direction = RumourMill.DirectionName(camp.Value, t.targetTile);
        if (_ctx.Tribe.FindMember(one.personId) == null) one.personId = Teller("");
        _troubles.RemoveAll(x => x.Kind == TroubleKind.Order && x.work == one.work && x.tile == one.tile);
        _troubles.Add(one);
        Tell(one);
    }

    // ── Why ──────────────────────────────────────────────────────────────────

    void Explain(Trouble t, GridPos camp)
    {
        t.personId = Teller(t.job);
        t.direction = "";
        switch (t.Kind)
        {
            case TroubleKind.Material: t.why = (int)WhyNoMaterial(t, camp); break;
            case TroubleKind.Building:
                var site = _ctx.Grid.GetBuildingAt(t.tile);
                t.why = (int)(!HasWorker(t.job) ? TroubleWhy.NoWorker
                            : site != null && _ctx.Construction.NeedsClearing(site) ? TroubleWhy.Clearing : TroubleWhy.Slow);
                break;
            case TroubleKind.Harvest:
                t.why = (int)(_ctx.Stockpiles.AnyTakes(ResourceType.Wheat) && _ctx.Stockpiles.TotalRoom(ResourceType.Wheat) - _ctx.Goods.Waiting(ResourceType.Wheat) < 1f
                            ? TroubleWhy.Full : TroubleWhy.Slow);
                break;
        }
    }

    TroubleWhy WhyNoMaterial(Trouble t, GridPos camp)
    {
        t.hasTile = false;
        if (t.job != "" && !HasWorker(t.job)) return TroubleWhy.NoWorker;
        if (_ctx.Goods.Amount(t.Resource) >= 1f && t.key.StartsWith("material:", StringComparison.Ordinal) && _ctx.Goods.Amount(t.Resource) >= t.lack) return TroubleWhy.Slow;
        int reach = _ctx.Config.Individuals.gathering.searchRadius;
        var near = _ctx.Grid.FindNearestResource(camp, t.Resource, reach);
        var tile = near ?? _ctx.Grid.FindNearestResource(camp, t.Resource, Math.Max(_ctx.Grid.Width, _ctx.Grid.Height));
        if (tile == null) return TroubleWhy.None;
        t.hasTile   = true;
        t.tile      = tile.Position;
        t.direction = RumourMill.DirectionName(camp, tile.Position);
        if (near == null) return TroubleWhy.Far;
        var path = _ctx.Pathfinder.FindPath(camp, tile.Position);
        if (path == null) return TroubleWhy.Unreachable;
        var who = _ctx.Tribe.FindMember(t.personId);
        float hours = who != null ? path.Count / Math.Max(1f, who.Sheet.TilesPerHour) + 1f : 0f;
        return hours > _ctx.Config.Individuals.labour.jobHoursPerDay ? TroubleWhy.Far : TroubleWhy.Slow;
    }

    bool HasWorker(string job)
    {
        if (job == "") return true;
        foreach (var c in _ctx.Tribe.Members)
            if (c.IsAlive && (JobName(c.Sheet.currentJob) == job || (job == "farmer" && _ctx.Farms.IsFarmer(c.Sheet)))) return true;
        return false;
    }

    /// Who tells it: someone of that job, else the eldest grown-up.
    int Teller(string job)
    {
        Character best = null;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.IsAlive || !c.Sheet.IsAdult) continue;
            if (job != "" && JobName(c.Sheet.currentJob) == job) return c.Id;
            if (best == null || c.Sheet.age > best.Sheet.age) best = c;
        }
        return best != null ? best.Id : -1;
    }

    // ── Words ────────────────────────────────────────────────────────────────

    static string JobName(JobType job) { return job == JobType.Idle ? "" : job.ToString().ToLowerInvariant(); }

    string BuildingName(int type) { return _ctx.Construction.Catalog.Get((BuildingType)type).displayName.ToLowerInvariant(); }

    static string ResourceName(ResourceType r)
    {
        var name = new System.Text.StringBuilder();
        foreach (char c in r.ToString()) { if (char.IsUpper(c) && name.Length > 0) name.Append(' '); name.Append(char.ToLowerInvariant(c)); }
        return name.ToString();
    }

    /// The matter in plain words, for the chronicle and the elder's list.
    public string Describe(Trouble t)
    {
        string res = t.hasResource ? ResourceName(t.Resource) : "", place = t.building >= 0 ? BuildingName(t.building) : "";
        int far = 0;
        var camp = _ctx.Planner.CampCentre;
        if (t.hasTile && camp.HasValue) far = (int)Math.Round(GridPos.Distance(camp.Value, t.tile));
        string nearest = " The nearest is " + far + " tiles " + t.direction;
        switch (t.Kind)
        {
            case TroubleKind.Material:
                string head = (t.key.StartsWith("goods:", StringComparison.Ordinal) ? "The " + place + " has no " + res : "No " + res + " for the " + place) + ": ";
                switch (t.Why)
                {
                    case TroubleWhy.None:        return head + "there is none on this land.";
                    case TroubleWhy.Far:         return head + "it is too far for a day." + nearest + ".";
                    case TroubleWhy.Unreachable: return head + "nobody finds a way there." + nearest + ".";
                    case TroubleWhy.NoWorker:    return head + "the village has no " + t.job + ".";
                    default:                     return head + "nobody has got round to it." + (t.hasTile ? nearest + "." : "");
                }
            case TroubleKind.Building:
                return "The " + place + " stands unfinished: " + (t.Why == TroubleWhy.NoWorker ? "the village has no " + t.job + "."
                     : t.Why == TroubleWhy.Clearing ? "trees or stumps are in the way." : "nobody has got round to it.");
            case TroubleKind.Harvest:
                return "Ripe wheat is still on the fields: " + (t.Why == TroubleWhy.Full ? "the grain store is full." : "too few hands.");
            case TroubleKind.Work:
                return "Nobody can " + t.work + (t.job != "" ? ": the village has no " + t.job + "." : ".");
            default:
                return "An order wasn't carried out, to " + t.work + (t.direction != "" ? " (" + far + " tiles " + t.direction + ")" : "") + ": "
                     + (t.Why == TroubleWhy.Unreachable ? "nobody finds a way there." : "nobody had the time.");
        }
    }

    string OverText(Trouble t)
    {
        switch (t.Kind)
        {
            case TroubleKind.Material: return "There is " + ResourceName(t.Resource) + " again for the " + BuildingName(t.building) + ".";
            case TroubleKind.Building: return "Work on the " + BuildingName(t.building) + " goes on.";
            case TroubleKind.Harvest:  return "The harvest is coming in.";
            default:                   return "Someone can " + t.work + " again.";
        }
    }

    // ── Saving ───────────────────────────────────────────────────────────────

    public Trouble[] Capture() { return _troubles.ToArray(); }

    public void Restore(Trouble[] troubles) { _troubles.Clear(); _troubles.AddRange(troubles); }
}
