using System;
using System.Collections.Generic;

/// <summary>
/// Small attacks by weak foes, and how the village meets them.
///
/// Raids: once a foe has given fights.raidsAfter signs, a few of it come now
/// and then from the direction of its entrance (never while the village is
/// starving). What they are after stands in its "attack" (dungeon.json).
/// Nobody knows of them until someone awake sees them; a raid nobody sees is
/// over without a word, and a robbed store is found like any theft.
///
/// Alarm: whoever sees them first shouts, which wakes sleepers. Everyone near
/// then takes part: grown, fit people roll a d20 plus their fear rating
/// against the foe's dread; who stands goes for the foes, who doesn't runs
/// home, as do children, the pregnant, the hurt and whoever carries a child.
/// Whoever is further off (fights.callTiles) and hears the call comes too, if
/// they are fit and find the courage; the others go on with their day.
/// Nerves are tested again when someone is badly hurt or a companion falls.
///
/// Foes don't enter homes and leave children alone. They may lose heart and run
/// when hurt, when one of them falls, and once, when they first find themselves
/// outnumbered two to one.
///
/// Whoever loses all health is struck down: they lie for some hours with one
/// point left; only rarely someone dies. Whoever struck a blow or took one
/// while standing gains battle experience.
///
/// While someone takes part, this system moves them and their Brain waits
/// (Brain.JoinFight / LeaveFight). Uses the context's IRandom; saved.
/// </summary>
public class FightSystem
{
    const int PathMinutes = 5;
    const int BlockTiles  = 3;      // a foe this near and nearer to home bars the way there

    readonly SimulationContext _ctx;
    readonly List<Foe>     _foes     = new List<Foe>();
    readonly List<Raid>    _raids    = new List<Raid>();
    readonly List<Fighter> _fighters = new List<Fighter>();
    int _nextId = 1;

    /// For the view: a blow was struck.
    public event Action<Blow> Struck;
    /// Someone was killed by a foe of this EntranceType.
    public event Action<int> Killed;

    public FightSystem(SimulationContext ctx)
    {
        _ctx = ctx;
        ctx.Tribe.MemberDied += (c, cause) => _fighters.RemoveAll(f => f.id == c.Id);
    }

    FightsConfig Cfg { get { return _ctx.Config.Dungeon.fights; } }
    long Now { get { return _ctx.Calendar.TotalHours * GameCalendar.MinutesPerHour + _ctx.Calendar.Minute; } }

    public IList<Foe>     Foes     { get { return _foes.AsReadOnly(); } }
    public IList<Raid>    Raids    { get { return _raids.AsReadOnly(); } }
    public IList<Fighter> Fighters { get { return _fighters.AsReadOnly(); } }

    /// Is there a fight the village knows of?
    public bool IsOn { get { return _raids.Exists(r => r.seen && !r.over); } }

    public Fighter FighterOf(int id) { return _fighters.Find(f => f.id == id); }
    public bool    IsDown(int id)    { var f = FighterOf(id); return f != null && f.Stance == Stance.Down; }
    public Raid    RaidOf(Foe f)     { return _raids.Find(r => r.id == f.raidId); }
    public AttackConfig AttackOf(int type)
    {
        var e = Array.Find(_ctx.Config.Dungeon.entrances, x => (int)x.parsedType == type);
        return e != null ? e.attack : new AttackConfig();
    }

    /// The numbers of this foe, at its level.
    public AttackConfig AttackOf(Foe f) { return FightRules.AtLevel(AttackOf(f.type), f.level, Cfg.foeLevel); }

    // ── Planning ─────────────────────────────────────────────────────────────

    public void OnHour()
    {
        var foes = _ctx.Config.Dungeon.foes;
        if (!Cfg.enabled || !foes.enabled) return;
        long hour = _ctx.Calendar.TotalHours;
        if (hour < (long)foes.firstDay * GameCalendar.HoursPerDay) return;
        foreach (var e in _ctx.Dungeon.Entrances)
        {
            if (!e.active || e.signs < Cfg.raidsAfter) continue;
            if (e.nextRaidHour < 0) { PlanNext(e, 0.3f); continue; }
            if (hour < e.nextRaidHour) continue;
            if (_raids.Count > 0 || IsStarving || !Start(e)) e.nextRaidHour = hour + GameCalendar.HoursPerDay;   // tomorrow, then
            else PlanNext(e, 1f);
        }
    }

    void PlanNext(DungeonEntrance e, float share)
    {
        var a = e.config.attack;
        int span = (a.hourTo - a.hourFrom + GameCalendar.HoursPerDay) % GameCalendar.HoursPerDay;
        int at   = (a.hourFrom + _ctx.Random.Range(0, span + 1)) % GameCalendar.HoursPerDay;
        long days = Math.Max(1L, (long)Math.Round(Cfg.quietDays * share * _ctx.Random.Range(0.6f, 1.4f)));
        e.nextRaidHour = _ctx.Calendar.TotalHours + days * GameCalendar.HoursPerDay
                       + (at - _ctx.Calendar.Hour + GameCalendar.HoursPerDay) % GameCalendar.HoursPerDay;
    }

