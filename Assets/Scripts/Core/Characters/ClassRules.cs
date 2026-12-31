using System;
using System.Collections.Generic;

/// <summary>Time someone has given to one class. Saved as it is.</summary>
[Serializable]
public class ClassTime
{
    public string id;          // ClassConfig.id
    public int    minutes;     // of experience
}

/// <summary>
/// What someone has become, and what they were before. Saved as it is.
/// Changed only through ClassRules.
/// </summary>
[Serializable]
public class Career
{
    public string classId = "";                      // empty: an allround settler
    public int    minutes;                           // experience in what they are now
    public ClassTime[] past = new ClassTime[0];      // former classes, latest last: the old self is kept
    public ClassTime[] practice = new ClassTime[0];  // work done for each class, whatever they are
}

/// <summary>
/// Levels and classes (the user, 31 Dec 2026). Levels 1 and 2 are allround
/// settlers; at level 3 someone gets the class they have worked most for. How
/// far it goes depends on its tier: civilians 5, soldiers 10, heroes 20.
///
/// Whoever changes keeps the old self: its class and level stay in
/// Career.past, and going back takes them up again.
///
/// For now this only counts and is shown on the character sheet: work speed
/// comes from the skills, and fights use battle experience (FightRules).
/// Pure, without random numbers.
/// </summary>
public static class ClassRules
{
    const int Hour = GameCalendar.MinutesPerHour;

    /// The class, or null for an allround settler.
    public static ClassConfig ClassOf(CharacterSheet s) { return s.Config.Classes.Find(s.Career.classId); }

    public static int Level(CharacterSheet s) { return Level(s.Config.Classes, ClassOf(s), s.Career.minutes); }

    /// The level of this much experience in a class (null: none yet).
    public static int Level(ClassesConfig cfg, ClassConfig of, int minutes)
    {
        int level = 0;
        while (level < cfg.levelHours.Length && minutes >= cfg.levelHours[level] * Hour) level++;
        return of == null ? MathUtil.Clamp(level, 1, cfg.classLevel - 1) : MathUtil.Clamp(level, Math.Min(cfg.classLevel, of.maxLevel), of.maxLevel);
    }

    /// The share of the way to the next level, 0 to 1. -1: there is none.
    public static float Progress(CharacterSheet s)
    {
        var cfg = s.Config.Classes;
        var of = ClassOf(s);
        int level = Level(s);
        if (of != null && level >= of.maxLevel || level >= cfg.levelHours.Length) return -1f;
        float from = cfg.levelHours[level - 1], to = cfg.levelHours[level];
        return to > from ? MathUtil.Clamp01((s.Career.minutes / (float)Hour - from) / (to - from)) : 1f;
    }

    /// The class most of the work so far counts for, or null.
    public static ClassConfig Leaning(CharacterSheet s)
    {
        ClassTime most = null;
        foreach (var p in s.Career.practice)
            if (s.Config.Classes.Find(p.id) != null && (most == null || p.minutes > most.minutes)) most = p;
        return most != null ? s.Config.Classes.Find(most.id) : null;
    }

    /// A new settler's start: the older ones have seen something of life.
    public static void Begin(CharacterSheet s)
    {
        var cfg = s.Config.Classes;
        if (s.IsAdult && s.age >= cfg.settledAge && cfg.levelHours.Length > 1) s.Career.minutes = (int)Math.Ceiling(cfg.levelHours[1] * Hour);
    }

    /// Minutes at work in this job (Idle: whatever needs doing).
    public static void Worked(CharacterSheet s, JobType job, int minutes)
    {
        if (!s.IsAdult || minutes <= 0) return;
        var cfg = s.Config.Classes;
        var of  = cfg.ForJob(job);
        if (of != null) Practise(s.Career, of.id, minutes);
        // Someone with a class only grows in it by its own work.
        if (string.IsNullOrEmpty(s.Career.classId) || of != null && of.id == s.Career.classId) Gain(s, minutes);
    }

    /// Came out of a fight with these points of battle experience.
    public static void Fought(CharacterSheet s, float points)
    {
        if (string.IsNullOrEmpty(s.Career.classId)) Gain(s, (int)Math.Round(points * s.Config.Classes.fightHours * Hour));
    }

    /// Becomes something else, and keeps the old self. A former class goes on
    /// where it was left; a new one starts at the first level of a class.
    /// Nothing in the game calls this yet, apart from a settler's first class.
    public static bool Become(CharacterSheet s, string classId)
    {
        var cfg = s.Config.Classes;
        var career = s.Career;
        if (cfg.Find(classId) == null || career.classId == classId) return false;

        var past = new List<ClassTime>(career.past);
        var before = past.Find(p => p.id == classId);
        if (before != null) past.Remove(before);
        if (!string.IsNullOrEmpty(career.classId)) past.Add(new ClassTime { id = career.classId, minutes = career.minutes });
        career.past    = past.ToArray();
        career.classId = classId;
        career.minutes = before != null ? before.minutes : FirstClassMinutes(cfg);
        return true;
    }

    static int FirstClassMinutes(ClassesConfig cfg)
    {
        return cfg.levelHours.Length >= cfg.classLevel ? (int)Math.Ceiling(cfg.levelHours[cfg.classLevel - 1] * Hour) : 0;
    }

    static void Gain(CharacterSheet s, int minutes)
    {
        s.Career.minutes += minutes;
        if (!string.IsNullOrEmpty(s.Career.classId) || s.Career.minutes < FirstClassMinutes(s.Config.Classes)) return;
        var of = Leaning(s);
        if (of == null) return;
        foreach (var p in s.Career.practice)     // whoever never had a trade stays a settler until they do
            if (p.id == of.id && p.minutes >= s.Config.Classes.practiceHours * Hour) { Become(s, of.id); return; }
    }

    static void Practise(Career c, string id, int minutes)
    {
        foreach (var p in c.practice) if (p.id == id) { p.minutes += minutes; return; }
        var more = new ClassTime[c.practice.Length + 1];
        c.practice.CopyTo(more, 0);
        more[c.practice.Length] = new ClassTime { id = id, minutes = minutes };
        c.practice = more;
    }

    public static Career Copy(Career c)
    {
        return new Career { classId = c.classId, minutes = c.minutes, past = Copy(c.past), practice = Copy(c.practice) };
    }

    static ClassTime[] Copy(ClassTime[] from)
    {
        return Array.ConvertAll(from ?? new ClassTime[0], t => new ClassTime { id = t.id, minutes = t.minutes });
    }
}
