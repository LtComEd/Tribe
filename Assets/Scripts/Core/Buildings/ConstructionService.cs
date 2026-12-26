using System;
using System.Collections.Generic;

/// <summary>
/// Placing buildings and building them up. A new site waits for its building
/// materials (buildings.json buildCost): carpenters carry them from the dump
/// or a stockpile into the site's storage (Deliver); once all are there they
/// are used up and building can start. Raises BuildingPlaced so the Unity
/// layer can draw a sprite.
/// </summary>
public class ConstructionService
{
    public event Action<BuildingData> BuildingPlaced;
    public event Action<BuildingData> BuildingCompleted;
    /// A building is gone: torn down, a cancelled site, or a finished road tile.
    public event Action<BuildingData> BuildingRemoved;

    public BuildingCatalog Catalog { get; private set; }

    private readonly WorldGrid          _grid;
    private readonly ConstructionConfig _rules;
    private readonly GameEventLog       _events;

    public ConstructionService(WorldGrid grid, BuildingCatalog catalog,
                               ConstructionConfig rules, GameEventLog events)
    {
        _grid      = grid;
        Catalog    = catalog;
        _rules     = rules;
        _events    = events;
    }

    /// Try to place a building. Returns the BuildingData, or null if invalid.
    /// The site waits for its materials, unless they come with it
    /// (`skipResourceCheck`: the settlers' camp fire, scripted setups).
    /// `quiet`: no log line (roads, laid many tiles at a time, log once).
    /// `allowTrees`: the site may stand on trees and stumps; it is cleared
    /// before it is built (ClearsBefore, BuildingTasks).
    public BuildingData PlaceBuilding(BuildingType type, GridPos pos, bool skipResourceCheck = false, bool quiet = false, bool allowTrees = false)
    {
        var tile = _grid.GetTile(pos);
        var size = Catalog.Get(type);
        if (tile == null || !_grid.CanPlace(pos, size.width, size.height, allowTrees))
        {
            if (!quiet) _events.Note(LogCategory.Building, "build.cannot-place", About.Tile(pos), "Cannot place " + type + " at " + pos + " — tile not buildable.");
            return null;
        }

        if (FarmSystem.IsField(type) && !FertileFootprint(pos, size.width, size.height))
        {
            _events.Note(LogCategory.Building, "build.infertile", About.Tile(pos), "Cannot place farm at " + pos + " — land too infertile.");
            return null;
        }

        var def = Catalog.Get(type);
        var building = new BuildingData(def, pos);
        building.awaitingMaterials = !skipResourceCheck && def.buildCost.Count > 0;
        if (_grid.PlaceBuilding(building, pos, allowTrees) < 0) return null;

        if (!quiet) _events.Note(LogCategory.Building, "build.started", About.Building(building.id).At(pos), "Construction started: " + def.displayName + " at " + pos + ".");
        if (BuildingPlaced != null) BuildingPlaced(building);
        return building;
    }

    /// Trees or stumps still stand on this site's footprint: it can't be
    /// built (or sown) until they are cleared.
    public bool NeedsClearing(BuildingData site)
    {
        return site != null && !site.isConstructed && _grid.TreesOn(site.position, site.width, site.height) > 0;
    }

    /// Take a building off the map (its tiles are free again; tenants are
    /// without it from now on). What it held is the caller's to deal with.
    public void RemoveBuilding(BuildingData building)
    {
        if (building == null || _grid.GetBuilding(building.id) != building) return;
        _grid.RemoveBuilding(building.id);
        if (BuildingRemoved != null) BuildingRemoved(building);
    }

    /// What this site still lacks of its materials (empty once they are all there).
    public Dictionary<ResourceType, float> Lacking(BuildingData site)
    {
        var lack = new Dictionary<ResourceType, float>();
        if (site == null || !site.awaitingMaterials) return lack;
        foreach (var cost in Catalog.Get(site.buildingType).buildCost)
        {
            float missing = cost.Value - site.GetStored(cost.Key);
            if (missing > Cargo.Epsilon) lack[cost.Key] = missing;
        }
        return lack;
    }

    /// Put carried materials into the site, as much as it still lacks of each.
    /// Once everything is there it is used up and building can begin. Returns
    /// the units delivered.
    public float Deliver(BuildingData site, Cargo cargo)
    {
        float delivered = 0f;
        foreach (var kv in Lacking(site))
        {
            var lots = cargo.TakeLots(kv.Key, Math.Min(kv.Value, cargo.Get(kv.Key)));
            site.AddStored(kv.Key, lots);
            delivered += Lots.Sum(lots);
        }
        if (site != null && site.awaitingMaterials && Lacking(site).Count == 0)
        {
            foreach (var cost in Catalog.Get(site.buildingType).buildCost)
                site.TakeStored(cost.Key, cost.Value);
            site.awaitingMaterials = false;
            _events.Note(LogCategory.Building, "build.materials-in", About.Building(site.id).At(site.position), "The materials for the " + Catalog.Get(site.buildingType).displayName + " at " + site.position + " are there.");
        }
        return delivered;
    }

    /// A builder works on a site for some game-hours. Carpentry speeds it up.
    /// Nothing happens while it still waits for materials.
    public void ProgressConstruction(BuildingData building, CharacterSheet builder, float hours = 1f)
    {
        if (NeedsClearing(building)) return;   // trees or stumps still stand on it
        if (building == null || building.isConstructed || building.awaitingMaterials) return;

        var def = Catalog.Get(building.buildingType);
        float progress   = hours / def.buildHours;
        float skillBonus = 1f + builder.GetSkill(SkillType.Carpentry) / _rules.carpentrySpeedDivisor;
        building.constructionProgress += progress * skillBonus;
        builder.ImproveSkill(SkillType.Carpentry, _rules.carpentrySkillGainPerHour * hours);

        if (building.constructionProgress < 1f) return;
        var type = building.buildingType;
        var name = building.name;
        var at   = building.position;
        Complete(building);   // a road site is gone after this (RoadSystem)
        if (type != BuildingType.Road)   // roads log once, when planned
            _events.Note(LogCategory.Building, "build.completed", About.Building(building.id).AndCreature(builder.id).At(at), builder.FullName + " completed " + name + " at " + at + ".");
    }

    /// Finish a building immediately (e.g. the settlers' first camp fire).
    public void Complete(BuildingData building)
    {
        if (building == null || building.isConstructed) return;
        building.constructionProgress = 1f;
        building.isConstructed = true;
        building.awaitingMaterials = false;
        if (BuildingCompleted != null) BuildingCompleted(building);
    }

    /// Monthly wear. Not implemented yet.
    public void DecayBuildings()
    {
        // TODO: degrade condition; below 30% unusable; at 0 collapse and free the tile.
    }

    /// Every tile of a field's footprint is fertile grassland.
    public bool FertileFootprint(GridPos pos, int width, int height)
    {
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                var t = _grid.GetTile(pos.x + dx, pos.y + dy);
                if (t == null || t.type != TileType.Grass || t.fertility < _rules.farmMinFertility) return false;
            }
        return true;
    }
}