    bool IsStarving
    {
        get
        {
            int n = 0;
            foreach (var c in _ctx.Tribe.Members) if (c.IsAlive && c.Sheet.IsStarving) n++;
            return n * 5 > _ctx.Tribe.Population;
        }
    }

    int FitAdults
    {
        get { int n = 0; foreach (var c in _ctx.Tribe.Members) if (FightRules.IsFit(c.Sheet, Cfg)) n++; return n; }
    }

    /// The foe of this entrance attacks now (the clock does; also the developer menu). False: nothing to attack.
    public bool Start(DungeonEntrance e)
    {
        var a = e.config.attack;
        BuildingData store = a.parsedAim == RaidAim.Store ? AStore(a, null) : null;
        GridPos goal;
        if (store != null) goal = store.position;
        else
        {
            var victim = Victim(a, null);
            if (victim != null) goal = victim.Body.TilePosition;
            else if (_ctx.Planner.CampCentre.HasValue && _ctx.Tribe.Population > 0) goal = _ctx.Planner.CampCentre.Value;
            else return false;
        }
        var from = ComingFrom(goal, e.position);
        if (from == null) return false;
        int n = FightRules.Numbers(FitAdults, MathUtil.Clamp01((float)e.signs / Math.Max(1, _ctx.Config.Dungeon.foes.growSigns)), a.numbers, Cfg);
        return Place(e.type, from.Value, n, store) != null;
    }

    /// Put so many foes on the map at this place (free tiles round it); they act at once.
    public Raid Place(EntranceType type, GridPos at, int count, BuildingData store = null)
    {
        var a = AttackOf((int)type);
        var spots = FreeTiles(at, count);
        if (spots.Count == 0) return null;
        if (store == null && a.parsedAim == RaidAim.Store) store = AStore(a, at);
        var raid = new Raid
        {
            id = _nextId++, type = (int)type, aim = (int)(store == null && a.parsedAim == RaidAim.Store ? RaidAim.Village : a.parsedAim),
            since = Now, from = at, buildingId = store != null ? store.id : -1, count = spots.Count
        };
        _raids.Add(raid);
        foreach (var p in spots)
            _foes.Add(new Foe { id = _nextId++, raidId = raid.id, type = raid.type, hp = a.hp, since = Now, turnedAt = p, walk = new PathFollower(p) });
        _ctx.Diagnostics.Info("raid.start", About.Tile(at), FoeName(raid.type) + ": " + spots.Count + " come, after " + (RaidAim)raid.aim
                              + (store != null ? " (" + store.name + ")" : ""));
        return raid;
    }

    /// Everything gone at once (developer menu).
    public void Clear()
    {
        foreach (var f in new List<Fighter>(_fighters)) Release(f);
        foreach (var f in _foes) Drop(f);
        _foes.Clear(); _raids.Clear(); _fighters.Clear();
    }

    string FoeName(int type)
    {
        var e = Array.Find(_ctx.Config.Dungeon.entrances, x => (int)x.parsedType == type);
        return e != null ? e.foe : ((EntranceType)type).ToString();
    }

    /// The nearest store with something it wants, or any of them (near null).
    BuildingData AStore(AttackConfig a, GridPos? near)
    {
        var stores = new List<BuildingData>();
        foreach (var b in _ctx.Grid.Buildings)
        {
            if (!b.isConstructed || !_ctx.Stockpiles.IsPile(b)) continue;
            foreach (var g in a.parsedGoods) if (b.GetStored(g) >= 1f) { stores.Add(b); break; }
        }
        if (stores.Count == 0) return null;
        stores.Sort((x, y) => x.id.CompareTo(y.id));
        if (!near.HasValue) return stores[_ctx.Random.Range(0, stores.Count)];
        BuildingData best = null;
        foreach (var b in stores) if (best == null || b.DistanceTo(near.Value) < best.DistanceTo(near.Value)) best = b;
        return best;
    }

