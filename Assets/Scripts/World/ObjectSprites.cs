using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// The standing objects' tiles: every kind and variant from
/// <see cref="ObjectArt"/>, packed into one atlas (one texture keeps the
/// object layer to few draw calls). Each sprite's pivot is the object's foot,
/// so on a tilemap the object stands on the tile's centre.
/// </summary>
public class ObjectSprites
{
    readonly Tile[][] _tiles;   // [ObjectKind][variant]

    ObjectSprites(Tile[][] tiles) { _tiles = tiles; }

    public int Variants(ObjectKind kind) { return _tiles[(int)kind].Length; }

    public Tile Get(ObjectKind kind, int variant)
    {
        var set = _tiles[(int)kind];
        return set[((variant % set.Length) + set.Length) % set.Length];
    }

    public static ObjectSprites Build()
    {
        var kinds = (ObjectKind[])System.Enum.GetValues(typeof(ObjectKind));
        int total = 0, count = 0;
        foreach (var k in kinds) { total += ObjectArt.VariantsOf(k); count = Mathf.Max(count, (int)k + 1); }

        const int columns = 32;
        int rows = (total + columns - 1) / columns;
        int w = ObjectArt.Width, h = ObjectArt.Height;
        var tex = new Texture2D(w * columns, h * rows, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };
        var pixels = new Color32[tex.width * tex.height];
        var rects  = new Rect[count][];

        int slot = 0;
        foreach (var k in kinds)
        {
            int n = ObjectArt.VariantsOf(k);
            rects[(int)k] = new Rect[n];
            for (int v = 0; v < n; v++, slot++)
            {
                int ox = (slot % columns) * w, oy = (slot / columns) * h;
                var art = ObjectArt.Paint(k, v);
                for (int y = 0; y < h; y++)
                    System.Array.Copy(art, y * w, pixels, (oy + y) * tex.width + ox, w);
                rects[(int)k][v] = new Rect(ox, oy, w, h);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        var pivot = new Vector2((float)ObjectArt.FootX / w, (float)ObjectArt.FootY / h);
        var tiles = new Tile[count][];
        foreach (var k in kinds)
        {
            var r = rects[(int)k];
            tiles[(int)k] = new Tile[r.Length];
            for (int v = 0; v < r.Length; v++)
            {
                var tile = ScriptableObject.CreateInstance<Tile>();
                // 64 px = 1 unit, like the ground; FullRect so no edge pixels are cut (see GroundTiles.MakeTile).
                tile.sprite       = Sprite.Create(tex, r[v], pivot, GroundTiles.Width, 0, SpriteMeshType.FullRect);
                tile.colliderType = Tile.ColliderType.None;
                tile.flags        = TileFlags.None;   // a colour and offset per cell
                tiles[(int)k][v] = tile;
            }
        }
        return new ObjectSprites(tiles);
    }
}
