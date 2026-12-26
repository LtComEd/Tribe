using System;

/// <summary>What a task does once the character reaches its target tile.</summary>
public enum TaskKind
{
    None,
    Forage,     // eat wild food on the target tile
    Gather,     // harvest `resource` (trains `skill`) into the cargo
    Build,      // work `hours` on building `buildingId`
    SleepAt,    // lie down at the target (a comfortable spot)
    Shake,      // shake character `characterId` awake (raising the alarm)
    Wander,     // just walk there
    EatAtHome,  // eat from the stock of home `buildingId`
    StockHome,  // put the carried food and firewood away at home `buildingId`
    Haul,       // put the load down at building `buildingId` (the dump, a stockpile, a site)
    FetchSupplies, // pick up home supplies (`resource`: Wood, or any food) at stockpile `buildingId`
    Process,    // work a recipe (e.g. butchering) for `hours` at workshop `buildingId`
    PickUp,     // walk to child `characterId` and pick it up (CareForChild)
    Collect,    // take `resource` from building `buildingId` (the dump, a stockpile) into the cargo
    Chat,       // walk over to `characterId` and talk
    Sow,        // sow wheat on field `buildingId`
    Clean,      // clear spoiled food out of building `buildingId`
    EatAt,      // eat at the dump or stockpile `buildingId`
    TakeBody,   // lift the body of `characterId` (Bury)
    Bury,       // dig and fill the grave of `characterId` for `hours`
    Mourn,      // stand at the grave of `characterId` for the funeral
    Carve,      // set and carve the gravestone of `characterId` for `hours`
    DrawWater,  // fill the flask at home `buildingId`, or at the well (`buildingId`) or shore on the target
    FetchWater, // fill the bucket at the well or shore on the target (CarryWater)
    PourWater,  // pour the bucket into home `buildingId` (CarryWater)
    DigStump    // dig at the stump on the target for `hours` (ClearStump)
    // Append only — saves store this as a number.
}

/// <summary>
/// The brain's current job as plain data: walk to `target`, then do `kind`.
/// Replaces arrival callbacks so a character can be saved mid-walk and the
/// HUD can show what they are doing. Unused fields keep their defaults.
/// </summary>
[Serializable]
public class BrainTask
{
    public TaskKind     kind;
    public GridPos      target;
    public ResourceType resource;
    public SkillType    skill;
    public int          buildingId  = -1;
    public int          characterId = -1;
    public float        hours;
    public GridPos      place;        // goods on the ground here (buildingId -1): EatAt, Collect, FetchSupplies

    public static BrainTask Forage(GridPos at)  { return new BrainTask { kind = TaskKind.Forage, target = at }; }
    public static BrainTask DrawWater(GridPos at, int buildingId)  { return new BrainTask { kind = TaskKind.DrawWater, target = at, buildingId = buildingId }; }
    public static BrainTask FetchWater(GridPos at, int wellId)     { return new BrainTask { kind = TaskKind.FetchWater, target = at, buildingId = wellId }; }
    public static BrainTask PourWater(GridPos at, int homeId)      { return new BrainTask { kind = TaskKind.PourWater, target = at, buildingId = homeId }; }
    public static BrainTask DigStump(GridPos at, float hours)      { return new BrainTask { kind = TaskKind.DigStump, target = at, place = at, hours = hours }; }
    public static BrainTask SleepAt(GridPos at) { return new BrainTask { kind = TaskKind.SleepAt, target = at }; }
    public static BrainTask Wander(GridPos at)  { return new BrainTask { kind = TaskKind.Wander, target = at }; }

    public static BrainTask Gather(GridPos at, ResourceType resource, SkillType skill)
    {
        return new BrainTask { kind = TaskKind.Gather, target = at, resource = resource, skill = skill };
    }

    public static BrainTask Build(GridPos at, int buildingId, float hours)
    {
        return new BrainTask { kind = TaskKind.Build, target = at, buildingId = buildingId, hours = hours };
    }

    public static BrainTask EatAt(GridPos at, int containerId)
    {
        return new BrainTask { kind = TaskKind.EatAt, target = at, buildingId = containerId };
    }

    public static BrainTask EatAtHome(GridPos at, int homeId)
    {
        return new BrainTask { kind = TaskKind.EatAtHome, target = at, buildingId = homeId };
    }

    public static BrainTask StockHome(GridPos at, int homeId)
    {
        return new BrainTask { kind = TaskKind.StockHome, target = at, buildingId = homeId };
    }

    public static BrainTask Haul(GridPos at, int stockpileId)
    {
        return new BrainTask { kind = TaskKind.Haul, target = at, buildingId = stockpileId };
    }

    /// wood: fetch firewood; otherwise food.
    public static BrainTask FetchSupplies(GridPos at, int stockpileId, bool wood)
    {
        return new BrainTask { kind = TaskKind.FetchSupplies, target = at, buildingId = stockpileId,
                               resource = wood ? ResourceType.Wood : ResourceType.Berries };
    }

    public static BrainTask Process(GridPos at, int workshopId, float hours)
    {
        return new BrainTask { kind = TaskKind.Process, target = at, buildingId = workshopId, hours = hours };
    }

