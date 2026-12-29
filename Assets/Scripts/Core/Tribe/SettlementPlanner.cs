using System;
using System.Collections.Generic;

/// <summary>
/// Decides what the tribe builds and where (buildings.json "construction"):
///
///   1. the camp centre (campBuilding — the camp fire) where the settlers arrive,
///   2. the settlementSites around it, in order (food, wood, building
///      material and tool stockpiles, butchery, grain store) — a site the tribe
///      lacks materials for holds up the ones after it,
///   3. housing (housingBuilding — huts) until the homes, finished or being
///      built, have a place for everyone; at most maxOpenHousingSites at once
///      (not held up by the stores),
///   4. once someone can farm, fields and more grain stores.
///
/// The player's zones (ZoneMap) decide where: a building goes only where it
/// is allowed, and where a type has zones of its own, only inside them. A
/// building standing where it is now forbidden gets a replacement first
/// (PlanRelocations); once that is finished the old one is torn down
/// (DemolitionSystem). A site where building is now forbidden is given up.
///
/// A site is placed as soon as the tribe has its materials (in the dump and
/// the stockpiles, less what other sites still wait for), on a free tile near
/// the camp centre with siteSpacing free tiles around it; carpenters then
/// carry the materials over (ConstructionService.Lacking, BuildingTasks).
/// What is missing for the next unaffordable building is reported in
/// MissingMaterials, so a carpenter can go and gather it. LabourSystem then
/// gives each new site a builder.
///
/// Checked every hour; holds no state of its own (it reads the world).
/// </summary>
public class SettlementPlanner
{
    private readonly SimulationContext _ctx;

    public SettlementPlanner(SimulationContext ctx) { _ctx = ctx; }

    ConstructionConfig Cfg { get { return _ctx.Config.Construction; } }
    BuildingCatalog Catalog { get { return _ctx.Construction.Catalog; } }

    /// Resources the next building on the plan still lacks (empty if none).
    /// Worked out each hour and saved, since the Supply tasks follow it.
    public Dictionary<ResourceType, float> MissingMaterials { get; private set; }
    /// Which building each of them is for (worked out with them every hour, not saved).
    public readonly Dictionary<ResourceType, BuildingType> MissingFor = new Dictionary<ResourceType, BuildingType>();

    /// Loading a save: what was missing at the last plan.
    public void RestoreMissing(ResourceAmountSnapshot[] missing)
    {
        MissingMaterials = new Dictionary<ResourceType, float>();
        foreach (var a in missing ?? new ResourceAmountSnapshot[0]) MissingMaterials[(ResourceType)a.resource] = a.amount;
    }

    /// Where the camp is: the oldest camp-centre building, or null before settling.
    public GridPos? CampCentre
    {
        get
        {
            BuildingData best = null;
            foreach (var b in _ctx.Grid.Buildings)
                if (b.buildingType == Cfg.parsedCampBuilding && (best == null || b.id < best.id)) best = b;
            return best != null ? best.position : (GridPos?)null;
        }
    }

    /// Lay out the camp centre where the settlers arrived, then plan the rest.
    /// Before the settlers arrive: mark out the starting zone (a "build
    /// anything" zone near the arrival point, unless the player has drawn
    /// zones already) and return where in it they settle: the arrival point
    /// itself if the camp fire may stand there, else the place for it nearest
    /// the arrival point. So people, their goods and the camp start together.
    public GridPos PrepareStart(GridPos arrival)
    {
        if (CampCentre != null) return arrival;
        int size = Cfg.startZoneSize;
        if (size > 0 && _ctx.Zones.All.Count == 0) MarkStartZone(StartZoneCorner(arrival, size), size);
        return CampSpot(arrival);
    }

    /// A new game, before the settlers arrive: find the start site in the
    /// inner half of the map (StartSiteFinder: plains, little water, land
    /// that is one piece, wood, food and fresh water nearby), mark out its
    /// zone (unless the player has drawn zones) and return where the settlers
    /// arrive: the camp fire's place nearest the zone's middle. `near` only
    /// breaks ties (default: the map's centre).
    public GridPos ChooseStart(GridPos? near = null)
    {
        if (CampCentre != null) return CampCentre.Value;
        var site = StartSiteFinder.Find(_ctx.Grid, Cfg, near);
        _ctx.Diagnostics.Report(site.meetsRules ? LogLevel.Info : LogLevel.Warning, "start.site", About.Tile(site.centre),
                                (site.meetsRules ? "Start: " : "No start site meets the rules; the best: ") + site);
        if (Cfg.startZoneSize > 0 && _ctx.Zones.All.Count == 0) MarkStartZone(site.corner, site.size);
        return CampSpot(site.centre);
    }

