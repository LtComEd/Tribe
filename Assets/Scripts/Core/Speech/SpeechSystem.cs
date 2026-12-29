using System;
using System.Collections.Generic;

/// <summary>One thing said aloud.</summary>
public class Utterance
{
    public int     speakerId;
    public string  speaker = "";
    public string  text = "";
    public string  topic = "";
    public long    hour;
    public string  date = "";
    public GridPos tile;
    public bool    isReply;     // shown a moment after the line it answers

    public override string ToString() { return "[" + date + "] " + speaker + ": \"" + text + "\""; }
}

/// <summary>
/// People talk: now and then someone awake says something about how they
/// feel, what they are doing, their family, what happened lately and the
/// rumours about the dungeon, and someone near may answer (speech.json).
///
/// It only watches. It reads the simulation, uses a random generator of its
/// own, and keeps its lines in its own log, which isn't saved: a game runs
/// exactly the same with or without it, like the SimulationMonitor. What
/// matters to the elder also goes into the ElderBook, which is saved but
/// which nothing in the game reads.
/// </summary>
public class SpeechSystem
{
    readonly SimulationContext _ctx;
    readonly SpeechConfig  _cfg;
    readonly SeededRandom  _rng;
    readonly List<Utterance>   _log = new List<Utterance>();
    readonly Queue<SpeechLine> _recent = new Queue<SpeechLine>();
    readonly Dictionary<string, long> _rumourToldAt = new Dictionary<string, long>();   // by the place it names

    public SpeechBook Book { get; private set; }

    /// The ways down on this map (empty before there is a camp).
    public IList<DungeonEntrance> Entrances { get { return _ctx.Dungeon.Entrances; } }

    public IList<Utterance> Log { get { return _log.AsReadOnly(); } }
    public event Action<Utterance> Said;

    public SpeechSystem(SimulationContext ctx, SpeechConfig cfg)
    {
        _ctx = ctx; _cfg = cfg;
        _rng = new SeededRandom(ctx.WorldSeed ^ 0x7A1C ^ (int)ctx.Calendar.TotalHours);
        Book = new SpeechBook(cfg);
        ctx.Calendar.OnHourTick += OnHour;
    }

    /// Stop listening (another game was loaded).
    public void Detach() { _ctx.Calendar.OnHourTick -= OnHour; }

    public void OnHour()
    {
        float expect = _cfg.linesPerHour;
        int n = (int)expect + (_rng.Value < expect - (int)expect ? 1 : 0);
        for (int i = 0; i < n; i++) SomeoneSpeaks();
    }

    /// Someone with something to say says it. Those with pressing matters are likelier to.
    public Utterance SomeoneSpeaks()
    {
        var who = new List<Character>();
        var what = new List<List<SpeechLine>>();
        var facts = new List<SpeechFacts>();
        var urge = new List<float>();
        float sum = 0f;
        foreach (var c in _ctx.Tribe.Members)
        {
            if (!CanTalk(c)) continue;
            var listener = ListenerOf(c);
            var f = FactsOf(c, listener);
            var fit = Book.Fitting(f).FindAll(l => !_recent.Contains(l));
            if (fit.Count == 0) continue;
            float most = 0f;
            foreach (var l in fit) most = Math.Max(most, SpeechBook.Weight(l));
            who.Add(c); what.Add(fit); facts.Add(f); urge.Add(most);
            sum += most;
        }
        if (who.Count == 0) return null;

        float roll = _rng.Value * sum;
        int k = 0;
        while (k < who.Count - 1 && (roll -= urge[k]) >= 0f) k++;
        var line = Book.Pick(what[k], _rng);
        if (line == null) return null;
        var said = Say(who[k], line, facts[k], false);

        // Someone near answers.
        var other = ListenerOf(who[k]);
        if (other != null && !string.IsNullOrEmpty(line.topic) && _rng.Value < _cfg.replyChance)
        {
            var f = FactsOf(other, who[k]);
            // What the speaker spoke of is known to the listener too.
            f.words.Remove("rumour"); f.words.Remove("direction");
            foreach (var w in facts[k].words)
                if (w.Key == "rumour" || w.Key == "direction" || w.Key.EndsWith(".who") || w.Key.EndsWith(".building") || w.Key.EndsWith(".what")) f.words[w.Key] = w.Value;
            var answer = Book.Pick(Book.Fitting(f, line.topic), _rng);
            if (answer != null) Say(other, answer, f, true);
        }
        // Only now, so that the listener could still answer.
        if (TellsRumour(line)) _rumourToldAt[facts[k].words["rumour"]] = _ctx.Calendar.TotalHours;
        return said;
    }

