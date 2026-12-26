using System;

/// <summary>
/// What a building's picture shows of its state: how full a stockpile is,
/// whether a home's fire smokes, whether the camp fire burns. View rules
/// only; they live in Core so they can be tested.
/// </summary>
/// <summary>What a field tile shows: bare soil, seeds, then three stages of growth.</summary>
public enum FieldStage { Bare, Seeded, Sprouts, Growing, Ripe }

public static class BuildingLook
{
    /// Share of the growing time a sown field shows seeds, then sprouts.
    public const float SeededUntil = 0.15f, SproutsUntil = 0.5f;

    /// What this tile of a field shows: bare until sown (and once its
    /// wheat is harvested); seeds, sprouts and green wheat by the share of
    /// growDays grown; ripe wheat while wheat stands on it.
    public static FieldStage FieldStageAt(BuildingData field, TileData tile, float growDays)
    {
        if (field == null) return FieldStage.Bare;
        switch (field.cropState)
        {
            case CropState.Growing:
                float share = growDays > 0f ? field.cropDays / growDays : 1f;
                if (share < SeededUntil)  return FieldStage.Seeded;
                if (share < SproutsUntil) return FieldStage.Sprouts;
                return FieldStage.Growing;
            case CropState.Ripe:
                if (tile != null)
                    foreach (var r in tile.resources)
                        if (r.resourceType == ResourceType.Wheat && r.quantity > 0f) return FieldStage.Ripe;
                return FieldStage.Bare;   // this tile is harvested
            default:
                return FieldStage.Bare;
        }
    }

    /// Stockpiles are drawn in 4 fill levels (1 almost empty … 4 full), and
    /// empty (0) as a bare yard.
    public const int FillLevels = 4;

    /// A pile with no capacity limit counts as full at this many units.
    public const float UnlimitedFullAt = 200f;

    /// 0 when empty, else 1 to 4 by the share of its capacity it holds
    /// (anything at all is at least 1; only a full quarter more is the next).
    public static int FillLevel(float stored, float capacity)
    {
        if (stored <= 0.001f) return 0;
        float full  = capacity > 0f ? capacity : UnlimitedFullAt;
        int   level = (int)Math.Ceiling(stored / full * FillLevels - 0.001f);
        return Math.Max(1, Math.Min(FillLevels, level));
    }

    /// Does smoke rise from the chimney? A finished building whose fire gave
    /// warmth this hour (HousingSystem sets heatingC).
    public static bool Smokes(BuildingData b)
    {
        return b != null && b.isConstructed && b.heatingC > 0.01f;
    }
}
