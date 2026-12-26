using System;

/// <summary>
/// Air temperature in °C at any tile and time:
///   lerp(coldestC, hottestC, tile.temperature) + season offset
///   - nightDropC at night + warmth of the strongest finished building nearby;
///     near a lit fire with warmthAtLeastC, at least that warm.
/// Inside a finished home (a dwelling) it is the indoor temperature instead —
/// outdoor + insulation + whatever the fire adds (HouseRules, HousingSystem) —
/// unless a nearby camp fire makes the spot even warmer.
/// Numbers in senses.json ("temperature") and buildings.json (warmthC/Radius, insulationC).
/// </summary>
public class TemperatureModel
{
    private readonly WorldGrid _grid;
    private readonly GameCalendar _calendar;
    private readonly ConfigDatabase _config;
    private readonly BuildingCatalog _catalog;

    public TemperatureModel(WorldGrid grid, GameCalendar calendar, ConfigDatabase config)
    {
        _grid     = grid;
        _calendar = calendar;
        _config   = config;
        _catalog  = new BuildingCatalog(config);
    }

    public float AirTemperatureC(GridPos pos)
    {
        float open = Math.Max(OutdoorC(pos) + BuildingWarmthC(pos), FireFloorC(pos));
        var home = HomeAt(pos);
        if (home == null) return open;
        return Math.Max(open, IndoorC(home));
    }

    /// Inside a home right now: outdoor + insulation + this hour's heating.
    public float IndoorC(BuildingData home)
    {
        return HouseRules.IndoorC(_catalog.Get(home.buildingType), OutdoorC(home.position), home.heatingC);
    }

    /// The finished dwelling on this tile, or null.
    public BuildingData HomeAt(GridPos pos)
    {
        var b = _grid.GetBuildingAt(pos);
        if (b == null || !b.isConstructed || !_catalog.Get(b.buildingType).dwelling) return null;
        return b;
    }

    /// Climate + season + time of day, without buildings.
    public float OutdoorC(GridPos pos)
    {
        float c = DayOutdoorC(pos);
        if (IsNight(_calendar.Hour)) c -= _config.Temperature.nightDropC;
        return c;
    }

    /// Tonight's outdoor temperature here (used to plan firewood).
    public float NightOutdoorC(GridPos pos) { return DayOutdoorC(pos) - _config.Temperature.nightDropC; }

    float DayOutdoorC(GridPos pos)
    {
        var t    = _config.Temperature;
        var tile = _grid.GetTile(pos);
        float climate = tile != null ? tile.temperature : 0.5f;
        return MathUtil.Lerp(t.coldestC, t.hottestC, climate) + SeasonOffsetC(_calendar.CurrentSeason);
    }

    /// The warmth a lit fire in range keeps the air at (warmthAtLeastC), or
    /// float.MinValue with none.
    public float FireFloorC(GridPos pos)
    {
        float best = float.MinValue;
        foreach (var b in _grid.Buildings)
        {
            if (!b.isConstructed) continue;
            var def = _catalog.Get(b.buildingType);
            if (def.warmthAtLeastC <= best || def.warmthAtLeastC == 0f) continue;
            if (b.DistanceTo(pos) > def.warmthRadius || !FireSystem.IsLit(b, def)) continue;
            best = def.warmthAtLeastC;
        }
        return best;
    }

    /// Warmth from the strongest finished building in range (sources do not stack).
    /// Dwellings warm only their inside (IndoorC), not their surroundings.
    public float BuildingWarmthC(GridPos pos)
    {
        float best = 0f;
        foreach (var b in _grid.Buildings)
        {
            if (!b.isConstructed) continue;
            var cfg = _config.GetBuilding(b.buildingType);
            if (cfg.dwelling) continue;
            if (cfg.warmthC <= best) continue;
            if (b.DistanceTo(pos) <= cfg.warmthRadius && FireSystem.IsLit(b, _catalog.Get(b.buildingType))) best = cfg.warmthC;
        }
        return best;
    }

    public float SeasonOffsetC(Season season)
    {
        var t = _config.Temperature;
        switch (season)
        {
            case Season.Summer: return t.summerOffsetC;
            case Season.Autumn: return t.autumnOffsetC;
            case Season.Winter: return t.winterOffsetC;
            default:            return t.springOffsetC;
        }
    }

    public bool IsNight(int hour)
    {
        var t = _config.Temperature;
        return GameCalendar.IsHourInWindow(hour, t.nightStartHour, t.nightEndHour);
    }

    /// Nearest passable tile within radius where this creature would sleep comfortably.
    /// Returns null if there is none (or if the current tile already is).
    /// `allowed` can rule tiles out (e.g. other families' homes).
    public GridPos? FindComfortableSpot(CharacterSheet s, GridPos from, int radius, Func<GridPos, bool> allowed = null)
    {
        if ((allowed == null || allowed(from)) && WakeRules.IsComfortable(s, AirTemperatureC(from))) return null;

        GridPos? best = null;
        float bestDist = float.MaxValue;
        foreach (var tile in _grid.GetTilesInRadius(from, radius))
        {
            if (!tile.IsStandable) continue;
            if (allowed != null && !allowed(tile.Position)) continue;
            float d = GridPos.Distance(from, tile.Position);
            if (d >= bestDist) continue;
            if (!WakeRules.IsComfortable(s, AirTemperatureC(tile.Position))) continue;
            best = tile.Position;
            bestDist = d;
        }
        return best;
    }
}
