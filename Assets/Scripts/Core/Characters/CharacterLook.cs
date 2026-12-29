/// <summary>The ages people are drawn at.</summary>
public enum LifeStage { SmallChild, Teenager, Adult, Old }

/// <summary>
/// Which picture a person has: from gender, age and id alone, so it needs no
/// saving. The variant stays the same for life (same hair, same colours), so
/// people can be recognised while they grow up and grow old.
/// </summary>
public static class CharacterLook
{
    public const int Variants = 4;

    public static LifeStage StageOf(AgeGroup group)
    {
        switch (group)
        {
            case AgeGroup.Child:      return LifeStage.SmallChild;
            case AgeGroup.Adolescent: return LifeStage.Teenager;
            case AgeGroup.Elder:      return LifeStage.Old;
            default:                  return LifeStage.Adult;
        }
    }

    /// Every four ids in a row of either parity show all four, and neighbours
    /// (often a couple) never share one.
    public static int VariantOf(int id)
    {
        int i = id < 0 ? -id : id;
        return (i / 2 + (i % 2) * 2) % Variants;
    }
}
