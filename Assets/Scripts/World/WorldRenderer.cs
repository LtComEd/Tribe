using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[DefaultExecutionOrder(-80)]
public class WorldRenderer : MonoBehaviour
{
    [Header("Tilemaps — auto-found if null")]
    public Tilemap terrainTilemap;
    public Tilemap buildingTilemap;
    public Tilemap fogTilemap;

    [Header("Camera — auto-found if null")]
    public Camera mainCamera;

    public float minZoom   = 3f;
    public float maxZoom   = 40f;
    public float panSpeed  = 20f;
    public float zoomSpeed = 4f;

    /// A right-button press that moves further than this (screen pixels) pans
    /// the map; a shorter one is a click (PlayerOrders gives an order).
    public const float DragThresholdPixels = 6f;

    [Header("Standing objects (trees, bushes, rocks, game, clay, piles, graves)")]
    public bool  showResources          = true;
    [Tooltip("Objects and buildings sort with the characters by how far up the screen they stand: keep this equal to CharacterVisuals.sortingOrder.")]
    public int   objectSortingOrder     = 5;
    public float resourceMinAmount      = 1f;    // less clay or game than this on a tile: nothing drawn
    public float resourceRefreshSeconds = 0.5f;  // how often the cells in view are checked

    [Header("Ground look (variants and tint)")]
    public GroundLookSettings groundLook = new GroundLookSettings();

    [Header("Buildings")]
    [Range(0,1)] public float siteFade = 0.5f;   // building sites are drawn this much paler until finished

    [Header("Camera Follow")]
    public bool  followTarget     = false;
    public float followSmoothing  = 5f;
    private Transform _followTarget = null;

    // Palette always created at runtime — no Inspector slot needed
    private TilePalette _palette;
    private GroundTiles _ground;
    private TransitionTiles _edges;
    private GroundComposer  _composer;
    private Tilemap[]       _groundLayers;   // the dual grid: base, then up to 3 edge layers
    private readonly GroundPiece[] _pieces = new GroundPiece[GroundTransitions.MaxLayers];
    private WorldMap    _worldMap;
    private bool        _ready = false;
    private ResourceMarkers _markers;
    private float       _markerTimer;
    private Tile[]      _fieldTiles;     // FieldTiles: per stage and variant
    private readonly System.Collections.Generic.Dictionary<int, FieldStage[]> _fieldShown
        = new System.Collections.Generic.Dictionary<int, FieldStage[]>();   // per field: the stage drawn on each tile
    private Tilemap     _roadLayer;      // finished roads, on the ground under the objects
    private Tile[]      _roadTiles;
    private RoadSystem  _roadsWatched;

    void Awake()
    {
        _palette = ScriptableObject.CreateInstance<TilePalette>();

        // The map is isometric (camera looking down at 30°): set the Grid up
        // before anything places tiles, whatever the scene was built with.
        if (terrainTilemap == null) terrainTilemap = FindTilemap("TerrainTilemap");
        if (terrainTilemap != null)
        {
            IsoView.Configure(terrainTilemap.layoutGrid as Grid);
            CreateGroundLayers();
            foreach (var r in terrainTilemap.layoutGrid.GetComponentsInChildren<TilemapRenderer>())
                r.sortOrder = TilemapRenderer.SortOrder.TopRight;   // back (top) of the map first
        }
    }

    // The ground is drawn on a dual grid: 4 tilemaps (base and up to 3 edge
    // layers) shifted half a tile down, so each drawn cell is centred on the
    // corner where 4 game tiles meet (see GroundTransitions). They sit under
    // TerrainTilemap, which itself stays empty, at its sorting order and the
    // 3 below it.
    void CreateGroundLayers()
    {
        if (_groundLayers != null) return;
        var parentRenderer = terrainTilemap.GetComponent<TilemapRenderer>();
        int topOrder = parentRenderer != null ? parentRenderer.sortingOrder : 0;
        _groundLayers = new Tilemap[GroundTransitions.MaxLayers];
        for (int k = 0; k < _groundLayers.Length; k++)
        {
            var go = new GameObject("Ground " + k);
            go.transform.SetParent(terrainTilemap.transform, false);
            go.transform.localPosition = IsoView.TileToWorld(-0.5f, -0.5f);
            _groundLayers[k] = go.AddComponent<Tilemap>();
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingOrder = topOrder - (_groundLayers.Length - 1) + k;
            if (parentRenderer != null) r.sortingLayerID = parentRenderer.sortingLayerID;
        }
    }

