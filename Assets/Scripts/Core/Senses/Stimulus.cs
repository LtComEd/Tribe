/// <summary>
/// One thing a creature perceives. Intensity is what the receiver FEELS
/// (after distance and perception), not what the source emitted.
/// </summary>
[System.Serializable]
public struct Stimulus
{
    public StimulusKind Kind;
    public GridPos      Position;
    public float        Intensity;
    public bool         Alarming;     // danger: wake with alarm and spread it
    public int          SourceId;     // character id of the cause, or -1
    public string       Description;  // for the event log: "the sound of chopping"

    public Stimulus(StimulusKind kind, GridPos position, float intensity, string description,
                    bool alarming = false, int sourceId = -1)
    {
        Kind        = kind;
        Position    = position;
        Intensity   = intensity;
        Description = description;
        Alarming    = alarming;
        SourceId    = sourceId;
    }

    public override string ToString()
    {
        return Kind + " '" + Description + "' x" + Intensity.ToString("F2") + (Alarming ? " (alarming)" : "");
    }
}
