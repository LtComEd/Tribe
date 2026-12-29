using System;
using System.Collections.Generic;
using System.Text;

/// <summary>speech.json: what people can say, and when.</summary>
[Serializable]
public class SpeechConfig
{
    public float linesPerHour = 0.2f;     // for the whole tribe, on average
    public int   talkFromAge = 3;
    public float replyChance = 0.6f;       // someone near answers, if there is an answer
    public int   hearingTiles = 3;         // "near" for a listener
    public int   rememberLines = 25;       // the last lines said, not said again
    public int   rumourPauseHours = 120;   // after someone brings up a rumour, nobody brings up the same one for so long
    public int   logSize = 500;            // lines kept in the talk log
    public SpeechLine[]     lines     = new SpeechLine[0];
    public SpeechFragment[] fragments = new SpeechFragment[0];
    public SpeechEvent[]    events    = new SpeechEvent[0];
    public SpeechWord[]     words     = new SpeechWord[0];
    public ElderConfig      elder     = new ElderConfig();
}

/// <summary>
/// One sentence. `when`: facts that must all hold ("hungry", "!child" = not).
/// `text` may hold {fragments} and {words}; a line whose word isn't known
/// now (no {partner}) isn't said. `replyTo`: an answer to lines of that topic.
/// </summary>
[Serializable]
public class SpeechLine
{
    public string   topic = "";
    public string   replyTo = "";
    public string[] when = new string[0];
    public float    weight = 1f;
    public string   text = "";
}

/// <summary>A set of interchangeable pieces; options may hold {fragments} and {words} too.</summary>
[Serializable]
public class SpeechFragment { public string name = ""; public string[] options = new string[0]; }

/// <summary>A chronicle entry with this code gives the fact `tag` for `hours` (and `tag`.own / `tag`.family by whom it is about).
/// Words: {tag.who}, {tag.building}, and for a sign of the foes {tag.what}: its text in dungeon.json. Several codes may share a tag.</summary>
[Serializable]
public class SpeechEvent { public string code = ""; public string tag = ""; public int hours = 24; }

/// <summary>How a thing is called in speech: "WildGame" → "game".</summary>
[Serializable]
public class SpeechWord { public string key = ""; public string word = ""; }

/// <summary>What holds for a speaker now: facts ("hungry", "winter") and words ("partner" → "Edda").</summary>
public class SpeechFacts
{
    public readonly HashSet<string> tags = new HashSet<string>();
    public readonly Dictionary<string, string> words = new Dictionary<string, string>();

    public SpeechFacts Tag(string tag)               { tags.Add(tag); return this; }
    public SpeechFacts Tag(string tag, bool holds)   { if (holds) tags.Add(tag); return this; }
    public SpeechFacts Word(string key, string word) { if (!string.IsNullOrEmpty(word)) words[key] = word; return this; }

    public bool Holds(string condition)
    {
        return condition.Length > 0 && condition[0] == '!' ? !tags.Contains(condition.Substring(1)) : tags.Contains(condition);
    }
}

/// <summary>
/// Picks and puts together sentences (pure: facts and randomness come in).
/// A line that asks for more facts is likelier than a general one, so what
/// matters to the speaker now is what they talk about.
/// </summary>
public class SpeechBook
{
    const int MaxDepth = 6;

    /// The words SpeechSystem may know about a speaker (besides those of events).
    public static readonly string[] SpeakerWords = { "partner", "childname", "listener", "goods", "site", "rumour", "direction",
        "trouble.goods", "trouble.building", "trouble.work", "trouble.job", "trouble.direction", "trouble.who" };

    readonly SpeechConfig _cfg;
    readonly Dictionary<string, string[]> _fragments = new Dictionary<string, string[]>();
    readonly Dictionary<string, string>   _words     = new Dictionary<string, string>();