    Utterance Say(Character c, SpeechLine line, SpeechFacts facts, bool reply)
    {
        var u = new Utterance
        {
            speakerId = c.Id, speaker = c.Sheet.firstName, topic = line.topic, text = Book.Fill(line.text, facts, _rng),
            hour = _ctx.Calendar.TotalHours, date = _ctx.Calendar.GetDateString(), tile = c.Body.TilePosition, isReply = reply
        };
        _log.Add(u);
        if (_log.Count > Math.Max(1, _cfg.logSize)) _log.RemoveAt(0);
        if (!reply)
        {
            _recent.Enqueue(line);
            while (_recent.Count > Math.Max(0, _cfg.rememberLines)) _recent.Dequeue();
        }
        _ctx.ElderBook.Hear(u);
        if (Said != null) Said(u);
        return u;
    }

    // Does this line give away the rumour, whatever its topic is?
    static bool TellsRumour(SpeechLine line)
    {
        var keys = SpeechBook.Keys(line.text);
        return keys.Contains("rumour") || keys.Contains("direction");
    }

    // Told so lately that nobody brings it up again yet.
    bool IsStale(Rumour r)
    {
        long told;
        return _rumourToldAt.TryGetValue(r.place, out told) && _ctx.Calendar.TotalHours - told < _cfg.rumourPauseHours;
    }

    bool CanTalk(Character c)
    {
        return c.IsAlive && c.Brain != null && !c.Brain.IsSleeping && !c.Sheet.IsCarried && c.Sheet.age >= _cfg.talkFromAge;
    }

    /// The nearest person awake within hearing, or null.
    Character ListenerOf(Character c)
    {
        Character best = null;
        int bestD = int.MaxValue;
        foreach (var o in _ctx.Tribe.Members)
        {
            if (o == c || !CanTalk(o)) continue;
            int d = GridPos.Chebyshev(o.Body.TilePosition, c.Body.TilePosition);
            if (d <= _cfg.hearingTiles && d < bestD) { best = o; bestD = d; }
        }
        return best;
    }

    // ── What holds for a speaker ─────────────────────────────────────────────

    public SpeechFacts FactsOf(Character c, Character listener)
    {
        var s = c.Sheet;
        var f = new SpeechFacts();
        long now = _ctx.Calendar.TotalHours;

        // Who they are
        f.Tag("child", s.age < 8f).Tag("youth", s.age >= 8f && !s.IsAdult).Tag("adult", s.IsAdult)
         .Tag("elder", s.AgeGroup == AgeGroup.Elder)
         .Tag("cautious", s.Caution > 0.65f).Tag("curious", s.Curiosity > 0.65f).Tag("ambitious", s.Ambition > 0.65f)
         .Tag("kind", s.Empathy > 0.65f).Tag("gruff", s.Aggression > 0.65f)
         .Tag("fought", s.BattleExperience > 0f)
         .Tag("job." + s.currentJob.ToString().ToLowerInvariant());

        // Health and needs
        bool hungry = s.Hunger < 40f, tired = s.Rest < 30f, thirsty = s.Thirst > 40f, lonely = s.IsLonely;
        bool hurt = s.CurrentHP < s.MaxHP * 0.6f, afraid = s.IsInDanger;
        bool grieving = s.HasStatus(StatusEffect.Grieving) || s.mourningUntilHour > now;
        f.Tag("hungry", hungry).Tag("starving", s.IsStarving).Tag("tired", tired).Tag("exhausted", s.IsExhausted)
         .Tag("thirsty", thirsty).Tag("lonely", lonely).Tag("hurt", hurt).Tag("afraid", afraid)
         .Tag("grieving", grieving).Tag("pregnant", s.isPregnant);

        // Mood: what weighs on them
        int troubles = (hungry ? 1 : 0) + (tired ? 1 : 0) + (thirsty ? 1 : 0) + (lonely ? 1 : 0) + (hurt ? 1 : 0) + (afraid ? 2 : 0) + (grieving ? 2 : 0);
        f.Tag(troubles == 0 ? "cheerful" : troubles == 1 ? "content" : "gloomy");

        // Family
        var partner = s.spouseId >= 0 ? _ctx.Tribe.FindMember(s.spouseId) : null;
        f.Tag("partnered", partner != null).Tag("single", partner == null && s.IsAdult);
        if (partner != null) { f.Word("partner", partner.Sheet.firstName); f.Tag("partner.hurt", partner.Sheet.CurrentHP < partner.Sheet.MaxHP * 0.6f); }
        Character youngest = null;
        foreach (var o in _ctx.Tribe.Members)
            if (o.IsAlive && (o.Sheet.motherId == s.id || o.Sheet.fatherId == s.id) && (youngest == null || o.Sheet.age < youngest.Sheet.age)) youngest = o;
        if (youngest != null)
        {
            f.Tag("parent").Tag("newborn", youngest.Sheet.age < 1f).Tag("child.young", youngest.Sheet.age >= 1f && youngest.Sheet.age < 12f)
             .Tag("child.grown", youngest.Sheet.IsAdult).Word("childname", youngest.Sheet.firstName);
        }
        var mother = s.motherId >= 0 ? _ctx.Tribe.FindMember(s.motherId) : null;
        var father = s.fatherId >= 0 ? _ctx.Tribe.FindMember(s.fatherId) : null;
        f.Tag("mother", mother != null).Tag("father", father != null);

        // Plans: what they are at
        f.Tag("chatting", c.Brain.State == BrainState.Chatting).Tag("idle", c.Brain.State == BrainState.Idle)
         .Tag("onorder", c.Brain.State == BrainState.OnOrder);
        var step = c.Brain.CurrentTask;
        if (step != null)
        {
            f.Tag("doing." + step.kind.ToString().ToLowerInvariant());
            if (step.kind == TaskKind.Gather || step.kind == TaskKind.Collect) f.Word("goods", Book.WordFor(step.resource.ToString()));
            if (step.kind == TaskKind.Build && step.buildingId >= 0)
            {
                var b = _ctx.Grid.GetBuilding(step.buildingId);
                if (b != null) f.Word("site", Book.WordFor(b.buildingType.ToString()));
            }
        }

        // The time
        int h = _ctx.Calendar.Hour;
        f.Tag(_ctx.Calendar.CurrentSeason.ToString().ToLowerInvariant())
         .Tag("morning", h >= 5 && h < 10).Tag("evening", h >= 18 && h < 22).Tag("night", h >= 22 || h < 5);

        // Who hears it
        if (listener != null) f.Tag("listener").Word("listener", listener.Sheet.firstName);
        f.Tag("alone", listener == null);

        AddEvents(f, s, now);
        AddRumour(f, s);
        return f;
    }