    void Start()
    {
        // Self-heal all references
        _worldMap = WorldMap.Instance;

        // Find tilemaps by name if not assigned
        if (terrainTilemap  == null) terrainTilemap  = FindTilemap("TerrainTilemap");
        if (buildingTilemap == null) buildingTilemap = FindTilemap("BuildingTilemap");
        if (fogTilemap      == null) fogTilemap      = FindTilemap("FogTilemap");
        if (mainCamera      == null) mainCamera      = Camera.main;

        Debug.Log("[WorldRenderer] Start — terrain=" + (terrainTilemap  != null ? "OK" : "NULL")
                                    + " worldMap="   + (_worldMap        != null ? "OK" : "NULL")
                                    + " camera="     + (mainCamera       != null ? "OK" : "NULL"));

        TileTextureFactory.GenerateAll(_palette);
        _ground = GroundTiles.Build(groundLook.averageTint);
        _edges  = TransitionTiles.Build(_ground);
        if (showResources && terrainTilemap != null)
            _markers = new ResourceMarkers(terrainTilemap.transform.parent, objectSortingOrder, resourceMinAmount);
        Debug.Log("[WorldRenderer] Tiles generated.");

        GameRoot.ContextReplaced += OnContextReplaced;
    }

    void OnDestroy() { GameRoot.ContextReplaced -= OnContextReplaced; WatchRoads(null); }

    // A game was loaded: redraw the terrain from the new world.
    // (BuildingManager redraws the building layer.)
    void OnContextReplaced(SimulationContext ctx) { RenderAll(); }

    static Tilemap FindTilemap(string goName)
    {
        // Unity 6: find by name across all scene objects
        var go = GameObject.Find(goName);
        if (go != null)
        {
            var tm = go.GetComponent<Tilemap>();
            if (tm != null)
            {
                Debug.Log("[WorldRenderer] Found " + goName + " by name.");
                return tm;
            }
        }
        Debug.LogWarning("[WorldRenderer] Could not find Tilemap: " + goName);
        return null;
    }

    public void RenderAll()
    {
        // Re-heal in case Start ran before tilemaps were ready
        if (terrainTilemap == null) terrainTilemap = FindTilemap("TerrainTilemap");
        if (_worldMap      == null) _worldMap      = WorldMap.Instance;
        _tileAt = null;   // look tiles up afresh (a loaded world)

        if (terrainTilemap == null)
        {
            Debug.LogError("[WorldRenderer] RenderAll failed — terrainTilemap still null.");
            return;
        }
        if (_worldMap == null)
        {
            Debug.LogError("[WorldRenderer] RenderAll failed — WorldMap still null.");
            return;
        }

        Debug.Log("[WorldRenderer] RenderAll starting — " + WorldMap.WIDTH + "x" + WorldMap.HEIGHT + " tiles...");

        terrainTilemap.ClearAllTiles();
        if (fogTilemap != null) fogTilemap.ClearAllTiles();

        if (_ground == null) _ground = GroundTiles.Build(groundLook.averageTint);
        if (_edges  == null) _edges  = TransitionTiles.Build(_ground);
        if (_groundLayers == null) CreateGroundLayers();
        _composer = new GroundComposer(_ground, _edges, groundLook);
        var map = _worldMap;
        _composer.Load(WorldMap.WIDTH, WorldMap.HEIGHT, (x, y) => map.GetTile(x, y));

        // One batch per layer: every drawn cell's base, and its edge pieces.
        var batches = new System.Collections.Generic.List<TileChangeData>[_groundLayers.Length];
        for (int k = 0; k < batches.Length; k++)
            batches[k] = new System.Collections.Generic.List<TileChangeData>(k == 0 ? _composer.CellsWide * _composer.CellsHigh : 8192);
        for (int i = 0; i < _composer.CellsWide; i++)
        for (int j = 0; j < _composer.CellsHigh; j++)
        {
            int n = _composer.Compose(i, j, _pieces);
            for (int k = 0; k < n; k++)
                if (_pieces[k].tile != null) batches[k].Add(Change(i, j, _pieces[k]));
        }
        int total = 0;
        for (int k = 0; k < _groundLayers.Length; k++)
        {
            _groundLayers[k].ClearAllTiles();
            _groundLayers[k].SetTiles(batches[k].ToArray(), true);
            total += batches[k].Count;
        }

        // No fog on first boot — clear it so tiles are visible
        if (fogTilemap != null) fogTilemap.ClearAllTiles();

        if (_markers != null)
        {
            _markers.Reset(WorldMap.WIDTH, WorldMap.HEIGHT);
            RefreshMarkers();
        }

        RedrawRoads();

        _ready = true;
        Debug.Log("[WorldRenderer] RenderAll complete. Ground pieces placed: " + total);
    }

