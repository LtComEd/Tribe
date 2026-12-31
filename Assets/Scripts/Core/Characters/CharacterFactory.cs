using System;
/// <summary>
/// Creates new character sheets: random settlers and newborns.
/// Names, ages and starting traits come from species.json / individuals.json.
/// </summary>
public class CharacterFactory
{
    private readonly ConfigDatabase _config;
    private readonly IRandom _rng;
    private int _nextId;

    public CharacterFactory(ConfigDatabase config, IRandom rng, int firstId = 0)
    {
        _config = config;
        _rng    = rng;
        _nextId = firstId;
    }

    /// Id the next created sheet will get (settable when loading a save).
    public int NextId { get { return _nextId; } set { _nextId = value; } }

    /// A random adult settler with rolled stats, personality and two skills.
    public CharacterSheet CreateSettler(string speciesId = "human")
    {
        return CreateSettler(-1, null, speciesId);
    }

    /// A settler of this age (-1: species.startingAge) and gender (null: random).
    /// Children get no starting skills.
    public CharacterSheet CreateSettler(int age, Gender? gender, string speciesId = "human")
    {
        var species = _config.GetSpecies(speciesId);
        var gen     = _config.Individuals.generation;
        bool isMale = gender.HasValue ? gender.Value == Gender.Male : _rng.NextDouble() > 0.5;

        var sheet = new CharacterSheet(_config)
        {
            id        = _nextId++,
            speciesId = species.id,
            firstName = PickFirstName(species, isMale),
            lastName  = Pick(species.names.family),
            gender    = isMale ? Gender.Male : Gender.Female,
        };
        sheet.age = age >= 0 ? age : RollInt(species.startingAge);
        sheet.RollStats(_rng);

        var p = gen.personality;
        sheet.Aggression = RollFloat(p.aggression);
        sheet.Ambition   = RollFloat(p.ambition);
        sheet.Loyalty    = RollFloat(p.loyalty);
        sheet.Curiosity  = RollFloat(p.curiosity);
        sheet.Empathy    = RollFloat(p.empathy);
        sheet.Caution    = RollFloat(p.caution);

        var pool = gen.parsedSkillPool;
        if (pool != null && pool.Length > 0 && sheet.age >= species.adultAge)
        {
            sheet.Skills[pool[_rng.Range(0, pool.Length)]] = RollInt(gen.primarySkill);
            sheet.Skills[pool[_rng.Range(0, pool.Length)]] = RollInt(gen.secondarySkill);
        }
        ClassRules.Begin(sheet);
        return sheet;
    }

    /// A newborn. Inherits stats from both parents, or rolls them if the father is unknown.
    public CharacterSheet CreateNewborn(CharacterSheet mother, CharacterSheet father)
    {
        var species = mother.Species;
        bool isMale = _rng.NextDouble() > 0.5;

        var baby = new CharacterSheet(_config)
        {
            id        = _nextId++,
            speciesId = mother.speciesId,
            age       = 0f,
            gender    = isMale ? Gender.Male : Gender.Female,
            firstName = PickFirstName(species, isMale),
            lastName  = mother.lastName,
            motherId  = mother.id,
            fatherId  = father != null ? father.id : -1
        };

        if (father != null) baby.InheritStats(mother, father, _rng);
        else                baby.RollStats(_rng);

        baby.Hunger = species.reproduction.newbornHunger;
        return baby;
    }

    /// Is this first name already used by a living member (or a settler
    /// being made)? Set by Tribe; names are only repeated when the list runs out.
    public Func<string, bool> NameTaken;

    string PickFirstName(SpeciesConfig species, bool isMale)
    {
        var list = isMale ? species.names.male : species.names.female;
        if (list == null || list.Length == 0 || NameTaken == null) return Pick(list);
        int start = _rng.Range(0, list.Length);
        for (int i = 0; i < list.Length; i++)
        {
            var name = list[(start + i) % list.Length];
            if (!NameTaken(name)) return name;
        }
        return list[start];   // every name is taken
    }

    string Pick(string[] list)
    {
        if (list == null || list.Length == 0) return "Nameless";
        return list[_rng.Range(0, list.Length)];
    }

    // Config ranges are inclusive.
    int   RollInt(IntRange r)     { return _rng.Range(r.min, r.max + 1); }
    float RollFloat(FloatRange r) { return r.min + (float)_rng.NextDouble() * (r.max - r.min); }
}
