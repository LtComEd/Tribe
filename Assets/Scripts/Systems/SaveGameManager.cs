using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Saving and loading in Unity. Files live in
/// Application.persistentDataPath/&lt;folderName&gt; (see SaveFileStore).
///
/// Saving can happen at any moment: the simulation only changes inside ticks,
/// and this runs between them. Loading builds a new simulation from the file
/// and hands it to GameRoot.Replace, which tells every view to rebuild.
///
/// Keys (handled by GameBootstrap): F5 quick save, F9 quick load.
/// </summary>
public class SaveGameManager : MonoBehaviour
{
    public static SaveGameManager Instance { get; private set; }

    [Header("Slots")]
    public string quickSaveSlot = "quicksave";
    [Tooltip("Folder under Application.persistentDataPath")]
    public string folderName = "Saves";

    [Header("File format")]
    [Tooltip("Off + compress off = plain readable JSON (handy for debugging).")]
    public bool encrypt  = true;
    public bool compress = true;

    public string SaveDirectory { get { return Path.Combine(Application.persistentDataPath, folderName); } }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    SaveFileStore Store()
    {
        var options = new SaveCodecOptions { Encrypt = encrypt, Compress = compress };
        return new SaveFileStore(SaveDirectory, new UnityJsonSerializer(), options);
    }

    // ── Public API ───────────────────────────────────────────────────────────

    public bool QuickSave() { return Save(quickSaveSlot); }
    public bool QuickLoad() { return Load(quickSaveSlot); }

    public bool Save(string slot)
    {
        try
        {
            var summary = Store().SaveSimulation(GameRoot.Context, slot);
            Debug.Log("[Save] Saved '" + slot + "' to " + SaveDirectory);
            EventLog.Log("Game saved as '" + slot + "' (population " + summary.population + ").");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] Saving '" + slot + "' failed: " + e);
            EventLog.Log("Saving failed: " + e.Message);
            return false;
        }
    }

    public bool Load(string slot)
    {
        SimulationContext loaded;
        try
        {
            loaded = Store().LoadSimulation(slot, GameConfig.Current, new UnityLog());
        }
        catch (FileNotFoundException)
        {
            EventLog.Log("There is no saved game called '" + slot + "'.");
            return false;
        }
        catch (Exception e)
        {
            // SaveFormatException: damaged, edited or newer file. The current game keeps running.
            Debug.LogError("[Save] Loading '" + slot + "' failed: " + e);
            EventLog.Log("Loading failed: " + e.Message);
            return false;
        }

        if (loaded.Grid.Width != WorldMap.WIDTH || loaded.Grid.Height != WorldMap.HEIGHT)
            Debug.LogWarning("[Save] Saved world is " + loaded.Grid.Width + "x" + loaded.Grid.Height
                           + ", the renderer expects " + WorldMap.WIDTH + "x" + WorldMap.HEIGHT + ".");

        GameRoot.Replace(loaded);
        EventLog.Log("Game '" + slot + "' loaded.");
        return true;
    }

    public List<SaveSummary> ListSaves()  { return Store().List(); }
    public bool Exists(string slot)       { return Store().Exists(slot); }
    public void Delete(string slot)       { Store().Delete(slot); }
}
