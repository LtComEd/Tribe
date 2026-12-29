using System;

/// <summary>
/// The dice of a fight (CONCEPT_DUNGEON "Combat"): roll a d20 to hit against
/// defence, then damage; and a d20 plus the fear rating against a foe's dread
/// to stand and fight. Pure; rolls come from the caller's IRandom.
/// </summary>
public static class FightRules
{
    public static int D20(IRandom rng) { return rng.Range(1, 21); }

    /// Battle experience in levels: 0, then one for each threshold reached.
    public static int Level(float experience, FightsConfig cfg)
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
        return s.WisMod + (int)Math.Round(heart * 3f) + 2 * Level(s.BattleExperience, cfg);
    }

    public static int Attack(CharacterSheet s, FightsConfig cfg)  { return s.StrMod + Level(s.BattleExperience, cfg); }
    public static int Defence(CharacterSheet s, FightsConfig cfg) { return 10 + s.DexMod + Level(s.BattleExperience, cfg) / 2; }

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

    /// How many come: they reckon with who could stand against them.
    public static int Numbers(int fitAdults, float boldness, float factor, FightsConfig cfg)
    {
        float n = fitAdults * MathUtil.Lerp(cfg.perAdultFirst, cfg.perAdultLast, boldness) * factor;
        return MathUtil.Clamp((int)Math.Round(n), cfg.minFoes, cfg.maxFoes);
    }
}
