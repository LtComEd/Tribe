using System;
using System.Collections.Generic;

/// <summary>
/// Water (individuals.json water). Every hour each person drinks:
///
///   at home   homeLitresPerDay / 24 from the home's water (drinking, cooking,
///             washing); if the home is dry, the drinking share
///             (outsideLitresPerDay / 24) comes from their flask
///   out       outsideLitresPerDay / 24 from their flask; standing at a well
///             or the shore of a river or lake they drink there and top the
///             flask up for free
///
/// Little ones being carried (Carrying.IsCarryAge) get theirs from their food.
/// Without enough to drink, thirst rises (thirstPerHourDry); at 100 it costs
/// dehydrationPerHour HP an hour. With enough, it falls again.
///
/// Where water comes from (WaterBehaviour fills flasks, the CarryWater board
/// task fills homes): a home's own water, a finished well (never runs dry),
/// or a passable tile next to a river or lake.
/// </summary>
public class WaterSystem
{
    private readonly SimulationContext _ctx;
    private List<GridPos> _shore;   // passable tiles next to water, found once (the terrain doesn't change)

    public WaterSystem(SimulationContext ctx) { _ctx = ctx; }

    WaterConfig Cfg { get { return _ctx.Config.Individuals.water; } }

    /// Does this person need water at all? (Not the little ones being carried.)
    public bool Drinks(CharacterSheet s) { return s != null && s.isAlive && !_ctx.Carrying.IsCarryAge(s); }

    public void OnHour()
    {
        foreach (var c in _ctx.Tribe.Members)
            if (c.IsAlive && Drinks(c.Sheet)) DrinkHour(c);
    }

    void DrinkHour(Character c)
    {
        var s = c.Sheet;
        var cfg = Cfg;
        float drink = cfg.outsideLitresPerDay / 24f;
        var at = c.Body.TilePosition;
        var home = _ctx.Housing.HomeOf(s.id);
        float got = 0f;

        if (home != null && home.isConstructed && home.Contains(at) && Capacity(home) > 0f)
        {
            float take = Math.Min(cfg.homeLitresPerDay / 24f, home.waterL);
            home.waterL -= take;
            got = Math.Min(take, drink);
        }
        if (got < drink - 0.0001f)
        {
            if (IsSource(at)) { got = drink; s.FlaskL = cfg.flaskLitres; }      // drink from the well or river, top up
            else
            {
                float sip = Math.Min(drink - got, s.FlaskL);
                s.FlaskL -= sip;
                got += sip;
            }
        }

        bool wasParched = s.Thirst >= 100f;
        if (got >= drink - 0.0001f) s.Thirst = Math.Max(0f, s.Thirst - cfg.thirstRecoverPerHour);
        else
        {
            float shortShare = 1f - got / drink;
            s.Thirst = Math.Min(100f, s.Thirst + cfg.thirstPerHourDry * shortShare);
        }
        if (s.Thirst >= 100f)
        {
            s.CurrentHP -= Math.Max(0, cfg.dehydrationPerHour);
            if (!wasParched) _ctx.EventLog.Note(LogCategory.Water, "water.parched", About.Creature(s.id), s.FullName + " is parched and suffering from thirst!");
        }
    }

    // ── Sources ──────────────────────────────────────────────────────────────

    /// Litres this building holds for its tenants (0: not a home with water).
    public float Capacity(BuildingData b)
    {
        return b == null ? 0f : _ctx.Construction.Catalog.Get(b.buildingType).waterCapacityL;
    }

    public bool IsWell(BuildingData b)
    {
        return b != null && b.isConstructed && _ctx.Construction.Catalog.Get(b.buildingType).waterSource;
    }

    /// Tiles from water or a well one can still fill up (a rope and bucket,
    /// a step down the bank): the standing spot may be moved off the shore.
    public const int Reach = 2;

