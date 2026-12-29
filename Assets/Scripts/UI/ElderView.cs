using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The elder's screen: what people say about things that matter, collected by
/// subject (ElderBook, speech.json "elder"): rumours, strange things, food,
/// the people. Opened with the "Elder" button in the top bar, which counts
/// what is new since it was last open. Time goes on while it is open. Over
/// "Strange things" stand pictures of the foes people have seen, over "Food
/// and work" what the village can't get done now (TroubleWatch).
///
/// Creates itself when the game starts, so scenes need no change. It only
/// shows; what is collected is decided in Core.
/// </summary>
public class ElderView : MonoBehaviour
{
    const float Width = 640f, Height = 460f, TabsWidth = 158f;   // before Hud.Scale

    SimulationContext _ctx;
    long     _seenHour = -1;      // everything heard up to this hour has been seen
    int      _subject;
    bool     _open;
    Rect     _rect;
    Vector2  _scroll;
    GUIStyle _window, _head, _tabOn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Elder");
        DontDestroyOnLoad(go);
        go.AddComponent<ElderView>();
    }

    void OnGUI()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        if (!ReferenceEquals(ctx, _ctx))
        {
            // A new or loaded game: what it already holds counts as seen.
            _ctx = ctx;
            _seenHour = ctx.Calendar.TotalHours;
            _subject = 0;
            _scroll = Vector2.zero;
        }
        Hud.Begin();
        GUI.depth = -2;   // over the HUD and the speech bubbles
        if (_window == null)
        {
            // A little darker than the HUD: there is much to read.
            _window = Hud.Background(new Color(0.05f, 0.05f, 0.08f, 0.96f));
            _head   = new GUIStyle(Hud.Small);
            _head.normal.textColor = Hud.Warm;
            _tabOn  = new GUIStyle(Hud.ListItem) { fontStyle = FontStyle.Bold };
            _tabOn.normal.textColor = _tabOn.hover.textColor = Hud.Warm;
        }

        int fresh = _open ? 0 : Fresh(null);
        if (GUI.Button(Hud.BarRect(Hud.Bar.Elder), _open ? "Close" : fresh > 0 ? "Elder (" + Mathf.Min(fresh, 99) + ")" : "Elder", _open ? Hud.ButtonOn : Hud.Button)) Toggle();
        if (!_open) return;
        Draw();
        Hud.Cover("elder", _rect);
        Hud.KeepClicks(_rect);
    }

    void Toggle()
    {
        _open = !_open;
        _scroll = Vector2.zero;
        if (!_open) _seenHour = _ctx.Calendar.TotalHours;
    }

    /// How many things were heard since the screen was last closed (null: about any subject).
    int Fresh(ElderSubject subject)
    {
        int n = 0;
        foreach (var s in _ctx.ElderBook.Subjects)
            if (subject == null || s == subject)
                foreach (var note in _ctx.ElderBook.About(s)) if (note.hour > _seenHour) n++;
        return n;
    }

    /// Pictures of what people saw: each kind once, the latest first, with who saw it last.
    void DrawSeen(float x, ref float y, float width)
    {
        var all  = _ctx.Dungeon.Sightings;
        var seen = new List<int>();
        for (int i = all.Count - 1; i >= 0; i--) if (!seen.Contains(all[i].type)) seen.Add(all[i].type);
        if (seen.Count == 0) return;

        float w = Hud.S(FoePictures.Width), h = Hud.S(FoePictures.Height), gap = Hud.S(8f);
        int fit = Mathf.Max(1, (int)((width + gap) / (w * 2f + gap)));
        float cell = Mathf.Min(w * 2.6f, (width - gap * (fit - 1)) / fit), bottom = y;
        for (int k = 0; k < seen.Count && k < fit; k++)
        {
            int times = 0;
            FoeSighting last = null;
            foreach (var s in all) if (s.type == seen[k]) { times++; last = s; }
            float cx = x + k * (cell + gap), cy = y;
            GUI.DrawTexture(new Rect(cx, cy, w, h), FoePictures.Of((EntranceType)seen[k]));
            float tx = cx + w + 4f, tw = cell - w - 4f, ty = cy;
            Hud.Line(tx, ref ty, tw, times > 1 ? "Seen " + times + " times, last by " + last.seer : "Seen by " + last.seer, _head);
            Hud.Line(tx, ref ty, tw, last.text, Hud.Small);
            bottom = Mathf.Max(bottom, Mathf.Max(cy + h, ty));
        }
        y = bottom + gap;
    }

    /// What is held up now, the latest first; "Show" takes the camera there.
    void DrawStuck(float x, ref float y, float width)
    {
        var stuck = _ctx.Troubles.Known;
        if (stuck.Count == 0) return;
        const int Most = 4;
        float show = Hud.Width("Show", Hud.Button) + 10f, b = Hud.S(18f), gap = Hud.S(4f);
        Hud.Line(x, ref y, width, "What we can't get done now", _head);
        for (int i = 0; i < stuck.Count && i < Most; i++)
        {
            var t = stuck[i];
            long days = (_ctx.Calendar.TotalHours - t.since) / GameCalendar.HoursPerDay;
            string text = _ctx.Troubles.Describe(t) + (days > 0 ? "  (for " + days + (days == 1 ? " day)" : " days)") : "");
            float top = y, room = width - show - 2f * gap;
            Hud.Line(x, ref y, room, text, Hud.Bright);
            if (t.hasTile && GUI.Button(new Rect(x + width - show, top, show, b), "Show", Hud.Button))
            {
                var world = FindFirstObjectByType<WorldRenderer>();
                if (world != null) { world.StopFollowing(); world.JumpToTile(t.tile.ToVector2Int()); }
                Toggle();
                return;
            }
            y = Mathf.Max(y, top + b) + gap;
        }
        if (stuck.Count > Most) Hud.Line(x, ref y, width, "and " + (stuck.Count - Most) + " more", Hud.Small);
        y += Hud.S(8f);
    }

    void Draw()
    {
        float w = Mathf.Min(Hud.S(Width), Screen.width - 20f), h = Mathf.Min(Hud.S(Height), Screen.height - Hud.Top - 10f);
        _rect = new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Max(Hud.Top, Mathf.Round((Screen.height - h) / 2f)), w, h);
        GUI.Box(_rect, GUIContent.none, _window);
        float pad = Hud.S(8f), close = Hud.S(18f), x = _rect.x + pad, y = _rect.y + pad;
        if (GUI.Button(new Rect(_rect.xMax - pad - close, y, close, close), "x", Hud.Button)) { Toggle(); return; }
        Hud.Line(x, ref y, w - 3f * pad - close, "THE ELDER", Hud.Title);
        Hud.Line(x, ref y, w - 3f * pad - close, "What people tell you, and what they say when they think you don't hear.", Hud.Small);
        y += pad;

        var subjects = _ctx.ElderBook.Subjects;
        if (subjects.Count == 0) return;
        _subject = Mathf.Clamp(_subject, 0, subjects.Count - 1);

        float tabs = Hud.S(TabsWidth), tab = Hud.S(24f);
        for (int i = 0; i < subjects.Count; i++)
        {
            int fresh = Fresh(subjects[i]);
            string label = subjects[i].name + (fresh > 0 ? "  (" + fresh + " new)" : "");
            if (GUI.Button(new Rect(x, y + i * (tab + 4f), tabs, tab), label, i == _subject ? _tabOn : Hud.ListItem))
            {
                _subject = i;
                _scroll = Vector2.zero;
            }
        }

        float left = x + tabs + pad;
        if (System.Array.IndexOf(subjects[_subject].topics, "sighting") >= 0) DrawSeen(left, ref y, _rect.xMax - pad - left);
        if (System.Array.IndexOf(subjects[_subject].topics, "want") >= 0) DrawStuck(left, ref y, _rect.xMax - pad - left);
        if (!_open) return;      // "Show" closed it
        GUILayout.BeginArea(new Rect(left, y, _rect.xMax - pad - left, _rect.yMax - pad - y));
        _scroll = GUILayout.BeginScrollView(_scroll);
        var notes = _ctx.ElderBook.About(subjects[_subject]);
        if (notes.Count == 0) GUILayout.Label(subjects[_subject].empty, Hud.Small);
        foreach (var n in notes)
        {
            string head = n.speaker + "  ·  " + n.date;
            if (n.times > 1) head += "  ·  said " + n.times + " times";
            if (n.hour > _seenHour) head += "  ·  new";
            GUILayout.Label(head, _head);
            GUILayout.Label("\"" + n.text + "\"", Hud.Bright);
            if (!string.IsNullOrEmpty(n.answer)) GUILayout.Label("     " + n.answer, Hud.Small);
            GUILayout.Space(Hud.S(8f));
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
