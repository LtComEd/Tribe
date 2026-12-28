using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// The player's planning tools: zones and roads. Open it with the "Zones"
/// button in the top bar, pick a tool, and drag a rectangle on the map with
/// the left mouse button:
///
///   Build here    an allow zone for anything, a kind of building or one type:
///                 where a type has allow zones, new buildings of it go only there
///   No building   a forbid zone for the same choices: sites there are given
///                 up; buildings are rebuilt elsewhere first, then torn down
///   Gathering     where a resource (or anything) is gathered
///   Hunting       where game is hunted;   Fishing   where fish are caught
///   Graveyard     where the dead are buried (nothing is built there)
///   No entry      nobody walks in;        No children   children stay out
///   Add to zone   grows the zone the drag starts on
///   Reduce zone   cuts the rectangle out of every zone it touches
///   Erase zone    removes every zone the rectangle touches
///   Road          plans road tiles;       Remove road   takes road up again
///
/// Zones live on three layers (ZoneLayer), picked with tabs: Building (build
/// here, no building, graveyard; and the road tools), Gathering (gathering,
/// hunting, fishing) and Access (no entry, no children). Zones of different
/// layers share tiles; adding, reducing and erasing touch the current layer
/// only, and the map shows its zones (the others faint with "Show all layers").
/// The settlers start with a 20×20 "build anything" zone round the camp.
/// A right click (without dragging) or Esc puts the tool down; right-drag
/// still pans the map. While the panel is open the zones are shown on the map.
/// The rules live in Core (ZoneMap, SettlementPlanner, DemolitionSystem,
/// RoadSystem, BurialSystem, Pathfinder); this only draws and forwards the
/// player's rectangles.
/// </summary>
public class ZoneTool : MonoBehaviour
{
    public static ZoneTool Instance { get; private set; }

    public enum Mode { None, Allow, Forbid, Erase, Road, RemoveRoad, Gather, Hunt, Fish, Graveyard, NoEntry, NoChildren, AddTo, Reduce }

    [Header("Overlay colours (alpha = strength)")]
    public Color forbidColour   = new Color(0.95f, 0.15f, 0.10f, 0.32f);
    public Color anythingColour = new Color(1.00f, 1.00f, 1.00f, 0.22f);
    public Color housingColour  = new Color(0.98f, 0.76f, 0.30f, 0.30f);
    public Color storageColour  = new Color(0.40f, 0.62f, 0.98f, 0.30f);
    public Color workshopColour = new Color(0.78f, 0.45f, 0.92f, 0.30f);
    public Color fieldColour    = new Color(0.50f, 0.88f, 0.30f, 0.30f);
    public Color otherColour    = new Color(0.65f, 0.65f, 0.65f, 0.30f);
    public Color roadColour     = new Color(0.62f, 0.60f, 0.56f, 0.55f);
    public Color eraseColour    = new Color(1.00f, 1.00f, 1.00f, 0.40f);
    public Color gatherColour   = new Color(0.30f, 0.80f, 0.55f, 0.30f);
    public Color huntColour     = new Color(0.70f, 0.45f, 0.20f, 0.32f);
    public Color fishColour     = new Color(0.20f, 0.75f, 0.90f, 0.32f);
    public Color graveColour    = new Color(0.35f, 0.30f, 0.45f, 0.40f);
    public Color noEntryColour  = new Color(0.10f, 0.05f, 0.05f, 0.45f);
    public Color noChildColour  = new Color(1.00f, 0.55f, 0.75f, 0.32f);

    public bool PanelOpen { get; private set; }
    public Mode Current   { get; private set; }
    /// The layer being edited: its tools show, and adding, reducing and
    /// erasing touch only its zones. The map shows its zones (others faint
    /// with "Show all layers").
    public ZoneLayer Layer { get; private set; }
    private bool _showAll;

    class Subject
    {
        public string label;
        public ZoneScope scope;
        public BuildingCategory category;
        public BuildingType type;
    }
    private List<Subject> _subjects;
    private string[]      _subjectLabels;
    private int           _subject;
    private List<ResourceType> _resources;   // gathering subjects after "Anything"
    private string[]      _resourceLabels;
    private int           _resource;
    private Vector2       _subjectScroll;

