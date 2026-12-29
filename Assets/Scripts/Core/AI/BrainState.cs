/// <summary>What a brain is currently doing. Shown in the HUD.</summary>
public enum BrainState
{
    Idle,
    SeekingFood,
    Sleeping,
    Working,
    Building,
    RaisingAlarm,
    // Not used yet — reserved for planned behaviours (see docs/OPEN_POINTS.md)
    Socialising, Fleeing, Patrolling, Researching, Trading, Grieving,
    Housekeeping,   // stocking the home
    Hauling,        // carrying a harvest to a stockpile
    OnOrder,        // carrying out a player's order
    Caring,         // going to fetch a child
    Chatting,       // talking with someone
    Fighting,       // against foes (FightSystem)
    Unconscious     // struck down in a fight
    // Append only — saves store this as a number.
}
