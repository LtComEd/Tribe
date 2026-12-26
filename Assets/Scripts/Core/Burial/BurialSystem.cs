using System;
using System.Collections.Generic;

/// <summary>
/// The dead are buried outside the camp (individuals.json "burial"):
///   1. On a death a grave is chosen and a Bury task posted: the first grave
///      on a random free tile `graveDistance` tiles from the camp centre,
///      later ones on the free tile nearest it. Grave tiles can't be built on
///      (TileData.isReserved).
///   2. An adult takes the Bury task: walks to the body, carries it to the
///      grave and digs and fills it (`digHours`). Put aside, the body is laid
///      down where its bearer stands, for whoever takes the task next.
///   3. Buried, a Gravestone task asks the carpenter to carry stone there and
///      carve a gravestone with the name, birth date and death date.
///   4. The funeral: relatives and friends get a Funeral task to gather at the
///      grave, the next day at `ceremonyHour` (or later today), for
///      `ceremonyHours`. Being there restores Social.
/// State is the list of graves and the first grave's tile, both saved.
/// </summary>
public class BurialSystem
{
    private readonly SimulationContext _ctx;
    private readonly List<Grave> _graves = new List<Grave>();
    private bool    _hasGraveyard;
    private GridPos _graveyard;

    public BurialSystem(SimulationContext ctx)
    {
        _ctx = ctx;
        ctx.Tribe.MemberDied += OnMemberDied;
    }

    BurialConfig Cfg { get { return _ctx.Config.Individuals.burial; } }

    public IList<Grave> Graves { get { return _graves; } }
    public GridPos? Graveyard { get { return _hasGraveyard ? _graveyard : (GridPos?)null; } }

    public Grave GraveOf(int deceasedId)
    {
        foreach (var g in _graves) if (g.deceasedId == deceasedId) return g;
        return null;
    }

    public Grave GraveAt(GridPos tile)
    {
        foreach (var g in _graves) if (g.tile == tile && g.state != GraveState.AwaitingBurial) return g;
        return null;
    }

    /// A body lying here, waiting to be buried (not being carried).
    public Grave BodyAt(GridPos tile)
    {
        foreach (var g in _graves)
            if (g.state == GraveState.AwaitingBurial && g.carrierId < 0 && g.bodyTile == tile) return g;
        return null;
    }

    /// A grave waits for its gravestone: the tribe needs a carpenter.
    public bool NeedsBuilder
    {
        get { foreach (var g in _graves) if (g.state == GraveState.Buried) return true; return false; }
    }

    // ── A death ──────────────────────────────────────────────────────────────

    void OnMemberDied(Character c, string cause)
    {
        // Someone carrying a body lays it down where they fell.
        foreach (var g in _graves)
            if (g.carrierId == c.Id) LayDown(g, c.Body.TilePosition);

        var s   = c.Sheet;
        var cal = _ctx.Calendar;
        var grave = new Grave
        {
            deceasedId = s.id, name = s.FullName,
            birthDay = s.birthDayOfYear, birthYear = BurialRules.BirthYear(s.age, s.birthDayOfYear, cal.DayOfYear, cal.Year),
            deathDay = cal.DayOfYear, deathYear = cal.Year,
            bodyTile = c.Body.TilePosition, state = GraveState.AwaitingBurial
        };
        grave.tile = ChooseTile(grave.bodyTile);
        var tile = _ctx.Grid.GetTile(grave.tile);
        if (tile != null) tile.isReserved = true;
        _graves.Add(grave);
        PostBurial(grave);
    }