    static TileChangeData Change(int i, int j, GroundPiece piece)
    {
        return new TileChangeData
        {
            position  = new Vector3Int(i, j, 0),
            tile      = piece.tile,
            color     = piece.color,
            transform = Matrix4x4.identity
        };
    }

    // Redraw one drawn cell on every ground layer (clearing layers it no longer uses).
    void RedrawCell(int i, int j)
    {
        int n = _composer.Compose(i, j, _pieces);
        var cell = new Vector3Int(i, j, 0);
        for (int k = 0; k < _groundLayers.Length; k++)
        {
            if (k < n && _pieces[k].tile != null)
                _groundLayers[k].SetTile(Change(i, j, _pieces[k]), true);
            else
                _groundLayers[k].SetTile(cell, null);
        }
    }

    // ── Roads ────────────────────────────────────────────────────────────────

    // Listen to this game's roads (null: stop listening).
    void WatchRoads(RoadSystem roads)
    {
        if (_roadsWatched != null) _roadsWatched.RoadChanged -= RedrawRoad;
        _roadsWatched = roads;
        if (roads != null) roads.RoadChanged += RedrawRoad;
    }

    // The road layer: a tilemap on the building layer's grid, drawn with it
    // (roads and buildings never share a tile), above the ground.
    void EnsureRoadLayer()
    {
        if (_roadLayer != null || terrainTilemap == null) return;
        var go = new GameObject("Roads");
        go.transform.SetParent(terrainTilemap.layoutGrid.transform, false);
        _roadLayer = go.AddComponent<Tilemap>();
        var r = go.AddComponent<TilemapRenderer>();
        var under = buildingTilemap != null ? buildingTilemap.GetComponent<TilemapRenderer>() : null;
        r.sortingOrder = under != null ? under.sortingOrder : 1;
        if (_roadTiles == null) _roadTiles = RoadTiles.Build();
    }