    public SpeechBook(SpeechConfig cfg)
    {
        _cfg = cfg;
        foreach (var f in cfg.fragments ?? new SpeechFragment[0]) _fragments[f.name] = f.options ?? new string[0];
        foreach (var w in cfg.words ?? new SpeechWord[0]) _words[w.key] = w.word;
    }

    /// The spoken word for an enum name, or null.
    public string WordFor(string key) { string w; return _words.TryGetValue(key, out w) ? w : null; }

    /// The lines this speaker could say now (replyTo: answers to that topic only; null: no answers).
    public List<SpeechLine> Fitting(SpeechFacts facts, string replyTo = null)
    {
        var list = new List<SpeechLine>();
        foreach (var l in _cfg.lines)
        {
            if ((l.replyTo ?? "") != (replyTo ?? "")) continue;
            bool ok = true;
            foreach (var c in l.when) if (!facts.Holds(c)) { ok = false; break; }
            if (ok && CanFill(l.text, facts, 0)) list.Add(l);
        }
        return list;
    }

    public static float Weight(SpeechLine l) { return Math.Max(0f, l.weight) * (1f + l.when.Length); }

    /// One of the lines, by weight; null if there are none.
    public SpeechLine Pick(IList<SpeechLine> lines, IRandom rng)
    {
        float sum = 0f;
        foreach (var l in lines) sum += Weight(l);
        if (sum <= 0f) return null;
        float roll = rng.Value * sum;
        foreach (var l in lines) { roll -= Weight(l); if (roll < 0f) return l; }
        return lines[lines.Count - 1];
    }

    /// The finished sentence.
    public string Fill(string text, SpeechFacts facts, IRandom rng)
    {
        return Tidy(Expand(text, facts, rng, 0));
    }

    string Expand(string text, SpeechFacts facts, IRandom rng, int depth)
    {
        var sb = new StringBuilder();
        int i = 0;
        while (i < text.Length)
        {
            int open = text.IndexOf('{', i);
            int close = open < 0 ? -1 : text.IndexOf('}', open);
            if (close < 0) { sb.Append(text, i, text.Length - i); break; }
            sb.Append(text, i, open - i);
            string key = text.Substring(open + 1, close - open - 1), word;
            if (facts.words.TryGetValue(key, out word)) sb.Append(word);
            else if (depth < MaxDepth)
            {
                var fit = Options(key, facts, depth);
                if (fit.Count > 0) sb.Append(Expand(fit[rng.Range(0, fit.Count)], facts, rng, depth + 1));
            }
            i = close + 1;
        }
        return sb.ToString();
    }

    List<string> Options(string name, SpeechFacts facts, int depth)
    {
        var fit = new List<string>();
        string[] all;
        if (_fragments.TryGetValue(name, out all))
            foreach (var o in all) if (CanFill(o, facts, depth + 1)) fit.Add(o);
        return fit;
    }

    bool CanFill(string text, SpeechFacts facts, int depth)
    {
        if (depth > MaxDepth) return false;
        foreach (var key in Keys(text))
            if (!facts.words.ContainsKey(key) && Options(key, facts, depth).Count == 0) return false;
        return true;
    }

    /// The {names} in a text.
    public static List<string> Keys(string text)
    {
        var keys = new List<string>();
        int i = 0;
        while (true)
        {
            int open = text.IndexOf('{', i);
            int close = open < 0 ? -1 : text.IndexOf('}', open);
            if (close < 0) return keys;
            keys.Add(text.Substring(open + 1, close - open - 1));
            i = close + 1;
        }
    }

    // A capital at the start and after . ! ?, single spaces.
    static string Tidy(string s)
    {
        var sb = new StringBuilder();
        bool capital = true;
        foreach (char c in s.Trim())
        {
            if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] == ' ') continue;
            sb.Append(capital && char.IsLetter(c) ? char.ToUpperInvariant(c) : c);
            if (char.IsLetterOrDigit(c)) capital = false;
            else if (c == '.' || c == '!' || c == '?') capital = true;
        }
        return sb.ToString();
    }
}
