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
    const float SecondsShown = 5f, ReplyDelay = 1.6f, BubbleWidth = 230f * Hud.Scale, AboveHead = 0.06f;
    const int   MostBubbles = 4, PanelLines = 60;

    class Bubble { public Utterance said; public float from, until; }

    SimulationContext _ctx;
    SpeechSystem      _speech;
    StreamWriter      _file;
    readonly List<Bubble> _bubbles = new List<Bubble>();
    readonly DungeonEntranceViews _entrances = new DungeonEntranceViews();
    int      _entrancesShown;
    GUIStyle _bubbleStyle, _panelStyle, _lineStyle;
    bool     _panelOpen;
    Vector2  _scroll;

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
        Hud.Begin();
        GUI.depth = -1;   // over the HUD, like ZoneTool: the button stands in the top bar
        if (_bubbleStyle == null)
        {
            int side = (int)Hud.S(8), edge = (int)Hud.S(5);
            _bubbleStyle = Hud.Background(new Color(0.05f, 0.05f, 0.08f, 0.85f));
            _bubbleStyle.wordWrap  = true;
            _bubbleStyle.fontSize  = Hud.Title.fontSize;
            _bubbleStyle.alignment = TextAnchor.MiddleCenter;
            _bubbleStyle.padding   = new RectOffset(side, side, edge, edge);
            _bubbleStyle.normal.textColor = Color.white;
            _panelStyle = new GUIStyle(Hud.Panel) { padding = new RectOffset(side, side, edge, edge) };
            _lineStyle  = new GUIStyle(Hud.Bright) { margin = new RectOffset(0, 0, 0, edge) };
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
            var at = cam.WorldToScreenPoint(new Vector3(foot.x, foot.y + HeadOf(c) + AboveHead, 0f));
            if (at.x < 0f || at.y < 0f || at.x > Screen.width || at.y > Screen.height) continue;   // out of view: only in the log
            var text = new GUIContent(b.said.text);
            float w = Mathf.Min(BubbleWidth, _bubbleStyle.CalcSize(text).x + 4f);
            float h = _bubbleStyle.CalcHeight(text, w);
            float left = Mathf.Clamp(at.x - w / 2f, 0f, Screen.width - w);   // whole at the edge of the screen too
            GUI.Box(new Rect(left, Mathf.Max(Hud.Top, Screen.height - at.y - h), w, h), text, _bubbleStyle);
        }
    }

    /// How far a person's head is above their feet (a child's is lower).
    static float HeadOf(Character c)
    {
        var tribe = TribeManager.Instance;
        var view  = tribe != null ? tribe.FindController(c.Id) : null;
        return view != null && view.Visuals != null ? view.Visuals.Height : 0.7f;
    }

    void DrawPanel()
    {
        // The panel stands just above the event log, beside the zone panel and
        // below the stock graph if they are open.
        if (GUI.Button(Hud.BarRect(Hud.Bar.Talk), _panelOpen ? "Close" : "Talk", _panelOpen ? Hud.ButtonOn : Hud.Button)) _panelOpen = !_panelOpen;
        if (!_panelOpen) return;
        bool zones = ZoneTool.Instance != null && ZoneTool.Instance.PanelOpen;
        float x = Hud.MiddleX + (zones ? Hud.S(236) + Hud.Gap : 0f);
        float width  = Mathf.Max(Hud.S(160), Mathf.Min(Hud.S(360), Hud.MiddleEnd - x));
        float bottom = Hud.LogTop - Hud.Gap;
        float height = Mathf.Clamp(bottom - Mathf.Max(Hud.Top, Hud.BelowGraph), Hud.S(80), Hud.S(260));
        var rect = new Rect(x, bottom - height, width, height);
        Hud.Cover("talk", rect);
        GUILayout.BeginArea(rect, _panelStyle);
        GUILayout.Label("What people say", Hud.Title);
        _scroll = GUILayout.BeginScrollView(_scroll);
        var log = _speech.Log;
        for (int i = log.Count - 1; i >= 0 && i >= log.Count - PanelLines; i--) GUILayout.Label(log[i].ToString(), _lineStyle);   // newest on top
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