    /// The first grave: a random free tile graveDistance from the camp; later:
    /// the free tile nearest the first.
    GridPos ChooseTile(GridPos fallback)
    {
        var camp = _ctx.Planner.CampCentre ?? fallback;
        // The player's graveyard zones come first: the free tile there
        // nearest the first grave (or the camp).
        if (_ctx.Zones.HasGraveyard)
        {
            var near = _hasGraveyard ? _graveyard : camp;
            GridPos? best = null; float bestD = float.MaxValue;
            foreach (var p in _ctx.Zones.GraveyardTiles())
            {
                float d = GridPos.Distance(near, p);
                if (d < bestD && Free(p)) { best = p; bestD = d; }
            }
            if (best != null)
            {
                if (!_hasGraveyard) { _graveyard = best.Value; _hasGraveyard = true; }
                return best.Value;
            }
        }
        if (!_hasGraveyard)
        {
            for (int i = 0; i < 64 && !_hasGraveyard; i++)
            {
                double a = _ctx.Random.NextDouble() * 2.0 * Math.PI;
                var p = camp + new GridPos((int)Math.Round(Math.Cos(a) * Cfg.graveDistance),
                                           (int)Math.Round(Math.Sin(a) * Cfg.graveDistance));
                if (Free(p)) { _graveyard = p; _hasGraveyard = true; }
            }
            if (!_hasGraveyard)
            {
                var ring = Nearest(camp, (int)Cfg.graveDistance + Cfg.graveSearchRadius, (int)Cfg.graveDistance);
                _graveyard = ring ?? fallback;
                _hasGraveyard = true;
            }
            if (Free(_graveyard)) return _graveyard;
        }
        return Nearest(_graveyard, Cfg.graveSearchRadius, 0)
            ?? Nearest(_graveyard, Cfg.graveSearchRadius * 3, 0)
            ?? fallback;
    }

    bool Free(GridPos p)
    {
        var t = _ctx.Grid.GetTile(p);
        return t != null && t.IsBuildable && t.IsStandable && t.noEntry == 0   // buildable excludes graves
            && _ctx.Planner.Reaches(p);   // a graveyard across a river was never reached: the body lay unburied
    }

    /// The free tile nearest `centre`, at least `minDist` and at most `radius` away.
    GridPos? Nearest(GridPos centre, int radius, int minDist)
    {
        GridPos? best = null;
        float bestD = float.MaxValue;
        for (int dx = -radius; dx <= radius; dx++)
        for (int dy = -radius; dy <= radius; dy++)
        {
            var p = centre + new GridPos(dx, dy);
            float d = GridPos.Distance(centre, p);
            if (d > radius || d < minDist || d >= bestD || !Free(p)) continue;
            best = p; bestD = d;
        }
        return best;
    }

    // ── Tasks ────────────────────────────────────────────────────────────────

    void PostBurial(Grave g)
    {
        _ctx.Tasks.Post(new GameTask
        {
            kind = GameTaskKind.Bury, origin = TaskOrigin.System, priority = Cfg.buryPriority,
            timing = Cfg.parsedBuryTiming, adultsOnly = true, targetCreatureId = g.deceasedId,
            hasTargetTile = true, targetTile = g.carrierId >= 0 ? g.tile : g.bodyTile,
            label = "Bury " + g.name
        });
    }

    void PostGravestone(Grave g)
    {
        var tasks = _ctx.Config.Individuals.tasks;
        _ctx.Tasks.Post(new GameTask
        {
            kind = GameTaskKind.Gravestone, origin = TaskOrigin.System, priority = tasks.priorities.jobTask,
            timing = tasks.timing.jobTaskTiming, adultsOnly = true, hasRequiredJob = true, requiredJob = JobType.Carpenter,
            targetCreatureId = g.deceasedId, hasTargetTile = true, targetTile = g.tile,
            resource = ResourceType.Stone, amount = Cfg.gravestoneStone,
            label = "A gravestone for " + g.name
        });
    }

    GameTask TaskFor(GameTaskKind kind, Grave g)
    {
        return _ctx.Tasks.Find(t => t.kind == kind && t.targetCreatureId == g.deceasedId && !t.IsFinished);
    }

    /// Is this burial, gravestone or funeral task still to do?
    public bool StillNeeded(GameTask t)
    {
        var g = GraveOf(t.targetCreatureId);
        if (g == null) return false;
        switch (t.kind)
        {
            case GameTaskKind.Bury:       return g.state == GraveState.AwaitingBurial;
            case GameTaskKind.Gravestone: return g.state == GraveState.Buried;
            case GameTaskKind.Funeral:    return g.state != GraveState.AwaitingBurial && !g.ceremonyHeld;
            default:                      return false;
        }
    }