    /// Draw every finished road of the current game afresh.
    public void RedrawRoads()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        EnsureRoadLayer();
        WatchRoads(ctx.Roads);
        if (_roadLayer == null) return;
        _roadLayer.ClearAllTiles();
        if (ctx.Grid.RoadCount == 0) return;
        for (int x = 0; x < ctx.Grid.Width; x++)
        for (int y = 0; y < ctx.Grid.Height; y++)
        {
            var t = ctx.Grid.GetTile(x, y);
            if (t != null && t.road) RedrawRoad(new GridPos(x, y));
        }
    }

    void RedrawRoad(GridPos p)
    {
        EnsureRoadLayer();
        if (_roadLayer == null) return;
        var t = GameRoot.Context.Grid.GetTile(p);
        var cell = new Vector3Int(p.x, p.y, 0);
        if (t == null || !t.road) { _roadLayer.SetTile(cell, null); return; }
        int v = (int)(GroundLook.Hash01(p.x, p.y, 4049) * RoadTiles.Variants) & (RoadTiles.Variants - 1);
        _roadLayer.SetTile(cell, _roadTiles[v]);
        // The ground's own plants were cleared: show it.
        RefreshTile(new Vector2Int(p.x, p.y));
    }

    // Standing buildings: one view each, by building id. Pictures are shared
    // by type, size and state (site, fill level, fire), made when first needed.
    class BuildingView
    {
        public GameObject     go;
        public SpriteRenderer sprite;
        public ChimneySmoke   smoke;   // null without a chimney
        public string         key;     // the picture shown
    }
    class BuildingPicture { public Sprite sprite; public Vector2? chimneyTop; }

    private readonly Dictionary<int, BuildingView>       _buildingViews = new Dictionary<int, BuildingView>();
    private readonly Dictionary<string, BuildingPicture> _buildingArt   = new Dictionary<string, BuildingPicture>();
    private Transform _buildingParent;

    /// Draw a building: a field flat on the ground, anything else standing
    /// (BuildingArt), sorted with the people and trees. A site is drawn as
    /// its frame until it is finished; a stockpile by how full it is; smoke
    /// rises from a chimney while the fire burns. Calling this again redraws it.
    public void PlaceBuildingSprite(BuildingData b)
    {
        if (b == null) return;
        RemoveBuildingSprite(b);
        var ctx = GameRoot.Context;
        if (ctx != null && ctx.Grid.GetBuilding(b.id) != b) return;   // already gone (a finished road tile, a torn-down building)
        if (FarmSystem.IsField(b.buildingType))
        {
            if (buildingTilemap == null) return;
            _fieldShown.Remove(b.id);
            DrawField(b);
            return;
        }
        if (BuildingArt.IsFlat(b.buildingType))
        {
            if (buildingTilemap == null) return;
            if (_ground == null) _ground = GroundTiles.Build(groundLook.averageTint);
            var colour = GetBuildingColor(b.buildingType);
            if (!b.isConstructed) colour = Color.Lerp(colour, Color.white, siteFade);
            if (b.buildingType == BuildingType.Road)   // a planned road tile: a see-through stone wash
                colour = new Color(0.70f, 0.68f, 0.64f, 0.5f);
            foreach (var p in b.Footprint)
            {
                var cell = new Vector3Int(p.x, p.y, 0);
                buildingTilemap.SetTile(cell, _ground.Blank);
                buildingTilemap.SetColor(cell, colour);
            }
            return;
        }

        if (_buildingParent == null)
        {
            var grid = terrainTilemap != null ? terrainTilemap.layoutGrid.transform : transform;
            _buildingParent = new GameObject("Buildings").transform;
            _buildingParent.SetParent(grid, false);
        }
        var view = new BuildingView { go = new GameObject(b.buildingType + " " + b.id) };
        view.go.transform.SetParent(_buildingParent, false);
        view.go.transform.position = IsoView.TileToWorld(b.position.x, b.position.y);   // the footprint's bottom corner
        view.sprite = view.go.AddComponent<SpriteRenderer>();
        view.sprite.sortingOrder    = objectSortingOrder;
        view.sprite.spriteSortPoint = SpriteSortPoint.Pivot;
        _buildingViews[b.id] = view;
        UpdateBuildingView(b, view);
    }

    // Show the building's current state: its picture (site, fill, fire) and smoke.
    void UpdateBuildingView(BuildingData b, BuildingView view)
    {
        var ctx  = GameRoot.Context;
        var type = b.buildingType;
        int fill = BuildingLook.FillLevels;
        if (ctx != null && b.isConstructed && BuildingArt.ShowsFill(type))
            fill = BuildingLook.FillLevel(ctx.Stockpiles.Stored(b), ctx.Stockpiles.Capacity(b));
        bool lit = type != BuildingType.CampFire || ctx == null
                   || FireSystem.IsLit(b, ctx.Construction.Catalog.Get(type));

        string key = type + "/" + b.width + "x" + b.height + (b.isConstructed ? "" : "/site") + "/" + fill + (lit ? "" : "/out");
        if (view.key != key)
        {
            var pic = BuildingPictureFor(key, b, fill, lit);
            view.sprite.sprite = pic.sprite;
            view.key = key;
            if (view.smoke != null) { Destroy(view.smoke.gameObject); view.smoke = null; }
            if (pic.chimneyTop.HasValue)
                view.smoke = ChimneySmoke.Add(view.go.transform, pic.chimneyTop.Value, objectSortingOrder,
                                              GroundLook.Hash01(b.position.x, b.position.y, b.id) * 10f);
        }
        // Being torn down: drawn reddish until it is gone.
        var tint = b.demolish ? new Color(1f, 0.62f, 0.55f) : Color.white;
        if (view.sprite.color != tint) view.sprite.color = tint;
        if (view.smoke != null)
        {
            bool smokes = BuildingLook.Smokes(b) && !b.demolish;
            if (view.smoke.gameObject.activeSelf != smokes) view.smoke.gameObject.SetActive(smokes);
        }
    }

    BuildingPicture BuildingPictureFor(string key, BuildingData b, int fill, bool lit)
    {
        BuildingPicture found;
        if (_buildingArt.TryGetValue(key, out found)) return found;
        var pic = BuildingArt.Paint(b.buildingType, b.width, b.height, b.isConstructed, GetBuildingColor(b.buildingType), fill, lit);
        var tex = new Texture2D(pic.width, pic.height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        tex.SetPixels32(pic.pixels);
        tex.Apply();
        found = new BuildingPicture
        {
            sprite     = Sprite.Create(tex, new Rect(0, 0, pic.width, pic.height), pic.pivot, GroundTiles.Width, 0, SpriteMeshType.FullRect),
            chimneyTop = pic.chimneyTop
        };
        _buildingArt[key] = found;
        return found;
    }

    // Bring every standing building's picture and smoke up to date (fill
    // levels change as goods come and go, fires as they burn).
    void RefreshBuildings()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        foreach (var b in ctx.Grid.Buildings)
        {
            if (FarmSystem.IsField(b.buildingType)) { DrawField(b); continue; }   // the crop grows
            BuildingView view;
            if (_buildingViews.TryGetValue(b.id, out view) && view.go != null) UpdateBuildingView(b, view);
        }
    }

    // A field: each tile shows its stage (bare, seeds, three stages of
    // growth; BuildingLook.FieldStageAt), in a variant chosen by position.
    // Only tiles whose stage changed are redrawn. A site not yet sown is
    // drawn a little see-through.
    void DrawField(BuildingData b)
    {
        var ctx = GameRoot.Context;
        if (ctx == null || buildingTilemap == null) return;
        if (_fieldTiles == null) _fieldTiles = FieldTiles.Build();
        float growDays = ctx.Config.Individuals.farming.growDays;
        FieldStage[] shown;
        if (!_fieldShown.TryGetValue(b.id, out shown) || shown.Length != b.width * b.height)
        {
            shown = new FieldStage[b.width * b.height];
            for (int i = 0; i < shown.Length; i++) shown[i] = (FieldStage)(-1);   // nothing drawn yet
            _fieldShown[b.id] = shown;
        }
        var tint = b.isConstructed ? Color.white : new Color(1f, 1f, 1f, 0.75f);
        int k = 0;
        foreach (var p in b.Footprint)
        {
            var stage = BuildingLook.FieldStageAt(b, ctx.Grid.GetTile(p), growDays);
            var cell  = new Vector3Int(p.x, p.y, 0);
            if (shown[k] != stage || buildingTilemap.GetColor(cell) != tint)
            {
                int variant = (int)(GroundLook.Hash01(p.x, p.y, 7193) * FieldTiles.Variants);
                buildingTilemap.SetTile(cell, _fieldTiles[FieldTiles.Index(stage, variant)]);
                buildingTilemap.SetColor(cell, tint);
                shown[k] = stage;
            }
            k++;
        }
    }

    /// Clear the building layer and draw these buildings (after loading a game).
    public void RedrawBuildings(System.Collections.Generic.IEnumerable<BuildingData> buildings)
    {
        if (buildingTilemap != null) buildingTilemap.ClearAllTiles();
        _fieldShown.Clear();
        foreach (var v in _buildingViews.Values) if (v.go != null) Destroy(v.go);
        _buildingViews.Clear();
        foreach (var b in buildings) PlaceBuildingSprite(b);
    }

    public void RemoveBuildingSprite(BuildingData b)
    {
        if (b != null) _fieldShown.Remove(b.id);
        if (b == null) return;
        BuildingView view;
        if (_buildingViews.TryGetValue(b.id, out view))
        {
            if (view.go != null) Destroy(view.go);
            _buildingViews.Remove(b.id);
        }
        if (buildingTilemap == null) return;
        foreach (var p in b.Footprint)
            buildingTilemap.SetTile(new Vector3Int(p.x, p.y, 0), null);
    }

    public void RefreshTile(Vector2Int pos)
    {
        if (_composer == null || _groundLayers == null) return;
        _composer.Refresh(pos.x, pos.y);
        // The tile is a corner of the 4 drawn cells around it.
        for (int i = pos.x; i <= pos.x + 1; i++)
        for (int j = pos.y; j <= pos.y + 1; j++)
            RedrawCell(i, j);
    }

    public void RevealTiles(IEnumerable<Vector2Int> visible)
    {
        if (fogTilemap == null) return;
        foreach (var pos in visible)
        {
            var t = _worldMap.GetTile(pos);
            if (t == null || t.fogState == FogState.Visible) continue;
            t.fogState = FogState.Visible;
            fogTilemap.SetTile(new Vector3Int(pos.x, pos.y, 0), null);
        }
    }

    static Color GetBuildingColor(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.CampFire:   return new Color(1.00f, 0.45f, 0.10f);
            case BuildingType.Hut:        return new Color(0.72f, 0.55f, 0.38f);
            case BuildingType.GrainStore: return new Color(0.90f, 0.80f, 0.20f);
            case BuildingType.FarmPlot:   return new Color(0.50f, 0.35f, 0.18f);
            case BuildingType.Forge:      return new Color(0.40f, 0.35f, 0.30f);
            case BuildingType.FoodStockpile: return new Color(0.75f, 0.30f, 0.45f);
            case BuildingType.Woodpile:   return new Color(0.50f, 0.32f, 0.15f);
            case BuildingType.Butchery:   return new Color(0.60f, 0.15f, 0.15f);
            case BuildingType.MaterialStockpile: return new Color(0.80f, 0.55f, 0.40f);
            case BuildingType.ToolStockpile:     return new Color(0.55f, 0.55f, 0.65f);
            case BuildingType.Road:       return new Color(0.62f, 0.60f, 0.56f);   // a planned road tile (drawn paler as a site)
            default:                      return Color.white;
        }
    }

    // ── Camera Follow API ────────────────────────────────────────────────────

    /// Instantly jump camera to a world position (call from UI when selecting a character)
    public void JumpToWorldPos(Vector3 worldPos)
    {
        if (mainCamera == null) return;
        mainCamera.transform.position = new Vector3(worldPos.x, worldPos.y, mainCamera.transform.position.z);
        followTarget = false;
        _followTarget = null;
    }

    /// Jump to a tile position
    public void JumpToTile(Vector2Int tile)
    {
        JumpToWorldPos(IsoView.TileCentre(tile.x, tile.y));
    }

    /// Smoothly follow a transform (pass character's transform)
    /// snapNow=true to instantly center camera, false to drift in smoothly
    public void FollowTransform(Transform t, bool snapNow = false)
    {
        _followTarget = t;
        followTarget  = t != null;
        if (t != null && snapNow)
            mainCamera.transform.position = new Vector3(
                t.position.x, t.position.y, mainCamera.transform.position.z);
    }

    public void StopFollowing()
    {
        _followTarget = null;
        followTarget  = false;
    }

    void Update()
    {
        if (!_ready || mainCamera == null) return;

        // Dragging with the right button pans the map, also while following.
        if (HandleRightDrag() && followTarget) StopFollowing();

        if (followTarget && _followTarget != null)
            SmoothFollow();
        else
            HandleCameraInput();

        _markerTimer -= Time.unscaledDeltaTime;
        if (_markerTimer <= 0f)
        {
            _markerTimer = resourceRefreshSeconds;
            RefreshMarkers();
            RefreshBuildings();
        }
    }

    private System.Func<int, int, TileData> _tileAt;

    // Update the standing objects in (and just around) the camera's view.
    void RefreshMarkers()
    {
        if (_markers == null || mainCamera == null || _worldMap == null) return;
        if (_tileAt == null) { var map = _worldMap; _tileAt = (x, y) => map.GetTile(x, y); }
        // A wider margin: trees standing just below the view reach up into it.
        _markers.Refresh(_tileAt, WorldMap.WIDTH, WorldMap.HEIGHT, IsoView.TilesInView(mainCamera, 3));
    }

    void SmoothFollow()
    {
        if (_followTarget == null) { StopFollowing(); return; }

        Vector3 target = new Vector3(_followTarget.position.x, _followTarget.position.y,
                                     mainCamera.transform.position.z);
        mainCamera.transform.position = Vector3.Lerp(
            mainCamera.transform.position, target, followSmoothing * Time.unscaledDeltaTime);

        // Allow zoom while following
#if ENABLE_LEGACY_INPUT_MANAGER
        float scroll = Input.GetAxis("Mouse ScrollWheel");
#else
        float scroll = 0f;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null) scroll = mouse.scroll.ReadValue().y * 0.01f;