    void MarkStartZone(GridPos corner, int size)
    {
        _ctx.Zones.Add(corner.x, corner.y, Math.Min(size, _ctx.Grid.Width), Math.Min(size, _ctx.Grid.Height), false, ZoneScope.Any);
        _ctx.EventLog.Note(LogCategory.Planning, "plan.start-zone", About.Tile(new GridPos(corner.x + size / 2, corner.y + size / 2)),
                           "The tribe marks out " + size + "×" + size + " tiles to build on.");
    }

    /// The camp fire's place: here if it may stand here, else the nearest.
    GridPos CampSpot(GridPos arrival)
    {
        var camp = Cfg.parsedCampBuilding;
        var def = Catalog.Get(camp);
        if (_ctx.Grid.CanPlace(arrival, def.width, def.height) && _ctx.Zones.Allows(camp, arrival.x, arrival.y, def.width, def.height))
            return arrival;
        return FindSite(arrival, camp) ?? arrival;
    }

    public void OnSettled(GridPos arrival)
    {
        arrival = PrepareStart(arrival);   // (done already by Tribe.Settle)
        if (CampCentre == null)
        {
            var tile = _ctx.Grid.GetTile(arrival);
            var def = Catalog.Get(Cfg.parsedCampBuilding);
            bool here = tile != null && _ctx.Grid.CanPlace(arrival, def.width, def.height)
                        && _ctx.Zones.Allows(Cfg.parsedCampBuilding, arrival.x, arrival.y, def.width, def.height);
            var at = here ? arrival : FindSite(arrival, Cfg.parsedCampBuilding);
            // The settlers brought what the camp centre needs, and a day's firewood for it.
            if (at.HasValue)
            {
                var fire = _ctx.Construction.PlaceBuilding(Cfg.parsedCampBuilding, at.Value, skipResourceCheck: true);
                if (fire != null && def.NeedsFuel)
                    fire.AddStored(ResourceType.Wood, Math.Min(def.fuelCapacity, def.fuelPerHour * Cfg.startingFuelHours));
            }
        }
        Plan();
        _ctx.BuildingTasks.Refresh();
    }

    public void OnHour() { Plan(); }

    /// Place every building on the plan the tribe has the materials for now.
    public void Plan()
    {
        MissingMaterials = new Dictionary<ResourceType, float>();
        MissingFor.Clear();
        var centre = CampCentre;
        if (centre == null) return;   // not settled

        bool placed = PlanRelocations(centre.Value);
        foreach (var type in Cfg.parsedSettlementSites ?? new BuildingType[0])
        {
            if (Exists(type)) continue;
            if (!TryPlace(type, centre.Value)) break;   // keep the order: wait for this one
            placed = true;
        }

        // Homes don't wait for the stores: a site the tribe lacks materials for
        // (a grain store without stone) holds up the sites after it, not the huts.
        {
            int open = OpenSites(Cfg.parsedHousingBuilding);
            while (_ctx.Housing.HomesWanted() > 0 && open < Math.Max(1, Cfg.maxOpenHousingSites))
            {
                if (!TryPlace(Cfg.parsedHousingBuilding, centre.Value)) break;
                open++;
                placed = true;
            }
        }

        if (PlanFarms(centre.Value)) placed = true;

        if (placed)
        {
            _ctx.Labour.OnSitesChanged();
            _ctx.BuildingTasks.Refresh();   // the new sites ask for builders at once
        }
    }

    /// Where the starting zone goes: of the squares of this size whose centre
    /// lies within startZoneSearchRadius of the arrival point, the nearest
    /// with at least startZoneMinPlains plains (grass) and at most
    /// startZoneMaxWater water; if none qualifies, the one with the most
    /// plains for its water (then the nearest). Bottom-left tile.
    public GridPos StartZoneCorner(GridPos arrival, int size)
    {
        return StartSiteFinder.NearestTo(_ctx.Grid, Cfg, arrival, size);
    }

