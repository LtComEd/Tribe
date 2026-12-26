/// <summary>
/// Low-priority ways to pass time (individuals.json "idle"):
///
///   Chat     when Social is below idle.chatBelowSocial: walk over to the
///            nearest awake person within idle.chatRadius and talk for the
///            rest of the hour — both gain idle.socialPerChat Social and
///            affection for each other (FamilyRules.AffectionGainPerHour ×
///            idle.affectionPerChat)
///   Fire     in free time, a single adult (no partner) passes it by the
///            camp fire with idle.singlesByTheFireChance: walks there, then
///            strolls within idle.singlesByTheFireRadius tiles of it
///   Loiter   otherwise: stand about or stroll a few tiles (idle.loiterChance,
///            idle.loiterRadius)
///
/// Day-round, so workers with nothing to do in work hours chat or loiter
/// instead of standing frozen. Loitering always "starts" (it is asked last).
/// </summary>
public class IdleBehaviour
{
    private readonly BrainAgent _a;

    public IdleBehaviour(BrainAgent agent) { _a = agent; }

    IdleConfig Cfg { get { return _a.Config.idle; } }

    // ── Chat ─────────────────────────────────────────────────────────────────

    public bool WantsToChat { get { return _a.Sheet.Social < Cfg.chatBelowSocial; } }

    public bool TryChat()
    {
        var partner = NearestPartner();
        if (partner == null) return false;
        if (!_a.StartTask(BrainTask.Chat(partner.Body.TilePosition, partner.Id), rememberIfUnreachable: false)) return false;
        _a.SetState(BrainState.Chatting);
        return true;
    }

    /// The nearest awake, walking-age person within chatRadius (lowest id on a tie).
    Character NearestPartner()
    {
        Character best = null;
        float bestDist = float.MaxValue;
        var here = _a.Body.TilePosition;
        foreach (var c in _a.Sim.Tribe.Members)
        {
            if (c.Id == _a.Sheet.id || !c.Sheet.isAlive || c.Sheet.IsCarried) continue;
            if (c.Brain == null || c.Brain.IsSleeping) continue;
            float d = GridPos.Distance(here, c.Body.TilePosition);
            if (d > Cfg.chatRadius || d >= bestDist) continue;
            best = c;
            bestDist = d;
        }
        return best;
    }

    /// Chat step finished: talk, if the other is still close (they may have walked off).
    public void CompleteChat(BrainTask step)
    {
        var other = _a.Sim.Tribe.FindMember(step.characterId);
        if (other == null || !other.Sheet.isAlive || other.Brain == null || other.Brain.IsSleeping) return;
        if (GridPos.Chebyshev(_a.Body.TilePosition, other.Body.TilePosition) > 1) return;

        var cfg = Cfg;
        var r   = _a.Config.relationships;
        _a.Sheet.Social     = System.Math.Min(100f, _a.Sheet.Social + cfg.socialPerChat);
        other.Sheet.Social  = System.Math.Min(100f, other.Sheet.Social + cfg.socialPerChat);
        FamilyRules.AddAffection(_a.Sheet, other.Id,
            FamilyRules.AffectionGainPerHour(_a.Sheet, other.Sheet, r) * cfg.affectionPerChat, r);
        FamilyRules.AddAffection(other.Sheet, _a.Sheet.id,
            FamilyRules.AffectionGainPerHour(other.Sheet, _a.Sheet, r) * cfg.affectionPerChat, r);
    }

    // ── By the camp fire ────────────────────────────────────────────────────

    /// Free time for a single adult: go to the camp fire, or stroll about it.
    /// False when it doesn't apply this time (then they idle as usual).
    public bool TrySitByTheFire()
    {
        var cfg = Cfg;
        if (!_a.IsFreeTime || !_a.Sheet.IsAdult || _a.Sheet.spouseId >= 0) return false;
        var fire = _a.Sim.Goods.DumpSite;
        if (fire == null || !fire.isConstructed) return false;
        if (_a.Sim.Random.Value >= cfg.singlesByTheFireChance) return false;

        bool there = fire.DistanceTo(_a.Body.TilePosition) <= cfg.singlesByTheFireRadius;
        bool moveOn = _a.Sim.Standing.IsTaken(_a.Body.TilePosition, _a.Sheet.id);
        _a.SetState(BrainState.Idle);
        if (there && !moveOn && _a.Sim.Random.Value >= cfg.loiterChance) return true;   // sit by it
        int r = System.Math.Max(1, cfg.singlesByTheFireRadius);
        var target = fire.position + new GridPos(_a.Sim.Random.Range(-r, r + 1), _a.Sim.Random.Range(-r, r + 1));
        if (target == fire.position) target = target + new GridPos(1, 0);
        var tile = _a.Sim.Grid.GetTile(target);
        if (tile == null || !tile.IsStandable) return there;
        return _a.StartTask(BrainTask.Wander(target), rememberIfUnreachable: false) || there;
    }

    // ── Loiter ───────────────────────────────────────────────────────────────

    public bool TryLoiter()
    {
        if (TrySitByTheFire()) return true;
        // Two people don't stand on one tile, and nobody idles in the water: step aside.
        var here = _a.Sim.Grid.GetTile(_a.Body.TilePosition);
        if ((_a.Sim.Standing.IsTaken(_a.Body.TilePosition, _a.Sheet.id) || (here != null && !here.IsStandable))
            && _a.StartTask(BrainTask.Wander(_a.Body.TilePosition), rememberIfUnreachable: false))
        {
            _a.SetState(BrainState.Idle);
            return true;
        }
        _a.SetState(BrainState.Idle);
        var cfg = Cfg;
        if (_a.Sim.Random.Value >= cfg.loiterChance) return true;   // just stand about
        var target = _a.Body.TilePosition
                   + new GridPos(_a.Sim.Random.Range(-cfg.loiterRadius, cfg.loiterRadius + 1),
                                 _a.Sim.Random.Range(-cfg.loiterRadius, cfg.loiterRadius + 1));
        var tile = _a.Sim.Grid.GetTile(target);
        if (tile != null && tile.IsStandable) _a.StartTask(BrainTask.Wander(target), rememberIfUnreachable: false);
        return true;
    }
}