    private Rect      _panelRect, _buttonRect;
    private bool      _dragging;
    private GridPos   _dragStart, _dragEnd;
    private bool      _rightDown, _rightDragged;
    private Vector2   _rightPressAt;
    private int       _cancelFrame = -10;

    private Tilemap   _overlay, _preview;
    private Tile      _fill;
    private ZoneMap   _watched;
    private bool      _overlayDirty = true;
    private GUIStyle  _panelStyle, _titleStyle, _textStyle, _buttonStyle, _onStyle, _listStyle, _toggleStyle;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Watch(null);
    }

    /// Is the tool using the mouse this frame (a tool in hand, or a right
    /// click that just put it down)? Then PlayerOrders gives no order.
    public static bool Busy
    {
        get { return Instance != null && (Instance.Current != Mode.None || Time.frameCount <= Instance._cancelFrame + 1); }
    }

    /// Does a left click here belong to the tool (not the tile panel)?
    public bool WantsMouse(Vector2 screen)
    {
        var gui = new Vector2(screen.x, Screen.height - screen.y);
        if (_buttonRect.Contains(gui)) return true;
        return PanelOpen && (Current != Mode.None || _panelRect.Contains(gui));
    }

    // ── Input ────────────────────────────────────────────────────────────────

    void Update()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        if (_watched != ctx.Zones) Watch(ctx.Zones);

        Vector2 screen;
        bool leftPressed, leftHeld, leftReleased, rightPressed, rightReleased, escape;
#if ENABLE_LEGACY_INPUT_MANAGER
        screen        = Input.mousePosition;
        leftPressed   = Input.GetMouseButtonDown(0);
        leftHeld      = Input.GetMouseButton(0);
        leftReleased  = Input.GetMouseButtonUp(0);
        rightPressed  = Input.GetMouseButtonDown(1);
        rightReleased = Input.GetMouseButtonUp(1);
        escape        = Input.GetKeyDown(KeyCode.Escape);
#else
        var mouse = UnityEngine.InputSystem.Mouse.current;
        var kb    = UnityEngine.InputSystem.Keyboard.current;
        if (mouse == null) return;
        screen        = mouse.position.ReadValue();
        leftPressed   = mouse.leftButton.wasPressedThisFrame;
        leftHeld      = mouse.leftButton.isPressed;
        leftReleased  = mouse.leftButton.wasReleasedThisFrame;
        rightPressed  = mouse.rightButton.wasPressedThisFrame;
        rightReleased = mouse.rightButton.wasReleasedThisFrame;
        escape        = kb != null && kb.escapeKey.wasPressedThisFrame;
