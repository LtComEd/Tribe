using System;

/// <summary>
/// One living character: sheet (stats), body (movement) and optional brain.
/// Receives game-time ticks from the Tribe and applies needs, healing,
/// pregnancy, aging and death. Raises events; never touches Unity.
/// </summary>
public class Character
{
    public CharacterSheet Sheet { get; private set; }
    public ICharacterBody Body  { get; private set; }
    public Brain          Brain { get; private set; }

    public int  Id      { get { return Sheet.id; } }
    public bool IsAlive { get { return Sheet.isAlive; } }

    public event Action            NeedsChanged;
    public event Action<Character> BirthDue;
    public event Action<Character, string> Died;

    private readonly GameEventLog _events;

    /// `rng` is unused since natural death moved to Tribe.OnDay (kept for callers).
    public Character(CharacterSheet sheet, ICharacterBody body, IRandom rng, GameEventLog events)
    {
        Sheet   = sheet;
        Body    = body;
        _events = events;
    }

    public void AttachBrain(Brain brain) { Brain = brain; }

    // ── Per-frame ─────────────────────────────────────────────────────────────

    /// One simulation tick: move, then let the brain act. deltaGameHours is
    /// the tick length (1/60 for one game minute).
    public void Update(float deltaGameHours)
    {
        if (!IsAlive) return;
        Body.Tick(deltaGameHours);
        if (Brain != null && !Sheet.IsCarried) Brain.Update();   // a carried child doesn't decide
    }

    // ── Game-time ticks ───────────────────────────────────────────────────────

    // What wore them down: thirst, hunger or tiredness (several may count).
    string CauseOfDeath()
    {
        var causes = new System.Collections.Generic.List<string>();
        if (Sheet.Thirst >= 100f) causes.Add("thirst");
        if (Sheet.Hunger <= 0f)   causes.Add("starvation");
        if (Sheet.Rest <= 0f)     causes.Add("exhaustion");
        return causes.Count > 0 ? string.Join(" and ", causes.ToArray()) : "weakness";
    }

    public void OnHour()
    {
        if (!IsAlive) return;

        bool asleep = Brain != null && Brain.IsSleeping;
        NeedsRules.ApplyHour(Sheet, Body.IsMoving, asleep, Sheet.Species, Sheet.Config.Individuals.thresholds);
        if (NeedsChanged != null) NeedsChanged();

        if (Sheet.CurrentHP <= 0) { Die(CauseOfDeath()); return; }
        if (Brain != null) Brain.OnHour();
    }

    /// A new played day; `calendarDays` is how far the date moved on (pregnancy counts calendar days).
    public void OnDay(int calendarDays = 1)
    {
        if (!IsAlive) return;
        LifecycleRules.ApplyDailyHealing(Sheet, Sheet.Species);
        if (LifecycleRules.AdvancePregnancy(Sheet, Sheet.Species, calendarDays) && BirthDue != null) BirthDue(this);
    }

    /// Their birthday (Tribe.OnDay, on CharacterSheet.birthDayOfYear): a year older.
    public void OnBirthday()
    {
        if (!IsAlive) return;
        LifecycleRules.ApplyBirthday(Sheet);
    }

    // ── Death ─────────────────────────────────────────────────────────────────

    public void Die(string cause)
    {
        if (!IsAlive) return;
        Sheet.isAlive = false;
        Body.StopMoving();
        if (Brain != null) Brain.OnDeath();
        _events.Note(LogCategory.Life, "life.death", About.Creature(Sheet.id).At(Body.TilePosition), Sheet.FullName + " has died (" + cause + ") at age " + (int)Sheet.age + ".");
        if (Died != null) Died(this, cause);
    }
}
