// Data classes for individuals.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;
using System.Collections.Generic;

[Serializable]
public class IndividualsConfig
{
    public NeedValues startingNeeds;
    public NeedThresholds thresholds;
    public ScheduleConfig schedule;
    public SleepConfig sleep;
    public ForagingConfig foraging;
    public GatheringConfig gathering;
    public JobTaskConfig[] jobs;
    public JobTaskConfig[] idleTasks;
    public BuildWorkConfig building;
    public WanderConfig wander;
    public GenerationConfig generation;
    public WakingConfig waking;
    public RelationshipsConfig relationships;
    public HousingConfig housing;
    public LabourConfig labour;
    public TasksConfig tasks;
    public IdleConfig idle;
    public StatisticsConfig statistics;
    public FarmingConfig farming;
    public FoodSupplyConfig foodSupply;
    public MealsConfig meals;
    public BurialConfig burial;
    public CalendarConfig calendar;
    public WaterConfig water;
    public MonitorConfig monitor;
    public TroublesConfig troubles;
}

/// Graves, gravestones and funerals (BurialSystem).
[Serializable]
public class BurialConfig
{
    public float  graveDistance;            // tiles from the camp to the first grave
    public int    graveSearchRadius;        // later graves: the nearest free tile within this many of the first
    public float  digHours;                 // carrying the dead there, then digging and filling the grave
    public float  buryPriority;
    public string buryTiming;
    public int    gravestoneStone;          // stone for a gravestone (carried there by the carpenter)
    public float  carveHours;               // carving and setting it
    public int    ceremonyHour;             // the funeral: the next day (or later today) at this hour
    public float  ceremonyHours;
    public float  gatherLeadHours;          // mourners set out this long before
    public float  mournPriority;
    public float  friendAffection;          // friends: affection at least this (relatives always come)
    public float  socialPerCeremonyHour;    // being together restores Social
    [NonSerialized] public TaskTiming parsedBuryTiming;
}

/// <summary>
/// Food people take along (individuals.json "meals"): wherever they eat
/// their fill (home, a pile, food on the ground) they pack enough for
/// carryDays of their own hunger and that of a child they carry, and eat
/// from it first when hungry.
/// </summary>
[Serializable]
public class MealsConfig
{
    public float carryDays;
    public string startingFood;   // what the settlers bring packed: a day of it each
    public float  homeOrFireWithinHours;     // hungry: eat at home or by the camp fire if this near (walking)
    public float  homeOrFireWithinHoursWorking;   // … in work time
    [NonSerialized] public ResourceType parsedStartingFood;
}

/// <summary>
/// How much of a kind of food is worth gathering (individuals.json
/// "foodSupply"). Each limit names a group of items (berries; meat from game
/// to the cooked meal). While there is other food, a group is gathered only
/// up to `share` of all food the tribe has (counted in hunger restored, raw
/// goods by what they cook into). The share rises when food runs short —
/// fewer than shortageDays of food for everyone — up to all of it when the
/// food is gone. With spoilLimit, the group also isn't gathered while the
/// tribe already has more than it eats before it spoils: mealShare of
/// everyone's daily hunger for the group's shortest shelf life.
/// </summary>
/// <summary>
/// The year's length in play: dates run over 360 calendar days, but only
/// playedDaysPerYear are played, spread evenly (GameCalendar).
/// </summary>
[Serializable]
public class CalendarConfig
{
    public int playedDaysPerYear;
}

/// <summary>
/// Water (WaterSystem, WaterBehaviour). Litres a day while at home (drinking,
/// cooking, washing: from the home's water) and while out (drinking: from the
/// flask). Little ones being carried get theirs from their food.
/// </summary>
[Serializable]
public class WaterConfig
{
    public float homeLitresPerDay;      // 10
    public float outsideLitresPerDay;   // 2: also the drinking share at home
    public float flaskLitres;           // 4
    public float refillFlaskBelowL;     // go for water when the flask has less
    public float seekWaterAtThirst;     // go for water when this thirsty (0-100)
    public float urgentThirst;          // drop what one is doing
    public float thirstPerHourDry;      // thirst gained an hour without a drink
    public float thirstRecoverPerHour;  // thirst lost an hour with enough to drink
    public int   dehydrationPerHour;    // HP lost an hour at full thirst (100)
    public float bucketLitres;          // carried home in one trip
    public float homeRefillBelowShare;  // a home asks for water below this share of its capacity
    public int   searchRadius;          // tiles to look for a river, lake or well
}

