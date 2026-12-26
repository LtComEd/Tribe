using System;
using System.Collections.Generic;

/// <summary>
/// The tribe: its members, births and deaths, and the time ticks that drive
/// them. Relationships and conception are handled by its FamilySystem.
/// Raises MemberAdded / MemberDied so the Unity layer can create and
/// remove character views.
/// </summary>
public class Tribe
{
    public event Action<Character>         MemberAdded;
    public event Action<Character, string> MemberDied;

    public CharacterFactory Factory { get; private set; }
    public FamilySystem     Family  { get; private set; }

    public IList<Character> Members    { get { return _members.AsReadOnly(); } }
    public int              Population { get { return _members.Count; } }

    /// Settlers appear within this many tiles of the start position.
    public int SpawnScatter = 3;

    private readonly List<Character> _members = new List<Character>();
    // Everyone who ever lived here, for family history (a dead father still counts).
    private readonly Dictionary<int, CharacterSheet> _everyone = new Dictionary<int, CharacterSheet>();
    private readonly SimulationContext _ctx;

    public Tribe(SimulationContext ctx)
    {
        _ctx    = ctx;
        Factory = new CharacterFactory(ctx.Config, ctx.Random);
        Factory.NameTaken = NameTaken;   // no two living people share a first name while names last
        Family  = new FamilySystem(ctx.Config, ctx.Random, ctx.EventLog, ctx.Calendar);
    }

    // ── Setup ─────────────────────────────────────────────────────────────────

    /// Put down what the settlers brought (the dump by the camp fire), spawn
    /// them and lay out the camp (the
    /// carpenter then builds the fire, stockpiles, butchery and huts).
    public void Settle(GridPos start, int settlerCount, IDictionary<ResourceType, float> startingStock = null)
    {
        if (startingStock != null)
            foreach (var kv in startingStock) _ctx.Dump.Add(kv.Key, kv.Value);
        start = _ctx.Planner.PrepareStart(start);   // inside the starting zone, where the camp fire goes

        var used = new HashSet<GridPos>();
        var families = _ctx.Config.Individuals.generation.families;
        _settling = new List<CharacterSheet>();
        var sheets = families != null && families.enabled ? SettlerFamilies(settlerCount, families)
                                                          : UnrelatedSettlers(settlerCount);
        _settling = null;
        foreach (var sheet in sheets)
        {
            sheet.birthDayOfYear = _ctx.Random.Range(0, GameCalendar.DaysPerYear);   // each has a birthday of their own
            var parent = sheet.motherId >= 0 ? FindMember(sheet.motherId) : null;
            if (parent != null && _ctx.Carrying.IsCarryAge(sheet))
            {
                // A little one arrives in its mother's arms.
                _ctx.Carrying.PickUpBy(Spawn(sheet, parent.Body.TilePosition), parent);
                continue;
            }
            var pos  = start + new GridPos(_ctx.Random.Range(-SpawnScatter, SpawnScatter + 1),
                                           _ctx.Random.Range(-SpawnScatter, SpawnScatter + 1));
            var tile = _ctx.Grid.GetTile(pos);
            if (tile == null || !tile.IsStandable) pos = start;
            if (used.Contains(pos)) pos = FreeSpawnTile(start, used);   // each settler on a tile of their own
            used.Add(pos);
            Spawn(sheet, pos);
        }
        PackStartingRations();

        _ctx.EventLog.Note(LogCategory.Life, "tribe.settled", About.Tile(start), "The tribe has settled near " + start + ". May they endure.");
        _ctx.Labour.AssignSettlerJobs(); // a hunter and a farmer, before the butchery's butcher is chosen
        _ctx.Planner.OnSettled(start);  // camp fire site (with a day's firewood) where they arrived, stockpiles, butchery, huts
        _ctx.Labour.OnSettled();        // builders, a butcher, the first jobs and tools
    }

