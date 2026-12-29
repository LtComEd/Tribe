using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// The ways down into the dungeon and what comes out of them. Owns the
/// map's entrances (placed once by DungeonPlacer, then saved) and lets the
/// foe of each active one give signs. At first only the first entrance
/// (not far from the camp, the first one people whisper about) is active, so a
/// map has one kind of foe.
///
/// Signs are harm without a fight (SignKind; which ones a foe gives stands in
/// dungeon.json). They come one at a time with quiet days between, more often
/// and stronger as the foe grows bold. Rules:
///   • The village sees traces, not the truth. A theft or a trace is only
///     known once someone awake comes by; until then the HUD counts stolen
///     food as still there (Unnoticed). A noise nobody woke from was never heard.
///     The chronicle never names the foe; the DiagnosticsLog has the truth.
///     Dying land is seen by whoever comes near it, and so is a foe standing
///     about (Lurker): the map shows it only once a villager has seen it.
///   • Never more than maxStolenShare of the tribe's food is taken in a year.
///
/// This is game, not show: it uses the context's IRandom and is saved.
/// Until firstDay it draws no random number and touches nothing.
/// </summary>
public class DungeonSystem
{
    const int Reach = 1;          // tiles from a store or a trace to notice something
    const int SightingsKept = 40;

    readonly SimulationContext _ctx;
    readonly List<DungeonEntrance> _entrances = new List<DungeonEntrance>();
    readonly List<StolenGoods> _stolen = new List<StolenGoods>();
    readonly List<SignTrace>   _traces = new List<SignTrace>();
    readonly List<Blight>      _blights = new List<Blight>();
    readonly List<Lurker>      _lurkers = new List<Lurker>();
    readonly List<FoeSighting> _sightings = new List<FoeSighting>();   // oldest first
    bool _placed;

    public DungeonSystem(SimulationContext ctx) { _ctx = ctx; }

    DungeonConfig Cfg  { get { return _ctx.Config.Dungeon; } }
    FoesConfig    Foes { get { return Cfg.foes; } }
    long          Now  { get { return _ctx.Calendar.TotalHours; } }

    /// The ways down on this map, in the order people whisper about them (empty before there is a camp).
    public IList<DungeonEntrance> Entrances { get { return _entrances.AsReadOnly(); } }
    public IList<StolenGoods>     Stolen    { get { return _stolen.AsReadOnly(); } }
    public IList<SignTrace>       Traces    { get { return _traces.AsReadOnly(); } }
    public IList<Blight>          Blights   { get { return _blights.AsReadOnly(); } }
    /// Foes near the village right now; show only those with seenAt >= 0.
    public IList<Lurker>          Lurkers   { get { return _lurkers.AsReadOnly(); } }
    /// What people saw, oldest first.
    public IList<FoeSighting>     Sightings { get { return _sightings.AsReadOnly(); } }
    long NowMinutes { get { return Now * 60 + _ctx.Calendar.Minute; } }

    // ── Time ─────────────────────────────────────────────────────────────────

    public void OnHour()
    {
        Place();
        Forget();
        if (!Foes.enabled || Now < (long)Foes.firstDay * GameCalendar.HoursPerDay) return;
        Wither();
        foreach (var e in _entrances)
        {
            if (!e.active || e.config.signs.Length == 0) continue;
            if (e.nextSignHour < 0) { PlanNext(e); continue; }
            if (Now < e.nextSignHour) continue;
            GiveSign(e);
            PlanNext(e);
        }
    }

