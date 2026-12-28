using UnityEngine;

/// <summary>
/// The elder's screen: what people say about things that matter, collected by
/// subject (ElderBook, speech.json "elder"): rumours, strange things, food,
/// the people. Opened with the "Elder" button in the top bar, which counts
/// what is new since it was last open. Time goes on while it is open.
///
/// Creates itself when the game starts, so scenes need no change. It only
/// shows; what is collected is decided in Core.
/// </summary>
public class ElderView : MonoBehaviour
{
    const float Width = 640f, Height = 460f, TabsWidth = 158f;

    SimulationContext _ctx;
    long     _seenHour = -1;      // everything heard up to this hour has been seen
    int      _subject;
    bool     _open;
    Rect     _rect, _buttonRect;
    Vector2  _scroll;
    GUIStyle _panelStyle, _titleStyle, _headStyle, _textStyle, _smallStyle, _buttonStyle, _tabStyle, _tabOnStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Elder");
        DontDestroyOnLoad(go);
        go.AddComponent<ElderView>();
    }

    /// Is the mouse on the open screen? Clicks and the wheel there aren't meant for the map.
    public static bool HasMouse { get; private set; }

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
        GUI.depth = -2;   // over the HUD and the speech bubbles
        BuildStyles();

        _buttonRect = new Rect(Screen.width - 552f, 5f, 64f, 18f);
        int fresh = _open ? 0 : Fresh(null);
        if (GUI.Button(_buttonRect, _open ? "Close" : fresh > 0 ? "Elder (" + fresh + ")" : "Elder", _buttonStyle)) Toggle();
        if (_open) Draw();
        HasMouse = _open && _rect.Contains(Event.current.mousePosition);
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

    void Draw()
    {
        float w = Mathf.Min(Width, Screen.width - 20f), h = Mathf.Min(Height, Screen.height - 50f);
        _rect = new Rect((Screen.width - w) / 2f, Mathf.Max(36f, (Screen.height - h) / 2f), w, h);
        GUI.Box(_rect, GUIContent.none, _panelStyle);
        GUI.Label(new Rect(_rect.x + 12f, _rect.y + 8f, w - 60f, 22f), "THE ELDER", _titleStyle);
        GUI.Label(new Rect(_rect.x + 12f, _rect.y + 28f, w - 24f, 18f), "What people tell you, and what they say when they think you don't hear.", _smallStyle);
        if (GUI.Button(new Rect(_rect.xMax - 26f, _rect.y + 8f, 18f, 18f), "x", _buttonStyle)) { Toggle(); return; }

        var subjects = _ctx.ElderBook.Subjects;
        if (subjects.Count == 0) return;
        _subject = Mathf.Clamp(_subject, 0, subjects.Count - 1);

        float top = _rect.y + 54f;
        for (int i = 0; i < subjects.Count; i++)
        {
            int fresh = Fresh(subjects[i]);
            string label = subjects[i].name + (fresh > 0 ? "  (" + fresh + " new)" : "");
            if (GUI.Button(new Rect(_rect.x + 12f, top + i * 30f, TabsWidth - 18f, 26f), label, i == _subject ? _tabOnStyle : _tabStyle))
            {
                _subject = i;
                _scroll = Vector2.zero;
            }
        }

        GUILayout.BeginArea(new Rect(_rect.x + TabsWidth, top, w - TabsWidth - 12f, _rect.yMax - top - 12f));
        _scroll = GUILayout.BeginScrollView(_scroll);
        var notes = _ctx.ElderBook.About(subjects[_subject]);
        if (notes.Count == 0) GUILayout.Label(subjects[_subject].empty, _smallStyle);
        foreach (var n in notes)
        {
            string head = n.speaker + "  ·  " + n.date;
            if (n.times > 1) head += "  ·  said " + n.times + " times";
            if (n.hour > _seenHour) head += "  ·  new";
            GUILayout.Label(head, _headStyle);
            GUILayout.Label("\"" + n.text + "\"", _textStyle);
            if (!string.IsNullOrEmpty(n.answer)) GUILayout.Label("     " + n.answer, _smallStyle);
            GUILayout.Space(8f);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // The HUD's look (ART_STYLE §3), a little darker: there is much to read.
    void BuildStyles()
    {
        if (_panelStyle != null) return;
        _panelStyle = new GUIStyle(GUI.skin.box);
        _panelStyle.normal.background = Fill(new Color(0.05f, 0.05f, 0.08f, 0.94f));
        _titleStyle = Text(14, new Color(1f, 0.9f, 0.6f), FontStyle.Bold);
        _headStyle  = Text(11, new Color(1f, 0.9f, 0.6f), FontStyle.Normal);
        _textStyle  = Text(13, Color.white, FontStyle.Normal);
        _smallStyle = Text(11, new Color(0.72f, 0.72f, 0.76f), FontStyle.Normal);
        _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 10 };
        _tabStyle    = new GUIStyle(GUI.skin.button) { fontSize = 11, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 4, 2, 2) };
        _tabOnStyle  = new GUIStyle(_tabStyle) { fontStyle = FontStyle.Bold };
        _tabOnStyle.normal.textColor = _tabOnStyle.hover.textColor = new Color(1f, 0.9f, 0.6f);
    }

    static GUIStyle Text(int size, Color colour, FontStyle style)
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = style, wordWrap = true };
        s.normal.textColor = colour;
        return s;
    }

    static Texture2D Fill(Color colour)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        t.SetPixels32(new Color32[] { colour });
        t.Apply();
        return t;
    }
}
