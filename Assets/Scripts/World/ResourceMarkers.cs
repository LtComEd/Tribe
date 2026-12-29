using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Draws what grows, lies or roams on the map as standing objects
/// (<see cref="ObjectArt"/>): trees by stage, berry bushes, rocks (stone, flint
/// and ore), herds of game, clay, ripe wheat, goods lying about, graves and
/// bodies waiting to be buried.
///
/// Each kind has its own tilemap in Individual mode, at the characters'
/// sorting order. With the renderer's sort axis (0, 1, 0), every object and
/// every person is drawn by how far up the screen it stands, so someone behind
/// a tree is hidden by it and someone in front isn't.
///
/// Which of the 16 (or 4) variants a tile shows, its brightness, a small
/// offset and a mirror image come from a hash of its position: the same after
/// loading, and no two neighbours alike. Only the cells in view are checked,
/// and only changes are written, so a felled tree turns into a stump and a
/// herd moves with its tile.
/// </summary>
public class ResourceMarkers
{
    delegate byte Pick(TileData tile);   // what to show (0 = nothing)

    class Layer
    {
        public Tilemap      map;
        public ObjectKind[] kinds;    // index = shown - 1
        public Color[]      tints;    // per shown value (optional)
        public Pick         pick;
        public Vector2      offset;   // where in the tile it stands (world units)
        public float        jitter;   // ± random offset (world units)
        public int          salt;
        public byte[]       shown;    // per cell; 0xFF = not drawn yet
    }

    readonly Layer[]       _layers;
    readonly float         _minAmount;
    readonly ObjectSprites _sprites;

    /// `grid` is the Grid the terrain belongs to; `sortingOrder` is the
    /// characters' order, so objects and people sort together.
    public ResourceMarkers(Transform grid, int sortingOrder, float minAmount)
    {
        _minAmount = minAmount;
        _sprites   = ObjectSprites.Build();
        _layers = new[]
        {
            NewLayer(grid, "Trees", sortingOrder, PickTree, new[]
                { ObjectKind.Sapling, ObjectKind.YoungTree, ObjectKind.Tree, ObjectKind.OldTree, ObjectKind.DeadTree, ObjectKind.Stump },
                new Vector2(0f, 0f), 0.12f, 11),
            NewLayer(grid, "Bushes", sortingOrder, PickBush, new[] { ObjectKind.YoungBush, ObjectKind.Bush, ObjectKind.DeadBush },
                new Vector2(0.18f, -0.02f), 0.05f, 12),
            NewLayer(grid, "Rocks", sortingOrder, PickRock, RockKinds, new Vector2(0f, 0f), 0.1f, 13, RockTints),
            NewLayer(grid, "Herds", sortingOrder, PickHerd, new[] { ObjectKind.Herd }, new Vector2(0.12f, 0.02f), 0.06f, 14),
            NewLayer(grid, "Clay", sortingOrder, PickClay, new[] { ObjectKind.Clay }, new Vector2(0.14f, -0.05f), 0.03f, 15),
            NewLayer(grid, "Wheat", sortingOrder, PickWheat, new[] { ObjectKind.Wheat }, new Vector2(0f, 0f), 0.02f, 16),
            NewLayer(grid, "Piles", sortingOrder, PickDump, new[] { ObjectKind.Pile }, new Vector2(-0.12f, -0.04f), 0.03f, 17),
            NewLayer(grid, "Graves", sortingOrder, PickGrave, new[] { ObjectKind.Grave, ObjectKind.Gravestone, ObjectKind.Body },
                new Vector2(0f, 0f), 0f, 18),
        };
    }

    /// Forget what is drawn (new or loaded world); the next Refresh redraws.
    public void Reset(int width, int height)
    {
        foreach (var l in _layers)
        {
            l.map.ClearAllTiles();
            l.shown = new byte[width * height];
            for (int i = 0; i < l.shown.Length; i++) l.shown[i] = 0xFF;
        }
    }

    /// Bring the objects in this rectangle of cells up to date.
    public void Refresh(System.Func<int, int, TileData> tileAt, int width, int height, RectInt cells)
    {
        if (tileAt == null || _layers[0].shown == null) return;
        int x0 = Mathf.Max(0, cells.xMin), x1 = Mathf.Min(width,  cells.xMax);
        int y0 = Mathf.Max(0, cells.yMin), y1 = Mathf.Min(height, cells.yMax);
        for (int x = x0; x < x1; x++)
        for (int y = y0; y < y1; y++)
        {
            var td = tileAt(x, y);
            int i = y * width + x;
            foreach (var l in _layers)
            {
                byte want = td != null ? l.pick(td) : (byte)0;
                if (l.shown[i] == want) continue;
                if (want == 0) l.map.SetTile(new Vector3Int(x, y, 0), null);
                else           l.map.SetTile(Place(l, x, y, want), true);
                l.shown[i] = want;
            }
        }
    }

    // The tile, colour and placement of one object.
    TileChangeData Place(Layer l, int x, int y, byte want)
    {
        var kind    = l.kinds[(want - 1) % l.kinds.Length];
        int variant = GroundLook.Variant(x, y, GroundLook.SaltGround * 3 + l.salt);
        float light = 0.88f + 0.12f * GroundLook.Hash01(x, y, l.salt * 101);
        var tint    = l.tints != null ? l.tints[(want - 1) / l.kinds.Length] : Color.white;
        bool mirror = GroundLook.Hash01(x, y, l.salt * 211) < 0.5f;
        float dx = l.offset.x + (GroundLook.Hash01(x, y, l.salt * 307) * 2f - 1f) * l.jitter;
        float dy = l.offset.y + (GroundLook.Hash01(x, y, l.salt * 401) * 2f - 1f) * l.jitter * 0.5f;
        return new TileChangeData
        {
            position  = new Vector3Int(x, y, 0),
            tile      = _sprites.Get(kind, variant),
            color     = new Color(tint.r * light, tint.g * light, tint.b * light, 1f),
            transform = Matrix4x4.TRS(new Vector3(dx, dy, 0f), Quaternion.identity, new Vector3(mirror ? -1f : 1f, 1f, 1f))
        };
    }

