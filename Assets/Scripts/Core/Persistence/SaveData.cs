// Data classes for save games — see docs/SAVING.md.
// Same rules as the config classes so JsonUtility can write and read them:
// public fields, [Serializable], arrays (no Dictionary, no null-able objects —
// use a has* flag instead), enums stored as ints. Enums must therefore only
// ever be APPENDED to, never reordered, or saves will load wrong values.
// Any change to these classes bumps SaveGame.CurrentFormatVersion and adds an
// upgrade step in SaveMigrations (docs/SAVING.md).
// Large per-tile arrays are packed into base64 strings (see BinaryPacking).

using System;

/// <summary>Root of a save file. Every change to the saved data bumps the format version.</summary>
[Serializable]
public class SaveGame
{
    /// 3: the baseline (20 Dec 2026). Older saves don't load; later versions
    /// are upgraded by SaveMigrations. 4: BuildingSnapshot.assignedBuilderId removed.
    /// 5: a stump's resource quantity holds the hours dug at it.
    /// 6: BuildingSnapshot.seedSown (seed brought to a field for sowing).
    /// 7: BuildingSnapshot.frostBitten (a growing field hit by the frost).
    /// 8: the event log as structured entries (`log`), no longer text lines (`eventLog`).
    /// 9: the dungeon's entrances, their foes, thefts and traces (`dungeon`).
    /// 10: dying land (`dungeon.blights`) and what the elder has heard (`elderBook`).
    /// 11: foes seen near the village (`dungeon.lurkers`, `sightings`) and part-healed health (`healing`).
    /// 12: raids and fights (`fights`), battle experience, when the next raid comes (`nextRaidHour`).
    /// 13: what the village can't get done (`troubles`).
    /// 14: the foes' emissary (`emissary`), whether a foe has been daunted by numbers.
    /// 15: class, level and former classes of people (`career`), the `level` of a foe.
    public const int CurrentFormatVersion = 15;

    public int    formatVersion = CurrentFormatVersion;
    public string savedAtUtc;            // ISO 8601
    public string configFingerprint;     // warns when loading with different JSON config
    public int    worldSeed;
    public SaveSummary summary;

    public CalendarSnapshot calendar;
    public string randomState;           // SeededRandom state
    public WorldSnapshot world;
    public ResourceAmountSnapshot[] inventory;          // what lies at the dump (named from when it was the tribe store)
    public GroundPileSnapshot[] groundPiles;   // goods lying on the ground
    public ResourceAmountSnapshot[] plannerMissing;
    public Grave[]  graves;                 // BurialSystem
    public bool     hasGraveyard;
    public GridPos  graveyard;              // the first grave, where later ones go
    public LotSnapshot[] inventoryLots;    // the dump's batches (spoiling days)
    public ScentSnapshot[] scents;
    public GameTask[] tasks;                // the task board (orders, children to carry)
    public int nextTaskId;
    public TribeSnapshot tribe;
    public LogEntry[] log;               // the event log's most recent entries, oldest first
    public string[] eventLog;            // formats 3–7 only: the event log as text lines (SaveMigrations turns them into `log`)
    public StockSample[] stockHistory;   // readings for the stock graph
    public Zone[] zones;                 // the player's zones (ZoneMap)
    public DungeonSnapshot dungeon;      // entrances and their foes (DungeonSystem)
    public Trouble[] troubles;           // what is held up (TroubleWatch)
    public FightSnapshot fights;         // foes on the map and who fights them (FightSystem)
    public EmissarySnapshot emissary;    // killed by foes, and the emissary (EmissarySystem)
    public ElderNote[] elderBook;        // what the elder has heard (ElderBook)
}

/// <summary>Small, readable description of a save, also stored next to the file.</summary>
[Serializable]
public class SaveSummary
{
    public string slot;
    public string savedAtUtc;
    public string gameDate;
    public int    population;
    public int    formatVersion;
}

[Serializable]
public class CalendarSnapshot
{
    public int  minute, hour, day, month, year;
    public long totalHours;
}

// ── World ────────────────────────────────────────────────────────────────────

[Serializable]
public class WorldSnapshot
{
    public int width, height;

    // One value per tile, index = x * height + y, packed little-endian then base64.
    public string tileTypes;     // byte
    public string elevation;     // float32
    public string moisture;      // float32
    public string temperature;   // float32
    public string fertility;     // float32
    public string fogStates;     // byte
    public string reserved;      // byte (0/1)
    public string roads;         // byte (0/1): finished road

    // Resource nodes: per node int tileIndex, byte type, float quantity, max, regen.
    public string resources;
    public int    resourceCount;
    // Per resource node, same order: byte PlantStage, float ageDays.
    public string plants;
    // Played days per year when saved: plant ages count played days, so a save
    // loaded with another year length in config is rescaled.
    public int    playedDaysPerYear;