    // ── Steps (called by BoardBehaviour) ─────────────────────────────────────

    /// The bearer reached the body and lifts it.
    public bool PickUpBody(Grave g, CharacterSheet bearer, GameTask t)
    {
        if (g.state != GraveState.AwaitingBurial) return false;
        if (g.carrierId >= 0 && g.carrierId != bearer.id) return false;
        g.carrierId = bearer.id;
        if (t != null) t.targetTile = g.tile;
        _ctx.EventLog.Note(LogCategory.Burial, "burial.carried", About.Creature(g.deceasedId).At(g.tile), bearer.FullName + " carries " + g.name + " to the grave.");
        return true;
    }

    /// An hour's digging at the grave; true once the dead lies buried.
    public bool Dig(Grave g, CharacterSheet bearer, float hours)
    {
        if (g.state != GraveState.AwaitingBurial || g.carrierId != bearer.id) return false;
        g.dugHours += hours;
        if (g.dugHours < Cfg.digHours - 1e-4f) return false;
        g.state     = GraveState.Buried;
        g.carrierId = -1;
        g.bodyTile  = g.tile;
        var cal = _ctx.Calendar;
        g.ceremonyHour = BurialRules.CeremonyStart(cal.TotalHours, cal.Hour, Cfg.ceremonyHour, Cfg.gatherLeadHours);
        _ctx.EventLog.Note(LogCategory.Burial, "burial.buried", About.Creature(g.deceasedId).At(g.tile), bearer.FullName + " buried " + g.name + " outside the camp.");
        PostGravestone(g);
        return true;
    }

    /// The carpenter sets down the stone (once) and carves; true once the gravestone stands.
    public bool Carve(Grave g, CharacterSheet carver, Cargo cargo, float hours)
    {
        if (g.state != GraveState.Buried) return false;
        if (!g.stonePlaced)
        {
            if (cargo.Get(ResourceType.Stone) < Cfg.gravestoneStone - Cargo.Epsilon) return false;
            cargo.Take(ResourceType.Stone, Cfg.gravestoneStone);
            g.stonePlaced = true;
        }
        g.carvedHours += hours;
        if (g.carvedHours < Cfg.carveHours - 1e-4f) return false;
        g.state = GraveState.Marked;
        _ctx.EventLog.Note(LogCategory.Burial, "burial.gravestone", About.Creature(g.deceasedId).At(g.tile), carver.FullName + " set a gravestone: " + g.Inscription + ".");
        return true;
    }

    /// The stone still needed (none once it is placed).
    public float StoneNeeded(Grave g) { return g.stonePlaced ? 0f : Cfg.gravestoneStone; }

    /// An hour at the funeral. True once it is over.
    public bool Attend(Grave g, CharacterSheet mourner)
    {
        long now = _ctx.Calendar.TotalHours;
        if (now >= g.ceremonyHour && !g.ceremonyHeld)
        {
            if (!g.mourners.Contains(mourner.id)) g.mourners.Add(mourner.id);
            mourner.Social = Math.Min(100f, mourner.Social + Cfg.socialPerCeremonyHour);
        }
        return g.ceremonyHeld || now >= g.ceremonyHour + (long)Math.Ceiling(Cfg.ceremonyHours);
    }

    // ── Every hour ───────────────────────────────────────────────────────────

