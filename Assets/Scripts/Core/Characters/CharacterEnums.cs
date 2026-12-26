/// <summary>Biological sex; decides fertility rules and pairing.</summary>
public enum Gender { Male, Female }

/// <summary>Life stages. Age boundaries and their HP/speed effects are in species.json.</summary>
public enum AgeGroup { Child, Adolescent, YoungAdult, MiddleAge, Elder }

/// <summary>Learnable skills (0-100). Stat weights and learning rates are in skills.json.</summary>
public enum SkillType
{
    Farming, Hunting, Fishing, Mining, Woodcutting,
    Carpentry, Masonry, Smithing, Cooking, Medicine,
    Swordsmanship, Archery, Tactics,
    Trading, Diplomacy, Leadership,
    Research, Teaching, Storytelling, Foraging
}

/// <summary>Jobs. Only those mapped in individuals.json "jobs" (plus Carpenter) do anything yet; others fall back to idle tasks.</summary>
public enum JobType
{
    Idle, Farmer, Hunter, Fisher, Gatherer, Forager,
    Woodcutter, Miner, Carpenter, Mason, Thatcher,
    Blacksmith, Weaver, Cook, Healer, Scholar,
    Guard, Scout, Soldier, Elder, Chieftain,
    Butcher
    // Append only — saves store this as a number.
}

/// <summary>The tool a character works with. Effects per tool are in items.json ("tools").</summary>
public enum ToolType
{
    None, Axe, Hoe, Spear, Basket, Knife
    // Append only — saves store this as a number.
}

/// <summary>Conditions shown in the HUD. Set by needs, family and childbirth; only some are cleared automatically (see docs/OPEN_POINTS.md).</summary>
public enum StatusEffect
{
    Hungry, Starving, Tired, Exhausted,
    Wounded, SeriouslyWounded, Sick, Diseased,
    Pregnant, Grieving, Happy, Inspired
}
