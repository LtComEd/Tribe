using System;
using System.Collections.Generic;

/// <summary>
/// Children younger than species.body.carriedUntilAge are carried: by their
/// mother, else their father, else the nearest adult. Someone right next to
/// the child picks it up at once; otherwise a CareForChild task goes on the
/// TaskBoard — given to the parent, or open to any adult when there is none —
/// and whoever does it walks to the child and picks it up. A carried child
///   • goes wherever the carrier goes (placed on the carrier every tick),
///   • makes no decisions of its own,
///   • is nursed each hour it is hungry: fed from what the carrier carries,
///     the carrier's home, or the dump or food pile the carrier is at,
///   • naps in arms whenever it isn't well rested,
///   • adds its body weight (CarryRules.BodyWeightKg) to the carrier's load,
///     so a parent with a full basket and a baby walks slower.
///
/// Who carries whom is CharacterSheet.carriedById (saved); the weight per
/// carrier is cached and rebuilt when that changes.
/// </summary>
public class CarrySystem
{
    private readonly SimulationContext _ctx;
    private readonly Dictionary<int, float> _carriedKg = new Dictionary<int, float>();
    private bool _dirty = true;

    public CarrySystem(SimulationContext ctx)
    {
        _ctx = ctx;
        ctx.Tribe.MemberAdded += c => AssignCarriers();   // a newborn is picked up at once
        ctx.Tribe.MemberDied  += OnMemberDied;
    }

    public bool IsCarryAge(CharacterSheet s)
    {
        return s.isAlive && s.age < s.Species.body.carriedUntilAge;
    }

    /// Weight of the children this character is carrying.
    public float CarriedKg(int carrierId)
    {
        if (_dirty) Rebuild();
        float kg;
        return _carriedKg.TryGetValue(carrierId, out kg) ? kg : 0f;
    }

    /// The children this character is carrying.
    public List<Character> CarriedBy(int carrierId)
    {
        var list = new List<Character>();
        foreach (var c in _ctx.Tribe.Members) if (c.Sheet.carriedById == carrierId) list.Add(c);
        return list;
    }