    /// Every minute: has someone come by a robbed store or a trace, or seen something?
    public void Update()
    {
        UpdateLurkers();
        for (int i = 0; i < _stolen.Count; i++)
        {
            if (_stolen[i].noticed) continue;
            var store = _ctx.Grid.GetBuilding(_stolen[i].buildingId);
            var finder = store != null ? Passer(p => GridPos.Chebyshev(store.NearestTileTo(p), p)) : null;
            if (finder != null) FindTheft(finder, store);
        }
        for (int i = _traces.Count - 1; i >= 0; i--)
        {
            var t = _traces[i];
            var finder = Passer(p => GridPos.Chebyshev(t.tile, p));
            if (finder == null) continue;
            _traces.RemoveAt(i);
            Tell("sign.trace", finder, About.Creature(finder.Id).At(t.tile), finder.Sheet.FullName + " finds " + t.text + ".");
        }
        foreach (var b in _blights)
        {
            if (b.noticed || b.killed < 2) continue;      // one dead tree is just a dead tree
            var finder = Passer(p => (int)GridPos.Distance(b.tile, p), b.radius + Foes.blightSeenTiles);
            if (finder == null) continue;
            b.noticed = true;
            Tell("sign.blight", finder, About.Creature(finder.Id).At(b.tile), finder.Sheet.FullName + " sees trees and bushes dying. " + b.text);
        }
    }

    /// Each foe standing about: is it seen, does it go, how far has it got?
    void UpdateLurkers()
    {
        for (int i = _lurkers.Count - 1; i >= 0; i--)
        {
            var l = _lurkers[i];
            if (l.seenAt < 0)
            {
                var seer = Passer(p => (int)GridPos.Distance(l.tile, p), Foes.sightTiles);
                if (seer != null)
                {
                    l.seenAt = NowMinutes;
                    Remember(l.type, l.tile, seer, l.text);
                    Tell("sign.sighting", seer, About.Creature(seer.Id).At(l.tile), seer.Sheet.FullName + " saw " + l.text + ", at the edge of the village.");
                }
                else if (NowMinutes - l.since >= Foes.lurkMinutes) _lurkers.RemoveAt(i);   // nobody ever knew
                continue;
            }
            if (!l.leaving)
            {
                l.leaving = NowMinutes - l.seenAt >= Foes.stareMinutes
                         || Passer(p => GridPos.Chebyshev(l.tile, p), Foes.shyOfPeople) != null;
                if (l.leaving) l.since = NowMinutes;       // from now on: when it took its last step
                continue;
            }
            if (NowMinutes - l.since < Foes.retreatStepMinutes) continue;
            l.since = NowMinutes;
            var next = l.steps < Foes.retreatSteps ? StepHome(l) : null;
            if (next == null) { _lurkers.RemoveAt(i); continue; }
            l.tile = next.Value;
            l.steps++;
        }
    }