    public void OnHour()
    {
        long now = _ctx.Calendar.TotalHours;
        foreach (var g in _graves)
        {
            switch (g.state)
            {
                case GraveState.AwaitingBurial:
                {
                    var task = TaskFor(GameTaskKind.Bury, g);
                    if (g.carrierId >= 0)
                    {
                        var bearer = _ctx.Tribe.FindMember(g.carrierId);
                        bool holds = bearer != null && task != null && task.assigneeId == g.carrierId
                                     && task.status == GameTaskStatus.Active;
                        if (bearer == null) g.carrierId = -1;
                        else if (!holds) LayDown(g, bearer.Body.TilePosition);
                        else g.bodyTile = bearer.Body.TilePosition;
                    }
                    if (task == null) PostBurial(g);
                    else if (g.carrierId < 0) task.targetTile = g.bodyTile;
                    break;
                }
                case GraveState.Buried:
                    if (TaskFor(GameTaskKind.Gravestone, g) == null) PostGravestone(g);
                    break;
            }
            if (g.state != GraveState.AwaitingBurial) Funeral(g, now);
        }
    }

    void LayDown(Grave g, GridPos at)
    {
        g.carrierId = -1;
        g.bodyTile  = at;
        var task = TaskFor(GameTaskKind.Bury, g);
        if (task != null) task.targetTile = at;
    }

    void Funeral(Grave g, long now)
    {
        if (g.ceremonyHeld) return;
        var cfg = Cfg;
        if (!g.mournersCalled && now >= g.ceremonyHour - (long)Math.Ceiling(cfg.gatherLeadHours))
        {
            g.mournersCalled = true;
            var dead = _ctx.Tribe.FindAnyone(g.deceasedId);
            int called = 0;
            foreach (var c in _ctx.Tribe.Members)
            {
                if (dead == null || _ctx.Carrying.IsCarryAge(c.Sheet)) continue;   // little ones come in arms
                if (!BurialRules.IsMourner(dead, c.Sheet, cfg.friendAffection, _ctx.Tribe.FindAnyone)) continue;
                _ctx.Tasks.Post(new GameTask
                {
                    kind = GameTaskKind.Funeral, origin = TaskOrigin.System, priority = cfg.mournPriority,
                    timing = TaskTiming.DayRound, preassigned = true, assigneeId = c.Id,
                    targetCreatureId = g.deceasedId, hasTargetTile = true, targetTile = g.tile,
                    expiresHour = g.ceremonyHour + (long)Math.Ceiling(cfg.ceremonyHours) + 1,
                    label = "The funeral of " + g.name
                });
                called++;
            }
            if (called == 0)
            {
                g.ceremonyHeld = true;
                _ctx.EventLog.Note(LogCategory.Burial, "burial.no-mourners", About.Creature(g.deceasedId).At(g.tile), "Nobody was left to mourn " + g.name + ".");
                return;
            }
        }
        if (g.mournersCalled && now >= g.ceremonyHour + (long)Math.Ceiling(cfg.ceremonyHours))
        {
            g.ceremonyHeld = true;
            foreach (var t in new List<GameTask>(_ctx.Tasks.All))
                if (t.kind == GameTaskKind.Funeral && t.targetCreatureId == g.deceasedId && !t.IsFinished) _ctx.Tasks.Complete(t);
            var names = new List<string>();
            foreach (int id in g.mourners) { var s = _ctx.Tribe.FindAnyone(id); if (s != null) names.Add(s.firstName); }
            _ctx.EventLog.Note(LogCategory.Burial, "burial.funeral", About.Creature(g.deceasedId).At(g.tile), names.Count > 0
                ? "The funeral of " + g.name + ": " + names.Count + " gathered at the grave (" + string.Join(", ", names.ToArray()) + ")."
                : "Nobody came to the funeral of " + g.name + ".");
        }
    }

    // ── Persistence ──────────────────────────────────────────────────────────

    public Grave[] Capture() { return _graves.ToArray(); }
    public bool CaptureHasGraveyard { get { return _hasGraveyard; } }

    public void Restore(Grave[] graves, bool hasGraveyard, GridPos graveyard)
    {
        _graves.Clear();
        if (graves != null)
            foreach (var g in graves)
            {
                if (g.mourners == null) g.mourners = new List<int>();
                _graves.Add(g);
                var t = _ctx.Grid.GetTile(g.tile);
                if (t != null) t.isReserved = true;
            }
        _hasGraveyard = hasGraveyard;
        _graveyard    = graveyard;
    }
}