#endif
        if (PanelOpen && _overlayDirty) RedrawOverlay();

        // A right click (not a drag: that pans the map) or Esc puts the tool down.
        if (rightPressed) { _rightDown = true; _rightDragged = false; _rightPressAt = screen; }
        if (_rightDown && (screen - _rightPressAt).magnitude > WorldRenderer.DragThresholdPixels) _rightDragged = true;
        bool rightClick = rightReleased && _rightDown && !_rightDragged;
        if (rightReleased) _rightDown = false;
        if ((rightClick || escape) && Current != Mode.None)
        {
            if (_dragging) StopDrag();
            else Current = Mode.None;
            _cancelFrame = Time.frameCount;
            return;
        }

        if (Current == Mode.None || !PanelOpen) { if (_dragging) StopDrag(); return; }

        var gui = new Vector2(screen.x, Screen.height - screen.y);
        if (leftPressed && !_panelRect.Contains(gui) && !_buttonRect.Contains(gui) && gui.y > 28f
            && !(SpeechView.Instance != null && SpeechView.Instance.WantsMouse(screen)) && !ElderView.HasMouse)
        {
            _dragging  = true;
            _dragStart = _dragEnd = TileUnder(screen, ctx);
            DrawPreview();
        }
        if (!_dragging) return;
        if (leftHeld || leftReleased)
        {
            var end = TileUnder(screen, ctx);
            if (end != _dragEnd) { _dragEnd = end; DrawPreview(); }
        }
        if (leftReleased)
        {
            Apply(ctx);
            StopDrag();
        }
    }

    GridPos TileUnder(Vector2 screen, SimulationContext ctx)
    {
        var cam = Camera.main;
        var t = cam != null ? IsoView.TileUnderScreen(cam, screen) : _dragStart;
        return new GridPos(Mathf.Clamp(t.x, 0, ctx.Grid.Width - 1), Mathf.Clamp(t.y, 0, ctx.Grid.Height - 1));
    }

    void StopDrag()
    {
        _dragging = false;
        if (_preview != null) _preview.ClearAllTiles();
    }

    // The dragged rectangle: bottom-left tile and size.
    void DragRect(out int x, out int y, out int w, out int h)
    {
        x = Mathf.Min(_dragStart.x, _dragEnd.x);
        y = Mathf.Min(_dragStart.y, _dragEnd.y);
        w = Mathf.Abs(_dragStart.x - _dragEnd.x) + 1;
        h = Mathf.Abs(_dragStart.y - _dragEnd.y) + 1;
    }

    void Apply(SimulationContext ctx)
    {
        int x, y, w, h;
        DragRect(out x, out y, out w, out h);
        string where = " at (" + x + ", " + y + "), " + w + "×" + h + " tiles";
        var s = _subjects[Mathf.Clamp(_subject, 0, _subjects.Count - 1)];
        switch (Current)
        {
            case Mode.Allow:
            case Mode.Forbid:
            {
                var z = ctx.Zones.Add(x, y, w, h, Current == Mode.Forbid, s.scope, s.category, s.type);
                EventLog.Log((z.forbid ? "Zone drawn: no building of " : "Zone drawn: build ") + s.label.ToLowerInvariant()
                             + (z.forbid ? "" : " here") + where + ".");
                break;
            }
            case Mode.Gather:
            {
                bool any = _resource <= 0;
                var r = any ? default(ResourceType) : _resources[_resource - 1];
                var z = ctx.Zones.AddKind(ZoneKind.Gather, x, y, w, h, any ? ZoneScope.Any : ZoneScope.Type, r);
                EventLog.Log("Zone drawn: " + z.Subject + where + ".");
                break;
            }
            case Mode.Hunt: case Mode.Fish: case Mode.Graveyard: case Mode.NoEntry: case Mode.NoChildren:
            {
                var z = ctx.Zones.AddKind(KindOf(Current), x, y, w, h);
                EventLog.Log("Zone drawn: " + z.Subject + where + ".");
                break;
            }
            case Mode.AddTo:
            {
                var z = ctx.Zones.AddTo(_dragStart.x, _dragStart.y, x, y, w, h, Layer);
                EventLog.Log(z == null ? "Start the drag on a " + Layer.ToString().ToLowerInvariant() + " zone to add to it." : "Zone grown: " + z.Subject + where + ".");
                break;
            }
            case Mode.Reduce:
            {
                int n = ctx.Zones.Reduce(x, y, w, h, Layer);
                if (n > 0) EventLog.Log(n == 1 ? "A zone was reduced." : n + " zones were reduced.");
                break;
            }
            case Mode.Erase:
            {
                int n = ctx.Zones.EraseOverlapping(x, y, w, h, Layer);
                if (n > 0) EventLog.Log(n == 1 ? "A zone was erased." : n + " zones were erased.");
                break;
            }
            case Mode.Road:
                if (ctx.Roads.Plan(x, y, w, h) == 0)
                    EventLog.Log("No road can go there: buildings, trees, water or road already.");
                break;
            case Mode.RemoveRoad:
            {
                int n = ctx.Roads.Remove(x, y, w, h);
                if (n > 0) EventLog.Log(n + " road tile" + (n == 1 ? " was" : "s were") + " taken up.");
                break;
            }
        }
    }

    static ZoneKind KindOf(Mode m)
    {
        switch (m)
        {
            case Mode.Gather:     return ZoneKind.Gather;
            case Mode.Hunt:       return ZoneKind.Hunt;
            case Mode.Fish:       return ZoneKind.Fish;
            case Mode.Graveyard:  return ZoneKind.Graveyard;
            case Mode.NoEntry:    return ZoneKind.NoEntry;
            case Mode.NoChildren: return ZoneKind.NoChildren;
            default:              return ZoneKind.Build;
        }
    }

    // ── Overlay ──────────────────────────────────────────────────────────────

    void Watch(ZoneMap zones)
    {
        if (_watched != null) _watched.Changed -= MarkDirty;
        _watched = zones;
        if (zones != null) zones.Changed += MarkDirty;
        _overlayDirty = true;
    }

    void MarkDirty() { _overlayDirty = true; }

    void EnsureLayers()
    {
        if (_overlay != null) return;
        var renderer = FindFirstObjectByType<WorldRenderer>();
        if (renderer == null || renderer.terrainTilemap == null) return;
        var grid  = renderer.terrainTilemap.layoutGrid.transform;
        var under = renderer.buildingTilemap != null ? renderer.buildingTilemap.GetComponent<TilemapRenderer>() : null;
        int order = (under != null ? under.sortingOrder : 1) + 1;   // over fields and roads, under the people and trees
        _overlay = MakeLayer("Zones", grid, order);
        _preview = MakeLayer("Zone preview", grid, order);

        var tex = new Texture2D(GroundTiles.Width, GroundTiles.Height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        var px = new Color32[GroundTiles.Width * GroundTiles.Height];
        for (int py = 0; py < GroundTiles.Height; py++)
        for (int pxx = 0; pxx < GroundTiles.Width; pxx++)
        {
            bool inside = GroundTiles.InDiamond(pxx, py);
            // A brighter rim, so neighbouring zones and single tiles read clearly.
            bool rim = inside && (!GroundTiles.InDiamond(pxx - 3, py) || !GroundTiles.InDiamond(pxx + 3, py));
            px[py * GroundTiles.Width + pxx] = !inside ? new Color32(0, 0, 0, 0)
                                             : rim ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 150);
        }
        tex.SetPixels32(px);
        tex.Apply();
        _fill = GroundTiles.MakeTile(tex, new Rect(0, 0, GroundTiles.Width, GroundTiles.Height));
    }

    static Tilemap MakeLayer(string name, Transform grid, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(grid, false);
        var tm = go.AddComponent<Tilemap>();
        go.AddComponent<TilemapRenderer>().sortingOrder = order;
        return tm;
    }

    void RedrawOverlay()
    {
        _overlayDirty = false;
        EnsureLayers();
        if (_overlay == null) return;
        _overlay.ClearAllTiles();
        if (!PanelOpen || _watched == null) return;
        // Other layers first and faint (if shown), then this layer's: allow
        // zones, then forbidding ones over them (forbidding wins).
        for (int pass = 0; pass < 3; pass++)
            foreach (var z in _watched.All)
            {
                bool mine = z.Layer == Layer;
                if (pass == 0) { if (mine || !_showAll) continue; }
                else
                {
                    bool forbidding = z.forbid || z.Kind == ZoneKind.NoEntry;
                    if (!mine || forbidding != (pass == 2)) continue;
                }
                var c = ColourOf(z);
                if (pass == 0) c.a *= 0.35f;
                foreach (var r in z.Rects) Paint(_overlay, r.x, r.y, r.width, r.height, c);
            }
    }

    void DrawPreview()
    {
        EnsureLayers();
        if (_preview == null) return;
        _preview.ClearAllTiles();
        int x, y, w, h;
        DragRect(out x, out y, out w, out h);
        Color c;
        switch (Current)
        {
            case Mode.Erase:      c = eraseColour; break;
            case Mode.Road:       c = roadColour; break;
            case Mode.RemoveRoad: c = new Color(1f, 0.55f, 0.2f, 0.45f); break;
            case Mode.Forbid:     c = forbidColour; break;
            case Mode.AddTo:      c = eraseColour; break;
            case Mode.Reduce:     c = new Color(1f, 0.55f, 0.2f, 0.45f); break;
            case Mode.Allow:      c = SubjectColour(_subjects[_subject]); break;
            default:              c = KindColour(KindOf(Current)); break;
        }
        c.a = Mathf.Min(1f, c.a + 0.2f);
        Paint(_preview, x, y, w, h, c);
    }

    void Paint(Tilemap layer, int x, int y, int w, int h, Color c)
    {
        var ctx = GameRoot.Context;
        int count = 0, cap = w * h;
        var cells = new Vector3Int[cap];
        for (int i = x; i < x + w; i++)
        for (int j = y; j < y + h; j++)
        {
            if (ctx != null && ctx.Grid.GetTile(i, j) == null) continue;
            cells[count++] = new Vector3Int(i, j, 0);
        }
        if (count < cap) System.Array.Resize(ref cells, count);
        var tiles = new TileBase[count];
        for (int k = 0; k < count; k++) tiles[k] = _fill;
        layer.SetTiles(cells, tiles);
        foreach (var cell in cells) layer.SetColor(cell, c);
    }

    Color KindColour(ZoneKind k)
    {
        switch (k)
        {
            case ZoneKind.Gather:     return gatherColour;
            case ZoneKind.Hunt:       return huntColour;
            case ZoneKind.Fish:       return fishColour;
            case ZoneKind.Graveyard:  return graveColour;
            case ZoneKind.NoEntry:    return noEntryColour;
            case ZoneKind.NoChildren: return noChildColour;
            default:                  return anythingColour;
        }
    }

    Color ColourOf(Zone z)
    {
        if (z.Kind != ZoneKind.Build) return KindColour(z.Kind);
        if (z.forbid) return forbidColour;
        switch (z.Scope)
        {
            case ZoneScope.Category: return CategoryColour((BuildingCategory)z.category, 0f);
            case ZoneScope.Type:
            {
                var ctx = GameRoot.Context;
                var cat = ctx != null ? ctx.Construction.Catalog.Get((BuildingType)z.buildingType).category : BuildingCategory.Other;
                return CategoryColour(cat, 0.12f);   // a single type: a little stronger than its kind
            }
            default: return anythingColour;
        }
    }

    Color SubjectColour(Subject s)
    {
        if (s.scope == ZoneScope.Any) return anythingColour;
        if (s.scope == ZoneScope.Category) return CategoryColour(s.category, 0f);
        var ctx = GameRoot.Context;
        return CategoryColour(ctx != null ? ctx.Construction.Catalog.Get(s.type).category : BuildingCategory.Other, 0.12f);
    }

    Color CategoryColour(BuildingCategory c, float extraAlpha)
    {
        Color col;
        switch (c)
        {
            case BuildingCategory.Housing:  col = housingColour;  break;
            case BuildingCategory.Storage:  col = storageColour;  break;
            case BuildingCategory.Workshop: col = workshopColour; break;
            case BuildingCategory.Field:    col = fieldColour;    break;
            default:                        col = otherColour;    break;
        }
        col.a = Mathf.Min(1f, col.a + extraAlpha);
        return col;
    }

    // ── Panel ────────────────────────────────────────────────────────────────

    void BuildSubjects()
    {
        var ctx = GameRoot.Context;
        _subjects = new List<Subject>
        {
            new Subject { label = "Anything",            scope = ZoneScope.Any },
            new Subject { label = "Housing",             scope = ZoneScope.Category, category = BuildingCategory.Housing },
            new Subject { label = "Storage",             scope = ZoneScope.Category, category = BuildingCategory.Storage },
            new Subject { label = "Shops and workshops", scope = ZoneScope.Category, category = BuildingCategory.Workshop },
            new Subject { label = "Fields",              scope = ZoneScope.Category, category = BuildingCategory.Field },
            new Subject { label = "Other buildings",     scope = ZoneScope.Category, category = BuildingCategory.Other },
        };
        foreach (BuildingType t in System.Enum.GetValues(typeof(BuildingType)))
        {
            if (t == BuildingType.Road) continue;   // roads are never zoned
            var def = ctx != null ? ctx.Construction.Catalog.Get(t) : null;
            string name = def != null && !string.IsNullOrEmpty(def.displayName) ? def.displayName : t.ToString();
            _subjects.Add(new Subject { label = "Only: " + name, scope = ZoneScope.Type, type = t });
        }
        _subjectLabels = new string[_subjects.Count];
        for (int i = 0; i < _subjects.Count; i++) _subjectLabels[i] = _subjects[i].label;

        // Gathering: anything, or one resource that is gathered from the land
        // (game and fish have their own zones).
        _resources = new List<ResourceType>();
        var labels = new List<string> { "Anything" };
        foreach (ResourceType r in System.Enum.GetValues(typeof(ResourceType)))
        {
            if (r == ResourceType.WildGame || r == ResourceType.Fish) continue;
            var item = ctx != null ? ctx.Config.GetItem(r) : null;
            if (item == null || string.IsNullOrEmpty(item.gatherSkill)) continue;
            _resources.Add(r);
            labels.Add("Only: " + r);
        }
        _resourceLabels = labels.ToArray();
    }

    void BuildStyles()
    {
        if (_panelStyle != null) return;
        var bg = new Texture2D(1, 1);
        bg.SetPixel(0, 0, new Color(0.05f, 0.05f, 0.08f, 0.85f));
        bg.Apply();
        _panelStyle  = new GUIStyle(GUI.skin.box) { normal = { background = bg } };
        _titleStyle  = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.9f, 0.6f) } };
        _textStyle   = new GUIStyle(GUI.skin.label) { fontSize = 10, wordWrap = true, normal = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
        _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 10 };
        _onStyle     = new GUIStyle(_buttonStyle) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.3f) } };
        _listStyle   = new GUIStyle(GUI.skin.button) { fontSize = 10, alignment = TextAnchor.MiddleLeft };
        _toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 10, normal = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
    }

    void OnGUI()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        BuildStyles();
        if (_subjects == null) BuildSubjects();
        GUI.depth = -1;   // over the HUD

        float sw = Screen.width;
        _buttonRect = new Rect(sw - 426f, 5f, 62f, 18f);
        if (GUI.Button(_buttonRect, PanelOpen ? "Close" : "Zones", PanelOpen ? _onStyle : _buttonStyle)) Toggle();
        if (!PanelOpen) { _panelRect = new Rect(); return; }

        bool zoning   = Current == Mode.Allow || Current == Mode.Forbid;
        bool gathering = Current == Mode.Gather;
        float listH = zoning ? 186 : gathering ? 150 : 0;
        float px = 212f, py = 32f, pw = 236f;
        bool building = Layer == ZoneLayer.Building;
        float ph = 22 + 24 + 22 + 22 + (building ? 22 : 0) + 22 + 4 + (listH > 0 ? 18 + listH : 0) + 70;
        _panelRect = new Rect(px, py, pw, ph);
        GUI.Box(_panelRect, GUIContent.none, _panelStyle);

        float y = py + 4;
        GUI.Label(new Rect(px + 6, y, pw - 12, 18), "ZONES AND ROADS", _titleStyle); y += 20;
        // Layers: zones of different layers share tiles and are edited apart.
        LayerTab(new Rect(px + 6,   y, 72, 20), ZoneLayer.Building,  "Building");
        LayerTab(new Rect(px + 82,  y, 76, 20), ZoneLayer.Gathering, "Gathering");
        LayerTab(new Rect(px + 162, y, 68, 20), ZoneLayer.Access,    "Access");
        y += 24;
        switch (Layer)
        {
            case ZoneLayer.Building:
                ModeButton(new Rect(px + 6,   y, 72, 20), Mode.Allow,     "Build here");
                ModeButton(new Rect(px + 82,  y, 76, 20), Mode.Forbid,    "No building");
                ModeButton(new Rect(px + 162, y, 68, 20), Mode.Graveyard, "Graveyard");
                break;
            case ZoneLayer.Gathering:
                ModeButton(new Rect(px + 6,   y, 72, 20), Mode.Gather, "Gathering");
                ModeButton(new Rect(px + 82,  y, 76, 20), Mode.Hunt,   "Hunting");
                ModeButton(new Rect(px + 162, y, 68, 20), Mode.Fish,   "Fishing");
                break;
            default:
                ModeButton(new Rect(px + 6,   y, 72, 20), Mode.NoEntry,    "No entry");
                ModeButton(new Rect(px + 82,  y, 76, 20), Mode.NoChildren, "No children");
                break;
        }
        y += 22;
        ModeButton(new Rect(px + 6,   y, 72, 20), Mode.AddTo,  "Add to zone");
        ModeButton(new Rect(px + 82,  y, 76, 20), Mode.Reduce, "Reduce zone");
        ModeButton(new Rect(px + 162, y, 68, 20), Mode.Erase,  "Erase zone");
        y += 22;
        if (building)
        {
            ModeButton(new Rect(px + 6,  y, 72, 20), Mode.Road,       "Road");
            ModeButton(new Rect(px + 82, y, 86, 20), Mode.RemoveRoad, "Remove road");
            y += 22;
        }
        bool all = GUI.Toggle(new Rect(px + 6, y, pw - 12, 18), _showAll, " Show all layers", _toggleStyle);
        if (all != _showAll) { _showAll = all; _overlayDirty = true; }
        y += 26;

        if (zoning)
        {
            GUI.Label(new Rect(px + 6, y, pw - 12, 16), Current == Mode.Allow ? "Build here:" : "No building of:", _textStyle);
            y += 18;
            var view = new Rect(px + 6, y, pw - 12, listH - 4);
            var content = new Rect(0, 0, pw - 30, _subjects.Count * 18);
            _subjectScroll = GUI.BeginScrollView(view, _subjectScroll, content);
            int picked = GUI.SelectionGrid(content, _subject, _subjectLabels, 1, _listStyle);
            GUI.EndScrollView();
            if (picked != _subject) _subject = picked;
            y += listH;
        }
        else if (gathering)
        {
            GUI.Label(new Rect(px + 6, y, pw - 12, 16), "Gather here:", _textStyle);
            y += 18;
            var view = new Rect(px + 6, y, pw - 12, listH - 4);
            var content = new Rect(0, 0, pw - 30, _resourceLabels.Length * 18);
            _subjectScroll = GUI.BeginScrollView(view, _subjectScroll, content);
            int picked = GUI.SelectionGrid(content, _resource, _resourceLabels, 1, _listStyle);
            GUI.EndScrollView();
            if (picked != _resource) _resource = picked;
            y += listH;
        }

        GUI.Label(new Rect(px + 6, y, pw - 12, 44), Hint(ctx), _textStyle);
        y += 46;
        int planned = ctx.Roads.Planned;
        GUI.Label(new Rect(px + 6, y, pw - 12, 16),
                  planned > 0 ? planned + " road tile" + (planned == 1 ? "" : "s") + " waiting to be built" : "No road waiting to be built", _textStyle);
    }

    void LayerTab(Rect r, ZoneLayer layer, string label)
    {
        if (!GUI.Button(r, label, Layer == layer ? _onStyle : _buttonStyle) || Layer == layer) return;
        Layer = layer;
        StopDrag();
        Current = Mode.None;   // the tools differ per layer
        _overlayDirty = true;
    }

    void ModeButton(Rect r, Mode m, string label)
    {
        if (GUI.Button(r, label, Current == m ? _onStyle : _buttonStyle))
        {
            StopDrag();
            Current = Current == m ? Mode.None : m;
        }
    }

    string Hint(SimulationContext ctx)
    {
        switch (Current)
        {
            case Mode.Allow:  return "Drag on the map. New buildings of this kind will only be built in such zones.";
            case Mode.Forbid: return "Drag on the map. Buildings there are rebuilt elsewhere first, then torn down (70% of the materials back).";
            case Mode.Erase:  return "Drag over zones of this layer to remove them whole.";
            case Mode.Gather: return "Drag on the map. Where a resource has gathering zones, it is only gathered there.";
            case Mode.Hunt:   return "Drag on the map. Once there is a hunting zone, game is only hunted inside hunting zones.";
            case Mode.Fish:   return "Drag on the map. Once there is a fishing zone, fish are only caught inside fishing zones.";
            case Mode.Graveyard: return "Drag on the map. The dead are buried here; nothing is built here.";
            case Mode.NoEntry:   return "Drag on the map. Nobody walks in (those inside may leave); nothing is built or gathered here.";
            case Mode.NoChildren: return "Drag on the map. Children stay out; adults may go in.";
            case Mode.AddTo:  return "Start the drag on a zone of this layer: the rectangle is added to it.";
            case Mode.Reduce: return "Drag across zones: the rectangle is cut out of every zone of this layer it touches.";
            case Mode.Road:
            {
                var cost = new List<string>();
                foreach (var kv in ctx.Construction.Catalog.Get(BuildingType.Road).buildCost) cost.Add(kv.Value + " " + kv.Key.ToString().ToLowerInvariant());
                return "Drag on the map. Each tile costs " + string.Join(" and ", cost.ToArray())
                       + ". Roads are " + Mathf.RoundToInt((ctx.Config.Pathfinding.RoadSpeed - 1f) * 100f) + "% quicker; nothing grows on them.";
            }
            case Mode.RemoveRoad: return "Drag over road (built or planned) to take it up.";
            default: return "Pick a layer and a tool. Zones of different layers share tiles. Right click or Esc puts the tool down.";
        }
    }

    void Toggle()
    {
        PanelOpen = !PanelOpen;
        StopDrag();
        if (!PanelOpen) Current = Mode.None;
        _overlayDirty = true;
        if (!PanelOpen && _overlay != null) _overlay.ClearAllTiles();
        var ui = FindFirstObjectByType<OnScreenUI>();
        if (PanelOpen && ui != null) ui.showStockGraph = false;   // the panel takes its place
    }
}
