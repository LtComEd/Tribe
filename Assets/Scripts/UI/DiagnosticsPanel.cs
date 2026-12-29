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
    GUIStyle _line;

    void Start() { _world = FindFirstObjectByType<WorldRenderer>(); }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey)) visible = !visible;
    }

    void OnGUI()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        Hud.Begin();
        if (_line == null)
        {
            _line = new GUIStyle(Hud.Bright);
            _line.hover.textColor = new Color(0.6f, 0.9f, 1f);
        }
        float row = Hud.Row(_line), button = Hud.S(18);

        if (!visible)
        {
            // A small badge while warnings or errors were reported, left of the open panels.
            int w = ctx.Diagnostics.Warnings, e = ctx.Diagnostics.Errors;
            if (w + e == 0) return;
            string label = "Diagnostics: " + w + " W, " + e + " E (F12)";
            float bw = Hud.Width(label, _line);
            var badge = new Rect(Hud.MiddleEnd - bw - 6, Hud.Top, bw, row);
            Hud.Cover("diagnostics", badge);
            GUI.color = e > 0 ? new Color(1f, 0.5f, 0.5f) : new Color(1f, 0.85f, 0.4f);
            if (GUI.Button(badge, label, _line)) visible = true;
            GUI.color = Color.white;
            return;
        }

        float pw = Mathf.Min(Hud.S(720), Screen.width - 40), ph = Mathf.Min(Hud.S(420), Screen.height - Hud.Top - 40);
        var r = new Rect(Screen.width - pw - 10, Hud.Top, pw, ph);
        Hud.Cover("diagnostics", r);
        GUI.depth = -1;   // over the HUD
        GUI.Box(r, GUIContent.none, Hud.Panel);
        float y = r.y + 6;
        if (GUI.Button(new Rect(r.xMax - button - 6, y, button, button), "x", Hud.Button)) visible = false;
        Hud.Line(r.x + 8, ref y, r.width - button - 24, "DIAGNOSTICS  —  " + ctx.Diagnostics.Warnings + " warnings, " + ctx.Diagnostics.Errors + " errors", Hud.Title);
        y = Mathf.Max(y, r.y + 6 + button) + 4;

        float bx = r.x + 8;
        if (GUI.Toggle(new Rect(bx, y, Hud.S(100), button), _showOpen, " Open issues", Hud.Toggle) && !_showOpen) _showOpen = true;
        if (GUI.Toggle(new Rect(bx + Hud.S(106), y, Hud.S(70), button), !_showOpen, " Recent", Hud.Toggle) && _showOpen) _showOpen = false;
        if (!_showOpen) _showInfo = GUI.Toggle(new Rect(bx + Hud.S(182), y, Hud.S(60), button), _showInfo, " Info", Hud.Toggle);
        float fw = Hud.Width("Open log folder", Hud.Button) + 6;
        if (GUI.Button(new Rect(r.xMax - fw - 8, y, fw, button), "Open log folder", Hud.Button)) Application.OpenURL("file://" + LogFiles.Folder);
        y += button + 6;

        var lines = _showOpen ? ctx.Monitor.OpenIssues() : Recent(ctx);
        var view = new Rect(r.x + 8, y, r.width - 14, r.yMax - 6 - y);
        float width = view.width - 20, height = 0f;
        var texts = new string[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            var e = lines[i];
            texts[i] = (_showOpen ? "since h" + e.hour + "  " : "h" + e.hour + ":" + e.minute.ToString("00") + "  ") + e.code + "  " + e.text;
            height += Hud.Height(texts[i], width, _line);
        }
        _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0, 0, width, height));
        float ly = 0f;
        for (int i = 0; i < lines.Count; i++)
        {
            var e = lines[i];
            GUI.color = e.level == LogLevel.Error ? new Color(1f, 0.55f, 0.55f)
                      : e.level == LogLevel.Warning ? new Color(1f, 0.85f, 0.45f) : new Color(0.8f, 0.85f, 0.9f);
            float h = Hud.Height(texts[i], width, _line);
            if (GUI.Button(new Rect(0, ly, width, h), texts[i], _line) && e.hasTile && _world != null)
                _world.JumpToTile(e.tile.ToVector2Int());
            ly += h;
        }
        GUI.color = Color.white;
        GUI.EndScrollView();
        if (lines.Count == 0)
            GUI.Label(new Rect(view.x, view.y, view.width, row), _showOpen ? "Nothing strange going on." : "No reports yet.", _line);
        Hud.KeepClicks(r);
    }

    List<LogEntry> Recent(SimulationContext ctx)
    {
        var all = ctx.Diagnostics.Entries;
        var list = new List<LogEntry>();
        for (int i = all.Count - 1; i >= 0 && list.Count < 200; i--)
            if (_showInfo || all[i].level >= LogLevel.Warning) list.Add(all[i]);
        return list;   // newest first
    }
}