    /// What a creature doing this step is (for the HUD and the job-hours count):
    /// a player's order to go or gather is OnOrder (not job hours), building is
    /// Building, carrying is Hauling, fetching home supplies Housekeeping,
    /// fetching a child Caring, any other work Working.
    public static BrainState StateFor(TaskKind step, TaskOrigin origin)
    {
        switch (step)
        {
            case TaskKind.Build:         return BrainState.Building;
            case TaskKind.Haul:
            case TaskKind.Collect:       return BrainState.Hauling;
            case TaskKind.FetchSupplies:
            case TaskKind.StockHome:
            case TaskKind.FetchWater:
            case TaskKind.PourWater:     return BrainState.Housekeeping;
            case TaskKind.DrawWater:     return BrainState.SeekingFood;
            case TaskKind.PickUp:        return BrainState.Caring;
            case TaskKind.TakeBody:      return BrainState.Hauling;
            case TaskKind.Mourn:         return BrainState.Grieving;
            case TaskKind.Carve:         return BrainState.Building;
            case TaskKind.Wander:        return origin == TaskOrigin.Player ? BrainState.OnOrder : BrainState.Idle;
            case TaskKind.Gather:        return origin == TaskOrigin.Player ? BrainState.OnOrder : BrainState.Working;
            default:                     return BrainState.Working;
        }
    }

    public static BrainTask PickUp(GridPos at, int childId)
    {
        return new BrainTask { kind = TaskKind.PickUp, target = at, characterId = childId };
    }

    public static BrainTask Chat(GridPos at, int characterId)
    {
        return new BrainTask { kind = TaskKind.Chat, target = at, characterId = characterId };
    }

    public static BrainTask Clean(GridPos at, int buildingId)
    {
        return new BrainTask { kind = TaskKind.Clean, target = at, buildingId = buildingId };
    }

    public static BrainTask Sow(GridPos at, int fieldId)
    {
        return new BrainTask { kind = TaskKind.Sow, target = at, buildingId = fieldId };
    }

    public static BrainTask Collect(GridPos at, int buildingId, ResourceType resource)
    {
        return new BrainTask { kind = TaskKind.Collect, target = at, buildingId = buildingId, resource = resource };
    }

    public static BrainTask TakeBody(GridPos at, int deceasedId)
    {
        return new BrainTask { kind = TaskKind.TakeBody, target = at, characterId = deceasedId };
    }

    public static BrainTask Bury(GridPos at, int deceasedId, float hours)
    {
        return new BrainTask { kind = TaskKind.Bury, target = at, characterId = deceasedId, hours = hours };
    }

    public static BrainTask Mourn(GridPos at, int deceasedId)
    {
        return new BrainTask { kind = TaskKind.Mourn, target = at, characterId = deceasedId };
    }

    public static BrainTask Carve(GridPos at, int deceasedId, float hours)
    {
        return new BrainTask { kind = TaskKind.Carve, target = at, characterId = deceasedId, hours = hours };
    }

    public static BrainTask Shake(GridPos at, int characterId)
    {
        return new BrainTask { kind = TaskKind.Shake, target = at, characterId = characterId };
    }

    /// Short description for the HUD, e.g. "Gather Wood at (12, 40)".
    public override string ToString()
    {
        switch (kind)
        {
            case TaskKind.Forage:  return "Forage at " + target;
            case TaskKind.Gather:  return "Gather " + resource + " at " + target;
            case TaskKind.Build:   return "Build #" + buildingId + " at " + target;
            case TaskKind.SleepAt: return "Go to sleep at " + target;
            case TaskKind.Shake:   return "Wake #" + characterId + " at " + target;
            case TaskKind.Wander:  return "Wander to " + target;
            case TaskKind.EatAtHome: return "Go home to eat at " + target;
            case TaskKind.EatAt:     return "Go and eat at #" + buildingId + " at " + target;
            case TaskKind.StockHome: return "Bring supplies home to " + target;
            case TaskKind.Haul:      return "Carry harvest to stockpile at " + target;
            case TaskKind.Collect:   return "Collect " + resource + " at " + target;
            case TaskKind.Chat:      return "Chat with #" + characterId + " at " + target;
            case TaskKind.Sow:       return "Sow the field #" + buildingId + " at " + target;
            case TaskKind.Clean:     return "Clear spoiled food out of #" + buildingId + " at " + target;
            case TaskKind.PickUp:    return "Fetch child #" + characterId + " at " + target;
            case TaskKind.Process:   return "Work at workshop #" + buildingId + " at " + target;
            case TaskKind.TakeBody:  return "Fetch the body of #" + characterId + " at " + target;
            case TaskKind.Bury:      return "Bury #" + characterId + " at " + target;
            case TaskKind.Mourn:     return "Mourn #" + characterId + " at the grave at " + target;
            case TaskKind.Carve:     return "Carve the gravestone of #" + characterId + " at " + target;
            case TaskKind.FetchSupplies:
                return "Fetch " + (resource == ResourceType.Wood ? "firewood" : "food") + " at " + target;
            default:               return "None";
        }
    }
}
