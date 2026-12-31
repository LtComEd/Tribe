using System;

/// <summary>What a kind of foe is after when it comes in numbers (dungeon.json "attack.aim").</summary>
public enum RaidAim
{
    Store,     // runs to a store, grabs food and runs off
    Loner,     // picks someone alone, away from the others
    Village    // goes for whoever is nearest
}

/// <summary>Saved as a number — append only.</summary>
public enum FoeMood { Coming, Fighting, Stealing, Leaving, Dead }

/// <summary>What someone in a fight does. Saved as a number — append only.</summary>
public enum Stance
{
    Fight,     // goes for the foes
    Flee,      // runs to shelter and stays there
    Down,      // lies badly wounded
    Astray     // walks after them as in a dream (attack.astray)
}

/// <summary>One foe on the map. Saved as it is; its walk through `body`.</summary>
[Serializable]
public class Foe
{
    public int     id, raidId;
    public int     type;               // EntranceType: whose foe it is
    public int     level = 1;          // 1 to AttackConfig.maxLevel; only level 1 comes so far
    public int     hp;
    public int     mood;               // FoeMood; -1: out of sight, about to be removed
    public int     targetId = -1;      // the person it goes for
    public long    since;              // minute its mood last changed
    public long    nextBlow, nextPath; // minutes
    public GridPos turnedAt;           // where it began to leave
    public bool    daunted;            // it has found itself outnumbered once and stayed
    public StolenGoods[] loot = new StolenGoods[0];
    public PathFollowerSnapshot body;  // only in a save
    [NonSerialized] public PathFollower walk;

    public FoeMood Mood    { get { return (FoeMood)mood; } }
    public GridPos Tile    { get { return walk.Tile; } }
    public bool    IsAlive { get { return mood >= 0 && mood != (int)FoeMood.Dead; } }
    /// Still a danger: alive and not on its way out.
    public bool    Stands  { get { return IsAlive && mood != (int)FoeMood.Leaving; } }
}

/// <summary>Foes that came together. Saved as it is.</summary>
[Serializable]
public class Raid
{
    public int     id;
    public int     type;               // EntranceType
    public int     aim;                // RaidAim
    public long    since;              // minute it began
    public GridPos from;               // where they appeared
    public int     buildingId = -1;    // the store they are after
    public int     count;
    public bool    seen;               // the village knows; the map shows them
    public bool    over;               // told, and the people are released
    public int[]   wounded = new int[0];   // people hurt by them
}

/// <summary>Someone caught up in a raid. Saved as it is.</summary>
[Serializable]
public class Fighter
{
    public int     id;                 // CharacterSheet.id
    public int     raidId;
    public int     stance;             // Stance
    public long    since;
    public long    nextBlow, nextPath, nextNerve;   // minutes
    public bool    fought;             // struck a blow, or took one while standing: learns from it
    public int     felled;

    public Stance Stance { get { return (Stance)stance; } }
}

/// <summary>FightSystem in a save.</summary>
[Serializable]
public class FightSnapshot
{
    public int nextId = 1;
    public Foe[]     foes     = new Foe[0];
    public Raid[]    raids    = new Raid[0];
    public Fighter[] fighters = new Fighter[0];
}

/// <summary>One blow, for the view: who, whom, and what came of it.</summary>
public struct Blow
{
    public bool byFoe;         // else by a person
    public int  foeId, personId;
    public int  damage;        // 0: missed
}

/// <summary>dungeon.json "fights": what holds for every fight.</summary>
[Serializable]
public class FightsConfig
{
    public bool  enabled = true;            // foes come by themselves (the developer menu can always place them)
    public int   raidsAfter = 6;            // signs before a foe dares to attack
    public float quietDays = 30f;           // about so many days between attacks
    public float perAdultFirst = 0.3f;      // foes for each adult fit to fight, at first
    public float perAdultLast  = 0.5f;      // and once the foe is bold
    public int   minFoes = 2, maxFoes = 6;
    public int   comeFromTiles = 22;        // they appear so far from what they are after
    public int   patienceMinutes = 240;     // then they go home
    public int   sightDay = 14, sightNight = 12;   // someone awake this near sees them
    public int   alarmTiles = 20;           // once seen, everyone this near to a foe takes part
    public int   callTiles = 35;            // and those this near who are fit and brave enough come to help
    public float shoutLoudness = 0.95f;     // of whoever sees them first: wakes sleepers
    public float fightLoudness = 0.6f;      // of every blow
    public float stirLoudness = 0.8f;       // of a thief at a store, or foes at a door
    public int   stirMinutes = 40;
    public int   blowMinutes = 10;          // between two blows
    public int   stealMinutes = 15;
    public float lootShare = 0.015f;        // of all food, what one foe can carry
    public float haste = 1.3f;              // people run in a fight
    public int   leaveTiles = 25;           // leaving, they are out of sight after so many
    public int   bodyHours = 12;            // a dead foe lies so long
    public float unfitBelow = 0.4f;         // of full health: someone this hurt doesn't fight
    public int   nerveMinutes = 30;         // whoever fled may find new courage after this
    public float companionTiles = 5f;       // companions this near lend courage
    public int   fireTiles = 5;             // foes that fear fire keep this far from a burning camp fire
    public float downHours = 6f;            // whoever is struck down lies so long
    public float deathChance = 0.04f;       // of someone struck down
    public int   astrayTiles = 18;          // someone led astray follows so far
    public int   bareDamage = 3;            // die for bare hands
    public WeaponConfig[] weapons = new WeaponConfig[0];
    public float[] levels = { 1f, 3f, 7f, 14f };   // battle experience for level 1, 2 ...
    public float safetyLoss = 25f;
    public FoeLevelConfig foeLevel = new FoeLevelConfig();
    public float emissaryPower = 2f;        // foes this many times as strong as all defenders send an emissary
    public float emissaryKilledShare = 0.5f;   // so do foes that killed this share of the people
    public int   emissaryKilledDays = 150;  // within so many days
}

[Serializable]
public class WeaponConfig
{
    public string tool = "";                // ToolType
    public int    damage = 4;               // die
    [NonSerialized] public ToolType parsedTool;
}

/// <summary>How one kind of foe attacks (dungeon.json, "attack" of an entrance).</summary>
[Serializable]
public class AttackConfig
{
    public string   crowd = "";             // what people call them: fits after "sees" and "the"
    public string   aim = "Village";        // RaidAim
    public string[] goods = new string[0];  // Store: what it takes, dearest first
    public int   hourFrom = 22, hourTo = 3; // when it comes
    public float numbers = 1f;              // times fights.perAdult
    public int   maxLevel = 3;              // basic foes have 3 levels
    public int   hp = 5;                    // this and the rest at level 1 (FightRules.AtLevel)
    public int   attack = 1;                // added to its d20
    public int   defence = 11;              // to hit it
    public int   damage = 3;                // its die
    public int   dread = 8;                 // a d20 plus the fear rating must reach this to stand
    public int   courage = 2;               // of its own
    public float speed = 11f;               // tiles an hour
    public bool  fearsFire;
    public bool  astray;                    // whoever loses their nerve follows it instead of fleeing
    [NonSerialized] public RaidAim        parsedAim;
    [NonSerialized] public ResourceType[] parsedGoods = new ResourceType[0];

    public AttackConfig Copy() { return (AttackConfig)MemberwiseClone(); }
}

/// <summary>What each level above the first adds to a foe.</summary>
[Serializable]
public class FoeLevelConfig
{
    public float health = 0.5f;             // share of its level 1 health
    public int   attack = 1, defence = 1, damage = 1, dread = 2, courage = 2;
}