    /// Buildings standing where the player now forbids them: a site is given
    /// up; a finished building gets a replacement where it is allowed (once
    /// the tribe has the materials), and is torn down when that stands. If
    /// the zone is erased before then, the old building stays after all.
    bool PlanRelocations(GridPos centre)
    {
        bool placed = false;
        var buildings = new List<BuildingData>(_ctx.Grid.Buildings);
        buildings.Sort((x, y) => x.id.CompareTo(y.id));
        foreach (var b in buildings)
        {
            if (_ctx.Grid.GetBuilding(b.id) != b) continue;   // given up above
            bool forbidden = _ctx.Zones.Forbids(b);
            if (!forbidden)
            {
                if (b.demolish && b.demolishProgress <= 0f) b.demolish = false;   // allowed again: it stays
                continue;
            }
            if (b.demolish) continue;                                   // already coming down
            if (!b.isConstructed) { _ctx.Demolition.CancelSite(b); continue; }
            if (b.replacedById >= 0)
            {
                var r = _ctx.Grid.GetBuilding(b.replacedById);
                if (r != null && r.replacesId == b.id) continue;        // its replacement is going up
                b.replacedById = -1;                                    // that one was lost: plan another
            }
            var replacement = Place(b.buildingType, centre);
            if (replacement == null) continue;                          // no materials or no room yet
            replacement.replacesId = b.id;
            b.replacedById = replacement.id;
            _ctx.EventLog.Note(LogCategory.Planning, "plan.replace", About.Building(b.id).At(b.position), "Building is forbidden where the " + Catalog.Get(b.buildingType).displayName + " at " + b.position
                                + " stands: a new one goes up at " + replacement.position + ".");
            placed = true;
        }
        return placed;
    }

    /// Once someone can farm: fields for everyone (farming.peoplePerField each)
    /// and grain stores for half a year of wheat, one store site at a time.
    bool PlanFarms(GridPos centre)
    {
        var farms = _ctx.Farms;
        if (!farms.AnyFarmer) return false;
        bool placed = false;
        while (Count(BuildingType.FarmPlot) < farms.FieldsWanted())
        {
            if (!TryPlace(BuildingType.FarmPlot, centre)) break;
            placed = true;
        }
        float storeCap = Catalog.Get(BuildingType.GrainStore).capacity;
        if (OpenSites(BuildingType.GrainStore) == 0
            && Count(BuildingType.GrainStore) < farms.GrainStoresWanted(storeCap)
            && TryPlace(BuildingType.GrainStore, centre))
            placed = true;
        return placed;
    }

    int Count(BuildingType type)
    {
        int n = 0;
        foreach (var b in _ctx.Grid.Buildings) if (b.buildingType == type) n++;
        return n;
    }

    /// Homes still to build for the households (HousingSystem.HomesWanted).
    public int HousingShortfall() { return _ctx.Housing.HomesWanted(); }

    bool Exists(BuildingType type)
    {
        foreach (var b in _ctx.Grid.Buildings) if (b.buildingType == type) return true;
        return false;
    }

    int OpenSites(BuildingType type)
    {
        int n = 0;
        foreach (var b in _ctx.Grid.Buildings) if (b.buildingType == type && !b.isConstructed) n++;
        return n;
    }

    /// Place it if the materials are there and there is room; otherwise note what is missing.
    bool TryPlace(BuildingType type, GridPos centre) { return Place(type, centre) != null; }

    BuildingData Place(BuildingType type, GridPos centre)
    {
        var def = Catalog.Get(type);
        bool lacking = false;
        foreach (var cost in def.buildCost)
        {
            float lack = cost.Value - _ctx.Goods.Available(cost.Key);
            if (lack <= 0f) continue;
            float had;
            MissingMaterials.TryGetValue(cost.Key, out had);
            MissingMaterials[cost.Key] = Math.Max(had, lack);
            if (lack >= had) MissingFor[cost.Key] = type;
            lacking = true;
        }
        if (lacking) return null;

        var at = FindSite(centre, type);
        if (at == null) { WarnNoRoom(type); return null; }
        return _ctx.Construction.PlaceBuilding(type, at.Value, allowTrees: true);
    }

    // The zones leave no room for this building: tell the player once a day
    // per type, at 06:00 (the planner tries every hour). Uses only saved state
    // (the clock, the event log), so a loaded game warns exactly the same.
    const int NoRoomWarningHour = 6;

    void WarnNoRoom(BuildingType type)
    {
        if (!_ctx.Zones.HasAllowFor(type)) return;   // no zone to blame: the land is simply full here
        if (_ctx.Calendar.Hour != NoRoomWarningHour) return;
        string text = "There is no room left in the building zones for a " + Catalog.Get(type).displayName
                      + ": draw a new zone or grow one (Zones → Building → Add to zone).";
        long now = _ctx.Calendar.TotalHours;
        var log = _ctx.EventLog.Entries;
        for (int i = log.Count - 1; i >= 0 && log[i].hour >= now; i--)
            if (log[i].code == "plan.no-room" && log[i].text == text) return;   // said already this hour
        _ctx.EventLog.Note(LogCategory.Planning, "plan.no-room", About.Nothing, text, LogLevel.Warning);
    }