[Serializable]
public class FoodSupplyConfig
{
    public float shortageDays;
    public FoodLimitConfig[] limits;
}

[Serializable]
public class FoodLimitConfig
{
    public string   name;
    public string[] items;
    public float    share;
    public bool     spoilLimit;
    public float    mealShare;
    [NonSerialized] public ResourceType[] parsedItems;
}

/// <summary>
/// Wheat (individuals.json "farming"). Gatherers whose foraging skill and
/// intelligence are above the tribe's average farm: they lay out fields
/// (peoplePerField settlers each), gather seed from wild grain and sow
/// seedPerField in the sowingMonths (spring and late summer, so the two
/// harvests come about half a year apart). Wheat grows growDays,
/// never in winter, then ripens with wheatPerHarvest on the field, which
/// anyone may harvest; the field then waits to be sown again. Part of the
/// harvest can be sown (wheat counts as seed). grainStorageDays: how much
/// wheat grain stores are planned for.
/// </summary>
[Serializable]
public class FarmingConfig
{
    public int   growDays;
    public int[] sowingMonths;
    public int   frostMonth;           // the first played day of this month brings the frost
    public float frostLoss;            // share of the harvest the frost destroys, on fields growing or ripe
    public float seedPerField;
    public float wheatPerHarvest;
    public int   peoplePerField;
    public float grainStorageDays;
}

/// What the stock graph remembers: a sample every sampleEveryHours, the last samplesKept.
[Serializable]
public class StatisticsConfig
{
    public int sampleEveryHours;
    public int samplesKept;
}

/// Task priorities and how tasks push each other aside (see Agenda, TaskBoard).
[Serializable]
public class TasksConfig
{
    public TaskPrioritiesConfig priorities;
    public TaskTimingConfig timing;         // when each kind of task may be done
    public float preemptMargin;             // a task interrupts the active one only if this much more urgent
    public float urgentHunger;              // below this hunger, eating interrupts other tasks
    public float urgentRest;                // below this rest, sleeping interrupts other tasks
    public int   maxPaused;                 // paused tasks kept per creature
    public int   pausedHours;               // paused tasks are dropped after this long
    public float distancePenalty;           // board: priority lost per tile of distance when choosing
    public float siteOrderPenalty;          // building sites: priority lost per open site planned before it (built in plan order)
    public float skillBonus;                // board: priority gained per skill point when choosing
    public float claimedBonus;              // board: a task already claimed by this creature is preferred by this much
    public float haulMaxWalkHours;          // people without a job fetch goods lying on the ground at most this far
    public int   standingSearchRadius;      // how far from a taken tile to look for a free one to stand on
    public float cleanAtSpoiled;            // a building with this much spoiled food asks to be cleared
    public int   orderExpiryHours;          // player orders not done by then are dropped (0 = never)
}

/// Per kind of task: "Work", "Recreation" or "DayRound" (see TaskTiming).
[Serializable]
public class TaskTimingConfig
{
    public string alarm, eat, sleep, housekeeping, work, wander, order, careForChild, jobTask, haul, unload, chat, idle, clean;
    [NonSerialized] public TaskTiming alarmTiming, eatTiming, sleepTiming, housekeepingTiming, workTiming,
                                      wanderTiming, orderTiming, careForChildTiming, jobTaskTiming, haulTiming,
                                      unloadTiming, chatTiming, idleTiming, cleanTiming;
}

[Serializable]
public class TaskPrioritiesConfig
{
    public float alarm, eat, sleep, housekeeping, work, wander, order, careForChild;
    public float chat, idle;                // passing time: chatting, loitering
    public float jobTask;                   // building, workshop and supply tasks for job holders
    public float haul;                      // carrying goods between buildings
    public float clean;                     // clearing spoiled food away (people without a job)
}

/// Who gets which job and tool, and how long a working day is.
[Serializable]
public class LabourConfig
{
    public float jobHoursPerDay;            // hours a day people with a job spend on it
    public float childWorkAge;              // from this age children help gather and carry like people without a job
    public JobQuotaConfig[] quotas;
    public WorkplaceConfig[] workplaces;
    public JobRoleConfig[] settlerJobs;     // given on settling, before the quotas (a hunter, a farmer)
}

