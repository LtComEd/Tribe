using System;
using System.Collections.Generic;

/// <summary>speech.json "elder": what the elder's screen collects.</summary>
[Serializable]
public class ElderConfig
{
    public int keepPerSubject = 40;       // the newest so many things said, for each subject
    public ElderSubject[] subjects = new ElderSubject[0];
}

/// <summary>One heading on the elder's screen and the topics of speech that belong to it.</summary>
[Serializable]
public class ElderSubject
{
    public string   name = "";
    public string   empty = "";           // shown while nobody has said anything about it
    public string[] topics = new string[0];
}

/// <summary>Something the elder heard. Saved as it is.</summary>
[Serializable]
public class ElderNote
{
    public string topic = "";
    public string speaker = "";           // who said it last
    public string text = "";
    public string answer = "";            // "Bran: Not so loud.", or empty
    public string date = "";
    public long   hour;
    public int    times = 1;              // how often the very same was said
}

/// <summary>
/// What the elder has heard about things that matter: rumours, strange signs,
/// food, the people (speech.json "elder"). SpeechSystem writes it, the
/// elder's screen shows it.
///
/// Saved with the game, but nothing in the simulation reads it, so what is
/// said still changes nothing. When it is to have effects one day, speech
/// must move into the game first (its own random numbers aren't saved).
/// </summary>
public class ElderBook
{
    readonly ElderConfig _cfg;
    readonly List<ElderNote> _notes = new List<ElderNote>();   // oldest first
    ElderNote _last;                                           // waits for its answer

    public ElderBook(ElderConfig cfg) { _cfg = cfg; }

    public IList<ElderSubject> Subjects { get { return _cfg.subjects; } }

    /// Something was said. Kept if its topic belongs to a subject; an answer goes with what it answers.
    public void Hear(Utterance u)
    {
        if (u.isReply)
        {
            if (_last != null) _last.answer = u.speaker + ": " + u.text;
            _last = null;
            return;
        }
        _last = null;
        var subject = SubjectOf(u.topic);
        if (subject == null) return;

        // The same words again: one note, moved to the front.
        var note = _notes.Find(n => n.topic == u.topic && n.text == u.text);
        if (note != null) { _notes.Remove(note); note.times++; note.answer = ""; }
        else note = new ElderNote { topic = u.topic, text = u.text };
        note.speaker = u.speaker; note.date = u.date; note.hour = u.hour;
        _notes.Add(note);
        _last = note;

        var mine = About(subject);
        if (mine.Count > Math.Max(1, _cfg.keepPerSubject)) _notes.Remove(mine[mine.Count - 1]);
    }

    /// What was said about this, newest first.
    public List<ElderNote> About(ElderSubject subject)
    {
        var list = new List<ElderNote>();
        for (int i = _notes.Count - 1; i >= 0; i--)
            if (Array.IndexOf(subject.topics, _notes[i].topic) >= 0) list.Add(_notes[i]);
        return list;
    }

    ElderSubject SubjectOf(string topic)
    {
        foreach (var s in _cfg.subjects) if (Array.IndexOf(s.topics, topic) >= 0) return s;
        return null;
    }

    public ElderNote[] Capture() { return _notes.ToArray(); }

    public void Restore(ElderNote[] notes)
    {
        _last = null;
        _notes.Clear();
        _notes.AddRange(notes);
    }
}