    List<CharacterSheet> UnrelatedSettlers(int count)
    {
        var list = new List<CharacterSheet>();
        for (int i = 0; i < count; i++) { var s = Factory.CreateSettler(); list.Add(s); _settling.Add(s); }
        return list;
    }

    // Settlers made but not yet spawned (their names count as taken).
    List<CharacterSheet> _settling;

    bool NameTaken(string name)
    {
        foreach (var c in _members) if (c.Sheet.isAlive && c.Sheet.firstName == name) return true;
        if (_settling != null) foreach (var s in _settling) if (s.firstName == name) return true;
        return false;
    }

    /// Households until there are `count` settlers: grandparents, one of their
    /// children with a partner, and that couple's children. Parents come
    /// before their children in the list.
    List<CharacterSheet> SettlerFamilies(int count, SettlerFamiliesConfig f)
    {
        var list = new List<CharacterSheet>();
        var rep  = _ctx.Config.GetSpecies("human").reproduction;
        while (list.Count < count)
        {
            int left = count - list.Count;
            CharacterSheet grandma = null, grandpa = null;
            int parentAge = Roll(f.parentAge);
            if (left >= 4)
            {
                int gAge = Math.Min(Math.Max(Roll(f.grandparentAge), parentAge + (int)rep.femalePeakAge.min),
                                    parentAge + (int)rep.femalePeakAge.max);   // she had this child in her main years
                grandpa = Add(list, Factory.CreateSettler(gAge + _ctx.Random.Range(0, 4), Gender.Male));
                grandma = Add(list, Factory.CreateSettler(gAge, Gender.Female));
                Pair(grandpa, grandma);
                left -= 2;
            }
            // The grandparents' child and a partner from another family.
            bool sonStays = _ctx.Random.Value < 0.5f;
            var child = Add(list, Factory.CreateSettler(parentAge, sonStays ? Gender.Male : Gender.Female));
            if (grandma != null) MakeChild(child, grandma, grandpa);
            left--;
            if (left <= 0) break;
            var partner = Add(list, Factory.CreateSettler(parentAge + _ctx.Random.Range(-3, 4), sonStays ? Gender.Female : Gender.Male));
            Pair(child, partner);
            left--;

            var mother = child.gender == Gender.Female ? child : partner;
            var father = child.gender == Gender.Male ? child : partner;
            int kids = 0;
            for (int i = 0; i < f.childTrials; i++) if (_ctx.Random.Value < f.childChance) kids++;
            int oldest = Math.Min((int)mother.Species.adultAge - 1, (int)mother.age - (int)rep.femalePeakAge.min);
            int youngest = Math.Max(0, (int)mother.age - (int)rep.femalePeakAge.max);
            for (int i = 0; i < kids && left > 0 && oldest >= youngest; i++, left--)
            {
                var kid = Add(list, Factory.CreateSettler(_ctx.Random.Range(youngest, oldest + 1), null));
                MakeChild(kid, mother, father);
            }
        }
        return list;
    }

    int Roll(IntRange r) { return _ctx.Random.Range(r.min, r.max + 1); }

    CharacterSheet Add(List<CharacterSheet> list, CharacterSheet s) { list.Add(s); _settling.Add(s); return s; }

    static void Pair(CharacterSheet a, CharacterSheet b)
    {
        a.spouseId = b.id;
        b.spouseId = a.id;
        if (a.gender == Gender.Male) b.lastName = a.lastName; else a.lastName = b.lastName;
    }

    static void MakeChild(CharacterSheet child, CharacterSheet mother, CharacterSheet father)
    {
        child.motherId = mother.id;
        child.fatherId = father.id;
        child.lastName = father.lastName;
    }