/// One worker per workplace building (planned or finished), e.g. a butcher per Butchery.
[Serializable]
public class WorkplaceConfig
{
    public string building, job, skill;
    [NonSerialized] public BuildingType parsedBuilding;
    [NonSerialized] public JobType      parsedJob;
    [NonSerialized] public SkillType    parsedSkill;
}

/// A share of the adults (rounded up) for a group of jobs; the slots are
/// filled with the group's roles in turn.
[Serializable]
public class JobQuotaConfig
{
    public float share;                     // 0-1 of living adults
    public JobRoleConfig[] roles;
}

[Serializable]
public class JobRoleConfig
{
    public string job, skill;               // the job, and the skill that picks the best candidate
    [NonSerialized] public JobType   parsedJob;
    [NonSerialized] public SkillType parsedSkill;
}

/// Living in a home: who moves in where, and how the home is kept stocked.
[Serializable]
public class HousingConfig
{
    public int   homeSearchRadius;          // tiles; how far away a free home may be to move in
    public int   homeRadius;                // tiles; how far people walk home to eat or sleep
    public float foodPerTenant;             // food units a home aims to hold per tenant
    public float woodTargetHours;           // a home aims to hold firewood for this many cold-night hours
    public float restockBelow;              // fetch supplies when stock falls below this share of the target (0-1)
    public float minCarry;                  // don't make a trip for less than this
    public float cookingWood;               // firewood a home that cooks keeps even when no heating is needed
    public float elderAge;                  // parents this old with only grown children may move in with one of them
    public float elderMoveInChancePerDay;   // … each day there is room
}

/// How people grow fond of each other and become partners.
[Serializable]
public class RelationshipsConfig
{
    public int   socialRadius;              // tiles; time spent this close builds affection
    public float affectionPerHourNearby;
    public float attractionPerMod;          // gain multiplier per CHA and COM modifier of the other person
    public float minAffection, maxAffection;
    public float partnerThreshold;          // both must feel at least this to become partners
    public float minPartnerAge;
    public float maxAgeGapYears;
    public float mourningDays;              // after a partner dies
    public int   conceptionMaxDistance;     // tiles apart a couple can be and still conceive that day
}

/// When a sleeper wakes up, and what they do about it.
[Serializable]
public class WakingConfig
{
    // A stimulus wakes a sleeper if its felt intensity reaches the threshold,
    // which slides from light to deep with sleep depth (0..1).
    public float lightSleepThreshold, deepSleepThreshold;
    public float tirednessDepthWeight;      // depth from missing rest: (100 - Rest) / 100 * weight
    public float exhaustedDepthBonus;       // extra depth while exhausted

    public float coldDiscomfortPerDegree;   // felt intensity per degree below comfortMinC
    public float heatDiscomfortPerDegree;   // per degree above comfortMaxC
    public float thermalWakeMinRest;        // below this Rest, cold or heat can't wake a sleeper (too tired)

    public float shakeStrength;             // touch intensity when someone shakes you
    public int   restlessHoursAfterWaking;  // won't lie down again in the same uncomfortable spot
    public int   comfortSearchRadius;       // how far to walk for a warmer/cooler place to sleep

    public float safetyLossOnAlarm;         // Safety need drops when woken by something alarming
    public int   raiseAlarmRadius;          // alarmed characters wake sleepers this close
    public float shoutLoudness;
}

[Serializable] public class NeedValues { public float hunger, rest, safety, social, fulfillment; }

[Serializable]
public class NeedThresholds
{
    public float seekFood, hungryStatus, isStarving, starvingAlarm, starvingStatus;
    public float eatUntil;   // at home or at a pile, people eat until hunger reaches this
    public float isExhausted, wellRested, inDanger, lonely;
}

[Serializable]
public class ScheduleConfig
{
    public int sleepStartHour, sleepEndHour, workStartHour, workEndHour;

    public bool IsSleepTime(int hour) { return GameCalendar.IsHourInWindow(hour, sleepStartHour, sleepEndHour); }
    public bool IsWorkTime(int hour)  { return GameCalendar.IsHourInWindow(hour, workStartHour, workEndHour); }
}

