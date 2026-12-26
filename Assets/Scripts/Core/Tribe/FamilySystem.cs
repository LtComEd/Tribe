using System;
using System.Collections.Generic;

/// <summary>
/// Relationships and reproduction over time, for a group of characters:
///   hourly — people close together grow fond; mutual fondness → partners
///   daily  — couples sleeping close together may conceive; mourning ends
///   on death — the partner is widowed and mourns before bonding again
/// Rules are in FamilyRules; this class just applies them to the group.
/// </summary>
public class FamilySystem
{
    public event Action<CharacterSheet, CharacterSheet> PartnershipFormed;
    public event Action<CharacterSheet, CharacterSheet> Conceived;   // mother, father

    private readonly ConfigDatabase _config;
    private readonly IRandom        _rng;
    private readonly GameEventLog   _events;
    private readonly IGameClock     _clock;

    public FamilySystem(ConfigDatabase config, IRandom rng, GameEventLog events, IGameClock clock)
    {
        _config = config;
        _rng    = rng;
        _events = events;
        _clock  = clock;
    }

    RelationshipsConfig Rel { get { return _config.Individuals.relationships; } }

    // ── Hourly: affection and partnering ─────────────────────────────────────

    public void OnHour(IList<Character> members)
    {
        var r   = Rel;
        long now = _clock.TotalHours;

        for (int i = 0; i < members.Count; i++)
        {
            var a = members[i];
            if (!a.IsAlive) continue;
            for (int j = i + 1; j < members.Count; j++)
            {
                var b = members[j];
                if (!b.IsAlive) continue;
                if (GridPos.Chebyshev(a.Body.TilePosition, b.Body.TilePosition) > r.socialRadius) continue;

                FamilyRules.AddAffection(a.Sheet, b.Id, FamilyRules.AffectionGainPerHour(a.Sheet, b.Sheet, r), r);
                FamilyRules.AddAffection(b.Sheet, a.Id, FamilyRules.AffectionGainPerHour(b.Sheet, a.Sheet, r), r);

                if (FamilyRules.CanPartner(a.Sheet, b.Sheet, r, now) && FamilyRules.AreMutuallyFond(a.Sheet, b.Sheet, r))
                    FormPartnership(a.Sheet, b.Sheet);
            }
        }
    }

    public void FormPartnership(CharacterSheet a, CharacterSheet b)
    {
        a.spouseId = b.id;
        b.spouseId = a.id;
        _events.Note(LogCategory.Life, "family.partners", About.Creature(a.id), a.FullName + " and " + b.FullName + " have become partners.");
        if (PartnershipFormed != null) PartnershipFormed(a, b);
    }

    // ── Daily: conception and mourning ───────────────────────────────────────

    public void OnDay(IList<Character> members)
    {
        long now = _clock.TotalHours;

        foreach (var c in members)
        {
            var s = c.Sheet;
            if (s.HasStatus(StatusEffect.Grieving) && now >= s.mourningUntilHour)
                s.RemoveStatus(StatusEffect.Grieving);
        }

        foreach (var motherChar in members)
        {
            var mother = motherChar.Sheet;
            if (mother.gender != Gender.Female || mother.spouseId < 0) continue;

            var fatherChar = Find(members, mother.spouseId);
            if (fatherChar == null) continue;
            if (GridPos.Chebyshev(motherChar.Body.TilePosition, fatherChar.Body.TilePosition) > Rel.conceptionMaxDistance) continue;

            float chance = FamilyRules.OverDays(FamilyRules.ConceptionChance(mother, fatherChar.Sheet, mother.Species.reproduction, now),
                                                _clock.DaysAdvancedToday);   // the chance is per calendar day
            if (chance <= 0f || _rng.NextDouble() >= chance) continue;

            FamilyRules.Conceive(mother, fatherChar.Sheet);
            _events.Note(LogCategory.Life, "family.expecting", About.Creature(mother.id), mother.FullName + " is expecting a child with " + fatherChar.Sheet.FullName + ".");
            if (Conceived != null) Conceived(mother, fatherChar.Sheet);
        }
    }

    // ── Death of a partner ───────────────────────────────────────────────────

    /// The surviving partner is widowed: grieves and won't bond again for a while.
    public void OnPartnerDied(CharacterSheet deceased, CharacterSheet survivor)
    {
        if (survivor == null || survivor.spouseId != deceased.id) return;
        survivor.spouseId          = -1;
        survivor.mourningUntilHour = _clock.TotalHours + GameCalendar.CalendarDaysToHours(Rel.mourningDays);
        survivor.AddStatus(StatusEffect.Grieving);
    }

    static Character Find(IList<Character> members, int id)
    {
        foreach (var c in members) if (c.Id == id && c.IsAlive) return c;
        return null;
    }
}