    void Rebuild()
    {
        _carriedKg.Clear();
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.Sheet.IsCarried) continue;
            float kg;
            _carriedKg.TryGetValue(c.Sheet.carriedById, out kg);
            _carriedKg[c.Sheet.carriedById] = kg + CarryRules.BodyWeightKg(c.Sheet);
        }
        _dirty = false;
    }

    // ── Every tick: carried children go with their carrier ───────────────────

    public void Update()
    {
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.Sheet.IsCarried) continue;
            var carrier = _ctx.Tribe.FindMember(c.Sheet.carriedById);
            if (carrier == null) continue;
            c.Body.PlaceAt(carrier.Body.WorldX, carrier.Body.WorldY);
        }
    }

    // ── Every hour: pick up, put down, nurse, nap ────────────────────────────

    public void OnHour()
    {
        AssignCarriers();
        var cfg = _ctx.Config.Individuals;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!c.Sheet.IsCarried) continue;
            Nurse(c.Sheet, _ctx.Tribe.FindMember(c.Sheet.carriedById));
            if (c.Sheet.Rest < cfg.thresholds.wellRested) NeedsRules.SleepHour(c.Sheet, cfg.sleep);
        }
        _dirty = true;   // children grow heavier
    }

    /// Pick up young children without a carrier; put down those old enough to walk.
    public void AssignCarriers()
    {
        foreach (var c in _ctx.Tribe.Members)
        {
            var s = c.Sheet;
            if (!IsCarryAge(s))
            {
                if (s.IsCarried) PutDown(c, s.FullName + " is old enough to walk.");
                continue;
            }
            if (ValidCarrier(_ctx.Tribe.FindMember(s.carriedById)) != null) continue;

            if (s.IsCarried) PutDown(c, null);
            var carrier = ChooseCarrier(c);
            if (carrier != null && GridPos.Chebyshev(carrier.Body.TilePosition, c.Body.TilePosition) <= 1)
            {
                PickUpBy(c, carrier);
                continue;
            }
            AskForCarrier(c, carrier);
        }
    }

    /// Post a CareForChild task for this child (once): for its parent, or for any adult.
    void AskForCarrier(Character child, Character carrier)
    {
        if (_ctx.Tasks.Find(t => t.kind == GameTaskKind.CareForChild && t.targetCreatureId == child.Id) != null) return;

        bool parent = carrier != null && (carrier.Id == child.Sheet.motherId || carrier.Id == child.Sheet.fatherId);
        _ctx.Tasks.Post(new GameTask
        {
            kind = GameTaskKind.CareForChild, origin = TaskOrigin.System,
            priority = _ctx.Config.Individuals.tasks.priorities.careForChild,
            timing = _ctx.Config.Individuals.tasks.timing.careForChildTiming,
            targetCreatureId = child.Id, adultsOnly = true,
            preassigned = parent, assigneeId = parent ? carrier.Id : -1,
            label = "Carry " + child.Sheet.FullName
        });
        _ctx.EventLog.Note(LogCategory.Life, "carry.needed", About.Creature(child.Id).At(child.Body.TilePosition), child.Sheet.FullName + " needs carrying"
                            + (parent ? " — " + carrier.Sheet.firstName + " is on the way." : "."));
    }

    /// Pick the child up now (the carrier is next to it).
    public void PickUpBy(Character child, Character carrier)
    {
        if (child == null || carrier == null) return;
        PickUp(child, carrier);
        _ctx.Tasks.CancelAbout(GameTaskKind.CareForChild, child.Id);
    }

    Character ValidCarrier(Character c)
    {
        return c != null && c.Sheet.isAlive && c.Sheet.IsAdult && !c.Sheet.IsCarried ? c : null;
    }

    /// Mother, else father, else the nearest adult (lowest id on a tie).
    Character ChooseCarrier(Character child)
    {
        var s = child.Sheet;
        var parent = ValidCarrier(_ctx.Tribe.FindMember(s.motherId)) ?? ValidCarrier(_ctx.Tribe.FindMember(s.fatherId));
        if (parent != null) return parent;

        Character best = null;
        float bestDist = float.MaxValue;
        foreach (var a in _ctx.Tribe.Members)
        {
            if (ValidCarrier(a) == null) continue;
            float d = GridPos.Distance(a.Body.TilePosition, child.Body.TilePosition);
            if (d < bestDist) { best = a; bestDist = d; }
        }
        return best;
    }

    void PickUp(Character child, Character carrier)
    {
        child.Sheet.carriedById = carrier.Id;
        if (child.Brain != null) child.Brain.OnPickedUp();
        child.Body.PlaceAt(carrier.Body.WorldX, carrier.Body.WorldY);
        _dirty = true;
        _ctx.EventLog.Note(LogCategory.Life, "carry.picked-up", About.Creature(child.Id).At(carrier.Body.TilePosition), carrier.Sheet.FullName + " carries " + child.Sheet.FullName + ".");
    }

    void PutDown(Character child, string message)
    {
        child.Sheet.carriedById = -1;
        if (child.Brain != null) child.Brain.OnPutDown();
        _dirty = true;
        if (message != null) _ctx.EventLog.Note(LogCategory.Life, "carry.put-down", About.Creature(child.Id).At(child.Body.TilePosition), message);
    }

    void OnMemberDied(Character dead, string cause)
    {
        foreach (var c in _ctx.Tribe.Members)
            if (c.Sheet.carriedById == dead.Id) PutDown(c, null);   // someone is sent for it next hour
        _dirty = true;
    }

    /// Feed a carried child: when hungry, from the carrier's load, their home,
    /// or the settlers' goods, food pile or food on the ground the carrier stands at (the dump at hand before
    /// there is a camp fire); topped up to full whenever the carrier is at
    /// home or at such a pile.
    void Nurse(CharacterSheet child, Character carrier)
    {
        var cfg = _ctx.Config;
        var home = carrier != null ? _ctx.Housing.HomeOf(carrier.Id) : null;
        var brain = carrier != null ? carrier.Brain : null;
        var goods = _ctx.Goods;
        var here = carrier != null && !goods.AtHand ? goods.PlaceAt(carrier.Body.TilePosition, goods.Foods()) : null;
        // Best food first, from whichever source has it.
        Func<ResourceType, float, float> take = (type, max) =>
        {
            float got = brain != null ? brain.Meals.Take(type, max) : 0f;   // the day's packed food first
            if (got < max && brain != null) got += brain.Cargo.Take(type, max - got);
            if (got < max && home != null) got += home.TakeStored(type, max - got);
            if (got < max && here != null) got += goods.TakeAmount(here.Value, type, max - got);
            if (got < max && goods.AtHand) got += _ctx.Dump.Take(type, max - got);
            return got;
        };
        // Hungry: fed from whatever there is. Where food is at hand (home, the
        // dump or a food pile) the child is fed until full, as grown-ups eat,
        // so it lasts until the carrier's next meal there.
        var t = cfg.Individuals.thresholds;
        bool atFood = here != null || (home != null && carrier != null && home.Contains(carrier.Body.TilePosition));
        float until = atFood ? t.eatUntil : t.seekFood;
        if (!atFood && child.Hunger >= t.seekFood) return;
        int guard = 0;
        while (child.Hunger < until && guard++ < 30)
            if (!FoodRules.EatBest(child, cfg, take)) return;
    }
}
