using System;
using System.Collections.Generic;

/// <summary>
/// Moving buildings out of zones the player forbade them (ZoneMap):
///
///   1. The planner places a replacement where the type is allowed
///      (SettlementPlanner.PlanRelocations) and links the two
///      (replacedById / replacesId).
///   2. Once the replacement is finished, the old building is marked for
///      demolition; a carpenter tears it down (a Demolish task:
///      construction.demolishHoursShare of its build hours).
///   3. What is left: construction.demolishRecovery (70 %) of its build
///      materials, and whatever it held, lie on the ground where it stood,
///      for haulers to carry off. Its tenants find another home.
///
/// A site in a forbidden zone is simply given up; its delivered materials
/// are left on the ground. Holds no state of its own (it is on the buildings).
/// </summary>
public class DemolitionSystem
{
    private readonly SimulationContext _ctx;

    public DemolitionSystem(SimulationContext ctx)
    {
        _ctx = ctx;
        _ctx.Construction.BuildingCompleted += OnCompleted;
    }

    ConstructionConfig Cfg { get { return _ctx.Config.Construction; } }

    public float HoursShare { get { return Cfg.demolishHoursShare > 0f ? Cfg.demolishHoursShare : 0.5f; } }
    public float Recovery   { get { return Cfg.demolishRecovery > 0f ? Math.Min(1f, Cfg.demolishRecovery) : 0.7f; } }

    /// Is any building waiting to be torn down (keeps a carpenter in work)?
    public bool AnyPending
    {
        get
        {
            foreach (var b in _ctx.Grid.Buildings) if (b.demolish) return true;
            return false;
        }
    }

    // A replacement is finished: the building it replaces comes down next.
    void OnCompleted(BuildingData b)
    {
        if (b.replacesId < 0) return;
        var old = _ctx.Grid.GetBuilding(b.replacesId);
        b.replacesId = -1;
        if (old == null || old.replacedById != b.id) return;
        old.replacedById = -1;
        if (!_ctx.Zones.Forbids(old)) return;   // the zone was erased meanwhile: both stay
        old.demolish = true;
        _ctx.EventLog.Note(LogCategory.Building, "build.replaced", About.Building(old.id).At(old.position), "The new " + Name(b) + " at " + b.position + " stands: the old one at " + old.position + " will be torn down.");
        _ctx.BuildingTasks.Refresh();
    }

    /// Hours of work it takes to tear this building down.
    public float HoursToDemolish(BuildingData b)
    {
        return Math.Max(0.5f, _ctx.Construction.Catalog.Get(b.buildingType).buildHours * HoursShare);
    }

    /// A worker tears at it for some game-hours (carpentry speeds it up, as building does).
    public void Progress(BuildingData b, CharacterSheet worker, float hours)
    {
        if (b == null || !b.demolish) return;
        float skillBonus = 1f + worker.GetSkill(SkillType.Carpentry) / Math.Max(1f, Cfg.carpentrySpeedDivisor);
        b.demolishProgress += hours / HoursToDemolish(b) * skillBonus;
        if (b.demolishProgress < 1f) return;
        _ctx.EventLog.Note(LogCategory.Building, "build.demolished", About.Building(b.id).AndCreature(worker.id).At(b.position), worker.FullName + " tore down the old " + Name(b) + " at " + b.position + ".");
        TearDown(b);
    }

    /// Take it down now: materials recovered and its stock on the ground.
    public void TearDown(BuildingData b)
    {
        if (b == null || _ctx.Grid.GetBuilding(b.id) != b) return;
        var at = b.position;
        foreach (var cost in _ctx.Construction.Catalog.Get(b.buildingType).buildCost)
        {
            float back = (float)Math.Floor(cost.Value * Recovery);
            if (back > 0f) _ctx.Ground.Drop(at, cost.Key, back);
        }
        DropStock(b, at);
        var replacement = _ctx.Grid.GetBuilding(b.replacedById);
        if (replacement != null && replacement.replacesId == b.id) replacement.replacesId = -1;
        _ctx.Construction.RemoveBuilding(b);
    }

    /// Give up a site (it stands in a forbidden zone): what was delivered is left on the ground.
    public void CancelSite(BuildingData site)
    {
        if (site == null || site.isConstructed) return;
        DropStock(site, site.position);
        var old = _ctx.Grid.GetBuilding(site.replacesId);
        if (old != null && old.replacedById == site.id) old.replacedById = -1;
        _ctx.EventLog.Note(LogCategory.Building, "build.site-given-up", About.Building(site.id).At(site.position), "The " + Name(site) + " site at " + site.position + " was given up: building is forbidden there.");
        _ctx.Construction.RemoveBuilding(site);
    }

    // Everything it holds goes on the ground where it stood.
    void DropStock(BuildingData b, GridPos at)
    {
        foreach (var type in new List<ResourceType>(b.storage.Keys))
        {
            var lots = b.TakeStoredLots(type, b.GetStored(type));
            if (Lots.Sum(lots) > 0f) _ctx.Ground.Drop(at, type, lots);
        }
        b.spoiled = 0f;
    }

    string Name(BuildingData b) { return _ctx.Construction.Catalog.Get(b.buildingType).displayName; }
}
