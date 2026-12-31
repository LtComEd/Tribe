using UnityEngine;

/// <summary>
/// Access point for the active <see cref="ConfigDatabase"/>.
///
/// Loads Assets/Resources/Config/*.json on first use. Tests (or a mod loader)
/// can swap in their own database with <see cref="Use"/>.
///
/// Unity-side only. Core classes receive the ConfigDatabase they need through
/// their constructors (see GameRoot); they never read this.
/// </summary>
public static class GameConfig
{
    public const string ResourceFolder = "Config";

    private static ConfigDatabase _current;

    public static ConfigDatabase Current
    {
        get
        {
            if (_current == null) _current = LoadFromResources();
            return _current;
        }
    }

    /// Replace the active config (tests, hot-reload, mods).
    public static void Use(ConfigDatabase db) { _current = db; }

    /// Drop the cached config; the next access reloads from disk.
    public static void Reload() { _current = null; }

    public static ConfigDatabase LoadFromResources()
    {
        var src = new ConfigSources
        {
            species     = ReadText("species"),
            individuals = ReadText("individuals"),
            tiles       = ReadText("tiles"),
            items       = ReadText("items"),
            skills      = ReadText("skills"),
            buildings   = ReadText("buildings"),
            senses      = ReadText("senses"),
            speech      = ReadText("speech"),
            dungeon     = ReadText("dungeon"),
            classes     = ReadText("classes"),
        };

        var db = ConfigDatabase.FromJson(src, new UnityJsonSerializer());
        foreach (var p in db.Problems) Debug.LogWarning("[GameConfig] " + p);
        Debug.Log("[GameConfig] Loaded config (" + db.Problems.Count + " warnings).");
        return db;
    }

    static string ReadText(string name)
    {
        var asset = Resources.Load<TextAsset>(ResourceFolder + "/" + name);
        return asset != null ? asset.text : null;
    }
}
