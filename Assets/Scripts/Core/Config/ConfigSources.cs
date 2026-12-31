/// <summary>
/// Raw JSON text for every config file. Lets tests build a ConfigDatabase from
/// strings without touching Unity's Resources folder.
/// </summary>
public class ConfigSources
{
    public string species, individuals, tiles, items, skills, buildings, senses, speech, dungeon, classes;
}