    /// Can one fill up standing here: within Reach of a finished well, or of
    /// a river or lake?
    public bool IsSource(GridPos at)
    {
        for (int dx = -Reach; dx <= Reach; dx++)
            for (int dy = -Reach; dy <= Reach; dy++)
            {
                var p = new GridPos(at.x + dx, at.y + dy);
                var t = _ctx.Grid.GetTile(p);
                if (t == null) continue;
                if (t.IsWater) return true;
                if (t.buildingId >= 0 && IsWell(_ctx.Grid.GetBuilding(t.buildingId))) return true;
            }
        return false;
    }


    /// The nearest place to fill up within searchRadius (or `radius` tiles;
    /// int.MaxValue: anywhere): a finished well (wellId) or a shore tile
    /// (wellId -1), that `fits` (reachable, allowed). Null if there is none.
    public GridPos? NearestSource(GridPos from, Func<TileData, bool> fits, out int wellId, int radius = 0)
    {
        wellId = -1;
        if (radius <= 0) radius = Math.Max(1, Cfg.searchRadius);
        GridPos? best = null;
        float bestD = float.MaxValue;
        foreach (var b in _ctx.Grid.Buildings)
        {
            if (!IsWell(b)) continue;
            float d = GridPos.Distance(from, b.position);
            if (d > radius || d >= bestD) continue;
            var t = _ctx.Grid.GetTile(b.position);
            if (fits != null && !fits(t)) continue;
            best = b.position; bestD = d; wellId = b.id;
        }
        foreach (var p in Shore())
        {
            float d = GridPos.Distance(from, p);
            if (d > radius || d >= bestD) continue;
            if (fits != null && !fits(_ctx.Grid.GetTile(p))) continue;
            best = p; bestD = d; wellId = -1;
        }
        return best;
    }

    List<GridPos> Shore()
    {
        if (_shore != null) return _shore;
        _shore = new List<GridPos>();
        var g = _ctx.Grid;
        for (int x = 0; x < g.Width; x++)
            for (int y = 0; y < g.Height; y++)
            {
                var t = g.GetTile(x, y);
                if (t == null || !t.IsPassable || t.IsWater) continue;
                foreach (var n in g.GetNeighbours(x, y, false))
                    if (n.IsWater) { _shore.Add(new GridPos(x, y)); break; }
            }
        return _shore;
    }

    // ── Homes ────────────────────────────────────────────────────────────────

    /// A home with tenants whose water has fallen below homeRefillBelowShare.
    public bool HomeNeedsWater(BuildingData home)
    {
        float cap = Capacity(home);
        return cap > 0f && home.isConstructed && home.occupantIds.Count > 0 && home.waterL < cap * Cfg.homeRefillBelowShare;
    }

    /// Still worth another bucket (not nearly full)?
    public bool HomeWantsMore(BuildingData home)
    {
        float cap = Capacity(home);
        return cap > 0f && home.isConstructed && home.occupantIds.Count > 0 && home.waterL < cap - Cfg.bucketLitres * 0.25f;
    }

    /// Pour a bucket into the home; returns the litres that went in (the rest is spilled).
    public float Pour(BuildingData home, float litres)
    {
        float room = Math.Max(0f, Capacity(home) - home.waterL);
        float put = Math.Min(room, Math.Max(0f, litres));
        home.waterL += put;
        return put;
    }

    /// Fill the flask (and drink) from the home's water; true if there was any.
    public bool FillFromHome(CharacterSheet s, BuildingData home)
    {
        if (home == null || home.waterL <= 0f) return false;
        float want = Math.Max(0f, Cfg.flaskLitres - s.FlaskL);
        float take = Math.Min(want, home.waterL);
        home.waterL -= take;
        s.FlaskL += take;
        Quench(s);
        return take > 0f || s.FlaskL > 0f;
    }

    /// Fill the flask at a well or river (never runs dry) and drink.
    public void FillAtSource(CharacterSheet s)
    {
        s.FlaskL = Cfg.flaskLitres;
        Quench(s);
    }

    // A good drink takes the worst thirst away (a flask holds enough).
    void Quench(CharacterSheet s)
    {
        if (s.FlaskL <= 0f) return;
        float litres = Math.Min(s.FlaskL, s.Thirst / 100f * Cfg.outsideLitresPerDay);
        s.FlaskL -= litres;
        s.Thirst = 0f;
    }
}