    /// The next open tile nearer to where it came from; null: out of sight.
    GridPos? StepHome(Lurker l)
    {
        var home = _entrances.Find(e => (int)e.type == l.type);
        if (home == null) return null;
        GridPos? best = null;
        float least = GridPos.Distance(l.tile, home.position);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                var p = new GridPos(l.tile.x + dx, l.tile.y + dy);
                var t = _ctx.Grid.GetTile(p);
                if (t == null || !t.IsStandable || t.buildingId >= 0) continue;
                float d = GridPos.Distance(p, home.position);
                if (d < least) { least = d; best = p; }
            }
        return best;
    }

    /// Once a day each blight kills some of what still lives there.
    void Wither()
    {
        foreach (var b in _blights)
        {
            long age = Now - b.hour;
            if (age > (long)Foes.blightDays * GameCalendar.HoursPerDay || age % GameCalendar.HoursPerDay != 0) continue;
            for (int x = b.tile.x - b.radius; x <= b.tile.x + b.radius; x++)
                for (int y = b.tile.y - b.radius; y <= b.tile.y + b.radius; y++)
                {
                    var p = new GridPos(x, y);
                    var t = _ctx.Grid.GetTile(p);
                    if (t == null || GridPos.Distance(p, b.tile) > b.radius) continue;
                    for (int i = t.resources.Count - 1; i >= 0; i--)
                    {
                        if (!t.resources[i].IsLivingPlant || _ctx.Random.Value >= Foes.blightDailyDeath) continue;
                        if (!PlantRules.Die(t.resources[i], _ctx.Config.Plants.trees)) t.resources.RemoveAt(i);
                        b.killed++;
                    }
                }
        }
    }

    void Place()
    {
        if (_placed) return;
        var camp = _ctx.Planner.CampCentre;
        if (!camp.HasValue) return;
        _placed = true;
        _entrances.AddRange(DungeonPlacer.Place(_ctx.Grid, camp.Value, _ctx.WorldSeed, Cfg));
        if (_entrances.Count > 0) _entrances[0].active = true;
        foreach (var e in _entrances)
            _ctx.Diagnostics.Info("dungeon.entrance", About.Tile(e.position), e.config.displayName + " at " + e.position + (e.active ? ", active: " + e.config.foe : ""));
    }

    void Forget()
    {
        long yearAgo = Now - GameCalendar.PlayedDaysPerYear * GameCalendar.HoursPerDay;
        _stolen.RemoveAll(s => s.noticed && s.hour <= yearAgo);
        foreach (var s in _stolen)
            if (!s.noticed && _ctx.Grid.GetBuilding(s.buildingId) == null) s.noticed = true;   // the store is gone: nobody will ever know
        _traces.RemoveAll(t => Now - t.hour > (long)Foes.traceDays * GameCalendar.HoursPerDay);
        // Over; the dead trees stay, and for a while someone may still come upon them.
        _blights.RemoveAll(b => Now - b.hour > (long)Foes.blightDays * GameCalendar.HoursPerDay * (b.noticed ? 1 : 5));
    }

    // ── Planning ─────────────────────────────────────────────────────────────

    /// 0 at the first sign, 1 once the foe is as bold as it gets.
    float Boldness(DungeonEntrance e) { return MathUtil.Clamp01((float)e.signs / Math.Max(1, Foes.growSigns)); }

    void PlanNext(DungeonEntrance e)
    {
        var signs = e.config.signs;
        // Any of its signs but the one just given (unless it has no other).
        var may = new List<SignKind>();
        foreach (var s in signs) if ((int)s.parsedKind != e.lastKind && !may.Contains(s.parsedKind) && Dares(e, s.parsedKind)) may.Add(s.parsedKind);
        e.nextKind = may.Count > 0 ? (int)may[_ctx.Random.Range(0, may.Count)] : (int)(Array.Find(signs, s => Dares(e, s.parsedKind)) ?? signs[0]).parsedKind;

        float quiet = MathUtil.Lerp(Foes.quietDaysFirst, Foes.quietDaysLast, Boldness(e)) * _ctx.Random.Range(0.6f, 1.4f);
        int hour = e.nextKind == (int)SignKind.Herds
            ? _ctx.Random.Range(8, 18)                                                              // by day, when it can be seen
            : AtDusk(e.nextKind)
            ? _ctx.Random.Range(Foes.duskFrom, Foes.duskTo + 1)                                     // at dusk, people still up
            : (Foes.nightFrom + _ctx.Random.Range(0, NightHours + 1)) % GameCalendar.HoursPerDay;
        long at = Now + Math.Max(1L, (long)Math.Round(quiet)) * GameCalendar.HoursPerDay;
        e.nextSignHour = at + (hour - _ctx.Calendar.Hour + GameCalendar.HoursPerDay) % GameCalendar.HoursPerDay;
    }

    /// A foe shows itself only once it has grown a little bold.
    bool Dares(DungeonEntrance e, SignKind kind) { return kind != SignKind.Sighting || e.signs >= Foes.sightingsAfter; }

    static bool AtDusk(int kind) { return kind == (int)SignKind.Watched || kind == (int)SignKind.Sighting; }

    int NightHours { get { return (Foes.nightTo - Foes.nightFrom + GameCalendar.HoursPerDay) % GameCalendar.HoursPerDay; } }

    /// The planned sign, or another of the foe's if that one can't be given now.
    void GiveSign(DungeonEntrance e)
    {
        var order = new List<SignConfig>();
        foreach (var s in e.config.signs) if ((int)s.parsedKind == e.nextKind && Dares(e, s.parsedKind)) order.Add(s);
        if (AtDusk(e.nextKind))     // the other one that fits the hour
            foreach (var s in e.config.signs) if (!order.Contains(s) && AtDusk((int)s.parsedKind) && Dares(e, s.parsedKind)) order.Add(s);
        foreach (var s in e.config.signs) if (!order.Contains(s) && Dares(e, s.parsedKind)) order.Add(s);
        foreach (var s in order)
        {
            if (!Give(e, s)) continue;
            e.lastKind = (int)s.parsedKind;
            e.signs++;
            return;
        }
        Truth(e, "sign.none", _ctx.Planner.CampCentre ?? e.position, "found nothing to do");
    }

    /// Give this sign now (the clock does; public for tests). False if there is nothing to do it to.
    public bool Give(DungeonEntrance e, SignConfig sign)
    {
        string text = sign.texts[sign.texts.Length > 1 ? _ctx.Random.Range(0, sign.texts.Length) : 0];
        switch (sign.parsedKind)
        {
            case SignKind.Theft: return Steal(e, sign, text);
            case SignKind.Herds: return FrightenHerds(e, text);
            case SignKind.Trace: return LeaveTrace(e, text);
            case SignKind.Blight: return Blast(e, text);
            case SignKind.Watched: return Watch(e, text);
            case SignKind.Sighting: return Lurk(e, text);
            default:             return Disturb(e, sign.parsedKind, text);
        }
    }

    // ── Theft ────────────────────────────────────────────────────────────────

    /// Hunger the thieves may still take now, so that within a year no more
    /// than maxStolenShare of the food goes (what is there, and what was taken).
    public float MayStillSteal()
    {
        float gone = 0f;
        long yearAgo = Now - GameCalendar.PlayedDaysPerYear * GameCalendar.HoursPerDay;
        foreach (var s in _stolen) if (s.hour > yearAgo) gone += s.value;
        return Math.Max(0f, Foes.maxStolenShare * (_ctx.Food.Total + gone) - gone);
    }

    bool Steal(DungeonEntrance e, SignConfig sign, string text)
    {
        float want = Math.Min(MayStillSteal(),
                              _ctx.Food.Total * MathUtil.Lerp(Foes.theftShareFirst, Foes.theftShareLast, Boldness(e)));

        // Stores with something for it and nobody awake near.
        var stores = new List<BuildingData>();
        foreach (var b in SortedBuildings())
        {
            if (!_ctx.Stockpiles.IsPile(b)) continue;
            bool holds = false;
            foreach (var t in sign.parsedGoods) if (Units(b, t, want) >= 1f) holds = true;
            if (holds && Passer(p => GridPos.Chebyshev(b.NearestTileTo(p), p), Foes.shyTiles) == null) stores.Add(b);
        }
        if (stores.Count == 0) return false;

        var store = stores[_ctx.Random.Range(0, stores.Count)];
        var taken = TakeFood(store, sign.parsedGoods, want, text);
        Truth(e, "sign.theft", store.position, "took " + string.Join(", ", taken.ConvertAll(g => Amount(g.amount, (ResourceType)g.resource)).ToArray()) + " from the " + store.name);
        return true;
    }

    /// Food for at most this much hunger goes from the store, the first goods
    /// first, never beyond the year's limit. Nobody knows until someone comes by.
    public List<StolenGoods> TakeFood(BuildingData store, ResourceType[] goods, float want, string text)
    {
        want = Math.Min(want, MayStillSteal());
        var taken = new List<StolenGoods>();
        foreach (var t in goods)
        {
            float units = Units(store, t, want);
            if (units < 1f) continue;
            float got = Lots.Sum(store.TakeStoredLots(t, units));
            float value = got * _ctx.Food.ValuePerUnit(t);
            want -= value;
            taken.Add(new StolenGoods { hour = Now, buildingId = store.id, resource = (int)t, amount = got, value = value, text = text });
        }
        _stolen.AddRange(taken);
        return taken;
    }

    /// The thief let go of it: it lies on the ground, and is no longer stolen.
    public void GiveBack(StolenGoods g, GridPos at)
    {
        int i = _stolen.FindIndex(s => s.hour == g.hour && s.buildingId == g.buildingId && s.resource == g.resource && s.amount == g.amount);
        if (i >= 0) _stolen.RemoveAt(i);
        _ctx.Ground.Drop(at, (ResourceType)g.resource, g.amount);
    }

    /// Someone saw this foe: for the map and the elder's screen.
    public void Remember(int type, GridPos tile, Character seer, string text)
    {
        _sightings.Add(new FoeSighting { hour = Now, date = _ctx.Calendar.GetDateString(), type = type, tile = tile, seer = seer.Sheet.firstName, text = text });
        if (_sightings.Count > SightingsKept) _sightings.RemoveAt(0);
    }

    /// It stands here and looks (the developer menu).
    public void PlaceLurker(EntranceType type, GridPos at)
    {
        var e = Array.Find(Cfg.entrances, x => x.parsedType == type);
        var sign = e != null ? Array.Find(e.signs, x => x.parsedKind == SignKind.Sighting) : null;
        _lurkers.Add(new Lurker { type = (int)type, tile = at, since = NowMinutes, text = sign != null ? sign.texts[0] : "something strange" });
    }

    public void ClearLurkers() { _lurkers.Clear(); }

    /// Whole units of this in the store that still this much hunger.
    float Units(BuildingData store, ResourceType type, float hunger)
    {
        float per = _ctx.Food.ValuePerUnit(type);
        return per <= 0f ? 0f : (float)Math.Floor(Math.Min(store.GetStored(type), hunger / per));
    }

    /// What was stolen from this store and nobody knows yet: people think it is still there.
    public float Unnoticed(int buildingId, ResourceType type)
    {
        float sum = 0f;
        foreach (var s in _stolen) if (!s.noticed && s.buildingId == buildingId && s.resource == (int)type) sum += s.amount;
        return sum;
    }

    void FindTheft(Character finder, BuildingData store)
    {
        var amounts = new SortedDictionary<int, float>();
        string trace = "";
        foreach (var s in _stolen)
        {
            if (s.noticed || s.buildingId != store.id) continue;
            s.noticed = true;
            float had;
            amounts.TryGetValue(s.resource, out had);
            amounts[s.resource] = had + s.amount;
            trace = s.text;
        }
        var parts = new List<string>();
        foreach (var kv in amounts) parts.Add(Amount(kv.Value, (ResourceType)kv.Key));
        Tell("sign.theft", finder, About.Creature(finder.Id).AndBuilding(store.id).At(store.position),
             finder.Sheet.FullName + " finds food missing from the " + _ctx.Construction.Catalog.Get(store.buildingType).displayName.ToLowerInvariant() + ": " + string.Join(", ", parts.ToArray()) + ". " + trace);
    }

    // ── Noise, smell, cold ───────────────────────────────────────────────────

    bool Disturb(DungeonEntrance e, SignKind kind, string text)
    {
        var at = NearABuilding(3, 6);
        if (at == null) return false;
        float strength = MathUtil.Lerp(Foes.strengthFirst, Foes.strengthLast, Boldness(e));

        var asleep = new List<Character>();
        foreach (var c in _ctx.Tribe.Members) if (SensoryWorld.IsAsleep(c)) asleep.Add(c);
        if (asleep.Count == 0) return false;      // meant for sleepers

        // Never alarming: one frightened shout would wake the whole camp each time.
        string code = "sign.noise", felt = " heard ";
        if (kind == SignKind.Noise) _ctx.Senses.EmitNoise(at.Value, strength, text);
        else if (kind == SignKind.Smell)
        {
            code = "sign.smell"; felt = " smelled ";
            _ctx.Senses.AddScent(at.Value, ScentType.Strange, strength, text);
        }
        else
        {
            code = "sign.chill"; felt = " felt ";
            foreach (var c in asleep)
                _ctx.Senses.Deliver(c, new Stimulus(StimulusKind.Cold, at.Value,
                    strength * WakeRules.Falloff(GridPos.Distance(at.Value, c.Body.TilePosition), Foes.chillTiles), text));
        }

        var woken = asleep.FindAll(c => !SensoryWorld.IsAsleep(c));
        Truth(e, code, at.Value, text + " (" + woken.Count + " woken)");
        if (woken.Count == 0) return true;     // nobody knows it was there
        for (int i = 1; i < woken.Count; i++) Frighten(woken[i]);
        Tell(code, woken[0], About.Creature(woken[0].Id).At(at.Value),
             woken[0].Sheet.FullName + (woken.Count > 1 ? " and " + (woken.Count - 1) + (woken.Count > 2 ? " others" : " other") : "")
             + felt + text + " in the night. Nobody knows what it was.");
        return true;
    }

    // ── Herds and traces ─────────────────────────────────────────────────────

    bool FrightenHerds(DungeonEntrance e, string text)
    {
        var camp = _ctx.Planner.CampCentre;
        if (!camp.HasValue) return false;
        var near = new List<GridPos>();
        foreach (var h in _ctx.Herds.Positions) if (GridPos.Distance(h, camp.Value) <= Foes.herdTiles) near.Add(h);
        if (near.Count == 0) return false;
        // Map order: a loaded game lists its herds in another order than one played on.
        near.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        var herd = near[_ctx.Random.Range(0, near.Count)];
        // It comes between them and the camp, so they run away from the hunters.
        var from = new GridPos(herd.x + 3 * Math.Sign(camp.Value.x - herd.x), herd.y + 3 * Math.Sign(camp.Value.y - herd.y));
        int ran = _ctx.Herds.Scare(from, 7, Foes.herdFleeTiles);
        if (ran == 0) return false;

        Truth(e, "sign.herds", herd, ran + " herds frightened");
        var seer = Passer(p => (int)GridPos.Distance(herd, p), Foes.seenTiles);
        if (seer != null) Tell("sign.herds", seer, About.Creature(seer.Id).At(herd), seer.Sheet.FullName + " sees the game run from the camp. " + text);
        return true;
    }

    bool LeaveTrace(DungeonEntrance e, string text)
    {
        var at = NearABuilding(1, 3);
        if (at == null) return false;
        _traces.Add(new SignTrace { hour = Now, tile = at.Value, text = text });
        Truth(e, "sign.trace", at.Value, "left " + text);
        return true;
    }

    /// Trees and bushes begin to die somewhere not far from the camp.
    bool Blast(DungeonEntrance e, string text)
    {
        var camp = _ctx.Planner.CampCentre;
        if (!camp.HasValue) return false;
        int radius = (int)Math.Round(MathUtil.Lerp(Foes.blightRadiusFirst, Foes.blightRadiusLast, Boldness(e)));
        // Every living plant is a possible middle, if enough others stand round it.
        var plants = new List<GridPos>();
        for (int x = camp.Value.x - Foes.blightTo; x <= camp.Value.x + Foes.blightTo; x++)
            for (int y = camp.Value.y - Foes.blightTo; y <= camp.Value.y + Foes.blightTo; y++)
            {
                var p = new GridPos(x, y);
                float far = GridPos.Distance(p, camp.Value);
                if (far >= Foes.blightFrom && far <= Foes.blightTo && LivingPlants(p) > 0) plants.Add(p);
            }
        for (int tries = 0; tries < 20 && plants.Count > 0; tries++)
        {
            var at = plants[_ctx.Random.Range(0, plants.Count)];
            if (_blights.Exists(b => GridPos.Distance(b.tile, at) < b.radius + radius)) continue;
            int near = 0;
            for (int x = at.x - radius; x <= at.x + radius; x++)
                for (int y = at.y - radius; y <= at.y + radius; y++)
                    if (GridPos.Distance(new GridPos(x, y), at) <= radius) near += LivingPlants(new GridPos(x, y));
            if (near < Foes.blightLeastPlants) continue;
            _blights.Add(new Blight { hour = Now, tile = at, radius = radius, text = text });
            Truth(e, "sign.blight", at, near + " trees and bushes begin to wither");
            return true;
        }
        return false;
    }

    // ── Being watched, sightings ─────────────────────────────────────────────

    /// Someone awake, out of doors and alone feels eyes on them.
    bool Watch(DungeonEntrance e, string text)
    {
        float age = _ctx.Config.Individuals.labour.childWorkAge;
        var awake = new List<Character>();
        foreach (var c in _ctx.Tribe.Members)
            if (c.IsAlive && !SensoryWorld.IsAsleep(c) && c.Sheet.age >= age) awake.Add(c);
        var alone = awake.FindAll(c =>
        {
            var t = _ctx.Grid.GetTile(c.Body.TilePosition);
            return t != null && t.buildingId < 0
                && !awake.Exists(o => o != c && GridPos.Chebyshev(o.Body.TilePosition, c.Body.TilePosition) <= Foes.aloneTiles);
        });
        if (alone.Count == 0) return false;
        var who = alone[_ctx.Random.Range(0, alone.Count)];
        var at = who.Body.TilePosition;
        Truth(e, "sign.watched", at, "watched " + who.Sheet.FullName);
        Tell("sign.watched", who, About.Creature(who.Id).At(at), who.Sheet.FullName + " felt watched, out there alone. " + text);
        return true;
    }

    /// It comes to the edge of the village and stands there (UpdateLurkers does the rest).
    bool Lurk(DungeonEntrance e, string text)
    {
        if (_lurkers.Count > 0) return false;
        int near = (int)Math.Round(MathUtil.Lerp(Foes.lurkTilesFirst, Foes.lurkTilesLast, Boldness(e)));
        var at = NearABuilding(near, near + 3, Foes.shyOfPeople + 1);
        if (at == null) return false;
        _lurkers.Add(new Lurker { type = (int)e.type, tile = at.Value, since = NowMinutes, text = text });
        Truth(e, "sign.sighting", at.Value, "stands at the edge of the village");
        return true;
    }

    int LivingPlants(GridPos p)
    {
        var t = _ctx.Grid.GetTile(p);
        int n = 0;
        if (t != null) foreach (var r in t.resources) if (r.IsLivingPlant) n++;
        return n;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    List<BuildingData> SortedBuildings()
    {
        var list = new List<BuildingData>();
        foreach (var b in _ctx.Grid.Buildings) if (b.isConstructed && !FarmSystem.IsField(b.buildingType)) list.Add(b);
        list.Sort((a, b) => a.id.CompareTo(b.id));
        return list;
    }

    /// Open ground this far from some finished building, with nobody awake within `clear` tiles.
    GridPos? NearABuilding(int from, int to, int clear = 2)
    {
        var buildings = SortedBuildings();
        if (buildings.Count == 0) return null;
        var b = buildings[_ctx.Random.Range(0, buildings.Count)];
        var free = new List<GridPos>();
        for (int x = b.position.x - to; x < b.position.x + b.width + to; x++)
            for (int y = b.position.y - to; y < b.position.y + b.height + to; y++)
            {
                var p = new GridPos(x, y);
                var t = _ctx.Grid.GetTile(p);
                if (t == null || !t.IsStandable || t.buildingId >= 0) continue;
                int d = GridPos.Chebyshev(b.NearestTileTo(p), p);
                if (d < from || d > to) continue;
                if (Passer(q => GridPos.Chebyshev(p, q), clear) == null) free.Add(p);
            }
        return free.Count > 0 ? free[_ctx.Random.Range(0, free.Count)] : (GridPos?)null;
    }

    /// The nearest person awake within so many tiles, old enough to be told apart from a toddler's babble.
    Character Passer(Func<GridPos, int> tiles, int within = Reach)
    {
        Character best = null;
        int least = within + 1;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.IsAlive || SensoryWorld.IsAsleep(c) || _ctx.Fights.IsDown(c.Id) || c.Sheet.age < _ctx.Config.Individuals.labour.childWorkAge) continue;
            int d = tiles(c.Body.TilePosition);
            if (d < least) { least = d; best = c; }
        }
        return best;
    }

    void Frighten(Character c) { c.Sheet.Safety = Math.Max(0f, c.Sheet.Safety - Foes.safetyLoss); }

    /// What the village learns.
    void Tell(string code, Character who, About about, string text)
    {
        Frighten(who);
        _ctx.EventLog.Note(LogCategory.Strange, code, about, text);
    }

    /// What really happened: only behind the scenes.
    void Truth(DungeonEntrance e, string code, GridPos at, string text)
    {
        _ctx.Diagnostics.Info(code, About.Tile(at), e.config.foe + " (" + e.config.displayName + "): " + text);
    }

    static string Amount(float amount, ResourceType type)
    {
        var name = new System.Text.StringBuilder();
        foreach (char c in type.ToString())
        {
            if (char.IsUpper(c) && name.Length > 0) name.Append(' ');
            name.Append(char.ToLowerInvariant(c));
        }
        return Math.Round(amount).ToString(CultureInfo.InvariantCulture) + " " + name;
    }

    // ── Saving ───────────────────────────────────────────────────────────────

    public DungeonSnapshot Capture()
    {
        return new DungeonSnapshot
        {
            placed = _placed,
            entrances = _entrances.ConvertAll(e => new EntranceSnapshot
            {
                type = (int)e.type, x = e.position.x, y = e.position.y, active = e.active, signs = e.signs,
                nextSignHour = e.nextSignHour, nextKind = e.nextKind, lastKind = e.lastKind, nextRaidHour = e.nextRaidHour
            }).ToArray(),
            stolen = _stolen.ToArray(),
            traces = _traces.ToArray(),
            blights = _blights.ToArray(),
            lurkers = _lurkers.ToArray(),
            sightings = _sightings.ToArray()
        };
    }

    public void Restore(DungeonSnapshot s)
    {
        _entrances.Clear(); _stolen.Clear(); _traces.Clear(); _blights.Clear(); _lurkers.Clear(); _sightings.Clear();
        _placed = s.placed;
        foreach (var e in s.entrances)
        {
            var type = (EntranceType)e.type;
            _entrances.Add(new DungeonEntrance
            {
                index = _entrances.Count, type = type, position = new GridPos(e.x, e.y),
                // A kind taken out of dungeon.json stays on this map, but nothing comes from it.
                config = Array.Find(Cfg.entrances, c => c.parsedType == type)
                         ?? new EntranceConfig { type = type.ToString(), displayName = type.ToString(), rumour = "a way down", parsedType = type },
                active = e.active, signs = e.signs, nextSignHour = e.nextSignHour, nextKind = e.nextKind, lastKind = e.lastKind, nextRaidHour = e.nextRaidHour
            });
        }
        _stolen.AddRange(s.stolen);
        _traces.AddRange(s.traces);
        _blights.AddRange(s.blights);
        _lurkers.AddRange(s.lurkers);
        _sightings.AddRange(s.sightings);
    }
}