[Serializable]
public class SleepConfig
{
    public int   maxHours, maxHoursWhenExhausted;
    public float restPerHour, staminaPerHour, wakeAtRest;
    public float collapseAtRest;            // at or below this, people pass out where they stand
}

[Serializable]
public class ForagingConfig
{
    public ForageTarget[] targets;
    public float rawNutritionPerUnit;
}

[Serializable]
public class ForageTarget
{
    public string resource;
    public int    searchRadius;
    [NonSerialized] public ResourceType parsed;
}

[Serializable]
public class GatheringConfig
{
    public float baseAmountPerAction, skillGainPerAction, skillToEfficiencyDivisor;
    public int   searchRadius;
    public float farTripHomeBy = 24f;       // building material: back home by this hour
    public int   unreachableMemoryHours;
    public int   pathAttemptsPerDecision;
    public float minTileAmount;             // a tile with less left is "scraps"...
    public int   scrapDetourTiles;          // ...passed over for a fuller one at most this much further away
}

[Serializable]
public class JobTaskConfig
{
    public string job, resource, skill;
    [NonSerialized] public JobType      parsedJob;
    [NonSerialized] public ResourceType parsedResource;
    [NonSerialized] public SkillType    parsedSkill;
}



[Serializable] public class BuildWorkConfig { public int searchRadius; public float hoursPerVisit; }
[Serializable] public class WanderConfig    { public float chance; public int radius; public int attempts; }

/// Passing time: chatting and loitering (IdleBehaviour).
[Serializable]
public class IdleConfig
{
    public float chatBelowSocial;           // chat when Social is below this
    public int   chatRadius;                // with someone at most this far away (tiles)
    public float socialPerChat;             // Social both gain from an hour's chat
    public float affectionPerChat;          // × an hour nearby's affection (FamilyRules)
    public float loiterChance;              // chance to stroll a little rather than stand
    public int   loiterRadius;              // tiles
    public float singlesByTheFireChance;    // free time: chance a single adult passes it by the camp fire
    public int   singlesByTheFireRadius;    // within this many tiles of it
}

[Serializable]
public class GenerationConfig
{
    public SettlerFamiliesConfig families;
    public PersonalityRanges personality;
    public string[] startingSkillPool;
    public IntRange primarySkill, secondarySkill;
    public ResourceAmount[] startingStock;  // goods the settlers bring (laid down by the camp fire)
    [NonSerialized] public SkillType[] parsedSkillPool;
    [NonSerialized] public Dictionary<ResourceType, float> parsedStartingStock;
}

/// <summary>
/// The settlers arrive as households (individuals.json generation.families):
/// a pair of grandparents, one of their children with a partner, and that
/// couple's children (childTrials coin flips at childChance each — 5 × 0.5
/// makes 2.5 on average), born while the mother was within the species'
/// main fertile ages. The last household is cut short to make the count.
/// enabled false: unrelated adults, as before.
/// </summary>
[Serializable]
public class SettlerFamiliesConfig
{
    public bool     enabled;
    public IntRange grandparentAge, parentAge;
    public int      childTrials;
    public float    childChance;
}

[Serializable]
public class PersonalityRanges
{
    public FloatRange aggression, ambition, loyalty, curiosity, empathy, caution;
}

/// <summary>
/// The SimulationMonitor's limits for strange behaviour (reported behind the
/// scenes to the DiagnosticsLog, never to the player).
/// </summary>
[Serializable]
public class MonitorConfig
{
    public bool  enabled;
    public int   remindEveryHours;    // an issue that lasts is reported again this often
    public int   resolveAfterHours;   // an issue gone this long is reported as resolved
    public float staleClaimHours;     // a task marked as being done by someone who isn't doing it
    public float staleOpenHours;      // a board task nobody took
    public int   claimChurnPerDay;    // a task given up within a minute of being taken, this often in a day
    public int   failedTasksPerDay;   // someone giving up on tasks this often in a day
    public int   taskBacklog;         // tasks on the board
    public float stuckHours;          // walking but on the same tile
    public int   stepChangesPerHour;  // a brain changing its step this often (ticks are minutes)
    public float starvingHours;       // awake and starving this long ...
    public float starvingWithFood;    // ... while the tribe has this much food or more
    public float parchedHours;        // parched this long
    public float stalledSiteDays;     // a site (or a field in sowing time) with nothing in its way but no progress
    public float waitingSiteDays;     // a site waiting for its materials
}