    public BuildingSnapshot[] buildings;
    public int nextBuildingId;
}

[Serializable]
public class BuildingSnapshot
{
    public int   id;
    public int   buildingType;
    public int   x, y;
    public bool  isConstructed;
    public float constructionProgress;
    public float condition;
    public int   occupantLimit;             // dwellings: room for this many (from buildings.json when built)
    public int[] occupantIds;
    public ResourceAmountSnapshot[] storage;   // a home's food and firewood
    public LotSnapshot[] lots;                 // its batches (spoiling days)
    public float heatingC;                     // degrees the home's fire adds this hour
    public float spoiled;                      // spoiled food waiting to be cleared away
    public bool  awaitingMaterials;            // a site still waiting for its materials
    public int   cropState;                    // a field's CropState
    public float cropDays;                     // growing days so far
    public int   replacedById, replacesId;     // moving out of a forbidden zone (-1 none)
    public bool  demolish;                     // its replacement stands: being torn down
    public float waterL;                       // litres of water in a home
    public float seedSown;                     // a field: seed brought for its sowing
    public bool  frostBitten;                  // a field: its growing wheat was hit by the frost
    public float demolishProgress;
}

[Serializable]
public class ResourceAmountSnapshot
{
    public int   resource;
    public float amount;
}

[Serializable]
public class ScentSnapshot
{
    public int    type;
    public int    x, y;
    public float  strength;
    public string description;
}

// ── Population ───────────────────────────────────────────────────────────────

[Serializable]
public class TribeSnapshot
{
    public int nextCharacterId;
    public CharacterSnapshot[] members;     // in tribe order (affects tick order)
    public SheetSnapshot[] departed;        // dead, kept for family history
}

[Serializable]
public class CharacterSnapshot
{
    public SheetSnapshot sheet;
    public BodySnapshot  body;
    public bool          hasBrain;
    public BrainSnapshot brain;
}

[Serializable]
public class SheetSnapshot
{
    public int    id;
    public string firstName, lastName, speciesId;
    public int    gender;
    public float  age;
    public bool   isAlive;

    public int strength, dexterity, constitution, intelligence, wisdom, charisma, comeliness;
    public int currentHP;
    public float healing;                   // part of a health point
    public float battleExperience;
    public Career career;
    public SkillValueSnapshot[] skills;

    public float aggression, ambition, loyalty, curiosity, empathy, caution;
    public float hunger, rest, safety, social, fulfillment, stamina;
    public float thirst, flaskL;            // water
    public int[] statusEffects;

    public int currentJob, jobPriority, tool;
    public int carriedById;                 // who carries this little one (-1 none)

    public int   spouseId, motherId, fatherId;
    public int[] childIds;
    public bool  isPregnant;
    public float pregnancyProgress;
    public int   pregnancyFatherId;
    public long  lastBirthHour, mourningUntilHour;
    public int   birthDayOfYear;            // 0 = 1 January
    public float lifespanYears;             // 0 = not drawn yet (drawn on the next day)
    public AffectionSnapshot[] affections;
}

[Serializable] public class SkillValueSnapshot { public int skill; public float value; }
[Serializable] public class AffectionSnapshot  { public int characterId; public float value; }

[Serializable]
public class BodySnapshot
{
    public PathFollowerSnapshot follower;
    public int activityLocks;
    public float speedFactor;               // walking speed multiplier from the load
}

[Serializable]
public class PathFollowerSnapshot
{
    public float x, y, prevX, prevY;
    public bool  isMoving, facingLeft;
    public GridPos[] path;
    public int   index;
    public float targetX, targetY;
}

[Serializable]
public class BrainSnapshot
{
    public float bucketL;   // water being carried home
    public int  state;
    public bool decisionPending;

    public bool      hasTask;
    public BrainTask task;

    public bool isSleeping;
    public int  sleepHoursLeft;
    public long restlessUntil;

    public bool alarmActive, alarmHasShouted;

    public bool     hasLastWakeCause;
    public Stimulus lastWakeCause;

    public UnreachableSnapshot[] unreachable;

    public ResourceAmountSnapshot[] cargo;  // what the character is carrying
    public LotSnapshot[] cargoLots;         // its batches (spoiling days)
    public ResourceAmountSnapshot[] meals;  // food packed for the day
    public LotSnapshot[] mealLots;          // its batches

    // Agenda: the task being done and the ones pushed back
    public bool       hasActiveTask;
    public GameTask   activeTask;
    public GameTask[] pausedTasks;
    public int  workMinutesToday;           // minutes spent on the job today
    public long workDay;                    // the day those minutes belong to
}

[Serializable]
public class UnreachableSnapshot
{
    public int  x, y;
    public long untilHour;
}
