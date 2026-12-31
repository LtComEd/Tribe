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
    const int GraphW = 516, GraphH = 180;   // pixels

    private SimulationManager _sim;
    private TribeManager      _tribeManager;
    private WorldRenderer     _worldRenderer;
    private CharacterController2D _selectedChar;

    // Scrolling panels
    private Vector2 _tribeScroll, _sheetScroll, _tileScroll;
    private float   _tribeHeight, _sheetHeight;   // of their contents, as last drawn
    private float   _skillWidth, _needWidth;      // of the widest name
    const float     Bar = 16f;                    // room for a scroll bar

    private readonly List<LogEntry> _logLines = new List<LogEntry>();
    private int _logFilter = -1;   // -1: all; else a LogCategory

    // Tile panel
    private bool    _hasTile;
    private GridPos _selectedTile;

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
        Hud.Begin();
        float sw = Screen.width, sh = Screen.height;
        bool sheet = _selectedChar != null && _selectedChar.Sheet != null;
        Hud.MiddleEnd = sw - Hud.Gap - ((sheet ? 1 : 0) + (_hasTile ? 1 : 0)) * (Hud.RightWidth + Hud.Gap);
        Hud.BelowGraph = Hud.Top;

        DrawTopBar(sw);
        DrawTribePanel(sh);
        DrawEventLog(sw, sheet);
        if (sheet)          DrawCharacterSheet(sw, sh);
        if (_hasTile)       DrawTilePanel(sw, sheet);
        if (showStockGraph) DrawStockGraph();
    }

    static void Panel(string name, Rect rect)
    {
        Hud.Cover(name, rect);
        GUI.Box(rect, GUIContent.none, Hud.Panel);
    }

    // ── Stock graph ───────────────────────────────────────────────────────────

    /// Wood, food and clay in store over the last weeks (StockHistory), plus now.
    void DrawStockGraph()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        float title = Hud.Row(Hud.Title), row = Hud.Row(Hud.Small);
        float px = Hud.MiddleX, py = Hud.Top, pw = GraphW + 12, ph = 6 + title + row + 4 + GraphH + row + 6;
        Panel("stocks", new Rect(px, py, pw, ph));
        Hud.BelowGraph = py + ph + Hud.Gap;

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
        float y = py + 6;
        GUI.Label(new Rect(px + 6, y, pw - 12, title), "STOCKS  (last " + Mathf.Max(1, Mathf.RoundToInt(days)) + " days)", Hud.Title);
        y += title;
        LegendItem(px + 6,                    y, row, graphWoodColor, "Wood " + Fmt(now.wood));
        LegendItem(px + 6 + GraphW / 3,       y, row, graphFoodColor, "Food " + Fmt(now.food));
        LegendItem(px + 6 + GraphW * 2 / 3,   y, row, graphClayColor, "Clay " + Fmt(now.clay));
        y += row + 4;
        GUI.DrawTexture(new Rect(px + 6, y, GraphW, GraphH), _graphTex);
        GUI.Label(new Rect(px + 9, y, 120, row), Fmt(max), Hud.Small);
        GUI.Label(new Rect(px + 9, y + GraphH - row, 60, row), "0", Hud.Small);
        float w = Hud.Width("now", Hud.Small);
        GUI.Label(new Rect(px + 6 + GraphW - w, y + GraphH, w, row), "now", Hud.Small);
    }

    void LegendItem(float x, float y, float row, Color c, string text)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.Box(new Rect(x, y + row / 2 - 6, 15, 12), GUIContent.none);
        GUI.color = old;
        GUI.Label(new Rect(x + 21, y, GraphW / 3 - 24, row), text, Hud.Small);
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
        for (int up = 1; up < 3 && y + up < GraphH; up++) px[(y + up) * GraphW + x] = c;   // three pixels thick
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
        if (Hud.HasMouse || DevView.Busy) return;
        if (ZoneTool.Instance != null && ZoneTool.Instance.WantsMouse(screen)) return;   // drawing a zone or road

        var cam = _worldRenderer != null && _worldRenderer.mainCamera != null ? _worldRenderer.mainCamera : Camera.main;
        if (cam == null || GameRoot.Context == null) return;
        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        if (CharacterAt(world.x, world.y)) return;   // the character's own click shows its sheet

        var tile = IsoMath.TileAt(world.x, world.y);
        if (GameRoot.Context.Grid.GetTile(tile) == null) return;
        if (_hasTile && _selectedTile == tile) _hasTile = false;
        else { _hasTile = true; _selectedTile = tile; }
    }

    // Is a living creature drawn under this world point? They stand on their feet.
    static bool CharacterAt(float x, float y)
    {
        var tribe = TribeManager.Instance;
        foreach (var c in GameRoot.Context.Tribe.Members)
        {
            if (!c.IsAlive) continue;
            var view = tribe != null ? tribe.FindController(c.Id) : null;
            var visuals = view != null ? view.Visuals : null;
            float half = visuals != null ? visuals.HalfSize : 0.25f;
            var drawn = IsoView.TileToWorld(c.Body.WorldX, c.Body.WorldY);   // the feet
            drawn.y += visuals != null ? visuals.CentreHeight : 0.21f;        // the sprite's middle
            if (Mathf.Abs(drawn.x - x) <= half && Mathf.Abs(drawn.y - y) <= half) return true;
        }
        return false;
    }

    void DrawTilePanel(float sw, bool besideSheet)
    {
        var lines = TileInfo.Describe(GameRoot.Context, _selectedTile);
        if (lines.Count == 0) { _hasTile = false; return; }

        float cw = Hud.RightWidth, cx = sw - (cw + Hud.Gap) * (besideSheet ? 2 : 1), cy = Hud.Top;
        float close = Hud.S(18), inner = cw - 12 - Bar;
        float head = Mathf.Max(close, Hud.Height(lines[0], cw - 18 - close, Hud.Title));
        float text = 0f;
        for (int i = 1; i < lines.Count; i++) text += Hud.Height(lines[i], inner, Hud.Small);
        float ch = Mathf.Min(6 + head + 4 + text + 6, Hud.LogTop - Hud.Gap - cy);
        Panel("tile", new Rect(cx, cy, cw, ch));

        GUI.Label(new Rect(cx + 6, cy + 6, cw - 18 - close, head), lines[0], Hud.Title);
        if (GUI.Button(new Rect(cx + cw - close - 6, cy + 6, close, close), "x", Hud.Button)) _hasTile = false;

        var view = new Rect(cx + 6, cy + 6 + head + 4, cw - 12, ch - head - 16);
        _tileScroll = GUI.BeginScrollView(view, _tileScroll, new Rect(0, 0, inner, text));
        float y = 0f;
        for (int i = 1; i < lines.Count; i++) Hud.Line(0, ref y, inner, lines[i], Hud.Small);
        GUI.EndScrollView();
    }

    // ── Top Bar ───────────────────────────────────────────────────────────────

    // The places are in Hud.BarRect. "Zones" is drawn by ZoneTool, "Talk" by
    // SpeechView, "Elder" by ElderView and "Exit" by ExitView.
    void DrawTopBar(float sw)
    {
        Panel("bar", new Rect(0, 0, sw, Hud.BarHeight));
        string date = _sim != null ? _sim.GetDateString() : "Initialising...";
        float row = Hud.Row(Hud.Title), room = Hud.BarRect(DevView.HasButton ? Hud.Bar.Dev : Hud.Bar.Elder).x - 20;
        // In a narrow window the date gives way: without the season, then smaller.
        int season = date.IndexOf("  [");
        if (season > 0 && Hud.Width(date, Hud.Title) > room) date = date.Substring(0, season);
        var style = Hud.Width(date, Hud.Title) > room ? Hud.Small : Hud.Title;
        GUI.Label(new Rect(8, Mathf.Round((Hud.BarHeight - row) / 2), room, row), date, style);

        if (GUI.Button(Hud.BarRect(Hud.Bar.Stocks), showStockGraph ? "Hide" : "Stocks", showStockGraph ? Hud.ButtonOn : Hud.Button))
            showStockGraph = !showStockGraph;
        if (_sim == null) return;

        var state = Hud.BarRect(Hud.Bar.State);
        float line = Hud.Row(Hud.Small);
        GUI.Label(new Rect(state.x, Mathf.Round((Hud.BarHeight - line) / 2), state.width, line), _sim.isPaused ? "PAUSED" : "Running", Hud.Small);
        if (GUI.Button(Hud.BarRect(Hud.Bar.Pause), "||", Hud.Button)) _sim.SetPaused(!_sim.isPaused);
        SpeedButton(Hud.Bar.X1,  "x1",  1f);
        SpeedButton(Hud.Bar.X3,  "x3",  3f);
        SpeedButton(Hud.Bar.X10, "x10", 10f);
        SpeedButton(Hud.Bar.X20, "x20", 20f);
    }

    void SpeedButton(Hud.Bar slot, string label, float speed)
    {
        if (!GUI.Button(Hud.BarRect(slot), label, Hud.Button)) return;
        _sim.SetPaused(false);
        _sim.SetTimeScale(speed);
    }

    // ── Tribe Panel ───────────────────────────────────────────────────────────

    void DrawTribePanel(float sh)
    {
        float px = Hud.Gap, py = Hud.Top, pw = Hud.LeftWidth, ph = sh - Hud.Gap - py;
        Panel("tribe", new Rect(px, py, pw, ph));

        float y = py + 6;
        Hud.Line(px + 6, ref y, pw - 12, "TRIBE  [pop: " + (_tribeManager != null ? _tribeManager.Population : 0) + "]", Hud.Title);
        if (_tribeManager == null) return;

        Hud.Line(px + 6, ref y, pw - 12, "Wood: " + Fmt(_tribeManager.Goods.Amount(ResourceType.Wood))
                 + "  Stone: " + Fmt(_tribeManager.Goods.Amount(ResourceType.Stone)), Hud.Small);
        Hud.Line(px + 6, ref y, pw - 12, "Berries: " + Fmt(_tribeManager.Goods.Amount(ResourceType.Berries))
                 + "  Meat: " + Fmt(_tribeManager.Goods.Amount(ResourceType.RawMeat)), Hud.Small);
        y += 6;

        // Below the list: whom the camera follows
        float bottom = py + ph - 6;
        if (_worldRenderer != null && _worldRenderer.followTarget)
        {
            const string Hint = "Following: click map to release";
            float h = Hud.Height(Hint, pw - 12, Hud.Small);
            bottom -= h;
            GUI.color = new Color(1f, 0.9f, 0.3f, 0.9f);
            GUI.Label(new Rect(px + 6, bottom, pw - 12, h), Hint, Hud.Small);
            GUI.color = Color.white;
            bottom -= 4;
        }

        var view = new Rect(px + 3, y, pw - 6, bottom - y);
        float width = view.width - Bar, jump = Hud.Width(">> Go", Hud.Jump) + 4;
        _tribeScroll = GUI.BeginScrollView(view, _tribeScroll, new Rect(0, 0, width, _tribeHeight));
        float ry = 0f;
        foreach (var c in _tribeManager.Characters)
        {
            if (c == null || c.Sheet == null) continue;
            var s    = c.Sheet;
            bool sel = _selectedChar == c;

            string jobTag = s.currentJob != JobType.Idle ? " [" + s.currentJob + "]" : "";
            string label  = s.firstName + " " + s.lastName[0] + ". " + (int)s.age + jobTag;
            float  nameW  = width - jump - 9, h = Mathf.Max(Hud.Height(label, nameW, Hud.Small), Hud.S(16)) + 2;

            // Background highlight for selected
            if (sel)
            {
                GUI.color = new Color(1f, 0.85f, 0.3f, 0.25f);
                GUI.Box(new Rect(0, ry, width, h), GUIContent.none);
                GUI.color = Color.white;
            }

            // Colour: red=starving, blue=exhausted, yellow=selected, white=normal
            var oldColor = GUI.contentColor;
            GUI.contentColor = sel             ? new Color(1f, 0.9f, 0.3f)
                             : s.IsStarving    ? new Color(1f, 0.3f, 0.3f)
                             : s.IsExhausted   ? new Color(0.5f, 0.6f, 1f)
                             : Color.white;
            if (GUI.Button(new Rect(3, ry + 1, nameW, h - 2), label, Hud.Small)) SelectCharacter(c);
            GUI.contentColor = oldColor;

            if (GUI.Button(new Rect(width - jump - 2, ry + 1, jump, h - 2), ">> Go", Hud.Jump)) JumpAndFollow(c);
            ry += h;
        }
        GUI.EndScrollView();
        _tribeHeight = ry;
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

    void DrawEventLog(float sw, bool besideSheet)
    {
        float lx = Hud.MiddleX, ly = Hud.LogTop, lh = Hud.LogHeight;
        float lw = sw - Hud.Gap - lx - (besideSheet ? Hud.RightWidth + Hud.Gap : 0);   // the sheet reaches the bottom
        Panel("log", new Rect(lx, ly, lw, lh));

        float title = Hud.Row(Hud.Title), tw = Hud.Width("EVENT LOG", Hud.Title);
        GUI.Label(new Rect(lx + 6, ly + 4, tw, title), "EVENT LOG", Hud.Title);
        // Which category to show: click to go through them (General = uncategorised).
        string shown = "Show: " + (_logFilter < 0 ? "All" : ((LogCategory)_logFilter).ToString());
        if (GUI.Button(new Rect(lx + 6 + tw + 12, ly + 4, Hud.Width(shown, Hud.Small), title), shown, Hud.Small))
        {
            _logFilter++;
            if (_logFilter == (int)LogCategory.Diagnostic) _logFilter++;   // those are in the debug panel (F12)
            if (_logFilter > (int)LogCategory.Strange) _logFilter = -1;   // the last category
        }

        // The newest lines of that category that fit, oldest of them first. Long ones wrap.
        float width = lw - 12, room = lh - title - 12, used = 0f;
        var lines   = new List<string>();
        for (int i = _logLines.Count - 1; i >= 0 && lines.Count < maxLogLines; i--)
        {
            if (_logFilter >= 0 && (int)_logLines[i].category != _logFilter) continue;
            string text = _logLines[i].ToString();
            float h = Hud.Height(text, width, Hud.Small);
            if (used + h > room) break;
            used += h;
            lines.Add(text);
        }
        float y = ly + 4 + title + 2;
        for (int i = lines.Count - 1; i >= 0; i--) Hud.Line(lx + 6, ref y, width, lines[i], Hud.Small);
    }

    // ── Character Sheet ────────────────────────────────────────────────────────

    void DrawCharacterSheet(float sw, float sh)
    {
        var s  = _selectedChar.Sheet;
        float cw = Hud.RightWidth, cx = sw - Hud.Gap - cw, cy = Hud.Top, ch = sh - Hud.Gap - cy;
        Panel("sheet", new Rect(cx, cy, cw, ch));

        // Fixed above and below: name and close button, camera buttons. The rest scrolls.
        float close = Hud.S(18), button = Hud.S(18);
        float head = Mathf.Max(close, Hud.Height(s.FullName, cw - 18 - close, Hud.Title));
        GUI.Label(new Rect(cx + 6, cy + 6, cw - 18 - close, head), s.FullName, Hud.Title);
        bool closed = GUI.Button(new Rect(cx + cw - close - 6, cy + 6, close, close), "x", Hud.Button);

        var view = new Rect(cx + 6, cy + 6 + head + 4, cw - 12, ch - head - button - 26);
        float w = view.width - Bar;
        _sheetScroll = GUI.BeginScrollView(view, _sheetScroll, new Rect(0, 0, w, _sheetHeight));
        float y = 0f;

        Hud.Line(0, ref y, w, "Age " + (int)s.age + ", " + s.gender + " [" + s.AgeGroup + "]", Hud.Label);
        if (s.IsAdult) CareerLines(ref y, w, s);
        Hud.Line(0, ref y, w, "Birthday " + GameCalendar.DayOfYearName(s.birthDayOfYear), Hud.Label);
        Hud.Line(0, ref y, w, "HP: " + s.CurrentHP + "/" + s.MaxHP + "   Job: " + s.currentJob, Hud.Label);

        // AI state
        var brain = _selectedChar.GetComponent<BrainController>();
        if (brain != null)
        {
            Hud.Line(0, ref y, w, "State: " + brain.CurrentState, Hud.Small);
            var b = brain.Brain;
            if (b != null && b.ActiveTask != null) Hud.Line(0, ref y, w, "Doing: " + b.ActiveTask, Hud.Small);
            if (brain.CurrentTask != null)         Hud.Line(0, ref y, w, "Step: " + brain.CurrentTask, Hud.Small);
            if (b != null && b.PausedTasks.Count > 0)
            {
                var names = new List<string>();
                for (int i = b.PausedTasks.Count - 1; i >= 0; i--) names.Add(b.PausedTasks[i].Step != null ? b.PausedTasks[i].Step.ToString() : b.PausedTasks[i].ToString());
                Hud.Line(0, ref y, w, "Put aside: " + string.Join("; ", names.ToArray()), Hud.Small);
            }
        }

        // Home: where, how warm, what is in store
        Hud.Line(0, ref y, w, HomeLine(s.id), Hud.Small);

        // Work: tool, hours on the job today, what is being carried
        if (brain != null)
        {
            Hud.Line(0, ref y, w, WorkLine(s, brain), Hud.Small);
            Hud.Line(0, ref y, w, LoadLine(s, brain), Hud.Small);
        }

        var fights = GameRoot.Context.Config.Dungeon.fights;
        int nerve = FightRules.FearRating(s, fights);
        if (s.IsAdult) Hud.Line(0, ref y, w, "In a fight: +" + FightRules.FightBonus(s.BattleExperience, fights) + " by experience, courage " + (nerve >= 0 ? "+" : "") + nerve, Hud.Small);

        // Status effects
        if (s.StatusEffects.Count > 0)
        {
            string effects = "";
            foreach (var e in s.StatusEffects) effects += e + " ";
            Hud.Line(0, ref y, w, effects.Trim(), Hud.Small);
        }

        Heading(ref y, w, "STATS");
        StatRow(ref y, w, "STR", s.Strength,     s.StrMod);
        StatRow(ref y, w, "DEX", s.Dexterity,    s.DexMod);
        StatRow(ref y, w, "CON", s.Constitution, s.ConMod);
        StatRow(ref y, w, "INT", s.Intelligence, s.IntMod);
        StatRow(ref y, w, "WIS", s.Wisdom,       s.WisMod);
        StatRow(ref y, w, "CHA", s.Charisma,     s.ChaMod);

        Heading(ref y, w, "NEEDS");
        if (_needWidth <= 0f) _needWidth = Widest(new[] { "Hunger", "Water", "Rest", "Safety", "Social" });
        BarRow(ref y, w, _needWidth, "Hunger", s.Hunger,         new Color(0.9f, 0.5f, 0.15f));
        BarRow(ref y, w, _needWidth, "Water",  100f - s.Thirst,  new Color(0.3f, 0.75f, 0.95f));   // full = not thirsty
        Hud.Line(0, ref y, w, "Flask " + s.FlaskL.ToString("F1") + " l", Hud.Small);
        BarRow(ref y, w, _needWidth, "Rest",   s.Rest,           new Color(0.3f, 0.5f, 0.9f));
        BarRow(ref y, w, _needWidth, "Safety", s.Safety,         new Color(0.8f, 0.25f, 0.25f));
        BarRow(ref y, w, _needWidth, "Social", s.Social,         new Color(0.4f, 0.85f, 0.4f));

        // Skills (non-zero only)
        bool anySkill = false;
        foreach (var kv in s.Skills)
        {
            if (kv.Value < 1f) continue;
            if (!anySkill)
            {
                anySkill = true;
                Heading(ref y, w, "SKILLS");
                if (_skillWidth <= 0f) _skillWidth = Widest(System.Enum.GetNames(kv.Key.GetType()));
            }
            BarRow(ref y, w, _skillWidth, kv.Key.ToString(), kv.Value, new Color(0.3f, 0.7f, 0.4f));
        }
        GUI.EndScrollView();
        _sheetHeight = y;

        // Jump / Follow toggle at bottom
        bool following = _worldRenderer != null && _worldRenderer.followTarget;
        float third = Mathf.Floor((cw - 12 - 8) / 3), by = cy + ch - button - 6;
        if (GUI.Button(new Rect(cx + 6, by, third, button), following ? "Unfollow" : "Follow", Hud.Button))
        {
            if (following)                   _worldRenderer.StopFollowing();
            else if (_worldRenderer != null) _worldRenderer.FollowTransform(_selectedChar.transform, snapNow: false);
        }
        if (GUI.Button(new Rect(cx + 6 + third + 4, by, third, button), "Jump To", Hud.Button))
        {
            if (_worldRenderer != null) _worldRenderer.FollowTransform(_selectedChar.transform, snapNow: true);
        }
        if (GUI.Button(new Rect(cx + 6 + 2 * (third + 4), by, third, button), "Detach", Hud.Button))
        {
            if (_worldRenderer != null) _worldRenderer.StopFollowing();
        }

        if (closed)
        {
            _selectedChar = null;
            if (_worldRenderer != null) _worldRenderer.StopFollowing();
        }
    }

    /// Level and class, how far the next level is, and what they were before.
    static void CareerLines(ref float y, float w, CharacterSheet s)
    {
        var of = ClassRules.ClassOf(s);
        var leaning = ClassRules.Leaning(s);
        int level = ClassRules.Level(s);
        Hud.Line(0, ref y, w, "Level " + level + " " + (of != null ? of.name : s.Config.Classes.settler)
                              + (of == null && leaning != null ? " (mostly " + leaning.name + ")" : ""), Hud.Label);
        float way = ClassRules.Progress(s);
        Hud.Line(0, ref y, w, way >= 0f ? (int)(way * 100f) + " % of the way to level " + (level + 1)
                                        : "The highest level for a " + (of != null ? of.name : s.Config.Classes.settler), Hud.Small);
        for (int i = s.Career.past.Length - 1; i >= 0; i--)
        {
            var was = s.Config.Classes.Find(s.Career.past[i].id);
            if (was != null) Hud.Line(0, ref y, w, "Once a " + was.name + ", level " + ClassRules.Level(s.Config.Classes, was, s.Career.past[i].minutes), Hud.Small);
        }
    }

    static void Heading(ref float y, float w, string text)
    {
        y += 6;
        Hud.Line(0, ref y, w, "─── " + text + " ───", Hud.Small);
    }

    static float Widest(string[] names)
    {
        float w = 0f;
        foreach (var n in names) w = Mathf.Max(w, Hud.Width(n, Hud.Small));
        return w;
    }

    static void StatRow(ref float y, float w, string stat, int val, int mod)
    {
        float row = Hud.Row(Hud.Label), col = Hud.Width("WWW", Hud.Label), num = Hud.Width("20", Hud.Label) + 8;
        float signed = Hud.Width("(+10)", Hud.Small) + 6;
        GUI.Label(new Rect(0, y, col, row), stat, Hud.Label);
        GUI.Label(new Rect(col, y, num, row), val.ToString(), Hud.Label);
        GUI.Label(new Rect(col + num, y, signed, row), "(" + (mod >= 0 ? "+" : "") + mod + ")", Hud.Small);
        DrawBar(col + num + signed, y, w - col - num - signed, row, val / 20f, new Color(0.4f, 0.7f, 0.9f, 0.8f));
        y += row;
    }

    /// A name, a bar from 0 to 100 and the number behind it.
    static void BarRow(ref float y, float w, float nameWidth, string name, float val, Color colour)
    {
        float row = Hud.Row(Hud.Small), num = Hud.Width("100", Hud.Small);
        GUI.Label(new Rect(0, y, nameWidth, row), name, Hud.Small);
        DrawBar(nameWidth + 6, y, w - nameWidth - num - 12, row, val / 100f, colour);
        GUI.Label(new Rect(w - num, y, num, row), ((int)val).ToString(), Hud.Small);
        y += row;
    }

    static void DrawBar(float x, float y, float w, float row, float share, Color colour)
    {
        float h = Hud.S(8), top = y + Mathf.Round((row - h) / 2);
        var old = GUI.color;
        GUI.color = new Color(0.2f, 0.2f, 0.2f, 0.6f);
        GUI.Box(new Rect(x, top, w, h), GUIContent.none);
        GUI.color = colour;
        GUI.Box(new Rect(x, top, Mathf.Clamp01(share) * w, h), GUIContent.none);
        GUI.color = old;
    }
}
