using System.Collections.Generic;

/// <summary>Pure rules for burials: dates, mourners, the funeral's time.</summary>
public static class BurialRules
{
    /// The year they were born: `age` whole years, the birthday counted from today.
    public static int BirthYear(float age, int birthDayOfYear, int todayDayOfYear, int year)
    {
        int y = year - (int)age;
        if (todayDayOfYear < birthDayOfYear) y--;   // this year's birthday still to come
        return y;
    }

    /// Partner, parents, children, (half-)siblings, grandparents, grandchildren.
    public static bool IsRelative(CharacterSheet dead, CharacterSheet other, System.Func<int, CharacterSheet> find)
    {
        if (other.id == dead.id) return false;
        if (FamilyRules.AreCloseKin(dead, other)) return true;
        if (dead.spouseId == other.id || other.spouseId == dead.id) return true;
        // grandparents: a parent of one of dead's parents; grandchildren: the reverse
        if (IsParentOfParent(other, dead, find) || IsParentOfParent(dead, other, find)) return true;
        return false;
    }

    static bool IsParentOfParent(CharacterSheet elder, CharacterSheet young, System.Func<int, CharacterSheet> find)
    {
        foreach (int pid in new[] { young.motherId, young.fatherId })
        {
            if (pid < 0) continue;
            var p = find(pid);
            if (p != null && (p.motherId == elder.id || p.fatherId == elder.id)) return true;
        }
        return false;
    }

    /// Relatives come, and friends: affection at least `friendAffection` either way.
    public static bool IsMourner(CharacterSheet dead, CharacterSheet other, float friendAffection,
                                 System.Func<int, CharacterSheet> find)
    {
        if (!other.isAlive || other.id == dead.id) return false;
        if (IsRelative(dead, other, find)) return true;
        return other.GetAffection(dead.id) >= friendAffection || dead.GetAffection(other.id) >= friendAffection;
    }

    /// The funeral's start: today at `hour` if at least `leadHours` away,
    /// otherwise tomorrow at `hour`. `now` and the result are game hours.
    public static long CeremonyStart(long now, int hourOfDay, int ceremonyHour, float leadHours)
    {
        long today = now - hourOfDay + ceremonyHour;
        return today - now >= leadHours ? today : today + GameCalendar.HoursPerDay;
    }
}
