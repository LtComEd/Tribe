using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>
/// Save slots on disk. Each slot is two files in Directory:
///   &lt;slot&gt;.tsav       the game (see SaveCodec)
///   &lt;slot&gt;.meta.json  a small readable SaveSummary, for the load menu
///
/// Writes are crash-safe: the new file is written to a temp file first, the old
/// one is kept as .bak until the swap is done, and Load falls back to the .bak
/// if a crash left only that.
/// </summary>
public class SaveFileStore
{
    public const string Extension     = ".tsav";
    public const string MetaExtension = ".meta.json";

    public string           Directory { get; private set; }
    public SaveCodecOptions Options   { get; private set; }

    private readonly IJsonSerializer _json;

    public SaveFileStore(string directory, IJsonSerializer json, SaveCodecOptions options = null)
    {
        Directory = directory;
        _json     = json;
        Options   = options ?? new SaveCodecOptions();
    }

    /// Letters, digits, '-' and '_' only, 1–40 characters.
    public static bool IsValidSlotName(string slot)
    {
        if (string.IsNullOrEmpty(slot) || slot.Length > 40) return false;
        foreach (char ch in slot)
            if (!(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_')) return false;
        return true;
    }

    // ── Whole simulations ────────────────────────────────────────────────────

    public SaveSummary SaveSimulation(SimulationContext ctx, string slot)
    {
        var save = SaveGameMapper.Capture(ctx, slot, DateTime.UtcNow);
        Save(slot, save);
        return save.summary;
    }

    public SimulationContext LoadSimulation(string slot, ConfigDatabase config, ILog log = null)
    {
        return SaveGameMapper.Restore(Load(slot), config, log);
    }

    // ── Raw save games ───────────────────────────────────────────────────────

    public void Save(string slot, SaveGame save)
    {
        RequireValid(slot);
        System.IO.Directory.CreateDirectory(Directory);
        if (save.summary != null) save.summary.slot = slot;

        byte[] data = SaveCodec.Encode(_json.ToJson(save), Options);
        WriteAtomic(PathFor(slot), data);
        if (save.summary != null)
            WriteAtomic(MetaPathFor(slot), Encoding.UTF8.GetBytes(_json.ToJson(save.summary)));
    }

    public SaveGame Load(string slot)
    {
        RequireValid(slot);
        string path = PathFor(slot);
        if (!File.Exists(path) && File.Exists(path + ".bak")) path += ".bak";
        if (!File.Exists(path)) throw new FileNotFoundException("No save named '" + slot + "'.", path);

        string json = SaveCodec.Decode(File.ReadAllBytes(path), Options.Passphrase);
        SaveGame save;
        try { save = _json.FromJson<SaveGame>(json); }
        catch (Exception e) { throw new SaveFormatException("The save file could not be read.", e); }
        if (save == null) throw new SaveFormatException("The save file is empty.");
        return save;
    }

    public bool Exists(string slot) { return IsValidSlotName(slot) && File.Exists(PathFor(slot)); }

    public void Delete(string slot)
    {
        RequireValid(slot);
        foreach (var p in new[] { PathFor(slot), PathFor(slot) + ".bak", MetaPathFor(slot) })
            if (File.Exists(p)) File.Delete(p);
    }

    /// Summaries of all slots, newest first. Slots without a readable summary
    /// are listed with just their name.
    public List<SaveSummary> List()
    {
        var result = new List<SaveSummary>();
        if (!System.IO.Directory.Exists(Directory)) return result;

        foreach (var file in System.IO.Directory.GetFiles(Directory, "*" + Extension))
        {
            string slot = Path.GetFileNameWithoutExtension(file);
            SaveSummary summary = null;
            try
            {
                if (File.Exists(MetaPathFor(slot)))
                    summary = _json.FromJson<SaveSummary>(File.ReadAllText(MetaPathFor(slot)));
            }
            catch (Exception) { summary = null; }
            if (summary == null) summary = new SaveSummary { slot = slot, savedAtUtc = "" };
            summary.slot = slot;
            result.Add(summary);
        }
        result.Sort((a, b) => string.CompareOrdinal(b.savedAtUtc ?? "", a.savedAtUtc ?? ""));
        return result;
    }

    // ── Files ────────────────────────────────────────────────────────────────

    public string PathFor(string slot)     { return Path.Combine(Directory, slot + Extension); }
    public string MetaPathFor(string slot) { return Path.Combine(Directory, slot + MetaExtension); }

    static void RequireValid(string slot)
    {
        if (!IsValidSlotName(slot))
            throw new ArgumentException("Save names may only use letters, digits, '-' and '_' (max 40): '" + slot + "'.");
    }

    static void WriteAtomic(string path, byte[] data)
    {
        string tmp = path + ".tmp", bak = path + ".bak";
        File.WriteAllBytes(tmp, data);
        if (File.Exists(path))
        {
            if (File.Exists(bak)) File.Delete(bak);
            File.Move(path, bak);
        }
        File.Move(tmp, path);
        if (File.Exists(bak)) File.Delete(bak);
    }
}
