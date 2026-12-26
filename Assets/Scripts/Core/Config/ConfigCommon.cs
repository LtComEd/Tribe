// Small value types shared by the config data classes.

using System;

/// <summary>Inclusive float range in JSON: { "min": 0.3, "max": 0.8 }.</summary>
[Serializable] public class FloatRange { public float min; public float max; }
/// <summary>Inclusive int range in JSON: { "min": 18, "max": 39 }.</summary>
[Serializable] public class IntRange   { public int   min; public int   max; }
