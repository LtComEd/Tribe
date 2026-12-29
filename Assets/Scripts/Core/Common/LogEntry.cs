using System;

/// <summary>What a log entry is about (the HUD can filter by it). Saves store this as a number — append only.</summary>
public enum LogCategory
{
    General,    // not categorised (player messages from the UI, older saves)
    Life,       // births, deaths, partners, pregnancies, joining the tribe
    Work,       // gathering, hauling, jobs
    Building,   // sites, construction, demolition, roads
    Farming,    // sowing, ripening, harvests, frost
    Food,       // meals, spoiling, cooking
    Water,      // drinking, wells, carrying water
    Burial,     // graves, gravestones, funerals
    Planning,   // the settlement plan, zones, warnings about room
    Player,     // orders and tools the player used
    System,     // saving, loading, config
    Diagnostic, // the simulation monitor and other checks behind the scenes
    Strange     // signs of something out there (DungeonSystem)
    // Append only
}

/// <summary>How much an entry matters. Saves store this as a number — append only.</summary>
public enum LogLevel { Debug, Info, Warning, Error }

/// <summary>
/// One log entry, as data: when, what kind, about whom and where, plus the
/// text the HUD shows. The chronicle (GameEventLog) and the diagnostics log
/// (DiagnosticsLog) both keep these. Plain data, so it saves as it is.
/// </summary>
[Serializable]
public class LogEntry
{
    public long        hour;                // GameCalendar.TotalHours when written
    public int         minute;              // minute of that hour
    public string      date = "";           // the date as shown ("Day 3, April 900 AD | 08:15 [Spring]"); empty if no calendar
    public LogCategory category;
    public LogLevel    level = LogLevel.Info;
    public string      code = "";           // short machine-readable kind, e.g. "death", "task.stale-claim"
    public string      text = "";

    // What it is about (-1 / false when nothing)
    public int     creatureId = -1;
    public int     buildingId = -1;
    public int     taskId     = -1;
    public bool    hasTile;
    public GridPos tile;

    /// The line the HUD shows: "[date] text".
    public override string ToString()
    {
        return string.IsNullOrEmpty(date) ? text : "[" + date + "] " + text;
    }

    /// One line for a log file: time, level, category, code, ids, text.
    public string ToFileLine()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append('h').Append(hour).Append(':').Append(minute.ToString("00"));
        sb.Append(' ').Append(level.ToString().ToUpperInvariant());
        sb.Append(' ').Append(category);
        if (!string.IsNullOrEmpty(code)) sb.Append(' ').Append(code);
        if (creatureId >= 0) sb.Append(" creature=").Append(creatureId);
        if (buildingId >= 0) sb.Append(" building=").Append(buildingId);
        if (taskId >= 0)     sb.Append(" task=").Append(taskId);
        if (hasTile)         sb.Append(" tile=").Append(tile.x).Append(',').Append(tile.y);
        sb.Append(" | ");
        if (!string.IsNullOrEmpty(date)) sb.Append('[').Append(date).Append("] ");
        sb.Append(text);
        return sb.ToString();
    }
}

/// <summary>
/// What an entry is about, for GameEventLog.Write and DiagnosticsLog.Report:
/// `About.Creature(id).At(tile)`. A struct, so writing costs no allocation.
/// </summary>
public struct About
{
    public int     creatureId, buildingId, taskId;
    public bool    hasTile;
    public GridPos tile;

    public static readonly About Nothing = new About { creatureId = -1, buildingId = -1, taskId = -1 };

    public static About Creature(int id)  { var a = Nothing; a.creatureId = id; return a; }
    public static About Building(int id)  { var a = Nothing; a.buildingId = id; return a; }
    public static About Task(int id)      { var a = Nothing; a.taskId = id; return a; }
    public static About Tile(GridPos at)  { var a = Nothing; a.hasTile = true; a.tile = at; return a; }

    public About AndCreature(int id) { creatureId = id; return this; }
    public About AndBuilding(int id) { buildingId = id; return this; }
    public About AndTask(int id)     { taskId = id; return this; }
    public About At(GridPos at)      { hasTile = true; tile = at; return this; }

    internal void Into(LogEntry e)
    {
        e.creatureId = creatureId; e.buildingId = buildingId; e.taskId = taskId;
        e.hasTile = hasTile; e.tile = tile;
    }
}
