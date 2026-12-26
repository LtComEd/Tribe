using System;

/// <summary>
/// Pure rules for relationships and reproduction. Numbers come from
/// species.json "reproduction" and individuals.json "relationships".
/// </summary>
public static class FamilyRules
{
    // ── Kinship ──────────────────────────────────────────────────────────────

    /// Same person, parent and child, or (half-)siblings.
    public static bool AreCloseKin(CharacterSheet a, CharacterSheet b)
    {
        if (a.id == b.id) return true;
        if (a.motherId == b.id || a.fatherId == b.id) return true;   // b is a's parent
        if (b.motherId == a.id || b.fatherId == a.id) return true;   // a is b's parent
        if (a.motherId >= 0 && a.motherId == b.motherId) return true; // same mother
        if (a.fatherId >= 0 && a.fatherId == b.fatherId) return true; // same father
        return false;
    }

    // ── Partnering ───────────────────────────────────────────────────────────

    public static bool IsAvailableForPartner(CharacterSheet s, RelationshipsConfig r, long nowHour)
    {
        return s.isAlive
            && s.spouseId < 0
            && s.age >= r.minPartnerAge
            && nowHour >= s.mourningUntilHour;
    }

    /// Could these two become partners (ignoring how fond they are)?
    /// Partnerships here are the route to children, so they need a man and a woman.
    public static bool CanPartner(CharacterSheet a, CharacterSheet b, RelationshipsConfig r, long nowHour)
    {
        if (a.gender == b.gender) return false;
        if (!IsAvailableForPartner(a, r, nowHour) || !IsAvailableForPartner(b, r, nowHour)) return false;
        if (Math.Abs(a.age - b.age) > r.maxAgeGapYears) return false;
        return !AreCloseKin(a, b);
    }

    /// Both must feel at least the threshold towards each other.
    public static bool AreMutuallyFond(CharacterSheet a, CharacterSheet b, RelationshipsConfig r)
    {
        return a.GetAffection(b.id) >= r.partnerThreshold && b.GetAffection(a.id) >= r.partnerThreshold;
    }

    /// Affection `from` gains toward `to` for one hour nearby. Charm and looks help.
    public static float AffectionGainPerHour(CharacterSheet from, CharacterSheet to, RelationshipsConfig r)
    {
        float attraction = 1f + (to.ChaMod + to.ComMod) * r.attractionPerMod;
        return r.affectionPerHourNearby * Math.Max(0f, attraction);
    }

    public static void AddAffection(CharacterSheet from, int toId, float amount, RelationshipsConfig r)
    {
        from.Affections[toId] = MathUtil.Clamp(from.GetAffection(toId) + amount, r.minAffection, r.maxAffection);
    }

    // ── Fertility ────────────────────────────────────────────────────────────

    public static bool IsFertileAge(CharacterSheet s, ReproductionConfig rep)
    {
        var range = s.gender == Gender.Female ? rep.femaleFertileAge : rep.maleFertileAge;
        return s.age >= range.min && s.age <= range.max;
    }

    /// Alive, fertile age, not starving; a woman also not pregnant and past postpartum.
    public static bool CanConceive(CharacterSheet s, ReproductionConfig rep, long nowHour)
    {
        if (!s.isAlive || s.IsStarving || !IsFertileAge(s, rep)) return false;
        if (s.gender != Gender.Female) return true;
        if (s.isPregnant) return false;
        return s.lastBirthHour < 0 || nowHour - s.lastBirthHour >= GameCalendar.CalendarDaysToHours(rep.postpartumDays);
    }

    /// The chance of something with this daily chance happening at least once in `days` days.
    public static float OverDays(float chancePerDay, int days)
    {
        if (days <= 1 || chancePerDay <= 0f) return chancePerDay * System.Math.Max(0, days);
        return 1f - (float)System.Math.Pow(1f - MathUtil.Clamp01(chancePerDay), days);
    }

    /// Daily chance (0..1, per calendar day) for this couple. Zero if either cannot.
    public static float ConceptionChance(CharacterSheet mother, CharacterSheet father, ReproductionConfig rep, long nowHour)
    {
        if (mother.gender != Gender.Female || father.gender != Gender.Male) return 0f;
        if (!CanConceive(mother, rep, nowHour) || !CanConceive(father, rep, nowHour)) return 0f;
        float chance = rep.conceptionChancePerDay + (mother.ConMod + father.ConMod) * rep.conceptionChancePerConMod;
        return MathUtil.Clamp01(chance * AgeFactor(mother.age, rep));
    }

    /// 1 in a woman's main fertile years (femalePeakAge), offPeakFactor
    /// elsewhere in her fertile ages.
    public static float AgeFactor(float age, ReproductionConfig rep)
    {
        if (rep.femalePeakAge.max <= 0f) return 1f;   // not configured
        return age >= rep.femalePeakAge.min && age <= rep.femalePeakAge.max ? 1f : rep.offPeakFactor;
    }

    /// Children a woman who pairs at this age can expect over her fertile life
    /// (average parents, never starving, always sleeping near her partner),
    /// counting pregnancy and the postpartum pause. Used to tune
    /// conceptionChancePerDay.
    public static float ExpectedChildren(ReproductionConfig rep, float pairedAtAge)
    {
        int pregnant = (int)rep.pregnancyDays, pause = pregnant + (int)rep.postpartumDays;
        var busy = new float[Math.Max(1, pause)];   // chance she is this many days into a pregnancy and pause
        float free = 1f, births = 0f;
        int first = (int)(Math.Max(pairedAtAge, rep.femaleFertileAge.min) * 365f), last = (int)(rep.femaleFertileAge.max * 365f);
        for (int d = first; d <= last; d++)
        {
            float chance = MathUtil.Clamp01(rep.conceptionChancePerDay * AgeFactor(d / 365f, rep));
            float conceive = free * chance;
            if (pregnant >= 1 && pregnant <= busy.Length) births += busy[pregnant - 1];
            float done = busy[busy.Length - 1];
            Array.Copy(busy, 0, busy, 1, busy.Length - 1);
            busy[0] = conceive;
            free += done - conceive;
        }
        return births;
    }

    public static void Conceive(CharacterSheet mother, CharacterSheet father)
    {
        mother.isPregnant        = true;
        mother.pregnancyProgress = 0f;
        mother.pregnancyFatherId = father.id;
        mother.AddStatus(StatusEffect.Pregnant);
    }
}
