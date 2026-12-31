using System.Collections.Generic;

/// <summary>
/// Full AD&D-inspired character data model. Pure C#.
///
/// Tuning numbers live in Resources/Config: biology in species.json,
/// need thresholds in individuals.json, skill weights in skills.json.
/// </summary>
public class CharacterSheet
{
    // ── Identity ─────────────────────────────────────────────────────────────

    public int id;                  // Unique simulation ID
    public string firstName;
    public string lastName;
    public string FullName => $"{firstName} {lastName}";
    public Gender gender;
    public float age;               // game-years (decimal)
    public float lifespanYears;     // dies of old age at this age (years and days); 0 = not drawn yet
    public int   birthDayOfYear;    // 0..359 (GameCalendar.DayOfYear): they turn a year older that day; 0 = 1 January
    public bool isAlive = true;
    public string speciesId = "human";

    /// Rules and tuning for this character.
    public ConfigDatabase Config { get; private set; }

    /// Starting needs come from individuals.json.
    public CharacterSheet(ConfigDatabase config)
    {
        Config = config;
        ResetNeeds(config.Individuals);
    }

    // ── Config shortcuts ─────────────────────────────────────────────────────

    public SpeciesConfig Species => Config.GetSpecies(speciesId);
    NeedThresholds Thresholds => Config.Individuals.thresholds;

    // Age brackets (boundaries from species.json)
    public AgeGroup AgeGroup => AgeGroupConfig.parsed;

    /// The species' age bracket entry for this character's current age.
    public AgeGroupConfig AgeGroupConfig
    {
        get
        {
            var groups = Species.ageGroups;
            for (int i = 0; i < groups.Length; i++)
                if (age < groups[i].maxAge) return groups[i];
            return groups[groups.Length - 1];
        }
    }

    public bool IsAdult => age >= Species.adultAge;

    // ── Primary Stats (3-18 AD&D range, rolled or inherited) ─────────────────

    public int Strength;        // melee, carrying capacity, building
    public int Dexterity;       // ranged, dodge, fine crafting
    public int Constitution;    // HP, fatigue, disease resistance
    public int Intelligence;    // learning rate, research, planning quality
    public int Wisdom;          // decision quality, morale, spiritual
    public int Charisma;        // leadership, persuasion, romance
    public int Comeliness;      // attractiveness; affects romance/first impressions

    // Standard AD&D ability score modifier: (score - 10) / 2
    public int StrMod  => Modifier(Strength);
    public int DexMod  => Modifier(Dexterity);
    public int ConMod  => Modifier(Constitution);
    public int IntMod  => Modifier(Intelligence);
    public int WisMod  => Modifier(Wisdom);
    public int ChaMod  => Modifier(Charisma);
    public int ComMod  => Modifier(Comeliness);

    static int Modifier(int score) => MathUtil.FloorToInt((score - 10) / 2f);

    // ── Derived Stats ─────────────────────────────────────────────────────────

    public int MaxHP
    {
        get
        {
            // Base HP + Con modifier, adjusted by age bracket
            var body = Species.body;
            int hp = body.baseHP + ConMod * body.hpPerConMod + AgeGroupConfig.hpModifier;
            return System.Math.Max(body.minHP, hp);
        }
    }

    public int CurrentHP;
    /// Part of a health point already healed (0..1); see LifecycleRules.ApplyDailyHealing.
    public float Healing;

    /// Grows with each fight they stood in (FightRules.FightBonus); apart from the work skills.
    public float BattleExperience;

    /// Class and level, and what they were before (ClassRules).
    public Career Career = new Career();

    public float MovementSpeed
    {
        get
        {
            var body = Species.body;
            float speed = body.baseMoveSpeed + DexMod * body.movePerDexMod + AgeGroupConfig.moveModifier;
            return System.Math.Max(body.minMoveSpeed, speed);
        }
    }

    /// Walking pace on open ground (terrain costs slow it down further).
    public float TilesPerHour { get { return Species.body.tilesPerHourPerSpeed * MovementSpeed; } }

    /// Who carries this child (a character id), or -1. Set by CarrySystem.
    public int carriedById = -1;
    public bool IsCarried { get { return carriedById >= 0; } }

    // ── Skill System ──────────────────────────────────────────────────────────
    // Skills stored as 0-100 proficiency. Improve through use. Wisdom/Int affect gain rate.

    public Dictionary<SkillType, float> Skills = new Dictionary<SkillType, float>();

    public float GetSkill(SkillType skill)
    {
        Skills.TryGetValue(skill, out float val);
        return val;
    }