    /// Where a building of this type fits: its whole footprint buildable land
    /// (trees and stumps allowed: they are cleared first) and allowed by the
    /// zones, with siteSpacing free tiles around it; the place with the
    /// fewest trees and stumps, and of those the nearest the centre. Where the type has zones of its own, only inside them
    /// (however far); otherwise within siteSearchRadius. Returns its
    /// bottom-left tile; the distance is measured to the footprint's middle.
    public GridPos? FindSite(GridPos centre, BuildingType type)
    {
        var def = Catalog.Get(type);
        int w = def.width, h = def.height;
        int spacing = Math.Max(0, Cfg.siteSpacing);
        GridPos? best = null;
        float bestDist = float.MaxValue;
        int bestTrees = int.MaxValue;
        bool field = FarmSystem.IsField(type);
        int radius = Math.Max(1, Cfg.siteSearchRadius) * (field ? 2 : 1);   // fields may lie further out
        var reach = ReachableFrom(centre);
        foreach (var at in Candidates(centre, type, radius))
        {
            if (!_ctx.Zones.Allows(type, at.x, at.y, w, h)) continue;
            if (!Reachable(reach, at, w, h)) continue;   // not across water or rock the tribe can't walk round
            if (field && !_ctx.Construction.FertileFootprint(at, w, h)) continue;
            float d = GridPos.Distance(centre, new GridPos(at.x + w / 2, at.y + h / 2));
            if (!_ctx.Grid.CanPlace(at, w, h, allowTrees: true) || !Clear(at, w, h, spacing)) continue;
            // The fewest trees and stumps to clear first, then the nearest.
            int trees = _ctx.Grid.TreesOn(at, w, h);
            if (trees > bestTrees) continue;
            if (trees == bestTrees && (d > bestDist || (d == bestDist && best.HasValue && Before(best.Value, at)))) continue;
            best = at;
            bestDist = d;
            bestTrees = trees;
        }
        return best;
    }

    // ── Reach: the land the tribe can walk to from the centre ────────────────
    // A flood fill over passable tiles adults may enter (4 neighbours, as
    // people walk), once per hour and centre. Sites beyond it were planned
    // before and nobody could ever bring materials (SimulationMonitor:
    // task.churn, person.thrashing on seed 5).

    bool[] _reach;
    long _reachHour = -1;
    GridPos _reachFrom;

    bool[] ReachableFrom(GridPos centre)
    {
        long now = _ctx.Calendar.TotalHours;
        if (_reach != null && _reachHour == now && _reachFrom == centre) return _reach;
        _reach = WalkableArea.Fill(_ctx.Grid, centre);
        _reachHour = now; _reachFrom = centre;
        return _reach;
    }

    /// The tribe can walk from the camp to this tile (true before there is a camp).
    public bool Reaches(GridPos at)
    {
        var c = CampCentre;
        if (c == null) return true;
        var grid = _ctx.Grid;
        if (at.x < 0 || at.y < 0 || at.x >= grid.Width || at.y >= grid.Height) return false;
        return ReachableFrom(c.Value)[at.y * grid.Width + at.x];
    }

    /// Some tile of the footprint can be walked to.
    bool Reachable(bool[] reach, GridPos at, int w, int h)
    {
        int W = _ctx.Grid.Width, H = _ctx.Grid.Height;
        for (int x = at.x; x < at.x + w; x++)
            for (int y = at.y; y < at.y + h; y++)
                if (x >= 0 && y >= 0 && x < W && y < H && reach[y * W + x]) return true;
        return false;
    }

    // Where to look: the type's own zones if it has any, else round the centre.
    IEnumerable<GridPos> Candidates(GridPos centre, BuildingType type, int radius)
    {
        if (_ctx.Zones.HasAllowFor(type))
        {
            foreach (var p in _ctx.Zones.CandidateTiles(type)) yield return p;
            yield break;
        }
        foreach (var tile in _ctx.Grid.GetTilesInRadius(centre, radius)) yield return tile.Position;
    }

    static bool Before(GridPos a, GridPos b) { return a.y < b.y || (a.y == b.y && a.x < b.x); }

    // No other building within `spacing` tiles of the footprint.
    bool Clear(GridPos p, int w, int h, int spacing)
    {
        for (int dx = -spacing; dx < w + spacing; dx++)
            for (int dy = -spacing; dy < h + spacing; dy++)
            {
                var t = _ctx.Grid.GetTile(new GridPos(p.x + dx, p.y + dy));
                if (t != null && t.buildingId >= 0) return false;
            }
        return true;
    }
}
