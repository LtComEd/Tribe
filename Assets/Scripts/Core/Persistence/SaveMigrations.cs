using System;
using System.Collections.Generic;

/// <summary>
/// Upgrades a loaded SaveGame, step by step, to SaveGame.CurrentFormatVersion
/// before SaveGameMapper restores it (docs/SAVING.md, "Changing the format").
///
/// Every change to what is saved bumps CurrentFormatVersion and adds one
/// step here, from the old version to the new: it works on the save's data
/// classes only (fill a new field, convert a value, drop what is gone), so
/// the restore code only ever sees the current format. Steps are never
/// removed while their versions are still loadable; to stop supporting old
/// saves, raise OldestLoadable and delete the steps below it.
///
/// Format 3 is the baseline (20 Dec 2026): saves from before it don't load.
/// </summary>
public static class SaveMigrations
{
    /// The oldest format that can still be loaded.
    public const int OldestLoadable = 3;

    /// Step from version N to N + 1, keyed by N.
    static readonly Dictionary<int, Action<SaveGame>> Steps = new Dictionary<int, Action<SaveGame>>
    {
        { 3, Upgrade3To4 },
        { 4, Upgrade4To5 },
        { 5, Upgrade5To6 },
        { 6, Upgrade6To7 },
        { 7, Upgrade7To8 },
        { 8, Upgrade8To9 },
        { 9, Upgrade9To10 },
        { 10, Upgrade10To11 },
        { 11, Upgrade11To12 },
        { 12, Upgrade12To13 },
        { 13, Upgrade13To14 },
        { 14, Upgrade14To15 },
    };

    // 14 → 15: people have a career. What they worked before wasn't kept, so
    // they begin like new settlers: from 30 on at level 2 (600 hours), else at
    // 1. All foes so far are of level 1.
    static void Upgrade14To15(SaveGame save)
    {
        if (save.tribe != null)
        {
            foreach (var m in save.tribe.members ?? new CharacterSnapshot[0]) if (m.sheet != null) BeginCareer(m.sheet);
            foreach (var s in save.tribe.departed ?? new SheetSnapshot[0]) BeginCareer(s);
        }
        if (save.fights != null) foreach (var f in save.fights.foes) f.level = 1;
    }

    static void BeginCareer(SheetSnapshot s) { s.career = new Career { minutes = s.age >= 30f ? 600 * GameCalendar.MinutesPerHour : 0 }; }

    // 13 → 14: no emissary has come. Who was killed by foes before wasn't kept;
    // a foe in mid-fight may be daunted once more.
    static void Upgrade13To14(SaveGame save) { save.emissary = new EmissarySnapshot(); }

    // 12 → 13: hold-ups are noticed. None is known yet; the next days find them.
    static void Upgrade12To13(SaveGame save) { save.troubles = new Trouble[0]; }

    // 11 → 12: foes attack. Nobody has fought yet (experience 0 is right), and
    // the next attack isn't planned.
    static void Upgrade11To12(SaveGame save)
    {
        save.fights = new FightSnapshot();
        if (save.dungeon == null || save.dungeon.entrances == null) return;
        foreach (var e in save.dungeon.entrances) e.nextRaidHour = -1;
    }

    // 10 → 11: foes can be seen near the village: none has been yet. Health
    // heals in parts of a point: 0 is right, nothing to convert.
    static void Upgrade10To11(SaveGame save)
    {
        if (save.dungeon == null) return;
        save.dungeon.lurkers = new Lurker[0];
        save.dungeon.sightings = new FoeSighting[0];
    }

    // 9 → 10: dying land and the elder's book added: nothing withers yet, and
    // the elder has heard nothing yet.
    static void Upgrade9To10(SaveGame save)
    {
        if (save.dungeon != null) save.dungeon.blights = new Blight[0];
        save.elderBook = new ElderNote[0];
    }

    // 8 → 9: the dungeon's entrances are saved. Before, they were worked out
    // anew from seed, terrain and camp. Not placed: DungeonSystem does the same
    // on the next hour, so they stand where they stood.
    static void Upgrade8To9(SaveGame save) { save.dungeon = new DungeonSnapshot { placed = false }; }

    // 7 → 8: the event log is saved as structured entries. The old text
    // lines ("[date] text") become entries with that date and text, not
    // categorised (General) and about nothing in particular.
    static void Upgrade7To8(SaveGame save)
    {
        if (save.eventLog == null) return;
        var entries = new List<LogEntry>();
        foreach (var line in save.eventLog)
        {
            if (line == null) continue;
            var e = new LogEntry { category = LogCategory.General, text = line };
            int close = line.StartsWith("[") ? line.IndexOf("] ", StringComparison.Ordinal) : -1;
            if (close > 0) { e.date = line.Substring(1, close - 1); e.text = line.Substring(close + 2); }
            entries.Add(e);
        }
        save.log = entries.ToArray();
        save.eventLog = null;
    }

    // 6 → 7: BuildingSnapshot.frostBitten added. There was no frost before,
    // so no field was hit: false is right, nothing to convert.
    static void Upgrade6To7(SaveGame save) { }

    // 5 → 6: BuildingSnapshot.seedSown added. Older saves had sowing in one
    // trip, so no field has seed waiting: 0 is right, nothing to convert.
    static void Upgrade5To6(SaveGame save) { }

    // 4 → 5: a stump's quantity now counts the hours dug at it. Stumps were
    // saved with 0, which means "not dug yet": nothing to convert.
    static void Upgrade4To5(SaveGame save) { }

    // 3 → 4: BuildingSnapshot.assignedBuilderId was dropped (unused). The JSON
    // reader skips the field, so there is nothing to convert.
    static void Upgrade3To4(SaveGame save) { }

    /// Bring the save up to the current format; throws SaveFormatException if
    /// it is too old, too new, or a step is missing.
    public static void Upgrade(SaveGame save)
    {
        if (save.formatVersion > SaveGame.CurrentFormatVersion)
            throw new SaveFormatException("This save was made by a newer version of the game (format " + save.formatVersion + ").");
        if (save.formatVersion < OldestLoadable)
            throw new SaveFormatException("This save was made by an older version of the game (format " + save.formatVersion
                                          + ") and can no longer be loaded.");
        while (save.formatVersion < SaveGame.CurrentFormatVersion)
        {
            Action<SaveGame> step;
            if (!Steps.TryGetValue(save.formatVersion, out step))
                throw new SaveFormatException("No upgrade from save format " + save.formatVersion + ".");
            step(save);
            save.formatVersion++;
        }
    }

    /// For tests: is there a step from every loadable version to the current one?
    public static bool CoversAllVersions()
    {
        for (int v = OldestLoadable; v < SaveGame.CurrentFormatVersion; v++)
            if (!Steps.ContainsKey(v)) return false;
        return true;
    }
}
