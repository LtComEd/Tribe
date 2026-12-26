using System;
using System.Collections.Generic;

/// <summary>
/// Delivers what creatures can hear, smell, feel and touch, and wakes sleepers.
///
///   EmitNoise  — instant; reaches sleepers within their hearing range now.
///   AddScent   — lingers on a tile and fades hourly; checked on add and each hour.
///   Shake      — a character physically wakes an adjacent sleeper.
///   OnHour     — fades scents; checks every sleeper for smell (not alarming
///                ones, which alarm once when left, and not one that already
///                woke them) and cold/heat.
///
/// Which creatures exist is supplied by a callback (today: the tribe), so
/// animals can be added later without changing this class.
/// </summary>
public class SensoryWorld
{
    /// Raised whenever a stimulus wakes a sleeper.
    public event Action<Character, Stimulus> SleeperWoken;

    public TemperatureModel Temperature { get; private set; }
    public IList<ActiveScent> Scents { get { return _scents.AsReadOnly(); } }

    private readonly ConfigDatabase _config;
    private readonly Func<IEnumerable<Character>> _creatures;
    private readonly List<ActiveScent> _scents = new List<ActiveScent>();

    public SensoryWorld(ConfigDatabase config, TemperatureModel temperature, Func<IEnumerable<Character>> creatures)
    {
        _config     = config;
        Temperature = temperature;
        _creatures  = creatures;
    }

    WakingConfig Waking { get { return _config.Individuals.waking; } }

    // ── Noise ────────────────────────────────────────────────────────────────

    /// Make a sound. Returns how many sleepers it woke.
    public int EmitNoise(GridPos at, float loudness, string description, int sourceId = -1, bool alarming = false)
    {
        if (loudness <= 0f) return 0;
        int woken = 0;
        foreach (var c in Sleepers())
        {
            if (c.Id == sourceId) continue;
            float felt = WakeRules.HeardIntensity(c.Sheet, loudness, GridPos.Distance(at, c.Body.TilePosition));
            if (Deliver(c, new Stimulus(StimulusKind.Noise, at, felt, description, alarming, sourceId))) woken++;
        }
        return woken;
    }

    // ── Smell ────────────────────────────────────────────────────────────────

    /// Leave a scent on a tile. Sleepers nearby get a sniff straight away.
    public ActiveScent AddScent(GridPos at, ScentType type, float strength, string description)
    {
        var scent = new ActiveScent(type, at, strength, description);
        _scents.Add(scent);
        foreach (var c in Sleepers()) SniffOne(c, scent);
        return scent;
    }

    /// Strongest scent this creature can feel right now, if any
    /// (`alarming`: false leaves out alarming ones such as blood).
    public bool TryGetStrongestSmell(Character c, out Stimulus strongest, bool alarming = true)
    {
        strongest = default(Stimulus);
        float best = 0f;
        foreach (var scent in _scents)
        {
            var cfg  = _config.GetScent(scent.Type);
            if (cfg.alarming && !alarming) continue;
            float felt = WakeRules.SmelledIntensity(c.Sheet, cfg, scent.Strength, GridPos.Distance(scent.Position, c.Body.TilePosition));
            if (felt <= best) continue;
            best = felt;
            strongest = new Stimulus(StimulusKind.Smell, scent.Position, felt, scent.Description, cfg.alarming);
        }
        return best > 0f;
    }

    void SniffOne(Character c, ActiveScent scent)
    {
        var cfg  = _config.GetScent(scent.Type);
        float felt = WakeRules.SmelledIntensity(c.Sheet, cfg, scent.Strength, GridPos.Distance(scent.Position, c.Body.TilePosition));
        Deliver(c, new Stimulus(StimulusKind.Smell, scent.Position, felt, scent.Description, cfg.alarming));
    }

    // ── Touch ────────────────────────────────────────────────────────────────

