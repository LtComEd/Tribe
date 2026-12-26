/// <summary>A scent lingering on a tile, fading each hour.</summary>
public class ActiveScent
{
    public ScentType Type;
    public GridPos   Position;
    public float     Strength;
    public string    Description;

    public ActiveScent(ScentType type, GridPos position, float strength, string description)
    {
        Type        = type;
        Position    = position;
        Strength    = strength;
        Description = description;
    }
}