#endif
        if (Mathf.Abs(scroll) > 0.001f && !ElderView.HasMouse)   // there the wheel scrolls the text
            mainCamera.orthographicSize = Mathf.Clamp(
                mainCamera.orthographicSize - scroll * zoomSpeed, minZoom, maxZoom);
    }

    // Right-button drag: the map follows the mouse, as if grabbed. Returns
    // true while panning. Starts only once the mouse has moved
    // DragThresholdPixels since the press, so a click stays a click.
    private bool    _rightDown, _rightPanning;
    private Vector2 _rightPressAt, _rightLastAt;

    bool HandleRightDrag()
    {
        Vector2 screen;
        bool pressed, held;
#if ENABLE_LEGACY_INPUT_MANAGER
        screen  = Input.mousePosition;
        pressed = Input.GetMouseButtonDown(1);
        held    = Input.GetMouseButton(1);
#else
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) return false;
        screen  = mouse.position.ReadValue();
        pressed = mouse.rightButton.wasPressedThisFrame;
        held    = mouse.rightButton.isPressed;
#endif
        if (pressed)
        {
            _rightDown    = true;
            _rightPanning = false;
            _rightPressAt = _rightLastAt = screen;
        }
        if (!held) { _rightDown = _rightPanning = false; return false; }
        if (!_rightDown) return false;

        if (!_rightPanning && (screen - _rightPressAt).magnitude > DragThresholdPixels)
        {
            _rightPanning = true;
            _rightLastAt  = _rightPressAt;   // take up the movement so far, no jump
        }
        if (!_rightPanning) return false;

        // Screen pixels → world units for an orthographic camera.
        float unitsPerPixel = 2f * mainCamera.orthographicSize / Mathf.Max(1, Screen.height);
        Vector2 delta = (screen - _rightLastAt) * unitsPerPixel;
        _rightLastAt  = screen;
        mainCamera.transform.position -= new Vector3(delta.x, delta.y, 0f);
        ClampCameraToMap();
        return true;
    }

    // Keep the centre of the view over the map (a diamond on screen).
    void ClampCameraToMap()
    {
        float cx, cy;
        var p = mainCamera.transform.position;
        IsoMath.ClampToMap(p.x, p.y, WorldMap.WIDTH, WorldMap.HEIGHT, out cx, out cy);
        mainCamera.transform.position = new Vector3(cx, cy, p.z);
    }

    void HandleCameraInput()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        float h      = Input.GetAxis("Horizontal");
        float v      = Input.GetAxis("Vertical");
        float scroll = Input.GetAxis("Mouse ScrollWheel");
#else
        // New Input System: use keyboard/mouse directly
        float h      = 0f, v = 0f, scroll = 0f;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  h -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  v -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    v += 1f;
        }
        if (mouse != null) scroll = mouse.scroll.ReadValue().y * 0.01f;
#endif
        if (h != 0f || v != 0f)
        {
            float speed = panSpeed * (mainCamera.orthographicSize / 15f) * Time.unscaledDeltaTime;
            mainCamera.transform.Translate(new Vector3(h, v, 0f) * speed, Space.World);
        }
        if (Mathf.Abs(scroll) > 0.001f && !ElderView.HasMouse)   // there the wheel scrolls the text
            mainCamera.orthographicSize = Mathf.Clamp(
                mainCamera.orthographicSize - scroll * zoomSpeed, minZoom, maxZoom);

        ClampCameraToMap();
    }
}
