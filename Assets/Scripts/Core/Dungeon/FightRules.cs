using System;

/// <summary>
/// The dice of a fight (CONCEPT_DUNGEON "Combat"): roll a d20 to hit against
/// defence, then damage; and a d20 plus the fear rating against a foe's dread
/// to stand and fight. Pure; rolls come from the caller's IRandom.
/// </summary>
public static class FightRules
{
    public static int D20(IRandom rng) { return rng.Range(1, 21); }

    /// What battle experience gives in a fight: 0, then one more for each threshold reached.
    /// Not the level of the character sheet (ClassRules), which fights don't use yet.
    public static int FightBonus(float experience, FightsConfig cfg)
    {
        int level = 0;
        while (level < cfg.levels.Length && experience >= cfg.levels[level]) level++;
        return level;
    }

    /// Courage (wisdom and personality) and battle experience together: added
    /// to the roll against a foe's dread. About -4 to +4 for someone who never fought.
    public static int FearRating(CharacterSheet s, FightsConfig cfg)
    {
        float heart = (s.Aggression + s.Loyalty) / 2f - s.Caution;    // -1..1
        return s.WisMod + (int)Math.Round(heart * 3f) + 2 * FightBonus(s.BattleExperience, cfg);
    }

    public static int Attack(CharacterSheet s, FightsConfig cfg)  { return s.StrMod + FightBonus(s.BattleExperience, cfg); }
    public static int Defence(CharacterSheet s, FightsConfig cfg) { return 10 + s.DexMod + FightBonus(s.BattleExperience, cfg) / 2; }

    public static bool Hits(int roll, int attack, int defence) { return roll == 20 || (roll != 1 && roll + attack >= defence); }

    public static int DamageDie(CharacterSheet s, FightsConfig cfg)
    {
        foreach (var w in cfg.weapons) if (w.parsedTool == s.tool) return w.damage;
        return cfg.bareDamage;
    }

    /// Old enough and fit enough to stand and fight.
    public static bool IsFit(CharacterSheet s, FightsConfig cfg)
    {
        return s.isAlive && s.IsAdult && !s.isPregnant && !s.IsStarving && !s.IsExhausted && s.CurrentHP >= Math.Max(2f, s.MaxHP * cfg.unfitBelow);
    }

    /// Chance that a blow hits (a 1 always misses, a 20 always hits).
    public static float HitChance(int attack, int defence) { return MathUtil.Clamp((21 + attack - defence) / 20f, 0.05f, 0.95f); }

    /// What one fighter weighs: harm per blow and the health to go on, balanced so that
    /// a side twice as strong as the other beats it with few losses.
    public static float Power(float hitChance, float damage, float health) { return (float)Math.Sqrt(Math.Max(0f, hitChance * damage * health)); }

    public static float Power(CharacterSheet s, AttackConfig foe, FightsConfig cfg)
    {
        return Power(HitChance(Attack(s, cfg), foe.defence), Math.Max(1f, (1 + DamageDie(s, cfg)) / 2f + s.StrMod), s.CurrentHP);
    }

    /// `defence`: that of the people it meets, on average.
    public static float Power(AttackConfig foe, int hp, int defence) { return Power(HitChance(foe.attack, defence), (1 + foe.damage) / 2f, hp); }

    /// A foe's numbers at its level. Level 1 is what dungeon.json says of its kind.
    public static AttackConfig AtLevel(AttackConfig a, int level, FoeLevelConfig per)
    {
        int more = Math.Min(level, a.maxLevel) - 1;
        if (more <= 0) return a;
        var b = a.Copy();
        b.hp      += (int)Math.Round(a.hp * per.health * more);
        b.attack  += per.attack * more;
        b.defence += per.defence * more;
        b.damage  += per.damage * more;
        b.dread   += per.dread * more;
        b.courage += per.courage * more;
        return b;
    }

    /// How many come: they reckon with who could stand against them.
    public static int Numbers(int fitAdults, float boldness, float factor, FightsConfig cfg)
    {
        float n = fitAdults * MathUtil.Lerp(cfg.perAdultFirst, cfg.perAdultLast, boldness) * factor;
        return MathUtil.Clamp((int)Math.Round(n), cfg.minFoes, cfg.maxFoes);
    }
}
