// Data classes for classes.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;

/// <summary>How far a class can go. Only in the config, never saved.</summary>
public enum ClassTier { Civilian, Soldier, Hero }

[Serializable]
public class ClassesConfig
{
    public float[] levelHours = { 0f };     // experience for each level, in hours of work
    public int     classLevel = 3;          // from this level on people have a class
    public float   practiceHours = 200f;    // and must have worked this long for it
    public string  settler = "settler";     // what those without one are called
    public float   settledAge = 30f;        // new settlers this old start at level 2
    public float   fightHours = 40f;        // a point of battle experience, for those without a class
    public ClassTierConfig[] tiers = new ClassTierConfig[0];
    public ClassConfig[]     classes = new ClassConfig[0];

    /// The class with this id, or null.
    public ClassConfig Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var c in classes) if (c.id == id) return c;
        return null;
    }

    /// The class this work counts for, or null.
    public ClassConfig ForJob(JobType job)
    {
        foreach (var c in classes) if (Array.IndexOf(c.parsedJobs, job) >= 0) return c;
        return null;
    }
}

[Serializable]
public class ClassTierConfig
{
    public string tier;
    public int    maxLevel = 1;
}

[Serializable]
public class ClassConfig
{
    public string   id = "", name = "", tier = "Civilian";
    public string[] jobs = new string[0];
    [NonSerialized] public ClassTier parsedTier;
    [NonSerialized] public int       maxLevel = 1;     // of its tier
    [NonSerialized] public JobType[] parsedJobs = new JobType[0];
}
