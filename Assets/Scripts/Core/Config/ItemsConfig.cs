// Data classes for items.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;

[Serializable] public class ItemsFile { public ItemConfig[] items; public ToolConfig[] tools; public RecipeConfig[] recipes; }

/// Turning one resource into another at a building.
///   Workshop recipes (worker set): someone with that job does it there, from
///   and into the building's own stock (butchering at the Butchery).
///   Home recipes (building is a dwelling, no worker): done each hour a tenant
///   is home, from and into the home's own stock (cooking in a Hut).
[Serializable]
public class RecipeConfig
{
    public string name;
    public string building;                 // where
    public string worker;                   // job that does it ("" = tenants at home)
    public string input, output;
    public float  inputPerHour;             // input used per hour of work (before skill and tool)
    public float  outputPerInput;           // output made per unit of input
    public float  woodPerInput;             // firewood burned per unit of input (0 = none)
    public string skill;                    // trained, and speeds the work up ("" = none)
    public float  skillGainPerHour;
    [NonSerialized] public BuildingType parsedBuilding;
    [NonSerialized] public bool         hasWorker;
    [NonSerialized] public JobType      parsedWorker;
    [NonSerialized] public ResourceType parsedInput, parsedOutput;
    [NonSerialized] public bool         hasSkill;
    [NonSerialized] public SkillType    parsedSkill;
}

/// A tool and the job that gets it. Multiplies harvesting of its resources;
/// carryLitres adds to how much the holder can carry (a basket).
[Serializable]
public class ToolConfig
{
    public string   tool;
    public string   job;                    // the job that is handed this tool
    public string[] resources;              // what it helps to gather (may be empty)
    public float    efficiency;             // harvest multiplier for those resources (1 = none)
    public float    carryLitres;
    [NonSerialized] public ToolType       parsedTool;
    [NonSerialized] public JobType        parsedJob;
    [NonSerialized] public ResourceType[] parsedResources;

    public bool Helps(ResourceType r)
    {
        if (parsedResources == null) return false;
        foreach (var x in parsedResources) if (x == r) return true;
        return false;
    }
}

[Serializable]
public class ItemConfig
{
    public string type;
    public float  nutrition;
    public string gatherSkill;
    public float  gatherNoise;              // loudness when harvested (0 = silent)
    public float  weightKg;                 // per unit
    public float  volumeL;                  // per unit (litres)
    public float  gatherPerAction;          // harvested per hour of work before skill and tool (0 = gathering.baseAmountPerAction)
    public int    shelfLifeDays;            // a batch spoils this many days after it was stored (0 = keeps)
    [NonSerialized] public ResourceType parsedType;
    [NonSerialized] public bool         hasGatherSkill;
    [NonSerialized] public SkillType    parsedGatherSkill;
}