    /// Attempt a skill check. Returns true on success.
    /// Difficulty: 0=trivial, 50=moderate, 80=hard, 100=legendary
    public bool SkillCheck(SkillType skill, IRandom rng, float difficulty = 50f)
    {
        float effective = GetSkill(skill) + GetStatBonusForSkill(skill);
        float roll = rng.Range(0f, 100f);
        return roll < (effective - difficulty + 50f);
    }

    /// Weighted sum of ability modifiers for this skill (weights in skills.json).
    public float GetStatBonusForSkill(SkillType skill)
    {
        var w = Config.GetSkill(skill);
        return StrMod * w.str + DexMod * w.dex + ConMod * w.con
             + IntMod * w.intel + WisMod * w.wis + ChaMod * w.cha;
    }

    /// Improve a skill from use. Returns amount gained.
    /// Pass a negative baseGain to use the default from skills.json.
    public float ImproveSkill(SkillType skill, float baseGain = -1f)
    {
        var rules = Config.SkillLearning;
        if (baseGain < 0f) baseGain = rules.defaultGain;

        float learningRate = 1f + (IntMod + WisMod) * rules.learningRatePerMod;
        // Skill gain slows as proficiency grows (diminishing returns)
        float current  = GetSkill(skill);
        float diminish = System.Math.Max(rules.minDiminish, 1f - current / rules.diminishCap);
        float gain     = baseGain * learningRate * diminish;

        Skills[skill] = System.Math.Min(rules.maxSkill, current + gain);
        return gain;
    }

    // ── Personality (drives AI priorities, 0-1 range) ─────────────────────────

    public float Aggression;    // prone to conflict
    public float Ambition;      // desire for status/resources
    public float Loyalty;       // tribe over self
    public float Curiosity;     // exploration and learning
    public float Empathy;       // helping others
    public float Caution;       // risk aversion

    // ── Needs (Maslow hierarchy, 0=critical, 100=satisfied) ──────────────────

    public float Hunger;
    public float Thirst;    // 0 quenched .. 100 parched (WaterSystem)
    public float FlaskL;    // litres in the water flask
    public float Rest;
    public float Safety;
    public float Social;
    public float Fulfillment;

    // Critical thresholds (individuals.json)
    public bool IsStarving    => Hunger < Thresholds.isStarving;
    public bool IsExhausted   => Rest   < Thresholds.isExhausted;
    public bool IsInDanger    => Safety < Thresholds.inDanger;
    public bool IsLonely      => Social < Thresholds.lonely;

    /// Set all needs and stamina to their starting values.
    public void ResetNeeds(IndividualsConfig cfg)
    {
        Hunger      = cfg.startingNeeds.hunger;
        Thirst      = 0f;
        FlaskL      = cfg.water != null ? cfg.water.flaskLitres : 4f;   // settlers set out with full flasks
        Rest        = cfg.startingNeeds.rest;
        Safety      = cfg.startingNeeds.safety;
        Social      = cfg.startingNeeds.social;
        Fulfillment = cfg.startingNeeds.fulfillment;
        Stamina     = Species.body.baseStamina;
    }

    // ── Health & Status ───────────────────────────────────────────────────────

    public float Stamina;     // depletes with physical work, recovers with rest
    public float MaxStamina  => Species.body.baseStamina + ConMod * Species.body.staminaPerConMod;

    public List<StatusEffect> StatusEffects = new List<StatusEffect>();

    public bool HasStatus(StatusEffect effect) => StatusEffects.Contains(effect);
    public void AddStatus(StatusEffect effect) { if (!HasStatus(effect)) StatusEffects.Add(effect); }
    public void RemoveStatus(StatusEffect effect) => StatusEffects.Remove(effect);

    // ── Job / Role ────────────────────────────────────────────────────────────

    public JobType currentJob = JobType.Idle;
    public ToolType tool = ToolType.None;   // given with the job (LabourSystem)
    public int jobPriority = 0;   // higher = preferred

    // ── Family ───────────────────────────────────────────────────────────────

    public int spouseId      = -1;   // current partner, -1 if none
    public int motherId      = -1;
    public int fatherId      = -1;
    public List<int> childIds = new List<int>();

    public bool isPregnant            = false;
    public float pregnancyProgress    = 0f;   // 0-1 (1 = birth)
    public int pregnancyFatherId      = -1;
    public long lastBirthHour         = -1;   // game hour of last childbirth (postpartum), -1 = never
    public long mourningUntilHour     = -1;   // won't take a new partner before this game hour

    // ── Relations ────────────────────────────────────────────────────────────
    // Affection is built by FamilySystem (time spent near each other).