    /// Everyone arrives with a day's food packed (meals.startingFood), carriers
    /// with their little one's too.
    void PackStartingRations()
    {
        var meals = _ctx.Config.Individuals.meals;
        float nutrition = _ctx.Config.GetItem(meals.parsedStartingFood).nutrition;
        if (meals.carryDays <= 0f || nutrition <= 0f) return;
        foreach (var c in _members)
        {
            if (c.Brain == null || c.Sheet.IsCarried) continue;
            float need = FoodSupplyRules.DailyHunger(c.Sheet, c.Sheet.Species);
            foreach (var kid in _ctx.Carrying.CarriedBy(c.Sheet.id))
                need += FoodSupplyRules.DailyHunger(kid.Sheet, kid.Sheet.Species);
            c.Brain.Meals.Add(meals.parsedStartingFood, need * meals.carryDays / nutrition);
        }
    }

    // Nearest passable tile to start that nobody was placed on (start if none in reach).
    GridPos FreeSpawnTile(GridPos start, HashSet<GridPos> used)
    {
        for (int ring = 0; ring <= SpawnScatter * 4; ring++)
            for (int dx = -ring; dx <= ring; dx++)
                for (int dy = -ring; dy <= ring; dy++)
                {
                    if (Math.Abs(dx) != ring && Math.Abs(dy) != ring) continue;
                    var p = start + new GridPos(dx, dy);
                    var t = _ctx.Grid.GetTile(p);
                    if (t != null && t.IsStandable && !used.Contains(p)) return p;
                }
        return start;
    }

    /// Add a character to the world. withBrain=false gives a body that only moves when told.
    public Character Spawn(CharacterSheet sheet, GridPos pos, bool withBrain = true)
    {
        var body      = new CharacterBody(sheet, _ctx.Pathfinder, pos);
        var character = new Character(sheet, body, _ctx.Random, _ctx.EventLog);
        if (withBrain) character.AttachBrain(new Brain(sheet, body, _ctx));

        character.Died     += OnMemberDied;
        character.BirthDue += OnBirthDue;
        _members.Add(character);
        _everyone[sheet.id] = sheet;

        _ctx.EventLog.Note(LogCategory.Life, "tribe.joined", About.Creature(sheet.id), sheet.FullName + " joins the tribe (age " + (int)sheet.age + ", " + sheet.gender + ").");
        if (MemberAdded != null) MemberAdded(character);
        return character;
    }

    // ── Lookups ───────────────────────────────────────────────────────────────

    public Character FindMember(int id)
    {
        foreach (var c in _members) if (c.Id == id) return c;
        return null;
    }

    /// Living members only.
    public CharacterSheet FindSheet(int id)
    {
        var c = FindMember(id);
        return c != null ? c.Sheet : null;
    }

    /// Members who have died, by id (kept for family history and saves).
    public List<CharacterSheet> Departed
    {
        get
        {
            var list = new List<CharacterSheet>();
            foreach (var kv in _everyone)
                if (!kv.Value.isAlive) list.Add(kv.Value);
            list.Sort((x, y) => x.id.CompareTo(y.id));
            return list;
        }
    }

    /// Put back a dead member's sheet (loading a save).
    public void RestoreDeparted(CharacterSheet sheet) { _everyone[sheet.id] = sheet; }

    /// Put back a living member with saved body and brain state (loading a save).
    /// Raises no events: views are built after the whole game is loaded.
    public Character RestoreMember(CharacterSheet sheet, BodySnapshot body, BrainSnapshot brain)
    {
        var characterBody = new CharacterBody(sheet, _ctx.Pathfinder, GridPos.Zero);
        characterBody.Restore(body);
        var character = new Character(sheet, characterBody, _ctx.Random, _ctx.EventLog);
        if (brain != null)
        {
            var b = new Brain(sheet, characterBody, _ctx);
            b.Restore(brain);
            character.AttachBrain(b);
        }
        character.Died     += OnMemberDied;
        character.BirthDue += OnBirthDue;
        _members.Add(character);
        _everyone[sheet.id] = sheet;
        return character;
    }

