using System;

/// <summary>
/// What a foe does before it dares more: harm without a fight (dungeon.json
/// "signs"). Saves store this as a number — append only.
/// </summary>
public enum SignKind
{
    Theft,   // food gone from a store
    Noise,   // a sound at night, wakes sleepers
    Smell,   // a smell that lingers at night, wakes sleepers
    Chill,   // sudden cold round the sleepers
    Herds,   // game frightened away from the camp
    Trace,   // something left lying near a building
    Blight,  // trees and bushes wither in some area
    Watched, // someone alone out of doors feels eyes on them
    Sighting // it stands at the edge of the village, looks, and goes
    // Append only
}

/// <summary>
/// Food stolen from a store. Until someone comes to the store nobody knows:
/// the HUD goes on counting it (DungeonSystem.Unnoticed). Kept for a year
/// after that, for the limit on what may be stolen. Saved as it is.
/// </summary>
[Serializable]
public class StolenGoods
{
    public long  hour;           // when it was taken (GameCalendar.TotalHours)
    public int   buildingId;
    public int   resource;       // ResourceType
    public float amount;
    public float value;          // hunger it would have stilled (FoodSupply.ValuePerUnit)
    public bool  noticed;
    public string text;          // what the thief left behind, told by the finder
}

/// <summary>Something lying about, waiting to be found. Saved as it is.</summary>
[Serializable]
public class SignTrace
{
    public long    hour;
    public GridPos tile;
    public string  text;
}

/// <summary>Land where the trees and bushes are dying. Saved as it is.</summary>
[Serializable]
public class Blight
{
    public long    hour;          // when it began
    public GridPos tile;          // its middle
    public int     radius;
    public int     killed;        // plants dead so far
    public bool    noticed;
    public string  text;
}

/// <summary>
/// A foe standing about near the village (SignKind.Sighting). The player sees
/// it only once a villager has. Saved as it is.
/// </summary>
[Serializable]
public class Lurker
{
    public int     type;          // EntranceType: whose foe it is
    public GridPos tile;
    public long    since;         // minutes (hours * 60 + minute) when it came
    public long    seenAt = -1;   // and when someone saw it (-1: nobody yet)
    public bool    leaving;
    public int     steps;         // walked on its way back
    public string  text;          // what it looks like to whoever sees it
}

/// <summary>What someone saw: kept for the map and the elder's screen. Saved as it is.</summary>
[Serializable]
public class FoeSighting
{
    public long    hour;
    public string  date = "";
    public int     type;          // EntranceType
    public GridPos tile;
    public string  seer = "";
    public string  text = "";
}

/// <summary>An entrance in a save: where it is and what its foe is up to.</summary>
[Serializable]
public class EntranceSnapshot
{
    public int  type;            // EntranceType
    public int  x, y;
    public bool active;
    public int  signs;
    public long nextSignHour;
    public int  nextKind, lastKind;
    public long nextRaidHour;
}

/// <summary>DungeonSystem in a save.</summary>
[Serializable]
public class DungeonSnapshot
{
    public bool placed;          // false: worked out on the next hour (a save from before format 9)
    public EntranceSnapshot[] entrances = new EntranceSnapshot[0];
    public StolenGoods[] stolen = new StolenGoods[0];
    public SignTrace[]   traces = new SignTrace[0];
    public Blight[]      blights = new Blight[0];
    public Lurker[]      lurkers = new Lurker[0];
    public FoeSighting[] sightings = new FoeSighting[0];
}

/// <summary>dungeon.json "foes": when the signs come and how bad they get.</summary>
[Serializable]
public class FoesConfig
{
    public bool  enabled = true;
    public int   firstDay = 150;           // played days before the first foe stirs
    public float quietDaysFirst = 10f;     // about so many quiet days between signs at first
    public float quietDaysLast  = 5f;      // and once it has grown bold
    public int   growSigns = 12;           // signs until it is as bold as it gets
    public int   nightFrom = 22;           // hours for everything but frightened herds
    public int   nightTo   = 3;
    public int   shyTiles  = 5;            // a thief stays away from a store with someone awake this near
    public float maxStolenShare = 0.2f;    // of all food: never more than this gone within a year
    public float theftShareFirst = 0.03f;  // of all food, one theft
    public float theftShareLast  = 0.10f;
    public float strengthFirst = 0.5f;     // of noises, smells and cold (0-1 is what wakes people)
    public float strengthLast  = 0.9f;
    public int   chillTiles = 8;           // the cold reaches so far
    public int   herdTiles  = 45;          // herds this near the camp may be frightened
    public int   herdFleeTiles = 12;       // and run so far
    public int   seenTiles  = 25;          // someone awake this near sees them run
    public int   traceDays  = 5;           // then wind and rain have taken a trace
    public int   blightFrom = 12;          // tiles from the camp where trees and bushes may wither
    public int   blightTo   = 45;
    public int   blightRadiusFirst = 3;    // how large the dying area is
    public int   blightRadiusLast  = 6;
    public int   blightDays = 8;           // it goes on so long
    public float blightDailyDeath = 0.25f; // each day this share of its living plants dies
    public int   blightLeastPlants = 6;    // it only strikes where at least so many stand
    public int   blightSeenTiles = 4;      // someone awake this near its edge sees it
    public int   duskFrom = 17;            // hours for being watched and for sightings: dusk, people still up
    public int   duskTo   = 21;
    public int   aloneTiles = 6;           // watched: nobody else awake this near
    public int   sightingsAfter = 3;       // a foe shows itself only after so many other signs
    public int   lurkTilesFirst = 10;      // it stands this far from a building
    public int   lurkTilesLast  = 5;       // and this near once it is bold
    public int   sightTiles = 12;          // someone awake this near sees it
    public int   lurkMinutes = 240;        // unseen, it goes away after this
    public int   stareMinutes = 180;       // seen, it stays so long
    public int   shyOfPeople = 3;          // someone awake this near: it goes at once
    public int   retreatSteps = 15;        // tiles it is seen walking away
    public int   retreatStepMinutes = 4;
    public float safetyLoss = 10f;         // Safety it costs whoever notices a sign
}

/// <summary>One kind of sign a foe gives, and its words.</summary>
[Serializable]
public class SignConfig
{
    public string   kind = "";                 // SignKind
    public string[] texts = new string[0];     // its words, one picked each time
    public string[] goods = new string[0];     // Theft: what it takes, dearest first
    [NonSerialized] public SignKind       parsedKind;
    [NonSerialized] public ResourceType[] parsedGoods = new ResourceType[0];
}
