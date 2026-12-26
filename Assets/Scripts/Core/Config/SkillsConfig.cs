// Data classes for skills.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;

[Serializable] public class SkillsFile { public SkillLearningConfig learning; public SkillConfig[] skills; }

[Serializable]
public class SkillLearningConfig
{
    public float defaultGain, learningRatePerMod, diminishCap, minDiminish, maxSkill;
}

[Serializable]
public class SkillConfig
{
    public string skill;
    public float  str, dex, con, intel, wis, cha;   // weight per ability modifier
}
