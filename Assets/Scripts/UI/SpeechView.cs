using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Shows what people say: a bubble over the speaker's head, a "Talk" panel
/// with the last lines, and Logs/talk.log with all of them. Also starts the
/// SpeechSystem for the running game and draws its dungeon entrances.
///
/// Creates itself when the game starts, so scenes need no change. It only
/// listens to the simulation; no game rules here.
/// </summary>
public class SpeechView : MonoBehaviour
{
    const float SecondsShown = 5f, ReplyDelay = 1.6f, BubbleWidth = 230f, HeadHeight = 0.62f;
    const int   MostBubbles = 4, PanelLines = 60;

    class Bubble { public Utterance said; public float from, until; }

    SimulationContext _ctx;
    SpeechSystem      _speech;
    StreamWriter      _file;
    readonly List<Bubble> _bubbles = new List<Bubble>();
    readonly DungeonEntranceViews _entrances = new DungeonEntranceViews();
    int      _entrancesShown;
    GUIStyle _panelStyle, _bubbleStyle, _titleStyle, _lineStyle, _buttonStyle;
    bool     _panelOpen;
    Vector2  _scroll;
    Rect     _panelRect;

    public static SpeechView Instance { get; private set; }

    public SpeechSystem Speech { get { return _speech; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Speech");
        DontDestroyOnLoad(go);
        go.AddComponent<SpeechView>();
    }

    void Awake()
    {
        Instance = this;
    }

    /// Is this screen point on the open Talk panel? Clicks there aren't clicks on the map.
    public bool WantsMouse(Vector2 screen)
    {
        return _panelRect.Contains(new Vector2(screen.x, Screen.height - screen.y));
    }

    void Update()
    {
        // A new or loaded game: start over once its settlers have a camp
        // (the world is generated after the context is made).
        var ctx = GameRoot.Context;
        if (!ReferenceEquals(ctx, _ctx)) { Stop(); _ctx = ctx; }
        if (_speech == null && ctx.Planner.CampCentre.HasValue)
        {
            _speech = new SpeechSystem(ctx, ctx.Config.Speech);
            _speech.Said += OnSaid;
        }
        // The game places its entrances in its first hour (DungeonSystem).
        if (_entrancesShown != ctx.Dungeon.Entrances.Count)
        {
            var world = FindFirstObjectByType<WorldRenderer>();
            _entrances.Show(ctx.Dungeon.Entrances, world != null ? world.objectSortingOrder : 5);
            _entrancesShown = ctx.Dungeon.Entrances.Count;
        }
        float now = Time.unscaledTime;
        _bubbles.RemoveAll(b => now > b.until);
    }

    void Stop()
    {
        if (_speech != null) { _speech.Said -= OnSaid; _speech.Detach(); _speech = null; }
        _bubbles.Clear();
        _entrances.Clear();
        _entrancesShown = 0;
        _panelRect = new Rect();
    }

    void OnDestroy()
    {
        Stop();
        if (_file != null) { _file.Dispose(); _file = null; }
    }

    void OnSaid(Utterance u)
    {
        WriteLine(u);
        _bubbles.RemoveAll(b => b.said.speakerId == u.speakerId);
        while (_bubbles.Count >= MostBubbles) _bubbles.RemoveAt(0);
        float from = Time.unscaledTime + (u.isReply ? ReplyDelay : 0f);
        _bubbles.Add(new Bubble { said = u, from = from, until = from + SecondsShown });
    }

    void WriteLine(Utterance u)
    {
        try
        {
            if (_file == null)
            {
                Directory.CreateDirectory(LogFiles.Folder);
                _file = new StreamWriter(Path.Combine(LogFiles.Folder, "talk.log"), false) { AutoFlush = true };
            }
            _file.WriteLine(u.ToString());
        }
        catch (Exception) { }   // the log is a convenience: never stop the game for it
    }

    void OnGUI()
    {
        if (_speech == null) return;
        GUI.depth = -1;   // over the HUD, like ZoneTool: the button stands in the top bar
        if (_bubbleStyle == null)
        {
            // The HUD's look (ART_STYLE §3): dark panels, warm bold 12 px titles.
            var dark = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            dark.SetPixels32(new Color32[] { new Color(0.05f, 0.05f, 0.08f, 0.85f) });
            dark.Apply();
            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = dark;
            _bubbleStyle = new GUIStyle(_panelStyle) { wordWrap = true, fontSize = 12, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(8, 8, 5, 5) };
            _bubbleStyle.normal.textColor = Color.white;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
            _titleStyle.normal.textColor = new Color(1f, 0.9f, 0.6f);
            _lineStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 12 };
            _lineStyle.normal.textColor = Color.white;
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 10 };
        }
        DrawBubbles();
        DrawPanel();
    }

    void DrawBubbles()
    {
        var cam = Camera.main;
        if (cam == null) return;
        float now = Time.unscaledTime;
        foreach (var b in _bubbles)
        {
            if (now < b.from) continue;
            var c = _ctx.Tribe.FindMember(b.said.speakerId);
            if (c == null) continue;
            var foot = IsoView.TileToWorld(c.Body.WorldX, c.Body.WorldY);
            var at = cam.WorldToScreenPoint(new Vector3(foot.x, foot.y + HeadHeight, 0f));
            if (at.x < 0f || at.y < 0f || at.x > Screen.width || at.y > Screen.height) continue;   // out of view: only in the log
            var text = new GUIContent(b.said.text);
            float w = Mathf.Min(BubbleWidth, _bubbleStyle.CalcSize(text).x + 4f);
            float h = _bubbleStyle.CalcHeight(text, w);
            GUI.Box(new Rect(at.x - w / 2f, Screen.height - at.y - h, w, h), text, _bubbleStyle);
        }
    }

    void DrawPanel()
    {
        // The button stands in the top bar, left of "Zones"; the panel just above
        // the event log, clear of the zone panel and the stock graph.
        if (GUI.Button(new Rect(Screen.width - 484f, 5f, 54f, 18f), _panelOpen ? "Close" : "Talk", _buttonStyle)) _panelOpen = !_panelOpen;
        if (!_panelOpen) { _panelRect = new Rect(); return; }
        float bottom = Screen.height - 154f, height = Mathf.Clamp(bottom - 36f, 60f, 260f);
        _panelRect = new Rect(212f, bottom - height, 360f, height);
        GUILayout.BeginArea(_panelRect, _panelStyle);
        GUILayout.Label("What people say", _titleStyle);
        _scroll = GUILayout.BeginScrollView(_scroll);
        var log = _speech.Log;
        for (int i = log.Count - 1; i >= 0 && i >= log.Count - PanelLines; i--) GUILayout.Label(log[i].ToString(), _lineStyle);   // newest on top
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
