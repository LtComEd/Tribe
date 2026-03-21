using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-character danger memory. Records perceived threat intensity per tile position
/// from two sources:
///   - First-hand: the character visited or saw the tile themselves (full weight, 8h decay)
///   - Second-hand: learned from another character (half weight, 4h decay)
///
/// Used by the pathfinder to add personalised avoidance cost on top of tile intrinsic danger.
/// </summary>
public class CharacterDanger
{
    private const float FirstHandDecayHours  = 8f;
    private const float SecondHandDecayHours = 4f;

    // ── Entry ─────────────────────────────────────────────────────────────────

    private class Entry
    {
        public float Intensity;    // 0-1 strength at time of report
        public long  HourRecorded; // SimulationManager.TotalHours when written
        public float DecayHours;

        public float Current(long nowHour)
        {
            float elapsed = nowHour - HourRecorded;
            if (elapsed >= DecayHours) return 0f;
            return Intensity * (1f - elapsed / DecayHours);
        }

        public bool IsExpired(long nowHour) => Current(nowHour) < 0.01f;
    }

    private readonly Dictionary<Vector2Int, Entry> _memory = new();

    static long NowHour => SimulationManager.Instance?.TotalHours ?? 0L;

    // ── Read ──────────────────────────────────────────────────────────────────

    /// <summary>Returns this character's current perceived danger for the given tile (0–1).</summary>
    public float GetDanger(Vector2Int pos)
    {
        return _memory.TryGetValue(pos, out var e) ? e.Current(NowHour) : 0f;
    }

    /// <summary>
    /// Highest perceived danger within a Chebyshev square of given radius.
    /// Used by BrainController to decide whether to flee.
    /// </summary>
    public float MaxDangerNearby(Vector2Int center, int radius)
    {
        float max = 0f;
        long  now = NowHour;
        foreach (var kvp in _memory)
        {
            if (Mathf.Abs(kvp.Key.x - center.x) > radius ||
                Mathf.Abs(kvp.Key.y - center.y) > radius)
                continue;
            max = Mathf.Max(max, kvp.Value.Current(now));
        }
        return max;
    }

    // ── Write ─────────────────────────────────────────────────────────────────

    /// <summary>Record danger from direct experience (full weight).</summary>
    public void RecordFirstHand(Vector2Int pos, float intensity)
    {
        Write(pos, intensity, FirstHandDecayHours);
    }

    /// <summary>Accept a report from another character (half weight, faster decay).</summary>
    public void ReceiveSecondHand(Vector2Int pos, float intensity)
    {
        Write(pos, intensity * 0.5f, SecondHandDecayHours);
    }

    void Write(Vector2Int pos, float intensity, float decayHours)
    {
        if (intensity < 0.01f) return;
        long now = NowHour;
        // Only update if the new report is stronger than what we currently believe
        if (_memory.TryGetValue(pos, out var existing) &&
            existing.Current(now) >= intensity)
            return;

        _memory[pos] = new Entry
        {
            Intensity    = intensity,
            HourRecorded = now,
            DecayHours   = decayHours,
        };
    }

    // ── Observation ───────────────────────────────────────────────────────────

    /// <summary>
    /// Observe all tiles in a Chebyshev radius and record their intrinsic danger
    /// as first-hand knowledge. Call this whenever the character arrives at a new tile.
    /// </summary>
    public void ObserveArea(Vector2Int center, int radius, WorldMap map)
    {
        foreach (var tile in map.GetTilesInRadius(center, radius))
        {
            if (tile.DangerLevel > 0f)
                RecordFirstHand(tile.Position, tile.DangerLevel);
        }
    }

    // ── Sharing ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Copy all danger reports within shareRadius of shareCenter to another character
    /// as second-hand information. Call this when two characters are close enough to talk.
    /// </summary>
    public void ShareWith(CharacterDanger other, Vector2Int shareCenter, int shareRadius)
    {
        long now = NowHour;
        foreach (var kvp in _memory)
        {
            if (Mathf.Abs(kvp.Key.x - shareCenter.x) > shareRadius ||
                Mathf.Abs(kvp.Key.y - shareCenter.y) > shareRadius)
                continue;

            float current = kvp.Value.Current(now);
            if (current > 0.05f)
                other.ReceiveSecondHand(kvp.Key, current);
        }
    }

    // ── Maintenance ───────────────────────────────────────────────────────────

    /// <summary>Remove fully decayed entries. Subscribe to SimulationManager.OnHourTick.</summary>
    public void PruneExpired()
    {
        long now = NowHour;
        var toRemove = new List<Vector2Int>();
        foreach (var kvp in _memory)
            if (kvp.Value.IsExpired(now)) toRemove.Add(kvp.Key);
        foreach (var key in toRemove)
            _memory.Remove(key);
    }

    // ── Debug ─────────────────────────────────────────────────────────────────

    /// <summary>Number of active danger entries (for debug display).</summary>
    public int EntryCount => _memory.Count;
}
