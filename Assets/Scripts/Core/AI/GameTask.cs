using System;

/// <summary>What a task is about. Saves store this as a number — append only.</summary>
public enum GameTaskKind
{
    None,
    // From a creature's own needs and routine (personal, see Agenda)
    Alarm, Eat, Sleep, Housekeeping, Work, Wander,
    // Posted on the tribe's TaskBoard (player orders and the like)
    GoTo, Gather, Build, CareForChild,
    // Posted by buildings (BuildingTasks)
    Supply,     // gather `resource` anywhere and bring it to building `targetBuildingId` (a site, a workshop's store; or the dump)
    Process,    // work the recipes of workshop `targetBuildingId`
    Restock,    // fetch food and firewood for home `targetBuildingId`
    Haul,       // carry `resource` from building `sourceBuildingId` to a stockpile
    Unload,     // hand in what is still carried after work
    Chat,       // talk with someone nearby
    Idle,       // stand about or stroll a little
    Sow,        // sow wheat on field `targetBuildingId` (gathering seed first if there is none)
    Clean,      // clear the spoiled food out of building `targetBuildingId`
    Bury,       // carry the dead `targetCreatureId` to their grave and bury them (BurialSystem)
    Funeral,    // gather at the grave of `targetCreatureId` for the ceremony
    Gravestone, // carry stone to the grave of `targetCreatureId` and carve a gravestone
    Demolish,   // tear down building `targetBuildingId` (its replacement stands: DemolitionSystem)
    Drink,      // fill the flask and drink (WaterBehaviour)
    CarryWater, // carry water from a well or shore to home `targetBuildingId`
    ClearStump  // dig out the tree stump on `targetTile` (building land; no wood)
    // Append only
}

/// <summary>Where a task came from.</summary>
public enum TaskOrigin
{
    Need,       // hunger, tiredness, an alarm
    Routine,    // home chores, the job, wandering
    System,     // the simulation (a child needs carrying)
    Player      // an order
    // Append only
}

/// <summary>
/// When a task may be done (individuals.json tasks.timing):
///   Work        in work hours, and for people with a job within the day's job hours
///   Recreation  in free time: outside work hours, once the day's job hours are done,
///               or any time for people without a job
///   DayRound    at any time
/// Saves store this as a number — append only.
/// </summary>
public enum TaskTiming { DayRound, Work, Recreation }

public enum GameTaskStatus
{
    Open,       // on the board, nobody has it
    Claimed,    // someone took it (or it was given to them)
    Active,     // being worked on right now
    Paused,     // pushed back by something more urgent; waits in the agenda
    Done, Failed, Cancelled
    // Append only
}

/// <summary>
/// One task: something a creature should do, how urgent it is, where or to
/// whom, and who does it. A task is carried out in steps — each a BrainTask
/// (walk somewhere, then act) — so a task like "build the hut" or "gather 30
/// wood there" can take many steps, be paused and resumed.
///
/// Personal tasks (eat, sleep, work, …) come from the creature's behaviours
/// and live in its Agenda. Shared tasks (player orders, carrying a child)
/// live on the tribe's TaskBoard until someone suitable claims them.
///
/// Plain data, so it saves as it is.
/// </summary>
[Serializable]
public class GameTask
{
    public int            id = -1;            // board tasks only (personal tasks: -1)
    public GameTaskKind   kind;
    public TaskOrigin     origin;
    public GameTaskStatus status;
    public float          priority;           // higher first (see individuals.json "tasks")
    public string         label = "";         // for the HUD and log

    // Target: a tile, a building or a creature (any that apply)
    public bool    hasTargetTile;
    public GridPos targetTile;
    public int     targetBuildingId = -1;
    public int     targetCreatureId = -1;
    public int     sourceBuildingId = -1;     // Haul: where the goods are
    public ResourceType resource;             // what to gather
    public float   amount;                    // how much (0 = until told otherwise)
    public float   progress;                  // how much is done

    // Who: a pre-assigned creature, or anyone meeting the requirements
    public int     assigneeId = -1;           // claimed by / given to (-1 = nobody yet)
    public bool    preassigned;               // only assigneeId may do it
    public bool    adultsOnly;
    public bool    hasRequiredJob;
    public JobType requiredJob;
    public bool    hasRequiredSkill;
    public SkillType requiredSkill;
    public float   minSkill;
    public int     requiredHomeId = -1;       // only tenants of this home
    public bool    farmersOnly;               // only gatherers able to farm (FarmingRules.IsFarmer)
    public TaskTiming timing;                 // when it may be done (work, free time, any time)

    // When
    public long    createdHour;
    public long    expiresHour = -1;          // -1 = never
    public long    pausedHour;

    // The step in progress (a walk and an action), if any
    public bool      hasStep;
    public BrainTask step;

    public BrainTask Step
    {
        get { return hasStep ? step : null; }
        set { step = value; hasStep = value != null; }
    }

    public bool IsFinished
    {
        get { return status == GameTaskStatus.Done || status == GameTaskStatus.Failed || status == GameTaskStatus.Cancelled; }
    }

    public override string ToString()
    {
        string s = string.IsNullOrEmpty(label) ? kind.ToString() : label;
        return s + " (" + timing + ", " + priority.ToString("F0") + ")";
    }
}
