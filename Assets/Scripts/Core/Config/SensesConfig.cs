// Data classes for senses.json — see docs/CONFIG.md.
// JsonUtility rules: public fields, [Serializable], arrays (no List/Dictionary),
// enums as strings (parsed in ConfigDatabase), missing fields keep C# defaults.

using System;

[Serializable]
public class SensesFile
{
    public ScentConfig[] scents;
    public WorldTemperatureConfig temperature;
}

[Serializable]
public class ScentConfig
{
    public string type;                     // ScentType enum name
    public bool   alarming;                 // wakes with alarm (and spreads the alarm)
    public bool   onlyWhenHungry;           // only noticed by hungry sleepers
    public float  wakeWeight;               // multiplier on felt strength (0 = never wakes)
    public float  radius;                   // tiles; fades to nothing at this distance
    public float  decayPerHour;             // strength lost per hour
    [NonSerialized] public ScentType parsed;
}

/// Air temperature: tile climate mapped to °C, plus season and night.
[Serializable]
public class WorldTemperatureConfig
{
    public float coldestC, hottestC;        // tile temperature 0 → coldestC, 1 → hottestC
    public float springOffsetC, summerOffsetC, autumnOffsetC, winterOffsetC;
    public float nightDropC;
    public int   nightStartHour, nightEndHour;
}
