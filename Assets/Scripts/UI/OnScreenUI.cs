using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Immediate-mode HUD. No Canvas setup needed.
/// Left panel: tribe list with Jump buttons.
/// Right panel: selected character sheet.
/// Tile panel: left-click a tile without a character to see what is on it
/// (terrain, temperature, resources, building); left of the sheet if one is open.
/// Bottom: event log (the button by its title picks a category to show).
/// Top bar: date + speed controls.
/// </summary>
public class OnScreenUI : MonoBehaviour
{
    [Header("Settings")]
    public int  maxLogLines   = 14;

    [Header("Stock graph (Stocks button in the top bar)")]
    public bool  showStockGraph = false;
    public Color graphWoodColor = new Color(0.80f, 0.55f, 0.25f);
    public Color graphFoodColor = new Color(0.40f, 0.85f, 0.35f);
    public Color graphClayColor = new Color(0.55f, 0.70f, 1.00f);
    public Color graphBackColor = new Color(0f, 0f, 0f, 0.35f);
    private Texture2D _graphTex;
    private long      _graphDrawnHour = -1;
    const int GraphW = 344, GraphH = 120;   // pixels

    private SimulationManager _sim;
    private TribeManager      _tribeManager;
    private WorldRenderer     _worldRenderer;
    private CharacterController2D _selectedChar;

    // Styles
    private GUIStyle _panelStyle, _labelStyle, _titleStyle, _logStyle, _buttonStyle, _jumpStyle;
    private bool     _stylesBuilt;

    private readonly List<LogEntry> _logLines = new List<LogEntry>();
    private int _logFilter = -1;   // -1: all; else a LogCategory

    // Tile panel
    private bool    _hasTile;
    private GridPos _selectedTile;
    private readonly List<Rect> _panels = new List<Rect>();   // HUD areas drawn this pass; clicks there aren't tile clicks

    void Start()
    {
        // Unity objects are compared with != null on purpose: the null-conditional
        // operators skip Unity's destroyed-object check.
        _sim          = SimulationManager.Instance != null ? SimulationManager.Instance : FindFirstObjectByType<SimulationManager>();
        _tribeManager = TribeManager.Instance      != null ? TribeManager.Instance      : FindFirstObjectByType<TribeManager>();
        _worldRenderer = FindFirstObjectByType<WorldRenderer>();

        EventLog.OnNewLogEntry  += OnNewLogEntry;
        EventLog.CurrentChanged += ReloadLog;

        if (GetComponent<DiagnosticsPanel>() == null) gameObject.AddComponent<DiagnosticsPanel>();   // F12
    }

    void OnDestroy()
    {
        EventLog.OnNewLogEntry  -= OnNewLogEntry;
        EventLog.CurrentChanged -= ReloadLog;
    }

    // A game was loaded: show its log and forget the old selection.
    void ReloadLog()
    {
        _logLines.Clear();
        var history = EventLog.Entries;
        for (int i = Mathf.Max(0, history.Count - 500); i < history.Count; i++) _logLines.Add(history[i]);
        _selectedChar = null;
        _hasTile      = false;
    }

    void OnNewLogEntry(LogEntry entry)
    {
        _logLines.Add(entry);
        if (_logLines.Count > 500) _logLines.RemoveAt(0);
    }

    /// The character whose sheet is shown, or null.
    public CharacterController2D SelectedCharacter { get { return _selectedChar; } }

    public void SelectCharacter(CharacterController2D ctrl)
    {
        _selectedChar = (_selectedChar == ctrl) ? null : ctrl;
        // No camera movement on select — use >> Go to jump, or Follow button in sheet
        if (_selectedChar == null && _worldRenderer != null)
            _worldRenderer.StopFollowing();
    }

    /// Jump camera instantly to character and start following
    public void JumpAndFollow(CharacterController2D ctrl)
    {
        _selectedChar = ctrl;
        if (_worldRenderer != null && ctrl != null)
            _worldRenderer.FollowTransform(ctrl.transform, snapNow: true);
    }