    /// Whom it goes for: grown people out of doors, away from a fire it fears.
    /// From nowhere (null) a Loner foe picks whoever is furthest from the others; else the nearest.
    Character Victim(AttackConfig a, GridPos? from)
    {
        Character best = null;
        float least = float.MaxValue;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!IsPrey(c, a)) continue;
            var p = c.Body.TilePosition;
            float d;
            if (from.HasValue) d = GridPos.Distance(from.Value, p);
            else if (a.parsedAim == RaidAim.Loner) d = -Loneliness(c);
            else d = _ctx.Planner.CampCentre.HasValue ? GridPos.Distance(_ctx.Planner.CampCentre.Value, p) : 0f;
            if (d < least) { least = d; best = c; }
        }
        return best;
    }

    float Loneliness(Character c)
    {
        float near = 30f;
        foreach (var o in _ctx.Tribe.Members)
            if (o != c && o.IsAlive && o.Sheet.IsAdult) near = Math.Min(near, GridPos.Distance(o.Body.TilePosition, c.Body.TilePosition));
        return near;
    }

    bool IsPrey(Character c, AttackConfig a)
    {
        return c.IsAlive && c.Sheet.IsAdult && !IsDown(c.Id) && !IsSheltered(c.Body.TilePosition) && !(a.fearsFire && NearFire(c.Body.TilePosition));
    }

    /// Behind the door of a home.
    bool IsSheltered(GridPos p) { return _ctx.Housing.IsHome(_ctx.Grid.GetBuildingAt(p)); }

    bool NearFire(GridPos p)
    {
        var fire = _ctx.Goods.DumpSite;
        return fire != null && fire.DistanceTo(p) <= Cfg.fireTiles && FireSystem.IsLit(fire, _ctx.Construction.Catalog.Get(fire.buildingType));
    }

    /// Open ground comeFromTiles from the goal, on the side of the entrance, from where one can walk there.
    GridPos? ComingFrom(GridPos goal, GridPos home)
    {
        double angle = Math.Atan2(home.y - goal.y, home.x - goal.x);
        for (int k = 0; k < 12; k++)
        {
            double at = angle + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * Math.PI / 6.0;
            for (int far = Cfg.comeFromTiles; far >= Cfg.comeFromTiles / 2; far -= 4)
            {
                var p = new GridPos(goal.x + (int)Math.Round(Math.Cos(at) * far), goal.y + (int)Math.Round(Math.Sin(at) * far));
                if (IsOpen(p) && _ctx.Pathfinder.FindPath(p, NearestOpen(goal, p) ?? goal) != null) return p;
            }
        }
        return null;
    }

    bool IsOpen(GridPos p)
    {
        var t = _ctx.Grid.GetTile(p);
        return t != null && t.IsStandable && !IsSheltered(p);
    }

    List<GridPos> FreeTiles(GridPos at, int count)
    {
        var list = new List<GridPos>();
        for (int r = 0; r <= 6 && list.Count < count; r++)
            for (int x = at.x - r; x <= at.x + r; x++)
                for (int y = at.y - r; y <= at.y + r; y++)
                {
                    var p = new GridPos(x, y);
                    if (list.Count < count && GridPos.Chebyshev(p, at) == r && IsOpen(p) && !_foes.Exists(f => f.Tile == p)) list.Add(p);
                }
        return list;
    }

    // ── Every minute ─────────────────────────────────────────────────────────

    public void Update()
    {
        if (_raids.Count == 0 && _foes.Count == 0 && _fighters.Count == 0) return;
        foreach (var raid in _raids) { if (!raid.over) Notice(raid); }
        foreach (var f in new List<Fighter>(_fighters)) UpdateFighter(f);
        foreach (var f in new List<Foe>(_foes)) UpdateFoe(f);
        foreach (var raid in new List<Raid>(_raids)) CheckOver(raid);
        _foes.RemoveAll(f => f.mood < 0);
        _raids.RemoveAll(r => r.over && !_foes.Exists(f => f.raidId == r.id));
    }

    // ── The alarm ────────────────────────────────────────────────────────────

    bool IsNight { get { var f = _ctx.Config.Dungeon.foes; int h = _ctx.Calendar.Hour; return h >= f.nightFrom || h < 5; } }

    void Notice(Raid raid)
    {
        if (!raid.seen)
        {
            int sight = IsNight ? Cfg.sightNight : Cfg.sightDay;
            Character seer = null; Foe what = null; float least = sight + 0.01f;
            foreach (var c in _ctx.Tribe.Members)
            {
                if (!CanSee(c)) continue;
                foreach (var f in _foes)
                {
                    float d = GridPos.Distance(f.Tile, c.Body.TilePosition);
                    if (f.raidId == raid.id && f.IsAlive && d < least) { least = d; seer = c; what = f; }
                }
            }
            if (seer == null) return;
            raid.seen = true;
            string crowd = AttackOf(raid.type).crowd;
            _ctx.Dungeon.Remember(raid.type, what.Tile, seer, crowd);
            Tell("raid.seen", About.Creature(seer.Id).At(what.Tile), seer.Sheet.FullName + " sees " + crowd + " coming, and shouts the alarm!");
            _ctx.Senses.EmitNoise(seer.Body.TilePosition, Cfg.shoutLoudness, seer.Sheet.firstName + " shouting the alarm", seer.Id, alarming: true);
            Call(raid, what.Tile);
        }
        foreach (var c in new List<Character>(_ctx.Tribe.Members))
        {
            if (!CanSee(c) && !(c.IsAlive && _foes.Exists(f => f.raidId == raid.id && f.Stands && GridPos.Chebyshev(f.Tile, c.Body.TilePosition) <= 1))) continue;
            if (FighterOf(c.Id) != null || _ctx.Carrying.IsCarryAge(c.Sheet) || c.Sheet.IsCarried) continue;
            if (_foes.Exists(f => f.raidId == raid.id && f.Stands && GridPos.Distance(f.Tile, c.Body.TilePosition) <= Cfg.alarmTiles)) Join(c, raid);
        }
    }

    /// Those awake further off who dare come to help. Each is asked once.
    void Call(Raid raid, GridPos at)
    {
        foreach (var c in new List<Character>(_ctx.Tribe.Members))
        {
            float d = GridPos.Distance(at, c.Body.TilePosition);
            if (d <= Cfg.alarmTiles || d > Cfg.callTiles || !CanSee(c) || FighterOf(c.Id) != null || !MayFight(c) || !Stands(c, raid, 0)) continue;
            Enter(c, raid);
            SetStance(FighterOf(c.Id), c, Stance.Fight);
        }
    }

    bool CanSee(Character c) { return c.IsAlive && !SensoryWorld.IsAsleep(c) && !IsDown(c.Id) && !_ctx.Carrying.IsCarryAge(c.Sheet); }

    void Join(Character c, Raid raid)
    {
        SetStance(Enter(c, raid), c, MayFight(c) && Stands(c, raid, 0) ? Stance.Fight : LosesNerve(c, raid));
    }

    Fighter Enter(Character c, Raid raid)
    {
        var f = new Fighter { id = c.Id, raidId = raid.id, since = Now, nextNerve = Now + Cfg.nerveMinutes,
                              nextBlow = Now + _ctx.Random.Range(1, Cfg.blowMinutes + 1) };   // up, and something to hand
        _fighters.Add(f);
        c.Sheet.Safety = Math.Max(0f, c.Sheet.Safety - Cfg.safetyLoss);
        f.stance = (int)Stance.Flee;
        if (c.Brain != null) c.Brain.JoinFight(BrainState.Fleeing);
        return f;
    }

    bool MayFight(Character c) { return FightRules.IsFit(c.Sheet, Cfg) && _ctx.Carrying.CarriedKg(c.Id) <= 0f; }

    Stance LosesNerve(Character c, Raid raid) { return AttackOf(raid.type).astray && MayFight(c) ? Stance.Astray : Stance.Flee; }

    /// The fear rating at work.
    bool Stands(Character c, Raid raid, int bonus)
    {
        int near = 0;
        foreach (var o in _fighters)
        {
            var m = o.id != c.Id && o.Stance == Stance.Fight ? _ctx.Tribe.FindMember(o.id) : null;
            if (m != null && GridPos.Distance(m.Body.TilePosition, c.Body.TilePosition) <= Cfg.companionTiles) near++;
        }
        int level = 1;
        foreach (var o in _foes) if (o.raidId == raid.id && o.Stands) level = Math.Max(level, o.level);
        var a = FightRules.AtLevel(AttackOf(raid.type), level, Cfg.foeLevel);     // the worst of them frightens
        int help = Math.Min(3, near) + (a.fearsFire && NearFire(c.Body.TilePosition) ? 2 : 0);
        return FightRules.D20(_ctx.Random) + FightRules.FearRating(c.Sheet, Cfg) + help + bonus >= a.dread;
    }

    void SetStance(Fighter f, Character c, Stance s)
    {
        f.stance = (int)s;
        f.since = Now;
        f.nextPath = 0;
        if (c.Brain != null) c.Brain.SetFightState(s == Stance.Fight ? BrainState.Fighting : s == Stance.Down ? BrainState.Unconscious : BrainState.Fleeing);
        if (s == Stance.Down) c.Body.StopMoving();
    }

    // ── People ───────────────────────────────────────────────────────────────

    void UpdateFighter(Fighter f)
    {
        var c = _ctx.Tribe.FindMember(f.id);
        if (c == null || !c.IsAlive) { _fighters.Remove(f); return; }
        var raid = _raids.Find(r => r.id == f.raidId);
        if (f.Stance == Stance.Down)
        {
            if (Now - f.since >= (long)(Cfg.downHours * GameCalendar.MinutesPerHour)) Release(f);
            return;
        }
        if (raid == null || raid.over) { Release(f); return; }
        switch (f.Stance)
        {
            case Stance.Fight: Fight(f, c, raid); break;
            case Stance.Flee:
                Flee(f, c, raid);
                if (Now < f.nextNerve) break;
                f.nextNerve = Now + Cfg.nerveMinutes;
                if (MayFight(c) && _fighters.Exists(o => o.raidId == raid.id && o.Stance == Stance.Fight) && Stands(c, raid, 0)) SetStance(f, c, Stance.Fight);
                break;
            case Stance.Astray: Follow(f, c, raid); break;
        }
    }

    void Fight(Fighter f, Character c, Raid raid)
    {
        Foe foe = null;
        float least = float.MaxValue;
        var here = c.Body.TilePosition;
        foreach (var x in _foes)
        {
            if (x.raidId != raid.id || !x.IsAlive) continue;
            float d = GridPos.Distance(x.Tile, here) + (x.Stands ? 0f : 20f);       // whoever runs is let go, unless at hand
            if (!x.Stands && GridPos.Chebyshev(x.Tile, here) > 1) continue;
            if (d < least) { least = d; foe = x; }
        }
        if (foe == null) { c.Body.StopMoving(); return; }
        if (GridPos.Chebyshev(foe.Tile, here) <= 1)
        {
            c.Body.StopMoving();
            if (Now >= f.nextBlow) { f.nextBlow = Now + Cfg.blowMinutes; Strike(f, c, foe, raid); }
            return;
        }
        if (c.Body.IsMoving && Now < f.nextPath) return;
        f.nextPath = Now + PathMinutes;
        var to = Beside(foe.Tile, here, c.Id);
        if (to.HasValue) c.Body.MoveTo(to.Value);
    }

    void Flee(Fighter f, Character c, Raid raid)
    {
        var here = c.Body.TilePosition;
        if (IsSheltered(here)) { if (!c.Body.IsMoving) return; }
        if (c.Body.IsMoving && Now < f.nextPath) return;
        if (Now < f.nextPath) return;
        f.nextPath = Now + (c.Body.IsMoving ? 30 : PathMinutes);
        var home = _ctx.Housing.HomeOf(c.Id) ?? _ctx.Grid.NearestBuilding(here, _ctx.Housing.IsHome, 60f);
        // Not home through the middle of them: first out of their reach.
        var close = Nearest(raid, here);
        if (home != null && close != null && GridPos.Distance(close.Tile, here) <= BlockTiles
            && home.DistanceTo(close.Tile) < home.DistanceTo(here) && home.DistanceTo(here) > 1.5f)
        {
            var aside = Towards(here, new GridPos(2 * here.x - close.Tile.x, 2 * here.y - close.Tile.y), 6);
            if (aside.HasValue && c.Body.MoveTo(aside.Value)) { f.nextPath = Now + PathMinutes; return; }
        }
        if (home != null && c.Body.MoveTo(_ctx.Standing.SpotAt(home, here, c.Id))) { f.nextPath = Now + 30; return; }
        // No home: to the fire, or simply away.
        var foe = Nearest(raid, here);
        if (foe == null) return;
        var fire = _ctx.Goods.DumpSite;
        if (fire != null && AttackOf(raid.type).fearsFire && c.Body.MoveTo(_ctx.Standing.SpotAt(fire, here, c.Id))) return;
        if (GridPos.Distance(foe.Tile, here) > Cfg.alarmTiles) return;
        var away = Towards(here, new GridPos(2 * here.x - foe.Tile.x, 2 * here.y - foe.Tile.y), 10);
        if (away.HasValue) c.Body.MoveTo(away.Value);
    }

    /// Led astray: after them, away from home, then they come to.
    void Follow(Fighter f, Character c, Raid raid)
    {
        if (f.nextPath == 0)
        {
            f.nextPath = Now + 3 * GameCalendar.MinutesPerHour;
            var to = Towards(c.Body.TilePosition, HomeOf(raid.type) ?? raid.from, Cfg.astrayTiles);
            if (to.HasValue && c.Body.MoveTo(to.Value))
            {
                Tell("raid.astray", About.Creature(c.Id).At(c.Body.TilePosition), c.Sheet.FullName + " walks off after the " + AttackOf(raid.type).crowd + ", as if in a dream.");
                return;
            }
        }
        if (c.Body.IsMoving && Now < f.nextPath) return;
        SetStance(f, c, Stance.Flee);
    }

    void Strike(Fighter f, Character c, Foe foe, Raid raid)
    {
        var a = AttackOf(foe);
        f.fought = true;
        int damage = 0;
        if (FightRules.Hits(FightRules.D20(_ctx.Random), FightRules.Attack(c.Sheet, Cfg), a.defence))
            damage = Math.Max(1, _ctx.Random.Range(1, FightRules.DamageDie(c.Sheet, Cfg) + 1) + c.Sheet.StrMod);
        foe.hp -= damage;
        Raise(false, foe, c, damage);
        if (foe.hp > 0)
        {
            if (foe.Mood == FoeMood.Coming) SetMood(foe, FoeMood.Fighting);
            if (damage > 0 && foe.hp <= a.hp / 2) TestCourage(foe, raid, "hurt", Odds(foe, raid));
            return;
        }
        f.felled++;
        Drop(foe);
        SetMood(foe, FoeMood.Dead);
        foe.walk.Stop();
        Tell("raid.felled", About.Creature(c.Id).At(foe.Tile), c.Sheet.FullName + " strikes down one of the " + a.crowd + ".");
        foreach (var o in _foes) if (o.raidId == raid.id && o.Stands) TestCourage(o, raid, "one fell", Odds(o, raid));
    }

    void Release(Fighter f)
    {
        _fighters.Remove(f);
        var c = _ctx.Tribe.FindMember(f.id);
        if (c == null || !c.IsAlive) return;
        if (f.fought) { c.Sheet.BattleExperience += 1f + f.felled; ClassRules.Fought(c.Sheet, 1f + f.felled); }
        c.Body.StopMoving();
        if (c.Brain != null) c.Brain.LeaveFight();
    }

    // ── Foes ─────────────────────────────────────────────────────────────────

    void SetMood(Foe f, FoeMood m)
    {
        f.mood = (int)m;
        f.since = Now;
        f.nextPath = 0;
        if (m == FoeMood.Leaving) f.turnedAt = f.Tile;
    }

    void UpdateFoe(Foe f)
    {
        var raid = RaidOf(f);
        var a = AttackOf(f);
        f.walk.Advance(f.IsAlive ? a.speed * (f.Mood == FoeMood.Leaving ? 1.2f : 1f) * SimulationContext.TickHours : 0f);
        if (f.Mood == FoeMood.Dead)
        {
            if (Now - f.since >= (long)Cfg.bodyHours * GameCalendar.MinutesPerHour) f.mood = -1;
            return;
        }
        if (f.Mood == FoeMood.Leaving) { Leave(f, raid); return; }
        if (Now - raid.since >= Cfg.patienceMinutes) { SetMood(f, FoeMood.Leaving); return; }

        // Someone at hand: strike. Thieves only at those who stand against them.
        Character near = null;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (GridPos.Chebyshev(c.Body.TilePosition, f.Tile) > 1) continue;
            var who = FighterOf(c.Id);
            // Whoever strikes from a doorstep or the fireside is struck back.
            if (!IsPrey(c, a) && !(who != null && who.Stance == Stance.Fight && c.IsAlive)) continue;
            if (raid.aim == (int)RaidAim.Store && (who == null || who.Stance != Stance.Fight)) continue;
            if (near == null || c.Id == f.targetId) near = c;
        }
        if (near != null)
        {
            if (f.Mood != FoeMood.Fighting) SetMood(f, FoeMood.Fighting);
            f.walk.Stop();
            f.targetId = near.Id;
            if (Now < f.nextBlow) return;
            f.nextBlow = Now + Cfg.blowMinutes;
            if (!f.daunted && Outnumbered(f, raid))
            {
                f.daunted = true;                                                       // it saw the odds and stayed: from now on only blows count
                if (!TestCourage(f, raid, "outnumbered", 0)) return;
            }
            Strike(f, near, raid, a);
            return;
        }
        if (raid.aim == (int)RaidAim.Store) { Rob(f, raid, a); return; }

        if (f.Mood == FoeMood.Fighting) SetMood(f, FoeMood.Coming);
        if (f.walk.IsMoving && Now < f.nextPath) return;
        f.nextPath = Now + PathMinutes;
        var prey = Victim(a, f.Tile);
        if (prey == null || GridPos.Distance(prey.Body.TilePosition, f.Tile) > 2 * Cfg.comeFromTiles)
        {
            Prowl(f, raid, a);
            return;
        }
        f.targetId = prey.Id;
        var to = Beside(prey.Body.TilePosition, f.Tile, -1);
        if (to.HasValue) Walk(f, to.Value);
    }

    /// Nobody to be had: behind doors or by the fire. It goes as near as it
    /// dares and makes itself heard; then someone wakes and sees it.
    void Prowl(Foe f, Raid raid, AttackConfig a)
    {
        var home = _ctx.Grid.NearestBuilding(f.Tile, _ctx.Housing.IsHome, 2f * Cfg.comeFromTiles);
        GridPos? goal = home != null ? home.NearestTileTo(f.Tile) : _ctx.Planner.CampCentre;
        if (!goal.HasValue) return;
        var to = GridPos.Chebyshev(goal.Value, f.Tile) > 1 ? Towards(f.Tile, goal.Value, 3) : null;
        if (to.HasValue && !(a.fearsFire && NearFire(to.Value))) { Walk(f, to.Value); return; }
        f.walk.Stop();
        Stir(f, home != null ? "a knocking at the door" : "something moving in the dark");
    }

    /// A noise now and then that may wake sleepers.
    void Stir(Foe f, string what)
    {
        if (Now < f.nextBlow) return;
        f.nextBlow = Now + Cfg.stirMinutes;
        _ctx.Senses.EmitNoise(f.Tile, Cfg.stirLoudness, what, alarming: true);
    }

    void Rob(Foe f, Raid raid, AttackConfig a)
    {
        var store = _ctx.Grid.GetBuilding(raid.buildingId);
        if (store == null) { SetMood(f, FoeMood.Leaving); return; }
        if (GridPos.Chebyshev(store.NearestTileTo(f.Tile), f.Tile) <= 1)
        {
            f.walk.Stop();
            if (f.Mood != FoeMood.Stealing) { SetMood(f, FoeMood.Stealing); Stir(f, "a rummaging in the " + _ctx.Construction.Catalog.Get(store.buildingType).displayName.ToLowerInvariant()); return; }
            if (Now - f.since < Cfg.stealMinutes) return;
            f.loot = _ctx.Dungeon.TakeFood(store, a.parsedGoods, _ctx.Food.Total * Cfg.lootShare, "The door stood open, and the floor was trampled.").ToArray();
            SetMood(f, FoeMood.Leaving);
            return;
        }
        if (f.Mood != FoeMood.Coming) SetMood(f, FoeMood.Coming);
        if (f.walk.IsMoving && Now < f.nextPath) return;
        f.nextPath = Now + 2 * PathMinutes;
        var to = NearestOpen(store.NearestTileTo(f.Tile), f.Tile);
        if (to == null || !Walk(f, to.Value)) SetMood(f, FoeMood.Leaving);
    }

    void Leave(Foe f, Raid raid)
    {
        if (GridPos.Distance(f.turnedAt, f.Tile) >= Cfg.leaveTiles || Now - f.since >= 4 * GameCalendar.MinutesPerHour) { f.mood = -1; return; }
        if (f.walk.IsMoving) return;
        if (f.nextPath > Now) return;
        if (f.nextPath > 0) { f.mood = -1; return; }          // it got where it wanted, or can't: out of sight
        f.nextPath = Now + 1;
        var to = Towards(f.Tile, HomeOf(f.type) ?? raid.from, Cfg.leaveTiles + 3) ?? Towards(f.Tile, raid.from, Cfg.leaveTiles);
        if (to.HasValue) Walk(f, to.Value);
    }

    bool Walk(Foe f, GridPos to)
    {
        var path = _ctx.Pathfinder.FindPath(f.Tile, to, ignoreImpassable: false);
        if (path == null || path.Count == 0) return to == f.Tile;
        f.walk.SetPath(path);
        return true;
    }

    void Strike(Foe f, Character c, Raid raid, AttackConfig a)
    {
        int damage = 0;
        if (FightRules.Hits(FightRules.D20(_ctx.Random), a.attack, FightRules.Defence(c.Sheet, Cfg)))
            damage = _ctx.Random.Range(1, a.damage + 1);
        Raise(true, f, c, damage);
        if (SensoryWorld.IsAsleep(c)) c.Brain.WakeUp(new Stimulus(StimulusKind.Touch, f.Tile, 1f, "a blow", true));
        if (damage == 0) return;

        var s = c.Sheet;
        s.CurrentHP -= damage;
        s.AddStatus(StatusEffect.Wounded);
        s.Safety = Math.Max(0f, s.Safety - Cfg.safetyLoss / 2f);
        if (Array.IndexOf(raid.wounded, c.Id) < 0)
        {
            Array.Resize(ref raid.wounded, raid.wounded.Length + 1);
            raid.wounded[raid.wounded.Length - 1] = c.Id;
        }
        var me = FighterOf(c.Id);
        if (me != null && me.Stance == Stance.Fight) me.fought = true;
        if (s.CurrentHP <= 0)
        {
            if (_ctx.Random.Value < Cfg.deathChance)
            {
                c.Die("killed by the " + a.crowd);
                if (Killed != null) Killed(f.type);
            }
            else
            {
                s.CurrentHP = 1;
                if (me == null) { Join(c, raid); me = FighterOf(c.Id); }
                SetStance(me, c, Stance.Down);
                Tell("raid.down", About.Creature(c.Id).At(c.Body.TilePosition), s.FullName + " is struck down and lies badly wounded.");
            }
            foreach (var o in new List<Fighter>(_fighters)) Waver(o, raid, c.Body.TilePosition, 0);
            return;
        }
        if (me != null && s.CurrentHP <= s.MaxHP / 2) Waver(me, raid, c.Body.TilePosition, -2);
    }

    /// A fighter who sees this happen may lose their nerve.
    void Waver(Fighter f, Raid raid, GridPos at, int bonus)
    {
        var c = _ctx.Tribe.FindMember(f.id);
        if (c == null || f.Stance != Stance.Fight || f.raidId != raid.id || GridPos.Distance(c.Body.TilePosition, at) > 2 * Cfg.companionTiles) return;
        if (MayFight(c) && Stands(c, raid, bonus)) return;
        SetStance(f, c, LosesNerve(c, raid));
        f.nextNerve = Now + Cfg.nerveMinutes;
    }

    bool Outnumbered(Foe f, Raid raid) { return Against(f) >= 2 * Standing(raid); }

    int Against(Foe f)
    {
        int n = 0;
        foreach (var o in _fighters)
        {
            var c = o.Stance == Stance.Fight ? _ctx.Tribe.FindMember(o.id) : null;
            if (c != null && GridPos.Distance(c.Body.TilePosition, f.Tile) <= 2 * Cfg.companionTiles) n++;
        }
        return n;
    }

    int Standing(Raid raid) { int n = 0; foreach (var f in _foes) if (f.raidId == raid.id && f.Stands) n++; return n; }

    /// How many more of its own stand than people against them, for its courage. Usually below 0.
    int Odds(Foe f, Raid raid) { return Standing(raid) - Against(f); }

    /// Weak foes are easily put off. False: it runs.
    bool TestCourage(Foe f, Raid raid, string why, int odds)
    {
        if (FightRules.D20(_ctx.Random) + AttackOf(f).courage + odds >= 10) return true;
        _ctx.Diagnostics.Info("raid.runs", About.Tile(f.Tile), FoeName(f.type) + ": one runs, " + why + " (" + Standing(raid) + " against " + Against(f)
                              + ", health " + f.hp + " of " + AttackOf(f).hp + ", " + (Now - raid.since) + " min after they came)");
        SetMood(f, FoeMood.Leaving);
        return false;
    }

    /// It lets go of what it carried: food back on the ground.
    void Drop(Foe f)
    {
        foreach (var g in f.loot) _ctx.Dungeon.GiveBack(g, f.Tile);
        f.loot = new StolenGoods[0];
    }

    // ── The end ──────────────────────────────────────────────────────────────

    void CheckOver(Raid raid)
    {
        if (raid.over) return;
        int dead = 0;
        foreach (var f in _foes)
        {
            if (f.raidId != raid.id || f.mood < 0) continue;
            if (f.Stands) return;
            if (!f.IsAlive) dead++;
        }
        raid.over = true;
        _ctx.Diagnostics.Info("raid.over", About.Tile(raid.from), FoeName(raid.type) + ": " + dead + " of " + raid.count + " dead, " + raid.wounded.Length + " people hurt" + (raid.seen ? "" : ", unseen"));
        if (!raid.seen) return;
        var names = new List<string>();
        foreach (int id in raid.wounded)
        {
            var c = _ctx.Tribe.FindMember(id);
            if (c != null && c.IsAlive) names.Add(c.Sheet.firstName);
        }
        string crowd = AttackOf(raid.type).crowd;
        string text = dead == raid.count ? "None of the " + crowd + " got away." : "The " + crowd + " run off" + (dead > 0 ? ", " + dead + (dead == 1 ? " of them lies dead." : " of them lie dead.") : ".");
        if (names.Count == 1) text += " " + names[0] + " is wounded.";
        else if (names.Count > 1) text += " " + string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1] + " are wounded.";
        else text += " Nobody is hurt.";
        Tell("raid.over", About.Tile(raid.from), text);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    Foe Nearest(Raid raid, GridPos p)
    {
        Foe best = null;
        foreach (var f in _foes)
            if (f.raidId == raid.id && f.Stands && (best == null || GridPos.Distance(f.Tile, p) < GridPos.Distance(best.Tile, p))) best = f;
        return best;
    }

    GridPos? HomeOf(int type)
    {
        foreach (var e in _ctx.Dungeon.Entrances) if ((int)e.type == type) return e.position;
        return null;
    }

    /// The free open tile next to `at` that is nearest to `from`; nobody else stands or fights there.
    GridPos? Beside(GridPos at, GridPos from, int me)
    {
        GridPos? best = null;
        float least = float.MaxValue;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                var p = new GridPos(at.x + dx, at.y + dy);
                if (p == at || !IsOpen(p) || _foes.Exists(f => f.IsAlive && f.Tile == p && p != from)) continue;
                if (_fighters.Exists(o => o.id != me && o.Stance == Stance.Fight && TileOf(o.id) == p)) continue;
                float d = GridPos.Distance(p, from);
                if (d < least) { least = d; best = p; }
            }
        return best;
    }

    GridPos TileOf(int id) { var c = _ctx.Tribe.FindMember(id); return c != null ? c.Body.TilePosition : new GridPos(-1, -1); }

    /// The open tile nearest to `at` (at most 3 off), on the side of `from`.
    GridPos? NearestOpen(GridPos at, GridPos from)
    {
        GridPos? best = null;
        float least = float.MaxValue;
        for (int dx = -3; dx <= 3; dx++)
            for (int dy = -3; dy <= 3; dy++)
            {
                var p = new GridPos(at.x + dx, at.y + dy);
                if (!IsOpen(p)) continue;
                float d = 10f * Math.Max(Math.Abs(dx), Math.Abs(dy)) + GridPos.Distance(p, from);
                if (d < least) { least = d; best = p; }
            }
        return best;
    }

    /// An open tile about so far from `from` in this direction that can be walked to; nearer ones if need be.
    GridPos? Towards(GridPos from, GridPos to, int tiles)
    {
        float whole = GridPos.Distance(from, to);
        if (whole < 0.5f) return null;
        for (int far = (int)Math.Ceiling(Math.Min(tiles, Math.Max(whole, tiles))); far >= 1; far = far > 8 ? far - 4 : far - 1)
            foreach (double turn in new[] { 0.0, 0.4, -0.4 })
            {
                double angle = Math.Atan2(to.y - from.y, to.x - from.x) + turn;
                var p = new GridPos(from.x + (int)Math.Round(Math.Cos(angle) * far), from.y + (int)Math.Round(Math.Sin(angle) * far));
                if (p != from && IsOpen(p) && _ctx.Pathfinder.FindPath(from, p) != null) return p;
            }
        return null;
    }

    void Raise(bool byFoe, Foe f, Character c, int damage)
    {
        _ctx.Senses.EmitNoise(f.Tile, Cfg.fightLoudness, "fighting", c.Id, alarming: true);
        if (Struck != null) Struck(new Blow { byFoe = byFoe, foeId = f.id, personId = c.Id, damage = damage });
    }

    void Tell(string code, About about, string text) { _ctx.EventLog.Note(LogCategory.Strange, code, about, text); }

    // ── Saving ───────────────────────────────────────────────────────────────

    public FightSnapshot Capture()
    {
        foreach (var f in _foes) f.body = f.walk.Capture();
        return new FightSnapshot { nextId = _nextId, foes = _foes.ToArray(), raids = _raids.ToArray(), fighters = _fighters.ToArray() };
    }

    public void Restore(FightSnapshot s)
    {
        _nextId = s.nextId;
        _foes.Clear(); _raids.Clear(); _fighters.Clear();
        foreach (var f in s.foes)
        {
            f.walk = new PathFollower(new GridPos(0, 0));
            f.walk.Restore(f.body);
            _foes.Add(f);
        }
        _raids.AddRange(s.raids);
        _fighters.AddRange(s.fighters);
    }
}