    // ── What to show on a tile ──────────────────────────────────────────────

    byte PickTree(TileData t)
    {
        foreach (var r in t.resources)
        {
            if (r.resourceType != ResourceType.Wood) continue;
            switch (r.stage)
            {
                case PlantStage.Sapling:   return 1;
                case PlantStage.YoungTree: return 2;
                case PlantStage.Tree:      return 3;
                case PlantStage.OldTree:   return 4;
                case PlantStage.DeadTree:  return 5;
                case PlantStage.Stump:     return 6;
                default:                   return r.quantity >= _minAmount ? (byte)3 : (byte)0;   // plain wood (no stage)
            }
        }
        return 0;
    }

    byte PickBush(TileData t)
    {
        foreach (var r in t.resources)
            if (r.resourceType == ResourceType.Berries)
                return r.stage == PlantStage.YoungBush ? (byte)1 : r.stage == PlantStage.DeadBush ? (byte)3 : (byte)2;
        return 0;
    }

    // Rocks: small, medium or large by what is left; tinted by what they hold.
    static readonly ObjectKind[] RockKinds = { ObjectKind.RockSmall, ObjectKind.RockMedium, ObjectKind.RockLarge };
    static readonly ResourceType[] RockTypes =
        { ResourceType.Stone, ResourceType.Flint, ResourceType.IronOre, ResourceType.CopperOre, ResourceType.Coal, ResourceType.Limestone };
    static readonly Color[] RockTints =
    {
        Color.white,                          // stone
        new Color(0.86f, 0.90f, 1.00f),       // flint: bluish
        new Color(1.00f, 0.78f, 0.64f),       // iron ore: rusty
        new Color(0.78f, 1.00f, 0.86f),       // copper ore: greenish
        new Color(0.45f, 0.45f, 0.50f),       // coal: dark
        new Color(1.00f, 1.00f, 0.92f),       // limestone: pale
    };

    byte PickRock(TileData t)
    {
        // Ore and flint first (rarer, and worth seeing), then plain stone.
        for (int k = RockTypes.Length - 1; k >= 0; k--)
        {
            foreach (var r in t.resources)
            {
                if (r.resourceType != RockTypes[k] || r.quantity < _minAmount) continue;
                // Every mountain tile holds stone: show it on about 6 tiles in 10,
                // so the slopes look rocky without a wall of boulders.
                if (k == 0 && GroundLook.Hash01(t.x, t.y, 0x51ED) > 0.6f) return 0;
                int size = r.quantity < 60f ? 0 : r.quantity < 300f ? 1 : 2;
                return (byte)(1 + k * RockKinds.Length + size);
            }
        }
        return 0;
    }

    byte PickHerd(TileData t)
    {
        foreach (var r in t.resources)
            if (r.resourceType == ResourceType.WildGame && r.quantity >= _minAmount) return 1;
        return 0;
    }

    byte PickWheat(TileData t)
    {
        if (t.buildingId >= 0) return 0;   // ripe wheat on a field is drawn by the field itself (FieldTiles)
        foreach (var r in t.resources)
            if (r.resourceType == ResourceType.Wheat && r.quantity >= _minAmount) return 1;
        return 0;
    }

    // A pile of goods on the ground, or the camp fire's tile while the settlers' goods last.
    static byte PickDump(TileData t)
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return 0;
        if (ctx.Ground.PileAt(t.Position) != null) return 1;
        if (t.buildingId < 0) return 0;
        return ctx.Goods.IsDump(ctx.Grid.GetBuilding(t.buildingId)) && ctx.Goods.DumpHolds ? (byte)1 : (byte)0;
    }

    // 1 a grave, 2 one with its gravestone, 3 a body waiting to be buried.
    static byte PickGrave(TileData t)
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return 0;
        if (ctx.Burials.BodyAt(t.Position) != null) return 3;
        if (!t.isReserved) return 0;
        var g = ctx.Burials.GraveAt(t.Position);
        return g == null ? (byte)0 : g.state == GraveState.Marked ? (byte)2 : (byte)1;
    }

    byte PickClay(TileData t)
    {
        foreach (var r in t.resources)
            if (r.resourceType == ResourceType.Clay && r.quantity >= _minAmount) return 1;
        return 0;
    }

    // ── Building the layers ─────────────────────────────────────────────────

    static Layer NewLayer(Transform grid, string name, int sortingOrder, Pick pick, ObjectKind[] kinds,
                          Vector2 offset, float jitter, int salt, Color[] tints = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(grid, false);
        var map = go.AddComponent<Tilemap>();
        var renderer = go.AddComponent<TilemapRenderer>();
        renderer.sortingOrder = sortingOrder;
        renderer.mode         = TilemapRenderer.Mode.Individual;   // each object sorts on its own, with the people
        return new Layer { map = map, kinds = kinds, tints = tints, pick = pick, offset = offset, jitter = jitter, salt = salt };
    }
}