    // ── OnGUI ─────────────────────────────────────────────────────────────────

    void OnGUI()
    {
        BuildStyles();
        float sw = Screen.width, sh = Screen.height;
        _panels.Clear();

        DrawTopBar(sw);
        DrawTribePanel(sh);
        DrawEventLog(sw, sh);

        if (_selectedChar != null && _selectedChar.Sheet != null)
            DrawCharacterSheet(sw, sh);
        if (_hasTile)
            DrawTilePanel(sw);
        if (showStockGraph)
            DrawStockGraph();
    }

    // ── Stock graph ───────────────────────────────────────────────────────────

    /// Wood, food and clay in store over the last weeks (StockHistory), plus now.
    void DrawStockGraph()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        float px = 212, py = 32, pw = GraphW + 12, ph = GraphH + 58;
        var rect = new Rect(px, py, pw, ph);
        _panels.Add(rect);
        GUI.Box(rect, GUIContent.none, _panelStyle);

        var samples = new List<StockSample>(ctx.Stocks.Samples);
        var now = ctx.Stocks.Measure();
        now.hour = ctx.Calendar.TotalHours;
        if (samples.Count == 0 || samples[samples.Count - 1].hour != now.hour) samples.Add(now);

        float max = 1f;
        foreach (var s in samples) max = Mathf.Max(max, Mathf.Max(s.wood, Mathf.Max(s.food, s.clay)));
        max = NiceCeiling(max);

        if (_graphTex == null || _graphDrawnHour != now.hour)
        {
            DrawGraphTexture(samples, max);
            _graphDrawnHour = now.hour;
        }

