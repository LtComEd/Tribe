using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The debug panel (F12): what the simulation monitor found behind the
/// scenes. "Open issues" lists what is going on now (and since when);
/// "Recent" the last reports, warnings and errors only unless "Info" is on.
/// Click a line to jump to its tile. The same reports are in
/// Logs/diagnostics.log (LogFiles) and, as warnings, in the Unity console.
/// OnScreenUI adds this component to its object.
/// </summary>
public class DiagnosticsPanel : MonoBehaviour
{
    public KeyCode toggleKey = KeyCode.F12;
    public bool    visible;
    public int     maxLines = 24;

    bool _showOpen = true, _showInfo;
    Vector2 _scroll;
    WorldRenderer _world;
    GUIStyle _box, _line, _title;

    void Start() { _world = FindFirstObjectByType<WorldRenderer>(); }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey)) visible = !visible;
    }

    void OnGUI()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        BuildStyles();

        if (!visible)
        {
            // A small badge while warnings or errors were reported.
            int w = ctx.Diagnostics.Warnings, e = ctx.Diagnostics.Errors;
            if (w + e == 0) return;
            var badge = new Rect(Screen.width - 170, 30, 160, 18);
            GUI.color = e > 0 ? new Color(1f, 0.5f, 0.5f) : new Color(1f, 0.85f, 0.4f);
            if (GUI.Button(badge, "Diagnostics: " + w + " W, " + e + " E (F12)", _line)) visible = true;
            GUI.color = Color.white;
            return;
        }

        float pw = Mathf.Min(720, Screen.width - 40), ph = Mathf.Min(420, Screen.height - 80);
        var r = new Rect(Screen.width - pw - 10, 30, pw, ph);
        GUI.Box(r, GUIContent.none, _box);
        GUI.Label(new Rect(r.x + 8, r.y + 4, 400, 18),
                  "DIAGNOSTICS  —  " + ctx.Diagnostics.Warnings + " warnings, " + ctx.Diagnostics.Errors + " errors", _title);
        if (GUI.Button(new Rect(r.xMax - 24, r.y + 4, 18, 18), "x")) visible = false;

        float bx = r.x + 8, by = r.y + 26;
        if (GUI.Toggle(new Rect(bx, by, 100, 18), _showOpen, " Open issues") && !_showOpen) _showOpen = true;
        if (GUI.Toggle(new Rect(bx + 110, by, 80, 18), !_showOpen, " Recent") && _showOpen) _showOpen = false;
        if (!_showOpen) _showInfo = GUI.Toggle(new Rect(bx + 200, by, 60, 18), _showInfo, " Info");
        if (GUI.Button(new Rect(r.xMax - 128, by, 120, 18), "Open log folder")) Application.OpenURL("file://" + LogFiles.Folder);

        var lines = _showOpen ? ctx.Monitor.OpenIssues() : Recent(ctx);
        var view = new Rect(r.x + 4, by + 24, r.width - 8, r.height - (by - r.y) - 28);
        var content = new Rect(0, 0, view.width - 20, Mathf.Max(view.height, lines.Count * 16));
        _scroll = GUI.BeginScrollView(view, _scroll, content);
        for (int i = 0; i < lines.Count; i++)
        {
            var e = lines[i];
            GUI.color = e.level == LogLevel.Error ? new Color(1f, 0.55f, 0.55f)
                      : e.level == LogLevel.Warning ? new Color(1f, 0.85f, 0.45f) : new Color(0.8f, 0.85f, 0.9f);
            string text = (_showOpen ? "since h" + e.hour + "  " : "h" + e.hour + ":" + e.minute.ToString("00") + "  ")
                          + e.code + "  " + e.text;
            if (GUI.Button(new Rect(0, i * 16, content.width, 16), text, _line) && e.hasTile && _world != null)
                _world.JumpToTile(e.tile.ToVector2Int());
        }
        GUI.color = Color.white;
        GUI.EndScrollView();
        if (lines.Count == 0)
            GUI.Label(new Rect(view.x + 4, view.y + 4, view.width, 16), _showOpen ? "Nothing strange going on." : "No reports yet.", _line);
    }

    List<LogEntry> Recent(SimulationContext ctx)
    {
        var all = ctx.Diagnostics.Entries;
        var list = new List<LogEntry>();
        for (int i = all.Count - 1; i >= 0 && list.Count < 200; i--)
            if (_showInfo || all[i].level >= LogLevel.Warning) list.Add(all[i]);
        return list;   // newest first
    }

    void BuildStyles()
    {
        if (_box != null) return;
        var bg = new Texture2D(1, 1);
        bg.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.08f, 0.92f));
        bg.Apply();
        _box   = new GUIStyle(GUI.skin.box) { normal = { background = bg } };
        _line  = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = false, clipping = TextClipping.Clip };
        _line.normal.textColor = Color.white;
        _line.hover.textColor  = new Color(0.6f, 0.9f, 1f);
        _title = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
        _title.normal.textColor = Color.white;
    }
}
