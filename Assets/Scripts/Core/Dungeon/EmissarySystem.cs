using System;
using System.Collections.Generic;

/// <summary>Why the foes send someone. Saved as a number — append only.</summary>
public enum EmissaryWhy { HalfKilled, TooStrong }

/// <summary>What the elder answers. Saved as a number — append only.</summary>
public enum EmissaryAnswer { None, Fight, Submit }

/// <summary>One who was killed by foes. Saved as it is.</summary>
[Serializable]
public class FoeVictim
{
    public long hour;
    public int  type;          // EntranceType of the foe
}

/// <summary>EmissarySystem in a save.</summary>
[Serializable]
public class EmissarySnapshot
{
    public FoeVictim[] victims = new FoeVictim[0];
    public bool  here;         // it stands before the elder; the game stands still
    public int   type;         // EntranceType of those who sent it
    public int   why;          // EmissaryWhy
    public int   answer;       // EmissaryAnswer
    public int   killed;       // people killed by foes, when it came
    public float foePower, villagePower;
}

/// <summary>
/// The end point of a lost war, for now (the user, 30 Dec 2026): when foes have
/// killed half the people, or are twice as strong as all defenders together,
/// they send an emissary, and the elder decides to fight or to be subdued.
///
/// From then on the game stands still (SimulationContext.Tick does nothing).
/// The answer is kept and told; what follows from it isn't built yet.
///
/// Strength counts only foes the village has seen and that still attack,
/// against everyone fit to fight, near or far (FightRules.Power).
/// </summary>
public class EmissarySystem
{
    readonly SimulationContext _ctx;
    readonly List<FoeVictim> _victims = new List<FoeVictim>();
    EmissarySnapshot _s = new EmissarySnapshot();

    public EmissarySystem(SimulationContext ctx)
    {
        _ctx = ctx;
        ctx.Fights.Killed += type => _victims.Add(new FoeVictim { hour = ctx.Calendar.TotalHours, type = type });
    }

    FightsConfig Cfg { get { return _ctx.Config.Dungeon.fights; } }

    /// It has come: nothing moves any more, before and after the answer.
    public bool           IsHere       { get { return _s.here; } }
    public EmissaryWhy    Why          { get { return (EmissaryWhy)_s.why; } }
    public EmissaryAnswer Answer       { get { return (EmissaryAnswer)_s.answer; } }
    public int            Killed       { get { return _s.killed; } }
    public float          FoePower     { get { return _s.foePower; } }
    public float          VillagePower { get { return _s.villagePower; } }
    /// What people call those who sent it.
    public string         Crowd        { get { return _ctx.Fights.AttackOf(_s.type).crowd; } }

    /// Every minute: is it time?
    public void Update()
    {
        if (_s.here || (_ctx.Fights.Foes.Count == 0 && _victims.Count == 0) || _ctx.Tribe.Population == 0) return;
        long since = _ctx.Calendar.TotalHours - (long)Cfg.emissaryKilledDays * GameCalendar.HoursPerDay;
        _victims.RemoveAll(v => v.hour < since);
        int type;
        float foes, village;
        Measure(out type, out foes, out village);
        if (_victims.Count > 0 && _victims.Count >= Cfg.emissaryKilledShare * (_ctx.Tribe.Population + _victims.Count))
            Send(_victims[_victims.Count - 1].type, EmissaryWhy.HalfKilled);
        else if (foes > 0f && foes >= Cfg.emissaryPower * village)
            Send(type, EmissaryWhy.TooStrong);
    }

    /// The strength of all foes that attack in sight, and of all who can fight for the village.
    public void Measure(out int type, out float foes, out float village)
    {
        type = 0; foes = 0f; village = 0f;
        var fit = new List<CharacterSheet>();
        int defence = 0;
        foreach (var c in _ctx.Tribe.Members)
            if (FightRules.IsFit(c.Sheet, Cfg)) { fit.Add(c.Sheet); defence += FightRules.Defence(c.Sheet, Cfg); }
        defence = fit.Count > 0 ? (int)Math.Round((float)defence / fit.Count) : 10;
        float most = 0f;
        foreach (var f in _ctx.Fights.Foes)
        {
            var raid = _ctx.Fights.RaidOf(f);
            if (!f.Stands || raid == null || !raid.seen) continue;
            float p = FightRules.Power(_ctx.Fights.AttackOf(f.type), f.hp, defence);
            foes += p;
            if (p > most) { most = p; type = f.type; }
        }
        if (foes <= 0f) return;
        foreach (var s in fit) village += FightRules.Power(s, _ctx.Fights.AttackOf(type), Cfg);
    }

    /// It comes now (also the developer menu).
    public void Send(int type, EmissaryWhy why)
    {
        int strongest;
        _s = new EmissarySnapshot { here = true, type = type, why = (int)why, killed = _victims.Count };
        Measure(out strongest, out _s.foePower, out _s.villagePower);
        Tell("raid.emissary", "One of the " + Crowd + " comes forward alone and asks for the elder.");
    }

    public void Reply(EmissaryAnswer answer)
    {
        if (!_s.here || Answer != EmissaryAnswer.None || answer == EmissaryAnswer.None) return;
        _s.answer = (int)answer;
        Tell("raid.answer", answer == EmissaryAnswer.Fight ? "The elder answers: we fight." : "The elder bows to them. The village is subdued.");
    }

    /// As if it had never come, and nobody had been killed (developer menu).
    public void Dismiss() { _s = new EmissarySnapshot(); _victims.Clear(); }

    void Tell(string code, string text) { _ctx.EventLog.Note(LogCategory.Strange, code, About.Nothing, text); }

    public EmissarySnapshot Capture() { _s.victims = _victims.ToArray(); return _s; }

    public void Restore(EmissarySnapshot s)
    {
        _s = s;
        _victims.Clear();
        _victims.AddRange(s.victims);
    }
}