    // What the chronicle says happened lately; the newest of each kind counts.
    void AddEvents(SpeechFacts f, CharacterSheet s, long now)
    {
        int longest = 0;
        foreach (var e in _cfg.events) longest = Math.Max(longest, e.hours);
        var log = _ctx.EventLog.Entries;
        for (int i = log.Count - 1; i >= 0 && now - log[i].hour <= longest; i--)
            foreach (var ev in _cfg.events)
            {
                var entry = log[i];
                if (entry.code != ev.code || now - entry.hour > ev.hours || f.tags.Contains(ev.tag)) continue;
                f.Tag(ev.tag);
                if (entry.creatureId >= 0)
                {
                    var about = _ctx.Tribe.FindAnyone(entry.creatureId);
                    if (entry.creatureId == s.id) f.Tag(ev.tag + ".own");
                    else if (about != null)
                    {
                        if (IsFamily(s, about)) f.Tag(ev.tag + ".family");
                        f.Word(ev.tag + ".who", about.firstName);
                    }
                }
                var b = entry.buildingId >= 0 ? _ctx.Grid.GetBuilding(entry.buildingId) : null;
                if (b != null) f.Word(ev.tag + ".building", Book.WordFor(b.buildingType.ToString()));
                if (entry.category == LogCategory.Strange) f.Word(ev.tag + ".what", SignText(entry.text));
            }
    }

    /// The words of the sign this chronicle entry tells of, as they stand in dungeon.json; null if none fits.
    string SignText(string entry)
    {
        foreach (var e in Entrances)
        {
            if (e.config.attack.crowd != "" && entry.Contains(e.config.attack.crowd)) return e.config.attack.crowd;
            foreach (var s in e.config.signs)
                foreach (var t in s.texts)
                    if (entry.Contains(t)) return t;
        }
        return null;
    }

    static bool IsFamily(CharacterSheet a, CharacterSheet b)
    {
        return a.spouseId == b.id || b.spouseId == a.id || a.motherId == b.id || a.fatherId == b.id || b.motherId == a.id || b.fatherId == a.id
            || (a.motherId >= 0 && a.motherId == b.motherId) || (a.fatherId >= 0 && a.fatherId == b.fatherId);
    }

    void AddRumour(SpeechFacts f, CharacterSheet s)
    {
        var camp = _ctx.Planner.CampCentre;
        if (Entrances.Count == 0 || !camp.HasValue) return;
        // Hours since the first of March of the first year: a new game starts at hour 0.
        var going = RumourMill.At(_ctx.Calendar.TotalHours, Entrances, camp.Value, _ctx.WorldSeed, _ctx.Config.Dungeon);
        going.RemoveAll(IsStale);
        if (going.Count == 0) return;
        var r = going[_rng.Range(0, going.Count)];
        // The careful and the wise doubt, the curious believe; each keeps their mind about each rumour.
        float faith = 0.5f + 0.4f * (s.Curiosity - s.Caution) - 0.03f * (s.Wisdom - 10);
        bool believes = GroundLook.Hash01(s.id, r.entrance.index, _ctx.WorldSeed ^ 0x4642) < faith;
        f.Tag("rumour").Tag(believes ? "believes" : "doubts").Word("rumour", r.place).Word("direction", r.direction);
    }
}