    /// The waker shakes a sleeper on the same or a neighbouring tile.
    /// Alarming=true passes the alarm on. Returns true if the sleeper woke.
    public bool Shake(CharacterSheet waker, GridPos wakerPos, Character sleeper, bool alarming = false)
    {
        if (waker == null || !waker.isAlive) return false;
        if (!IsAsleep(sleeper)) return false;
        if (GridPos.Chebyshev(wakerPos, sleeper.Body.TilePosition) > 1) return false;

        var stimulus = new Stimulus(StimulusKind.Touch, wakerPos, Waking.shakeStrength,
                                    waker.firstName + " shaking them", alarming, waker.id);
        return Deliver(sleeper, stimulus);
    }

    // ── Hourly: fade scents, check smell and temperature ─────────────────────

    public void OnHour()
    {
        for (int i = _scents.Count - 1; i >= 0; i--)
        {
            _scents[i].Strength -= _config.GetScent(_scents[i].Type).decayPerHour;
            if (_scents[i].Strength <= 0f) _scents.RemoveAt(i);
        }

        foreach (var c in Sleepers())
        {
            Stimulus smell;
            // An alarming smell (blood) alarms sleepers nearby once, when it is
            // left; lingering on, it doesn't raise the alarm again every hour.
            // Nor does any smell that already woke this sleeper (they got used to it).
            if (TryGetStrongestSmell(c, out smell, alarming: false) && !AlreadyWokenBy(c, smell) && Deliver(c, smell)) continue;
            CheckTemperature(c);
        }
    }

    static bool AlreadyWokenBy(Character c, Stimulus smell)
    {
        if (c.Brain == null) return false;
        var last = c.Brain.LastWakeCause;
        return last.Kind == StimulusKind.Smell && last.Position == smell.Position && last.Description == smell.Description;
    }

    public bool CheckTemperature(Character c)
    {
        var pos  = c.Body.TilePosition;
        float air = Temperature.AirTemperatureC(pos);
        float felt = WakeRules.ThermalDiscomfort(c.Sheet, air, Waking);
        if (felt <= 0f) return false;

        bool cold = air < c.Sheet.Species.senses.comfortMinC;
        var stimulus = new Stimulus(cold ? StimulusKind.Cold : StimulusKind.Heat, pos, felt,
                                    (cold ? "the cold" : "the heat") + " (" + air.ToString("F0") + "°C)");
        return Deliver(c, stimulus);
    }

    // ── Persistence ──────────────────────────────────────────────────────────

    public ScentSnapshot[] CaptureScents()
    {
        var list = new ScentSnapshot[_scents.Count];
        for (int i = 0; i < _scents.Count; i++)
        {
            var s = _scents[i];
            list[i] = new ScentSnapshot { type = (int)s.Type, x = s.Position.x, y = s.Position.y, strength = s.Strength, description = s.Description };
        }
        return list;
    }

    /// Replace all scents (loading a save). Does not wake anyone.
    public void RestoreScents(ScentSnapshot[] scents)
    {
        _scents.Clear();
        if (scents == null) return;
        foreach (var s in scents)
            _scents.Add(new ActiveScent((ScentType)s.type, new GridPos(s.x, s.y), s.strength, s.description));
    }

    // ── Delivery ─────────────────────────────────────────────────────────────

    /// Wake the creature if the stimulus is strong enough for its sleep depth.
    public bool Deliver(Character c, Stimulus stimulus)
    {
        if (!IsAsleep(c)) return false;
        if (!WakeRules.ShouldWake(c.Sheet, stimulus.Intensity, Waking)) return false;
        if (!c.Brain.WakeUp(stimulus)) return false;
        if (SleeperWoken != null) SleeperWoken(c, stimulus);
        return true;
    }

    public static bool IsAsleep(Character c)
    {
        return c != null && c.IsAlive && c.Brain != null && c.Brain.IsSleeping;
    }

    IEnumerable<Character> Sleepers()
    {
        // Copy first: waking someone can make them act (and shout) mid-loop.
        var list = new List<Character>();
        foreach (var c in _creatures()) if (IsAsleep(c)) list.Add(c);
        return list;
    }
}
