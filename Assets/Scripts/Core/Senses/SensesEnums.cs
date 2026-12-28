/// <summary>What kind of thing disturbed a sleeper.</summary>
public enum StimulusKind
{
    Noise,      // instant sound: work, shouts, a baby crying
    Touch,      // someone shaking you awake
    Smell,      // a lingering scent: smoke, blood, food
    Cold,       // air below the species' comfort band
    Heat        // air above it
}

/// <summary>Scent types. Their behaviour is configured in senses.json. Saved as numbers: append only.</summary>
public enum ScentType { Smoke, Blood, Predator, Food, Rot, Strange }
