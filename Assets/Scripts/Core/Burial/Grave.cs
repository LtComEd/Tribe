using System;
using System.Collections.Generic;

/// <summary>Where a grave is in its life: waiting for its dead, filled, marked.</summary>
public enum GraveState
{
    AwaitingBurial,   // the body lies where they died (or is being carried)
    Buried,           // in the ground; no gravestone yet
    Marked            // the gravestone stands
    // Append only
}

/// <summary>
/// One grave and the dead in it: plain data, saved as it is (SaveGame.graves).
/// Dates are day of year (0 = 1 January) and year.
/// </summary>
[Serializable]
public class Grave
{
    public int        deceasedId = -1;
    public string     name = "";
    public int        birthDay, birthYear, deathDay, deathYear;
    public GridPos    tile;                 // the grave
    public GridPos    bodyTile;             // where the body lies while not carried
    public int        carrierId = -1;       // who carries the body to the grave (-1 = nobody)
    public GraveState state;
    public float      dugHours;             // burial work done
    public bool       stonePlaced;          // the carpenter brought the stone
    public float      carvedHours;
    public long       ceremonyHour = -1;    // the funeral's start (game hour); -1 = not set yet
    public bool       mournersCalled;
    public bool       ceremonyHeld;
    public List<int>  mourners = new List<int>();   // who was there

    /// "Here lies …, born 14 May 868, died 3 March 902".
    public string Inscription
    {
        get
        {
            return name + ", born " + GameCalendar.DayOfYearName(birthDay) + " " + birthYear
                 + ", died " + GameCalendar.DayOfYearName(deathDay) + " " + deathYear;
        }
    }
}
