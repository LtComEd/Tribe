using System;

/// <summary>
/// Pure rules for perception and waking. All numbers come from config:
/// species.json "senses", individuals.json "waking", senses.json "scents".
///
/// Model: every stimulus becomes a felt intensity at the sleeper. The sleeper
/// wakes when it reaches a threshold that slides from lightSleepThreshold to
/// deepSleepThreshold with sleep depth. Depth grows with missing rest, so a
/// tired sleeper is hard to wake and sleep gets lighter towards morning.
/// </summary>
public static class WakeRules
{
    // ── Sleep depth ──────────────────────────────────────────────────────────

    /// 0 = barely asleep, 1 = dead to the world.
    public static float SleepDepth(CharacterSheet s, WakingConfig w)
    {
        float depth = (100f - s.Rest) / 100f * w.tirednessDepthWeight;
        if (s.IsExhausted) depth += w.exhaustedDepthBonus;
        return MathUtil.Clamp01(depth);
    }

    public static float WakeThreshold(float depth, WakingConfig w)
    {
        return MathUtil.Lerp(w.lightSleepThreshold, w.deepSleepThreshold, depth);
    }

    public static bool ShouldWake(CharacterSheet sleeper, float feltIntensity, WakingConfig w)
    {
        if (feltIntensity <= 0f) return false;
        return feltIntensity >= WakeThreshold(SleepDepth(sleeper, w), w);
    }

    // ── Perception ───────────────────────────────────────────────────────────

    /// Wisdom sharpens hearing and smell (AD&D-style perception).
    public static float Perception(CharacterSheet s)
    {
        var senses = s.Species.senses;
        return Math.Max(0.1f, 1f + s.WisMod * senses.perceptionPerWisMod);
    }

    /// Linear fade: full strength at the source, nothing at range.
    public static float Falloff(float distance, float range)
    {
        if (range <= 0f || distance >= range) return 0f;
        return 1f - distance / range;
    }

    public static float HeardIntensity(CharacterSheet listener, float loudness, float distance)
    {
        return loudness * Falloff(distance, listener.Species.senses.hearingRange) * Perception(listener);
    }

    /// Felt strength of a scent. Scents marked onlyWhenHungry are ignored by the well fed.
    public static float SmelledIntensity(CharacterSheet s, ScentConfig scent, float strength, float distance)
    {
        if (scent.onlyWhenHungry && s.Hunger >= s.Config.Individuals.thresholds.seekFood) return 0f;
        return strength * scent.wakeWeight * Falloff(distance, scent.radius)
             * s.Species.senses.smellSensitivity * Perception(s);
    }

    // ── Temperature ──────────────────────────────────────────────────────────

    public static bool IsComfortable(CharacterSheet s, float airC)
    {
        var senses = s.Species.senses;
        return airC >= senses.comfortMinC && airC <= senses.comfortMaxC;
    }

    /// How strongly cold or heat is felt by a sleeper (0 inside the comfort band).
    /// Someone below thermalWakeMinRest Rest is too tired to notice.
    public static float ThermalDiscomfort(CharacterSheet s, float airC, WakingConfig w)
    {
        if (s.Rest < w.thermalWakeMinRest) return 0f;
        var senses = s.Species.senses;
        if (airC < senses.comfortMinC) return (senses.comfortMinC - airC) * w.coldDiscomfortPerDegree;
        if (airC > senses.comfortMaxC) return (airC - senses.comfortMaxC) * w.heatDiscomfortPerDegree;
        return 0f;
    }
}