        float days = (now.hour - samples[0].hour) / 24f;
        GUI.Label(new Rect(px + 6, py + 4, pw - 12, 18), "STOCKS  (last " + Mathf.Max(1, Mathf.RoundToInt(days)) + " days)", _titleStyle);
        LegendItem(px + 6,   py + 22, graphWoodColor, "Wood " + Fmt(now.wood));
        LegendItem(px + 116, py + 22, graphFoodColor, "Food " + Fmt(now.food));
        LegendItem(px + 226, py + 22, graphClayColor, "Clay " + Fmt(now.clay));
        GUI.DrawTexture(new Rect(px + 6, py + 40, GraphW, GraphH), _graphTex);
        GUI.Label(new Rect(px + 8, py + 40, 80, 14), Fmt(max), _logStyle);
        GUI.Label(new Rect(px + 8, py + 40 + GraphH - 14, 40, 14), "0", _logStyle);
        GUI.Label(new Rect(px + pw - 40, py + 40 + GraphH, 34, 14), "now", _logStyle);
    }

    void LegendItem(float x, float y, Color c, string text)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.Box(new Rect(x, y + 4, 10, 8), GUIContent.none);
        GUI.color = old;
        GUI.Label(new Rect(x + 14, y, 96, 16), text, _logStyle);
    }

    // 1, 2 or 5 times a power of ten, at least v.
    static float NiceCeiling(float v)
    {
        float p = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(v)));
        foreach (var m in new[] { 1f, 2f, 5f, 10f }) if (m * p >= v) return m * p;
        return 10f * p;
    }

    void DrawGraphTexture(List<StockSample> samples, float max)
    {
        if (_graphTex == null)
            _graphTex = new Texture2D(GraphW, GraphH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[GraphW * GraphH];
        for (int i = 0; i < px.Length; i++) px[i] = graphBackColor;
        var grid = new Color(1f, 1f, 1f, 0.12f);
        for (int x = 0; x < GraphW; x++) { px[(GraphH / 2) * GraphW + x] = grid; px[x] = grid; }

        long first = samples[0].hour, last = samples[samples.Count - 1].hour;
        float span = Mathf.Max(1f, last - first);
        for (int series = 0; series < 3; series++)
        {
            Color c = series == 0 ? graphWoodColor : series == 1 ? graphFoodColor : graphClayColor;
            int prevX = -1, prevY = -1;
            foreach (var s in samples)
            {
                float v = series == 0 ? s.wood : series == 1 ? s.food : s.clay;
                int x = Mathf.RoundToInt((s.hour - first) / span * (GraphW - 1));
                int y = Mathf.Clamp(Mathf.RoundToInt(v / max * (GraphH - 1)), 0, GraphH - 1);
                if (prevX >= 0) Line(px, prevX, prevY, x, y, c);
                else Plot(px, x, y, c);
                prevX = x; prevY = y;
            }
        }
        _graphTex.SetPixels(px);
        _graphTex.Apply();
    }

    static void Plot(Color[] px, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= GraphW || y >= GraphH) return;
        px[y * GraphW + x] = c;
        if (y + 1 < GraphH) px[(y + 1) * GraphW + x] = c;   // two pixels thick
    }

    static void Line(Color[] px, int x0, int y0, int x1, int y1, Color c)
    {
        int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
        while (true)
        {
            Plot(px, x0, y0, c);
            if (x0 == x1 && y0 == y1) return;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    // ── Tile panel ────────────────────────────────────────────────────────────

    // Read the mouse here rather than in OnGUI: like PlayerOrders' right
    // click, this works with either input system and whatever else handles
    // GUI events.
    void Update()
    {
        Vector2 screen;
        bool leftClick;
#if ENABLE_LEGACY_INPUT_MANAGER
        screen    = Input.mousePosition;
        leftClick = Input.GetMouseButtonDown(0);
#else
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) return;
        screen    = mouse.position.ReadValue();
        leftClick = mouse.leftButton.wasPressedThisFrame;
#endif
        if (leftClick) HandleTileClick(screen);
    }

    /// A left click on the map that hits no HUD panel and no character selects
    /// that tile (clicking it again closes the panel).
    void HandleTileClick(Vector2 screen)
    {
        var guiPos = new Vector2(screen.x, Screen.height - screen.y);   // GUI rects count from the top
        foreach (var r in _panels) if (r.Contains(guiPos)) return;
        if (ZoneTool.Instance != null && ZoneTool.Instance.WantsMouse(screen)) return;   // drawing a zone or road
        if (SpeechView.Instance != null && SpeechView.Instance.WantsMouse(screen)) return;   // the Talk panel
        if (ElderView.HasMouse) return;

        var cam = _worldRenderer != null && _worldRenderer.mainCamera != null ? _worldRenderer.mainCamera : Camera.main;
        if (cam == null || GameRoot.Context == null) return;
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        if (CharacterAt(world.x, world.y)) return;   // the character's own click shows its sheet

        var tile = IsoMath.TileAt(world.x, world.y);
        if (GameRoot.Context.Grid.GetTile(tile) == null) return;
        if (_hasTile && _selectedTile == tile) _hasTile = false;
        else { _hasTile = true; _selectedTile = tile; }
    }

    // Is a living creature drawn under this world point? Each sprite is
    // CharacterVisuals.tileSize wide (half a tile by default) and stands on its feet.
    static bool CharacterAt(float x, float y)
    {
        var tribe = TribeManager.Instance;
        foreach (var c in GameRoot.Context.Tribe.Members)
        {
            if (!c.IsAlive) continue;
            var view = tribe != null ? tribe.FindController(c.Id) : null;
            var visuals = view != null ? view.Visuals : null;
            float half = visuals != null ? visuals.tileSize * 0.5f : 0.25f;
            var drawn = IsoView.TileToWorld(c.Body.WorldX, c.Body.WorldY);   // the feet
            drawn.y += visuals != null ? visuals.CentreHeight : 0.21f;        // the sprite's middle
            if (Mathf.Abs(drawn.x - x) <= half && Mathf.Abs(drawn.y - y) <= half) return true;
        }
        return false;
    }

    void DrawTilePanel(float sw)
    {
        var lines = TileInfo.Describe(GameRoot.Context, _selectedTile);
        if (lines.Count == 0) { _hasTile = false; return; }

        float cw = 212, cx = (_selectedChar != null ? sw - 436 : sw - 218), cy = 32;
        float ch = 12 + 18 + (lines.Count - 1) * 14;
        var rect = new Rect(cx, cy, cw, ch);
        _panels.Add(rect);
        GUI.Box(rect, GUIContent.none, _panelStyle);

        float y = cy + 6;
        GUI.Label(new Rect(cx + 6, y, cw - 30, 18), lines[0], _titleStyle); y += 18;
        for (int i = 1; i < lines.Count; i++)
        {
            GUI.Label(new Rect(cx + 6, y, cw - 12, 14), lines[i], _logStyle);
            y += 14;
        }
        if (GUI.Button(new Rect(cx + cw - 22, cy + 4, 18, 16), "x", _buttonStyle)) _hasTile = false;
    }

    // ── Top Bar ───────────────────────────────────────────────────────────────

    void DrawTopBar(float sw)
    {
        _panels.Add(new Rect(0, 0, sw, 28));
        GUI.Box(new Rect(0, 0, sw, 28), GUIContent.none, _panelStyle);
        string date = _sim != null ? _sim.GetDateString() : "Initialising...";
        GUI.Label(new Rect(8, 4, 500, 22), date, _titleStyle);
        if (GUI.Button(new Rect(sw - 360f, 5, 60, 18), showStockGraph ? "Hide" : "Stocks", _buttonStyle))
            showStockGraph = !showStockGraph;
        // Left of it stand "Zones" (ZoneTool) and "Talk" (SpeechView) and "Elder" (ElderView).

        if (_sim != null)
        {
            float bx = sw - 290f;
            string pauseLabel = _sim.isPaused ? "PAUSED" : "Running";
            GUI.Label(new Rect(bx, 5, 60, 18), pauseLabel, _labelStyle);
            bx += 62f;
            if (GUI.Button(new Rect(bx,      5, 26, 18), "||",  _buttonStyle)) _sim.SetPaused(!_sim.isPaused);
            if (GUI.Button(new Rect(bx + 30, 5, 28, 18), "x1",  _buttonStyle)) { _sim.SetPaused(false); _sim.SetTimeScale(1f);  }
            if (GUI.Button(new Rect(bx + 62, 5, 28, 18), "x3",  _buttonStyle)) { _sim.SetPaused(false); _sim.SetTimeScale(3f);  }
            if (GUI.Button(new Rect(bx + 94, 5, 32, 18), "x10", _buttonStyle)) { _sim.SetPaused(false); _sim.SetTimeScale(10f); }
            if (GUI.Button(new Rect(bx +130, 5, 32, 18), "x20", _buttonStyle)) { _sim.SetPaused(false); _sim.SetTimeScale(20f); }
        }
    }

    // ── Tribe Panel ───────────────────────────────────────────────────────────

    void DrawTribePanel(float sh)
    {
        float px = 6, py = 32, pw = 200, ph = sh - 175;
        _panels.Add(new Rect(px, py, pw, ph));
        GUI.Box(new Rect(px, py, pw, ph), GUIContent.none, _panelStyle);

        float y = py + 6;
        GUI.Label(new Rect(px+6, y, pw-12, 18), "TRIBE  [pop: " + (_tribeManager != null ? _tribeManager.Population : 0) + "]", _titleStyle);
        y += 20;

        // Resource summary
        if (_tribeManager != null)
        {
            GUI.Label(new Rect(px+6, y, pw-12, 14),
                "Wood:" + Fmt(_tribeManager.Goods.Amount(ResourceType.Wood)) +
                " Stone:" + Fmt(_tribeManager.Goods.Amount(ResourceType.Stone)), _logStyle);
            y += 14;
            GUI.Label(new Rect(px+6, y, pw-12, 14),
                "Berries:" + Fmt(_tribeManager.Goods.Amount(ResourceType.Berries)) +
                " Meat:" + Fmt(_tribeManager.Goods.Amount(ResourceType.RawMeat)), _logStyle);
            y += 16;

            // Character rows
            foreach (var c in _tribeManager.Characters)
            {
                if (c == null || c.Sheet == null || y > py + ph - 28) continue;
                var s   = c.Sheet;
                bool sel = _selectedChar == c;

                // Background highlight for selected
                if (sel)
                {
                    GUI.color = new Color(1f, 0.85f, 0.3f, 0.25f);
                    GUI.Box(new Rect(px+2, y-1, pw-4, 18), GUIContent.none);
                    GUI.color = Color.white;
                }

                // Colour: red=starving, blue=exhausted, yellow=selected, white=normal
                Color nameColor = sel             ? new Color(1f, 0.9f, 0.3f)
                                : s.IsStarving    ? new Color(1f, 0.3f, 0.3f)
                                : s.IsExhausted   ? new Color(0.5f, 0.6f, 1f)
                                : Color.white;

                string jobTag  = s.currentJob != JobType.Idle ? " [" + s.currentJob + "]" : "";
                string label   = s.firstName + " " + s.lastName[0] + ". " + (int)s.age + jobTag;

                // Name button — click to select
                var oldColor = GUI.contentColor;
                GUI.contentColor = nameColor;
                if (GUI.Button(new Rect(px+4, y, pw-50, 16), label, _logStyle))
                    SelectCharacter(c);
                GUI.contentColor = oldColor;

                // Jump button
                if (GUI.Button(new Rect(px + pw - 44, y, 38, 16), ">> Go", _jumpStyle))
                {
                    JumpAndFollow(c);
                }

                y += 17;
            }
        }

        // Follow status indicator at bottom of panel
        if (_worldRenderer != null && _worldRenderer.followTarget)
        {
            GUI.color = new Color(1f, 0.9f, 0.3f, 0.9f);
            GUI.Label(new Rect(px+6, py+ph-20, pw-12, 16), "Following — click map to release", _logStyle);
            GUI.color = Color.white;
        }
    }

    static string Fmt(float v) { return ((int)v).ToString(); }

    static string WorkLine(CharacterSheet s, BrainController brain)
    {
        string line = "Tool: " + s.tool;
        if (s.currentJob != JobType.Idle)
            line += "  Worked " + brain.JobHoursToday.ToString("F1") + "/"
                  + GameRoot.Context.Config.Individuals.labour.jobHoursPerDay.ToString("F0") + " h";
        if (!brain.Cargo.IsEmpty) line += "  Carrying " + brain.Cargo;
        return line;
    }

    static string LoadLine(CharacterSheet s, BrainController brain)
    {
        var ctx = GameRoot.Context;
        if (s.IsCarried)
        {
            var carrier = ctx.Tribe.FindSheet(s.carriedById);
            return "Carried by " + (carrier != null ? carrier.firstName : "someone");
        }
        var b = brain.Brain;
        if (b == null) return "";
        string line = "Load " + Fmt(b.LoadKg) + "/" + Fmt(b.LimitKg) + " kg, " + Fmt(b.LoadLitres) + "/" + Fmt(b.LimitLitres) + " L";
        float speed = brain.SpeedFactor;
        if (speed < 0.995f) line += "  (slowed " + Fmt((1f - speed) * 100f) + "%)";
        foreach (var child in ctx.Carrying.CarriedBy(s.id)) line += "  + " + child.Sheet.firstName;
        return line;
    }

    static string HomeLine(int characterId)
    {
        var ctx  = GameRoot.Context;
        var home = ctx.Housing.HomeOf(characterId);
        if (home == null) return "Home: none";
        return "Home: " + home.name + " " + Fmt(ctx.Senses.Temperature.IndoorC(home)) + "°C"
             + "  food " + Fmt(ctx.Housing.FoodStored(home))
             + "  wood " + Fmt(home.GetStored(ResourceType.Wood));
    }

    // ── Event Log ─────────────────────────────────────────────────────────────

    void DrawEventLog(float sw, float sh)
    {
        float lx = 212, ly = sh - 148, lw = sw - 220, lh = 142;

        // Shrink if character sheet is open
        if (_selectedChar != null) lw = sw - 440;

        _panels.Add(new Rect(lx-2, ly-2, lw+4, lh+4));
        GUI.Box(new Rect(lx-2, ly-2, lw+4, lh+4), GUIContent.none, _panelStyle);
        GUI.Label(new Rect(lx, ly, 80, 16), "EVENT LOG", _titleStyle);
        // Which category to show: click to go through them (General = uncategorised).
        string shown = _logFilter < 0 ? "All" : ((LogCategory)_logFilter).ToString();
        if (GUI.Button(new Rect(lx + 84, ly, 110, 16), "Show: " + shown, _logStyle))
        {
            _logFilter++;
            if (_logFilter == (int)LogCategory.Diagnostic) _logFilter++;   // those are in the debug panel (F12)
            if (_logFilter > (int)LogCategory.Strange) _logFilter = -1;   // the last category
        }

        // The newest lines of that category, oldest of them first.
        var lines = new List<LogEntry>();
        for (int i = _logLines.Count - 1; i >= 0 && lines.Count < maxLogLines; i--)
            if (_logFilter < 0 || (int)_logLines[i].category == _logFilter) lines.Add(_logLines[i]);
        float ty  = ly + 18;
        for (int i = lines.Count - 1; i >= 0 && ty < ly + lh - 4; i--)
        {
            GUI.Label(new Rect(lx, ty, lw - 8, 14), lines[i].ToString(), _logStyle);
            ty += 14;
        }
    }

    // ── Character Sheet ────────────────────────────────────────────────────────

    void DrawCharacterSheet(float sw, float sh)
    {
        var s  = _selectedChar.Sheet;
        float cx = sw - 218, cy = 32, cw = 212, ch = sh - 175;
        _panels.Add(new Rect(cx, cy, cw, ch));
        GUI.Box(new Rect(cx, cy, cw, ch), GUIContent.none, _panelStyle);

        float y = cy + 6;

        // Header
        GUI.Label(new Rect(cx+6, y, cw-30, 18), s.FullName, _titleStyle); y += 18;
        GUI.Label(new Rect(cx+6, y, cw-12, 14),
            "Age " + (int)s.age + " (birthday " + GameCalendar.DayOfYearName(s.birthDayOfYear) + ")  " + s.gender + "  [" + s.AgeGroup + "]", _labelStyle); y += 15;
        GUI.Label(new Rect(cx+6, y, cw-12, 14),
            "HP: " + s.CurrentHP + "/" + s.MaxHP + "   Job: " + s.currentJob, _labelStyle); y += 15;

        // AI state
        var brain = _selectedChar.GetComponent<BrainController>();
        if (brain != null)
        {
            GUI.Label(new Rect(cx+6, y, cw-12, 14), "State: " + brain.CurrentState, _logStyle); y += 14;
            var b = brain.Brain;
            if (b != null && b.ActiveTask != null)
            {
                GUI.Label(new Rect(cx+6, y, cw-12, 14), "Doing: " + b.ActiveTask, _logStyle); y += 14;
            }
            if (brain.CurrentTask != null)
            {
                GUI.Label(new Rect(cx+6, y, cw-12, 14), "Step: " + brain.CurrentTask, _logStyle); y += 14;
            }
            if (b != null && b.PausedTasks.Count > 0)
            {
                var names = new System.Collections.Generic.List<string>();
                for (int i = b.PausedTasks.Count - 1; i >= 0; i--) names.Add(b.PausedTasks[i].Step != null ? b.PausedTasks[i].Step.ToString() : b.PausedTasks[i].ToString());
                GUI.Label(new Rect(cx+6, y, cw-12, 14), "Put aside: " + string.Join("; ", names.ToArray()), _logStyle); y += 14;
            }
        }

        // Home: where, how warm, what is in store
        GUI.Label(new Rect(cx+6, y, cw-12, 14), HomeLine(s.id), _logStyle); y += 14;

        // Work: tool, hours on the job today, what is being carried
        if (brain != null)
        {
            GUI.Label(new Rect(cx+6, y, cw-12, 14), WorkLine(s, brain), _logStyle); y += 14;
            GUI.Label(new Rect(cx+6, y, cw-12, 14), LoadLine(s, brain), _logStyle); y += 14;
        }

        // Status effects
        if (s.StatusEffects.Count > 0)
        {
            string effects = "";
            foreach (var e in s.StatusEffects) effects += e + " ";
            GUI.Label(new Rect(cx+6, y, cw-12, 14), effects.Trim(), _logStyle); y += 14;
        }

        y += 4;

        // Stats
        GUI.Label(new Rect(cx+6, y, cw-12, 14), "─── STATS ───", _logStyle); y += 14;
        StatRow(cx, ref y, cw, "STR", s.Strength,     s.StrMod);
        StatRow(cx, ref y, cw, "DEX", s.Dexterity,    s.DexMod);
        StatRow(cx, ref y, cw, "CON", s.Constitution, s.ConMod);
        StatRow(cx, ref y, cw, "INT", s.Intelligence, s.IntMod);
        StatRow(cx, ref y, cw, "WIS", s.Wisdom,       s.WisMod);
        StatRow(cx, ref y, cw, "CHA", s.Charisma,     s.ChaMod);

        y += 4;

        // Needs
        GUI.Label(new Rect(cx+6, y, cw-12, 14), "─── NEEDS ───", _logStyle); y += 14;
        NeedBar(cx, ref y, cw, "Hunger",  s.Hunger,  new Color(0.9f, 0.5f, 0.15f));
        NeedBar(cx, ref y, cw, "Water",   100f - s.Thirst, new Color(0.3f, 0.75f, 0.95f));   // full = not thirsty
        GUI.Label(new Rect(cx+6, y, cw-12, 13), "Flask " + s.FlaskL.ToString("F1") + " l", _logStyle); y += 14;
        NeedBar(cx, ref y, cw, "Rest",    s.Rest,    new Color(0.3f, 0.5f, 0.9f));
        NeedBar(cx, ref y, cw, "Safety",  s.Safety,  new Color(0.8f, 0.25f, 0.25f));
        NeedBar(cx, ref y, cw, "Social",  s.Social,  new Color(0.4f, 0.85f, 0.4f));

        y += 4;

        // Skills (non-zero only)
        bool anySkill = false;
        foreach (var kv in s.Skills)
            if (kv.Value >= 1f) { anySkill = true; break; }

        if (anySkill)
        {
            GUI.Label(new Rect(cx+6, y, cw-12, 14), "─── SKILLS ───", _logStyle); y += 14;
            foreach (var kv in s.Skills)
            {
                if (kv.Value < 1f || y > cy+ch-24) continue;
                float barW = (cw - 80f) * Mathf.Clamp01(kv.Value / 100f);
                GUI.Label(new Rect(cx+6, y, 65, 13), kv.Key.ToString(), _logStyle);
                var oc = GUI.color;
                GUI.color = new Color(0.3f, 0.7f, 0.4f, 0.8f);
                GUI.Box(new Rect(cx+72, y+2, barW, 9), GUIContent.none);
                GUI.color = oc;
                GUI.Label(new Rect(cx+72+(int)barW+2, y, 30, 13), ((int)kv.Value).ToString(), _logStyle);
                y += 14;
            }
        }

        // Close button
        if (GUI.Button(new Rect(cx+cw-22, cy+4, 18, 16), "x", _buttonStyle))
        {
            _selectedChar = null;
            if (_worldRenderer != null) _worldRenderer.StopFollowing();
        }

        // Jump / Follow toggle at bottom
        if (y < cy+ch-22)
        {
            bool following = _worldRenderer != null && _worldRenderer.followTarget;
            string followLabel = following ? "Unfollow" : "Follow";
            if (GUI.Button(new Rect(cx+6, cy+ch-22, 68, 18), followLabel, _buttonStyle))
            {
                if (following)                   _worldRenderer.StopFollowing();
                else if (_worldRenderer != null) _worldRenderer.FollowTransform(_selectedChar.transform, snapNow: false);
            }
            if (GUI.Button(new Rect(cx+78, cy+ch-22, 58, 18), "Jump To", _buttonStyle))
            {
                if (_worldRenderer != null) _worldRenderer.FollowTransform(_selectedChar.transform, snapNow: true);
            }
            if (GUI.Button(new Rect(cx+140, cy+ch-22, 54, 18), "Detach", _buttonStyle))
            {
                if (_worldRenderer != null) _worldRenderer.StopFollowing();
            }
        }
    }

    void StatRow(float cx, ref float y, float cw, string stat, int val, int mod)
    {
        string sign = mod >= 0 ? "+" : "";
        GUI.Label(new Rect(cx+6,  y, 30, 13), stat,                    _labelStyle);
        GUI.Label(new Rect(cx+38, y, 22, 13), val.ToString(),          _labelStyle);
        GUI.Label(new Rect(cx+62, y, 35, 13), "(" + sign + mod + ")",  _logStyle);

        // Mini stat bar
        float bw = cw - 105f;
        float fill = (val / 20f) * bw;
        var oc = GUI.color;
        GUI.color = new Color(0.2f, 0.2f, 0.2f, 0.5f);
        GUI.Box(new Rect(cx+100, y+2, bw, 8), GUIContent.none);
        GUI.color = new Color(0.4f, 0.7f, 0.9f, 0.8f);
        GUI.Box(new Rect(cx+100, y+2, fill, 8), GUIContent.none);
        GUI.color = oc;
        y += 14;
    }

    void NeedBar(float cx, ref float y, float cw, string label, float val, Color col)
    {
        float bw   = cw - 72f;
        float fill = Mathf.Clamp01(val / 100f) * bw;
        GUI.Label(new Rect(cx+6, y, 60, 13), label, _logStyle);
        var oc = GUI.color;
        GUI.color = new Color(0.15f, 0.15f, 0.15f, 0.7f);
        GUI.Box(new Rect(cx+66, y+2, bw, 9), GUIContent.none);
        GUI.color = col;
        GUI.Box(new Rect(cx+66, y+2, fill, 9), GUIContent.none);
        GUI.color = oc;
        GUI.Label(new Rect(cx+66+bw+2, y, 28, 13), ((int)val).ToString(), _logStyle);
        y += 14;
    }

    // ── Style Builder ─────────────────────────────────────────────────────────

    void BuildStyles()
    {
        if (_stylesBuilt) return;
        _stylesBuilt = true;

        _panelStyle = new GUIStyle(GUI.skin.box);
        _panelStyle.normal.background = MakeTex(2, 2, new Color(0.04f, 0.05f, 0.06f, 0.90f));

        _labelStyle = new GUIStyle(GUI.skin.label);
        _labelStyle.fontSize = 11;
        _labelStyle.normal.textColor = new Color(0.88f, 0.88f, 0.82f);

        _titleStyle = new GUIStyle(GUI.skin.label);
        _titleStyle.fontSize  = 12;
        _titleStyle.fontStyle = FontStyle.Bold;
        _titleStyle.normal.textColor = new Color(1f, 0.85f, 0.45f);

        _logStyle = new GUIStyle(GUI.skin.label);
        _logStyle.fontSize = 10;
        _logStyle.normal.textColor = new Color(0.75f, 0.78f, 0.72f);

        _buttonStyle = new GUIStyle(GUI.skin.button);
        _buttonStyle.fontSize = 10;
        _buttonStyle.padding  = new RectOffset(3, 3, 2, 2);

        _jumpStyle = new GUIStyle(GUI.skin.button);
        _jumpStyle.fontSize = 9;
        _jumpStyle.padding  = new RectOffset(2, 2, 2, 2);
        _jumpStyle.normal.textColor = new Color(0.6f, 1f, 0.6f);
    }

    static Texture2D MakeTex(int w, int h, Color col)
    {
        var tex = new Texture2D(w, h);
        var px  = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = col;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