    /// Anyone who has ever been part of the tribe, living or dead.
    public CharacterSheet FindAnyone(int id)
    {
        CharacterSheet s;
        return _everyone.TryGetValue(id, out s) ? s : null;
    }

    // ── Ticks (iterate over a copy: members can be born or die mid-loop) ──────

    public void Update(float deltaGameHours) { foreach (var c in Snapshot()) c.Update(deltaGameHours); }
    public void OnHour()
    {
        foreach (var c in Snapshot()) c.OnHour();
        Family.OnHour(_members);
    }

    public void OnDay()
    {
        int today = _ctx.Calendar.DayOfYear;
        foreach (var c in Snapshot())               // birthdays: each on their own day, or the played day after it
            if (c.IsAlive && _ctx.Calendar.ReachedToday(c.Sheet.birthDayOfYear)) c.OnBirthday();
        foreach (var c in Snapshot())               // natural death, on the day the lifespan runs out
        {
            if (!c.IsAlive) continue;
            if (c.Sheet.lifespanYears <= 0f)        // newborns and settlers: drawn once
                c.Sheet.lifespanYears = LifecycleRules.LifespanBeyond(c.Sheet.Species.aging,
                                            LifecycleRules.YearsLived(c.Sheet, today), _ctx.Random);
            else if (LifecycleRules.LifespanReached(c.Sheet, today)) c.Die("old age");
        }
        int days = _ctx.Calendar.DaysAdvancedToday;
        foreach (var c in Snapshot()) c.OnDay(days);   // pregnancies advance by calendar days, births happen
        Family.OnDay(_members);                     // then new conceptions
    }

    Character[] Snapshot() { return _members.ToArray(); }

    // ── Life events ───────────────────────────────────────────────────────────

    void OnBirthDue(Character motherChar)
    {
        var mother = motherChar.Sheet;
        mother.isPregnant        = false;
        mother.pregnancyProgress = 0f;
        mother.lastBirthHour     = _ctx.Calendar.TotalHours;
        mother.RemoveStatus(StatusEffect.Pregnant);

        var father = mother.pregnancyFatherId >= 0 ? FindAnyone(mother.pregnancyFatherId) : null;
        var baby   = Factory.CreateNewborn(mother, father);
        baby.birthDayOfYear = _ctx.Calendar.DayOfYear;
        mother.childIds.Add(baby.id);
        if (father != null) father.childIds.Add(baby.id);

        float risk = LifecycleRules.ChildbirthDeathRisk(mother, mother.Species);
        var place = motherChar.Body.TilePosition;
        if (_ctx.Random.NextDouble() < risk)
        {
            _ctx.EventLog.Note(LogCategory.Life, "life.childbirth-death", About.Creature(mother.id).At(place), mother.FullName + " died in childbirth.");
            _ctx.Senses.AddScent(place, ScentType.Blood, 1f, "the smell of blood");
            motherChar.Die("childbirth complications");
        }
        else
        {
            mother.AddStatus(StatusEffect.Wounded);
        }

        Spawn(baby, place);
        _ctx.EventLog.Note(LogCategory.Life, "life.birth", About.Creature(baby.id).At(place), "A child is born — " + baby.FullName + ", child of " + mother.FullName + ".");
        _ctx.Senses.EmitNoise(place, baby.Species.reproduction.birthCryLoudness, "a newborn crying", baby.id);
    }

    void OnMemberDied(Character c, string cause)
    {
        _members.Remove(c);
        _ctx.Senses.AddScent(c.Body.TilePosition, ScentType.Rot, 1f, "the smell of death");
        c.Died     -= OnMemberDied;
        c.BirthDue -= OnBirthDue;

        if (c.Sheet.spouseId >= 0)
            Family.OnPartnerDied(c.Sheet, FindSheet(c.Sheet.spouseId));

        if (MemberDied != null) MemberDied(c, cause);
    }
}