    public Dictionary<int, float> Affections = new Dictionary<int, float>();  // characterId → affection, -100..100

    public float GetAffection(int otherId)
    {
        float v;
        return Affections.TryGetValue(otherId, out v) ? v : 0f;
    }

    // ── Stat Generation ───────────────────────────────────────────────────────

    /// Roll stats for a new character (4d6 drop lowest, AD&D standard)
    public void RollStats(IRandom rng)
    {
        Strength     = Roll4d6DropLowest(rng);
        Dexterity    = Roll4d6DropLowest(rng);
        Constitution = Roll4d6DropLowest(rng);
        Intelligence = Roll4d6DropLowest(rng);
        Wisdom       = Roll4d6DropLowest(rng);
        Charisma     = Roll4d6DropLowest(rng);
        Comeliness   = Roll4d6DropLowest(rng);
        CurrentHP    = MaxHP;
    }

    /// Inherit stats from parents with genetic variance (±2 per stat)
    public void InheritStats(CharacterSheet mother, CharacterSheet father, IRandom rng)
    {
        Strength     = InheritStat(mother.Strength,     father.Strength,     rng);
        Dexterity    = InheritStat(mother.Dexterity,    father.Dexterity,    rng);
        Constitution = InheritStat(mother.Constitution, father.Constitution, rng);
        Intelligence = InheritStat(mother.Intelligence, father.Intelligence, rng);
        Wisdom       = InheritStat(mother.Wisdom,       father.Wisdom,       rng);
        Charisma     = InheritStat(mother.Charisma,     father.Charisma,     rng);
        Comeliness   = InheritStat(mother.Comeliness,   father.Comeliness,   rng);

        // Inherit personality as blend with variance
        Aggression = InheritTrait(mother.Aggression, father.Aggression, rng);
        Ambition   = InheritTrait(mother.Ambition,   father.Ambition,   rng);
        Loyalty    = InheritTrait(mother.Loyalty,    father.Loyalty,    rng);
        Curiosity  = InheritTrait(mother.Curiosity,  father.Curiosity,  rng);
        Empathy    = InheritTrait(mother.Empathy,    father.Empathy,    rng);
        Caution    = InheritTrait(mother.Caution,    father.Caution,    rng);

        CurrentHP = MaxHP;
    }

    int InheritStat(int a, int b, IRandom rng)
    {
        var sp = Species;
        int spread   = sp.inheritance.statVariance;
        int avg      = (a + b) / 2;
        int variance = rng.Range(-spread, spread + 1);
        return MathUtil.Clamp(avg + variance, sp.body.statMin, sp.body.statMax);
    }

    float InheritTrait(float a, float b, IRandom rng)
    {
        float avg      = (a + b) / 2f;
        float variance = (float)(rng.NextDouble() * 2.0 - 1.0) * Species.inheritance.traitVariance;
        return MathUtil.Clamp01(avg + variance);
    }

    static int Roll4d6DropLowest(IRandom rng)
    {
        int[] rolls = new int[4];
        for (int i = 0; i < 4; i++) rolls[i] = rng.Range(1, 7);
        System.Array.Sort(rolls);
        return rolls[1] + rolls[2] + rolls[3]; // drop lowest
    }

    // ── Age Effects (applied on birthday tick) ────────────────────────────────

    public void ApplyAgingEffects()
    {
        var aging = Species.aging;
        switch (AgeGroup)
        {
            case AgeGroup.MiddleAge:
                AgeOneStep(aging.statChangePerStep);
                break;
            case AgeGroup.Elder:
                if (aging.elderStepEveryYears > 0 && (int)age % aging.elderStepEveryYears == 0)
                    AgeOneStep(aging.statChangePerStep);
                break;
        }
        CurrentHP = System.Math.Min(CurrentHP, MaxHP);
    }

    // Body weakens, wisdom grows.
    void AgeOneStep(int amount)
    {
        var body = Species.body;
        Strength     = System.Math.Max(body.statMin, Strength     - amount);
        Dexterity    = System.Math.Max(body.statMin, Dexterity    - amount);
        Constitution = System.Math.Max(body.statMin, Constitution - amount);
        Wisdom       = System.Math.Min(body.statMax, Wisdom       + amount);
    }

    public override string ToString() =>
        $"{FullName} | Age:{age:F0} {gender} [{AgeGroup}] | " +
        $"STR:{Strength} DEX:{Dexterity} CON:{Constitution} " +
        $"INT:{Intelligence} WIS:{Wisdom} CHA:{Charisma} | " +
        $"HP:{CurrentHP}/{MaxHP} | Job:{currentJob}";
}
